# Cricket Animation Pack Retargeting - Setup Guide

## Overview
This system retargets the animation pack's 200+ cricket animations to your custom player models (Ayaan_Roy, Elias_Okoro, Kofi_Mensah) while preserving your existing gameplay systems.

## Prerequisites
- Unity 2022.3+ with URP
- Project loaded with both `_Cricket` and `CricketAnimation` folders
- Custom player models already imported as Humanoid

## Quick Start

### 1. Build Retargeted Animator Controllers
1. Open Unity Editor
2. Menu: **Tools > Cricket Animation > Retarget Animation Pack to Custom Models**
3. Wait for completion (check Console for logs)
4. Verify: **Tools > Cricket Animation > Validate Retargeted Controllers**

### 2. Setup Scene with New Animation System
1. Open your match scene (e.g., `CricketPrototypeStadium.unity`)
2. Menu: **Tools > Cricket Animation > Setup Player Animators in Scene**
3. This will:
   - Add Animator components to batter, bowler, non-striker, fielders
   - Assign appropriate retargeted controllers
   - Add CricketAnimationAdapter to each player
   - Add CricketAnimationIntegrator to match controller
   - Wire up all references

### 3. Test Animations
1. Menu: **Tools > Cricket Animation > Animation Test Window**
2. Select a player in the scene
3. Use the test window to trigger animations manually
4. Enter Play mode and test with actual gameplay

## Menu Commands

| Command | Description |
|---------|-------------|
| **Retarget Animation Pack to Custom Models** | Builds 7 retargeted animator controllers from animation pack clips |
| **Validate Retargeted Controllers** | Checks all controllers are valid and linked in config |
| **Setup Player Animators in Scene** | Configures Animators, Adapters, and Integrator in current scene |
| **Clear Player Animators in Scene** | Removes animation components (reverts to procedural) |
| **Animation Test Window** | Opens interactive test window for manual animation triggering |

## File Structure

```
Assets/_Cricket/CricketAnimation/
├── AnimationControllers/          # Retargeted controllers (created)
│   ├── Cricket_Batting_Retargeted.controller
│   ├── Cricket_Bowling_Retargeted.controller
│   ├── Cricket_Fielding_Retargeted.controller
│   ├── Cricket_Wicketkeeper_Retargeted.controller
│   ├── Cricket_Running_Retargeted.controller
│   ├── Cricket_Celebrations_Retargeted.controller
│   └── Cricket_Umpire_Retargeted.controller
├── Editor/
│   ├── CricketAnimationRetargeter.cs    # Main retargeting tool
│   ├── CricketAnimationSetup.cs         # Scene setup tool
│   └── CricketAnimationTestWindow.cs    # Test window
├── Scripts/
│   └── CricketAnimationConfig.asset     # Updated with new controllers
└── Documentation/
    └── CompatibilityReport.md           # This analysis report

Assets/_Cricket/Scripts/Gameplay/Animation/
├── CricketAnimationAdapter.cs      # Parameter mapping layer
├── CricketAnimationIntegrator.cs   # Gameplay integration
└── CricketAnimationIK.cs           # Bat grip & foot IK
```

## How It Works

### Parameter Mapping (Adapter Layer)
The `CricketAnimationAdapter` translates your existing gameplay variables into Animator parameters:

| Gameplay Variable | → | Animator Parameter |
|-------------------|---|-------------------|
| `moveSpeed` | → | `Speed` (Float) |
| `isLeftHanded` | → | `Handedness` (0/1 Float) |
| `battingStance` enum | → | `StanceIndex` (Int) |
| `isBattingReady` | → | `IsReady` (Bool) |
| `TryPlayShot()` call | → | `ShotTrigger` + `ShotStyle` (Int) |
| `aimOffsetX` | → | `ShotAim` (Float) |
| `ShotPowerMode` | → | `ShotPower` (Float) |
| `bowlingStyle` | → | `BowlingStyle` (Int) |
| `runUpDuration` | → | `RunUpDuration` (Float) |
| `bowler.RunUpActive` | → | `BowlTrigger` / `StartRunUp` |
| `fielder.CurrentSpeed` | → | `RunSpeed` (Float) |
| `fielder.ThrowTo()` | → | `Throw` Trigger + `ThrowSpeed` |
| `fielder.CatchAttempt` | → | `Catch` Trigger |

### Integration Points
The `CricketAnimationIntegrator` connects to:
- `BattingController` - detects shot attempts, triggers shot animations
- `BowlingController` - triggers run-up, delivery, return animations
- `FieldingManager` + `FielderActor` - triggers run, catch, throw, dive
- `CricketStadiumMatchController` - coordinates all players

### IK System
`CricketAnimationIK` handles:
- **Two-handed bat grip** - Right hand at bottom, left hand 25cm up handle
- **Head look-at** - Tracks ball during batting/bowling
- **Foot IK** - Aligns feet to ground (prevents sliding)

## Customization

### Adding New Animations
1. Place `.anim` clips in `Assets/CricketAnimation/Animations/<Category>/`
2. Run **Retarget Animation Pack to Custom Models** again
3. New clips will be automatically included

### Modifying Transitions
Edit the retargeted controllers directly in Unity's Animator window, or modify `CricketAnimationRetargeter.cs` transition logic.

### Adjusting Parameter Mapping
Edit `CricketAnimationAdapter.cs` to change how gameplay variables map to Animator parameters.

## Troubleshooting

### "Retargeted controllers not found"
- Run **Retarget Animation Pack to Custom Models** first
- Check Console for errors

### "Avatar mismatch" warnings
- Ensure custom player models have valid Humanoid avatars
- Run **Build Humanoid Models & Avatars** if needed

### Animations not playing
- Check Animator has valid controller assigned
- Verify parameters match (use Test Window)
- Ensure `applyRootMotion = false` for gameplay-controlled movement

### Bat not in hands
- Ensure `CricketAnimationIK` is on player
- Assign `batGripTarget` to bat's grip socket
- Check `rightHandWeight` and `leftHandWeight` > 0

### Feet sliding
- Enable `CricketAnimationIK` foot IK
- Set `leftFootWeight` and `rightFootWeight` to 1
- Ensure ground layer is correct

## Rollback
To revert to procedural animation:
1. Run **Clear Player Animators in Scene**
2. CricketProceduralPlayer will resume control automatically

## Support
Check `CompatibilityReport.md` for detailed analysis of bone mapping, parameter compatibility, and known issues.