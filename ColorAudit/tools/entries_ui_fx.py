from palette_lib import *

def build():
    hud = "Assets/_Cricket/Scripts/Presentation/UI/CricketMatchHud.cs"
    # =====================================================================
    # 6. UI PALETTE (Category E)
    # =====================================================================
    sub = "Match HUD (CricketMatchHud)"
    for nm, val, role, ln, usage, notes in [
        ("HUD Scoreboard Background", (0.045, 0.075, 0.12, 0.94), "Background", 34, "Top scoreboard bar background (alpha 0.94) across the full top of the screen.", ""),
        ("HUD Wicket Color", (0.92, 0.16, 0.14, 1.0), "Accent", 35, "Wicket flash text 'WICKET', red zone of the bowler meter and semantic wicket indicator.", "Matches the red family of event banners and LED flashes."),
        ("HUD Free Hit / Gold", (0.96, 0.88, 0.18, 1.0), "Accent", 36, "FREE HIT call-out (76 pt) and run-rate line text; shared gold accent across HUD and panels.", ""),
        ("HUD Muted Text", (0.72, 0.82, 0.95, 1.0), "Utility", 37, "Versus line, last-six-balls strip and non-striker line (cool desaturated blue-white).", ""),
        ("HUD Guard Text", (0.65, 0.90, 0.70, 1.0), "Utility", 38, "Batter guard label at top right (pale mint).", ""),
        ("HUD Meter Green", (0.18, 0.72, 0.30, 1.0), "Accent", 39, "Bowler timing meter default fill and low end of the green-to-red timing gradient.", ""),
        ("HUD Meter Red", (0.82, 0.16, 0.14, 1.0), "Accent", 40, "High end of the green-to-red timing gradient (Color.Lerp(MeterGreen, MeterRed, t)).", ""),
        ("HUD Timing Perfect", (1.0, 0.82, 0.15, 1.0), "Accent", 41, "'PERFECT' timing feedback text (gold).", ""),
        ("HUD Timing Good", (0.30, 0.90, 0.35, 1.0), "Accent", 42, "'GOOD' timing feedback text (bright green).", ""),
        ("HUD Timing Mistimed", (1.0, 0.55, 0.10, 1.0), "Accent", 43, "'EARLY' and 'LATE' timing feedback text (orange).", ""),
        ("HUD Timing Missed", (0.92, 0.20, 0.16, 1.0), "Accent", 44, "'MISSED' timing feedback text (red).", ""),
        ("HUD Controls Legend Background", (0.03, 0.05, 0.09, 0.88), "Background", 467, "Dark translucent panel behind the H-key controls legend (alpha 0.88).", ""),
        ("HUD Meter Frame", (0.0, 0.0, 0.0, 0.62), "Background", 854, "Black translucent frame behind the bottom bowler timing strip (alpha 0.62).", ""),
        ("HUD White Text", hx("#FFFFFF"), "Utility", 783, "Primary score, overs, target, striker and bowler text (Color.white).", ""),
    ]:
        if isinstance(val, dict):
            add(CAT_UI, SEC_UI, sub, nm, val, role, O_CS, S_RUNTIME, hud, "line " + str(ln), "CricketMatchHud", usage, notes)
        else:
            add(CAT_UI, SEC_UI, sub, nm, fl(*val), role, O_CS, S_RUNTIME, hud, "line " + str(ln), "CricketMatchHud", usage, notes)

    sub = "Event Banners (CricketHudEventBanner)"
    ev = "Assets/_Cricket/Scripts/Presentation/UI/CricketHudEventBanner.cs"
    for nm, val, ln, usage in [
        ("Banner FOUR", (0.25, 0.85, 0.38), 139, "'FOUR!' boundary banner text (green)."),
        ("Banner SIX", (0.2, 0.85, 0.95), 140, "'SIX!' six banner text (cyan)."),
        ("Banner WICKET", (0.95, 0.18, 0.16), 141, "'WICKET!' banner text (bright red)."),
        ("Banner NO BALL", (1.0, 0.6, 0.15), 142, "'NO BALL' banner text (orange)."),
        ("Banner FREE HIT", (0.96, 0.88, 0.18), 143, "'FREE HIT' banner text (gold, same as HUD gold)."),
        ("Banner WIDE", (1.0, 0.72, 0.2), 144, "'WIDE' banner text (amber)."),
        ("Banner DOT BALL", (0.78, 0.84, 0.9), 145, "'DOT BALL' banner text (pale blue-grey, 1.1 s duration)."),
        ("Banner OVER COMPLETE", (0.4, 0.75, 1.0), 146, "'OVER COMPLETE' banner text (sky blue, 1.4 s duration)."),
    ]:
        add(CAT_UI, SEC_UI, sub, "Event " + nm, fl(*val), "Accent", O_CS, S_RUNTIME, ev, "line " + str(ln), "CricketHudEventBanner", usage + " Pop-in 0.15 s, hold, 0.4 s fade with alpha animation.")
    add(CAT_UI, SEC_UI, sub, "Event Banner Text Shadow", fl(0, 0, 0, 0.85), "Background", O_CS, S_RUNTIME, ev, "line 330", "CricketHudEventBanner", "Black 0.85-alpha hard drop shadow behind every event banner (offset 4, -4 px).")
    add(CAT_UI, SEC_UI, sub, "Event Banner Default Text Color", hx("#FFFFFF"), "Utility", O_CS, S_RUNTIME, ev, "line 318", "CricketHudEventBanner", "White default banner text colour before a request colour is applied.")

    sub = "Overlay Panels (Innings Summary / Match Result / Match Mode Menu)"
    ip = "Assets/_Cricket/Scripts/Presentation/UI/InningsSummaryPanel.cs"
    rp = "Assets/_Cricket/Scripts/Presentation/UI/MatchResultPanel.cs"
    mm = "Assets/_Cricket/Scripts/Presentation/UI/MatchModeMenu.cs"
    for nm, val, role, src, ln, usage in [
        ("Innings Summary Dim Overlay", (0, 0, 0, 0.85), "Background", ip, 282, "Full-screen black scrim at 0.85 alpha behind the innings summary panel."),
        ("Match Result Dim Overlay", (0, 0, 0, 0.88), "Background", rp, 341, "Full-screen black scrim at 0.88 alpha behind the match result panel."),
        ("Match Mode Menu Dim Overlay", (0, 0, 0, 0.82), "Background", mm, 135, "Full-screen black scrim at 0.82 alpha behind the mode menu panel."),
        ("Panel Background", (0.05, 0.08, 0.13, 0.97), "Background", ip, 295, "Dark navy panel background at 0.97 alpha (same value in all three overlay panels)."),
        ("Panel Title / Prompt Gold", (0.96, 0.88, 0.18, 1.0), "Accent", ip, 307, "Title text and continue prompt text (same gold in all three overlay panels)."),
        ("Panel Target / Score Highlight", (0.85, 0.93, 1.0, 1.0), "Accent", ip, 312, "Target text (Innings Summary / Match Result) and innings summary highlight (ice blue)."),
        ("Panel Required Run Rate / Top Bowlers", (0.72, 0.86, 0.78, 1.0), "Utility", ip, 314, "Required run rate line and top bowlers list (pale sage green)."),
        ("Panel Role / Top Batters / Hint", (0.78, 0.86, 0.95, 1.0), "Utility", ip, 316, "Role text (Innings Summary), top batters list (Match Result) and primary hint line (Mode Menu)."),
        ("Mode Menu Secondary Hint", (0.6, 0.68, 0.78, 1.0), "Utility", mm, 184, "Secondary hint line on the mode menu (muted slate blue-grey)."),
        ("Panel White Text", hx("#FFFFFF"), "Utility", ip, 310, "Summary body, result line and option lines (Ayaan / Play vs AI options)."),
    ]:
        if isinstance(val, dict):
            add(CAT_UI, SEC_UI, sub, nm, val, role, O_CS, S_RUNTIME, src, "line " + str(ln), os.path.basename(src), usage)
        else:
            add(CAT_UI, SEC_UI, sub, nm, fl(*val), role, O_CS, S_RUNTIME, src, "line " + str(ln), os.path.basename(src), usage)

    sub = "Tactical Map HUD (TacticalMapUI)"
    tu = "Assets/_Cricket/Scripts/Presentation/TacticalMap/TacticalMapUI.cs"
    for nm, val, role, ln, usage in [
        ("Tactical Panel Background", (0.045, 0.075, 0.12, 0.90), "Background", 36, "Translucent navy panel behind telemetry and toggle buttons (same RGB as HUD scoreboard, alpha 0.90)."),
        ("Tactical Muted Text", (0.72, 0.82, 0.95, 1.0), "Utility", 37, "Ball state and position coordinate text (same as HUD Muted Text)."),
        ("Tactical Accent Text", (1.0, 0.85, 0.1, 1.0), "Accent", 38, "'TACTICAL MAP [Tab]' title and highlighted labels (amber gold)."),
        ("Tactical Toggle On", (0.18, 0.72, 0.30, 1.0), "Accent", 39, "Background of toggles in the ON state (Follow / Trail / Labels)."),
        ("Tactical Toggle Off", (0.25, 0.30, 0.38, 1.0), "Secondary", 40, "Background of toggles in the OFF state (slate grey-blue)."),
    ]:
        add(CAT_UI, SEC_UI, sub, nm, fl(*val), role, O_CS, S_RUNTIME, tu, "line " + str(ln), "TacticalMapUI", usage)
    add(CAT_UI, SEC_UI, sub, "Tactical Panel White Text", hx("#FFFFFF"), "Utility", O_CS, S_RUNTIME, tu, "line 114", "TacticalMapUI", "Ball speed text and toggle labels (Color.white).")

    sub = "Minimap Frame (CameraSwitcher)"
    cs = "Assets/_Cricket/Scripts/Presentation/TacticalMap/CameraSwitcher.cs"
    for nm, val, role, ln, usage in [
        ("Minimap Frame / Border", (0.05, 0.35, 0.16, 0.96), "Accent", 47, "Collapsed/expanded tactical minimap border and title bar background (dark pitch green, alpha 0.96)."),
        ("Minimap Header Backdrop", (0.02, 0.16, 0.07, 0.98), "Background", 49, "Darker green backdrop behind the 'TACTICAL MAP' title text (alpha 0.98)."),
        ("Minimap Camera Background", (0.03, 0.10, 0.05, 0.88), "Background", 54, "Solid clear colour of the tactical minimap camera (dark green, alpha 0.88)."),
        ("Minimap Title Text", (0.72, 1.0, 0.80, 1.0), "Accent", 368, "Pale mint title text 'TACTICAL MAP' in the frame header."),
        ("Minimap Hint Text", (0.55, 0.85, 0.65, 0.90), "Utility", 385, "Right-aligned hint text 'TAB / M: expand/shrink' (soft green, alpha 0.90)."),
    ]:
        add(CAT_UI, SEC_UI, sub, nm, fl(*val), role, O_CS, S_RUNTIME, cs, "line " + str(ln), "CameraSwitcher", usage)

    sub = "Jumbo LED Scoreboard (CricketLiveScoreboardDisplay)"
    sb = "Assets/CricketArena/Scripts/Visuals/CricketLiveScoreboardDisplay.cs"
    for nm, rgb, role, ln, usage in [
        ("Scoreboard Background", (10, 17, 29, 255), "Background", 188, "Full 512x256 scoreboard texture background (very dark navy)."),
        ("Scoreboard Header Bar", (12, 68, 76, 255), "Primary", 189, "Top header bar behind the stadium title (deep Meridian teal)."),
        ("Scoreboard Card Background", (18, 29, 46, 255), "Background", 190, "Three score/stat cards (main score, target/status, batter-bowler strip)."),
        ("Scoreboard Gold", (236, 184, 52, 255), "Accent", 191, "Header rule, stadium title, overs, target, striker line, event banner headline, 'MATCH COMPLETE'."),
        ("Scoreboard Cyan", (94, 212, 224, 255), "Secondary", 192, "Batting team name, RRR, 'FREE HIT', bowler name, pre-match matchup line."),
        ("Scoreboard White", (242, 246, 252, 255), "Utility", 193, "Primary score digits, batter/bowler figures, result text."),
        ("Scoreboard Muted", (158, 178, 200, 255), "Utility", 194, "CRR, awaiting-toss line, 'THIS OVER' last-six notation strip."),
    ]:
        add(CAT_UI, SEC_UI, sub, nm, c32(*rgb), role, O_CS, S_RUNTIME, sb, "line " + str(ln), "CricketLiveScoreboardDisplay.RenderScoreboardPixels",
            usage + " Drawn as Color32 pixels into the 512x256 runtime texture; rendered through Cricket/LedBoard with day/night emission (1.25 / 2.2).", "Exact Color32 bytes from source.")
    for nm, val, role, ln, usage in [
        ("Scoreboard Event Default", (0.95, 0.72, 0.14), "Accent", 35, "Default event banner flash colour (amber-gold) on the jumbo LED screen."),
        ("Scoreboard Event Wicket", (0.95, 0.18, 0.16), "Accent", 137, "Event banner flash colour on 'WICKET!' (bright red); multiplied by 210/255 before upload."),
        ("Scoreboard Event Six", (0.98, 0.72, 0.10), "Accent", 143, "Event banner flash colour on 'MAXIMUM 6!' (amber)."),
        ("Scoreboard Event Four", (0.12, 0.78, 0.84), "Accent", 149, "Event banner flash colour on 'BOUNDARY 4!' (cyan)."),
    ]:
        add(CAT_UI, SEC_UI, sub, nm, fl(*val), role, O_CS, S_RUNTIME, sb, "line " + str(ln), "CricketLiveScoreboardDisplay.HandleDelivery", usage)

    sub = "Perimeter LED Board Event Flash (StadiumLedBoardController)"
    lb = "Assets/CricketArena/Scripts/Visuals/StadiumLedBoardController.cs"
    for nm, val, role, ln, usage in [
        ("LED Flash Default (idle)", (1.0, 0.78, 0.14), "Accent", 24, "Initial flash colour held when no boundary/wicket event has fired (amber-gold); flashWeight 0 until triggered."),
        ("LED Flash Wicket", (0.98, 0.16, 0.14), "Accent", 103, "Perimeter + ribbon LED flash colour for 3.0 s after a wicket."),
        ("LED Flash Six", (1.0, 0.78, 0.10), "Accent", 108, "LED flash colour for 3.0 s after a six."),
        ("LED Flash Four", (0.10, 0.85, 0.90), "Accent", 113, "LED flash colour for 2.4 s after a four."),
    ]:
        add(CAT_UI, SEC_UI, sub, nm, fl(*val), role, O_CS, S_RUNTIME, lb, "line " + str(ln), "StadiumLedBoardController.HandleDelivery", usage + " Applied via MaterialPropertyBlock _FlashColor with decaying _FlashWeight (LedBoard shader pulses 0.75-1.20 brightness).")

    sub = "Legacy / Debug On-Screen UI"
    add(CAT_UI, SEC_UI, sub, "Prototype Swing Cue Green (disabled)", hx("#00FF00"), "Accent", O_CS, S_SUPERSEDED, "Assets/_Cricket/Scripts/CricketPrototypeGame.cs", "line 438 (Color.green)", "CricketPrototypeGame.OnGUI",
        "IMGUI 'READY - SWING!' text colour in the graybox prototype overlay. CricketStadiumMatchController disables CricketPrototypeGame at startup in the stadium scene.", "Color.green = (0, 1, 0).")
    add(CAT_UI, SEC_UI, sub, "Quality Toast Text White", hx("#FFFFFF"), "Utility", O_CS, S_RUNTIME, "Assets/CricketArena/Scripts/Visuals/CricketQualityManager.cs", "line 120 (style.normal.textColor)", "CricketQualityManager.OnGUI",
        "White text for the transient quality-tier toast box (IMGUI skin box otherwise unmodified).")

    # =====================================================================
    # 8. EFFECTS PALETTE (Category F)
    # =====================================================================
    vf = "Assets/CricketArena/Scripts/Visuals/CricketVfxManager.cs"
    sub = "VFX Particle Bursts (CricketVfxManager)"
    for nm, val, ln, usage in [
        ("Pitch Bounce Dust", (0.72, 0.58, 0.42, 0.24), 174, "Dry clay dust puff burst emitted when the ball pitches inside abs(x) < 2.2 m and abs(z) < 12.2 m (skipped when surface wetness > 0.5): start colour alpha 0.24 fading to 0."),
        ("Bat Impact Chalk", (0.90, 0.87, 0.78, 0.32), 176, "Subtle willow/chalk impact burst when bat velocity reverses sharply near the striker crease: pale warm white alpha 0.32 fading to 0."),
        ("Stump Impact Dust", (0.84, 0.72, 0.52, 0.38), 178, "Wood splinter / dust burst when stumps break (WicketActor.Broken): warm tan alpha 0.38 fading to 0."),
    ]:
        add(CAT_FX, SEC_FX, sub, nm, fl(*val), "Accent", O_CS, S_RUNTIME, vf, "line " + str(ln) + " (EnsureParticleSystems / CreateBurstPool)", "CricketVfxManager " + nm.replace(" ", ""),
            usage, "Emission fades alpha col.a -> 0 over particle lifetime; particle material is white URP/Particles/Unlit with a 64x64 soft radial alpha puff.")
    sub = "Ambient & Weather Particles"
    add(CAT_FX, SEC_FX, sub, "Stadium Dust Motes", fl(0.95, 0.94, 0.88, 0.14), "Accent", O_CS, S_RUNTIME, vf, "line 236 (CreateAmbientMotes)", "StadiumDustMotes particle system",
        "Floating warm-white stadium dust motes in a 44x9x52 m volume around the pitch (alpha 0.14; 24/s x quality scale).")
    add(CAT_FX, SEC_FX, sub, "Rain Streak Start Color", fl(0.75, 0.83, 0.92, 0.36), "Secondary", O_CS, S_RUNTIME, vf, "line 264 (CreateRainSystem)", "WeatherLightRain particle system",
        "Cool blue-grey rain streak particle start colour (alpha 0.36), active only in LightRain preset (emission 0.65 x 900/s).")
    add(CAT_FX, SEC_FX, sub, "Rain Material Tint", fl(0.80, 0.88, 0.96, 0.45), "Secondary", O_CS, S_RUNTIME, vf, "line 311 (EnsureMaterials)", "CricketRainMat (runtime URP Particles/Unlit)",
        "Rain streak material _BaseColor tint (alpha 0.45) over the soft puff alpha texture.")
    add(CAT_FX, SEC_FX, sub, "Soft Puff Particle Material", hx("#FFFFFF"), "Utility", O_CS, S_RUNTIME, vf, "line 306 (EnsureMaterials)", "CricketPuffMat / CricketSoftPuff texture",
        "White particle material tint with radial alpha falloff (64x64 texture: RGB 1,1,1, alpha d^2(3-2d)); particle start colours supply the actual hues.")
    sub = "Tactical Ball Tracking Effects (BallTrackingSystem)"
    bt = "Assets/_Cricket/Scripts/Presentation/TacticalMap/BallTrackingSystem.cs"
    for nm, val, role, ln, usage in [
        ("Ball Glow - Delivery", (1.0, 0.25, 0.2, 0.90), "Accent", 41, "Tactical glowing halo around the ball while in flight/delivery state (red-orange, alpha 0.90)."),
        ("Ball Glow - Pitched", (1.0, 0.80, 0.1, 0.95), "Accent", 42, "Halo colour after the ball has pitched (amber, alpha 0.95); also bounce ring marker colour."),
        ("Ball Glow - Hit", (0.15, 0.95, 1.0, 0.95), "Accent", 43, "Halo colour after bat contact, ground/lofted hit (electric cyan, alpha 0.95)."),
        ("Ball Trajectory Trail - Start", (1.0, 0.35, 0.2, None), "Accent", 371, "Start of the trail LineRenderer gradient (orange-red at 0.25 alpha)."),
        ("Ball Trajectory Trail - End", (0.2, 0.95, 1.0, None), "Accent", 371, "End of the trail LineRenderer gradient (cyan at 0.95 alpha)."),
    ]:
        a = 1.0 if val[3] is None else val[3]
        add(CAT_FX, SEC_FX, sub, nm, fl(val[0], val[1], val[2], a), role, O_CS, S_RUNTIME, bt, "line " + str(ln), "BallTrackingSystem", usage, ("Gradient alpha keys 0.25 -> 0.95 omitted from main colour; see notes." if val[3] is None else ""))
    sub = "Tactical Player Role Markers (PlayerPositionTracker)"
    pt = "Assets/_Cricket/Scripts/Presentation/TacticalMap/PlayerPositionTracker.cs"
    for nm, val, role, ln, usage in [
        ("Role Marker - Striker", (0.1, 0.85, 1.0, 1.0), "Accent", 47, "Ground disc / label colour for the striker (cyan)."),
        ("Role Marker - Non-Striker", (0.35, 0.65, 1.0, 1.0), "Accent", 48, "Colour for the non-striker (sky blue)."),
        ("Role Marker - Bowler", (1.0, 0.45, 0.1, 1.0), "Accent", 49, "Colour for the bowler (orange; matches the bowler aim reticle)."),
        ("Role Marker - Wicketkeeper", (1.0, 0.85, 0.15, 1.0), "Accent", 50, "Colour for the wicketkeeper (gold-yellow)."),
        ("Role Marker - Fielder", (0.2, 0.95, 0.45, 1.0), "Accent", 51, "Colour for fielders (mint green)."),
    ]:
        add(CAT_FX, SEC_FX, sub, nm, fl(*val), role, O_CS, S_RUNTIME, pt, "line " + str(ln), "PlayerPositionTracker", usage)
    add(CAT_FX, SEC_FX, sub, "Role Marker Label White", hx("#FFFFFF"), "Utility", O_CS, S_RUNTIME, pt, "line 216", "PlayerPositionTracker", "World-space role label text colour (white).")
    add(CAT_FX, SEC_FX, sub, "Role Marker Label Outline", fl(0, 0, 0, 0.85), "Background", O_CS, S_RUNTIME, pt, "line 225", "PlayerPositionTracker", "Black 0.85-alpha outline around role labels for readability against turf (distance 1.5, -1.5).")
    sub = "Pitch Visualisation Overlay (CricketPitchVisualizer)"
    pv = "Assets/_Cricket/Scripts/Presentation/TacticalMap/CricketPitchVisualizer.cs"
    for nm, val, role, ln, usage in [
        ("Pitch Marking Lines", (1.0, 1.0, 1.0, 1.0), "Accent", 36, "White LineRenderer colour for pitch rectangle, bowling/popping/return creases in the tactical overlay."),
        ("Inner Fielding Circle", (1.0, 1.0, 1.0, 0.55), "Secondary", 37, "Translucent white 30-yard circle line (alpha 0.55)."),
        ("Boundary Line", (1.0, 0.85, 0.1, 0.90), "Accent", 38, "Gold boundary rope ring line in the tactical overlay (alpha 0.90)."),
    ]:
        add(CAT_FX, SEC_FX, sub, nm, fl(*val), role, O_CS, S_RUNTIME, pv, "line " + str(ln), "CricketPitchVisualizer", usage + " Overlay hidden unless tactical view is active.")
    sub = "Gameplay Indicators"
    add(CAT_FX, SEC_FX, sub, "Bowler Aim Reticle", fl(1.0, 0.55, 0.1, 1.0), "Accent", O_CS, S_RUNTIME,
        "Assets/_Cricket/Scripts/Gameplay/Bowling/BowlerInputController.cs", "line 188 (EnsureReticle)", "Bowler Pitch Reticle (URP/Unlit runtime cylinder)",
        "Orange flat disc projected on the pitch at the predicted bounce point while the bowler aims (hidden for AI bowling).")
    add(CAT_FX, SEC_FX, sub, "Fielder Placeholder Tint (fallback)", fl(0.85, 0.35, 0.2, 1.0), "Secondary", O_CS, S_SUPERSEDED,
        "Assets/_Cricket/Scripts/Gameplay/Fielding/FieldingManager.cs", "line 26 (fielderTint)", "FieldingManager fallback renderer tint",
        "Burnt-orange MPB tint for primitive capsule fielders when no CricketPlayerAppearanceApplier exists; with humanoid appearances + team kits this fallback is bypassed (only used if kit null and renderer without applier).")

    # =====================================================================
    # NOT PART OF VISIBLE PALETTE - data channels, gizmos, editor template, prototype scene
    # =====================================================================
    sub = "Crowd Vertex-Color Data Channels (masks, not visible colours)"
    cr = "Assets/CricketArena/Scripts/Visuals/StadiumCrowdRenderer.cs"
    for nm, val, ln, usage in [
        ("Vertex Mask - Shirt Channel (Red)", (1.0, 0.0, 0.0, 0.72), 371, "Marks spectator torso/sleeve vertices: shader weights instance shirt colour by vertex R (0.72)."),
        ("Vertex Mask - Skin Channel (Green)", (0.0, 1.0, 0.0, 0.92), 372, "Marks head/neck/hand vertices: shader weights instance skin colour by vertex G (0.92)."),
        ("Vertex Mask - Trouser Channel (Blue)", (0.0, 0.0, 1.0, 0.25), 373, "Marks pelvis/leg vertices: shader weights instance trouser colour by vertex B (0.25)."),
        ("Vertex Mask - Hair Channel (Blue-dominant)", (0.05, 0.05, 0.95, 0.98), 392, "Hair/cap dome vertices are weighted 95% toward the trouser colour (dark hair effect) plus ambient occlusion via alpha 0.98."),
    ]:
        add(CAT_FX, SEC_NONE, sub, nm, fl(*val), "Utility", O_CS, S_NONVIS, cr, "line " + str(ln) + " (BuildSpectatorMesh)", "Spectator_LOD0 / Spectator_LOD1 vertex colours",
            usage + " The literal RGB values are NOT rendered; Cricket/CrowdInstanced computes albedo = (shirt*R + skin*G + trouser*B)/(R+G+B).", "Data-only colour channel; excluded from visible palette.")
    sub = "Editor Gizmos (not rendered in game)"
    for nm, val, src, ln, usage in [
        ("Gizmo - Batter Stance", hx("#00FFFF"), "Assets/CricketArena/Scripts/Stadium/PitchAnchors.cs", 19, "Color.cyan sphere at the batter stance anchor (scene-view only)."),
        ("Gizmo - Bowler Run-up Start", fl(1.0, 0.9215686, 0.015686275), "Assets/CricketArena/Scripts/Stadium/PitchAnchors.cs", 20, "Color.yellow sphere at the bowler run-up start anchor (scene-view only; Unity Color.yellow = 1.0, 0.922, 0.016)."),
        ("Gizmo - Ball Release Point", hx("#FF0000"), "Assets/CricketArena/Scripts/Stadium/PitchAnchors.cs", 21, "Color.red sphere at the ball release point anchor (scene-view only)."),
        ("Gizmo - IK Target Green", hx("#008000"), "Assets/_Cricket/Scripts/Gameplay/Animation/CricketAnimationIK.cs", 152, "Color.green gizmo line/sphere for IK targets (scene-view only)."),
        ("Gizmo - IK Target Red", hx("#FF0000"), "Assets/_Cricket/Scripts/Gameplay/Animation/CricketAnimationIK.cs", 157, "Color.red gizmo line/sphere for IK targets (scene-view only)."),
    ]:
        add(CAT_FX, SEC_NONE, sub, nm, val, "Utility", O_CS, S_EDITOR, src, "line " + str(ln), os.path.basename(src), usage, "Editor Scene view gizmo; not part of the game's rendered palette.")
    sub = "Hidden / Transparent Material Markers"
    add(CAT_FX, SEC_NONE, sub, "HiddenSlot (invisible cutout)", fl(0.0, 0.0, 0.0, 0.0), "Utility", O_MAT, S_NONVIS, "Assets/_Cricket/Prefabs/Players/Materials/HiddenSlot.mat", "m_Colors._BaseColor (0,0,0,0)", "HiddenSlot.mat (Cricket/SlotHide)",
        "Discards every pixel (clip(-1), ColorMask 0) to hide overlapping sport-glove / unused slots; the black fully transparent value is never rendered.", "Non-visual sentinel colour.")
    sub = "Editor Template UI (TutorialInfo USS, not game UI)"
    for nm, h, src, ln, usage in [
        ("Readme Editor Link Blue (Dark)", hx("#7DA0FF"), "Assets/TutorialInfo/StyleSheets/ReadmeEditorDark.uss", "line 2 (--link-color)", "Link colour in Unity's auto-generated TutorialInfo Readme editor stylesheet (editor window only)."),
        ("Readme Editor Link Indigo (Light)", hx("#3C28D2"), "Assets/TutorialInfo/StyleSheets/ReadmeEditorLight.uss", "line 2 (--link-color)", "Link colour in the light TutorialInfo Readme editor stylesheet (editor window only)."),
        ("Readme Editor Link CSS Blue", hx("#0000FF"), "Assets/TutorialInfo/StyleSheets/ReadmeEditor.uss", "line 2 (--link-color: blue)", "CSS named colour 'blue' (#0000FF) in the base TutorialInfo Readme editor stylesheet (editor window only)."),
    ]:
        add(CAT_UI, SEC_NONE, sub, nm, h, "Utility", O_CS, S_EDITOR, src, ln, os.path.basename(src), usage, "Unity URP template tutorial window; not part of gameplay UI.")
    # Prototype scene / legacy material palette
    sub = "Graybox Prototype Scene & Legacy Flat Materials"
    pr = "Assets/_Cricket/Scenes/CricketPrototype.unity"
    for nm, val, role, src, loc, usage in [
        ("Prototype Ambient Sky", (0.55, 0.58, 0.62), "Secondary", pr, "RenderSettings.m_AmbientSkyColor", "Flat grey-blue ambient sky of the graybox prototype scene."),
        ("Prototype Ambient Equator", (0.114, 0.125, 0.133), "Secondary", pr, "RenderSettings.m_AmbientEquatorColor", "Unity default trilight equator ambient (unused in Flat ambient mode)."),
        ("Prototype Ambient Ground", (0.047, 0.043, 0.035), "Secondary", pr, "RenderSettings.m_AmbientGroundColor", "Unity default trilight ground ambient (unused in Flat ambient mode)."),
        ("Prototype Fog Grey", (0.5, 0.5, 0.5), "Background", pr, "RenderSettings.m_FogColor (fog disabled)", "Default grey fog colour (fog disabled in prototype scene)."),
        ("Prototype Camera Background", (0.19215687, 0.3019608, 0.4745098), "Background", pr, "Prototype Camera.m_BackGroundColor", "Muted blue solid-colour camera background of the graybox prototype."),
        ("Prototype Sun Light", (1.0, 1.0, 1.0), "Primary", pr, "Sun Light.m_Color (intensity 1.2, shadows off)", "Plain white directional light colour in the graybox prototype."),
    ]:
        add(CAT_UI, SEC_NONE, sub, nm, fl(*val), role, O_YAML, S_PROTO, src, loc, "CricketPrototype.unity (graybox)", usage, "Second enabled scene in Build Settings (graybox physics prototype), not the stadium match scene.")
    for nm, val, src, usage in [
        ("Prototype Player Blue", (0.08, 0.28, 0.72), "Assets/_Cricket/Materials/PlayerBlue.mat", "Saturated royal-blue player placeholder material of the graybox prototype; still referenced by the hidden legacy Batter/Bowler Placeholder renderers in the main scene."),
        ("Prototype Crease White", (0.9, 0.9, 0.82), "Assets/_Cricket/Materials/Crease.mat", "Warm off-white used for prototype creases, stumps and bails."),
        ("Legacy Animation Crease White", (0.92, 0.92, 0.85), "Assets/_Cricket/CricketAnimation/Materials/Crease.mat", "Flat off-white crease material in the legacy animation-pack materials (unreferenced)."),
        ("Legacy Animation Ball Red", (0.75, 0.07, 0.05), "Assets/_Cricket/CricketAnimation/Materials/BallRed.mat", "Flat red ball material on the legacy animation pack's RedCricketBall.prefab."),
    ]:
        add(CAT_GROUND if "Crease" in nm else (CAT_PLAYER if "Player" in nm else CAT_EQUIP), SEC_NONE, sub, nm, fl(*val), "Secondary", O_MAT, S_PROTO if "Prototype" in nm else S_ASSETPACK, src, "m_Colors._BaseColor", os.path.basename(src), usage)
