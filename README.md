# 🏏 Cricket Game — Unity Project

A 3D cricket simulation game built in **Unity 6000.7.0f1** with the **Universal Render Pipeline (URP 17.7.0)**. The project combines a full cricket rules/match engine, physics-driven bowling and batting gameplay, a procedurally built stadium, a comprehensive animation system, and a data-driven visual design pipeline.

---

## 📋 Table of Contents

- [Repository Structure](#-repository-structure)
- [Tech Stack](#-tech-stack)
- [Getting Started](#-getting-started)
- [Game Systems Overview](#-game-systems-overview)
  - [Core — Rules & Match Engine](#core--rules--match-engine)
  - [Gameplay — Simulation Layer](#gameplay--simulation-layer)
  - [Presentation — Cameras, HUD & Audio](#presentation--cameras-hud--audio)
  - [Animation System](#animation-system)
  - [Stadium & Visuals (CricketArena)](#stadium--visuals-cricketarena)
- [Architecture & Data Flow](#-architecture--data-flow)
- [Editor Tooling](#-editor-tooling)
- [ColorAudit — Visual Design System](#-coloraudit--visual-design-system)
- [Testing](#-testing)
- [Roadmap](#-roadmap)
- [Contributing](#-contributing)
- [License](#-license)

---

## 📁 Repository Structure

```
Cricket game Project/
├── Cricket/                      # The Unity project (open this folder in Unity Hub)
│   ├── Assets/
│   │   ├── _Cricket/             # Main game code
│   │   │   ├── Scripts/
│   │   │   │   ├── Core/         # Cricket rules, match state, scorecards
│   │   │   │   ├── Gameplay/     # Bowling, batting, fielding, match control
│   │   │   │   ├── Presentation/ # Cameras, HUD, audio, tactical map, UI
│   │   │   │   └── Infrastructure/ # Input/control source adapters
│   │   │   ├── Editor/           # Prototype scene builder tooling
│   │   │   └── Tests/            # EditMode tests (core, camera, visual integrity)
│   │   ├── CricketAnimation/     # Full animation framework (see below)
│   │   ├── CricketArena/         # Stadium builder, arena visuals & lighting
│   │   ├── Scenes/               # Unity scenes
│   │   ├── Screenshots/          # Captured gameplay/verification screenshots
│   │   ├── Settings/             # URP renderer & quality settings
│   │   └── TutorialInfo/         # Unity readme template
│   ├── Docs/
│   │   └── GAME_ARCHITECTURE.md  # Layer ownership rules & implementation order
│   ├── Packages/                 # UPM package manifest
│   ├── ProjectSettings/          # Unity project configuration
│   └── Tests/                    # External test projects
├── ColorAudit/                   # Read-only colour audit deliverables (standalone)
├── .gitignore                    # Unity-tuned ignore rules
└── README.md                     # This file
```

---

## 🛠 Tech Stack

| Component | Technology |
|---|---|
| **Engine** | Unity 6000.7.0f1 |
| **Render Pipeline** | Universal Render Pipeline (URP) 17.7.0 — Linear colour space, ACES tonemapping |
| **Input** | Unity Input System 6.7.0 |
| **UI** | uGUI 2.7.0 |
| **3D Import** | glTFast 6.22.0 (GLB models), FBX |
| **Animation** | Unity Animator + custom IK & animation controllers |
| **Testing** | Unity Test Framework 1.9.0 |
| **AI Integration** | Unity AI Assistant / Inference packages (2.23 / 2.6.1) |
| **Dev Tooling** | MCP for Unity (CoplayDev), Visual Studio / Rider integrations |

---

## 🚀 Getting Started

### Prerequisites

- **Unity 6000.7.0f1** (install via [Unity Hub](https://unity.com/download))
- Windows / Mac / Linux editor

### Opening the Project

1. Clone the repository:
   ```bash
   git clone https://github.com/Harshid001/Project-cricket.git
   cd Project-cricket/Cricket
   ```
2. Open **Unity Hub** → *Add* → select the `Cricket` folder.
3. Open with **Unity 6000.7.0f1**. First import may take a while (asset pipeline rebuild).
4. Open the scene `Assets/Scenes/SampleScene.unity`.
5. Press **Play** ▶️ to run the prototype match.

> ⚠️ **Important:** Always let Unity regenerate `.meta` files consistently — never delete or hand-edit them. They're versioned on purpose.

---

## 🎮 Game Systems Overview

### Core — Rules & Match Engine

The `Core` layer is a pure, scene-independent cricket rules engine:

| Script | Responsibility |
|---|---|
| `CricketRules` | Cricket laws: dismissals, extras, over/innings validation |
| `CricketEnums` | Shared enums (match phases, delivery types, shot types…) |
| `DeliveryOutcome` | Immutable official result of a single ball |
| `DeliveryNotationFormatter` | Scorecard notation ("4", "W", "1lb"…) |
| `InningsScorecard` | Ball-by-ball innings record, runs/wickets/over tracking |
| `MatchController` | Records outcomes, advances match phase, owns official score |
| `MatchSettings` | Configurable overs, wickets, teams, match mode |
| `PlayerMatchState` | Per-player batting/bowling statistics |

> **Design rule:** `Core` must never depend on scene objects or UI. It compiles and tests headlessly.

### Gameplay — Simulation Layer

Unity components that turn physics into cricket events:

- **Bowling** — `BowlingController`, `BowlerInputController`, `DeliveryProfile`, `RuntimeDeliveryParameters`: ball launch/reuse, pace/spin/swing profiles, Rigidbody flight simulation.
- **Batting** — `BattingController`, `BatterPositionController`, `RunningBetweenWicketsController`, `ShotType`: timing-based contact, shot selection, run logic.
- **Fielding** — `FieldingManager`, `FielderActor`, `FieldPlacementPreset`: catch/chase/return behaviour and field presets.
- **Match orchestration** — `CricketStadiumMatchController`, `AiMatchOpponent`, `LocalInputMatchControlSource`, `MatchControlCommands`: full match loop with AI opponent support and command-based control sources.

### Presentation — Cameras, HUD & Audio

Read-only consumers of match state (never decide official scores):

- **Cameras** — `CricketCameraDirector`, `CricketMatchCamera`: broadcast-style camera selection and framing.
- **Tactical map** — `TacticalMapBootstrapper`, `CricketPitchVisualizer`, `BallTrackingSystem`, `PlayerPositionTracker`, `TacticalCameraController`, `TacticalMapUI`, `CameraSwitcher`: live overhead pitch view with ball & player tracking.
- **UI** — `CricketMatchHud`, `CricketHudEventBanner`, `InningsSummaryPanel`, `MatchResultPanel`, `MatchModeMenu`: score, wickets, event banners, innings/result screens.
- **Audio & appearance** — `CricketMatchAudio`, `CricketPlayerAppearance(Applier)`, `CricketTeamUniform`, `CricketProceduralPlayer`, `WicketActor`.

### Animation System

`Assets/CricketAnimation` is a complete, role-based animation framework with authored clips in `Animations/` (batting, bowling, fielding, running, wicketkeeping, umpiring, celebrations) and controllers in `AnimationControllers/`:

- **Per-role controllers** — `CricketBattingAnimationController`, `CricketBowlingAnimationController`, `CricketFieldingAnimationController`, `CricketWicketkeeperController`, `CricketUmpireController`, `CricketCelebrationController`, `CricketRunningController`.
- **Central manager** — `CricketAnimationManager` + `CricketAnimationConfig` (ScriptableObject-driven).
- **IK & interaction** — `CricketBatIK`, `CricketIKController`, `CricketBallInteraction`, `CricketBallTracking`.
- **Left/right-handed variants** for every batting shot (drive, pull, sweep, cut, ramp, hook…).
- **Debug tooling** — `CricketAnimationDebugger`, plus editor windows: test panel, test window, clip converter, retargeter, and batch builder.

### Stadium & Visuals (CricketArena)

`Assets/CricketArena` builds a full procedural stadium:

- **Builders (Editor)** — `CricketStadiumArchitectureBuilder`, `StadiumBuilder`, `StadiumMeshes`, `StadiumMaterials`, `CricketStadiumMatchSetup`, `CricketGraphicsFoundationBuilder`, `CricketQualityPresetsBuilder`: generate stands, pitch, boundary, floodlights and quality presets as assets (see `Generated/StadiumMeshes_*.asset`).
- **Runtime visuals** — `StadiumCrowdRenderer`, `CricketGrassRenderer`, `StadiumLedBoardController`, `CricketStadiumAmbience`, `CricketAtmosphereController` (weather presets), `CricketVfxManager`, `CricketBallVisual`.
- **Cinematics & post-processing** — `CricketCinematicCameraRig`, `CricketPostProcessDirector` (ACES, bloom, DOF, film grain), `CricketQualityManager`, `CricketFacialController`, `CricketPlayerPoseUpgrader`, `CricketLiveScoreboardDisplay`.
- **Shared measurements** — `CricketDimensions` + `BoundaryRules` (pitch/ground geometry as code, compiled also as a standalone DLL).

---

## 🔄 Architecture & Data Flow

From [`Docs/GAME_ARCHITECTURE.md`](Cricket/Docs/GAME_ARCHITECTURE.md):

```
BowlingController ──► Ball Rigidbody (flight & collision physics)
        │
        ▼
Batting / Fielding contacts ──► gameplay events
        │
        ▼
DeliveryOutcome (official result of one ball)
        │
        ▼
MatchController ──► InningsScorecard + match phase
        │
        ▼
Presentation (HUD, cameras, audio) reads scorecard & phase
        │
        ▼
(Planned) Web adapter sends completed results — never controls physics
```

**Layer ownership rules:**

- `Core` — pure rules; no scene/UI dependencies.
- `Gameplay` — Unity simulation components.
- `Presentation` — reads state only; never decides scores.
- `Infrastructure` — save data & future network adapters.
- `CricketArena` — separate stadium scene from the graybox prototype.

---

## 🧰 Editor Tooling

The project is heavily editor-automated (great for regenerating assets after clone):

| Tool | Purpose |
|---|---|
| `CricketPrototypeBuilder` | Builds the graybox prototype scene |
| `CricketStadiumArchitectureBuilder` | Full stadium architecture generation |
| `CricketStadiumMatchSetup` | Wires a complete playable match in the stadium scene |
| `CricketCharacterCatalogBuilder` / `CricketGeneratedCharacterBuilder` | Procedural player generation |
| `CricketCharacterPbrUpgrader` / `CricketPbrTextureGenerator` / `CricketEquipmentUpgrader` | PBR material & equipment upgrades |
| `CricketAnimationSetup` / `CricketAnimationBuilder` / `CricketAnimationRetargeter` | Animation pipeline automation |
| `CricketPlayModeVerifier` / `CricketGraphicsAudit` | In-editor play-mode & graphics verification |

---

## 🎨 ColorAudit — Visual Design System

The [`ColorAudit/`](ColorAudit/) folder is a **read-only audit** of every colour in the game — no game files were modified. It documents the palette extraction, architecture, and dynamic colour behaviour across six deliverables:

| Deliverable | Content |
|---|---|
| **D1 — Complete Palette Report** | 642 canonical colour rows across 6 categories (ground, equipment, players, stadium, UI, VFX) |
| **D2 — Visual Color Reference** | Self-contained interactive HTML swatch board with search & filters |
| **D3 — Source Mapping** | Every file that defines or references colour (scripts, shaders, materials, scenes, textures) |
| **D4 — Color Architecture** | 4-layer colour architecture + full colour management & rendering audit |
| **D5 — Dynamic Color Report** | Runtime/animated colours: 6 weather presets, floodlights, LED boards, HUD states, VFX |
| **D6 — Missing or Unresolved Colors** | 18 categories of non-reducible / out-of-scope colours with rationale |

Raw datasets live in `ColorAudit/data/` (CSV + JSON) and the reproducible extraction scripts in `ColorAudit/tools/` (Python). See [`ColorAudit/README.md`](ColorAudit/README.md) for full details.

---

## 🧪 Testing

EditMode tests live in `Cricket/Assets/_Cricket/Tests/Editor/`:

- `CricketCoreEditModeTests` — rules, scorecard, match controller
- `CricketCameraDirectorEditModeTests` — camera direction logic
- `CricketVisualIntegrityEditModeTests` — scene/material integrity checks

Run them via **Window → General → Test Runner**, or in batch mode:

```bash
Unity -batchmode -projectPath Cricket -runTests -testPlatform EditMode -testResults results.xml
```

---

## 🗺 Roadmap

Current implementation order (per the architecture doc):

- [x] Graybox physics sandbox with shared scorecard & innings flow
- [x] Procedural stadium, crowd, lighting & atmosphere
- [x] Role-based animation framework with authored clips
- [x] Tactical map, HUD, match modes & AI opponent
- [x] Colour audit & visual design documentation
- [ ] Shot timing refinement & batting contact polish
- [ ] Reusable bowling profiles with swing/spin forces
- [ ] Full wicket/extras/keeper/fielding event wiring into `DeliveryOutcome`
- [ ] Team lineups, player roles, authored player assets
- [ ] Save data → website integration → authoritative online matches

---

## 🤝 Contributing

1. Create a feature branch: `git checkout -b feature/my-feature`
2. Make changes in the Unity editor, **commit both assets and their `.meta` files together**
3. Follow the layer ownership rules in [`Docs/GAME_ARCHITECTURE.md`](Cricket/Docs/GAME_ARCHITECTURE.md)
4. Run the EditMode tests before pushing
5. Open a pull request

### Commit conventions

```
feat: add swing bowling profiles
fix: correct wicketkeeper stumping detection
docs: update architecture data flow
chore: regenerate stadium mesh assets
```

---

## 📄 License

All rights reserved. © 2026 Harshid001

<!-- TODO: Add an open-source license (MIT, Apache-2.0, etc.) if this project should be reusable -->
