using System.Collections.Generic;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using TacticalFormation.Core;
using TacticalFormation.Grid;
using TacticalFormation.Data;
using TacticalFormation.Units;
using TacticalFormation.Network;

namespace TacticalFormation.UI
{
    /// <summary>
    /// Placement Phase UI — Godot V2 HUD parity:
    ///   • Left palette panel (unit icons with count)
    ///   • Right stats panel (shows selected class stats)
    ///   • Landscape selection panel (Plains/Desert/Snow/Volcanic)
    ///   • Center turn indicator
    ///   • Alternating AI placement (0.5s delay)
    ///   • Start Battle button (enabled when all units placed)
    ///   • Placement zone shown in blue, deselects after unit placed
    /// </summary>
    public class PlacementUI : MonoBehaviour
    {
        // ── Root panels ───────────────────────────────────────────────────────
        private GameObject panel;
        private Transform paletteVBox;
        private Text turnIndicator;
        private Text instructionLabel;
        private Text unitsRemainingText;

        // ── Roster (identical to Godot V2 build_placement_queue) ─────────────
        private static readonly UnitClass[] Roster = new UnitClass[]
        {
            UnitClass.Commander,
            UnitClass.Warrior, UnitClass.Warrior,
            UnitClass.Knight,
            UnitClass.Archer,
            UnitClass.Mage,
            UnitClass.ShieldBearer,
            UnitClass.Assassin,
            UnitClass.Healer
        };

        private List<UnitClass> playerQueue = new List<UnitClass>();
        private List<UnitClass> enemyQueue  = new List<UnitClass>();
        private bool isPlayerTurn = true;

        // ── References ────────────────────────────────────────────────────────
        private HexGrid hexGrid;
        private GameObject unitPrefab;

        public bool IsPlacementActive => panel != null && panel.activeSelf;

        // ── Landscape ────────────────────────────────────────────────────────
        private static readonly string[] LandscapeNames  = { "Plains", "Desert", "Snow", "Volcanic" };
        private static readonly Color[]  LandscapeColors = {
            new Color(0.24f, 0.52f, 0.22f),
            new Color(0.72f, 0.62f, 0.32f),
            new Color(0.78f, 0.88f, 0.94f),
            new Color(0.38f, 0.18f, 0.18f)
        };

        // ── Init ──────────────────────────────────────────────────────────────
        public void Initialize(Transform parent, HexGrid grid, GameObject prefab)
        {
            hexGrid    = grid;
            unitPrefab = prefab;
            BuildPanel(parent);
            panel.SetActive(false);
        }

        private void Start()
        {
            if (GamePhaseManager.Instance != null)
                GamePhaseManager.Instance.OnPhaseChanged += HandlePhaseChanged;

            if (NetworkManager.Instance != null)
                NetworkManager.Instance.OnUnitPlaced += HandleUnitPlaced;
        }

        private void OnDestroy()
        {
            if (GamePhaseManager.Instance != null)
                GamePhaseManager.Instance.OnPhaseChanged -= HandlePhaseChanged;

            if (NetworkManager.Instance != null)
                NetworkManager.Instance.OnUnitPlaced -= HandleUnitPlaced;
        }

        private void HandlePhaseChanged(GamePhase phase)
        {
            if (phase == GamePhase.Placement) StartPlacement();
            else
            {
                StopAllCoroutines();
                if (panel != null) panel.SetActive(false);
            }
        }

        // ── Panel Construction ────────────────────────────────────────────────
        private void BuildPanel(Transform parent)
        {
            // Root overlay (transparent, full screen)
            panel = new GameObject("PlacementPanel");
            panel.transform.SetParent(parent, false);
            var rt = panel.AddComponent<RectTransform>();
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.sizeDelta = Vector2.zero;

            // ── Left palette panel ────────────────────────────────────────────
            var palettePanel = BuildSidePanelBg("PalettePanel", panel.transform,
                new Vector2(0, 0), new Vector2(0.16f, 1f), new Color(0.04f, 0.02f, 0.14f, 0.92f));

            var pVl = palettePanel.AddComponent<VerticalLayoutGroup>();
            pVl.childAlignment = TextAnchor.UpperCenter;
            pVl.spacing = 8f;
            pVl.childControlWidth = true; pVl.childControlHeight = false;
            pVl.childForceExpandHeight = false;
            pVl.padding = new RectOffset(6, 6, 10, 6);

            var paletteTitle = MainMenuUI.CreateLabel(palettePanel.transform, "Your Units", 22,
                new Color(1.0f, 0.84f, 0.0f), 34f);
            paletteTitle.fontStyle = FontStyle.Bold;
            paletteVBox = palettePanel.transform;

            // ── Right stats panel ─────────────────────────────────────────────
            // Built by UnitInfoPanel — it will appear on the right automatically

            // ── Landscape panel (shows only during placement, left column) ────
            var lsPanel = BuildSidePanelBg("LandscapePanel", panel.transform,
                new Vector2(0, 0), new Vector2(0.16f, 0.55f), new Color(0.04f, 0.02f, 0.14f, 0.92f));
            // Position it at bottom-left (below palette) 
            var lsRt = lsPanel.GetComponent<RectTransform>();
            lsRt.anchorMin = new Vector2(0f, 0f);
            lsRt.anchorMax = new Vector2(0.16f, 0.38f);

            var lsVl = lsPanel.AddComponent<VerticalLayoutGroup>();
            lsVl.childAlignment = TextAnchor.UpperCenter;
            lsVl.spacing = 8f;
            lsVl.childControlWidth = true; lsVl.childControlHeight = false;
            lsVl.childForceExpandHeight = false;
            lsVl.padding = new RectOffset(6, 6, 12, 6);

            var lsTitle = MainMenuUI.CreateLabel(lsPanel.transform, "Landscape", 24, new Color(1.0f, 0.84f, 0.0f), 32f);
            lsTitle.fontStyle = FontStyle.Bold;

            for (int i = 0; i < LandscapeNames.Length; i++)
            {
                int idx = i;
                var btn = MainMenuUI.CreateMenuButton(lsPanel.transform, LandscapeNames[i],
                    LandscapeColors[i], LandscapeColors[i] * 1.3f, () => OnLandscapeSelected(idx));
                var bRt = btn.GetComponent<RectTransform>();
                bRt.sizeDelta = new Vector2(0, 42f);
            }

            // ── Turn indicator (top center) ────────────────────────────────────
            var topBar = new GameObject("PlacementTopBar");
            topBar.transform.SetParent(panel.transform, false);
            var topRt = topBar.AddComponent<RectTransform>();
            topRt.anchorMin = new Vector2(0.18f, 1f); topRt.anchorMax = new Vector2(0.82f, 1f);
            topRt.pivot = new Vector2(0.5f, 1f);
            topRt.offsetMin = new Vector2(0, -60f); topRt.offsetMax = Vector2.zero;
            topBar.AddComponent<Image>().color = new Color(0.05f, 0.02f, 0.15f, 0.88f);
            var topVl = topBar.AddComponent<VerticalLayoutGroup>();
            topVl.childAlignment = TextAnchor.MiddleCenter;
            topVl.childControlWidth = true; topVl.childControlHeight = false;
            topVl.spacing = 0; topVl.padding = new RectOffset(8, 8, 4, 4);

            MainMenuUI.CreateLabel(topBar.transform, "PLACEMENT PHASE", 18, new Color(0.7f, 0.5f, 1.0f), 22f);
            turnIndicator = MainMenuUI.CreateLabel(topBar.transform, "Your Turn to Place", 28, new Color(0.3f, 0.9f, 0.4f), 36f);

            // ── Instruction label (bottom center) ─────────────────────────────
            var instrGo = new GameObject("InstructionLabel");
            instrGo.transform.SetParent(panel.transform, false);
            var instrRt = instrGo.AddComponent<RectTransform>();
            instrRt.anchorMin = new Vector2(0.16f, 0f); instrRt.anchorMax = new Vector2(0.84f, 0f);
            instrRt.pivot = new Vector2(0.5f, 0f);
            instrRt.offsetMin = new Vector2(0, 22f); instrRt.offsetMax = new Vector2(0, 54f);
            instructionLabel = instrGo.AddComponent<Text>();
            instructionLabel.text = "Select a unit from the left panel to place it on your highlighted zone.";
            instructionLabel.fontSize = 28;
            instructionLabel.color = new Color(1f, 1f, 0.8f);
            instructionLabel.alignment = TextAnchor.MiddleCenter;
            instructionLabel.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            
            var outline = instrGo.AddComponent<Outline>();
            outline.effectColor = new Color(0, 0, 0, 0.8f);
            outline.effectDistance = new Vector2(2, -2);
        }

        private GameObject BuildSidePanelBg(string name, Transform parent, Vector2 ancMin, Vector2 ancMax, Color color)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = ancMin; rt.anchorMax = ancMax;
            rt.sizeDelta = Vector2.zero;
            go.AddComponent<Image>().color = color;
            return go;
        }

        // ── Placement Logic ───────────────────────────────────────────────────
        public void StartPlacement()
        {
            if (panel == null) return;
            Debug.Log($"[PlacementUI] StartPlacement called. Activating panel: {panel.name}");
            panel.SetActive(true);
            
            // Sync placement turn in VsNetwork mode: Player 1 places first, Player 2 waits.
            bool isVsNetwork = GamePhaseManager.Instance?.CurrentMode == GameMode.VsNetwork;
            if (isVsNetwork)
            {
                isPlayerTurn = GamePhaseManager.Instance.IsPlayerOne;
                Debug.Log($"[PlacementUI] VsNetwork mode. IsPlayerOne={GamePhaseManager.Instance.IsPlayerOne}, isPlayerTurn={isPlayerTurn}");
            }
            else
            {
                isPlayerTurn = true;
            }
            
            playerQueue = new List<UnitClass>(Roster);
            enemyQueue  = new List<UnitClass>(Roster);
            hexGrid.ShowSpawnZones();
            RefreshPalette();
            UpdateTurnUI();
        }

        private void RefreshPalette()
        {
            // Clear old unit buttons
            var toDestroy = new List<GameObject>();
            foreach (Transform child in paletteVBox)
            {
                if (child.gameObject.name.StartsWith("PaletteBtn_") ||
                    child.GetComponent<Button>() != null)
                    toDestroy.Add(child.gameObject);
            }
            foreach (var g in toDestroy) Destroy(g);

            // Re-add one button per unique remaining unit type (with count)
            var counts = new Dictionary<UnitClass, int>();
            foreach (var uc in playerQueue)
                counts[uc] = counts.TryGetValue(uc, out int c) ? c + 1 : 1;

            foreach (var kvp in counts)
            {
                UnitClass uc = kvp.Key;
                int count = kvp.Value;
                Color classColor = UnitData.GetClassColor(uc, true);

                var btnGo = new GameObject("PaletteBtn_" + uc);
                btnGo.transform.SetParent(paletteVBox, false);
                var rt = btnGo.AddComponent<RectTransform>();
                rt.sizeDelta = new Vector2(0, 75f);
                var le = btnGo.AddComponent<LayoutElement>();
                le.preferredHeight = 75f;

                var bgImg = btnGo.AddComponent<Image>();
                bgImg.color = new Color(classColor.r * 0.3f, classColor.g * 0.3f, classColor.b * 0.3f, 0.85f);

                var btn = btnGo.AddComponent<Button>();
                var bcol = btn.colors;
                bcol.normalColor = bgImg.color;
                bcol.highlightedColor = classColor * 0.55f;
                bcol.selectedColor = classColor * 0.7f;
                btn.colors = bcol;

                UnitClass captured = uc;
                btn.onClick.AddListener(() => OnUnitClassSelected(captured));

                // Vertical layout inside button
                var vl = btnGo.AddComponent<VerticalLayoutGroup>();
                vl.childAlignment = TextAnchor.MiddleCenter;
                vl.childControlWidth = true; vl.childControlHeight = false;

                string icon = GetClassIcon(uc);
                MainMenuUI.CreateLabel(btnGo.transform, $"{icon}  {uc}", 26, Color.white, 34f);
                MainMenuUI.CreateLabel(btnGo.transform, $"x{count}", 24, classColor * 1.4f, 30f);
            }
        }

        private UnitClass? selectedClass = null;

        private void OnUnitClassSelected(UnitClass uc)
        {
            if (!isPlayerTurn) return;
            if (!playerQueue.Contains(uc)) return;

            selectedClass = uc;
            hexGrid.ClearHighlights();
            hexGrid.ShowSpawnZones();
            var spawnTiles = hexGrid.GetSpawnZoneTiles(true);
            hexGrid.HighlightMoveRange(spawnTiles);

            if (instructionLabel != null)
                instructionLabel.text = "Tap a highlighted tile to place your unit.";

            // Show unit stats
            var info = FindAnyObjectByType<UnitInfoPanel>();
            if (info != null) info.ShowUnitClassInfo(uc);
        }
        public bool TryPlaceUnit(HexTile tile)
        {
            if (!isPlayerTurn || !selectedClass.HasValue) return false;
            if (tile.coord.r >= 3 || !tile.IsWalkable || tile.CurrentUnit != null) return false;

            string unitId = "P_" + selectedClass.Value.ToString() + "_" + tile.coord.q + "_" + tile.coord.r;
            PlaceUnitOnTile(selectedClass.Value, tile, true, unitId);
            
            // Sync over network if in VsNetwork mode
            if (GamePhaseManager.Instance?.CurrentMode == GameMode.VsNetwork)
            {
                NetworkManager.Instance?.SendUnitPlaced(unitId, selectedClass.Value.ToString(), tile.coord.q, tile.coord.r);
                Debug.Log($"[PlacementUI] Sent network unit placement: id={unitId}, class={selectedClass.Value}, q={tile.coord.q}, r={tile.coord.r}");
            }

            playerQueue.Remove(selectedClass.Value);
            selectedClass = null;
            isPlayerTurn = false;

            hexGrid.ClearHighlights();
            if (instructionLabel != null)
                instructionLabel.text = "Opponent is placing...";

            // Hide stats panel
            FindAnyObjectByType<UnitInfoPanel>()?.HideUnitInfo(null);

            RefreshPalette();
            UpdateTurnUI();

            // Check if done
            if (playerQueue.Count == 0 && enemyQueue.Count == 0)
            {
                AllUnitsPlaced();
                return true;
            }

            // AI or network places
            bool isVsAI = GamePhaseManager.Instance?.CurrentMode == GameMode.VsAI;
            if (isVsAI)
                StartCoroutine(AIPlaceUnit());

            return true;
        }

        private IEnumerator AIPlaceUnit()
        {
            yield return new WaitForSeconds(0.55f);

            if (enemyQueue.Count > 0)
            {
                var uc = enemyQueue[Random.Range(0, enemyQueue.Count)];
                enemyQueue.Remove(uc);

                var availableTiles = hexGrid.GetSpawnZoneTiles(false);
                var ai = AI.AIController.Instance;
                HexTile chosenTile = ai != null
                    ? ai.ChoosePlacementTile(uc, availableTiles, null)
                    : (availableTiles.Count > 0 ? availableTiles[Random.Range(0, availableTiles.Count)] : null);

                if (chosenTile != null)
                {
                    string unitId = "E_" + uc.ToString() + "_" + chosenTile.coord.q + "_" + chosenTile.coord.r;
                    PlaceUnitOnTile(uc, chosenTile, false, unitId);

                    // VFX
                    if (VFX.ParticleManager.Instance != null)
                        VFX.ParticleManager.Instance.PlayBuffEffect(chosenTile.transform.position, new Color(1f, 0.3f, 0.3f));
                }
            }

            isPlayerTurn = true;
            RefreshPalette();
            UpdateTurnUI();
            hexGrid.ShowSpawnZones();

            if (instructionLabel != null)
                instructionLabel.text = "Select a unit to place from the left panel.";

            // Check done
            if (playerQueue.Count == 0 && enemyQueue.Count == 0)
                AllUnitsPlaced();
        }

        private void PlaceUnitOnTile(UnitClass uc, HexTile tile, bool isPlayer, string unitId)
        {
            var data = UnitData.CreateUnit(unitId, uc, isPlayer);

            var go = Instantiate(unitPrefab, tile.transform.position + Vector3.up * 0.5f, Quaternion.identity);
            if (GameManager.Instance != null && GameManager.Instance.unitContainer != null)
            {
                go.transform.SetParent(GameManager.Instance.unitContainer, true);
            }
            var unit = go.GetComponent<Unit>() ?? go.AddComponent<Unit>();
            unit.Initialize(data, tile, isPlayer);

            // Placement VFX
            if (VFX.ParticleManager.Instance != null)
            {
                Color c = isPlayer ? new Color(0.3f, 0.5f, 1f) : new Color(1f, 0.3f, 0.3f);
                VFX.ParticleManager.Instance.PlayBuffEffect(tile.transform.position, c);
            }
        }

        private void AllUnitsPlaced()
        {
            if (instructionLabel != null)
                instructionLabel.text = "All units placed! Starting battle...";
            if (turnIndicator != null)
            {
                turnIndicator.text = "All Units Placed!";
                turnIndicator.color = new Color(1.0f, 0.84f, 0.0f);
            }

            // Auto-start battle after a short delay
            StartCoroutine(AutoStartBattle());
        }

        private IEnumerator AutoStartBattle()
        {
            yield return new WaitForSeconds(1.0f);
            OnStartBattleClicked();
        }

        private void UpdateTurnUI()
        {
            if (turnIndicator != null)
            {
                turnIndicator.text = isPlayerTurn ? "Your Turn to Place" : "Opponent Placing...";
                turnIndicator.color = isPlayerTurn ? new Color(0.3f, 0.9f, 0.4f) : new Color(0.85f, 0.72f, 0.3f);
            }
        }

        private void OnStartBattleClicked()
        {
            hexGrid.ClearHighlights();
            panel.SetActive(false);
            FindAnyObjectByType<UnitInfoPanel>()?.HideUnitInfo(null);

            if (GamePhaseManager.Instance != null)
                GamePhaseManager.Instance.StartBattle();

            if (Turns.TurnManager.Instance != null)
                Turns.TurnManager.Instance.StartTurn();

            // Show combat log in ActionMenu
            if (ActionMenu.Instance != null)
                ActionMenu.Instance.AddLog("⚔  Battle started! Move your units and attack the enemy Commander.", new Color(0.9f, 0.84f, 0.4f));
        }

        private void OnLandscapeSelected(int idx)
        {
            // Notify any LandscapeManager or GameBoard
            var lm = FindAnyObjectByType<LandscapeManager>();
            if (lm != null) lm.ApplyLandscape(idx);
        }

        private string GetClassIcon(UnitClass uc)
        {
            switch (uc)
            {
                case UnitClass.Commander:   return "⭐";
                case UnitClass.Warrior:     return "⚔";
                case UnitClass.Knight:      return "🐎";
                case UnitClass.Mage:        return "🔮";
                case UnitClass.Archer:      return "🏹";
                case UnitClass.ShieldBearer:return "🛡";
                case UnitClass.Assassin:    return "🗡";
                case UnitClass.Healer:      return "✚";
                default: return "?";
            }
        }

        private void HandleUnitPlaced(UnitPlacedMsg msg)
        {
            Debug.Log($"[PlacementUI] Received OnUnitPlaced: id={msg.unitId}, class={msg.unitClass}, q={msg.tileQ}, r={msg.tileR}");
            if (System.Enum.TryParse<UnitClass>(msg.unitClass, out var uc))
            {
                int mirrorQ = hexGrid.boardSize - 1 - msg.tileQ;
                int mirrorR = hexGrid.boardSize - 1 - msg.tileR;
                var coord = new HexCoord(mirrorQ, mirrorR);
                if (hexGrid.Tiles.TryGetValue(coord, out var tile))
                {
                    string mappedUnitId = msg.unitId;
                    if (mappedUnitId.StartsWith("P_"))
                        mappedUnitId = "E_" + mappedUnitId.Substring(2);
                    else if (mappedUnitId.StartsWith("E_"))
                        mappedUnitId = "P_" + mappedUnitId.Substring(2);

                    PlaceUnitOnTile(uc, tile, false, mappedUnitId);
                    enemyQueue.Remove(uc);
                    
                    isPlayerTurn = true;
                    hexGrid.ClearHighlights();
                    RefreshPalette();
                    UpdateTurnUI();
                    hexGrid.ShowSpawnZones();
                    
                    if (instructionLabel != null)
                        instructionLabel.text = "Select a unit to place from the left panel.";
                    
                    // Check if done
                    if (playerQueue.Count == 0 && enemyQueue.Count == 0)
                    {
                        AllUnitsPlaced();
                    }
                }
            }
        }
    }
}
