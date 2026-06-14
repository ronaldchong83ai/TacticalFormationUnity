using UnityEngine;
using TacticalFormation.Data;

namespace TacticalFormation.Units
{
    /// <summary>
    /// Builds elaborate procedural 3D anime-style unit visuals using the AnimeToon shader.
    /// Ported from Godot V2 BaseUnit.gd (_setup_visuals + _add_unit_accessories).
    /// Each class has unique weapons, hair, accessories, and distinctive silhouette.
    /// </summary>
    public static class UnitVisualBuilder
    {
        private static Shader _toonShader;

        private static Shader GetToonShader()
        {
            if (_toonShader == null)
                _toonShader = Shader.Find("TacticalFormation/AnimeToon");
            if (_toonShader == null)
                _toonShader = Shader.Find("Standard"); // fallback
            return _toonShader;
        }

        private static Material MakeToonMat(Color albedo, float emissionStrength = 0f, Color? emissionColor = null)
        {
            var mat = new Material(GetToonShader());
            mat.color = albedo; // Works with Standard shader fallback
            mat.SetColor("_Albedo", albedo);
            mat.SetInt("_ShadeBands", 3);
            mat.SetFloat("_RimStrength", 0.8f);
            mat.SetColor("_RimColor", new Color(0.8f, 0.9f, 1.0f, 1.0f));
            mat.SetFloat("_OutlineWidth", 0.012f);
            mat.SetColor("_OutlineColor", new Color(0.05f, 0.05f, 0.05f, 1f));
            mat.SetFloat("_EmissionStrength", emissionStrength);
            mat.SetColor("_EmissionColor", emissionColor ?? albedo);
            // Also set Standard shader emission keyword
            if (emissionStrength > 0f)
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", emissionColor ?? albedo);
            }
            return mat;
        }

        private static Material MakeStandardMat(Color color)
        {
            var shader = Shader.Find("Unlit/Color") ?? Shader.Find("Standard");
            var mat = new Material(shader);
            mat.color = color;
            if (shader.name.Contains("Standard"))
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", color);
            }
            return mat;
        }

        /// <summary>Main entry point — builds a full anime 3D character for a unit.</summary>
        public static void Build(Unit unit, UnitData data, Color teamColor)
        {
            // Remove any stale mesh from root
            var mr = unit.GetComponent<MeshRenderer>();
            if (mr != null) Object.DestroyImmediate(mr);
            var mf = unit.GetComponent<MeshFilter>();
            if (mf != null) Object.DestroyImmediate(mf);

            // Container for all visuals — offset by -0.41f so legs touch the hex tile
            var vis = new GameObject("Visuals");
            vis.transform.SetParent(unit.transform, false);
            vis.transform.localPosition = new Vector3(0, -0.41f, 0);

            Color skinTone = new Color(0.96f, 0.82f, 0.73f);
            Color hairColor = GetHairColor(data.unitClass);
            
            // Unified team colors: Blue for player units, Red for enemy units
            Color teamMatColor = unit.isPlayerUnit ? new Color(0.2f, 0.45f, 0.9f) : new Color(0.85f, 0.2f, 0.2f);
            Color armorColor = teamMatColor;

            // ── Torso ──────────────────────────────────────────────────────────
            var torso = CreateMesh(vis.transform, "Torso", PrimType.Cylinder, new Vector3(0.32f, 0.22f, 0.32f), new Vector3(0, 0.28f, 0));
            torso.GetComponent<MeshRenderer>().material = MakeToonMat(armorColor);

            // ── Head ───────────────────────────────────────────────────────────
            var head = CreateMesh(vis.transform, "Head", PrimType.Sphere, new Vector3(0.4f, 0.4f, 0.4f), new Vector3(0, 0.65f, 0));
            head.GetComponent<MeshRenderer>().material = MakeToonMat(skinTone);

            // ── Arms ───────────────────────────────────────────────────────────
            for (int s = -1; s <= 1; s += 2)
            {
                var arm = CreateMesh(vis.transform, "Arm", PrimType.Cylinder, new Vector3(0.18f, 0.16f, 0.18f),
                    new Vector3(s * 0.32f, 0.32f, 0.04f));
                arm.transform.localEulerAngles = new Vector3(10, 0, -s * 15);
                arm.GetComponent<MeshRenderer>().material = MakeToonMat(armorColor);
            }

            // ── Legs ───────────────────────────────────────────────────────────
            for (int s = -1; s <= 1; s += 2)
            {
                var leg = CreateMesh(vis.transform, "Leg", PrimType.Cylinder, new Vector3(0.18f, 0.18f, 0.18f),
                    new Vector3(s * 0.14f, 0.05f, 0));
                leg.GetComponent<MeshRenderer>().material = MakeToonMat(armorColor * 0.85f);
            }

            // ── Hair ───────────────────────────────────────────────────────────
            BuildHair(vis.transform, hairColor, data.unitClass);

            // ── Health number text on top of the army unit (per user request) ────
            var hbContainer = new GameObject("HpBarContainer");
            hbContainer.transform.SetParent(vis.transform, false);
            hbContainer.transform.localPosition = new Vector3(0, 1.35f, 0); // slightly higher above head
            unit.hpBarContainer = hbContainer;

            var hpTextGo = new GameObject("HpText");
            hpTextGo.transform.SetParent(hbContainer.transform, false);
            hpTextGo.transform.localPosition = Vector3.zero;

            var tm = hpTextGo.AddComponent<TextMesh>();
            tm.fontSize = 44;
            tm.characterSize = 0.11f;
            tm.alignment = TextAlignment.Center;
            tm.anchor = TextAnchor.MiddleCenter;
            // Blue number for player, red number for enemy
            tm.color = unit.isPlayerUnit ? new Color(0.15f, 0.55f, 1f) : new Color(1f, 0.25f, 0.25f);
            tm.fontStyle = FontStyle.Bold;
            tm.text = data.maxHp.ToString();

            unit.hpTextMesh = tm;
            unit.hpBarFill = null; // No health bar mesh

            // ── Team indicator ring (thin flat circle sitting flush on hex tile) ──
            var teamRing = CreateMesh(vis.transform, "TeamRing", PrimType.Cylinder, new Vector3(0.7f, 0.03f, 0.7f), new Vector3(0, -0.04f, 0));
            Color ringColor = unit.isPlayerUnit ? new Color(0.12f, 0.5f, 1.0f) : new Color(1.0f, 0.2f, 0.2f);
            var teamRingMat = MakeToonMat(ringColor, 0.4f, ringColor);
            teamRing.GetComponent<MeshRenderer>().material = teamRingMat;

            // ── Selection ring (flat cylinder ring sitting slightly above team ring) ─
            var ring = CreateMesh(vis.transform, "SelectRing", PrimType.Cylinder, new Vector3(0.85f, 0.04f, 0.85f), new Vector3(0, -0.03f, 0));
            var ringMat = MakeToonMat(new Color(1.0f, 0.84f, 0.0f), 2.0f, new Color(1.0f, 0.84f, 0.0f));
            ring.GetComponent<MeshRenderer>().material = ringMat;
            ring.SetActive(false);
            unit.selectionRing = ring;

            // ── Class accessories ─────────────────────────────────────────────
            BuildClassAccessories(vis.transform, data.unitClass, armorColor, teamColor);

            // Set custom outline color on all toon materials to make team membership immediately obvious
            Color outlineColor = unit.isPlayerUnit ? new Color(0.15f, 0.45f, 1.0f) : new Color(1.0f, 0.15f, 0.15f);
            var renderers = vis.GetComponentsInChildren<MeshRenderer>();
            foreach (var r in renderers)
            {
                if (r.gameObject.name == "HpBar" || r.gameObject.name == "HpBarBg") continue;
                var mat = r.sharedMaterial;
                if (mat != null && mat.HasProperty("_OutlineColor"))
                {
                    mat.SetColor("_OutlineColor", outlineColor);
                }
            }

            // ── Selection Collider (adjusted center and height to surround the character exactly) ──
            var existingCol = unit.GetComponent<Collider>();
            if (existingCol != null) Object.DestroyImmediate(existingCol);
            var col = unit.gameObject.AddComponent<BoxCollider>();
            col.size = new Vector3(0.6f, 0.9f, 0.6f);
            col.center = new Vector3(0, 0f, 0);
        }

        // ── Hair Building ─────────────────────────────────────────────────────
        private static void BuildHair(Transform parent, Color hairColor, UnitClass uc)
        {
            var hairMat = MakeToonMat(hairColor);

            // Base hair mass (sphere on top of head)
            var hairBase = CreateMesh(parent, "HairBase", PrimType.Sphere, new Vector3(0.32f, 0.22f, 0.32f), new Vector3(0, 0.78f, -0.03f));
            hairBase.GetComponent<MeshRenderer>().material = hairMat;

            // Class-specific hair additions
            switch (uc)
            {
                case UnitClass.Commander:
                    // Swept-back spiky hair + crown-flair
                    var spike = CreateMesh(parent, "HairSpike", PrimType.Cube, new Vector3(0.1f, 0.2f, 0.08f), new Vector3(0, 0.98f, -0.06f));
                    spike.transform.localEulerAngles = new Vector3(-20, 0, 0);
                    spike.GetComponent<MeshRenderer>().material = hairMat;
                    break;
                case UnitClass.Knight:
                    // Short silver warrior hair with helmet overlap
                    var knightHair = CreateMesh(parent, "HairSide", PrimType.Cube, new Vector3(0.28f, 0.1f, 0.15f), new Vector3(0, 0.72f, 0.05f));
                    knightHair.GetComponent<MeshRenderer>().material = hairMat;
                    break;
                case UnitClass.Mage:
                    // Long flowing hair with side tails
                    var tail1 = CreateMesh(parent, "HairTailL", PrimType.Cube, new Vector3(0.1f, 0.3f, 0.08f), new Vector3(-0.2f, 0.62f, -0.1f));
                    tail1.transform.localEulerAngles = new Vector3(15, -10, 10);
                    tail1.GetComponent<MeshRenderer>().material = hairMat;
                    var tail2 = CreateMesh(parent, "HairTailR", PrimType.Cube, new Vector3(0.1f, 0.3f, 0.08f), new Vector3(0.2f, 0.62f, -0.1f));
                    tail2.transform.localEulerAngles = new Vector3(15, 10, -10);
                    tail2.GetComponent<MeshRenderer>().material = hairMat;
                    break;
                case UnitClass.Archer:
                    // Hair under hood (hood added in accessories)
                    break;
                case UnitClass.Warrior:
                    // Short spiky front bang
                    var bang = CreateMesh(parent, "HairBang", PrimType.Cube, new Vector3(0.22f, 0.1f, 0.1f), new Vector3(0, 0.82f, 0.12f));
                    bang.GetComponent<MeshRenderer>().material = hairMat;
                    break;
                case UnitClass.ShieldBearer:
                    // Tied-back bun
                    var bun = CreateMesh(parent, "HairBun", PrimType.Sphere, new Vector3(0.12f, 0.12f, 0.12f), new Vector3(0, 0.82f, -0.18f));
                    bun.GetComponent<MeshRenderer>().material = hairMat;
                    break;
                case UnitClass.Assassin:
                    // Spiky short hair hidden mostly by hood
                    var ahair = CreateMesh(parent, "HairAssass", PrimType.Cube, new Vector3(0.2f, 0.1f, 0.2f), new Vector3(0, 0.78f, 0));
                    ahair.GetComponent<MeshRenderer>().material = hairMat;
                    break;
                case UnitClass.Healer:
                    // Elegant bob cut
                    var bob = CreateMesh(parent, "HairBob", PrimType.Sphere, new Vector3(0.35f, 0.25f, 0.3f), new Vector3(0, 0.7f, -0.05f));
                    bob.GetComponent<MeshRenderer>().material = hairMat;
                    break;
            }
        }

        // ── Class Accessories ─────────────────────────────────────────────────
        private static void BuildClassAccessories(Transform parent, UnitClass uc, Color armorColor, Color teamColor)
        {
            switch (uc)
            {
                case UnitClass.Commander:
                    BuildCommanderAccessories(parent, armorColor, teamColor);
                    break;
                case UnitClass.Warrior:
                    BuildWarriorAccessories(parent, armorColor);
                    break;
                case UnitClass.Knight:
                    BuildKnightAccessories(parent, armorColor);
                    break;
                case UnitClass.Mage:
                    BuildMageAccessories(parent, armorColor);
                    break;
                case UnitClass.Archer:
                    BuildArcherAccessories(parent, armorColor);
                    break;
                case UnitClass.ShieldBearer:
                    BuildShieldBearerAccessories(parent, armorColor);
                    break;
                case UnitClass.Assassin:
                    BuildAssassinAccessories(parent, armorColor);
                    break;
                case UnitClass.Healer:
                    BuildHealerAccessories(parent, armorColor);
                    break;
            }
        }

        private static void BuildCommanderAccessories(Transform parent, Color armor, Color team)
        {
            // Golden Crown (torus-like approximation with cylinder)
            var crownBase = CreateMesh(parent, "Crown", PrimType.Cylinder, new Vector3(0.32f, 0.05f, 0.32f), new Vector3(0, 0.88f, 0));
            crownBase.GetComponent<MeshRenderer>().material = MakeToonMat(new Color(1f, 0.84f, 0f), 0.5f, new Color(1f, 0.84f, 0f));

            // Crown spikes
            for (int i = 0; i < 5; i++)
            {
                float angle = i * 72f * Mathf.Deg2Rad;
                float r = 0.14f;
                var spike = CreateMesh(parent, "CrownSpike", PrimType.Cube, new Vector3(0.04f, 0.12f, 0.04f),
                    new Vector3(Mathf.Sin(angle) * r, 0.96f, Mathf.Cos(angle) * r));
                spike.GetComponent<MeshRenderer>().material = MakeToonMat(new Color(1f, 0.84f, 0f), 0.5f);
            }

            // Royal cape (flat quad behind back)
            var cape = CreateMesh(parent, "Cape", PrimType.Cube, new Vector3(0.38f, 0.55f, 0.03f), new Vector3(0, 0.25f, -0.19f));
            cape.transform.localEulerAngles = new Vector3(12, 0, 0);
            cape.GetComponent<MeshRenderer>().material = MakeToonMat(new Color(0.85f, 0.1f, 0.1f));

            // Flag pole (held upright)
            var pole = CreateMesh(parent, "FlagPole", PrimType.Cylinder, new Vector3(0.025f, 0.55f, 0.025f), new Vector3(0.26f, 0.55f, 0.08f));
            pole.GetComponent<MeshRenderer>().material = MakeToonMat(new Color(0.55f, 0.38f, 0.12f));

            // Flag cloth
            var flag = CreateMesh(parent, "FlagCloth", PrimType.Cube, new Vector3(0.36f, 0.22f, 0.015f), new Vector3(0.44f, 1.05f, 0.08f));
            flag.GetComponent<MeshRenderer>().material = MakeToonMat(new Color(0.92f, 0.12f, 0.12f));

            // Gold cross on flag
            var cross = CreateMesh(parent, "FlagCross", PrimType.Cube, new Vector3(0.06f, 0.18f, 0.02f), new Vector3(0.44f, 1.05f, 0.1f));
            cross.GetComponent<MeshRenderer>().material = MakeToonMat(new Color(1f, 0.85f, 0f), 0.6f);
            var crossH = CreateMesh(parent, "FlagCrossH", PrimType.Cube, new Vector3(0.22f, 0.05f, 0.02f), new Vector3(0.44f, 1.07f, 0.1f));
            crossH.GetComponent<MeshRenderer>().material = MakeToonMat(new Color(1f, 0.85f, 0f), 0.6f);
        }

        private static void BuildWarriorAccessories(Transform parent, Color armor)
        {
            // Iron helmet
            var helm = CreateMesh(parent, "Helmet", PrimType.Cylinder, new Vector3(0.32f, 0.12f, 0.32f), new Vector3(0, 0.77f, 0));
            helm.GetComponent<MeshRenderer>().material = MakeToonMat(new Color(0.5f, 0.5f, 0.52f));

            // Shoulder pads
            foreach (int s in new[] { -1, 1 })
            {
                var pad = CreateMesh(parent, "ShoulderPad", PrimType.Sphere, new Vector3(0.17f, 0.14f, 0.17f), new Vector3(s * 0.24f, 0.44f, 0));
                pad.GetComponent<MeshRenderer>().material = MakeToonMat(new Color(0.5f, 0.5f, 0.52f));
            }

            // Two-handed greatsword held upright
            // Pommel
            var pommel = CreateMesh(parent, "Pommel", PrimType.Sphere, new Vector3(0.08f, 0.08f, 0.08f), new Vector3(0, 0.04f, 0.16f));
            pommel.GetComponent<MeshRenderer>().material = MakeToonMat(new Color(0.68f, 0.68f, 0.76f));
            // Grip
            var grip = CreateMesh(parent, "SwordGrip", PrimType.Cylinder, new Vector3(0.04f, 0.15f, 0.04f), new Vector3(0, 0.21f, 0.16f));
            grip.GetComponent<MeshRenderer>().material = MakeToonMat(new Color(0.28f, 0.16f, 0.06f));
            // Guard
            var guard = CreateMesh(parent, "SwordGuard", PrimType.Cube, new Vector3(0.36f, 0.05f, 0.06f), new Vector3(0, 0.38f, 0.16f));
            guard.GetComponent<MeshRenderer>().material = MakeToonMat(new Color(0.6f, 0.6f, 0.7f));
            // Blade
            var blade = CreateMesh(parent, "SwordBlade", PrimType.Cube, new Vector3(0.08f, 0.65f, 0.03f), new Vector3(0, 0.72f, 0.16f));
            blade.GetComponent<MeshRenderer>().material = MakeToonMat(new Color(0.82f, 0.82f, 0.88f), 0.2f);
        }

        private static void BuildKnightAccessories(Transform parent, Color armor)
        {
            // Full-face visor
            var visor = CreateMesh(parent, "Visor", PrimType.Cube, new Vector3(0.28f, 0.1f, 0.1f), new Vector3(0, 0.75f, 0.12f));
            visor.GetComponent<MeshRenderer>().material = MakeToonMat(new Color(0.45f, 0.45f, 0.55f));

            // Red plume
            var plume = CreateMesh(parent, "Plume", PrimType.Cube, new Vector3(0.06f, 0.22f, 0.16f), new Vector3(0, 0.98f, -0.06f));
            plume.GetComponent<MeshRenderer>().material = MakeToonMat(new Color(0.9f, 0.1f, 0.1f));

            // Spear shaft (wooden cylinder, slightly longer for a nice spear reach)
            var shaft = CreateMesh(parent, "SpearShaft", PrimType.Cylinder, new Vector3(0.025f, 0.65f, 0.025f), new Vector3(0.28f, 0.55f, 0.06f));
            shaft.GetComponent<MeshRenderer>().material = MakeToonMat(new Color(0.42f, 0.28f, 0.12f));

            // Spear collar (metal connection between shaft and blade)
            var collar = CreateMesh(parent, "SpearCollar", PrimType.Cylinder, new Vector3(0.035f, 0.02f, 0.035f), new Vector3(0.28f, 1.20f, 0.06f));
            collar.GetComponent<MeshRenderer>().material = MakeToonMat(new Color(0.75f, 0.75f, 0.85f));

            // Spear blade base (elongated diamond tip: scaled cube rotated Z 45 degrees)
            var spearTipBase = CreateMesh(parent, "SpearTipBase", PrimType.Cube, new Vector3(0.38f, 0.38f, 0.06f), new Vector3(0.28f, 1.4f, 0.06f));
            spearTipBase.transform.localEulerAngles = new Vector3(0, 0, 45);
            spearTipBase.GetComponent<MeshRenderer>().material = MakeToonMat(new Color(0.82f, 0.82f, 0.88f), 0.15f);

            // Spear sharp pointy tip extension (thin pointy cylinder at the very tip)
            var spearTipPoint = CreateMesh(parent, "SpearTipPoint", PrimType.Cylinder, new Vector3(0.03f, 0.2f, 0.03f), new Vector3(0.28f, 1.72f, 0.06f));
            spearTipPoint.GetComponent<MeshRenderer>().material = MakeToonMat(new Color(0.82f, 0.82f, 0.88f), 0.15f);

            // Plate armor chest piece
            var chest = CreateMesh(parent, "ChestPlate", PrimType.Cube, new Vector3(0.34f, 0.36f, 0.06f), new Vector3(0, 0.28f, 0.14f));
            chest.GetComponent<MeshRenderer>().material = MakeToonMat(new Color(0.45f, 0.45f, 0.55f));
        }

        private static void BuildMageAccessories(Transform parent, Color armor)
        {
            // Mage Hat Brim (a wide flat cylinder)
            var hatBrim = CreateMesh(parent, "HatBrim", PrimType.Cylinder, new Vector3(0.55f, 0.02f, 0.55f), new Vector3(0, 0.82f, 0));
            hatBrim.GetComponent<MeshRenderer>().material = MakeToonMat(new Color(0.25f, 0.1f, 0.4f));
            
            // Stack multiple cylinders to approximate a cone (wizard hat shape)
            int sections = 6;
            float startY = 0.83f;
            float totalHeight = 0.5f;
            float baseRadius = 0.28f;
            for (int i = 0; i < sections; i++)
            {
                float t = (float)i / sections;
                float sectionHeight = totalHeight / sections;
                float radius = Mathf.Lerp(baseRadius, 0.03f, t);
                float y = startY + (i + 0.5f) * sectionHeight;
                // Add a slight curvature/bend to the wizard hat (tilted backward/sideways slightly)
                float offsetZ = -Mathf.Pow(t, 2f) * 0.15f; // bend back
                float offsetX = Mathf.Sin(t * Mathf.PI * 0.5f) * 0.08f; // bend sideways
                
                var hatPart = CreateMesh(parent, $"HatCone_{i}", PrimType.Cylinder, new Vector3(radius, sectionHeight * 0.5f, radius), new Vector3(offsetX, y, offsetZ));
                hatPart.GetComponent<MeshRenderer>().material = MakeToonMat(new Color(0.25f, 0.1f, 0.4f));
                // Tilted slightly
                hatPart.transform.localEulerAngles = new Vector3(-t * 20f, 0, t * 10f);
            }
            
            // Hat Tip (a small sphere at the bent tip)
            float tipY = startY + totalHeight;
            float tipOffsetZ = -0.15f;
            float tipOffsetX = 0.08f;
            var hatTip = CreateMesh(parent, "HatTip", PrimType.Sphere, new Vector3(0.08f, 0.08f, 0.08f), new Vector3(tipOffsetX, tipY, tipOffsetZ));
            hatTip.GetComponent<MeshRenderer>().material = MakeToonMat(new Color(0.9f, 0.7f, 0.1f), 1.0f); // Gold glowing star/tip

            // Robe (wide lower body)
            var robe = CreateMesh(parent, "Robe", PrimType.Cylinder, new Vector3(0.24f, 0.18f, 0.24f), new Vector3(0, 0.09f, 0));
            robe.GetComponent<MeshRenderer>().material = MakeToonMat(new Color(0.2f, 0.05f, 0.35f));

            // Magic staff with glowing orb
            var staffHandle = CreateMesh(parent, "StaffHandle", PrimType.Cylinder, new Vector3(0.025f, 0.6f, 0.025f), new Vector3(0.28f, 0.5f, 0.08f));
            staffHandle.GetComponent<MeshRenderer>().material = MakeToonMat(new Color(0.35f, 0.22f, 0.08f));

            var orbCore = CreateMesh(parent, "OrbCore", PrimType.Sphere, new Vector3(0.14f, 0.14f, 0.14f), new Vector3(0.28f, 1.1f, 0.08f));
            orbCore.GetComponent<MeshRenderer>().material = MakeToonMat(new Color(0.4f, 0.7f, 1f), 1.5f, new Color(0.3f, 0.6f, 1f));

            // Star detail on robe (front)
            var star = CreateMesh(parent, "RobeStar", PrimType.Sphere, new Vector3(0.08f, 0.04f, 0.08f), new Vector3(0, 0.28f, 0.19f));
            star.GetComponent<MeshRenderer>().material = MakeToonMat(new Color(0.7f, 0.3f, 0.9f), 0.8f);
        }

        private static void BuildArcherAccessories(Transform parent, Color armor)
        {
            // Green ranger hood
            var hood = CreateMesh(parent, "Hood", PrimType.Sphere, new Vector3(0.33f, 0.25f, 0.33f), new Vector3(0, 0.74f, -0.04f));
            hood.GetComponent<MeshRenderer>().material = MakeToonMat(new Color(0.18f, 0.52f, 0.25f));

            // Hood point (back-top spike)
            var hoodTip = CreateMesh(parent, "HoodTip", PrimType.Cube, new Vector3(0.12f, 0.18f, 0.12f), new Vector3(0, 0.92f, -0.08f));
            hoodTip.transform.localEulerAngles = new Vector3(-15, 0, 0);
            hoodTip.GetComponent<MeshRenderer>().material = MakeToonMat(new Color(0.18f, 0.52f, 0.25f));

            // White feather in hood
            var feather = CreateMesh(parent, "Feather", PrimType.Cube, new Vector3(0.016f, 0.12f, 0.06f), new Vector3(0.09f, 0.88f, -0.08f));
            feather.transform.localEulerAngles = new Vector3(-12, 0, -25);
            feather.GetComponent<MeshRenderer>().material = MakeToonMat(new Color(0.95f, 0.95f, 0.95f));

            // Bow — larger and more prominent
            Color bowColor = new Color(0.55f, 0.35f, 0.15f);
            float bowThick = 0.08f;
            float bowLength = 0.28f;
            
            // Grip in the left hand (x = -0.32f, y = 0.32f, z = 0.15f)
            var grip = CreateMesh(parent, "BowGrip", PrimType.Cylinder, new Vector3(bowThick * 1.2f, 0.08f, bowThick * 1.2f), new Vector3(-0.35f, 0.32f, 0.18f));
            grip.GetComponent<MeshRenderer>().material = MakeToonMat(new Color(0.38f, 0.22f, 0.08f));
            
            // Upper limb (tilted forward and curved)
            var bowUp1 = CreateMesh(parent, "BowUpper1", PrimType.Cylinder, new Vector3(bowThick, bowLength, bowThick), new Vector3(-0.35f, 0.52f, 0.25f));
            bowUp1.transform.localEulerAngles = new Vector3(35, 0, 15);
            bowUp1.GetComponent<MeshRenderer>().material = MakeToonMat(bowColor);
            
            var bowUp2 = CreateMesh(parent, "BowUpper2", PrimType.Cylinder, new Vector3(bowThick * 0.7f, bowLength * 0.7f, bowThick * 0.7f), new Vector3(-0.42f, 0.72f, 0.38f));
            bowUp2.transform.localEulerAngles = new Vector3(55, 0, 25);
            bowUp2.GetComponent<MeshRenderer>().material = MakeToonMat(bowColor);

            // Lower limb (tilted forward and curved)
            var bowDn1 = CreateMesh(parent, "BowLower1", PrimType.Cylinder, new Vector3(bowThick, bowLength, bowThick), new Vector3(-0.35f, 0.12f, 0.25f));
            bowDn1.transform.localEulerAngles = new Vector3(-35, 0, -15);
            bowDn1.GetComponent<MeshRenderer>().material = MakeToonMat(bowColor);
            
            var bowDn2 = CreateMesh(parent, "BowLower2", PrimType.Cylinder, new Vector3(bowThick * 0.7f, bowLength * 0.7f, bowThick * 0.7f), new Vector3(-0.42f, -0.08f, 0.38f));
            bowDn2.transform.localEulerAngles = new Vector3(-55, 0, -25);
            bowDn2.GetComponent<MeshRenderer>().material = MakeToonMat(bowColor);

            // Bowstring (thicker and visible)
            var bowstring = CreateMesh(parent, "Bowstring", PrimType.Cylinder, new Vector3(0.02f, 0.45f, 0.02f), new Vector3(-0.45f, 0.32f, 0.38f));
            bowstring.GetComponent<MeshRenderer>().material = MakeToonMat(new Color(0.9f, 0.9f, 0.9f));

            // Quiver on back
            var quiver = CreateMesh(parent, "Quiver", PrimType.Cylinder, new Vector3(0.14f, 0.17f, 0.14f), new Vector3(0.14f, 0.32f, -0.2f));
            quiver.transform.localEulerAngles = new Vector3(-15, 20, 0);
            quiver.GetComponent<MeshRenderer>().material = MakeToonMat(new Color(0.45f, 0.28f, 0.1f));

            // Arrow shafts in quiver
            Vector3[] arrowOffsets = { new Vector3(-0.02f, 0, 0.02f), new Vector3(0.02f, 0.02f, -0.01f), new Vector3(0, 0, -0.02f) };
            foreach (var ao in arrowOffsets)
            {
                var arrow = CreateMesh(parent, "Arrow", PrimType.Cylinder, new Vector3(0.008f, 0.11f, 0.008f),
                    new Vector3(0.14f + ao.x, 0.54f + ao.y, -0.2f + ao.z));
                arrow.transform.localEulerAngles = new Vector3(-15, 20, 0);
                arrow.GetComponent<MeshRenderer>().material = MakeToonMat(new Color(0.6f, 0.38f, 0.15f));
            }
        }

        private static void BuildShieldBearerAccessories(Transform parent, Color armor)
        {
            // Full heavy helmet with face guard
            var helm = CreateMesh(parent, "HeavyHelm", PrimType.Cylinder, new Vector3(0.34f, 0.15f, 0.34f), new Vector3(0, 0.77f, 0));
            helm.GetComponent<MeshRenderer>().material = MakeToonMat(new Color(0.42f, 0.42f, 0.5f));
            var faceGuard = CreateMesh(parent, "FaceGuard", PrimType.Cube, new Vector3(0.24f, 0.1f, 0.1f), new Vector3(0, 0.72f, 0.13f));
            faceGuard.GetComponent<MeshRenderer>().material = MakeToonMat(new Color(0.35f, 0.35f, 0.45f));

            // Giant tower shield (held in front)
            var shieldMain = CreateMesh(parent, "ShieldMain", PrimType.Cube, new Vector3(0.45f, 0.7f, 0.06f), new Vector3(-0.28f, 0.28f, 0.2f));
            shieldMain.GetComponent<MeshRenderer>().material = MakeToonMat(new Color(0.42f, 0.42f, 0.5f));
            var shieldBoss = CreateMesh(parent, "ShieldBoss", PrimType.Sphere, new Vector3(0.12f, 0.12f, 0.1f), new Vector3(-0.28f, 0.35f, 0.25f));
            shieldBoss.GetComponent<MeshRenderer>().material = MakeToonMat(new Color(1f, 0.84f, 0f), 0.4f);
            // Shield cross emblem
            var sEmbl = CreateMesh(parent, "ShieldEmblem", PrimType.Cube, new Vector3(0.06f, 0.28f, 0.04f), new Vector3(-0.28f, 0.35f, 0.26f));
            sEmbl.GetComponent<MeshRenderer>().material = MakeToonMat(new Color(1f, 0.84f, 0f), 0.4f);

            // Short sword at hip
            var sSword = CreateMesh(parent, "Shortsword", PrimType.Cube, new Vector3(0.05f, 0.35f, 0.025f), new Vector3(0.24f, 0.2f, 0.1f));
            sSword.transform.localEulerAngles = new Vector3(0, 0, 18);
            sSword.GetComponent<MeshRenderer>().material = MakeToonMat(new Color(0.82f, 0.82f, 0.88f), 0.1f);

            // Pauldrons (massive shoulder armor)
            foreach (int s in new[] { -1, 1 })
            {
                var pauldron = CreateMesh(parent, "Pauldron", PrimType.Cube, new Vector3(0.2f, 0.14f, 0.16f), new Vector3(s * 0.28f, 0.48f, 0));
                pauldron.GetComponent<MeshRenderer>().material = MakeToonMat(new Color(0.38f, 0.38f, 0.48f));
            }
        }

        private static void BuildAssassinAccessories(Transform parent, Color armor)
        {
            // Dark hood over head
            var hood = CreateMesh(parent, "AssassinHood", PrimType.Sphere, new Vector3(0.34f, 0.32f, 0.34f), new Vector3(0, 0.68f, -0.02f));
            hood.GetComponent<MeshRenderer>().material = MakeToonMat(new Color(0.12f, 0.1f, 0.18f));
            
            // Dual daggers in hands
            foreach (int s in new[] { -1, 1 })
            {
                // Hilt/Grip: cylinder
                var grip = CreateMesh(parent, "DaggerGrip", PrimType.Cylinder, new Vector3(0.05f, 0.06f, 0.05f), new Vector3(s * 0.35f, 0.26f, 0.15f));
                grip.GetComponent<MeshRenderer>().material = MakeToonMat(new Color(0.25f, 0.25f, 0.25f));
                grip.transform.localEulerAngles = new Vector3(70, 0, s * -15); // pointed forward-down aggressively

                // Guard: small wide cube
                var guard = CreateMesh(parent, "DaggerGuard", PrimType.Cube, new Vector3(0.12f, 0.03f, 0.05f), new Vector3(s * 0.35f, 0.24f, 0.20f));
                guard.GetComponent<MeshRenderer>().material = MakeToonMat(new Color(0.85f, 0.65f, 0.15f)); // Gold guard
                guard.transform.localEulerAngles = new Vector3(70, 0, s * -15);

                // Blade: wider cube
                var blade = CreateMesh(parent, "DaggerBlade", PrimType.Cube, new Vector3(0.07f, 0.22f, 0.03f), new Vector3(s * 0.35f, 0.16f, 0.30f));
                blade.GetComponent<MeshRenderer>().material = MakeToonMat(new Color(0.85f, 0.85f, 0.9f), 0.3f); // Shining steel
                blade.transform.localEulerAngles = new Vector3(70, 0, s * -15);
            }
        }

        private static void BuildHealerAccessories(Transform parent, Color armor)
        {
            // Long white robe
            var robe = CreateMesh(parent, "HealerRobe", PrimType.Cylinder, new Vector3(0.24f, 0.18f, 0.24f), new Vector3(0, 0.09f, 0));
            robe.GetComponent<MeshRenderer>().material = MakeToonMat(new Color(0.9f, 0.9f, 0.95f));

            // Gold trim on robe
            var trim = CreateMesh(parent, "RobeTrim", PrimType.Cylinder, new Vector3(0.25f, 0.02f, 0.25f), new Vector3(0, 0.15f, 0));
            trim.GetComponent<MeshRenderer>().material = MakeToonMat(new Color(0.9f, 0.8f, 0.1f));

            // Staff with glowing cross
            var staff = CreateMesh(parent, "HealStaff", PrimType.Cylinder, new Vector3(0.025f, 0.6f, 0.025f), new Vector3(0.28f, 0.5f, 0.08f));
            staff.GetComponent<MeshRenderer>().material = MakeToonMat(new Color(0.6f, 0.5f, 0.3f));

            var crossV = CreateMesh(parent, "CrossV", PrimType.Cube, new Vector3(0.16f, 0.6f, 0.16f), new Vector3(0.28f, 1.3f, 0.08f));
            crossV.GetComponent<MeshRenderer>().material = MakeToonMat(new Color(0.3f, 0.9f, 0.4f), 2.0f, new Color(0.3f, 0.9f, 0.4f));
            var crossH = CreateMesh(parent, "CrossH", PrimType.Cube, new Vector3(0.48f, 0.16f, 0.16f), new Vector3(0.28f, 1.4f, 0.08f));
            crossH.GetComponent<MeshRenderer>().material = MakeToonMat(new Color(0.3f, 0.9f, 0.4f), 2.0f, new Color(0.3f, 0.9f, 0.4f));
        }

        // ── Primitive Mesh Helpers ─────────────────────────────────────────────
        private enum PrimType { Sphere, Cube, Cylinder }

        private static GameObject CreateMesh(Transform parent, string name, PrimType type, Vector3 scale, Vector3 pos)
        {
            PrimitiveType pt = type == PrimType.Sphere ? PrimitiveType.Sphere :
                               type == PrimType.Cube   ? PrimitiveType.Cube :
                                                          PrimitiveType.Cylinder;
            var go = GameObject.CreatePrimitive(pt);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localScale    = scale;
            go.transform.localPosition = pos;
            // Remove colliders — unit uses a single capsule collider at root
            var col = go.GetComponent<Collider>();
            if (col != null) Object.DestroyImmediate(col);
            return go;
        }

        private static ParticleSystem CreateParticleSystem(Transform parent, string name, Color color,
            int maxParticles, float size, bool autoPlay, Vector3 localPos)
        {
            var go = new GameObject(name + "_PS");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;

            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.duration = 0.4f;
            main.loop = false;
            main.startLifetime = 0.4f;
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.5f, 3.0f);
            main.startSize = size;
            main.maxParticles = maxParticles;
            main.startColor = color;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = -0.3f;
            main.playOnAwake = autoPlay;

            var emission = ps.emission;
            emission.enabled = true;
            emission.rateOverTime = 0;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, maxParticles) });

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.15f;

            var renderer = ps.GetComponent<ParticleSystemRenderer>();
            renderer.material = new Material(Shader.Find("Particles/Standard Unlit") ?? Shader.Find("Standard"));

            if (!autoPlay) ps.Stop();
            return ps;
        }

        // ── Per-class hair colors ─────────────────────────────────────────────
        private static Color GetHairColor(UnitClass uc)
        {
            switch (uc)
            {
                case UnitClass.Commander:   return new Color(1.0f, 0.82f, 0.18f);  // Blonde
                case UnitClass.Knight:      return new Color(0.84f, 0.88f, 0.95f); // Silver-white
                case UnitClass.Archer:      return new Color(0.20f, 0.72f, 0.30f); // Bright green
                case UnitClass.Warrior:     return new Color(0.88f, 0.24f, 0.12f); // Crimson red
                case UnitClass.Mage:        return new Color(0.65f, 0.22f, 0.85f); // Neon violet
                case UnitClass.ShieldBearer:return new Color(0.55f, 0.38f, 0.24f); // Chestnut brown
                case UnitClass.Assassin:    return new Color(0.1f, 0.1f, 0.15f);   // Raven black
                case UnitClass.Healer:      return new Color(0.95f, 0.9f, 0.6f);   // Pale blonde
                default:                    return new Color(0.8f, 0.4f, 0.1f);
            }
        }
    }
}
