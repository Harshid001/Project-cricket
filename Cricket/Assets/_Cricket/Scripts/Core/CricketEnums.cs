namespace CricketGame.Core
{
    public enum MatchPhase
    {
        Ready,
        FirstInnings,
        InningsBreak,
        SecondInnings,
        Completed,
        Abandoned
    }

    public enum ExtraType
    {
        None,
        Wide,
        NoBall,
        Bye,
        LegBye,
        Penalty
    }

    public enum DismissalType
    {
        None,
        Bowled,
        Caught,
        LegBeforeWicket,
        RunOut,
        Stumped,
        HitWicket,
        ObstructingTheField,
        RetiredOut
    }

    public enum DeliveryPhase
    {
        BowlerPreparation,
        BowlerRunUp,
        BallRelease,
        BallInFlight,
        BatsmanReaction,
        BatSwing,
        ContactResolved,
        FieldingAndRunning,
        DeliveryOutcomeEvaluated,
        ReplayOrCelebration,
        ResetForNextDelivery
    }

    public enum ShotPowerMode
    {
        Defensive,
        Balanced,
        Lofted
    }
}
