using System;
using System.Collections.Generic;

namespace CricketGame.Core
{
    /// <summary>Which of the two human players' squads a side belongs to.</summary>
    public enum TeamSide
    {
        Meridian,
        Redcliff
    }

    /// <summary>Mutable per-batter statistics for one match.</summary>
    public sealed class BatterStats
    {
        public BatterStats(string name)
        {
            Name = name ?? string.Empty;
        }

        public string Name { get; }
        public int Runs { get; set; }
        public int BallsFaced { get; set; }
        public int Fours { get; set; }
        public int Sixes { get; set; }
        public bool IsOut { get; set; }
        public DismissalType Dismissal { get; set; } = DismissalType.None;
        public string DismissalDescription { get; set; } = string.Empty;
    }

    /// <summary>Mutable per-bowler statistics for one match. Overs are derived from legal balls.</summary>
    public sealed class BowlerStats
    {
        public BowlerStats(string name)
        {
            Name = name ?? string.Empty;
        }

        public string Name { get; }
        public int LegalBalls { get; set; }
        public int CompletedOvers => LegalBalls / 6;
        public int BallsInCurrentOver => LegalBalls % 6;
        public string OversDisplay => CompletedOvers + "." + BallsInCurrentOver;
        public int Maidens { get; set; }
        public int RunsConceded { get; set; }
        public int Wickets { get; set; }
        public int Wides { get; set; }
        public int NoBalls { get; set; }
    }

    /// <summary>The batters and bowlers available to one team for a match.</summary>
    public sealed class TeamInningsLineup
    {
        public TeamInningsLineup(IReadOnlyList<BatterStats> batters, IReadOnlyList<BowlerStats> bowlers)
        {
            Batters = batters ?? throw new ArgumentNullException(nameof(batters));
            Bowlers = bowlers ?? throw new ArgumentNullException(nameof(bowlers));
        }

        public IReadOnlyList<BatterStats> Batters { get; }
        public IReadOnlyList<BowlerStats> Bowlers { get; }
    }

    /// <summary>
    /// Pure, deterministic per-player match state: squads, batting order, strike rotation and
    /// bowler rotation. Knows nothing about Unity or the ball simulation.
    /// </summary>
    public sealed class PlayerMatchState
    {
        public const int MinSquadBatters = 2;
        public const int MinSquadBowlers = 5;

        private InningsScorecard attachedInnings;

        public PlayerMatchState()
            : this(DefaultTeam1Batters, DefaultTeam1Bowlers, DefaultTeam2Batters, DefaultTeam2Bowlers)
        {
        }

        public PlayerMatchState(
            IReadOnlyList<string> team1Batters,
            IReadOnlyList<string> team1Bowlers,
            IReadOnlyList<string> team2Batters,
            IReadOnlyList<string> team2Bowlers)
        {
            Team1Lineup = BuildLineup(team1Batters, team1Bowlers, nameof(team1Batters));
            Team2Lineup = BuildLineup(team2Batters, team2Bowlers, nameof(team2Batters));
        }

        public string Player1Name { get; set; } = "Player 1";
        public string Player2Name { get; set; } = "Player 2";
        public string Player1TeamName { get; set; } = "Meridian Athletic Club";
        public string Player2TeamName { get; set; } = "Redcliff Comets";

        /// <summary>1 during the first innings, 2 during the second.</summary>
        public int BattingPlayerIndex { get; private set; } = 1;
        public int BowlingPlayerIndex => BattingPlayerIndex == 1 ? 2 : 1;

        public TeamInningsLineup Team1Lineup { get; }
        public TeamInningsLineup Team2Lineup { get; }

        public IReadOnlyList<BatterStats> BattingBatters =>
            BattingPlayerIndex == 1 ? Team1Lineup.Batters : Team2Lineup.Batters;
        public IReadOnlyList<BowlerStats> BattingBowlers =>
            BattingPlayerIndex == 1 ? Team1Lineup.Bowlers : Team2Lineup.Bowlers;
        public IReadOnlyList<BatterStats> BowlingBatters =>
            BattingPlayerIndex == 1 ? Team2Lineup.Batters : Team1Lineup.Batters;
        public IReadOnlyList<BowlerStats> BowlingBowlers =>
            BattingPlayerIndex == 1 ? Team2Lineup.Bowlers : Team1Lineup.Bowlers;

        public int StrikerIndex { get; set; }
        public int NonStrikerIndex { get; set; } = 1;
        public int NextBatterIndex { get; set; } = 2;
        public int CurrentBowlerIndex { get; set; }

        public BatterStats Striker => BattingBatters[StrikerIndex];
        public BatterStats NonStriker => BattingBatters[NonStrikerIndex];
        public BowlerStats CurrentBowler => BowlingBowlers[CurrentBowlerIndex];

        /// <summary>Current run rate of the attached innings (0 when no innings is attached).</summary>
        public double CurrentRunRate => attachedInnings != null ? attachedInnings.CurrentRunRate : 0.0;

        /// <summary>Required run rate for the attached innings (0 when no innings is attached).</summary>
        public double RequiredRunRate(int target, int maxOvers) =>
            attachedInnings != null ? attachedInnings.CalculateRequiredRunRate(target, maxOvers) : 0.0;

        /// <summary>Attaches an innings so rate properties can be read from this state. The most
        /// recently attached innings becomes the "current" one.</summary>
        public void AttachInnings(InningsScorecard innings, bool isSecond)
        {
            attachedInnings = innings ?? throw new ArgumentNullException(nameof(innings));
        }

        /// <summary>Switches which player's squad is batting (call at the innings break).</summary>
        public void SetBattingPlayer(int playerIndex)
        {
            if (playerIndex != 1 && playerIndex != 2)
                throw new ArgumentOutOfRangeException(nameof(playerIndex), "Batting player index must be 1 or 2.");
            BattingPlayerIndex = playerIndex;
        }

        public void SwapStrike()
        {
            int temp = StrikerIndex;
            StrikerIndex = NonStrikerIndex;
            NonStrikerIndex = temp;
        }

        /// <summary>Marks the batter out. The caller handles promoting the next batter.</summary>
        public void DismissBatter(int batterIndex, DismissalType dismissal, string description)
        {
            BatterStats batter = BattingBatters[batterIndex];
            batter.IsOut = true;
            batter.Dismissal = dismissal;
            batter.DismissalDescription = string.IsNullOrEmpty(description) ? dismissal.ToString() : description;
        }

        /// <summary>Returns the index of the next available (not out) batter and advances the
        /// queue, or -1 when no batter remains.</summary>
        public int PromoteNextBatter()
        {
            IReadOnlyList<BatterStats> batters = BattingBatters;
            while (NextBatterIndex < batters.Count && batters[NextBatterIndex].IsOut)
                NextBatterIndex++;
            if (NextBatterIndex >= batters.Count)
                return -1;
            int promoted = NextBatterIndex;
            NextBatterIndex++;
            return promoted;
        }

        public void SetNextBowler(int bowlerIndex)
        {
            if (bowlerIndex < 0 || bowlerIndex >= BowlingBowlers.Count)
                throw new ArgumentOutOfRangeException(nameof(bowlerIndex), "No bowler at that index.");
            CurrentBowlerIndex = bowlerIndex;
        }

        public IReadOnlyList<BatterStats> BattersFor(TeamSide side) =>
            side == TeamSide.Meridian ? Team1Lineup.Batters : Team2Lineup.Batters;

        public IReadOnlyList<BowlerStats> BowlersFor(TeamSide side) =>
            side == TeamSide.Meridian ? Team1Lineup.Bowlers : Team2Lineup.Bowlers;

        private static TeamInningsLineup BuildLineup(
            IReadOnlyList<string> batterNames, IReadOnlyList<string> bowlerNames, string batterArgName)
        {
            if (batterNames == null)
                throw new ArgumentNullException(batterArgName);
            if (bowlerNames == null)
                throw new ArgumentNullException(nameof(bowlerNames));
            if (batterNames.Count < MinSquadBatters)
                throw new ArgumentException("A squad needs at least " + MinSquadBatters + " batters.", batterArgName);
            if (bowlerNames.Count < MinSquadBowlers)
                throw new ArgumentException("A squad needs at least " + MinSquadBowlers + " bowlers.", nameof(bowlerNames));

            var batters = new List<BatterStats>(batterNames.Count);
            foreach (string name in batterNames)
                batters.Add(new BatterStats(name));

            var bowlers = new List<BowlerStats>(bowlerNames.Count);
            foreach (string name in bowlerNames)
                bowlers.Add(new BowlerStats(name));

            return new TeamInningsLineup(batters, bowlers);
        }

        private static readonly string[] DefaultTeam1Batters =
        {
            "A. Sher", "B. Kumar", "R. Iqbal", "T. Marsh", "H. Devan",
            "S. Ferris", "K. Oduya", "M. Castellan", "J. Whitmore", "P. Nakamura", "D. Alvarez"
        };

        private static readonly string[] DefaultTeam1Bowlers =
        {
            "T. Marsh", "S. Ferris", "M. Castellan", "J. Whitmore", "D. Alvarez", "K. Oduya"
        };

        private static readonly string[] DefaultTeam2Batters =
        {
            "C. Rowe", "N. Beckett", "Z. Halloran", "F. Okafor", "L. Vandermeer",
            "G. Ashworth", "E. Lindqvist", "O. Petrov", "V. Rasmussen", "Y. Tanaka", "W. Aldridge"
        };

        private static readonly string[] DefaultTeam2Bowlers =
        {
            "Z. Halloran", "F. Okafor", "O. Petrov", "V. Rasmussen", "W. Aldridge", "N. Beckett"
        };
    }
}
