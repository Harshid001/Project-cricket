using UnityEngine;

namespace CricketArena.Stadium
{
    /// <summary>
    /// Named positions on the pitch that later phases read (bowling, batting, camera).
    /// The stadium builder adds this to the Stadium object and fills every field.
    /// </summary>
    public class PitchAnchors : MonoBehaviour
    {
        public Transform strikerStumps;
        public Transform bowlerStumps;
        public Transform batterStance;
        public Transform bowlerRunUpStart;
        public Transform ballReleasePoint;

        private void OnDrawGizmos()
        {
            Draw(batterStance, Color.cyan);
            Draw(bowlerRunUpStart, Color.yellow);
            Draw(ballReleasePoint, Color.red);
        }

        private static void Draw(Transform point, Color color)
        {
            if (point == null) return;
            Gizmos.color = color;
            Gizmos.DrawWireSphere(point.position, 0.25f);
        }
    }
}
