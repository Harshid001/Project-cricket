using UnityEngine;
using CricketGame.Gameplay.Animation;

namespace CricketArena.Visuals
{
    /// <summary>
    /// Drives natural subtle eye gaze tracking (toward the active cricket ball or pitch target)
    /// and asynchronous micro-saccades / head alertness on Humanoid cricket players.
    /// Safe when eye bones are absent; clamps eye rotation within anatomical limits.
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(260)]
    public sealed class CricketFacialController : MonoBehaviour
    {
        [SerializeField] private float maxYawDeg = 9.5f;
        [SerializeField] private float maxPitchUpDeg = 5.5f;
        [SerializeField] private float maxPitchDownDeg = 6.5f;
        [SerializeField] private float saccadeSpeed = 14f;

        private Animator animator;
        private Transform leftEye;
        private Transform rightEye;
        private Transform headBone;
        private Quaternion leftEyeRestLocal = Quaternion.identity;
        private Quaternion rightEyeRestLocal = Quaternion.identity;
        private bool bonesCached;

        private Transform ballTarget;
        private Vector3 currentGazePoint;
        private float saccadeTimer;
        private Vector2 saccadeOffsetDeg;
        private float lookSearchCooldown;

        private void Awake()
        {
            CacheBones();
        }

        private void OnEnable()
        {
            CacheBones();
        }

        public void SetBallTarget(Transform ball)
        {
            ballTarget = ball;
        }

        private void LateUpdate()
        {
            if (!Application.isPlaying) return;
            if (!bonesCached) CacheBones();
            if (leftEye == null && rightEye == null) return;

            if (ballTarget == null)
            {
                lookSearchCooldown -= Time.deltaTime;
                if (lookSearchCooldown <= 0f)
                {
                    lookSearchCooldown = 1.0f;
                    var ballGo = GameObject.Find("CricketBall");
                    if (ballGo != null)
                        ballTarget = ballGo.transform;
                    else
                    {
                        var ballActor = FindAnyObjectByType<global::CricketBallActor>();
                        if (ballActor != null) ballTarget = ballActor.transform;
                    }
                }
            }

            saccadeTimer -= Time.deltaTime;
            if (saccadeTimer <= 0f)
            {
                saccadeTimer = Random.Range(0.75f, 2.35f);
                saccadeOffsetDeg = new Vector2(Random.Range(-1.8f, 1.8f), Random.Range(-1.0f, 1.0f));
            }

            Transform refHead = headBone != null ? headBone : transform;
            Vector3 desiredWorld = ballTarget != null && ballTarget.gameObject.activeInHierarchy
                ? ballTarget.position
                : refHead.position + refHead.forward * 14f + Vector3.down * 0.45f;

            currentGazePoint = currentGazePoint == Vector3.zero
                ? desiredWorld
                : Vector3.Lerp(currentGazePoint, desiredWorld, 1f - Mathf.Exp(-saccadeSpeed * Time.deltaTime));

            ApplyEyeLook(leftEye, leftEyeRestLocal, refHead, currentGazePoint);
            ApplyEyeLook(rightEye, rightEyeRestLocal, refHead, currentGazePoint);
        }

        private void ApplyEyeLook(Transform eye, Quaternion restLocal, Transform refHead, Vector3 targetWS)
        {
            if (eye == null) return;
            Vector3 dirWS = targetWS - eye.position;
            if (dirWS.sqrMagnitude < 0.01f) return;

            Vector3 dirLocal = refHead.InverseTransformDirection(dirWS.normalized);
            float yaw = Mathf.Atan2(dirLocal.x, Mathf.Max(0.15f, dirLocal.z)) * Mathf.Rad2Deg + saccadeOffsetDeg.x;
            float pitch = -Mathf.Asin(Mathf.Clamp(dirLocal.y, -0.7f, 0.7f)) * Mathf.Rad2Deg + saccadeOffsetDeg.y;

            yaw = Mathf.Clamp(yaw, -maxYawDeg, maxYawDeg);
            pitch = Mathf.Clamp(pitch, -maxPitchUpDeg, maxPitchDownDeg);

            eye.localRotation = restLocal * Quaternion.Euler(pitch, yaw, 0f);
        }

        private void CacheBones()
        {
            bonesCached = true;
            animator = GetComponentInChildren<Animator>(true);
            if (animator == null) return;

            headBone = CricketRigUtility.GetBone(animator, HumanBodyBones.Head);
            leftEye = CricketRigUtility.GetBone(animator, HumanBodyBones.LeftEye);
            rightEye = CricketRigUtility.GetBone(animator, HumanBodyBones.RightEye);

            if (leftEye != null) leftEyeRestLocal = leftEye.localRotation;
            if (rightEye != null) rightEyeRestLocal = rightEye.localRotation;
        }
    }
}
