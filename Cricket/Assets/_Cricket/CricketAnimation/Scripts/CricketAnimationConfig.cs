using UnityEngine;

namespace CricketGame.Animation
{
    /// <summary>
    /// Central, data-driven configuration for the cricket animation system.
    /// Stores clip references, IK targets, speed scales and synchronisation
    /// settings so gameplay code never needs to hard-code asset paths.
    /// </summary>
    [CreateAssetMenu(menuName = "Cricket/Animation Config", fileName = "CricketAnimationConfig")]
    public sealed class CricketAnimationConfig : ScriptableObject
    {
        private static CricketAnimationConfig active;

        /// <summary>Returns the active config (first asset found, or the one assigned to the master manager).</summary>
        public static CricketAnimationConfig GetActiveConfig()
        {
            if (active != null) return active;
            var found = UnityEngine.Resources.FindObjectsOfTypeAll<CricketAnimationConfig>();
            active = found.Length > 0 ? found[0] : null;
            return active;
        }

        [Header("References (assigned by the asset builder)")]
        [Tooltip("Animator controllers keyed by domain.")]
        public RuntimeAnimatorController battingController;
        public RuntimeAnimatorController bowlingController;
        public RuntimeAnimatorController fieldingController;
        public RuntimeAnimatorController wicketkeeperController;
        public RuntimeAnimatorController runningController;
        public RuntimeAnimatorController celebrationController;
        public RuntimeAnimatorController umpireController;

        [Header("Equipment prefabs")]
        public GameObject batPrefab;
        public GameObject redBallPrefab;
        public GameObject whiteBallPrefab;
        public GameObject tennisBallPrefab;
        public GameObject stumpsPrefab;

        [Header("IK")]
        [Tooltip("How far the hand IK may stretch before clamping (metres).")]
        public float armIkMaxStretch = 1.05f;
        [Tooltip("How far the leg IK may stretch before clamping (metres).")]
        public float legIkMaxStretch = 1.05f;
        [Tooltip("Weight applied to foot IK ground correction.")]
        public float footIkWeight = 1f;
        [Tooltip("Weight applied to head look-at IK.")]
        public float headLookAtWeight = 1f;
        [Tooltip("Weight applied to bat grip IK.")]
        public float batGripIkWeight = 1f;

        [Header("Timing")]
        [Tooltip("Seconds before the animated impact frame at which the bat collider is enabled.")]
        public float batContactLeadTime = 0.03f;
        [Tooltip("Seconds after release at which the bowling follow-through is considered complete.")]
        public float releaseToFollowThrough = 0.12f;
        [Tooltip("Default cross-fade duration between animation states (seconds).")]
        public float defaultCrossFade = 0.15f;
        [Tooltip("Default cross-fade duration into/out of a shot (seconds).")]
        public float shotCrossFade = 0.1f;

        [Header("Speed scales")]
        [Tooltip("Multiplier applied to running blend-tree speed parameter.")]
        public float runSpeedScale = 1f;
        [Tooltip("Multiplier applied to bowling run-up translation.")]
        public float bowlingRunUpSpeedScale = 1f;

        [Header("Debug")]
        public bool showDebugOverlay = true;
        public bool showIkTargets = true;
        public bool showBallPrediction = true;
    }
}
