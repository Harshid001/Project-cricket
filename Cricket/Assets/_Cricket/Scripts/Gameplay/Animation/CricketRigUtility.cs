using UnityEngine;

namespace CricketGame.Gameplay.Animation
{
    /// <summary>
    /// Skeleton access helpers shared by the runtime animation and presentation layers.
    ///
    /// Imported player rigs are played back as Generic (transform-path) Animators at runtime: the
    /// converted clips address the rig's bones directly and the Humanoid avatar is detached (see
    /// CricketPlayerAppearanceApplier.PrepareForGenericAnimation). A Generic Animator cannot answer
    /// GetBoneTransform, so these helpers resolve HumanBodyBones through the rig's authored
    /// MakeHuman bone names whenever the animator is not an active Humanoid.
    /// </summary>
    public static class CricketRigUtility
    {
        /// <summary>True when <paramref name="animator"/> drives a usable character rig, either a
        /// valid Humanoid avatar or an imported skeleton (Hips bone under the Animator).</summary>
        public static bool HasUsableRig(Animator animator)
        {
            if (animator == null) return false;
            if (animator.isHuman && animator.avatar != null && animator.avatar.isValid) return true;
            return FindDeepChild(animator.transform, "Hips") != null;
        }

        /// <summary>Resolves a humanoid bone: through the avatar when the animator is Humanoid,
        /// otherwise (or as a fallback) by the rig's authored MakeHuman bone name.</summary>
        public static Transform GetBone(Animator animator, HumanBodyBones bone)
        {
            if (animator == null) return null;
            if (animator.isHuman && animator.avatar != null && animator.avatar.isValid)
            {
                Transform direct = animator.GetBoneTransform(bone);
                if (direct != null) return direct;
            }
            string boneName = BoneName(bone);
            return boneName != null ? FindDeepChild(animator.transform, boneName) : null;
        }

        public static Transform FindDeepChild(Transform root, string name)
        {
            if (root == null || string.IsNullOrEmpty(name)) return null;
            if (root.name == name) return root;
            for (int i = 0; i < root.childCount; i++)
            {
                Transform found = FindDeepChild(root.GetChild(i), name);
                if (found != null) return found;
            }
            return null;
        }

        /// <summary>Maps a HumanBodyBones value to the bone name used by the imported MakeHuman
        /// player skeletons (Armature/Hips/.../LeftArm, LeftForeArm, LeftHand, LeftUpLeg, ...).</summary>
        public static string BoneName(HumanBodyBones bone)
        {
            switch (bone)
            {
                case HumanBodyBones.Hips: return "Hips";
                case HumanBodyBones.Spine: return "Spine";
                case HumanBodyBones.Chest: return "Spine1";
                case HumanBodyBones.UpperChest: return "Spine2";
                case HumanBodyBones.Neck: return "Neck";
                case HumanBodyBones.Head: return "Head";
                case HumanBodyBones.Jaw: return "Jaw";
                case HumanBodyBones.LeftEye: return "LeftEye";
                case HumanBodyBones.RightEye: return "RightEye";
                case HumanBodyBones.LeftShoulder: return "LeftShoulder";
                case HumanBodyBones.RightShoulder: return "RightShoulder";
                case HumanBodyBones.LeftUpperArm: return "LeftArm";
                case HumanBodyBones.LeftLowerArm: return "LeftForeArm";
                case HumanBodyBones.LeftHand: return "LeftHand";
                case HumanBodyBones.RightUpperArm: return "RightArm";
                case HumanBodyBones.RightLowerArm: return "RightForeArm";
                case HumanBodyBones.RightHand: return "RightHand";
                case HumanBodyBones.LeftUpperLeg: return "LeftUpLeg";
                case HumanBodyBones.LeftLowerLeg: return "LeftLeg";
                case HumanBodyBones.LeftFoot: return "LeftFoot";
                case HumanBodyBones.LeftToes: return "LeftToeBase";
                case HumanBodyBones.RightUpperLeg: return "RightUpLeg";
                case HumanBodyBones.RightLowerLeg: return "RightLeg";
                case HumanBodyBones.RightFoot: return "RightFoot";
                case HumanBodyBones.RightToes: return "RightToeBase";
                case HumanBodyBones.LeftThumbProximal: return "LeftHandThumb1";
                case HumanBodyBones.LeftThumbIntermediate: return "LeftHandThumb2";
                case HumanBodyBones.LeftThumbDistal: return "LeftHandThumb3";
                case HumanBodyBones.LeftIndexProximal: return "LeftHandIndex1";
                case HumanBodyBones.LeftIndexIntermediate: return "LeftHandIndex2";
                case HumanBodyBones.LeftIndexDistal: return "LeftHandIndex3";
                case HumanBodyBones.LeftMiddleProximal: return "LeftHandMiddle1";
                case HumanBodyBones.LeftMiddleIntermediate: return "LeftHandMiddle2";
                case HumanBodyBones.LeftMiddleDistal: return "LeftHandMiddle3";
                case HumanBodyBones.LeftRingProximal: return "LeftHandRing1";
                case HumanBodyBones.LeftRingIntermediate: return "LeftHandRing2";
                case HumanBodyBones.LeftRingDistal: return "LeftHandRing3";
                case HumanBodyBones.LeftLittleProximal: return "LeftHandPinky1";
                case HumanBodyBones.LeftLittleIntermediate: return "LeftHandPinky2";
                case HumanBodyBones.LeftLittleDistal: return "LeftHandPinky3";
                case HumanBodyBones.RightThumbProximal: return "RightHandThumb1";
                case HumanBodyBones.RightThumbIntermediate: return "RightHandThumb2";
                case HumanBodyBones.RightThumbDistal: return "RightHandThumb3";
                case HumanBodyBones.RightIndexProximal: return "RightHandIndex1";
                case HumanBodyBones.RightIndexIntermediate: return "RightHandIndex2";
                case HumanBodyBones.RightIndexDistal: return "RightHandIndex3";
                case HumanBodyBones.RightMiddleProximal: return "RightHandMiddle1";
                case HumanBodyBones.RightMiddleIntermediate: return "RightHandMiddle2";
                case HumanBodyBones.RightMiddleDistal: return "RightHandMiddle3";
                case HumanBodyBones.RightRingProximal: return "RightHandRing1";
                case HumanBodyBones.RightRingIntermediate: return "RightHandRing2";
                case HumanBodyBones.RightRingDistal: return "RightHandRing3";
                case HumanBodyBones.RightLittleProximal: return "RightHandPinky1";
                case HumanBodyBones.RightLittleIntermediate: return "RightHandPinky2";
                case HumanBodyBones.RightLittleDistal: return "RightHandPinky3";
                default: return null;
            }
        }
    }
}
