#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Debug = UnityEngine.Debug;

namespace CricketGame.Animation.Editor
{
    /// <summary>
    /// Converts the transform-path animation pack clips (Assets/CricketAnimation/Animations, authored
    /// on a MakeHuman-style skeleton) into rig-compatible Generic clips for the imported player FBX
    /// skeletons (Assets/_Cricket/Art/Characters/Players/*.fbx, rooted at Armature/ and resting in an
    /// A-pose) at Assets/_Cricket/CricketAnimation/ConvertedClips/&lt;Category&gt;/&lt;name&gt;.anim.
    ///
    /// The source clips store local Euler rotations in a T-pose world frame (with the arm joints' Z
    /// channel mirrored relative to the imported rigs) plus a rough Hips height. Because the imported
    /// rigs rest in an A-pose with non-identity bone rest rotations, copying those Eulers verbatim
    /// produces folded/sunk poses. Each source frame is therefore retargeted:
    ///   1. compose the source joint rotations down the target hierarchy into world-space deltas,
    ///   2. re-apply each delta on top of the rig's T-pose world orientation (derived from the rest
    ///      pose by lifting both arm chains horizontally),
    ///   3. solve absolute local rotations from the resulting world orientations,
    ///   4. keep the feet flat: each sole takes the rest foot world orientation turned by the hips'
    ///      yaw, then the foot local rotation is re-solved against the animated shin,
    ///   5. write Hips XZ travel from the source clip and derive Hips height by grounding the live
    ///      skinned geometry: the pose is applied to a preview instance and every skinned vertex is
    ///      evaluated with its bone skin matrices so the lowest vertex sits exactly on y = 0.
    ///
    /// Curves are written as absolute m_LocalRotation.x/y/z/w (+ Hips m_LocalPosition). At runtime
    /// the imported players are driven as Generic (avatar-detached) Animators, so the existing
    /// retargeted controllers, parameters and transitions play these clips directly on the bones.
    /// Existing clip assets are updated in place (their GUIDs are preserved, keeping every
    /// controller reference intact). Looping flags are set per category so idle/stance/locomotion
    /// cycles loop.
    /// </summary>
    public static class ClipConverter
    {
        private const string SourceRoot = "Assets/CricketAnimation/Animations";
        private const string OutputRoot = "Assets/_Cricket/CricketAnimation/ConvertedClips";
        private const string ReferenceModelPath = "Assets/_Cricket/Art/Characters/Players/Ayaan_Roy.fbx";

        private const string HipsPath = "Armature/Hips";
        private const string SpinePath = "Armature/Hips/Spine";
        private const string Spine1Path = "Armature/Hips/Spine/Spine1";
        private const string Spine2Path = "Armature/Hips/Spine/Spine1/Spine2";
        private const string NeckPath = "Armature/Hips/Spine/Spine1/Spine2/Neck";
        private const string HeadPath = "Armature/Hips/Spine/Spine1/Spine2/Neck/Head";
        private const string LeftShoulderPath = "Armature/Hips/Spine/Spine1/Spine2/LeftShoulder";
        private const string LeftArmPath = "Armature/Hips/Spine/Spine1/Spine2/LeftShoulder/LeftArm";
        private const string LeftForeArmPath = "Armature/Hips/Spine/Spine1/Spine2/LeftShoulder/LeftArm/LeftForeArm";
        private const string LeftHandPath = "Armature/Hips/Spine/Spine1/Spine2/LeftShoulder/LeftArm/LeftForeArm/LeftHand";
        private const string RightShoulderPath = "Armature/Hips/Spine/Spine1/Spine2/RightShoulder";
        private const string RightArmPath = "Armature/Hips/Spine/Spine1/Spine2/RightShoulder/RightArm";
        private const string RightForeArmPath = "Armature/Hips/Spine/Spine1/Spine2/RightShoulder/RightArm/RightForeArm";
        private const string RightHandPath = "Armature/Hips/Spine/Spine1/Spine2/RightShoulder/RightArm/RightForeArm/RightHand";
        private const string LeftUpLegPath = "Armature/Hips/LeftUpLeg";
        private const string LeftLegPath = "Armature/Hips/LeftUpLeg/LeftLeg";
        private const string LeftFootPath = "Armature/Hips/LeftUpLeg/LeftLeg/LeftFoot";
        private const string RightUpLegPath = "Armature/Hips/RightUpLeg";
        private const string RightLegPath = "Armature/Hips/RightUpLeg/RightLeg";
        private const string RightFootPath = "Armature/Hips/RightUpLeg/RightLeg/RightFoot";

        // Every bone that receives explicit curves in the converted clips. Writing the full chain
        // (including un-authored shoulders / neck) keeps each clip self-contained, so no pose can
        // leak between states during cross-fades.
        private static readonly string[] AnimatedPaths =
        {
            HipsPath, SpinePath, Spine1Path, Spine2Path, NeckPath, HeadPath,
            LeftShoulderPath, LeftArmPath, LeftForeArmPath, LeftHandPath,
            RightShoulderPath, RightArmPath, RightForeArmPath, RightHandPath,
            LeftUpLegPath, LeftLegPath, LeftFootPath, RightUpLegPath, RightLegPath, RightFootPath,
        };

        // Source arm Eulers are authored for a rig whose left arm extends along +X, mirrored on Z
        // relative to the imported rigs' T-pose frame (left arm along -X). Negating Z for the arm
        // joints maps "z = -78" (arms lowered to the sides) onto the imported skeleton correctly.
        private static readonly HashSet<string> MirroredArmBones = new HashSet<string>
        {
            LeftArmPath, LeftForeArmPath, LeftHandPath,
            RightArmPath, RightForeArmPath, RightHandPath,
        };

        // Clips whose animation should loop (idle / locomotion / stance cycles).
        private static readonly HashSet<string> Looping = new HashSet<string>
        {
            // Idle
            "Idle_Breathing","Idle_FootAdjustments","Idle_HeadTracking","Idle_Jogging","Idle_Listening",
            "Idle_LookingAround","Idle_Reacting","Idle_Sitting","Idle_SmallHandMoves","Idle_Standing",
            "Idle_StandingUp","Idle_Stopping","Idle_Talking","Idle_Turning","Idle_Walking","Idle_WeightShifting",
            // Batting stances (loop until a shot is played)
            "Bat_Stance_Aggressive_LH","Bat_Stance_Aggressive_RH","Bat_Stance_BatTapping_LH","Bat_Stance_BatTapping_RH",
            "Bat_Stance_Closed_LH","Bat_Stance_Closed_RH","Bat_Stance_Defensive_LH","Bat_Stance_Defensive_RH",
            "Bat_Stance_EyeTracking_LH","Bat_Stance_EyeTracking_RH","Bat_Stance_FootAdjust_LH","Bat_Stance_FootAdjust_RH",
            "Bat_Stance_GuardTaking_LH","Bat_Stance_GuardTaking_RH","Bat_Stance_HeadMovement_LH","Bat_Stance_HeadMovement_RH",
            "Bat_Stance_HighBacklift_LH","Bat_Stance_HighBacklift_RH","Bat_Stance_LowBacklift_LH","Bat_Stance_LowBacklift_RH",
            "Bat_Stance_NervousIdle_LH","Bat_Stance_NervousIdle_RH","Bat_Stance_Normal_LH","Bat_Stance_Normal_RH",
            "Bat_Stance_Open_LH","Bat_Stance_Open_RH","Bat_Stance_ReadyPos_LH","Bat_Stance_ReadyPos_RH",
            // Running cycles
            "Run_Normal","Run_FastSprint","Run_QuickSingle","Run_CarryingBat","Run_DoubleRun","Run_TripleRun",
            // Fielding movement cycles
            "Field_IdleStance","Field_AlertPosition","Field_MoveForward","Field_MoveBackward","Field_SidewaysShuffle",
            "Field_SmallSideSteps","Field_SprintForward","Field_SprintBackward","Field_SprintLeft","Field_SprintRight",
            // Wicketkeeping crouches
            "WK_NormalCrouch","WK_ReadyStance","WK_DeepCrouch",
            // Bowler idle
            "Bowl_Fast_Idle",
        };

        [MenuItem("Tools/Cricket Animation/Convert Animation Clips to Custom Rigs")]
        public static void ConvertAllClips()
        {
            if (!AssetDatabase.IsValidFolder(SourceRoot))
            {
                Debug.LogError("[ClipConverter] Source animation root not found: " + SourceRoot);
                return;
            }

            EnsureFolder(OutputRoot);

            var stopwatch = Stopwatch.StartNew();
            Scene previewScene = default(Scene);
            GameObject instance = null;
            int converted = 0;
            int skipped = 0;
            float worstResidual = 0f;

            try
            {
                RigContext rig = CreateRigContext(out previewScene, out instance);
                if (rig == null)
                {
                    Debug.LogError("[ClipConverter] Could not instantiate the reference player rig: " + ReferenceModelPath);
                    return;
                }

                var categories = Directory.GetDirectories(SourceRoot, "*", SearchOption.TopDirectoryOnly);
                Array.Sort(categories, StringComparer.Ordinal);

                foreach (var categoryDir in categories)
                {
                    string category = Path.GetFileName(categoryDir);
                    string outCategory = OutputRoot + "/" + category;
                    EnsureFolder(outCategory);

                    var files = Directory.GetFiles(categoryDir, "*.anim", SearchOption.TopDirectoryOnly);
                    Array.Sort(files, StringComparer.Ordinal);
                    foreach (var file in files)
                    {
                        string name = Path.GetFileNameWithoutExtension(file);
                        string assetPath = file.Replace('\\', '/');
                        var source = AssetDatabase.LoadAssetAtPath<AnimationClip>(assetPath);
                        if (source == null)
                        {
                            Debug.LogWarning("[ClipConverter] Could not load clip: " + assetPath);
                            skipped++;
                            continue;
                        }

                        var result = ConvertClip(rig, source, name, out float residual);
                        if (result == null)
                        {
                            skipped++;
                            continue;
                        }
                        if (residual > worstResidual) worstResidual = residual;
                        WriteClipAsset(result, name, outCategory + "/" + name + ".anim");
                        converted++;
                    }
                }
            }
            catch (Exception e)
            {
                Debug.LogError("[ClipConverter] Conversion failed: " + e);
            }
            finally
            {
                if (instance != null) UnityEngine.Object.DestroyImmediate(instance);
                if (previewScene.IsValid()) EditorSceneManager.ClosePreviewScene(previewScene);
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            stopwatch.Stop();
            Debug.Log($"[ClipConverter] Conversion complete: {converted} clips converted, {skipped} skipped into {OutputRoot} " +
                      $"in {stopwatch.Elapsed.TotalSeconds:F1}s (worst grounding residual {worstResidual * 1000f:F2} mm)");
        }

        // ---------------------------------------------------------------------------------------------
        // Rig context: rest pose, T-pose world orientations and skinned-geometry grounding on a
        // preview instance of the reference player prefab.
        // ---------------------------------------------------------------------------------------------
        private sealed class RigContext
        {
            public Transform root;
            public readonly Dictionary<string, Transform> byPath = new Dictionary<string, Transform>();
            public readonly Dictionary<Transform, string> pathOf = new Dictionary<Transform, string>();
            public readonly List<Transform> skeletonOrder = new List<Transform>();
            public readonly Dictionary<string, Quaternion> restLocalRot = new Dictionary<string, Quaternion>();
            public readonly Dictionary<string, Quaternion> restWorldRot = new Dictionary<string, Quaternion>();
            public readonly Dictionary<string, Vector3> restLocalPos = new Dictionary<string, Vector3>();
            public readonly Dictionary<string, Quaternion> tposeWorldRot = new Dictionary<string, Quaternion>();

            public Transform hips;
            public Vector3[] vertices;
            public BoneWeight[] weights;
            public Matrix4x4[] bindposes;
            public Transform[] bones;
            public Vector4[] skinRows;

            public float MeasureLowestSkinnedY()
            {
                if (bones == null || bones.Length == 0 || vertices == null || vertices.Length == 0) return float.MaxValue;
                int boneCount = Mathf.Min(bones.Length, bindposes.Length);
                for (int i = 0; i < boneCount; i++)
                {
                    Matrix4x4 m = bones[i].localToWorldMatrix * bindposes[i];
                    skinRows[i] = new Vector4(m.m10, m.m11, m.m12, m.m13);
                }

                float lowest = float.MaxValue;
                Vector3[] v = vertices;
                BoneWeight[] bw = weights;
                Vector4[] rows = skinRows;
                for (int i = 0; i < v.Length; i++)
                {
                    Vector3 p = v[i];
                    BoneWeight w = bw[i];
                    float y = 0f;
                    if (w.weight0 > 0f) { Vector4 r = rows[w.boneIndex0]; y += w.weight0 * (r.x * p.x + r.y * p.y + r.z * p.z + r.w); }
                    if (w.weight1 > 0f) { Vector4 r = rows[w.boneIndex1]; y += w.weight1 * (r.x * p.x + r.y * p.y + r.z * p.z + r.w); }
                    if (w.weight2 > 0f) { Vector4 r = rows[w.boneIndex2]; y += w.weight2 * (r.x * p.x + r.y * p.y + r.z * p.z + r.w); }
                    if (w.weight3 > 0f) { Vector4 r = rows[w.boneIndex3]; y += w.weight3 * (r.x * p.x + r.y * p.y + r.z * p.z + r.w); }
                    if (y < lowest) lowest = y;
                }
                return lowest;
            }
        }

        private static RigContext CreateRigContext(out Scene previewScene, out GameObject instance)
        {
            previewScene = EditorSceneManager.NewPreviewScene();
            instance = null;
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ReferenceModelPath);
            if (prefab == null)
            {
                EditorSceneManager.ClosePreviewScene(previewScene);
                previewScene = default(Scene);
                return null;
            }

            instance = PrefabUtility.InstantiatePrefab(prefab) as GameObject;
            if (instance == null)
            {
                EditorSceneManager.ClosePreviewScene(previewScene);
                previewScene = default(Scene);
                return null;
            }
            EditorSceneManager.MoveGameObjectToScene(instance, previewScene);

            var rig = new RigContext();
            rig.root = instance.transform;

            var all = new List<Transform>();
            foreach (var t in instance.GetComponentsInChildren<Transform>(true))
            {
                string p = t == rig.root ? string.Empty : AnimationUtility.CalculateTransformPath(t, rig.root);
                rig.byPath[p] = t;
                rig.pathOf[t] = p;
                all.Add(t);
            }
            all.Sort((a, b) => Depth(a).CompareTo(Depth(b)));

            foreach (var t in all)
            {
                string p = rig.pathOf[t];
                rig.restLocalRot[p] = t.localRotation;
                rig.restWorldRot[p] = t.rotation;
                rig.restLocalPos[p] = t.localPosition;
                if (p == "Armature" || p.StartsWith("Armature/", StringComparison.Ordinal))
                    rig.skeletonOrder.Add(t);
            }

            rig.hips = rig.byPath[HipsPath];

            // T-pose world orientation: the rest pose with both arm chains lifted horizontally.
            foreach (var kv in rig.restWorldRot) rig.tposeWorldRot[kv.Key] = kv.Value;
            Vector3 leftDir = (rig.byPath[LeftHandPath].position - rig.byPath[LeftArmPath].position).normalized;
            Vector3 rightDir = (rig.byPath[RightHandPath].position - rig.byPath[RightArmPath].position).normalized;
            Quaternion leftLift = Quaternion.FromToRotation(leftDir, Vector3.left);
            Quaternion rightLift = Quaternion.FromToRotation(rightDir, Vector3.right);
            foreach (var t in all)
            {
                string p = rig.pathOf[t];
                if (p.StartsWith(LeftArmPath, StringComparison.Ordinal))
                    rig.tposeWorldRot[p] = leftLift * rig.restWorldRot[p];
                else if (p.StartsWith(RightArmPath, StringComparison.Ordinal))
                    rig.tposeWorldRot[p] = rightLift * rig.restWorldRot[p];
            }

            var smr = instance.GetComponentInChildren<SkinnedMeshRenderer>(true);
            if (smr != null && smr.sharedMesh != null)
            {
                Mesh mesh = smr.sharedMesh;
                rig.vertices = mesh.vertices;
                rig.weights = mesh.boneWeights;
                rig.bindposes = mesh.bindposes;
                rig.bones = smr.bones;
                rig.skinRows = new Vector4[Mathf.Min(rig.bones.Length, rig.bindposes.Length)];
            }
            return rig;
        }

        private static int Depth(Transform t)
        {
            int depth = 0;
            while (t.parent != null) { depth++; t = t.parent; }
            return depth;
        }

        // ---------------------------------------------------------------------------------------------
        // Clip retargeting
        // ---------------------------------------------------------------------------------------------
        private sealed class ClipBuildResult
        {
            public AnimationClip clip;
        }

        private static ClipBuildResult ConvertClip(RigContext rig, AnimationClip source, string name, out float worstResidual)
        {
            worstResidual = 0f;
            EditorCurveBinding[] bindings = AnimationUtility.GetCurveBindings(source);
            if (bindings.Length == 0) return null;

            var eulerCurves = new Dictionary<string, AnimationCurve[]>();
            var hipsPositionCurves = new AnimationCurve[3];
            var timeSet = new SortedSet<float>();

            foreach (EditorCurveBinding binding in bindings)
            {
                var curve = AnimationUtility.GetEditorCurve(source, binding);
                if (curve == null || curve.length == 0) continue;
                foreach (Keyframe key in curve.keys) timeSet.Add(key.time);

                int dot = binding.propertyName.LastIndexOf('.');
                if (dot < 0) continue;
                string baseName = binding.propertyName.Substring(0, dot);
                string axis = binding.propertyName.Substring(dot + 1);
                int axisIndex = axis == "x" ? 0 : axis == "y" ? 1 : axis == "z" ? 2 : axis == "w" ? 3 : -1;
                if (axisIndex < 0 || axisIndex > 2) continue;

                string targetPath = RemapPath(binding.path);
                if (targetPath == null) continue;

                if (baseName == "localEulerAnglesRaw" && rig.byPath.ContainsKey(targetPath))
                {
                    if (!eulerCurves.TryGetValue(targetPath, out AnimationCurve[] channels))
                    {
                        channels = new AnimationCurve[3];
                        eulerCurves[targetPath] = channels;
                    }
                    channels[axisIndex] = curve;
                }
                else if (baseName == "m_LocalPosition" && targetPath == HipsPath)
                {
                    hipsPositionCurves[axisIndex] = curve;
                }
            }

            if (timeSet.Count == 0) return null;
            var times = new List<float>(timeSet);
            if (times.Count == 1) times.Add(times[0] + 1f / 30f);

            int keyCount = times.Count;
            var localRotationKeys = new Dictionary<string, Quaternion[]>();
            foreach (string path in AnimatedPaths) localRotationKeys[path] = new Quaternion[keyCount];
            var hipsPositionKeys = new Vector3[keyCount];

            Vector3 hipsRestLocal = rig.restLocalPos[HipsPath];
            float hipsTravelScale = hipsRestLocal.y; // source clips express Hips height with standing = 1.0 m
            var eulerAt = new Dictionary<string, Vector3>(eulerCurves.Count);
            var canonicalWorld = new Dictionary<string, Quaternion>();
            var worldOrientation = new Dictionary<string, Quaternion>();
            var localRotations = new Dictionary<string, Quaternion>();

            for (int k = 0; k < keyCount; k++)
            {
                float time = times[k];

                eulerAt.Clear();
                foreach (var kv in eulerCurves)
                {
                    AnimationCurve[] c = kv.Value;
                    eulerAt[kv.Key] = new Vector3(Evaluate(c[0], time), Evaluate(c[1], time), Evaluate(c[2], time));
                }

                // 1 + 2: canonical hierarchy deltas re-applied on the rig's T-pose world orientation.
                canonicalWorld.Clear();
                worldOrientation.Clear();
                localRotations.Clear();
                foreach (Transform t in rig.skeletonOrder)
                {
                    string p = rig.pathOf[t];
                    if (p == "Armature")
                    {
                        canonicalWorld[p] = Quaternion.identity;
                        worldOrientation[p] = rig.restWorldRot[p];
                        continue;
                    }
                    string parentPath = rig.pathOf[t.parent];
                    canonicalWorld.TryGetValue(parentPath, out Quaternion parentCanonical);

                    bool hasEuler = eulerAt.TryGetValue(p, out Vector3 euler);
                    Vector3 localEuler = hasEuler ? euler : Vector3.zero;
                    if (hasEuler && MirroredArmBones.Contains(p)) localEuler.z = -localEuler.z;
                    Quaternion localDelta = hasEuler ? Quaternion.Euler(localEuler) : Quaternion.identity;

                    Quaternion canonical = parentCanonical * localDelta;
                    canonicalWorld[p] = canonical;
                    worldOrientation[p] = canonical * rig.tposeWorldRot[p];
                }

                // 4: flat feet. Soles keep the rest foot world orientation, turned by the hips' yaw.
                Quaternion hipsCanonical = canonicalWorld[HipsPath];
                Vector3 hipsForward = hipsCanonical * Vector3.forward;
                float hipsYaw = Mathf.Atan2(hipsForward.x, hipsForward.z) * Mathf.Rad2Deg;
                Quaternion yawTurn = Quaternion.AngleAxis(hipsYaw, Vector3.up);
                Quaternion leftFootWorld = yawTurn * rig.restWorldRot[LeftFootPath];
                Quaternion rightFootWorld = yawTurn * rig.restWorldRot[RightFootPath];

                // 3: absolute local rotations from the world orientations.
                foreach (Transform t in rig.skeletonOrder)
                {
                    string p = rig.pathOf[t];
                    if (p == "Armature") continue;
                    string parentPath = rig.pathOf[t.parent];
                    Quaternion parentWorld = worldOrientation[parentPath];
                    Quaternion desiredWorld = worldOrientation[p];
                    if (p == LeftFootPath) desiredWorld = leftFootWorld;
                    else if (p == RightFootPath) desiredWorld = rightFootWorld;
                    localRotations[p] = Quaternion.Inverse(parentWorld) * desiredWorld;
                }

                foreach (string path in AnimatedPaths)
                {
                    if (localRotations.TryGetValue(path, out Quaternion local))
                        localRotationKeys[path][k] = local;
                    else
                        localRotationKeys[path][k] = rig.restLocalRot[path];
                }

                // 5: Hips travel (X/Z from the source clip, Y solved from skinned geometry).
                float sourceX = Evaluate(hipsPositionCurves[0], time);
                float sourceZ = Evaluate(hipsPositionCurves[2], time);
                Vector3 hipsLocal = hipsRestLocal + new Vector3(sourceX * hipsTravelScale, 0f, sourceZ * hipsTravelScale);

                foreach (Transform t in rig.skeletonOrder)
                {
                    string p = rig.pathOf[t];
                    if (p == "Armature") continue;
                    t.localRotation = localRotations[p];
                }
                rig.hips.localPosition = hipsLocal;

                float lowest = rig.MeasureLowestSkinnedY();
                if (lowest != float.MaxValue)
                {
                    Vector3 shift = rig.hips.parent.InverseTransformVector(new Vector3(0f, -lowest, 0f));
                    hipsLocal += shift;
                    rig.hips.localPosition = hipsLocal;

                    float residual = rig.MeasureLowestSkinnedY();
                    if (residual != float.MaxValue && Mathf.Abs(residual) > Mathf.Abs(worstResidual))
                        worstResidual = residual;
                }
                hipsPositionKeys[k] = hipsLocal;
            }

            // Write curves into a fresh clip (copied over the existing asset by WriteClipAsset).
            var clip = new AnimationClip
            {
                frameRate = Mathf.Max(1f, source.frameRate),
                wrapMode = WrapMode.ClampForever,
                legacy = false,
            };

            foreach (string path in AnimatedPaths)
            {
                Quaternion[] keys = localRotationKeys[path];
                for (int k = 1; k < keys.Length; k++)
                {
                    if (Quaternion.Dot(keys[k - 1], keys[k]) < 0f)
                        keys[k] = new Quaternion(-keys[k].x, -keys[k].y, -keys[k].z, -keys[k].w);
                }
                bool constant = true;
                for (int k = 1; k < keys.Length; k++)
                {
                    if (Quaternion.Dot(keys[0], keys[k]) < 0.9999995f) { constant = false; break; }
                }

                for (int c = 0; c < 4; c++)
                {
                    var curve = new AnimationCurve();
                    float first = Component(keys[0], c);
                    if (constant)
                    {
                        curve.AddKey(new Keyframe(times[0], first));
                        if (times.Count > 1) curve.AddKey(new Keyframe(times[times.Count - 1], first));
                    }
                    else
                    {
                        for (int k = 0; k < keys.Length; k++)
                            curve.AddKey(new Keyframe(times[k], Component(keys[k], c)));
                    }
                    AnimationUtility.SetEditorCurve(clip,
                        EditorCurveBinding.FloatCurve(path, typeof(Transform), "m_LocalRotation." + "xyzw"[c]), curve);
                }
            }

            string[] positionAxes = { "x", "y", "z" };
            for (int c = 0; c < 3; c++)
            {
                var curve = new AnimationCurve();
                float first = Component(hipsPositionKeys[0], c);
                bool constant = true;
                for (int k = 1; k < keyCount; k++)
                {
                    if (Mathf.Abs(Component(hipsPositionKeys[k], c) - first) > 1e-5f) { constant = false; break; }
                }
                if (constant)
                {
                    curve.AddKey(new Keyframe(times[0], first));
                    if (times.Count > 1) curve.AddKey(new Keyframe(times[times.Count - 1], first));
                }
                else
                {
                    for (int k = 0; k < keyCount; k++)
                        curve.AddKey(new Keyframe(times[k], Component(hipsPositionKeys[k], c)));
                }
                AnimationUtility.SetEditorCurve(clip,
                    EditorCurveBinding.FloatCurve(HipsPath, typeof(Transform), "m_LocalPosition." + positionAxes[c]), curve);
            }

            clip.EnsureQuaternionContinuity();

            bool loop = Looping.Contains(name);
            AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = loop;
            settings.loopBlend = loop;
            settings.loopBlendOrientation = loop;
            settings.loopBlendPositionY = loop;
            settings.loopBlendPositionXZ = loop;
            AnimationUtility.SetAnimationClipSettings(clip, settings);

            return new ClipBuildResult { clip = clip };
        }

        private static void WriteClipAsset(ClipBuildResult result, string name, string outPath)
        {
            AnimationClip asset = AssetDatabase.LoadAssetAtPath<AnimationClip>(outPath);
            bool created = false;
            if (asset == null)
            {
                asset = new AnimationClip();
                created = true;
            }
            else
            {
                // Clear every existing curve so the asset can be rewritten in place (GUID preserved).
                foreach (EditorCurveBinding old in AnimationUtility.GetCurveBindings(asset))
                    AnimationUtility.SetEditorCurve(asset, old, null);
                foreach (EditorCurveBinding old in AnimationUtility.GetObjectReferenceCurveBindings(asset))
                    AnimationUtility.SetObjectReferenceCurve(asset, old, null);
                AnimationUtility.SetAnimationEvents(asset, new AnimationEvent[0]);
            }

            asset.legacy = false;
            asset.wrapMode = WrapMode.ClampForever;
            asset.frameRate = Mathf.Max(1f, result.clip.frameRate);

            foreach (EditorCurveBinding binding in AnimationUtility.GetCurveBindings(result.clip))
                AnimationUtility.SetEditorCurve(asset, binding, AnimationUtility.GetEditorCurve(result.clip, binding));

            asset.EnsureQuaternionContinuity();

            AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(result.clip);
            AnimationUtility.SetAnimationClipSettings(asset, settings);

            if (created)
            {
                asset.name = name;
                AssetDatabase.CreateAsset(asset, outPath);
            }
            else
            {
                EditorUtility.SetDirty(asset);
            }
        }

        private static float Evaluate(AnimationCurve curve, float time)
        {
            return curve != null && curve.length > 0 ? curve.Evaluate(time) : 0f;
        }

        private static float Component(Quaternion q, int index)
        {
            switch (index)
            {
                case 0: return q.x;
                case 1: return q.y;
                case 2: return q.z;
                default: return q.w;
            }
        }

        private static float Component(Vector3 v, int index)
        {
            return index == 0 ? v.x : index == 1 ? v.y : v.z;
        }

        /// <summary>
        /// Maps a MakeHuman-style generic path from an animation pack clip onto the imported FBX
        /// hierarchy rooted at Armature/ (Spine1/Spine2/LeftArm/LeftForeArm/... bone names).
        /// Returns null for paths that don't belong to the animated skeleton.
        /// </summary>
        private static string RemapPath(string path)
        {
            if (string.IsNullOrEmpty(path)) return null;

            var parts = path.Split('/');
            var sb = new System.Text.StringBuilder("Armature");
            foreach (string part in parts)
            {
                string mapped;
                switch (part)
                {
                    case "Hips": mapped = "Hips"; break;
                    case "Spine": mapped = "Spine"; break;
                    case "Chest": mapped = "Spine1"; break;
                    case "UpperChest": mapped = "Spine2"; break;
                    case "Neck": mapped = "Neck"; break;
                    case "Head": mapped = "Head"; break;
                    case "LeftShoulder": mapped = "LeftShoulder"; break;
                    case "LeftUpperArm": mapped = "LeftArm"; break;
                    case "LeftLowerArm": mapped = "LeftForeArm"; break;
                    case "LeftHand": mapped = "LeftHand"; break;
                    case "RightShoulder": mapped = "RightShoulder"; break;
                    case "RightUpperArm": mapped = "RightArm"; break;
                    case "RightLowerArm": mapped = "RightForeArm"; break;
                    case "RightHand": mapped = "RightHand"; break;
                    case "LeftUpperLeg": mapped = "LeftUpLeg"; break;
                    case "LeftLowerLeg": mapped = "LeftLeg"; break;
                    case "LeftFoot": mapped = "LeftFoot"; break;
                    case "RightUpperLeg": mapped = "RightUpLeg"; break;
                    case "RightLowerLeg": mapped = "RightLeg"; break;
                    case "RightFoot": mapped = "RightFoot"; break;
                    default: mapped = part; break;
                }
                sb.Append('/');
                sb.Append(mapped);
            }
            return sb.ToString();
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            var parts = path.Split('/');
            string current = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = current + "/" + parts[i];
                if (!AssetDatabase.IsValidFolder(next)) AssetDatabase.CreateFolder(current, parts[i]);
                current = next;
            }
        }
    }
}
#endif
