using System.Collections.Generic;
using UnityEngine;
using TacticalFormation.Units;

namespace TacticalFormation.Grid
{
    public enum TileState
    {
        Normal,
        SpawnZoneP1,
        SpawnZoneP2,
        MoveRange,
        AttackRange,
        AbilityRange,
        Hovered,
        Selected
    }

    public enum TileHazard
    {
        None,
        Mud,
        Lava
    }

    /// <summary>
    /// Represents a single hex tile on the board.
    /// </summary>
    public class HexTile : MonoBehaviour
    {
        public HexCoord coord;
        public bool IsWalkable { get; set; } = true;
        public bool IsHighlighted { get; set; }
        public Unit CurrentUnit { get; private set; }
        public TileState CurrentState { get; private set; } = TileState.Normal;
        public TileHazard Hazard { get; set; } = TileHazard.None;

        private MeshRenderer meshRenderer;
        private Color baseColor = new Color(0.85f, 0.85f, 0.85f);
        private Color targetColor;
        private bool isTransitioning;
        private float transitionTime;

        private static readonly Color SpawnP1Color = new Color(0.3f, 0.5f, 0.8f, 0.5f);
        private static readonly Color SpawnP2Color = new Color(0.8f, 0.3f, 0.3f, 0.5f);
        private static readonly Color MoveColor = new Color(0.2f, 0.8f, 0.4f, 0.7f);
        private static readonly Color AttackColor = new Color(0.9f, 0.2f, 0.2f, 0.7f);
        private static readonly Color AbilityColor = new Color(0.6f, 0.3f, 0.9f, 0.7f);
        private static readonly Color HoverColor = new Color(1f, 0.9f, 0.3f, 0.6f);
        private static readonly Color SelectedColor = new Color(1f, 1f, 0.5f, 0.8f);
        private static readonly Color NormalLight = new Color(0.88f, 0.88f, 0.85f);
        private static readonly Color NormalDark = new Color(0.78f, 0.78f, 0.75f);

        public static int Distance(HexTile a, HexTile b) => HexCoord.Distance(a.coord, b.coord);

        private void Awake()
        {
            meshRenderer = GetComponent<MeshRenderer>();
            
            // Add a thick BoxCollider for easy raycasting/selection
            var existingCol = GetComponent<Collider>();
            if (existingCol != null && !(existingCol is BoxCollider)) Destroy(existingCol);
            var box = GetComponent<BoxCollider>();
            if (box == null) box = gameObject.AddComponent<BoxCollider>();
            box.size = new Vector3(1.1f, 0.2f, 1.1f);
            box.center = new Vector3(0, 0, 0);
        }

        public void InitVisuals()
        {
            if (meshRenderer == null) meshRenderer = GetComponent<MeshRenderer>();
            // Checkerboard pattern based on coordinates
            bool isLight = (coord.q + coord.r) % 2 == 0;
            baseColor = isLight ? NormalLight : NormalDark;
            SetColor(baseColor);
        }

        public void SetBaseColor(Color color)
        {
            baseColor = color;
            if (CurrentState == TileState.Normal) SetColor(baseColor);
        }

        public void ApplyHazardVisuals()
        {
            if (Hazard == TileHazard.Lava)
            {
                baseColor = new Color(0.8f, 0.25f, 0.15f); // Dark orange/red
                SetColor(baseColor);
            }
            else if (Hazard == TileHazard.Mud)
            {
                baseColor = new Color(0.4f, 0.3f, 0.2f); // Muddy brown
                SetColor(baseColor);
            }
        }

        public void SetUnit(Unit unit)
        {
            CurrentUnit = unit;
            IsWalkable = unit == null;
        }

        public void SetState(TileState state)
        {
            CurrentState = state;
            switch (state)
            {
                case TileState.Normal:
                    TransitionToColor(baseColor);
                    break;
                case TileState.SpawnZoneP1:
                    TransitionToColor(SpawnP1Color);
                    break;
                case TileState.SpawnZoneP2:
                    TransitionToColor(SpawnP2Color);
                    break;
                case TileState.MoveRange:
                    TransitionToColor(MoveColor);
                    break;
                case TileState.AttackRange:
                    TransitionToColor(AttackColor);
                    break;
                case TileState.AbilityRange:
                    TransitionToColor(AbilityColor);
                    break;
                case TileState.Hovered:
                    TransitionToColor(HoverColor);
                    break;
                case TileState.Selected:
                    TransitionToColor(SelectedColor);
                    break;
            }
        }

        public void SetColor(Color color)
        {
            if (meshRenderer != null && meshRenderer.material != null)
                meshRenderer.material.color = color;
            isTransitioning = false;
        }

        private void TransitionToColor(Color color)
        {
            targetColor = color;
            isTransitioning = true;
            transitionTime = 0f;
        }

        private void Update()
        {
            if (isTransitioning && meshRenderer != null && meshRenderer.material != null)
            {
                transitionTime += Time.deltaTime * 5f;
                meshRenderer.material.color = Color.Lerp(meshRenderer.material.color, targetColor, transitionTime);
                if (transitionTime >= 1f)
                {
                    meshRenderer.material.color = targetColor;
                    isTransitioning = false;
                }
            }
        }

        /// <summary>
        /// Get all 4 neighbor orthogonal directions for a square grid.
        /// </summary>
        public static HexCoord[] Directions => new HexCoord[]
        {
            new HexCoord(1, 0), new HexCoord(-1, 0),
            new HexCoord(0, 1), new HexCoord(0, -1)
        };
    }
}
