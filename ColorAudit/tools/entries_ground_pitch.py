from palette_lib import *

def build():
    R = "Source-declared (material asset property)"
    # =====================================================================
    # 1. GROUND PALETTE
    # =====================================================================
    sub = "Outfield / Turf"
    # Material tints (active scene)
    add(CAT_GROUND, SEC_GROUND, sub, "Turf Lush Tint (_LushColor)", fl(0.84, 0.95, 0.78), "Primary", O_MAT, S_ACTIVE,
        "Assets/CricketArena/Generated/Materials/TurfOutfield.mat", "m_Colors._LushColor", "TurfOutfield.mat (Cricket/TurfOutfield)",
        "Lush-turf end of the macro patch tint lerp; multiplies Grass_Albedo.png across the outfield.")
    add(CAT_GROUND, SEC_GROUND, sub, "Turf Dry Patch Tint (_DryPatchColor)", fl(0.96, 0.89, 0.62), "Secondary", O_MAT, S_ACTIVE,
        "Assets/CricketArena/Generated/Materials/TurfOutfield.mat", "m_Colors._DryPatchColor", "TurfOutfield.mat (Cricket/TurfOutfield)",
        "Warm dry-grass end of the macro patch tint lerp; creates subtle straw-coloured patches in the outfield.")
    add(CAT_GROUND, SEC_GROUND, sub, "Turf Sun Translucency Tint (_BacklitColor)", fl(0.42, 0.64, 0.18), "Accent", O_MAT, S_ACTIVE,
        "Assets/CricketArena/Generated/Materials/TurfOutfield.mat", "m_Colors._BacklitColor", "TurfOutfield.mat (Cricket/TurfOutfield)",
        "Additive back-lit grass-tip warmth when the sun is behind the turf; modulated by _BacklitStrength 0.18.")
    # shader defaults that differ from material override
    add(CAT_GROUND, SEC_GROUND, sub, "Turf Shader Default Lush Tint", fl(0.86, 0.96, 0.80), "Secondary", O_SHADER, S_SUPERSEDED,
        "Assets/CricketArena/Shaders/CricketTurfOutfield.shader", "line 11 (_LushColor default)", "Cricket/TurfOutfield",
        "Shader fallback default only; overridden by TurfOutfield.mat (_LushColor = #D6F2C7).", "Not applied in the active scene.")
    add(CAT_GROUND, SEC_GROUND, sub, "Turf Shader Default Dry Tint", fl(0.98, 0.91, 0.64), "Secondary", O_SHADER, S_SUPERSEDED,
        "Assets/CricketArena/Shaders/CricketTurfOutfield.shader", "line 12 (_DryPatchColor default)", "Cricket/TurfOutfield",
        "Shader fallback default only; overridden by TurfOutfield.mat (_DryPatchColor = #F5E39E).", "Not applied in the active scene.")
    add(CAT_GROUND, SEC_GROUND, sub, "Turf Wear Blend Color", fl(0.32, 0.30, 0.18), "Accent", O_SHADER, S_ACTIVE,
        "Assets/CricketArena/Shaders/CricketTurfOutfield.shader", "line 186 (hardcoded half3(0.32, 0.30, 0.18))", "Cricket/TurfOutfield",
        "Bare-soil wear tint blended into the turf around the bowler run-up and pitch apron (masked by _WearStrength 0.18, blend 0.42).")
    # procedural albedo seeds
    add(CAT_GROUND, SEC_GROUND, sub, "Grass Albedo Seed - Lush", fl(0.145, 0.325, 0.088), "Primary", O_TEXSEED, S_ACTIVE,
        "Assets/CricketArena/Editor/CricketPbrTextureGenerator.cs", "line 74 (GenerateTurfTextures)", "Grass_Albedo.png generator",
        "Lush ryegrass seed colour blended per-pixel into the generated Grass_Albedo.png texture.")
    add(CAT_GROUND, SEC_GROUND, sub, "Grass Albedo Seed - Deep", fl(0.095, 0.245, 0.062), "Primary", O_TEXSEED, S_ACTIVE,
        "Assets/CricketArena/Editor/CricketPbrTextureGenerator.cs", "line 75 (GenerateTurfTextures)", "Grass_Albedo.png generator",
        "Deep ryegrass seed colour blended per-pixel with the lush seed based on clump noise.")
    add(CAT_GROUND, SEC_GROUND, sub, "Grass Albedo Seed - Dry Tip", fl(0.28, 0.36, 0.13), "Accent", O_TEXSEED, S_ACTIVE,
        "Assets/CricketArena/Editor/CricketPbrTextureGenerator.cs", "line 77 (GenerateTurfTextures)", "Grass_Albedo.png generator",
        "Dry blade-tip tint mixed into the generated grass albedo on high blade-noise pixels (dryTip factor up to 0.14).")
    # sampled Grass_Albedo clusters
    for h, pct, nm in [("#214D15", 64.047, "Deep Green (dominant cluster)"), ("#245116", 27.742, "Mid Green"), ("#1F4913", 8.21, "Shadow Green")]:
        add(CAT_GROUND, SEC_GROUND, sub, "Grass_Albedo.png - " + nm, tex_val(h), "Primary" if "Deep" in nm else "Secondary", O_TEX, S_ACTIVE,
            "Assets/CricketArena/Generated/Textures/Grass_Albedo.png", "4-bit quantized pixel cluster, " + str(pct) + "% of 1,048,576 px", "Grass_Albedo.png (1024x1024, sRGB)",
            "Sampled dominant colour of the active outfield albedo texture (texture mean #224E15; top exact pixel #224E15 9.89%).",
            "Texture sample, not a material setting; rendered colour is further modified by TurfOutfield tints, lighting and ACES.")
    # grass blades
    add(CAT_GROUND, SEC_GROUND, sub, "Grass Blade Base Color", fl(0.125, 0.27, 0.072), "Primary", O_SHADER, S_ACTIVE,
        "Assets/CricketArena/Shaders/CricketGrassBlade.shader", "line 5 (_BaseColor default)", "Cricket/GrassBlade (runtime material 'CricketGrassBladeRuntime')",
        "Root colour of instanced 3D grass tufts drawn by CricketGrassRenderer (material built from shader defaults at runtime; no override).")
    add(CAT_GROUND, SEC_GROUND, sub, "Grass Blade Tip Color", fl(0.23, 0.43, 0.115), "Secondary", O_SHADER, S_ACTIVE,
        "Assets/CricketArena/Shaders/CricketGrassBlade.shader", "line 6 (_TipColor default)", "Cricket/GrassBlade (runtime material 'CricketGrassBladeRuntime')",
        "Tip colour of instanced grass blades and the additive subsurface translucency tint toward the sun.")
    # fallback generated Grass.mat
    add(CAT_GROUND, SEC_GROUND, sub, "Fallback Grass Material Tint", fl(0.82, 0.86, 0.80), "Secondary", O_MAT, S_SUPERSEDED,
        "Assets/CricketArena/Generated/Grass.mat", "m_Colors._BaseColor", "Grass.mat (legacy URP/Lit fallback)",
        "Base tint of the legacy generated Grass material (now textured with Grass_Detail.asset); not assigned to the active scene's Grass renderer.",
        "Generated/Grass.mat is unreferenced by scenes; active outfield uses TurfOutfield.mat.")
    add(CAT_GROUND, SEC_GROUND, sub, "Grass Detail Texture (legacy) - Mean", tex_val("#345A25"), "Secondary", O_TEX, S_SUPERSEDED,
        "Assets/CricketArena/Generated/Grass_Detail.asset", "mean of sampled RGBA32 pixels", "Grass_Detail.asset (512x512, embedded Texture2D)",
        "Visual-upgrade pass grass detail texture mean (clusters #345A25 36.0%, #3C642A 21.1%, #284B1C 18.5%); superseded by Grass_Albedo.png.",
        "Still referenced by fallback Generated/Grass.mat.")
    add(CAT_GROUND, SEC_GROUND, sub, "Mow-Stripe Grass Texture - Mean (legacy)", tex_val("#418228"), "Secondary", O_TEX, S_SUPERSEDED,
        "Assets/CricketArena/Generated/GrassTexture.asset", "mean of sampled RGBA32 pixels", "GrassTexture.asset (512x512, embedded Texture2D)",
        "Phase-1 procedural mow-stripe texture mean (clusters #3A7824 33.3%, #44872A 32.8%, #4C952E 18.1%); not referenced by active materials.")
    add(CAT_GROUND, SEC_GROUND, sub, "Mow-Stripe Light Seed (legacy)", fl(0.28, 0.55, 0.17), "Secondary", O_TEXSEED, S_SUPERSEDED,
        "Assets/CricketArena/Editor/StadiumMaterials.cs", "line 95 (GrassTexture)", "StadiumMaterials.GrassTexture()",
        "Light mowing-stripe seed colour multiplied by grain 0.9-1.1 in the original 512x512 GrassTexture.asset.")
    add(CAT_GROUND, SEC_GROUND, sub, "Mow-Stripe Dark Seed (legacy)", fl(0.23, 0.47, 0.14), "Secondary", O_TEXSEED, S_SUPERSEDED,
        "Assets/CricketArena/Editor/StadiumMaterials.cs", "line 96 (GrassTexture)", "StadiumMaterials.GrassTexture()",
        "Dark mowing-stripe seed colour multiplied by grain 0.9-1.1 in the original 512x512 GrassTexture.asset.")
    add(CAT_GROUND, SEC_GROUND, sub, "Legacy Grass Material (CricketAnimation)", fl(0.13, 0.35, 0.17), "Secondary", O_MAT, S_SUPERSEDED,
        "Assets/_Cricket/CricketAnimation/Materials/Grass.mat", "m_Colors._BaseColor", "Grass.mat (legacy, unreferenced)",
        "Flat green material declared/created by CricketAnimationBuilder and CricketPrototypeBuilder lineage; not referenced by scenes.")
    add(CAT_GROUND, SEC_GROUND, sub, "Prototype Outfield Green", fl(0.12, 0.32, 0.16), "Primary", O_MAT, S_PROTO,
        "Assets/_Cricket/Materials/Grass.mat", "m_Colors._BaseColor", "Grass.mat (graybox CricketPrototype scene)",
        "Outfield material of the graybox prototype scene Assets/_Cricket/Scenes/CricketPrototype.unity (created by CricketPrototypeBuilder.cs).")
    # animation asset pack outfield
    for h, pct, nm in [("#297827", 19.36, "Deep Green"), ("#45883A", 11.469, "Bright Green"), ("#3A8739", 10.597, "Mid Green"), ("#337827", 9.614, "Shaded Green")]:
        add(CAT_GROUND, SEC_GROUND, sub, "Outfield_Grass_Albedo.png - " + nm, tex_val(h), "Secondary", O_TEX, S_ASSETPACK,
            "Assets/CricketAnimation/Textures/Outfield_Grass_Albedo.png", "4-bit pixel cluster, " + str(pct) + "% of 262,144 px", "Outfield_Grass_Albedo.png (512x512)",
            "Sampled colour of the CricketAnimation pack's outfield albedo (mean #368034); used only by Mat_Outfield_Grass.mat in the separate animation pack.")
    # boundary area
    sub = "Boundary Area"
    add(CAT_GROUND, SEC_GROUND, sub, "Boundary Rope Tint (_BaseColor)", fl(0.94, 0.93, 0.91), "Secondary", O_MAT, S_ACTIVE,
        "Assets/CricketArena/Generated/BoundaryRope.mat", "m_Colors._BaseColor", "BoundaryRope.mat (URP/Lit + BoundaryRope_Albedo.png)",
        "Base tint of the padded boundary rope / cushion ring, multiplied with the braided navy-gold-cream BoundaryRope_Albedo texture.")
    add(CAT_GROUND, SEC_GROUND, sub, "Boundary Rope Seed - Navy", fl(0.08, 0.19, 0.38), "Primary", O_TEXSEED, S_ACTIVE,
        "Assets/CricketArena/Editor/CricketPbrTextureGenerator.cs", "line 424 (GenerateBoundaryRopeTextures)", "BoundaryRope_Albedo.png generator",
        "Accent block colour of the generated boundary-rope texture.")
    add(CAT_GROUND, SEC_GROUND, sub, "Boundary Rope Seed - Gold", fl(0.86, 0.65, 0.14), "Accent", O_TEXSEED, S_ACTIVE,
        "Assets/CricketArena/Editor/CricketPbrTextureGenerator.cs", "line 425 (GenerateBoundaryRopeTextures)", "BoundaryRope_Albedo.png generator",
        "Trim stripe colour of the generated boundary-rope texture.")
    add(CAT_GROUND, SEC_GROUND, sub, "Boundary Rope Seed - Cream", fl(0.92, 0.91, 0.86), "Secondary", O_TEXSEED, S_ACTIVE,
        "Assets/CricketArena/Editor/CricketPbrTextureGenerator.cs", "line 426 (GenerateBoundaryRopeTextures)", "BoundaryRope_Albedo.png generator",
        "Base body colour of the generated boundary-rope texture.")
    for h, pct, nm in [("#132D59", 22.786, "Navy Shadow"), ("#153163", 14.822, "Navy Lit"), ("#D7D5C9", 14.305, "Cream Bands"), ("#E9E6DA", 9.85, "Cream Highlight"), ("#C99821", 2.544, "Gold Trim")]:
        add(CAT_GROUND, SEC_GROUND, sub, "BoundaryRope_Albedo.png - " + nm, tex_val(h), "Primary" if "Navy" in nm else "Secondary", O_TEX, S_ACTIVE,
            "Assets/CricketArena/Generated/Textures/BoundaryRope_Albedo.png", "4-bit pixel cluster, " + str(pct) + "% of 65,536 px", "BoundaryRope_Albedo.png (512x128, sRGB)",
            "Sampled dominant colour of the active boundary rope texture (mean #7C8389).", "Texture sample; shader-lit, multiplied by BoundaryRope.mat tint.")
    add(CAT_GROUND, SEC_GROUND, sub, "Boundary Cushion Teal", fl(0.06, 0.36, 0.40), "Primary", O_MAT, S_ACTIVE,
        "Assets/CricketArena/Generated/Materials/CushionTeal.mat", "m_Colors._BaseColor", "CushionTeal.mat (BoundaryCushions_Teal renderer)",
        "Alternating teal boundary cushion pads around the outfield rope, on LeatherPad_Albedo/Normal textures.")
    add(CAT_GROUND, SEC_GROUND, sub, "Boundary Cushion Gold", fl(0.80, 0.60, 0.14), "Accent", O_MAT, S_ACTIVE,
        "Assets/CricketArena/Generated/Materials/CushionGold.mat", "m_Colors._BaseColor", "CushionGold.mat (BoundaryCushions_Gold renderer)",
        "Alternating gold sponsor cushion pads around the outfield rope, on LeatherPad_Albedo/Normal textures.")
    add(CAT_GROUND, SEC_GROUND, sub, "Boundary Rope Stripe - White (superseded)", fl(0.90, 0.90, 0.88), "Secondary", O_TEXSEED, S_SUPERSEDED,
        "Assets/CricketArena/Editor/CricketArenaVisualUpgrade.cs", "line 280 (BoundaryRope_Stripe)", "Superseded boundary-rope texture pass",
        "White foam tube seed of the older white/red striped boundary rope texture; replaced by BoundaryRope_Albedo.png (navy/gold/cream).")
    add(CAT_GROUND, SEC_GROUND, sub, "Phase-1 Boundary Rope White (superseded)", fl(0.95, 0.95, 0.95), "Secondary", O_CS, S_SUPERSEDED,
        "Assets/CricketArena/Editor/StadiumMaterials.cs", "line 32 (Rope)", "Phase-1 BoundaryRope.mat", "Original plain white boundary-rope material before the braided navy/gold/cream texture pass.")
    add(CAT_GROUND, SEC_GROUND, sub, "Boundary Rope Stripe - Red (superseded)", fl(0.62, 0.10, 0.12), "Accent", O_TEXSEED, S_SUPERSEDED,
        "Assets/CricketArena/Editor/CricketArenaVisualUpgrade.cs", "line 281 (BoundaryRope_Stripe)", "Superseded boundary-rope texture pass",
        "Red sponge-rubber stripe seed of the older boundary rope texture; replaced by the navy/gold/cream rope in the active scene.")

    # =====================================================================
    # 2. PITCH PALETTE
    # =====================================================================
    sub = "Pitch Surface"
    add(CAT_GROUND, SEC_PITCH, sub, "Pitch Tint (_BaseColor)", fl(0.96, 0.94, 0.90), "Primary", O_MAT, S_ACTIVE,
        "Assets/CricketArena/Generated/Materials/PitchPBR.mat", "m_Colors._BaseColor (also shader default line 8)", "PitchPBR.mat (Cricket/PitchSurface)",
        "Warm off-white tint multiplied with Pitch_Albedo.png in the Cricket/PitchSurface shader.")
    for h, pct, nm in [("#947954", 54.57, "Rolled Buff Clay (dominant)"), ("#8B724E", 13.644, "Mid Clay"), ("#856C4B", 10.293, "Shaded Clay"),
                       ("#8E7451", 7.38, "Warm Clay"), ("#796945", 7.278, "Clay / Stubble Mix"), ("#68663D", 2.038, "Grass-Edge Stubble"), ("#9C815B", 1.712, "Pale Dry Clay")]:
        add(CAT_GROUND, SEC_PITCH, sub, "Pitch_Albedo.png - " + nm, tex_val(h), "Primary" if pct > 20 else "Secondary", O_TEX, S_ACTIVE,
            "Assets/CricketArena/Generated/Textures/Pitch_Albedo.png", "4-bit pixel cluster, " + str(pct) + "% of 2,097,152 px", "Pitch_Albedo.png (1024x2048, sRGB)",
            "Sampled dominant colour of the active pitch albedo texture (mean #8D7450; top exact pixel #917551 2.31%).",
            "Texture sample; further multiplied by _BaseColor, crack/footmark darkening and lighting.")
    add(CAT_GROUND, SEC_PITCH, sub, "Pitch Seed - Fresh Clay", fl(0.56, 0.45, 0.31), "Primary", O_TEXSEED, S_ACTIVE,
        "Assets/CricketArena/Editor/CricketPbrTextureGenerator.cs", "line 129 (GeneratePitchTextures)", "Pitch_Albedo.png generator",
        "Fresh rolled-clay seed colour; lerped toward rolled-centre by the centre-band mask.")
    add(CAT_GROUND, SEC_PITCH, sub, "Pitch Seed - Rolled Centre", fl(0.62, 0.52, 0.37), "Secondary", O_TEXSEED, S_ACTIVE,
        "Assets/CricketArena/Editor/CricketPbrTextureGenerator.cs", "line 130 (GeneratePitchTextures)", "Pitch_Albedo.png generator",
        "Lighter rolled-clay colour used inside the centre corridor of the pitch texture.")
    add(CAT_GROUND, SEC_PITCH, sub, "Pitch Seed - Footmark Dust", fl(0.41, 0.32, 0.22), "Secondary", O_TEXSEED, S_ACTIVE,
        "Assets/CricketArena/Editor/CricketPbrTextureGenerator.cs", "line 131 (GeneratePitchTextures)", "Pitch_Albedo.png generator",
        "Dusty scuffed soil colour blended into bowler landing spots, crease footmarks and the centre wear band.")
    add(CAT_GROUND, SEC_PITCH, sub, "Pitch Seed - Grass Edge", fl(0.24, 0.35, 0.16), "Secondary", O_TEXSEED, S_ACTIVE,
        "Assets/CricketArena/Editor/CricketPbrTextureGenerator.cs", "line 132 (GeneratePitchTextures)", "Pitch_Albedo.png generator",
        "Sparse green stubble colour blended along the outer pitch margins in the pitch albedo.")
    add(CAT_GROUND, SEC_PITCH, sub, "Pitch Seed - Chalk Dust", fl(0.86, 0.85, 0.80), "Accent", O_TEXSEED, S_ACTIVE,
        "Assets/CricketArena/Editor/CricketPbrTextureGenerator.cs", "line 139 (GeneratePitchTextures)", "Pitch_Albedo.png generator",
        "Chalk-dust tint blended around popping/bowling crease lines inside the pitch albedo.")
    add(CAT_GROUND, SEC_PITCH, sub, "Pitch Edge Turf Color (_EdgeTurfColor)", fl(0.14, 0.29, 0.08), "Secondary", O_MAT, S_ACTIVE,
        "Assets/CricketArena/Generated/Materials/PitchPBR.mat", "m_Colors._EdgeTurfColor", "PitchPBR.mat (Cricket/PitchSurface)",
        "Turf colour blended at the outer apron of the pitch where the clay meets the outfield; _EdgeGrassBlend = 0.74.")
    add(CAT_GROUND, SEC_PITCH, sub, "Pitch Shader Default Edge Turf Color", fl(0.14, 0.28, 0.08), "Secondary", O_SHADER, S_SUPERSEDED,
        "Assets/CricketArena/Shaders/CricketPitch.shader", "line 14 (_EdgeTurfColor default)", "Cricket/PitchSurface",
        "Shader default only; overridden by PitchPBR.mat to (0.14, 0.29, 0.08).", "Not applied in the active scene.")
    sub = "Creases & Markings"
    add(CAT_GROUND, SEC_PITCH, sub, "Crease Paint", fl(0.95, 0.95, 0.92), "Accent", O_MAT, S_ACTIVE,
        "Assets/CricketArena/Generated/CreasePaint.mat", "m_Colors._BaseColor", "CreasePaint.mat (PoppingCrease, BowlingCrease, ReturnCrease, WideGuide, InnerCircle)",
        "Off-white matte paint for all crease lines, return creases, wide guide and the 30-yard inner-circle markers in the active scene.")
    add(CAT_GROUND, SEC_PITCH, sub, "White Paint (unreferenced)", fl(0.92, 0.93, 0.92), "Accent", O_MAT, S_SUPERSEDED,
        "Assets/CricketArena/Generated/Materials/WhitePaint.mat", "m_Colors._BaseColor", "WhitePaint.mat",
        "Chalk-white paint material created for AAA architecture pass; not referenced by any scene/material (creases use CreasePaint.mat).")
    sub = "Pitch - Superseded / Asset-Pack Variants"
    add(CAT_GROUND, SEC_PITCH, sub, "Pitch_Worn.asset - Mean (superseded)", tex_val("#886743"), "Secondary", O_TEX, S_SUPERSEDED,
        "Assets/CricketArena/Generated/Pitch_Worn.asset", "mean of sampled pixels (clusters #896743 68.7%, #916E47 16.1%, #795C3C 5.2%)", "Pitch_Worn.asset (512x1024, embedded Texture2D)",
        "Mean of the VisualUpgrade worn-pitch texture; referenced only by fallback Generated/PitchClay.mat, not by the active Pitch renderer.")
    add(CAT_GROUND, SEC_PITCH, sub, "Pitch_Worn Seed - Base (superseded)", fl(0.585, 0.455, 0.315), "Secondary", O_TEXSEED, S_SUPERSEDED,
        "Assets/CricketArena/Editor/CricketArenaVisualUpgrade.cs", "line 205 (BuildSurfaceAssets / Pitch_Worn)", "Superseded Pitch_Worn texture generator",
        "Base clay colour seed of the older Pitch_Worn texture (worn zones lerp toward 0.30, 0.42, 0.24 grass stubble).")
    add(CAT_GROUND, SEC_PITCH, sub, "PitchTexture.asset - Mean (legacy)", tex_val("#BA9E69"), "Secondary", O_TEX, S_SUPERSEDED,
        "Assets/CricketArena/Generated/PitchTexture.asset", "mean (clusters #B59A67 44.4%, #C2A56E 16.0%, #BDA16C 14.7%)", "PitchTexture.asset (256x1024, embedded Texture2D)",
        "Mean of the Stage-1 procedural clay pitch texture; not referenced by active materials.")
    add(CAT_GROUND, SEC_PITCH, sub, "PitchTexture Seed (legacy)", fl(0.74, 0.63, 0.42), "Secondary", O_TEXSEED, S_SUPERSEDED,
        "Assets/CricketArena/Editor/StadiumMaterials.cs", "line 118 (PitchTexture)", "StadiumMaterials.PitchTexture()",
        "Dry-clay base colour multiplied by shade 0.93-1.07 and wear darkening in the original PitchTexture.asset.")
    add(CAT_GROUND, SEC_PITCH, sub, "Legacy Animation Pitch Clay", fl(0.60, 0.45, 0.28), "Secondary", O_MAT, S_SUPERSEDED,
        "Assets/_Cricket/CricketAnimation/Materials/Pitch.mat", "m_Colors._BaseColor", "Pitch.mat (legacy, unreferenced)",
        "Flat clay material declared in CricketAnimationBuilder.cs; not referenced by scenes.")
    add(CAT_GROUND, SEC_PITCH, sub, "Prototype Pitch Clay", fl(0.58, 0.43, 0.27), "Primary", O_MAT, S_PROTO,
        "Assets/_Cricket/Materials/Pitch.mat", "m_Colors._BaseColor", "Pitch.mat (graybox CricketPrototype scene)",
        "Clay pitch material of the graybox prototype scene (CricketPrototypeBuilder.cs).")
    add(CAT_GROUND, SEC_PITCH, sub, "CricketPitch_Clay_Albedo.png - Mean (asset pack)", tex_val("#C6B188"), "Secondary", O_TEX, S_ASSETPACK,
        "Assets/CricketAnimation/Textures/CricketPitch_Clay_Albedo.png", "mean (clusters #C7A788 16.2%, #C7B687 13.2%, #BBA787 10.1%, #F8F8F8 3.5% crease lines)", "CricketPitch_Clay_Albedo.png (512x512)",
        "Mean of the CricketAnimation pack clay texture used by Mat_Pitch_Clay.mat (separate animation pack, not active match scene).")
