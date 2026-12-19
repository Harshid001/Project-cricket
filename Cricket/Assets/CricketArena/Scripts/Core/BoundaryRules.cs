using UnityEngine;

namespace CricketArena.Core
{
    public enum BoundaryResult
    {
        InPlay,
        Four,
        Six
    }

    /// <summary>Resolves a shot crossing the authored stadium rope.</summary>
    public static class BoundaryRules
    {
        public static BoundaryResult Resolve(Vector3 ballPosition, Vector3 pitchCenter, bool touchedGroundAfterShot)
        {
            Vector2 ball = new Vector2(ballPosition.x, ballPosition.z);
            Vector2 center = new Vector2(pitchCenter.x, pitchCenter.z);
            if (Vector2.Distance(ball, center) < CricketDimensions.BoundaryRadius)
                return BoundaryResult.InPlay;

            return touchedGroundAfterShot ? BoundaryResult.Four : BoundaryResult.Six;
        }
    }
}
