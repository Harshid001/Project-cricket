using System;
using System.Collections.Generic;
using UnityEngine;

namespace CricketGame.Animation
{
    /// <summary>
    /// Runtime inverse-kinematics solver for the cricket animation system.
    /// Provides analytical two-bone IK (arms and legs), foot ground-contact
    /// correction, head look-at tracking and bat-grip IK. All solvers are
    /// clamped so bones never stretch unnaturally and rotations stay
    /// anatomically believable.
    /// </summary>
    [RequireComponent(typeof(Animator))]
    public sealed class CricketIKController : MonoBehaviour
    {
        [Header("Bone references (left empty => resolved from the Humanoid Avatar)")]
        [SerializeField] private Transform leftUpperArm;
        [SerializeField] private Transform leftLowerArm;
        [SerializeField] private Transform leftHand;
        [SerializeField] private Transform rightUpperArm;
        [SerializeField] private Transform rightLowerArm;
        [SerializeField] private Transform rightHand;
        [SerializeField] private Transform leftUpperLeg;
        [SerializeField] private Transform leftLowerLeg;
        [SerializeField] private Transform leftFoot;
        [SerializeField] private Transform rightUpperLeg;
        [SerializeField] private Transform rightLowerLeg;
        [SerializeField] private Transform rightFoot;
        [SerializeField] private Transform head;
        [SerializeField] private Transform neck;

        [Header("IK weights")]
        [Range(0f, 1f)] public float leftArmIkWeight = 1f;
        [Range(0f, 1f)] public float rightArmIkWeight = 1f;
        [Range(0f, 1f)] public float leftLegIkWeight = 1f;
        [Range(0f, 1f)] public float rightLegIkWeight = 1f;
        [Range(0f, 1f)] public float headLookAtWeight = 1f;
        [Range(0f, 1f)] public float footIkWeight = 1f;

        [Header("Limits")]
        [Tooltip("Maximum arm stretch as a multiple of the arm's rest length.")]
        [Min(1f)] public float armMaxStretch = 1.05f;
        [Tooltip("Maximum leg stretch as a multiple of the leg's rest length.")]
        [Min(1f)] public float legMaxStretch = 1.05f;
        [Tooltip("Head look-at yaw/pitch clamp (degrees).")]
        public float headLookAtClamp = 45f;

        [Header("Foot ground correction")]
        [Tooltip("Layer mask used for the foot ground raycast.")]
        public LayerMask groundLayer = -1;
        [Tooltip("Max distance to ray down from the foot to find the ground.")]
        public float footRayDistance = 0.4f;

        private Animator animator;
        private readonly Dictionary<HumanBodyBones, Transform> boneCache = new();

        // Rest lengths for stretch clamping.
        private float leftArmRestLength, rightArmRestLength;
        private float leftLegRestLength, rightLegRestLength;

        // Optional overrides set by specialised IK components (bat grip, ball catch).
        public Vector3 LeftHandTarget { get; set; } = Vector3.zero;
        public Vector3 RightHandTarget { get; set; } = Vector3.zero;
        public bool UseLeftHandTarget { get; set; }
        public bool UseRightHandTarget { get; set; }
        public Vector3 LeftFootTarget { get; set; } = Vector3.zero;
        public Vector3 RightFootTarget { get; set; } = Vector3.zero;
        public bool UseLeftFootTarget { get; set; }
        public bool UseRightFootTarget { get; set; }
        public Vector3 HeadLookTarget { get; set; } = Vector3.zero;
        public bool UseHeadLookAt { get; set; }

        private void Awake()
        {
            animator = GetComponent<Animator>();
            ResolveBones();
            CacheRestLengths();
        }

        private void OnAnimatorIK()
        {
            if (animator == null || !animator.isHuman) return;

            // Arm IK.
            if (UseRightHandTarget && rightHand != null)
                ApplyArmIk(rightUpperArm, rightLowerArm, rightHand, RightHandTarget, rightArmIkWeight, armMaxStretch, ref rightArmRestLength);
            if (UseLeftHandTarget && leftHand != null)
                ApplyArmIk(leftUpperArm, leftLowerArm, leftHand, LeftHandTarget, leftArmIkWeight, armMaxStretch, ref leftArmRestLength);

            // Leg / foot IK.
            if (UseRightFootTarget && rightFoot != null)
                ApplyLegIk(rightUpperLeg, rightLowerLeg, rightFoot, RightFootTarget, rightLegIkWeight, legMaxStretch, ref rightLegRestLength);
            if (UseLeftFootTarget && leftFoot != null)
                ApplyLegIk(leftUpperLeg, leftLowerLeg, leftFoot, LeftFootTarget, leftLegIkWeight, legMaxStretch, ref leftLegRestLength);

            // Head look-at.
            if (UseHeadLookAt && head != null)
                ApplyHeadLookAt(head, neck, HeadLookTarget, headLookAtWeight, headLookAtClamp);
        }

        private void ResolveBones()
        {
            if (animator == null) return;
            void Set(HumanBodyBones b, ref Transform t)
            {
                t = animator.GetBoneTransform(b);
                if (t != null) boneCache[b] = t;
            }
            Set(HumanBodyBones.LeftUpperArm, ref leftUpperArm);
            Set(HumanBodyBones.LeftLowerArm, ref leftLowerArm);
            Set(HumanBodyBones.LeftHand, ref leftHand);
            Set(HumanBodyBones.RightUpperArm, ref rightUpperArm);
            Set(HumanBodyBones.RightLowerArm, ref rightLowerArm);
            Set(HumanBodyBones.RightHand, ref rightHand);
            Set(HumanBodyBones.LeftUpperLeg, ref leftUpperLeg);
            Set(HumanBodyBones.LeftLowerLeg, ref leftLowerLeg);
            Set(HumanBodyBones.LeftFoot, ref leftFoot);
            Set(HumanBodyBones.RightUpperLeg, ref rightUpperLeg);
            Set(HumanBodyBones.RightLowerLeg, ref rightLowerLeg);
            Set(HumanBodyBones.RightFoot, ref rightFoot);
            Set(HumanBodyBones.Head, ref head);
            Set(HumanBodyBones.Neck, ref neck);
        }

        private void CacheRestLengths()
        {
            leftArmRestLength = BoneLength(leftUpperArm, leftLowerArm) + BoneLength(leftLowerArm, leftHand);
            rightArmRestLength = BoneLength(rightUpperArm, rightLowerArm) + BoneLength(rightLowerArm, rightHand);
            leftLegRestLength = BoneLength(leftUpperLeg, leftLowerLeg) + BoneLength(leftLowerLeg, leftFoot);
            rightLegRestLength = BoneLength(rightUpperLeg, rightLowerLeg) + BoneLength(rightLowerLeg, rightFoot);
        }

        private static float BoneLength(Transform upper, Transform lower)
        {
            if (upper == null || lower == null) return 0f;
            return Vector3.Distance(upper.position, lower.position);
        }

        #region Solvers

        /// <summary>Analytical two-bone IK for an arm/leg chain.</summary>
        private static void ApplyArmIk(Transform upper, Transform lower, Transform hand,
            Vector3 target, float weight, float maxStretch, ref float restLength)
        {
            if (upper == null || lower == null || hand == null) return;
            if (weight <= 0f) return;

            Vector3 shoulder = upper.position;
            Vector3 elbow = lower.position;
            Vector3 currentHand = hand.position;

            float upperLen = Vector3.Distance(shoulder, elbow);
            float lowerLen = Vector3.Distance(elbow, currentHand);
            restLength = Mathf.Max(0.001f, upperLen + lowerLen);

            Vector3 toTarget = target - shoulder;
            float requested = toTarget.magnitude;
            float maxReach = restLength * maxStretch;
            if (requested > maxReach && requested > 0.001f)
                toTarget = toTarget * (maxReach / requested);

            float distance = Mathf.Clamp(toTarget.magnitude,
                Mathf.Abs(upperLen - lowerLen) + 0.001f,
                upperLen + lowerLen - 0.001f);
            Vector3 direction = requested > 0.001f ? toTarget / requested : Vector3.forward;

            Vector3 bendPlane = Vector3.ProjectOnPlane(elbow - shoulder, direction);
            if (bendPlane.sqrMagnitude < 0.0001f)
                bendPlane = Vector3.ProjectOnPlane(upper.up, direction);
            if (bendPlane.sqrMagnitude < 0.0001f) bendPlane = Vector3.up;
            bendPlane.Normalize();

            float along = (upperLen * upperLen - lowerLen * lowerLen + distance * distance) / (2f * distance);
            float perp = Mathf.Sqrt(Mathf.Max(0f, upperLen * upperLen - along * along));
            Vector3 desiredElbow = shoulder + direction * along + bendPlane * perp;

            Quaternion upperDelta = Quaternion.FromToRotation(elbow - shoulder, desiredElbow - shoulder);
            upper.rotation = Quaternion.Slerp(upper.rotation, upperDelta * upper.rotation, weight);

            Vector3 currentHandVector = currentHand - lower.position;
            Vector3 desiredHandVector = target - lower.position;
            if (currentHandVector.sqrMagnitude > 0.0001f && desiredHandVector.sqrMagnitude > 0.0001f)
            {
                Quaternion lowerDelta = Quaternion.FromToRotation(currentHandVector, desiredHandVector);
                lower.rotation = Quaternion.Slerp(lower.rotation, lowerDelta * lower.rotation, weight);
            }

            // Aim the hand at the target so the grip/palm faces it.
            Quaternion handLook = Quaternion.LookRotation(target - currentHand, Vector3.up);
            hand.rotation = Quaternion.Slerp(hand.rotation, handLook, weight);
        }

        /// <summary>Two-bone leg IK with optional ground-contact correction.</summary>
        private static void ApplyLegIk(Transform upper, Transform lower, Transform foot,
            Vector3 target, float weight, float maxStretch, ref float restLength)
        {
            if (upper == null || lower == null || foot == null) return;
            if (weight <= 0f) return;

            Vector3 hip = upper.position;
            Vector3 knee = lower.position;
            Vector3 currentFoot = foot.position;

            float upperLen = Vector3.Distance(hip, knee);
            float lowerLen = Vector3.Distance(knee, currentFoot);
            restLength = Mathf.Max(0.001f, upperLen + lowerLen);

            Vector3 toTarget = target - hip;
            float requested = toTarget.magnitude;
            float maxReach = restLength * maxStretch;
            if (requested > maxReach && requested > 0.001f)
                toTarget = toTarget * (maxReach / requested);

            float distance = Mathf.Clamp(toTarget.magnitude,
                Mathf.Abs(upperLen - lowerLen) + 0.001f,
                upperLen + lowerLen - 0.001f);
            Vector3 direction = requested > 0.001f ? toTarget / requested : Vector3.forward;

            Vector3 bendPlane = Vector3.ProjectOnPlane(knee - hip, direction);
            if (bendPlane.sqrMagnitude < 0.0001f)
                bendPlane = Vector3.ProjectOnPlane(upper.up, direction);
            if (bendPlane.sqrMagnitude < 0.0001f) bendPlane = Vector3.up;
            bendPlane.Normalize();

            float along = (upperLen * upperLen - lowerLen * lowerLen + distance * distance) / (2f * distance);
            float perp = Mathf.Sqrt(Mathf.Max(0f, upperLen * upperLen - along * along));
            Vector3 desiredKnee = hip + direction * along + bendPlane * perp;

            Quaternion upperDelta = Quaternion.FromToRotation(knee - hip, desiredKnee - hip);
            upper.rotation = Quaternion.Slerp(upper.rotation, upperDelta * upper.rotation, weight);

            Vector3 currentFootVector = currentFoot - lower.position;
            Vector3 desiredFootVector = target - lower.position;
            if (currentFootVector.sqrMagnitude > 0.0001f && desiredFootVector.sqrMagnitude > 0.0001f)
            {
                Quaternion lowerDelta = Quaternion.FromToRotation(currentFootVector, desiredFootVector);
                lower.rotation = Quaternion.Slerp(lower.rotation, lowerDelta * lower.rotation, weight);
            }

            Quaternion footLook = Quaternion.LookRotation(Vector3.ProjectOnPlane(foot.forward, Vector3.up), Vector3.up);
            foot.rotation = Quaternion.Slerp(foot.rotation, footLook * foot.rotation, weight);
        }

        /// <summary>Multi-aim head look-at with clamp.</summary>
        private static void ApplyHeadLookAt(Transform headTransform, Transform neckTransform,
            Vector3 target, float weight, float clampDegrees)
        {
            if (headTransform == null) return;
            if (weight <= 0f) return;

            Vector3 toTarget = target - headTransform.position;
            if (toTarget.sqrMagnitude < 0.0001f) return;

            Transform root = headTransform.parent;
            Vector3 localDir = root != null ? root.InverseTransformDirection(toTarget.normalized) : toTarget.normalized;
            float yaw = Mathf.Atan2(localDir.x, Mathf.Max(0.001f, localDir.z)) * Mathf.Rad2Deg;
            float pitch = -Mathf.Asin(Mathf.Clamp(localDir.y, -1f, 1f)) * Mathf.Rad2Deg;
            yaw = Mathf.Clamp(yaw, -clampDegrees, clampDegrees);
            pitch = Mathf.Clamp(pitch, -clampDegrees, clampDegrees);

            Quaternion desired = Quaternion.AngleAxis(yaw, Vector3.up) * Quaternion.AngleAxis(pitch, Vector3.right);
            headTransform.localRotation = Quaternion.Slerp(headTransform.localRotation, desired, weight);
        }

        /// <summary>Ray-cast a foot position onto the ground for contact correction.</summary>
        public bool ResolveFootGround(Vector3 footWorldPosition, out Vector3 groundPosition, out Vector3 groundNormal)
        {
            groundPosition = footWorldPosition;
            groundNormal = Vector3.up;
            Ray ray = new Ray(footWorldPosition + Vector3.up * 0.05f, Vector3.down);
            if (Physics.Raycast(ray, out RaycastHit hit, footRayDistance, groundLayer))
            {
                groundPosition = hit.point;
                groundNormal = hit.normal;
                return true;
            }
            return false;
        }

        #endregion
    }
}
