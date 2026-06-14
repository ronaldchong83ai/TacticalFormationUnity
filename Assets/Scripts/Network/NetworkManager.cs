using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using TacticalFormation.Grid;
using TacticalFormation.Core;
using TacticalFormation.Data;

#if UNITY_WEBGL && !UNITY_EDITOR
using System.Runtime.InteropServices;
#else
using System.Net.WebSockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
#endif

namespace TacticalFormation.Network
{
    /// <summary>
    /// Network manager for WebSocket multiplayer.
    /// Uses JavaScript interop on WebGL, native ClientWebSocket on Android/Editor.
    /// </summary>
    public class NetworkManager : MonoBehaviour
    {
        public static NetworkManager Instance { get; private set; }

        public string serverUrl = "ws://localhost:3001";
        public bool IsConnected { get; private set; }
        public bool IsHost { get; private set; }
        public string RoomCode { get; private set; }
        public int PlayerNumber { get; private set; } // 1 or 2

        public Action<string> OnRoomCreated;
        public Action<int> OnGameStarted;
        public Action<string> OnMessageReceived;
        public Action<string> OnError;
        public Action OnDisconnected;
        public Action<UnitPlacedMsg> OnUnitPlaced;
        public Action<UnitMovedMsg> OnUnitMoved;
        public Action<UnitAttackedMsg> OnUnitAttacked;
        public Action OnOpponentTurnEnded;
        public Action<List<RoomInfo>> OnRoomListReceived;

        private float reconnectTimer;

#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] private static extern void WebSocket_Connect(string url);
        [DllImport("__Internal")] private static extern void WebSocket_Send(string message);
        [DllImport("__Internal")] private static extern void WebSocket_Close();
        [DllImport("__Internal")] private static extern int WebSocket_GetState();
#else
        // Native WebSocket for Android / Editor
        private ClientWebSocket _nativeWs;
        private CancellationTokenSource _cts;
        // Thread-safe queue to dispatch received messages to the main thread
        private readonly Queue<string> _incomingMessages = new Queue<string>();
        private readonly Queue<string> _outgoingMessages = new Queue<string>();
        private readonly object _incomingLock = new object();
        private bool _nativeConnecting = false;
#endif

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
        }

        [Serializable]
        private class ConfigData
        {
            public string serverUrl;
        }

        private IEnumerator Start()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            // ----- WebGL: load config.json then resolve URL from browser -----
            string configPath = $"{Application.streamingAssetsPath}/config.json";
            using (UnityEngine.Networking.UnityWebRequest webRequest = UnityEngine.Networking.UnityWebRequest.Get(configPath))
            {
                yield return webRequest.SendWebRequest();

                if (webRequest.result == UnityEngine.Networking.UnityWebRequest.Result.Success)
                {
                    try
                    {
                        var config = JsonUtility.FromJson<ConfigData>(webRequest.downloadHandler.text);
                        if (config != null && !string.IsNullOrEmpty(config.serverUrl))
                        {
                            serverUrl = config.serverUrl;
                            Debug.Log($"[NetworkManager] Loaded serverUrl from config.json: {serverUrl}");
                            yield break;
                        }
                    }
                    catch (System.Exception ex)
                    {
                        Debug.LogError($"[NetworkManager] Failed to parse config.json: {ex.Message}");
                    }
                }
                else
                {
                    Debug.LogWarning($"[NetworkManager] Could not load config.json (result={webRequest.result}). Falling back to browser URL resolution.");
                }
            }

            try
            {
                if (!string.IsNullOrEmpty(Application.absoluteURL))
                {
                    System.Uri uri = new System.Uri(Application.absoluteURL);
                    if (uri.Host == "localhost" && uri.Port == 8061)
                    {
                        serverUrl = "ws://localhost:3001";
                    }
                    else if (uri.Host.Contains("tactical-formation.duckdns.org"))
                    {
                        string protocol = uri.Scheme == "https" ? "wss" : "ws";
                        string portStr = (uri.Port == 80 || uri.Port == 443 || uri.Port == -1) ? "" : $":{uri.Port}";
                        serverUrl = $"{protocol}://{uri.Host}{portStr}/ws";
                    }
                    else
                    {
                        serverUrl = "wss://tactical-formation.duckdns.org/ws";
                    }
                    Debug.Log($"[NetworkManager] Dynamically set serverUrl to: {serverUrl}");
                }
            }
            catch (System.Exception ex)
            {
                Debug.LogError($"[NetworkManager] Failed to parse absoluteURL: {ex.Message}");
            }
#else
            // ----- Android / Editor: load config.json from StreamingAssets -----
            string configPath = System.IO.Path.Combine(Application.streamingAssetsPath, "config.json");

#if UNITY_ANDROID && !UNITY_EDITOR
            // On Android StreamingAssets lives inside the APK; must use UnityWebRequest
            using (UnityEngine.Networking.UnityWebRequest webRequest = UnityEngine.Networking.UnityWebRequest.Get(configPath))
            {
                yield return webRequest.SendWebRequest();
                if (webRequest.result == UnityEngine.Networking.UnityWebRequest.Result.Success)
                {
                    try
                    {
                        var config = JsonUtility.FromJson<ConfigData>(webRequest.downloadHandler.text);
                        if (config != null && !string.IsNullOrEmpty(config.serverUrl))
                        {
                            serverUrl = config.serverUrl;
                            Debug.Log($"[NetworkManager] Android: loaded serverUrl from config.json: {serverUrl}");
                        }
                    }
                    catch (System.Exception ex)
                    {
                        Debug.LogError($"[NetworkManager] Android: failed to parse config.json: {ex.Message}");
                    }
                }
                else
                {
                    Debug.LogWarning($"[NetworkManager] Android: could not load config.json, using default serverUrl: {serverUrl}");
                }
            }
#else
            // Editor: read directly from file
            if (System.IO.File.Exists(configPath))
            {
                try
                {
                    string text = System.IO.File.ReadAllText(configPath);
                    var config = JsonUtility.FromJson<ConfigData>(text);
                    if (config != null && !string.IsNullOrEmpty(config.serverUrl))
                    {
                        serverUrl = config.serverUrl;
                        Debug.Log($"[NetworkManager] Editor: loaded serverUrl from config.json: {serverUrl}");
                    }
                }
                catch (System.Exception ex)
                {
                    Debug.LogError($"[NetworkManager] Editor: failed to parse config.json: {ex.Message}");
                }
            }
            yield break;
#endif
#endif
        }

        // -----------------------------------------------------------------------
        // Update: dispatch queued messages on main thread (native path only)
        // -----------------------------------------------------------------------
        private void Update()
        {
#if !UNITY_WEBGL || UNITY_EDITOR
            lock (_incomingLock)
            {
                while (_incomingMessages.Count > 0)
                {
                    string raw = _incomingMessages.Dequeue();

                    if (raw == "__OPEN__")
                    {
                        IsConnected = true;
                        Debug.Log("[Network] Connected (native)!");
                    }
                    else if (raw == "__CLOSE__")
                    {
                        IsConnected = false;
                        Debug.Log("[Network] Disconnected (native).");
                        OnDisconnected?.Invoke();
                    }
                    else if (raw.StartsWith("__ERROR__"))
                    {
                        string err = raw.Substring("__ERROR__".Length);
                        Debug.LogError($"[Network] Error: {err}");
                        OnError?.Invoke(err);
                    }
                    else
                    {
                        Debug.Log($"[Network] Received: {raw}");
                        OnMessageReceived?.Invoke(raw);
                        ProcessMessage(raw);
                    }
                }
            }
#endif
        }

        private void OnDestroy()
        {
#if !UNITY_WEBGL || UNITY_EDITOR
            _cts?.Cancel();
            _nativeWs?.Dispose();
#endif
        }

        public void Connect()
        {
            Debug.Log($"[Network] Connecting to {serverUrl}...");
#if UNITY_WEBGL && !UNITY_EDITOR
            WebSocket_Connect(serverUrl);
#else
            ConnectNative();
#endif
        }

        public void Disconnect()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            WebSocket_Close();
#else
            _cts?.Cancel();
            if (_nativeWs != null && (_nativeWs.State == WebSocketState.Open || _nativeWs.State == WebSocketState.Connecting))
            {
                _ = _nativeWs.CloseAsync(WebSocketCloseStatus.NormalClosure, "Disconnect", CancellationToken.None);
            }
#endif
            IsConnected = false;
            OnDisconnected?.Invoke();
        }

#if !UNITY_WEBGL || UNITY_EDITOR
        private async void ConnectNative()
        {
            if (_nativeConnecting) return;
            _nativeConnecting = true;

            try
            {
                _cts?.Cancel();
                _nativeWs?.Dispose();
                _cts = new CancellationTokenSource();
                _nativeWs = new ClientWebSocket();

                string url = serverUrl;
                // Unity editor uses ws; ensure URI is valid
                await _nativeWs.ConnectAsync(new Uri(url), _cts.Token);

                lock (_incomingLock) { _incomingMessages.Enqueue("__OPEN__"); }

                // Start receive loop
                _ = ReceiveLoopAsync(_cts.Token);
            }
            catch (Exception ex)
            {
                lock (_incomingLock) { _incomingMessages.Enqueue($"__ERROR__{ex.Message}"); }
            }
            finally
            {
                _nativeConnecting = false;
            }
        }

        private async Task ReceiveLoopAsync(CancellationToken ct)
        {
            var buffer = new byte[8192];
            var sb = new StringBuilder();

            try
            {
                while (_nativeWs.State == WebSocketState.Open && !ct.IsCancellationRequested)
                {
                    sb.Clear();
                    WebSocketReceiveResult result;
                    do
                    {
                        result = await _nativeWs.ReceiveAsync(new ArraySegment<byte>(buffer), ct);
                        if (result.MessageType == WebSocketMessageType.Close)
                        {
                            lock (_incomingLock) { _incomingMessages.Enqueue("__CLOSE__"); }
                            return;
                        }
                        sb.Append(Encoding.UTF8.GetString(buffer, 0, result.Count));
                    }
                    while (!result.EndOfMessage);

                    string msg = sb.ToString();
                    lock (_incomingLock) { _incomingMessages.Enqueue(msg); }
                }
            }
            catch (OperationCanceledException) { /* normal shutdown */ }
            catch (Exception ex)
            {
                lock (_incomingLock) { _incomingMessages.Enqueue($"__ERROR__{ex.Message}"); }
            }
            finally
            {
                lock (_incomingLock) { _incomingMessages.Enqueue("__CLOSE__"); }
            }
        }

        private async void SendNative(string message)
        {
            if (_nativeWs == null || _nativeWs.State != WebSocketState.Open)
            {
                Debug.LogWarning("[Network] Cannot send — not connected.");
                return;
            }
            try
            {
                byte[] bytes = Encoding.UTF8.GetBytes(message);
                await _nativeWs.SendAsync(new ArraySegment<byte>(bytes), WebSocketMessageType.Text, true, _cts?.Token ?? CancellationToken.None);
            }
            catch (Exception ex)
            {
                Debug.LogError($"[Network] Send error: {ex.Message}");
            }
        }
#endif

        // -----------------------------------------------------------------------
        // Game API
        // -----------------------------------------------------------------------

        private string GetOrCreatePlayerId()
        {
            string id = PlayerPrefs.GetString("PlayerSessionId", "");
            if (string.IsNullOrEmpty(id))
            {
                id = System.Guid.NewGuid().ToString();
                PlayerPrefs.SetString("PlayerSessionId", id);
                PlayerPrefs.Save();
            }
            return id;
        }

        public void HostGame(string roomName)
        {
            IsHost = true;
            string playerId = GetOrCreatePlayerId();
            Send(NetSerializer.Serialize("create_room", new CreateRoomMsg { isPublic = true, roomName = roomName, playerId = playerId }));
        }

        public void HostPrivateGame()
        {
            IsHost = true;
            string playerId = GetOrCreatePlayerId();
            Send(NetSerializer.Serialize("create_room", new CreateRoomMsg { isPublic = false, roomName = "", playerId = playerId }));
        }

        public void RequestPublicRooms()
        {
            Send(NetSerializer.Serialize("list_rooms", new { }));
        }

        public void JoinGame(string code)
        {
            IsHost = false;
            RoomCode = code.ToUpper();
            Send(NetSerializer.Serialize("join_room", new RoomCreated { roomCode = RoomCode }));
        }

        public void SendUnitPlaced(string unitId, string unitClass, int q, int r)
        {
            var msg = new UnitPlacedMsg { unitId = unitId, unitClass = unitClass, tileQ = q, tileR = r };
            Send(NetSerializer.Serialize("unit_placed", msg));
        }

        public void SendUnitMoved(string unitId, int fromQ, int fromR, int toQ, int toR)
        {
            var msg = new UnitMovedMsg { unitId = unitId, fromQ = fromQ, fromR = fromR, toQ = toQ, toR = toR };
            Send(NetSerializer.Serialize("unit_moved", msg));
        }

        public void SendUnitAttacked(string attackerId, string defenderId, bool useAbility, List<TargetResult> targets)
        {
            var msg = new UnitAttackedMsg
            {
                attackerId = attackerId,
                defenderId = defenderId,
                useAbility = useAbility,
                targets = targets ?? new List<TargetResult>()
            };
            Send(NetSerializer.Serialize("unit_attacked", msg));
        }

        public void SendTurnEnded(int turnNumber)
        {
            var msg = new TurnEndedMsg { turnNumber = turnNumber };
            Send(NetSerializer.Serialize("end_turn", msg));
        }

        private void Send(string message)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            WebSocket_Send(message);
#else
            Debug.Log($"[Network] Send: {message}");
            SendNative(message);
#endif
        }

        // -----------------------------------------------------------------------
        // WebGL callbacks (called from JavaScript via SendMessage)
        // -----------------------------------------------------------------------
        public void OnWebSocketOpen(string _)
        {
            Debug.Log("[Network] Connected!");
            IsConnected = true;
        }

        public void OnWebSocketMessage(string message)
        {
            Debug.Log($"[Network] Received: {message}");
            OnMessageReceived?.Invoke(message);
            ProcessMessage(message);
        }

        public void OnWebSocketClose(string _)
        {
            Debug.Log("[Network] Disconnected");
            IsConnected = false;
            OnDisconnected?.Invoke();
        }

        public void OnWebSocketError(string error)
        {
            Debug.LogError($"[Network] Error: {error}");
            OnError?.Invoke(error);
        }

        // -----------------------------------------------------------------------
        // Message processing (shared between WebGL and native)
        // -----------------------------------------------------------------------
        private void ProcessMessage(string json)
        {
            try
            {
                var msg = NetSerializer.Deserialize(json);
                switch (msg.type)
                {
                    case "room_created":
                        var rc = NetSerializer.DeserializeData<RoomCreated>(msg);
                        RoomCode = rc.roomCode;
                        PlayerNumber = 1;
                        Debug.Log($"[NetworkManager] Received room_created: {rc.roomCode}. Invoking OnRoomCreated delegate.");
                        OnRoomCreated?.Invoke(rc.roomCode);
                        break;

                    case "game_start":
                        var gs = NetSerializer.DeserializeData<GameStart>(msg);
                        PlayerNumber = gs.yourPlayer;
                        Debug.Log($"[NetworkManager] Received game_start: playerNumber={gs.yourPlayer}. Invoking OnGameStarted delegate.");
                        OnGameStarted?.Invoke(gs.yourPlayer);
                        break;

                    case "unit_placed":
                        var up = NetSerializer.DeserializeData<UnitPlacedMsg>(msg);
                        OnUnitPlaced?.Invoke(up);
                        break;

                    case "unit_moved":
                        var um = NetSerializer.DeserializeData<UnitMovedMsg>(msg);
                        OnUnitMoved?.Invoke(um);
                        break;

                    case "unit_attacked":
                        var ua = NetSerializer.DeserializeData<UnitAttackedMsg>(msg);
                        OnUnitAttacked?.Invoke(ua);
                        break;

                    case "end_turn":
                        OnOpponentTurnEnded?.Invoke();
                        break;

                    case "room_list":
                        var rl = NetSerializer.DeserializeData<RoomListResponse>(msg);
                        OnRoomListReceived?.Invoke(rl.rooms);
                        break;

                    case "error":
                        string errStr = msg.data;
                        try
                        {
                            var errObj = NetSerializer.DeserializeData<ErrorMessageMsg>(msg);
                            if (errObj != null && !string.IsNullOrEmpty(errObj.message))
                                errStr = errObj.message;
                        }
                        catch { }
                        OnError?.Invoke(errStr);
                        break;
                }
            }
            catch (Exception e)
            {
                Debug.LogError($"[Network] Parse error: {e.Message}");
            }
        }
    }
}
