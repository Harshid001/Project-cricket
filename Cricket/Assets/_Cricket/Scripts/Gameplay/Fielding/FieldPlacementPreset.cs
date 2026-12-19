using System.Collections.Generic;
using UnityEngine;
using CricketArena.Core;

namespace CricketGame.Gameplay.Fielding
{
    /// <summary>Named outfield layouts the match can snap the 9 outfielders between (wicketkeeper is placed separately).</summary>
    public enum FieldPreset
    {
        Attacking,
        Balanced,
        Defensive,
        OffSideRing,
    }

    /// <summary>One fielder placement slot: the role label plus its world position on the ground plane.</summary>
    public struct FielderSlot
    {
        public string RoleName;
        public Vector3 Position;
    }

    /// <summary>
    /// Preset outfielder layouts. Coordinate frame: bowler end -Z, striker end +Z
    /// (striker stumps z = +10.06, keeper ≈ z +12.2 behind them), off side = -X,
    /// leg side = +X. All positions are on the ground plane (y = 0) and are given as
    /// offsets from the pitch center, so <see cref="Get"/> just translates them.
    /// 9 outfielder slots per preset; the wicketkeeper is handled separately by the match.
    /// </summary>
    public static class FieldPlacements
    {
        // Keeper reference: straight behind the striker's stumps (z = 10.06 + ~2.1).
        private const float KeeperZ = 12.2f;

        // Ring fielders stand just inside the inner (30-yard) circle; boundary riders a few
        // meters inside the rope. Both radii derive from CricketDimensions so the presets
        // track the ground's actual dimensions instead of hard-coded distances.
        private const float RingInset = 1.5f;
        private const float BoundaryInset = 5f;

        /// <summary>Returns the 9 outfielder slots for a preset, translated so the pitch sits at <paramref name="pitchCenter"/>.</summary>
        public static List<FielderSlot> Get(FieldPreset preset, Vector3 pitchCenter)
        {
            switch (preset)
            {
                case FieldPreset.Attacking:
                    return BuildAttacking(pitchCenter);
                case FieldPreset.Balanced:
                    return BuildBalanced(pitchCenter);
                case FieldPreset.Defensive:
                    return BuildDefensive(pitchCenter);
                case FieldPreset.OffSideRing:
                    return BuildOffSideRing(pitchCenter);
                default:
                    return BuildBalanced(pitchCenter);
            }
        }

        /// <summary>Sanity helper: true when <paramref name="p"/> lies inside the boundary circle around the pitch center.</summary>
        public static bool IsWithinBoundary(Vector3 p)
        {
            return new Vector2(p.x, p.z).magnitude <= CricketDimensions.BoundaryRadius;
        }

        // --- Attacking: catchers packed close in on the off side, one deep sweeper ---
        private static List<FielderSlot> BuildAttacking(Vector3 c)
        {
            return new List<FielderSlot>
            {
                Slot("Slip", -1.2f, KeeperZ, c),            // off side, just behind the bat
                Slot("Gully", -2.0f, 14.0f, c),             // wider catcher, off side
                Slot("ShortCover", -2.8f, 16.5f, c),        // lid-style catcher in front of point
                Slot("Point", -4.5f, 19.0f, c),             // ring, square off side
                Slot("Cover", -9.0f, 25.0f, c),             // ring, off side in front of square
                Slot("MidOff", -3.5f, 26.0f, c),            // ring, off side straight
                Slot("MidOn", 2.0f, 26.0f, c),              // ring, leg side straight
                Slot("Midwicket", 5.5f, 24.0f, c),          // ring, leg side in front of square
                BoundarySlot("DeepFineLeg", new Vector2(0.32f, 0.95f), c), // leg side behind square
            };
        }

        // --- Balanced: one slip, ring at every angle, two boundary riders ---
        private static List<FielderSlot> BuildBalanced(Vector3 c)
        {
            return new List<FielderSlot>
            {
                Slot("Slip", -1.2f, KeeperZ, c),
                Slot("Point", -5.0f, 22.0f, c),
                Slot("Cover", -11.0f, 27.0f, c),
                RingSlot("MidOff", new Vector2(-0.22f, 0.98f), c),  // ring radius from InnerCircleRadius
                RingSlot("MidOn", new Vector2(0.09f, 1f), c),       // ring radius from InnerCircleRadius
                Slot("Midwicket", 7.0f, 25.0f, c),
                Slot("SquareLeg", 8.0f, 20.0f, c),
                BoundarySlot("DeepMidwicket", new Vector2(0.50f, 0.87f), c), // leg side in front of square
                BoundarySlot("DeepFineLeg", new Vector2(0.35f, 0.94f), c),   // leg side behind square
            };
        }

        // --- Defensive: no catchers beyond a lone gully, boundary riders on every line ---
        private static List<FielderSlot> BuildDefensive(Vector3 c)
        {
            return new List<FielderSlot>
            {
                Slot("Gully", -1.5f, 14.0f, c),
                Slot("ShortMidOn", 1.5f, 15.0f, c),
                BoundarySlot("ThirdMan", new Vector2(-0.29f, 0.96f), c),     // off side behind square
                BoundarySlot("DeepPoint", new Vector2(-0.75f, 0.66f), c),    // square off side
                BoundarySlot("DeepCover", new Vector2(-0.89f, 0.45f), c),    // off side in front of square
                BoundarySlot("LongOff", new Vector2(-0.37f, 0.93f), c),      // off side straight
                BoundarySlot("LongOn", new Vector2(0.26f, 0.97f), c),        // leg side straight
                BoundarySlot("DeepSquareLeg", new Vector2(0.86f, 0.51f), c), // square leg side
                BoundarySlot("DeepFineLeg", new Vector2(0.32f, 0.95f), c),   // leg side behind square
            };
        }

        // --- OffSideRing: the whole ring packs the off side (-X) inside the 30-yard circle ---
        private static List<FielderSlot> BuildOffSideRing(Vector3 c)
        {
            return new List<FielderSlot>
            {
                Slot("Slip", -1.2f, KeeperZ, c),
                Slot("Gully", -2.0f, 15.0f, c),
                Slot("Point", -6.0f, 24.0f, c),
                Slot("Cover", -12.0f, 26.0f, c),
                Slot("ExtraCover", -16.0f, 24.0f, c),       // between cover and mid-off
                Slot("MidOff", -8.0f, 28.0f, c),
                Slot("MidOn", 3.0f, 27.0f, c),              // lone leg-side ring fieldsman
                Slot("SquareLeg", 8.0f, 22.0f, c),
                BoundarySlot("DeepFineLeg", new Vector2(0.34f, 0.94f), c), // leg side behind square
            };
        }

        private static FielderSlot Slot(string role, float x, float z, Vector3 pitchCenter)
        {
            return new FielderSlot
            {
                RoleName = role,
                Position = new Vector3(x + pitchCenter.x, 0f, z + pitchCenter.z),
            };
        }

        /// <summary>Slot on the inner-circle radius (minus inset) at a world-space direction.</summary>
        private static FielderSlot RingSlot(string role, Vector2 dir, Vector3 pitchCenter)
        {
            return RadialSlot(role, dir, CricketDimensions.InnerCircleRadius - RingInset, pitchCenter);
        }

        /// <summary>Slot just inside the boundary rope at a world-space direction.</summary>
        private static FielderSlot BoundarySlot(string role, Vector2 dir, Vector3 pitchCenter)
        {
            return RadialSlot(role, dir, CricketDimensions.BoundaryRadius - BoundaryInset, pitchCenter);
        }

        private static FielderSlot RadialSlot(string role, Vector2 dir, float radius, Vector3 pitchCenter)
        {
            Vector2 d = dir.sqrMagnitude > 1e-6f ? dir.normalized : Vector2.zero;
            return new FielderSlot
            {
                RoleName = role,
                Position = new Vector3(
                    d.x * radius + pitchCenter.x,
                    0f,
                    d.y * radius + pitchCenter.z),
            };
        }
    }
}
