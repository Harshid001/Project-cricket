using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace CricketGame.Presentation.TacticalMap
{
    /// <summary>
    /// Elevated isometric tactical overview camera. Orbits around the pitch center
    /// derived from the two wicket ends, with zoom, soft ball-follow bias, and
    /// smoothed pose updates. Runs alongside (not instead of) the gameplay
    /// <see cref="CricketCameraDirector"/> rig; the <see cref="CameraSwitcher"/>
    /// owns enabling/disabling this camera.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public sealed class TacticalCameraController : MonoBehaviour
    {
        [Header("Existing World References")]
        [Tooltip("Striker-end wicket Transform (Wicket_Striker) in the existing scene.")]
        [SerializeField] private Transform strikerWicket;
        [Tooltip("Bowler-end wicket Transform (Wicket_Bowler) in the existing scene.")]
        [SerializeField] private Transform nonStrikerWicket;
        [Tooltip("Actual gameplay cricket ball Transform.")]
        [SerializeField] private Transform ballTransform;

        [Header("Isometric Perspective Settings")]
        [Range(45f, 65f)]
        [SerializeField] private float defaultPitchAngle = 55f;
        [SerializeField] private float minPitchAngle = 45f;
        [SerializeField] private float maxPitchAngle = 65f;
        [SerializeField] private float defaultYawAngle = 35f;

        [Header("Zoom & Framing")]
        [SerializeField] private float defaultDistance = 95f;
        [SerializeField] private float minDistance = 22f;
        [SerializeField] private float maxDistance = 165f;
        [SerializeField] private float zoomSpeed = 28f;
        [SerializeField] private float orbitSpeed = 0.25f;
        [SerializeField] private float keyboardOrbitSpeed = 65f;

        [Header("Smoothing & Ball Bias")]
        [SerializeField] private float positionSmoothTime = 0.18f;
        [SerializeField] private float rotationLerpSpeed = 8f;
        [SerializeField] private bool followBallBias = true;
        [Tooltip("How far (0-0.5) the camera focus shifts toward the ball while keeping the pitch framed.")]
        [Range(0f, 0.5f)]
        [SerializeField] private float ballBiasWeight = 0.28f;
        [SerializeField] private float maxFocusOffsetFromPitch = 38f;

        public Camera TacticalCamera { get; private set; }
        public float CurrentDistance => currentDistance;
        public float MinDistance => minDistance;
        public float MaxDistance => maxDistance;
        public float NormalizedZoom => Mathf.InverseLerp(minDistance, maxDistance, currentDistance);
        public bool FollowBallBias
        {
            get => followBallBias;
            set => followBallBias = value;
        }
        public bool InputEnabled { get; set; } = true;

        private float targetYaw;
        private float targetPitch;
        private float targetDistance;

        private float currentYaw;
        private float currentPitch;
        private float currentDistance;

        private Vector3 currentFocusPoint;
        private Vector3 focusVelocity;
        private Vector3 positionVelocity;

        private Vector2 lastPointerPosition;
        private bool isDraggingOrbit;

        private void Awake()
        {
            TacticalCamera = GetComponent<Camera>();
            targetYaw = currentYaw = defaultYawAngle;
            targetPitch = currentPitch = defaultPitchAngle;
            targetDistance = currentDistance = Mathf.Clamp(defaultDistance, minDistance, maxDistance);
            currentFocusPoint = GetPitchCenter();
        }

        private void LateUpdate()
        {
            if (TacticalCamera == null || !TacticalCamera.enabled)
                return;

            if (InputEnabled)
                HandleOrbitAndZoomInput();

            UpdateCameraTransform(Time.unscaledDeltaTime);
        }

        public Vector3 GetPitchCenter()
        {
            if (strikerWicket != null && nonStrikerWicket != null)
                return (strikerWicket.position + nonStrikerWicket.position) * 0.5f;
            if (strikerWicket != null) return strikerWicket.position;
            return Vector3.zero;
        }

        public void SetPitchBounds(Transform striker, Transform nonStriker)
        {
            strikerWicket = striker;
            nonStrikerWicket = nonStriker;
            currentFocusPoint = GetPitchCenter();
        }

        public void SetBallTarget(Transform ball) => ballTransform = ball;

        public void SetZoomNormalized(float normalized)
        {
            targetDistance = Mathf.Lerp(minDistance, maxDistance, Mathf.Clamp01(normalized));
        }

        public void ResetView()
        {
            targetYaw = defaultYawAngle;
            targetPitch = defaultPitchAngle;
            targetDistance = Mathf.Clamp(defaultDistance, minDistance, maxDistance);
        }

        public void SnapToTargetPose()
        {
            currentYaw = targetYaw;
            currentPitch = targetPitch;
            currentDistance = targetDistance;
            currentFocusPoint = ComputeDesiredFocus();

            Quaternion rot = Quaternion.Euler(currentPitch, currentYaw, 0f);
            Vector3 desiredPos = currentFocusPoint - (rot * Vector3.forward * currentDistance);
            transform.SetPositionAndRotation(desiredPos, rot);
            focusVelocity = Vector3.zero;
            positionVelocity = Vector3.zero;
        }

        public void GetTargetPose(out Vector3 targetPosition, out Quaternion targetRotation)
        {
            Vector3 focus = ComputeDesiredFocus();
            targetRotation = Quaternion.Euler(targetPitch, targetYaw, 0f);
            targetPosition = focus - (targetRotation * Vector3.forward * targetDistance);
        }

        private Vector3 ComputeDesiredFocus()
        {
            Vector3 pitchCenter = GetPitchCenter();

            if (!followBallBias || ballTransform == null)
                return pitchCenter;

            Vector3 ballFlat = new Vector3(ballTransform.position.x, pitchCenter.y, ballTransform.position.z);
            Vector3 offset = (ballFlat - pitchCenter) * ballBiasWeight;
            offset = Vector3.ClampMagnitude(offset, maxFocusOffsetFromPitch);
            return pitchCenter + offset;
        }

        private void UpdateCameraTransform(float dt)
        {
            if (dt <= 0f) return;

            Vector3 desiredFocus = ComputeDesiredFocus();
            currentFocusPoint = Vector3.SmoothDamp(
                currentFocusPoint, desiredFocus, ref focusVelocity, positionSmoothTime, Mathf.Infinity, dt);

            float rotT = 1f - Mathf.Exp(-rotationLerpSpeed * dt);
            currentYaw = Mathf.LerpAngle(currentYaw, targetYaw, rotT);
            currentPitch = Mathf.Lerp(currentPitch, targetPitch, rotT);
            currentDistance = Mathf.Lerp(currentDistance, targetDistance, rotT);

            Quaternion targetRot = Quaternion.Euler(currentPitch, currentYaw, 0f);
            Vector3 desiredPos = currentFocusPoint - (targetRot * Vector3.forward * currentDistance);

            transform.position = Vector3.SmoothDamp(
                transform.position, desiredPos, ref positionVelocity, positionSmoothTime * 0.65f, Mathf.Infinity, dt);

            Quaternion lookRot = Quaternion.LookRotation((currentFocusPoint - transform.position).normalized, Vector3.up);
            transform.rotation = Quaternion.Slerp(transform.rotation, lookRot, rotT);
        }

        private void HandleOrbitAndZoomInput()
        {
            float scrollDelta = 0f;
            float keyYaw = 0f;

#if ENABLE_INPUT_SYSTEM
            var mouse = Mouse.current;
            if (mouse != null)
            {
                scrollDelta = mouse.scroll.ReadValue().y * 0.01f;
                if (mouse.rightButton.isPressed || mouse.middleButton.isPressed)
                {
                    Vector2 delta = mouse.delta.ReadValue();
                    targetYaw += delta.x * orbitSpeed;
                    targetPitch = Mathf.Clamp(targetPitch - delta.y * orbitSpeed * 0.6f, minPitchAngle, maxPitchAngle);
                }
            }

            var kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.qKey.isPressed) keyYaw -= 1f;
                if (kb.eKey.isPressed) keyYaw += 1f;
                if (kb.rKey.wasPressedThisFrame) ResetView();
            }
#elif ENABLE_LEGACY_INPUT_MANAGER
            scrollDelta = Input.mouseScrollDelta.y;

            if (Input.GetMouseButtonDown(1) || Input.GetMouseButtonDown(2))
            {
                isDraggingOrbit = true;
                lastPointerPosition = Input.mousePosition;
            }
            else if (Input.GetMouseButtonUp(1) || Input.GetMouseButtonUp(2))
            {
                isDraggingOrbit = false;
            }

            if (isDraggingOrbit)
            {
                Vector2 currentPos = Input.mousePosition;
                Vector2 delta = currentPos - lastPointerPosition;
                lastPointerPosition = currentPos;

                targetYaw += delta.x * orbitSpeed;
                targetPitch = Mathf.Clamp(targetPitch - delta.y * orbitSpeed * 0.6f, minPitchAngle, maxPitchAngle);
            }

            if (Input.GetKey(KeyCode.Q)) keyYaw -= 1f;
            if (Input.GetKey(KeyCode.E)) keyYaw += 1f;
            if (Input.GetKeyDown(KeyCode.R)) ResetView();
#endif

            if (Mathf.Abs(keyYaw) > 0.01f)
                targetYaw += keyYaw * keyboardOrbitSpeed * Time.unscaledDeltaTime;

            if (Mathf.Abs(scrollDelta) > 0.001f)
                targetDistance = Mathf.Clamp(targetDistance - scrollDelta * zoomSpeed, minDistance, maxDistance);
        }
    }
}
