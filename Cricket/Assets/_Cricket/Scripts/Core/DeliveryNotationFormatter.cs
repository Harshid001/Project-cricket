namespace CricketGame.Core
{
    /// <summary>Turns a delivery result into the short scorecard notation (W, 4, 6, Wd+1, 2b, 0, ...).</summary>
    public static class DeliveryNotationFormatter
    {
        public static string Format(DeliveryOutcome outcome)
        {
            if (outcome == null)
                return string.Empty;
            if (!string.IsNullOrEmpty(outcome.OutcomeNotation))
                return outcome.OutcomeNotation;

            switch (outcome.Extra)
            {
                case ExtraType.Wide:
                    return FormatWide(outcome);

                case ExtraType.NoBall:
                    return FormatNoBall(outcome);

                case ExtraType.Bye:
                    return outcome.ExtraRuns + "b";

                case ExtraType.LegBye:
                    return outcome.ExtraRuns + "lb";

                default:
                    break;
            }

            if (outcome.IsWicket)
                return outcome.BatterRuns == 0 ? "W" : outcome.BatterRuns + "+W";

            return outcome.BatterRuns.ToString();
        }

        private static string FormatWide(DeliveryOutcome outcome)
        {
            int runsRun = outcome.CompletedRuns;
            string baseNotation = runsRun > 0 ? "Wd+" + runsRun : "Wd";

            if (outcome.IsWicket)
                return baseNotation + "+W";

            return baseNotation;
        }

        private static string FormatNoBall(DeliveryOutcome outcome)
        {
            string baseNotation = outcome.BatterRuns > 0 ? "Nb+" + outcome.BatterRuns : "Nb";

            if (outcome.IsWicket)
                return baseNotation + "+W";

            return baseNotation;
        }
    }
}
