using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TacticalFormation.Core;
using TacticalFormation.Turns;
using TacticalFormation.Data;

namespace TacticalFormation.UI
{
    /// <summary>
    /// Battle phase HUD — premium redesign matching Godot V2 HUD.gd:
    ///   • Turn banner (top center) with phase and turn labels
    ///   • AI difficulty indicator (top right)
    ///   • Action buttons (bottom center): Ability [toggle], End Turn
    ///   • Undo Move button
    ///   • Combat log (bottom center, last 3 entries)
    ///   • Rotate/Zoom buttons (bottom corners)
    ///   • Back to Menu button (top left)
    /// </summary>
    public class ActionMenu : MonoBehaviour
    {
        // ── Top banner ────────────────────────────────────────────────────────
        private GameObject rootObj;
        private GameObject topBarObj;
        private GameObject aiBoxObj;
        private Text phaseLabel;
        private Text turnLabel;
        private Text aiDiffLabel;

        // ── Action buttons ────────────────────────────────────────────────────
        private GameObject actionBarObj;
        private Button abilityButton;
        private Button endTurnButton;
        private Button undoButton;
        private Text abilityBtnText;

        // ── Combat log ────────────────────────────────────────────────────────
        private GameObject logPanel;
        private Transform logVBox;
        private readonly Queue<Text> logEntries = new Queue<Text>();
        private const int MaxLogEntries = 3;

        // ── UI References for dynamic positioning ─────────────────────────────
        private RectTransform menuBtnRt;
        private RectTransform rotateL_Rt;
        private RectTransform rotateR_Rt;
        private RectTransform zoomDec_Rt;
        private RectTransform zoomInc_Rt;

        // ── State ─────────────────────────────────────────────────────────────
        private Units.Unit selectedUnit;
        private bool abilityToggled;

        public static ActionMenu Instance { get; private set; }

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
        }

        public void Initialize(Transform parent)
        {
            BuildHUD(parent);
            if (GamePhaseManager.Instance != null)
            {
                OnGamePhaseChanged(GamePhaseManager.Instance.CurrentPhase);
            }
        }

        private void Start()
        {
            var tm = TurnManager.Instance;
            if (tm != null)
            {
                tm.OnUnitSelected += OnUnitSelected;
                tm.OnUnitDeselected += OnUnitDeselected;
                tm.OnPhaseChanged += OnPhaseChanged;
                tm.OnTurnChanged += OnTurnNumberChanged;
                tm.OnTurnStateChanged += OnTurnStateChanged;
            }
            if (GamePhaseManager.Instance != null)
            {
                GamePhaseManager.Instance.OnPhaseChanged += OnGamePhaseChanged;
                OnGamePhaseChanged(GamePhaseManager.Instance.CurrentPhase);
            }
            else
            {
                if (rootObj != null) rootObj.SetActive(false);
            }

            // Add initial log
            AddLog("⚔  Battle begun! Select a unit to start your turn.", new Color(0.6f, 0.6f, 0.85f));
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            var tm = TurnManager.Instance;
            if (tm != null)
            {
                tm.OnUnitSelected -= OnUnitSelected;
                tm.OnUnitDeselected -= OnUnitDeselected;
                tm.OnPhaseChanged -= OnPhaseChanged;
                tm.OnTurnChanged -= OnTurnNumberChanged;
                tm.OnTurnStateChanged -= OnTurnStateChanged;
            }
            if (GamePhaseManager.Instance != null)
                GamePhaseManager.Instance.OnPhaseChanged -= OnGamePhaseChanged;
        }

        // ── Build HUD ─────────────────────────────────────────────────────────
        private void BuildHUD(Transform parent)
        {
            // Root
            rootObj = new GameObject("BattleHUD");
            rootObj.transform.SetParent(parent, false);
            var rootRt = rootObj.AddComponent<RectTransform>();
            rootRt.anchorMin = Vector2.zero; rootRt.anchorMax = Vector2.one;
            rootRt.sizeDelta = Vector2.zero;

            // ── Top banner (phase + turn) ─────────────────────────────────────
            topBarObj = new GameObject("TopBar");
            topBarObj.transform.SetParent(rootObj.transform, false);
            var topRt = topBarObj.AddComponent<RectTransform>();
            topRt.anchorMin = new Vector2(0.22f, 1f); topRt.anchorMax = new Vector2(0.78f, 1f);
            topRt.pivot = new Vector2(0.5f, 1f);
            topRt.offsetMin = new Vector2(0, -58f); topRt.offsetMax = Vector2.zero;
            var topBg = topBarObj.AddComponent<Image>();
            topBg.color = new Color(0.05f, 0.02f, 0.15f, 0.88f);
            var topVl = topBarObj.AddComponent<VerticalLayoutGroup>();
            topVl.childAlignment = TextAnchor.MiddleCenter;
            topVl.childControlWidth = true; topVl.childControlHeight = false;
            topVl.padding = new RectOffset(8, 8, 4, 4); topVl.spacing = 0;

            phaseLabel = MainMenuUI.CreateLabel(topBarObj.transform, "BATTLE PHASE", 18, new Color(0.7f, 0.5f, 1.0f), 22f);
            turnLabel  = MainMenuUI.CreateLabel(topBarObj.transform, "Player 1's Turn", 28, new Color(1.0f, 0.84f, 0.0f), 36f);

            // ── AI difficulty (top-right) ─────────────────────────────────────
            aiBoxObj = new GameObject("AIDiff");
            aiBoxObj.transform.SetParent(rootObj.transform, false);
            var aiRt = aiBoxObj.AddComponent<RectTransform>();
            aiRt.anchorMin = new Vector2(0.78f, 1f); aiRt.anchorMax = new Vector2(1f, 1f);
            aiRt.pivot = new Vector2(1f, 1f);
            aiRt.offsetMin = new Vector2(0, -42f); aiRt.offsetMax = new Vector2(-12f, -10f);
            aiDiffLabel = aiBoxObj.AddComponent<Text>();
            aiDiffLabel.text = GamePhaseManager.Instance != null
                ? $"AI Lvl {GamePhaseManager.Instance.AIDifficulty}" : "";
            aiDiffLabel.fontSize = 20;
            aiDiffLabel.color = new Color(1f, 0.55f, 0.2f);
            aiDiffLabel.alignment = TextAnchor.MiddleRight;
            aiDiffLabel.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            // ── Combat Log (bottom center, above action buttons) ──────────────
            logPanel = new GameObject("CombatLog");
            logPanel.transform.SetParent(rootObj.transform, false);
            var logRt = logPanel.AddComponent<RectTransform>();
            logRt.anchorMin = new Vector2(0.2f, 0f); logRt.anchorMax = new Vector2(0.8f, 0f);
            logRt.pivot = new Vector2(0.5f, 0f);
            logRt.offsetMin = new Vector2(0, 82f); logRt.offsetMax = new Vector2(0, 232f);
            var logBg = logPanel.AddComponent<Image>();
            logBg.color = new Color(0.04f, 0.02f, 0.12f, 0.78f);
            var logVl = logPanel.AddComponent<VerticalLayoutGroup>();
            logVl.childAlignment = TextAnchor.MiddleCenter;
            logVl.childControlWidth = true; logVl.childControlHeight = false;
            logVl.padding = new RectOffset(10, 10, 4, 4); logVl.spacing = 2;
            logVBox = logPanel.transform;
            logPanel.SetActive(false); // show when battle starts

            // ── Action Buttons bar (bottom center) ────────────────────────────
            actionBarObj = new GameObject("ActionBar");
            actionBarObj.transform.SetParent(rootObj.transform, false);
            var barRt = actionBarObj.AddComponent<RectTransform>();
            barRt.anchorMin = new Vector2(0.15f, 0f); barRt.anchorMax = new Vector2(0.85f, 0f);
            barRt.pivot = new Vector2(0.5f, 0f);
            barRt.offsetMin = new Vector2(0, 12f); barRt.offsetMax = new Vector2(0, 80f);
            var barHl = actionBarObj.AddComponent<HorizontalLayoutGroup>();
            barHl.childAlignment = TextAnchor.MiddleCenter;
            barHl.spacing = 12f;
            barHl.childControlWidth = false; barHl.childControlHeight = true;
            barHl.padding = new RectOffset(0, 0, 0, 0);

            // Ability
            abilityButton = BuildActionBtn(actionBarObj.transform, "Ability [A]", new Color(0.55f, 0.18f, 0.88f), OnAbilityClicked, out abilityBtnText);
            // Undo
            undoButton    = BuildActionBtn(actionBarObj.transform, "↩ Undo", new Color(0.28f, 0.28f, 0.45f), OnUndoClicked, out _);
            // End Turn
            endTurnButton = BuildActionBtn(actionBarObj.transform, "End Turn [E]", new Color(0.18f, 0.52f, 0.82f), OnEndTurnClicked, out _);

            abilityButton.gameObject.SetActive(false);
            undoButton.gameObject.SetActive(false);

            // ── Rotate Left / Right and Zoom (bottom corners) ── Changed Y offsets to positive to render inside the screen
            rotateL_Rt = BuildCornerBtn(rootObj.transform, "Rotate L", new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(16f, 20f), new Vector2(126f, 70f), OnRotateLeft);
            rotateR_Rt = BuildCornerBtn(rootObj.transform, "Rotate R", new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-126f, 20f), new Vector2(-16f, 70f), OnRotateRight);
            zoomDec_Rt = BuildCornerBtn(rootObj.transform, "Zoom -",   new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(16f, 76f), new Vector2(126f, 126f), OnZoomOut);
            zoomInc_Rt = BuildCornerBtn(rootObj.transform, "Zoom +",   new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-126f, 76f), new Vector2(-16f, 126f), OnZoomIn);

            // ── Back to Menu (top-left) ───────────────────────────────────────
            var menuBtn = new GameObject("MenuBtn");
            menuBtn.transform.SetParent(rootObj.transform, false);
            menuBtnRt = menuBtn.AddComponent<RectTransform>();
            menuBtnRt.anchorMin = new Vector2(0, 1); menuBtnRt.anchorMax = new Vector2(0, 1);
            menuBtnRt.pivot = new Vector2(0, 1);
            menuBtnRt.offsetMin = new Vector2(16, -50f); menuBtnRt.offsetMax = new Vector2(120f, -8f);
            var mImg = menuBtn.AddComponent<Image>();
            mImg.color = new Color(0.1f, 0.08f, 0.22f, 0.88f);
            var mBtn = menuBtn.AddComponent<Button>();
            mBtn.onClick.AddListener(OnMenuClicked);
            var mTxtGo = new GameObject("Text");
            mTxtGo.transform.SetParent(menuBtn.transform, false);
            var mTxtRt = mTxtGo.AddComponent<RectTransform>();
            mTxtRt.anchorMin = Vector2.zero; mTxtRt.anchorMax = Vector2.one; mTxtRt.sizeDelta = Vector2.zero;
            var mTxt = mTxtGo.AddComponent<Text>();
            mTxt.text = "☰ Menu";
            mTxt.fontSize = 20;
            mTxt.color = Color.white;
            mTxt.alignment = TextAnchor.MiddleCenter;
            mTxt.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        }

        // ── Helpers ───────────────────────────────────────────────────────────
        private Button BuildActionBtn(Transform parent, string label, Color color,
            UnityEngine.Events.UnityAction onClick, out Text labelRef)
        {
            var go = new GameObject(label.Replace(" ", "_") + "_Btn");
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.sizeDelta = new Vector2(190f, 58f);
            var le = go.AddComponent<LayoutElement>();
            le.minWidth = 190f;

            var img = go.AddComponent<Image>();
            img.color = color;

            var btn = go.AddComponent<Button>();
            var colors = btn.colors;
            colors.normalColor = color;
            colors.highlightedColor = color * 1.35f;
            colors.pressedColor = color * 0.75f;
            btn.colors = colors;
            btn.onClick.AddListener(onClick);

            var txtGo = new GameObject("Text");
            txtGo.transform.SetParent(go.transform, false);
            var txtRt = txtGo.AddComponent<RectTransform>();
            txtRt.anchorMin = Vector2.zero; txtRt.anchorMax = Vector2.one; txtRt.sizeDelta = Vector2.zero;
            var txt = txtGo.AddComponent<Text>();
            txt.text = label;
            txt.fontSize = 24;
            txt.color = Color.white;
            txt.fontStyle = FontStyle.Bold;
            txt.alignment = TextAnchor.MiddleCenter;
            txt.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            labelRef = txt;
            return btn;
        }

        private RectTransform BuildCornerBtn(Transform parent, string label, Vector2 ancMin, Vector2 ancMax,
            Vector2 offMin, Vector2 offMax, UnityEngine.Events.UnityAction onClick)
        {
            var go = new GameObject("Btn_" + label);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = ancMin; rt.anchorMax = ancMax;
            rt.offsetMin = offMin; rt.offsetMax = offMax;
            var img = go.AddComponent<Image>();
            img.color = new Color(0.15f, 0.12f, 0.32f, 0.88f);
            var btn = go.AddComponent<Button>();
            btn.onClick.AddListener(onClick);
            var txtGo = new GameObject("Text");
            txtGo.transform.SetParent(go.transform, false);
            var tRt = txtGo.AddComponent<RectTransform>();
            tRt.anchorMin = Vector2.zero; tRt.anchorMax = Vector2.one; tRt.sizeDelta = Vector2.zero;
            var txt = txtGo.AddComponent<Text>();
            txt.text = label;
            txt.fontSize = 18;
            txt.color = Color.white;
            txt.alignment = TextAnchor.MiddleCenter;
            txt.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            return rt;
        }

        // ── Combat Log ────────────────────────────────────────────────────────
        public void AddLog(string message, Color color)
        {
            if (logVBox == null) return;

            // Remove oldest if at max
            while (logEntries.Count >= MaxLogEntries)
            {
                var old = logEntries.Dequeue();
                if (old != null) Object.Destroy(old.gameObject);
            }

            var entry = MainMenuUI.CreateLabel(logVBox, message, 18, color, 26f);
            entry.horizontalOverflow = HorizontalWrapMode.Wrap;
            logEntries.Enqueue(entry);
        }

        // ── Event Handlers ────────────────────────────────────────────────────
        private void OnUnitSelected(Units.Unit unit)
        {
            selectedUnit = unit;
            abilityToggled = false;
            RefreshButtons();
        }

        private void OnUnitDeselected(Units.Unit unit)
        {
            selectedUnit = null;
            abilityToggled = false;
            if (abilityButton != null) abilityButton.gameObject.SetActive(false);
            if (undoButton != null) undoButton.gameObject.SetActive(false);
        }

        private void OnPhaseChanged(TurnManager.Phase phase)
        {
            if (endTurnButton != null)
            {
                endTurnButton.gameObject.SetActive(phase == TurnManager.Phase.PlayerTurn);
            }
            if (turnLabel == null) return;
            switch (phase)
            {
                case TurnManager.Phase.PlayerTurn:
                    turnLabel.text = "Your Turn";
                    turnLabel.color = new Color(1.0f, 0.84f, 0.0f);
                    break;
                case TurnManager.Phase.EnemyTurn:
                    bool isNet = GamePhaseManager.Instance?.CurrentMode == GameMode.VsNetwork;
                    turnLabel.text = isNet ? "Opponent's Turn" : "AI's Turn";
                    turnLabel.color = new Color(0.4f, 0.75f, 1.0f);
                    break;
                case TurnManager.Phase.GameOver:
                    turnLabel.text = "Game Over";
                    turnLabel.color = new Color(0.9f, 0.9f, 0.35f);
                    break;
            }
        }

        private void OnTurnNumberChanged(int turn)
        {
            if (phaseLabel != null)
                phaseLabel.text = $"BATTLE PHASE  ·  Turn {turn}";
        }

        private void OnTurnStateChanged(TurnManager.TurnState state)
        {
            RefreshButtons();
        }

        private void OnGamePhaseChanged(GamePhase phase)
        {
            bool isBattle = (phase == GamePhase.Battle);
            bool isPlacement = (phase == GamePhase.Placement);
            bool showHUD = isBattle || isPlacement;

            if (phase == GamePhase.Menu)
            {
                while (logEntries.Count > 0)
                {
                    var entry = logEntries.Dequeue();
                    if (entry != null && entry.gameObject != null) Object.Destroy(entry.gameObject);
                }
            }
            
            // rootObj is kept active in both placement and battle so menu/rotate/zoom buttons remain visible, but hidden in Menu page
            if (rootObj != null) rootObj.SetActive(showHUD);
            if (logPanel != null) logPanel.SetActive(isBattle);
            if (actionBarObj != null) actionBarObj.SetActive(isBattle);
            if (topBarObj != null) topBarObj.SetActive(isBattle);
            if (aiBoxObj != null) aiBoxObj.SetActive(isBattle);

            if (isBattle && TurnManager.Instance != null && endTurnButton != null)
            {
                endTurnButton.gameObject.SetActive(TurnManager.Instance.CurrentPhase == TurnManager.Phase.PlayerTurn);
            }

            if (phaseLabel != null)
                phaseLabel.text = isBattle ? "BATTLE PHASE  ·  Turn 1" : "PLACEMENT PHASE";

            // Update AI difficulty label visibility
            bool isVsAI = GamePhaseManager.Instance?.CurrentMode == GameMode.VsAI;
            if (aiDiffLabel != null)
            {
                aiDiffLabel.gameObject.SetActive(isBattle && isVsAI);
                if (isVsAI && GamePhaseManager.Instance != null)
                    aiDiffLabel.text = $"AI Lvl {GamePhaseManager.Instance.AIDifficulty}";
            }

            // Dynamically position the Menu button, Rotate Left, and Zoom Decrement buttons
            // to avoid overlapping the placement phase's left-aligned PalettePanel and LandscapePanel.
            if (isBattle)
            {
                // Battle phase layout: standard far corners
                if (menuBtnRt != null)
                {
                    menuBtnRt.anchorMin = new Vector2(0f, 1f);
                    menuBtnRt.anchorMax = new Vector2(0f, 1f);
                    menuBtnRt.pivot = new Vector2(0f, 1f);
                    menuBtnRt.offsetMin = new Vector2(16f, -50f);
                    menuBtnRt.offsetMax = new Vector2(120f, -8f);
                }
                if (rotateL_Rt != null)
                {
                    rotateL_Rt.anchorMin = new Vector2(0f, 0f);
                    rotateL_Rt.anchorMax = new Vector2(0f, 0f);
                    rotateL_Rt.offsetMin = new Vector2(16f, 20f);
                    rotateL_Rt.offsetMax = new Vector2(126f, 70f);
                }
                if (zoomDec_Rt != null)
                {
                    zoomDec_Rt.anchorMin = new Vector2(0f, 0f);
                    zoomDec_Rt.anchorMax = new Vector2(0f, 0f);
                    zoomDec_Rt.offsetMin = new Vector2(16f, 76f);
                    zoomDec_Rt.offsetMax = new Vector2(126f, 126f);
                }
            }
            else
            {
                // Placement phase layout: push elements to the right of the PalettePanel/LandscapePanel (X=0.16)
                if (menuBtnRt != null)
                {
                    menuBtnRt.anchorMin = new Vector2(0.18f, 1f);
                    menuBtnRt.anchorMax = new Vector2(0.18f, 1f);
                    menuBtnRt.pivot = new Vector2(0f, 1f);
                    menuBtnRt.offsetMin = new Vector2(0f, -50f);
                    menuBtnRt.offsetMax = new Vector2(104f, -8f);
                }
                if (rotateL_Rt != null)
                {
                    rotateL_Rt.anchorMin = new Vector2(0.18f, 0f);
                    rotateL_Rt.anchorMax = new Vector2(0.18f, 0f);
                    rotateL_Rt.offsetMin = new Vector2(0f, 20f);
                    rotateL_Rt.offsetMax = new Vector2(110f, 70f);
                }
                if (zoomDec_Rt != null)
                {
                    zoomDec_Rt.anchorMin = new Vector2(0.18f, 0f);
                    zoomDec_Rt.anchorMax = new Vector2(0.18f, 0f);
                    zoomDec_Rt.offsetMin = new Vector2(0f, 76f);
                    zoomDec_Rt.offsetMax = new Vector2(110f, 126f);
                }
            }
        }

        private void RefreshButtons()
        {
            if (selectedUnit == null) return;
            var tm = TurnManager.Instance;
            if (tm == null) return;

            bool canAct = tm.CurrentTurnState == TurnManager.TurnState.UnitSelected ||
                          tm.CurrentTurnState == TurnManager.TurnState.MoveSelected;

            // Ability button
            bool hasAbility = !string.IsNullOrEmpty(selectedUnit.stats?.abilityName);
            if (abilityButton != null)
            {
                bool canUseAbility = hasAbility && canAct &&
                                     selectedUnit.stats.abilityCooldown == 0 &&
                                     selectedUnit.stats.abilityUsesRemaining > 0;

                abilityButton.gameObject.SetActive(hasAbility && canAct);
                abilityButton.interactable = canUseAbility;

                if (abilityBtnText != null)
                {
                    if (selectedUnit.stats.abilityCooldown > 0)
                    {
                        abilityBtnText.text = $"⚡ Ability ({selectedUnit.stats.abilityCooldown} CD)";
                        abilityBtnText.color = new Color(0.6f, 0.6f, 0.6f);
                    }
                    else if (selectedUnit.stats.abilityUsesRemaining <= 0)
                    {
                        abilityBtnText.text = "⚡ Ability (0/2)";
                        abilityBtnText.color = new Color(0.6f, 0.6f, 0.6f);
                    }
                    else
                    {
                        abilityBtnText.text = abilityToggled
                            ? $"★ Ability (ON)"
                            : $"⚡ Ability ({selectedUnit.stats.abilityUsesRemaining}/2)";
                        abilityBtnText.color = abilityToggled ? new Color(1f, 0.75f, 0f) : Color.white;
                    }
                }
                var c = abilityButton.colors;
                c.normalColor = abilityToggled ? new Color(0.88f, 0.65f, 0f) : new Color(0.55f, 0.18f, 0.88f);
                abilityButton.colors = c;
            }

            // Undo button
            if (undoButton != null)
            {
                undoButton.gameObject.SetActive(
                    selectedUnit.HasMoved && !selectedUnit.HasActed &&
                    tm.CurrentTurnState == TurnManager.TurnState.MoveSelected);
            }
        }

        // ── Button Callbacks ──────────────────────────────────────────────────
        private void OnAbilityClicked()
        {
            if (selectedUnit == null || TurnManager.Instance == null) return;
            abilityToggled = !abilityToggled;

            if (abilityToggled && (selectedUnit.stats.unitClass == UnitClass.Commander ||
                                   selectedUnit.stats.unitClass == UnitClass.ShieldBearer))
            {
                TurnManager.Instance.AbilityModeActive = true;
                TurnManager.Instance.TryUseSelfAbility();
                abilityToggled = false;
                return;
            }

            TurnManager.Instance.ToggleAbilityMode();
            RefreshButtons();
        }

        private void OnUndoClicked()
        {
            TurnManager.Instance?.UndoMove();
            RefreshButtons();
        }

        private void OnEndTurnClicked()
        {
            TurnManager.Instance?.EndPlayerTurn();
        }

        private void OnMenuClicked()
        {
            GamePhaseManager.Instance?.ReturnToMenu();
        }

        private void OnRotateLeft()
        {
            CameraController.Instance?.RotateBoard(-45f);
        }

        private void OnRotateRight()
        {
            CameraController.Instance?.RotateBoard(45f);
        }

        private void OnZoomOut()
        {
            CameraController.Instance?.AdjustZoom(2f);
        }

        private void OnZoomIn()
        {
            CameraController.Instance?.AdjustZoom(-2f);
        }
    }
}
