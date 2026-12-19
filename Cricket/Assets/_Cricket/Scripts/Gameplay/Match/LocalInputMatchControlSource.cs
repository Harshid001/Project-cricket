using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CricketGame.Gameplay
{
    /// <summary>
    /// Two-player local keyboard source implementing <see cref="IMatchControlSource"/>.
    ///
    /// <para>The coordinator assigns roles through <see cref="BattingPlayerIndex"/> and
    /// <see cref="BowlingPlayerIndex"/>. The local perspective (F1 = player 1, F2 = player 2)
    /// gates which command family responds: when the perspective matches the batting player
    /// the batter commands respond, when it matches the bowling player the bowler commands
    /// respond, and every other call returns a no-op default.</para>
    ///
    /// <para>Key map:</para>
    /// <list type="bullet">
    ///   <item><b>P1 bowling:</b> Space = release; Up/Down = pitch length (+/- metres);
    ///   Left/Right = pitch line (off/leg); T = cycle bowler type; C = cycle preset.</item>
    ///   <item><b>P1 batting:</b> A/D = leg/off strafe; W/S = forward/back; C = re-center;
    ///   J/K/L = shot families (straight-bat / short leg-side / late back-foot) — hold a
    ///   direction while the shot lands to pick the variant (all nine ShotTypes are
    ///   reachable); Left Shift (held) = lofted power for that shot, Left Shift (tap) =
    ///   cycle power mode; R = run, R again = cancel.</item>
    ///   <item><b>P2 bowling:</b> Enter = release; I/O = pitch length (-/+ metres);
    ///   J/L = pitch line (off/leg); U = cycle bowler type; C = cycle preset.</item>
    ///   <item><b>P2 batting:</b> Arrows = strafe/forward-back (also shot direction);
    ///   Numpad0 = re-center; J/K/L = preselect shot family; Period (or Numpad Period) =
    ///   fire the shot; Comma = cycle power mode; Right Shift (held) = lofted power;
    ///   Right Shift (tap) = run, again = cancel.</item>
    ///   <item><b>Either player:</b> Digits 1..6 = direct camera preset; V = cycle preset
    ///   (F1/F2 switch perspective).</item>
    /// </list>
    ///
    /// <para>All getters are safe to call more than once per frame: edge-triggered state
    /// changes (run toggle, power cycle, bowler type cycle) are applied at most once per
    /// frame and keyboard presses are polled with <c>wasPressedThisFrame</c>.</para>
    /// </summary>
    public sealed class LocalInputMatchControlSource : MonoBehaviour, IMatchControlSource
    {
        /// <summary>Player index (1 or 2) currently batting. Set by the match coordinator.</summary>
        public int BattingPlayerIndex { get; set; } = 1;

        /// <summary>Player index (1 or 2) currently bowling. Set by the match coordinator.</summary>
        public int BowlingPlayerIndex { get; set; } = 2;

        /// <summary>Which player this machine currently controls. F1 selects 1, F2 selects 2.</summary>
        public int LocalPerspectivePlayerIndex { get; private set; } = 1;

        /// <summary>When false (Play-vs-AI mode), F1/F2 perspective switching is disabled and
        /// the perspective stays locked to the human's player index (set via
        /// <see cref="LockPerspective"/>).</summary>
        public bool HotseatPerspectiveSwitching { get; set; } = true;

        /// <summary>In Play-vs-AI mode there is only one human on the keyboard, so always
        /// map that human onto the primary P1 control layout regardless of innings.</summary>
        private bool UsePrimaryKeyboardLayout => !HotseatPerspectiveSwitching || LocalPerspectivePlayerIndex == 1;

        /// <summary>Currently selected power-mode index (0 Defensive, 1 Balanced, 2 Lofted) — for HUD readouts.</summary>
        public int SelectedPowerModeIndex => powerModeIndex;

        /// <summary>Currently selected bowler-type index (0 Fast, 1 Swing, 2 Spin) — for HUD readouts.</summary>
        public int SelectedBowlerTypeIndex => bowlerTypeIndex;

        /// <summary>Raised the frame F1/F2 switches the local perspective.</summary>
        public event Action SwitchPerspectiveRequested;

        // Aim steps are per-second rates scaled by Time.deltaTime so the aim speed is
        // frame-rate independent (previously these were per-frame steps, which made the
        // reticle race at high frame rates and crawl at low ones).
        private const float AimLengthRate = 4.0f;   // metres of pitch length per second
        private const float AimLineRate = 2.0f;     // metres of pitch line per second
        private const int PowerModeCount = 3;
        private const int BowlerTypeCount = 3;

        private int powerModeIndex = 1; // Balanced
        private int bowlerTypeIndex;    // Fast
        private int p2ShotFamilyIndex = 0; // J/K/L preselect, resolved to a ShotType on fire

        private bool runActive;
        private bool runStartedThisFrame;
        private bool runCancelledThisFrame;

        private int lastRunPollFrame = -1;
        private int lastPowerPollFrame = -1;
        private int lastTypePollFrame = -1;

        private void Update()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard == null)
                return;

            if (keyboard.f1Key.wasPressedThisFrame && HotseatPerspectiveSwitching)
                SetPerspective(1);
            else if (keyboard.f2Key.wasPressedThisFrame && HotseatPerspectiveSwitching)
                SetPerspective(2);
        }

        /// <summary>Locks the perspective to <paramref name="playerIndex"/> (Play-vs-AI mode);
        /// the human keeps this role for the whole match.</summary>
        public void LockPerspective(int playerIndex)
        {
            HotseatPerspectiveSwitching = false;
            SetPerspective(playerIndex);
        }

        private void SetPerspective(int playerIndex)
        {
            LocalPerspectivePlayerIndex = playerIndex;
            runActive = false;
            runStartedThisFrame = false;
            runCancelledThisFrame = false;
            SwitchPerspectiveRequested?.Invoke();
        }

        // ------------------------------------------------------------------
        // IMatchControlSource
        // ------------------------------------------------------------------

        public BowlerPrepCommand GetBowlerPrepCommand()
        {
            if (LocalPerspectivePlayerIndex != BowlingPlayerIndex)
                return default;

            Keyboard keyboard = Keyboard.current;
            if (keyboard == null)
                return default;

            PollBowlerTypeCycle(keyboard);

            BowlerPrepCommand command = default;
            command.bowlerTypeIndex = bowlerTypeIndex;
            command.CycleTypePressed = UsePrimaryKeyboardLayout
                ? keyboard.tKey.wasPressedThisFrame
                : keyboard.uKey.wasPressedThisFrame;
            command.CyclePresetPressed = keyboard.cKey.wasPressedThisFrame;

            float lengthStep = AimLengthRate * Time.deltaTime;
            float lineStep = AimLineRate * Time.deltaTime;

            if (UsePrimaryKeyboardLayout)
            {
                if (keyboard.upArrowKey.isPressed) command.pitchLengthMeters += lengthStep;
                if (keyboard.downArrowKey.isPressed) command.pitchLengthMeters -= lengthStep;
                if (keyboard.leftArrowKey.isPressed) command.pitchLineMeters -= lineStep;
                if (keyboard.rightArrowKey.isPressed) command.pitchLineMeters += lineStep;
            }
            else
            {
                if (keyboard.oKey.isPressed) command.pitchLengthMeters += lengthStep;
                if (keyboard.iKey.isPressed) command.pitchLengthMeters -= lengthStep;
                if (keyboard.jKey.isPressed) command.pitchLineMeters -= lineStep;
                if (keyboard.lKey.isPressed) command.pitchLineMeters += lineStep;
            }

            command.HasAim = command.pitchLengthMeters != 0f || command.pitchLineMeters != 0f;
            return command;
        }

        public BowlerReleaseCommand GetBowlerReleaseCommand()
        {
            if (LocalPerspectivePlayerIndex != BowlingPlayerIndex)
                return default;

            Keyboard keyboard = Keyboard.current;
            if (keyboard == null)
                return default;

            BowlerReleaseCommand command = default;
            command.ReleasePressed = UsePrimaryKeyboardLayout
                ? keyboard.spaceKey.wasPressedThisFrame
                : keyboard.enterKey.wasPressedThisFrame;
            // releaseTiming01 is a simulation result (time-to-crease), filled in by the
            // consumer; the source has no ball context. Overstep is likewise a sim result.
            command.releaseTiming01 = 0f;
            command.footFouled = false;
            return command;
        }

        public BatterMoveCommand GetBatterMoveCommand()
        {
            if (LocalPerspectivePlayerIndex != BattingPlayerIndex)
                return default;

            Keyboard keyboard = Keyboard.current;
            if (keyboard == null)
                return default;

            BatterMoveCommand command = default;

            if (UsePrimaryKeyboardLayout)
            {
                if (keyboard.aKey.isPressed) command.moveX += 1f;  // leg side (+X)
                if (keyboard.dKey.isPressed) command.moveX -= 1f;  // off side (-X)
                if (keyboard.wKey.isPressed) command.moveZ -= 1f;  // forward down the pitch
                if (keyboard.sKey.isPressed) command.moveZ += 1f;  // back in the crease
                command.ReCenterPressed = keyboard.cKey.wasPressedThisFrame;
            }
            else
            {
                if (keyboard.leftArrowKey.isPressed) command.moveX -= 1f;
                if (keyboard.rightArrowKey.isPressed) command.moveX += 1f;
                if (keyboard.upArrowKey.isPressed) command.moveZ -= 1f;
                if (keyboard.downArrowKey.isPressed) command.moveZ += 1f;
                command.ReCenterPressed = keyboard.numpad0Key.wasPressedThisFrame;
            }

            command.moveX = Mathf.Clamp(command.moveX, -1f, 1f);
            command.moveZ = Mathf.Clamp(command.moveZ, -1f, 1f);
            return command;
        }

        public BatterShotCommand GetBatterShotCommand()
        {
            if (LocalPerspectivePlayerIndex != BattingPlayerIndex)
                return default;

            Keyboard keyboard = Keyboard.current;
            if (keyboard == null)
                return default;

            PollPowerModeCycle(keyboard);

            BatterShotCommand command = default;
            command.shotTypeIndex = -1; // no shot selected; only meaningful when ShotPressed
            command.powerModeIndex = powerModeIndex;

            // Held direction at the moment the shot key lands picks the variant within
            // the family. Footwork keys double as shot direction: A = leg side (+X),
            // D = off side (-X), W = forward, S = back.
            float dirX = 0f;
            float dirZ = 0f;
            if (UsePrimaryKeyboardLayout)
            {
                if (keyboard.aKey.isPressed) dirX += 1f;
                if (keyboard.dKey.isPressed) dirX -= 1f;
                if (keyboard.wKey.isPressed) dirZ -= 1f;
                if (keyboard.sKey.isPressed) dirZ += 1f;
            }
            else
            {
                if (keyboard.leftArrowKey.isPressed) dirX += 1f;
                if (keyboard.rightArrowKey.isPressed) dirX -= 1f;
                if (keyboard.upArrowKey.isPressed) dirZ -= 1f;
                if (keyboard.downArrowKey.isPressed) dirZ += 1f;
            }

            // Holding Shift while the shot lands forces the lofted power mode for that
            // shot only (a Shift tap alone still cycles the default power mode).
            int effectivePowerMode = powerModeIndex;
            bool shiftHeld = UsePrimaryKeyboardLayout
                ? keyboard.leftShiftKey.isPressed
                : keyboard.rightShiftKey.isPressed;
            if (shiftHeld)
                effectivePowerMode = 2; // Lofted

            if (UsePrimaryKeyboardLayout)
            {
                int family = -1;
                if (keyboard.jKey.wasPressedThisFrame) family = 0;
                else if (keyboard.kKey.wasPressedThisFrame) family = 1;
                else if (keyboard.lKey.wasPressedThisFrame) family = 2;

                if (family >= 0)
                {
                    command.ShotPressed = true;
                    command.shotTypeIndex = ResolveShotIndex(family, dirX, dirZ);
                }

                if (keyboard.aKey.isPressed) command.aimOffsetX += 1f;
                if (keyboard.dKey.isPressed) command.aimOffsetX -= 1f;
            }
            else
            {
                // P2 preselects a family with J/K/L, refines with the arrows, and fires
                // with Period (or Numpad Period).
                if (keyboard.jKey.wasPressedThisFrame) p2ShotFamilyIndex = 0;
                else if (keyboard.kKey.wasPressedThisFrame) p2ShotFamilyIndex = 1;
                else if (keyboard.lKey.wasPressedThisFrame) p2ShotFamilyIndex = 2;

                if (keyboard.periodKey.wasPressedThisFrame || keyboard.numpadPeriodKey.wasPressedThisFrame)
                {
                    command.ShotPressed = true;
                    command.shotTypeIndex = ResolveShotIndex(p2ShotFamilyIndex, dirX, dirZ);
                }

                if (keyboard.leftArrowKey.isPressed) command.aimOffsetX -= 1f;
                if (keyboard.rightArrowKey.isPressed) command.aimOffsetX += 1f;
            }

            command.powerModeIndex = effectivePowerMode;
            command.aimOffsetX = Mathf.Clamp(command.aimOffsetX, -1f, 1f);
            return command;
        }

        /// <summary>
        /// Maps a shot family key (J/K/L) plus the held footwork direction onto one of
        /// the nine <c>Batting.ShotType</c> values (enum order: Defence, StraightDrive,
        /// CoverDrive, Pull, Cut, LoftedDrive, Hook, Sweep, LateDefence).
        /// </summary>
        private static int ResolveShotIndex(int family, float dirX, float dirZ)
        {
            bool legSide = dirX > 0f;    // A / Left arrow
            bool offSide = dirX < 0f;    // D / Right arrow
            bool forward = dirZ < 0f;    // W / Up arrow
            bool backward = dirZ > 0f;   // S / Down arrow

            switch (family)
            {
                case 0: // J — straight-bat family
                    if (forward) return 1; // StraightDrive
                    if (offSide) return 2; // CoverDrive
                    if (legSide) return 5; // LoftedDrive
                    if (backward) return 7; // Sweep
                    return 0; // Defence
                case 1: // K — short/leg-side family
                    if (legSide) return 6; // Hook
                    if (backward) return 7; // Sweep
                    return 3; // Pull
                default: // L — late/back-foot family
                    if (offSide) return 4; // Cut
                    return 8; // LateDefence
            }
        }

        public BatterRunCommand GetBatterRunCommand()
        {
            if (LocalPerspectivePlayerIndex != BattingPlayerIndex)
                return default;

            Keyboard keyboard = Keyboard.current;
            if (keyboard == null)
                return default;

            PollRunToggle(keyboard);

            BatterRunCommand command = default;
            command.RunPressed = runStartedThisFrame;
            command.CancelPressed = runCancelledThisFrame;
            return command;
        }

        /// <summary>
        /// Camera preset keys, deliberately not role-gated: either player may reframe at
        /// any time. Digits 1..6 select presets 0..5 directly; V cycles through all of them.
        /// </summary>
        public CameraControlCommand GetCameraCommand()
        {
            CameraControlCommand command = default;
            command.presetIndex = -1;

            Keyboard keyboard = Keyboard.current;
            if (keyboard == null)
                return command;

            if (keyboard.digit1Key.wasPressedThisFrame) command.presetIndex = 0;
            else if (keyboard.digit2Key.wasPressedThisFrame) command.presetIndex = 1;
            else if (keyboard.digit3Key.wasPressedThisFrame) command.presetIndex = 2;
            else if (keyboard.digit4Key.wasPressedThisFrame) command.presetIndex = 3;
            else if (keyboard.digit5Key.wasPressedThisFrame) command.presetIndex = 4;
            else if (keyboard.digit6Key.wasPressedThisFrame) command.presetIndex = 5;
            command.CyclePresetPressed = keyboard.vKey.wasPressedThisFrame;

            return command;
        }

        // ------------------------------------------------------------------
        // Edge-triggered state (applied at most once per frame)
        // ------------------------------------------------------------------

        private void PollRunToggle(Keyboard keyboard)
        {
            if (lastRunPollFrame == Time.frameCount)
                return;
            lastRunPollFrame = Time.frameCount;

            runStartedThisFrame = false;
            runCancelledThisFrame = false;

            bool pressed = UsePrimaryKeyboardLayout
                ? keyboard.rKey.wasPressedThisFrame
                : keyboard.rightShiftKey.wasPressedThisFrame;
            if (!pressed)
                return;

            runActive = !runActive;
            if (runActive) runStartedThisFrame = true;
            else runCancelledThisFrame = true;
        }

        private void PollPowerModeCycle(Keyboard keyboard)
        {
            if (lastPowerPollFrame == Time.frameCount)
                return;
            lastPowerPollFrame = Time.frameCount;

            bool pressed = UsePrimaryKeyboardLayout
                ? keyboard.leftShiftKey.wasPressedThisFrame
                : keyboard.commaKey.wasPressedThisFrame;
            if (pressed)
                powerModeIndex = (powerModeIndex + 1) % PowerModeCount;
        }

        private void PollBowlerTypeCycle(Keyboard keyboard)
        {
            if (lastTypePollFrame == Time.frameCount)
                return;
            lastTypePollFrame = Time.frameCount;

            bool pressed = UsePrimaryKeyboardLayout
                ? keyboard.tKey.wasPressedThisFrame
                : keyboard.uKey.wasPressedThisFrame;
            if (pressed)
                bowlerTypeIndex = (bowlerTypeIndex + 1) % BowlerTypeCount;
        }
    }
}
