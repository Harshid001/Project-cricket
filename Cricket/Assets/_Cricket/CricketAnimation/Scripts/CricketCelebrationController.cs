using UnityEngine;

namespace CricketGame.Animation
{
    /// <summary>
    /// Drives celebration animations. Supports coordinated celebrations between
    /// multiple players so teammates do not all play the identical clip.
    /// </summary>
    public sealed class CricketCelebrationController : CricketPlayerAnimationController
    {
        [Header("State names (must match the celebrations Animator Controller)")]
        [SerializeField] private string idleState = "CelebrationIdle";
        [SerializeField] private string celebrationState = "Celebration";

        [Header("Coordination")]
        [Tooltip("Offset added to this player's celebration start time so group celebrations stagger.")]
        public float startOffset;
        [Tooltip("Index of this player within a coordinated group (0..n) used to pick a variant.")]
        public int groupIndex;

        private bool celebrating;

        protected override void Awake()
        {
            base.Awake();
        }

        public void Celebrate(CelebrationAnim celebrationType)
        {
            if (celebrating) return;
            celebrating = true;

            SetInteger("CelebrationType", (int)celebrationType);
            SetInteger("GroupIndex", groupIndex);
            SetTrigger("Celebrate");

            CrossFade(celebrationState, fade: 0.1f);
        }

        public void CelebrateWithDelay(CelebrationAnim celebrationType, float delaySeconds)
        {
            SetInteger("CelebrationType", (int)celebrationType);
            SetInteger("GroupIndex", groupIndex);
            SetTrigger("Celebrate");
            // The Animator transition delay / staggered start is handled by the demo coordinator.
            Invoke(nameof(DoCelebrate), delaySeconds);
        }

        private void DoCelebrate()
        {
            CrossFade(celebrationState, fade: 0.1f);
        }

        public void StopCelebrating()
        {
            celebrating = false;
            CancelInvoke();
            CrossFade(idleState, fade: 0.2f);
            SetTrigger("ReturnToIdle");
        }

        /// <summary>Assigns each member of a group a distinct variant index.</summary>
        public static void AssignGroupIndices(CricketCelebrationController[] group)
        {
            if (group == null) return;
            for (int i = 0; i < group.Length; i++)
                group[i].groupIndex = i;
        }
    }
}
