using UnityEngine;
using CricketGame.Gameplay.Animation;

/// <summary>
/// Compatibility pose layer for the current prototype geometry and imported Humanoid rigs.
/// Imported controllers can use CricketShot/CricketDelivery triggers; without them, the
/// procedural pose layer drives a two-handed batting stance, grip, finger curl, and shots.
/// </summary>
public sealed class CricketProceduralPlayer : MonoBehaviour
{
    private struct ShotPoseProfile
    {
        public Vector3 BackliftOffset;
        public Vector3 BackliftEuler;
        public Vector3 FollowOffset;
        public Vector3 FollowEuler;
        public float TorsoTwist;
        public float CrouchExtra;
        public float LungeForward;
    }

    private static readonly Vector3 LeftPalmLocalOffset = new Vector3(-0.022f, 0.072f, -0.004f);
    private static readonly Vector3 RightPalmLocalOffset = new Vector3(0.022f, 0.072f, -0.004f);

    private static readonly HumanBodyBones[] LeftFingerJoints =
    {
        HumanBodyBones.LeftIndexProximal, HumanBodyBones.LeftIndexIntermediate, HumanBodyBones.LeftIndexDistal,
        HumanBodyBones.LeftMiddleProximal, HumanBodyBones.LeftMiddleIntermediate, HumanBodyBones.LeftMiddleDistal,
        HumanBodyBones.LeftRingProximal, HumanBodyBones.LeftRingIntermediate, HumanBodyBones.LeftRingDistal,
        HumanBodyBones.LeftLittleProximal, HumanBodyBones.LeftLittleIntermediate, HumanBodyBones.LeftLittleDistal
    };

    private static readonly HumanBodyBones[] RightFingerJoints =
    {
        HumanBodyBones.RightIndexProximal, HumanBodyBones.RightIndexIntermediate, HumanBodyBones.RightIndexDistal,
        HumanBodyBones.RightMiddleProximal, HumanBodyBones.RightMiddleIntermediate, HumanBodyBones.RightMiddleDistal,
        HumanBodyBones.RightRingProximal, HumanBodyBones.RightRingIntermediate, HumanBodyBones.RightRingDistal,
        HumanBodyBones.RightLittleProximal, HumanBodyBones.RightLittleIntermediate, HumanBodyBones.RightLittleDistal
    };

    private static readonly float[] FingerCurlAngles = { 52f, 68f, 45f };

    [SerializeField] private bool isBatter;
    [SerializeField] private Transform ballToTrack;

    private Transform model;
    private Transform hips;
    private Transform spine;
    private Transform chest;
    private Transform neck;
    private Transform head;
    private Transform leftShoulder;
    private Transform rightShoulder;
    private Transform leftArm;
    private Transform rightArm;
    private Transform leftForearm;
    private Transform rightForearm;
    private Transform leftHand;
    private Transform rightHand;
    private Transform leftUpLeg;
    private Transform rightUpLeg;
    private Transform leftLeg;
    private Transform rightLeg;
    private Transform leftFoot;
    private Transform rightFoot;
    private Transform batGrip;
    private Transform importedBat;
    private Animator humanoidAnimator;
    private bool animatorDriven;
    private bool riggedModel;

    private Quaternion hipsRest, spineRest, chestRest, neckRest, headRest;
    private Quaternion leftShoulderRest, rightShoulderRest;
    private Quaternion leftArmRest, rightArmRest, leftForearmRest, rightForearmRest, leftHandRest, rightHandRest;
    private Quaternion leftUpLegRest, rightUpLegRest, leftLegRest, rightLegRest, leftFootRest, rightFootRest;
    private Quaternion batRest;
    private Vector3 hipsRestPosition;
    private Vector3 batRestPosition;

    private readonly Transform[] leftFingers = new Transform[12];
    private readonly Quaternion[] leftFingerRests = new Quaternion[12];
    private readonly Transform[] rightFingers = new Transform[12];
    private readonly Quaternion[] rightFingerRests = new Quaternion[12];
    private Transform leftThumb1, leftThumb2, rightThumb1, rightThumb2;
    private Quaternion leftThumb1Rest, leftThumb2Rest, rightThumb1Rest, rightThumb2Rest;

    private float shotTime = -1f;
    private float bowlingTime = -1f;
    private int shotStyle;
    private Quaternion currentHeadOffset = Quaternion.identity;
    private ShotPoseProfile currentShotProfile;
    private Vector3 chestOffsetFromHips = new Vector3(0f, 0.218f, 0f);

    // --- Synced run-up state (bowler) ---
    private bool runUpActive;
    private bool runUpReturning;
    private float runUpTime;
    private float runUpDuration = 1.4f;
    private Vector3 runUpStartPosition;
    private Vector3 runUpEndPosition;
    private bool runUpReleaseFired;
    private bool runUpFinished;
    private float returnTime;

    // --- Zero-lag physics clock for the batting swing ---
    private float physicsShotTime;

    /// <summary>Blade splice (base) and toe offsets in bat-local space.</summary>
    public static readonly Vector3 BladeBaseLocal = new Vector3(0f, -0.05f, 0.02f);
    public static readonly Vector3 BladeToeLocal = new Vector3(0f, -0.88f, 0.02f);

    /// <summary>Fired once per run-up at the over-arm release apex, with the live world
    /// position of the RightHand (the natural ball release point).</summary>
    public event System.Action<Vector3> RunUpRelease;

    public bool RunUpActive => runUpActive;
    public bool RunUpFinished => runUpFinished;

    /// <summary>Live world position of the RightHand socket (ball attachment during run-up).</summary>
    public bool TryGetRightHandPosition(out Vector3 position)
    {
        if (rightHand != null)
        {
            position = rightHand.position;
            return true;
        }
        position = transform.position + Vector3.up * 1.4f;
        return false;
    }

    public bool IsBatter => isBatter;
    public bool DrivesRiggedBat => isBatter && riggedModel && !animatorDriven && importedBat != null;

    // --- Crease footwork (driven by BatterPositionController) ---
    private Vector2 creaseMoveInput;
    private Vector2 smoothedMoveInput;

    /// <summary>
    /// Feeds crease footwork into the procedural stance: x = lateral [-1..+1] (+leg / -off),
    /// y = depth [-1..+1] (+back / +forward). The shuffle pose fades out during a shot.
    /// </summary>
    public void SetCreaseMoveInput(Vector2 moveInput) => creaseMoveInput = moveInput;

    // --- Locomotion hook (running between wickets) ---
    private float locomotionTarget;
    private float locomotionBlend;
    private float locomotionCycle;

    /// <summary>
    /// Lightweight locomotion hook for batters running between the wickets.
    /// 0 = stance/idle (normal idle path), 1 = full sprint. Blends a procedural run cycle
    /// (leg/arm swing + hip bob) over the rest pose; the caller translates the player.
    /// Call every frame while running and pass 0 when back at the crease.
    /// </summary>
    public void SetLocomotion(float speed01)
    {
        locomotionTarget = Mathf.Clamp01(speed01);
    }

    public void Configure(bool batter)
    {
        isBatter = batter;
        CacheParts();
    }

    public void TrackBall(Transform target) => ballToTrack = target;

    public void PlayShot(int style)
    {
        shotStyle = Mathf.Clamp(style, 0, 8);
        currentShotProfile = GetShotProfile(shotStyle);
        if (TryPlayHumanoidAction("CricketShot"))
        {
            shotTime = -1f;
            bowlingTime = -1f;
            return;
        }
        shotTime = 0f;
        physicsShotTime = 0f;
        bowlingTime = -1f;
    }

    /// <summary>
    /// Start the full synced run-up: the player moves from the run-up mark to the crease
    /// with a humanoid run/gather/over-arm release animation. RunUpRelease fires at the
    /// release apex with the live RightHand world position; the transform then returns to
    /// the mark.
    /// </summary>
    public void BeginRunUp(Vector3 fromMark, Vector3 toCrease, float duration = 1.4f)
    {
        if (TryPlayHumanoidAction("CricketDelivery"))
            return;

        runUpStartPosition = fromMark;
        runUpEndPosition = toCrease;
        runUpDuration = Mathf.Max(0.4f, duration);
        runUpTime = 0f;
        runUpActive = true;
        runUpReturning = false;
        runUpReleaseFired = false;
        runUpFinished = false;
        bowlingTime = -1f;
        shotTime = -1f;
    }

    private void Awake() => CacheParts();

    private void CacheParts()
    {
        humanoidAnimator = null;
        animatorDriven = false;
        riggedModel = false;
        CricketPlayerAppearanceApplier applier = GetComponent<CricketPlayerAppearanceApplier>();
        Transform imported = applier != null ? applier.ImportedModelRoot : null;
        if (imported == null) imported = transform.Find("Imported Humanoid Model");

        Animator importedAnimator = imported != null ? imported.GetComponentInChildren<Animator>() : null;
        if (importedAnimator != null && CricketRigUtility.HasUsableRig(importedAnimator))
        {
            humanoidAnimator = importedAnimator;
            animatorDriven = importedAnimator.runtimeAnimatorController != null;
            riggedModel = true;
            model = imported;
            hips = CricketRigUtility.GetBone(importedAnimator, HumanBodyBones.Hips);
            spine = CricketRigUtility.GetBone(importedAnimator, HumanBodyBones.Spine);
            chest = FirstBone(importedAnimator, HumanBodyBones.UpperChest, HumanBodyBones.Chest, HumanBodyBones.Spine);
            neck = CricketRigUtility.GetBone(importedAnimator, HumanBodyBones.Neck);
            head = CricketRigUtility.GetBone(importedAnimator, HumanBodyBones.Head);
            leftShoulder = CricketRigUtility.GetBone(importedAnimator, HumanBodyBones.LeftShoulder);
            rightShoulder = CricketRigUtility.GetBone(importedAnimator, HumanBodyBones.RightShoulder);
            leftArm = FirstBone(importedAnimator, HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm);
            rightArm = FirstBone(importedAnimator, HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm);
            leftForearm = CricketRigUtility.GetBone(importedAnimator, HumanBodyBones.LeftLowerArm);
            rightForearm = CricketRigUtility.GetBone(importedAnimator, HumanBodyBones.RightLowerArm);
            leftHand = CricketRigUtility.GetBone(importedAnimator, HumanBodyBones.LeftHand);
            rightHand = CricketRigUtility.GetBone(importedAnimator, HumanBodyBones.RightHand);
            leftUpLeg = CricketRigUtility.GetBone(importedAnimator, HumanBodyBones.LeftUpperLeg);
            rightUpLeg = CricketRigUtility.GetBone(importedAnimator, HumanBodyBones.RightUpperLeg);
            leftLeg = FirstBone(importedAnimator, HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftUpperLeg);
            rightLeg = FirstBone(importedAnimator, HumanBodyBones.RightLowerLeg, HumanBodyBones.RightUpperLeg);
            leftFoot = CricketRigUtility.GetBone(importedAnimator, HumanBodyBones.LeftFoot);
            rightFoot = CricketRigUtility.GetBone(importedAnimator, HumanBodyBones.RightFoot);

            for (int i = 0; i < LeftFingerJoints.Length; i++)
                leftFingers[i] = CricketRigUtility.GetBone(importedAnimator, LeftFingerJoints[i]);
            for (int i = 0; i < RightFingerJoints.Length; i++)
                rightFingers[i] = CricketRigUtility.GetBone(importedAnimator, RightFingerJoints[i]);
            leftThumb1 = CricketRigUtility.GetBone(importedAnimator, HumanBodyBones.LeftThumbProximal);
            leftThumb2 = CricketRigUtility.GetBone(importedAnimator, HumanBodyBones.LeftThumbIntermediate);
            rightThumb1 = CricketRigUtility.GetBone(importedAnimator, HumanBodyBones.RightThumbProximal);
            rightThumb2 = CricketRigUtility.GetBone(importedAnimator, HumanBodyBones.RightThumbIntermediate);

            importedBat = FindNamedDescendant(imported, "Bat Placeholder");
            batGrip = importedBat != null ? importedBat : transform.Find("Cricket Player Model/Bat Grip Anchor");
            CacheRestPose();
            return;
        }

        model = transform.Find("Cricket Player Model");
        if (model == null) return;
        hips = null;
        spine = null;
        neck = null;
        leftShoulder = null;
        rightShoulder = null;
        leftUpLeg = null;
        rightUpLeg = null;
        leftFoot = null;
        rightFoot = null;
        head = model.Find("Face");
        chest = model.Find("Shirt");
        leftArm = model.Find("Left Forearm");
        rightArm = model.Find("Right Forearm");
        leftLeg = model.Find("Left Leg");
        rightLeg = model.Find("Right Leg");
        batGrip = model.Find("Bat Grip Anchor");
        CacheRestPose();
    }

    private void CacheRestPose()
    {
        if (hips != null)
        {
            hipsRest = hips.localRotation;
            hipsRestPosition = hips.localPosition;
        }
        if (spine != null) spineRest = spine.localRotation;
        if (chest != null) chestRest = chest.localRotation;
        if (hips != null && chest != null)
        {
            Transform hipsParent = hips.parent != null ? hips.parent : model;
            chestOffsetFromHips = hipsParent != null
                ? hipsParent.InverseTransformVector(chest.position - hips.position)
                : new Vector3(0f, 0.218f, 0f);
        }
        if (neck != null) neckRest = neck.localRotation;
        if (head != null) headRest = head.localRotation;
        if (leftShoulder != null) leftShoulderRest = leftShoulder.localRotation;
        if (rightShoulder != null) rightShoulderRest = rightShoulder.localRotation;
        if (leftArm != null) leftArmRest = leftArm.localRotation;
        if (rightArm != null) rightArmRest = rightArm.localRotation;
        if (leftForearm != null) leftForearmRest = leftForearm.localRotation;
        if (rightForearm != null) rightForearmRest = rightForearm.localRotation;
        if (leftHand != null) leftHandRest = leftHand.localRotation;
        if (rightHand != null) rightHandRest = rightHand.localRotation;
        if (leftUpLeg != null) leftUpLegRest = leftUpLeg.localRotation;
        if (rightUpLeg != null) rightUpLegRest = rightUpLeg.localRotation;
        if (leftLeg != null) leftLegRest = leftLeg.localRotation;
        if (rightLeg != null) rightLegRest = rightLeg.localRotation;
        if (leftFoot != null) leftFootRest = leftFoot.localRotation;
        if (rightFoot != null) rightFootRest = rightFoot.localRotation;

        for (int i = 0; i < leftFingers.Length; i++)
            if (leftFingers[i] != null) leftFingerRests[i] = leftFingers[i].localRotation;
        for (int i = 0; i < rightFingers.Length; i++)
            if (rightFingers[i] != null) rightFingerRests[i] = rightFingers[i].localRotation;
        if (leftThumb1 != null) leftThumb1Rest = leftThumb1.localRotation;
        if (leftThumb2 != null) leftThumb2Rest = leftThumb2.localRotation;
        if (rightThumb1 != null) rightThumb1Rest = rightThumb1.localRotation;
        if (rightThumb2 != null) rightThumb2Rest = rightThumb2.localRotation;

        if (batGrip != null)
        {
            batRest = batGrip.localRotation;
            batRestPosition = batGrip.localPosition;
        }
    }

    private void LateUpdate()
    {
        if (model == null) { CacheParts(); if (model == null) return; }
        if (humanoidAnimator != null)
        {
            // The controller can be assigned after the parts were cached (runtime wiring); keep
            // the driven flag in sync so the procedural layer never overwrites an active Animator.
            bool drivenNow = humanoidAnimator.runtimeAnimatorController != null;
            if (drivenNow != animatorDriven) animatorDriven = drivenNow;
        }
        if (animatorDriven)
        {
            TrackHumanoidHead();
            return;
        }

        // Locomotion takes over the pose while a batter is running between the wickets.
        // When the blend settles back to zero the normal idle/shot path resumes and
        // re-poses every bone from its rest source, so no stuck run pose can remain.
        if (locomotionTarget > 0.005f || locomotionBlend > 0.01f)
        {
            UpdateLocomotion();
            return;
        }

        if (DrivesRiggedBat)
        {
            UpdateRiggedBatter();
            return;
        }

        if (runUpActive)
        {
            UpdateRunUp();
            return;
        }

        if (runUpReturning && UpdateReturnToMark())
        {
            if (!riggedModel && !DrivesRiggedBat)
                UpdateProxyHeadLook();
            return;
        }

        float time = Time.time;
        float breath = Mathf.Sin(time * 1.7f) * 0.012f;
        if (chest != null)
        {
            chest.localRotation = chestRest * Quaternion.Euler(Mathf.Sin(time * 0.75f) * 1.2f, 0f, 0f);
            if (!riggedModel)
                chest.localScale = new Vector3(0.48f, 0.62f + breath, 0.30f + breath * 0.4f);
        }

        UpdateProxyHeadLook();

        if (bowlingTime >= 0f)
        {
            bowlingTime += Time.deltaTime;
            AnimateBowling(bowlingTime);
            if (bowlingTime > 2.15f) { bowlingTime = -1f; ResetPose(); }
            return;
        }

        if (shotTime >= 0f)
        {
            shotTime += Time.deltaTime;
            AnimateShot(shotTime);
            if (shotTime > 1.05f) { shotTime = -1f; ResetPose(); }
            return;
        }

        float idle = Mathf.Sin(time * 1.25f) * 2.5f;
        if (riggedModel)
        {
            ResetImportedArmPose();
            if (leftArm != null) leftArm.localRotation = leftArmRest * Quaternion.Euler(0f, 0f, idle);
            if (rightArm != null) rightArm.localRotation = rightArmRest * Quaternion.Euler(0f, 0f, -idle);
        }
        else
        {
            float ready = isBatter ? 1f : 0.45f;
            if (leftArm != null) leftArm.localRotation = leftArmRest * Quaternion.Euler(-5f * ready, 0f, idle);
            if (rightArm != null) rightArm.localRotation = rightArmRest * Quaternion.Euler(-4f * ready, 0f, -idle);
        }
        if (leftLeg != null) leftLeg.localRotation = leftLegRest * Quaternion.Euler(0f, 0f, Mathf.Sin(time) * 1.2f);
        if (rightLeg != null) rightLeg.localRotation = rightLegRest * Quaternion.Euler(0f, 0f, -Mathf.Sin(time) * 1.2f);
        if (batGrip != null) batGrip.localRotation = Quaternion.Slerp(batGrip.localRotation, batRest, 1f - Mathf.Exp(-8f * Time.deltaTime));
    }

    private void UpdateRiggedBatter()
    {
        ResetRiggedPose();

        const float shotDuration = 0.65f;
        float backlift = 0f;
        float swing = 0f;
        ShotPoseProfile profile = currentShotProfile;

        if (shotTime >= 0f)
        {
            shotTime += Time.deltaTime;
            if (shotTime > shotDuration)
            {
                shotTime = -1f;
            }
            else
            {
                EvaluateZeroLagSwing(shotTime, out backlift, out swing);
            }
        }

        // Smooth the crease footwork input (zeroed while a shot is playing) and derive a
        // subtle procedural shuffle: alternating knee-lift steps plus a small hip bounce.
        float shuffleFade = 1f - Mathf.Exp(-12f * Time.deltaTime);
        Vector2 shuffleTarget = shotTime < 0f ? creaseMoveInput : Vector2.zero;
        smoothedMoveInput = Vector2.Lerp(smoothedMoveInput, shuffleTarget, shuffleFade);
        float moveMagnitude = Mathf.Clamp01(smoothedMoveInput.magnitude);
        float stepCycle = Mathf.Sin(Time.time * 16f) * moveMagnitude;
        float leftStepLift = Mathf.Max(0f, stepCycle);
        float rightStepLift = Mathf.Max(0f, -stepCycle);
        float hipBounce = Mathf.Abs(Mathf.Sin(Time.time * 16f)) * 0.012f * moveMagnitude;

        float time = Time.time;
        float breathe = Mathf.Sin(time * 1.7f);
        float stanceYaw = 68f + profile.TorsoTwist * 0.25f * swing;
        Quaternion stanceRot = Quaternion.AngleAxis(stanceYaw, model.up) * model.rotation;
        Vector3 stanceRight = stanceRot * Vector3.right;
        Vector3 stanceForward = stanceRot * Vector3.forward;

        float crouch = 0.042f + profile.CrouchExtra * swing + breathe * 0.004f + hipBounce;
        Vector3 lungeOffset = model.forward * (profile.LungeForward * swing);
        if (hips != null)
        {
            hips.localPosition = hipsRestPosition + new Vector3(0f, -crouch, 0f) + model.InverseTransformVector(lungeOffset);
            hips.rotation = Quaternion.AngleAxis(stanceYaw, model.up) * (hips.parent.rotation * hipsRest);
        }

        // Athletic side-on crease stance: slight hip abduction and knee flex, soles kept flat.
        // While shuffling, each leg alternately lifts and flexes a little more (weight transfer).
        float frontKnee = 18f + profile.CrouchExtra * 140f * swing + profile.LungeForward * 50f * swing + leftStepLift * 14f;
        float backKnee = 15f + profile.CrouchExtra * 110f * swing + rightStepLift * 14f;
        PoseLeg(leftUpLeg, leftLeg, leftFoot, stanceForward, stanceRight, 7f + leftStepLift * 5f, frontKnee, frontKnee * 1.85f);
        PoseLeg(rightUpLeg, rightLeg, rightFoot, stanceForward, stanceRight, -7f - rightStepLift * 5f, backKnee, backKnee * 1.85f);

        if (spine != null)
            spine.rotation = Quaternion.AngleAxis(8f + profile.CrouchExtra * 45f * swing, stanceRight) * spine.rotation;
        if (chest != null)
            chest.rotation = Quaternion.AngleAxis(6f + breathe * 1.0f, stanceRight)
                * Quaternion.AngleAxis(profile.TorsoTwist * swing - 10f * backlift, model.up)
                * chest.rotation;

        // Turn neck and head back over the front shoulder to watch the bowler and incoming ball.
        if (neck != null)
            neck.rotation = Quaternion.AngleAxis(-22f - profile.TorsoTwist * 0.25f * swing, model.up) * neck.rotation;
        if (head != null)
        {
            Quaternion aim = ComputeHeadTrackOffset();
            currentHeadOffset = Quaternion.Slerp(currentHeadOffset, aim, 1f - Mathf.Exp(-10f * Time.deltaTime));
            head.rotation = currentHeadOffset * Quaternion.AngleAxis(-46f - profile.TorsoTwist * 0.55f * swing, model.up) * head.rotation;
        }

        // Compute world-space bat pose (blade along -Y, front hitting face along +Z toward bowler).
        Vector3 chestCenter = chest != null ? chest.position : transform.position + Vector3.up * 0.24f;
        Vector3 idleBatPos = chestCenter + model.right * 0.20f + model.forward * 0.06f - model.up * 0.25f;
        if (shotTime < 0f)
            idleBatPos += model.up * (Mathf.Sin(time * 2.4f) * 0.012f);

        Vector3 idleHandleDir = (model.up - model.right * 0.20f + model.forward * 0.14f).normalized;
        Vector3 idleFaceDir = Vector3.ProjectOnPlane(model.forward, idleHandleDir).normalized;
        Quaternion idleBatRot = Quaternion.LookRotation(idleFaceDir, idleHandleDir);

        Vector3 batOffset = profile.BackliftOffset * backlift + profile.FollowOffset * swing;
        Vector3 worldOffset = model.right * batOffset.x + model.up * batOffset.y + model.forward * batOffset.z;
        Vector3 batPos = idleBatPos + worldOffset;

        Quaternion backliftRot = Quaternion.Euler(profile.BackliftEuler * backlift);
        Quaternion swingRot = Quaternion.Euler(profile.FollowEuler * swing);
        Quaternion batRot = idleBatRot * backliftRot * swingRot;

        SolveTwoHandedGrip(batPos, batRot, stanceForward);
        importedBat.SetPositionAndRotation(batPos, batRot);
    }

    /// <summary>
    /// Zero-lag swing curve synced with BattingController's timing window:
    /// 0 → 0.05s quick wrist-cock backlift, 0.05 → 0.17s fast downswing,
    /// 0.17 → 0.36s follow-through, 0.36 → 0.65s recovery.
    /// </summary>
    private static void EvaluateZeroLagSwing(float t, out float backlift, out float swing)
    {
        if (t < 0.05f)
        {
            backlift = Mathf.SmoothStep(0f, 1f, t / 0.05f);
            swing = 0f;
        }
        else if (t < 0.17f)
        {
            float driveT = Mathf.SmoothStep(0f, 1f, (t - 0.05f) / 0.12f);
            backlift = 1f - driveT;
            swing = driveT;
        }
        else if (t < 0.36f)
        {
            backlift = 0f;
            swing = 1f;
        }
        else
        {
            backlift = 0f;
            swing = 1f - Mathf.SmoothStep(0f, 1f, (t - 0.36f) / 0.29f);
        }
    }

    /// <summary>
    /// Deterministic physics-clock sample of the swept blade for BattingController.
    /// Advances the physics swing clock by deltaTime and returns the blade base/toe
    /// at time t and t-dt (world space), so contact never lags the render pose by a frame.
    /// Returns false when no swing is running on the physics clock.
    /// </summary>
    public bool SampleSwingForPhysics(float deltaTime,
        out Vector3 baseNow, out Vector3 toeNow, out Vector3 basePrev, out Vector3 toePrev)
    {
        baseNow = toeNow = basePrev = toePrev = Vector3.zero;
        if (shotTime < 0f || importedBat == null)
            return false;

        physicsShotTime += deltaTime;
        if (physicsShotTime > 0.65f)
            return false;

        EvaluateZeroLagSwing(physicsShotTime, out float backliftNow, out float swingNow);
        EvaluateZeroLagSwing(Mathf.Max(0f, physicsShotTime - deltaTime), out float backliftPrev, out float swingPrev);

        baseNow = BladeWorldPoint(BladeBaseLocal, backliftNow, swingNow);
        toeNow = BladeWorldPoint(BladeToeLocal, backliftNow, swingNow);
        basePrev = BladeWorldPoint(BladeBaseLocal, backliftPrev, swingPrev);
        toePrev = BladeWorldPoint(BladeToeLocal, backliftPrev, swingPrev);
        return true;
    }

    private Vector3 BladeWorldPoint(Vector3 localPoint, float backlift, float swing)
    {
        // Reconstruct the bat pose from the same maths UpdateRiggedBatter uses,
        // evaluated on the physics clock instead of waiting for LateUpdate.
        ShotPoseProfile profile = currentShotProfile;
        float stanceYaw = 68f + profile.TorsoTwist * 0.25f * swing;
        Quaternion stanceRot = Quaternion.AngleAxis(stanceYaw, model.up) * model.rotation;

        float breathe = Mathf.Sin(Time.time * 1.7f);
        float crouch = 0.042f + profile.CrouchExtra * swing + breathe * 0.004f;
        Vector3 lungeOffset = model.forward * (profile.LungeForward * swing);
        Vector3 hipsPosition = hipsRestPosition + new Vector3(0f, -crouch, 0f) + model.InverseTransformVector(lungeOffset);

        Transform hipsParent = hips != null ? hips.parent : model;
        Vector3 chestCenter = chest != null
            ? hipsParent.TransformPoint(hipsPosition + chestOffsetFromHips)
            : hipsParent.TransformPoint(hipsPosition) + model.up * 0.24f;

        Vector3 idleBatPos = chestCenter + model.right * 0.20f + model.forward * 0.06f - model.up * 0.25f;
        Vector3 idleHandleDir = (model.up - model.right * 0.20f + model.forward * 0.14f).normalized;
        Vector3 idleFaceDir = Vector3.ProjectOnPlane(model.forward, idleHandleDir).normalized;
        Quaternion idleBatRot = Quaternion.LookRotation(idleFaceDir, idleHandleDir);

        Vector3 batOffset = profile.BackliftOffset * backlift + profile.FollowOffset * swing;
        Vector3 worldOffset = model.right * batOffset.x + model.up * batOffset.y + model.forward * batOffset.z;
        Vector3 batPos = idleBatPos + worldOffset;

        Quaternion backliftRot = Quaternion.Euler(profile.BackliftEuler * backlift);
        Quaternion swingRot = Quaternion.Euler(profile.FollowEuler * swing);
        Quaternion batRot = idleBatRot * backliftRot * swingRot;

        return batPos + batRot * localPoint;
    }

    /// <summary>
    /// Procedural run cycle blended by <see cref="SetLocomotion"/>. Additive: resets the
    /// pose to rest first (same technique as <see cref="UpdateRiggedBatter"/>/
    /// <see cref="AnimateRunUp"/>) and then overlays alternating leg/arm swings plus a
    /// small hip bob. The caller owns world translation; this only animates the bones.
    /// Animator-driven humanoids are left to their Mecanim controller.
    /// </summary>
    private void UpdateLocomotion()
    {
        locomotionBlend = Mathf.MoveTowards(locomotionBlend, locomotionTarget, 3f * Time.deltaTime);
        locomotionCycle += Time.deltaTime * (7f + 5f * locomotionBlend);

        if (riggedModel) ResetRiggedPose();
        else ResetPose();

        float blend = locomotionBlend;
        float stride = Mathf.Sin(locomotionCycle * 2f) * blend;
        float leftLift = Mathf.Max(0f, stride);
        float rightLift = Mathf.Max(0f, -stride);
        float bob = Mathf.Abs(Mathf.Sin(locomotionCycle)) * 0.03f * blend;
        float lean = 7f * blend;

        if (riggedModel)
        {
            if (hips != null)
                hips.localPosition = hipsRestPosition + new Vector3(0f, -bob * 0.25f, 0f);
            if (spine != null)
                spine.rotation = Quaternion.AngleAxis(lean, model.right) * spine.rotation;
            if (chest != null)
                chest.rotation = Quaternion.AngleAxis(lean * 0.6f, model.right) * chest.rotation;

            PoseLeg(leftUpLeg, leftLeg, leftFoot, model.forward, model.right, 0f,
                stride * 32f, 18f * blend + leftLift * 42f);
            PoseLeg(rightUpLeg, rightLeg, rightFoot, model.forward, model.right, 0f,
                -stride * 32f, 18f * blend + rightLift * 42f);

            if (leftArm != null)
            {
                leftArm.rotation = Quaternion.AngleAxis(stride * 26f, model.right)
                    * Quaternion.AngleAxis(18f, model.forward)
                    * leftArm.rotation;
            }
            if (rightArm != null)
            {
                rightArm.rotation = Quaternion.AngleAxis(-stride * 26f, model.right)
                    * Quaternion.AngleAxis(-18f, model.forward)
                    * rightArm.rotation;
            }

            // Carried bat: keep the blade with the runner instead of leaving it frozen
            // in world space while the rigged batter is translated.
            if (importedBat != null)
            {
                Vector3 up = model.up;
                Vector3 forward = Vector3.ProjectOnPlane(model.forward, up);
                forward = forward.sqrMagnitude > 0.0001f ? forward.normalized : Vector3.forward;
                Vector3 carryPos = transform.position + up * 0.75f
                    + model.right * 0.24f + forward * 0.12f + up * (bob * 0.5f);
                Quaternion carryRot = Quaternion.LookRotation(forward, up)
                    * Quaternion.Euler(20f, 0f, 0f);
                importedBat.SetPositionAndRotation(carryPos, carryRot);
            }
        }
        else
        {
            if (spine != null) spine.localRotation = spineRest * Quaternion.Euler(-lean, 0f, 0f);
            if (chest != null) chest.localRotation = chestRest * Quaternion.Euler(-lean, 0f, 0f);
            if (leftLeg != null) leftLeg.localRotation = leftLegRest * Quaternion.Euler(stride * 34f, 0f, 0f);
            if (rightLeg != null) rightLeg.localRotation = rightLegRest * Quaternion.Euler(-stride * 34f, 0f, 0f);
            if (leftArm != null)
                leftArm.localRotation = leftArmRest * Quaternion.Euler(-stride * 22f, 0f, -8f * blend);
            if (rightArm != null)
                rightArm.localRotation = rightArmRest * Quaternion.Euler(stride * 22f, 0f, 8f * blend);
            if (batGrip != null)
                batGrip.localRotation = batRest * Quaternion.Euler(10f * blend, 0f, -18f * blend);
        }
    }

    private void UpdateRunUp()
    {
        runUpTime += Time.deltaTime;
        float t = Mathf.Clamp01(runUpTime / runUpDuration);

        // Translation: smooth acceleration from the mark to the crease.
        float move = Mathf.SmoothStep(0f, 1f, t);
        transform.position = Vector3.Lerp(runUpStartPosition, runUpEndPosition, move);

        AnimateRunUp(t);

        if (!runUpReleaseFired && t >= 0.78f)
        {
            runUpReleaseFired = true;
            Vector3 releasePosition = rightHand != null
                ? rightHand.position
                : transform.position + Vector3.up * 1.9f;
            RunUpRelease?.Invoke(releasePosition);
        }

        if (t >= 1f)
        {
            runUpActive = false;
            runUpFinished = true;
            runUpReturning = true;
            returnTime = 0f;
            if (riggedModel) ResetRiggedPose();
            ResetPose();
        }
    }

    private bool UpdateReturnToMark()
    {
        // Walk back to the run-up mark over ~1.2s, then resume normal idle.
        returnTime += Time.deltaTime;
        float t = Mathf.Clamp01(returnTime / 1.2f);
        transform.position = Vector3.Lerp(runUpEndPosition, runUpStartPosition, Mathf.SmoothStep(0f, 1f, t));

        if (riggedModel) ResetRiggedPose();
        else ResetPose();

        if (t < 1f && model != null)
        {
            float walkFade = Mathf.Sin(t * Mathf.PI);
            float step = Mathf.Sin(returnTime * 7f) * walkFade;
            if (riggedModel)
            {
                PoseLeg(leftUpLeg, leftLeg, leftFoot, model.forward, model.right, 0f,
                    step * 14f, Mathf.Max(0f, step) * 20f);
                PoseLeg(rightUpLeg, rightLeg, rightFoot, model.forward, model.right, 0f,
                    -step * 14f, Mathf.Max(0f, -step) * 20f);
                if (leftArm != null)
                {
                    leftArm.rotation = Quaternion.AngleAxis(-step * 10f, model.right)
                        * Quaternion.AngleAxis(36f, model.forward)
                        * leftArm.rotation;
                }
                if (rightArm != null)
                {
                    rightArm.rotation = Quaternion.AngleAxis(step * 10f, model.right)
                        * Quaternion.AngleAxis(-36f, model.forward)
                        * rightArm.rotation;
                }
            }
            else
            {
                if (leftLeg != null) leftLeg.localRotation = leftLegRest * Quaternion.Euler(step * 14f, 0f, 0f);
                if (rightLeg != null) rightLeg.localRotation = rightLegRest * Quaternion.Euler(-step * 14f, 0f, 0f);
            }
            return true;
        }

        if (t >= 1f)
        {
            runUpReturning = false;
            return false;
        }
        return true;
    }

    private void AnimateRunUp(float t)
    {
        if (model == null)
            return;

        if (riggedModel) ResetRiggedPose();
        else ResetPose();

        float runFade = 1f - Mathf.SmoothStep(0.50f, 0.72f, t);
        float stride = Mathf.Sin(runUpTime * 14f) * runFade;
        float gather = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.55f, 0.78f, t));
        float release = Mathf.Clamp01((t - 0.78f) / 0.16f);
        float follow = Mathf.Clamp01((t - 0.90f) / 0.10f);

        if (!riggedModel)
        {
            if (leftLeg != null) leftLeg.localRotation = leftLegRest * Quaternion.Euler(stride * 28f - follow * 25f, 0f, 0f);
            if (rightLeg != null) rightLeg.localRotation = rightLegRest * Quaternion.Euler(-stride * 28f + follow * 30f, 0f, 0f);
            if (leftArm != null) leftArm.localRotation = leftArmRest * Quaternion.Euler(stride * 14f + gather * 35f, 0f, -gather * 20f);
            if (rightArm != null) rightArm.localRotation = rightArmRest * Quaternion.Euler(-gather * 145f + release * 125f - follow * 28f, 0f, -gather * 24f);
            if (chest != null) chest.localRotation = chestRest * Quaternion.Euler(-gather * 24f + follow * 30f, gather * 42f, 0f);
            if (spine != null) spine.localRotation = spineRest * Quaternion.Euler(-gather * 10f + follow * 12f, 0f, 0f);
            return;
        }

        // Rotate trunk and legs in world axes first so child arm transforms start from the updated torso.
        float torsoLean = 8f * runFade - 14f * gather * (1f - follow) + 24f * follow;
        float torsoTwist = 38f * gather * (1f - follow) - 28f * follow;
        if (spine != null)
            spine.rotation = Quaternion.AngleAxis(torsoLean * 0.45f, model.right) * spine.rotation;
        if (chest != null)
        {
            chest.rotation = Quaternion.AngleAxis(torsoTwist, model.up)
                * Quaternion.AngleAxis(torsoLean * 0.55f, model.right)
                * chest.rotation;
        }

        float leftLift = Mathf.Max(0f, stride);
        float rightLift = Mathf.Max(0f, -stride);
        PoseLeg(leftUpLeg, leftLeg, leftFoot, model.forward, model.right, 0f,
            stride * 34f - follow * 18f, 20f * runFade + leftLift * 45f);
        PoseLeg(rightUpLeg, rightLeg, rightFoot, model.forward, model.right, 0f,
            -stride * 34f + follow * 28f, 20f * runFade + rightLift * 45f + gather * 15f);

        // Tuck arms from A-pose toward the sagittal bowling plane, then sweep over-arm in the Y-Z plane.
        float leftFrontAim = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.50f, 0.76f, t));
        float leftPullDown = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.76f, 0.94f, t));
        float leftSagittal = stride * 28f - 138f * leftFrontAim * (1f - leftPullDown) - 18f * leftPullDown;
        if (leftArm != null)
        {
            leftArm.rotation = Quaternion.AngleAxis(leftSagittal, model.right)
                * Quaternion.AngleAxis(38f, model.forward)
                * leftArm.rotation;
        }
        if (leftForearm != null)
        {
            float leftElbowBend = 70f * runFade + 40f * leftPullDown;
            leftForearm.rotation = Quaternion.AngleAxis(-leftElbowBend, model.right) * leftForearm.rotation;
        }

        // Bowling arm: gentle pump during run-up, then 175deg backward/overhead windmill apex at t=0.78,
        // snapping forward and across into the follow-through.
        float armPump = -stride * 28f * runFade;
        float windUp = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.45f, 0.78f, t));
        float whipFollow = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.78f, 1.0f, t));
        float rightSagittal = armPump + windUp * 175f + whipFollow * 165f;
        if (rightArm != null)
        {
            rightArm.rotation = Quaternion.AngleAxis(rightSagittal, model.right)
                * Quaternion.AngleAxis(-38f, model.forward)
                * rightArm.rotation;
        }
        if (rightForearm != null)
        {
            float rightElbowBend = 72f * runFade * (1f - gather);
            rightForearm.rotation = Quaternion.AngleAxis(-rightElbowBend, model.right) * rightForearm.rotation;
        }
    }

    private void ReturnBowlerToMark()
    {
        // Snap back to the mark on the next idle frame; pose resets through ResetPose().
        ResetRiggedPose();
        ResetPose();
    }

    private void SolveTwoHandedGrip(Vector3 batPos, Quaternion batRot, Vector3 stanceForward)
    {
        if (leftArm == null || rightArm == null || leftForearm == null || rightForearm == null ||
            leftHand == null || rightHand == null)
            return;

        Vector3 batUp = batRot * Vector3.up;
        Vector3 batFwd = batRot * Vector3.forward;
        Vector3 batRight = batRot * Vector3.right;

        // Right hand grips lower handle (+0.115m); left hand grips upper handle (+0.230m).
        Vector3 rightGripWorld = batPos + batUp * 0.115f;
        Vector3 leftGripWorld = batPos + batUp * 0.230f;

        Vector3 rightHandY = (batFwd * 0.72f + batRight * 0.69f).normalized;
        Quaternion rightHandRot = Quaternion.LookRotation(batUp, rightHandY);
        Vector3 rightPalmOffset = Vector3.Scale(RightPalmLocalOffset, rightHand.lossyScale);
        Vector3 rightWristTarget = rightGripWorld - (rightHandRot * rightPalmOffset);

        Vector3 leftHandY = (batRight * 0.88f + batFwd * 0.47f).normalized;
        Quaternion leftHandRot = Quaternion.LookRotation(batUp, leftHandY);
        Vector3 leftPalmOffset = Vector3.Scale(LeftPalmLocalOffset, leftHand.lossyScale);
        Vector3 leftWristTarget = leftGripWorld - (leftHandRot * leftPalmOffset);

        Vector3 rightElbowBias = (-model.forward * 0.65f - stanceForward * 0.45f + model.up * 0.10f).normalized;
        Vector3 leftElbowBias = (model.forward * 0.70f + stanceForward * 0.45f + model.up * 0.35f).normalized;

        SolveTwoBoneArm(rightArm, rightForearm, rightHand, rightWristTarget, rightElbowBias);
        rightHand.rotation = rightHandRot;
        ApplyFingerCurl(rightFingers, rightThumb1, rightThumb2, -1f);

        SolveTwoBoneArm(leftArm, leftForearm, leftHand, leftWristTarget, leftElbowBias);
        leftHand.rotation = leftHandRot;
        ApplyFingerCurl(leftFingers, leftThumb1, leftThumb2, 1f);
    }

    private static void ApplyFingerCurl(Transform[] fingers, Transform thumb1, Transform thumb2, float sign)
    {
        // On LeftHand (+1), +Z rotates +Y fingers into -X palm. On RightHand (-1), -Z rotates +Y fingers into +X palm.
        for (int i = 0; i < fingers.Length; i++)
        {
            if (fingers[i] == null) continue;
            float angle = FingerCurlAngles[i % 3] * sign;
            fingers[i].localRotation *= Quaternion.Euler(0f, 0f, angle);
        }

        if (thumb1 != null) thumb1.localRotation *= Quaternion.Euler(-20f, 0f, 34f * sign);
        if (thumb2 != null) thumb2.localRotation *= Quaternion.Euler(0f, 0f, 38f * sign);
    }

    private static void PoseLeg(Transform upper, Transform lower, Transform foot,
        Vector3 stanceForward, Vector3 stanceRight, float spreadDeg, float hipFlexDeg, float kneeFlexDeg)
    {
        if (upper != null)
        {
            upper.rotation = Quaternion.AngleAxis(-hipFlexDeg, stanceRight)
                * Quaternion.AngleAxis(spreadDeg, stanceForward)
                * upper.rotation;
        }
        if (lower != null)
        {
            lower.rotation = Quaternion.AngleAxis(kneeFlexDeg, stanceRight) * lower.rotation;
        }
        if (foot != null)
        {
            float netPitch = kneeFlexDeg - hipFlexDeg;
            foot.rotation = Quaternion.AngleAxis(-netPitch, stanceRight)
                * Quaternion.AngleAxis(-spreadDeg, stanceForward)
                * foot.rotation;
        }
    }

    private Quaternion ComputeHeadTrackOffset()
    {
        if (ballToTrack == null || head == null) return Quaternion.identity;
        Vector3 toBall = ballToTrack.position - head.position;
        if (toBall.sqrMagnitude < 0.01f) return Quaternion.identity;

        Vector3 localDir = model.InverseTransformDirection(toBall.normalized);
        float yaw = Mathf.Clamp(Mathf.Atan2(localDir.x, Mathf.Max(0.25f, localDir.z)) * Mathf.Rad2Deg, -28f, 28f);
        float pitch = Mathf.Clamp(-Mathf.Asin(Mathf.Clamp(localDir.y, -0.8f, 0.8f)) * Mathf.Rad2Deg, -14f, 18f);
        return Quaternion.AngleAxis(yaw, model.up) * Quaternion.AngleAxis(pitch, model.right);
    }

    private static ShotPoseProfile GetShotProfile(int style)
    {
        switch (style)
        {
            case 0: // Defence
            case 8: // Late defence
                return new ShotPoseProfile
                {
                    BackliftOffset = new Vector3(-0.04f, 0.08f, -0.08f),
                    BackliftEuler = new Vector3(26f, 0f, 10f),
                    FollowOffset = new Vector3(-0.02f, -0.10f, 0.10f),
                    FollowEuler = new Vector3(-22f, 0f, 4f),
                    TorsoTwist = 8f,
                    CrouchExtra = 0.04f,
                    LungeForward = 0.14f
                };
            case 2: // Cover drive
                return new ShotPoseProfile
                {
                    BackliftOffset = new Vector3(-0.06f, 0.15f, -0.14f),
                    BackliftEuler = new Vector3(40f, 6f, 18f),
                    FollowOffset = new Vector3(0.08f, -0.08f, 0.15f),
                    FollowEuler = new Vector3(-58f, 18f, 22f),
                    TorsoTwist = 24f,
                    CrouchExtra = 0.06f,
                    LungeForward = 0.18f
                };
            case 3: // Pull
                return new ShotPoseProfile
                {
                    BackliftOffset = new Vector3(-0.04f, 0.16f, -0.10f),
                    BackliftEuler = new Vector3(36f, -12f, -16f),
                    FollowOffset = new Vector3(-0.12f, 0.06f, 0.08f),
                    FollowEuler = new Vector3(-34f, -48f, -72f),
                    TorsoTwist = -34f,
                    CrouchExtra = 0.02f,
                    LungeForward = -0.05f
                };
            case 4: // Hook
                return new ShotPoseProfile
                {
                    BackliftOffset = new Vector3(-0.05f, 0.20f, -0.10f),
                    BackliftEuler = new Vector3(42f, -15f, -20f),
                    FollowOffset = new Vector3(-0.14f, 0.14f, 0.06f),
                    FollowEuler = new Vector3(-40f, -55f, -84f),
                    TorsoTwist = -38f,
                    CrouchExtra = 0f,
                    LungeForward = -0.08f
                };
            case 5: // Cut
                return new ShotPoseProfile
                {
                    BackliftOffset = new Vector3(0.06f, 0.16f, -0.10f),
                    BackliftEuler = new Vector3(32f, 12f, 22f),
                    FollowOffset = new Vector3(0.14f, 0.02f, 0.04f),
                    FollowEuler = new Vector3(-24f, 45f, 68f),
                    TorsoTwist = 32f,
                    CrouchExtra = 0.03f,
                    LungeForward = -0.04f
                };
            case 6: // Lofted drive
                return new ShotPoseProfile
                {
                    BackliftOffset = new Vector3(-0.04f, 0.18f, -0.15f),
                    BackliftEuler = new Vector3(46f, 0f, 14f),
                    FollowOffset = new Vector3(0.02f, -0.04f, 0.18f),
                    FollowEuler = new Vector3(-86f, -8f, -8f),
                    TorsoTwist = 18f,
                    CrouchExtra = 0.05f,
                    LungeForward = 0.16f
                };
            case 7: // Sweep
                return new ShotPoseProfile
                {
                    BackliftOffset = new Vector3(-0.04f, 0.10f, -0.08f),
                    BackliftEuler = new Vector3(28f, -10f, -14f),
                    FollowOffset = new Vector3(-0.12f, -0.14f, 0.12f),
                    FollowEuler = new Vector3(-42f, -35f, -58f),
                    TorsoTwist = -26f,
                    CrouchExtra = 0.13f,
                    LungeForward = 0.14f
                };
            default:
                return new ShotPoseProfile
                {
                    BackliftOffset = new Vector3(-0.05f, 0.13f, -0.12f),
                    BackliftEuler = new Vector3(36f, 0f, 14f),
                    FollowOffset = new Vector3(0.04f, -0.08f, 0.14f),
                    FollowEuler = new Vector3(-48f, 10f, 12f),
                    TorsoTwist = 16f,
                    CrouchExtra = 0.05f,
                    LungeForward = 0.14f
                };
        }
    }

    private void ResetRiggedPose()
    {
        if (hips != null)
        {
            hips.localPosition = hipsRestPosition;
            hips.localRotation = hipsRest;
        }
        if (spine != null) spine.localRotation = spineRest;
        if (chest != null) chest.localRotation = chestRest;
        if (neck != null) neck.localRotation = neckRest;
        if (head != null) head.localRotation = headRest;
        if (leftShoulder != null) leftShoulder.localRotation = leftShoulderRest;
        if (rightShoulder != null) rightShoulder.localRotation = rightShoulderRest;
        if (leftUpLeg != null) leftUpLeg.localRotation = leftUpLegRest;
        if (rightUpLeg != null) rightUpLeg.localRotation = rightUpLegRest;
        if (leftLeg != null) leftLeg.localRotation = leftLegRest;
        if (rightLeg != null) rightLeg.localRotation = rightLegRest;
        if (leftFoot != null) leftFoot.localRotation = leftFootRest;
        if (rightFoot != null) rightFoot.localRotation = rightFootRest;
        ResetImportedArmPose();
        ResetFingerPose();
    }

    private void ResetFingerPose()
    {
        for (int i = 0; i < leftFingers.Length; i++)
            if (leftFingers[i] != null) leftFingers[i].localRotation = leftFingerRests[i];
        for (int i = 0; i < rightFingers.Length; i++)
            if (rightFingers[i] != null) rightFingers[i].localRotation = rightFingerRests[i];
        if (leftThumb1 != null) leftThumb1.localRotation = leftThumb1Rest;
        if (leftThumb2 != null) leftThumb2.localRotation = leftThumb2Rest;
        if (rightThumb1 != null) rightThumb1.localRotation = rightThumb1Rest;
        if (rightThumb2 != null) rightThumb2.localRotation = rightThumb2Rest;
    }

    private void ResetImportedArmPose()
    {
        if (leftArm != null) leftArm.localRotation = leftArmRest;
        if (rightArm != null) rightArm.localRotation = rightArmRest;
        if (leftForearm != null) leftForearm.localRotation = leftForearmRest;
        if (rightForearm != null) rightForearm.localRotation = rightForearmRest;
        if (leftHand != null) leftHand.localRotation = leftHandRest;
        if (rightHand != null) rightHand.localRotation = rightHandRest;
    }

    private void SolveTwoBoneArm(Transform upper, Transform lower, Transform hand, Vector3 target, Vector3 elbowBias)
    {
        if (upper == null || lower == null || hand == null) return;
        Vector3 shoulder = upper.position;
        Vector3 elbow = lower.position;
        float upperLength = Vector3.Distance(shoulder, elbow);
        float lowerLength = Vector3.Distance(elbow, hand.position);
        Vector3 toTarget = target - shoulder;
        float requestedDistance = toTarget.magnitude;
        if (upperLength < 0.001f || lowerLength < 0.001f || requestedDistance < 0.001f) return;

        Vector3 direction = toTarget / requestedDistance;
        float distance = Mathf.Clamp(requestedDistance,
            Mathf.Abs(upperLength - lowerLength) + 0.002f,
            upperLength + lowerLength - 0.002f);
        Vector3 bend = Vector3.ProjectOnPlane(elbowBias, direction);
        if (bend.sqrMagnitude < 0.0001f) bend = Vector3.ProjectOnPlane(elbow - shoulder, direction);
        if (bend.sqrMagnitude < 0.0001f) bend = Vector3.ProjectOnPlane(model.up, direction);
        bend.Normalize();

        float along = (upperLength * upperLength - lowerLength * lowerLength + distance * distance) / (2f * distance);
        float perpendicular = Mathf.Sqrt(Mathf.Max(0f, upperLength * upperLength - along * along));
        Vector3 desiredElbow = shoulder + direction * along + bend * perpendicular;

        Quaternion upperDelta = Quaternion.FromToRotation(lower.position - shoulder, desiredElbow - shoulder);
        upper.rotation = upperDelta * upper.rotation;

        Vector3 currentHandVector = hand.position - lower.position;
        Vector3 desiredHandVector = target - lower.position;
        if (currentHandVector.sqrMagnitude > 0.0001f && desiredHandVector.sqrMagnitude > 0.0001f)
        {
            Quaternion lowerDelta = Quaternion.FromToRotation(currentHandVector, desiredHandVector);
            lower.rotation = lowerDelta * lower.rotation;
        }
    }

    private void AnimateShot(float elapsed)
    {
        float phase = Mathf.Clamp01(elapsed / 0.72f);
        float swing = Mathf.Sin(phase * Mathf.PI);
        float roll = shotStyle == 2 || shotStyle == 3 || shotStyle == 5 ? -100f : -72f;
        float lift = shotStyle == 4 || shotStyle == 6 || shotStyle == 7 ? 48f : (shotStyle == 0 ? 5f : 22f);
        if (batGrip != null)
            batGrip.localRotation = batRest * Quaternion.Euler(-lift * swing, 18f * swing, roll * swing);
        if (leftArm != null) leftArm.localRotation = leftArmRest * Quaternion.Euler(-48f * swing, -8f * swing, -30f * swing);
        if (rightArm != null) rightArm.localRotation = rightArmRest * Quaternion.Euler(-62f * swing, 12f * swing, 35f * swing);
        if (chest != null) chest.localRotation = chestRest * Quaternion.Euler(-9f * swing, 24f * swing, 0f);
        if (leftLeg != null) leftLeg.localRotation = leftLegRest * Quaternion.Euler(-10f * swing, 0f, -8f * swing);
    }

    private void AnimateBowling(float t)
    {
        float run = t < 0.75f ? Mathf.Sin(t * 18f) : 0f;
        float gather = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.65f, 1.05f, t));
        float release = Mathf.Clamp01((t - 1.05f) / 0.45f);
        float follow = Mathf.Clamp01((t - 1.5f) / 0.45f);
        if (leftLeg != null) leftLeg.localRotation = leftLegRest * Quaternion.Euler(run * 25f - follow * 25f, 0f, 0f);
        if (rightLeg != null) rightLeg.localRotation = rightLegRest * Quaternion.Euler(-run * 25f + follow * 30f, 0f, 0f);
        if (leftArm != null) leftArm.localRotation = leftArmRest * Quaternion.Euler(-run * 18f + gather * 35f, 0f, -gather * 20f);
        if (rightArm != null) rightArm.localRotation = rightArmRest * Quaternion.Euler(-gather * 145f + release * 125f - follow * 28f, 0f, -gather * 24f);
        if (chest != null) chest.localRotation = chestRest * Quaternion.Euler(-gather * 24f + follow * 30f, gather * 42f, 0f);
    }

    private void ResetPose()
    {
        if (leftArm != null) leftArm.localRotation = leftArmRest;
        if (rightArm != null) rightArm.localRotation = rightArmRest;
        if (leftLeg != null) leftLeg.localRotation = leftLegRest;
        if (rightLeg != null) rightLeg.localRotation = rightLegRest;
        if (chest != null) chest.localRotation = chestRest;
        if (batGrip != null)
        {
            batGrip.localPosition = batRestPosition;
            batGrip.localRotation = batRest;
        }
    }

    private bool TryPlayHumanoidAction(string triggerName)
    {
        if (!animatorDriven || humanoidAnimator == null) return false;
        foreach (AnimatorControllerParameter parameter in humanoidAnimator.parameters)
        {
            if (parameter.nameHash != Animator.StringToHash(triggerName) ||
                parameter.type != AnimatorControllerParameterType.Trigger) continue;
            humanoidAnimator.ResetTrigger(triggerName);
            humanoidAnimator.SetTrigger(triggerName);
            return true;
        }
        return false;
    }

    private void UpdateProxyHeadLook()
    {
        if (head == null) return;
        Quaternion look = headRest;
        if (ballToTrack != null)
        {
            Vector3 local = model.InverseTransformPoint(ballToTrack.position) - model.InverseTransformPoint(head.position);
            look = headRest * Quaternion.Euler(-Mathf.Clamp(local.y * 3f, -14f, 14f), Mathf.Clamp(local.x * 5f, -22f, 22f), 0f);
        }
        head.localRotation = Quaternion.Slerp(head.localRotation, look, 1f - Mathf.Exp(-7f * Time.deltaTime));
    }

    private void TrackHumanoidHead()
    {
        if (head == null || ballToTrack == null) return;
        Vector3 local = model.InverseTransformPoint(ballToTrack.position) - model.InverseTransformPoint(head.position);
        Quaternion target = headRest * Quaternion.Euler(-Mathf.Clamp(local.y * 3f, -14f, 14f),
            Mathf.Clamp(local.x * 5f, -22f, 22f), 0f);
        head.localRotation = Quaternion.Slerp(head.localRotation, target,
            1f - Mathf.Exp(-7f * Time.deltaTime));
    }

    private static Transform FirstBone(Animator animator, params HumanBodyBones[] bones)
    {
        foreach (HumanBodyBones bone in bones)
        {
            Transform result = CricketRigUtility.GetBone(animator, bone);
            if (result != null) return result;
        }
        return null;
    }

    private static Transform FindNamedDescendant(Transform root, string objectName)
    {
        if (root == null) return null;
        foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
            if (child.name == objectName) return child;
        return null;
    }
}
