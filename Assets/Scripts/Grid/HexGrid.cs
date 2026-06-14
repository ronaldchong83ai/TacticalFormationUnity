using System.Collections.Generic;
using UnityEngine;

namespace TacticalFormation.Grid
{
    /// <summary>
    /// Hex grid using axial coordinates (flat-top hexes).
    /// q = column, r = row. s = -q-r (cube third axis, implicit).
    /// </summary>
    public class HexGrid : MonoBehaviour
    {
        public static HexGrid Instance;
        private void Awake() { Instance = this; }

        [Header("Grid Config")]
        public int boardSize = 8;
        public float hexWidth = 1f;
        public float hexHeight = 1f;
        public GameObject hexTilePrefab;
        public Transform tileContainer;

        private Dictionary<HexCoord, HexTile> tiles = new Dictionary<HexCoord, HexTile>();
        private List<HexTile> highlightedTiles = new List<HexTile>();

        public IReadOnlyDictionary<HexCoord, HexTile> Tiles => tiles;
        public int TileCount => tiles.Count;
        public int Width => boardSize;
        public int Height => boardSize;

        /// <summary>Return all tiles as an enumerable for iteration.</summary>
        public IEnumerable<HexTile> GetAllTiles() => tiles.Values;

        public void Initialize()
        {
            Clear();
            BuildGrid();
        }

        private void BuildGrid()
        {
            for (int r = 0; r < boardSize; r++)
            {
                for (int q = 0; q < boardSize; q++)
                {
                    HexCoord coord = new HexCoord(q, r);
                    Vector3 pos = HexToWorld(coord);
                    var go = Instantiate(hexTilePrefab, pos, Quaternion.identity, tileContainer);
                    var tile = go.GetComponent<HexTile>();
                    tile.coord = coord;
                    tile.InitVisuals();
                    tiles[coord] = tile;
                }
            }
        }

        public Vector3 HexToWorld(HexCoord coord)
        {
            float x = hexWidth * coord.q;
            float z = hexHeight * coord.r;
            return new Vector3(x, 0, z);
        }

        public HexCoord WorldToHex(Vector3 worldPos)
        {
            float q = worldPos.x / hexWidth;
            float r = worldPos.z / hexHeight;
            return new HexCoord(Mathf.RoundToInt(q), Mathf.RoundToInt(r));
        }

        public HexTile GetTile(HexCoord coord)
        {
            tiles.TryGetValue(coord, out HexTile tile);
            return tile;
        }

        public HexTile GetTileAtPosition(Vector3 worldPos)
        {
            HexCoord coord = WorldToHex(worldPos);
            return GetTile(coord);
        }

        /// <summary>BFS: return all walkable tiles within steps of origin, excluding tiles occupied by enemies.</summary>
        public List<HexTile> GetTilesInRange(HexTile origin, int steps)
        {
            var result = new List<HexTile>();
            if (origin == null) return result;

            var frontier = new Queue<HexCoord>();
            var pathDist = new Dictionary<HexCoord, int>();
            frontier.Enqueue(origin.coord);
            pathDist[origin.coord] = 0;

            while (frontier.Count > 0)
            {
                var current = frontier.Dequeue();
                int currentSteps = pathDist[current];
                var currentTile = GetTile(current);
                if (currentTile != null && current != origin.coord) result.Add(currentTile);
                if (currentSteps >= steps) continue;

                foreach (var dir in HexTile.Directions)
                {
                    var next = current + dir;
                    if (tiles.TryGetValue(next, out HexTile t) && t.IsWalkable)
                    {
                        if (!pathDist.ContainsKey(next))
                        {
                            pathDist[next] = currentSteps + 1;
                            frontier.Enqueue(next);
                        }
                    }
                }
            }
            return result;
        }

        /// <summary>Get tiles within Chebyshev distance (for attack/ability range, ignoring obstacles).</summary>
        public List<HexTile> GetTilesInRadius(HexTile origin, int radius)
        {
            var result = new List<HexTile>();
            if (origin == null) return result;

            foreach (var kvp in tiles)
            {
                int dist = HexCoord.Distance(origin.coord, kvp.Key);
                if (dist >= 1 && dist <= radius)
                {
                    result.Add(kvp.Value);
                }
            }
            return result;
        }

        /// <summary>Get tiles within Chebyshev distance (includes diagonals, for Warrior attack range).</summary>
        public List<HexTile> GetTilesInChebyshevRadius(HexTile origin, int radius)
        {
            var result = new List<HexTile>();
            if (origin == null) return result;

            foreach (var kvp in tiles)
            {
                int dq = kvp.Key.q - origin.coord.q;
                int dr = kvp.Key.r - origin.coord.r;
                int chebyshevDist = Mathf.Max(Mathf.Abs(dq), Mathf.Abs(dr));
                if (chebyshevDist >= 1 && chebyshevDist <= radius)
                {
                    result.Add(kvp.Value);
                }
            }
            return result;
        }

        public List<HexCoord> GetNeighbors(HexCoord coord)
        {
            var neighbors = new List<HexCoord>();
            foreach (var dir in HexTile.Directions)
            {
                var next = coord + dir;
                if (tiles.ContainsKey(next)) neighbors.Add(next);
            }
            return neighbors;
        }

        /// <summary>Get all 8 neighbors including diagonals (for Warrior Whirlwind).</summary>
        public List<HexCoord> GetNeighborsAllDirections(HexCoord coord)
        {
            var neighbors = new List<HexCoord>();
            // Orthogonal + diagonal directions
            var allDirs = new HexCoord[]
            {
                new HexCoord(1, 0), new HexCoord(-1, 0),
                new HexCoord(0, 1), new HexCoord(0, -1),
                new HexCoord(1, 1), new HexCoord(-1, -1),
                new HexCoord(1, -1), new HexCoord(-1, 1),
            };
            foreach (var dir in allDirs)
            {
                var next = coord + dir;
                if (tiles.ContainsKey(next)) neighbors.Add(next);
            }
            return neighbors;
        }

        /// <summary>Show spawn zones on the board.</summary>
        public void ShowSpawnZones()
        {
            ClearHighlights();
            foreach (var kvp in tiles)
            {
                if (kvp.Key.r < 3)
                    kvp.Value.SetState(TileState.SpawnZoneP1);
                else if (kvp.Key.r >= boardSize - 3)
                    kvp.Value.SetState(TileState.SpawnZoneP2);
            }
        }

        /// <summary>Highlight specific tiles for movement range.</summary>
        public void HighlightMoveRange(List<HexTile> rangeTiles)
        {
            foreach (var tile in rangeTiles)
            {
                tile.SetState(TileState.MoveRange);
                highlightedTiles.Add(tile);
            }
        }

        /// <summary>Highlight specific tiles for attack range.</summary>
        public void HighlightAttackRange(List<HexTile> rangeTiles, TacticalFormation.Units.Unit attacker)
        {
            foreach (var tile in rangeTiles)
            {
                if (tile.CurrentUnit != null && tile.CurrentUnit.isPlayerUnit != attacker.isPlayerUnit)
                {
                    tile.SetState(TileState.AttackRange);
                    highlightedTiles.Add(tile);
                }
            }
        }

        /// <summary>Highlight specific tiles for ability range.</summary>
        public void HighlightAbilityRange(List<HexTile> rangeTiles)
        {
            foreach (var tile in rangeTiles)
            {
                tile.SetState(TileState.AbilityRange);
                highlightedTiles.Add(tile);
            }
        }

        /// <summary>Clear all tile highlights.</summary>
        public void ClearHighlights()
        {
            foreach (var tile in highlightedTiles)
            {
                tile.SetState(TileState.Normal);
            }
            highlightedTiles.Clear();
            // Also clear spawn zones
            foreach (var kvp in tiles)
            {
                if (kvp.Value.CurrentState != TileState.Normal)
                    kvp.Value.SetState(TileState.Normal);
            }
        }

        /// <summary>Get all empty tiles in a spawn zone.</summary>
        public List<HexTile> GetSpawnZoneTiles(bool isPlayer)
        {
            var result = new List<HexTile>();
            foreach (var kvp in tiles)
            {
                bool inZone = isPlayer ? kvp.Key.r < 3 : kvp.Key.r >= boardSize - 3;
                if (inZone && kvp.Value.IsWalkable)
                    result.Add(kvp.Value);
            }
            return result;
        }

        public void Clear()
        {
            tiles.Clear();
            highlightedTiles.Clear();
            if (tileContainer == null) return;
            for (int i = tileContainer.childCount - 1; i >= 0; i--)
                DestroyImmediate(tileContainer.GetChild(i).gameObject);
        }

        /// <summary>Get the center of the board in world space.</summary>
        public Vector3 GetBoardCenter()
        {
            HexCoord center = new HexCoord(boardSize / 2, boardSize / 2);
            return HexToWorld(center);
        }
    }
}
