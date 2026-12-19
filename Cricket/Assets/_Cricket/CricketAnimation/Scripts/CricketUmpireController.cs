using UnityEngine;

namespace CricketGame.Animation
{
    /// <summary>
    /// Drives umpire signal animations (out, not out, four, six, wide, no-ball,
    /// dead-ball, byes, leg-byes, new ball, drink break, end of over).
    /// </summary>
    public sealed class CricketUmpireController : CricketPlayerAnimationController
    {
        [Header("State names (must match the umpire Animator Controller)")]
        [SerializeField] private string idleState = "UmpireIdle";
        [SerializeField] private string signalState = "UmpireSignal";

        protected override void Awake() => base.Awake();

        /// <summary>Signal a decision.</summary>
        public void Signal(UmpireSignalAnim signal)
        {
            SetInteger("SignalType", (int)signal);
            SetTrigger("Signal");
            CrossFade(signalState, fade: 0.1f);
        }

        /// <summary>Return to the neutral umpire stance.</summary>
        public void ReturnToIdle()
        {
            CrossFade(idleState, fade: 0.15f);
            SetTrigger("ReturnToIdle");
        }

        /// <summary>Out: raise the finger.</summary>
        public void Out() => Signal(UmpireSignalAnim.Out);

        /// <summary>Not out: shake head / cross arms.</summary>
        public void NotOut() => Signal(UmpireSignalAnim.NotOut);

        /// <summary>Four runs: wave arm horizontally.</summary>
        public void Four() => Signal(UmpireSignalAnim.Four);

        /// <summary>Six runs: raise both arms.</summary>
        public void Six() => Signal(UmpireSignalAnim.Six);

        /// <summary>Wide ball: arms outstretched horizontally.</summary>
        public void Wide() => Signal(UmpireSignalAnim.Wide);

        /// <summary>No ball: arm outstretched horizontally.</summary>
        public void NoBall() => Signal(UmpireSignalAnim.NoBall);

        /// <summary>Dead ball: cross arms above waist.</summary>
        public void DeadBall() => Signal(UmpireSignalAnim.DeadBall);

        /// <summary>End of over: remove cap / walk to mark.</summary>
        public void EndOfOver() => Signal(UmpireSignalAnim.EndOfOver);
    }
}
