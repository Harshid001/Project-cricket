using UnityEngine;

namespace CricketGame.Animation
{
    /// <summary>
    /// Drives running-between-wickets animation states and translates them into
    /// actual movement (root motion / transform translation). Two batsmen can run
    /// in sync with independent speeds and coordinated turns at opposite ends.
    /// </summary>
    public sealed class CricketRunningController : CricketPlayerAnimationController
    {
        [Header("State names (must match the running Animator Controller)")]
        [SerializeField] private string idleState = "BatterIdle";
        [SerializeField] private string runState = "BatterRun";
        [SerializeField] private string sprintState = "BatterSprint";
        [SerializeField] private string turnLeftState = "BatterTurnLeft";
        [SerializeField] private string turnRightState = "BatterTurnRight";
        [SerializeField] private string diveState = "BatterDive";
        [SerializeField] private string groundState = "BatterGroundBat";
        [SerializeField] private string recoverState = "BatterRecover";

        [Header("Movement")]
        [Tooltip("Whether this controller applies root motion to the transform.")]
        public bool applyRootMotion = true;
        [Tooltip("Multiplier on the animation-driven speed.")]
        public float speedMultiplier = 1f;
        [Tooltip("Speed at which the batter sprints (m/s).")]
        public float sprintSpeed = 7f;
        [Tooltip("Speed at which the batter runs (m/s).")]
        public float runSpeed = 5.5f;
        [Tooltip("Speed at which the batter jogs (m/s).")]
        public float jogSpeed = 3f;

        [Header("Carried bat")]
        [Tooltip("The bat transform carried while running (null = no bat).")]
        public Transform carriedBat;

        [Header("Crease references")]
        public Transform strikerCrease;
        public Transform nonStrikerCrease;
        public bool isStriker;

        private CricketIKController ik;
        private Vector3 targetPosition;
        private bool running;
        private float currentSpeed;
        private bool carryingBat;

        public bool IsRunning => running;
        public float CurrentSpeed => currentSpeed;

        protected override void Awake()
        {
            base.Awake();
            ik = GetComponent<CricketIKController>();
        }

        protected override void OnEnable()
        {
            base.OnEnable();
            OnAnimationEvent += HandleAnimationEvent;
        }

        protected override void OnDisable()
        {
            OnAnimationEvent -= HandleAnimationEvent;
            base.OnDisable();
        }

        // ------------------------------------------------------------------ Public API

        /// <summary>Start running toward a target position at the given intensity (0..1).</summary>
        public void RunTo(Vector3 destination, float intensity01, bool carryingBat = true)
        {
            targetPosition = destination;
            this.carryingBat = carryingBat;
            running = true;

            currentSpeed = Mathf.Lerp(jogSpeed, sprintSpeed, intensity01);
            SetFloat("RunSpeed", intensity01);
            SetBool("CarryingBat", carryingBat);

            string state = intensity01 > 0.75f ? sprintState :
                intensity01 > 0.35f ? runState : idleState;
            CrossFade(state, fade: 0.1f);

            // Foot IK targets follow the ground so feet don't slide.
            if (ik != null)
            {
                ik.UseLeftFootTarget = true;
                ik.UseRightFootTarget = true;
            }
        }

        /// <summary>Turn toward the opposite crease.</summary>
        public void Turn(bool toLeft)
        {
            CrossFade(toLeft ? turnLeftState : turnRightState, fade: 0.08f);
            SetTrigger(toLeft ? "TurnLeft" : "TurnRight");
        }

        /// <summary>Reach the crease and ground the bat.</summary>
        public void ReachCrease()
        {
            running = false;
            currentSpeed = 0f;
            SetFloat("RunSpeed", 0f);
            CrossFade(groundState, fade: 0.1f);
            SetTrigger("GroundBat");
            AnimationEventBus.Fire(gameObject, AnimationEventKind.CreaseGrounded,
                carriedBat != null ? carriedBat : transform,
                transform.position, Vector3.zero, 0f, 0f, new { isStriker });
        }

        /// <summary>Dive toward the crease.</summary>
        public void Dive(Vector3 diveDirection)
        {
            running = false;
            currentSpeed = 0f;
            SetFloat("RunSpeed", 0f);
            CrossFade(diveState, fade: 0.05f);
            SetTrigger("Dive");
        }

        /// <summary>Recover from the ground after a dive.</summary>
        public void Recover()
        {
            running = false;
            CrossFade(recoverState, fade: 0.1f);
            SetTrigger("Recover");
        }

        /// <summary>Return to the batting stance / idle.</summary>
        public void ReturnToIdle()
        {
            running = false;
            currentSpeed = 0f;
            SetFloat("RunSpeed", 0f);
            if (ik != null) { ik.UseLeftFootTarget = false; ik.UseRightFootTarget = false; }
            CrossFade(idleState, fade: 0.15f);
            SetTrigger("ReturnToIdle");
        }

        // ------------------------------------------------------------------ Movement (applies animation to actual transform)

        protected override void Update()
        {
            base.Update();

            if (running && applyRootMotion)
            {
                Vector3 current = transform.position;
                Vector3 flatTarget = new Vector3(targetPosition.x, current.y, targetPosition.z);
                Vector3 delta = flatTarget - new Vector3(current.x, current.y, current.z);
                float distance = delta.magnitude;

                if (distance > 0.02f)
                {
                    Vector3 direction = delta / distance;
                    float step = currentSpeed * Time.deltaTime * speedMultiplier;
                    transform.position += direction * Mathf.Min(distance, step);
                    transform.position = new Vector3(transform.position.x, current.y, transform.position.z);

                    // Face the direction of travel.
                    Quaternion targetRot = Quaternion.LookRotation(direction, Vector3.up);
                    transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, 10f * Time.deltaTime);

                    // Carry the bat with the runner.
                    if (carryingBat && carriedBat != null)
                    {
                        Vector3 up = transform.up;
                        Vector3 fwd = Vector3.ProjectOnPlane(transform.forward, up);
                        if (fwd.sqrMagnitude < 0.0001f) fwd = Vector3.forward;
                        carriedBat.SetPositionAndRotation(
                            transform.position + up * 0.75f + transform.right * 0.24f + fwd * 0.12f,
                            Quaternion.LookRotation(fwd, up) * Quaternion.Euler(20f, 0f, 0f));
                    }
                }
                else
                {
                    ReachCrease();
                }
            }

            // Update foot IK targets to the ground each frame.
            UpdateFootIk();
        }

        private void UpdateFootIk()
        {
            if (ik == null) return;
            // Foot targets are driven by the animation's foot plant events; here we snap
            // them to the ground for contact correction.
            if (ik.UseLeftFootTarget)
                ik.LeftFootTarget = SnapToGround(ik.LeftFootTarget == Vector3.zero
                    ? GetFootPosition(HumanBodyBones.LeftFoot) : ik.LeftFootTarget);
            if (ik.UseRightFootTarget)
                ik.RightFootTarget = SnapToGround(ik.RightFootTarget == Vector3.zero
                    ? GetFootPosition(HumanBodyBones.RightFoot) : ik.RightFootTarget);
        }

        private Vector3 SnapToGround(Vector3 position)
        {
            if (Physics.Raycast(position + Vector3.up * 0.2f, Vector3.down, out RaycastHit hit, 0.5f))
                return hit.point;
            return position;
        }

        private Vector3 GetFootPosition(HumanBodyBones bone)
        {
            var animator = GetComponent<Animator>();
            var t = animator != null ? animator.GetBoneTransform(bone) : null;
            return t != null ? t.position : transform.position;
        }

        private void HandleAnimationEvent(AnimationEventPayload payload)
        {
            if (payload.Source != null && !ReferenceEquals(payload.Source.transform.root, transform.root))
                return;

            if (payload.Kind == AnimationEventKind.FootPlant)
            {
                // Snap the planting foot to the ground to prevent sliding.
                if (ik != null)
                {
                    Vector3 footPos = payload.WorldPosition != Vector3.zero
                        ? payload.WorldPosition
                        : transform.position;
                    if (payload.WorldPosition != Vector3.zero)
                    {
                        // Left vs right determined by caller-supplied user data.
                        bool leftFoot = (payload.UserData as string) == "left";
                        if (leftFoot) { ik.UseLeftFootTarget = true; ik.LeftFootTarget = SnapToGround(footPos); }
                        else { ik.UseRightFootTarget = true; ik.RightFootTarget = SnapToGround(footPos); }
                    }
                }
            }
        }
    }
}
