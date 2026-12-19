from palette_lib import *

PRESET_FIELD_META = [
    ("sunColor", "Sun Color", "Sun light colour"),
    ("skyTop", "Sky Zenith (Top)", "Skybox _SkyTopColor (zenith)"),
    ("skyMid", "Sky Mid", "Skybox _SkyMidColor (upper sky)"),
    ("skyHorizon", "Sky Horizon", "Skybox _SkyHorizonColor (horizon glow)"),
    ("skyGround", "Sky Ground Bounce", "Skybox _GroundColor (below-horizon ground bounce)"),
    ("sunDiscColor", "Sun Disc", "Skybox _SunDiscColor (solar disc)"),
    ("sunHaloColor", "Sun Halo", "Skybox _SunHaloColor (Mie halo / silver lining)"),
    ("cloudShadow", "Cloud Shadow Tint", "Skybox _CloudTint (shaded cloud colour)"),
    ("cloudLight", "Cloud Lit Color", "Skybox _CloudLightColor (sun-facing cloud colour)"),
    ("ambientSky", "Ambient Sky", "RenderSettings.ambientSkyColor (trilight ambient)"),
    ("ambientEquator", "Ambient Equator", "RenderSettings.ambientEquatorColor (horizon bounce)"),
    ("ambientGround", "Ambient Ground", "RenderSettings.ambientGroundColor (turf/ground bounce)"),
    ("fogColor", "Fog Color", "RenderSettings.fogColor (linear distance fog)"),
]

PRESET_ORDER = ["ClearAfternoon", "OvercastCloudy", "GoldenSunset", "DuskTwilight", "NightFloodlit", "LightRain"]

def parse_presets():
    path = os.path.join(ROOT, "Assets/CricketArena/Scripts/Visuals/CricketAtmosphereController.cs")
    lines = open(path, encoding="utf-8", errors="ignore").read().splitlines()
    states = {}
    cur = None
    in_default = False
    for idx, line in enumerate(lines, 1):
        m = re.search(r"case\s+CricketWeatherPreset\.(\w+)\s*:", line)
        if m:
            cur = m.group(1); in_default = False
            states.setdefault(cur, {"colors": {}, "lines": {}, "scalars": {}, "scalar_lines": {}})
        m2 = re.search(r"^\s*default\s*:", line)
        if m2 and "BuildState" not in line and idx > 520:
            in_default = True; cur = "ClearAfternoon"
            states.setdefault(cur, {"colors": {}, "lines": {}, "scalars": {}, "scalar_lines": {}})
        if cur is None or idx < 340 or idx > 565:
            continue
        mc = re.search(r"(\w+)\s*=\s*new Color\(([^)]*)\)", line)
        if mc:
            parts = [float(x.strip().rstrip("fF")) for x in mc.group(2).split(",")]
            if len(parts) == 3: parts.append(1.0)
            states[cur]["colors"][mc.group(1)] = parts
            states[cur]["lines"][mc.group(1)] = idx
            continue
        ms = re.search(r"(\w+)\s*=\s*([-0-9.]+)f?\s*,", line)
        if ms and ms.group(1) not in ("sunEuler", "windDirectionXZ"):
            try:
                states[cur]["scalars"][ms.group(1)] = float(ms.group(2))
                states[cur]["scalar_lines"][ms.group(1)] = idx
            except ValueError:
                pass
    return states

def build():
    gmap = load_guids()
    # =====================================================================
    # 5. STADIUM PALETTE (Category D - built environment)
    # =====================================================================
    sub = "Structure - Concrete & Masonry"
    add(CAT_STADIUM, SEC_STADIUM, sub, "Concrete Tint (_BaseColor)", fl(0.84, 0.85, 0.87), "Primary", O_MAT, S_ACTIVE, "Assets/CricketArena/Generated/Concrete.mat", "m_Colors._BaseColor", "Concrete.mat (BowlConcrete, Concrete Spectator Aisles, Stands)",
        "Light cool-grey tint multiplied over Concrete_Albedo.png for bowl concrete, spectator aisles and stands.")
    for h, pct, nm in [("#797D83", 41.536, "Mid Grey Concrete"), ("#7D8188", 27.067, "Lit Concrete"), ("#81858C", 12.259, "Concrete Highlight"), ("#73777D", 10.119, "Shaded Concrete")]:
        add(CAT_STADIUM, SEC_STADIUM, sub, "Concrete_Albedo.png - " + nm, tex_val(h), "Primary" if pct > 25 else "Secondary", O_TEX, S_ACTIVE,
            "Assets/CricketArena/Generated/Textures/Concrete_Albedo.png", "4-bit pixel cluster, " + str(pct) + "% of 262,144 px", "Concrete_Albedo.png (512x512, sRGB; mean #797D83)",
            "Sampled colour of the active concrete albedo texture (multiplied by each material's tint, e.g. #D6D9DE on Concrete.mat).")
    add(CAT_STADIUM, SEC_STADIUM, sub, "Concrete Albedo Seed (cool grey)", fl(0.47, 0.485, 0.51), "Primary", O_TEXSEED, S_ACTIVE, "Assets/CricketArena/Editor/CricketPbrTextureGenerator.cs", "line 276 (GenerateConcreteTextures)", "Concrete_Albedo.png generator",
        "Base cool-grey seed multiplied by tone 0.85-1.19 with formwork joints and pits.")
    add(CAT_STADIUM, SEC_STADIUM, sub, "Dark Concrete Tint", fl(0.44, 0.46, 0.49), "Secondary", O_MAT, S_ACTIVE, "Assets/CricketArena/Generated/Materials/DarkConcrete.mat", "m_Colors._BaseColor", "DarkConcrete.mat (BowlDarkConcrete renderer)",
        "Darker cool-grey tint over Concrete_Albedo/Normal on lower bowl fascia concrete.")
    add(CAT_STADIUM, SEC_STADIUM, sub, "Pavilion Stone Tint", fl(0.72, 0.71, 0.68), "Secondary", O_MAT, S_ACTIVE, "Assets/CricketArena/Generated/Materials/PavilionStone.mat", "m_Colors._BaseColor", "PavilionStone.mat (PavilionStone, RoofUndersideSoffit)",
        "Warm limestone-grey tint over Concrete_Albedo/Normal for the pavilion and roof soffit.")
    add(CAT_STADIUM, SEC_STADIUM, sub, "Pavilion Timber Tint", fl(0.48, 0.33, 0.19), "Accent", O_MAT, S_ACTIVE, "Assets/CricketArena/Generated/Materials/PavilionTimber.mat", "m_Colors._BaseColor", "PavilionTimber.mat (PavilionTimber, ExteriorTreeTrunks)",
        "Warm mid-brown timber tint over Willow_Albedo/Normal for pavilion cladding and exterior tree trunks.")
    add(CAT_STADIUM, SEC_STADIUM, sub, "Phase-1 Concrete (superseded)", fl(0.45, 0.47, 0.52), "Secondary", O_CS, S_SUPERSEDED, "Assets/CricketArena/Editor/StadiumMaterials.cs", "line 33 (Concrete)", "Phase-1 Concrete.mat", "Original concrete colour before the PBR pass overwrote Concrete.mat with #D6D9DE + Concrete_Albedo.png.")
    add(CAT_STADIUM, SEC_STADIUM, sub, "ConcreteShade (script-only)", fl(0.33, 0.34, 0.38), "Secondary", O_CS, S_SUPERSEDED, "Assets/CricketArena/Editor/StadiumMaterials.cs", "line 34 (ConcreteShade)", "Phase-1 ConcreteShade.mat", "Darker concrete variant declared in StadiumMaterials; no ConcreteShade.mat asset exists in Generated/.")

    sub = "Structure - Metal, Roof & Glass"
    add(CAT_STADIUM, SEC_STADIUM, sub, "Metal Tint (_BaseColor)", fl(0.76, 0.78, 0.82), "Secondary", O_MAT, S_ACTIVE, "Assets/CricketArena/Generated/Metal.mat", "m_Colors._BaseColor", "Metal.mat (BowlMetalTrim, BroadcastCameraPlatforms)",
        "Light cool steel tint over BrushedSteel_Albedo/Normal (metallic 0.78, smoothness 0.44).")
    for h, pct, nm in [("#9CA4AB", 59.233, "Brushed Steel Mid"), ("#A2AAB2", 26.838, "Brushed Steel Highlight"), ("#979EA5", 9.351, "Brushed Steel Shade")]:
        add(CAT_STADIUM, SEC_STADIUM, sub, "BrushedSteel_Albedo.png - " + nm, tex_val(h), "Secondary", O_TEX, S_ACTIVE, "Assets/CricketArena/Generated/Textures/BrushedSteel_Albedo.png",
            "4-bit pixel cluster, " + str(pct) + "% of 262,144 px", "BrushedSteel_Albedo.png (512x512, sRGB; mean #9DA5AD)", "Sampled colour of the active brushed-steel albedo used by Metal.mat and RoofTruss.mat.")
    add(CAT_STADIUM, SEC_STADIUM, sub, "Brushed Steel Seed", fl(0.62, 0.65, 0.68), "Secondary", O_TEXSEED, S_ACTIVE, "Assets/CricketArena/Editor/CricketPbrTextureGenerator.cs", "line 300 (GenerateSteelTextures)", "BrushedSteel_Albedo.png generator", "Cool grey steel seed multiplied by streak/smudge shading 0.80-1.06.")
    add(CAT_STADIUM, SEC_STADIUM, sub, "Roof Metal Tint (_BaseColor)", fl(0.78, 0.82, 0.85), "Primary", O_MAT, S_ACTIVE, "Assets/CricketArena/Generated/RoofMetal.mat", "m_Colors._BaseColor", "RoofMetal.mat (Covered Stand Roof, RoofCladdingShell, Stand Columns)",
        "Pale blue-grey roof cladding tint over RoofCladding_Albedo/Normal (metallic 0.65, smoothness 0.46).")
    for h, pct, nm in [("#C4CCD4", 33.569, "Roof Cladding Cool Light"), ("#BBC3CA", 18.311, "Roof Cladding Mid"), ("#ACB2B9", 12.207, "Roof Cladding Shade"), ("#B4BCC3", 12.207, "Roof Cladding Rib Shade")]:
        add(CAT_STADIUM, SEC_STADIUM, sub, "RoofCladding_Albedo.png - " + nm, tex_val(h), "Primary" if pct > 25 else "Secondary", O_TEX, S_ACTIVE, "Assets/CricketArena/Generated/Textures/RoofCladding_Albedo.png",
            "4-bit pixel cluster, " + str(pct) + "% of 262,144 px", "RoofCladding_Albedo.png (512x512, sRGB; mean #B8BFC6)", "Sampled colour of the active corrugated roof cladding albedo (top exact #C6CDD5 9.16%).")
    add(CAT_STADIUM, SEC_STADIUM, sub, "Roof Cladding Seed", fl(0.76, 0.79, 0.82), "Primary", O_TEXSEED, S_ACTIVE, "Assets/CricketArena/Editor/CricketPbrTextureGenerator.cs", "line 327 (GenerateRoofCladdingTextures)", "RoofCladding_Albedo.png generator", "Pale blue-grey roof seed modulated by corrugation rib shade 0.59-1.02.")
    add(CAT_STADIUM, SEC_STADIUM, sub, "Roof Truss Tint (_BaseColor)", fl(0.28, 0.32, 0.36), "Secondary", O_MAT, S_ACTIVE, "Assets/CricketArena/Generated/RoofTruss.mat", "m_Colors._BaseColor", "RoofTruss.mat (8 structural renderers: trusses, pylons, scoreboard frames, etc.)",
        "Dark slate-steel tint over BrushedSteel_Albedo/Normal (metallic 0.75, smoothness 0.38) for roof trusses, floodlight pylons, scoreboard frames and LED housings.")
    add(CAT_STADIUM, SEC_STADIUM, sub, "Tinted Glass", fl(0.11, 0.18, 0.24), "Secondary", O_MAT, S_ACTIVE, "Assets/CricketArena/Generated/Materials/TintedGlass.mat", "m_Colors._BaseColor", "TintedGlass.mat (BowlSafetyGlass, PavilionGlass)",
        "Dark blue-grey tinted glass with metallic 0.18 and smoothness 0.90 so it reflects the sky/field.")
    add(CAT_STADIUM, SEC_STADIUM, sub, "Interior Glow Base", fl(0.24, 0.21, 0.16), "Secondary", O_MAT, S_ACTIVE, "Assets/CricketArena/Generated/Materials/InteriorGlow.mat", "m_Colors._BaseColor", "InteriorGlow.mat (PavilionInteriorGlow)",
        "Warm dim interior base colour for dressing-room / concourse glow surfaces.")
    add(CAT_STADIUM, SEC_STADIUM, sub, "Interior Glow Emission (HDR)", fl(1.35, 1.05, 0.65), "Accent", O_MAT, S_ACTIVE, "Assets/CricketArena/Generated/Materials/InteriorGlow.mat", "m_Colors._EmissionColor (HDR, >1)", "InteriorGlow.mat (PavilionInteriorGlow)",
        "Warm HDR emission (1.35, 1.05, 0.65) for concourse/vomitory/dressing-room interiors; blooms subtly under ACES.",
        "HDR value >1.0; hex shown is clamped preview. Linear emission colour (not an sRGB swatch).")
    add(CAT_STADIUM, SEC_STADIUM, sub, "Phase-1 Metal (superseded)", fl(0.62, 0.64, 0.67), "Secondary", O_CS, S_SUPERSEDED, "Assets/CricketArena/Editor/StadiumMaterials.cs", "line 37 (Metal)", "Phase-1 Metal.mat", "Original metal colour before foundation pass set #C2C7D1 + BrushedSteel textures.")
    add(CAT_STADIUM, SEC_STADIUM, sub, "Legacy RoofMetal Seed (VisualUpgrade)", fl(0.28, 0.34, 0.37), "Secondary", O_CS, S_SUPERSEDED, "Assets/CricketArena/Editor/CricketArenaVisualUpgrade.cs", "line 407 (ApplyMaterials)", "Legacy RoofMetal.mat seed", "Overwritten by foundation pass (0.78, 0.82, 0.85) + RoofCladding textures.")
    add(CAT_STADIUM, SEC_STADIUM, sub, "Legacy RoofTruss Seed (VisualUpgrade)", fl(0.20, 0.25, 0.27), "Secondary", O_CS, S_SUPERSEDED, "Assets/CricketArena/Editor/CricketArenaVisualUpgrade.cs", "line 408 (ApplyMaterials)", "Legacy RoofTruss.mat seed", "Overwritten by foundation pass (0.28, 0.32, 0.36) + BrushedSteel textures.")

    sub = "Seating & Cushions"
    add(CAT_STADIUM, SEC_STADIUM, sub, "Seat Teal", fl(0.06, 0.34, 0.38), "Primary", O_MAT, S_ACTIVE, "Assets/CricketArena/Generated/Materials/SeatTeal.mat", "m_Colors._BaseColor", "SeatTeal.mat (Seats_Teal renderer)",
        "Deep teal plastic seats (dominant seating colour, matches Meridian teal family).")
    add(CAT_STADIUM, SEC_STADIUM, sub, "Seat Slate", fl(0.14, 0.17, 0.22), "Secondary", O_MAT, S_ACTIVE, "Assets/CricketArena/Generated/Materials/SeatSlate.mat", "m_Colors._BaseColor", "SeatSlate.mat (Seats_Slate renderer)",
        "Dark slate-blue seats forming the neutral seating field.")
    add(CAT_STADIUM, SEC_STADIUM, sub, "Seat Gold", fl(0.76, 0.56, 0.14), "Accent", O_MAT, S_ACTIVE, "Assets/CricketArena/Generated/Materials/SeatGold.mat", "m_Colors._BaseColor", "SeatGold.mat (Seats_Gold renderer)",
        "Warm gold accent seats (matches Meridian gold family).")

    sub = "Sightscreen, Paint & Perimeter"
    add(CAT_STADIUM, SEC_STADIUM, sub, "Sightscreen Off-White", fl(0.92, 0.92, 0.89), "Accent", O_MAT, S_ACTIVE, "Assets/CricketArena/Generated/Sightscreen.mat", "m_Colors._BaseColor", "Sightscreen.mat (Sightscreen, SightscreenFace renderers)",
        "Bright architectural off-white sight screen behind both ends of the pitch (matte, smoothness 0.14) so the ball stays visible.")
    add(CAT_STADIUM, SEC_STADIUM, sub, "Sightscreen Phase-1 (superseded)", fl(0.91, 0.91, 0.88), "Accent", O_CS, S_SUPERSEDED, "Assets/CricketArena/Editor/StadiumMaterials.cs", "line 36 (Sightscreen)", "Phase-1 Sightscreen.mat", "Original sightscreen value; replaced by (0.92, 0.92, 0.89).")
    add(CAT_STADIUM, SEC_STADIUM, sub, "Perimeter Track Asphalt", fl(0.18, 0.19, 0.21), "Secondary", O_MAT, S_ACTIVE, "Assets/CricketArena/Generated/Materials/TrackAsphalt.mat", "m_Colors._BaseColor", "TrackAsphalt.mat (PerimeterTrack renderer)",
        "Dark asphalt tint over Concrete_Albedo/Normal for the perimeter track around the bowl.")
    add(CAT_STADIUM, SEC_STADIUM, sub, "Advertising Boards Blue", fl(0.05, 0.22, 0.62), "Primary", O_MAT, S_ACTIVE, "Assets/CricketArena/Generated/Boards.mat", "m_Colors._BaseColor", "Boards.mat (AdvertisingBoards renderer)",
        "Deep royal-blue flat colour of the static perimeter advertising boards (the planned Boards_Sponsor texture asset does not exist, so the flat tint renders).")
    add(CAT_STADIUM, SEC_STADIUM, sub, "Boundary Board Sponsor Blue (superseded)", fl(0.06, 0.13, 0.34), "Secondary", O_TEXSEED, S_SUPERSEDED, "Assets/CricketArena/Editor/CricketArenaVisualUpgrade.cs", "line 255 (Boards_Sponsor)", "Superseded sponsor-board texture panel 1",
        "Deep navy panel base of the planned Boards_Sponsor_Albedo texture; texture asset was never saved to Generated/, so the active Boards.mat renders flat #0D389E.")
    add(CAT_STADIUM, SEC_STADIUM, sub, "Boundary Board Sponsor Red (superseded)", fl(0.55, 0.08, 0.10), "Secondary", O_TEXSEED, S_SUPERSEDED, "Assets/CricketArena/Editor/CricketArenaVisualUpgrade.cs", "line 255 (Boards_Sponsor)", "Superseded sponsor-board texture panel 2", "Red panel base of the planned sponsor-board texture (not present on disk).")
    add(CAT_STADIUM, SEC_STADIUM, sub, "Boundary Board Sponsor Green (superseded)", fl(0.04, 0.30, 0.16), "Secondary", O_TEXSEED, S_SUPERSEDED, "Assets/CricketArena/Editor/CricketArenaVisualUpgrade.cs", "line 256 (Boards_Sponsor)", "Superseded sponsor-board texture panel 3", "Green panel base of the planned sponsor-board texture (not present on disk).")
    add(CAT_STADIUM, SEC_STADIUM, sub, "Boundary Board Sponsor Gold (superseded)", fl(0.85, 0.66, 0.05), "Accent", O_TEXSEED, S_SUPERSEDED, "Assets/CricketArena/Editor/CricketArenaVisualUpgrade.cs", "line 256 (Boards_Sponsor)", "Superseded sponsor-board texture panel 4", "Gold panel base of the planned sponsor-board texture (not present on disk).")
    add(CAT_STADIUM, SEC_STADIUM, sub, "Boundary Board Sponsor Text Band (superseded)", fl(0.93, 0.93, 0.94), "Secondary", O_TEXSEED, S_SUPERSEDED, "Assets/CricketArena/Editor/CricketArenaVisualUpgrade.cs", "line 264 (Boards_Sponsor)", "Superseded sponsor-board texture", "Off-white text band colour of the planned sponsor-board texture (not present on disk).")

    sub = "Exterior & Surroundings"
    add(CAT_STADIUM, SEC_STADIUM, sub, "Exterior Ground", fl(0.11, 0.16, 0.09), "Secondary", O_MAT, S_ACTIVE, "Assets/CricketArena/Generated/Materials/ExteriorGround.mat", "m_Colors._BaseColor", "ExteriorGround.mat (ExteriorGroundSkirt renderer)",
        "Dark olive-green terrain skirt around the stadium out to 340 m (matte, smoothness 0.06).")
    add(CAT_STADIUM, SEC_STADIUM, sub, "Skyline Tower", fl(0.20, 0.24, 0.30), "Background", O_MAT, S_ACTIVE, "Assets/CricketArena/Generated/Materials/SkylineTower.mat", "m_Colors._BaseColor", "SkylineTower.mat (CitySkylineSilhouettes renderer)",
        "Hazy blue-grey silhouette buildings of the stylised city skyline (metallic 0.25, smoothness 0.42).")
    add(CAT_STADIUM, SEC_STADIUM, sub, "Park Foliage", fl(0.11, 0.24, 0.09), "Secondary", O_MAT, S_ACTIVE, "Assets/CricketArena/Generated/Materials/ParkFoliage.mat", "m_Colors._BaseColor", "ParkFoliage.mat (ExteriorTreeCanopies renderer)",
        "Dark forest-green block foliage of trees surrounding the stadium exterior.")

    sub = "Floodlights & Volumetric Beams"
    add(CAT_STADIUM, SEC_STADIUM, sub, "Floodlight Lamp Base Tint", fl(0.92, 0.95, 1.0), "Accent", O_MAT, S_ACTIVE, "Assets/CricketArena/Generated/Materials/FloodlightLampArray.mat", "m_Colors._BaseColor", "FloodlightLampArray.mat (LampBank renderers)",
        "Cool white lamp-bank base tint; lamp emission is driven at runtime by CricketAtmosphereController.")
    add(CAT_STADIUM, SEC_STADIUM, sub, "Floodlight Lamp Emission (HDR, serialized)", fl(3.6, 3.8, 4.2), "Accent", O_MAT, S_ACTIVE, "Assets/CricketArena/Generated/Materials/FloodlightLampArray.mat", "m_Colors._EmissionColor (HDR)", "FloodlightLampArray.mat (LampBank renderers)",
        "Serialized HDR emission of the floodlight LED luminaire panels (blooms at night); at runtime replaced per-frame by the atmosphere controller lerp (0.18,0.20,0.22) to (3.6,3.8,4.1) x floodlightFactor.",
        "HDR values >1; hex is clamped preview. Linear emission colour.")
    add(CAT_STADIUM, SEC_STADIUM, sub, "Floodlight Beam Color (material)", fl(0.92, 0.95, 1.0, 0.10), "Accent", O_MAT, S_ACTIVE, "Assets/CricketArena/Generated/Materials/FloodlightBeam.mat", "m_Colors._BeamColor", "FloodlightBeam.mat (Cricket/VolumetricLightBeam; 4 VolumetricBeam renderers)",
        "Cool white translucent additive beam cone colour (alpha 0.10); material uses Blend SrcAlpha One. At runtime the controller overwrites with (0.90,0.94,1.0) and preset volumetricAlpha (0.045-0.12).",
        "Alpha is the beam strength; shader also applies Fresnel and axial fade.")
    add(CAT_STADIUM, SEC_STADIUM, sub, "Floodlight Beam Shader Default", fl(0.95, 0.97, 1.0, 0.16), "Accent", O_SHADER, S_SUPERSEDED, "Assets/CricketArena/Shaders/CricketVolumetricLightBeam.shader", "line 5 ([HDR] _BeamColor default)", "Cricket/VolumetricLightBeam",
        "Shader fallback default (HDR colour, alpha 0.16); overridden by FloodlightBeam.mat and at runtime by CricketAtmosphereController.", "Not applied in the active scene.")
    add(CAT_STADIUM, SEC_STADIUM, sub, "Legacy Lamp Material (unreferenced)", hx("#FFFFFF"), "Utility", O_MAT, S_SUPERSEDED, "Assets/CricketArena/Generated/Lamp.mat", "m_Colors._BaseColor; _EmissionColor = white x 1.5", "Lamp.mat (Phase-1, unreferenced)", "White lamp material with HDR white emission 1.5; replaced by FloodlightLampArray.mat + runtime controller and not referenced by the active scene.")

    sub = "LED Boards & Sponsor Atlas"
    add(CAT_STADIUM, SEC_STADIUM, sub, "LED Perimeter Base Tint", hx("#FFFFFF"), "Utility", O_MAT, S_ACTIVE, "Assets/CricketArena/Generated/Materials/LedPerimeter.mat", "m_Colors._BaseColor", "LedPerimeter.mat (PerimeterLedBoards, JumboScoreboardScreen_0/1)",
        "White tint over SponsorAtlas_Albedo.png on perimeter LED boards; jumbo screens share this material but swap a runtime 512x256 texture.")
    add(CAT_STADIUM, SEC_STADIUM, sub, "LED Ribbon Base Tint", fl(0.92, 0.96, 1.0), "Secondary", O_MAT, S_ACTIVE, "Assets/CricketArena/Generated/Materials/LedRibbon.mat", "m_Colors._BaseColor", "LedRibbon.mat (UpperBowlLedRibbon renderer)",
        "Cool white tint over SponsorAtlas_Albedo.png on the upper-bowl ribbon board.")
    add(CAT_STADIUM, SEC_STADIUM, sub, "LED Emission Tint (white)", hx("#FFFFFF"), "Utility", O_MAT, S_ACTIVE, "Assets/CricketArena/Generated/Materials/LedPerimeter.mat", "m_Colors._EmissionColor (also LedRibbon.mat)", "LedPerimeter.mat / LedRibbon.mat (Cricket/LedBoard)",
        "White emission multiplier; brightness comes from _DayEmission (1.28 / 1.15) and _NightEmission (2.35 / 2.0) scaled by global _CricketNightFactor.")
    add(CAT_STADIUM, SEC_STADIUM, sub, "LED Shader Default Flash Color", fl(1.0, 0.85, 0.2), "Accent", O_SHADER, S_SUPERSEDED, "Assets/CricketArena/Shaders/CricketLedBoard.shader", "line 16 (_FlashColor default); also serialized in LedPerimeter/LedRibbon.mat", "Cricket/LedBoard",
        "Default yellow event-flash colour stored in the LED shader/material; runtime StadiumLedBoardController overrides _FlashColor when a boundary/wicket event fires.", "Material value #FFD933 is serialized but replaced by MPB during events.")
    # SponsorAtlas seeds
    for nm, val, ln in [("Sponsor Panel 1 Background - Navy", (0.04, 0.12, 0.28), 474), ("Sponsor Panel 2 Background - Deep Red", (0.38, 0.05, 0.08), 475),
                        ("Sponsor Panel 3 Background - Deep Green", (0.04, 0.24, 0.16), 476), ("Sponsor Panel 4 Background - Charcoal", (0.08, 0.09, 0.13), 477),
                        ("Sponsor Panel 1 Accent - Gold", (0.95, 0.72, 0.12), 481), ("Sponsor Panel 2 Accent - Cream", (0.96, 0.94, 0.90), 482),
                        ("Sponsor Panel 3 Accent - Mint Green", (0.24, 0.86, 0.56), 483), ("Sponsor Panel 4 Accent - Sky Blue", (0.18, 0.72, 0.96), 484),
                        ("Sponsor Atlas Divider Seam", (0.02, 0.02, 0.03), 510), ("Sponsor Atlas Wordmark White", (0.97, 0.97, 0.98), 518)]:
        add(CAT_STADIUM, SEC_STADIUM, sub, "SponsorAtlas - " + nm, fl(*val), "Accent" if "Accent" in nm else "Primary", O_TEXSEED, S_ACTIVE, "Assets/CricketArena/Editor/CricketPbrTextureGenerator.cs",
            "line " + str(ln) + " (GenerateSponsorAtlas)", "SponsorAtlas_Albedo.png (2048x512)", "Seed colour of the four-panel MERIDIAN / REDCLIFF / PREMIER / CRICKET LED sponsor atlas; each panel gets LED trim borders, a diagonal stripe and pixel-font wordmark.")
    for h, pct, nm in [("#F7F7FA", 14.104, "Wordmark White"), ("#141721", 13.769, "Panel 4 Charcoal"), ("#610D14", 13.483, "Panel 2 Deep Red"), ("#0A3D29", 13.266, "Panel 3 Deep Green"), ("#0A1F47", 13.182, "Panel 1 Deep Navy")]:
        add(CAT_STADIUM, SEC_STADIUM, sub, "SponsorAtlas_Albedo.png - " + nm, tex_val(h), "Primary" if "Panel" in nm else "Secondary", O_TEX, S_ACTIVE, "Assets/CricketArena/Generated/Textures/SponsorAtlas_Albedo.png",
            "4-bit pixel cluster, " + str(pct) + "% of 1,048,576 px", "SponsorAtlas_Albedo.png (2048x512, sRGB)", "Sampled dominant colour of the LED sponsor atlas (mean #565F5D; exact top clusters include accent colours #F2B81F, #3DDB8F, #F5F0E6).")

    # ---- Crowd ----
    sub = "Crowd - Runtime Instanced Palette"
    cr = "Assets/CricketArena/Scripts/Visuals/StadiumCrowdRenderer.cs"
    shirts = [("Meridian Teal Shirt", (0.06, 0.34, 0.38), "Meridian teal"), ("Meridian Gold Shirt", (0.76, 0.56, 0.14), "Meridian gold"),
              ("Redcliff Crimson Shirt", (0.68, 0.14, 0.16), "Redcliff crimson"), ("Deep Navy Shirt", (0.11, 0.18, 0.36), "Deep navy"),
              ("Cream / White Shirt", (0.84, 0.85, 0.86), "Cream / white shirt"), ("Charcoal Slate Shirt", (0.22, 0.25, 0.30), "Charcoal slate"),
              ("Forest Green Shirt", (0.14, 0.36, 0.24), "Forest green"), ("Terracotta Shirt", (0.68, 0.32, 0.14), "Terracotta"),
              ("Burgundy Shirt", (0.42, 0.20, 0.34), "Burgundy"), ("Powder Blue Shirt", (0.56, 0.66, 0.78), "Powder blue")]
    for i, (nm, val, cmt) in enumerate(shirts):
        add(CAT_STADIUM, SEC_STADIUM, sub, "Spectator Shirt - " + nm, fl(*val), "Primary" if i < 3 else "Secondary", O_CS, S_RUNTIME, cr, "line " + str(159 + i) + " (supporterShirts array)", "StadiumCrowdRenderer.RebuildCrowdData",
            "Supporter shirt colour in the GPU-instanced crowd palette (" + cmt + "). ~42% of spectators are clustered by stadium quadrant into Meridian teal/gold or Redcliff crimson; each instance is further brightness-scaled 0.85-1.15 at runtime.")
    skins = [("Light Tan", (0.78, 0.59, 0.48)), ("Warm Tan", (0.66, 0.46, 0.35)), ("Medium Brown", (0.52, 0.34, 0.23)), ("Deep Brown", (0.36, 0.23, 0.16)), ("Fair", (0.84, 0.68, 0.57))]
    for i, (nm, val) in enumerate(skins):
        add(CAT_STADIUM, SEC_STADIUM, sub, "Spectator Skin - " + nm, fl(*val), "Secondary", O_CS, S_RUNTIME, cr, "line " + str(173 + i) + " (skinTones array)", "StadiumCrowdRenderer.RebuildCrowdData",
            "Randomly assigned spectator skin colour in the instanced crowd palette.")
    trousers = [("Dark Navy Trousers", (0.10, 0.12, 0.16)), ("Slate Trousers", (0.15, 0.18, 0.24)), ("Brown Trousers", (0.24, 0.22, 0.19)), ("Blue-Grey Trousers", (0.18, 0.22, 0.28))]
    for i, (nm, val) in enumerate(trousers):
        add(CAT_STADIUM, SEC_STADIUM, sub, "Spectator Trousers - " + nm, fl(*val), "Secondary", O_CS, S_RUNTIME, cr, "line " + str(182 + i) + " (trouserTones array)", "StadiumCrowdRenderer.RebuildCrowdData",
            "Randomly assigned spectator trouser colour in the instanced crowd palette (hair uses the same trouser assignment via vertex mask).")

    sub = "Crowd - Legacy & Superseded Materials"
    for nm, val, fn, usage in [("Legacy Crowd Blue (overwritten)", (0.12, 0.24, 0.36), "CrowdBlue.mat", "Legacy low-poly Crowd_0 renderer material tint (deep blue) overwritten by the VisualUpgrade crowd pass."),
                               ("Legacy Crowd Yellow (overwritten)", (0.55, 0.38, 0.12), "CrowdYellow.mat", "Legacy Crowd_1 renderer material tint (muted ochre)."),
                               ("Legacy Crowd Red (overwritten)", (0.43, 0.15, 0.15), "CrowdRed.mat", "Legacy Crowd_2 renderer material tint (muted red)."),
                               ("Legacy Crowd White (overwritten)", (0.58, 0.55, 0.48), "CrowdWhite.mat", "Legacy Crowd_3 renderer material tint (warm grey).")]:
        add(CAT_STADIUM, SEC_STADIUM, sub, nm, fl(*val), "Secondary", O_MAT, S_SUPERSEDED, "Assets/CricketArena/Generated/" + fn, "m_Colors._BaseColor", fn,
            usage + " Legacy Crowd objects remain serialized in the scene but are disabled by the AAA architecture pass; active crowd is drawn by StadiumCrowdRenderer.")
    for nm, val in [("Crowd Blue (Phase-1)", (0.12, 0.35, 0.80)), ("Crowd Yellow (Phase-1)", (0.95, 0.76, 0.10)), ("Crowd Red (Phase-1)", (0.75, 0.14, 0.14)), ("Crowd White (Phase-1)", (0.88, 0.88, 0.88)),
                    ("Crowd Green (Phase-1)", (0.16, 0.42, 0.26)), ("Crowd Orange (Phase-1)", (0.88, 0.42, 0.10)), ("Crowd Purple (Phase-1)", (0.38, 0.20, 0.55)), ("Crowd Teal (Phase-1)", (0.10, 0.52, 0.55))]:
        add(CAT_STADIUM, SEC_STADIUM, sub, nm, fl(*val), "Secondary", O_CS, S_SUPERSEDED, "Assets/CricketArena/Editor/StadiumMaterials.cs", "lines 46-53 (Crowd array)", "Phase-1 StadiumMaterials.Crowd",
            "Saturated 8-colour block-crowd palette of the original stadium builder; replaced by darker muted materials then by the runtime instanced crowd.")
    for nm, val in [("Crowd Blue (VisualUpgrade, overwritten again)", (0.12, 0.24, 0.36)), ("Crowd Yellow (VisualUpgrade)", (0.55, 0.38, 0.12)), ("Crowd Red (VisualUpgrade)", (0.43, 0.15, 0.15)), ("Crowd White (VisualUpgrade)", (0.58, 0.55, 0.48)),
                    ("Crowd Green (VisualUpgrade, not on disk)", (0.16, 0.32, 0.20)), ("Crowd Orange (VisualUpgrade, not on disk)", (0.52, 0.30, 0.09)), ("Crowd Purple (VisualUpgrade, not on disk)", (0.28, 0.16, 0.36)), ("Crowd Teal (VisualUpgrade, not on disk)", (0.09, 0.34, 0.36))]:
        if nm in ("Crowd Blue (VisualUpgrade, overwritten again)", "Crowd Yellow (VisualUpgrade)", "Crowd Red (VisualUpgrade)", "Crowd White (VisualUpgrade)"):
            continue  # already listed as the serialized legacy mats above
        add(CAT_STADIUM, SEC_STADIUM, sub, nm, fl(*val), "Secondary", O_CS, S_SUPERSEDED, "Assets/CricketArena/Editor/CricketArenaVisualUpgrade.cs", "lines 389-392 (crowd EnsureMaterial)", "VisualUpgrade crowd materials (not present in Generated/)",
            "Muted crowd material colours for green/orange/purple/teal variants; no corresponding material assets exist in Generated/.")

    # =====================================================================
    # 7. ENVIRONMENT PALETTE (Category D - environment, lighting, grading)
    # =====================================================================
    states = parse_presets()
    # Preset matrix entries
    for pname in PRESET_ORDER:
        st = states.get(pname, {})
        for field, label, usage in PRESET_FIELD_META:
            if field not in st["colors"]:
                continue
            r, g, b, a = st["colors"][field]
            add(CAT_STADIUM, SEC_ENV, "Weather Preset - " + pname, pname + " - " + label, fl(r, g, b, a), "Background" if field not in ("sunColor", "ambientEquator", "ambientGround") else "Secondary", O_CS, S_RUNTIME,
                "Assets/CricketArena/Scripts/Visuals/CricketAtmosphereController.cs", "BuildState(CricketWeatherPreset." + pname + "), line " + str(st["lines"][field]), "CricketAtmosphereController (" + pname + ")",
                usage + " while preset " + pname + " is active. Blended in over time by transitionSpeed 1.6.",
                "Dynamic preset value; applied by SetPreset / ApplyImmediate / CyclePreset (F5) and LerpState.")
    # Sky material serialized values
    sky_mat = "Assets/CricketArena/Generated/Materials/CricketAtmosphericSky.mat"
    for prop, nm, h in [("_SkyTopColor", "Sky Top Color (material serialized)", "#2159B8"), ("_SkyMidColor", "Sky Mid Color (material serialized)", "#5796DE"), ("_SkyHorizonColor", "Sky Horizon Color (material serialized)", "#B2D4ED"),
                        ("_GroundColor", "Ground Bounce Color (material serialized)", "#333D29"), ("_SunDiscColor", "Sun Disc Color (material serialized)", "#FFF2D1"), ("_SunHaloColor", "Sun Halo Color (material serialized)", "#FFDBA8"),
                        ("_CloudTint", "Cloud Shadow Tint (material serialized)", "#ADBDD1"), ("_CloudLightColor", "Cloud Lit Color (material serialized)", "#FFFCF5"), ("_CityGlowColor", "City Glow Color (material serialized, remote preset)", "#F29447")]:
        add(CAT_STADIUM, SEC_ENV, "Skybox Material - Serialized", nm, hx(h), "Background" if "Glow" not in nm else "Accent", O_MAT, S_ACTIVE, sky_mat, "m_Colors." + prop, "CricketAtmosphericSky.mat (Cricket/AtmosphericSky, skybox)",
            "Serialized skybox material colour; equals the ClearAfternoon preset values (except _CityGlowColor which is only used at dusk/night when cityGlow > 0). At runtime the controller writes every preset value into these properties.")
    # Shader defaults
    for prop, nm, val in [("_SkyTopColor", "Sky Shader Default Top", (0.14, 0.36, 0.72)), ("_SkyMidColor", "Sky Shader Default Mid", (0.35, 0.60, 0.88)), ("_SkyHorizonColor", "Sky Shader Default Horizon", (0.70, 0.82, 0.92)),
                          ("_GroundColor", "Sky Shader Default Ground", (0.18, 0.22, 0.16)), ("_SunDiscColor", "Sky Shader Default Sun Disc", (1.0, 0.94, 0.80)), ("_SunHaloColor", "Sky Shader Default Sun Halo", (1.0, 0.82, 0.56)),
                          ("_CloudTint", "Sky Shader Default Cloud Tint", (0.68, 0.74, 0.82)), ("_CloudLightColor", "Sky Shader Default Cloud Light", (1.0, 0.98, 0.94)), ("_CityGlowColor", "Sky Shader Default City Glow", (0.95, 0.58, 0.28))]:
        add(CAT_STADIUM, SEC_ENV, "Skybox Shader Defaults", nm, fl(*val), "Background" if "City" not in nm else "Accent", O_SHADER, S_SUPERSEDED, "Assets/CricketArena/Shaders/CricketAtmosphericSky.shader",
            "Properties block default for " + prop, "Cricket/AtmosphericSky",
            "Shader property default; overridden by CricketAtmosphericSky.mat and continuously by CricketAtmosphereController at runtime.", "Not applied in the active scene.")
    # Active scene RenderSettings
    add(CAT_STADIUM, SEC_ENV, "Active Scene RenderSettings", "Ambient Sky (serialized)", fl(0.52, 0.68, 0.90), "Secondary", O_YAML, S_ACTIVE, "Assets/CricketArena/Scenes/CricketPrototypeStadium.unity", "RenderSettings.m_AmbientSkyColor", "CricketPrototypeStadium scene",
        "Sky ambient bounce for Trilight GI (matches ClearAfternoon preset ambientSky).")
    add(CAT_STADIUM, SEC_ENV, "Active Scene RenderSettings", "Ambient Equator (serialized)", fl(0.38, 0.45, 0.34), "Secondary", O_YAML, S_ACTIVE, "Assets/CricketArena/Scenes/CricketPrototypeStadium.unity", "RenderSettings.m_AmbientEquatorColor", "CricketPrototypeStadium scene",
        "Green-tinted horizon bounce from turf/stands (matches ClearAfternoon preset ambientEquator).")
    add(CAT_STADIUM, SEC_ENV, "Active Scene RenderSettings", "Ambient Ground (serialized)", fl(0.22, 0.25, 0.17), "Secondary", O_YAML, S_ACTIVE, "Assets/CricketArena/Scenes/CricketPrototypeStadium.unity", "RenderSettings.m_AmbientGroundColor", "CricketPrototypeStadium scene",
        "Warm turf bounce from below (matches ClearAfternoon preset ambientGround).")
    add(CAT_STADIUM, SEC_ENV, "Active Scene RenderSettings", "Fog Color (serialized)", fl(0.68, 0.79, 0.90), "Background", O_YAML, S_ACTIVE, "Assets/CricketArena/Scenes/CricketPrototypeStadium.unity", "RenderSettings.m_FogColor (Linear fog 155-360 m)", "CricketPrototypeStadium scene",
        "Pale sky-blue distance haze for the far skyline beyond stands (matches ClearAfternoon preset fogColor).")
    add(CAT_STADIUM, SEC_ENV, "Active Scene RenderSettings", "Subtractive Shadow Color (serialized)", fl(0.42, 0.478, 0.627), "Utility", O_YAML, S_ACTIVE, "Assets/CricketArena/Scenes/CricketPrototypeStadium.unity", "RenderSettings.m_SubtractiveShadowColor", "CricketPrototypeStadium scene",
        "Unity default subtractive shadow tint (not used in URP forward pipeline; stored scene setting only).")
    add(CAT_STADIUM, SEC_ENV, "Active Scene Lights", "Sun Color (serialized, ClearAfternoon)", fl(1.0, 0.95, 0.87), "Primary", O_YAML, S_ACTIVE, "Assets/CricketArena/Scenes/CricketPrototypeStadium.unity", "Sun Light.m_Color (intensity 2.25)", "Sun (directional light)",
        "Warm afternoon sun colour; matches ClearAfternoon preset sunColor. Serialized sun intensity 2.25; runtime identical.")
    # StadiumLighting fallback
    sl = "Assets/CricketArena/Scripts/Stadium/StadiumLighting.cs"
    add(CAT_STADIUM, SEC_ENV, "Stadium Lighting Fixtures", "Floodlight Spot Color", fl(0.96, 0.98, 1.0), "Accent", O_CS, S_ACTIVE, "Assets/CricketArena/Editor/CricketStadiumArchitectureBuilder.cs", "line 866 (BuildInternationalFloodlights)", "FloodSpot_0..3 lights (intensity 34000, range 240)",
        "Cool white-blue spot light colour for the four main floodlight towers (only enabled at runtime when floodlightFactor > 0.02).")
    add(CAT_STADIUM, SEC_ENV, "Stadium Lighting Fixtures", "Roof Pod Light Color", fl(0.95, 0.97, 1.0), "Accent", O_CS, S_ACTIVE, "Assets/CricketArena/Editor/CricketStadiumArchitectureBuilder.cs", "line 893 (BuildInternationalFloodlights)", "RoofPod_0..7 lights (intensity 5200, scaled x0.12 in controller)",
        "Cool white roof-ring LED pod fill light colour (enabled with floodlights at night).")
    add(CAT_STADIUM, SEC_ENV, "Stadium Lighting Fixtures", "Concourse Point Light Color", fl(1.0, 0.88, 0.68), "Accent", O_CS, S_ACTIVE, "Assets/CricketArena/Editor/CricketStadiumArchitectureBuilder.cs", "line 968 (BuildConcourseAndTunnelLights)", "ConcourseLight_0..5 point lights",
        "Warm amber point-light colour for concourse/vomitory fill lights (intensity scaled by max(0.22, floodlightFactor)).")
    add(CAT_STADIUM, SEC_ENV, "Stadium Lighting Fixtures", "Floodlight Lamp Off Emission", fl(0.18, 0.20, 0.22), "Secondary", O_CS, S_RUNTIME, "Assets/CricketArena/Scripts/Visuals/CricketAtmosphereController.cs", "line 308 (lamp emission lerp start)", "LampBank material property block (_EmissionColor)",
        "Lamp emission colour when floodlights are off (floodlightFactor 0); lerps toward HDR (3.6, 3.8, 4.1) as floodlightFactor rises to 1.10 (night).")
    add(CAT_STADIUM, SEC_ENV, "Stadium Lighting Fixtures", "Floodlight Lamp Night Emission (runtime HDR)", fl(3.6, 3.8, 4.1), "Accent", O_CS, S_RUNTIME, "Assets/CricketArena/Scripts/Visuals/CricketAtmosphereController.cs", "line 308 (lamp emission lerp end)", "LampBank material property block (_EmissionColor)",
        "HDR lamp emission target at full floodlight factor (slightly different from the serialized material value 3.6, 3.8, 4.2).", "HDR values >1; hex is clamped preview.")
    add(CAT_STADIUM, SEC_ENV, "StadiumLighting Fallback", "Night Fallback Camera Background", fl(0.02, 0.03, 0.08), "Background", O_CS, S_SUPERSEDED, sl, "line 68 (Apply fallback)", "StadiumLighting (fallback only)", "Solid-colour camera background used only if no CricketAtmosphereController is present and nightMatch is true. Same value is serialized on Main Camera (clearFlags Skybox).")
    add(CAT_STADIUM, SEC_ENV, "StadiumLighting Fallback", "Night Fallback Ambient Sky", fl(0.10, 0.13, 0.20), "Secondary", O_CS, S_SUPERSEDED, sl, "line 73", "StadiumLighting (fallback only)", "Night ambient sky used only when no AtmosphereController is present.")
    add(CAT_STADIUM, SEC_ENV, "StadiumLighting Fallback", "Night Fallback Ambient Equator", fl(0.075, 0.09, 0.13), "Secondary", O_CS, S_SUPERSEDED, sl, "line 76", "StadiumLighting (fallback only)", "Night ambient equator used only when no AtmosphereController is present.")
    add(CAT_STADIUM, SEC_ENV, "StadiumLighting Fallback", "Night Fallback Ambient Ground", fl(0.025, 0.03, 0.045), "Secondary", O_CS, S_SUPERSEDED, sl, "line 79", "StadiumLighting (fallback only)", "Night ambient ground used only when no AtmosphereController is present.")
    add(CAT_STADIUM, SEC_ENV, "StadiumLighting Fallback", "Day Fallback Ambient Sky", fl(0.50, 0.65, 0.85), "Secondary", O_CS, S_SUPERSEDED, sl, "line 74", "StadiumLighting (fallback only)", "Day ambient sky duplicate in StadiumLighting fallback; ClearAfternoon preset uses ambientSky (0.52, 0.68, 0.90).")
    add(CAT_STADIUM, SEC_ENV, "StadiumLighting Fallback", "Day Fallback Ambient Equator", fl(0.36, 0.43, 0.30), "Secondary", O_CS, S_SUPERSEDED, sl, "line 77", "StadiumLighting (fallback only)", "Day ambient equator duplicate in StadiumLighting fallback.")
    add(CAT_STADIUM, SEC_ENV, "StadiumLighting Fallback", "Day Fallback Ambient Ground", fl(0.22, 0.24, 0.16), "Secondary", O_CS, S_SUPERSEDED, sl, "line 80", "StadiumLighting (fallback only)", "Day ambient ground duplicate in StadiumLighting fallback.")
    add(CAT_STADIUM, SEC_ENV, "StadiumLighting Fallback", "Fallback Fog Color", fl(0.66, 0.76, 0.85), "Background", O_CS, S_SUPERSEDED, sl, "line 85", "StadiumLighting (fallback only)", "Fog colour duplicate in StadiumLighting fallback; active fog is #ADC9E6 from ClearAfternoon preset.")
    # Main camera serialized background
    add(CAT_STADIUM, SEC_ENV, "Active Scene Camera", "Main Camera Background (serialized)", fl(0.02, 0.03, 0.08), "Background", O_YAML, S_ACTIVE, "Assets/CricketArena/Scenes/CricketPrototypeStadium.unity", "Main Camera.m_BackGroundColor (clearFlags=1 Skybox)", "Main Camera",
        "Serialized camera background colour; not visible while clear flags are Skybox (skybox always clears). Retained as fallback #050814.")
    # Superseded DaySky pass
    add(CAT_STADIUM, SEC_ENV, "Superseded DaySky Pass", "CricketDaySky Sky Tint (material serialized)", fl(0.72, 0.82, 0.91), "Background", O_MAT, S_SUPERSEDED, "Assets/CricketArena/Generated/CricketDaySky.mat", "m_Colors._SkyTint", "CricketDaySky.mat (Skybox/Procedural, unreferenced)",
        "Serialized sky tint of the older procedural day sky material; not referenced by the active scene skybox.")
    add(CAT_STADIUM, SEC_ENV, "Superseded DaySky Pass", "CricketDaySky Ground Color (material serialized)", fl(0.34, 0.36, 0.32), "Secondary", O_MAT, S_SUPERSEDED, "Assets/CricketArena/Generated/CricketDaySky.mat", "m_Colors._GroundColor", "CricketDaySky.mat (unreferenced)", "Serialized ground colour of the older procedural day sky material.")
    add(CAT_STADIUM, SEC_ENV, "Superseded DaySky Pass", "ApplyEnvironment Sky Tint (script value)", fl(0.62, 0.76, 0.93), "Background", O_CS, S_SUPERSEDED, "Assets/CricketArena/Editor/CricketArenaVisualUpgrade.cs", "line 521 (ApplyEnvironment)", "CricketDaySky intended value", "Intended _SkyTint written by the VisualUpgrade environment pass (not persisted in CricketDaySky.mat, which still holds 0.72,0.82,0.91).")
    add(CAT_STADIUM, SEC_ENV, "Superseded DaySky Pass", "ApplyEnvironment Ground Color (script value)", fl(0.30, 0.33, 0.26), "Secondary", O_CS, S_SUPERSEDED, "Assets/CricketArena/Editor/CricketArenaVisualUpgrade.cs", "line 522 (ApplyEnvironment)", "CricketDaySky intended value", "Intended _GroundColor from the VisualUpgrade environment pass (not persisted in material asset).")
    add(CAT_STADIUM, SEC_ENV, "Superseded DaySky Pass", "VisualUpgrade Ambient Sky", fl(0.50, 0.65, 0.85), "Secondary", O_CS, S_SUPERSEDED, "Assets/CricketArena/Editor/CricketArenaVisualUpgrade.cs", "line 530 (ApplyEnvironment)", "Superseded RenderSettings pass", "Earlier ambient sky written before the AtmosphereController system (scene now serializes ClearAfternoon ambientSky #85ADE6).")
    add(CAT_STADIUM, SEC_ENV, "Superseded DaySky Pass", "VisualUpgrade Ambient Equator", fl(0.36, 0.43, 0.30), "Secondary", O_CS, S_SUPERSEDED, "Assets/CricketArena/Editor/CricketArenaVisualUpgrade.cs", "line 531 (ApplyEnvironment)", "Superseded RenderSettings pass", "Earlier ambient equator.")
    add(CAT_STADIUM, SEC_ENV, "Superseded DaySky Pass", "VisualUpgrade Ambient Ground", fl(0.22, 0.24, 0.16), "Secondary", O_CS, S_SUPERSEDED, "Assets/CricketArena/Editor/CricketArenaVisualUpgrade.cs", "line 532 (ApplyEnvironment)", "Superseded RenderSettings pass", "Earlier ambient ground.")
    add(CAT_STADIUM, SEC_ENV, "Superseded DaySky Pass", "VisualUpgrade Fog Color", fl(0.66, 0.76, 0.85), "Background", O_CS, S_SUPERSEDED, "Assets/CricketArena/Editor/CricketArenaVisualUpgrade.cs", "line 536 (ApplyEnvironment)", "Superseded RenderSettings pass", "Earlier fog colour (0.66, 0.76, 0.85), 150-320 m.")
    add(CAT_STADIUM, SEC_ENV, "Superseded DaySky Pass", "VisualUpgrade Camera Background", fl(0.53, 0.70, 0.86), "Background", O_CS, S_SUPERSEDED, "Assets/CricketArena/Editor/CricketArenaVisualUpgrade.cs", "line 549 (ApplyEnvironment)", "Superseded camera pass", "Earlier Main Camera backgroundColor (not visible with Skybox clear flags).")
    add(CAT_STADIUM, SEC_ENV, "Superseded DaySky Pass", "VisualUpgrade Sun Color", fl(1.0, 0.96, 0.88), "Primary", O_CS, S_SUPERSEDED, "Assets/CricketArena/Editor/CricketArenaVisualUpgrade.cs", "line 579 (ApplyEnvironment)", "Superseded Sun pass", "Earlier sun colour (intensity 2.6); ClearAfternoon preset now uses (1.0, 0.95, 0.87) intensity 2.25.")
    # Post-processing grading
    vp = "Assets/Settings/CricketMatchVolume.asset"
    add(CAT_STADIUM, SEC_ENV, "Post-Processing Grading", "Split Toning - Shadows", fl(0.47, 0.50, 0.55), "Secondary", O_YAML, S_ACTIVE, vp, "SplitToning.shadows.m_Value (balance 6, shadows/midtones/highlights split)", "CricketMatchVolume (global Volume)",
        "Cool blue-grey tint applied to shadows and midtones by Split Toning.")
    add(CAT_STADIUM, SEC_ENV, "Post-Processing Grading", "Split Toning - Highlights", fl(0.54, 0.51, 0.47), "Accent", O_YAML, S_ACTIVE, vp, "SplitToning.highlights.m_Value", "CricketMatchVolume (global Volume)",
        "Warm highlight tint applied to highlights (cinematic teal-orange separation).")
    add(CAT_STADIUM, SEC_ENV, "Post-Processing Grading", "Color Filter", hx("#FFFFFF"), "Utility", O_YAML, S_ACTIVE, vp, "ColorAdjustments.colorFilter.m_Value", "CricketMatchVolume (ColorAdjustments)",
        "Neutral white colour filter (no tint); postExposure 0, contrast +11, saturation +8, hueShift 0.")
    add(CAT_STADIUM, SEC_ENV, "Post-Processing Grading", "Bloom Tint", hx("#FFFFFF"), "Utility", O_YAML, S_ACTIVE, vp, "Bloom.tint.m_Value", "CricketMatchVolume (Bloom)",
        "Neutral white bloom tint; threshold 1.18, intensity 0.16, scatter 0.65 (runtime shifts threshold/intensity toward night values).")
    add(CAT_STADIUM, SEC_ENV, "Post-Processing Grading", "Vignette Color", hx("#000000"), "Background", O_YAML, S_ACTIVE, vp, "Vignette.color.m_Value (intensity 0.09, smoothness 0.55)", "CricketMatchVolume (Vignette)",
        "Black vignette darkening at screen edges; intensity animates 0.09 to 0.22 in cinematic Replay/Boundary cameras.")
    add(CAT_STADIUM, SEC_ENV, "Post-Processing Grading", "Legacy VisualUpgrade Split Toning Shadows (superseded)", fl(0.47, 0.50, 0.55), "Utility", O_CS, S_SUPERSEDED, "Assets/CricketArena/Editor/CricketGraphicsFoundationBuilder.cs", "line 296", "CricketMatchVolume (matches serialized asset)", "Same values later persisted into CricketMatchVolume.asset by the foundation builder.")
