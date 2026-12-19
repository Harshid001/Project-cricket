using UnityEngine;

namespace CricketGame.Core
{
    [CreateAssetMenu(fileName = "MatchSettings", menuName = "Cricket/Match Settings")]
    public sealed class MatchSettings : ScriptableObject
    {
        [Min(1)] public int oversPerInnings = 20;
        [Range(1, 10)] public int wicketsPerInnings = 10;
        [Min(20f)] public float boundaryRadius = 68f;
        [Min(1)] public int playersPerSquad = 11;
        public bool allowTie = true;
    }
}
