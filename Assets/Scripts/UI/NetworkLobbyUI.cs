using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TacticalFormation.Core;
using TacticalFormation.Network;

namespace TacticalFormation.UI
{
    /// <summary>
    /// Redesigned multiplayer lobby with two sections:
    /// - Top: Public games browser (search + scrollable list)
    /// - Bottom: Private games (host with code / join by code)
    /// </summary>
    public class NetworkLobbyUI : MonoBehaviour
    {
        private GameObject panel;
        private Text statusText;
        private Text roomCodeDisplay;
        private InputField codeInputField;
        private Transform publicGamesContainer;
        private GameObject publicGamesList;
        private GameObject waitingSection;
        private GameObject privateHostCodeBox;
        private string currentRoomCode = "";
        private InputField roomNameInputField;

        // Cached room list sorted by criteria
        private List<RoomInfo> cachedRooms = new List<RoomInfo>();

        public void Initialize(Transform parent)
        {
            BuildPanel(parent);
            panel.SetActive(false);
        }

        private void BuildPanel(Transform parent)
        {
            panel = new GameObject("NetworkLobbyPanel");
            panel.transform.SetParent(parent, false);
            var rt = panel.AddComponent<RectTransform>();
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.sizeDelta = Vector2.zero;

            // Dark translucent full-screen overlay
            var bg = panel.AddComponent<Image>();
            bg.color = new Color(0.04f, 0.02f, 0.12f, 0.98f);

            // ── Main content layout (full height, top-to-bottom) ──────────────
            var content = new GameObject("Content");
            content.transform.SetParent(panel.transform, false);
            var cRt = content.AddComponent<RectTransform>();
            cRt.anchorMin = new Vector2(0.03f, 0.02f);
            cRt.anchorMax = new Vector2(0.97f, 0.98f);
            cRt.sizeDelta = Vector2.zero;
            var vl = content.AddComponent<VerticalLayoutGroup>();
            vl.childAlignment = TextAnchor.UpperCenter;
            vl.spacing = 12f;
            vl.childControlWidth = true;
            vl.childControlHeight = false;
            vl.padding = new RectOffset(8, 8, 8, 8);

            // Header
            MainMenuUI.CreateLabel(content.transform, "🌐  ONLINE MULTIPLAYER", 30,
                new Color(0.3f, 0.85f, 0.55f), 46f);

            BuildHR(content.transform, new Color(0.3f, 0.2f, 0.6f, 0.6f));

            statusText = MainMenuUI.CreateLabel(content.transform, "Choose an option:", 17,
                new Color(0.6f, 0.6f, 0.75f), 22f);

            // ══════════════════════════════════════════════════════════════════
            // TOP SECTION: PUBLIC GAMES
            // ══════════════════════════════════════════════════════════════════
            var publicSection = new GameObject("PublicSection");
            publicSection.transform.SetParent(content.transform, false);
            var psRt = publicSection.AddComponent<RectTransform>();
            psRt.sizeDelta = new Vector2(0, 400f);
            var psVl = publicSection.AddComponent<VerticalLayoutGroup>();
            psVl.childAlignment = TextAnchor.UpperCenter;
            psVl.spacing = 8f;
            psVl.childControlWidth = true;
            psVl.childControlHeight = false;
            psVl.padding = new RectOffset(0, 0, 0, 0);

            // Section header row: label on left, controls on right
            var pubHeaderRow = new GameObject("PubHeaderRow");
            pubHeaderRow.transform.SetParent(publicSection.transform, false);
            var phrRt = pubHeaderRow.AddComponent<RectTransform>();
            phrRt.sizeDelta = new Vector2(0, 40f);
            var phrHl = pubHeaderRow.AddComponent<HorizontalLayoutGroup>();
            phrHl.childAlignment = TextAnchor.MiddleLeft;
            phrHl.spacing = 0f;
            phrHl.childControlHeight = true;
            phrHl.childControlWidth = false;
            phrHl.childForceExpandWidth = false;

            var pubSectionLabel = MainMenuUI.CreateLabel(pubHeaderRow.transform, "🔍  PUBLIC GAMES", 22,
                new Color(0.5f, 0.75f, 1.0f), 38f);
            pubSectionLabel.alignment = TextAnchor.MiddleLeft;
            pubSectionLabel.GetComponent<RectTransform>().sizeDelta = new Vector2(260f, 38f);

            // Room Name input + Buttons — all in one horizontal control row
            var controlRow = new GameObject("ControlRow");
            controlRow.transform.SetParent(publicSection.transform, false);
            var crRt = controlRow.AddComponent<RectTransform>();
            crRt.sizeDelta = new Vector2(0, 52f);
            var crHl = controlRow.AddComponent<HorizontalLayoutGroup>();
            crHl.childAlignment = TextAnchor.MiddleCenter;
            crHl.spacing = 10f;
            crHl.childControlHeight = true;
            crHl.childControlWidth = false;
            crHl.childForceExpandWidth = false;
            crHl.padding = new RectOffset(0, 0, 0, 0);

            // "Room:" label
            var nameLabel = MainMenuUI.CreateLabel(controlRow.transform, "Room:", 17,
                new Color(0.75f, 0.75f, 0.9f), 44f);
            nameLabel.alignment = TextAnchor.MiddleRight;
            nameLabel.GetComponent<RectTransform>().sizeDelta = new Vector2(60f, 44f);

            // Room name input (wide)
            roomNameInputField = BuildRoomNameInput(controlRow.transform);

            // Host public button (beside right of the Room textbox)
            var hostPublicBtn = MainMenuUI.CreateMenuButton(controlRow.transform, "🏠 Host Public",
                new Color(0.12f, 0.48f, 0.28f), new Color(0.22f, 0.68f, 0.42f), OnHostPublicClicked);
            hostPublicBtn.GetComponent<RectTransform>().sizeDelta = new Vector2(155f, 50f);
            var hostPublicTxt = hostPublicBtn.GetComponentInChildren<Text>();
            if (hostPublicTxt != null) hostPublicTxt.fontSize = 18;

            // Search button (beside right of the Host Public button)
            var searchBtn = MainMenuUI.CreateMenuButton(controlRow.transform, "🔍 Search",
                new Color(0.14f, 0.34f, 0.62f), new Color(0.22f, 0.52f, 0.88f), OnSearchClicked);
            searchBtn.GetComponent<RectTransform>().sizeDelta = new Vector2(130f, 50f);
            var searchTxt = searchBtn.GetComponentInChildren<Text>();
            if (searchTxt != null) searchTxt.fontSize = 18;

            // Scrollable games list container (uses remaining height)
            var scrollFrame = new GameObject("ScrollFrame");
            scrollFrame.transform.SetParent(publicSection.transform, false);
            var sfRt = scrollFrame.AddComponent<RectTransform>();
            sfRt.sizeDelta = new Vector2(0, 285f);

            var scrollRect = scrollFrame.AddComponent<ScrollRect>();
            scrollRect.horizontal = false;
            scrollRect.vertical = true;
            scrollRect.movementType = ScrollRect.MovementType.Clamped;

            // Scrollbar
            var scrollBar = new GameObject("Scrollbar");
            scrollBar.transform.SetParent(scrollFrame.transform, false);
            var sbRt = scrollBar.AddComponent<RectTransform>();
            sbRt.anchorMin = new Vector2(1, 0); sbRt.anchorMax = new Vector2(1, 1);
            sbRt.sizeDelta = new Vector2(12, 0);
            var sbImg = scrollBar.AddComponent<Image>();
            sbImg.color = new Color(0.15f, 0.15f, 0.25f);
            var sbSlider = scrollBar.AddComponent<Scrollbar>();
            sbSlider.direction = Scrollbar.Direction.BottomToTop;

            // Viewport
            var viewport = new GameObject("Viewport");
            viewport.transform.SetParent(scrollFrame.transform, false);
            var vpRt = viewport.AddComponent<RectTransform>();
            vpRt.anchorMin = Vector2.zero; vpRt.anchorMax = new Vector2(0.97f, 1);
            vpRt.sizeDelta = Vector2.zero;
            var vpMask = viewport.AddComponent<Mask>();
            var vpImg = viewport.AddComponent<Image>();
            vpImg.color = new Color(0.06f, 0.05f, 0.15f);

            scrollRect.viewport = vpRt;
            scrollRect.horizontalScrollbar = sbSlider;

            // Content inside viewport
            publicGamesList = new GameObject("GamesList");
            publicGamesList.transform.SetParent(viewport.transform, false);
            var glRt = publicGamesList.AddComponent<RectTransform>();
            glRt.anchorMin = new Vector2(0, 1); glRt.anchorMax = new Vector2(1, 1);
            glRt.sizeDelta = new Vector2(0, 0);
            glRt.pivot = new Vector2(0, 1);
            glRt.anchoredPosition = Vector2.zero;
            var glVl = publicGamesList.AddComponent<VerticalLayoutGroup>();
            glVl.childAlignment = TextAnchor.UpperCenter;
            glVl.spacing = 6f;
            glVl.childControlWidth = true;
            glVl.childControlHeight = false;
            var glFitter = publicGamesList.AddComponent<ContentSizeFitter>();
            glFitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            scrollRect.content = glRt;

            // Empty state label
            publicGamesContainer = publicGamesList.transform;
            MainMenuUI.CreateLabel(publicGamesContainer, "Enter a room name above, then press Search or Host Public",
                16, new Color(0.55f, 0.55f, 0.7f), 36f);

            // ══════════════════════════════════════════════════════════════════
            // BOTTOM SECTION: PRIVATE GAME (2-column layout)
            // ══════════════════════════════════════════════════════════════════
            BuildHR(content.transform, new Color(0.25f, 0.18f, 0.45f, 0.4f));

            MainMenuUI.CreateLabel(content.transform, "🔒  PRIVATE GAME", 20,
                new Color(0.7f, 0.55f, 0.95f), 30f);

            // Two-column row: Host Private LEFT | Join by Code RIGHT
            var privateRow = new GameObject("PrivateRow");
            privateRow.transform.SetParent(content.transform, false);
            var prRowRt = privateRow.AddComponent<RectTransform>();
            prRowRt.sizeDelta = new Vector2(0, 130f);
            var prRowHl = privateRow.AddComponent<HorizontalLayoutGroup>();
            prRowHl.childAlignment = TextAnchor.MiddleCenter;
            prRowHl.spacing = 20f;
            prRowHl.childControlHeight = true;
            prRowHl.childControlWidth = false;

            // LEFT: Host Private column
            var hostCol = new GameObject("HostCol");
            hostCol.transform.SetParent(privateRow.transform, false);
            hostCol.AddComponent<RectTransform>().sizeDelta = new Vector2(340f, 0f);
            var hcVl = hostCol.AddComponent<VerticalLayoutGroup>();
            hcVl.childAlignment = TextAnchor.UpperCenter;
            hcVl.spacing = 8f;
            hcVl.childControlWidth = true;
            hcVl.childControlHeight = false;

            var hostBtn = MainMenuUI.CreateMenuButton(hostCol.transform, "🏠  Host Private Game",
                new Color(0.28f, 0.18f, 0.55f), new Color(0.45f, 0.3f, 0.82f), OnHostPrivateClicked);
            hostBtn.GetComponent<RectTransform>().sizeDelta = new Vector2(0, 55f);

            // Code display box (hidden until button is clicked)
            privateHostCodeBox = new GameObject("HostCodeBox");
            privateHostCodeBox.transform.SetParent(hostCol.transform, false);
            privateHostCodeBox.SetActive(false);
            privateHostCodeBox.AddComponent<RectTransform>().sizeDelta = new Vector2(0, 55f);
            var hcbHl = privateHostCodeBox.AddComponent<HorizontalLayoutGroup>();
            hcbHl.childAlignment = TextAnchor.MiddleCenter;
            hcbHl.spacing = 10f;
            hcbHl.childControlHeight = true;
            hcbHl.childControlWidth = false;
            hcbHl.childForceExpandWidth = false;

            // Share label on the left
            var shareLabel = MainMenuUI.CreateLabel(privateHostCodeBox.transform, "Share code:", 16,
                new Color(0.6f, 0.6f, 0.75f), 48f);
            shareLabel.GetComponent<RectTransform>().sizeDelta = new Vector2(100f, 48f);
            shareLabel.alignment = TextAnchor.MiddleRight;

            // 6-digit code textbox on the right
            var codeBox = new GameObject("CodeBg");
            codeBox.transform.SetParent(privateHostCodeBox.transform, false);
            codeBox.AddComponent<RectTransform>().sizeDelta = new Vector2(160f, 48f);
            codeBox.AddComponent<Image>().color = new Color(0.08f, 0.08f, 0.2f);
            roomCodeDisplay = MainMenuUI.CreateLabel(codeBox.transform, "------", 30,
                new Color(0.2f, 0.95f, 0.5f), 44f);
            roomCodeDisplay.fontStyle = FontStyle.Bold;
            var rdRt = roomCodeDisplay.GetComponent<RectTransform>();
            rdRt.anchorMin = Vector2.zero; rdRt.anchorMax = Vector2.one;
            rdRt.sizeDelta = Vector2.zero;

            // RIGHT: Join by Code column
            var joinCol = new GameObject("JoinCol");
            joinCol.transform.SetParent(privateRow.transform, false);
            joinCol.AddComponent<RectTransform>().sizeDelta = new Vector2(340f, 0f);
            var jcVl = joinCol.AddComponent<VerticalLayoutGroup>();
            jcVl.childAlignment = TextAnchor.UpperCenter;
            jcVl.spacing = 8f;
            jcVl.childControlWidth = true;
            jcVl.childControlHeight = false;

            var joinLabel2 = MainMenuUI.CreateLabel(joinCol.transform, "Join by Code:", 17,
                new Color(0.75f, 0.75f, 0.9f), 26f);
            joinLabel2.alignment = TextAnchor.MiddleCenter;

            var joinRow = new GameObject("JoinRow");
            joinRow.transform.SetParent(joinCol.transform, false);
            joinRow.AddComponent<RectTransform>().sizeDelta = new Vector2(0, 55f);
            var jrHl = joinRow.AddComponent<HorizontalLayoutGroup>();
            jrHl.childAlignment = TextAnchor.MiddleCenter;
            jrHl.spacing = 10f;
            jrHl.childControlHeight = true;
            jrHl.childControlWidth = false;

            codeInputField = BuildCodeInput(joinRow.transform);

            var joinBtn = MainMenuUI.CreateMenuButton(joinRow.transform, "Join",
                new Color(0.14f, 0.48f, 0.28f), new Color(0.22f, 0.68f, 0.42f), OnJoinClicked);
            joinBtn.GetComponent<RectTransform>().sizeDelta = new Vector2(100f, 50f);

            // ── Waiting Section (hidden initially) ────────────────────────────
            waitingSection = BuildWaitingSection(content.transform);
            waitingSection.SetActive(false);

            // Back button
            BuildHR(content.transform, new Color(0.3f, 0.2f, 0.5f, 0.35f));
            MainMenuUI.CreateMenuButton(content.transform, "← Back to Menu",
                new Color(0.38f, 0.18f, 0.22f), new Color(0.58f, 0.28f, 0.32f), Hide);
        }

        // ── Waiting Section ──────────────────────────────────────────────────
        private GameObject BuildWaitingSection(Transform parent)
        {
            var ws = new GameObject("WaitingSection");
            ws.transform.SetParent(parent, false);
            var wsRt = ws.AddComponent<RectTransform>();
            wsRt.sizeDelta = new Vector2(0, 160f);
            var wsVl = ws.AddComponent<VerticalLayoutGroup>();
            wsVl.childAlignment = TextAnchor.MiddleCenter;
            wsVl.spacing = 8f;
            wsVl.childControlWidth = true;
            wsVl.childControlHeight = false;

            MainMenuUI.CreateLabel(ws.transform, "Room Created! Share this code with your friend:", 16,
                new Color(0.7f, 0.7f, 0.85f), 26f);

            // Giant code display
            var codeBox = new GameObject("CodeBox");
            codeBox.transform.SetParent(ws.transform, false);
            var codeBoxRt = codeBox.AddComponent<RectTransform>();
            codeBoxRt.sizeDelta = new Vector2(0, 80f);
            var codeBoxImg = codeBox.AddComponent<Image>();
            codeBoxImg.color = new Color(0.06f, 0.06f, 0.18f);

            // We reuse roomCodeDisplay — update its parent later if needed
            // For now just a label
            var bigCode = MainMenuUI.CreateLabel(codeBox.transform, "------", 52,
                new Color(0.2f, 0.95f, 0.5f), 70f);
            bigCode.fontStyle = FontStyle.Bold;
            var codeDisplayRt = bigCode.GetComponent<RectTransform>();
            codeDisplayRt.anchorMin = Vector2.zero;
            codeDisplayRt.anchorMax = Vector2.one;
            codeDisplayRt.sizeDelta = Vector2.zero;
            codeDisplayRt.anchoredPosition = Vector2.zero;

            MainMenuUI.CreateLabel(ws.transform, "  Waiting for opponent to join...", 15,
                new Color(0.85f, 0.75f, 0.3f), 26f);

            return ws;
        }

        // ── Code InputField ───────────────────────────────────────────────────
        private InputField BuildCodeInput(Transform parent)
        {
            var inputGo = new GameObject("CodeInput");
            inputGo.transform.SetParent(parent, false);
            var rt = inputGo.AddComponent<RectTransform>();
            rt.sizeDelta = new Vector2(180f, 48f);
            var inputBg = inputGo.AddComponent<Image>();
            inputBg.color = new Color(0.10f, 0.10f, 0.22f);

            var inputField = inputGo.AddComponent<InputField>();
            inputField.characterLimit = 6;

            // Text
            var txtGo = new GameObject("Text");
            txtGo.transform.SetParent(inputGo.transform, false);
            var txtRt = txtGo.AddComponent<RectTransform>();
            txtRt.anchorMin = Vector2.zero; txtRt.anchorMax = Vector2.one;
            txtRt.offsetMin = new Vector2(12, 4); txtRt.offsetMax = new Vector2(-12, -4);
            var txt = txtGo.AddComponent<Text>();
            txt.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            txt.fontSize = 26;
            txt.color = new Color(0.2f, 0.95f, 0.5f);
            txt.alignment = TextAnchor.MiddleCenter;
            inputField.textComponent = txt;

            // Placeholder
            var phGo = new GameObject("Placeholder");
            phGo.transform.SetParent(inputGo.transform, false);
            var phRt = phGo.AddComponent<RectTransform>();
            phRt.anchorMin = Vector2.zero; phRt.anchorMax = Vector2.one;
            phRt.offsetMin = new Vector2(12, 4); phRt.offsetMax = new Vector2(-12, -4);
            var ph = phGo.AddComponent<Text>();
            ph.text = "ABC123";
            ph.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            ph.fontSize = 26;
            ph.color = new Color(0.3f, 0.3f, 0.42f);
            ph.alignment = TextAnchor.MiddleCenter;
            ph.fontStyle = FontStyle.Italic;
            inputField.placeholder = ph;

            return inputField;
        }

        private InputField BuildRoomNameInput(Transform parent)
        {
            var inputGo = new GameObject("RoomNameInput");
            inputGo.transform.SetParent(parent, false);
            var rt = inputGo.AddComponent<RectTransform>();
            rt.sizeDelta = new Vector2(300f, 48f);
            var inputBg = inputGo.AddComponent<Image>();
            inputBg.color = new Color(0.10f, 0.10f, 0.22f);

            var inputField = inputGo.AddComponent<InputField>();
            inputField.characterLimit = 20;

            var txtGo = new GameObject("Text");
            txtGo.transform.SetParent(inputGo.transform, false);
            var txtRt = txtGo.AddComponent<RectTransform>();
            txtRt.anchorMin = Vector2.zero; txtRt.anchorMax = Vector2.one;
            txtRt.offsetMin = new Vector2(12, 4); txtRt.offsetMax = new Vector2(-12, -4);
            var txt = txtGo.AddComponent<Text>();
            txt.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            txt.fontSize = 22;
            txt.color = Color.white;
            txt.alignment = TextAnchor.MiddleLeft;
            inputField.textComponent = txt;

            var phGo = new GameObject("Placeholder");
            phGo.transform.SetParent(inputGo.transform, false);
            var phRt = phGo.AddComponent<RectTransform>();
            phRt.anchorMin = Vector2.zero; phRt.anchorMax = Vector2.one;
            phRt.offsetMin = new Vector2(12, 4); phRt.offsetMax = new Vector2(-12, -4);
            var ph = phGo.AddComponent<Text>();
            ph.text = "Enter room name...";
            ph.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            ph.fontSize = 22;
            ph.color = new Color(0.4f, 0.4f, 0.52f);
            ph.alignment = TextAnchor.MiddleLeft;
            ph.fontStyle = FontStyle.Italic;
            inputField.placeholder = ph;

            return inputField;
        }

        private void BuildHR(Transform parent, Color color)
        {
            var hr = new GameObject("HR");
            hr.transform.SetParent(parent, false);
            var rt = hr.AddComponent<RectTransform>();
            rt.sizeDelta = new Vector2(0, 2f);
            var le = hr.AddComponent<LayoutElement>();
            le.minHeight = 2f; le.preferredHeight = 2f;
            hr.AddComponent<Image>().color = color;
        }

        // ── Populate Public Games List ────────────────────────────────────────
        private void PopulateGamesList(List<RoomInfo> rooms)
        {
            // Clear existing
            foreach (Transform child in publicGamesContainer)
                Destroy(child.gameObject);

            cachedRooms = rooms;

            // Sort: latency descending, then created date descending
            cachedRooms.Sort((a, b) =>
            {
                int latencyCompare = b.latency.CompareTo(a.latency); // descending
                if (latencyCompare != 0) return latencyCompare;

                // Parse dates for fallback sort
                if (System.DateTime.TryParse(a.createdAt, out var da) &&
                    System.DateTime.TryParse(b.createdAt, out var db))
                {
                    return db.CompareTo(da); // descending
                }
                return 0;
            });

            if (cachedRooms.Count == 0)
            {
                MainMenuUI.CreateLabel(publicGamesContainer, "No public games found. Try again later.",
                    18, new Color(0.55f, 0.55f, 0.7f), 36f);
                return;
            }

            foreach (var room in cachedRooms)
            {
                BuildRoomRow(publicGamesContainer, room);
            }
        }

        private void BuildRoomRow(Transform parent, RoomInfo room)
        {
            var row = new GameObject("RoomRow_" + room.roomCode);
            row.transform.SetParent(parent, false);
            var rowRt = row.AddComponent<RectTransform>();
            rowRt.sizeDelta = new Vector2(0, 72f);

            var rowHl = row.AddComponent<HorizontalLayoutGroup>();
            rowHl.childAlignment = TextAnchor.MiddleCenter;
            rowHl.spacing = 10f;
            rowHl.childControlHeight = true;
            rowHl.childControlWidth = false;
            rowHl.padding = new RectOffset(12, 12, 10, 10);

            // Background
            var rowBg = row.AddComponent<Image>();
            rowBg.color = new Color(0.12f, 0.12f, 0.25f);

            // Room code
            var codeLabel = MainMenuUI.CreateLabel(row.transform, room.roomCode.ToUpper(), 26,
                new Color(0.3f, 0.9f, 0.6f), 50f);
            codeLabel.fontStyle = FontStyle.Bold;
            var codeRt = codeLabel.GetComponent<RectTransform>();
            codeRt.sizeDelta = new Vector2(120f, 50f);

            // Room name
            string nameText = string.IsNullOrEmpty(room.roomName) ? "Public Game" : room.roomName;
            var nameLabel = MainMenuUI.CreateLabel(row.transform, nameText, 22,
                Color.white, 50f);
            var nameRt = nameLabel.GetComponent<RectTransform>();
            nameRt.sizeDelta = new Vector2(200f, 50f);

            // Latency
            var latencyLabel = MainMenuUI.CreateLabel(row.transform, $"{room.latency}ms", 22,
                new Color(0.7f, 0.7f, 0.85f), 50f);
            var latRt = latencyLabel.GetComponent<RectTransform>();
            latRt.sizeDelta = new Vector2(90f, 50f);

            // Created time
            var timeLabel = MainMenuUI.CreateLabel(row.transform, FormatTime(room.createdAt), 20,
                new Color(0.55f, 0.55f, 0.7f), 50f);
            var timeRt = timeLabel.GetComponent<RectTransform>();
            timeRt.sizeDelta = new Vector2(150f, 50f);

            // Join button
            var joinBtn = MainMenuUI.CreateMenuButton(row.transform, "Join",
                new Color(0.14f, 0.34f, 0.62f), new Color(0.22f, 0.52f, 0.88f),
                () => OnJoinPublicRoom(room.roomCode));
            var joinBtnRt = joinBtn.GetComponent<RectTransform>();
            joinBtnRt.sizeDelta = new Vector2(95f, 48f);
            var joinTxt = joinBtn.GetComponentInChildren<Text>();
            if (joinTxt != null) joinTxt.fontSize = 24;

            // If it's our own hosted room, disable the join button
            bool isOwnRoom = !string.IsNullOrEmpty(currentRoomCode) && room.roomCode.Equals(currentRoomCode, System.StringComparison.OrdinalIgnoreCase);
            if (isOwnRoom)
            {
                var btn = joinBtn.GetComponent<Button>();
                if (btn != null) btn.interactable = false;
                var img = joinBtn.GetComponent<Image>();
                if (img != null) img.color = new Color(0.35f, 0.35f, 0.35f); // greyed out
            }
        }

        private string FormatTime(string createdAt)
        {
            if (string.IsNullOrEmpty(createdAt)) return "--";
            if (System.DateTime.TryParse(createdAt, out var dt))
            {
                var ago = System.DateTime.UtcNow - dt;
                if (ago.TotalMinutes < 1) return "Just now";
                if (ago.TotalMinutes < 60) return $"{(int)ago.TotalMinutes}m ago";
                if (ago.TotalHours < 24) return $"{(int)ago.TotalHours}h ago";
                return $"{(int)ago.TotalDays}d ago";
            }
            return createdAt;
        }

        // ── Callbacks ─────────────────────────────────────────────────────────
        private void OnSearchClicked()
        {
            var net = NetworkManager.Instance;
            if (net == null || !net.IsConnected)
            {
                ShowStatus("Connecting to server...", new Color(0.8f, 0.8f, 0.3f));
                net = EnsureConnected(() =>
                {
                    ShowStatus("Searching for public games...", new Color(0.5f, 0.75f, 1.0f));
                    net.RequestPublicRooms();
                });
                return;
            }

            ShowStatus("Searching for public games...", new Color(0.5f, 0.75f, 1.0f));
            net.RequestPublicRooms();
        }

        private void OnHostPrivateClicked()
        {
            // Show the code box
            if (privateHostCodeBox != null)
                privateHostCodeBox.SetActive(true);

            var net = NetworkManager.Instance;
            if (net == null) return;

            net.OnRoomCreated = (code) =>
            {
                Debug.Log($"[NetworkLobbyUI] OnRoomCreated (Private): {code}");
                currentRoomCode = code;
                if (roomCodeDisplay != null)
                    roomCodeDisplay.text = code.ToUpperInvariant();

                ShowStatus("Private room ready! Share the code.", new Color(0.3f, 0.95f, 0.5f));
            };

            net.OnGameStarted = (playerNum) =>
            {
                Debug.Log($"[NetworkLobbyUI] OnGameStarted (Private). playerNum: {playerNum}");
                GamePhaseManager.Instance.IsPlayerOne = true;
                GamePhaseManager.Instance.SetGameMode(GameMode.VsNetwork);
                GamePhaseManager.Instance.StartPlacement();
                panel.SetActive(false);
            };

            net.OnError = (err) => ShowStatus($"Error: {err}", new Color(0.95f, 0.3f, 0.3f));

            if (!net.IsConnected)
            {
                ShowStatus("Connecting to server...", new Color(0.8f, 0.8f, 0.3f));
                EnsureConnected(() =>
                {
                    net.HostPrivateGame();
                });
                return;
            }

            ShowStatus("Creating private room...", new Color(0.7f, 0.55f, 0.95f));
            Invoke(nameof(DoHostPrivate), 0.3f);
        }

        private void DoHostPrivate()
        {
            NetworkManager.Instance?.HostPrivateGame();
        }

        private void OnHostPublicClicked()
        {
            if (roomNameInputField == null || string.IsNullOrEmpty(roomNameInputField.text.Trim()))
            {
                ShowStatus("Please enter a room name first!", new Color(0.95f, 0.3f, 0.3f));
                return;
            }

            string roomName = roomNameInputField.text.Trim();
            // Client-side quick check: if a public room with this name is already in cachedRooms, reject immediately
            if (cachedRooms != null && cachedRooms.Exists(r => r.isPublic && r.roomName.Equals(roomName, System.StringComparison.OrdinalIgnoreCase)))
            {
                ShowStatus($"Error: A public room named '{roomName}' already exists!", new Color(0.95f, 0.3f, 0.3f));
                return;
            }

            var net = NetworkManager.Instance;
            if (net == null) return;

            net.OnRoomCreated = (code) =>
            {
                Debug.Log($"[NetworkLobbyUI] OnRoomCreated (Public): {code}");
                currentRoomCode = code;
                ShowStatus("Connected to Server. Waiting for Opponent....", new Color(0.3f, 0.95f, 0.5f));
                net.RequestPublicRooms(); // Request rooms so the host sees their own room in the list
            };

            net.OnGameStarted = (playerNum) =>
            {
                Debug.Log($"[NetworkLobbyUI] OnGameStarted (Public). playerNum: {playerNum}");
                GamePhaseManager.Instance.IsPlayerOne = true;
                GamePhaseManager.Instance.SetGameMode(GameMode.VsNetwork);
                GamePhaseManager.Instance.StartPlacement();
                if (panel != null)
                {
                    Debug.Log($"[NetworkLobbyUI] Hiding panel '{panel.name}'. Current activeState: {panel.activeSelf}");
                    panel.SetActive(false);
                    Debug.Log($"[NetworkLobbyUI] Panel '{panel.name}' activeState after SetActive(false): {panel.activeSelf}");
                }
                else
                {
                    Debug.LogError("[NetworkLobbyUI] panel is null in OnGameStarted!");
                }
            };

            net.OnError = (err) => ShowStatus($"Error: {err}", new Color(0.95f, 0.3f, 0.3f));

            if (!net.IsConnected)
            {
                ShowStatus("Connecting to server...", new Color(0.8f, 0.8f, 0.3f));
                EnsureConnected(() =>
                {
                    ShowStatus("Connected to Server. Waiting for Opponent....", new Color(0.3f, 0.95f, 0.5f));
                    string roomName = roomNameInputField != null ? roomNameInputField.text.Trim() : "Public Game";
                    net.HostGame(roomName);
                });
                return;
            }

            ShowStatus("Connected to Server. Waiting for Opponent....", new Color(0.3f, 0.95f, 0.5f));
            Invoke(nameof(DoHostPublic), 0.3f);
        }

        private void DoHostPublic()
        {
            string roomName = roomNameInputField != null ? roomNameInputField.text.Trim() : "Public Game";
            NetworkManager.Instance?.HostGame(roomName);
        }

        private void OnJoinClicked()
        {
            if (codeInputField == null) return;
            string code = codeInputField.text.Trim().ToUpperInvariant();
            if (code.Length < 4)
            {
                ShowStatus("Please enter a valid room code.", new Color(0.95f, 0.55f, 0.3f));
                return;
            }

            var net = NetworkManager.Instance;
            if (net == null) return;

            net.OnGameStarted = (playerNum) =>
            {
                Debug.Log($"[NetworkLobbyUI] OnGameStarted (Join by Code). playerNum: {playerNum}");
                GamePhaseManager.Instance.IsPlayerOne = (playerNum == 1);
                GamePhaseManager.Instance.SetGameMode(GameMode.VsNetwork);
                GamePhaseManager.Instance.StartPlacement();
                panel.SetActive(false);
            };
            net.OnError = (err) => ShowStatus($"Error: {err}", new Color(0.95f, 0.3f, 0.3f));

            if (!net.IsConnected)
            {
                ShowStatus("Connecting to server...", new Color(0.8f, 0.8f, 0.3f));
                EnsureConnected(() =>
                {
                    net.JoinGame(code);
                });
                return;
            }

            ShowStatus("Joining room...", new Color(0.8f, 0.8f, 0.3f));
            net.JoinGame(code);
        }

        private void OnJoinPublicRoom(string code)
        {
            var net = NetworkManager.Instance;
            if (net == null) return;

            net.OnGameStarted = (playerNum) =>
            {
                Debug.Log($"[NetworkLobbyUI] OnGameStarted (Join Public Room). playerNum: {playerNum}");
                GamePhaseManager.Instance.IsPlayerOne = (playerNum == 1);
                GamePhaseManager.Instance.SetGameMode(GameMode.VsNetwork);
                GamePhaseManager.Instance.StartPlacement();
                panel.SetActive(false);
            };
            net.OnError = (err) => ShowStatus($"Error: {err}", new Color(0.95f, 0.3f, 0.3f));

            if (!net.IsConnected)
            {
                ShowStatus("Connecting to server...", new Color(0.8f, 0.8f, 0.3f));
                EnsureConnected(() =>
                {
                    net.JoinGame(code);
                });
                return;
            }

            ShowStatus($"Joining {code.ToUpper()}...", new Color(0.5f, 0.75f, 1.0f));
            net.JoinGame(code);
        }

        private NetworkManager EnsureConnected(System.Action onConnected)
        {
            var net = NetworkManager.Instance;
            if (net == null) return null;

            net.Connect();
            StartCoroutine(WaitUntilConnected(onConnected));
            return net;
        }

        private System.Collections.IEnumerator WaitUntilConnected(System.Action onConnected)
        {
            var net = NetworkManager.Instance;
            float timeout = 15f;
            float elapsed = 0f;
            while (net != null && !net.IsConnected && elapsed < timeout)
            {
                elapsed += Time.deltaTime;
                yield return null;
            }
            if (net != null && net.IsConnected)
            {
                onConnected?.Invoke();
            }
            else
            {
                ShowStatus("Connection timed out. Try again.", new Color(0.95f, 0.3f, 0.3f));
            }
        }

        private void OnRoomListReceived(List<RoomInfo> rooms)
        {
            PopulateGamesList(rooms);
            ShowStatus($"Found {rooms.Count} public game(s)", new Color(0.3f, 0.95f, 0.5f));
        }

        private void ShowStatus(string msg, Color color)
        {
            if (statusText != null)
            {
                statusText.text = msg;
                statusText.color = color;
            }
        }

        private void Start()
        {
            var net = NetworkManager.Instance;
            if (net != null)
            {
                net.OnRoomListReceived = OnRoomListReceived;
                net.OnDisconnected = HandleDisconnected;
            }
        }

        private void HandleDisconnected()
        {
            currentRoomCode = "";
            if (waitingSection != null) waitingSection.SetActive(false);
            if (privateHostCodeBox != null) privateHostCodeBox.SetActive(false);
            ShowStatus("Disconnected from server. Please try again.", new Color(0.95f, 0.3f, 0.3f));
        }

        // ── Show / Hide ───────────────────────────────────────────────────────
        public void Show()
        {
            if (panel == null) return;
            panel.SetActive(true);

            // Reset UI state
            currentRoomCode = "";
            if (waitingSection != null) waitingSection.SetActive(false);
            if (privateHostCodeBox != null) privateHostCodeBox.SetActive(false);
            if (codeInputField != null) codeInputField.text = "";
            if (roomNameInputField != null) roomNameInputField.text = "";

            ShowStatus("Choose an option:", new Color(0.6f, 0.6f, 0.75f));

            // Wire up room list callback
            var net = NetworkManager.Instance;
            if (net != null)
            {
                net.OnRoomListReceived = OnRoomListReceived;
            }
        }

        public void Hide()
        {
            var net = NetworkManager.Instance;
            if (net != null && net.IsConnected)
            {
                net.Disconnect();
            }
            if (panel != null) panel.SetActive(false);
            var menu = FindAnyObjectByType<MainMenuUI>();
            if (menu != null) menu.Show();
        }
    }
}
