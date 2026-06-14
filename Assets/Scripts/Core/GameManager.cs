using System.Collections.Generic;
using UnityEngine;
using TacticalFormation.Grid;
using TacticalFormation.Core;
using TacticalFormation.Data;

namespace TacticalFormation
{
    /// <summary>
    /// Bootstraps the game: initializes grid, managers, and coordinates all systems.
    /// Starts in Menu phase. Game flow is driven by GamePhaseManager.
    /// </summary>
    public class GameManager : MonoBehaviour
    {
        [Header("References")]
        public Grid.HexGrid hexGrid;
        public GameObject unitPrefab;
        public Transform unitContainer;

        public static GameManager Instance { get; private set; }

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
        }

        private void Start()
        {
            // Initialize grid
            hexGrid.Initialize();

            // Center camera on board
            if (CameraController.Instance != null)
                CameraController.Instance.CenterOnBoard(hexGrid.GetBoardCenter());

            // Initialize UI panels
            Canvas canvas = FindAnyObjectByType<Canvas>();
            if (canvas != null)
            {
                var scaler = canvas.GetComponent<UnityEngine.UI.CanvasScaler>();
                if (scaler == null) scaler = canvas.gameObject.AddComponent<UnityEngine.UI.CanvasScaler>();
                scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1920, 1080);
                scaler.screenMatchMode = UnityEngine.UI.CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
                scaler.matchWidthOrHeight = 0.5f;

                var mainMenu = FindAnyObjectByType<UI.MainMenuUI>();
                if (mainMenu != null) mainMenu.Initialize(canvas);

                var instructions = FindAnyObjectByType<UI.InstructionsUI>();
                if (instructions != null) instructions.Initialize(canvas.transform);

                var lobby = FindAnyObjectByType<UI.NetworkLobbyUI>();
                if (lobby != null) lobby.Initialize(canvas.transform);

                var placement = FindAnyObjectByType<UI.PlacementUI>();
                if (placement != null) placement.Initialize(canvas.transform, hexGrid, unitPrefab);

                var actionMenu = FindAnyObjectByType<UI.ActionMenu>();
                if (actionMenu != null) actionMenu.Initialize(canvas.transform);

                var unitInfo = FindAnyObjectByType<UI.UnitInfoPanel>();
                if (unitInfo != null) unitInfo.Initialize(canvas.transform);

                var gameOver = FindAnyObjectByType<UI.GameOverUI>();
                if (gameOver != null) gameOver.Initialize(canvas.transform);
            }

            // Start at menu
            if (GamePhaseManager.Instance != null)
                GamePhaseManager.Instance.TransitionTo(GamePhase.Menu);

            // Initialize landscape manager
            var landscape = FindAnyObjectByType<LandscapeManager>();
            if (landscape == null)
            {
                var lmGo = new GameObject("LandscapeManager");
                landscape = lmGo.AddComponent<LandscapeManager>();
                landscape.hexGrid = hexGrid;
            }
        }

        /// <summary>Get the unit prefab for spawning.</summary>
        public GameObject GetUnitPrefab() => unitPrefab;

        /// <summary>Destroys all existing units and clears references on tiles and TurnManager lists.</summary>
        public void ResetGame()
        {
            // Destroy all children of unitContainer
            if (unitContainer != null)
            {
                foreach (Transform child in unitContainer)
                {
                    if (child != null && child.gameObject != null)
                    {
                        Destroy(child.gameObject);
                    }
                }
            }

            // Destroy all Unit GameObjects in the scene (including inactive ones)
            var units = FindObjectsByType<Units.Unit>(FindObjectsInactive.Include);
            foreach (var u in units)
            {
                if (u != null && u.gameObject != null)
                {
                    Destroy(u.gameObject);
                }
            }

            // Clear references and highlights on all HexTiles
            if (hexGrid != null && hexGrid.Tiles != null)
            {
                foreach (var tile in hexGrid.Tiles.Values)
                {
                    if (tile != null)
                    {
                        tile.SetUnit(null);
                        tile.SetState(TileState.Normal);
                    }
                }
                hexGrid.ClearHighlights();
            }

            // Clear active units tracked in TurnManager lists
            if (Turns.TurnManager.Instance != null)
            {
                Turns.TurnManager.Instance.ResetTurnManager();
            }
        }
    }
}
