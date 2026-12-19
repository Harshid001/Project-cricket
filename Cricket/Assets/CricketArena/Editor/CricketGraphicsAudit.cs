using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace CricketArena.EditorTools
{
    /// <summary>
    /// Read-only inspection and verification harness for Phase 1 baseline audits and Phase 9 visual/integrity validation.
    /// Does not modify any scenes, prefabs, or gameplay assets.
    /// </summary>
    public static class CricketGraphicsAudit
    {
        private static readonly string[] ScenePaths =
        {
            "Assets/CricketArena/Scenes/CricketPrototypeStadium.unity",
            "Assets/CricketArena/Scenes/Stadium.unity",
            "Assets/_Cricket/Scenes/CricketPrototype.unity"
        };

        private static readonly string[] CharacterFbxPaths =
        {
            "Assets/_Cricket/Art/Characters/Players/Ayaan_Roy.fbx",
            "Assets/_Cricket/Art/Characters/Players/Kofi_Mensah.fbx",
            "Assets/_Cricket/Art/Characters/Players/Elias_Okoro.fbx"
        };

        [MenuItem("Tools/Cricket Arena/Audit/Run Baseline Audit")]
        public static void RunBaselineAudit()
        {
            var report = new StringBuilder(4096);
            report.AppendLine("=== UNITY PROJECT AUDIT ===");
            report.AppendLine($"UnityVersion: {Application.unityVersion}");
            report.AppendLine($"RenderPipeline: {(GraphicsSettings.currentRenderPipeline != null ? GraphicsSettings.currentRenderPipeline.GetType().FullName : "Built-in")}");
            report.AppendLine($"QualityLevel: {QualitySettings.names[QualitySettings.GetQualityLevel()]} ({QualitySettings.GetQualityLevel()})");
            report.AppendLine($"ColorSpace: {QualitySettings.activeColorSpace}");
            report.AppendLine();

            AuditMaterials(report);
            AuditCharacters(report);
            foreach (string scenePath in ScenePaths)
            {
                if (File.Exists(scenePath))
                    AuditScene(scenePath, report);
                else
                    report.AppendLine($"[MISSING SCENE] {scenePath}");
            }

            string outPath = Environment.GetEnvironmentVariable("CRICKET_AUDIT_OUT");
            if (string.IsNullOrEmpty(outPath))
                outPath = Path.Combine(Application.dataPath, "..", "Temp", "cricket_audit_report.txt");
            Directory.CreateDirectory(Path.GetDirectoryName(outPath));
            File.WriteAllText(outPath, report.ToString());
            Debug.Log("[CricketGraphicsAudit] Audit written to: " + outPath);
        }

        public static void CaptureBaselineScreenshots()
        {
            string outDir = Environment.GetEnvironmentVariable("CRICKET_SCREENSHOT_DIR");
            if (string.IsNullOrEmpty(outDir))
                outDir = Path.Combine(Application.dataPath, "..", "Temp", "Screenshots");
            Directory.CreateDirectory(outDir);

            string prefix = Environment.GetEnvironmentVariable("CRICKET_SHOT_PREFIX");
            if (string.IsNullOrEmpty(prefix)) prefix = "baseline";

            Scene scene = EditorSceneManager.OpenScene("Assets/CricketArena/Scenes/CricketPrototypeStadium.unity", OpenSceneMode.Single);
            RenderSceneViews(outDir, prefix, scene);
        }

        public static void CaptureAtmosphereVariants()
        {
            string outDir = Environment.GetEnvironmentVariable("CRICKET_SCREENSHOT_DIR");
            if (string.IsNullOrEmpty(outDir))
                outDir = Path.Combine(Application.dataPath, "..", "Temp", "Screenshots");
            Directory.CreateDirectory(outDir);

            string prefix = Environment.GetEnvironmentVariable("CRICKET_SHOT_PREFIX");
            if (string.IsNullOrEmpty(prefix)) prefix = "phase2";

            Scene scene = EditorSceneManager.OpenScene("Assets/CricketArena/Scenes/CricketPrototypeStadium.unity", OpenSceneMode.Single);
            var atmo = UnityEngine.Object.FindAnyObjectByType<CricketArena.Stadium.CricketAtmosphereController>();
            RenderSceneViews(outDir, prefix + "_day", scene);
            if (atmo != null)
            {
                atmo.ApplyImmediate(CricketArena.Stadium.CricketWeatherPreset.GoldenSunset);
                RenderSceneViews(outDir, prefix + "_sunset", scene);
                atmo.ApplyImmediate(CricketArena.Stadium.CricketWeatherPreset.NightFloodlit);
                RenderSceneViews(outDir, prefix + "_night", scene);
                atmo.ApplyImmediate(CricketArena.Stadium.CricketWeatherPreset.ClearAfternoon);
            }
        }

        public static void RenderSceneViews(string outDir, string prefix, Scene scene)
        {
            Directory.CreateDirectory(outDir);
            GameObject camObj = new GameObject("AuditPreviewCamera");
            Camera cam = camObj.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.Skybox;
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 500f;
            cam.allowHDR = true;

            var urpData = camObj.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
            urpData.renderPostProcessing = true;

            try
            {
                CaptureView(cam, outDir, $"{prefix}_wide_stadium.png", new Vector3(-55f, 26f, -18f), new Vector3(0f, 1.5f, 0f), 48f, 1280, 720);
                CaptureView(cam, outDir, $"{prefix}_batting_cam.png", new Vector3(0.15f, 2.2f, 13.4f), new Vector3(0f, 0.85f, -5f), 50f, 1280, 720);
                CaptureView(cam, outDir, $"{prefix}_broadcast_cam.png", new Vector3(5.4f, 4.4f, -17.6f), new Vector3(0f, 1.0f, 4.5f), 42f, 1280, 720);

                Transform batter = GameObject.Find("Batter Placeholder")?.transform;
                if (batter != null)
                {
                    Vector3 bp = batter.position;
                    CaptureView(cam, outDir, $"{prefix}_batter_closeup.png", bp + new Vector3(-1.35f, 0.35f, -1.65f), bp + new Vector3(0f, 0.10f, 0f), 38f, 1024, 768);
                }

                Transform bowler = GameObject.Find("Bowler Placeholder")?.transform;
                if (bowler != null)
                {
                    Vector3 bw = bowler.position;
                    CaptureView(cam, outDir, $"{prefix}_bowler_closeup.png", bw + new Vector3(1.1f, 0.35f, 1.6f), bw + new Vector3(0f, 0.15f, 0f), 38f, 1024, 768);
                }

                // Pitch & stumps close-up
                CaptureView(cam, outDir, $"{prefix}_pitch_stumps.png", new Vector3(1.2f, 1.15f, 7.2f), new Vector3(0f, 0.3f, 10.06f), 42f, 1024, 768);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(camObj);
            }
        }

        private static void CaptureView(Camera cam, string dir, string fileName, Vector3 pos, Vector3 lookAt, float fov, int w, int h)
        {
            cam.transform.position = pos;
            cam.transform.LookAt(lookAt);
            cam.fieldOfView = fov;

            RenderTexture rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
            rt.antiAliasing = 4;
            cam.targetTexture = rt;
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);

            RenderTexture prev = RenderTexture.active;
            try
            {
                cam.Render();
                RenderTexture.active = rt;
                tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                tex.Apply();
                byte[] png = tex.EncodeToPNG();
                File.WriteAllBytes(Path.Combine(dir, fileName), png);
            }
            finally
            {
                RenderTexture.active = prev;
                cam.targetTexture = null;
                rt.Release();
                UnityEngine.Object.DestroyImmediate(rt);
                UnityEngine.Object.DestroyImmediate(tex);
            }
        }

        private static void AuditMaterials(StringBuilder report)
        {
            report.AppendLine("--- MATERIALS & SHADERS ---");
            string[] guids = AssetDatabase.FindAssets("t:Material", new[] { "Assets" });
            int brokenCount = 0;
            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (mat == null)
                {
                    report.AppendLine($"  [NULL MAT] {path}");
                    brokenCount++;
                    continue;
                }
                if (mat.shader == null || mat.shader.name == "Hidden/InternalErrorShader")
                {
                    report.AppendLine($"  [BROKEN SHADER] {path} -> {(mat.shader != null ? mat.shader.name : "null")}");
                    brokenCount++;
                    continue;
                }
                string texInfo = mat.HasProperty("_BaseMap") && mat.GetTexture("_BaseMap") != null
                    ? mat.GetTexture("_BaseMap").name
                    : (mat.mainTexture != null ? mat.mainTexture.name : "none");
                string normInfo = mat.HasProperty("_BumpMap") && mat.GetTexture("_BumpMap") != null
                    ? mat.GetTexture("_BumpMap").name
                    : "none";
                float smooth = mat.HasProperty("_Smoothness") ? mat.GetFloat("_Smoothness") : -1f;
                float metal = mat.HasProperty("_Metallic") ? mat.GetFloat("_Metallic") : -1f;
                report.AppendLine($"  {path} | shader={mat.shader.name} | baseMap={texInfo} | norm={normInfo} | smooth={smooth:F2} | metal={metal:F2}");
            }
            report.AppendLine($"Total Materials: {guids.Length}, Broken: {brokenCount}");
            report.AppendLine();
        }

        private static void AuditCharacters(StringBuilder report)
        {
            report.AppendLine("--- CHARACTER FBX & PREFABS ---");
            foreach (string fbxPath in CharacterFbxPaths)
            {
                GameObject asset = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
                if (asset == null)
                {
                    report.AppendLine($"  [MISSING FBX] {fbxPath}");
                    continue;
                }

                Animator anim = asset.GetComponentInChildren<Animator>(true);
                bool humanValid = anim != null && anim.avatar != null && anim.avatar.isValid && anim.avatar.isHuman;
                report.AppendLine($"  FBX: {fbxPath} | HumanoidValid={humanValid}");

                foreach (SkinnedMeshRenderer smr in asset.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    Mesh m = smr.sharedMesh;
                    int verts = m != null ? m.vertexCount : 0;
                    int tris = m != null ? m.triangles.Length / 3 : 0;
                    int blends = m != null ? m.blendShapeCount : 0;
                    var matList = new List<string>();
                    foreach (Material mat in smr.sharedMaterials)
                    {
                        if (mat == null) { matList.Add("NULL"); continue; }
                        string bm = mat.HasProperty("_BaseMap") && mat.GetTexture("_BaseMap") != null ? mat.GetTexture("_BaseMap").name : "none";
                        string nm = mat.HasProperty("_BumpMap") && mat.GetTexture("_BumpMap") != null ? mat.GetTexture("_BumpMap").name : "none";
                        matList.Add($"{mat.name}(base:{bm},norm:{nm})");
                    }
                    report.AppendLine($"    SMR '{smr.name}' verts={verts} tris={tris} blends={blends} bounds={m?.bounds} mats=[{string.Join(", ", matList)}]");
                    if (blends > 0)
                    {
                        var bsNames = new List<string>();
                        for (int b = 0; b < Mathf.Min(blends, 20); b++) bsNames.Add(m.GetBlendShapeName(b));
                        report.AppendLine($"      BlendShapes: {string.Join(", ", bsNames)}");
                    }
                }
                foreach (MeshFilter mf in asset.GetComponentsInChildren<MeshFilter>(true))
                {
                    Mesh m = mf.sharedMesh;
                    int verts = m != null ? m.vertexCount : 0;
                    report.AppendLine($"    MF '{mf.name}' verts={verts}");
                }
            }
            report.AppendLine();
        }

        private static void AuditScene(string scenePath, StringBuilder report)
        {
            report.AppendLine($"--- SCENE: {scenePath} ---");
            Scene scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            int missingScripts = 0;
            int nullMaterials = 0;
            int errorShaders = 0;
            int nullMeshes = 0;
            int totalRenderers = 0;

            foreach (GameObject root in scene.GetRootGameObjects())
            {
                report.AppendLine($"  Root: {root.name} active={root.activeSelf} pos={root.transform.position}");
                foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                {
                    int ms = GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject);
                    if (ms > 0)
                    {
                        missingScripts += ms;
                        report.AppendLine($"    [MISSING SCRIPT x{ms}] {GetPath(t)}");
                    }

                    Renderer r = t.GetComponent<Renderer>();
                    if (r != null)
                    {
                        totalRenderers++;
                        foreach (Material mat in r.sharedMaterials)
                        {
                            if (mat == null)
                            {
                                nullMaterials++;
                                report.AppendLine($"    [NULL MATERIAL] {GetPath(t)}");
                            }
                            else if (mat.shader == null || mat.shader.name == "Hidden/InternalErrorShader")
                            {
                                errorShaders++;
                                report.AppendLine($"    [SHADER ERROR] {GetPath(t)} mat={mat.name}");
                            }
                        }
                    }

                    MeshFilter mf = t.GetComponent<MeshFilter>();
                    if (mf != null && mf.sharedMesh == null)
                    {
                        nullMeshes++;
                        report.AppendLine($"    [NULL MESH] {GetPath(t)}");
                    }
                    SkinnedMeshRenderer smr = t.GetComponent<SkinnedMeshRenderer>();
                    if (smr != null && smr.sharedMesh == null)
                    {
                        nullMeshes++;
                        report.AppendLine($"    [NULL SKINNED MESH] {GetPath(t)}");
                    }
                }
            }

            Light[] lights = UnityEngine.Object.FindObjectsByType<Light>(FindObjectsSortMode.None);
            foreach (Light l in lights)
            {
                report.AppendLine($"  Light '{l.name}' type={l.type} enabled={l.enabled} intensity={l.intensity} shadows={l.shadows} color={l.color} rot={l.transform.eulerAngles}");
            }

            Camera[] cams = UnityEngine.Object.FindObjectsByType<Camera>(FindObjectsSortMode.None);
            foreach (Camera c in cams)
            {
                report.AppendLine($"  Camera '{c.name}' enabled={c.enabled} fov={c.fieldOfView} clear={c.clearFlags} pos={c.transform.position}");
            }

            Volume[] vols = UnityEngine.Object.FindObjectsByType<Volume>(FindObjectsSortMode.None);
            foreach (Volume v in vols)
            {
                report.AppendLine($"  Volume '{v.name}' isGlobal={v.isGlobal} profile={(v.sharedProfile != null ? v.sharedProfile.name : "null")}");
            }

            report.AppendLine($"  Summary: renderers={totalRenderers}, missingScripts={missingScripts}, nullMats={nullMaterials}, errorShaders={errorShaders}, nullMeshes={nullMeshes}");
            report.AppendLine();
        }

        public static void InspectCharacterTopology()
        {
            var sb = new System.Text.StringBuilder(2048);
            foreach (string fbxPath in CharacterFbxPaths)
            {
                GameObject asset = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
                if (asset == null) continue;
                sb.AppendLine($"=== {fbxPath} ===");
                Animator anim = asset.GetComponentInChildren<Animator>(true);
                if (anim != null && anim.isHuman)
                {
                    foreach (HumanBodyBones hb in new[] { HumanBodyBones.Head, HumanBodyBones.LeftEye, HumanBodyBones.RightEye, HumanBodyBones.Jaw, HumanBodyBones.LeftHand, HumanBodyBones.RightHand, HumanBodyBones.RightIndexProximal })
                    {
                        Transform bt = anim.GetBoneTransform(hb);
                        sb.AppendLine($"  Bone {hb}: {(bt != null ? $"{bt.name} pos={bt.position}" : "NONE")}");
                    }
                }
                foreach (SkinnedMeshRenderer smr in asset.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    Mesh m = smr.sharedMesh;
                    if (m == null) continue;
                    Vector2[] uvs = m.uv;
                    Material[] mats = smr.sharedMaterials;
                    for (int sub = 0; sub < m.subMeshCount && sub < mats.Length; sub++)
                    {
                        int[] indices = m.GetTriangles(sub);
                        Vector2 min = new Vector2(float.MaxValue, float.MaxValue);
                        Vector2 max = new Vector2(float.MinValue, float.MinValue);
                        foreach (int idx in indices)
                        {
                            if (idx >= uvs.Length) continue;
                            Vector2 uv = uvs[idx];
                            if (uv.x < min.x) min.x = uv.x;
                            if (uv.y < min.y) min.y = uv.y;
                            if (uv.x > max.x) max.x = uv.x;
                            if (uv.y > max.y) max.y = uv.y;
                        }
                        string mName = mats[sub] != null ? mats[sub].name : "NULL";
                        string shaderName = mats[sub] != null && mats[sub].shader != null ? mats[sub].shader.name : "NULL";
                        sb.AppendLine($"  Sub[{sub}] '{mName}' tris={indices.Length / 3} uv=[{min.x:F3},{min.y:F3}]..[{max.x:F3},{max.y:F3}] shader={shaderName}");

                        if (mName.Equals("Eyes", StringComparison.OrdinalIgnoreCase) && asset.name.Contains("Ayaan"))
                        {
                            Vector3[] vs = m.vertices;
                            var unique = new HashSet<int>(indices);
                            int sampleCount = 0;
                            Vector3 minP = Vector3.one * 999f, maxP = Vector3.one * -999f;
                            foreach (int vi in unique)
                            {
                                minP = Vector3.Min(minP, vs[vi]);
                                maxP = Vector3.Max(maxP, vs[vi]);
                            }
                            sb.AppendLine($"    Eyes MeshBounds local min={minP} max={maxP} totalVerts={unique.Count}");
                            // Print a few sample triangles/verts near maxZ and center of each eye
                            foreach (int vi in unique)
                            {
                                if (sampleCount++ % 25 == 0)
                                    sb.AppendLine($"      v[{vi}] p=({vs[vi].x:F4},{vs[vi].y:F4},{vs[vi].z:F4}) uv=({uvs[vi].x:F3},{uvs[vi].y:F3})");
                            }
                        }
                    }
                }
            }
            Scene scene = EditorSceneManager.OpenScene("Assets/CricketArena/Scenes/CricketPrototypeStadium.unity", OpenSceneMode.Single);
            _ = scene;
            foreach (string goName in new[] { "Batter Placeholder", "Bowler Placeholder" })
            {
                GameObject go = GameObject.Find(goName);
                if (go == null) continue;
                sb.AppendLine($"=== SCENE {goName} pos={go.transform.position} rot={go.transform.eulerAngles} scale={go.transform.localScale} ===");
                foreach (Renderer ren in go.GetComponentsInChildren<Renderer>(true))
                {
                    if (!ren.enabled || !ren.gameObject.activeInHierarchy) continue;
                    sb.AppendLine($"  ACTIVE RENDERER '{GetPath(ren.transform)}' type={ren.GetType().Name} bounds={ren.bounds} mats={ren.sharedMaterials.Length}");
                }
                foreach (SkinnedMeshRenderer smr in go.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    sb.AppendLine($"  SceneSMR '{smr.name}' verts={smr.sharedMesh?.vertexCount} tangents={smr.sharedMesh?.tangents?.Length} vColors={smr.sharedMesh?.colors?.Length}");
                    Material[] ms = smr.sharedMaterials;
                    Mesh mScene = smr.sharedMesh;
                    Vector3[] sv = mScene != null ? mScene.vertices : Array.Empty<Vector3>();
                    var mpb = new MaterialPropertyBlock();
                    for (int s = 0; s < ms.Length; s++)
                    {
                        Material mat = ms[s];
                        string bc = mat != null && mat.HasProperty("_BaseColor") ? mat.GetColor("_BaseColor").ToString() : "n/a";
                        string bm = mat != null && mat.HasProperty("_BaseMap") && mat.GetTexture("_BaseMap") != null ? mat.GetTexture("_BaseMap").name : "none";
                        smr.GetPropertyBlock(mpb, s);
                        string mpbInfo = mpb.isEmpty ? "empty" : $"_BaseColor={mpb.GetColor("_BaseColor")} _Color={mpb.GetColor("_Color")} _Smooth={mpb.GetFloat("_Smoothness"):F2}";
                        Bounds subB = new Bounds();
                        if (mScene != null && s < mScene.subMeshCount)
                        {
                            int[] st = mScene.GetTriangles(s);
                            for (int ti = 0; ti < st.Length; ti++)
                            {
                                Vector3 vp = sv[st[ti]];
                                if (ti == 0) subB = new Bounds(vp, Vector3.zero);
                                else subB.Encapsulate(vp);
                            }
                        }
                        sb.AppendLine($"    Mat[{s}] '{mat?.name}' shader='{mat?.shader?.name}' _BaseColor={bc} _BaseMap={bm} MPB=({mpbInfo}) subBounds={subB.min:F2}..{subB.max:F2}");
                    }
                    if (mScene != null && mScene.subMeshCount > 0)
                    {
                        int forearmSkinVerts = 0;
                        int[] skinTris = mScene.GetTriangles(0);
                        foreach (int vi in new HashSet<int>(skinTris))
                        {
                            Vector3 vp = sv[vi];
                            if (Mathf.Abs(vp.x) >= 0.32f && Mathf.Abs(vp.x) <= 0.43f && vp.y >= 1.07f && vp.y <= 1.21f)
                                forearmSkinVerts++;
                        }
                        sb.AppendLine($"    SkinVertsUnderArmGuardRange(|x| 0.32..0.43, y 1.07..1.21) = {forearmSkinVerts}");
                    }
                }
                foreach (Transform c in go.GetComponentsInChildren<Transform>(true))
                {
                    if (c.name.Contains("Guard") || c.name.Contains("Bone") || c.name.Contains("mixamo")) continue;
                    if (c == go.transform || c.GetComponent<Renderer>() != null || c.name.Contains("Root") || c.name.Contains("Socket") || c.name.Contains("Point") || c.name.Contains("Bat"))
                        sb.AppendLine($"  {GetPath(c)} localPos={c.localPosition} localRot={c.localEulerAngles} active={c.gameObject.activeSelf}");
                }
            }
            string outPath = Environment.GetEnvironmentVariable("CRICKET_TOPO_OUT");
            if (string.IsNullOrEmpty(outPath))
                outPath = Path.Combine(Application.dataPath, "..", "Logs", "char_topology.txt");
            Directory.CreateDirectory(Path.GetDirectoryName(outPath));
            File.WriteAllText(outPath, sb.ToString());
            Debug.Log("[CricketGraphicsAudit] Character topology dumped to " + outPath);
        }

        private static string GetPath(Transform t)
        {
            var sb = new StringBuilder(t.name);
            while (t.parent != null)
            {
                t = t.parent;
                sb.Insert(0, t.name + "/");
            }
            return sb.ToString();
        }
    }
}
