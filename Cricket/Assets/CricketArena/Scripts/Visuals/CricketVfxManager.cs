using System;
using CricketArena.Stadium;
using CricketGame.Presentation;
using UnityEngine;

namespace CricketArena.Visuals
{
    /// <summary>
    /// Pooled AAA cricket visual effects system:
    /// - Subtle clay pitch bounce dust when the ball pitches in bounds
    /// - Subtle willow/chalk impact burst when struck by bat (via velocity impulse observation)
    /// - Wicket shatter wood splinters/dust + night bail impact flash when stumps break
    /// - Soft atmospheric stadium floodlight dust motes
    /// - Configurable rain particle system synced with CricketAtmosphereController
    /// Never obscures the cricket ball or uses exaggerated cartoon trails.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CricketVfxManager : MonoBehaviour
    {
        private static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        [SerializeField] private ParticleSystem rainSystem;
        [SerializeField] private ParticleSystem ambientMotesSystem;

        private ParticleSystem pitchDustPool;
        private ParticleSystem batImpactPool;
        private ParticleSystem stumpBreakPool;
        private Material puffMaterial;
        private Material rainMaterial;
        private Texture2D softPuffTex;

        private CricketBallActor activeBall;
        private Vector3 prevBallVel;
        private Vector3 prevBallPos;
        private float searchTimer;
        private float bounceCooldown;
        private float impactCooldown;
        private float qualityScale = 1f;

        private WicketActor[] hookedWickets;
        private CricketAtmosphereController atmosphere;

        public ParticleSystem RainSystem => rainSystem;

        private void Awake()
        {
            EnsureMaterials();
            EnsureParticleSystems();
            HookWickets();
            WireAtmosphere();
        }

        private void OnDestroy()
        {
            UnhookWickets();
            if (softPuffTex != null) Destroy(softPuffTex);
            if (puffMaterial != null) Destroy(puffMaterial);
            if (rainMaterial != null) Destroy(rainMaterial);
        }

        public void SetQualityScale(float scale)
        {
            qualityScale = Mathf.Clamp(scale, 0.25f, 1.0f);
            if (ambientMotesSystem != null)
            {
                var em = ambientMotesSystem.emission;
                em.rateOverTime = 24f * qualityScale;
            }
        }

        private void Update()
        {
            if (!Application.isPlaying) return;

            if (bounceCooldown > 0f) bounceCooldown -= Time.deltaTime;
            if (impactCooldown > 0f) impactCooldown -= Time.deltaTime;

            if (activeBall == null || !activeBall.gameObject.activeInHierarchy)
            {
                searchTimer -= Time.deltaTime;
                if (searchTimer <= 0f)
                {
                    searchTimer = 0.5f;
                    activeBall = FindAnyObjectByType<CricketBallActor>();
                    if (activeBall != null)
                    {
                        prevBallPos = activeBall.transform.position;
                        prevBallVel = Vector3.zero;
                    }
                }
                return;
            }

            Vector3 pos = activeBall.transform.position;
            float dt = Mathf.Max(0.001f, Time.deltaTime);
            Vector3 vel = (pos - prevBallPos) / dt;

            // Pitch bounce detection: Y crossed from downward to upward near ground inside pitch area
            if (bounceCooldown <= 0f && prevBallVel.y < -1.8f && vel.y > 0.8f && pos.y < 0.22f)
            {
                if (Mathf.Abs(pos.x) < 2.2f && Mathf.Abs(pos.z) < 12.2f)
                {
                    EmitPitchDust(new Vector3(pos.x, 0.025f, pos.z));
                    bounceCooldown = 0.35f;
                }
            }

            // Bat impact detection: sharp horizontal velocity reversal near striker batting crease
            if (impactCooldown <= 0f && prevBallVel.sqrMagnitude > 25f && vel.sqrMagnitude > 25f)
            {
                float dot = Vector3.Dot(prevBallVel.normalized, vel.normalized);
                if (dot < 0.35f && pos.z > 5.5f && pos.z < 11.2f && pos.y > 0.08f && pos.y < 2.2f)
                {
                    EmitBatImpact(pos);
                    impactCooldown = 0.45f;
                }
            }

            prevBallPos = pos;
            prevBallVel = vel;
        }

        private void EmitPitchDust(Vector3 pos)
        {
            if (pitchDustPool == null) return;
            float wetness = atmosphere != null ? atmosphere.CurrentSurfaceWetness : 0f;
            if (wetness > 0.5f) return; // Damp pitch omits dry clay dust cloud

            pitchDustPool.transform.position = pos;
            int count = Mathf.Max(4, Mathf.RoundToInt(9 * qualityScale));
            pitchDustPool.Emit(count);
        }

        private void EmitBatImpact(Vector3 pos)
        {
            if (batImpactPool == null) return;
            batImpactPool.transform.position = pos;
            int count = Mathf.Max(3, Mathf.RoundToInt(7 * qualityScale));
            batImpactPool.Emit(count);
        }

        private void HandleWicketBroken()
        {
            if (stumpBreakPool == null || hookedWickets == null) return;
            // Find wicket nearest to striker/ball
            Vector3 targetPos = new Vector3(0f, 0.45f, 10.06f);
            float bestDist = float.MaxValue;
            foreach (WicketActor w in hookedWickets)
            {
                if (w == null) continue;
                float d = Vector3.Distance(w.transform.position, prevBallPos);
                if (d < bestDist)
                {
                    bestDist = d;
                    targetPos = w.transform.position + Vector3.up * 0.42f;
                }
            }
            stumpBreakPool.transform.position = targetPos;
            stumpBreakPool.Emit(Mathf.Max(5, Mathf.RoundToInt(14 * qualityScale)));
        }

        private void EnsureParticleSystems()
        {
            Transform root = transform.Find("AAA_VFX");
            if (root == null)
            {
                var go = new GameObject("AAA_VFX");
                go.transform.SetParent(transform, false);
                root = go.transform;
            }

            if (pitchDustPool == null)
                pitchDustPool = CreateBurstPool(root, "PitchBounceDust", new Color(0.72f, 0.58f, 0.42f, 0.24f), 0.14f, 0.34f, 0.55f, 1.35f, 45f);
            if (batImpactPool == null)
                batImpactPool = CreateBurstPool(root, "BatImpactChalk", new Color(0.90f, 0.87f, 0.78f, 0.32f), 0.05f, 0.14f, 0.28f, 2.2f, 25f);
            if (stumpBreakPool == null)
                stumpBreakPool = CreateBurstPool(root, "StumpImpactDust", new Color(0.84f, 0.72f, 0.52f, 0.38f), 0.08f, 0.22f, 0.55f, 2.6f, 35f);

            if (ambientMotesSystem == null)
                ambientMotesSystem = CreateAmbientMotes(root);

            if (rainSystem == null)
                rainSystem = CreateRainSystem(root);
        }

        private ParticleSystem CreateBurstPool(Transform parent, string name, Color col, float startSizeMin, float startSizeMax, float life, float speed, float spread)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = life;
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.45f, speed);
            main.startSize = new ParticleSystem.MinMaxCurve(startSizeMin, startSizeMax);
            main.startColor = col;
            main.gravityModifier = 0.25f;
            main.maxParticles = 64;

            var em = ps.emission;
            em.rateOverTime = 0f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = spread;
            shape.radius = 0.06f;

            var colLife = ps.colorOverLifetime;
            colLife.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(col, 0f), new GradientColorKey(col, 1f) },
                new[] { new GradientAlphaKey(col.a, 0f), new GradientAlphaKey(0f, 1f) });
            colLife.color = grad;

            var pr = ps.GetComponent<ParticleSystemRenderer>();
            pr.sharedMaterial = puffMaterial;
            pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return ps;
        }

        private ParticleSystem CreateAmbientMotes(Transform parent)
        {
            var go = new GameObject("StadiumDustMotes");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(0f, 5.0f, 0f);
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = 4.5f;
            main.startSpeed = 0.4f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.04f, 0.09f);
            main.startColor = new Color(0.95f, 0.94f, 0.88f, 0.14f);
            main.maxParticles = 140;

            var em = ps.emission;
            em.rateOverTime = 24f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(44f, 9f, 52f);

            var pr = ps.GetComponent<ParticleSystemRenderer>();
            pr.sharedMaterial = puffMaterial;
            pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return ps;
        }

        private ParticleSystem CreateRainSystem(Transform parent)
        {
            var go = new GameObject("WeatherLightRain");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(0f, 26f, 0f);
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = 1.15f;
            main.startSpeed = 24f;
            main.startSize = 0.08f;
            main.startColor = new Color(0.75f, 0.83f, 0.92f, 0.36f);
            main.maxParticles = 1600;
            go.transform.localRotation = Quaternion.Euler(96f, 12f, 0f);

            var em = ps.emission;
            em.rateOverTime = 0f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(95f, 95f, 1f);

            var pr = ps.GetComponent<ParticleSystemRenderer>();
            pr.renderMode = ParticleSystemRenderMode.Stretch;
            pr.velocityScale = 0.06f;
            pr.lengthScale = 3.2f;
            pr.sharedMaterial = rainMaterial;
            pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            return ps;
        }

        private void EnsureMaterials()
        {
            softPuffTex = new Texture2D(64, 64, TextureFormat.RGBA32, false) { name = "CricketSoftPuff" };
            Color[] cols = new Color[64 * 64];
            for (int y = 0; y < 64; y++)
            {
                float ny = (y / 63f) * 2f - 1f;
                for (int x = 0; x < 64; x++)
                {
                    float nx = (x / 63f) * 2f - 1f;
                    float d = Mathf.Clamp01(1f - Mathf.Sqrt(nx * nx + ny * ny));
                    float a = d * d * (3f - 2f * d);
                    cols[y * 64 + x] = new Color(1f, 1f, 1f, a);
                }
            }
            softPuffTex.SetPixels(cols);
            softPuffTex.Apply(false, false);

            Shader pShader = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Particles/Standard Unlit");
            puffMaterial = new Material(pShader) { name = "CricketPuffMat", hideFlags = HideFlags.DontSave };
            puffMaterial.SetTexture(BaseMapId, softPuffTex);
            puffMaterial.SetColor(BaseColorId, Color.white);
            ConfigureAlphaParticleMat(puffMaterial);

            rainMaterial = new Material(pShader) { name = "CricketRainMat", hideFlags = HideFlags.DontSave };
            rainMaterial.SetTexture(BaseMapId, softPuffTex);
            rainMaterial.SetColor(BaseColorId, new Color(0.8f, 0.88f, 0.96f, 0.45f));
            ConfigureAlphaParticleMat(rainMaterial);
        }

        private static void ConfigureAlphaParticleMat(Material m)
        {
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.renderQueue = 3000;
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        }

        private void WireAtmosphere()
        {
            atmosphere = FindAnyObjectByType<CricketAtmosphereController>();
            if (atmosphere != null && rainSystem != null)
            {
                // Safely wire rain particle system via Configure overload if not already bound
                atmosphere.SetRainParticleSystem(rainSystem);
            }
        }

        private void HookWickets()
        {
            UnhookWickets();
            hookedWickets = FindObjectsByType<WicketActor>();
            foreach (WicketActor w in hookedWickets)
            {
                if (w != null) w.Broken += HandleWicketBroken;
            }
        }

        private void UnhookWickets()
        {
            if (hookedWickets == null) return;
            foreach (WicketActor w in hookedWickets)
            {
                if (w != null) w.Broken -= HandleWicketBroken;
            }
            hookedWickets = null;
        }
    }
}
