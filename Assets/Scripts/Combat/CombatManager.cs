using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using TacticalFormation.Grid;
using TacticalFormation.Data;

namespace TacticalFormation.Combat
{
    /// <summary>
    /// Manages combat actions: initiating attacks, resolving damage, counter-attacks, abilities.
    /// </summary>
    public class CombatManager : MonoBehaviour
    {
        public static CombatManager Instance { get; private set; }
        public bool IsResolvingCombat { get; private set; }
        public static List<Network.TargetResult> activeNetworkResults = null;

        public static bool AreIdsEquivalent(string idA, string idB)
        {
            if (idA == idB) return true;
            if (string.IsNullOrEmpty(idA) || string.IsNullOrEmpty(idB)) return false;

            string mappedA = idA;
            if (mappedA.StartsWith("P_")) mappedA = "E_" + mappedA.Substring(2);
            else if (mappedA.StartsWith("E_")) mappedA = "P_" + mappedA.Substring(2);

            return mappedA == idB;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
        }

        /// <summary>
        /// Initiate an attack from attacker to defender.
        /// </summary>
        public void InitiateAttack(Units.Unit attacker, Units.Unit defender, System.Action<bool> onComplete)
        {
            if (IsResolvingCombat || attacker == null || defender == null || !attacker.IsAlive || !defender.IsAlive)
            {
                onComplete?.Invoke(false);
                return;
            }

            int dist = HexCoord.Distance(attacker.CurrentTile.coord, defender.CurrentTile.coord);
            bool usesChebyshev = attacker.stats.unitClass == UnitClass.Warrior || attacker.stats.unitClass == UnitClass.Knight || attacker.stats.unitClass == UnitClass.Assassin;
            int effectiveDist = usesChebyshev
                ? Mathf.Max(Mathf.Abs(attacker.CurrentTile.coord.q - defender.CurrentTile.coord.q),
                            Mathf.Abs(attacker.CurrentTile.coord.r - defender.CurrentTile.coord.r))
                : dist;

            if (effectiveDist > attacker.stats.attackRange || effectiveDist < 1)
            {
                Debug.LogWarning($"Attack out of range: dist={effectiveDist}, range={attacker.stats.attackRange}");
                onComplete?.Invoke(false);
                return;
            }

            IsResolvingCombat = true;
            StartCoroutine(AttackSequence(attacker, defender, onComplete));
        }

        private IEnumerator AttackSequence(Units.Unit attacker, Units.Unit defender, System.Action<bool> onComplete)
        {
            // Focus camera
            if (Core.CameraController.Instance != null)
                Core.CameraController.Instance.FocusOn(
                    (attacker.transform.position + defender.transform.position) * 0.5f);

            yield return new WaitForSeconds(0.2f);

            // Main attack
            bool defenderDied = false;
            yield return AttackResolver.Instance.ResolveAttack(attacker, defender, (damage) =>
            {
                defenderDied = !defender.IsAlive;
            });

            IsResolvingCombat = false;
            onComplete?.Invoke(true);
        }

        /// <summary>Execute a unit's special ability.</summary>
        public void ExecuteAbility(Units.Unit unit, Grid.HexTile targetTile, System.Action<bool> onComplete)
        {
            if (IsResolvingCombat || unit == null || !unit.IsAlive)
            {
                onComplete?.Invoke(false);
                return;
            }

            IsResolvingCombat = true;
            unit.stats.abilityCooldown = 2;
            unit.stats.abilityUsesRemaining--;

            StartCoroutine(AbilitySequence(unit, targetTile, onComplete));
        }

        private IEnumerator AbilitySequence(Units.Unit unit, Grid.HexTile targetTile, System.Action<bool> onComplete)
        {
            Debug.Log($"{unit.unitId} used ability: {unit.stats.abilityName}");

            // Focus camera on caster
            if (Core.CameraController.Instance != null)
                Core.CameraController.Instance.FocusOn(unit.transform.position);

            yield return new WaitForSeconds(0.2f);

            switch (unit.stats.unitClass)
            {
                case UnitClass.Commander:
                    yield return AbilityRally(unit);
                    break;
                case UnitClass.Warrior:
                    yield return AbilityWhirlwind(unit);
                    break;
                case UnitClass.Knight:
                    yield return AbilityCharge(unit, targetTile);
                    break;
                case UnitClass.Mage:
                    yield return AbilityArcaneBlast(unit, targetTile);
                    break;
                case UnitClass.Archer:
                    yield return AbilityVolley(unit, targetTile);
                    break;
                case UnitClass.ShieldBearer:
                    yield return AbilityProtect(unit);
                    break;
                case UnitClass.Assassin:
                    yield return AbilityBackstab(unit, targetTile);
                    break;
                case UnitClass.Healer:
                    yield return AbilityHeal(unit, targetTile);
                    break;
            }

            IsResolvingCombat = false;
            onComplete?.Invoke(true);
        }

        /// <summary>Commander: Boost adjacent allies' ATK by 20% for 3 turns.</summary>
        private IEnumerator AbilityRally(Units.Unit unit)
        {
            var neighbors = Grid.HexGrid.Instance.GetNeighbors(unit.CurrentTile.coord);
            int buffed = 0;
            foreach (var coord in neighbors)
            {
                var t = Grid.HexGrid.Instance.GetTile(coord);
                if (t != null && t.CurrentUnit != null && t.CurrentUnit.isPlayerUnit == unit.isPlayerUnit && t.CurrentUnit.IsAlive)
                {
                    int rallyBonus = Mathf.RoundToInt(t.CurrentUnit.stats.baseAttack * 1.0f);
                    t.CurrentUnit.AddBuff(new Buff("Rally", rallyBonus, 0, 3));
                    if (VFX.ParticleManager.Instance != null)
                        VFX.ParticleManager.Instance.PlayRallyCastEffect(t.CurrentUnit.transform.position);
                    buffed++;
                }
            }
            // Also buff self
            int selfBonus = Mathf.RoundToInt(unit.stats.baseAttack * 0.1f);
            unit.AddBuff(new Buff("Rally", selfBonus, 0, 3));
            if (VFX.ParticleManager.Instance != null)
                VFX.ParticleManager.Instance.PlayRallyCastEffect(unit.transform.position);

            Debug.Log($"Rally buffed {buffed} allies");

            // Log Rally
            var menu = UI.ActionMenu.Instance;
            if (menu != null)
            {
                string casterName = (unit.isPlayerUnit ? "Player " : "Enemy ") + unit.stats.unitClass;
                menu.AddLog($"👑  {casterName} cast Rally! Buffed {buffed} adjacent allies.", new Color(1f, 0.85f, 0.3f));
            }

            yield return new WaitForSeconds(0.5f);
        }

        /// <summary>Warrior: Damage all adjacent enemies (including diagonals).</summary>
        private IEnumerator AbilityWhirlwind(Units.Unit unit)
        {
            var neighbors = Grid.HexGrid.Instance.GetNeighborsAllDirections(unit.CurrentTile.coord);
            int hits = 0;
            List<string> hitDetails = new List<string>();

            // Spin animation
            float spinDuration = 0.4f;
            float elapsed = 0;
            while (elapsed < spinDuration)
            {
                elapsed += Time.deltaTime;
                unit.transform.Rotate(Vector3.up, 720f * Time.deltaTime);
                yield return null;
            }

            if (VFX.ParticleManager.Instance != null)
                VFX.ParticleManager.Instance.PlayAOEExplosion(unit.transform.position, new Color(1f, 0.5f, 0.1f), 1f);

            foreach (var coord in neighbors)
            {
                var t = Grid.HexGrid.Instance.GetTile(coord);
                if (t != null && t.CurrentUnit != null && t.CurrentUnit.isPlayerUnit != unit.isPlayerUnit && t.CurrentUnit.IsAlive)
                {
                    // Cache the unit reference BEFORE any damage is applied
                    var target = t.CurrentUnit;

                    int actualDmg;
                    bool isBlocked;
                    var netResult = activeNetworkResults?.Find(r => AreIdsEquivalent(r.targetId, target.unitId));
                    if (netResult != null)
                    {
                        actualDmg = netResult.damage;
                        isBlocked = netResult.isBlocked;
                        target.ApplySynchronizedDamage(actualDmg, isBlocked);
                    }
                    else
                    {
                        int dmg = Mathf.Max(1, unit.stats.attack - target.stats.defense);
                        bool isProtected = target.stats.activeBuffs.Exists(b => b.name == "Protect");
                        actualDmg = isProtected ? 0 : dmg;
                        isBlocked = isProtected;
                        target.TakeDamage(unit.stats.attack);
                    }

                    if (AttackResolver.Instance != null)
                    {
                        AttackResolver.Instance.ShowDamageNumber(target.transform.position, actualDmg);
                    }
                    string targetName = (target.isPlayerUnit ? "Player " : "Enemy ") + target.stats.unitClass;
                    if (isBlocked)
                    {
                        hitDetails.Add($"{targetName} (BLOCKED)");
                    }
                    else
                    {
                        hitDetails.Add($"{targetName} for {actualDmg} damage");
                    }
                    hits++;
                }
            }

            if (Core.CameraController.Instance != null)
                Core.CameraController.Instance.Shake(0.12f, 0.2f);

            Debug.Log($"Whirlwind hit {hits} enemies");

            // Log Whirlwind
            var menu = UI.ActionMenu.Instance;
            if (menu != null)
            {
                string casterName = (unit.isPlayerUnit ? "Player " : "Enemy ") + unit.stats.unitClass;
                string detailsStr = hits > 0 ? $": {string.Join(", ", hitDetails)}" : "";
                menu.AddLog($"🌀  {casterName} used Whirlwind! Hit {hits} adjacent enemies{detailsStr}.", new Color(1f, 0.6f, 0.2f));
            }

            yield return new WaitForSeconds(0.3f);
        }

        /// <summary>Knight: Charge to target tile and deal double ATK damage reduced by defense.</summary>
        private IEnumerator AbilityCharge(Units.Unit unit, HexTile targetTile)
        {
            if (targetTile == null || targetTile.CurrentUnit == null)
            {
                yield break;
            }

            var target = targetTile.CurrentUnit;
            int chargeDamage = Mathf.Max(1, (unit.stats.attack * 2) - target.stats.defense);

            // Find a tile adjacent to the target to charge to (closest to the unit)
            HexTile chargeDest = null;
            int minDistance = int.MaxValue;
            var neighbors = HexGrid.Instance.GetNeighbors(targetTile.coord);
            foreach (var nc in neighbors)
            {
                var tile = HexGrid.Instance.GetTile(nc);
                if (tile != null && tile.IsWalkable)
                {
                    int d = HexCoord.Distance(unit.CurrentTile.coord, nc);
                    if (d < minDistance)
                    {
                        minDistance = d;
                        chargeDest = tile;
                    }
                }
            }

            if (chargeDest != null)
            {
                bool chargeDone = false;
                unit.ChargeTo(chargeDest, () => chargeDone = true);
                while (!chargeDone) yield return null;
                yield return new WaitForSeconds(0.15f);
            }

            yield return AttackResolver.Instance.ResolveAbilityDamage(unit, target, chargeDamage, () => { });
            yield return new WaitForSeconds(0.2f);
        }

        /// <summary>Mage: AOE damage (2x ATK to primary target, 1x ATK to neighbors, reduced by defense).</summary>
        private IEnumerator AbilityArcaneBlast(Units.Unit unit, HexTile targetTile)
        {
            if (targetTile == null) yield break;

            if (VFX.ParticleManager.Instance != null)
            {
                VFX.ParticleManager.Instance.PlayRangedProjectile(
                    unit.transform.position, targetTile.transform.position, new Color(0.5f, 0.2f, 1f));
                yield return new WaitForSeconds(0.5f);
                VFX.ParticleManager.Instance.PlayPurpleExplosion(targetTile.transform.position, 1.8f);
            }

            if (Core.CameraController.Instance != null)
                Core.CameraController.Instance.Shake(0.15f, 0.25f);

            var targets = new List<HexCoord>(HexGrid.Instance.GetNeighbors(targetTile.coord));
            targets.Add(targetTile.coord);

            List<string> hitDetails = new List<string>();
            foreach (var coord in targets)
            {
                var t = HexGrid.Instance.GetTile(coord);
                if (t != null && t.CurrentUnit != null && t.CurrentUnit.isPlayerUnit != unit.isPlayerUnit && t.CurrentUnit.IsAlive)
                {
                    // Cache the unit reference BEFORE any damage is applied
                    // This prevents null references if the unit dies and clears the tile reference
                    var target = t.CurrentUnit;

                    int actualDmg;
                    bool isBlocked;
                    var netResult = activeNetworkResults?.Find(r => AreIdsEquivalent(r.targetId, target.unitId));
                    if (netResult != null)
                    {
                        actualDmg = netResult.damage;
                        isBlocked = netResult.isBlocked;
                        target.ApplySynchronizedDamage(actualDmg, isBlocked);
                    }
                    else
                    {
                        int dmg = (t == targetTile)
                            ? Mathf.Max(1, (unit.stats.attack * 2) - target.stats.defense)
                            : Mathf.Max(1, unit.stats.attack - target.stats.defense);
                        bool isProtected = target.stats.activeBuffs.Exists(b => b.name == "Protect");
                        actualDmg = isProtected ? 0 : dmg;
                        isBlocked = isProtected;
                        target.TakeRawDamage(dmg);
                    }

                    if (AttackResolver.Instance != null)
                    {
                        AttackResolver.Instance.ShowDamageNumber(target.transform.position, actualDmg);
                    }
                    string targetName = (target.isPlayerUnit ? "Player " : "Enemy ") + target.stats.unitClass;
                    if (isBlocked)
                    {
                        hitDetails.Add($"{targetName} (BLOCKED)");
                    }
                    else
                    {
                        hitDetails.Add($"{targetName} for {actualDmg} damage");
                    }
                }
            }

            // Log Arcane Blast
            var menu = UI.ActionMenu.Instance;
            if (menu != null)
            {
                string casterName = (unit.isPlayerUnit ? "Player " : "Enemy ") + unit.stats.unitClass;
                string detailsStr = hitDetails.Count > 0 ? $": {string.Join(", ", hitDetails)}" : "";
                menu.AddLog($"🔮  {casterName} cast Arcane Blast{detailsStr}!", new Color(0.75f, 0.4f, 1f));
            }

            yield return new WaitForSeconds(0.3f);
        }

        /// <summary>Archer: AOE ranged damage (100% ATK reduced by defense) — hits target tile + all 8 surrounding tiles.</summary>
        private IEnumerator AbilityVolley(Units.Unit unit, HexTile targetTile)
        {
            if (targetTile == null) yield break;

            // Collect all tiles in the volley area (target + 8 surrounding)
            var volleyCoords = new List<HexCoord>(HexGrid.Instance.GetNeighborsAllDirections(targetTile.coord));
            volleyCoords.Add(targetTile.coord);

            // Pre-collect enemy positions for animation BEFORE applying damage
            var affectedPositions = new List<Vector3>();
            foreach (var coord in volleyCoords)
            {
                var t = HexGrid.Instance.GetTile(coord);
                if (t != null && t.CurrentUnit != null && t.CurrentUnit.isPlayerUnit != unit.isPlayerUnit && t.CurrentUnit.IsAlive)
                    affectedPositions.Add(t.CurrentUnit.transform.position);
            }

            // Play rain-of-arrows at each enemy position (or center fallback if no enemies in range)
            if (VFX.ParticleManager.Instance != null)
            {
                if (affectedPositions.Count > 0)
                {
                    foreach (var pos in affectedPositions)
                        VFX.ParticleManager.Instance.PlayRainOfArrows(pos, new Color(0.2f, 0.8f, 0.3f), 1.0f);
                }
                else
                {
                    VFX.ParticleManager.Instance.PlayRainOfArrows(targetTile.transform.position, new Color(0.2f, 0.8f, 0.3f), 1.0f);
                }
                yield return new WaitForSeconds(0.6f);
                foreach (var pos in affectedPositions)
                    VFX.ParticleManager.Instance.PlayAOEExplosion(pos, new Color(0.3f, 0.9f, 0.3f), 0.8f);
            }

            // Apply damage to all enemies in the volley area
            var targets = volleyCoords;

            List<string> hitDetails = new List<string>();
            foreach (var coord in targets)
            {
                var t = HexGrid.Instance.GetTile(coord);
                if (t != null && t.CurrentUnit != null && t.CurrentUnit.isPlayerUnit != unit.isPlayerUnit && t.CurrentUnit.IsAlive)
                {
                    // Cache the unit reference BEFORE any damage is applied
                    var target = t.CurrentUnit;

                    int actualDmg;
                    bool isBlocked;
                    var netResult = activeNetworkResults?.Find(r => AreIdsEquivalent(r.targetId, target.unitId));
                    if (netResult != null)
                    {
                        actualDmg = netResult.damage;
                        isBlocked = netResult.isBlocked;
                        target.ApplySynchronizedDamage(actualDmg, isBlocked);
                    }
                    else
                    {
                        int effectiveDmg = Mathf.Max(1, unit.stats.attack - target.stats.defense);
                        bool isProtected = target.stats.activeBuffs.Exists(b => b.name == "Protect");
                        actualDmg = isProtected ? 0 : effectiveDmg;
                        isBlocked = isProtected;
                        target.TakeRawDamage(effectiveDmg);
                    }

                    if (AttackResolver.Instance != null)
                    {
                        AttackResolver.Instance.ShowDamageNumber(target.transform.position, actualDmg);
                    }

                    string targetName = (target.isPlayerUnit ? "Player " : "Enemy ") + target.stats.unitClass;
                    if (isBlocked)
                    {
                        hitDetails.Add($"{targetName} (BLOCKED)");
                    }
                    else
                    {
                        hitDetails.Add($"{targetName} for {actualDmg} damage");
                    }
                }
            }

            // Log Volley
            var menu = UI.ActionMenu.Instance;
            if (menu != null)
            {
                string casterName = (unit.isPlayerUnit ? "Player " : "Enemy ") + unit.stats.unitClass;
                string detailsStr = hitDetails.Count > 0 ? $": {string.Join(", ", hitDetails)}" : "";
                menu.AddLog($"🏹  {casterName} launched a Volley of arrows{detailsStr}!", new Color(0.3f, 0.9f, 0.4f));
            }

            yield return new WaitForSeconds(0.3f);
        }

        /// <summary>ShieldBearer: Grant +3 DEF to adjacent allies for 2 turns.</summary>
        private IEnumerator AbilityProtect(Units.Unit unit)
        {
            Debug.Log($"[AbilityProtect] START - Caster: {unit.unitId}, Side: {(unit.isPlayerUnit ? "Player" : "Enemy")}, Tile: {(unit.CurrentTile != null ? unit.CurrentTile.coord.ToString() : "null")}");
            
            // Log all active units on the board for debugging
            foreach (var u in FindObjectsByType<Units.Unit>(FindObjectsInactive.Exclude))
            {
                Debug.Log($"[AbilityProtect] Active unit: {u.unitId}, Side: {(u.isPlayerUnit ? "Player" : "Enemy")}, Tile: {(u.CurrentTile != null ? u.CurrentTile.coord.ToString() : "null")}");
            }

            var neighbors = HexGrid.Instance.GetNeighbors(unit.CurrentTile.coord);
            int buffed = 0;
            foreach (var coord in neighbors)
            {
                var t = HexGrid.Instance.GetTile(coord);
                if (t != null)
                {
                    if (t.CurrentUnit != null)
                    {
                        Debug.Log($"[AbilityProtect] Checking neighbor at {coord}: unit={t.CurrentUnit.unitId}, unitSide={(t.CurrentUnit.isPlayerUnit ? "Player" : "Enemy")}, matchesSide={t.CurrentUnit.isPlayerUnit == unit.isPlayerUnit}, alive={t.CurrentUnit.IsAlive}");
                    }
                    else
                    {
                        Debug.Log($"[AbilityProtect] Checking neighbor at {coord}: empty");
                    }
                }
                if (t != null && t.CurrentUnit != null && t.CurrentUnit.isPlayerUnit == unit.isPlayerUnit && t.CurrentUnit.IsAlive)
                {
                    t.CurrentUnit.AddBuff(new Buff("Protect", 0, 30, 2));
                    if (VFX.ParticleManager.Instance != null)
                        VFX.ParticleManager.Instance.PlayBuffEffect(t.CurrentUnit.transform.position, new Color(0.3f, 0.6f, 1f));
                    buffed++;
                }
            }
            // Also buff self
            unit.AddBuff(new Buff("Protect", 0, 20, 2));
            if (VFX.ParticleManager.Instance != null)
                VFX.ParticleManager.Instance.PlayBuffEffect(unit.transform.position, new Color(0.3f, 0.6f, 1f));

            Debug.Log($"Protect buffed {buffed} allies");

            // Log Protect
            var menu = UI.ActionMenu.Instance;
            if (menu != null)
            {
                string casterName = (unit.isPlayerUnit ? "Player " : "Enemy ") + unit.stats.unitClass;
                menu.AddLog($"🛡  {casterName} cast Protect! Buffed {buffed} allies with +30 DEF.", new Color(0.3f, 0.7f, 1f));
            }

            yield return new WaitForSeconds(0.5f);
        }

        /// <summary>Assassin: Deals double ATK damage but only when behind target.</summary>
        private IEnumerator AbilityBackstab(Units.Unit unit, HexTile targetTile)
        {
            if (targetTile == null || targetTile.CurrentUnit == null) yield break;

            var target = targetTile.CurrentUnit;
            
            // Lunge effect
            var originalPos = unit.transform.position;
            unit.transform.position = Vector3.Lerp(originalPos, target.transform.position, 0.5f);
            yield return new WaitForSeconds(0.1f);
            
            if (VFX.ParticleManager.Instance != null)
            {
                Vector3 direction = (target.transform.position - originalPos).normalized;
                VFX.ParticleManager.Instance.PlayDoubleRedSlash(target.transform.position, direction);
            }
            yield return new WaitForSeconds(0.25f);

            if (Core.CameraController.Instance != null)
                Core.CameraController.Instance.Shake(0.12f, 0.2f);

            // Backstab damage is double attack
            int actualDmg;
            bool isBlocked;
            var netResult = activeNetworkResults?.Find(r => AreIdsEquivalent(r.targetId, target.unitId));
            if (netResult != null)
            {
                actualDmg = netResult.damage;
                isBlocked = netResult.isBlocked;
                target.ApplySynchronizedDamage(actualDmg, isBlocked);
            }
            else
            {
                int dmg = unit.stats.attack * 2;
                bool isProtected = target.stats.activeBuffs.Exists(b => b.name == "Protect");
                actualDmg = isProtected ? 0 : dmg;
                isBlocked = isProtected;
                target.TakeRawDamage(dmg);
            }

            if (AttackResolver.Instance != null)
            {
                AttackResolver.Instance.ShowDamageNumber(target.transform.position, actualDmg);
            }

            // Log Backstab
            var menu = UI.ActionMenu.Instance;
            if (menu != null)
            {
                string casterName = (unit.isPlayerUnit ? "Player " : "Enemy ") + unit.stats.unitClass;
                string targetName = (target.isPlayerUnit ? "Player " : "Enemy ") + target.stats.unitClass;
                if (isBlocked)
                {
                    menu.AddLog($"🗡  {casterName} BACKSTABBED {targetName} (BLOCKED)!", new Color(1.0f, 0.2f, 0.2f));
                }
                else
                {
                    menu.AddLog($"🗡  {casterName} BACKSTABBED {targetName} for {actualDmg} damage!", new Color(1.0f, 0.2f, 0.2f));
                }
            }
            
            unit.transform.position = originalPos;
            yield return new WaitForSeconds(0.3f);
        }

        /// <summary>Healer: Restore full HP to target ally (any range).</summary>
        private IEnumerator AbilityHeal(Units.Unit unit, HexTile targetTile)
        {
            if (targetTile == null || targetTile.CurrentUnit == null) yield break;

            var target = targetTile.CurrentUnit;
            int prevHp = target.stats.currentHp;

            if (VFX.ParticleManager.Instance != null)
            {
                VFX.ParticleManager.Instance.PlayRangedProjectile(unit.transform.position, target.transform.position, new Color(0.2f, 0.9f, 0.4f));
                yield return new WaitForSeconds(0.5f);
                VFX.ParticleManager.Instance.PlayBuffEffect(target.transform.position, new Color(0.2f, 0.9f, 0.4f));
            }

            // Always restore full HP (synchronized via network result when in multiplayer)
            int healedAmount;
            var netResult = activeNetworkResults?.Find(r => AreIdsEquivalent(r.targetId, target.unitId));
            if (netResult != null)
            {
                healedAmount = -netResult.damage;
                target.stats.currentHp = Mathf.Min(target.stats.maxHp, target.stats.currentHp + healedAmount);
            }
            else
            {
                target.stats.currentHp = target.stats.maxHp;
                healedAmount = target.stats.currentHp - prevHp;
            }
            target.UpdateHpBar();

            // Log Heal
            var menu = UI.ActionMenu.Instance;
            if (menu != null)
            {
                string casterName = (unit.isPlayerUnit ? "Player " : "Enemy ") + unit.stats.unitClass;
                string targetName = (target.isPlayerUnit ? "Player " : "Enemy ") + target.stats.unitClass;
                menu.AddLog($"✚  {casterName} healed {targetName} to full health!", new Color(0.3f, 0.9f, 0.5f));
            }
            
            yield return new WaitForSeconds(0.3f);
        }

        /// <summary>Check if a unit can attack any enemy units from its position.</summary>
        public bool HasValidTargets(Units.Unit unit)
        {
            foreach (var tile in HexGrid.Instance.Tiles.Values)
            {
                if (tile.CurrentUnit != null && tile.CurrentUnit.isPlayerUnit != unit.isPlayerUnit && tile.CurrentUnit.IsAlive)
                {
                    int dist = HexCoord.Distance(unit.CurrentTile.coord, tile.coord);
                    if (dist >= 1 && dist <= unit.stats.attackRange)
                        return true;
                }
            }
            return false;
        }

        /// <summary>Get all valid attack targets for a unit.</summary>
        public List<Units.Unit> GetValidTargets(Units.Unit unit)
        {
            var targets = new List<Units.Unit>();
            foreach (var tile in HexGrid.Instance.Tiles.Values)
            {
                if (tile.CurrentUnit != null && tile.CurrentUnit.isPlayerUnit != unit.isPlayerUnit && tile.CurrentUnit.IsAlive)
                {
                    int dist = HexCoord.Distance(unit.CurrentTile.coord, tile.coord);
                    bool usesChebyshev = unit.stats.unitClass == UnitClass.Warrior ||
                                         unit.stats.unitClass == UnitClass.Knight ||
                                         unit.stats.unitClass == UnitClass.Assassin;
                    int effectiveDist = usesChebyshev
                        ? Mathf.Max(Mathf.Abs(unit.CurrentTile.coord.q - tile.coord.q),
                                    Mathf.Abs(unit.CurrentTile.coord.r - tile.coord.r))
                        : dist;
                    if (effectiveDist >= 1 && effectiveDist <= unit.stats.attackRange)
                        targets.Add(tile.CurrentUnit);
                }
            }
            return targets;
        }

        /// <summary>Get all valid ability targets for a unit.</summary>
        public List<HexTile> GetValidAbilityTargets(Units.Unit unit)
        {
            var targets = new List<HexTile>();
            foreach (var tile in HexGrid.Instance.Tiles.Values)
            {
                int dist = HexCoord.Distance(unit.CurrentTile.coord, tile.coord);
                bool usesChebyshev = unit.stats.unitClass == UnitClass.Knight || unit.stats.unitClass == UnitClass.Assassin;
                int effectiveDist = usesChebyshev
                    ? Mathf.Max(Mathf.Abs(unit.CurrentTile.coord.q - tile.coord.q),
                                Mathf.Abs(unit.CurrentTile.coord.r - tile.coord.r))
                    : dist;

                if (effectiveDist >= 1 && effectiveDist <= unit.stats.abilityRange)
                {
                    // Self-targeting abilities (Commander Rally, ShieldBearer Protect) target around self
                    if (unit.stats.unitClass == UnitClass.Commander || unit.stats.unitClass == UnitClass.ShieldBearer)
                    {
                        // These just need to be in range (they affect adjacent allies)
                        targets.Add(tile);
                    }
                    else
                    {
                        if (unit.stats.unitClass == UnitClass.Healer)
                        {
                            // Healer only targets alive friendly units
                            if (tile.CurrentUnit != null && tile.CurrentUnit.isPlayerUnit == unit.isPlayerUnit && tile.CurrentUnit.IsAlive)
                            {
                                targets.Add(tile);
                            }
                        }
                        else
                        {
                            // Offensive abilities: only highlight tiles that have a living enemy on them.
                        // AOE splash (Mage, Archer Volley) hits surrounding tiles automatically during execution.
                        if (tile.CurrentUnit != null && tile.CurrentUnit.isPlayerUnit != unit.isPlayerUnit && tile.CurrentUnit.IsAlive)
                        {
                            if (unit.stats.unitClass == UnitClass.Assassin)
                            {
                                if (IsBehind(unit, tile.CurrentUnit))
                                    targets.Add(tile);
                            }
                            else if (unit.stats.unitClass == UnitClass.Knight)
                            {
                                int dq = tile.coord.q - unit.CurrentTile.coord.q;
                                int dr = tile.coord.r - unit.CurrentTile.coord.r;
                                if (dq == 0 || dr == 0 || Mathf.Abs(dq) == Mathf.Abs(dr))
                                {
                                    int stepQ = dq == 0 ? 0 : (int)Mathf.Sign(dq);
                                    int stepR = dr == 0 ? 0 : (int)Mathf.Sign(dr);
                                    int curQ = unit.CurrentTile.coord.q + stepQ;
                                    int curR = unit.CurrentTile.coord.r + stepR;
                                    bool obstructed = false;
                                    while (curQ != tile.coord.q || curR != tile.coord.r)
                                    {
                                        var midTile = HexGrid.Instance.GetTile(new HexCoord(curQ, curR));
                                        if (midTile != null && midTile.CurrentUnit != null)
                                        {
                                            obstructed = true;
                                            break;
                                        }
                                        curQ += stepQ;
                                        curR += stepR;
                                    }
                                    if (!obstructed)
                                        targets.Add(tile);
                                }
                            }
                            else
                            {
                                // Mage Arcane Blast, Archer Volley, Warrior Whirlwind:
                                // target the enemy directly — AOE splash covers neighbors automatically.
                                targets.Add(tile);
                            }
                        }
                        // Empty tiles are never valid targets for offensive abilities.

                        }
                    }
                }
            }
            return targets;
        }

        public static bool IsBehind(Vector3 attackerPos, Units.Unit defender)
        {
            if (defender == null) return false;
            Vector3 toAttacker = (attackerPos - defender.transform.position).normalized;
            toAttacker.y = 0;
            Vector3 facing = defender.transform.forward;
            facing.y = 0;
            float dot = Vector3.Dot(toAttacker, facing.normalized);
            // On a 4-neighbor grid, back neighbor has dot = -1. Front has dot = 1. Sides have dot = 0.
            // With diagonal (8-neighbor) support:
            // Back = -1, Back-Diagonal = -0.707, Side = 0, Front-Diagonal = 0.707, Front = 1.
            // To allow backstab and side stab (including side/back-diagonal and side), we use dot < 0.2f.
            return dot < 0.2f;
        }

        public static bool IsBehind(Units.Unit attacker, Units.Unit defender)
        {
            if (attacker == null) return false;
            return IsBehind(attacker.transform.position, defender);
        }

        public List<Network.TargetResult> PrecalculateCombatResult(Units.Unit attacker, Units.Unit defender, bool useAbility)
        {
            var results = new List<Network.TargetResult>();
            if (attacker == null || defender == null || attacker.CurrentTile == null || defender.CurrentTile == null || HexGrid.Instance == null) return results;

            if (!useAbility)
            {
                // Normal attack
                bool isProtected = defender.stats.activeBuffs.Exists(b => b.name == "Protect");
                int dmg = isProtected ? 0 : Mathf.Max(1, attacker.stats.attack - defender.stats.defense);
                results.Add(new Network.TargetResult { targetId = defender.unitId, damage = dmg, isBlocked = isProtected });
            }
            else
            {
                // Ability
                switch (attacker.stats.unitClass)
                {
                    case UnitClass.Knight:
                        {
                            bool isProtected = defender.stats.activeBuffs.Exists(b => b.name == "Protect");
                            int dmg = isProtected ? 0 : Mathf.Max(1, (attacker.stats.attack * 2) - defender.stats.defense);
                            results.Add(new Network.TargetResult { targetId = defender.unitId, damage = dmg, isBlocked = isProtected });
                        }
                        break;
                    case UnitClass.Assassin:
                        {
                            bool isProtected = defender.stats.activeBuffs.Exists(b => b.name == "Protect");
                            int dmg = isProtected ? 0 : attacker.stats.attack * 2;
                            results.Add(new Network.TargetResult { targetId = defender.unitId, damage = dmg, isBlocked = isProtected });
                        }
                        break;
                    case UnitClass.Healer:
                        {
                            // Always heal to full HP
                            int healAmount = defender.stats.maxHp - defender.stats.currentHp;
                            results.Add(new Network.TargetResult { targetId = defender.unitId, damage = -healAmount, isBlocked = false });
                        }
                        break;
                    case UnitClass.Warrior:
                        {
                            var neighbors = HexGrid.Instance.GetNeighborsAllDirections(attacker.CurrentTile.coord);
                            foreach (var coord in neighbors)
                            {
                                var t = HexGrid.Instance.GetTile(coord);
                                if (t != null && t.CurrentUnit != null && t.CurrentUnit.isPlayerUnit != attacker.isPlayerUnit && t.CurrentUnit.IsAlive)
                                {
                                    int dmg = Mathf.Max(1, attacker.stats.attack - t.CurrentUnit.stats.defense);
                                    bool isProtected = t.CurrentUnit.stats.activeBuffs.Exists(b => b.name == "Protect");
                                    int actualDmg = isProtected ? 0 : dmg;
                                    results.Add(new Network.TargetResult { targetId = t.CurrentUnit.unitId, damage = actualDmg, isBlocked = isProtected });
                                }
                            }
                        }
                        break;
                    case UnitClass.Mage:
                        {
                            var targets = new List<HexCoord>(HexGrid.Instance.GetNeighbors(defender.CurrentTile.coord));
                            targets.Add(defender.CurrentTile.coord);
                            foreach (var coord in targets)
                            {
                                var t = HexGrid.Instance.GetTile(coord);
                                if (t != null && t.CurrentUnit != null && t.CurrentUnit.isPlayerUnit != attacker.isPlayerUnit && t.CurrentUnit.IsAlive)
                                {
                                    int dmg = (t.CurrentUnit == defender) 
                                        ? Mathf.Max(1, (attacker.stats.attack * 2) - t.CurrentUnit.stats.defense)
                                        : Mathf.Max(1, attacker.stats.attack - t.CurrentUnit.stats.defense);
                                    bool isProtected = t.CurrentUnit.stats.activeBuffs.Exists(b => b.name == "Protect");
                                    int actualDmg = isProtected ? 0 : dmg;
                                    results.Add(new Network.TargetResult { targetId = t.CurrentUnit.unitId, damage = actualDmg, isBlocked = isProtected });
                                }
                            }
                        }
                        break;
                    case UnitClass.Archer:
                        {
                            // Use all 8 directions (orthogonal + diagonal) to match AbilityVolley
                            var targets = new List<HexCoord>(HexGrid.Instance.GetNeighborsAllDirections(defender.CurrentTile.coord));
                            targets.Add(defender.CurrentTile.coord);
                            foreach (var coord in targets)
                            {
                                var t = HexGrid.Instance.GetTile(coord);
                                if (t != null && t.CurrentUnit != null && t.CurrentUnit.isPlayerUnit != attacker.isPlayerUnit && t.CurrentUnit.IsAlive)
                                {
                                    int effectiveDmg = Mathf.Max(1, attacker.stats.attack - t.CurrentUnit.stats.defense);
                                    bool isProtected = t.CurrentUnit.stats.activeBuffs.Exists(b => b.name == "Protect");
                                    int actualDmg = isProtected ? 0 : effectiveDmg;
                                    results.Add(new Network.TargetResult { targetId = t.CurrentUnit.unitId, damage = actualDmg, isBlocked = isProtected });
                                }
                            }
                        }
                        break;
                }
            }
            return results;
        }
    }
}
