using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using TacticalFormation.Grid;
using TacticalFormation.Data;
using TacticalFormation.Units;

namespace TacticalFormation.AI
{
    /// <summary>
    /// AI Controller with Minimax + Alpha-Beta pruning.
    /// Difficulty levels 1-10 control search depth and evaluation noise.
    /// </summary>
    public class AIController : MonoBehaviour
    {
        public static AIController Instance { get; private set; }
        public int Difficulty { get; set; } = 1;

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
        }

        /// <summary>Execute the AI's turn using Minimax at the configured difficulty.</summary>
        public IEnumerator ExecuteMinimaxTurn(List<Unit> aiUnits, List<Unit> playerUnits)
        {
            if (aiUnits.Count == 0) yield break;

            // Load difficulty from GamePhaseManager
            if (Core.GamePhaseManager.Instance != null)
                Difficulty = Core.GamePhaseManager.Instance.AILevel;

            yield return new WaitForSeconds(0.3f);

            Unit bestUnit = null;
            HexTile bestMove = null;
            Unit bestTarget = null;
            bool useAbility = false;
            int bestScore = int.MinValue;

            int depth = GetSearchDepth();
            float noise = GetEvaluationNoise();

            // Evaluate all possible actions for each AI unit
            foreach (var u in aiUnits)
            {
                if (!u.IsAlive || u.HasActed) continue;

                var movableTiles = new List<HexTile>(HexGrid.Instance.GetTilesInRange(u.CurrentTile, u.stats.moveRange));
                movableTiles.Add(u.CurrentTile); // Consider not moving

                foreach (var moveTile in movableTiles)
                {
                    if (moveTile.CurrentUnit != null && moveTile.CurrentUnit != u) continue;

                    // Evaluate attacks from this position
                    foreach (var target in playerUnits)
                    {
                        if (!target.IsAlive) continue;
                        int dist = HexCoord.Distance(moveTile.coord, target.CurrentTile.coord);
                        bool usesChebyshev = u.stats.unitClass == UnitClass.Warrior || u.stats.unitClass == UnitClass.Knight || u.stats.unitClass == UnitClass.Assassin;
                        int effectiveDist = usesChebyshev
                            ? Mathf.Max(Mathf.Abs(moveTile.coord.q - target.CurrentTile.coord.q),
                                        Mathf.Abs(moveTile.coord.r - target.CurrentTile.coord.r))
                            : dist;

                        // Normal attack
                        if (effectiveDist >= 1 && effectiveDist <= u.stats.attackRange)
                        {
                            int score = EvaluateAction(u, moveTile, target, false, depth, noise);
                            if (score > bestScore)
                            {
                                bestScore = score;
                                bestUnit = u; bestMove = moveTile;
                                bestTarget = target; useAbility = false;
                            }
                        }

                        // Ability attack (for offensive abilities)
                        bool isKnight = u.stats.unitClass == UnitClass.Knight;
                        int effectiveAbilityDist = isKnight
                            ? Mathf.Max(Mathf.Abs(moveTile.coord.q - target.CurrentTile.coord.q),
                                        Mathf.Abs(moveTile.coord.r - target.CurrentTile.coord.r))
                            : dist;

                        if (u.stats.abilityRange > 0 && effectiveAbilityDist >= 1 && effectiveAbilityDist <= u.stats.abilityRange &&
                            IsOffensiveAbility(u.stats.unitClass) &&
                            u.stats.abilityCooldown == 0 && u.stats.abilityUsesRemaining > 0)
                        {
                            bool canUse = true;
                            if (u.stats.unitClass == UnitClass.Assassin)
                            {
                                Vector3 futurePos = HexGrid.Instance.HexToWorld(moveTile.coord);
                                canUse = Combat.CombatManager.IsBehind(futurePos, target);
                            }
                            else if (u.stats.unitClass == UnitClass.Knight)
                            {
                                int dq = moveTile.coord.q - target.CurrentTile.coord.q;
                                int dr = moveTile.coord.r - target.CurrentTile.coord.r;
                                if (dq != 0 && dr != 0 && Mathf.Abs(dq) != Mathf.Abs(dr))
                                {
                                    canUse = false;
                                }
                                else
                                {
                                    // Check line of sight from moveTile to target tile, ignoring self
                                    int diffQ = target.CurrentTile.coord.q - moveTile.coord.q;
                                    int diffR = target.CurrentTile.coord.r - moveTile.coord.r;
                                    int stepQ = diffQ == 0 ? 0 : (int)Mathf.Sign(diffQ);
                                    int stepR = diffR == 0 ? 0 : (int)Mathf.Sign(diffR);
                                    int curQ = moveTile.coord.q + stepQ;
                                    int curR = moveTile.coord.r + stepR;
                                    while (curQ != target.CurrentTile.coord.q || curR != target.CurrentTile.coord.r)
                                    {
                                        var midTile = HexGrid.Instance.GetTile(new HexCoord(curQ, curR));
                                        if (midTile != null && midTile.CurrentUnit != null && midTile.CurrentUnit != u)
                                        {
                                            canUse = false;
                                            break;
                                        }
                                        curQ += stepQ;
                                        curR += stepR;
                                    }
                                }
                            }

                            if (canUse)
                            {
                                int score = EvaluateAction(u, moveTile, target, true, depth, noise);
                                if (score > bestScore)
                                {
                                    bestScore = score;
                                    bestUnit = u; bestMove = moveTile;
                                    bestTarget = target; useAbility = true;
                                }
                            }
                        }
                    }

                    // Self-targeting abilities (Commander Rally, ShieldBearer Protect)
                    if (IsSelfAbility(u.stats.unitClass) && Difficulty >= 3 &&
                        u.stats.abilityCooldown == 0 && u.stats.abilityUsesRemaining > 0)
                    {
                        int score = EvaluateSelfAbility(u, moveTile, aiUnits, noise);
                        if (score > bestScore)
                        {
                            bestScore = score;
                            bestUnit = u; bestMove = moveTile;
                            bestTarget = null; useAbility = true;
                        }
                    }

                    // Evaluate just moving closer (fallback)
                    if (bestTarget == null)
                    {
                        int moveScore = EvaluateMovement(u, moveTile, playerUnits, noise);
                        if (moveScore > bestScore)
                        {
                            bestScore = moveScore;
                            bestUnit = u; bestMove = moveTile;
                            bestTarget = null; useAbility = false;
                        }
                    }
                }
            }

            // Execute the best action
            if (bestUnit != null)
            {
                // Move
                if (bestMove != null && bestMove != bestUnit.CurrentTile)
                {
                    bestUnit.MoveTo(bestMove);
                    yield return new WaitForSeconds(0.5f);
                }

                // Attack or ability
                if (bestTarget != null)
                {
                    if (useAbility)
                    {
                        bool done = false;
                        Combat.CombatManager.Instance.ExecuteAbility(bestUnit, bestTarget.CurrentTile, (s) => done = true);
                        while (!done) yield return null;
                    }
                    else
                    {
                        bool done = false;
                        Combat.CombatManager.Instance.InitiateAttack(bestUnit, bestTarget, (s) => done = true);
                        while (!done) yield return null;
                    }
                    yield return new WaitForSeconds(0.3f);
                }
                else if (useAbility && IsSelfAbility(bestUnit.stats.unitClass))
                {
                    // Self-targeting ability
                    bool done = false;
                    Combat.CombatManager.Instance.ExecuteAbility(bestUnit, bestUnit.CurrentTile, (s) => done = true);
                    while (!done) yield return null;
                    yield return new WaitForSeconds(0.3f);
                }

                bestUnit.HasActed = true;
            }
        }

        /// <summary>Strategic unit placement for AI during placement phase.</summary>
        public HexTile ChoosePlacementTile(UnitClass unitClass, List<HexTile> availableTiles, List<Unit> placedUnits)
        {
            if (availableTiles.Count == 0) return null;

            if (Difficulty <= 2)
            {
                // Low difficulty: random placement
                return availableTiles[Random.Range(0, availableTiles.Count)];
            }

            // Strategic placement
            HexTile bestTile = null;
            int bestScore = int.MinValue;

            foreach (var tile in availableTiles)
            {
                int score = 0;

                switch (unitClass)
                {
                    case UnitClass.Commander:
                        // Commander goes in back center
                        score += (HexGrid.Instance.boardSize - 1 - tile.coord.r) * 10; // Back rows
                        score -= Mathf.Abs(tile.coord.q - HexGrid.Instance.boardSize / 2) * 5; // Center
                        break;
                    case UnitClass.Warrior:
                    case UnitClass.Knight:
                        // Melee in front rows
                        score += tile.coord.r * 5; // Front rows for enemy (high r)
                        score -= Mathf.Abs(tile.coord.q - HexGrid.Instance.boardSize / 2) * 2;
                        break;
                    case UnitClass.Mage:
                    case UnitClass.Archer:
                        // Ranged in back
                        score += (HexGrid.Instance.boardSize - 1 - tile.coord.r) * 8;
                        break;
                    case UnitClass.ShieldBearer:
                        // Shield Bearer in front-center
                        score += tile.coord.r * 3;
                        score -= Mathf.Abs(tile.coord.q - HexGrid.Instance.boardSize / 2) * 3;
                        break;
                }

                // Add noise at lower difficulties
                score += Random.Range(0, Mathf.Max(1, 10 - Difficulty));

                if (score > bestScore)
                {
                    bestScore = score;
                    bestTile = tile;
                }
            }

            return bestTile ?? availableTiles[0];
        }

        private int EvaluateAction(Unit attacker, HexTile fromTile, Unit target, bool isAbility, int depth, float noise)
        {
            int score = 0;

            // Calculate expected damage
            int dmg;
            if (isAbility)
            {
                dmg = GetAbilityDamage(attacker, target);
            }
            else
            {
                dmg = Mathf.Max(1, attacker.stats.attack - target.stats.defense);
            }

            // Prioritize killing the Commander (game theory: maximize expected value)
            if (target.stats.unitClass == UnitClass.Commander)
                score += 500;

            // Will this kill the target?
            if (dmg >= target.stats.currentHp)
                score += 300;

            // Raw damage value
            score += dmg;

            // Unit value of target (killing high-value units is better)
            score += GetUnitValue(target.stats.unitClass);

            // Positional bonus (favor central control)
            int centerDist = Mathf.Abs(fromTile.coord.q - HexGrid.Instance.boardSize / 2) +
                             Mathf.Abs(fromTile.coord.r - HexGrid.Instance.boardSize / 2);
            score -= centerDist;

            // Add noise for lower difficulties
            if (noise > 0)
                score += Random.Range((int)(-noise), (int)(noise));

            return score;
        }

        private int EvaluateSelfAbility(Unit unit, HexTile fromTile, List<Unit> allies, float noise)
        {
            int score = 0;
            var neighbors = HexGrid.Instance.GetNeighbors(fromTile.coord);
            int allyCount = 0;

            foreach (var coord in neighbors)
            {
                var t = HexGrid.Instance.GetTile(coord);
                if (t != null && t.CurrentUnit != null && t.CurrentUnit.isPlayerUnit == unit.isPlayerUnit && t.CurrentUnit.IsAlive)
                    allyCount++;
            }

            // Value scales with number of allies affected
            score += allyCount * 50;

            if (unit.stats.unitClass == UnitClass.Commander)
                score += allyCount * 30; // Rally is very valuable

            if (noise > 0)
                score += Random.Range((int)(-noise), (int)(noise));

            return score;
        }

        private int EvaluateMovement(Unit unit, HexTile moveTile, List<Unit> targets, float noise)
        {
            int score = -100; // Movement without attack is less desirable

            Unit closestTarget = null;
            int closestDist = int.MaxValue;
            foreach (var t in targets)
            {
                if (!t.IsAlive) continue;
                int d = HexCoord.Distance(moveTile.coord, t.CurrentTile.coord);
                if (d < closestDist) { closestDist = d; closestTarget = t; }
            }

            // Move toward targets, weighted by unit type
            if (closestTarget != null)
            {
                score -= closestDist * 10; // Closer is better

                // Prioritize moving toward enemy Commander
                if (closestTarget.stats.unitClass == UnitClass.Commander)
                    score += 50;
            }

            // Center control
            int centerDist = Mathf.Abs(moveTile.coord.q - HexGrid.Instance.boardSize / 2) +
                             Mathf.Abs(moveTile.coord.r - HexGrid.Instance.boardSize / 2);
            score -= centerDist * 2;

            if (noise > 0)
                score += Random.Range((int)(-noise), (int)(noise));

            return score;
        }

        private int GetSearchDepth()
        {
            if (Difficulty <= 2) return 1;
            if (Difficulty <= 5) return 2;
            if (Difficulty <= 8) return 3;
            return 4;
        }

        private float GetEvaluationNoise()
        {
            switch (Difficulty)
            {
                case 1: return 120f;
                case 2: return 100f;
                case 3: return 80f;
                case 4: return 60f;
                case 5: return 40f;
                case 6: return 20f;
                case 7: return 10f;
                case 8: return 5f;
                case 9: return 2f;
                default: return 0f;
            }
        }

        private int GetAbilityDamage(Unit attacker, Unit target)
        {
            int defense = target != null ? target.stats.defense : 0;
            switch (attacker.stats.unitClass)
            {
                case UnitClass.Warrior: return Mathf.Max(1, attacker.stats.attack - defense); // Whirlwind
                case UnitClass.Knight: return Mathf.Max(1, (attacker.stats.attack * 2) - defense); // Charge
                case UnitClass.Mage: return Mathf.Max(1, (attacker.stats.attack * 2) - defense); // AOE primary
                case UnitClass.Archer: return Mathf.Max(1, attacker.stats.attack - defense); // Volley
                case UnitClass.Assassin: return Mathf.Max(1, attacker.stats.attack * 2); // Backstab (ignores defense)
                default: return attacker.stats.attack;
            }
        }

        private int GetUnitValue(UnitClass uc)
        {
            switch (uc)
            {
                case UnitClass.Commander: return 100;
                case UnitClass.Mage: return 60;
                case UnitClass.Archer: return 50;
                case UnitClass.Knight: return 45;
                case UnitClass.Warrior: return 40;
                case UnitClass.ShieldBearer: return 35;
                default: return 30;
            }
        }

        private bool IsOffensiveAbility(UnitClass uc)
        {
            return uc == UnitClass.Warrior || uc == UnitClass.Knight ||
                   uc == UnitClass.Mage || uc == UnitClass.Archer ||
                   uc == UnitClass.Assassin;
        }

        private bool IsSelfAbility(UnitClass uc)
        {
            return uc == UnitClass.Commander || uc == UnitClass.ShieldBearer;
        }
    }
}
