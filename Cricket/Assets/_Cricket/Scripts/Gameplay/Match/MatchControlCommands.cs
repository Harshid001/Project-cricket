using System;
using UnityEngine;

namespace CricketGame.Gameplay
{
    /// <summary>
    /// Raw per-frame control commands flowing from a local input source into the match
    /// coordinator. All structs are plain serializable C# with public fields so they can be
    /// sent over the wire with <c>UnityEngine.JsonUtility</c> without any adapter types.
    /// Vector data is carried as <c>float[]</c> of three components (x, y, z) to keep the
    /// payloads wire-friendly and JsonUtility-compatible.
    /// </summary>
    [Serializable]
    public struct BowlerPrepCommand
    {
        /// <summary>True when any aim field was driven this frame (consumer accumulates into the live preset).</summary>
        public bool HasAim;

        /// <summary>Aim delta for the pitch length (meters), relative to the current preset.</summary>
        public float pitchLengthMeters;

        /// <summary>Aim delta for the pitch line (meters, +leg / -off), relative to the current preset.</summary>
        public float pitchLineMeters;

        /// <summary>0 = Fast, 1 = Swing, 2 = Spin.</summary>
        public int bowlerTypeIndex;

        /// <summary>Key press that cycles the bowler type.</summary>
        public bool CycleTypePressed;

        /// <summary>Key press that cycles the delivery preset slot.</summary>
        public bool CyclePresetPressed;
    }

    [Serializable]
    public struct BowlerReleaseCommand
    {
        /// <summary>Release key pressed this frame (edge).</summary>
        public bool ReleasePressed;

        /// <summary>Release timing, normalized 0..1 (0 = too early, 1 = too late; center = perfect). Filled in by the consumer; 0 here.</summary>
        public float releaseTiming01;

        /// <summary>Overstep/foul flag from the input source. Normally false; a consumer may override it.</summary>
        public bool footFouled;
    }

    [Serializable]
    public struct BatterMoveCommand
    {
        /// <summary>Lateral strafe in [-1, 1] (-1 = off side, +1 = leg side).</summary>
        public float moveX;

        /// <summary>Forward/back strafe in [-1, 1] (-1 = forward down the pitch, +1 = back to the deep crease).</summary>
        public float moveZ;

        /// <summary>Re-center stance key pressed this frame (edge).</summary>
        public bool ReCenterPressed;
    }

    [Serializable]
    public struct BatterShotCommand
    {
        /// <summary>Shot key pressed this frame (edge).</summary>
        public bool ShotPressed;

        /// <summary>Selected shot type index. -1 when no shot was pressed this frame.</summary>
        public int shotTypeIndex;

        /// <summary>Lateral aim offset for the shot, in [-1, 1].</summary>
        public float aimOffsetX;

        /// <summary>0 = Defensive, 1 = Balanced, 2 = Lofted (ShotPowerMode).</summary>
        public int powerModeIndex;
    }

    [Serializable]
    public struct BatterRunCommand
    {
        /// <summary>Run key pressed this frame and no run is in progress (edge into running).</summary>
        public bool RunPressed;

        /// <summary>Run key pressed this frame while a run is in progress (edge out of running).</summary>
        public bool CancelPressed;
    }

    [Serializable]
    public struct CameraControlCommand
    {
        /// <summary>Key press that advances the camera preset one step (C1..C6/V family).</summary>
        public bool CyclePresetPressed;

        /// <summary>Direct preset index (-1 = none this frame, else 0..7 into CricketCameraPreset).</summary>
        public int presetIndex;
    }

    /// <summary>
    /// Wire-friendly snapshot of the authoritative simulation, broadcast by the host to
    /// loopback clients. Positions and velocities are world-space <c>Vector3</c> flattened
    /// to <c>float[3]</c> arrays so the type stays JsonUtility-compatible.
    /// </summary>
    [Serializable]
    public struct SimulationStateSnapshot
    {
        /// <summary>Index into the <c>DeliveryPhase</c> enum (CricketGame.Core, added in this phase).</summary>
        public int phaseIndex;

        /// <summary>Authoritative simulation frame counter.</summary>
        public long frameId;

        public float[] ballPosition3;
        public float[] ballVelocity3;
        public float[] strikerPosition3;
        public float[] nonStrikerPosition3;
        public float[] bowlerPosition3;
        public float[] cameraPosition3;
        public float[] cameraEulerAngles3;

        /// <summary>Player index currently batting (1 or 2).</summary>
        public int battingPlayerIndex;

        /// <summary>Player index currently bowling (1 or 2).</summary>
        public int bowlerIndex;

        /// <summary>Index of the striker in the batting order.</summary>
        public int strikerIndex;

        /// <summary>All-null snapshot with default indices (-1).</summary>
        public static SimulationStateSnapshot Empty
        {
            get
            {
                SimulationStateSnapshot s = default;
                s.phaseIndex = 0;
                s.frameId = 0L;
                s.ballPosition3 = null;
                s.ballVelocity3 = null;
                s.strikerPosition3 = null;
                s.nonStrikerPosition3 = null;
                s.bowlerPosition3 = null;
                s.cameraPosition3 = null;
                s.cameraEulerAngles3 = null;
                s.battingPlayerIndex = -1;
                s.bowlerIndex = -1;
                s.strikerIndex = -1;
                return s;
            }
        }

        /// <summary>Rebuild a <c>Vector3</c> from a flattened 3-float array. Null or short arrays yield <c>Vector3.zero</c>.</summary>
        public static Vector3 ToVector3(float[] a)
        {
            if (a == null || a.Length < 3)
                return Vector3.zero;
            return new Vector3(a[0], a[1], a[2]);
        }

        /// <summary>Flatten a <c>Vector3</c> into a 3-float array for wire transport.</summary>
        public static float[] FromVector3(Vector3 v)
        {
            return new[] { v.x, v.y, v.z };
        }
    }

    /// <summary>Which transport path a <c>IMatchControlSource</c> operates over.</summary>
    public enum MatchTransportMode
    {
        /// <summary>No sockets. Commands and snapshots never leave the machine.</summary>
        LocalSingleMachine,
        /// <summary>Loopback host: owns the authoritative sim, listens for client commands, broadcasts snapshots.</summary>
        LoopbackHost,
        /// <summary>Loopback client: sends local commands to the host, receives snapshots for prediction/reconciliation.</summary>
        LoopbackClient,
    }

    /// <summary>
    /// Frame-pollable source of match control commands for one local perspective.
    /// The stadium match coordinator (later phase) calls the <c>GetXxxCommand</c> methods
    /// once per frame for the player currently in the local perspective and feeds the
    /// results into the bowler/batter controllers.
    /// </summary>
    public interface IMatchControlSource
    {
        /// <summary>Which player (1 or 2) the local machine is currently showing/controlling.</summary>
        int LocalPerspectivePlayerIndex { get; }

        /// <summary>Raised when the local perspective switch key is pressed this frame.</summary>
        event Action SwitchPerspectiveRequested;

        BowlerPrepCommand GetBowlerPrepCommand();
        BowlerReleaseCommand GetBowlerReleaseCommand();
        BatterMoveCommand GetBatterMoveCommand();
        BatterShotCommand GetBatterShotCommand();
        BatterRunCommand GetBatterRunCommand();

        /// <summary>Camera preset controls (C1..C6 / V keys). Local-only keys; remote sources return defaults.</summary>
        CameraControlCommand GetCameraCommand();
    }
}
