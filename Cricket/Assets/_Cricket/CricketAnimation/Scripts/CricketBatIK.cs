using UnityEngine;

namespace CricketGame.Animation
{
    /// <summary>
    /// Keeps a cricket bat correctly aligned with the batter's hands throughout a shot.
    /// Solves the bat world pose from the two hand sockets (left = top hand, right =
    /// bottom hand for a right-handed batter) and applies an optional two-bone IK hint
    /// so the wrists stay on the handle. Works for both right- and left-handed batters.
    /// </summary>
    [RequireComponent(typeof(CricketIKController))]
    public sealed class CricketBatIK : MonoBehaviour
    {
        [Header("Bat")]
        [Tooltip("The cricket bat transform to keep gripped.")]
        public Transform bat;
        [Tooltip("Local offset from the bat pivot to the bottom of the handle (grip base).")]
        public Vector3 handleBaseLocal = new Vector3(0f, 0.115f, 0f);
        [Tooltip("Local offset from the bat pivot to the top of the handle (grip top).")]
        public Vector3 handleTopLocal = new Vector3(0f, 0.23f, 0f);

        [Header("Hand sockets (resolved from the IK controller's Avatar when null)")]
        public Transform leftHandSocket;
        public Transform rightHandSocket;

        [Header("Handedness")]
        [Tooltip("Right-handed batter holds the bat with the right hand lower. Mirror for left-handed.")]
        public BattingHand handedness = BattingHand.Right;

        [Header("IK")]
        [Range(0f, 1f)] public float gripWeight = 1f;
        [Tooltip("How far each wrist may reach toward its grip point (metres).")]
        public float wristReachClamp = 0.06f;

        private CricketIKController ik;
        private Quaternion batRestLocalRotation;
        private Vector3 batRestLocalPosition;
        private bool initialised;

        private void Awake()
        {
            ik = GetComponent<CricketIKController>();
        }

        private void LateUpdate()
        {
            EnsureInitialised();
            if (bat == null || leftHandSocket == null || rightHandSocket == null) return;

            // Determine grip points in world space (bottom = right hand for right-handed).
            Vector3 bottomHandPos, topHandPos;
            if (handedness == BattingHand.Right)
            {
                bottomHandPos = rightHandSocket.position;
                topHandPos = leftHandSocket.position;
            }
            else
            {
                bottomHandPos = leftHandSocket.position;
                topHandPos = rightHandSocket.position;
            }

            Vector3 handleDir = (topHandPos - bottomHandPos).normalized;
            if (handleDir.sqrMagnitude < 0.0001f) return;

            // Bat faces along its length with the hitting face toward the bowler (roughly -Z).
            // We orient the bat so its local +Y runs up the handle and local +Z is the face.
            Vector3 batUp = handleDir;
            Vector3 worldForward = transform.forward;
            Vector3 batFace = Vector3.ProjectOnPlane(worldForward, batUp).normalized;
            if (batFace.sqrMagnitude < 0.0001f) batFace = transform.forward;
            Quaternion batRot = Quaternion.LookRotation(batFace, batUp);

            // Bat pivot sits midway between the hands, offset along the handle.
            Vector3 handleMid = (bottomHandPos + topHandPos) * 0.5f;
            Vector3 batPos = handleMid - batUp * 0.05f;

            bat.SetPositionAndRotation(batPos, batRot);

            // Feed wrist targets into the IK controller so arms solve to the grip.
            float clamp = wristReachClamp * gripWeight;
            ik.UseRightHandTarget = true;
            ik.UseLeftHandTarget = true;
            ik.RightHandTarget = bottomHandPos + batRot * (Vector3.up * clamp);
            ik.LeftHandTarget = topHandPos + batRot * (Vector3.up * clamp);
        }

        private void EnsureInitialised()
        {
            if (initialised) return;
            initialised = true;

            if (ik == null) ik = GetComponent<CricketIKController>();

            // Hand sockets are optional: when absent, BatIK feeds wrist targets straight
            // into the CricketIKController, which solves the arms to the grip.
            if (leftHandSocket == null) leftHandSocket = FindHandSocket("left");
            if (rightHandSocket == null) rightHandSocket = FindHandSocket("right");

            if (bat != null)
            {
                batRestLocalPosition = bat.localPosition;
                batRestLocalRotation = bat.localRotation;
            }
        }

        private Transform FindHandSocket(string side)
        {
            if (bat == null) return null;
            foreach (Transform child in bat.GetComponentsInChildren<Transform>(true))
            {
                string name = child.name.ToLowerInvariant();
                if (name.Contains($"{side}grip") || name.Contains($"{side}hand"))
                    return child;
            }
            return null;
        }

        /// <summary>Release the bat (e.g. on a mistimed shot where the grip slips).</summary>
        public void Release() => bat = null;
    }
}
