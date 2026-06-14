using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using TacticalFormation.Grid;
using TacticalFormation.Core;
using TacticalFormation.Data;

#if UNITY_WEBGL && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif

namespace TacticalFormation.Network
{
    /// <summary>
    /// Network manager for WebSocket multiplayer.
    /// Uses JavaScript interop on WebGL, native WebSockets otherwise.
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
            // Try to load config.json dynamically from StreamingAssets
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
                            Debug.Log($"[NetworkManager] Dynamically loaded serverUrl from config.json: {serverUrl}");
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
                        // Fallback for play.unity.com or itch.io hosting
                        serverUrl = "wss://tactical-formation.duckdns.org/ws";
                    }
                    Debug.Log($"[NetworkManager] Dynamically set fallback serverUrl to: {serverUrl}");
                }
            }
            catch (System.Exception ex)
            {
                Debug.LogError($"[NetworkManager] Failed to parse absoluteURL: {ex.Message}");
            }
#else
            yield break;
#endif
        }

        public void Connect()
        {
            Debug.Log($"[Network] Connecting to {serverUrl}...");
#if UNITY_WEBGL && !UNITY_EDITOR
            WebSocket_Connect(serverUrl);
#else
            // For Editor testing, simulate connection
            IsConnected = true;
            Debug.Log("[Network] Editor mode: simulated connection");
#endif
        }

        public void Disconnect()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            WebSocket_Close();
#endif
            IsConnected = false;
            OnDisconnected?.Invoke();
        }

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
#endif
        }

        // Called from JavaScript via SendMessage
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
                            {
                                errStr = errObj.message;
                            }
                        }
                        catch {}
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
