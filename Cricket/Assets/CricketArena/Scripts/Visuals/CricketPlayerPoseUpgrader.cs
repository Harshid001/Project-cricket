using System;
using System.Collections.Generic;
using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace CricketArena.Visuals
{
    public enum CricketVisualPoseRole
    {
        Auto = 0,
        Batter = 1,
        Bowler = 2,
        Fielder = 3,
        Wicketkeeper = 4
    }

    /// <summary>
    /// Ensures Humanoid character rigs keep their clean authored/FBX skeleton rest pose in EditMode
    /// and when entering PlayMode so CricketProceduralPlayer and FielderActor always cache accurate,
    /// ground-planted rest bones without EditMode preview drift or RenderPipeline callback exceptions.
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(-50)]
    public sealed class CricketPlayerPoseUpgrader : MonoBehaviour
    {
        [SerializeField] private CricketVisualPoseRole poseRole = CricketVisualPoseRole.Auto;
#pragma warning disable CS0414
        [SerializeField, Range(0f, 0.08f)] private float breathingAmplitude = 0.025f;
#pragma warning restore CS0414

        private static bool IsCleanRestBone(string boneName)
        {
            switch (boneName)
            {
                case "Hips":
                case "Spine":
                case "Spine1":
                case "Spine2":
                case "Neck":
                case "Head":
                case "LeftUpLeg":
                case "LeftLeg":
                case "LeftFoot":
                case "LeftToeBase":
                case "RightUpLeg":
                case "RightLeg":
                case "RightFoot":
                case "RightToeBase":
                    return true;
                default:
                    return false;
            }
        }

#if UNITY_EDITOR
        [InitializeOnLoadMethod]
        private static void ScheduleEditModeRestCleanup()
        {
            EditorApplication.delayCall -= CleanAllSceneSkeletonsInEditMode;
            EditorApplication.delayCall += CleanAllSceneSkeletonsInEditMode;
        }

        private static void CleanAllSceneSkeletonsInEditMode()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            CricketPlayerPoseUpgrader[] upgraders = FindObjectsByType<CricketPlayerPoseUpgrader>(FindObjectsInactive.Include);
            for (int i = 0; i < upgraders.Length; i++)
            {
                if (upgraders[i] != null)
                    upgraders[i].RestoreCleanSkeletonBaseline();
            }
        }
#endif

        private void Awake()
        {
            RestoreCleanSkeletonBaseline();
        }

        private void OnEnable()
        {
            if (!Application.isPlaying)
                RestoreCleanSkeletonBaseline();
        }

        /// <summary>
        /// Restores torso/pelvis/leg transforms from the Avatar's immutable FBX SkeletonBone table
        /// so no stale EditMode preview transforms remain in memory when PlayMode starts.
        /// </summary>
        public void RestoreCleanSkeletonBaseline()
        {
            Animator animator = GetComponentInChildren<Animator>(true);
            if (animator == null || !animator.isHuman || animator.avatar == null || !animator.avatar.isValid)
                return;

            SkeletonBone[] skeleton = animator.avatar.humanDescription.skeleton;
            if (skeleton == null || skeleton.Length == 0)
                return;

            var byName = new Dictionary<string, Transform>(StringComparer.Ordinal);
            CollectTransforms(animator.transform, byName);

            for (int i = 0; i < skeleton.Length; i++)
            {
                SkeletonBone sb = skeleton[i];
                if (!IsCleanRestBone(sb.name))
                    continue;

                if (byName.TryGetValue(sb.name, out Transform bone) && bone != null)
                {
                    bone.localPosition = sb.position;
                    bone.localRotation = sb.rotation;
                    bone.localScale = sb.scale;
                }
            }

            // If an earlier EditMode preview moved BatGripSocket to preview offset (0.01, 0.03, 0.04),
            // restore the authored batter socket alignment.
            Transform rHand = animator.GetBoneTransform(HumanBodyBones.RightHand);
            if (rHand != null)
            {
                Transform socket = rHand.Find("BatGripSocket");
                if (socket != null && (socket.localPosition - new Vector3(0.01f, 0.03f, 0.04f)).sqrMagnitude < 1e-6f)
                {
                    socket.localPosition = new Vector3(-0.01f, 0.04f, 0.06f);
                    socket.localRotation = new Quaternion(0.5720992f, 0.46163535f, 0.32891184f, 0.5928004f);
                }
            }
        }

        private static void CollectTransforms(Transform root, Dictionary<string, Transform> map)
        {
            if (root == null) return;
            if (!map.ContainsKey(root.name))
                map.Add(root.name, root);
            for (int i = 0; i < root.childCount; i++)
                CollectTransforms(root.GetChild(i), map);
        }
    }
}
