using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using TacticalFormation.Grid;

namespace TacticalFormation.Units
{
    /// <summary>
    /// Handles unit movement logic on the hex grid.
    /// </summary>
    public class UnitMover : MonoBehaviour
    {
        public static UnitMover Instance { get; private set; }

        private Unit selectedUnit;
        private HexGrid hexGrid;
        private List<HexTile> moveRangeTiles = new List<HexTile>();
        private bool isMoving;

        public Unit SelectedUnit
        {
            get => selectedUnit;
            set
            {
                if (selectedUnit != null && selectedUnit != value)
                    selectedUnit.Select(false);
                selectedUnit = value;
                if (selectedUnit != null)
                {
                    selectedUnit.Select(true);
                    CalculateMoveRange();
                }
            }
        }

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            hexGrid = FindAnyObjectByType<HexGrid>();
        }

        private void CalculateMoveRange()
        {
            moveRangeTiles.Clear();
            if (SelectedUnit == null || SelectedUnit.CurrentTile == null) return;
            // Use GetEffectiveMoveRange so this list matches the highlights shown in TurnManager.SelectUnit
            int range = SelectedUnit.stats.GetEffectiveMoveRange(SelectedUnit.CurrentTile);
            moveRangeTiles = hexGrid.GetTilesInRange(SelectedUnit.CurrentTile, range);
        }

        public bool CanMoveTo(HexTile tile)
        {
            return !isMoving && SelectedUnit != null && moveRangeTiles.Contains(tile);
        }

        public void MoveTo(HexTile targetTile, System.Action onComplete = null)
        {
            if (!CanMoveTo(targetTile)) { onComplete?.Invoke(); return; }
            StartCoroutine(MoveCoroutine(targetTile, onComplete));
        }

        private IEnumerator MoveCoroutine(HexTile target, System.Action onComplete)
        {
            isMoving = true;
            var unit = SelectedUnit;
            if (unit == null) { isMoving = false; onComplete?.Invoke(); yield break; }

            // Animate step-by-step along shortest path
            var path = FindPath(unit.CurrentTile, target, unit.stats.moveRange);
            foreach (var step in path)
            {
                if (unit == null) break;
                unit.MoveTo(step);
                yield return new WaitForSeconds(0.25f);
            }

            isMoving = false;
            onComplete?.Invoke();
        }

        /// <summary>
        /// Simple BFS pathfinding within movement range.
        /// </summary>
        private List<HexTile> FindPath(HexTile start, HexTile end, int maxSteps)
        {
            var path = new List<HexTile>();
            var parent = new Dictionary<HexCoord, HexCoord>();
            var pathDist = new Dictionary<HexCoord, int>();
            var queue = new Queue<HexCoord>();

            queue.Enqueue(start.coord);
            pathDist[start.coord] = 0;

            while (queue.Count > 0)
            {
                var current = queue.Dequeue();
                int currentSteps = pathDist[current];

                if (current == end.coord)
                {
                    // Reconstruct path
                    var coord = end.coord;
                    while (coord != start.coord)
                    {
                        path.Insert(0, hexGrid.GetTile(coord));
                        coord = parent[coord];
                    }
                    return path;
                }

                if (currentSteps >= maxSteps) continue; // Don't expand beyond range

                foreach (var dir in HexTile.Directions)
                {
                    var neighbor = current + dir;
                    if (hexGrid.GetTile(neighbor)?.IsWalkable == true)
                    {
                        if (!pathDist.ContainsKey(neighbor))
                        {
                            pathDist[neighbor] = currentSteps + 1;
                            parent[neighbor] = current;
                            queue.Enqueue(neighbor);
                        }
                    }
                }
            }
            return path;
        }

        public void ClearSelection()
        {
            if (SelectedUnit != null)
                SelectedUnit.Select(false);
            selectedUnit = null;
            moveRangeTiles.Clear();
        }

        public List<HexTile> GetMoveRangeTiles() => moveRangeTiles;

        public void RefreshMoveRange()
        {
            CalculateMoveRange();
        }
    }
}
