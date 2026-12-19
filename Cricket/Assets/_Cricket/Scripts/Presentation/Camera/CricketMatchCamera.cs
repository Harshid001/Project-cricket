using System.Collections;
using UnityEngine;

/// <summary>Player-relative camera rig for gameplay, bowling, batting, ball follow, and replay.</summary>
[RequireComponent(typeof(Camera))]
[DefaultExecutionOrder(200)]
public sealed class CricketMatchCamera : MonoBehaviour
{
    public enum CameraMode { Gameplay, Bowling, Batting, BallTracking, Replay }

    [Header("Scene targets")]
    [SerializeField] private Transform batter;
    [SerializeField] private Transform bowler;
    [SerializeField] private Transform pitch;
    [SerializeField] private Transform ballTarget;

    [Header("Gameplay / Batting framing (heights relative to ground/feet)")]
    [SerializeField, Min(1.5f)] private float behindBatter = 3.15f;
    [Tooltip("Lateral offset from the batter's line (+ is leg side).")]
    [SerializeField] private float gameplaySideOffset = 0.85f;
    [SerializeField, Min(0.8f)] private float gameplayHeight = 1.74f;
    [SerializeField, Range(35f, 75f)] private float gameplayFov = 42f;
    [SerializeField, Min(0.5f)] private float playerLookHeight = 0.85f;

    [Header("Camera modes")]
    [SerializeField, Min(2f)] private float bowlingSideDistance = 1.45f;
    [SerializeField, Min(2f)] private float bowlingBehindDistance = 4.65f;
    [SerializeField, Min(1f)] private float bowlingHeight = 2.05f;
    [SerializeField, Min(2f)] private float battingDistance = 3.15f;
    [SerializeField, Min(2f)] private float ballFollowDistance = 5.0f;
    [SerializeField, Min(1f)] private float replaySideDistance = 8.5f;
    [SerializeField, Range(35f, 75f)] private float actionFov = 48f;
    [SerializeField, Range(30f, 60f)] private float replayFov = 43f;

    [Header("Motion and clipping")]
    [SerializeField, Min(0.05f)] private float followSmoothTime = 0.22f;
    [SerializeField, Min(0.1f)] private float rotationSharpness = 7.5f;
    [SerializeField, Min(0.05f)] private float fovSharpness = 5f;
    [SerializeField, Min(0.5f)] private float minimumCameraHeight = 0.85f;
    [SerializeField, Min(0.4f)] private float playerSafetyRadius = 1.15f;
    [SerializeField, Min(0.01f)] private float nearClip = 0.1f;
    [SerializeField, Min(50f)] private float farClip = 400f;

    private Camera targetCamera;
    [SerializeField] private CameraMode mode = CameraMode.Gameplay;
    private Vector3 positionVelocity;
    private Vector3 pitchToBowler;
    private Vector3 pitchRight;
    private Vector3 basisAnchor; // Batter position at configure time; keeps camera yaw stable while A/S/D shuffles.
    private Vector3 smoothedTravelDirection = Vector3.forward;
    private bool hasTravelDirection;
    private Quaternion smoothedYawRotation = Quaternion.identity;
    private float smoothedPitchDegrees;
    private float originalTimeScale = 1f;
    private float originalFixedDeltaTime = 0.02f;
    private Coroutine replayRoutine;

    [Header("Batting framing")]
    [Tooltip("How much of the batter's lateral shuffle bleeds into the batting camera offset (0 = fully stable).")]
    [SerializeField, Range(0f, 1f)] private float battingLateralFollow = 0.48f;
    [SerializeField, Range(0f, 1f)] private float battingDepthFollow = 0.45f;

    public CameraMode CurrentMode => mode;

    /// <summary>Derives direction from the actual wicket ends, falling back to the pitch transform.</summary>
    public void Configure(Transform batterTarget, Transform bowlerTarget, Transform pitchTarget)
    {
        batter = batterTarget;
        bowler = bowlerTarget;
        pitch = pitchTarget;
        basisAnchor = batter != null ? batter.position : bowler != null ? bowler.position : Vector3.zero;
        DeriveGroundBasis();
        targetCamera = GetComponent<Camera>();
        ApplyCameraSettings();
        PlaceImmediately();
    }

    public void SetMode(CameraMode nextMode)
    {
        mode = nextMode;
        if (nextMode == CameraMode.Gameplay || nextMode == CameraMode.Bowling)
            hasTravelDirection = false;
    }

    public void FollowDelivery(Transform ball)
    {
        ballTarget = ball;
        hasTravelDirection = false;
        SetMode(CameraMode.Batting);
    }

    public void FollowShot(Transform ball)
    {
        ballTarget = ball;
        hasTravelDirection = false;
        SetMode(CameraMode.BallTracking);
    }

    public void ClearShot()
    {
        ballTarget = null;
        hasTravelDirection = false;
        if (mode != CameraMode.Gameplay) SetMode(CameraMode.Gameplay);
        if (Time.timeScale != 1f) RestoreTimeScale();
    }

    /// <summary>Optional impact replay: preserves the live ball and restores simulation time automatically.</summary>
    public void BeginImpactReplay(Transform ball)
    {
        ballTarget = ball;
        SetMode(CameraMode.Replay);
        if (replayRoutine != null) StopCoroutine(replayRoutine);
        replayRoutine = StartCoroutine(ReplaySlowMotion());
    }

    private void Awake()
    {
        targetCamera = GetComponent<Camera>();
        ApplyCameraSettings();
        if (batter == null) batter = FindTransform("Batter Placeholder");
        if (bowler == null) bowler = FindTransform("Bowler Placeholder");
        if (pitch == null) pitch = FindTransform("Pitch");
        basisAnchor = batter != null ? batter.position : Vector3.zero;
        DeriveGroundBasis();
        PlaceImmediately();
    }

    private void OnDisable()
    {
        if (Time.timeScale != 1f) RestoreTimeScale();
    }

    private void LateUpdate()
    {
        // When CricketCameraDirector takes over rendering by disabling this Camera,
        // avoid moving a disabled camera transform unnecessarily.
        if (targetCamera == null || !targetCamera.enabled) return;

        if ((batter == null || bowler == null) && (batter = FindTransform("Batter Placeholder")) != null)
        {
            bowler = FindTransform("Bowler Placeholder");
            pitch = FindTransform("Pitch");
            basisAnchor = batter.position;
            DeriveGroundBasis();
        }

        if (mode == CameraMode.Gameplay && batter != null)
        {
            // Keep prep anchor tracking the batter smoothly before delivery starts.
            basisAnchor = Vector3.Lerp(basisAnchor, batter.position, 1f - Mathf.Exp(-7f * Time.deltaTime));
        }

        UpdateSmoothedTravelDirection();

        Vector3 desiredPosition;
        Vector3 lookTarget;
        float fov;
        CalculatePose(out desiredPosition, out lookTarget, out fov);
        desiredPosition = EnforceSafety(desiredPosition);

        float smoothTime = mode == CameraMode.BallTracking || mode == CameraMode.Bowling
            ? Mathf.Min(followSmoothTime, 0.16f)
            : followSmoothTime;

        Vector3 nextPos = Vector3.SmoothDamp(transform.position, desiredPosition,
            ref positionVelocity, smoothTime);
        nextPos = EnforceSafety(nextPos);
        transform.position = nextPos;

        Vector3 lookDirection = lookTarget - transform.position;
        if (lookDirection.sqrMagnitude > 0.001f)
        {
            Vector3 normalized = lookDirection.normalized;
            float desiredYaw = Mathf.Atan2(normalized.x, normalized.z) * Mathf.Rad2Deg;
            float desiredPitch = -Mathf.Asin(Mathf.Clamp(normalized.y, -0.92f, 0.92f)) * Mathf.Rad2Deg;
            float currentYaw = smoothedYawRotation.eulerAngles.y;
            if (Mathf.Abs(Mathf.DeltaAngle(currentYaw, desiredYaw)) > 175f)
                smoothedYawRotation = Quaternion.Euler(0f, currentYaw + 5f, 0f);
            float rotAlpha = 1f - Mathf.Exp(-rotationSharpness * Time.deltaTime);
            smoothedYawRotation = Quaternion.Slerp(smoothedYawRotation, Quaternion.Euler(0f, desiredYaw, 0f), rotAlpha);
            smoothedPitchDegrees = Mathf.Lerp(smoothedPitchDegrees, desiredPitch, rotAlpha);
            transform.rotation = smoothedYawRotation * Quaternion.Euler(smoothedPitchDegrees, 0f, 0f);
        }
        targetCamera.fieldOfView = Mathf.Lerp(targetCamera.fieldOfView, fov,
            1f - Mathf.Exp(-fovSharpness * Time.deltaTime));
    }

    private void DeriveGroundBasis()
    {
        Vector3 direction = Vector3.zero;
        if (batter != null && bowler != null)
        {
            Vector3 anchor = basisAnchor != Vector3.zero ? basisAnchor : batter.position;
            direction = Vector3.ProjectOnPlane(bowler.position - anchor, Vector3.up);
            if (direction.sqrMagnitude < 0.001f)
                direction = Vector3.ProjectOnPlane(bowler.position - batter.position, Vector3.up);
        }
        if (direction.sqrMagnitude < 0.001f && pitch != null)
            direction = Vector3.ProjectOnPlane(pitch.forward, Vector3.up);
        if (direction.sqrMagnitude < 0.001f) direction = Vector3.back;
        pitchToBowler = direction.normalized;
        // Cross(up, pitchToBowler): when pitchToBowler is -Z, pitchRight is -X (off side).
        // Negate to get +X (leg side) so gameplaySideOffset matches the +X convention.
        pitchRight = -Vector3.Cross(Vector3.up, pitchToBowler).normalized;
        if (pitchRight.sqrMagnitude < 0.001f) pitchRight = Vector3.right;
    }

    private void CalculatePose(out Vector3 position, out Vector3 target, out float fov)
    {
        Vector3 batterGround = ResolveGroundPos(batter, new Vector3(0.25f, 0f, 8.25f));
        Vector3 bowlerGround = ResolveGroundPos(bowler, batterGround + pitchToBowler * 22f);
        Vector3 batterFocus = batterGround + Vector3.up * playerLookHeight;
        Vector3 bowlerFocus = bowlerGround + Vector3.up * playerLookHeight;
        Vector3 wicketMidpoint = (batterFocus + bowlerFocus) * 0.5f;

        switch (mode)
        {
            case CameraMode.Gameplay:
            {
                Vector3 anchorGround = basisAnchor != Vector3.zero && batter != null
                    ? ResolveGroundPos(batter, basisAnchor)
                    : batterGround;
                position = anchorGround
                    - pitchToBowler * behindBatter
                    + pitchRight * gameplaySideOffset
                    + Vector3.up * gameplayHeight;
                target = anchorGround + pitchToBowler * 14f + Vector3.up * 0.72f - pitchRight * 0.1f;
                fov = gameplayFov;
                return;
            }

            case CameraMode.Bowling:
            {
                // Behind and slightly to the side of the bowler, showing full run-up body plus distant batter.
                position = bowlerGround
                    + pitchToBowler * bowlingBehindDistance
                    + pitchRight * bowlingSideDistance
                    + Vector3.up * bowlingHeight;
                target = Vector3.Lerp(batterFocus, bowlerFocus, 0.16f);
                fov = actionFov;
                return;
            }

            case CameraMode.Batting:
            {
                Vector3 anchorGround = basisAnchor != Vector3.zero && batter != null
                    ? ResolveGroundPos(batter, basisAnchor)
                    : batterGround;
                Vector3 delta = batterGround - anchorGround;
                Vector3 lateral = Vector3.ProjectOnPlane(delta, pitchToBowler) * battingLateralFollow;
                float depthAlong = Mathf.Clamp(Vector3.Dot(delta, pitchToBowler) * battingDepthFollow, -0.6f, 1.0f);

                position = anchorGround
                    - pitchToBowler * (battingDistance - depthAlong)
                    + pitchRight * gameplaySideOffset
                    + lateral
                    + Vector3.up * gameplayHeight;

                Vector3 pitchFocus = anchorGround + pitchToBowler * 14f + Vector3.up * 0.72f - pitchRight * 0.1f;
                if (ballTarget != null)
                {
                    float distToBatter = Vector3.Distance(ballTarget.position, batterGround);
                    float taper = Mathf.SmoothStep(0.6f, 4.0f, distToBatter);
                    Vector3 aimBall = ballTarget.position;
                    aimBall.y = Mathf.Max(anchorGround.y + 0.35f, aimBall.y);
                    target = Vector3.Lerp(pitchFocus, aimBall, 0.36f * taper);
                }
                else
                {
                    target = pitchFocus;
                }
                fov = gameplayFov;
                return;
            }

            case CameraMode.BallTracking:
            {
                Vector3 ballPosition = ballTarget != null ? ballTarget.position : wicketMidpoint;
                Vector3 travelDirection = hasTravelDirection ? smoothedTravelDirection : pitchToBowler;
                Vector3 sideDirection = Vector3.Cross(Vector3.up, travelDirection);
                if (sideDirection.sqrMagnitude < 1e-4f) sideDirection = pitchRight;
                sideDirection.Normalize();

                float speed = ballTarget != null && ballTarget.TryGetComponent<Rigidbody>(out Rigidbody body)
                    ? body.linearVelocity.magnitude : 15f;
                float distance = Mathf.Clamp(ballFollowDistance + Vector3.Distance(ballPosition, batterFocus) * 0.08f, ballFollowDistance, 9.2f);
                float height = Mathf.Clamp(2.05f + Mathf.Max(0f, ballPosition.y) * 0.38f, 2.05f, 6.0f);
                position = ballPosition - travelDirection * distance + sideDirection * 0.95f + Vector3.up * height;

                Vector3 lead = ballPosition + travelDirection * Mathf.Clamp(speed * 0.1f, 0f, 2.5f);
                target = new Vector3(lead.x, Mathf.Max(0.38f, ballPosition.y * 0.9f + 0.18f), lead.z);
                fov = Mathf.Clamp(52f + speed * 0.22f, 52f, 62f);
                return;
            }

            default: // Replay
            {
                Vector3 replayFocus = ballTarget != null ? Vector3.Lerp(batterFocus, ballTarget.position, 0.5f) : wicketMidpoint;
                target = replayFocus;
                position = replayFocus + pitchRight * replaySideDistance - pitchToBowler * 2.5f + Vector3.up * 3.0f;
                fov = replayFov;
                return;
            }
        }
    }

    private void UpdateSmoothedTravelDirection()
    {
        if (ballTarget == null)
            return;

        if (!ballTarget.TryGetComponent<Rigidbody>(out Rigidbody body))
            return;

        Vector3 flat = Vector3.ProjectOnPlane(body.linearVelocity, Vector3.up);
        if (flat.sqrMagnitude <= 2.25f)
            return;

        Vector3 dir = flat.normalized;
        if (!hasTravelDirection)
        {
            smoothedTravelDirection = dir;
            hasTravelDirection = true;
        }
        else
        {
            smoothedTravelDirection = Vector3.Slerp(smoothedTravelDirection, dir, 1f - Mathf.Exp(-8.5f * Time.deltaTime)).normalized;
        }
    }

    private static Vector3 ResolveGroundPos(Transform player, Vector3 fallback)
    {
        if (player == null)
            return fallback;

        Vector3 pos = player.position;
        if (pos.y > 0.45f && pos.y < 1.35f)
            pos.y -= 0.9f;
        return pos;
    }

    private Vector3 EnforceSafety(Vector3 pos)
    {
        pos.y = Mathf.Max(minimumCameraHeight, pos.y);
        PushOutOfPlayer(ref pos, batter);
        PushOutOfPlayer(ref pos, bowler);
        return pos;
    }

    private void PushOutOfPlayer(ref Vector3 camPos, Transform player)
    {
        if (player == null)
            return;
        Vector3 feet = ResolveGroundPos(player, player.position);
        if (camPos.y < feet.y - 0.1f || camPos.y > feet.y + 2.25f)
            return;

        float dx = camPos.x - feet.x;
        float dz = camPos.z - feet.z;
        float distSq = dx * dx + dz * dz;
        if (distSq >= playerSafetyRadius * playerSafetyRadius)
            return;

        if (distSq > 1e-5f)
        {
            float scale = playerSafetyRadius / Mathf.Sqrt(distSq);
            camPos.x = feet.x + dx * scale;
            camPos.z = feet.z + dz * scale;
        }
        else
        {
            camPos.x = feet.x + playerSafetyRadius;
        }
    }

    private void PlaceImmediately()
    {
        if (targetCamera == null) return;
        CalculatePose(out Vector3 position, out Vector3 target, out float fov);
        position = EnforceSafety(position);
        Vector3 dir = target - position;
        if (dir.sqrMagnitude < 1e-4f) dir = Vector3.forward;
        Vector3 norm = dir.normalized;
        float yaw = Mathf.Atan2(norm.x, norm.z) * Mathf.Rad2Deg;
        float pitch = -Mathf.Asin(Mathf.Clamp(norm.y, -0.92f, 0.92f)) * Mathf.Rad2Deg;
        smoothedYawRotation = Quaternion.Euler(0f, yaw, 0f);
        smoothedPitchDegrees = pitch;
        transform.SetPositionAndRotation(position, smoothedYawRotation * Quaternion.Euler(smoothedPitchDegrees, 0f, 0f));
        targetCamera.fieldOfView = fov;
    }

    private void ApplyCameraSettings()
    {
        if (targetCamera == null) return;
        targetCamera.nearClipPlane = nearClip;
        targetCamera.farClipPlane = farClip;
        targetCamera.fieldOfView = gameplayFov;
        targetCamera.enabled = true;
    }

    private IEnumerator ReplaySlowMotion()
    {
        originalTimeScale = Time.timeScale;
        originalFixedDeltaTime = Time.fixedDeltaTime;
        Time.timeScale = originalTimeScale * 0.38f;
        Time.fixedDeltaTime = originalFixedDeltaTime * 0.38f;
        yield return new WaitForSecondsRealtime(0.9f);
        RestoreTimeScale();
        mode = CameraMode.BallTracking;
        replayRoutine = null;
    }

    private void RestoreTimeScale()
    {
        Time.timeScale = originalTimeScale > 0f ? originalTimeScale : 1f;
        Time.fixedDeltaTime = originalFixedDeltaTime > 0f ? originalFixedDeltaTime : 0.02f;
    }

    private static Transform FindTransform(string objectName)
    {
        GameObject found = GameObject.Find(objectName);
        return found != null ? found.transform : null;
    }
}
