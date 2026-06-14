using UnityEngine;
using UnityEngine.UI;
using TacticalFormation.Data;

namespace TacticalFormation.UI
{
    /// <summary>
    /// Instructions panel with game rules, unit stats, and ability descriptions.
    /// </summary>
    public class InstructionsUI : MonoBehaviour
    {
        private GameObject panel;

        public void Initialize(Transform parent)
        {
            BuildPanel(parent);
            panel.SetActive(false);
        }

        private void BuildPanel(Transform parent)
        {
            panel = MainMenuUI.CreatePanel(parent, "InstructionsPanel", Color.clear);
            var rt = panel.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.sizeDelta = Vector2.zero;

            var bg = panel.AddComponent<Image>();
            bg.color = new Color(0.06f, 0.06f, 0.12f, 0.97f);

            // Scrollable content
            var scrollGo = new GameObject("Scroll");
            scrollGo.transform.SetParent(panel.transform, false);
            var scrollRt = scrollGo.AddComponent<RectTransform>();
            scrollRt.anchorMin = new Vector2(0.05f, 0.1f);
            scrollRt.anchorMax = new Vector2(0.95f, 0.92f);
            scrollRt.sizeDelta = Vector2.zero;
            var scrollRect = scrollGo.AddComponent<ScrollRect>();
            scrollGo.AddComponent<Image>().color = new Color(0.1f, 0.1f, 0.18f, 0.8f);
            scrollGo.AddComponent<Mask>().showMaskGraphic = true;

            // Content
            var content = new GameObject("Content");
            content.transform.SetParent(scrollGo.transform, false);
            var contentRt = content.AddComponent<RectTransform>();
            contentRt.anchorMin = new Vector2(0, 1); contentRt.anchorMax = new Vector2(1, 1);
            contentRt.pivot = new Vector2(0.5f, 1);
            contentRt.sizeDelta = new Vector2(0, 1600f);
            var layout = content.AddComponent<VerticalLayoutGroup>();
            layout.childAlignment = TextAnchor.UpperCenter;
            layout.spacing = 15;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandHeight = false;
            layout.padding = new RectOffset(20, 20, 20, 20);
            var csf = content.AddComponent<ContentSizeFitter>();
            csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            scrollRect.content = contentRt;
            scrollRect.vertical = true;
            scrollRect.horizontal = false;
            scrollRect.scrollSensitivity = 35f;

            // Title
            MainMenuUI.CreateLabel(content.transform, "📖  GAME INSTRUCTIONS", 32, new Color(0.9f, 0.85f, 0.6f), 55);

            // Overview
            AddSection(content.transform, "OVERVIEW",
                "Tactical Formation 2 is a turn-based strategy game on an 8×8 hex grid.\n" +
                "Command a roster of 9 units. Destroy the enemy Commander to win!\n" +
                "Supports VS AI (with scaling difficulty) and Online Multiplayer.");

            // Phases
            AddSection(content.transform, "GAME PHASES",
                "1. PLACEMENT: Take turns placing units in your spawn zone (bottom 3 rows).\n" +
                "2. BATTLE: Alternate turns. Each turn: select 1 unit, move it, then attack or use ability.\n" +
                "3. GAME OVER: The game ends when a Commander is destroyed.");

            // Turn Actions
            AddSection(content.transform, "TURN ACTIONS",
                "• SELECT a unit by tapping/clicking it\n" +
                "• MOVE to a green highlighted tile (optional)\n" +
                "• ATTACK an enemy in red range, OR\n" +
                "• Use ABILITY (toggle purple mode) for special effects\n" +
                "• UNDO MOVE before attacking (if you haven't acted yet)\n" +
                "• Turn auto-ends after attacking/using ability");

            // Combat
            AddSection(content.transform, "COMBAT",
                "Damage = max(1, Attacker ATK - Defender DEF)\n" +
                "Abilities have unique effects (see below).");

            // Unit Classes
            MainMenuUI.CreateLabel(content.transform, "UNIT CLASSES", 26, new Color(0.8f, 0.7f, 0.5f), 40);

            AddUnitInfo(content.transform, "⭐ COMMANDER", "HP:150 ATK:40 DEF:30 Move:2 Range:1",
                "Rally: Boost all adjacent allies' ATK by 100% for 3 turns. LOSING THIS UNIT LOSES THE GAME!", new Color(0.4f, 0.5f, 0.9f));
            AddUnitInfo(content.transform, "⚔ WARRIOR", "HP:100 ATK:45 DEF:35 Move:2 Range:1",
                "Whirlwind: Damage all adjacent enemies.", new Color(0.9f, 0.5f, 0.3f));
            AddUnitInfo(content.transform, "🐎 KNIGHT", "HP:80 ATK:60 DEF:20 Move:4 Range:1",
                "Charge: Dash in a straight line and deal double damage (2× ATK).", new Color(0.3f, 0.7f, 0.5f));
            AddUnitInfo(content.transform, "🔮 MAGE", "HP:50 ATK:70 DEF:10 Move:2 Range:2",
                "Arcane Blast: Deal 2× ATK to target and 1× ATK to adjacent tiles.", new Color(0.6f, 0.3f, 0.9f));
            AddUnitInfo(content.transform, "🏹 ARCHER", "HP:60 ATK:50 DEF:15 Move:2 Range:3",
                "Volley: Strike all enemies in a 3×3 area for 100% ATK.", new Color(0.3f, 0.8f, 0.3f));
            AddUnitInfo(content.transform, "🛡 SHIELD BEARER", "HP:120 ATK:30 DEF:50 Move:1 Range:1",
                "Protect: Grant +30 DEF to adjacent allies for 2 turns.", new Color(0.3f, 0.5f, 0.8f));
            AddUnitInfo(content.transform, "🗡 ASSASSIN", "HP:80 ATK:60 DEF:10 Move:4 Range:1",
                "Backstab: Deal double damage (120) but only when behind the target.", new Color(0.7f, 0.2f, 0.3f));
            AddUnitInfo(content.transform, "✚ HEALER", "HP:100 ATK:20 DEF:20 Move:3 Range:2",
                "Heal: Heal target ally (heals 40 HP, or to full health if adjacent).", new Color(0.8f, 0.8f, 0.3f));

            // Hazards
            AddSection(content.transform, "TILE HAZARDS",
                "• LAVA: Deals 10 damage at the start of the unit's turn.\n" +
                "• MUD: Halves the unit's move range while standing on it.");

            // Tips
            AddSection(content.transform, "TIPS",
                "• Protect your Commander at all costs!\n" +
                "• Use Knights for flanking and mobility\n" +
                "• Mages and Archers are fragile but powerful from range\n" +
                "• Shield Bearers create defensive formations\n" +
                "• AI difficulty increases when you win, decreases when you lose");

            // Back button
            var backBtnGo = new GameObject("BackBtn");
            backBtnGo.transform.SetParent(panel.transform, false);
            var backRt = backBtnGo.AddComponent<RectTransform>();
            backRt.anchorMin = new Vector2(0.3f, 0.02f);
            backRt.anchorMax = new Vector2(0.7f, 0.08f);
            backRt.sizeDelta = Vector2.zero;
            var backImg = backBtnGo.AddComponent<Image>();
            backImg.color = new Color(0.5f, 0.3f, 0.3f);
            var backBtn = backBtnGo.AddComponent<Button>();
            backBtn.onClick.AddListener(Hide);
            var backTxtGo = new GameObject("Text");
            backTxtGo.transform.SetParent(backBtnGo.transform, false);
            var backTxtRt = backTxtGo.AddComponent<RectTransform>();
            backTxtRt.anchorMin = Vector2.zero; backTxtRt.anchorMax = Vector2.one;
            backTxtRt.sizeDelta = Vector2.zero;
            var backTxt = backTxtGo.AddComponent<Text>();
            backTxt.text = "← Back to Menu";
            backTxt.fontSize = 22;
            backTxt.color = Color.white;
            backTxt.alignment = TextAnchor.MiddleCenter;
            backTxt.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        }

        private void AddSection(Transform parent, string title, string body)
        {
            MainMenuUI.CreateLabel(parent, title, 24, new Color(0.8f, 0.7f, 0.5f), 36);
            var txt = MainMenuUI.CreateLabel(parent, body, 18, new Color(0.75f, 0.75f, 0.8f), 100);
            txt.alignment = TextAnchor.UpperLeft;
        }

        private void AddUnitInfo(Transform parent, string title, string stats, string ability, Color color)
        {
            var container = new GameObject("UnitInfo");
            container.transform.SetParent(parent, false);
            var rt = container.AddComponent<RectTransform>();
            rt.sizeDelta = new Vector2(0, 90);
            var bg = container.AddComponent<Image>();
            bg.color = new Color(color.r * 0.2f, color.g * 0.2f, color.b * 0.2f, 0.5f);
            var vl = container.AddComponent<VerticalLayoutGroup>();
            vl.childControlWidth = true; vl.childControlHeight = false;
            vl.padding = new RectOffset(10, 10, 5, 5);
            vl.spacing = 2;

            var titleTxt = MainMenuUI.CreateLabel(container.transform, title, 20, color, 26);
            titleTxt.alignment = TextAnchor.MiddleLeft;
            titleTxt.fontStyle = FontStyle.Bold;
            var statsTxt = MainMenuUI.CreateLabel(container.transform, stats, 16, new Color(0.7f, 0.7f, 0.7f), 22);
            statsTxt.alignment = TextAnchor.MiddleLeft;
            var abilityTxt = MainMenuUI.CreateLabel(container.transform, ability, 17, new Color(0.8f, 0.8f, 0.6f), 24);
            abilityTxt.alignment = TextAnchor.MiddleLeft;
        }

        public void Show()
        {
            if (panel != null) panel.SetActive(true);
        }

        public void Hide()
        {
            if (panel != null) panel.SetActive(false);
            var menu = FindAnyObjectByType<MainMenuUI>();
            if (menu != null) menu.Show();
        }
    }
}
