using System;
using System.Collections.Generic;
using CricketGame.Core;
using CricketGame.Gameplay;
using CricketGame.Presentation;
using UnityEngine;
using UnityEngine.Rendering;

namespace CricketArena.Visuals
{
    /// <summary>
    /// GPU-instanced stadium crowd renderer supporting thousands of uniquely colored,
    /// non-synchronized animated human spectators across lower and upper seating tiers.
    /// Zero per-frame heap allocations; reacts dynamically to boundaries and wickets.
    /// </summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    public sealed class StadiumCrowdRenderer : MonoBehaviour
    {
        private const int MaxInstancesPerBatch = 1023;
        private static readonly int ShirtColorId = Shader.PropertyToID("_InstanceShirtColor");
        private static readonly int SkinColorId = Shader.PropertyToID("_InstanceSkinColor");
        private static readonly int TrouserColorId = Shader.PropertyToID("_InstanceTrouserColor");
        private static readonly int AnimParamsId = Shader.PropertyToID("_InstanceAnimParams");
        private static readonly int GlobalExcitementId = Shader.PropertyToID("_CricketCrowdExcitement");

        [Header("Crowd Layout")]
        [SerializeField, Range(0.2f, 1.0f)] private float qualityDensity = 1.0f;
        [SerializeField] private float radiusX = 76.5f;
        [SerializeField] private float radiusZ = 83.5f;
        [SerializeField] private float rowRise = 0.50f;
        [SerializeField] private float rowDepth = 0.92f;
        [SerializeField] private int lowerRows = 16;
        [SerializeField] private int upperRows = 12;
        [SerializeField] private float upperBaseY = 12.2f;
        [SerializeField] private float upperBaseOffset = 10.6f;

        [Header("Materials & Shaders")]
        [SerializeField] private Shader crowdShader;

        private sealed class BatchChunk
        {
            public Matrix4x4[] Matrices;
            public Vector4[] Shirts;
            public Vector4[] Skins;
            public Vector4[] Trousers;
            public Vector4[] AnimParams;
            public MaterialPropertyBlock Block;
            public int Count;
            public bool IsUpperTier;
        }

        private readonly List<BatchChunk> chunks = new List<BatchChunk>(16);
        private Mesh lod0Mesh;
        private Mesh lod1Mesh;
        private Material runtimeMaterial;
        private float currentExcitement = 0.14f;
        private float targetExcitement = 0.14f;
        private float surgeTimer;
        private bool dirty = true;

        private CricketStadiumMatchController matchController;
        private MatchController hookedMatch;
        private WicketActor[] wickets;

        private void OnEnable()
        {
            dirty = true;
            RenderPipelineManager.beginCameraRendering += HandleBeginCameraRendering;
            HookEvents();
        }

        private void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= HandleBeginCameraRendering;
            UnhookEvents();
            if (runtimeMaterial != null)
            {
                if (Application.isPlaying) Destroy(runtimeMaterial);
                else DestroyImmediate(runtimeMaterial);
                runtimeMaterial = null;
            }
            if (lod0Mesh != null)
            {
                if (Application.isPlaying) Destroy(lod0Mesh);
                else DestroyImmediate(lod0Mesh);
                lod0Mesh = null;
            }
            if (lod1Mesh != null)
            {
                if (Application.isPlaying) Destroy(lod1Mesh);
                else DestroyImmediate(lod1Mesh);
                lod1Mesh = null;
            }
        }

        private void Update()
        {
            if (Application.isPlaying)
            {
                if (hookedMatch == null) HookEvents();

                if (surgeTimer > 0f)
                {
                    surgeTimer -= Time.deltaTime;
                    if (surgeTimer <= 0f) targetExcitement = 0.14f;
                }
                currentExcitement = Mathf.Lerp(currentExcitement, targetExcitement, 1f - Mathf.Exp(-3.5f * Time.deltaTime));
            }
            else
            {
                currentExcitement = 0.18f;
            }

            Shader.SetGlobalFloat(GlobalExcitementId, currentExcitement);

            if (dirty || chunks.Count == 0 || runtimeMaterial == null || lod0Mesh == null)
                RebuildCrowdData();
        }

        private void HandleBeginCameraRendering(ScriptableRenderContext _, Camera cam)
        {
            if (cam == null || !isActiveAndEnabled) return;
            if (cam.cameraType == CameraType.Preview || cam.cameraType == CameraType.Reflection) return;
            if (dirty || chunks.Count == 0 || runtimeMaterial == null || lod0Mesh == null)
                RebuildCrowdData();
            Shader.SetGlobalFloat(GlobalExcitementId, Application.isPlaying ? currentExcitement : 0.18f);
            RenderCrowd(cam);
        }

        public void SetDensityMultiplier(float multiplier)
        {
            float clamped = Mathf.Clamp(multiplier, 0.15f, 1.0f);
            if (Mathf.Abs(clamped - qualityDensity) > 0.01f)
            {
                qualityDensity = clamped;
                dirty = true;
            }
        }

        public void TriggerExcitement(float level, float duration)
        {
            targetExcitement = Mathf.Max(targetExcitement, Mathf.Clamp01(level));
            surgeTimer = Mathf.Max(surgeTimer, duration);
        }

        [ContextMenu("Rebuild Crowd Instances")]
        public void RebuildCrowdData()
        {
            dirty = false;
            EnsureResources();
            chunks.Clear();

            var rng = new System.Random(202607);

            // Realistic spectator attire & skin palettes (including Meridian teal & Redcliff red supporter clusters)
            Color[] supporterShirts =
            {
                new Color(0.06f, 0.34f, 0.38f), // Meridian teal
                new Color(0.76f, 0.56f, 0.14f), // Meridian gold
                new Color(0.68f, 0.14f, 0.16f), // Redcliff crimson
                new Color(0.11f, 0.18f, 0.36f), // Deep navy
                new Color(0.84f, 0.85f, 0.86f), // Cream / white shirt
                new Color(0.22f, 0.25f, 0.30f), // Charcoal slate
                new Color(0.14f, 0.36f, 0.24f), // Forest green
                new Color(0.68f, 0.32f, 0.14f), // Terracotta
                new Color(0.42f, 0.20f, 0.34f), // Burgundy
                new Color(0.56f, 0.66f, 0.78f), // Powder blue
            };

            Color[] skinTones =
            {
                new Color(0.78f, 0.59f, 0.48f),
                new Color(0.66f, 0.46f, 0.35f),
                new Color(0.52f, 0.34f, 0.23f),
                new Color(0.36f, 0.23f, 0.16f),
                new Color(0.84f, 0.68f, 0.57f),
            };

            Color[] trouserTones =
            {
                new Color(0.10f, 0.12f, 0.16f),
                new Color(0.15f, 0.18f, 0.24f),
                new Color(0.24f, 0.22f, 0.19f),
                new Color(0.18f, 0.22f, 0.28f),
            };

            var matricesLower = new List<Matrix4x4>(4800);
            var shirtsLower = new List<Vector4>(4800);
            var skinsLower = new List<Vector4>(4800);
            var trousersLower = new List<Vector4>(4800);
            var animsLower = new List<Vector4>(4800);

            var matricesUpper = new List<Matrix4x4>(4000);
            var shirtsUpper = new List<Vector4>(4000);
            var skinsUpper = new List<Vector4>(4000);
            var trousersUpper = new List<Vector4>(4000);
            var animsUpper = new List<Vector4>(4000);

            // Lower bowl seating (rows 0..15)
            BuildTier(false, lowerRows, 1.95f, 0.8f, 0.86f,
                rng, supporterShirts, skinTones, trouserTones,
                matricesLower, shirtsLower, skinsLower, trousersLower, animsLower);

            // Upper deck seating (rows 0..11)
            BuildTier(true, upperRows, upperBaseY, upperBaseOffset, 0.72f,
                rng, supporterShirts, skinTones, trouserTones,
                matricesUpper, shirtsUpper, skinsUpper, trousersUpper, animsUpper);

            PackChunks(matricesLower, shirtsLower, skinsLower, trousersLower, animsLower, false);
            PackChunks(matricesUpper, shirtsUpper, skinsUpper, trousersUpper, animsUpper, true);
        }

        private void BuildTier(
            bool isUpper, int rowCount, float baseY, float radialOffset, float baseFillRate,
            System.Random rng, Color[] shirts, Color[] skins, Color[] trousers,
            List<Matrix4x4> matrices, List<Vector4> shirtList, List<Vector4> skinList,
            List<Vector4> trouserList, List<Vector4> animList)
        {
            for (int r = 0; r < rowCount; r++)
            {
                float rx = radiusX + radialOffset + r * rowDepth;
                float rz = radiusZ + radialOffset + r * rowDepth;
                float y = baseY + r * rowRise;

                float circumference = Mathf.PI * (3f * (rx + rz) - Mathf.Sqrt((3f * rx + rz) * (rx + 3f * rz)));
                float seatSpacing = isUpper ? 1.15f : 1.02f;
                int seatsAround = Mathf.RoundToInt(circumference / seatSpacing);

                for (int s = 0; s < seatsAround; s++)
                {
                    float theta = (s / (float)seatsAround) * Mathf.PI * 2f;
                    float deg = (theta * Mathf.Rad2Deg + 360f) % 360f;

                    // Reserve North & South sightscreen gaps (90 deg & 270 deg)
                    if (Mathf.Abs(Mathf.DeltaAngle(deg, 90f)) < 11.5f) continue;
                    if (Mathf.Abs(Mathf.DeltaAngle(deg, 270f)) < 11.5f) continue;

                    // Reserve East Pavilion & West Media Box openings (0 deg & 180 deg in upper deck; narrower gate in lower)
                    float pavilionCut = isUpper ? 17f : 7.5f;
                    if (Mathf.Abs(Mathf.DeltaAngle(deg, 0f)) < pavilionCut) continue;
                    if (isUpper && Mathf.Abs(Mathf.DeltaAngle(deg, 180f)) < 13f) continue;

                    // Radial stairs / aisles every 30 deg + lower-tier vomitory tunnels on lowest 6 rows
                    float aisleDist = Mathf.Abs(((deg + 15f) % 30f) - 15f);
                    if (aisleDist < 1.25f) continue;
                    if (!isUpper && r <= 4 && aisleDist < 3.4f && (((int)((deg + 15f) / 30f)) % 2 == 0)) continue;

                    // Section density variation (denser behind wickets & pavilion)
                    float sectionFactor = 0.85f + 0.18f * Mathf.Cos(theta * 2f);
                    float occupancy = baseFillRate * sectionFactor * qualityDensity;
                    if (rng.NextDouble() > occupancy) continue;

                    float jTheta = theta + (float)(rng.NextDouble() - 0.5) * 0.002f;
                    float jRadial = (float)(rng.NextDouble() - 0.5) * 0.12f;
                    Vector3 pos = new Vector3(
                        Mathf.Cos(jTheta) * (rx + jRadial),
                        y + 0.03f,
                        Mathf.Sin(jTheta) * (rz + jRadial));

                    Vector3 lookDir = new Vector3(-pos.x, 0f, -pos.z).normalized;
                    float yawJitter = (float)(rng.NextDouble() - 0.5) * 14f;
                    Quaternion rot = Quaternion.LookRotation(lookDir, Vector3.up) * Quaternion.Euler(0f, yawJitter, 0f);

                    float heightScale = 0.90f + (float)rng.NextDouble() * 0.22f;
                    float widthScale = 0.90f + (float)rng.NextDouble() * 0.22f;
                    // Some spectators stand/lean near front railings or back row
                    bool standing = (r == rowCount - 1 && rng.NextDouble() < 0.25) || rng.NextDouble() < 0.06;
                    float yScale = standing ? heightScale * 1.18f : heightScale;

                    matrices.Add(Matrix4x4.TRS(pos, rot, new Vector3(widthScale, yScale, widthScale)));

                    // Clustered team support colors by stadium quadrant
                    int shirtIdx;
                    double roll = rng.NextDouble();
                    if (roll < 0.42)
                        shirtIdx = (Mathf.Sin(theta) >= 0f) ? (rng.NextDouble() < 0.72 ? 0 : 1) : 2;
                    else
                        shirtIdx = rng.Next(shirts.Length);

                    Color sc = shirts[shirtIdx];
                    float shade = 0.85f + (float)rng.NextDouble() * 0.30f;
                    shirtList.Add(new Vector4(sc.r * shade, sc.g * shade, sc.b * shade, 1f));

                    Color sk = skins[rng.Next(skins.Length)];
                    skinList.Add(new Vector4(sk.r, sk.g, sk.b, 1f));

                    Color tr = trousers[rng.Next(trousers.Length)];
                    trouserList.Add(new Vector4(tr.r, tr.g, tr.b, 1f));

                    animList.Add(new Vector4(
                        (float)(rng.NextDouble() * 6.283),
                        (float)(rng.NextDouble() * 0.85),
                        (float)(rng.NextDouble() * 0.55 - 0.15),
                        (float)(rng.NextDouble() * 2.0)));
                }
            }
        }

        private void PackChunks(
            List<Matrix4x4> mats, List<Vector4> shirts, List<Vector4> skins, List<Vector4> trousers, List<Vector4> anims,
            bool isUpper)
        {
            for (int start = 0; start < mats.Count; start += MaxInstancesPerBatch)
            {
                int count = Mathf.Min(MaxInstancesPerBatch, mats.Count - start);
                var chunk = new BatchChunk
                {
                    Matrices = new Matrix4x4[count],
                    Shirts = new Vector4[count],
                    Skins = new Vector4[count],
                    Trousers = new Vector4[count],
                    AnimParams = new Vector4[count],
                    Block = new MaterialPropertyBlock(),
                    Count = count,
                    IsUpperTier = isUpper
                };
                mats.CopyTo(start, chunk.Matrices, 0, count);
                shirts.CopyTo(start, chunk.Shirts, 0, count);
                skins.CopyTo(start, chunk.Skins, 0, count);
                trousers.CopyTo(start, chunk.Trousers, 0, count);
                anims.CopyTo(start, chunk.AnimParams, 0, count);

                chunk.Block.SetVectorArray(ShirtColorId, chunk.Shirts);
                chunk.Block.SetVectorArray(SkinColorId, chunk.Skins);
                chunk.Block.SetVectorArray(TrouserColorId, chunk.Trousers);
                chunk.Block.SetVectorArray(AnimParamsId, chunk.AnimParams);
                chunks.Add(chunk);
            }
        }

        private void RenderCrowd(Camera targetCamera)
        {
            if (runtimeMaterial == null || lod0Mesh == null || lod1Mesh == null) return;
            for (int i = 0; i < chunks.Count; i++)
            {
                BatchChunk c = chunks[i];
                Mesh m = c.IsUpperTier ? lod1Mesh : lod0Mesh;
                ShadowCastingMode shadowMode = c.IsUpperTier ? ShadowCastingMode.Off : ShadowCastingMode.On;
                Graphics.DrawMeshInstanced(m, 0, runtimeMaterial, c.Matrices, c.Count, c.Block, shadowMode, true, gameObject.layer, targetCamera);
            }
        }

        private void EnsureResources()
        {
            if (crowdShader == null)
                crowdShader = Shader.Find("Cricket/CrowdInstanced");
            if (runtimeMaterial == null && crowdShader != null)
            {
                runtimeMaterial = new Material(crowdShader)
                {
                    name = "CricketCrowdInstancedRuntime",
                    enableInstancing = true,
                    hideFlags = HideFlags.DontSave
                };
            }
            if (lod0Mesh == null)
                lod0Mesh = BuildSpectatorMesh(detailed: true);
            if (lod1Mesh == null)
                lod1Mesh = BuildSpectatorMesh(detailed: false);
        }

        private static Mesh BuildSpectatorMesh(bool detailed)
        {
            var verts = new List<Vector3>(128);
            var norms = new List<Vector3>(128);
            var cols = new List<Color>(128);
            var uvs = new List<Vector2>(128);
            var tris = new List<int>(256);

            Color shirt = new Color(1f, 0f, 0f, 0.72f);
            Color skin = new Color(0f, 1f, 0f, 0.92f);
            Color trouser = new Color(0f, 0f, 1f, 0.25f);

            // Seated pelvis + bent thighs + lower legs (trousers zone)
            AddBox(verts, norms, cols, uvs, tris, new Vector3(0f, 0.36f, -0.04f), new Vector3(0.36f, 0.18f, 0.26f), trouser, 0f);
            AddBox(verts, norms, cols, uvs, tris, new Vector3(-0.10f, 0.35f, 0.16f), new Vector3(0.14f, 0.14f, 0.30f), trouser, 0f);
            AddBox(verts, norms, cols, uvs, tris, new Vector3(0.10f, 0.35f, 0.16f), new Vector3(0.14f, 0.14f, 0.30f), trouser, 0f);
            if (detailed)
            {
                AddBox(verts, norms, cols, uvs, tris, new Vector3(-0.10f, 0.16f, 0.28f), new Vector3(0.12f, 0.32f, 0.12f), trouser, 0f);
                AddBox(verts, norms, cols, uvs, tris, new Vector3(0.10f, 0.16f, 0.28f), new Vector3(0.12f, 0.32f, 0.12f), trouser, 0f);
            }

            // Tapered torso / jersey
            AddBox(verts, norms, cols, uvs, tris, new Vector3(0f, 0.68f, -0.03f), new Vector3(0.40f, 0.48f, 0.22f), shirt, 0f);
            // Neck & sculpted head
            AddBox(verts, norms, cols, uvs, tris, new Vector3(0f, 0.96f, -0.01f), new Vector3(0.12f, 0.10f, 0.12f), skin, 0f);
            AddBox(verts, norms, cols, uvs, tris, new Vector3(0f, 1.11f, 0.01f), new Vector3(0.20f, 0.23f, 0.21f), skin, 0f);

            // Hair / cap dome so top of head isn't skin-colored
            Color darkHair = new Color(0.05f, 0.05f, 0.95f, 0.98f);
            AddBox(verts, norms, cols, uvs, tris, new Vector3(0f, 1.21f, -0.01f), new Vector3(0.21f, 0.09f, 0.22f), darkHair, 0f);

            // Sleeves + forearms (with uv.x = +-1 for clapping / waving arms!)
            AddBox(verts, norms, cols, uvs, tris, new Vector3(-0.25f, 0.77f, 0.03f), new Vector3(0.11f, 0.26f, 0.12f), shirt, -0.6f);
            AddBox(verts, norms, cols, uvs, tris, new Vector3(0.25f, 0.77f, 0.03f), new Vector3(0.11f, 0.26f, 0.12f), shirt, 0.6f);
            if (detailed)
            {
                AddBox(verts, norms, cols, uvs, tris, new Vector3(-0.23f, 0.66f, 0.20f), new Vector3(0.10f, 0.10f, 0.24f), skin, -1.0f);
                AddBox(verts, norms, cols, uvs, tris, new Vector3(0.23f, 0.66f, 0.20f), new Vector3(0.10f, 0.10f, 0.24f), skin, 1.0f);
            }

            var mesh = new Mesh
            {
                name = detailed ? "Spectator_LOD0" : "Spectator_LOD1",
                hideFlags = HideFlags.DontSave
            };
            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetColors(cols);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        private static void AddBox(
            List<Vector3> verts, List<Vector3> norms, List<Color> cols, List<Vector2> uvs, List<int> tris,
            Vector3 center, Vector3 size, Color col, float armUvX)
        {
            Vector3 h = size * 0.5f;
            Vector3[] nList =
            {
                Vector3.forward, Vector3.back, Vector3.left, Vector3.right, Vector3.up, Vector3.down
            };
            Vector3[][] faceOffsets =
            {
                new[] { new Vector3(-h.x, -h.y, h.z), new Vector3(h.x, -h.y, h.z), new Vector3(h.x, h.y, h.z), new Vector3(-h.x, h.y, h.z) },
                new[] { new Vector3(h.x, -h.y, -h.z), new Vector3(-h.x, -h.y, -h.z), new Vector3(-h.x, h.y, -h.z), new Vector3(h.x, h.y, -h.z) },
                new[] { new Vector3(-h.x, -h.y, -h.z), new Vector3(-h.x, -h.y, h.z), new Vector3(-h.x, h.y, h.z), new Vector3(-h.x, h.y, -h.z) },
                new[] { new Vector3(h.x, -h.y, h.z), new Vector3(h.x, -h.y, -h.z), new Vector3(h.x, h.y, -h.z), new Vector3(h.x, h.y, h.z) },
                new[] { new Vector3(-h.x, h.y, h.z), new Vector3(h.x, h.y, h.z), new Vector3(h.x, h.y, -h.z), new Vector3(-h.x, h.y, -h.z) },
                new[] { new Vector3(-h.x, -h.y, -h.z), new Vector3(h.x, -h.y, -h.z), new Vector3(h.x, -h.y, h.z), new Vector3(-h.x, -h.y, h.z) },
            };

            for (int f = 0; f < 6; f++)
            {
                int baseIdx = verts.Count;
                Vector3 n = nList[f];
                Vector3[] q = faceOffsets[f];
                for (int k = 0; k < 4; k++)
                {
                    verts.Add(center + q[k]);
                    norms.Add(n);
                    cols.Add(col);
                    uvs.Add(new Vector2(armUvX, Mathf.Clamp01((center.y + q[k].y) / 1.25f)));
                }
                tris.Add(baseIdx);
                tris.Add(baseIdx + 1);
                tris.Add(baseIdx + 2);
                tris.Add(baseIdx);
                tris.Add(baseIdx + 2);
                tris.Add(baseIdx + 3);
            }
        }

        private void HookEvents()
        {
            UnhookEvents();
            if (!Application.isPlaying) return;

            matchController = FindAnyObjectByType<CricketStadiumMatchController>();
            if (matchController != null && matchController.Match != null)
            {
                hookedMatch = matchController.Match;
                hookedMatch.DeliveryRecorded += HandleDeliveryRecorded;
                hookedMatch.PhaseChanged += HandlePhaseChanged;
            }
            wickets = FindObjectsByType<WicketActor>();
            foreach (WicketActor w in wickets)
            {
                if (w != null) w.Broken += HandleWicketBroken;
            }
        }

        private void UnhookEvents()
        {
            if (hookedMatch != null)
            {
                hookedMatch.DeliveryRecorded -= HandleDeliveryRecorded;
                hookedMatch.PhaseChanged -= HandlePhaseChanged;
                hookedMatch = null;
            }
            if (wickets != null)
            {
                foreach (WicketActor w in wickets)
                {
                    if (w != null) w.Broken -= HandleWicketBroken;
                }
                wickets = null;
            }
        }

        private void HandleDeliveryRecorded(InningsScorecard _, DeliveryOutcome outcome)
        {
            if (outcome == null) return;
            if (outcome.IsWicket) TriggerExcitement(1.0f, 5.0f);
            else if (outcome.BatterRuns >= 6) TriggerExcitement(1.0f, 4.5f);
            else if (outcome.BatterRuns >= 4) TriggerExcitement(0.85f, 3.6f);
            else if (outcome.TotalRuns >= 2) TriggerExcitement(0.48f, 2.0f);
        }

        private void HandlePhaseChanged(MatchPhase phase)
        {
            if (phase == MatchPhase.Completed) TriggerExcitement(1.0f, 8.0f);
        }

        private void HandleWicketBroken()
        {
            TriggerExcitement(1.0f, 4.5f);
        }
    }
}
