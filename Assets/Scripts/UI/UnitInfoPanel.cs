using UnityEngine;
using UnityEngine.UI;
using TacticalFormation.Turns;

namespace TacticalFormation.UI
{
    /// <summary>
    /// Displays selected unit's stats on screen (bottom left).
    /// Shows HP bar, stats, active buffs, ability info.
    /// </summary>
    public class UnitInfoPanel : MonoBehaviour
    {
        private GameObject panel;
        private Text unitNameText;
        private Text unitClassText;
        private Text hpText;
        private Image hpFill;
        private Text attackText;
        private Text defenseText;
        private Text moveRangeText;
        private Text attackRangeText;
        private Text abilityNameText;
        private Text abilityDescText;
        private Text buffsText;

        private Units.Unit displayedUnit;
        private Data.UnitStats displayedStats;
        private string displayedName;
        private float displayedHpPercent;

        public void Initialize(Transform parent)
        {
            BuildPanel(parent);
            panel.SetActive(false);
        }

        private void Start()
        {
            if (TurnManager.Instance != null)
            {
                TurnManager.Instance.OnUnitSelected += ShowUnitInfo;
                TurnManager.Instance.OnUnitDeselected += HideUnitInfo;
            }
        }

        private void OnDestroy()
        {
            if (TurnManager.Instance != null)
            {
                TurnManager.Instance.OnUnitSelected -= ShowUnitInfo;
                TurnManager.Instance.OnUnitDeselected -= HideUnitInfo;
            }
        }

        private void BuildPanel(Transform parent)
        {
            panel = MainMenuUI.CreatePanel(parent, "UnitInfoPanel", Color.clear);
            var rt = panel.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(1f, 0.5f);
            rt.anchorMax = new Vector2(1f, 0.5f);
            rt.pivot = new Vector2(1f, 0.5f);
            rt.anchoredPosition = new Vector2(-10f, 0f);
            rt.sizeDelta = new Vector2(260f, 320f);

            var bg = panel.AddComponent<Image>();
            bg.color = new Color(0.08f, 0.08f, 0.15f, 0.9f);

            var layout = panel.AddComponent<VerticalLayoutGroup>();
            layout.childAlignment = TextAnchor.UpperLeft;
            layout.spacing = 3;
            layout.childControlWidth = true;
            layout.childControlHeight = false;
            layout.padding = new RectOffset(10, 10, 8, 8);

            // Unit name
            unitNameText = MainMenuUI.CreateLabel(panel.transform, "Unit Name", 28, new Color(0.9f, 0.85f, 0.6f), 40);
            unitNameText.alignment = TextAnchor.MiddleLeft;
            unitNameText.fontStyle = FontStyle.Bold;

            // Unit class
            unitClassText = MainMenuUI.CreateLabel(panel.transform, "Class", 22, new Color(0.6f, 0.7f, 0.9f), 28);
            unitClassText.alignment = TextAnchor.MiddleLeft;

            // HP bar
            var hpBarContainer = new GameObject("HpBar");
            hpBarContainer.transform.SetParent(panel.transform, false);
            var hpBarRt = hpBarContainer.AddComponent<RectTransform>();
            hpBarRt.sizeDelta = new Vector2(0, 24);

            var hpBarBg = hpBarContainer.AddComponent<Image>();
            hpBarBg.color = new Color(0.2f, 0.2f, 0.2f);

            var fillGo = new GameObject("Fill");
            fillGo.transform.SetParent(hpBarContainer.transform, false);
            var fillRt = fillGo.AddComponent<RectTransform>();
            fillRt.anchorMin = Vector2.zero;
            fillRt.anchorMax = new Vector2(1, 1);
            fillRt.sizeDelta = Vector2.zero;
            hpFill = fillGo.AddComponent<Image>();
            hpFill.color = new Color(0.2f, 0.8f, 0.3f);

            var hpTxtGo = new GameObject("HpText");
            hpTxtGo.transform.SetParent(hpBarContainer.transform, false);
            var hpTxtRt = hpTxtGo.AddComponent<RectTransform>();
            hpTxtRt.anchorMin = Vector2.zero; hpTxtRt.anchorMax = Vector2.one;
            hpTxtRt.sizeDelta = Vector2.zero;
            hpText = hpTxtGo.AddComponent<Text>();
            hpText.text = "10/10";
            hpText.fontSize = 22;
            hpText.color = Color.white;
            hpText.alignment = TextAnchor.MiddleCenter;
            hpText.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            // Stats row
            var statsRow = new GameObject("Stats");
            statsRow.transform.SetParent(panel.transform, false);
            var statsRt = statsRow.AddComponent<RectTransform>();
            statsRt.sizeDelta = new Vector2(0, 20);
            var statsLayout = statsRow.AddComponent<HorizontalLayoutGroup>();
            statsLayout.childAlignment = TextAnchor.MiddleLeft;
            statsLayout.spacing = 10;
            statsLayout.childControlWidth = true; statsLayout.childControlHeight = true;

            attackText = MainMenuUI.CreateLabel(statsRow.transform, "ATK: 5", 22, new Color(0.9f, 0.5f, 0.3f), 28);
            attackText.alignment = TextAnchor.MiddleLeft;
            defenseText = MainMenuUI.CreateLabel(statsRow.transform, "DEF: 2", 22, new Color(0.3f, 0.6f, 0.9f), 28);
            defenseText.alignment = TextAnchor.MiddleLeft;

            // Range row
            var rangeRow = new GameObject("Ranges");
            rangeRow.transform.SetParent(panel.transform, false);
            var rangeRt = rangeRow.AddComponent<RectTransform>();
            rangeRt.sizeDelta = new Vector2(0, 18);
            var rangeLayout = rangeRow.AddComponent<HorizontalLayoutGroup>();
            rangeLayout.childAlignment = TextAnchor.MiddleLeft;
            rangeLayout.spacing = 10;
            rangeLayout.childControlWidth = true; rangeLayout.childControlHeight = true;

            moveRangeText = MainMenuUI.CreateLabel(rangeRow.transform, "MOV: 3", 20, new Color(0.5f, 0.8f, 0.5f), 24);
            moveRangeText.alignment = TextAnchor.MiddleLeft;
            attackRangeText = MainMenuUI.CreateLabel(rangeRow.transform, "RNG: 1", 20, new Color(0.8f, 0.5f, 0.5f), 24);
            attackRangeText.alignment = TextAnchor.MiddleLeft;

            // Ability
            abilityNameText = MainMenuUI.CreateLabel(panel.transform, "⚡ Ability", 22, new Color(0.7f, 0.5f, 0.9f), 28);
            abilityNameText.alignment = TextAnchor.MiddleLeft;
            abilityDescText = MainMenuUI.CreateLabel(panel.transform, "Description", 18, new Color(0.6f, 0.6f, 0.7f), 60);
            abilityDescText.alignment = TextAnchor.UpperLeft;

            // Buffs
            buffsText = MainMenuUI.CreateLabel(panel.transform, "", 18, new Color(0.4f, 0.8f, 0.4f), 28);
            buffsText.alignment = TextAnchor.MiddleLeft;
        }

        public void ShowUnitInfo(Units.Unit unit)
        {
            displayedUnit = unit;
            if (unit == null) { if (panel != null) panel.SetActive(false); return; }

            displayedStats = unit.stats;
            string classStr = unit.stats.unitClass.ToString();
            if (unit.stats.unitClass == Data.UnitClass.ShieldBearer) classStr = "Shield Bearer";
            displayedName = (unit.isPlayerUnit ? "Player " : "Enemy ") + classStr;
            if (panel != null) panel.SetActive(true);
            RefreshDisplay();
        }

        public void ShowUnitClassInfo(Data.UnitClass uc)
        {
            displayedUnit = null;
            var data = Data.UnitData.CreateUnit(uc.ToString(), uc, true);
            displayedStats = data.CreateStats();
            displayedName = data.displayName;
            if (panel != null) panel.SetActive(true);
            RefreshDisplay();
        }

        public void HideUnitInfo(Units.Unit unit)
        {
            if (panel != null) panel.SetActive(false);
            displayedUnit = null;
            displayedStats = null;
        }

        private void Update()
        {
            if (panel == null || !panel.activeSelf) return;

            if (displayedUnit != null && displayedUnit.IsAlive)
            {
                // Animate HP bar
                float target = displayedUnit.stats.HpPercent;
                displayedHpPercent = Mathf.Lerp(displayedHpPercent, target, Time.deltaTime * 5f);

                if (hpFill != null)
                {
                    hpFill.rectTransform.anchorMax = new Vector2(displayedHpPercent, 1);
                    hpFill.color = displayedHpPercent > 0.5f
                        ? Color.Lerp(new Color(0.8f, 0.8f, 0.2f), new Color(0.2f, 0.8f, 0.3f), (displayedHpPercent - 0.5f) * 2f)
                        : Color.Lerp(new Color(0.9f, 0.2f, 0.2f), new Color(0.8f, 0.8f, 0.2f), displayedHpPercent * 2f);
                }

                // Refresh every few frames
                if (Time.frameCount % 15 == 0) RefreshDisplay();
            }
            else if (displayedStats != null && displayedUnit == null)
            {
                // For dummy unit class info, HP is always 100%
                displayedHpPercent = Mathf.Lerp(displayedHpPercent, 1f, Time.deltaTime * 5f);
                if (hpFill != null)
                {
                    hpFill.rectTransform.anchorMax = new Vector2(displayedHpPercent, 1);
                    hpFill.color = new Color(0.2f, 0.8f, 0.3f);
                }
            }
        }

        private void RefreshDisplay()
        {
            if (displayedStats == null) return;
            var stats = displayedStats;

            if (unitNameText != null) unitNameText.text = displayedName;
            if (unitClassText != null)
            {
                string classStr = stats.unitClass.ToString();
                if (stats.unitClass == Data.UnitClass.ShieldBearer) classStr = "Shield Bearer";
                unitClassText.text = classStr;
            }
            if (hpText != null) hpText.text = $"{stats.currentHp}/{stats.maxHp}";
            if (attackText != null)
            {
                int buffedAtk = stats.attack - stats.baseAttack;
                attackText.text = buffedAtk != 0
                    ? $"ATK: {stats.attack} ({(buffedAtk > 0 ? "+" : "")}{buffedAtk})"
                    : $"ATK: {stats.attack}";
            }
            if (defenseText != null)
            {
                int buffedDef = stats.defense - stats.baseDefense;
                defenseText.text = buffedDef != 0
                    ? $"DEF: {stats.defense} ({(buffedDef > 0 ? "+" : "")}{buffedDef})"
                    : $"DEF: {stats.defense}";
            }
            if (moveRangeText != null)
            {
                int moveVal = (displayedUnit != null && displayedUnit.CurrentTile != null) 
                    ? stats.GetEffectiveMoveRange(displayedUnit.CurrentTile) 
                    : stats.moveRange;
                moveRangeText.text = $"MOV: {moveVal}";
            }
            if (attackRangeText != null) attackRangeText.text = $"RNG: {stats.attackRange}";
            if (abilityNameText != null) abilityNameText.text = $"⚡ {stats.abilityName}";
            if (abilityDescText != null) abilityDescText.text = stats.abilityDescription;
            if (buffsText != null)
            {
                string buffSummary = stats.GetBuffSummary();
                buffsText.text = string.IsNullOrEmpty(buffSummary) ? "" : $"Buffs: {buffSummary}";
            }

            displayedHpPercent = stats.HpPercent;
        }
    }
}
