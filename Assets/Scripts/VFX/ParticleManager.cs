using UnityEngine;

namespace TacticalFormation.VFX
{
    /// <summary>
    /// Manages all particle effects created at runtime. No prefabs needed.
    /// </summary>
    public class ParticleManager : MonoBehaviour
    {
        public static ParticleManager Instance { get; private set; }

        private void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
        }

        /// <summary>Melee slash effect — burst of directional sparks.</summary>
        public void PlayMeleeSlash(Vector3 position, Vector3 direction)
        {
            var go = CreateParticleSystem("MeleeSlash", position);
            var ps = go.GetComponent<ParticleSystem>();
            var main = ps.main;
            main.duration = 0.5f;
            main.startLifetime = 0.3f;
            main.startSpeed = 6f;
            main.startSize = 0.15f;
            main.maxParticles = 30;
            main.startColor = new Color(1f, 0.9f, 0.3f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = 1f;

            var emission = ps.emission;
            emission.rateOverTime = 0;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 20) });

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 30f;
            shape.radius = 0.1f;
            go.transform.rotation = Quaternion.LookRotation(direction);

            var colorOverLifetime = ps.colorOverLifetime;
            colorOverLifetime.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(
                new GradientColorKey[] { new GradientColorKey(new Color(1f, 0.9f, 0.3f), 0f), new GradientColorKey(new Color(1f, 0.4f, 0.1f), 1f) },
                new GradientAlphaKey[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) }
            );
            colorOverLifetime.color = gradient;

            var sizeOverLifetime = ps.sizeOverLifetime;
            sizeOverLifetime.enabled = true;
            sizeOverLifetime.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0, 1, 1, 0));

            ps.Play();
            Destroy(go, 1f);
        }

        /// <summary>Ranged projectile trail from source to target.</summary>
        public void PlayRangedProjectile(Vector3 source, Vector3 target, Color color, float arcHeight = 0f)
        {
            var go = CreateParticleSystem("RangedProjectile", source);
            var ps = go.GetComponent<ParticleSystem>();

            var main = ps.main;
            main.duration = 0.6f;
            main.startLifetime = 0.4f;
            main.startSpeed = 0f;
            main.startSize = 0.2f;
            main.maxParticles = 50;
            main.startColor = color;
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            var emission = ps.emission;
            emission.rateOverTime = 80;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.05f;

            // If we have an arc (Archer normal attack), instantiate custom 3D arrow mesh
            if (arcHeight > 0f)
            {
                // Create arrow shaft (cylinder)
                var shaft = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                Destroy(shaft.GetComponent<Collider>());
                shaft.transform.SetParent(go.transform);
                shaft.transform.localPosition = new Vector3(0, 0, -0.2f);
                shaft.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                shaft.transform.localScale = new Vector3(0.02f, 0.25f, 0.02f);

                var shaftRenderer = shaft.GetComponent<Renderer>();
                shaftRenderer.material = new Material(Shader.Find("Standard"));
                shaftRenderer.material.color = new Color(0.5f, 0.35f, 0.2f); // Wood brown

                // Create arrowhead (cube rotated as diamond)
                var head = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Destroy(head.GetComponent<Collider>());
                head.transform.SetParent(go.transform);
                head.transform.localPosition = new Vector3(0, 0, 0.05f);
                head.transform.localRotation = Quaternion.Euler(45f, 45f, 0f);
                head.transform.localScale = new Vector3(0.06f, 0.06f, 0.06f);

                var headRenderer = head.GetComponent<Renderer>();
                headRenderer.material = new Material(Shader.Find("Standard"));
                headRenderer.material.color = new Color(0.7f, 0.7f, 0.7f); // Steel grey
            }

            // Move the particle system from source to target
            var go2 = go;
            StartCoroutine(MoveParticleSystem(go2, source, target, 0.4f, arcHeight));

            var colorOverLifetime = ps.colorOverLifetime;
            colorOverLifetime.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(
                new GradientColorKey[] { new GradientColorKey(color, 0f), new GradientColorKey(Color.white, 1f) },
                new GradientAlphaKey[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) }
            );
            colorOverLifetime.color = gradient;

            var sizeOverLifetime = ps.sizeOverLifetime;
            sizeOverLifetime.enabled = true;
            sizeOverLifetime.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0, 1, 1, 0));

            ps.Play();
            Destroy(go, 1.5f);
        }

        /// <summary>AOE explosion at a target position.</summary>
        public void PlayAOEExplosion(Vector3 position, Color color, float radius = 1.5f)
        {
            var go = CreateParticleSystem("AOEExplosion", position);
            var ps = go.GetComponent<ParticleSystem>();

            var main = ps.main;
            main.duration = 0.3f;
            main.startLifetime = 0.6f;
            main.startSpeed = new ParticleSystem.MinMaxCurve(3f, 6f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.1f, 0.25f);
            main.maxParticles = 60;
            main.startColor = color;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = 2f;

            var emission = ps.emission;
            emission.rateOverTime = 0;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 40) });

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = radius * 0.3f;

            var colorOverLifetime = ps.colorOverLifetime;
            colorOverLifetime.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(
                new GradientColorKey[] { new GradientColorKey(color, 0f), new GradientColorKey(Color.white, 0.5f), new GradientColorKey(color * 0.3f, 1f) },
                new GradientAlphaKey[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.8f, 0.5f), new GradientAlphaKey(0f, 1f) }
            );
            colorOverLifetime.color = gradient;

            ps.Play();
            Destroy(go, 1.5f);
        }

        /// <summary>Buff applied — swirling particles around unit.</summary>
        public void PlayBuffEffect(Vector3 position, Color color)
        {
            var go = CreateParticleSystem("Buff", position);
            var ps = go.GetComponent<ParticleSystem>();

            var main = ps.main;
            main.duration = 1f;
            main.startLifetime = 0.8f;
            main.startSpeed = 1.5f;
            main.startSize = 0.1f;
            main.maxParticles = 30;
            main.startColor = color;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = -0.5f;

            var emission = ps.emission;
            emission.rateOverTime = 30;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 0.4f;

            var colorOverLifetime = ps.colorOverLifetime;
            colorOverLifetime.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(
                new GradientColorKey[] { new GradientColorKey(color, 0f), new GradientColorKey(Color.white, 1f) },
                new GradientAlphaKey[] { new GradientAlphaKey(0.8f, 0f), new GradientAlphaKey(0f, 1f) }
            );
            colorOverLifetime.color = gradient;

            ps.Play();
            Destroy(go, 2f);
        }

        /// <summary>Rally cast visual effect — translucent flame vortex enveloping a unit.</summary>
        public void PlayRallyCastEffect(Vector3 position)
        {
            var go = CreateParticleSystem("RallyCast", position);
            var ps = go.GetComponent<ParticleSystem>();

            var main = ps.main;
            main.duration = 0.8f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 0.9f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.5f, 3.0f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.2f, 0.5f);
            main.maxParticles = 65;
            main.startColor = new Color(1.0f, 0.45f, 0.05f, 0.8f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = -0.3f; // float up

            var emission = ps.emission;
            emission.rateOverTime = 0;
            // Burst of 45 particles over the first 0.1 seconds
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 45) });

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.radius = 0.4f;
            shape.angle = 12f;
            go.transform.rotation = Quaternion.Euler(-90f, 0f, 0f); // point upwards

            // Swirl orbital velocity for vortex effect
            var velocityModule = ps.velocityOverLifetime;
            velocityModule.enabled = true;
            velocityModule.orbitalX = new ParticleSystem.MinMaxCurve(0f, 0f);
            velocityModule.orbitalY = new ParticleSystem.MinMaxCurve(3.0f, 5.0f); // fast swirl
            velocityModule.orbitalZ = new ParticleSystem.MinMaxCurve(0f, 0f);
            velocityModule.radial = new ParticleSystem.MinMaxCurve(-0.8f, -0.4f); // pull inward to envelope

            var colorOverLifetime = ps.colorOverLifetime;
            colorOverLifetime.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(
                new GradientColorKey[] { 
                    new GradientColorKey(new Color(1f, 0.6f, 0.1f), 0f), 
                    new GradientColorKey(new Color(1f, 0.95f, 0.3f), 0.5f),
                    new GradientColorKey(new Color(0.9f, 0.2f, 0f), 1f) 
                },
                new GradientAlphaKey[] { 
                    new GradientAlphaKey(0f, 0f),
                    new GradientAlphaKey(0.85f, 0.15f),
                    new GradientAlphaKey(0f, 1f) 
                }
            );
            colorOverLifetime.color = gradient;

            var sizeOverLifetime = ps.sizeOverLifetime;
            sizeOverLifetime.enabled = true;
            var curve = new AnimationCurve();
            curve.AddKey(0f, 0.4f);
            curve.AddKey(0.3f, 1.2f);
            curve.AddKey(1f, 0.15f);
            sizeOverLifetime.size = new ParticleSystem.MinMaxCurve(1f, curve);

            var noiseModule = ps.noise;
            noiseModule.enabled = true;
            noiseModule.strength = 0.25f;
            noiseModule.frequency = 0.7f;
            noiseModule.scrollSpeed = 1.5f;

            // Configure material for glowing additive translucency
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            var mat = new Material(Shader.Find("Particles/Standard Unlit") ?? Shader.Find("Standard"));
            if (mat.HasProperty("_Mode"))
            {
                mat.SetFloat("_Mode", 4f); // Additive
                mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.One);
                mat.SetInt("_ZWrite", 0);
                mat.DisableKeyword("_ALPHATEST_ON");
                mat.EnableKeyword("_ALPHABLEND_ON");
                mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
                mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            }
            renderer.material = mat;

            ps.Play();
            Destroy(go, 1.5f);
        }

        /// <summary>Double red slash visual effect — two quick red blade streaks crossing.</summary>
        public void PlayDoubleRedSlash(Vector3 position, Vector3 direction)
        {
            StartCoroutine(DoubleRedSlashSequence(position, direction));
        }

        private System.Collections.IEnumerator DoubleRedSlashSequence(Vector3 position, Vector3 direction)
        {
            // First red slash (angled left-to-right)
            SpawnRedSlash(position + Vector3.up * 0.4f, Quaternion.LookRotation(direction) * Quaternion.Euler(0, -35, 30));
            
            yield return new WaitForSeconds(0.12f);
            
            // Second red slash (angled right-to-left)
            SpawnRedSlash(position + Vector3.up * 0.6f, Quaternion.LookRotation(direction) * Quaternion.Euler(0, 35, -30));
        }

        private void SpawnRedSlash(Vector3 pos, Quaternion rotation)
        {
            var go = CreateParticleSystem("RedSlash", pos);
            go.transform.rotation = rotation;
            var ps = go.GetComponent<ParticleSystem>();

            var main = ps.main;
            main.duration = 0.3f;
            main.startLifetime = 0.25f;
            main.startSpeed = 8f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.18f);
            main.maxParticles = 20;
            main.startColor = new Color(0.95f, 0.05f, 0.05f, 0.9f); // Solid bright red
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            var emission = ps.emission;
            emission.rateOverTime = 0;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 15) });

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 15f;
            shape.radius = 0.05f;

            var colorOverLifetime = ps.colorOverLifetime;
            colorOverLifetime.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(
                new GradientColorKey[] { new GradientColorKey(new Color(1f, 0.1f, 0.1f), 0f), new GradientColorKey(new Color(0.5f, 0f, 0f), 1f) },
                new GradientAlphaKey[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) }
            );
            colorOverLifetime.color = gradient;

            var sizeOverLifetime = ps.sizeOverLifetime;
            sizeOverLifetime.enabled = true;
            sizeOverLifetime.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0, 1, 1, 0));

            // Use stretch mode for blade streak look
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Stretch;
            renderer.velocityScale = 0.5f;
            renderer.lengthScale = 3f;

            // Configure material for glowing additive translucency
            var mat = new Material(Shader.Find("Particles/Standard Unlit") ?? Shader.Find("Standard"));
            if (mat.HasProperty("_Mode"))
            {
                mat.SetFloat("_Mode", 4f); // Additive
                mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.One);
                mat.SetInt("_ZWrite", 0);
                mat.DisableKeyword("_ALPHATEST_ON");
                mat.EnableKeyword("_ALPHABLEND_ON");
                mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
                mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            }
            renderer.material = mat;

            ps.Play();
            Destroy(go, 0.8f);
        }

        /// <summary>Unit death explosion.</summary>
        public void PlayDeathEffect(Vector3 position, Color unitColor)
        {
            var go = CreateParticleSystem("Death", position);
            var ps = go.GetComponent<ParticleSystem>();

            var main = ps.main;
            main.duration = 0.2f;
            main.startLifetime = 0.8f;
            main.startSpeed = new ParticleSystem.MinMaxCurve(2f, 5f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.2f);
            main.maxParticles = 50;
            main.startColor = unitColor;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = 3f;

            var emission = ps.emission;
            emission.rateOverTime = 0;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 40) });

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.3f;

            var sizeOverLifetime = ps.sizeOverLifetime;
            sizeOverLifetime.enabled = true;
            sizeOverLifetime.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0, 1, 1, 0));

            ps.Play();
            Destroy(go, 2f);
        }

        /// <summary>Hit impact flash.</summary>
        public void PlayHitEffect(Vector3 position)
        {
            var go = CreateParticleSystem("Hit", position);
            var ps = go.GetComponent<ParticleSystem>();

            var main = ps.main;
            main.duration = 0.1f;
            main.startLifetime = 0.2f;
            main.startSpeed = 4f;
            main.startSize = 0.12f;
            main.maxParticles = 15;
            main.startColor = Color.white;
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            var emission = ps.emission;
            emission.rateOverTime = 0;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 12) });

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.1f;

            ps.Play();
            Destroy(go, 0.5f);
        }

        /// <summary>Rain of arrows from above.</summary>
        public void PlayRainOfArrows(Vector3 position, Color color, float radius = 1.5f)
        {
            var go = CreateParticleSystem("ArrowRain", position + Vector3.up * 6f);
            var ps = go.GetComponent<ParticleSystem>();
            
            var main = ps.main;
            main.duration = 0.8f;
            main.startLifetime = 0.4f;
            main.startSpeed = new ParticleSystem.MinMaxCurve(14f, 18f); // fast downward speed
            main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.12f);
            main.maxParticles = 80;
            main.startColor = color;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = 0.5f;

            var emission = ps.emission;
            emission.rateOverTime = 0;
            emission.SetBursts(new[] {
                new ParticleSystem.Burst(0.0f, 25),
                new ParticleSystem.Burst(0.15f, 25),
                new ParticleSystem.Burst(0.3f, 25)
            });

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = radius;
            go.transform.rotation = Quaternion.Euler(90f, 0f, 0f); // flat horizontal circle, emits down

            var colorOverLifetime = ps.colorOverLifetime;
            colorOverLifetime.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(
                new GradientColorKey[] { new GradientColorKey(color, 0f), new GradientColorKey(Color.white, 0.7f) },
                new GradientAlphaKey[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) }
            );
            colorOverLifetime.color = gradient;

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Stretch;
            renderer.lengthScale = 4f; // make them look like arrows/streaks!

            ps.Play();
            Destroy(go, 1.8f);
        }

        /// <summary>Vibrant purple explosion shockwave.</summary>
        public void PlayPurpleExplosion(Vector3 position, float radius = 1.8f)
        {
            Color primaryColor = new Color(0.6f, 0.15f, 1f); // Neon purple
            Color secondaryColor = new Color(0.9f, 0.3f, 1f); // Pink/violet highlight

            // 1. Spiky burst of sparks
            var goSparks = CreateParticleSystem("ArcaneSparks", position);
            var psSparks = goSparks.GetComponent<ParticleSystem>();
            var mainSparks = psSparks.main;
            mainSparks.duration = 0.4f;
            mainSparks.startLifetime = 0.5f;
            mainSparks.startSpeed = new ParticleSystem.MinMaxCurve(4f, 8f);
            mainSparks.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.2f);
            mainSparks.maxParticles = 50;
            mainSparks.startColor = primaryColor;
            mainSparks.gravityModifier = 0.8f;
            mainSparks.simulationSpace = ParticleSystemSimulationSpace.World;

            var emissionSparks = psSparks.emission;
            emissionSparks.rateOverTime = 0;
            emissionSparks.SetBursts(new[] { new ParticleSystem.Burst(0f, 35) });

            var shapeSparks = psSparks.shape;
            shapeSparks.shapeType = ParticleSystemShapeType.Sphere;
            shapeSparks.radius = radius * 0.2f;

            var colOverLifeSparks = psSparks.colorOverLifetime;
            colOverLifeSparks.enabled = true;
            var gradSparks = new Gradient();
            gradSparks.SetKeys(
                new GradientColorKey[] { new GradientColorKey(primaryColor, 0f), new GradientColorKey(secondaryColor, 0.5f), new GradientColorKey(Color.white, 1f) },
                new GradientAlphaKey[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.8f, 0.4f), new GradientAlphaKey(0f, 1f) }
            );
            colOverLifeSparks.color = gradSparks;

            psSparks.Play();
            Destroy(goSparks, 1.2f);

            // 2. Rising expanding magic ring/cloud
            var goRing = CreateParticleSystem("ArcaneRing", position);
            var psRing = goRing.GetComponent<ParticleSystem>();
            var mainRing = psRing.main;
            mainRing.duration = 0.6f;
            mainRing.startLifetime = 0.8f;
            mainRing.startSpeed = new ParticleSystem.MinMaxCurve(0.8f, 2.2f);
            mainRing.startSize = new ParticleSystem.MinMaxCurve(0.25f, 0.5f);
            mainRing.maxParticles = 30;
            mainRing.startColor = secondaryColor;
            mainRing.gravityModifier = -0.3f; // float upwards
            mainRing.simulationSpace = ParticleSystemSimulationSpace.World;

            var emissionRing = psRing.emission;
            emissionRing.rateOverTime = 0;
            emissionRing.SetBursts(new[] { new ParticleSystem.Burst(0.05f, 20) });

            var shapeRing = psRing.shape;
            shapeRing.shapeType = ParticleSystemShapeType.Circle;
            shapeRing.radius = radius * 0.4f;
            goRing.transform.rotation = Quaternion.Euler(90f, 0f, 0f); // flat horizontal ring

            var colOverLifeRing = psRing.colorOverLifetime;
            colOverLifeRing.enabled = true;
            var gradRing = new Gradient();
            gradRing.SetKeys(
                new GradientColorKey[] { new GradientColorKey(secondaryColor, 0f), new GradientColorKey(primaryColor, 0.6f), new GradientColorKey(Color.black, 1f) },
                new GradientAlphaKey[] { new GradientAlphaKey(0.7f, 0f), new GradientAlphaKey(0.4f, 0.5f), new GradientAlphaKey(0f, 1f) }
            );
            colOverLifeRing.color = gradRing;

            var sizeOverLifeRing = psRing.sizeOverLifetime;
            sizeOverLifeRing.enabled = true;
            var curve = new AnimationCurve();
            curve.AddKey(0f, 0.5f);
            curve.AddKey(1f, 1.8f);
            sizeOverLifeRing.size = new ParticleSystem.MinMaxCurve(1.5f, curve);

            psRing.Play();
            Destroy(goRing, 1.5f);
        }

        private GameObject CreateParticleSystem(string name, Vector3 position)
        {
            var go = new GameObject("VFX_" + name);
            go.transform.position = position + Vector3.up * 0.5f;
            var ps = go.AddComponent<ParticleSystem>();

            // Use default built-in particle material
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.material = new Material(Shader.Find("Particles/Standard Unlit"));
            renderer.material.SetFloat("_Mode", 1); // Additive

            return go;
        }

        private System.Collections.IEnumerator MoveParticleSystem(GameObject go, Vector3 from, Vector3 to, float duration, float arcHeight)
        {
            float elapsed = 0;
            from.y += 0.5f;
            to.y += 0.5f;
            Vector3 lastPos = from;
            if (go != null)
            {
                go.transform.position = from;
            }
            while (elapsed < duration && go != null)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                Vector3 currentPos = Vector3.Lerp(from, to, t);
                if (arcHeight > 0f)
                {
                    currentPos.y += Mathf.Sin(t * Mathf.PI) * arcHeight;
                }
                Vector3 diff = currentPos - lastPos;
                if (diff != Vector3.zero)
                {
                    go.transform.rotation = Quaternion.LookRotation(diff);
                }
                go.transform.position = currentPos;
                lastPos = currentPos;
                yield return null;
            }
        }
    }
}
