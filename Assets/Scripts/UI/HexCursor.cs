using UnityEngine;
using TacticalFormation.Turns;
using TacticalFormation.Core;

namespace TacticalFormation.Grid
{
    /// <summary>
    /// Handles mouse/touch input on the hex grid.
    /// Routes clicks based on game phase and turn state.
    /// </summary>
    public class HexCursor : MonoBehaviour
    {
        private HexTile hoveredTile;
        private Camera mainCam;

        private Vector3 clickStartPos;
        private bool isClickEligible;
        private bool hasDragged;
        private const float dragThreshold = 10f;

        private void Start()
        {
            mainCam = Camera.main;
        }

        private void Update()
        {
            if (mainCam == null) mainCam = Camera.main;
            if (mainCam == null) return;

            // Don't process input during animations or enemy turn
            if (TurnManager.Instance != null &&
                TurnManager.Instance.CurrentTurnState == TurnManager.TurnState.Animating)
                return;

            // Check if over UI
            if (UnityEngine.EventSystems.EventSystem.current != null &&
                UnityEngine.EventSystems.EventSystem.current.IsPointerOverGameObject())
                return;

            HandleInput();
        }

        private void HandleInput()
        {
            bool pressStarted = false;
            bool pressEnded = false;
            Vector3 inputPos = Input.mousePosition;

            // Touch support
            if (Input.touchCount > 0)
            {
                var touch = Input.GetTouch(0);
                if (Input.touchCount > 1)
                {
                    isClickEligible = false;
                    return; // Ignore multi-touch (zoom/pan)
                }
                inputPos = touch.position;
                if (touch.phase == TouchPhase.Began) pressStarted = true;
                else if (touch.phase == TouchPhase.Ended) pressEnded = true;
            }
            else
            {
                if (Input.GetMouseButtonDown(0)) pressStarted = true;
                else if (Input.GetMouseButtonUp(0)) pressEnded = true;
            }

            if (pressStarted)
            {
                if (UnityEngine.EventSystems.EventSystem.current != null &&
                    UnityEngine.EventSystems.EventSystem.current.IsPointerOverGameObject())
                {
                    isClickEligible = false;
                }
                else
                {
                    isClickEligible = true;
                    clickStartPos = inputPos;
                    hasDragged = false;
                }
            }

            if (isClickEligible)
            {
                if (Vector3.Distance(inputPos, clickStartPos) > dragThreshold)
                {
                    hasDragged = true;
                    isClickEligible = false;
                }
            }

            // Always update hover tile regardless of click eligibility
            Ray ray = mainCam.ScreenPointToRay(inputPos);
            HexTile tileUnderMouse = null;
            if (Physics.Raycast(ray, out RaycastHit hit))
            {
                tileUnderMouse = hit.collider.GetComponent<HexTile>();
                if (tileUnderMouse == null)
                {
                    var unit = hit.collider.GetComponentInParent<Units.Unit>();
                    if (unit != null)
                    {
                        tileUnderMouse = unit.CurrentTile;
                    }
                }
            }

            // Hover highlighting
            if (tileUnderMouse != hoveredTile)
            {
                if (hoveredTile != null && hoveredTile.CurrentState == TileState.Hovered)
                    hoveredTile.SetState(TileState.Normal);
                hoveredTile = tileUnderMouse;
                if (tileUnderMouse != null && tileUnderMouse.CurrentState == TileState.Normal)
                    tileUnderMouse.SetState(TileState.Hovered);
            }

            // Process click on release
            if (pressEnded && isClickEligible && !hasDragged)
            {
                isClickEligible = false;
                if (tileUnderMouse != null)
                {
                    HandleTileClick(tileUnderMouse);
                }
                else
                {
                    // Clicked off-board
                    if (TurnManager.Instance != null && GamePhaseManager.Instance != null &&
                        GamePhaseManager.Instance.CurrentPhase == GamePhase.Battle)
                    {
                        TurnManager.Instance.DeselectUnit();
                    }
                }
            }
        }

        private void HandleTileClick(HexTile tile)
        {
            var gpm = GamePhaseManager.Instance;
            if (gpm == null) return;

            switch (gpm.CurrentPhase)
            {
                case GamePhase.Placement:
                    HandlePlacementClick(tile);
                    break;
                case GamePhase.Battle:
                    HandleBattleClick(tile);
                    break;
            }
        }

        private void HandlePlacementClick(HexTile tile)
        {
            var placementUI = FindAnyObjectByType<UI.PlacementUI>();
            if (placementUI != null && placementUI.IsPlacementActive)
            {
                placementUI.TryPlaceUnit(tile);
            }
        }

        private void HandleBattleClick(HexTile tile)
        {
            var tm = TurnManager.Instance;
            if (tm == null || tm.CurrentPhase != TurnManager.Phase.PlayerTurn) return;

            if (tile.CurrentUnit != null)
            {
                // Show info for clicked unit (either friendly or enemy, commandable or not)
                var info = FindAnyObjectByType<UI.UnitInfoPanel>();
                if (info != null)
                {
                    info.ShowUnitInfo(tile.CurrentUnit);
                }

                if (tile.CurrentUnit.isPlayerUnit)
                {
                    // Select/switch friendly unit
                    if (tm.SelectedUnit != tile.CurrentUnit)
                    {
                        if (tm.AbilityModeActive && tm.SelectedUnit != null && tm.SelectedUnit.stats.unitClass == TacticalFormation.Data.UnitClass.Healer)
                        {
                            tm.TryAttackUnit(tile.CurrentUnit);
                        }
                        else
                        {
                            tm.DeselectUnit();
                            tm.SelectUnit(tile.CurrentUnit);
                        }
                    }
                }
                else
                {
                    // Enemy unit clicked — attempt attack
                    if (tm.SelectedUnit != null)
                    {
                        tm.TryAttackUnit(tile.CurrentUnit);
                    }
                }
            }
            else
            {
                if (tm.SelectedUnit != null)
                {
                    if (tile.IsWalkable)
                    {
                        // Empty walkable tile — attempt move
                        tm.TryMoveUnit(tile);
                    }
                }
                else
                {
                    // Clicked an empty tile with no selection - hide info panel
                    var info = FindAnyObjectByType<UI.UnitInfoPanel>();
                    if (info != null)
                    {
                        info.HideUnitInfo(null);
                    }
                }
            }
        }
    }
}
