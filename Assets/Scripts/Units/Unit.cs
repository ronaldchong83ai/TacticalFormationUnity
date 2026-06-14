using System.Collections;
using UnityEngine;
using TacticalFormation.Data;
using TacticalFormation.Grid;

namespace TacticalFormation.Units
{
    /// <summary>
    /// MonoBehaviour attached to each unit game object.
    /// Handles anime toon visuals, animations, particle VFX, selection, and delegates logic to managers.
    /// Enhanced with full Godot V2-parity: walk dust, hit sparks, selection ring, toon shader emission.
    /// </summary>
    public class Unit : MonoBehaviour
    {
        public string unitId;
        public UnitStats stats;
        public bool isPlayerUnit;

        public bool HasActed { get; set; }
        public bool HasMoved { get; set; }

        private HexTile currentTile;
        private bool isSelected;
        private Color teamColor;
        private Color baseColor;
        private MeshRenderer[] meshRenderers;

        // Visual references set by UnitVisualBuilder
        [HideInInspector] public GameObject selectionRing;
        [HideInInspector] public GameObject hpBarFill;
        [HideInInspector] public GameObject hpBarContainer;
        [HideInInspector] public TextMesh hpTextMesh;
        [HideInInspector] public ParticleSystem walkDustPS;
        [HideInInspector] public ParticleSystem hitSparkPS;

        // Animation state
        private bool isMoving;
        private float idleTimer;
        private Vector3 originalScale;
        private float bobPhase;

        // Audio
        private AudioSource audioSource;

        // Rally aura for Commander
        private ParticleSystem rallyAuraPS;

        private GameObject protectSphereVisual;
        private ParticleSystem rallyFirePS;

        public HexTile CurrentTile => currentTile;
        public bool IsSelected => isSelected;
        public bool IsAlive => stats != null && stats.isAlive;
        public bool IsMoving => isMoving;

        public void Initialize(UnitData data, HexTile tile, bool playerSide)
        {
            unitId = data.unitId;
            stats = data.CreateStats();
            currentTile = tile;
            isPlayerUnit = playerSide;
            currentTile.SetUnit(this);

            teamColor = UnitData.GetClassColor(data.unitClass, playerSide);
            baseColor = teamColor;

            // Build elaborate procedural 3D anime model
            UnitVisualBuilder.Build(this, data, teamColor);

            meshRenderers = GetComponentsInChildren<MeshRenderer>();

            // Class-based scale
            transform.localScale = UnitData.GetClassScale(data.unitClass);
            originalScale = transform.localScale;

            // Position above tile
            Vector3 pos = tile.transform.position;
            pos.y += originalScale.y * 0.54f;
            transform.position = pos;

            // Rotate player 2 units to face board
            if (!playerSide)
                transform.rotation = Quaternion.Euler(0, 180, 0);

            gameObject.name = $"Unit_{unitId}_{data.unitClass}";

            // Setup Audio Source
            audioSource = gameObject.AddComponent<AudioSource>();
            audioSource.spatialBlend = 1f;
            audioSource.playOnAwake = false;
        }

        public void PlaySoundEffect(string type)
        {
            if (audioSource != null)
            {
                var clip = Resources.Load<AudioClip>($"Audio/{type}");
                if (clip != null) audioSource.PlayOneShot(clip);
            }
        }

        private void Update()
        {
            if (!IsAlive) return;

            // Idle breathing and floating animation
            if (!isMoving && CurrentTile != null)
            {
                idleTimer += Time.deltaTime;
                float breathe = 1f + Mathf.Sin(idleTimer * 2f) * 0.025f;
                float floatOffset = Mathf.Sin(idleTimer * 1.5f) * 0.05f;

                transform.localScale = new Vector3(
                    originalScale.x,
                    originalScale.y * breathe,
                    originalScale.z
                );

                Vector3 targetPos = CurrentTile.transform.position;
                targetPos.y += originalScale.y * 0.54f + floatOffset;
                transform.position = targetPos;
            }

            // Update HP bar fill
            UpdateHpBar();

            if (hpBarContainer != null && hpBarContainer.activeInHierarchy && Camera.main != null)
            {
                hpBarContainer.transform.rotation = Camera.main.transform.rotation;
            }
        }

        // ── Selection ─────────────────────────────────────────────────────────
        public void Select(bool selected)
        {
            isSelected = selected;

            // Show/hide selection ring
            if (selectionRing != null)
                selectionRing.SetActive(selected);

            if (selected)
            {
                // Emit glow on all toon shader meshes
                SetAllEmission(teamColor * 0.5f, 0.8f);
                StartCoroutine(SelectionPulse());
            }
            else
            {
                SetAllEmission(Color.black, 0f);
            }
        }

        private IEnumerator SelectionPulse()
        {
            float t = 0;
            while (isSelected)
            {
                t += Time.deltaTime * 3f;
                float pulse = 0.3f + Mathf.Sin(t) * 0.25f;
                SetAllEmission(teamColor * pulse, pulse * 1.2f);
                yield return null;
            }
        }

        private void SetAllEmission(Color emColor, float strength)
        {
            if (meshRenderers == null) return;
            foreach (var mr in meshRenderers)
            {
                if (mr == null) continue;
                var mat = mr.material;
                if (mat.HasProperty("_EmissionStrength"))
                {
                    mat.SetFloat("_EmissionStrength", strength);
                    mat.SetColor("_EmissionColor", emColor);
                }
                else if (mat.HasProperty("_EmissionColor"))
                {
                    mat.EnableKeyword("_EMISSION");
                    mat.SetColor("_EmissionColor", emColor * strength);
                }
            }
        }

        // ── Damage ────────────────────────────────────────────────────────────
        public void TakeDamage(int rawDamage)
        {
            if (!IsAlive) return;
            bool isProtected = stats.activeBuffs.Exists(b => b.name == "Protect");
            int actualDamage = isProtected ? 0 : Mathf.Max(1, rawDamage - stats.defense);
            stats.currentHp = Mathf.Max(0, stats.currentHp - actualDamage);

            if (actualDamage > 0)
            {
                StartCoroutine(DamageFlash());

                // Hit spark particles
                if (hitSparkPS != null)
                {
                    hitSparkPS.Stop();
                    hitSparkPS.Play();
                }
                PlaySoundEffect("Hit");

                // Legacy ParticleManager support
                if (VFX.ParticleManager.Instance != null)
                    VFX.ParticleManager.Instance.PlayHitEffect(transform.position);
            }
            else
            {
                PlaySoundEffect("Block");
            }

            if (stats.currentHp <= 0)
            {
                Die();
            }
        }

        /// <summary>Apply raw damage without defense calculation (for abilities specifying exact damage).</summary>
        public void TakeRawDamage(int damage)
        {
            if (!IsAlive) return;
            bool isProtected = stats.activeBuffs.Exists(b => b.name == "Protect");
            int actualDamage = isProtected ? 0 : Mathf.Max(1, damage);
            stats.currentHp = Mathf.Max(0, stats.currentHp - actualDamage);

            if (actualDamage > 0)
            {
                StartCoroutine(DamageFlash());
                if (hitSparkPS != null) { hitSparkPS.Stop(); hitSparkPS.Play(); }
                PlaySoundEffect("Hit");
                if (VFX.ParticleManager.Instance != null)
                    VFX.ParticleManager.Instance.PlayHitEffect(transform.position);
            }
            else
            {
                PlaySoundEffect("Block");
            }

            if (stats.currentHp <= 0) Die();
        }

        /// <summary>Apply synchronized damage/block outcome from network.</summary>
        public void ApplySynchronizedDamage(int damage, bool isBlocked)
        {
            if (!IsAlive) return;
            int actualDamage = isBlocked ? 0 : damage;
            stats.currentHp = Mathf.Max(0, stats.currentHp - actualDamage);

            if (actualDamage > 0)
            {
                StartCoroutine(DamageFlash());
                if (hitSparkPS != null) { hitSparkPS.Stop(); hitSparkPS.Play(); }
                PlaySoundEffect("Hit");
                if (VFX.ParticleManager.Instance != null)
                    VFX.ParticleManager.Instance.PlayHitEffect(transform.position);
            }
            else
            {
                PlaySoundEffect("Block");
            }

            if (stats.currentHp <= 0) Die();
        }

        private IEnumerator DamageFlash()
        {
            // Flash white via toon shader emission
            SetAllEmission(Color.white, 3f);
            yield return new WaitForSeconds(0.08f);
            SetAllEmission(new Color(1f, 0.1f, 0.1f), 1.5f);
            yield return new WaitForSeconds(0.08f);
            if (IsAlive)
                SetAllEmission(Color.black, 0f);
        }

        // ── HP Bar ────────────────────────────────────────────────────────────
        public void UpdateHpBar()
        {
            if (stats == null) return;

            // Update HP text (always present)
            if (hpTextMesh != null)
            {
                hpTextMesh.text = stats.currentHp.ToString();
            }

            // Update HP bar fill (only if present)
            if (hpBarFill == null) return;

            float ratio = stats.maxHp > 0 ? (float)stats.currentHp / stats.maxHp : 0f;
            // Scale and shift the bar to shrink from right
            Vector3 s = hpBarFill.transform.localScale;
            s.x = Mathf.Lerp(s.x, ratio, Time.deltaTime * 8f);
            hpBarFill.transform.localScale = s;
            hpBarFill.transform.localPosition = new Vector3((s.x - 1f) * 0.39f, hpBarFill.transform.localPosition.y, hpBarFill.transform.localPosition.z);

            // Color shift: green → yellow → red
            var mr = hpBarFill.GetComponent<MeshRenderer>();
            if (mr != null)
            {
                Color barColor = ratio > 0.5f
                    ? Color.Lerp(new Color(0.8f, 0.8f, 0.2f), new Color(0.2f, 0.9f, 0.3f), (ratio - 0.5f) * 2f)
                    : Color.Lerp(new Color(0.9f, 0.2f, 0.2f), new Color(0.8f, 0.8f, 0.2f), ratio * 2f);
                mr.material.color = barColor;
                if (mr.material.HasProperty("_EmissionColor"))
                {
                    mr.material.SetColor("_EmissionColor", barColor);
                }
            }
        }

        // ── Cooldowns & Buffs ─────────────────────────────────────────────────
        public void AddBuff(Buff buff)
        {
            if (stats != null)
            {
                stats.AddBuff(buff);
                UpdateBuffVisuals();
            }
        }

        public void TickCooldowns()
        {
            if (stats != null)
            {
                stats.TickBuffs();
                if (stats.abilityCooldown > 0)
                {
                    stats.abilityCooldown--;
                }
            }

            // Rally aura expires
            if (rallyAuraPS != null && (stats == null || !stats.activeBuffs.Exists(b => b.name == "Rally")))
            {
                Destroy(rallyAuraPS.gameObject, 1f);
                rallyAuraPS = null;
            }

            UpdateBuffVisuals();
        }

        public void UpdateBuffVisuals()
        {
            if (stats == null || !IsAlive)
            {
                ClearBuffVisuals();
                return;
            }

            bool hasProtect = stats.activeBuffs.Exists(b => b.name == "Protect");
            bool hasRally = stats.activeBuffs.Exists(b => b.name == "Rally");

            // ── Protect Buff Visual ───────────────────────────────────────────
            if (hasProtect)
            {
                if (protectSphereVisual == null)
                {
                    // Create translucent blue sphere
                    protectSphereVisual = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    protectSphereVisual.name = "ProtectSphere";
                    protectSphereVisual.transform.SetParent(transform, false);
                    protectSphereVisual.transform.localPosition = new Vector3(0, 0.4f, 0);
                    protectSphereVisual.transform.localScale = new Vector3(1.3f, 1.3f, 1.3f);
                    
                    var col = protectSphereVisual.GetComponent<Collider>();
                    if (col != null) Destroy(col);

                    var renderer = protectSphereVisual.GetComponent<MeshRenderer>();
                    if (renderer != null)
                    {
                        renderer.material = MakeTranslucentMat(new Color(0.1f, 0.5f, 1.0f, 0.35f));
                    }
                }
            }
            else
            {
                if (protectSphereVisual != null)
                {
                    Destroy(protectSphereVisual);
                    protectSphereVisual = null;
                }
            }

            // ── Rally Buff Visual ─────────────────────────────────────────────
            if (hasRally)
            {
                if (rallyFirePS == null)
                {
                    var go = new GameObject("RallyFirePS");
                    go.transform.SetParent(transform, false);
                    go.transform.localPosition = new Vector3(0, -0.4f, 0); // start at feet
                    rallyFirePS = go.AddComponent<ParticleSystem>();
                    
                    var main = rallyFirePS.main;
                    main.loop = true;
                    main.duration = 1.0f;
                    main.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 1.0f);
                    main.startSpeed = new ParticleSystem.MinMaxCurve(1.5f, 2.5f);
                    main.startSize = new ParticleSystem.MinMaxCurve(0.15f, 0.35f);
                    main.startColor = new Color(1.0f, 0.45f, 0.05f, 0.7f); // translucent fire orange
                    main.simulationSpace = ParticleSystemSimulationSpace.Local;
                    main.gravityModifier = -0.25f; // float upwards
                    main.maxParticles = 60;

                    var emission = rallyFirePS.emission;
                    emission.enabled = true;
                    emission.rateOverTime = 35f; // richer density

                    var shape = rallyFirePS.shape;
                    shape.shapeType = ParticleSystemShapeType.Cone;
                    shape.radius = 0.35f;
                    shape.angle = 8f;
                    shape.radiusThickness = 0.2f; // emit mostly from edge of cone to hug the unit shape
                    shape.rotation = new Vector3(-90, 0, 0); // emit upwards

                    // Setup renderer with additive translucent standard unlit particles material
                    var psr = go.GetComponent<ParticleSystemRenderer>();
                    var mat = new Material(Shader.Find("Particles/Standard Unlit") ?? Shader.Find("Standard"));
                    if (mat.HasProperty("_Mode"))
                    {
                        mat.SetFloat("_Mode", 4f); // 4 = Additive
                        mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                        mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.One);
                        mat.SetInt("_ZWrite", 0);
                        mat.DisableKeyword("_ALPHATEST_ON");
                        mat.EnableKeyword("_ALPHABLEND_ON");
                        mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
                        mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
                    }
                    psr.material = mat;
                    
                    // Swirl orbital velocity for vortex effect that envelopes the unit
                    var velocityModule = rallyFirePS.velocityOverLifetime;
                    velocityModule.enabled = true;
                    velocityModule.orbitalX = new ParticleSystem.MinMaxCurve(0f, 0f);
                    velocityModule.orbitalY = new ParticleSystem.MinMaxCurve(2.0f, 3.5f);
                    velocityModule.orbitalZ = new ParticleSystem.MinMaxCurve(0f, 0f);
                    velocityModule.radial = new ParticleSystem.MinMaxCurve(-0.8f, -0.4f); // pull inward to envelope unit body

                    // Noise module for realistic flickering
                    var noiseModule = rallyFirePS.noise;
                    noiseModule.enabled = true;
                    noiseModule.strength = 0.2f;
                    noiseModule.frequency = 0.6f;
                    noiseModule.scrollSpeed = 1.2f;

                    // Color over lifetime (flame gradient: starts faint, flares, fades out nicely)
                    var colorModule = rallyFirePS.colorOverLifetime;
                    colorModule.enabled = true;
                    var grad = new Gradient();
                    grad.SetKeys(
                        new[] { 
                            new GradientColorKey(new Color(1f, 0.5f, 0.1f), 0.0f), 
                            new GradientColorKey(new Color(1f, 0.85f, 0.2f), 0.4f), 
                            new GradientColorKey(new Color(0.9f, 0.2f, 0.1f), 0.8f),
                            new GradientColorKey(new Color(0.5f, 0f, 0f), 1.0f) 
                        },
                        new[] { 
                            new GradientAlphaKey(0.0f, 0.0f),
                            new GradientAlphaKey(0.75f, 0.15f),
                            new GradientAlphaKey(0.45f, 0.6f),
                            new GradientAlphaKey(0.0f, 1.0f) 
                        }
                    );
                    colorModule.color = new ParticleSystem.MinMaxGradient(grad);

                    // Size over lifetime (swell around unit body, then taper off)
                    var sizeModule = rallyFirePS.sizeOverLifetime;
                    sizeModule.enabled = true;
                    var curve = new AnimationCurve();
                    curve.AddKey(0f, 0.3f);
                    curve.AddKey(0.25f, 1.1f); // swell to envelop
                    curve.AddKey(0.7f, 0.8f);
                    curve.AddKey(1f, 0.15f);
                    sizeModule.size = new ParticleSystem.MinMaxCurve(1f, curve);

                    rallyFirePS.Play();
                }
            }
            else
            {
                if (rallyFirePS != null)
                {
                    rallyFirePS.Stop();
                    Destroy(rallyFirePS.gameObject, 1.0f);
                    rallyFirePS = null;
                }
            }
        }

        private void ClearBuffVisuals()
        {
            if (protectSphereVisual != null)
            {
                Destroy(protectSphereVisual);
                protectSphereVisual = null;
            }
            if (rallyFirePS != null)
            {
                rallyFirePS.Stop();
                Destroy(rallyFirePS.gameObject, 1.0f);
                rallyFirePS = null;
            }
        }

        private Material MakeTranslucentMat(Color color)
        {
            var shader = Shader.Find("Sprites/Default");
            if (shader == null)
            {
                shader = Shader.Find("Standard");
                var mat = new Material(shader);
                mat.SetFloat("_Mode", 3f); // 3 = Transparent, 2 = Fade
                mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                mat.SetInt("_ZWrite", 0);
                mat.DisableKeyword("_ALPHATEST_ON");
                mat.EnableKeyword("_ALPHABLEND_ON");
                mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
                mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
                mat.color = color;
                return mat;
            }
            else
            {
                var mat = new Material(shader);
                mat.color = color;
                return mat;
            }
        }

        // ── Death ─────────────────────────────────────────────────────────────
        private void Die()
        {
            if (stats == null) return;
            
            stats.isAlive = false;
            if (currentTile != null)
                currentTile.SetUnit(null);

            ClearBuffVisuals();

            // Death explosion particles
            if (VFX.ParticleManager.Instance != null)
                VFX.ParticleManager.Instance.PlayDeathEffect(transform.position, teamColor);

            PlaySoundEffect("Death");

            if (Turns.TurnManager.Instance != null && Turns.TurnManager.Instance.SelectedUnit == this)
            {
                Turns.TurnManager.Instance.DeselectUnit();
            }

            StartCoroutine(DeathAnimation());
        }

        private IEnumerator DeathAnimation()
        {
            float duration = 0.7f;
            float elapsed = 0f;
            Vector3 startPos = transform.position;
            Vector3 startScale = transform.localScale;

            SetAllEmission(teamColor * 2f, 2f);

            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = elapsed / duration;

                // Spin upward and shrink
                transform.position = Vector3.Lerp(startPos, startPos + Vector3.up * 0.6f, t);
                transform.localScale = Vector3.Lerp(startScale, Vector3.zero, t);
                transform.Rotate(Vector3.up, 540f * Time.deltaTime);

                // Fade emission
                SetAllEmission(teamColor * (1f - t) * 2f, (1f - t) * 2f);

                yield return null;
            }
            gameObject.SetActive(false);
        }

        // ── Movement ──────────────────────────────────────────────────────────
        /// <summary>Move unit to a new tile with walking animation and dust particles.</summary>
        public void MoveTo(HexTile newTile)
        {
            if (currentTile != null)
                currentTile.SetUnit(null);

            currentTile = newTile;
            newTile.SetUnit(this);

            Vector3 targetPos = newTile.transform.position;
            targetPos.y += originalScale.y * 0.54f;
            StartCoroutine(MoveAnimation(targetPos));
        }

        /// <summary>Instantly teleport to tile (for undo).</summary>
        public void TeleportTo(HexTile newTile)
        {
            if (currentTile != null)
                currentTile.SetUnit(null);

            currentTile = newTile;
            newTile.SetUnit(this);

            Vector3 targetPos = newTile.transform.position;
            targetPos.y += originalScale.y * 0.54f;
            transform.position = targetPos;
        }

        /// <summary>Charge to tile (no hopping/vertical bobbing, fast slide).</summary>
        public void ChargeTo(HexTile newTile, System.Action onComplete)
        {
            if (currentTile != null)
                currentTile.SetUnit(null);

            currentTile = newTile;
            newTile.SetUnit(this);

            Vector3 targetPos = newTile.transform.position;
            targetPos.y += originalScale.y * 0.54f;
            StartCoroutine(ChargeAnimation(targetPos, onComplete));
        }

        private IEnumerator ChargeAnimation(Vector3 targetPos, System.Action onComplete)
        {
            isMoving = true;
            Vector3 startPos = transform.position;
            float duration = 0.25f; // fast rush!
            float elapsed = 0f;

            // Face direction of movement
            Vector3 dir = (targetPos - startPos);
            dir.y = 0;
            if (dir.sqrMagnitude > 0.01f)
                transform.rotation = Quaternion.LookRotation(dir);

            PlaySoundEffect("Move");

            if (walkDustPS != null)
                walkDustPS.Play();

            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = elapsed / duration;
                
                // Straight linear movement (no Y hopping!)
                Vector3 pos = Vector3.Lerp(startPos, targetPos, t);
                transform.position = pos;

                // Leaning forward squash/stretch along movement axis
                transform.localScale = new Vector3(
                    originalScale.x * 0.9f,
                    originalScale.y * 0.9f,
                    originalScale.z * 1.2f
                );

                yield return null;
            }

            transform.position = targetPos;
            transform.localScale = originalScale;
            isMoving = false;

            if (walkDustPS != null)
                walkDustPS.Stop();

            onComplete?.Invoke();
        }

        private IEnumerator MoveAnimation(Vector3 targetPos)
        {
            isMoving = true;
            Vector3 startPos = transform.position;
            float duration = 0.38f;
            float elapsed = 0f;

            // Face direction of movement
            Vector3 dir = (targetPos - startPos);
            dir.y = 0;
            if (dir.sqrMagnitude > 0.01f)
                transform.rotation = Quaternion.LookRotation(dir);

            // Start walk dust
            if (walkDustPS != null)
                walkDustPS.Play();

            PlaySoundEffect("Move");

            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = elapsed / duration;
                float smooth = t * t * (3f - 2f * t); // smoothstep

                // Position with hop arc
                Vector3 pos = Vector3.Lerp(startPos, targetPos, smooth);
                pos.y += Mathf.Sin(t * Mathf.PI) * 0.35f;
                transform.position = pos;

                // Walking squash-stretch bob
                bobPhase += Time.deltaTime * 18f;
                float bob = Mathf.Sin(bobPhase) * 0.06f;
                transform.localScale = new Vector3(
                    originalScale.x * (1f + Mathf.Abs(bob)),
                    originalScale.y * (1f - Mathf.Abs(bob) * 0.5f),
                    originalScale.z * (1f + Mathf.Abs(bob))
                );

                yield return null;
            }

            transform.position = targetPos;
            transform.localScale = originalScale;
            isMoving = false;

            // Stop walk dust
            if (walkDustPS != null)
                walkDustPS.Stop();
        }

        // ── Attack ────────────────────────────────────────────────────────────
        /// <summary>Play attack lunge animation toward target with impact particles.</summary>
        public IEnumerator AttackAnimation(Vector3 targetPos)
        {
            Vector3 startPos = transform.position;
            Vector3 dir = (targetPos - startPos).normalized;
            dir.y = 0;
            if (dir.sqrMagnitude > 0.01f)
                transform.rotation = Quaternion.LookRotation(dir);

            Vector3 lungeTarget = startPos + dir * 0.45f;
            PlaySoundEffect("Attack");

            // Lunge forward with squeeze animation
            float duration = 0.14f;
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = elapsed / duration;
                transform.position = Vector3.Lerp(startPos, lungeTarget, t);

                // Squish forward on lunge
                transform.localScale = new Vector3(
                    originalScale.x * (1f - t * 0.15f),
                    originalScale.y * (1f + t * 0.2f),
                    originalScale.z * (1f - t * 0.15f)
                );
                yield return null;
            }

            // Play VFX melee slash at impact point
            if (VFX.ParticleManager.Instance != null)
                VFX.ParticleManager.Instance.PlayMeleeSlash(lungeTarget + Vector3.up * 0.5f, dir);

            // Recoil back
            elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = elapsed / duration;
                transform.position = Vector3.Lerp(lungeTarget, startPos, t);
                transform.localScale = Vector3.Lerp(
                    new Vector3(originalScale.x * 0.85f, originalScale.y * 1.2f, originalScale.z * 0.85f),
                    originalScale, t);
                yield return null;
            }

            transform.position = startPos;
            transform.localScale = originalScale;
        }

        /// <summary>Play ability cast animation — glowing pulse + particles.</summary>
        public IEnumerator AbilityAnimation()
        {
            PlaySoundEffect("Ability");
            // Glow surge
            SetAllEmission(teamColor * 3f, 3f);
            yield return new WaitForSeconds(0.1f);

            // Pulsing rings
            for (int i = 0; i < 3; i++)
            {
                float pulse = 0.5f + (i % 2) * 0.5f;
                SetAllEmission(teamColor * pulse * 2f, pulse * 2f);
                yield return new WaitForSeconds(0.1f);
            }

            SetAllEmission(Color.black, 0f);
        }
    }
}
