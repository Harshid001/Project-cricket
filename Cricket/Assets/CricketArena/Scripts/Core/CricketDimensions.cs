namespace CricketArena.Core
{
    /// <summary>
    /// Cricket measurements in metres (1 Unity unit = 1 m).
    /// Physics and rules code should read these instead of repeating numbers.
    /// </summary>
    public static class CricketDimensions
    {
        public const float PitchLength = 20.12f;            // stumps to stumps (22 yards)
        public const float HalfPitchLength = PitchLength / 2f;
        public const float PitchWidth = 3.05f;

        public const float PoppingCreaseOffset = 1.22f;     // in front of the stumps
        public const float PoppingCreaseHalfLength = 1.83f;
        public const float BowlingCreaseLength = 2.64f;
        public const float ReturnCreaseOffset = 1.32f;      // either side of middle stump
        public const float ReturnCreaseBehind = 2.44f;
        public const float WideGuideOffset = 0.89f;         // limited-overs wide guideline
        public const float CreaseLineWidth = 0.05f;

        public const float StumpHeight = 0.711f;
        public const float StumpDiameter = 0.036f;
        public const float WicketWidth = 0.2286f;

        public const float BallRadius = 0.036f;
        public const float BallMass = 0.16f;                // kg

        public const float InnerCircleRadius = 27.43f;      // 30 yards
        public const float BoundaryRadius = 68f;
    }
}
