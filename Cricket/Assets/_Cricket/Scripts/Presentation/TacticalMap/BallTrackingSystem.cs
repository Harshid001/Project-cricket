using System;
using System.Collections.Generic;
using UnityEngine;

namespace CricketGame.Presentation.TacticalMap
{
    public enum BallTrackingState
    {
        Idle,
        Delivery,
        Pitched,
        HitGround,
        HitLofted,
        Fielding,
        Boundary,
        Stopped
    }

    /// <summary>
    /// Tracks the actual gameplay ball (CricketBallActor's Rigidbody) in LateUpdate and
    /// renders a distance-scaled glowing indicator around it, a color-coded trajectory
    /// trail (LineRenderer), and a pitch bounce marker. Detects delivery/bounce/bat-hit/
    /// lofted/boundary states automatically from physics velocity, and also exposes
    /// explicit notification methods so the match controller can drive it precisely.
    /// </summary>
    public sealed class BallTrackingSystem : MonoBehaviour
    {
        [Header("Existing Gameplay Ball")]
        [Tooltip("Assign the actual cricket ball Transform. Auto-resolved from CricketStadiumMatchController when null.")]
        [SerializeField] private Transform ballTransform;
        [SerializeField] private Rigidbody ballRigidbody;

        [Header("Field Reference")]
        [SerializeField] private TacticalCameraController tacticalCamera;
        [Tooltip("Center of the cricket pitch (used for boundary distance checks).")]
        [SerializeField] private Transform pitchCenterReference;
        [SerializeField] private float groundYLevel = 0f;
        [SerializeField] private float boundaryRadius = 68f;

        [Header("Glow Indicator Settings")]
        [SerializeField] private Color deliveryColor = new Color(1f, 0.25f, 0.2f, 0.9f);
        [SerializeField] private Color pitchedColor = new Color(1f, 0.8f, 0.1f, 0.95f);
        [SerializeField] private Color hitColor = new Color(0.15f, 0.95f, 1f, 0.95f);
        [SerializeField] private float baseIndicatorRadius = 0.55f;
        [SerializeField] private float distanceScaleFactor = 0.022f;
        [SerializeField] private float pulseSpeed = 5f;

        [Header("Trajectory Trail Settings")]
        [SerializeField] private int maxTrailPoints = 220;
        [SerializeField] private float minPointSpacing = 0.35f;
        [SerializeField] private float baseTrailWidth = 0.28f;

        [Header("Automatic Physics Detection Thresholds")]
        [SerializeField] private float movingSpeedThreshold = 2.0f;
        [SerializeField] private float stoppedSpeedThreshold = 0.35f;
        [SerializeField] private float bounceHeightThreshold = 0.35f;
        [SerializeField] private float loftedHeightThreshold = 2.2f;
        [SerializeField] private float batHitDirectionDotThreshold = 0.25f;
        [SerializeField] private float batHitMinSpeed = 6.0f;

        public Transform BallTransform => ballTransform;
        public BallTrackingState CurrentState { get; private set; } = BallTrackingState.Idle;
        public float CurrentSpeedKmh { get; private set; }
        public float CurrentHeightMeters { get; private set; }
        public Vector3 CurrentWorldPosition => ballTransform != null ? ballTransform.position : Vector3.zero;
        public bool TrailVisible { get; private set; } = true;

        public event Action<BallTrackingState> OnStateChanged;
        public event Action<Vector3> OnBallBounced;
        public event Action<Vector3> OnBatImpact;
        public event Action OnBoundaryReached;
        public event Action OnWicketEvent;

        private GameObject glowHaloObject;
        private Material glowMaterial;

        private GameObject bounceMarkerObject;
        private LineRenderer trailRenderer;
        private readonly List<Vector3> trailPoints = new List<Vector3>(256);

        private Vector3 lastPosition;
        private Vector3 lastVelocity;
        private bool hasBouncedThisDelivery;
        private bool hasBeenHitThisDelivery;
        private bool visualsActive = false;

        private void Awake()
        {
            if (ballTransform != null && ballRigidbody == null)
                ballRigidbody = ballTransform.GetComponent<Rigidbody>();

            CreateVisualHelpers();
            if (ballTransform != null)
                lastPosition = ballTransform.position;
        }

        private void OnDestroy()
        {
            if (glowMaterial != null) Destroy(glowMaterial);
        }

        private void LateUpdate()
        {
            if (ballTransform == null) return;

            Vector3 pos = ballTransform.position;
            Vector3 vel = GetBallVelocity(pos, Time.deltaTime);
            float speedMs = vel.magnitude;

            CurrentSpeedKmh = speedMs * 3.6f;
            CurrentHeightMeters = Mathf.Max(0f, pos.y - groundYLevel);

            UpdateAutomaticStateDetection(pos, vel, speedMs);
            UpdateTrail(pos);
            UpdateVisualIndicator(pos);

            lastPosition = pos;
            lastVelocity = vel;
        }

        private Vector3 GetBallVelocity(Vector3 currentPos, float dt)
        {
            if (ballRigidbody != null)
            {
#if UNITY_6000_0_OR_NEWER
                return ballRigidbody.linearVelocity;
#else
                return ballRigidbody.velocity;
#endif
            }
            return dt > 0.0001f ? (currentPos - lastPosition) / dt : Vector3.zero;
        }

        private void UpdateAutomaticStateDetection(Vector3 pos, Vector3 vel, float speedMs)
        {
            // Transition into Delivery when the ball starts moving fast.
            if ((CurrentState == BallTrackingState.Idle || CurrentState == BallTrackingState.Stopped || CurrentState == BallTrackingState.Boundary)
                && speedMs > movingSpeedThreshold)
            {
                BeginNewDeliveryTrack();
            }

            // Pitch bounce: Y velocity flips from downward to upward near the ground.
            if (!hasBouncedThisDelivery && CurrentState == BallTrackingState.Delivery)
            {
                if (lastVelocity.y < -1.0f && vel.y > 0.25f && CurrentHeightMeters <= bounceHeightThreshold)
                {
                    hasBouncedThisDelivery = true;
                    PlaceBounceMarker(new Vector3(pos.x, groundYLevel + 0.04f, pos.z));
                    SetState(BallTrackingState.Pitched);
                    OnBallBounced?.Invoke(pos);
                }
            }

            // Bat impact: sudden horizontal deflection at speed.
            if (!hasBeenHitThisDelivery && (CurrentState == BallTrackingState.Delivery || CurrentState == BallTrackingState.Pitched))
            {
                Vector3 prevHoriz = new Vector3(lastVelocity.x, 0f, lastVelocity.z);
                Vector3 currHoriz = new Vector3(vel.x, 0f, vel.z);

                if (prevHoriz.sqrMagnitude > 4f && currHoriz.sqrMagnitude > batHitMinSpeed * batHitMinSpeed)
                {
                    float dot = Vector3.Dot(prevHoriz.normalized, currHoriz.normalized);
                    if (dot < batHitDirectionDotThreshold)
                    {
                        hasBeenHitThisDelivery = true;
                        bool lofted = vel.y > 4.5f || CurrentHeightMeters > loftedHeightThreshold;
                        SetState(lofted ? BallTrackingState.HitLofted : BallTrackingState.HitGround);
                        OnBatImpact?.Invoke(pos);
                    }
                }
            }

            // Upgrade a ground hit to lofted if the ball rises high.
            if (CurrentState == BallTrackingState.HitGround && CurrentHeightMeters > loftedHeightThreshold)
                SetState(BallTrackingState.HitLofted);

            // Boundary check.
            if (CurrentState != BallTrackingState.Boundary && CurrentState != BallTrackingState.Idle)
            {
                Vector3 center = pitchCenterReference != null ? pitchCenterReference.position : Vector3.zero;
                float planarDist = Vector2.Distance(new Vector2(pos.x, pos.z), new Vector2(center.x, center.z));
                if (planarDist >= boundaryRadius)
                {
                    SetState(BallTrackingState.Boundary);
                    OnBoundaryReached?.Invoke();
                }
            }

            // Stopped check.
            if (CurrentState != BallTrackingState.Idle && CurrentState != BallTrackingState.Stopped && speedMs < stoppedSpeedThreshold)
                SetState(BallTrackingState.Stopped);
        }

        private void UpdateTrail(Vector3 pos)
        {
            if (trailRenderer == null) return;

            bool shouldShow = visualsActive && TrailVisible && trailPoints.Count > 1;
            trailRenderer.enabled = shouldShow;

            if (CurrentState == BallTrackingState.Idle || CurrentState == BallTrackingState.Stopped)
                return;

            if (trailPoints.Count == 0 || Vector3.Distance(trailPoints[trailPoints.Count - 1], pos) >= minPointSpacing)
            {
                if (trailPoints.Count >= maxTrailPoints)
                    trailPoints.RemoveAt(0);
                trailPoints.Add(pos);
                trailRenderer.positionCount = trailPoints.Count;
                trailRenderer.SetPositions(trailPoints.ToArray());
            }

            // Scale trail width with camera distance so it stays legible zoomed out.
            float camDist = tacticalCamera != null ? tacticalCamera.CurrentDistance : 60f;
            float width = Mathf.Clamp(baseTrailWidth + camDist * 0.004f, baseTrailWidth, 1.1f);
            trailRenderer.startWidth = width;
            trailRenderer.endWidth = width * 0.25f;
        }

        private void UpdateVisualIndicator(Vector3 pos)
        {
            if (glowHaloObject == null) return;
            glowHaloObject.SetActive(visualsActive);
            if (!visualsActive) return;

            glowHaloObject.transform.position = pos;

            float camDist = tacticalCamera != null ? tacticalCamera.CurrentDistance : 60f;
            float pulse = 1f + 0.14f * Mathf.Sin(Time.unscaledTime * pulseSpeed);
            float scale = (baseIndicatorRadius + camDist * distanceScaleFactor) * pulse;
            glowHaloObject.transform.localScale = Vector3.one * scale;

            Color targetColor = CurrentState switch
            {
                BallTrackingState.HitGround or BallTrackingState.HitLofted => hitColor,
                BallTrackingState.Pitched => pitchedColor,
                _ => deliveryColor
            };

            if (glowMaterial != null)
                glowMaterial.color = targetColor;
        }

        private void PlaceBounceMarker(Vector3 position)
        {
            if (bounceMarkerObject == null) return;
            bounceMarkerObject.transform.position = position;
            bounceMarkerObject.SetActive(visualsActive);
        }

        private void SetState(BallTrackingState newState)
        {
            if (CurrentState == newState) return;
            CurrentState = newState;
            OnStateChanged?.Invoke(newState);
        }

        // --- Public Gameplay Event Hooks (call from the match controller for precise events) ---

        public void BeginNewDeliveryTrack()
        {
            ClearTrail();
            hasBouncedThisDelivery = false;
            hasBeenHitThisDelivery = false;
            SetState(BallTrackingState.Delivery);
        }

        public void NotifyBatHit(bool isLofted)
        {
            hasBeenHitThisDelivery = true;
            SetState(isLofted ? BallTrackingState.HitLofted : BallTrackingState.HitGround);
            OnBatImpact?.Invoke(CurrentWorldPosition);
        }

        public void NotifyFielded() => SetState(BallTrackingState.Fielding);

        public void NotifyBoundary()
        {
            SetState(BallTrackingState.Boundary);
            OnBoundaryReached?.Invoke();
        }

        public void NotifyWicket() => OnWicketEvent?.Invoke();

        public void ClearTrail()
        {
            trailPoints.Clear();
            if (trailRenderer != null) trailRenderer.positionCount = 0;
            if (bounceMarkerObject != null) bounceMarkerObject.SetActive(false);
        }

        public void SetTrailVisible(bool visible)
        {
            TrailVisible = visible;
            if (trailRenderer != null)
                trailRenderer.enabled = visualsActive && visible && trailPoints.Count > 1;
        }

        public void SetTacticalVisualsActive(bool active)
        {
            visualsActive = active;
            if (glowHaloObject != null) glowHaloObject.SetActive(active);
            if (trailRenderer != null)
                trailRenderer.enabled = active && TrailVisible && trailPoints.Count > 1;
            if (bounceMarkerObject != null)
                bounceMarkerObject.SetActive(active && hasBouncedThisDelivery);
        }

        public void BindBall(Transform ball, Rigidbody body)
        {
            ballTransform = ball;
            ballRigidbody = body != null ? body : ball != null ? ball.GetComponent<Rigidbody>() : null;
            if (ballTransform != null)
                lastPosition = ballTransform.position;
        }

        /// <summary>Runtime wiring for the TacticalMapBootstrapper.</summary>
        public void Initialize(TacticalCameraController camera, Transform pitchCenter, float boundary)
        {
            tacticalCamera = camera;
            pitchCenterReference = pitchCenter;
            boundaryRadius = boundary;
        }

        private void CreateVisualHelpers()
        {
            Shader unlitShader = Shader.Find("Universal Render Pipeline/Unlit")
                              ?? Shader.Find("Sprites/Default")
                              ?? Shader.Find("Unlit/Color");

            // 1. Glowing halo sphere around the actual ball (no collider).
            glowHaloObject = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            glowHaloObject.name = "BallTacticalGlowIndicator";
            glowHaloObject.transform.SetParent(transform, false);
            Destroy(glowHaloObject.GetComponent<Collider>());

            var glowRenderer = glowHaloObject.GetComponent<Renderer>();
            glowMaterial = new Material(unlitShader);
            glowMaterial.color = deliveryColor;
            glowRenderer.sharedMaterial = glowMaterial;
            glowRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            glowRenderer.receiveShadows = false;

            // 2. Pitch bounce ring marker.
            bounceMarkerObject = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            bounceMarkerObject.name = "BallBounceMarker";
            bounceMarkerObject.transform.SetParent(transform, false);
            bounceMarkerObject.transform.localScale = new Vector3(0.75f, 0.02f, 0.75f);
            Destroy(bounceMarkerObject.GetComponent<Collider>());

            var bounceRenderer = bounceMarkerObject.GetComponent<Renderer>();
            var bounceMat = new Material(unlitShader) { color = pitchedColor };
            bounceRenderer.sharedMaterial = bounceMat;
            bounceRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            bounceMarkerObject.SetActive(false);

            // 3. Trajectory LineRenderer.
            GameObject trailObj = new GameObject("BallTrajectoryTrail");
            trailObj.transform.SetParent(transform, false);
            trailRenderer = trailObj.AddComponent<LineRenderer>();
            trailRenderer.useWorldSpace = true;
            trailRenderer.numCapVertices = 4;
            trailRenderer.numCornerVertices = 4;
            trailRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            trailRenderer.receiveShadows = false;
            trailRenderer.material = new Material(unlitShader);

            Gradient grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(new Color(1f, 0.35f, 0.2f), 0f), new GradientColorKey(new Color(0.2f, 0.95f, 1f), 1f) },
                new[] { new GradientAlphaKey(0.25f, 0f), new GradientAlphaKey(0.95f, 1f) });
            trailRenderer.colorGradient = grad;
        }
    }
}
