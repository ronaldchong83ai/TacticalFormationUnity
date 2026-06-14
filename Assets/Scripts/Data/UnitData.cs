using UnityEngine;
namespace TacticalFormation.Data
{
    public enum UnitClass
    {
        Commander,
        Warrior,
        Knight,
        Mage,
        Archer,
        ShieldBearer,
        Assassin,
        Healer
    }

    [System.Serializable]
    public class UnitData
    {
        public string unitId;
        public string displayName;
        public int maxHp;
        public int attack;
        public int defense;
        public int moveRange;
        public int attackRange;
        public int abilityRange;
        public UnitClass unitClass;
        public string abilityName;
        public string abilityDescription;
        public Sprite sprite;
        public Material material;

        public UnitStats CreateStats()
        {
            return new UnitStats
            {
                currentHp = maxHp,
                maxHp = maxHp,
                baseAttack = attack,
                baseDefense = defense,
                attack = attack,
                defense = defense,
                moveRange = moveRange,
                attackRange = attackRange,
                abilityRange = abilityRange,
                unitClass = unitClass,
                abilityName = abilityName,
                abilityDescription = abilityDescription,
                isAlive = true,
                abilityCooldown = 0,
                abilityUsesRemaining = 2
            };
        }

        /// <summary>
        /// Get the team-tinted color for a unit class.
        /// </summary>
        public static Color GetClassColor(UnitClass uc, bool isPlayer)
        {
            float sat = 0.7f;
            float val = 0.9f;
            float hue;
            switch (uc)
            {
                case UnitClass.Commander:   hue = isPlayer ? 0.60f : 0.00f; break; // Blue / Red
                case UnitClass.Warrior:     hue = isPlayer ? 0.55f : 0.03f; break;
                case UnitClass.Knight:      hue = isPlayer ? 0.50f : 0.08f; break;
                case UnitClass.Mage:        hue = isPlayer ? 0.72f : 0.85f; break; // Purple / Magenta
                case UnitClass.Archer:      hue = isPlayer ? 0.35f : 0.10f; break; // Teal / Orange
                case UnitClass.ShieldBearer:hue = isPlayer ? 0.58f : 0.05f; break;
                case UnitClass.Assassin:    hue = isPlayer ? 0.85f : 0.95f; break; // Pink / Dark Red
                case UnitClass.Healer:      hue = isPlayer ? 0.15f : 0.20f; break; // Yellow / Greenish
                default:                    hue = 0.5f; break;
            }
            return Color.HSVToRGB(hue, sat, val);
        }

        /// <summary>
        /// Get unit scale multiplier for visual distinction.
        /// </summary>
        public static Vector3 GetClassScale(UnitClass uc)
        {
            switch (uc)
            {
                case UnitClass.Commander:    return new Vector3(0.55f, 1.2f, 0.55f);
                case UnitClass.Warrior:      return new Vector3(0.5f, 1.0f, 0.5f);
                case UnitClass.Knight:       return new Vector3(0.55f, 0.9f, 0.55f);
                case UnitClass.Mage:         return new Vector3(0.4f, 1.1f, 0.4f);
                case UnitClass.Archer:       return new Vector3(0.4f, 1.0f, 0.4f);
                case UnitClass.ShieldBearer: return new Vector3(0.6f, 0.85f, 0.6f);
                case UnitClass.Assassin:     return new Vector3(0.4f, 0.95f, 0.4f);
                case UnitClass.Healer:       return new Vector3(0.45f, 1.05f, 0.45f);
                default:                     return new Vector3(0.5f, 1.0f, 0.5f);
            }
        }

        /// <summary>
        /// Create a properly balanced unit for a given class.
        /// </summary>
        public static UnitData CreateUnit(string id, UnitClass uc, bool isPlayer)
        {
            var data = new UnitData { unitId = id, unitClass = uc };
            switch (uc)
            {
                case UnitClass.Commander:
                    data.displayName = "Commander";
                    data.maxHp = 150; data.attack = 40; data.defense = 30;
                    data.moveRange = 2; data.attackRange = 1; data.abilityRange = 1;
                    data.abilityName = "Rally";
                    data.abilityDescription = "Boost all adjacent allies' ATK by 100% for 3 turns.";
                    break;
                case UnitClass.Warrior:
                    data.displayName = "Warrior";
                    data.maxHp = 100; data.attack = 45; data.defense = 35;
                    data.moveRange = 2; data.attackRange = 1; data.abilityRange = 1;
                    data.abilityName = "Whirlwind";
                    data.abilityDescription = "Deal ATK damage to all adjacent enemies.";
                    break;
                case UnitClass.Knight:
                    data.displayName = "Knight";
                    data.maxHp = 80; data.attack = 60; data.defense = 20;
                    data.moveRange = 4; data.attackRange = 1; data.abilityRange = 4;
                    data.abilityName = "Charge";
                    data.abilityDescription = "Dash in a straight line and deal double damage (2× ATK).";
                    break;
                case UnitClass.Mage:
                    data.displayName = "Mage";
                    data.maxHp = 50; data.attack = 70; data.defense = 10;
                    data.moveRange = 2; data.attackRange = 2; data.abilityRange = 2;
                    data.abilityName = "Arcane Blast";
                    data.abilityDescription = "Deal 2× ATK to target and 1× ATK to adjacent tiles.";
                    break;
                case UnitClass.Archer:
                    data.displayName = "Archer";
                    data.maxHp = 60; data.attack = 50; data.defense = 15;
                    data.moveRange = 2; data.attackRange = 3; data.abilityRange = 3;
                    data.abilityName = "Volley";
                    data.abilityDescription = "Strike all enemies in a 3×3 area for 100% ATK.";
                    break;
                case UnitClass.ShieldBearer:
                    data.displayName = "Shield Bearer";
                    data.maxHp = 120; data.attack = 30; data.defense = 50;
                    data.moveRange = 1; data.attackRange = 1; data.abilityRange = 1;
                    data.abilityName = "Protect";
                    data.abilityDescription = "Grant +30 DEF to adjacent allies for 2 turns.";
                    break;
                case UnitClass.Assassin:
                    data.displayName = "Assassin";
                    data.maxHp = 80; data.attack = 60; data.defense = 10;
                    data.moveRange = 4; data.attackRange = 1; data.abilityRange = 1;
                    data.abilityName = "Backstab";
                    data.abilityDescription = "Deal double damage (120) but only when behind the target.";
                    break;
                case UnitClass.Healer:
                    data.displayName = "Healer";
                    data.maxHp = 100; data.attack = 20; data.defense = 20;
                    data.moveRange = 3; data.attackRange = 2; data.abilityRange = 3;
                    data.abilityName = "Heal";
                    data.abilityDescription = "Heal target ally (heals 40 HP, or to full health if adjacent).";
                    break;
            }
            return data;
        }
    }
}
