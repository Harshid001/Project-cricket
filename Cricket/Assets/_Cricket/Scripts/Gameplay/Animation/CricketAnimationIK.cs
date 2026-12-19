using UnityEngine;
using CricketGame.Animation;

namespace CricketGame.Gameplay.Animation
{
    [RequireComponent(typeof(Animator))]
    public sealed class CricketAnimationIK : MonoBehaviour
    {
        [Header("IK Targets")]
        [SerializeField] private Transform batGripTarget;
        [SerializeField] private Transform ballTarget;
        [SerializeField] private Transform leftFootTarget;
        [SerializeField] private Transform rightFootTarget;

        [Header("IK Weights")]
        [SerializeField, Range(0f, 1f)] private float leftHandWeight = 1f;
        [SerializeField, Range(0f, 1f)] private float rightHandWeight = 1f;
        [SerializeField, Range(0f, 1f)] private float headLookWeight = 1f;
        [SerializeField, Range(0f, 1f)] private float leftFootWeight = 1f;
        [SerializeField, Range(0f, 1f)] private float rightFootWeight = 1f;

        [Header("Settings")]
        [SerializeField] private float armMaxStretch = 1.05f;
        [SerializeField] private float legMaxStretch = 1.05f;
        [SerializeField] private LayerMask groundLayer = -1;

        private Animator animator;
        private CricketAnimationAdapter adapter;
        private Transform leftHand;
        private Transform rightHand;
        private Transform head;
        private Transform leftFoot;
        private Transform rightFoot;
        private Vector3 leftFootPos;
        private Vector3 rightFootPos;
        private Quaternion leftFootRot;
        private Quaternion rightFootRot;

        private void Awake()
        {
            animator = GetComponent<Animator>();
            adapter = GetComponent<CricketAnimationAdapter>();

            leftHand = CricketRigUtility.GetBone(animator, HumanBodyBones.LeftHand);
            rightHand = CricketRigUtility.GetBone(animator, HumanBodyBones.RightHand);
            head = CricketRigUtility.GetBone(animator, HumanBodyBones.Head);
            leftFoot = CricketRigUtility.GetBone(animator, HumanBodyBones.LeftFoot);
            rightFoot = CricketRigUtility.GetBone(animator, HumanBodyBones.RightFoot);
        }

        private void OnAnimatorIK(int layerIndex)
        {
            if (!animator.isHuman) return;

            // Head look-at (track ball)
            if (ballTarget != null && headLookWeight > 0f)
            {
                animator.SetLookAtWeight(headLookWeight, 0.5f, 1f, 0.5f, 0.5f);
                animator.SetLookAtPosition(ballTarget.position);
            }

            // Bat grip IK (two-handed)
            if (batGripTarget != null && (leftHandWeight > 0f || rightHandWeight > 0f))
            {
                // Right hand (bottom hand)
                if (rightHandWeight > 0f && rightHand != null)
                {
                    animator.SetIKPositionWeight(AvatarIKGoal.RightHand, rightHandWeight);
                    animator.SetIKRotationWeight(AvatarIKGoal.RightHand, rightHandWeight);
                    animator.SetIKPosition(AvatarIKGoal.RightHand, batGripTarget.position);
                    animator.SetIKRotation(AvatarIKGoal.RightHand, batGripTarget.rotation);
                }

                // Left hand (top hand) - offset up the bat handle
                if (leftHandWeight > 0f && leftHand != null)
                {
                    Vector3 leftGripPos = batGripTarget.position + batGripTarget.up * 0.25f;
                    animator.SetIKPositionWeight(AvatarIKGoal.LeftHand, leftHandWeight);
                    animator.SetIKRotationWeight(AvatarIKGoal.LeftHand, leftHandWeight);
                    animator.SetIKPosition(AvatarIKGoal.LeftHand, leftGripPos);
                    animator.SetIKRotation(AvatarIKGoal.LeftHand, batGripTarget.rotation);
                }
            }

            // Foot IK for ground alignment
            if (leftFootWeight > 0f && leftFoot != null)
            {
                if (RaycastFoot(leftFoot.position, out Vector3 hitPos, out Quaternion hitRot))
                {
                    leftFootPos = hitPos;
                    leftFootRot = hitRot;
                }
                animator.SetIKPositionWeight(AvatarIKGoal.LeftFoot, leftFootWeight);
                animator.SetIKRotationWeight(AvatarIKGoal.LeftFoot, leftFootWeight);
                animator.SetIKPosition(AvatarIKGoal.LeftFoot, leftFootPos);
                animator.SetIKRotation(AvatarIKGoal.LeftFoot, leftFootRot);
            }

            if (rightFootWeight > 0f && rightFoot != null)
            {
                if (RaycastFoot(rightFoot.position, out Vector3 hitPos, out Quaternion hitRot))
                {
                    rightFootPos = hitPos;
                    rightFootRot = hitRot;
                }
                animator.SetIKPositionWeight(AvatarIKGoal.RightFoot, rightFootWeight);
                animator.SetIKRotationWeight(AvatarIKGoal.RightFoot, rightFootWeight);
                animator.SetIKPosition(AvatarIKGoal.RightFoot, rightFootPos);
                animator.SetIKRotation(AvatarIKGoal.RightFoot, rightFootRot);
            }
        }

        private bool RaycastFoot(Vector3 footPos, out Vector3 hitPos, out Quaternion hitRot)
        {
            hitPos = footPos;
            hitRot = Quaternion.identity;

            // Raycast down from slightly above foot
            Vector3 rayStart = footPos + Vector3.up * 0.2f;
            if (Physics.Raycast(rayStart, Vector3.down, out RaycastHit hit, 0.3f, groundLayer))
            {
                hitPos = hit.point;
                hitRot = Quaternion.FromToRotation(Vector3.up, hit.normal) * Quaternion.LookRotation(Vector3.ProjectOnPlane(transform.forward, hit.normal));
                return true;
            }
            return false;
        }

        public void SetBatGripTarget(Transform target)
        {
            batGripTarget = target;
        }

        public void SetBallTarget(Transform target)
        {
            ballTarget = target;
        }

        public void SetIKWeights(float leftHand, float rightHand, float head, float leftFoot, float rightFoot)
        {
            leftHandWeight = Mathf.Clamp01(leftHand);
            rightHandWeight = Mathf.Clamp01(rightHand);
            headLookWeight = Mathf.Clamp01(head);
            leftFootWeight = Mathf.Clamp01(leftFoot);
            rightFootWeight = Mathf.Clamp01(rightFoot);
        }

        private void OnDrawGizmosSelected()
        {
            if (batGripTarget != null)
            {
                Gizmos.color = Color.green;
                Gizmos.DrawWireSphere(batGripTarget.position, 0.05f);
            }
            if (ballTarget != null)
            {
                Gizmos.color = Color.red;
                Gizmos.DrawWireSphere(ballTarget.position, 0.05f);
            }
        }
    }
}