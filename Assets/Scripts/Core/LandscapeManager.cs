using UnityEngine;
using TacticalFormation.Grid;

namespace TacticalFormation
{
    /// <summary>
    /// Manages 4 landscape themes (Plains / Desert / Snow / Volcanic).
    /// Changes tile tint, ground plane color, and spawns decorative props
    /// outside the play area to match the Godot V2 GameBoard apply_landscape() feature.
    /// </summary>
    public class LandscapeManager : MonoBehaviour
    {
        public static LandscapeManager Instance { get; private set; }

        [Header("References")]
        public HexGrid hexGrid;

        // ── Theme Data ────────────────────────────────────────────────────────
        private static readonly string[] ThemeNames = { "Plains", "Desert", "Snow", "Volcanic" };

        // Ground plane color for each theme
        private static readonly Color[] GroundColors = {
            new Color(0.22f, 0.38f, 0.18f),   // Plains — dark green
            new Color(0.65f, 0.52f, 0.24f),   // Desert — sandy tan
            new Color(0.82f, 0.88f, 0.95f),   // Snow — cool white-blue
            new Color(0.22f, 0.08f, 0.08f),   // Volcanic — dark char
        };

        // Tile tint for each theme
        private static readonly Color[] TileColors = {
            new Color(0.28f, 0.52f, 0.24f),   // Plains
            new Color(0.72f, 0.58f, 0.28f),   // Desert
            new Color(0.72f, 0.82f, 0.90f),   // Snow
            new Color(0.32f, 0.14f, 0.14f),   // Volcanic
        };

        private int activeTheme = 0;
        private GameObject groundPlane;
        private GameObject propsRoot;

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
        }

        private void Start()
        {
            BuildGroundPlane();
            ApplyLandscape(0); // Default: Plains
        }

        // ── Ground Plane ──────────────────────────────────────────────────────
        private void BuildGroundPlane()
        {
            groundPlane = GameObject.CreatePrimitive(PrimitiveType.Plane);
            groundPlane.name = "GroundPlane";
            groundPlane.transform.localScale = new Vector3(3.5f, 1f, 3.5f);
            groundPlane.transform.position = new Vector3(0, -0.1f, 0);
            Destroy(groundPlane.GetComponent<Collider>());
            groundPlane.GetComponent<MeshRenderer>().material = new Material(Shader.Find("Standard"));
        }

        // ── Apply Theme ───────────────────────────────────────────────────────
        public void ApplyLandscape(int themeIndex)
        {
            activeTheme = Mathf.Clamp(themeIndex, 0, 3);

            // Update ground plane
            if (groundPlane != null)
            {
                var mr = groundPlane.GetComponent<MeshRenderer>();
                if (mr != null) mr.material.color = GroundColors[activeTheme];
            }

            // Retint hex tiles
            if (hexGrid != null)
            {
                foreach (var tile in hexGrid.GetAllTiles())
                {
                    if (tile == null) continue;
                    var mr = tile.GetComponent<MeshRenderer>();
                    if (mr == null) continue;

                    Color baseTile = TileColors[activeTheme];
                    bool isSpawnA = tile.coord.r < 3;
                    bool isSpawnB = tile.coord.r >= hexGrid.Height - 3;

                    // Reset hazard
                    tile.Hazard = TileHazard.None;

                    Color tint = isSpawnA ? baseTile * 0.78f + Color.blue * 0.12f :
                                 isSpawnB ? baseTile * 0.78f + Color.red * 0.12f :
                                            baseTile;
                    
                    tile.SetBaseColor(tint);
                    tile.ApplyHazardVisuals();
                }
            }

            // Rebuild decorative props
            if (propsRoot != null) Destroy(propsRoot);
            propsRoot = new GameObject("LandscapeProps");
            SpawnProps(activeTheme);
        }

        // ── Props Spawning ────────────────────────────────────────────────────
        private void SpawnProps(int theme)
        {
            // Props are placed just outside the board bounds (decorative only)
            float boardRadius = hexGrid != null ? hexGrid.Width * 0.7f + 0.5f : 6f;

            switch (theme)
            {
                case 0: SpawnPlains(boardRadius); break;
                case 1: SpawnDesert(boardRadius); break;
                case 2: SpawnSnow(boardRadius); break;
                case 3: SpawnVolcanic(boardRadius); break;
            }
        }

        private void SpawnPlains(float r)
        {
            Vector3 center = hexGrid != null ? hexGrid.GetBoardCenter() : Vector3.zero;
            // Trees (cylinder trunk + sphere canopy)
            for (int i = 0; i < 12; i++)
            {
                float angle = i * 30f;
                float dist  = r + Random.Range(0.5f, 2.2f);
                Vector3 pos = center + new Vector3(Mathf.Sin(angle * Mathf.Deg2Rad) * dist, 0, Mathf.Cos(angle * Mathf.Deg2Rad) * dist);

                var trunk = CreateProp(PrimitiveType.Cylinder, pos + Vector3.up * 0.4f,
                    new Vector3(0.12f, 0.45f, 0.12f), new Color(0.35f, 0.22f, 0.10f));
                var canopy = CreateProp(PrimitiveType.Sphere, pos + Vector3.up * 1.1f,
                    new Vector3(0.55f, 0.55f, 0.55f), new Color(0.18f, 0.55f, 0.18f));
            }
        }

        private void SpawnDesert(float r)
        {
            Vector3 center = hexGrid != null ? hexGrid.GetBoardCenter() : Vector3.zero;
            // Cacti — tall thin cylinder with short arms
            for (int i = 0; i < 8; i++)
            {
                float angle = i * 45f;
                float dist  = r + Random.Range(0.5f, 2.0f);
                Vector3 pos = center + new Vector3(Mathf.Sin(angle * Mathf.Deg2Rad) * dist, 0, Mathf.Cos(angle * Mathf.Deg2Rad) * dist);

                CreateProp(PrimitiveType.Cylinder, pos + Vector3.up * 0.5f,
                    new Vector3(0.12f, 0.55f, 0.12f), new Color(0.22f, 0.55f, 0.22f));
                CreateProp(PrimitiveType.Cylinder, pos + new Vector3(0.18f, 0.55f, 0f),
                    new Vector3(0.07f, 0.18f, 0.07f), new Color(0.22f, 0.55f, 0.22f));
            }
            // Sand dunes
            for (int i = 0; i < 6; i++)
            {
                float angle = i * 60f + 15f;
                float dist  = r + 1.5f;
                Vector3 pos = center + new Vector3(Mathf.Sin(angle * Mathf.Deg2Rad) * dist, -0.1f, Mathf.Cos(angle * Mathf.Deg2Rad) * dist);
                CreateProp(PrimitiveType.Sphere, pos,
                    new Vector3(1.2f, 0.25f, 0.85f), new Color(0.72f, 0.62f, 0.35f));
            }
        }

        private void SpawnSnow(float r)
        {
            Vector3 center = hexGrid != null ? hexGrid.GetBoardCenter() : Vector3.zero;
            // Snow-capped trees (cylinder trunk + white sphere)
            for (int i = 0; i < 14; i++)
            {
                float angle = i * 25.7f;
                float dist  = r + Random.Range(0.4f, 2.0f);
                Vector3 pos = center + new Vector3(Mathf.Sin(angle * Mathf.Deg2Rad) * dist, 0, Mathf.Cos(angle * Mathf.Deg2Rad) * dist);

                CreateProp(PrimitiveType.Cylinder, pos + Vector3.up * 0.4f,
                    new Vector3(0.1f, 0.45f, 0.1f), new Color(0.28f, 0.18f, 0.1f));
                CreateProp(PrimitiveType.Sphere, pos + Vector3.up * 1.05f,
                    new Vector3(0.5f, 0.5f, 0.5f), new Color(0.92f, 0.95f, 1.0f));
            }
            // Ice crystals
            for (int i = 0; i < 5; i++)
            {
                float angle = i * 72f;
                float dist  = r + 0.8f;
                Vector3 pos = center + new Vector3(Mathf.Sin(angle * Mathf.Deg2Rad) * dist, 0, Mathf.Cos(angle * Mathf.Deg2Rad) * dist);
                CreateProp(PrimitiveType.Cube, pos + Vector3.up * 0.4f,
                    new Vector3(0.18f, 0.8f, 0.18f), new Color(0.6f, 0.85f, 0.95f, 0.7f));
                CreateProp(PrimitiveType.Cube, pos + Vector3.up * 0.25f,
                    new Vector3(0.26f, 0.12f, 0.26f), new Color(0.6f, 0.85f, 0.95f, 0.7f));
            }
        }

        private void SpawnVolcanic(float r)
        {
            Vector3 center = hexGrid != null ? hexGrid.GetBoardCenter() : Vector3.zero;
            // Dark rocks
            for (int i = 0; i < 10; i++)
            {
                float angle = i * 36f;
                float dist  = r + Random.Range(0.3f, 1.8f);
                Vector3 pos = center + new Vector3(Mathf.Sin(angle * Mathf.Deg2Rad) * dist, 0, Mathf.Cos(angle * Mathf.Deg2Rad) * dist);
                CreateProp(PrimitiveType.Sphere, pos + Vector3.up * 0.25f,
                    new Vector3(Random.Range(0.3f, 0.7f), Random.Range(0.2f, 0.45f), Random.Range(0.3f, 0.65f)),
                    new Color(0.18f, 0.08f, 0.08f));
            }
            // Lava glow pools (flat cylinders with orange emissive)
            for (int i = 0; i < 5; i++)
            {
                float angle = i * 72f + 20f;
                float dist  = r + 1.2f;
                Vector3 pos = center + new Vector3(Mathf.Sin(angle * Mathf.Deg2Rad) * dist, -0.05f, Mathf.Cos(angle * Mathf.Deg2Rad) * dist);
                var pool = CreateProp(PrimitiveType.Cylinder, pos,
                    new Vector3(0.65f, 0.04f, 0.65f), new Color(0.9f, 0.3f, 0.05f));
                // Give it an emissive material
                var mr = pool.GetComponent<MeshRenderer>();
                if (mr != null)
                {
                    mr.material.EnableKeyword("_EMISSION");
                    mr.material.SetColor("_EmissionColor", new Color(0.9f, 0.3f, 0.05f) * 1.5f);
                }
            }
        }

        private GameObject CreateProp(PrimitiveType type, Vector3 pos, Vector3 scale, Color color)
        {
            var go = GameObject.CreatePrimitive(type);
            go.transform.SetParent(propsRoot.transform, false);
            go.transform.position = pos;
            go.transform.localScale = scale;
            go.transform.Rotate(Vector3.up, Random.Range(0f, 360f));
            var mr = go.GetComponent<MeshRenderer>();
            if (mr != null)
            {
                mr.material = new Material(Shader.Find("Standard"));
                mr.material.color = color;
            }
            var col = go.GetComponent<Collider>();
            if (col != null) Destroy(col);
            go.name = "Prop_" + type;
            return go;
        }
    }
}
