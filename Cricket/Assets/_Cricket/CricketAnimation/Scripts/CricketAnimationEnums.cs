using System;

namespace CricketGame.Animation
{
    #region High-level animation domains

    /// <summary>Major animation domains handled by the animation system.</summary>
    public enum AnimationDomain
    {
        None,
        Idle,
        Batting,
        Bowling,
        Running,
        Fielding,
        Catching,
        Throwing,
        Wicketkeeping,
        WicketDismissal,
        Celebration,
        Gesture,
        Umpire
    }

    /// <summary>Broad animation state used by the master controller for layer blending.</summary>
    public enum AnimationState
    {
        None,
        Idle,
        BattingStance,
        BattingShot,
        BowlingRunUp,
        BowlingDelivery,
        BowlingFollowThrough,
        Running,
        FieldingIdle,
        FieldingMove,
        Catching,
        Throwing,
        Wicketkeeping,
        Dismissal,
        Celebration,
        Gesture,
        UmpireSignal
    }

    #endregion

    #region Batting

    /// <summary>Shot types mirrored from the gameplay layer (CricketGame.Gameplay.Batting.ShotType) plus animation-only variants.</summary>
    public enum BattingShotAnim
    {
        None,
        DefensiveForward,
        DefensiveBackFoot,
        StraightDriveFront,
        StraightDriveBack,
        CoverDrive,
        ExtraCoverDrive,
        OffDrive,
        OnDrive,
        Flick,
        LegGlance,
        SquareCut,
        LateCut,
        Uppercut,
        Pull,
        Hook,
        Sweep,
        ReverseSweep,
        PaddleSweep,
        SwitchHit,
        Scoop,
        Ramp,
        LeaveBall,
        Beaten,
        Edged,
        Mistimed,
        BigSix,
        RunningPush,
        BatTap,
        Guard
    }

    /// <summary>Batting stance variations.</summary>
    public enum BattingStanceAnim
    {
        Normal,
        Aggressive,
        Defensive,
        Open,
        Closed,
        HighBacklift,
        LowBacklift,
        Ready,
        Idle
    }

    /// <summary>Batter handedness.</summary>
    public enum BattingHand
    {
        Right,
        Left
    }

    #endregion

    #region Bowling

    public enum BowlingStyleAnim
    {
        None,
        RightArmFast,
        LeftArmFast,
        FastInswing,
        FastOutswing,
        Yorker,
        Bouncer,
        SlowerBall,
        FullLength,
        Wide,
        OffSpin,
        LegSpin,
        Googly,
        Doosra,
        TopSpinner,
        ArmBall,
        Flighted
    }

    public enum BowlingPhaseAnim
    {
        None,
        Idle,
        RunUpPreparation,
        RunUp,
        Gather,
        Jump,
        FrontFootLanding,
        BackFootLanding,
        DeliveryStride,
        BallRelease,
        FollowThrough,
        Recovery,
        ReturnToMark
    }

    #endregion

    #region Running

    public enum RunningAnim
    {
        None,
        Idle,
        Jog,
        Run,
        Sprint,
        Accelerate,
        Decelerate,
        TurnLeft,
        TurnRight,
        SharpTurnCrease,
        ReachCrease,
        GroundBat,
        StretchBat,
        Dive,
        Fall,
        Recover,
        SlowAfterRun,
        CallRun,
        CancelRun,
        ChangeDirection,
        QuickSingle,
        DoubleRun,
        TripleRun,
        ReturnToCrease
    }

    #endregion

    #region Fielding / Catching / Throwing

    public enum FieldingAnim
    {
        None,
        Idle,
        Alert,
        Shuffle,
        MoveForward,
        MoveBackward,
        Sprint,
        Jump,
        Dive
    }

    public enum CatchingAnim
    {
        None,
        Straight,
        High,
        Low,
        DivingForward,
        DivingBackward,
        Running,
        OneHanded,
        TwoHanded,
        Overhead,
        Sliding,
        CloseIn,
        Reflex,
        AfterDeflection,
        Jumping,
        Boundary
    }

    public enum ThrowingAnim
    {
        None,
        Underarm,
        Overarm,
        Sidearm,
        QuickRelease,
        LongDistance,
        ToWicketkeeper,
        ToBowler,
        ToStrikersEnd,
        ToNonStrikersEnd,
        Relay,
        Running,
        Jumping
    }

    public enum PickupAnim
    {
        None,
        Normal,
        Low,
        OneHanded,
        TwoHanded,
        Running,
        Sliding,
        Diving,
        SlowBall,
        FastBall,
        Deflected,
        Boundary
    }

    #endregion

    #region Wicketkeeping

    public enum WicketkeepingAnim
    {
        None,
        Crouch,
        DeepCrouch,
        Ready,
        FootAdjust,
        MoveLeft,
        MoveRight,
        CollectLow,
        CollectWide,
        DiveLeft,
        DiveRight,
        DiveForward,
        CatchBehind,
        CatchHigh,
        CatchLow,
        Gather,
        StumpPrepare,
        Stump,
        RemoveBails,
        StandUp,
        Appeal,
        CelebrateDismissal
    }

    #endregion

    #region Dismissal / Umpire / Celebration / Gesture

    public enum DismissalAnim
    {
        None,
        Bowled,
        Caught,
        RunOut,
        Stumped,
        LBW,
        HitWicket,
        EdgeReaction,
        MissedBall,
        Beaten,
        ReviewAppeal,
        WalkOff,
        WalkIn
    }

    public enum UmpireSignalAnim
    {
        None,
        Out,
        NotOut,
        Four,
        Six,
        Wide,
        NoBall,
        DeadBall,
        Bye,
        LegBye,
        OneRun,
        ShortRun,
        NewBall,
        DrinkBreak,
        EndOfOver
    }

    public enum CelebrationAnim
    {
        None,
        Normal,
        Jumping,
        FistPump,
        RunToTeammates,
        ArmsRaised,
        PointSky,
        GroupCelebration,
        TeamHug,
        HighFive,
        ChestBump,
        Wicket,
        Catch,
        Boundary,
        Six,
        Winning,
        FinalOver
    }

    public enum GestureAnim
    {
        None,
        AdjustGloves,
        AdjustHelmet,
        AdjustPads,
        TapBat,
        LookToBowler,
        TalkToPartner,
        CallRun,
        NoRun,
        Frustration,
        Disappointment,
        CelebrateBoundary,
        CelebrateSix,
        RaiseBat,
        WalkBack,
        InspectBall,
        PolishBall,
        WalkBackBowler,
        AdjustWristband,
        PointField,
        CaptainLook,
        Applaud,
        CallForBall,
        Point,
        AskCatch,
        CelebrateCatch,
        RaiseHands,
        Cheer,
        HighFiveFielder,
        FrustrationMissedCatch,
        Encourage
    }

    #endregion

    /// <summary>Animation event kinds fired for gameplay synchronisation.</summary>
    public enum AnimationEventKind
    {
        None,
        BatImpact,          // bat is at the hitting zone / contact frame
        BallRelease,        // bowler/fielder releases the ball
        BatContact,         // bat contacts ball
        BallContact,        // fielder/keeper hands contact the ball
        StumpsHit,          // ball strikes the stumps
        BailsFall,          // bails dislodge
        CreaseGrounded,     // bat grounded inside crease
        CatchSecured,       // catch held securely
        ThrowReleased,      // throw leaves the hand
        FootPlant,          // foot planted (for foot IK / run sync)
        AnimationEnd        // clip reached its end
    }

    /// <summary>Source of an animation clip (for the build report / documentation).</summary>
    public enum AnimationSource
    {
        Procedural,         // authored in-code via keyframes
        AuthoredFBX,        // hand / motion-captured FBX imported
        ExternalLibrary     // third-party / CC0 source
    }
}
