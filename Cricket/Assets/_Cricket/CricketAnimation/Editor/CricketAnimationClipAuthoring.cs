#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace CricketGame.Animation.Editor
{
    /// <summary>
    /// Authors real Unity AnimationClip assets (.anim) by keyframing the bones of a
    /// reference Humanoid model. All three cricket player models share the same
    /// 65-bone MakeHuman rig, so bone paths are identical and clips authored on one
    /// model retarget to the others (Generic clips applied to same-skeleton Humanoid
    /// Avatars animate the mapped bones by path/name).
    ///
    /// Poses are authored as local-Euler angles per HumanBodyBones; the helper
    /// converts them to animation curves (m_LocalEulerAnglesRaw / m_LocalPosition).
    /// </summary>
    public static class CricketAnimationClipAuthoring
    {
        // Property names animated on each Transform bone.
        private const string PosX = "m_LocalPosition.x";
        private const string PosY = "m_LocalPosition.y";
        private const string PosZ = "m_LocalPosition.z";
        private const string RotX = "m_LocalEulerAnglesRaw.x";
        private const string RotY = "m_LocalEulerAnglesRaw.y";
        private const string RotZ = "m_LocalEulerAnglesRaw.z";

        /// <summary>A posed bone: HumanBodyBones + local Euler angles + optional local position.</summary>
        public struct BonePose
        {
            public HumanBodyBones bone;
            public Vector3 euler;
            public Vector3? position;
        }

        /// <summary>A keyframe within an animation: time (seconds) + the bones posed at that time.</summary>
        public struct PoseKeyframe
        {
            public float time;
            public IReadOnlyList<BonePose> poses;
        }

        /// <summary>Maps each animated HumanBodyBones to its transform path relative to the animator root.</summary>
        public static Dictionary<HumanBodyBones, string> GetBonePaths(Animator reference)
        {
            var map = new Dictionary<HumanBodyBones, string>();
            if (reference == null) return map;

            var root = reference.transform;
            foreach (HumanBodyBones bone in Enum.GetValues(typeof(HumanBodyBones)))
            {
                var t = reference.GetBoneTransform(bone);
                if (t == null) continue;
                string path = GetRelativePath(root, t);
                map[bone] = path;
            }
            return map;
        }

        private static string GetRelativePath(Transform root, Transform target)
        {
            var parts = new List<string>();
            var current = target;
            while (current != null && current != root)
            {
                parts.Add(current.name);
                current = current.parent;
            }
            if (current != root) return target.name; // not under root: use name only
            parts.Reverse();
            return string.Join("/", parts);
        }

        /// <summary>
        /// Builds and saves an AnimationClip. Bones not posed at a given keyframe keep
        /// their previous value (curves are built per-bone from the keyframes that pose
        /// them). Keyframe tangents are Auto for smooth interpolation.
        /// </summary>
        public static AnimationClip BuildClip(Animator reference, string clipName,
            List<PoseKeyframe> keyframes, bool loop = false, float frameRate = 30f,
            string saveFolder = "Assets/_Cricket/CricketAnimation/Animations/Idle")
        {
            if (reference == null)
                throw new ArgumentNullException(nameof(reference));
            if (keyframes == null || keyframes.Count == 0)
                throw new ArgumentException("Clip needs at least one keyframe", nameof(keyframes));

            var bonePaths = GetBonePaths(reference);
            var clip = new AnimationClip
            {
                name = clipName,
                legacy = false,
                wrapMode = loop ? WrapMode.Loop : WrapMode.ClampForever,
                frameRate = frameRate,
                localBounds = new Bounds(Vector3.zero, new Vector3(0.5f, 0.5f, 0.5f))
            };

            AnimationCurve EmptyCurve() => new AnimationCurve();

            // Collect per-bone, per-channel keyframes.
            var rotCurves = new Dictionary<string, AnimationCurve>(); // path + channel
            var posCurves = new Dictionary<string, AnimationCurve>();

            void EnsureRot(string path, string channel)
            {
                var key = path + "|" + channel;
                if (!rotCurves.ContainsKey(key)) rotCurves[key] = new AnimationCurve();
            }
            void EnsurePos(string path, string channel)
            {
                var key = path + "|" + channel;
                if (!posCurves.ContainsKey(key)) posCurves[key] = new AnimationCurve();
            }

            // Track last value per bone/channel so unpased bones hold their value.
            var lastRot = new Dictionary<string, float>(); // path|channel
            var lastPos = new Dictionary<string, float>();

            foreach (var kf in keyframes)
            {
                var posedBones = new HashSet<string>();
                foreach (var bp in kf.poses)
                {
                    if (!bonePaths.TryGetValue(bp.bone, out var path)) continue;
                    posedBones.Add(path);
                    Quaternion q = Quaternion.Euler(bp.euler);
                    SetRot(rotCurves, EnsureRot, path, kf.time, q.x, RotX, lastRot);
                    SetRot(rotCurves, EnsureRot, path, kf.time, q.y, RotY, lastRot);
                    SetRot(rotCurves, EnsureRot, path, kf.time, q.z, RotZ, lastRot);
                    if (bp.position.HasValue)
                    {
                        SetPos(posCurves, EnsurePos, path, kf.time, bp.position.Value.x, PosX, lastPos);
                        SetPos(posCurves, EnsurePos, path, kf.time, bp.position.Value.y, PosY, lastPos);
                        SetPos(posCurves, EnsurePos, path, kf.time, bp.position.Value.z, PosZ, lastPos);
                    }
                }
            }

            // Write curves to the clip.
            foreach (var kv in rotCurves)
            {
                var parts = kv.Key.Split('|');
                var binding = new EditorCurveBinding
                {
                    path = parts[0],
                    type = typeof(Transform),
                    propertyName = parts[1]
                };
                AnimationUtility.SetEditorCurve(clip, binding, kv.Value);
            }
            foreach (var kv in posCurves)
            {
                var parts = kv.Key.Split('|');
                var binding = new EditorCurveBinding
                {
                    path = parts[0],
                    type = typeof(Transform),
                    propertyName = parts[1]
                };
                AnimationUtility.SetEditorCurve(clip, binding, kv.Value);
            }

            // Make curves smooth: set all tangents to Auto.
            foreach (var binding in AnimationUtility.GetCurveBindings(clip))
            {
                var curve = AnimationUtility.GetEditorCurve(clip, binding);
                if (curve == null || curve.length < 2) continue;
                for (int i = 0; i < curve.length; i++)
                {
                    var key = curve.keys[i];
                    key.tangentMode = 0; // Auto
                    key.inTangent = float.NaN;
                    key.outTangent = float.NaN;
                    curve.MoveKey(i, key);
                }
                AnimationUtility.SetEditorCurve(clip, binding, curve);
            }

            SaveClip(clip, saveFolder);
            return clip;
        }

        private static void SetRot(Dictionary<string, AnimationCurve> curves,
            System.Action<string, string> ensure, string path, float time, float value,
            string channel, Dictionary<string, float> last)
        {
            var key = path + "|" + channel;
            ensure(path, channel);
            curves[key].AddKey(new Keyframe(time, value));
            last[key] = value;
        }

        private static void SetPos(Dictionary<string, AnimationCurve> curves,
            System.Action<string, string> ensure, string path, float time, float value,
            string channel, Dictionary<string, float> last)
        {
            var key = path + "|" + channel;
            ensure(path, channel);
            curves[key].AddKey(new Keyframe(time, value));
            last[key] = value;
        }

        private static void SaveClip(AnimationClip clip, string folder)
        {
            if (!AssetDatabase.IsValidFolder(folder))
            {
                System.IO.Directory.CreateDirectory(folder);
                AssetDatabase.Refresh();
            }
            string path = System.IO.Path.Combine(folder, clip.name + ".anim").Replace("\\", "/");
            var existing = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            if (existing != null)
                AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(clip, path);
            AssetDatabase.SaveAssets();
            Debug.Log($"[CricketAnimation] Saved clip: {path}");
        }
    }
}

#endif
