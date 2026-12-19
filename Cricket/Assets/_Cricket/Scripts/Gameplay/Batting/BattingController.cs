using UnityEngine;
using CricketGame.Core;

namespace CricketGame.Gameplay.Batting
{
    public enum TimingQuality
    {
        Missed,
        Early,
        Good,
        Perfect,
        Late,
    }

    /// <summary>Result of one attempted shot.</summary>
    public struct ShotAttempt
    {
        public bool ContactMade;
        public TimingQuality Timing;
        public string ShotName;
        public Vector3 ExitVelocity;
    }

    /// <summary>
    /// Owns shot selection, the swing window, timing classification, and swept full-blade
    /// bat/ball contact. Contact uses a continuous swept segment (blade base to toe at time
    /// t and t-dt) against the ball's swept path, so fast deliveries cannot tunnel.
    /// Coordinate frame: bowler at -Z, keeper at +Z; off side -X, leg side +X.
    /// </summary>
    public sealed class BattingController : MonoBehaviour
    {
        [Header("Shot power (m/s)")]
        [SerializeField] private float shotPower = 24f;

        [Header("Swept blade geometry")]
        [Tooltip("Blade splice (base) local offset on the bat transform.")]
        [SerializeField] private Vector3 bladeBaseLocal = new Vector3(0f, -0.05f, 0.02f);
        [Tooltip("Blade toe local offset on the bat transform.")]
        [SerializeField] private Vector3 bladeToeLocal = new Vector3(0f, -0.88f, 0.02f);
        [Tooltip("Blade half-width (X) in metres.")]
        [SerializeField] private float bladeHalfWidth = 0.095f;
        [Tooltip("Blade thickness (Z) in metres.")]
        [SerializeField] private float bladeThickness = 0.03f;
        [Tooltip("Contact skin around the blade volume (includes ball radius 0.036m).")]
        [SerializeField] private float contactSkin = 0.055f;

        [Header("Timing window")]
        [Tooltip("Trigger window: time-to-crease must be under this (seconds).")]
        [SerializeField] private float maxTimeToCrease = 0.42f;
        [Tooltip("Trigger window: ball distance must be under this (metres).")]
        [SerializeField] private float maxTriggerDistance = 7.2f;

        [Header("Mistime leniency")]
        [Tooltip("Lateral edge deflection weight for Early/Late timing (lower = readable edges instead of total misses).")]
        [SerializeField, Range(0f, 1f)] private float edgeDeflectionWeight = 0.22f;

        [Header("Hitting-zone height assist")]
        [Tooltip("Keep the upright blade sweep valid across its full length when the ball passes inside lateral reach, so slightly high/low bounces still connect on Good/Perfect timing.")]
        [SerializeField] private bool assistBladeHeight = true;
        [Tooltip("Lateral reach around the blade center for the height assist (metres).")]
        [SerializeField, Min(0.05f)] private float assistLateralReach = 0.24f;
        [Tooltip("Ball height range the assist covers (metres above the pitch).")]
        [SerializeField] private float assistMinHeight = 0.10f;
        [SerializeField] private float assistMaxHeight = 1.35f;

        private CricketBallActor ball;
        private Transform batTransform;
        private CricketProceduralPlayer batterAnimation;
        private Transform batterTransform;
        private BoxCollider batCollider;

        private bool swingActive;
        private float swingTimer;
        private ShotType pendingShot;
        private TimingQuality pendingTiming;
        private float pendingAimOffsetX;
        private ShotPowerMode pendingPowerMode = ShotPowerMode.Balanced;
        private Vector3 prevBallPosition;
        private bool prevBallValid;
        private bool contactResolved;

        private Segment thisBladeSegment;
        private Segment prevBladeSegment;

        private struct Segment
        {
            public Vector3 A, B;
        }

        public bool SwingActive => swingActive;
        public TimingQuality LastTiming { get; private set; }
        public string LastShotName { get; private set; }

        /// <summary>
        /// Estimated seconds until the ball reaches the crease line (the timing reference
        /// used by <see cref="ClassifyTiming"/>), or ∞ when no live ball is closing on the
        /// crease. Lets AI opponents and HUD timers read the same clock the timing bands
        /// are graded against.
        /// </summary>
        public float EstimatedTimeToCrease
        {
            get
            {
                if (ball == null || swingActive || ball.HasBeenHit)
                    return float.MaxValue;
                float closingSpeed = ClosingSpeedAlongPitch();
                if (closingSpeed <= 0.5f)
                    return float.MaxValue;
                return LongitudinalDistanceToCrease(ball.transform.position) / closingSpeed;
            }
        }

        /// <summary>Power/loft mode of the last accepted shot (for HUD and tests).</summary>
        public ShotPowerMode LastPowerMode { get; private set; } = ShotPowerMode.Balanced;

        /// <summary>Lateral aim offset [-1, 1] of the last accepted shot (+ = leg side).</summary>
        public float LastAimOffsetX { get; private set; }

        public void Configure(CricketBallActor trackedBall, Transform bat,
            CricketProceduralPlayer animation, Transform batter)
        {
            ball = trackedBall;
            batTransform = bat;
            batterAnimation = animation;
            batterTransform = batter;
            batCollider = bat != null ? bat.GetComponent<BoxCollider>() : null;
            if (batCollider != null)
                batCollider.enabled = false;
        }

        /// <summary>Blade segment (base, toe) in world space at the current transform pose.</summary>
        public void GetBladeSegment(out Vector3 basePoint, out Vector3 toePoint)
        {
            if (batTransform == null)
            {
                basePoint = toePoint = Vector3.zero;
                return;
            }
            basePoint = batTransform.TransformPoint(bladeBaseLocal);
            toePoint = batTransform.TransformPoint(bladeToeLocal);
        }

        /// <summary>True when the incoming ball is inside the trigger window (no swing committed yet).</summary>
        public bool IsBallInTriggerWindow()
        {
            if (ball == null || swingActive || ball.HasBeenHit)
                return false;
            Vector3 ballPosition = ball.transform.position;
            float creaseZ = batterTransform != null ? batterTransform.position.z : 8.25f;
            if (ballPosition.z > creaseZ + 0.55f)
                return false;
            float distance = Vector3.Distance(ballPosition, ContactReferencePoint());
            float closingSpeed = ClosingSpeedAlongPitch();
            float timeToCrease = closingSpeed > 0.5f
                ? LongitudinalDistanceToCrease(ballPosition) / closingSpeed
                : float.MaxValue;
            return ballPosition.y < 2.8f
                && (timeToCrease <= maxTimeToCrease || distance <= maxTriggerDistance);
        }

        /// <summary>
        /// Attempt a shot. Returns false when the ball is outside the trigger window.
        /// The swing starts immediately (zero-lag); contact resolves in FixedUpdate
        /// against the swept blade. Equivalent to the aimed overload with
        /// <c>aimOffsetX = 0</c> and <see cref="ShotPowerMode.Balanced"/>.
        /// </summary>
        public bool TryPlayShot(ShotType shot, out TimingQuality timing)
        {
            return TryPlayShot(shot, 0f, ShotPowerMode.Balanced, out timing);
        }

        /// <summary>
        /// Attempt a shot with an aimed exit direction and a power/loft mode.
        /// <paramref name="aimOffsetX"/> in [-1, 1] rotates the horizontal exit direction
        /// by up to ±35° around the shot's default line (positive = leg side, +X); the
        /// vertical component is preserved. <paramref name="powerMode"/> scales the exit
        /// speed and trajectory: Defensive ×0.55 speed with a flattened vertical component,
        /// Balanced unchanged, Lofted ×1.1 speed with a boosted vertical component.
        /// Returns false when the ball is outside the trigger window.
        /// </summary>
        public bool TryPlayShot(ShotType shot, float aimOffsetX, ShotPowerMode powerMode, out TimingQuality timing)
        {
            timing = TimingQuality.Missed;
            if (ball == null || swingActive || ball.HasBeenHit)
                return false;

            Vector3 ballPosition = ball.transform.position;
            float creaseZ = batterTransform != null ? batterTransform.position.z : 8.25f;
            if (ballPosition.z > creaseZ + 0.55f)
                return false;
            float distance = Vector3.Distance(ballPosition, ContactReferencePoint());
            float closingSpeed = ClosingSpeedAlongPitch();
            // Longitudinal distance along the pitch: stepping wide (A/D) must not stretch
            // the timing window the way a 3D diagonal distance does.
            float timeToCrease = closingSpeed > 0.5f
                ? LongitudinalDistanceToCrease(ballPosition) / closingSpeed
                : float.MaxValue;

            bool inWindow = (timeToCrease <= maxTimeToCrease || distance <= maxTriggerDistance)
                && ballPosition.y < 2.8f;
            if (!inWindow)
                return false;

            float effectiveTime = closingSpeed > 0.5f ? timeToCrease : distance / 25f;
            timing = ClassifyTiming(effectiveTime);
            pendingShot = shot;
            pendingTiming = timing;
            pendingAimOffsetX = Mathf.Clamp(aimOffsetX, -1f, 1f);
            pendingPowerMode = powerMode;
            LastTiming = timing;
            LastShotName = ShotName(shot);
            LastPowerMode = pendingPowerMode;
            LastAimOffsetX = pendingAimOffsetX;

            swingActive = true;
            swingTimer = 0f;
            contactResolved = false;
            prevBallValid = false;

            if (batCollider != null)
                batCollider.enabled = false;

            if (batterAnimation != null)
                batterAnimation.PlayShot(StyleIndexFor(shot));
            return true;
        }

        /// <summary>
        /// Continuous swept contact test. Call once per FixedUpdate while the swing is
        /// active. When the batter is driven by CricketProceduralPlayer, the blade segment
        /// is sampled from that rig's physics clock (no one-frame render lag); otherwise it
        /// falls back to the bat transform's current pose.
        /// </summary>
        public void SimulateSwing(float deltaTime)
        {
            if (!swingActive || ball == null)
                return;

            swingTimer += deltaTime;

            bool sampled = false;
            if (batterAnimation != null && batterAnimation.DrivesRiggedBat)
            {
                sampled = batterAnimation.SampleSwingForPhysics(deltaTime,
                    out Vector3 baseNow, out Vector3 toeNow, out Vector3 basePrev, out Vector3 toePrev);
                if (sampled)
                {
                    thisBladeSegment.A = baseNow;
                    thisBladeSegment.B = toeNow;
                    if (prevBallValid)
                    {
                        Segment bladePrev;
                        bladePrev.A = basePrev;
                        bladePrev.B = toePrev;
                        if (SweptContact(bladePrev, thisBladeSegment, prevBallPosition, ball.transform.position))
                            ResolveContact();
                    }
                }
            }

            if (!sampled)
            {
                GetBladeSegment(out Vector3 basePoint, out Vector3 toePoint);
                thisBladeSegment.A = basePoint;
                thisBladeSegment.B = toePoint;
                if (prevBallValid && SweptContact(prevBladeSegment, thisBladeSegment, prevBallPosition, ball.transform.position))
                    ResolveContact();
            }

            // Height assist: when the ball passes cleanly inside the batter's lateral
            // reach within the reachable bounce band, keep the sweep valid across the
            // full upright blade length so slightly high/low bounces (yorkers, bouncers)
            // still connect on well-timed swings.
            if (!contactResolved && assistBladeHeight && prevBallValid && swingTimer >= 0.05f
                && (pendingTiming == TimingQuality.Good || pendingTiming == TimingQuality.Perfect))
            {
                if (AssistHeightContact(thisBladeSegment, prevBallPosition, ball.transform.position))
                    ResolveContact();
            }

            prevBladeSegment = thisBladeSegment;
            prevBallPosition = ball.transform.position;
            prevBallValid = true;

            if (swingTimer > 0.65f && !contactResolved)
            {
                // Swing over; ball never touched the blade.
                EndSwing();
                LastTiming = TimingQuality.Missed;
            }
        }

        /// <summary>
        /// Hitting-zone height assist: when the ball sweeps through the batter's lateral
        /// reach and z-window at a reachable bounce height, treat the contact as made
        /// regardless of exact blade-height overlap (yorkers under the bat on Good/Perfect
        /// timing still connect). Only fires after the normal swept test window started.
        /// </summary>
        private bool AssistHeightContact(Segment blade, Vector3 prevBall, Vector3 currBall)
        {
            if (ball == null)
                return false;

            // Only assist while the ball is actually in the hitting zone in front of the batter.
            float creaseZ = batterTransform != null ? batterTransform.position.z : 8.25f;
            float midZ = (prevBall.z + currBall.z) * 0.5f;
            if (midZ < creaseZ - 1.6f || midZ > creaseZ + 0.4f)
                return false;

            float ballY = (prevBall.y + currBall.y) * 0.5f;
            if (ballY < assistMinHeight || ballY > assistMaxHeight)
                return false;

            // Blade center line (world) projected to the ground plane.
            Vector3 bladeCenter = (blade.A + blade.B) * 0.5f;
            float midX = (prevBall.x + currBall.x) * 0.5f;
            float lateral = Mathf.Abs(midX - bladeCenter.x);
            return lateral <= assistLateralReach;
        }

        private void ResolveContact()
        {
            if (contactResolved || ball.HasBeenHit)
                return;

            contactResolved = true;
            EndSwing();

            Vector3 direction = DirectionFor(pendingShot);
            direction = ApplyAimOffset(direction, pendingAimOffsetX);
            direction = ApplyPowerModeLoft(direction, pendingPowerMode);
            float timingScale = pendingTiming switch
            {
                TimingQuality.Perfect => 1.2f,
                TimingQuality.Good => 1.0f,
                TimingQuality.Early => 0.85f,
                TimingQuality.Late => 0.78f,
                _ => 0.6f,
            };
            float power = shotPower * PowerModeSpeedScale(pendingPowerMode) * timingScale;

            // Edge/mistime deflections: poor timing deflects off the intended line, but
            // lightly — a well-positioned mistime still produces a readable edge or single.
            Vector3 exitVelocity = direction * power;
            if (pendingTiming == TimingQuality.Early || pendingTiming == TimingQuality.Late)
            {
                Vector3 edge = Vector3.Cross(Vector3.up, direction).normalized
                    * (pendingTiming == TimingQuality.Late ? -1f : 1f)
                    * power * edgeDeflectionWeight;
                exitVelocity = (exitVelocity + edge).normalized * power * Mathf.Lerp(1f, 0.8f, Mathf.Clamp01(edgeDeflectionWeight * 2f));
                exitVelocity.y *= 0.6f;
            }

            ball.Hit(exitVelocity);
        }

        private void EndSwing()
        {
            swingActive = false;
            prevBallValid = false;
            if (batCollider != null)
                batCollider.enabled = false;
        }

        private Vector3 ContactReferencePoint()
        {
            if (batTransform != null)
                return batTransform.TransformPoint(new Vector3(0f, -0.45f, 0.02f));
            return batterTransform != null ? batterTransform.position : Vector3.zero;
        }

        /// <summary>
        /// Ball speed along +Z (toward the striker's stumps), used with
        /// <see cref="LongitudinalDistanceToCrease"/> so wide stances don't inflate timing.
        /// </summary>
        private float ClosingSpeedAlongPitch()
        {
            if (ball == null) return 0f;
            Rigidbody body = ball.GetComponent<Rigidbody>();
            Vector3 velocity = body != null ? body.linearVelocity : Vector3.zero;
            return Mathf.Max(0f, velocity.z);
        }

        /// <summary>Distance remaining along the pitch until the ball reaches the crease line.</summary>
        private float LongitudinalDistanceToCrease(Vector3 ballPosition)
        {
            float creaseZ = batterTransform != null ? batterTransform.position.z : 8.25f;
            return Mathf.Max(0f, creaseZ - ballPosition.z);
        }

        private TimingQuality ClassifyTiming(float timeToCrease)
        {
            // Downswing passes the hitting zone around 0.08s..0.18s after input;
            // bands broadened slightly so well-positioned mistimes stay readable.
            if (timeToCrease >= 0.06f && timeToCrease <= 0.21f) return TimingQuality.Perfect;
            if ((timeToCrease >= 0.03f && timeToCrease < 0.06f) || (timeToCrease > 0.21f && timeToCrease <= 0.29f))
                return TimingQuality.Good;
            if (timeToCrease > 0.29f) return TimingQuality.Early;
            return TimingQuality.Late;
        }

        private static string ShotName(ShotType shot)
        {
            return shot switch
            {
                ShotType.Defence => "Defence",
                ShotType.StraightDrive => "Straight drive",
                ShotType.CoverDrive => "Cover drive",
                ShotType.Pull => "Pull",
                ShotType.Cut => "Cut",
                ShotType.LoftedDrive => "Lofted drive",
                ShotType.Hook => "Hook",
                ShotType.Sweep => "Sweep",
                ShotType.LateDefence => "Late defence",
                _ => "Shot",
            };
        }

        private static int StyleIndexFor(ShotType shot)
        {
            return shot switch
            {
                ShotType.Defence => 0,
                ShotType.StraightDrive => 1,
                ShotType.CoverDrive => 2,
                ShotType.Pull => 3,
                ShotType.Cut => 5,
                ShotType.LoftedDrive => 6,
                ShotType.Hook => 4,
                ShotType.Sweep => 7,
                ShotType.LateDefence => 8,
                _ => 0,
            };
        }

        /// <summary>
        /// Exit direction for each shot. Bowler is at -Z, keeper at +Z;
        /// off side is -X, leg side is +X.
        /// </summary>
        private static Vector3 DirectionFor(ShotType shot)
        {
            return shot switch
            {
                ShotType.Defence => new Vector3(0f, 0.06f, -0.98f).normalized,
                ShotType.StraightDrive => new Vector3(0f, 0.10f, -0.99f).normalized,
                ShotType.CoverDrive => new Vector3(-0.55f, 0.18f, -0.82f).normalized,
                ShotType.LoftedDrive => new Vector3(-0.15f, 0.65f, -0.74f).normalized,
                ShotType.Pull => new Vector3(0.88f, 0.25f, -0.35f).normalized,
                ShotType.Cut => new Vector3(-0.92f, 0.18f, 0.08f).normalized,
                ShotType.Hook => new Vector3(0.78f, 0.62f, 0.25f).normalized,
                ShotType.Sweep => new Vector3(0.75f, 0.22f, -0.62f).normalized,
                ShotType.LateDefence => new Vector3(0.35f, 0.06f, 0.45f).normalized,
                _ => new Vector3(0f, 0.08f, -0.98f).normalized,
            };
        }

        /// <summary>
        /// Aim assist: rotates the horizontal (x, z) exit direction around Y by up to ±35°
        /// for <paramref name="aimOffsetX"/> in [-1, 1]. Positive aim turns toward the leg
        /// side (+X). The vertical component is preserved; the result is renormalized.
        /// </summary>
        private static Vector3 ApplyAimOffset(Vector3 direction, float aimOffsetX)
        {
            float aim = Mathf.Clamp(aimOffsetX, -1f, 1f);
            if (Mathf.Abs(aim) < 0.001f)
                return direction;

            Vector3 horizontal = new Vector3(direction.x, 0f, direction.z);
            if (horizontal.sqrMagnitude < 1e-6f)
                return direction;

            // Unity Y-rotation: positive angle turns -Z toward -X (off side), so negate
            // to make positive aimOffsetX turn toward the leg side (+X).
            horizontal = Quaternion.AngleAxis(-aim * 35f, Vector3.up) * horizontal;
            return new Vector3(horizontal.x, direction.y, horizontal.z).normalized;
        }

        /// <summary>
        /// Power-mode trajectory shaping: Defensive flattens the vertical component
        /// (y ×0.4); Lofted boosts it (y ×1.8); Balanced leaves the shot line untouched.
        /// The result is renormalized so speed stays controlled by <see cref="PowerModeSpeedScale"/>.
        /// </summary>
        private static Vector3 ApplyPowerModeLoft(Vector3 direction, ShotPowerMode powerMode)
        {
            switch (powerMode)
            {
                case ShotPowerMode.Defensive:
                    direction.y *= 0.4f;
                    return direction.normalized;
                case ShotPowerMode.Lofted:
                    direction.y *= 1.8f;
                    return direction.normalized;
                default:
                    return direction;
            }
        }

        /// <summary>Exit-speed multiplier per power mode (Balanced = 1.0 keeps legacy behaviour).</summary>
        private static float PowerModeSpeedScale(ShotPowerMode powerMode)
        {
            return powerMode switch
            {
                ShotPowerMode.Defensive => 0.55f,
                ShotPowerMode.Lofted => 1.1f,
                _ => 1f,
            };
        }

        /// <summary>
        /// Continuous swept test: does the moving blade segment sweep through the ball's
        /// swept path? Approximates the blade as a capsule (segment with radius
        /// max(halfWidth, thickness/2) + skin) and tests segment-segment closest approach
        /// over the sweep, sub-sampled to prevent tunneling at 28-38 m/s.
        /// </summary>
        private bool SweptContact(Segment prevBlade, Segment currBlade, Vector3 prevBall, Vector3 currBall)
        {
            float radius = Mathf.Max(bladeHalfWidth, bladeThickness * 0.5f) + contactSkin;

            const int steps = 4;
            for (int i = 0; i < steps; i++)
            {
                float t1 = (i + 1) / (float)steps;

                Vector3 ballA = Vector3.Lerp(prevBall, currBall, i / (float)steps);
                Vector3 ballB = Vector3.Lerp(prevBall, currBall, t1);
                Vector3 bladeA = Vector3.Lerp(prevBlade.A, currBlade.A, t1);
                Vector3 bladeB = Vector3.Lerp(prevBlade.B, currBlade.B, t1);

                float distance = SegmentSegmentDistance(bladeA, bladeB, ballA, ballB, out _);
                if (distance <= radius)
                    return true;
            }
            return false;
        }

        /// <summary>Closest distance between two segments (Ericson, Real-Time Collision Detection).</summary>
        private static float SegmentSegmentDistance(Vector3 p1, Vector3 q1, Vector3 p2, Vector3 q2, out float squared)
        {
            Vector3 d1 = q1 - p1;
            Vector3 d2 = q2 - p2;
            Vector3 r = p1 - p2;
            float a = Vector3.Dot(d1, d1);
            float e = Vector3.Dot(d2, d2);
            float f = Vector3.Dot(d2, r);
            float s, t;

            if (a <= 1e-8f && e <= 1e-8f)
            {
                s = 0f; t = 0f;
            }
            else if (a <= 1e-8f)
            {
                s = 0f;
                t = Mathf.Clamp01(f / e);
            }
            else
            {
                float c = Vector3.Dot(d1, r);
                if (e <= 1e-8f)
                {
                    t = 0f;
                    s = Mathf.Clamp01(-c / a);
                }
                else
                {
                    float b = Vector3.Dot(d1, d2);
                    float denom = a * e - b * b;
                    s = denom > 1e-8f ? Mathf.Clamp01((b * f - c * e) / denom) : 0f;
                    t = (b * s + f) / e;
                    if (t < 0f) { t = 0f; s = Mathf.Clamp01(-c / a); }
                    else if (t > 1f) { t = 1f; s = Mathf.Clamp01((b - c) / a); }
                }
            }

            Vector3 c1 = p1 + d1 * s;
            Vector3 c2 = p2 + d2 * t;
            squared = (c1 - c2).sqrMagnitude;
            return Mathf.Sqrt(squared);
        }
    }
}
