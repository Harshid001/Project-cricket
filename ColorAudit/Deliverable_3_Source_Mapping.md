# Deliverable 3 — Source Mapping

**Project:** `D:\NewVolumeE\Cricket game Project\Cricket` · **Audit date:** 2026-12-19 · **Scope:** read-only mapping of every file that defines, stores, transforms or applies the game's colours.

## 1. How the map was produced

- **GUID resolution:** all `.meta` files under `Assets/` were indexed (guid → asset path); every scene/prefab/material/asset YAML reference was resolved through that index.
- **C# literal scan:** 39 source files (505 colour literals) were scanned line by line for `new Color(...)`, `new Color32(...)`, `Color.<name>`, `Hex(...)`/`ColorUtility`.
- **YAML scan:** 92 YAML assets (5 scenes, 25 prefabs, 62 ScriptableObjects/volume profiles/render-pipeline assets) were parsed for RenderSettings, Light, Camera, MonoBehaviour colour fields and material references.
- **Texture scan:** 47 raster textures (39 PNG + 8 embedded RGBA32 `.asset` textures) sampled with PIL/NumPy; 3 FBX files inspected for embedded PNG payloads (44 PNG chunks, not used at runtime).
- **GLB scan:** all 34 GLB files parsed (JSON + BIN chunk); embedded images extracted and sampled.
- **Script path references:** C# source was searched for literal asset file names to find builder-owned assets (e.g. `BatWillow.mat`, `PlayerWhites.mat`).

## 2. Master Map — Files That Define or Store Colours

### 2.1 C# scripts with colour literals (39 files, 505 literal occurrences)

| Source file | Literal count | Unique HEX in file | What colours are defined | Status in active scene |
|---|---|---|---|---|
| `Assets/CricketArena/Editor/CricketArenaVisualUpgrade.cs` | 37 | 36 | Visual-upgrade pass (surface/boards/rope seeds, overwritten crowd & player material seeds, roof seeds, old post-process/environment/sky/sun values). Mostly superseded by later passes; seeds of superseded textures remain in source only. | Mixed active/superseded (see D1) |
| `Assets/CricketArena/Editor/CricketBatAttacher.cs` | 2 | 2 | Fallback colours for the bat willow & grip materials when the BatWillow/BatGrip material assets are missing. | Active (builder / runtime) |
| `Assets/CricketArena/Editor/CricketCharacterCatalogBuilder.cs` | 38 | 28 | Authoritative reference hex list for MeridianUniform/RedcliffUniform (7 colours each) and the 8 player profiles (skin + hair/facial hair). Matches the serialized .asset files. | Active (builder / runtime) |
| `Assets/CricketArena/Editor/CricketCharacterEquipmentBuilder.cs` | 8 | 8 | Initial protective-gear material colours created when building humanoid equipment (helmet shell/grille/padding, pads, straps, gloves) – later overwritten by CricketEquipmentUpgrader. | Mixed active/superseded (see D1) |
| `Assets/CricketArena/Editor/CricketCharacterPbrUpgrader.cs` | 32 | 31 | Final character character-material colours (skin, eyes, hair, mouth, teeth, shirts, collars, trousers, sleeves, numbers, sneakers, goalkeeper gloves) + eye-atlas generator seeds. | Active (builder / runtime) |
| `Assets/CricketArena/Editor/CricketEquipmentUpgrader.cs` | 10 | 10 | Final protective gear PBR tints (8 materials) and active match ball leather (#941613) + seam (#E0D9C2) material colours. | Active (builder / runtime) |
| `Assets/CricketArena/Editor/CricketGraphicsFoundationBuilder.cs` | 14 | 13 | Phase-2 material tints applied over PBR textures (concrete, metal, roof, truss, wood, rope, willow, grip), sightscreen, floodlight beam, split-toning colours. | Active (builder / runtime) |
| `Assets/CricketArena/Editor/CricketPbrTextureGenerator.cs` | 34 | 34 | Every procedural PBR albedo seed: turf, pitch, willow, bat grip, ball leather, concrete, steel, roof cladding, leather pads, boundary rope, stump wood, sponsor LED atlas. | Active (builder / runtime) |
| `Assets/CricketArena/Editor/CricketStadiumArchitectureBuilder.cs` | 30 | 27 | Phase-3 stadium materials (turf/pitch/led/seats/architecture/glass/interior glow/cushions) and light colours for floodlight spots, roof pods, concourse points. | Active (builder / runtime) |
| `Assets/CricketArena/Editor/StadiumMaterials.cs` | 20 | 17 | Phase-1 stadium material & texture palette (grass/pitch stripes, paint, wood, rope, concrete, boards, sightscreen, metal, lamp, 8-colour crowd). Mostly superseded, still the origin of texture seeds and some values. | Mixed active/superseded (see D1) |
| `Assets/CricketArena/Scripts/Stadium/PitchAnchors.cs` | 3 | 3 | Editor Gizmos colours for pitch anchors (not rendered). | Editor gizmo / utility |
| `Assets/CricketArena/Scripts/Stadium/StadiumLighting.cs` | 8 | 8 | Fallback day/night lighting colours used only when CricketAtmosphereController is absent. | Fallback only |
| `Assets/CricketArena/Scripts/Visuals/CricketAtmosphereController.cs` | 80 | 80 | Complete dynamic environment: 6 weather presets × 13 colour fields, lamp emission lerp, volumetric beam colour, global wetness/night/wind shader floats. | Active – runtime |
| `Assets/CricketArena/Scripts/Visuals/CricketBallVisual.cs` | 6 | 6 | Runtime ball variants: RedTest (default), WhiteOdi, PinkDayNight – leather & seam colours plus smoothness. | Active – runtime |
| `Assets/CricketArena/Scripts/Visuals/CricketLiveScoreboardDisplay.cs` | 11 | 11 | 512×256 jumbo LED scoreboard pixel palette (Color32) and 4 event-banner flash colours. | Active – runtime |
| `Assets/CricketArena/Scripts/Visuals/CricketQualityManager.cs` | 1 | 1 | White text colour for the transient quality toast. | Editor gizmo / utility |
| `Assets/CricketArena/Scripts/Visuals/CricketVfxManager.cs` | 7 | 7 | Particle start colours (pitch bounce dust, bat impact chalk, stump dust, ambient motes, rain streaks), rain material tint, soft puff texture. | Active – runtime |
| `Assets/CricketArena/Scripts/Visuals/StadiumCrowdRenderer.cs` | 23 | 23 | Runtime instanced spectator palette (10 shirts, 5 skins, 4 trousers), 0.85–1.15 brightness jitter and vertex-colour channel masks. | Active – runtime |
| `Assets/CricketArena/Scripts/Visuals/StadiumLedBoardController.cs` | 4 | 4 | Perimeter/ribbon LED event flash colours (wicket, six, four) and default flash colour. | Active – runtime |
| `Assets/_Cricket/CricketAnimation/Editor/CricketAnimationBuilder.cs` | 21 | 14 | Legacy animation-pack flat material palette (grass, pitch, crease, balls, bat, stumps, jersey, skin, pads, gloves, shoes, umpire coat). Unused by active scene. | Asset pack / legacy |
| `Assets/_Cricket/Editor/CricketPrototypeBuilder.cs` | 7 | 7 | Graybox prototype material colours and flat ambient light. | Prototype / disabled |
| `Assets/_Cricket/Scripts/CricketPrototypeGame.cs` | 1 | 1 | IMGUI swing cue green (component disabled at runtime in the stadium scene). | Prototype / disabled |
| `Assets/_Cricket/Scripts/Gameplay/Animation/CricketAnimationIK.cs` | 2 | 2 | Editor Gizmos colours (not rendered). | Asset pack / legacy |
| `Assets/_Cricket/Scripts/Gameplay/Bowling/BowlerInputController.cs` | 1 | 1 | Orange pitch aim reticle material tint (runtime URP/Unlit). | Active – runtime |
| `Assets/_Cricket/Scripts/Gameplay/Fielding/FieldingManager.cs` | 2 | 2 | Fallback burnt-orange capsule fielder tint (fielderTint). | Active – runtime |
| `Assets/_Cricket/Scripts/Presentation/Camera/CricketCameraDirector.cs` | 1 | 1 | Black background assigned to runtime camera rigs (Skybox clear flags override it). | Editor gizmo / utility |
| `Assets/_Cricket/Scripts/Presentation/CricketPlayerAppearance.cs` | 3 | 2 | Field-initializer defaults for skin/hair/facial hair (overridden by every shipped player profile asset). | Active (builder / runtime) |
| `Assets/_Cricket/Scripts/Presentation/CricketPlayerAppearanceApplier.cs` | 9 | 6 | Runtime appearance/kit resolution: facial fallback colours, pad-rib/hair derived blends, team mapping rules, MPB writes (never mutates assets). | Active – runtime |
| `Assets/_Cricket/Scripts/Presentation/CricketTeamUniform.cs` | 7 | 3 | Default team uniform field colours and jersey pattern regeneration logic (+weave brightening). | Active (builder / runtime) |
| `Assets/_Cricket/Scripts/Presentation/TacticalMap/BallTrackingSystem.cs` | 5 | 5 | Tactical ball halo state colours (delivery/pitched/hit) and trail gradient endpoints. | Active – runtime |
| `Assets/_Cricket/Scripts/Presentation/TacticalMap/CameraSwitcher.cs` | 5 | 5 | Tactical minimap frame, header, backdrop, title and hint colours. | Active – runtime |
| `Assets/_Cricket/Scripts/Presentation/TacticalMap/CricketPitchVisualizer.cs` | 3 | 2 | Tactical pitch/crease line colours, translucent 30-yard circle and gold boundary ring. | Active – runtime |
| `Assets/_Cricket/Scripts/Presentation/TacticalMap/PlayerPositionTracker.cs` | 7 | 7 | Tactical role marker colours (striker, non-striker, bowler, wicketkeeper, fielder) + label white/outline. | Active – runtime |
| `Assets/_Cricket/Scripts/Presentation/TacticalMap/TacticalMapUI.cs` | 7 | 6 | Tactical telemetry panel background, text accent/muted, toggle on/off colours. | Active – runtime |
| `Assets/_Cricket/Scripts/Presentation/UI/CricketHudEventBanner.cs` | 10 | 10 | 8 centre-screen event banner colours (FOUR, SIX, WICKET, NO BALL, FREE HIT, WIDE, DOT BALL, OVER COMPLETE), shadow and default text. | Active – runtime |
| `Assets/_Cricket/Scripts/Presentation/UI/CricketMatchHud.cs` | 20 | 14 | Complete match HUD palette: scoreboard bar, semantic status colours, timing feedback (5 states), bowler meter gradient, legend background, frame and text. | Active – runtime |
| `Assets/_Cricket/Scripts/Presentation/UI/InningsSummaryPanel.cs` | 8 | 7 | Innings summary overlay: scrim, navy panel, gold titles, ice-blue target, sage RRR, slate role, white body. | Active – runtime |
| `Assets/_Cricket/Scripts/Presentation/UI/MatchModeMenu.cs` | 10 | 6 | Mode menu overlay: scrim, navy panel, gold title, white options, muted hint lines. | Active – runtime |
| `Assets/_Cricket/Scripts/Presentation/UI/MatchResultPanel.cs` | 8 | 7 | Match result overlay: scrim, navy panel, gold title/prompt, ice-blue innings line, slate/green stat columns. | Active – runtime |

### 2.2 Colour-relevant C# files without colour literals

| Source file | Why it matters for colour |
|---|---|
| `Assets/CricketArena/Scripts/Visuals/CricketPostProcessDirector.cs` | Mutates Volume overrides at runtime: postExposure, bloom threshold/intensity, vignette intensity, DOF aperture and motion blur (values, not literal colours). |
| `Assets/CricketArena/Scripts/Visuals/CricketGrassRenderer.cs` | Creates `CricketGrassBladeRuntime` material from the Cricket/GrassBlade shader defaults (colours come from the shader Properties block). |
| `Assets/CricketArena/Scripts/Visuals/CricketBallVisual.cs` | (also has literals) Applies ball variant colours through MaterialPropertyBlock. |
| `Assets/_Cricket/Scripts/Gameplay/Match/CricketStadiumMatchController.cs` | Applies teamKitPlayer1 (Meridian) / teamKitPlayer2 (Redcliff) to batters, keeper and fielders through `ApplyTeamOverride` (MPB). |
| `Assets/_Cricket/Scripts/Presentation/CricketPlayerAppearanceApplier.cs` | (also has literals) Resolves which materials receive kit/profile colours; swaps jersey `_BaseMap` to the team pattern and sets _BaseColor white. |
| `Assets/_Cricket/Scripts/Presentation/Camera/CricketCameraDirector.cs` | (also has literal) Creates runtime camera rigs with Skybox clear flags and black fallback background. |
| `Assets/CricketArena/Scripts/Visuals/CricketStadiumAmbience.cs` | Audio-only ambience; no colour effect. |
| `Assets/CricketArena/Scripts/Visuals/CricketFacialController.cs` | Animates head/eye transforms only; no colour. |
| `Assets/CricketArena/Scripts/Visuals/CricketCinematicCameraRig.cs` | Camera framing only; colour impact via CricketPostProcessDirector cinematic mode. |
| `Assets/CricketArena/Scripts/Visuals/CricketQualityManager.cs` | Switches quality tier (URP RP asset, shadows, MSAA, render scale) which affects final rendering; also white toast text. |
| `Assets/CricketArena/Scripts/Visuals/CricketPlayerPoseUpgrader.cs` | Pose only; no colour. |
| `Assets/CricketArena/Editor/CricketPlayModeVerifier.cs` | Verification helper; logs UI colours, no palette definitions. |
| `Assets/CricketArena/Editor/CricketGraphicsAudit.cs` | Read-only inspection helper logging material _BaseColor/MPB values; no palette definitions. |

### 2.3 Shaders (12 files)

| Shader file | Shader name | Colour properties / hardcoded colours |
|---|---|---|
| `Assets/CricketArena/Shaders/CricketArmSleeve.shader` | `Cricket/ArmSleeve` | Property `_SleeveColor` default (0.07,0.17,0.19); reads only _SleeveColor for albedo, so material `_BaseColor` on arm guards is not rendered. |
| `Assets/CricketArena/Shaders/CricketAtmosphericSky.shader` | `Cricket/AtmosphericSky` | 11 colour properties with defaults (top/mid/horizon/ground, sun disc, sun halo, cloud tint, cloud light, city glow); adds halo, sun disc ×4.5, stars, city glow, clouds. |
| `Assets/CricketArena/Shaders/CricketCharacterCloth.shader` | `Cricket/CharacterCloth` | Properties `_BaseColor` default (0.10,0.42,0.45), `_SheenTint` (0.35,0.38,0.40); clamps albedo to 0.86 to avoid blown whites in floodlights; wetness darkening 18%. |
| `Assets/CricketArena/Shaders/CricketCharacterEye.shader` | `Cricket/CharacterEye` | Property `_BaseColor` default (0.94,0.92,0.90); darkens sclera luma, clamps smoothness ≤0.45, filmic `col/(1+0.4col)`. |
| `Assets/CricketArena/Shaders/CricketCharacterSkin.shader` | `Cricket/CharacterSkin` | Properties `_BaseColor` default (0.72,0.52,0.40), `_SubsurfaceColor` default (0.76,0.24,0.14); warm subsurface wrap + peach-fuzz rim. |
| `Assets/CricketArena/Shaders/CricketCrowdInstanced.shader` | `Cricket/CrowdInstanced` | No literal colours: albedo = weighted mix of instanced shirt/skin/trouser vectors by vertex RGB; no direct literal palette. |
| `Assets/CricketArena/Shaders/CricketGrassBlade.shader` | `Cricket/GrassBlade` | Property defaults `_BaseColor` (0.125,0.27,0.072), `_TipColor` (0.23,0.43,0.115); both are the active runtime grass-tuft colours. |
| `Assets/CricketArena/Shaders/CricketLedBoard.shader` | `Cricket/LedBoard` | Properties `_BaseColor`, `_EmissionColor` white defaults, `_FlashColor` default (1,0.85,0.2); blends scroll texture with pulsing event flash; day/night emission. |
| `Assets/CricketArena/Shaders/CricketPitch.shader` | `Cricket/PitchSurface` | Properties `_BaseColor` default (0.96,0.94,0.90), `_EdgeTurfColor` default (0.14,0.28,0.08); chalk luma threshold, crack/footmark darkening, wetness darkening 24%. |
| `Assets/CricketArena/Shaders/CricketSlotHide.shader` | `Cricket/SlotHide` | Non-visual discard shader; property `_BaseColor` default (0,0,0,0) unused. |
| `Assets/CricketArena/Shaders/CricketTurfOutfield.shader` | `Cricket/TurfOutfield` | Properties `_LushColor` (0.86,0.96,0.80), `_DryPatchColor` (0.98,0.91,0.64), `_BacklitColor` (0.42,0.64,0.18); hardcoded wear soil colour half3(0.32,0.30,0.18) at line 186. |
| `Assets/CricketArena/Shaders/CricketVolumetricLightBeam.shader` | `Cricket/VolumetricLightBeam` | Property [HDR] `_BeamColor` default (0.95,0.97,1.0,0.16); additive blend SrcAlpha One, Fresnel × axial fade. |

### 2.4 Materials (219 `.mat` assets, 465 serialized colour properties)

| Folder | Materials | Serialized colour rows | Unreferenced by YAML | Notes |
|---|---|---|---|---|
| `Assets/CricketAnimation/Materials` | 12 | 12 | 12 | Legacy flat-colour animation pack materials; none referenced by YAML. |
| `Assets/CricketArena/Generated` | 27 | 55 | 7 | Phase-1/VisualUpgrade generated materials (surface, crowd, player proxy, sky fallback, equipment path materials, legacy seam). |
| `Assets/CricketArena/Generated/Materials` | 24 | 59 | 1 | Phase-2/3 AAA architecture, LED, pitch, turf, ball, cushion, seat, interior glow materials (all referenced by active scene). |
| `Assets/_Cricket/Art/Equipment` | 8 | 16 | 0 | Active protective-gear materials (helmet, pads, gloves, straps) on LeatherPad textures. |
| `Assets/_Cricket/CricketAnimation/Materials` | 14 | 28 | 9 | Legacy flat-colour animation pack materials; none referenced by YAML. |
| `Assets/_Cricket/Materials` | 6 | 12 | 1 | Graybox prototype flat materials (PlayerBlue, Crease, Grass, Pitch, BatWood, Ball). |
| `Assets/_Cricket/Prefabs/Players/Materials` | 128 | 283 | 66 | Character materials (Ayaan / Elias / Kofi); 62 double-suffix stale re-import materials are unreferenced; 3 HiddenSlot/misc also unreferenced. |

Full per-material table: Deliverable 1 Appendix M; property-level CSV: `data/materials_registry.csv`; per-material JSON: `data/materials.json`.

### 2.5 Scenes (5 files)

| Scene | Build setting | Lights | Renderers (material refs) | Colour entries parsed (lights + cameras + serialized fields) | Key colour notes |
|---|---|---|---|---|---|
| `Assets/CricketAnimation/Scenes/Cricket_Animation_Demo.unity` | No | 1 | 0 | 1 (1 incl. lights) | Minimal animation demo scene: 1 directional light #FFF5E0 intensity 1.4, ambient #738FB8. |
| `Assets/CricketArena/Scenes/CricketPrototypeStadium.unity` | Yes (index 0 – active match) | 19 | 90 | 20 (20 incl. lights) | RenderSettings = ClearAfternoon ambient/fog; skybox CricketAtmosphericSky.mat; 19 lights (Sun + 4 FloodSpot + 8 RoofPod + 6 Concourse, lamps disabled until night); Volume profile CricketMatchVolume.asset; Ayaan_Roy & Kofi_Mensah skinned materials serialized. |
| `Assets/CricketArena/Scenes/Stadium.unity` | No | 19 | 33 | 20 (20 incl. lights) | Same environment/lighting/atmosphere setup as match scene but without merged player/animation roots; build mirror for Tools > Cricket Arena builders. |
| `Assets/Scenes/SampleScene.unity` | No | 1 | 0 | 2 (2 incl. lights) | Unity URP template scene (not part of the game); default dark trilight ambient, Global Volume with SampleSceneProfile.asset. |
| `Assets/_Cricket/Scenes/CricketPrototype.unity` | Yes (index 1 – graybox) | 1 | 5 | 2 (2 incl. lights) | Graybox physics prototype: Flat ambient, built-in procedural skybox, fog off, white sun 1.2, camera solid #314D79, 6 flat materials. |

### 2.6 Prefabs (25 `.prefab` files)

| Prefab | Referenced materials (non-skinned/skinned) | Notes |
|---|---|---|
| `Assets/CricketAnimation/Prefabs/AnimationSystems/PF_CricketAnimationSystem.prefab` | — | CricketAnimation pack prefab (nested GLB/model prefab); not referenced by the active stadium scene. |
| `Assets/CricketAnimation/Prefabs/Equipment/PF_CricketBall_Red.prefab` | — | CricketAnimation pack prefab (nested GLB/model prefab); not referenced by the active stadium scene. |
| `Assets/CricketAnimation/Prefabs/Equipment/PF_CricketBat.prefab` | — | CricketAnimation pack prefab (nested GLB/model prefab); not referenced by the active stadium scene. |
| `Assets/CricketAnimation/Prefabs/Equipment/PF_CricketStumps_WithBails.prefab` | — | CricketAnimation pack prefab (nested GLB/model prefab); not referenced by the active stadium scene. |
| `Assets/CricketAnimation/Prefabs/Players/PF_Batsman_LH.prefab` | — | CricketAnimation pack prefab (nested GLB/model prefab); not referenced by the active stadium scene. |
| `Assets/CricketAnimation/Prefabs/Players/PF_Batsman_RH.prefab` | — | CricketAnimation pack prefab (nested GLB/model prefab); not referenced by the active stadium scene. |
| `Assets/CricketAnimation/Prefabs/Players/PF_FastBowler.prefab` | — | CricketAnimation pack prefab (nested GLB/model prefab); not referenced by the active stadium scene. |
| `Assets/CricketAnimation/Prefabs/Players/PF_Fielder_Diving.prefab` | — | CricketAnimation pack prefab (nested GLB/model prefab); not referenced by the active stadium scene. |
| `Assets/CricketAnimation/Prefabs/Players/PF_Fielder_Regular.prefab` | — | CricketAnimation pack prefab (nested GLB/model prefab); not referenced by the active stadium scene. |
| `Assets/CricketAnimation/Prefabs/Players/PF_NonStriker_Batsman.prefab` | — | CricketAnimation pack prefab (nested GLB/model prefab); not referenced by the active stadium scene. |
| `Assets/CricketAnimation/Prefabs/Players/PF_SpinBowler.prefab` | — | CricketAnimation pack prefab (nested GLB/model prefab); not referenced by the active stadium scene. |
| `Assets/CricketAnimation/Prefabs/Players/PF_Umpire.prefab` | — | CricketAnimation pack prefab (nested GLB/model prefab); not referenced by the active stadium scene. |
| `Assets/CricketAnimation/Prefabs/Players/PF_Wicketkeeper.prefab` | — | CricketAnimation pack prefab (nested GLB/model prefab); not referenced by the active stadium scene. |
| `Assets/_Cricket/CricketAnimation/Equipment/Ball/RedCricketBall.prefab` | `_Cricket/CricketAnimation/Materials/BallRed.mat` |  |
| `Assets/_Cricket/CricketAnimation/Equipment/Ball/TennisCricketBall.prefab` | `_Cricket/CricketAnimation/Materials/BallTennis.mat` |  |
| `Assets/_Cricket/CricketAnimation/Equipment/Ball/WhiteCricketBall.prefab` | `_Cricket/CricketAnimation/Materials/BallWhite.mat` |  |
| `Assets/_Cricket/CricketAnimation/Equipment/Bat/CricketBat.prefab` | `_Cricket/CricketAnimation/Materials/BatWood.mat` |  |
| `Assets/_Cricket/CricketAnimation/Equipment/Stumps/Wicket.prefab` | `_Cricket/CricketAnimation/Materials/StumpWood.mat` |  |
| `Assets/_Cricket/CricketAnimation/Models/Players/Ayaan_Roy.prefab` | — | Humanoid character prefab: nested FBX + equipment & character material references via prefab modifications (see §4). |
| `Assets/_Cricket/CricketAnimation/Models/Players/Elias_Okoro.prefab` | — | Humanoid character prefab: nested FBX + equipment & character material references via prefab modifications (see §4). |
| `Assets/_Cricket/CricketAnimation/Models/Players/Kofi_Mensah.prefab` | — | Humanoid character prefab: nested FBX + equipment & character material references via prefab modifications (see §4). |
| `Assets/_Cricket/Prefabs/CricketBall.prefab` | `CricketArena/Generated/Materials/CricketBallLeather_AAA.mat`; `CricketArena/Generated/Materials/CricketBallSeam_AAA.mat` | Active match ball: CricketBallLeather_AAA.mat + CricketBallSeam_AAA.mat; CricketBallVisual variant 0 (RedTest). |
| `Assets/_Cricket/Prefabs/Players/Ayaan_Roy.prefab` | `_Cricket/Art/Equipment/BattingGloveFingerPads.mat`; `_Cricket/Art/Equipment/BattingGloveShell.mat`; `_Cricket/Art/Equipment/BattingHelmetGrille.mat`; `_Cricket/Art/Equipment/BattingHelmetPadding.mat`; `_Cricket/Art/Equipment/BattingHelmetShell.mat`; `_Cricket/Art/Equipment/BattingPadRibs.mat`; `_Cricket/Art/Equipment/BattingPadShell.mat`; `_Cricket/Art/Equipment/BattingPadStraps.mat`; `_Cricket/Prefabs/Players/Materials/Ayaan_Roy_Arm_guards_18.mat`; `_Cricket/Prefabs/Players/Materials/Ayaan_Roy_Eyebrows_4.mat`; `_Cricket/Prefabs/Players/Materials/Ayaan_Roy_Eyelashes_5.mat`; `_Cricket/Prefabs/Players/Materials/Ayaan_Roy_Eyes_3.mat`; `_Cricket/Prefabs/Players/Materials/Ayaan_Roy_Football_shirt_9.mat`; `_Cricket/Prefabs/Players/Materials/Ayaan_Roy_Football_shirt_collar_and_cuffs_10.mat`; `_Cricket/Prefabs/Players/Materials/Ayaan_Roy_Hair_24.mat`; `_Cricket/Prefabs/Players/Materials/Ayaan_Roy_Jersey_number_12.mat`; `_Cricket/Prefabs/Players/Materials/Ayaan_Roy_Jersey_number_outline_11.mat`; `_Cricket/Prefabs/Players/Materials/Ayaan_Roy_Mouth_1.mat`; `_Cricket/Prefabs/Players/Materials/Ayaan_Roy_Skin_0.mat`; `_Cricket/Prefabs/Players/Materials/Ayaan_Roy_Skin_details_2.mat`; `_Cricket/Prefabs/Players/Materials/Ayaan_Roy_Sneaker_laces_22.mat`; `_Cricket/Prefabs/Players/Materials/Ayaan_Roy_Sneaker_leather_19.mat`; `_Cricket/Prefabs/Players/Materials/Ayaan_Roy_Sneaker_leather_23.mat`; `_Cricket/Prefabs/Players/Materials/Ayaan_Roy_Sneaker_midsole_20.mat`; `_Cricket/Prefabs/Players/Materials/Ayaan_Roy_Sneaker_outsole_21.mat`; `_Cricket/Prefabs/Players/Materials/Ayaan_Roy_Teeth_6.mat`; `_Cricket/Prefabs/Players/Materials/Ayaan_Roy_Tongue_7.mat`; `_Cricket/Prefabs/Players/Materials/Ayaan_Roy_Uniform_trousers_8.mat`; `_Cricket/Prefabs/Players/Materials/HiddenSlot.mat` | Humanoid character prefab: nested FBX + equipment & character material references via prefab modifications (see §4). |
| `Assets/_Cricket/Prefabs/Players/Elias_Okoro.prefab` | `_Cricket/Art/Equipment/BattingGloveFingerPads.mat`; `_Cricket/Art/Equipment/BattingGloveShell.mat`; `_Cricket/Art/Equipment/BattingHelmetGrille.mat`; `_Cricket/Art/Equipment/BattingHelmetPadding.mat`; `_Cricket/Art/Equipment/BattingHelmetShell.mat`; `_Cricket/Art/Equipment/BattingPadRibs.mat`; `_Cricket/Art/Equipment/BattingPadShell.mat`; `_Cricket/Art/Equipment/BattingPadStraps.mat`; `_Cricket/Prefabs/Players/Materials/Elias_Okoro_Eyebrows_4.mat`; `_Cricket/Prefabs/Players/Materials/Elias_Okoro_Eyelashes_5.mat`; `_Cricket/Prefabs/Players/Materials/Elias_Okoro_Eyes_3.mat`; `_Cricket/Prefabs/Players/Materials/Elias_Okoro_Football_shirt_9.mat`; `_Cricket/Prefabs/Players/Materials/Elias_Okoro_Football_shirt_collar_and_cuffs_10.mat`; `_Cricket/Prefabs/Players/Materials/Elias_Okoro_Goalkeeper_gloves_latex_13.mat`; `_Cricket/Prefabs/Players/Materials/Elias_Okoro_Goalkeeper_gloves_wrist_strap_14.mat`; `_Cricket/Prefabs/Players/Materials/Elias_Okoro_Hair_20.mat`; `_Cricket/Prefabs/Players/Materials/Elias_Okoro_Jersey_number_12.mat`; `_Cricket/Prefabs/Players/Materials/Elias_Okoro_Jersey_number_outline_11.mat`; `_Cricket/Prefabs/Players/Materials/Elias_Okoro_Mouth_1.mat`; `_Cricket/Prefabs/Players/Materials/Elias_Okoro_Skin_0.mat`; `_Cricket/Prefabs/Players/Materials/Elias_Okoro_Skin_details_2.mat`; `_Cricket/Prefabs/Players/Materials/Elias_Okoro_Sneaker_laces_18.mat`; `_Cricket/Prefabs/Players/Materials/Elias_Okoro_Sneaker_leather_15.mat`; `_Cricket/Prefabs/Players/Materials/Elias_Okoro_Sneaker_leather_19.mat`; `_Cricket/Prefabs/Players/Materials/Elias_Okoro_Sneaker_midsole_16.mat`; `_Cricket/Prefabs/Players/Materials/Elias_Okoro_Sneaker_outsole_17.mat`; `_Cricket/Prefabs/Players/Materials/Elias_Okoro_Teeth_6.mat`; `_Cricket/Prefabs/Players/Materials/Elias_Okoro_Tongue_7.mat`; `_Cricket/Prefabs/Players/Materials/Elias_Okoro_Uniform_trousers_8.mat` | Humanoid character prefab: nested FBX + equipment & character material references via prefab modifications (see §4). |
| `Assets/_Cricket/Prefabs/Players/Kofi_Mensah.prefab` | `_Cricket/Prefabs/Players/Materials/Kofi_Mensah_Arm_guards_13.mat`; `_Cricket/Prefabs/Players/Materials/Kofi_Mensah_Buzz_cut_19.mat`; `_Cricket/Prefabs/Players/Materials/Kofi_Mensah_Eyebrows_4.mat`; `_Cricket/Prefabs/Players/Materials/Kofi_Mensah_Eyelashes_5.mat`; `_Cricket/Prefabs/Players/Materials/Kofi_Mensah_Eyes_3.mat`; `_Cricket/Prefabs/Players/Materials/Kofi_Mensah_Football_shirt_9.mat`; `_Cricket/Prefabs/Players/Materials/Kofi_Mensah_Football_shirt_collar_and_cuffs_10.mat`; `_Cricket/Prefabs/Players/Materials/Kofi_Mensah_Jersey_number_12.mat`; `_Cricket/Prefabs/Players/Materials/Kofi_Mensah_Jersey_number_outline_11.mat`; `_Cricket/Prefabs/Players/Materials/Kofi_Mensah_Mouth_1.mat`; `_Cricket/Prefabs/Players/Materials/Kofi_Mensah_Skin_0.mat`; `_Cricket/Prefabs/Players/Materials/Kofi_Mensah_Skin_details_2.mat`; `_Cricket/Prefabs/Players/Materials/Kofi_Mensah_Sneaker_laces_17.mat`; `_Cricket/Prefabs/Players/Materials/Kofi_Mensah_Sneaker_leather_14.mat`; `_Cricket/Prefabs/Players/Materials/Kofi_Mensah_Sneaker_leather_18.mat`; `_Cricket/Prefabs/Players/Materials/Kofi_Mensah_Sneaker_midsole_15.mat`; `_Cricket/Prefabs/Players/Materials/Kofi_Mensah_Sneaker_outsole_16.mat`; `_Cricket/Prefabs/Players/Materials/Kofi_Mensah_Teeth_6.mat`; `_Cricket/Prefabs/Players/Materials/Kofi_Mensah_Tongue_7.mat`; `_Cricket/Prefabs/Players/Materials/Kofi_Mensah_Uniform_trousers_8.mat` | Humanoid character prefab: nested FBX + equipment & character material references via prefab modifications (see §4). |

### 2.7 Config & ScriptableObject Assets (teams, players, animation)

| Asset | Serialized colour fields |
|---|---|
| `Assets/_Cricket/Config/Players/Ayaan_Roy.asset` | skinTone=`#8D5C3F`; hairColor=`#20150F`; facialHairColor=`#20150F` |
| `Assets/_Cricket/Config/Players/Dev_Nair.asset` | skinTone=`#A97654`; hairColor=`#251A14`; facialHairColor=`#251A14` |
| `Assets/_Cricket/Config/Players/Elias_Okoro.asset` | skinTone=`#865638`; hairColor=`#1A120D`; facialHairColor=`#1A120D` |
| `Assets/_Cricket/Config/Players/Jamil_Cruz.asset` | skinTone=`#6B4332`; hairColor=`#17120F`; facialHairColor=`#17120F` |
| `Assets/_Cricket/Config/Players/Kofi_Mensah.asset` | skinTone=`#70472F`; hairColor=`#17120E`; facialHairColor=`#17120E` |
| `Assets/_Cricket/Config/Players/Mateo_Silva.asset` | skinTone=`#C68B67`; hairColor=`#3B2419`; facialHairColor=`#3B2419` |
| `Assets/_Cricket/Config/Players/Ravi_Sen.asset` | skinTone=`#AD7957`; hairColor=`#211710`; facialHairColor=`#211710` |
| `Assets/_Cricket/Config/Players/Tomas_Vale.asset` | skinTone=`#D0A27B`; hairColor=`#563B2D`; facialHairColor=`#563B2D` |
| `Assets/_Cricket/Config/Teams/MeridianUniform.asset` | primary=`#176C73`; secondary=`#E8BC67`; sleeves=`#E8BC67`; trousers=`#23383A`; helmet=`#123B41`; gloves=`#F2EBDD`; shoes=`#18292A` |
| `Assets/_Cricket/Config/Teams/RedcliffUniform.asset` | primary=`#8B3343`; secondary=`#E6D8C3`; sleeves=`#E6D8C3`; trousers=`#35323A`; helmet=`#48202B`; gloves=`#F0E5D4`; shoes=`#22242B` |

Team assets also reference generated `MeridianJerseyPattern.asset` (guid 33b5c49e…) and `RedcliffJerseyPattern.asset` (guid 8317f1aa…), both 256×256 RGBA32 embedded textures regenerated on validate / builder run.

### 2.8 Raster Textures, Embedded Textures, FBX and GLB

| Asset group | Files | Colour role |
|---|---|---|
| `Assets/CricketArena/Generated/Textures/*.png` | 28 PNGs (13 albedo + 14 normal + 1 mask) | Active PBR albedo/normal/mask maps generated by CricketPbrTextureGenerator + eye atlas + fabric weave normal. |
| `Assets/CricketArena/Generated/*.asset` texture assets | 8 Texture2D YAML assets (GrassTexture, Grass_Detail + Normal, PitchTexture, Pitch_Worn + Normal, Meridian/RedcliffJerseyPattern) | Legacy embedded albedos/normals + active team jersey pattern textures. |
| `Assets/CricketAnimation/Textures/*.png` | 11 PNGs (10 albedo + flat normal) | Legacy/animation pack textures (balls, bat, kits, grass, pitch). |
| `Assets/TutorialInfo/Icons/URP.png` | 1 PNG | Unity template icon; not game UI. |
| `Assets/Screenshots/**/*.png` | 29 PNGs (count at audit snapshot) | Rendered verification frames only (not authoring sources). |
| `Assets/_Cricket/Art/Characters/Players/*.fbx` | 3 FBX (7.2 / 6.1 / 5.7 MB) | Source meshes; contain 16 / 14 / 14 PNG chunks (skin/mask/normal/outfit textures) but every material slot is remapped to `_Cricket/Prefabs/Players/Materials/*.mat`. |
| `Assets/CricketAnimation/**/*.glb` | 25 GLBs | CricketAnimation pack: 13 equipment GLBs + 12 character/umpire GLBs; material factors only (textures live as PNGs in `CricketAnimation/Textures`). |
| Root `Assets/*.glb` | 9 GLBs | Unreferenced glTFast snapshot/stub exports (`Stadium.glb` 20.8 MB + Batter/Bowler Placeholder + 6 stubs). |

### 2.9 Project Settings, URP Assets, Volume Profiles and Quality

| File | Colour / rendering relevance |
|---|---|
| `ProjectSettings/ProjectSettings.asset` | `m_ActiveColorSpace: 1` (Linear); productName `Cricket`; activeInputHandler 1. |
| `ProjectSettings/GraphicsSettings.asset` | Default render pipeline empty (per-quality override); `m_LightsUseLinearIntensity: 1`, `m_LightsUseColorTemperature: 1`; URP global settings map → `Assets/Settings/UniversalRenderPipelineGlobalSettings.asset`. |
| `ProjectSettings/QualitySettings.asset` | 4 tiers (Low/Medium/High/Ultra); current quality = 2 (High → PC_High_RPAsset + PC_High_Renderer). Each tier sets shadow distance/resolution/cascades, MSAA, LOD bias, render scale via its RP asset. |
| `Assets/Settings/PC_High_RPAsset.asset (current)` | URP asset: HDR supported, HDR precision 0, MSAA 2, renderScale 1, depth+opaque textures, main light shadow 2048, additional lights per-object 4, color grading mode 0 (LDR), LUT 32, soft shadows, reflection probe blending/box projection. |
| `Assets/Settings/PC_High_Renderer.asset (current)` | Renderer with 1 feature: ScreenSpaceAmbientOcclusion (AOMethod 0, Source 1 DepthNormals, Intensity 0.28, DirectLightingStrength 0.25, Radius 0.25, Falloff 100, BlurQuality 2, Downsample 0). |
| `Assets/Settings/PC_Low / Medium / Ultra RP assets + PC_RPAsset, Mobile_RPAsset` | Alternative quality-tier URP assets (render scale 0.78–1.1, MSAA 1–4, shadow 1024–4096, soft shadows on Medium+). |
| `Assets/Settings/CricketMatchVolume.asset` | Global Volume profile used by scene `Cricket Cinematic Post Process`: Tonemapping ACES, ColorAdjustments (postExposure 0, contrast 11, saturation 8, filter white, hueShift 0), SplitToning shadows #78808C / highlights #8A8278, Bloom (threshold 1.18, intensity 0.16, scatter 0.65, tint white), Vignette (black, 0.09, 0.55), FilmGrain Thin1 0.012, DOF & MotionBlur (inactive by default). |
| `Assets/Settings/DefaultVolumeProfile.asset, SampleSceneProfile.asset` | URP template default volume profiles (neutral white tint, black vignette). SampleSceneProfile used only by SampleScene. |
| `Assets/Settings/UniversalRenderPipelineGlobalSettings.asset` | Shader stripping: strip debug/unused post-processing/unused variants enabled; default volume profile reference. |
| `Packages/manifest.json` | URP 17.7.0, uGUI 2.7.0, Input System 6.7.0, glTFast 6.22.0, Timeline foundation etc. (no TextMeshPro, no custom frontend/CSS framework). |

### 2.10 USS / UI Toolkit stylesheets (3 files, Unity template only)

| File | Colour declarations |
|---|---|
| `Assets/TutorialInfo/StyleSheets/ReadmeEditor.uss` | `--link-color: blue` (#0000FF); uses Unity editor CSS variables for panel colours. |
| `Assets/TutorialInfo/StyleSheets/ReadmeEditorDark.uss` | `--link-color: #7DA0FF`. |
| `Assets/TutorialInfo/StyleSheets/ReadmeEditorLight.uss` | `--link-color: #3C28D2`. |

No UXML/theme/Tailwind/CSS files exist for the game itself: all gameplay UI is built at runtime in C# (uGUI `Text`/`Image`/Canvas + IMGUI) with hardcoded colours listed in Deliverable 1 Category E.

## 3. Active Scene Material Reference Map (`CricketPrototypeStadium.unity`)

The active scene directly references **90 distinct material assets** across MeshRenderer/SkinnedMeshRenderer components. Counts show how many renderers in the serialized scene use each material.

| Material asset | Renderers | Renderer names |
|---|---|---|
| `Assets/CricketArena/Generated/Boards.mat` | 1 | AdvertisingBoards |
| `Assets/CricketArena/Generated/BoundaryRope.mat` | 2 | BoundaryRope, BoundaryRope_AAA |
| `Assets/CricketArena/Generated/Concrete.mat` | 3 | BowlConcrete, Concrete Spectator Aisles, Stands |
| `Assets/CricketArena/Generated/CreasePaint.mat` | 5 | BowlingCrease, InnerCircle, PoppingCrease, ReturnCrease, WideGuide |
| `Assets/CricketArena/Generated/CrowdBlue.mat` | 1 | Crowd_0 |
| `Assets/CricketArena/Generated/CrowdRed.mat` | 1 | Crowd_2 |
| `Assets/CricketArena/Generated/CrowdWhite.mat` | 1 | Crowd_3 |
| `Assets/CricketArena/Generated/CrowdYellow.mat` | 1 | Crowd_1 |
| `Assets/CricketArena/Generated/Materials/CushionGold.mat` | 1 | BoundaryCushions_Gold |
| `Assets/CricketArena/Generated/Materials/CushionTeal.mat` | 1 | BoundaryCushions_Teal |
| `Assets/CricketArena/Generated/Materials/DarkConcrete.mat` | 1 | BowlDarkConcrete |
| `Assets/CricketArena/Generated/Materials/ExteriorGround.mat` | 1 | ExteriorGroundSkirt |
| `Assets/CricketArena/Generated/Materials/FloodlightBeam.mat` | 1 | VolumetricBeam |
| `Assets/CricketArena/Generated/Materials/FloodlightLampArray.mat` | 1 | LampBank |
| `Assets/CricketArena/Generated/Materials/InteriorGlow.mat` | 1 | PavilionInteriorGlow |
| `Assets/CricketArena/Generated/Materials/LedPerimeter.mat` | 1 | PerimeterLedBoards |
| `Assets/CricketArena/Generated/Materials/LedRibbon.mat` | 1 | UpperBowlLedRibbon |
| `Assets/CricketArena/Generated/Materials/ParkFoliage.mat` | 1 | ExteriorTreeCanopies |
| `Assets/CricketArena/Generated/Materials/PavilionStone.mat` | 2 | PavilionStone, RoofUndersideSoffit |
| `Assets/CricketArena/Generated/Materials/PavilionTimber.mat` | 2 | ExteriorTreeTrunks, PavilionTimber |
| `Assets/CricketArena/Generated/Materials/PitchPBR.mat` | 1 | Pitch |
| `Assets/CricketArena/Generated/Materials/SeatGold.mat` | 1 | Seats_Gold |
| `Assets/CricketArena/Generated/Materials/SeatSlate.mat` | 1 | Seats_Slate |
| `Assets/CricketArena/Generated/Materials/SeatTeal.mat` | 1 | Seats_Teal |
| `Assets/CricketArena/Generated/Materials/SkylineTower.mat` | 1 | CitySkylineSilhouettes |
| `Assets/CricketArena/Generated/Materials/TintedGlass.mat` | 2 | BowlSafetyGlass, PavilionGlass |
| `Assets/CricketArena/Generated/Materials/TrackAsphalt.mat` | 1 | PerimeterTrack |
| `Assets/CricketArena/Generated/Materials/TurfOutfield.mat` | 1 | Grass |
| `Assets/CricketArena/Generated/Metal.mat` | 2 | BowlMetalTrim, BroadcastCameraPlatforms |
| `Assets/CricketArena/Generated/PlayerAccent.mat` | 3 | Jersey Collar Left, Jersey Collar Right, Jersey Placket |
| `Assets/CricketArena/Generated/PlayerDetail.mat` | 15 | Helmet Guard Crossbar, Helmet Guard Left Upright, Helmet Guard Right Upright, Jersey Button 0, Jersey Button 1, Jersey Button 2, Left Shoe Toe, Pad Strap L 0, +7 more |
| `Assets/CricketArena/Generated/PlayerHelmet.mat` | 4 | Helmet, Helmet Peak, Left Shoe, Right Shoe |
| `Assets/CricketArena/Generated/PlayerPads.mat` | 10 | Glove Finger L 0, Glove Finger L 1, Glove Finger L 2, Glove Finger R 0, Glove Finger R 1, Glove Finger R 2, Glove Left, Glove Right, +2 more |
| `Assets/CricketArena/Generated/PlayerSkin.mat` | 2 | Face, Neck |
| `Assets/CricketArena/Generated/PlayerTrim.mat` | 3 | Left Leg, Right Leg, Trousers |
| `Assets/CricketArena/Generated/PlayerWhites.mat` | 6 | Jersey Chest Panel, Left Forearm, Left Sleeve, Right Forearm, Right Sleeve, Shirt |
| `Assets/CricketArena/Generated/RoofMetal.mat` | 3 | Covered Stand Roof, RoofCladdingShell, Stand Columns |
| `Assets/CricketArena/Generated/RoofTruss.mat` | 8 | FloodlightPylonsStructure, JumboScoreboardFrames, PavilionSteel, PerimeterLedHousing, RibbonEndPillars, Roof Support Trusses, RoofSpaceTrusses, SightscreenFrame |
| `Assets/CricketArena/Generated/Sightscreen.mat` | 2 | Sightscreen, SightscreenFace |
| `Assets/CricketArena/Generated/Wood.mat` | 2 | Bail, Stump |
| `Assets/_Cricket/Art/Equipment/BattingGloveFingerPads.mat` | 22 | Left Batting Glove Back Pads, LeftIndexIntermediate Guard, LeftIndexProximal Guard, LeftLittleIntermediate Guard, LeftLittleProximal Guard, LeftMiddleIntermediate Guard, LeftMiddleProximal Guard, LeftRingIntermediate Guard, +14 more |
| `Assets/_Cricket/Art/Equipment/BattingGloveShell.mat` | 2 | Left Batting Glove Palm, Right Batting Glove Palm |
| `Assets/_Cricket/Art/Equipment/BattingHelmetGrille.mat` | 1 | Metal Face Grille |
| `Assets/_Cricket/Art/Equipment/BattingHelmetPadding.mat` | 1 | Internal Padding |
| `Assets/_Cricket/Art/Equipment/BattingHelmetShell.mat` | 1 | Protective Shell |
| `Assets/_Cricket/Art/Equipment/BattingPadRibs.mat` | 2 | Left Batting Pad Raised Ribs, Right Batting Pad Raised Ribs |
| `Assets/_Cricket/Art/Equipment/BattingPadShell.mat` | 2 | Left Batting Pad Shell, Right Batting Pad Shell |
| `Assets/_Cricket/Art/Equipment/BattingPadStraps.mat` | 2 | Left Batting Pad Straps, Right Batting Pad Straps |
| `Assets/_Cricket/Materials/PlayerBlue.mat` | 2 | Batter Placeholder, Bowler Placeholder |
| `Assets/_Cricket/Prefabs/Players/Materials/Ayaan_Roy_Arm_guards_18.mat` | 1 | Ayaan_Roy(skinned) |
| `Assets/_Cricket/Prefabs/Players/Materials/Ayaan_Roy_Eyebrows_4.mat` | 1 | Ayaan_Roy(skinned) |
| `Assets/_Cricket/Prefabs/Players/Materials/Ayaan_Roy_Eyelashes_5.mat` | 1 | Ayaan_Roy(skinned) |
| `Assets/_Cricket/Prefabs/Players/Materials/Ayaan_Roy_Eyes_3.mat` | 1 | Ayaan_Roy(skinned) |
| `Assets/_Cricket/Prefabs/Players/Materials/Ayaan_Roy_Football_shirt_9.mat` | 1 | Ayaan_Roy(skinned) |
| `Assets/_Cricket/Prefabs/Players/Materials/Ayaan_Roy_Football_shirt_collar_and_cuffs_10.mat` | 1 | Ayaan_Roy(skinned) |
| `Assets/_Cricket/Prefabs/Players/Materials/Ayaan_Roy_Hair_24.mat` | 1 | Ayaan_Roy(skinned) |
| `Assets/_Cricket/Prefabs/Players/Materials/Ayaan_Roy_Jersey_number_12.mat` | 1 | Ayaan_Roy(skinned) |
| `Assets/_Cricket/Prefabs/Players/Materials/Ayaan_Roy_Jersey_number_outline_11.mat` | 1 | Ayaan_Roy(skinned) |
| `Assets/_Cricket/Prefabs/Players/Materials/Ayaan_Roy_Mouth_1.mat` | 1 | Ayaan_Roy(skinned) |
| `Assets/_Cricket/Prefabs/Players/Materials/Ayaan_Roy_Skin_0.mat` | 1 | Ayaan_Roy(skinned) |
| `Assets/_Cricket/Prefabs/Players/Materials/Ayaan_Roy_Skin_details_2.mat` | 1 | Ayaan_Roy(skinned) |
| `Assets/_Cricket/Prefabs/Players/Materials/Ayaan_Roy_Sneaker_laces_22.mat` | 1 | Ayaan_Roy(skinned) |
| `Assets/_Cricket/Prefabs/Players/Materials/Ayaan_Roy_Sneaker_leather_19.mat` | 1 | Ayaan_Roy(skinned) |
| `Assets/_Cricket/Prefabs/Players/Materials/Ayaan_Roy_Sneaker_leather_23.mat` | 1 | Ayaan_Roy(skinned) |
| `Assets/_Cricket/Prefabs/Players/Materials/Ayaan_Roy_Sneaker_midsole_20.mat` | 1 | Ayaan_Roy(skinned) |
| `Assets/_Cricket/Prefabs/Players/Materials/Ayaan_Roy_Sneaker_outsole_21.mat` | 1 | Ayaan_Roy(skinned) |
| `Assets/_Cricket/Prefabs/Players/Materials/Ayaan_Roy_Teeth_6.mat` | 1 | Ayaan_Roy(skinned) |
| `Assets/_Cricket/Prefabs/Players/Materials/Ayaan_Roy_Tongue_7.mat` | 1 | Ayaan_Roy(skinned) |
| `Assets/_Cricket/Prefabs/Players/Materials/Ayaan_Roy_Uniform_trousers_8.mat` | 1 | Ayaan_Roy(skinned) |
| `Assets/_Cricket/Prefabs/Players/Materials/HiddenSlot.mat` | 1 | Ayaan_Roy(skinned) |
| `Assets/_Cricket/Prefabs/Players/Materials/Kofi_Mensah_Arm_guards_13.mat` | 1 | Kofi_Mensah(skinned) |
| `Assets/_Cricket/Prefabs/Players/Materials/Kofi_Mensah_Buzz_cut_19.mat` | 1 | Kofi_Mensah(skinned) |
| `Assets/_Cricket/Prefabs/Players/Materials/Kofi_Mensah_Eyebrows_4.mat` | 1 | Kofi_Mensah(skinned) |
| `Assets/_Cricket/Prefabs/Players/Materials/Kofi_Mensah_Eyelashes_5.mat` | 1 | Kofi_Mensah(skinned) |
| `Assets/_Cricket/Prefabs/Players/Materials/Kofi_Mensah_Eyes_3.mat` | 1 | Kofi_Mensah(skinned) |
| `Assets/_Cricket/Prefabs/Players/Materials/Kofi_Mensah_Football_shirt_9.mat` | 1 | Kofi_Mensah(skinned) |
| `Assets/_Cricket/Prefabs/Players/Materials/Kofi_Mensah_Football_shirt_collar_and_cuffs_10.mat` | 1 | Kofi_Mensah(skinned) |
| `Assets/_Cricket/Prefabs/Players/Materials/Kofi_Mensah_Jersey_number_12.mat` | 1 | Kofi_Mensah(skinned) |
| `Assets/_Cricket/Prefabs/Players/Materials/Kofi_Mensah_Jersey_number_outline_11.mat` | 1 | Kofi_Mensah(skinned) |
| `Assets/_Cricket/Prefabs/Players/Materials/Kofi_Mensah_Mouth_1.mat` | 1 | Kofi_Mensah(skinned) |
| `Assets/_Cricket/Prefabs/Players/Materials/Kofi_Mensah_Skin_0.mat` | 1 | Kofi_Mensah(skinned) |
| `Assets/_Cricket/Prefabs/Players/Materials/Kofi_Mensah_Skin_details_2.mat` | 1 | Kofi_Mensah(skinned) |
| `Assets/_Cricket/Prefabs/Players/Materials/Kofi_Mensah_Sneaker_laces_17.mat` | 1 | Kofi_Mensah(skinned) |
| `Assets/_Cricket/Prefabs/Players/Materials/Kofi_Mensah_Sneaker_leather_14.mat` | 1 | Kofi_Mensah(skinned) |
| `Assets/_Cricket/Prefabs/Players/Materials/Kofi_Mensah_Sneaker_leather_18.mat` | 1 | Kofi_Mensah(skinned) |
| `Assets/_Cricket/Prefabs/Players/Materials/Kofi_Mensah_Sneaker_midsole_15.mat` | 1 | Kofi_Mensah(skinned) |
| `Assets/_Cricket/Prefabs/Players/Materials/Kofi_Mensah_Sneaker_outsole_16.mat` | 1 | Kofi_Mensah(skinned) |
| `Assets/_Cricket/Prefabs/Players/Materials/Kofi_Mensah_Teeth_6.mat` | 1 | Kofi_Mensah(skinned) |
| `Assets/_Cricket/Prefabs/Players/Materials/Kofi_Mensah_Tongue_7.mat` | 1 | Kofi_Mensah(skinned) |
| `Assets/_Cricket/Prefabs/Players/Materials/Kofi_Mensah_Uniform_trousers_8.mat` | 1 | Kofi_Mensah(skinned) |

## 4. Character Prefab Material References (GUID evidence)

The three humanoid prefabs reference their FBX and per-slot persistent materials through prefab-instance modifications. Active materials (single-suffix) are used by the prefabs; double-suffix variants are stale duplicates (see §6).

| Character prefab | FBX source | Active material assets referenced |
|---|---|---|
| `Assets/_Cricket/Prefabs/Players/Ayaan_Roy.prefab` | `Assets/_Cricket/Art/Characters/Players/Ayaan_Roy.fbx` | `Ayaan_Roy_Arm_guards_18.mat`, `Ayaan_Roy_Eyebrows_4.mat`, `Ayaan_Roy_Eyelashes_5.mat`, `Ayaan_Roy_Eyes_3.mat`, `Ayaan_Roy_Football_shirt_9.mat`, `Ayaan_Roy_Football_shirt_collar_and_cuffs_10.mat`, `Ayaan_Roy_Hair_24.mat`, `Ayaan_Roy_Jersey_number_12.mat`, `Ayaan_Roy_Jersey_number_outline_11.mat`, `Ayaan_Roy_Mouth_1.mat`, `Ayaan_Roy_Skin_0.mat`, `Ayaan_Roy_Skin_details_2.mat`, `Ayaan_Roy_Sneaker_laces_22.mat`, `Ayaan_Roy_Sneaker_leather_19.mat`, `Ayaan_Roy_Sneaker_leather_23.mat`, `Ayaan_Roy_Sneaker_midsole_20.mat`, `Ayaan_Roy_Sneaker_outsole_21.mat`, `Ayaan_Roy_Teeth_6.mat`, `Ayaan_Roy_Tongue_7.mat`, `Ayaan_Roy_Uniform_trousers_8.mat`, `HiddenSlot.mat` |
| `Assets/_Cricket/Prefabs/Players/Kofi_Mensah.prefab` | `Assets/_Cricket/Art/Characters/Players/Kofi_Mensah.fbx` | `Kofi_Mensah_Arm_guards_13.mat`, `Kofi_Mensah_Buzz_cut_19.mat`, `Kofi_Mensah_Eyebrows_4.mat`, `Kofi_Mensah_Eyelashes_5.mat`, `Kofi_Mensah_Eyes_3.mat`, `Kofi_Mensah_Football_shirt_9.mat`, `Kofi_Mensah_Football_shirt_collar_and_cuffs_10.mat`, `Kofi_Mensah_Jersey_number_12.mat`, `Kofi_Mensah_Jersey_number_outline_11.mat`, `Kofi_Mensah_Mouth_1.mat`, `Kofi_Mensah_Skin_0.mat`, `Kofi_Mensah_Skin_details_2.mat`, `Kofi_Mensah_Sneaker_laces_17.mat`, `Kofi_Mensah_Sneaker_leather_14.mat`, `Kofi_Mensah_Sneaker_leather_18.mat`, `Kofi_Mensah_Sneaker_midsole_15.mat`, `Kofi_Mensah_Sneaker_outsole_16.mat`, `Kofi_Mensah_Teeth_6.mat`, `Kofi_Mensah_Tongue_7.mat`, `Kofi_Mensah_Uniform_trousers_8.mat` |
| `Assets/_Cricket/Prefabs/Players/Elias_Okoro.prefab` | `Assets/_Cricket/Art/Characters/Players/Elias_Okoro.fbx` | `Elias_Okoro_Eyebrows_4.mat`, `Elias_Okoro_Eyelashes_5.mat`, `Elias_Okoro_Eyes_3.mat`, `Elias_Okoro_Football_shirt_9.mat`, `Elias_Okoro_Football_shirt_collar_and_cuffs_10.mat`, `Elias_Okoro_Goalkeeper_gloves_latex_13.mat`, `Elias_Okoro_Goalkeeper_gloves_wrist_strap_14.mat`, `Elias_Okoro_Hair_20.mat`, `Elias_Okoro_Jersey_number_12.mat`, `Elias_Okoro_Jersey_number_outline_11.mat`, `Elias_Okoro_Mouth_1.mat`, `Elias_Okoro_Skin_0.mat`, `Elias_Okoro_Skin_details_2.mat`, `Elias_Okoro_Sneaker_laces_18.mat`, `Elias_Okoro_Sneaker_leather_15.mat`, `Elias_Okoro_Sneaker_leather_19.mat`, `Elias_Okoro_Sneaker_midsole_16.mat`, `Elias_Okoro_Sneaker_outsole_17.mat`, `Elias_Okoro_Teeth_6.mat`, `Elias_Okoro_Tongue_7.mat`, `Elias_Okoro_Uniform_trousers_8.mat` |

## 5. Assets Referenced by C# Path (Builder / Runtime Loads)

These assets are loaded by literal file name in C# (Editor builders, runtime `Shader.Find`, `Resources.GetBuiltinResource`). They are not always referenced from YAML, so they are listed separately.

| Asset / resource | Referencing C# files |
|---|---|
| `Assets/CricketArena/Generated/BatGrip.mat` | `CricketArenaVisualUpgrade.cs`, `CricketBatAttacher.cs`, `CricketEquipmentUpgrader.cs`, `CricketGraphicsFoundationBuilder.cs` |
| `Assets/CricketArena/Generated/BatWillow.mat` | `CricketArenaVisualUpgrade.cs`, `CricketBatAttacher.cs`, `CricketEquipmentUpgrader.cs`, `CricketGraphicsFoundationBuilder.cs` |
| `Assets/CricketArena/Generated/Boards.mat` | `CricketArenaVisualUpgrade.cs` |
| `Assets/CricketArena/Generated/BoundaryRope.mat` | `CricketArenaVisualUpgrade.cs`, `CricketGraphicsFoundationBuilder.cs`, `CricketStadiumArchitectureBuilder.cs` |
| `Assets/CricketArena/Generated/Concrete.mat` | `CricketArenaVisualUpgrade.cs`, `CricketGraphicsFoundationBuilder.cs`, `CricketStadiumArchitectureBuilder.cs` |
| `Assets/CricketArena/Generated/CricketBallSeam.asset` | `CricketArenaVisualUpgrade.cs` |
| `Assets/CricketArena/Generated/CricketDaySky.mat` | `CricketArenaVisualUpgrade.cs` |
| `Assets/CricketArena/Generated/CricketEquipmentMeshes.asset` | `CricketEquipmentUpgrader.cs`, `CricketVisualIntegrityEditModeTests.cs` |
| `Assets/CricketArena/Generated/CrowdBlue.mat` | `CricketArenaVisualUpgrade.cs` |
| `Assets/CricketArena/Generated/CrowdRed.mat` | `CricketArenaVisualUpgrade.cs` |
| `Assets/CricketArena/Generated/CrowdWhite.mat` | `CricketArenaVisualUpgrade.cs` |
| `Assets/CricketArena/Generated/CrowdYellow.mat` | `CricketArenaVisualUpgrade.cs` |
| `Assets/CricketArena/Generated/Grass.mat` | `CricketArenaVisualUpgrade.cs`, `CricketGraphicsFoundationBuilder.cs` |
| `Assets/CricketArena/Generated/Grass_Detail.asset` | `CricketArenaVisualUpgrade.cs` |
| `Assets/CricketArena/Generated/Grass_Detail_Normal.asset` | `CricketArenaVisualUpgrade.cs` |
| `Assets/CricketArena/Generated/Materials/CricketAtmosphericSky.mat` | `CricketGraphicsFoundationBuilder.cs` |
| `Assets/CricketArena/Generated/Materials/CricketBallLeather_AAA.mat` | `CricketEquipmentUpgrader.cs` |
| `Assets/CricketArena/Generated/Materials/CricketBallSeam_AAA.mat` | `CricketEquipmentUpgrader.cs` |
| `Assets/CricketArena/Generated/Materials/CushionGold.mat` | `CricketStadiumArchitectureBuilder.cs` |
| `Assets/CricketArena/Generated/Materials/CushionTeal.mat` | `CricketStadiumArchitectureBuilder.cs` |
| `Assets/CricketArena/Generated/Materials/DarkConcrete.mat` | `CricketStadiumArchitectureBuilder.cs` |
| `Assets/CricketArena/Generated/Materials/ExteriorGround.mat` | `CricketStadiumArchitectureBuilder.cs` |
| `Assets/CricketArena/Generated/Materials/FloodlightBeam.mat` | `CricketGraphicsFoundationBuilder.cs`, `CricketStadiumArchitectureBuilder.cs` |
| `Assets/CricketArena/Generated/Materials/FloodlightLampArray.mat` | `CricketStadiumArchitectureBuilder.cs` |
| `Assets/CricketArena/Generated/Materials/InteriorGlow.mat` | `CricketStadiumArchitectureBuilder.cs` |
| `Assets/CricketArena/Generated/Materials/LedPerimeter.mat` | `CricketStadiumArchitectureBuilder.cs` |
| `Assets/CricketArena/Generated/Materials/LedRibbon.mat` | `CricketStadiumArchitectureBuilder.cs` |
| `Assets/CricketArena/Generated/Materials/ParkFoliage.mat` | `CricketStadiumArchitectureBuilder.cs` |
| `Assets/CricketArena/Generated/Materials/PavilionStone.mat` | `CricketStadiumArchitectureBuilder.cs` |
| `Assets/CricketArena/Generated/Materials/PavilionTimber.mat` | `CricketStadiumArchitectureBuilder.cs` |
| `Assets/CricketArena/Generated/Materials/PitchPBR.mat` | `CricketStadiumArchitectureBuilder.cs` |
| `Assets/CricketArena/Generated/Materials/SeatGold.mat` | `CricketStadiumArchitectureBuilder.cs` |
| `Assets/CricketArena/Generated/Materials/SeatSlate.mat` | `CricketStadiumArchitectureBuilder.cs` |
| `Assets/CricketArena/Generated/Materials/SeatTeal.mat` | `CricketStadiumArchitectureBuilder.cs` |
| `Assets/CricketArena/Generated/Materials/SkylineTower.mat` | `CricketStadiumArchitectureBuilder.cs` |
| `Assets/CricketArena/Generated/Materials/TintedGlass.mat` | `CricketStadiumArchitectureBuilder.cs` |
| `Assets/CricketArena/Generated/Materials/TrackAsphalt.mat` | `CricketStadiumArchitectureBuilder.cs` |
| `Assets/CricketArena/Generated/Materials/TurfOutfield.mat` | `CricketStadiumArchitectureBuilder.cs` |
| `Assets/CricketArena/Generated/Materials/WhitePaint.mat` | `CricketStadiumArchitectureBuilder.cs` |
| `Assets/CricketArena/Generated/Metal.mat` | `CricketArenaVisualUpgrade.cs`, `CricketGraphicsFoundationBuilder.cs`, `CricketStadiumArchitectureBuilder.cs` |
| `Assets/CricketArena/Generated/PitchClay.mat` | `CricketArenaVisualUpgrade.cs` |
| `Assets/CricketArena/Generated/Pitch_Worn.asset` | `CricketArenaVisualUpgrade.cs` |
| `Assets/CricketArena/Generated/Pitch_Worn_Normal.asset` | `CricketArenaVisualUpgrade.cs` |
| `Assets/CricketArena/Generated/PlayerAccent.mat` | `CricketArenaVisualUpgrade.cs` |
| `Assets/CricketArena/Generated/PlayerDetail.mat` | `CricketArenaVisualUpgrade.cs` |
| `Assets/CricketArena/Generated/PlayerHelmet.mat` | `CricketArenaVisualUpgrade.cs` |
| `Assets/CricketArena/Generated/PlayerPads.mat` | `CricketArenaVisualUpgrade.cs` |
| `Assets/CricketArena/Generated/PlayerSkin.mat` | `CricketArenaVisualUpgrade.cs` |
| `Assets/CricketArena/Generated/PlayerTrim.mat` | `CricketArenaVisualUpgrade.cs` |
| `Assets/CricketArena/Generated/PlayerWhites.mat` | `CricketArenaVisualUpgrade.cs` |
| `Assets/CricketArena/Generated/RoofMetal.mat` | `CricketArenaVisualUpgrade.cs`, `CricketGraphicsFoundationBuilder.cs`, `CricketStadiumArchitectureBuilder.cs` |
| `Assets/CricketArena/Generated/RoofTruss.mat` | `CricketArenaVisualUpgrade.cs`, `CricketGraphicsFoundationBuilder.cs`, `CricketStadiumArchitectureBuilder.cs` |
| `Assets/CricketArena/Generated/SeamRed.mat` | `CricketArenaVisualUpgrade.cs` |
| `Assets/CricketArena/Generated/Sightscreen.mat` | `CricketGraphicsFoundationBuilder.cs`, `CricketStadiumArchitectureBuilder.cs` |
| `Assets/CricketArena/Generated/StadiumMeshes_CricketPrototypeStadium.asset` | `CricketVisualIntegrityEditModeTests.cs` |
| `Assets/CricketArena/Generated/StadiumRoof.asset` | `CricketArenaVisualUpgrade.cs` |
| `Assets/CricketArena/Generated/Textures/BallLeather_Albedo.png` | `CricketEquipmentUpgrader.cs`, `CricketPbrTextureGenerator.cs` |
| `Assets/CricketArena/Generated/Textures/BallLeather_Normal.png` | `CricketEquipmentUpgrader.cs`, `CricketPbrTextureGenerator.cs` |
| `Assets/CricketArena/Generated/Textures/BatGrip_Albedo.png` | `CricketGraphicsFoundationBuilder.cs`, `CricketPbrTextureGenerator.cs` |
| `Assets/CricketArena/Generated/Textures/BatGrip_Normal.png` | `CricketGraphicsFoundationBuilder.cs`, `CricketPbrTextureGenerator.cs` |
| `Assets/CricketArena/Generated/Textures/BoundaryRope_Albedo.png` | `CricketGraphicsFoundationBuilder.cs`, `CricketPbrTextureGenerator.cs` |
| `Assets/CricketArena/Generated/Textures/BoundaryRope_Normal.png` | `CricketEquipmentUpgrader.cs`, `CricketGraphicsFoundationBuilder.cs`, `CricketPbrTextureGenerator.cs` |
| `Assets/CricketArena/Generated/Textures/EyeIris_Albedo.png` | `CricketCharacterPbrUpgrader.cs`, `CricketVisualIntegrityEditModeTests.cs` |
| `Assets/CricketArena/Generated/Textures/FabricWeave_Normal.png` | `CricketCharacterPbrUpgrader.cs`, `CricketVisualIntegrityEditModeTests.cs` |
| `Assets/CricketArena/Generated/Textures/HelmetShell_Normal.png` | `CricketEquipmentUpgrader.cs`, `CricketPbrTextureGenerator.cs` |
| `Assets/CricketArena/Generated/Textures/SkinDetail_Normal.png` | `CricketCharacterPbrUpgrader.cs`, `CricketPbrTextureGenerator.cs` |
| `Assets/CricketArena/Generated/Textures/SponsorAtlas_Albedo.png` | `CricketPbrTextureGenerator.cs`, `CricketStadiumArchitectureBuilder.cs` |
| `Assets/CricketArena/Generated/Textures/Willow_Albedo.png` | `CricketGraphicsFoundationBuilder.cs`, `CricketPbrTextureGenerator.cs`, `CricketStadiumArchitectureBuilder.cs` |
| `Assets/CricketArena/Generated/Textures/Willow_Normal.png` | `CricketGraphicsFoundationBuilder.cs`, `CricketPbrTextureGenerator.cs`, `CricketStadiumArchitectureBuilder.cs` |
| `Assets/CricketArena/Generated/Textures/WoodStump_Albedo.png` | `CricketGraphicsFoundationBuilder.cs`, `CricketPbrTextureGenerator.cs` |
| `Assets/CricketArena/Generated/Textures/WoodStump_Normal.png` | `CricketGraphicsFoundationBuilder.cs`, `CricketPbrTextureGenerator.cs` |
| `Assets/CricketArena/Generated/Wood.mat` | `CricketArenaVisualUpgrade.cs`, `CricketEquipmentUpgrader.cs`, `CricketGraphicsFoundationBuilder.cs` |
| `Assets/Screenshots/bowler_runup.png` | `CricketPlayModeVerifier.cs` |
| `Assets/Settings/CricketMatchVolume.asset` | `CricketArenaVisualUpgrade.cs`, `CricketGraphicsFoundationBuilder.cs` |
| `Assets/Settings/PC_RPAsset.asset` | `CricketQualityPresetsBuilder.cs` |
| `Assets/Settings/PC_Renderer.asset` | `CricketQualityPresetsBuilder.cs` |
| `Assets/_Cricket/Art/Equipment/BattingGloveFingerPads.asset` | `CricketCharacterEquipmentBuilder.cs`, `CricketEquipmentUpgrader.cs` |
| `Assets/_Cricket/Art/Equipment/BattingGloveFingerPads.mat` | `CricketCharacterEquipmentBuilder.cs`, `CricketEquipmentUpgrader.cs` |
| `Assets/_Cricket/Art/Equipment/BattingGloveFingerSegmentLeft.asset` | `CricketCharacterEquipmentBuilder.cs`, `CricketEquipmentUpgrader.cs` |
| `Assets/_Cricket/Art/Equipment/BattingGloveFingerSegmentRight.asset` | `CricketCharacterEquipmentBuilder.cs`, `CricketEquipmentUpgrader.cs` |
| `Assets/_Cricket/Art/Equipment/BattingGloveRightFingerPads.asset` | `CricketCharacterEquipmentBuilder.cs`, `CricketEquipmentUpgrader.cs` |
| `Assets/_Cricket/Art/Equipment/BattingGloveRightShell.asset` | `CricketCharacterEquipmentBuilder.cs`, `CricketEquipmentUpgrader.cs` |
| `Assets/_Cricket/Art/Equipment/BattingGloveShell.asset` | `CricketCharacterEquipmentBuilder.cs`, `CricketEquipmentUpgrader.cs` |
| `Assets/_Cricket/Art/Equipment/BattingGloveShell.mat` | `CricketCharacterEquipmentBuilder.cs`, `CricketEquipmentUpgrader.cs` |
| `Assets/_Cricket/Art/Equipment/BattingHelmetGrille.asset` | `CricketCharacterEquipmentBuilder.cs`, `CricketEquipmentUpgrader.cs` |
| `Assets/_Cricket/Art/Equipment/BattingHelmetGrille.mat` | `CricketCharacterEquipmentBuilder.cs`, `CricketEquipmentUpgrader.cs` |
| `Assets/_Cricket/Art/Equipment/BattingHelmetPadding.asset` | `CricketCharacterEquipmentBuilder.cs` |
| `Assets/_Cricket/Art/Equipment/BattingHelmetPadding.mat` | `CricketCharacterEquipmentBuilder.cs`, `CricketEquipmentUpgrader.cs` |
| `Assets/_Cricket/Art/Equipment/BattingHelmetShell.asset` | `CricketCharacterEquipmentBuilder.cs` |
| `Assets/_Cricket/Art/Equipment/BattingHelmetShell.mat` | `CricketCharacterEquipmentBuilder.cs`, `CricketEquipmentUpgrader.cs` |
| `Assets/_Cricket/Art/Equipment/BattingPadRibs.asset` | `CricketCharacterEquipmentBuilder.cs`, `CricketEquipmentUpgrader.cs` |
| `Assets/_Cricket/Art/Equipment/BattingPadRibs.mat` | `CricketCharacterEquipmentBuilder.cs`, `CricketEquipmentUpgrader.cs` |
| `Assets/_Cricket/Art/Equipment/BattingPadShell.asset` | `CricketCharacterEquipmentBuilder.cs` |
| `Assets/_Cricket/Art/Equipment/BattingPadShell.mat` | `CricketCharacterEquipmentBuilder.cs`, `CricketEquipmentUpgrader.cs` |
| `Assets/_Cricket/Art/Equipment/BattingPadStraps.asset` | `CricketCharacterEquipmentBuilder.cs`, `CricketEquipmentUpgrader.cs` |
| `Assets/_Cricket/Art/Equipment/BattingPadStraps.mat` | `CricketCharacterEquipmentBuilder.cs`, `CricketEquipmentUpgrader.cs` |
| `Assets/_Cricket/Art/Equipment/CricketBallSeam_AAA.asset` | `CricketEquipmentUpgrader.cs` |
| `Assets/_Cricket/Art/Equipment/CricketBallSphere_AAA.asset` | `CricketEquipmentUpgrader.cs` |
| `Assets/_Cricket/Config/Players/Ayaan_Roy.asset` | `CricketCharacterPbrUpgrader.cs` |
| `Assets/_Cricket/Config/Players/Elias_Okoro.asset` | `CricketStadiumMatchController.cs` |
| `Assets/_Cricket/Config/Players/Kofi_Mensah.asset` | `CricketStadiumMatchController.cs` |
| `Assets/_Cricket/Config/Players/Mateo_Silva.asset` | `CricketStadiumMatchController.cs` |
| `Assets/_Cricket/Config/Players/Ravi_Sen.asset` | `CricketStadiumMatchController.cs` |
| `Assets/_Cricket/Config/Players/Tomas_Vale.asset` | `CricketCharacterPbrUpgrader.cs`, `CricketStadiumMatchController.cs` |
| `Assets/_Cricket/CricketAnimation/Materials/Grass.mat` | `CricketArenaVisualUpgrade.cs`, `CricketGraphicsFoundationBuilder.cs` |
| `Assets/_Cricket/CricketAnimation/Materials/PlayerSkin.mat` | `CricketArenaVisualUpgrade.cs` |
| `Assets/_Cricket/CricketAnimation/ScriptableObjects/CricketAnimationConfig.asset` | `CricketAnimationBuilder.cs`, `CricketAnimationRetargeter.cs`, `CricketAnimationSetup.cs` |
| `Assets/_Cricket/Materials/Grass.mat` | `CricketArenaVisualUpgrade.cs`, `CricketGraphicsFoundationBuilder.cs` |
| `Assets/_Cricket/Prefabs/Players/Materials/HiddenSlot.mat` | `CricketCharacterPbrUpgrader.cs` |

Additional runtime lookups not tied to a single asset path: `Shader.Find("Cricket/AtmosphericSky")`, `Cricket/VolumetricLightBeam`, `Cricket/CrowdInstanced`, `Cricket/GrassBlade`, `Cricket/LedBoard`, `Cricket/CharacterSkin`, `Cricket/CharacterEye`, `Cricket/CharacterCloth`, `Cricket/ArmSleeve`, `Cricket/SlotHide`, `Cricket/PitchSurface`, `Cricket/TurfOutfield`, `Universal Render Pipeline/Lit`, `Universal Render Pipeline/Particles/Unlit`, `Universal Render Pipeline/Unlit`, `Unlit/Color`, `Sprites/Default`, `Skybox/Procedural`.

## 6. Unreferenced Material Assets (96 of 219)

A material is listed here when no `.unity`, `.prefab` or YAML `.asset` contains its GUID. Some are still referenced from C# builder scripts by path and are therefore not necessarily dead (for example `BatWillow.mat`/`BatGrip.mat` used by `CricketBatAttacher`, `SeamRed.mat` in the VisualUpgrade ball pass, `WhitePaint.mat` in the architecture builder); the reason column notes this.

| Material | Folder | Colours | Why unreferenced / note |
|---|---|---|---|
| `Assets/CricketAnimation/Materials/Mat_Ball_Red.mat` | `CricketAnimation/Materials` | `#FFFFFF` | Legacy flat pack material (prefab pack uses `_Cricket/CricketAnimation/Materials/*` or textures); not referenced |
| `Assets/CricketAnimation/Materials/Mat_Ball_Tennis.mat` | `CricketAnimation/Materials` | `#FFFFFF` | Legacy flat pack material (prefab pack uses `_Cricket/CricketAnimation/Materials/*` or textures); not referenced |
| `Assets/CricketAnimation/Materials/Mat_Ball_White.mat` | `CricketAnimation/Materials` | `#FFFFFF` | Legacy flat pack material (prefab pack uses `_Cricket/CricketAnimation/Materials/*` or textures); not referenced |
| `Assets/CricketAnimation/Materials/Mat_CricketBat.mat` | `CricketAnimation/Materials` | `#FFFFFF` | Legacy flat pack material (prefab pack uses `_Cricket/CricketAnimation/Materials/*` or textures); not referenced |
| `Assets/CricketAnimation/Materials/Mat_Kit_TeamBlue.mat` | `CricketAnimation/Materials` | `#FFFFFF` | Legacy flat pack material (prefab pack uses `_Cricket/CricketAnimation/Materials/*` or textures); not referenced |
| `Assets/CricketAnimation/Materials/Mat_Kit_TeamGreen.mat` | `CricketAnimation/Materials` | `#FFFFFF` | Legacy flat pack material (prefab pack uses `_Cricket/CricketAnimation/Materials/*` or textures); not referenced |
| `Assets/CricketAnimation/Materials/Mat_Kit_TestWhite.mat` | `CricketAnimation/Materials` | `#F5F2EB` | Legacy flat pack material (prefab pack uses `_Cricket/CricketAnimation/Materials/*` or textures); not referenced |
| `Assets/CricketAnimation/Materials/Mat_Kit_Umpire.mat` | `CricketAnimation/Materials` | `#FFFFFF` | Legacy flat pack material (prefab pack uses `_Cricket/CricketAnimation/Materials/*` or textures); not referenced |
| `Assets/CricketAnimation/Materials/Mat_Outfield_Grass.mat` | `CricketAnimation/Materials` | `#FFFFFF` | Legacy flat pack material (prefab pack uses `_Cricket/CricketAnimation/Materials/*` or textures); not referenced |
| `Assets/CricketAnimation/Materials/Mat_Pitch_Clay.mat` | `CricketAnimation/Materials` | `#FFFFFF` | Legacy flat pack material (prefab pack uses `_Cricket/CricketAnimation/Materials/*` or textures); not referenced |
| `Assets/CricketAnimation/Materials/Mat_ProtectiveGear.mat` | `CricketAnimation/Materials` | `#F2F2F0` | Legacy flat pack material (prefab pack uses `_Cricket/CricketAnimation/Materials/*` or textures); not referenced |
| `Assets/CricketAnimation/Materials/Mat_Stumps_Wood.mat` | `CricketAnimation/Materials` | `#F2E0B8` | Legacy flat pack material (prefab pack uses `_Cricket/CricketAnimation/Materials/*` or textures); not referenced |
| `Assets/CricketArena/Generated/BatGrip.mat` | `CricketArena/Generated` | `#FFFFFF` | Builder-created material loaded by C# path (BatWillow / BatGrip / SeamRed / Grass / CricketDaySky) or superseded Phase-1 asset (PitchClay / Lamp) |
| `Assets/CricketArena/Generated/BatWillow.mat` | `CricketArena/Generated` | `#F0E8DB` | Builder-created material loaded by C# path (BatWillow / BatGrip / SeamRed / Grass / CricketDaySky) or superseded Phase-1 asset (PitchClay / Lamp) |
| `Assets/CricketArena/Generated/CricketDaySky.mat` | `CricketArena/Generated` | — | Builder-created material loaded by C# path (BatWillow / BatGrip / SeamRed / Grass / CricketDaySky) or superseded Phase-1 asset (PitchClay / Lamp) |
| `Assets/CricketArena/Generated/Grass.mat` | `CricketArena/Generated` | `#D1DBCC` | Builder-created material loaded by C# path (BatWillow / BatGrip / SeamRed / Grass / CricketDaySky) or superseded Phase-1 asset (PitchClay / Lamp) |
| `Assets/CricketArena/Generated/Lamp.mat` | `CricketArena/Generated` | `#FFFFFF` | Builder-created material loaded by C# path (BatWillow / BatGrip / SeamRed / Grass / CricketDaySky) or superseded Phase-1 asset (PitchClay / Lamp) |
| `Assets/CricketArena/Generated/Materials/WhitePaint.mat` | `CricketArena/Generated/Materials` | `#EBEDEB` | Builder-created material referenced by C# path (`WhitePaint.mat` in architecture builder) or replaced; no serialized renderer uses it |
| `Assets/CricketArena/Generated/PitchClay.mat` | `CricketArena/Generated` | `#FFFFFF` | Builder-created material loaded by C# path (BatWillow / BatGrip / SeamRed / Grass / CricketDaySky) or superseded Phase-1 asset (PitchClay / Lamp) |
| `Assets/CricketArena/Generated/SeamRed.mat` | `CricketArena/Generated` | `#7A090B` | Builder-created material loaded by C# path (BatWillow / BatGrip / SeamRed / Grass / CricketDaySky) or superseded Phase-1 asset (PitchClay / Lamp) |
| `Assets/_Cricket/CricketAnimation/Materials/Crease.mat` | `_Cricket/CricketAnimation/Materials` | `#EBEBD9` | Legacy flat material referenced only by C# `CricketAnimationBuilder` |
| `Assets/_Cricket/CricketAnimation/Materials/Glove.mat` | `_Cricket/CricketAnimation/Materials` | `#D9D9D9` | Legacy flat material referenced only by C# `CricketAnimationBuilder` |
| `Assets/_Cricket/CricketAnimation/Materials/Grass.mat` | `_Cricket/CricketAnimation/Materials` | `#21592B` | Legacy flat material referenced only by C# `CricketAnimationBuilder` |
| `Assets/_Cricket/CricketAnimation/Materials/Jersey.mat` | `_Cricket/CricketAnimation/Materials` | `#3366BF` | Legacy flat material referenced only by C# `CricketAnimationBuilder` |
| `Assets/_Cricket/CricketAnimation/Materials/Pad.mat` | `_Cricket/CricketAnimation/Materials` | `#E6E6E6` | Legacy flat material referenced only by C# `CricketAnimationBuilder` |
| `Assets/_Cricket/CricketAnimation/Materials/Pitch.mat` | `_Cricket/CricketAnimation/Materials` | `#997347` | Legacy flat material referenced only by C# `CricketAnimationBuilder` |
| `Assets/_Cricket/CricketAnimation/Materials/PlayerSkin.mat` | `_Cricket/CricketAnimation/Materials` | `#996B52` | Legacy flat material referenced only by C# `CricketAnimationBuilder` |
| `Assets/_Cricket/CricketAnimation/Materials/Shoe.mat` | `_Cricket/CricketAnimation/Materials` | `#1A1A1A` | Legacy flat material referenced only by C# `CricketAnimationBuilder` |
| `Assets/_Cricket/CricketAnimation/Materials/UmpireCoat.mat` | `_Cricket/CricketAnimation/Materials` | `#262633` | Legacy flat material referenced only by C# `CricketAnimationBuilder` |
| `Assets/_Cricket/Materials/Ball.mat` | `_Cricket/Materials` | `#B80F0A` | Graybox prototype material (prototype scene does not render a ball mesh with it) |
| `Assets/_Cricket/Prefabs/Players/Materials/Ayaan_Roy_Ayaan_Roy_Eyebrows_4_4.mat` | `_Cricket/Prefabs/Players/Materials` | `#140F0D` | Stale FBX double-suffix re-import or unused HiddenSlot material |
| `Assets/_Cricket/Prefabs/Players/Materials/Ayaan_Roy_Ayaan_Roy_Eyelashes_5_5.mat` | `_Cricket/Prefabs/Players/Materials` | `#140F0D` | Stale FBX double-suffix re-import or unused HiddenSlot material |
| `Assets/_Cricket/Prefabs/Players/Materials/Ayaan_Roy_Ayaan_Roy_Eyes_3_3.mat` | `_Cricket/Prefabs/Players/Materials` | `#FFFFFF` | Stale FBX double-suffix re-import or unused HiddenSlot material |
| `Assets/_Cricket/Prefabs/Players/Materials/Ayaan_Roy_Ayaan_Roy_Football_shirt_9_9.mat` | `_Cricket/Prefabs/Players/Materials` | `#146169` | Stale FBX double-suffix re-import or unused HiddenSlot material |
| `Assets/_Cricket/Prefabs/Players/Materials/Ayaan_Roy_Ayaan_Roy_Football_shirt_collar_and_cuffs_10_10.mat` | `_Cricket/Prefabs/Players/Materials` | `#0F474F` | Stale FBX double-suffix re-import or unused HiddenSlot material |
| `Assets/_Cricket/Prefabs/Players/Materials/Ayaan_Roy_Ayaan_Roy_Hair_24_24.mat` | `_Cricket/Prefabs/Players/Materials` | `#140F0D` | Stale FBX double-suffix re-import or unused HiddenSlot material |
| `Assets/_Cricket/Prefabs/Players/Materials/Ayaan_Roy_Ayaan_Roy_Jersey_number_12_12.mat` | `_Cricket/Prefabs/Players/Materials` | `#FFFFFF` | Stale FBX double-suffix re-import or unused HiddenSlot material |
| `Assets/_Cricket/Prefabs/Players/Materials/Ayaan_Roy_Ayaan_Roy_Jersey_number_outline_11_11.mat` | `_Cricket/Prefabs/Players/Materials` | `#FFFFFF` | Stale FBX double-suffix re-import or unused HiddenSlot material |
| `Assets/_Cricket/Prefabs/Players/Materials/Ayaan_Roy_Ayaan_Roy_Mouth_1_1.mat` | `_Cricket/Prefabs/Players/Materials` | `#52211F` | Stale FBX double-suffix re-import or unused HiddenSlot material |
| `Assets/_Cricket/Prefabs/Players/Materials/Ayaan_Roy_Ayaan_Roy_Skin_0_0.mat` | `_Cricket/Prefabs/Players/Materials` | `#FFFFFF` | Stale FBX double-suffix re-import or unused HiddenSlot material |
| `Assets/_Cricket/Prefabs/Players/Materials/Ayaan_Roy_Ayaan_Roy_Skin_details_2_2.mat` | `_Cricket/Prefabs/Players/Materials` | `#FFFFFF` | Stale FBX double-suffix re-import or unused HiddenSlot material |
| `Assets/_Cricket/Prefabs/Players/Materials/Ayaan_Roy_Ayaan_Roy_Sneaker_laces_22_22.mat` | `_Cricket/Prefabs/Players/Materials` | `#E0B847` | Stale FBX double-suffix re-import or unused HiddenSlot material |
| `Assets/_Cricket/Prefabs/Players/Materials/Ayaan_Roy_Ayaan_Roy_Sneaker_leather_19_19.mat` | `_Cricket/Prefabs/Players/Materials` | `#1A3338` | Stale FBX double-suffix re-import or unused HiddenSlot material |
| `Assets/_Cricket/Prefabs/Players/Materials/Ayaan_Roy_Ayaan_Roy_Sneaker_leather_23_23.mat` | `_Cricket/Prefabs/Players/Materials` | `#1A3338` | Stale FBX double-suffix re-import or unused HiddenSlot material |
| `Assets/_Cricket/Prefabs/Players/Materials/Ayaan_Roy_Ayaan_Roy_Sneaker_midsole_20_20.mat` | `_Cricket/Prefabs/Players/Materials` | `#D6D6D1` | Stale FBX double-suffix re-import or unused HiddenSlot material |
| `Assets/_Cricket/Prefabs/Players/Materials/Ayaan_Roy_Ayaan_Roy_Sneaker_outsole_21_21.mat` | `_Cricket/Prefabs/Players/Materials` | `#1F2126` | Stale FBX double-suffix re-import or unused HiddenSlot material |
| `Assets/_Cricket/Prefabs/Players/Materials/Ayaan_Roy_Ayaan_Roy_Teeth_6_6.mat` | `_Cricket/Prefabs/Players/Materials` | `#756E61` | Stale FBX double-suffix re-import or unused HiddenSlot material |
| `Assets/_Cricket/Prefabs/Players/Materials/Ayaan_Roy_Ayaan_Roy_Tongue_7_7.mat` | `_Cricket/Prefabs/Players/Materials` | `#52211F` | Stale FBX double-suffix re-import or unused HiddenSlot material |
| `Assets/_Cricket/Prefabs/Players/Materials/Ayaan_Roy_Ayaan_Roy_Uniform_trousers_8_8.mat` | `_Cricket/Prefabs/Players/Materials` | `#1F3033` | Stale FBX double-suffix re-import or unused HiddenSlot material |
| `Assets/_Cricket/Prefabs/Players/Materials/Ayaan_Roy_HiddenSlot_13.mat` | `_Cricket/Prefabs/Players/Materials` | `#FFFFFF` | Stale FBX double-suffix re-import or unused HiddenSlot material |
| `Assets/_Cricket/Prefabs/Players/Materials/Ayaan_Roy_HiddenSlot_14.mat` | `_Cricket/Prefabs/Players/Materials` | `#FFFFFF` | Stale FBX double-suffix re-import or unused HiddenSlot material |
| `Assets/_Cricket/Prefabs/Players/Materials/Ayaan_Roy_HiddenSlot_15.mat` | `_Cricket/Prefabs/Players/Materials` | `#FFFFFF` | Stale FBX double-suffix re-import or unused HiddenSlot material |
| `Assets/_Cricket/Prefabs/Players/Materials/Ayaan_Roy_HiddenSlot_16.mat` | `_Cricket/Prefabs/Players/Materials` | `#FFFFFF` | Stale FBX double-suffix re-import or unused HiddenSlot material |
| `Assets/_Cricket/Prefabs/Players/Materials/Ayaan_Roy_HiddenSlot_17.mat` | `_Cricket/Prefabs/Players/Materials` | `#FFFFFF` | Stale FBX double-suffix re-import or unused HiddenSlot material |
| `Assets/_Cricket/Prefabs/Players/Materials/Ayaan_Roy_HiddenSlot_18.mat` | `_Cricket/Prefabs/Players/Materials` | `#FFFFFF` | Stale FBX double-suffix re-import or unused HiddenSlot material |
| `Assets/_Cricket/Prefabs/Players/Materials/Elias_Okoro_Elias_Okoro_Eyebrows_4_4.mat` | `_Cricket/Prefabs/Players/Materials` | `#140F0D` | Stale FBX double-suffix re-import or unused HiddenSlot material |
| `Assets/_Cricket/Prefabs/Players/Materials/Elias_Okoro_Elias_Okoro_Eyelashes_5_5.mat` | `_Cricket/Prefabs/Players/Materials` | `#140F0D` | Stale FBX double-suffix re-import or unused HiddenSlot material |
| `Assets/_Cricket/Prefabs/Players/Materials/Elias_Okoro_Elias_Okoro_Eyes_3_3.mat` | `_Cricket/Prefabs/Players/Materials` | `#FFFFFF` | Stale FBX double-suffix re-import or unused HiddenSlot material |
| `Assets/_Cricket/Prefabs/Players/Materials/Elias_Okoro_Elias_Okoro_Football_shirt_9_9.mat` | `_Cricket/Prefabs/Players/Materials` | `#146169` | Stale FBX double-suffix re-import or unused HiddenSlot material |
| `Assets/_Cricket/Prefabs/Players/Materials/Elias_Okoro_Elias_Okoro_Football_shirt_collar_and_cuffs_10_10.mat` | `_Cricket/Prefabs/Players/Materials` | `#0F474F` | Stale FBX double-suffix re-import or unused HiddenSlot material |
| `Assets/_Cricket/Prefabs/Players/Materials/Elias_Okoro_Elias_Okoro_Goalkeeper_gloves_latex_13_13.mat` | `_Cricket/Prefabs/Players/Materials` | `#FFFFFF` | Stale FBX double-suffix re-import or unused HiddenSlot material |
| `Assets/_Cricket/Prefabs/Players/Materials/Elias_Okoro_Elias_Okoro_Goalkeeper_gloves_wrist_strap_14_14.mat` | `_Cricket/Prefabs/Players/Materials` | `#FFFFFF` | Stale FBX double-suffix re-import or unused HiddenSlot material |
| `Assets/_Cricket/Prefabs/Players/Materials/Elias_Okoro_Elias_Okoro_Hair_20_20.mat` | `_Cricket/Prefabs/Players/Materials` | `#140F0D` | Stale FBX double-suffix re-import or unused HiddenSlot material |
| `Assets/_Cricket/Prefabs/Players/Materials/Elias_Okoro_Elias_Okoro_Jersey_number_12_12.mat` | `_Cricket/Prefabs/Players/Materials` | `#FFFFFF` | Stale FBX double-suffix re-import or unused HiddenSlot material |
| `Assets/_Cricket/Prefabs/Players/Materials/Elias_Okoro_Elias_Okoro_Jersey_number_outline_11_11.mat` | `_Cricket/Prefabs/Players/Materials` | `#FFFFFF` | Stale FBX double-suffix re-import or unused HiddenSlot material |
| `Assets/_Cricket/Prefabs/Players/Materials/Elias_Okoro_Elias_Okoro_Mouth_1_1.mat` | `_Cricket/Prefabs/Players/Materials` | `#52211F` | Stale FBX double-suffix re-import or unused HiddenSlot material |
| `Assets/_Cricket/Prefabs/Players/Materials/Elias_Okoro_Elias_Okoro_Skin_0_0.mat` | `_Cricket/Prefabs/Players/Materials` | `#FFFFFF` | Stale FBX double-suffix re-import or unused HiddenSlot material |
| `Assets/_Cricket/Prefabs/Players/Materials/Elias_Okoro_Elias_Okoro_Skin_details_2_2.mat` | `_Cricket/Prefabs/Players/Materials` | `#FFFFFF` | Stale FBX double-suffix re-import or unused HiddenSlot material |
| `Assets/_Cricket/Prefabs/Players/Materials/Elias_Okoro_Elias_Okoro_Sneaker_laces_18_18.mat` | `_Cricket/Prefabs/Players/Materials` | `#E0B847` | Stale FBX double-suffix re-import or unused HiddenSlot material |
| `Assets/_Cricket/Prefabs/Players/Materials/Elias_Okoro_Elias_Okoro_Sneaker_leather_15_15.mat` | `_Cricket/Prefabs/Players/Materials` | `#1A3338` | Stale FBX double-suffix re-import or unused HiddenSlot material |
| `Assets/_Cricket/Prefabs/Players/Materials/Elias_Okoro_Elias_Okoro_Sneaker_leather_19_19.mat` | `_Cricket/Prefabs/Players/Materials` | `#1A3338` | Stale FBX double-suffix re-import or unused HiddenSlot material |
| `Assets/_Cricket/Prefabs/Players/Materials/Elias_Okoro_Elias_Okoro_Sneaker_midsole_16_16.mat` | `_Cricket/Prefabs/Players/Materials` | `#D6D6D1` | Stale FBX double-suffix re-import or unused HiddenSlot material |
| `Assets/_Cricket/Prefabs/Players/Materials/Elias_Okoro_Elias_Okoro_Sneaker_outsole_17_17.mat` | `_Cricket/Prefabs/Players/Materials` | `#1F2126` | Stale FBX double-suffix re-import or unused HiddenSlot material |
| `Assets/_Cricket/Prefabs/Players/Materials/Elias_Okoro_Elias_Okoro_Teeth_6_6.mat` | `_Cricket/Prefabs/Players/Materials` | `#756E61` | Stale FBX double-suffix re-import or unused HiddenSlot material |
| `Assets/_Cricket/Prefabs/Players/Materials/Elias_Okoro_Elias_Okoro_Tongue_7_7.mat` | `_Cricket/Prefabs/Players/Materials` | `#52211F` | Stale FBX double-suffix re-import or unused HiddenSlot material |
| `Assets/_Cricket/Prefabs/Players/Materials/Elias_Okoro_Elias_Okoro_Uniform_trousers_8_8.mat` | `_Cricket/Prefabs/Players/Materials` | `#1F3033` | Stale FBX double-suffix re-import or unused HiddenSlot material |
| `Assets/_Cricket/Prefabs/Players/Materials/Kofi_Mensah_HiddenSlot_13.mat` | `_Cricket/Prefabs/Players/Materials` | `#FFFFFF` | Stale FBX double-suffix re-import or unused HiddenSlot material |
| `Assets/_Cricket/Prefabs/Players/Materials/Kofi_Mensah_Kofi_Mensah_Buzz_cut_19_19.mat` | `_Cricket/Prefabs/Players/Materials` | `#140F0D` | Stale FBX double-suffix re-import or unused HiddenSlot material |
| `Assets/_Cricket/Prefabs/Players/Materials/Kofi_Mensah_Kofi_Mensah_Eyebrows_4_4.mat` | `_Cricket/Prefabs/Players/Materials` | `#140F0D` | Stale FBX double-suffix re-import or unused HiddenSlot material |
| `Assets/_Cricket/Prefabs/Players/Materials/Kofi_Mensah_Kofi_Mensah_Eyelashes_5_5.mat` | `_Cricket/Prefabs/Players/Materials` | `#140F0D` | Stale FBX double-suffix re-import or unused HiddenSlot material |
| `Assets/_Cricket/Prefabs/Players/Materials/Kofi_Mensah_Kofi_Mensah_Eyes_3_3.mat` | `_Cricket/Prefabs/Players/Materials` | `#FFFFFF` | Stale FBX double-suffix re-import or unused HiddenSlot material |
| `Assets/_Cricket/Prefabs/Players/Materials/Kofi_Mensah_Kofi_Mensah_Football_shirt_9_9.mat` | `_Cricket/Prefabs/Players/Materials` | `#802630` | Stale FBX double-suffix re-import or unused HiddenSlot material |
| `Assets/_Cricket/Prefabs/Players/Materials/Kofi_Mensah_Kofi_Mensah_Football_shirt_collar_and_cuffs_10_10.mat` | `_Cricket/Prefabs/Players/Materials` | `#5C1F26` | Stale FBX double-suffix re-import or unused HiddenSlot material |
| `Assets/_Cricket/Prefabs/Players/Materials/Kofi_Mensah_Kofi_Mensah_Jersey_number_12_12.mat` | `_Cricket/Prefabs/Players/Materials` | `#FFFFFF` | Stale FBX double-suffix re-import or unused HiddenSlot material |
| `Assets/_Cricket/Prefabs/Players/Materials/Kofi_Mensah_Kofi_Mensah_Jersey_number_outline_11_11.mat` | `_Cricket/Prefabs/Players/Materials` | `#FFFFFF` | Stale FBX double-suffix re-import or unused HiddenSlot material |
| `Assets/_Cricket/Prefabs/Players/Materials/Kofi_Mensah_Kofi_Mensah_Mouth_1_1.mat` | `_Cricket/Prefabs/Players/Materials` | `#52211F` | Stale FBX double-suffix re-import or unused HiddenSlot material |
| `Assets/_Cricket/Prefabs/Players/Materials/Kofi_Mensah_Kofi_Mensah_Skin_0_0.mat` | `_Cricket/Prefabs/Players/Materials` | `#FFFFFF` | Stale FBX double-suffix re-import or unused HiddenSlot material |
| `Assets/_Cricket/Prefabs/Players/Materials/Kofi_Mensah_Kofi_Mensah_Skin_details_2_2.mat` | `_Cricket/Prefabs/Players/Materials` | `#FFFFFF` | Stale FBX double-suffix re-import or unused HiddenSlot material |
| `Assets/_Cricket/Prefabs/Players/Materials/Kofi_Mensah_Kofi_Mensah_Sneaker_laces_17_17.mat` | `_Cricket/Prefabs/Players/Materials` | `#E0B847` | Stale FBX double-suffix re-import or unused HiddenSlot material |
| `Assets/_Cricket/Prefabs/Players/Materials/Kofi_Mensah_Kofi_Mensah_Sneaker_leather_14_14.mat` | `_Cricket/Prefabs/Players/Materials` | `#2E262B` | Stale FBX double-suffix re-import or unused HiddenSlot material |
| `Assets/_Cricket/Prefabs/Players/Materials/Kofi_Mensah_Kofi_Mensah_Sneaker_leather_18_18.mat` | `_Cricket/Prefabs/Players/Materials` | `#2E262B` | Stale FBX double-suffix re-import or unused HiddenSlot material |
| `Assets/_Cricket/Prefabs/Players/Materials/Kofi_Mensah_Kofi_Mensah_Sneaker_midsole_15_15.mat` | `_Cricket/Prefabs/Players/Materials` | `#D6D6D1` | Stale FBX double-suffix re-import or unused HiddenSlot material |
| `Assets/_Cricket/Prefabs/Players/Materials/Kofi_Mensah_Kofi_Mensah_Sneaker_outsole_16_16.mat` | `_Cricket/Prefabs/Players/Materials` | `#1F2126` | Stale FBX double-suffix re-import or unused HiddenSlot material |
| `Assets/_Cricket/Prefabs/Players/Materials/Kofi_Mensah_Kofi_Mensah_Teeth_6_6.mat` | `_Cricket/Prefabs/Players/Materials` | `#756E61` | Stale FBX double-suffix re-import or unused HiddenSlot material |
| `Assets/_Cricket/Prefabs/Players/Materials/Kofi_Mensah_Kofi_Mensah_Tongue_7_7.mat` | `_Cricket/Prefabs/Players/Materials` | `#52211F` | Stale FBX double-suffix re-import or unused HiddenSlot material |
| `Assets/_Cricket/Prefabs/Players/Materials/Kofi_Mensah_Kofi_Mensah_Uniform_trousers_8_8.mat` | `_Cricket/Prefabs/Players/Materials` | `#2E2B33` | Stale FBX double-suffix re-import or unused HiddenSlot material |

## 7. Colour-Relevant Assets Outside the Active Scene

| Asset group | Files | Status | Note |
|---|---|---|---|
| `Assets/CricketAnimation/Textures/*` + `Assets/CricketAnimation/Materials/*` | 11 PNG + 12 MAT | Asset pack (not in active scene) | Legacy animation pack referenced by `CricketAnimation` prefabs/demo only. |
| `Assets/_Cricket/CricketAnimation/Materials/*` | 14 MAT | Mostly unreferenced | 4 materials referenced by legacy prefabs (`RedCricketBall`, `TennisCricketBall`, `WhiteCricketBall`, `CricketBat`, `Wicket`). |
| `Assets/_Cricket/Materials/*` | 8 files (6 MAT + 2 physics) | Prototype / fallback | `PlayerBlue.mat` still attached to hidden legacy placeholder renderers in the main scene; `Crease`, `Grass`, `Pitch`, `BatWood` only in `CricketPrototype.unity`. |
| `Assets/Settings/SampleSceneProfile.asset`, `DefaultVolumeProfile.asset` | 2 asset files | Template | URP template / default profiles, not used by the match's Volume. |
| Root `Assets/*.glb` | 9 GLB | Unreferenced | glTFast exports/snapshots sitting in `Assets/` root; no YAML or script references their GUIDs. |
| `Assets/Screenshots/**` | 29 PNG | Reference only | Verification frames, not referenced by any scene/script (count may grow while the live Editor captures more). |
