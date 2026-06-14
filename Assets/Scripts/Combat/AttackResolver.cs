using System.Collections;
using UnityEngine;

namespace TacticalFormation.Combat
{
    /// <summary>
    /// Resolves attacks between units with damage calculation and animation triggers.
    /// </summary>
    public class AttackResolver : MonoBehaviour
    {
        public static AttackResolver Instance { get; private set; }

        public float attackDuration = 0.8f;

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
        }

        /// <summary>
        /// Resolve attacker vs defender combat. Returns damage dealt via callback.
        /// </summary>
        public IEnumerator ResolveAttack(Units.Unit attacker, Units.Unit defender, System.Action<int> onComplete)
        {
            if (attacker == null || defender == null || attacker.CurrentTile == null || defender.CurrentTile == null) { onComplete?.Invoke(0); yield break; }
            int baseDamage = attacker.stats.attack;
            int defense = defender.stats.defense;
            int damage;
            bool isBlocked;
            var netResult = CombatManager.activeNetworkResults?.Find(r => CombatManager.AreIdsEquivalent(r.targetId, defender.unitId));
            if (netResult != null)
            {
                damage = netResult.damage;
                isBlocked = netResult.isBlocked;
            }
            else
            {
                bool isProtected = defender.stats.activeBuffs.Exists(b => b.name == "Protect");
                damage = isProtected ? 0 : Mathf.Max(1, baseDamage - defense);
                isBlocked = isProtected;
            }

            // Calculate distance BEFORE animation so we can choose melee vs ranged
            int dist = Grid.HexCoord.Distance(attacker.CurrentTile.coord, defender.CurrentTile.coord);
            bool usesChebyshev = attacker.stats.unitClass == Data.UnitClass.Warrior || attacker.stats.unitClass == Data.UnitClass.Knight || attacker.stats.unitClass == Data.UnitClass.Assassin;
            int effectiveDist = usesChebyshev
                ? Mathf.Max(Mathf.Abs(attacker.CurrentTile.coord.q - defender.CurrentTile.coord.q),
                            Mathf.Abs(attacker.CurrentTile.coord.r - defender.CurrentTile.coord.r))
                : dist;
            Vector3 dir = (defender.transform.position - attacker.transform.position).normalized;

            // Play attack animation: lunge for melee, bow-draw aim for ranged
            if (effectiveDist <= 1)
            {
                yield return attacker.AttackAnimation(defender.transform.position);
            }
            else
            {
                // Ranged: face target then do a quick aim/bow-draw scale pulse (no lunge)
                Vector3 faceDir = dir;
                faceDir.y = 0;
                if (faceDir.sqrMagnitude > 0.01f)
                    attacker.transform.rotation = Quaternion.LookRotation(faceDir);

                float aimDur = 0.22f;
                float aimElapsed = 0f;
                Vector3 origScale = attacker.transform.localScale;
                while (aimElapsed < aimDur)
                {
                    aimElapsed += Time.deltaTime;
                    float t = aimElapsed / aimDur;
                    // Draw: compress horizontally, stretch vertically (bow pull)
                    float pulse = Mathf.Sin(t * Mathf.PI);
                    attacker.transform.localScale = new Vector3(
                        origScale.x * (1f - pulse * 0.15f),
                        origScale.y * (1f + pulse * 0.2f),
                        origScale.z * (1f - pulse * 0.15f));
                    yield return null;
                }
                attacker.transform.localScale = origScale;
                attacker.PlaySoundEffect("Attack");
            }


            if (attacker == null || defender == null) { onComplete?.Invoke(0); yield break; }

            // Play particle effects based on range (dist and dir were calculated above)

            if (VFX.ParticleManager.Instance != null)
            {
                if (effectiveDist <= 1)
                {
                    // Melee
                    VFX.ParticleManager.Instance.PlayMeleeSlash(defender.transform.position, dir);
                }
                else
                {
                    // Ranged
                    Color projColor = attacker.stats.unitClass == Data.UnitClass.Mage
                        ? new Color(0.5f, 0.3f, 1f)
                        : new Color(1f, 0.8f, 0.2f);
                    float arcHeight = attacker.stats.unitClass == Data.UnitClass.Archer ? 2.0f : 0f;
                    VFX.ParticleManager.Instance.PlayRangedProjectile(
                        attacker.transform.position, defender.transform.position, projColor, arcHeight);
                    yield return new WaitForSeconds(0.4f);
                }
            }

            if (attacker == null || defender == null) { onComplete?.Invoke(0); yield break; }

            // Screen shake
            if (Core.CameraController.Instance != null)
                Core.CameraController.Instance.Shake(0.08f, 0.15f);

            // Apply damage
            var netResult_apply = CombatManager.activeNetworkResults?.Find(r => CombatManager.AreIdsEquivalent(r.targetId, defender.unitId));
            if (netResult_apply != null)
            {
                defender.ApplySynchronizedDamage(damage, isBlocked);
            }
            else
            {
                defender.TakeDamage(baseDamage);
            }
            yield return new WaitForSeconds(0.1f);

            if (defender == null) { onComplete?.Invoke(0); yield break; }

            // Show floating damage number
            ShowDamageNumber(defender.transform.position, damage);

            // Log damage in ActionMenu
            if (UI.ActionMenu.Instance != null)
            {
                string attackerName = (attacker.isPlayerUnit ? "Player " : "Enemy ") + attacker.stats.unitClass;
                string defenderName = (defender.isPlayerUnit ? "Player " : "Enemy ") + defender.stats.unitClass;
                UI.ActionMenu.Instance.AddLog($"⚔  {attackerName} attacked {defenderName} for {damage} damage!", new Color(1f, 0.45f, 0.45f));
            }

            yield return new WaitForSeconds(0.3f);
            onComplete?.Invoke(damage);
        }

        /// <summary>
        /// Counter-attack deals reduced damage (50% of attack, minimum 1).
        /// </summary>
        public IEnumerator ResolveCounterAttack(Units.Unit attacker, Units.Unit defender, System.Action<int> onComplete)
        {
            if (attacker == null || defender == null || attacker.CurrentTile == null || defender.CurrentTile == null) { onComplete?.Invoke(0); yield break; }
            int baseDamage = Mathf.Max(1, attacker.stats.attack / 2);
            int defense = defender.stats.defense;
            int damage;
            bool isBlocked;
            var netResult = CombatManager.activeNetworkResults?.Find(r => CombatManager.AreIdsEquivalent(r.targetId, defender.unitId));
            if (netResult != null)
            {
                damage = netResult.damage;
                isBlocked = netResult.isBlocked;
            }
            else
            {
                bool isProtected = defender.stats.activeBuffs.Exists(b => b.name == "Protect");
                damage = isProtected ? 0 : Mathf.Max(1, baseDamage - defense);
                isBlocked = isProtected;
            }

            yield return attacker.AttackAnimation(defender.transform.position);

            if (attacker == null || defender == null) { onComplete?.Invoke(0); yield break; }

            var netResult_apply = CombatManager.activeNetworkResults?.Find(r => CombatManager.AreIdsEquivalent(r.targetId, defender.unitId));
            if (netResult_apply != null)
            {
                defender.ApplySynchronizedDamage(damage, isBlocked);
            }
            else
            {
                defender.TakeDamage(baseDamage);
            }
            ShowDamageNumber(defender.transform.position, damage);

            // Log counter-attack in ActionMenu
            if (UI.ActionMenu.Instance != null)
            {
                string attackerName = (attacker.isPlayerUnit ? "Player " : "Enemy ") + attacker.stats.unitClass;
                string defenderName = (defender.isPlayerUnit ? "Player " : "Enemy ") + defender.stats.unitClass;
                UI.ActionMenu.Instance.AddLog($"🛡  {attackerName} counter-attacked {defenderName} for {damage} damage!", new Color(1f, 0.6f, 0.6f));
            }

            yield return new WaitForSeconds(0.3f);
            onComplete?.Invoke(damage);
        }

        /// <summary>
        /// Resolve ability damage (no defense, specific amount).
        /// </summary>
        public IEnumerator ResolveAbilityDamage(Units.Unit caster, Units.Unit target, int damage, System.Action onComplete)
        {
            if (caster == null || target == null) { onComplete?.Invoke(); yield break; }
            if (VFX.ParticleManager.Instance != null)
            {
                Color color;
                switch (caster.stats.unitClass)
                {
                    case Data.UnitClass.Mage: color = new Color(0.5f, 0.2f, 1f); break;
                    case Data.UnitClass.Archer: color = new Color(0.2f, 0.8f, 0.2f); break;
                    case Data.UnitClass.Warrior: color = new Color(1f, 0.5f, 0.1f); break;
                    default: color = Color.yellow; break;
                }
                VFX.ParticleManager.Instance.PlayAOEExplosion(target.transform.position, color);
            }

            if (Core.CameraController.Instance != null)
                Core.CameraController.Instance.Shake(0.1f, 0.2f);

            yield return new WaitForSeconds(0.2f);

            if (caster == null || target == null) { onComplete?.Invoke(); yield break; }

            int actualDamage;
            bool isBlocked;
            var netResult = CombatManager.activeNetworkResults?.Find(r => CombatManager.AreIdsEquivalent(r.targetId, target.unitId));
            if (netResult != null)
            {
                actualDamage = netResult.damage;
                isBlocked = netResult.isBlocked;
            }
            else
            {
                bool isProtected = target.stats.activeBuffs.Exists(b => b.name == "Protect");
                actualDamage = isProtected ? 0 : damage;
                isBlocked = isProtected;
            }

            if (netResult != null)
            {
                target.ApplySynchronizedDamage(actualDamage, isBlocked);
            }
            else
            {
                target.TakeRawDamage(damage);
            }
            ShowDamageNumber(target.transform.position, actualDamage);

            // Log ability damage in ActionMenu
            if (UI.ActionMenu.Instance != null)
            {
                string casterName = (caster.isPlayerUnit ? "Player " : "Enemy ") + caster.stats.unitClass;
                string targetName = (target.isPlayerUnit ? "Player " : "Enemy ") + target.stats.unitClass;
                if (actualDamage == 0)
                {
                    UI.ActionMenu.Instance.AddLog($"⚡  {casterName} hit {targetName} with {caster.stats.abilityName} (BLOCKED)!", new Color(0.7f, 0.5f, 1f));
                }
                else
                {
                    UI.ActionMenu.Instance.AddLog($"⚡  {casterName} hit {targetName} with {caster.stats.abilityName} for {actualDamage} damage!", new Color(0.7f, 0.5f, 1f));
                }
            }

            yield return new WaitForSeconds(0.3f);
            onComplete?.Invoke();
        }

        public void ShowDamageNumber(Vector3 position, int damage)
        {
            // Create a world-space floating text using a simple 3D text
            var go = new GameObject("DamagePopup");
            go.transform.position = position + Vector3.up * 1.5f;

            var tm = go.AddComponent<TextMesh>();
            if (damage == 0)
            {
                tm.text = "BLOCK";
                tm.color = new Color(0.3f, 0.7f, 1f); // Bright blue for blocked damage
            }
            else
            {
                tm.text = $"-{damage}";
                tm.color = damage >= 5 ? Color.red : new Color(1f, 0.8f, 0.2f);
            }
            tm.fontSize = 48;
            tm.characterSize = 0.15f;
            tm.alignment = TextAlignment.Center;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.fontStyle = FontStyle.Bold;

            // Always face camera
            if (Camera.main != null)
                go.transform.rotation = Camera.main.transform.rotation;

            StartCoroutine(AnimateDamagePopup(go));
        }

        private IEnumerator AnimateDamagePopup(GameObject go)
        {
            float duration = 1f;
            float elapsed = 0f;
            if (go == null) yield break;
            Vector3 start = go.transform.position;
            var tm = go.GetComponent<TextMesh>();

            while (elapsed < duration)
            {
                if (go == null) yield break;
                elapsed += Time.deltaTime;
                float t = elapsed / duration;
                go.transform.position = start + Vector3.up * t * 1f;
                if (tm != null)
                {
                    Color c = tm.color;
                    c.a = 1f - t;
                    tm.color = c;
                }
                // Keep facing camera
                if (Camera.main != null)
                    go.transform.rotation = Camera.main.transform.rotation;
                yield return null;
            }
            if (go != null) Destroy(go);
        }
    }
}
