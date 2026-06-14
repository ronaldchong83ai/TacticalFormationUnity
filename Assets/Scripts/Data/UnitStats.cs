using System.Collections.Generic;
using UnityEngine;
using TacticalFormation.Grid;

namespace TacticalFormation.Data
{
    [System.Serializable]
    public class Buff
    {
        public string name;
        public int attackMod;
        public int defenseMod;
        public int damagePerTurn;
        public int turnsRemaining;

        public Buff(string name, int atkMod, int defMod, int turns, int dmgPerTurn = 0)
        {
            this.name = name;
            this.attackMod = atkMod;
            this.defenseMod = defMod;
            this.turnsRemaining = turns;
            this.damagePerTurn = dmgPerTurn;
        }
    }

    /// <summary>
    /// Runtime stats for a unit instance.
    /// </summary>
    [System.Serializable]
    public class UnitStats
    {
        public int currentHp;
        public int maxHp;
        public int baseAttack;
        public int baseDefense;
        public int attack;
        public int defense;
        public int moveRange;
        public int attackRange;
        public int abilityRange;
        public UnitClass unitClass;
        public string abilityName;
        public string abilityDescription;
        public bool isAlive;
        public int abilityCooldown = 0;
        public int abilityUsesRemaining = 2;

        public List<Buff> activeBuffs = new List<Buff>();

        public float HpPercent => maxHp > 0 ? (float)currentHp / maxHp : 0f;

        public int GetEffectiveMoveRange(HexTile currentTile)
        {
            if (currentTile != null && currentTile.Hazard == TileHazard.Mud)
                return Mathf.Max(1, moveRange / 2);
            return moveRange;
        }

        public bool CanMoveTo(HexTile tile, HexTile origin)
        {
            if (tile == null || origin == null) return false;
            int dist = HexTile.Distance(origin, tile);
            return dist <= moveRange && dist > 0 && tile.IsWalkable;
        }

        public bool CanAttack(HexTile tile, HexTile origin)
        {
            if (tile == null || origin == null) return false;
            int dist = HexTile.Distance(origin, tile);
            return dist >= 1 && dist <= attackRange;
        }

        public bool CanUseAbility(HexTile tile, HexTile origin)
        {
            if (tile == null || origin == null) return false;
            int dist = HexTile.Distance(origin, tile);
            return dist >= 0 && dist <= abilityRange;
        }

        public void AddBuff(Buff buff)
        {
            activeBuffs.Add(buff);
            RecalculateStats();
        }

        public int TickBuffs()
        {
            bool changed = false;
            int totalDamage = 0;
            for (int i = activeBuffs.Count - 1; i >= 0; i--)
            {
                totalDamage += activeBuffs[i].damagePerTurn;
                activeBuffs[i].turnsRemaining--;
                if (activeBuffs[i].turnsRemaining <= 0)
                {
                    activeBuffs.RemoveAt(i);
                    changed = true;
                }
            }
            if (changed) RecalculateStats();
            return totalDamage;
        }

        public void RecalculateStats()
        {
            attack = baseAttack;
            defense = baseDefense;
            foreach (var buff in activeBuffs)
            {
                attack += buff.attackMod;
                defense += buff.defenseMod;
            }
            attack = Mathf.Max(0, attack);
            defense = Mathf.Max(0, defense);
        }

        public string GetBuffSummary()
        {
            if (activeBuffs.Count == 0) return "";
            var sb = new System.Text.StringBuilder();
            foreach (var b in activeBuffs)
            {
                sb.Append(b.name);
                sb.Append(" (");
                sb.Append(b.turnsRemaining);
                sb.Append("t) ");
            }
            return sb.ToString();
        }
    }
}
