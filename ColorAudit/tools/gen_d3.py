import os, sys, json
from collections import defaultdict, Counter
sys.path.insert(0, os.path.dirname(__file__))
from gen_common import *

CS_SUMMARY = {
 "Assets/CricketArena/Editor/CricketArenaVisualUpgrade.cs": "Visual-upgrade pass (surface/boards/rope seeds, overwritten crowd & player material seeds, roof seeds, old post-process/environment/sky/sun values). Mostly superseded by later passes; seeds of superseded textures remain in source only.",
 "Assets/CricketArena/Editor/CricketBatAttacher.cs": "Fallback colours for the bat willow & grip materials when the BatWillow/BatGrip material assets are missing.",
 "Assets/CricketArena/Editor/CricketCharacterCatalogBuilder.cs": "Authoritative reference hex list for MeridianUniform/RedcliffUniform (7 colours each) and the 8 player profiles (skin + hair/facial hair). Matches the serialized .asset files.",
 "Assets/CricketArena/Editor/CricketCharacterEquipmentBuilder.cs": "Initial protective-gear material colours created when building humanoid equipment (helmet shell/grille/padding, pads, straps, gloves) – later overwritten by CricketEquipmentUpgrader.",
 "Assets/CricketArena/Editor/CricketCharacterPbrUpgrader.cs": "Final character character-material colours (skin, eyes, hair, mouth, teeth, shirts, collars, trousers, sleeves, numbers, sneakers, goalkeeper gloves) + eye-atlas generator seeds.",
 "Assets/CricketArena/Editor/CricketEquipmentUpgrader.cs": "Final protective gear PBR tints (8 materials) and active match ball leather (#941613) + seam (#E0D9C2) material colours.",
 "Assets/CricketArena/Editor/CricketGraphicsFoundationBuilder.cs": "Phase-2 material tints applied over PBR textures (concrete, metal, roof, truss, wood, rope, willow, grip), sightscreen, floodlight beam, split-toning colours.",
 "Assets/CricketArena/Editor/CricketPbrTextureGenerator.cs": "Every procedural PBR albedo seed: turf, pitch, willow, bat grip, ball leather, concrete, steel, roof cladding, leather pads, boundary rope, stump wood, sponsor LED atlas.",
 "Assets/CricketArena/Editor/CricketStadiumArchitectureBuilder.cs": "Phase-3 stadium materials (turf/pitch/led/seats/architecture/glass/interior glow/cushions) and light colours for floodlight spots, roof pods, concourse points.",
 "Assets/CricketArena/Editor/StadiumMaterials.cs": "Phase-1 stadium material & texture palette (grass/pitch stripes, paint, wood, rope, concrete, boards, sightscreen, metal, lamp, 8-colour crowd). Mostly superseded, still the origin of texture seeds and some values.",
 "Assets/CricketArena/Scripts/Stadium/PitchAnchors.cs": "Editor Gizmos colours for pitch anchors (not rendered).",
 "Assets/CricketArena/Scripts/Stadium/StadiumLighting.cs": "Fallback day/night lighting colours used only when CricketAtmosphereController is absent.",
 "Assets/CricketArena/Scripts/Visuals/CricketAtmosphereController.cs": "Complete dynamic environment: 6 weather presets × 13 colour fields, lamp emission lerp, volumetric beam colour, global wetness/night/wind shader floats.",
 "Assets/CricketArena/Scripts/Visuals/CricketBallVisual.cs": "Runtime ball variants: RedTest (default), WhiteOdi, PinkDayNight – leather & seam colours plus smoothness.",
 "Assets/CricketArena/Scripts/Visuals/CricketLiveScoreboardDisplay.cs": "512×256 jumbo LED scoreboard pixel palette (Color32) and 4 event-banner flash colours.",
 "Assets/CricketArena/Scripts/Visuals/CricketQualityManager.cs": "White text colour for the transient quality toast.",
 "Assets/CricketArena/Scripts/Visuals/CricketVfxManager.cs": "Particle start colours (pitch bounce dust, bat impact chalk, stump dust, ambient motes, rain streaks), rain material tint, soft puff texture.",
 "Assets/CricketArena/Scripts/Visuals/StadiumCrowdRenderer.cs": "Runtime instanced spectator palette (10 shirts, 5 skins, 4 trousers), 0.85–1.15 brightness jitter and vertex-colour channel masks.",
 "Assets/CricketArena/Scripts/Visuals/StadiumLedBoardController.cs": "Perimeter/ribbon LED event flash colours (wicket, six, four) and default flash colour.",
 "Assets/_Cricket/CricketAnimation/Editor/CricketAnimationBuilder.cs": "Legacy animation-pack flat material palette (grass, pitch, crease, balls, bat, stumps, jersey, skin, pads, gloves, shoes, umpire coat). Unused by active scene.",
 "Assets/_Cricket/Editor/CricketPrototypeBuilder.cs": "Graybox prototype material colours and flat ambient light.",
 "Assets/_Cricket/Scripts/CricketPrototypeGame.cs": "IMGUI swing cue green (component disabled at runtime in the stadium scene).",
 "Assets/_Cricket/Scripts/Gameplay/Animation/CricketAnimationIK.cs": "Editor Gizmos colours (not rendered).",
 "Assets/_Cricket/Scripts/Gameplay/Bowling/BowlerInputController.cs": "Orange pitch aim reticle material tint (runtime URP/Unlit).",
 "Assets/_Cricket/Scripts/Gameplay/Fielding/FieldingManager.cs": "Fallback burnt-orange capsule fielder tint (fielderTint).",
 "Assets/_Cricket/Scripts/Presentation/Camera/CricketCameraDirector.cs": "Black background assigned to runtime camera rigs (Skybox clear flags override it).",
 "Assets/_Cricket/Scripts/Presentation/CricketPlayerAppearance.cs": "Field-initializer defaults for skin/hair/facial hair (overridden by every shipped player profile asset).",
 "Assets/_Cricket/Scripts/Presentation/CricketPlayerAppearanceApplier.cs": "Runtime appearance/kit resolution: facial fallback colours, pad-rib/hair derived blends, team mapping rules, MPB writes (never mutates assets).",
 "Assets/_Cricket/Scripts/Presentation/CricketTeamUniform.cs": "Default team uniform field colours and jersey pattern regeneration logic (+weave brightening).",
 "Assets/_Cricket/Scripts/Presentation/TacticalMap/BallTrackingSystem.cs": "Tactical ball halo state colours (delivery/pitched/hit) and trail gradient endpoints.",
 "Assets/_Cricket/Scripts/Presentation/TacticalMap/CameraSwitcher.cs": "Tactical minimap frame, header, backdrop, title and hint colours.",
 "Assets/_Cricket/Scripts/Presentation/TacticalMap/CricketPitchVisualizer.cs": "Tactical pitch/crease line colours, translucent 30-yard circle and gold boundary ring.",
 "Assets/_Cricket/Scripts/Presentation/TacticalMap/PlayerPositionTracker.cs": "Tactical role marker colours (striker, non-striker, bowler, wicketkeeper, fielder) + label white/outline.",
 "Assets/_Cricket/Scripts/Presentation/TacticalMap/TacticalMapUI.cs": "Tactical telemetry panel background, text accent/muted, toggle on/off colours.",
 "Assets/_Cricket/Scripts/Presentation/UI/CricketHudEventBanner.cs": "8 centre-screen event banner colours (FOUR, SIX, WICKET, NO BALL, FREE HIT, WIDE, DOT BALL, OVER COMPLETE), shadow and default text.",
 "Assets/_Cricket/Scripts/Presentation/UI/CricketMatchHud.cs": "Complete match HUD palette: scoreboard bar, semantic status colours, timing feedback (5 states), bowler meter gradient, legend background, frame and text.",
 "Assets/_Cricket/Scripts/Presentation/UI/InningsSummaryPanel.cs": "Innings summary overlay: scrim, navy panel, gold titles, ice-blue target, sage RRR, slate role, white body.",
 "Assets/_Cricket/Scripts/Presentation/UI/MatchModeMenu.cs": "Mode menu overlay: scrim, navy panel, gold title, white options, muted hint lines.",
 "Assets/_Cricket/Scripts/Presentation/UI/MatchResultPanel.cs": "Match result overlay: scrim, navy panel, gold title/prompt, ice-blue innings line, slate/green stat columns.",
}

SHADER_SUMMARY = {
 "CricketArmSleeve.shader": "Property `_SleeveColor` default (0.07,0.17,0.19); reads only _SleeveColor for albedo, so material `_BaseColor` on arm guards is not rendered.",
 "CricketAtmosphericSky.shader": "11 colour properties with defaults (top/mid/horizon/ground, sun disc, sun halo, cloud tint, cloud light, city glow); adds halo, sun disc ×4.5, stars, city glow, clouds.",
 "CricketCharacterCloth.shader": "Properties `_BaseColor` default (0.10,0.42,0.45), `_SheenTint` (0.35,0.38,0.40); clamps albedo to 0.86 to avoid blown whites in floodlights; wetness darkening 18%.",
 "CricketCharacterEye.shader": "Property `_BaseColor` default (0.94,0.92,0.90); darkens sclera luma, clamps smoothness ≤0.45, filmic `col/(1+0.4col)`.",
 "CricketCharacterSkin.shader": "Properties `_BaseColor` default (0.72,0.52,0.40), `_SubsurfaceColor` default (0.76,0.24,0.14); warm subsurface wrap + peach-fuzz rim.",
 "CricketCrowdInstanced.shader": "No literal colours: albedo = weighted mix of instanced shirt/skin/trouser vectors by vertex RGB; no direct literal palette.",
 "CricketGrassBlade.shader": "Property defaults `_BaseColor` (0.125,0.27,0.072), `_TipColor` (0.23,0.43,0.115); both are the active runtime grass-tuft colours.",
 "CricketLedBoard.shader": "Properties `_BaseColor`, `_EmissionColor` white defaults, `_FlashColor` default (1,0.85,0.2); blends scroll texture with pulsing event flash; day/night emission.",
 "CricketPitch.shader": "Properties `_BaseColor` default (0.96,0.94,0.90), `_EdgeTurfColor` default (0.14,0.28,0.08); chalk luma threshold, crack/footmark darkening, wetness darkening 24%.",
 "CricketSlotHide.shader": "Non-visual discard shader; property `_BaseColor` default (0,0,0,0) unused.",
 "CricketTurfOutfield.shader": "Properties `_LushColor` (0.86,0.96,0.80), `_DryPatchColor` (0.98,0.91,0.64), `_BacklitColor` (0.42,0.64,0.18); hardcoded wear soil colour half3(0.32,0.30,0.18) at line 186.",
 "CricketVolumetricLightBeam.shader": "Property [HDR] `_BeamColor` default (0.95,0.97,1.0,0.16); additive blend SrcAlpha One, Fresnel × axial fade.",
}

def active_scene_yaml():
    for y in YAML:
        if y["path"] == "Assets/CricketArena/Scenes/CricketPrototypeStadium.unity":
            return y
    return None

def build_d3():
    L = []
    L.append("# Deliverable 3 — Source Mapping")
    L.append("")
    L.append("**Project:** `D:\\NewVolumeE\\Cricket game Project\\Cricket` · **Audit date:** 2026-12-19 · **Scope:** read-only mapping of every file that defines, stores, transforms or applies the game's colours.")
    L.append("")
    L.append("## 1. How the map was produced")
    L.append("")
    L.append("- **GUID resolution:** all `.meta` files under `Assets/` were indexed (guid → asset path); every scene/prefab/material/asset YAML reference was resolved through that index.")
    L.append("- **C# literal scan:** 39 source files (505 colour literals) were scanned line by line for `new Color(...)`, `new Color32(...)`, `Color.<name>`, `Hex(...)`/`ColorUtility`.")
    L.append("- **YAML scan:** 92 YAML assets (5 scenes, 25 prefabs, 62 ScriptableObjects/volume profiles/render-pipeline assets) were parsed for RenderSettings, Light, Camera, MonoBehaviour colour fields and material references.")
    L.append("- **Texture scan:** 47 raster textures (39 PNG + 8 embedded RGBA32 `.asset` textures) sampled with PIL/NumPy; 3 FBX files inspected for embedded PNG payloads (44 PNG chunks, not used at runtime).")
    L.append("- **GLB scan:** all 34 GLB files parsed (JSON + BIN chunk); embedded images extracted and sampled.")
    L.append("- **Script path references:** C# source was searched for literal asset file names to find builder-owned assets (e.g. `BatWillow.mat`, `PlayerWhites.mat`).")
    L.append("")
    L.append("## 2. Master Map — Files That Define or Store Colours")
    L.append("")
    L.append("### 2.1 C# scripts with colour literals (39 files, 505 literal occurrences)")
    L.append("")
    L.append("| Source file | Literal count | Unique HEX in file | What colours are defined | Status in active scene |")
    L.append("|---|---|---|---|---|")
    lit_by_file = defaultdict(list)
    for x in LITERALS:
        lit_by_file[x["file"]].append(x)
    # status inference by path
    def file_status(f):
        if "CricketArena/Editor/CricketArenaVisualUpgrade" in f or "StadiumMaterials" in f or "CricketCharacterEquipmentBuilder" in f:
            return "Mixed active/superseded (see D1)"
        if "TacticalMap" in f or "/UI/" in f or "CricketAtmosphereController" in f or "CricketVfxManager" in f or "StadiumCrowdRenderer" in f or "StadiumLedBoardController" in f or "CricketLiveScoreboardDisplay" in f or "CricketBallVisual" in f or "BowlerInputController" in f or "FieldingManager" in f or "CricketPlayerAppearanceApplier" in f or "CricketPostProcessDirector" in f:
            return "Active – runtime"
        if "CricketPrototypeBuilder" in f or "CricketPrototypeGame" in f:
            return "Prototype / disabled"
        if "CricketAnimation" in f:
            return "Asset pack / legacy"
        if "PitchAnchors" in f or "CricketAnimationIK" in f or "CricketQualityManager" in f or "CricketCameraDirector" in f:
            return "Editor gizmo / utility"
        if "StadiumLighting" in f:
            return "Fallback only"
        if "CricketPrototypeGame" in f:
            return "Disabled in stadium scene"
        return "Active (builder / runtime)"
    for f in sorted(lit_by_file):
        xs = lit_by_file[f]
        hs = sorted(set(x["hex"] for x in xs))
        L.append(f"| `{f}` | {len(xs)} | {len(hs)} | {esc(CS_SUMMARY.get(f, 'Colour literals'))} | {file_status(f)} |")
    L.append("")
    L.append("### 2.2 Colour-relevant C# files without colour literals")
    L.append("")
    L.append("| Source file | Why it matters for colour |")
    L.append("|---|---|")
    for f, why in [
        ("Assets/CricketArena/Scripts/Visuals/CricketPostProcessDirector.cs", "Mutates Volume overrides at runtime: postExposure, bloom threshold/intensity, vignette intensity, DOF aperture and motion blur (values, not literal colours)."),
        ("Assets/CricketArena/Scripts/Visuals/CricketGrassRenderer.cs", "Creates `CricketGrassBladeRuntime` material from the Cricket/GrassBlade shader defaults (colours come from the shader Properties block)."),
        ("Assets/CricketArena/Scripts/Visuals/CricketBallVisual.cs", "(also has literals) Applies ball variant colours through MaterialPropertyBlock."),
        ("Assets/_Cricket/Scripts/Gameplay/Match/CricketStadiumMatchController.cs", "Applies teamKitPlayer1 (Meridian) / teamKitPlayer2 (Redcliff) to batters, keeper and fielders through `ApplyTeamOverride` (MPB)."),
        ("Assets/_Cricket/Scripts/Presentation/CricketPlayerAppearanceApplier.cs", "(also has literals) Resolves which materials receive kit/profile colours; swaps jersey `_BaseMap` to the team pattern and sets _BaseColor white."),
        ("Assets/_Cricket/Scripts/Presentation/Camera/CricketCameraDirector.cs", "(also has literal) Creates runtime camera rigs with Skybox clear flags and black fallback background."),
        ("Assets/CricketArena/Scripts/Visuals/CricketStadiumAmbience.cs", "Audio-only ambience; no colour effect."),
        ("Assets/CricketArena/Scripts/Visuals/CricketFacialController.cs", "Animates head/eye transforms only; no colour."),
        ("Assets/CricketArena/Scripts/Visuals/CricketCinematicCameraRig.cs", "Camera framing only; colour impact via CricketPostProcessDirector cinematic mode."),
        ("Assets/CricketArena/Scripts/Visuals/CricketQualityManager.cs", "Switches quality tier (URP RP asset, shadows, MSAA, render scale) which affects final rendering; also white toast text."),
        ("Assets/CricketArena/Scripts/Visuals/CricketPlayerPoseUpgrader.cs", "Pose only; no colour."),
        ("Assets/CricketArena/Editor/CricketPlayModeVerifier.cs", "Verification helper; logs UI colours, no palette definitions."),
        ("Assets/CricketArena/Editor/CricketGraphicsAudit.cs", "Read-only inspection helper logging material _BaseColor/MPB values; no palette definitions."),
    ]:
        L.append(f"| `{f}` | {esc(why)} |")
    L.append("")
    L.append("### 2.3 Shaders (12 files)")
    L.append("")
    L.append("| Shader file | Shader name | Colour properties / hardcoded colours |")
    L.append("|---|---|---|")
    for fn in sorted(os.listdir(os.path.join(ROOT, "Assets/CricketArena/Shaders"))):
        if not fn.endswith(".shader"): continue
        txt = open(os.path.join(ROOT, "Assets/CricketArena/Shaders", fn), encoding="utf-8", errors="ignore").read()
        m = re.search(r'Shader\s+"([^"]+)"', txt)
        L.append(f"| `Assets/CricketArena/Shaders/{fn}` | `{m.group(1) if m else '?'}` | {esc(SHADER_SUMMARY.get(fn, ''))} |")
    L.append("")
    L.append("### 2.4 Materials (219 `.mat` assets, 465 serialized colour properties)")
    L.append("")
    L.append("| Folder | Materials | Serialized colour rows | Unreferenced by YAML | Notes |")
    L.append("|---|---|---|---|---|")
    folders = defaultdict(list)
    for m in MATERIALS:
        folder = os.path.dirname(m["path"]).replace("Assets/", "")
        folders[folder].append(m)
    mat_rows_by_path = defaultdict(int)
    for r in MAT_ROWS:
        mat_rows_by_path[r["material_path"]] += 1
    for folder in sorted(folders):
        ms = folders[folder]
        unref = sum(1 for m in ms if not REFS["refs"].get(m["path"]))
        nrows = sum(mat_rows_by_path.get(m["path"], 0) for m in ms)
        note = ""
        if "Players/Materials" in folder:
            note = "Character materials (Ayaan / Elias / Kofi); 62 double-suffix stale re-import materials are unreferenced; 3 HiddenSlot/misc also unreferenced."
        elif folder.endswith("Generated/Materials"):
            note = "Phase-2/3 AAA architecture, LED, pitch, turf, ball, cushion, seat, interior glow materials (all referenced by active scene)."
        elif folder.endswith("CricketArena/Generated"):
            note = "Phase-1/VisualUpgrade generated materials (surface, crowd, player proxy, sky fallback, equipment path materials, legacy seam)."
        elif folder.endswith("CricketAnimation/Materials"):
            note = "Legacy flat-colour animation pack materials; none referenced by YAML."
        elif folder.endswith("_Cricket/CricketAnimation/Materials"):
            note = "Second legacy flat-colour animation pack material set; 5 are referenced by legacy equipment prefabs (BallRed, BallTennis, BallWhite, BatWood, StumpWood), the rest are unreferenced."
        elif folder.endswith("_Cricket/Art/Equipment"):
            note = "Active protective-gear materials (helmet, pads, gloves, straps) on LeatherPad textures."
        elif folder.endswith("_Cricket/Materials"):
            note = "Graybox prototype flat materials (PlayerBlue, Crease, Grass, Pitch, BatWood, Ball)."
        L.append(f"| `Assets/{folder}` | {len(ms)} | {nrows} | {unref} | {esc(note)} |")
    L.append("")
    L.append("Full per-material table: Deliverable 1 Appendix M; property-level CSV: `data/materials_registry.csv`; per-material JSON: `data/materials.json`.")
    L.append("")
    L.append("### 2.5 Scenes (5 files)")
    L.append("")
    L.append("| Scene | Build setting | Lights | Renderers (material refs) | Colour entries parsed (lights + cameras + serialized fields) | Key colour notes |")
    L.append("|---|---|---|---|---|---|")
    for y in YAML:
        if y["kind"] != "unity": continue
        rp = y["path"]
        bs = "Yes (index 0 – active match)" if "CricketPrototypeStadium" in rp else ("Yes (index 1 – graybox)" if "CricketPrototype.unity" in rp else "No")
        nlights = len(y["lights"])
        nmats = len(y["materials_used"])
        color_entries = len(y["colors"])
        notes = ""
        rs = y.get("render_settings") or {}
        if "CricketPrototypeStadium" in rp:
            notes = "RenderSettings = ClearAfternoon ambient/fog; skybox CricketAtmosphericSky.mat; 19 lights (Sun + 4 FloodSpot + 8 RoofPod + 6 Concourse, lamps disabled until night); Volume profile CricketMatchVolume.asset; Ayaan_Roy & Kofi_Mensah skinned materials serialized."
        elif "Stadium.unity" in rp:
            notes = "Same environment/lighting/atmosphere setup as match scene but without merged player/animation roots; build mirror for Tools > Cricket Arena builders."
        elif "CricketPrototype.unity" in rp:
            notes = "Graybox physics prototype: Flat ambient, built-in procedural skybox, fog off, white sun 1.2, camera solid #314D79, 6 flat materials."
        elif "SampleScene" in rp:
            notes = "Unity URP template scene (not part of the game); default dark trilight ambient, Global Volume with SampleSceneProfile.asset."
        elif "Cricket_Animation_Demo" in rp:
            notes = "Minimal animation demo scene: 1 directional light #FFF5E0 intensity 1.4, ambient #738FB8."
        L.append(f"| `{rp}` | {bs} | {nlights} | {nmats} | {color_entries} ({len(y['colors'])} incl. lights) | {esc(notes)} |")
    L.append("")
    L.append("### 2.6 Prefabs (25 `.prefab` files)")
    L.append("")
    L.append("| Prefab | Referenced materials (non-skinned/skinned) | Notes |")
    L.append("|---|---|---|")
    for y in YAML:
        if y["kind"] == "prefab":
            mused = y["materials_used"]
            # Resolve EVERY material GUID in the prefab file (captures nested prefab modifications referencing FBX slot materials)
            raw = open(os.path.join(ROOT, y["path"]), encoding="utf-8", errors="ignore").read()
            allmats = {}
            for g in set(re.findall(r"guid: ([0-9a-f]{32})", raw)):
                p = load_guids().get(g, "")
                if p.endswith(".mat") and p.startswith("Assets/"):
                    allmats[p] = allmats.get(p, 0) + 1
            ms = "; ".join(f"`{k.replace('Assets/','')}`" for k in sorted(allmats)) if allmats else "—"
            note = ""
            if "Players/Ayaan_Roy.prefab" in y["path"] or "Players/Elias_Okoro.prefab" in y["path"] or "Players/Kofi_Mensah.prefab" in y["path"]:
                note = "Humanoid character prefab: nested FBX + equipment & character material references via prefab modifications (see §4)."
            elif "Prefabs/CricketBall.prefab" in y["path"]:
                note = "Active match ball: CricketBallLeather_AAA.mat + CricketBallSeam_AAA.mat; CricketBallVisual variant 0 (RedTest)."
            elif "PF_" in y["path"]:
                note = "CricketAnimation pack prefab (nested GLB/model prefab); not referenced by the active stadium scene."
            L.append(f"| `{y['path']}` | {ms} | {esc(note)} |")
    L.append("")
    L.append("### 2.7 Config & ScriptableObject Assets (teams, players, animation)")
    L.append("")
    L.append("| Asset | Serialized colour fields |")
    L.append("|---|---|")
    for y in YAML:
        if y["kind"] == "asset" and y["path"].endswith(".asset") and any(y["path"].startswith(p) for p in ("Assets/_Cricket/Config/Teams", "Assets/_Cricket/Config/Players")):
            for mb in y["monobehaviours"]:
                cs = "; ".join(f"{c['path'].replace('MonoBehaviour.','')}=`{c['hex']}`" for c in mb["colors"] if not c["path"].startswith("MonoBehaviour.") or True)
                L.append(f"| `{y['path']}` | {cs} |")
    L.append("")
    L.append("Team assets also reference generated `MeridianJerseyPattern.asset` (guid 33b5c49e…) and `RedcliffJerseyPattern.asset` (guid 8317f1aa…), both 256×256 RGBA32 embedded textures regenerated on validate / builder run.")
    L.append("")
    L.append("### 2.8 Raster Textures, Embedded Textures, FBX and GLB")
    L.append("")
    L.append("| Asset group | Files | Colour role |")
    L.append("|---|---|---|")
    L.append("| `Assets/CricketArena/Generated/Textures/*.png` | 28 PNGs (13 albedo + 14 normal + 1 mask) | Active PBR albedo/normal/mask maps generated by CricketPbrTextureGenerator + eye atlas + fabric weave normal. |")
    L.append("| `Assets/CricketArena/Generated/*.asset` texture assets | 8 Texture2D YAML assets (GrassTexture, Grass_Detail + Normal, PitchTexture, Pitch_Worn + Normal, Meridian/RedcliffJerseyPattern) | Legacy embedded albedos/normals + active team jersey pattern textures. |")
    L.append("| `Assets/CricketAnimation/Textures/*.png` | 11 PNGs (10 albedo + flat normal) | Legacy/animation pack textures (balls, bat, kits, grass, pitch). |")
    L.append("| `Assets/TutorialInfo/Icons/URP.png` | 1 PNG | Unity template icon; not game UI. |")
    L.append(f"| `Assets/Screenshots/**/*.png` | {len(SHOTS)} PNGs (count at audit snapshot) | Rendered verification frames only (not authoring sources). |")
    L.append("| `Assets/_Cricket/Art/Characters/Players/*.fbx` | 3 FBX (7.2 / 6.1 / 5.7 MB) | Source meshes; contain 16 / 14 / 14 PNG chunks (skin/mask/normal/outfit textures) but every material slot is remapped to `_Cricket/Prefabs/Players/Materials/*.mat`. |")
    L.append("| `Assets/CricketAnimation/**/*.glb` | 25 GLBs | CricketAnimation pack: 13 equipment GLBs + 12 character/umpire GLBs; material factors only (textures live as PNGs in `CricketAnimation/Textures`). |")
    L.append("| Root `Assets/*.glb` | 9 GLBs | Unreferenced glTFast snapshot/stub exports (`Stadium.glb` 20.8 MB + Batter/Bowler Placeholder + 6 stubs). |")
    L.append("")
    L.append("### 2.9 Project Settings, URP Assets, Volume Profiles and Quality")
    L.append("")
    L.append("| File | Colour / rendering relevance |")
    L.append("|---|---|")
    for f, d in [
        ("ProjectSettings/ProjectSettings.asset", "`m_ActiveColorSpace: 1` (Linear); productName `Cricket`; activeInputHandler 1."),
        ("ProjectSettings/GraphicsSettings.asset", "Default render pipeline empty (per-quality override); `m_LightsUseLinearIntensity: 1`, `m_LightsUseColorTemperature: 1`; URP global settings map → `Assets/Settings/UniversalRenderPipelineGlobalSettings.asset`."),
        ("ProjectSettings/QualitySettings.asset", "4 tiers (Low/Medium/High/Ultra); current quality = 2 (High → PC_High_RPAsset + PC_High_Renderer). Each tier sets shadow distance/resolution/cascades, MSAA, LOD bias, render scale via its RP asset."),
        ("Assets/Settings/PC_High_RPAsset.asset (current)", "URP asset: HDR supported, HDR precision 0, MSAA 2, renderScale 1, depth+opaque textures, main light shadow 2048, additional lights per-object 4, color grading mode 0 (LDR), LUT 32, soft shadows, reflection probe blending/box projection."),
        ("Assets/Settings/PC_High_Renderer.asset (current)", "Renderer with 1 feature: ScreenSpaceAmbientOcclusion (AOMethod 0, Source 1 DepthNormals, Intensity 0.28, DirectLightingStrength 0.25, Radius 0.25, Falloff 100, BlurQuality 2, Downsample 0)."),
        ("Assets/Settings/PC_Low / Medium / Ultra RP assets + PC_RPAsset, Mobile_RPAsset", "Alternative quality-tier URP assets (render scale 0.78–1.1, MSAA 1–4, shadow 1024–4096, soft shadows on Medium+)."),
        ("Assets/Settings/CricketMatchVolume.asset", "Global Volume profile used by scene `Cricket Cinematic Post Process`: Tonemapping ACES, ColorAdjustments (postExposure 0, contrast 11, saturation 8, filter white, hueShift 0), SplitToning shadows #78808C / highlights #8A8278, Bloom (threshold 1.18, intensity 0.16, scatter 0.65, tint white), Vignette (black, 0.09, 0.55), FilmGrain Thin1 0.012, DOF & MotionBlur (inactive by default)."),
        ("Assets/Settings/DefaultVolumeProfile.asset, SampleSceneProfile.asset", "URP template default volume profiles (neutral white tint, black vignette). SampleSceneProfile used only by SampleScene."),
        ("Assets/Settings/UniversalRenderPipelineGlobalSettings.asset", "Shader stripping: strip debug/unused post-processing/unused variants enabled; default volume profile reference."),
        ("Packages/manifest.json", "URP 17.7.0, uGUI 2.7.0, Input System 6.7.0, glTFast 6.22.0, Timeline foundation etc. (no TextMeshPro, no custom frontend/CSS framework)."),
    ]:
        L.append(f"| `{f}` | {esc(d)} |")
    L.append("")
    L.append("### 2.10 USS / UI Toolkit stylesheets (3 files, Unity template only)")
    L.append("")
    L.append("| File | Colour declarations |")
    L.append("|---|---|")
    L.append("| `Assets/TutorialInfo/StyleSheets/ReadmeEditor.uss` | `--link-color: blue` (#0000FF); uses Unity editor CSS variables for panel colours. |")
    L.append("| `Assets/TutorialInfo/StyleSheets/ReadmeEditorDark.uss` | `--link-color: #7DA0FF`. |")
    L.append("| `Assets/TutorialInfo/StyleSheets/ReadmeEditorLight.uss` | `--link-color: #3C28D2`. |")
    L.append("")
    L.append("No UXML/theme/Tailwind/CSS files exist for the game itself: all gameplay UI is built at runtime in C# (uGUI `Text`/`Image`/Canvas + IMGUI) with hardcoded colours listed in Deliverable 1 Category E.")
    L.append("")
    # active scene material usage
    L.append("## 3. Active Scene Material Reference Map (`CricketPrototypeStadium.unity`)")
    L.append("")
    y = active_scene_yaml()
    L.append(f"The active scene directly references **{len(y['materials_used'])} distinct material assets** across MeshRenderer/SkinnedMeshRenderer components. Counts show how many renderers in the serialized scene use each material.")
    L.append("")
    L.append("| Material asset | Renderers | Renderer names |")
    L.append("|---|---|---|")
    for mat, users in sorted(y["materials_used"].items()):
        names = ", ".join(u for u in users[:8]) + (f", +{len(users)-8} more" if len(users) > 8 else "")
        L.append(f"| `{mat}` | {len(users)} | {esc(names)} |")
    L.append("")
    # key player prefab references
    L.append("## 4. Character Prefab Material References (GUID evidence)")
    L.append("")
    L.append("The three humanoid prefabs reference their FBX and per-slot persistent materials through prefab-instance modifications. Active materials (single-suffix) are used by the prefabs; double-suffix variants are stale duplicates (see §6).")
    L.append("")
    L.append("| Character prefab | FBX source | Active material assets referenced |")
    L.append("|---|---|---|")
    for pref, fbx in [("Ayaan_Roy", "Ayaan_Roy.fbx"), ("Kofi_Mensah", "Kofi_Mensah.fbx"), ("Elias_Okoro", "Elias_Okoro.fbx")]:
        guids = set()
        t = open(os.path.join(ROOT, "Assets/_Cricket/Prefabs/Players", pref + ".prefab"), encoding="utf-8", errors="ignore").read()
        for g in re.findall(r"guid: ([0-9a-f]{32})", t):
            p = load_guids().get(g, "")
            if p.startswith("Assets/_Cricket/Prefabs/Players/Materials/"):
                guids.add(p.replace("Assets/_Cricket/Prefabs/Players/Materials/", ""))
        L.append(f"| `Assets/_Cricket/Prefabs/Players/{pref}.prefab` | `Assets/_Cricket/Art/Characters/Players/{fbx}` | " + ", ".join("`" + x + "`" for x in sorted(guids)) + " |")
    L.append("")
    # Script path refs
    L.append("## 5. Assets Referenced by C# Path (Builder / Runtime Loads)")
    L.append("")
    L.append("These assets are loaded by literal file name in C# (Editor builders, runtime `Shader.Find`, `Resources.GetBuiltinResource`). They are not always referenced from YAML, so they are listed separately.")
    L.append("")
    L.append("| Asset / resource | Referencing C# files |")
    L.append("|---|---|")
    interesting = []
    for target, refs in sorted(REFS["script_refs"].items()):
        if target.endswith((".mat", ".png", ".asset")) and not any(x in target for x in ("Grass_Albedo", "Grass_Normal", "Pitch_Albedo", "Pitch_Normal", "Pitch_Mask", "LeatherPad", "Concrete_", "BrushedSteel_", "RoofCladding_")):
            interesting.append((target, refs))
    for target, refs in interesting:
        clean = sorted(set(r.replace(" (filename only)", "") for r in refs))
        L.append(f"| `{target}` | " + ", ".join("`" + os.path.basename(r) + "`" for r in clean[:6]) + (f" (+{len(clean)-6})" if len(clean) > 6 else "") + " |")
    L.append("")
    L.append("Additional runtime lookups not tied to a single asset path: `Shader.Find(\"Cricket/AtmosphericSky\")`, `Cricket/VolumetricLightBeam`, `Cricket/CrowdInstanced`, `Cricket/GrassBlade`, `Cricket/LedBoard`, `Cricket/CharacterSkin`, `Cricket/CharacterEye`, `Cricket/CharacterCloth`, `Cricket/ArmSleeve`, `Cricket/SlotHide`, `Cricket/PitchSurface`, `Cricket/TurfOutfield`, `Universal Render Pipeline/Lit`, `Universal Render Pipeline/Particles/Unlit`, `Universal Render Pipeline/Unlit`, `Unlit/Color`, `Sprites/Default`, `Skybox/Procedural`.")
    L.append("")
    # unreferenced materials
    L.append("## 6. Unreferenced Material Assets (96 of 219)")
    L.append("")
    L.append("A material is listed here when no `.unity`, `.prefab` or YAML `.asset` contains its GUID. Some are still referenced from C# builder scripts by path and are therefore not necessarily dead (for example `BatWillow.mat`/`BatGrip.mat` used by `CricketBatAttacher`, `SeamRed.mat` in the VisualUpgrade ball pass, `WhitePaint.mat` in the architecture builder); the reason column notes this.")
    L.append("")
    L.append("| Material | Folder | Colours | Why unreferenced / note |")
    L.append("|---|---|---|---|")
    unref = [m for m in MATERIALS if not REFS["refs"].get(m["path"])]
    for m in unref:
        cols = []
        for r in MAT_ROWS:
            if r["material_path"] == m["path"] and r["property"] == "_BaseColor":
                cols.append(f"`{r['hex']}`")
        folder = os.path.dirname(m["path"]).replace("Assets/", "")
        if "Players/Materials" in m["path"]:
            reason = "Stale FBX double-suffix re-import or unused HiddenSlot material"
        elif "CricketAnimation/Materials/Mat_" in m["path"] and m["path"].startswith("Assets/CricketAnimation"):
            reason = "Legacy flat pack material (prefab pack uses `_Cricket/CricketAnimation/Materials/*` or textures); not referenced"
        elif "CricketArena/Generated/Materials" in m["path"]:
            reason = "Builder-created material referenced by C# path (`WhitePaint.mat` in architecture builder) or replaced; no serialized renderer uses it"
        elif m["path"].startswith("Assets/CricketArena/Generated/"):
            reason = "Builder-created material loaded by C# path (BatWillow / BatGrip / SeamRed / Grass / CricketDaySky) or superseded Phase-1 asset (PitchClay / Lamp)"
        elif "CricketAnimation/Materials" in m["path"]:
            reason = "Legacy flat material referenced only by C# `CricketAnimationBuilder`"
        elif "Materials/Ball.mat" in m["path"]:
            reason = "Graybox prototype material (prototype scene does not render a ball mesh with it)"
        else:
            reason = "Not referenced"
        L.append(f"| `{m['path']}` | `{folder}` | {', '.join(cols) if cols else '—'} | {esc(reason)} |")
    L.append("")
    # superseded files not in active scene
    L.append("## 7. Colour-Relevant Assets Outside the Active Scene")
    L.append("")
    L.append("| Asset group | Files | Status | Note |")
    L.append("|---|---|---|---|")
    L.append("| `Assets/CricketAnimation/Textures/*` + `Assets/CricketAnimation/Materials/*` | 11 PNG + 12 MAT | Asset pack (not in active scene) | Legacy animation pack referenced by `CricketAnimation` prefabs/demo only. |")
    L.append("| `Assets/_Cricket/CricketAnimation/Materials/*` | 14 MAT | Mostly unreferenced | 4 materials referenced by legacy prefabs (`RedCricketBall`, `TennisCricketBall`, `WhiteCricketBall`, `CricketBat`, `Wicket`). |")
    L.append("| `Assets/_Cricket/Materials/*` | 8 files (6 MAT + 2 physics) | Prototype / fallback | `PlayerBlue.mat` still attached to hidden legacy placeholder renderers in the main scene; `Crease`, `Grass`, `Pitch`, `BatWood` only in `CricketPrototype.unity`. |")
    L.append("| `Assets/Settings/SampleSceneProfile.asset`, `DefaultVolumeProfile.asset` | 2 asset files | Template | URP template / default profiles, not used by the match's Volume. |")
    L.append("| Root `Assets/*.glb` | 9 GLB | Unreferenced | glTFast exports/snapshots sitting in `Assets/` root; no YAML or script references their GUIDs. |")
    L.append(f"| `Assets/Screenshots/**` | {len(SHOTS)} PNG | Reference only | Verification frames, not referenced by any scene/script (count may grow while the live Editor captures more). |")
    L.append("")
    write(os.path.join(OUT, "Deliverable_3_Source_Mapping.md"), "\n".join(L))
    print("D3 written", len(L), "lines")

if __name__ == "__main__":
    build_d3()
