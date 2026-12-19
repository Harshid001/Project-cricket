namespace CricketGame.Core
{
    /// <summary>Small, testable rules helpers used by gameplay and scorekeeping.</summary>
    public static class CricketRules
    {
        public static bool IsLegalDelivery(ExtraType extra)
        {
            return extra != ExtraType.Wide && extra != ExtraType.NoBall;
        }

        public static int BoundaryRuns(bool ballTouchedGroundAfterBat)
        {
            return ballTouchedGroundAfterBat ? 4 : 6;
        }

        public static bool IsInningsComplete(InningsScorecard scorecard, int maxOvers, int maxWickets)
        {
            if (scorecard == null)
                return true;

            bool allOut = maxWickets > 0 && scorecard.Wickets >= maxWickets;
            bool oversComplete = maxOvers > 0 && scorecard.LegalBalls >= maxOvers * 6;
            return allOut || oversComplete;
        }

        /// <summary>Dismissals allowed to stand on a free hit.</summary>
        public static bool IsDismissalAllowedOnFreeHit(DismissalType dismissal)
        {
            switch (dismissal)
            {
                case DismissalType.RunOut:
                case DismissalType.ObstructingTheField:
                case DismissalType.RetiredOut:
                    return true;
                default:
                    return false;
            }
        }
    }
}
