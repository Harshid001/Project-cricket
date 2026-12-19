using UnityEngine;
using UnityEngine.InputSystem;
using CricketGame.Core;
using CricketGame.Gameplay.Bowling;
using CricketGame.Gameplay.Batting;

/// <summary>
/// Single-player graybox loop: bowl with Space, switch delivery profiles with 1-4,
/// then time a shot with J/K/L/U/I/O/P/N. Local, Unity physics, no network code.
/// </summary>
public sealed class CricketPrototypeGame : MonoBehaviour
{
    [Header("Scene references")]
    [SerializeField] private Rigidbody ballPrefab;
    [SerializeField] private Rigidbody readyBall;
    [SerializeField] private Transform releasePoint;
    [SerializeField] private Transform batter;
    [SerializeField] private Transform bat;
    [SerializeField] private MatchSettings matchSettings;

    [Header("Prototype tuning")]
    [SerializeField] private float boundaryRadius = 68f;

    [Header("Delivery profiles (1-4 in game)")]
    [SerializeField] private DeliveryProfile[] deliveryProfiles;

    private CricketBallActor activeBall;
    private MatchSettings runtimeMatchSettings;
    private MatchController matchController;
    private BowlingController bowlingController;
    private BattingController battingController;
    private BatterPositionController batterPosition;
    private CricketMatchCamera matchCamera;
    private string status = "Press SPACE to bowl";
    private string timingFeedback = "";
    private string deliveryFeedback = "";
    private bool deliveryResolved;

    private CricketProceduralPlayer batterAnimation;
    private CricketProceduralPlayer bowlerAnimation;
    private DeliveryProfile activeProfile;
    private int activeProfileIndex;
    private float deliveryTimeoutTimer;
    private float atRestTimer;
    private Vector3 bowlerMarkPosition;
    private bool runUpPending;
    private Vector3 prevBallPos;
    private bool hasPrevBallPos;
    private bool trackedShotContact;
    private bool shotAttemptedThisDelivery;

    private const float StrikerStumpZ = 10.06f;
    private const float RunUpDuration = 1.4f;

    private void Start()
    {
        bowlingController = GetComponent<BowlingController>();
        if (bowlingController == null)
            bowlingController = gameObject.AddComponent<BowlingController>();

        battingController = GetComponent<BattingController>();
        if (battingController == null)
            battingController = gameObject.AddComponent<BattingController>();

        batterPosition = GetComponent<BatterPositionController>();
        if (batterPosition == null)
            batterPosition = gameObject.AddComponent<BatterPositionController>();
        batterPosition.Configure(batter, battingController);

        Camera mainCamera = Camera.main;
        if (mainCamera != null)
        {
            matchCamera = mainCamera.GetComponent<CricketMatchCamera>();
            if (matchCamera == null)
                matchCamera = mainCamera.gameObject.AddComponent<CricketMatchCamera>();
            Transform bowler = GameObject.Find("Bowler Placeholder")?.transform;
            Transform pitch = GameObject.Find("Pitch")?.transform;
            matchCamera.Configure(batter, bowler, pitch);
        }

        foreach (CricketProceduralPlayer playerAnimation in FindObjectsByType<CricketProceduralPlayer>(FindObjectsSortMode.None))
        {
            if (playerAnimation.IsBatter) batterAnimation = playerAnimation;
            else bowlerAnimation = playerAnimation;
        }

        runtimeMatchSettings = matchSettings != null ? matchSettings : ScriptableObject.CreateInstance<MatchSettings>();
        matchController = new MatchController(runtimeMatchSettings);
        matchController.StartMatch();

        if (readyBall == null && ballPrefab != null && releasePoint != null)
            readyBall = Instantiate(ballPrefab, releasePoint.position, Quaternion.identity);

        if (readyBall != null)
            readyBall.isKinematic = true;

        if (bowlerAnimation != null)
            bowlerMarkPosition = bowlerAnimation.transform.position;

        if (deliveryProfiles != null && deliveryProfiles.Length > 0)
        {
            activeProfileIndex = 0;
            activeProfile = deliveryProfiles[0];
        }
        deliveryFeedback = activeProfile != null ? activeProfile.deliveryName : "Default";

        battingController.Configure(null, bat, batterAnimation, batter);
    }

    private void Update()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard == null)
            return;

        if (keyboard.enterKey.wasPressedThisFrame && matchController.Phase == MatchPhase.InningsBreak)
        {
            matchController.StartSecondInnings();
            status = "Second innings — target " + matchController.Target + " runs";
        }

        bool inningsActive = matchController.Phase == MatchPhase.FirstInnings || matchController.Phase == MatchPhase.SecondInnings;

        // Crease positioning: A/D shuffle, S/W depth, C re-center. Allowed whenever the
        // innings is live and the current delivery has not been resolved (run-up, mark,
        // and ball in flight), locking while a swing is committed.
        if (batterPosition != null && inningsActive)
            batterPosition.Tick(keyboard, !deliveryResolved);

        // Procedural footwork visual sync.
        if (batterAnimation != null && batterPosition != null)
            batterAnimation.SetCreaseMoveInput(batterPosition.MoveInput);

        // Delivery profile switcher: keys 1-4.
        if (deliveryProfiles != null && deliveryProfiles.Length > 0 && inningsActive)
        {
            Key[] digitKeys = { Key.Digit1, Key.Digit2, Key.Digit3, Key.Digit4 };
            for (int i = 0; i < Mathf.Min(4, deliveryProfiles.Length); i++)
            {
                if (keyboard[digitKeys[i]].wasPressedThisFrame)
                {
                    activeProfileIndex = i;
                    activeProfile = deliveryProfiles[i];
                    deliveryFeedback = activeProfile != null ? activeProfile.deliveryName : "Default";
                }
            }
        }

        if (inningsActive && keyboard.spaceKey.wasPressedThisFrame
            && (activeBall == null || deliveryResolved) && !runUpPending)
        {
            BeginRunUp();
        }

        // Shot keys route through BattingController (owns window/timing/contact).
        if (activeBall != null && !deliveryResolved && !activeBall.HasBeenHit && battingController != null)
        {
            if (keyboard.jKey.wasPressedThisFrame) TryShot(ShotType.StraightDrive);
            else if (keyboard.kKey.wasPressedThisFrame) TryShot(ShotType.CoverDrive);
            else if (keyboard.lKey.wasPressedThisFrame) TryShot(ShotType.LoftedDrive);
            else if (keyboard.uKey.wasPressedThisFrame) TryShot(ShotType.Pull);
            else if (keyboard.iKey.wasPressedThisFrame) TryShot(ShotType.Cut);
            else if (keyboard.oKey.wasPressedThisFrame) TryShot(ShotType.Sweep);
            else if (keyboard.pKey.wasPressedThisFrame) TryShot(ShotType.Hook);
            else if (keyboard.nKey.wasPressedThisFrame) TryShot(ShotType.LateDefence);
        }

        if (activeBall != null && !deliveryResolved)
        {
            if (activeBall.HasBeenHit && !trackedShotContact)
            {
                trackedShotContact = true;
                if (battingController != null)
                    timingFeedback = TimingLabel(battingController.LastTiming) + " " + battingController.LastShotName;
                if (matchCamera != null)
                    matchCamera.FollowShot(activeBall.transform);
            }
            else if (shotAttemptedThisDelivery && !activeBall.HasBeenHit
                && battingController != null && battingController.LastTiming == TimingQuality.Missed)
            {
                shotAttemptedThisDelivery = false;
                timingFeedback = TimingLabel(TimingQuality.Missed);
            }
        }

        if (activeBall != null && activeBall.HasBeenHit && keyboard.rKey.wasPressedThisFrame && matchCamera != null)
            matchCamera.BeginImpactReplay(activeBall.transform);

        // The ready ball rides the bowler's RightHand during the run-up.
        if (runUpPending && readyBall != null && bowlerAnimation != null
            && bowlerAnimation.TryGetRightHandPosition(out Vector3 handPosition))
            readyBall.position = handPosition;

        ResolveDelivery();
    }

    private void FixedUpdate()
    {
        // Swept blade contact runs on the physics clock so it can never lag a frame.
        if (activeBall != null && !deliveryResolved && battingController != null)
            battingController.SimulateSwing(Time.fixedDeltaTime);
    }

    private void BeginRunUp()
    {
        runUpPending = true;
        if (batterPosition != null)
            batterPosition.NotifyNewDelivery();
        if (matchCamera != null)
            matchCamera.SetMode(CricketMatchCamera.CameraMode.Bowling);

        if (readyBall == null)
        {
            if (activeBall != null)
            {
                activeBall.ResetForDelivery();
                readyBall = activeBall.GetComponent<Rigidbody>();
                activeBall = null;
            }
            else if (ballPrefab != null)
            {
                Vector3 spawnPos = releasePoint != null ? releasePoint.position : bowlerMarkPosition + Vector3.up * 1.4f;
                readyBall = Instantiate(ballPrefab, spawnPos, Quaternion.identity);
            }
        }

        if (bowlerAnimation != null)
        {
            bowlerAnimation.RunUpRelease -= OnRunUpRelease;
            bowlerAnimation.RunUpRelease += OnRunUpRelease;
            Vector3 crease = new Vector3(bowlerMarkPosition.x, bowlerMarkPosition.y, -10.5f);
            bowlerAnimation.BeginRunUp(bowlerMarkPosition, crease, RunUpDuration);
            if (readyBall != null)
                readyBall.isKinematic = true;
        }
        else
        {
            // No procedural bowler: deliver immediately from the release point.
            BowlDelivery(releasePoint != null ? releasePoint.position : Vector3.zero);
        }
    }

    private void OnRunUpRelease(Vector3 handPosition)
    {
        BowlDelivery(handPosition);
    }

    private void BowlDelivery(Vector3 releasePosition)
    {
        if (deliveryResolved && activeBall != null)
            Destroy(activeBall.gameObject);

        if (activeProfile != null)
        {
            // Profile path: solve velocity from the live release position (bowler's hand).
            activeBall = bowlingController.Deliver(ballPrefab, readyBall, releasePosition, activeProfile, StrikerStumpZ);
        }
        else
        {
            // Explicit-velocity fallback (no profile assigned).
            Vector3 fallback = new Vector3(0f, 2.5f, 22f);
            activeBall = releasePoint != null
                ? bowlingController.Deliver(ballPrefab, readyBall, releasePoint, fallback)
                : bowlingController.Deliver(ballPrefab, readyBall, releasePosition, fallback);
        }

        readyBall = null;
        if (batterAnimation != null && activeBall != null)
        {
            batterAnimation.TrackBall(activeBall.transform);
            battingController.Configure(activeBall, bat, batterAnimation, batter);
        }
        if (matchCamera != null && activeBall != null)
            matchCamera.FollowDelivery(activeBall.transform);

        deliveryResolved = false;
        stumpsChecked = false;
        deliveryTimeoutTimer = 0f;
        atRestTimer = 0f;
        prevBallPos = Vector3.zero;
        hasPrevBallPos = false;
        trackedShotContact = false;
        shotAttemptedThisDelivery = false;
        timingFeedback = "";
        float kph = activeProfile != null ? activeProfile.SpeedKph : 79.2f;
        string profileName = activeProfile != null ? activeProfile.deliveryName : "Default";
        deliveryFeedback = profileName + " · " + Mathf.RoundToInt(kph) + " km/h";
        status = "Ball coming — J straight · K cover · L loft · U pull · I cut · O sweep · P hook · N late";
        runUpPending = false;
    }

    private void TryShot(ShotType shot)
    {
        if (battingController == null || activeBall == null)
            return;

        if (battingController.TryPlayShot(shot, out TimingQuality timing))
        {
            shotAttemptedThisDelivery = true;
            timingFeedback = TimingLabel(timing) + " " + battingController.LastShotName;
        }
        else
        {
            timingFeedback = "Out of window";
        }
    }

    private static string TimingLabel(TimingQuality timing)
    {
        return timing switch
        {
            TimingQuality.Perfect => "PERFECT",
            TimingQuality.Good => "GOOD",
            TimingQuality.Early => "EARLY",
            TimingQuality.Late => "LATE",
            _ => "MISSED",
        };
    }

    private void ResolveDelivery()
    {
        if (activeBall == null || deliveryResolved)
            return;

        Vector3 ballPosition = activeBall.transform.position;
        Vector3 prev = prevBallPos;
        bool hadPrev = hasPrevBallPos;
        prevBallPos = ballPosition;
        hasPrevBallPos = true;

        Rigidbody body = activeBall.GetComponent<Rigidbody>();
        float speed = body != null ? body.linearVelocity.magnitude : 0f;

        // Wicket: swept check across the striker's stumps (z = 10.06) without being hit.
        if (!activeBall.HasBeenHit && !stumpsChecked && hadPrev
            && prev.z < StrikerStumpZ && ballPosition.z >= StrikerStumpZ)
        {
            stumpsChecked = true;
            float dz = ballPosition.z - prev.z;
            float frac = dz > 1e-5f ? Mathf.Clamp01((StrikerStumpZ - prev.z) / dz) : 1f;
            Vector3 atStumps = Vector3.Lerp(prev, ballPosition, frac);
            if (Mathf.Abs(atStumps.x) < 0.20f && atStumps.y >= -0.05f && atStumps.y < 0.75f)
            {
                timingFeedback = "BOWLED!";
                FinishDelivery(new DeliveryOutcome(0, dismissal: DismissalType.Bowled), "BOWLED! Cleaned him up");
                return;
            }
        }

        // Missed everything past the keeper.
        if (!activeBall.HasBeenHit && ballPosition.z > 12.5f)
        {
            FinishDelivery(DeliveryOutcome.DotBall(), "Dot ball — beaten by the delivery");
            return;
        }

        // Boundary: 4 if it touched the ground since the hit, else 6.
        Vector2 fromPitchCenter = new Vector2(ballPosition.x, ballPosition.z);
        if (activeBall.HasBeenHit && fromPitchCenter.magnitude >= boundaryRadius)
        {
            int runs = CricketRules.BoundaryRuns(activeBall.HasTouchedGroundSinceHit);
            timingFeedback = runs == 6 ? "SIX!" : "FOUR!";
            FinishDelivery(new DeliveryOutcome(runs), runs + " runs!");
            return;
        }

        // Ball at rest on the ground: score by distance run (0-3).
        bool onGround = ballPosition.y < 0.25f;
        if (activeBall.HasBeenHit && onGround && speed < 0.35f)
        {
            atRestTimer += Time.deltaTime;
            if (atRestTimer >= 0.6f)
            {
                int runs = Mathf.Clamp(Mathf.FloorToInt(fromPitchCenter.magnitude / 9f), 0, 3);
                FinishDelivery(new DeliveryOutcome(runs), runs == 0 ? "Dot ball" : runs + " run(s)");
                return;
            }
        }
        else
        {
            atRestTimer = 0f;
        }

        // Timeout fallback.
        deliveryTimeoutTimer += Time.deltaTime;
        if (deliveryTimeoutTimer >= 6.5f)
        {
            if (activeBall.HasBeenHit)
            {
                int runs = Mathf.Clamp(Mathf.FloorToInt(fromPitchCenter.magnitude / 9f), 0, 3);
                FinishDelivery(new DeliveryOutcome(runs), runs == 0 ? "Dot ball" : runs + " run(s)");
            }
            else
            {
                FinishDelivery(DeliveryOutcome.DotBall(), "Dot ball — delivery timed out");
            }
        }
    }

    private bool stumpsChecked;

    /// <summary>True while the incoming ball is inside the trigger window and no shot has been committed.</summary>
    private bool inSwingWindow =>
        battingController != null && activeBall != null && !deliveryResolved
        && battingController.IsBallInTriggerWindow();

    private void FinishDelivery(DeliveryOutcome outcome, string result)
    {
        if (deliveryResolved)
            return;

        deliveryResolved = true;
        stumpsChecked = false;
        if (matchCamera != null)
            matchCamera.ClearShot();
        matchController.RecordDelivery(outcome);
        if (matchController.Phase == MatchPhase.InningsBreak)
            status = "First innings complete — press ENTER to begin the chase";
        else if (matchController.Phase == MatchPhase.Completed)
            status = matchController.Result;
        else
            status = result + " — press SPACE for the next ball";
    }

    private void OnGUI()
    {
        GUI.Box(new Rect(16f, 16f, 440f, 214f), "CRICKET · PROTOTYPE");
        InningsScorecard innings = matchController != null ? matchController.CurrentInnings : null;
        string phase = matchController == null ? "Loading" : matchController.Phase.ToString();
        string score = innings == null ? "0 / 0     0.0" : innings.TotalRuns + " / " + innings.Wickets + "     " + innings.OversDisplay;
        GUI.Label(new Rect(32f, 44f, 400f, 24f), phase + "  ·  " + score);
        GUI.Label(new Rect(32f, 68f, 400f, 24f), status);
        GUI.Label(new Rect(32f, 92f, 400f, 24f), "Delivery: " + deliveryFeedback);
        string guard = batterPosition != null ? batterPosition.GuardLabel : "";
        GUI.Label(new Rect(32f, 116f, 180f, 24f), "Guard: " + guard);
        if (inSwingWindow)
        {
            GUIStyle cueStyle = new GUIStyle(GUI.skin.label) { fontSize = 15, fontStyle = FontStyle.Bold, normal = { textColor = Color.green } };
            GUI.Label(new Rect(220f, 116f, 200f, 24f), "READY — SWING!", cueStyle);
        }
        if (!string.IsNullOrEmpty(timingFeedback))
        {
            GUIStyle style = new GUIStyle(GUI.skin.label) { fontSize = 18, fontStyle = FontStyle.Bold };
            GUI.Label(new Rect(32f, 140f, 400f, 28f), timingFeedback, style);
        }
        GUI.Label(new Rect(32f, 172f, 404f, 48f),
            "SPACE Bowl   A/D Move Side   S Step Back   W Forward   C Reset\n1-4 Delivery   J/K/L/U/I/O/P/N Shots   R Replay   ENTER Chase");
    }
}
