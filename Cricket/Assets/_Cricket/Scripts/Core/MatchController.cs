using System;

namespace CricketGame.Core
{
    /// <summary>Coordinates innings transitions and produces a basic limited-overs result.</summary>
    public sealed class MatchController
    {
        private readonly MatchSettings settings;

        public MatchPhase Phase { get; private set; } = MatchPhase.Ready;
        public bool IsSecondInnings { get; private set; }
        public InningsScorecard FirstInnings { get; } = new InningsScorecard();
        public InningsScorecard SecondInnings { get; } = new InningsScorecard();
        public InningsScorecard CurrentInnings => IsSecondInnings ? SecondInnings : FirstInnings;
        public int Target => FirstInnings.TotalRuns + 1;
        public string Result { get; private set; } = string.Empty;

        public PlayerMatchState Players { get; }
        /// <summary>Overs per innings from the match settings; UI derives allocations from this.</summary>
        public int OversPerInnings => settings.oversPerInnings;
        public int BallsRemaining => settings.oversPerInnings * 6 - CurrentInnings.LegalBalls;
        public bool IsOverJustCompleted { get; private set; }

        public event Action<MatchPhase> PhaseChanged;
        public event Action<InningsScorecard, DeliveryOutcome> DeliveryRecorded;
        public event Action<int> OverCompleted;

        public MatchController(MatchSettings settings)
            : this(settings, new PlayerMatchState())
        {
        }

        public MatchController(MatchSettings settings, PlayerMatchState players)
        {
            this.settings = settings != null ? settings : throw new ArgumentNullException(nameof(settings));
            Players = players ?? throw new ArgumentNullException(nameof(players));

            // Initial batting/bowling configuration: Player 1 bats first.
            Players.SetBattingPlayer(1);
            Players.StrikerIndex = 0;
            Players.NonStrikerIndex = 1;
            Players.NextBatterIndex = 2;
            Players.CurrentBowlerIndex = 0;
            Players.AttachInnings(FirstInnings, isSecond: false);
        }

        public void StartMatch()
        {
            if (Phase != MatchPhase.Ready)
                throw new InvalidOperationException("A match can only be started once.");
            SetPhase(MatchPhase.FirstInnings);
        }

        public void RecordDelivery(DeliveryOutcome outcome)
        {
            if (Phase != MatchPhase.FirstInnings && Phase != MatchPhase.SecondInnings)
                throw new InvalidOperationException("The match is not accepting deliveries.");

            if (outcome == null)
                throw new ArgumentNullException(nameof(outcome));

            IsOverJustCompleted = false;

            InningsScorecard innings = CurrentInnings;

            // Free-hit protection: illegal dismissals are stripped but runs still count.
            if (innings.IsNextBallFreeHit && outcome.IsWicket &&
                !CricketRules.IsDismissalAllowedOnFreeHit(outcome.Dismissal))
            {
                outcome = new DeliveryOutcome(
                    outcome.BatterRuns,
                    outcome.Extra,
                    outcome.ExtraRuns,
                    DismissalType.None,
                    outcome.IsLegalDelivery,
                    outcome.IsFreeHit,
                    outcome.ScorerName,
                    outcome.OutcomeNotation,
                    outcome.CompletedRuns);
            }

            innings.Record(outcome);

            UpdatePlayerStatsForDelivery(outcome, innings);

            DeliveryRecorded?.Invoke(innings, outcome);

            HandleDismissalAndBattingOrder(outcome);
            HandleStrikeRotation(outcome);
            HandleOverCompletion(innings, outcome);

            if (Phase == MatchPhase.SecondInnings && innings.TotalRuns >= Target)
            {
                Result = "Chasing team won by " + (settings.wicketsPerInnings - innings.Wickets) + " wickets.";
                SetPhase(MatchPhase.Completed);
                return;
            }

            if (!CricketRules.IsInningsComplete(innings, settings.oversPerInnings, settings.wicketsPerInnings))
                return;

            if (Phase == MatchPhase.FirstInnings)
            {
                SetPhase(MatchPhase.InningsBreak);
                return;
            }

            if (innings.TotalRuns > FirstInnings.TotalRuns)
                Result = "Chasing team won.";
            else if (innings.TotalRuns < FirstInnings.TotalRuns)
                Result = "Defending team won by " + (FirstInnings.TotalRuns - innings.TotalRuns) + " runs.";
            else
                Result = settings.allowTie ? "Match tied." : "Match level.";
            SetPhase(MatchPhase.Completed);
        }

        private void UpdatePlayerStatsForDelivery(DeliveryOutcome outcome, InningsScorecard innings)
        {
            BatterStats striker = Players.Striker;
            BowlerStats bowler = Players.CurrentBowler;

            bool batterRunsCountForStats = outcome.BatterRuns >= 0 &&
                (outcome.Extra == ExtraType.None || outcome.Extra == ExtraType.NoBall);

            if (batterRunsCountForStats)
            {
                striker.BallsFaced++;
                striker.Runs += outcome.BatterRuns;
                if (outcome.BatterRuns == 4)
                    striker.Fours++;
                else if (outcome.BatterRuns == 6)
                    striker.Sixes++;
            }

            if (outcome.IsLegalDelivery)
                bowler.LegalBalls++;

            int runsConceded = 0;
            if (outcome.Extra == ExtraType.Wide || outcome.Extra == ExtraType.NoBall)
                runsConceded += outcome.ExtraRuns;
            runsConceded += outcome.BatterRuns;
            bowler.RunsConceded += runsConceded;

            if (outcome.Extra == ExtraType.Wide)
                bowler.Wides++;
            else if (outcome.Extra == ExtraType.NoBall)
                bowler.NoBalls++;

            if (outcome.IsWicket &&
                outcome.Dismissal != DismissalType.RunOut &&
                outcome.Dismissal != DismissalType.ObstructingTheField &&
                outcome.Dismissal != DismissalType.RetiredOut)
            {
                bowler.Wickets++;
            }

            // Maidens: when this bowler completes a six-ball over with zero runs conceded.
            if (outcome.IsLegalDelivery && bowler.LegalBalls % 6 == 0)
            {
                int overRuns = CalculateRunsConcededInCurrentOver(innings);
                if (overRuns == 0)
                    bowler.Maidens++;
            }
        }

        private int CalculateRunsConcededInCurrentOver(InningsScorecard innings)
        {
            // Walk back through the innings' deliveries, counting the last six legal balls
            // and summing every run conceded in that span (wides/no-balls in the over count
            // too, so an over containing one can never be a maiden).
            var deliveries = innings.Deliveries;
            int index = deliveries.Count - 1;
            int legalBallsToCount = 6;
            int runs = 0;

            while (index >= 0 && legalBallsToCount > 0)
            {
                DeliveryOutcome d = deliveries[index];
                runs += RunsConcededOn(d);
                if (d.IsLegalDelivery)
                    legalBallsToCount--;
                index--;
            }

            // Extras bowled before the over's first legal ball still belong to this over.
            while (index >= 0 && !deliveries[index].IsLegalDelivery)
            {
                runs += RunsConcededOn(deliveries[index]);
                index--;
            }

            return runs;
        }

        private static int RunsConcededOn(DeliveryOutcome outcome)
        {
            int runs = 0;
            if (outcome.Extra == ExtraType.Wide || outcome.Extra == ExtraType.NoBall)
                runs += outcome.ExtraRuns;
            runs += outcome.BatterRuns;
            return runs;
        }

        private void HandleDismissalAndBattingOrder(DeliveryOutcome outcome)
        {
            if (!outcome.IsWicket)
                return;

            int dismissedIndex = Players.StrikerIndex;
            if (outcome.Dismissal == DismissalType.RunOut && !string.IsNullOrEmpty(outcome.ScorerName))
            {
                BatterStats nonStriker = Players.NonStriker;
                if (string.Equals(nonStriker.Name, outcome.ScorerName, StringComparison.OrdinalIgnoreCase))
                    dismissedIndex = Players.NonStrikerIndex;
            }

            Players.DismissBatter(dismissedIndex, outcome.Dismissal, outcome.ScorerName);

            int next = Players.PromoteNextBatter();
            if (next < 0)
                return;

            if (dismissedIndex == Players.StrikerIndex)
            {
                Players.StrikerIndex = next;
            }
            else
            {
                Players.NonStrikerIndex = next;
            }
        }

        private void HandleStrikeRotation(DeliveryOutcome outcome)
        {
            if (outcome.CompletedRuns % 2 != 0)
                Players.SwapStrike();
        }

        private void HandleOverCompletion(InningsScorecard innings, DeliveryOutcome outcome)
        {
            if (!outcome.IsLegalDelivery)
                return;

            if (innings.LegalBalls % 6 != 0)
                return;

            IsOverJustCompleted = true;
            Players.SwapStrike();
            OverCompleted?.Invoke(innings.CompletedOvers);
        }

        public void StartSecondInnings()
        {
            if (Phase != MatchPhase.InningsBreak)
                throw new InvalidOperationException("The first innings must finish before the second begins.");

            IsSecondInnings = true;
            SetPhase(MatchPhase.SecondInnings);

            Players.SetBattingPlayer(2);
            Players.StrikerIndex = 0;
            Players.NonStrikerIndex = 1;
            Players.NextBatterIndex = 2;
            Players.CurrentBowlerIndex = 0;
            Players.AttachInnings(SecondInnings, isSecond: true);
        }

        public void Abandon()
        {
            if (Phase == MatchPhase.Completed)
                return;
            SetPhase(MatchPhase.Abandoned);
        }

        private void SetPhase(MatchPhase phase)
        {
            Phase = phase;
            PhaseChanged?.Invoke(phase);
        }
    }
}
