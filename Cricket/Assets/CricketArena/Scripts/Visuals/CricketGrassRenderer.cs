using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace CricketArena.Visuals
{
    /// <summary>
    /// GPU-instanced 3D ryegrass blade tuft renderer covering the active midfield,
    /// 30-yard fielding circle, pitch aprons, and camera foreground. Uses Graphics.DrawMeshInstanced
    /// with seamless mowing-band shading matching Cricket/TurfOutfield.
    /// </summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    public sealed class CricketGrassRenderer : MonoBehaviour
    {
        private const int MaxBatch = 1023;
        private static readonly int FadeStartId = Shader.PropertyToID("_FadeStart");
        private static readonly int FadeEndId = Shader.PropertyToID("_FadeEnd");

        [SerializeField, Range(0f, 1f)] private float densityMultiplier = 1.0f;
        [SerializeField] private float innerRadius = 31f;
        [SerializeField] private float outerRadius = 56f;
        [SerializeField] private Shader grassBladeShader;

        private readonly List<Matrix4x4[]> innerBatches = new List<Matrix4x4[]>(8);
        private readonly List<Matrix4x4[]> outerBatches = new List<Matrix4x4[]>(8);
        private Mesh tuftMesh;
        private Material grassMaterial;
        private bool dirty = true;

        private void OnEnable()
        {
            dirty = true;
            RenderPipelineManager.beginCameraRendering += HandleBeginCameraRendering;
        }

        private void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= HandleBeginCameraRendering;
            if (grassMaterial != null)
            {
                if (Application.isPlaying) Destroy(grassMaterial);
                else DestroyImmediate(grassMaterial);
                grassMaterial = null;
            }
            if (tuftMesh != null)
            {
                if (Application.isPlaying) Destroy(tuftMesh);
                else DestroyImmediate(tuftMesh);
                tuftMesh = null;
            }
        }

        public void SetQualityTuning(float density, float maxFadeDistance)
        {
            float clampedD = Mathf.Clamp01(density);
            if (Mathf.Abs(clampedD - densityMultiplier) > 0.02f)
            {
                densityMultiplier = clampedD;
                dirty = true;
            }
            if (grassMaterial != null)
            {
                grassMaterial.SetFloat(FadeStartId, Mathf.Max(14f, maxFadeDistance * 0.65f));
                grassMaterial.SetFloat(FadeEndId, Mathf.Max(22f, maxFadeDistance));
            }
        }

        private void Update()
        {
            if (densityMultiplier <= 0.01f) return;

            if (dirty || tuftMesh == null || grassMaterial == null)
                RebuildInstances();
        }

        private void HandleBeginCameraRendering(ScriptableRenderContext _, Camera cam)
        {
            if (cam == null || !isActiveAndEnabled || densityMultiplier <= 0.01f) return;
            if (cam.cameraType == CameraType.Preview || cam.cameraType == CameraType.Reflection) return;
            if (cam.farClipPlane < 15f) return;

            if (dirty || tuftMesh == null || grassMaterial == null)
                RebuildInstances();

            for (int i = 0; i < innerBatches.Count; i++)
            {
                Matrix4x4[] batch = innerBatches[i];
                Graphics.DrawMeshInstanced(tuftMesh, 0, grassMaterial, batch, batch.Length, null, ShadowCastingMode.Off, true, gameObject.layer, cam);
            }
            if (densityMultiplier >= 0.45f)
            {
                for (int i = 0; i < outerBatches.Count; i++)
                {
                    Matrix4x4[] batch = outerBatches[i];
                    Graphics.DrawMeshInstanced(tuftMesh, 0, grassMaterial, batch, batch.Length, null, ShadowCastingMode.Off, true, gameObject.layer, cam);
                }
            }
        }

        private void RebuildInstances()
        {
            dirty = false;
            EnsureResources();
            innerBatches.Clear();
            outerBatches.Clear();
            if (densityMultiplier <= 0.01f) return;

            var rng = new System.Random(99417);
            var innerList = new List<Matrix4x4>(6144);
            var outerList = new List<Matrix4x4>(6144);

            // Query actual Pitch bounds so zero grass tufts appear inside the clay strip or creases
            float halfPitchX = 2.05f;
            float halfPitchZ = 11.45f;
            GameObject pitchObj = GameObject.Find("Pitch");
            if (pitchObj != null && pitchObj.TryGetComponent(out Renderer pitchRend))
            {
                Bounds pb = pitchRend.bounds;
                halfPitchX = Mathf.Max(halfPitchX, pb.extents.x + 0.25f);
                halfPitchZ = Mathf.Max(halfPitchZ, pb.extents.z + 0.25f);
            }

            // High-density inner fielding zone & apron around pitch + creases
            int innerCount = Mathf.RoundToInt(6400 * densityMultiplier);
            for (int i = 0; i < innerCount; i++)
            {
                float a = (float)(rng.NextDouble() * Mathf.PI * 2.0);
                // Bias samples closer to pitch / creases / camera foreground while covering inside 31m circle
                float u = (float)rng.NextDouble();
                float r = 1.6f + Mathf.Pow(u, 0.72f) * (innerRadius - 1.6f);
                float x = Mathf.Cos(a) * r;
                float z = Mathf.Sin(a) * r;
                if (Mathf.Abs(x) < halfPitchX && Mathf.Abs(z) < halfPitchZ) continue;

                float scale = 0.85f + (float)rng.NextDouble() * 0.48f;
                float yaw = (float)(rng.NextDouble() * 360.0);
                innerList.Add(Matrix4x4.TRS(new Vector3(x, 0.002f, z), Quaternion.Euler(0f, yaw, 0f), new Vector3(scale, scale, scale)));
            }

            // Mid-outfield tufts out toward 56m boundary approaches
            int outerCount = Mathf.RoundToInt(3600 * densityMultiplier);
            for (int i = 0; i < outerCount; i++)
            {
                float a = (float)(rng.NextDouble() * Mathf.PI * 2.0);
                float r = Mathf.Lerp(innerRadius, outerRadius, Mathf.Sqrt((float)rng.NextDouble()));
                float x = Mathf.Cos(a) * r;
                float z = Mathf.Sin(a) * r;
                float scale = 1.0f + (float)rng.NextDouble() * 0.55f;
                float yaw = (float)(rng.NextDouble() * 360.0);
                outerList.Add(Matrix4x4.TRS(new Vector3(x, 0.002f, z), Quaternion.Euler(0f, yaw, 0f), new Vector3(scale, scale, scale)));
            }

            Pack(innerList, innerBatches);
            Pack(outerList, outerBatches);
        }

        private static void Pack(List<Matrix4x4> src, List<Matrix4x4[]> dst)
        {
            for (int i = 0; i < src.Count; i += MaxBatch)
            {
                int n = Mathf.Min(MaxBatch, src.Count - i);
                var arr = new Matrix4x4[n];
                src.CopyTo(i, arr, 0, n);
                dst.Add(arr);
            }
        }

        private void EnsureResources()
        {
            if (grassBladeShader == null)
                grassBladeShader = Shader.Find("Cricket/GrassBlade");
            if (grassMaterial == null && grassBladeShader != null)
            {
                grassMaterial = new Material(grassBladeShader)
                {
                    name = "CricketGrassBladeRuntime",
                    enableInstancing = true,
                    hideFlags = HideFlags.DontSave
                };
            }
            if (tuftMesh == null)
                tuftMesh = BuildTuftMesh();
        }

        private static Mesh BuildTuftMesh()
        {
            // 7-blade natural clustered ryegrass tuft (~35 triangles, crisp bent tips)
            var verts = new List<Vector3>(64);
            var norms = new List<Vector3>(64);
            var uvs = new List<Vector2>(64);
            var tris = new List<int>(128);

            var rng = new System.Random(177);
            const int bladeCount = 7;
            for (int b = 0; b < bladeCount; b++)
            {
                float ang = (b / (float)bladeCount) * Mathf.PI * 2f + (float)(rng.NextDouble() - 0.5) * 0.45f;
                float ox = Mathf.Cos(ang) * (0.04f + (float)rng.NextDouble() * 0.14f);
                float oz = Mathf.Sin(ang) * (0.04f + (float)rng.NextDouble() * 0.14f);
                float h = 0.036f + (float)rng.NextDouble() * 0.022f;
                float w = 0.015f + (float)rng.NextDouble() * 0.008f;
                float lean = 0.018f + (float)rng.NextDouble() * 0.028f;

                Vector3 right = new Vector3(Mathf.Cos(ang + 1.5708f), 0f, Mathf.Sin(ang + 1.5708f));
                Vector3 fwd = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
                Vector3 basePos = new Vector3(ox, 0f, oz);

                int idx = verts.Count;
                // Row 0 (base)
                verts.Add(basePos - right * w);
                verts.Add(basePos + right * w);
                // Row 1 (mid)
                verts.Add(basePos + fwd * (lean * 0.35f) + Vector3.up * (h * 0.52f) - right * (w * 0.65f));
                verts.Add(basePos + fwd * (lean * 0.35f) + Vector3.up * (h * 0.52f) + right * (w * 0.65f));
                // Tip
                verts.Add(basePos + fwd * lean + Vector3.up * h);

                Vector3 n = (Vector3.up * 0.85f + fwd * 0.5f).normalized;
                for (int k = 0; k < 5; k++) norms.Add(n);

                uvs.Add(new Vector2(0f, 0f));
                uvs.Add(new Vector2(1f, 0f));
                uvs.Add(new Vector2(0f, 0.55f));
                uvs.Add(new Vector2(1f, 0.55f));
                uvs.Add(new Vector2(0.5f, 1f));

                tris.Add(idx + 0); tris.Add(idx + 2); tris.Add(idx + 1);
                tris.Add(idx + 1); tris.Add(idx + 2); tris.Add(idx + 3);
                tris.Add(idx + 2); tris.Add(idx + 4); tris.Add(idx + 3);
            }

            var mesh = new Mesh
            {
                name = "CricketGrassTuft",
                hideFlags = HideFlags.DontSave
            };
            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
