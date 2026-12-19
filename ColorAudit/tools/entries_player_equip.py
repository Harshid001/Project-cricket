from palette_lib import *

def build():
    PM = "Assets/_Cricket/Prefabs/Players/Materials/"
    EQ = "Assets/_Cricket/Art/Equipment/"
    # =====================================================================
    # 3. PLAYER PALETTE  (Category C)
    # =====================================================================
    # ---- Team kits ----
    sub = "Team Kit - Meridian Athletic Club"
    m = "Assets/_Cricket/Config/Teams/MeridianUniform.asset"
    add(CAT_PLAYER, SEC_PLAYER, sub, "Meridian Primary (Jersey / Pattern Base)", fl(0.09019608, 0.42352942, 0.4509804), "Primary", O_YAML, S_ACTIVE, m, "primary", "MeridianUniform.asset", "Deep teal primary jersey colour; also the jersey pattern texture base and crowd supporter colour.")
    add(CAT_PLAYER, SEC_PLAYER, sub, "Meridian Secondary (Trim / Chest Panels)", fl(0.9098039, 0.7372549, 0.40392157), "Accent", O_YAML, S_ACTIVE, m, "secondary", "MeridianUniform.asset", "Warm gold accent: collar, cuffs, jersey numbers, chest panels, trims, shoulder bands, identity-marker text.")
    add(CAT_PLAYER, SEC_PLAYER, sub, "Meridian Sleeves", fl(0.9098039, 0.7372549, 0.40392157), "Accent", O_YAML, S_ACTIVE, m, "sleeves", "MeridianUniform.asset", "Sleeve colour for the Meridian kit (identical value to Secondary gold).")
    add(CAT_PLAYER, SEC_PLAYER, sub, "Meridian Trousers", fl(0.13725491, 0.21960784, 0.22745098), "Secondary", O_YAML, S_ACTIVE, m, "trousers", "MeridianUniform.asset", "Dark blue-teal trousers for the Meridian kit.")
    add(CAT_PLAYER, SEC_PLAYER, sub, "Meridian Helmet", fl(0.07058824, 0.23137255, 0.25490198), "Secondary", O_YAML, S_ACTIVE, m, "helmet", "MeridianUniform.asset", "Deep teal batting helmet colour (also fallback colour for pad straps).")
    add(CAT_PLAYER, SEC_PLAYER, sub, "Meridian Gloves / Pads", fl(0.9490196, 0.92156863, 0.8666667), "Secondary", O_YAML, S_ACTIVE, m, "gloves", "MeridianUniform.asset", "Warm cream glove / pad colour for the Meridian kit.")
    add(CAT_PLAYER, SEC_PLAYER, sub, "Meridian Shoes", fl(0.09411765, 0.16078432, 0.16470589), "Secondary", O_YAML, S_ACTIVE, m, "shoes", "MeridianUniform.asset", "Very dark teal shoes for the Meridian kit.")

    sub = "Team Kit - Redcliff Comets"
    m = "Assets/_Cricket/Config/Teams/RedcliffUniform.asset"
    add(CAT_PLAYER, SEC_PLAYER, sub, "Redcliff Primary (Jersey / Pattern Base)", fl(0.54509807, 0.2, 0.2627451), "Primary", O_YAML, S_ACTIVE, m, "primary", "RedcliffUniform.asset", "Muted crimson / burgundy primary jersey colour; also jersey pattern base and crowd supporter colour.")
    add(CAT_PLAYER, SEC_PLAYER, sub, "Redcliff Secondary (Trim / Chest Hoop)", fl(0.9019608, 0.84705883, 0.7647059), "Accent", O_YAML, S_ACTIVE, m, "secondary", "RedcliffUniform.asset", "Warm ivory accent: chest hoop, collar, cuffs, numbers, trims and identity-marker text.")
    add(CAT_PLAYER, SEC_PLAYER, sub, "Redcliff Sleeves", fl(0.9019608, 0.84705883, 0.7647059), "Accent", O_YAML, S_ACTIVE, m, "sleeves", "RedcliffUniform.asset", "Sleeve colour for the Redcliff kit (identical value to Secondary ivory).")
    add(CAT_PLAYER, SEC_PLAYER, sub, "Redcliff Trousers", fl(0.20784314, 0.19607843, 0.22745098), "Secondary", O_YAML, S_ACTIVE, m, "trousers", "RedcliffUniform.asset", "Dark charcoal-plum trousers for the Redcliff kit.")
    add(CAT_PLAYER, SEC_PLAYER, sub, "Redcliff Helmet", fl(0.28235295, 0.1254902, 0.16862746), "Secondary", O_YAML, S_ACTIVE, m, "helmet", "RedcliffUniform.asset", "Dark wine batting helmet colour (also fallback colour for pad straps).")
    add(CAT_PLAYER, SEC_PLAYER, sub, "Redcliff Gloves / Pads", fl(0.9411765, 0.8980392, 0.83137256), "Secondary", O_YAML, S_ACTIVE, m, "gloves", "RedcliffUniform.asset", "Warm ivory glove / pad colour for the Redcliff kit.")
    add(CAT_PLAYER, SEC_PLAYER, sub, "Redcliff Shoes", fl(0.13333334, 0.14117648, 0.16862746), "Secondary", O_YAML, S_ACTIVE, m, "shoes", "RedcliffUniform.asset", "Near-black charcoal shoes for the Redcliff kit.")

    # Jersey pattern textures (sampled)
    sub = "Jersey Pattern Textures (sampled)"
    for h, pct, nm, src in [("#196E75", 75.563, "Meridian Teal Weave", "Assets/_Cricket/Config/Teams/MeridianJerseyPattern.asset"),
                            ("#1B7077", 10.765, "Meridian Teal Light Weave", "Assets/_Cricket/Config/Teams/MeridianJerseyPattern.asset"),
                            ("#EABE69", 11.922, "Meridian Gold Band", "Assets/_Cricket/Config/Teams/MeridianJerseyPattern.asset"),
                            ("#ECC06B", 1.75, "Meridian Gold Band Light", "Assets/_Cricket/Config/Teams/MeridianJerseyPattern.asset"),
                            ("#8D3545", 83.203, "Redcliff Crimson Weave", "Assets/_Cricket/Config/Teams/RedcliffJerseyPattern.asset"),
                            ("#8E3646", 20.808, "Redcliff Crimson (top exact pixel)", "Assets/_Cricket/Config/Teams/RedcliffJerseyPattern.asset"),
                            ("#E8DAC5", 16.797, "Redcliff Ivory Chest Hoop", "Assets/_Cricket/Config/Teams/RedcliffJerseyPattern.asset")]:
        add(CAT_PLAYER, SEC_PLAYER, sub, "Jersey Pattern - " + nm, tex_val(h), "Primary" if "Weave" in nm or "Crimson" in nm else "Accent", O_TEX, S_ACTIVE,
            src, ("4-bit pixel cluster, " + str(pct) + "%" if "top exact" not in nm else "most frequent exact pixel, 20.8%") + " of 65,536 px (RGBA32 embedded Texture2D)", os.path.basename(src),
            "Sampled colour of the generated jersey pattern texture (primary colour + weave brightening 0.02-0.075 / secondary accent band).",
            "These are generated from MeridianUniform/RedcliffUniform primary & secondary colours plus procedural weave brightening; not separate authoring inputs.")

    # ---- Player appearance profiles ----
    sub = "Player Profiles - Skin & Hair"
    players = [
        ("Ayaan_Roy", "Ayaan Roy", (0.5529412, 0.36078432, 0.24705882), (0.1254902, 0.08235294, 0.05882353)),
        ("Tomas_Vale", "Tomas Vale", (0.8156863, 0.63529414, 0.48235294), (0.3372549, 0.23137255, 0.1764706)),
        ("Jamil_Cruz", "Jamil Cruz", (0.41960785, 0.2627451, 0.19607843), (0.09019608, 0.07058824, 0.05882353)),
        ("Kofi_Mensah", "Kofi Mensah", (0.4392157, 0.2784314, 0.18431373), (0.09019608, 0.07058824, 0.05490196)),
        ("Ravi_Sen", "Ravi Sen", (0.6784314, 0.4745098, 0.34117648), (0.12941177, 0.09019608, 0.0627451)),
        ("Mateo_Silva", "Mateo Silva", (0.7764706, 0.54509807, 0.40392157), (0.23137255, 0.14117648, 0.09803922)),
        ("Dev_Nair", "Dev Nair", (0.6627451, 0.4627451, 0.32941177), (0.14509805, 0.101960786, 0.078431375)),
        ("Elias_Okoro", "Elias Okoro", (0.5254902, 0.3372549, 0.21960784), (0.101960786, 0.07058824, 0.050980393)),
    ]
    for pid, pname, skin, hair in players:
        src = "Assets/_Cricket/Config/Players/" + pid + ".asset"
        add(CAT_PLAYER, SEC_PLAYER, sub, pname + " - Skin Tone", fl(*skin), "Primary", O_YAML, S_ACTIVE, src, "skinTone", "CricketPlayerAppearance (" + pid + ")",
            "Player skin tone applied at runtime via MaterialPropertyBlock to skin/face/neck materials.")
        add(CAT_PLAYER, SEC_PLAYER, sub, pname + " - Hair Color", fl(*hair), "Secondary", O_YAML, S_ACTIVE, src, "hairColor (also facialHairColor)", "CricketPlayerAppearance (" + pid + ")",
            "Hair colour applied at runtime; identical value is serialized in facialHairColor for beard/moustache materials.")

    # ---- Character materials ----
    def pc(sub, name, val, role, mfile, loc, usage, notes="", status=S_ACTIVE, origin=O_MAT, src=None):
        add(CAT_PLAYER, SEC_PLAYER, sub, name, val, role, origin, status, src or (PM + mfile), loc, mfile, usage, notes)

    sub = "Character Materials - Ayaan Roy"
    pc(sub, "Ayaan Skin Base", fl(0.56, 0.37, 0.25), "Primary", "Ayaan_Roy_Skin_0.mat", "m_Colors._BaseColor", "Skin base colour on Cricket/CharacterSkin shader (serialized); runtime MPB overrides with profile SkinTone #8D5C3F.")
    pc(sub, "Ayaan Skin Details Tint", fl(0.08230515, 0.054380134, 0.0367433, 0.14697386), "Secondary", "Ayaan_Roy_Skin_details_2.mat", "m_Colors._BaseColor", "Dark detail tint multiplying the skin-details mesh (facial definition layer); alpha 0.147 is stored but ignored by opaque skin shader.")
    pc(sub, "Ayaan Eyes Tint", fl(0.84, 0.81, 0.78), "Secondary", "Ayaan_Roy_Eyes_3.mat", "m_Colors._BaseColor", "Warm grey-white tint for the eye atlas (Cricket/CharacterEye + EyeIris_Albedo.png); facial features are not recoloured by team kit.")
    pc(sub, "Ayaan Hair / Brows / Lashes", fl(0.08, 0.06, 0.05), "Secondary", "Ayaan_Roy_Hair_24.mat", "m_Colors._BaseColor", "Near-black brown hair, eyebrows and eyelashes (same value in Hair_24, Eyebrows_4, Eyelashes_5; runtime MPB overrides with profile HairColor #20150F).", "Also present on Ayaan_Roy_Eyebrows_4.mat and Ayaan_Roy_Eyelashes_5.mat.")
    pc(sub, "Ayaan Mouth / Tongue", fl(0.32, 0.13, 0.12), "Secondary", "Ayaan_Roy_Mouth_1.mat", "m_Colors._BaseColor", "Dark muted red for mouth interior and tongue (same value on Tongue_7.mat).")
    pc(sub, "Ayaan Teeth", fl(0.46, 0.43, 0.38), "Secondary", "Ayaan_Roy_Teeth_6.mat", "m_Colors._BaseColor", "Shaded warm grey teeth colour.")
    pc(sub, "Ayaan Shirt - Meridian Teal", fl(0.08, 0.38, 0.41), "Primary", "Ayaan_Roy_Football_shirt_9.mat", "m_Colors._BaseColor", "Teal jersey base colour on Cricket/CharacterCloth (serialized; runtime kit MPB + generated jersey pattern texture override the visible jersey).")
    pc(sub, "Ayaan Collar & Cuffs", fl(0.06, 0.28, 0.31), "Secondary", "Ayaan_Roy_Football_shirt_collar_and_cuffs_10.mat", "m_Colors._BaseColor", "Darker teal collar/cuff trim (serialized; runtime kit override uses team Secondary gold #E8BC67).")
    pc(sub, "Ayaan Trousers", fl(0.12, 0.19, 0.20), "Secondary", "Ayaan_Roy_Uniform_trousers_8.mat", "m_Colors._BaseColor", "Dark teal-charcoal trousers (serialized; runtime kit override uses Meridian trousers #23383A).")
    pc(sub, "Ayaan Jersey Number", fl(0.86, 0.70, 0.28), "Accent", "Ayaan_Roy_Jersey_number_12.mat", "m_Colors._BaseColor", "Gold jersey number / lettering colour on the character mesh.")
    pc(sub, "Ayaan Jersey Number Outline", fl(0.10, 0.14, 0.18), "Secondary", "Ayaan_Roy_Jersey_number_outline_11.mat", "m_Colors._BaseColor", "Dark navy outline around jersey numbers.")
    pc(sub, "Ayaan Arm Sleeve (_SleeveColor)", fl(0.05, 0.17, 0.19), "Secondary", "Ayaan_Roy_Arm_guards_18.mat", "m_Colors._SleeveColor", "Compression arm-sleeve colour actually read by Cricket/ArmSleeve shader (not affected by team MPB overrides).")
    pc(sub, "Ayaan Arm Sleeve Legacy _BaseColor", fl(0.06, 0.20, 0.22), "Utility", "Ayaan_Roy_Arm_guards_18.mat", "m_Colors._BaseColor", "Serialized _BaseColor on an ArmSleeve-shader material; the shader reads _SleeveColor, so this value does not render.", "Non-effective property value (kept in asset).")
    pc(sub, "Ayaan Sneaker Laces", fl(0.88, 0.72, 0.28), "Accent", "Ayaan_Roy_Sneaker_laces_22.mat", "m_Colors._BaseColor", "Gold sneaker laces.")
    pc(sub, "Ayaan Sneaker Leather (Teal)", fl(0.10, 0.20, 0.22), "Secondary", "Ayaan_Roy_Sneaker_leather_19.mat", "m_Colors._BaseColor", "Dark teal sneaker upper leather (same value on Sneaker_leather_23.mat).")
    pc(sub, "Ayaan Sneaker Midsole", fl(0.84, 0.84, 0.82), "Secondary", "Ayaan_Roy_Sneaker_midsole_20.mat", "m_Colors._BaseColor", "Off-white sneaker midsole.")
    pc(sub, "Ayaan Sneaker Outsole", fl(0.12, 0.13, 0.15), "Secondary", "Ayaan_Roy_Sneaker_outsole_21.mat", "m_Colors._BaseColor", "Near-black rubber outsole.")

    sub = "Character Materials - Elias Okoro"
    pc(sub, "Elias Skin Base", fl(0.36, 0.22, 0.15), "Primary", "Elias_Okoro_Skin_0.mat", "m_Colors._BaseColor", "Dark brown skin base colour (serialized); runtime MPB uses Elias profile SkinTone #865638.")
    pc(sub, "Elias Skin Details Tint", fl(0.12946825, 0.07911943, 0.053945057, 0.35963455), "Secondary", "Elias_Okoro_Skin_details_2.mat", "m_Colors._BaseColor", "Dark detail tint for the skin-details mesh; stored alpha 0.36 (ignored by opaque skin shader).")
    pc(sub, "Elias Goalkeeper Gloves Latex", fl(0.86, 0.85, 0.82), "Secondary", "Elias_Okoro_Goalkeeper_gloves_latex_13.mat", "m_Colors._BaseColor", "Off-white wicketkeeping glove latex (used as wicketkeeper glove material in the Elias prefab).")
    pc(sub, "Elias Wicketkeeping Glove Wrist Strap", fl(0.08, 0.34, 0.38), "Accent", "Elias_Okoro_Goalkeeper_gloves_wrist_strap_14.mat", "m_Colors._BaseColor", "Teal wrist strap on the wicketkeeping gloves.")
    # Elias shares Ayaan's hair/eyes/mouth/teeth/teal shirt/collar/trousers/numbers/sneaker colours (listed in duplicate map)

    sub = "Character Materials - Kofi Mensah"
    pc(sub, "Kofi Skin Base", fl(0.36, 0.22, 0.15), "Primary", "Kofi_Mensah_Skin_0.mat", "m_Colors._BaseColor", "Dark brown skin base colour (same serialized value as Elias; runtime MPB uses Kofi profile SkinTone #70472F).")
    pc(sub, "Kofi Skin Details Tint", fl(0.0529104, 0.0323341, 0.022045998, 0.14697386), "Secondary", "Kofi_Mensah_Skin_details_2.mat", "m_Colors._BaseColor", "Very dark detail tint for the skin-details mesh; stored alpha 0.147.")
    pc(sub, "Kofi Shirt - Redcliff Crimson", fl(0.50, 0.15, 0.19), "Primary", "Kofi_Mensah_Football_shirt_9.mat", "m_Colors._BaseColor", "Crimson jersey base colour on Cricket/CharacterCloth (serialized; runtime kit MPB + Redcliff pattern texture override the visible jersey).")
    pc(sub, "Kofi Collar & Cuffs", fl(0.36, 0.12, 0.15), "Secondary", "Kofi_Mensah_Football_shirt_collar_and_cuffs_10.mat", "m_Colors._BaseColor", "Darker wine collar/cuff trim (serialized; runtime kit override uses Redcliff Secondary ivory #E6D8C3).")
    pc(sub, "Kofi Trousers", fl(0.18, 0.17, 0.20), "Secondary", "Kofi_Mensah_Uniform_trousers_8.mat", "m_Colors._BaseColor", "Dark charcoal-plum trousers (serialized; runtime kit override uses Redcliff trousers #35323A).")
    pc(sub, "Kofi Arm Sleeve (_SleeveColor)", fl(0.11, 0.10, 0.12), "Secondary", "Kofi_Mensah_Arm_guards_13.mat", "m_Colors._SleeveColor", "Near-black compression arm-sleeve colour read by Cricket/ArmSleeve shader.")
    pc(sub, "Kofi Arm Sleeve Legacy _BaseColor", fl(0.14, 0.13, 0.16), "Utility", "Kofi_Mensah_Arm_guards_13.mat", "m_Colors._BaseColor", "Serialized _BaseColor on an ArmSleeve-shader material; shader reads _SleeveColor, so this does not render.", "Non-effective property value.")
    pc(sub, "Kofi Sneaker Leather (Dark Plum)", fl(0.18, 0.15, 0.17), "Secondary", "Kofi_Mensah_Sneaker_leather_14.mat", "m_Colors._BaseColor", "Dark charcoal-plum sneaker leather (same on Sneaker_leather_18.mat).")

    sub = "Character Materials - Shared"
    pc(sub, "Skin Subsurface Scatter Color", fl(0.76, 0.24, 0.14), "Accent", "Ayaan_Roy_Skin_0.mat", "m_Colors._SubsurfaceColor", "Warm dermal subsurface wrap colour in Cricket/CharacterSkin (same #C23D24 in all Skin_0 / Skin_details materials of Ayaan, Elias and Kofi).", "Also in Elias_Okoro_Skin_0.mat, Kofi_Mensah_Skin_0.mat and the three *_Skin_details_2.mat files.")
    pc(sub, "Cloth Sheen Tint", fl(0.35, 0.38, 0.40), "Utility", "Ayaan_Roy_Football_shirt_9.mat", "m_Colors._SheenTint", "Velvet grazing-angle sheen tint on Cricket/CharacterCloth and Cricket/ArmSleeve materials (same value #596166 across all cloth/sleeve/rib/glove/trouser materials).", "Value also carried as unused _SheenTint on non-cloth URP/Lit materials such as arm guards/gloves/straps.")
    add(CAT_PLAYER, SEC_PLAYER, sub, "Eye Iris Atlas Mean (sampled)", tex_val("#998E89"), "Secondary", O_TEX, S_ACTIVE,
        "Assets/CricketArena/Generated/Textures/EyeIris_Albedo.png", "mean of 262,144 px (top exact #998F8A 59.94%, clusters #998E89 98.92%, #8F8580 0.90%)", "EyeIris_Albedo.png (512x512, sRGB)",
        "Mean of the generated eye atlas; predominantly socket-shaded sclera with small iris/pupil regions.",
        "Texture sample; used by all three *_Eyes_3.mat via _BaseMap on Cricket/CharacterEye.")
    # Eye atlas generator seeds
    sub = "Eye Iris Texture Seeds"
    for nm, val, ln, usage in [
        ("Sclera Base", (0.60, 0.56, 0.54), 430, "Base sclera colour inside the generated eye atlas (softened so it is never blinding under floodlights)."),
        ("Sclera Vein Tint", (0.65, 0.50, 0.46), 432, "Edge-vein warm tint blended up to 25% toward the sclera rim."),
        ("Iris Deep Brown", (0.11, 0.065, 0.035), 442, "Deep brown iris fibre seed."),
        ("Iris Warm Hazel", (0.32, 0.19, 0.09), 443, "Warm hazel iris fibre highlight seed."),
        ("Iris Limbal Ring Dark", (0.05, 0.035, 0.025), 444, "Dark limbal ring colour around the iris."),
        ("Pupil Black", (0.015, 0.015, 0.02), 452, "Near-black pupil centre colour.")]:
        add(CAT_PLAYER, SEC_PLAYER, sub, "Eye Atlas Seed - " + nm, fl(*val), "Secondary", O_TEXSEED, S_ACTIVE,
            "Assets/CricketArena/Editor/CricketCharacterPbrUpgrader.cs", "line " + str(ln) + " (GenerateExactEyeIrisTexture)", "EyeIris_Albedo.png generator", usage)

    # ---- Runtime applier hardcoded colours ----
    sub = "Runtime Appearance Applier Constants"
    ap = "Assets/_Cricket/_Cricket"
    apf = "Assets/_Cricket/Scripts/Presentation/CricketPlayerAppearanceApplier.cs"
    add(CAT_PLAYER, SEC_PLAYER, sub, "Applier Iris / Pupil Fallback", fl(0.14, 0.09, 0.06), "Secondary", O_CS, S_RUNTIME, apf, "TryResolveColor · iris / pupil rule (method-name stable; line numbers shift with external edits)", "CricketPlayerAppearanceApplier.TryResolveColor",
        "Runtime material colour for renderers named iris/pupil when no authored texture bypasses recolouring.")
    add(CAT_PLAYER, SEC_PLAYER, sub, "Applier Sclera / Eyes Fallback", fl(0.92, 0.91, 0.89), "Secondary", O_CS, S_RUNTIME, apf, "TryResolveColor · eyes / sclera / eyeball rule", "CricketPlayerAppearanceApplier.TryResolveColor",
        "Runtime eye-white colour for eyes/sclera/eyeball renderers without authored atlas.")
    add(CAT_PLAYER, SEC_PLAYER, sub, "Applier Teeth Fallback", fl(0.90, 0.88, 0.84), "Secondary", O_CS, S_RUNTIME, apf, "TryResolveColor · teeth rule", "CricketPlayerAppearanceApplier.TryResolveColor",
        "Runtime teeth colour for teeth renderers without authored texture.")
    add(CAT_PLAYER, SEC_PLAYER, sub, "Applier Pad Strap Fallback (no team)", fl(0.18, 0.20, 0.20), "Secondary", O_CS, S_RUNTIME, apf, "TryResolveColor · pad strap fallback rule", "CricketPlayerAppearanceApplier.TryResolveColor",
        "Pad-strap colour used only when no team uniform resolves; with a team, pad straps use Team.Helmet.")
    add(CAT_PLAYER, SEC_PLAYER, sub, "Applier Pattern Recolour White", hx("#FFFFFF"), "Utility", O_CS, S_RUNTIME, apf, "ApplyMaterialColors · jersey pattern recolour block", "CricketPlayerAppearanceApplier.ApplyMaterialColors",
        "When a team jersey pattern texture is bound to the jersey material, _BaseColor is set to white so the pattern texture shows its authored team colours.")
    # Derived runtime formulas (recorded as notes; no single hex)
    add(CAT_PLAYER, SEC_PLAYER, sub, "Pads Rib Highlight (derived)", fl(0.752156, 0.747102, 0.740196), "Secondary", O_GEN, S_RUNTIME, apf, "TryResolveColor · Color.Lerp(team.Gloves, Color.white, 0.55)", "CricketPlayerAppearanceApplier.TryResolveColor",
        "Derived runtime highlight for raised pad ribs / glove back pads: 55% blend of Team.Gloves toward white. Value shown is for the active Meridian kit (#F2EBDD -> lerp).",
        "Dynamic formula; Redcliff gives a slightly different result (#F0E5D4 -> lerp).")
    add(CAT_PLAYER, SEC_PLAYER, sub, "Eyebrow / Eyelash Derived", fl(0.145098, 0.053333, 0.038, 1.0), "Secondary", O_GEN, S_RUNTIME, apf, "TryResolveColor · Color.Lerp(appearance.HairColor, Color.black, 0.35)", "CricketPlayerAppearanceApplier.TryResolveColor",
        "Derived brow/lash tint: 35% blend of the player's HairColor toward black; shown for Ayaan Roy (#20150F).", "Dynamic formula evaluated per player profile.")

    sub = "Character Materials - Source-Only Values & Defaults"
    add(CAT_PLAYER, SEC_PLAYER, sub, "Elias Arm Sleeve (source-only)", fl(0.06, 0.12, 0.22), "Secondary", O_CS, S_SUPERSEDED, "Assets/CricketArena/Editor/CricketCharacterPbrUpgrader.cs", "line 240 (sleeveCol ternary)", "CricketCharacterPbrUpgrader.UpgradeSkinnedRenderer",
        "Intended compression arm-sleeve colour for Elias Okoro when an arm-guard submesh exists; no Elias *_Arm_guards_*.mat asset exists in _Cricket/Prefabs/Players/Materials, so it is not applied in the current prefab.")
    add(CAT_PLAYER, SEC_PLAYER, sub, "CricketPlayerAppearance Default Skin", fl(0.48, 0.31, 0.22), "Secondary", O_CS, S_SUPERSEDED, "Assets/_Cricket/Scripts/Presentation/CricketPlayerAppearance.cs", "line 42 (field initializer skinTone)", "CricketPlayerAppearance default",
        "C# field default when a new PlayerAppearance asset is created; every shipped profile asset overrides skinTone with its own value.")
    add(CAT_PLAYER, SEC_PLAYER, sub, "CricketPlayerAppearance Default Hair", fl(0.12, 0.09, 0.07), "Secondary", O_CS, S_SUPERSEDED, "Assets/_Cricket/Scripts/Presentation/CricketPlayerAppearance.cs", "line 43-44 (hairColor / facialHairColor initializer)", "CricketPlayerAppearance default",
        "C# field default for hair and facial hair when a new PlayerAppearance asset is created; every shipped profile asset overrides it.")

    # ---- Legacy primitive proxy kit ----
    sub = "Legacy Primitive Proxy Kit (Generated/Player*.mat)"
    for nm, val, fn, usage in [
        ("Player Whites (Shirt / Sleeves)", (0.83, 0.82, 0.75), "PlayerWhites.mat", "Cream-white shirt, chest panel, sleeves and forearms on the legacy primitive player model."),
        ("Player Trim (Trousers)", (0.09, 0.20, 0.23), "PlayerTrim.mat", "Dark teal trousers/legs on the legacy primitive player model."),
        ("Player Pads / Gloves", (0.72, 0.69, 0.61), "PlayerPads.mat", "Warm grey-beige pads, gloves, gloves fingers and batting pads on the legacy primitive player model."),
        ("Player Skin", (0.48, 0.29, 0.19), "PlayerSkin.mat", "Medium brown face/neck skin on the legacy primitive player model."),
        ("Player Helmet / Shoes", (0.035, 0.065, 0.075), "PlayerHelmet.mat", "Near-black teal helmet, helmet peak and shoes on the legacy primitive player model."),
        ("Player Detail (Buttons / Straps / Guard)", (0.69, 0.72, 0.67), "PlayerDetail.mat", "Pale grey-green buttons, belt, shoe toes, pad straps and helmet guard on the legacy primitive player model."),
        ("Player Accent (Collar / Placket)", (0.16, 0.30, 0.30), "PlayerAccent.mat", "Muted teal collar and placket on the legacy primitive player model."),
    ]:
        add(CAT_PLAYER, SEC_PLAYER, sub, nm, fl(*val), "Secondary", O_MAT, S_ACTIVE, "Assets/CricketArena/Generated/" + fn, "m_Colors._BaseColor", fn,
            usage, "Present on the scene's 'Cricket Player Model' primitive proxy renderers; replaced visually when the Humanoid model prefab is instantiated.")

    # ---- CricketAnimation asset-pack player kits ----
    sub = "CricketAnimation Pack Kits (GLB material factors)"
    ga = "Assets/CricketAnimation/Models/"
    kit = [
        ("ODI / Batsman LH / Fielder Diving - Jersey Blue", 0.0, "#1A4CA8", "Jersey", ga + "Players/Cricket_Player_Base_ODIKit_Blue.glb", "ODI kit blue jersey across ODI base, Batsman LH and Fielder Diving GLBs."),
        ("ODI / Batsman LH / Fielder Diving - Trousers Blue", 0.0, "#143D8F", "Trousers", ga + "Players/Cricket_Player_Base_ODIKit_Blue.glb", "Deep blue trousers for the ODI / LH batsman / diving fielder kit."),
        ("ODI Accent - Amber", 0.0, "#F2AD0D", "Accent", ga + "Players/Cricket_Player_Base_ODIKit_Blue.glb", "Amber accent stripe/trim on ODI blue, Batsman LH and Fielder Diving models."),
        ("Green Kit - Jersey", 0.0, "#176B40", "Jersey", ga + "Bowler/Cricket_FastBowler.glb", "Forest green jersey on FastBowler, SpinBowler, Fielder Regular and Wicketkeeper GLBs."),
        ("Green Kit - Trousers", 0.0, "#125733", "Trousers", ga + "Bowler/Cricket_FastBowler.glb", "Darker forest green trousers on the green-kit models."),
        ("Green Kit Accent - Yellow", 0.0, "#F0D433", "Accent", ga + "Bowler/Cricket_FastBowler.glb", "Yellow accent on the green-kit animation models."),
        ("T20 Red Kit - Jersey", 0.0, "#B81F24", "Jersey", ga + "Players/Cricket_Player_Base_T20Kit_Red.glb", "Red T20 jersey on the T20 kit base model."),
        ("T20 Red Kit - Trousers", 0.0, "#29292E", "Trousers", ga + "Players/Cricket_Player_Base_T20Kit_Red.glb", "Charcoal trousers on the T20 red kit model."),
        ("T20 Red Kit Accent - Yellow", 0.0, "#F5D12E", "Accent", ga + "Players/Cricket_Player_Base_T20Kit_Red.glb", "Yellow accent on the T20 red kit model."),
        ("Test Kit - Whites", 0.0, "#F5F2EB", "Jersey", ga + "Players/Cricket_Player_Base_TestKit.glb", "Off-white Test jersey/trousers on the Test kit base model."),
        ("Test Kit Accent - Dark Green", 0.0, "#1A4C2E", "Accent", ga + "Players/Cricket_Player_Base_TestKit.glb", "Dark green accent on the Test kit model."),
        ("RH Batsman / Non-Striker - Whites", 0.0, "#F2F0E8", "Jersey", ga + "Batsman/Cricket_Batsman_RH.glb", "White jersey/trousers on the RH Batsman and Non-Striker GLBs."),
        ("RH Batsman / Non-Striker - Navy Accent", 0.0, "#143D7A", "Accent", ga + "Batsman/Cricket_Batsman_RH.glb", "Navy accent on the RH Batsman and Non-Striker GLBs."),
        ("Umpire - White Shirt", 0.0, "#F2F2F5", "Jersey", ga + "Umpire/Cricket_Umpire.glb", "Off-white umpire shirt (and shoes on most models)."),
        ("Umpire - Charcoal Trousers / Accent", 0.0, "#242933", "Trousers", ga + "Umpire/Cricket_Umpire.glb", "Charcoal trousers and accent on the Umpire GLB."),
        ("Kit Common - Shoes", 0.0, "#F2F2F5", "Secondary", ga + "Players/Cricket_Player_Base_ODIKit_Blue.glb", "Off-white shoes shared by all 12 player/umpire GLBs."),
        ("Kit Common - Protective Gear", 0.0, "#F0F0EB", "Secondary", ga + "Players/Cricket_Player_Base_ODIKit_Blue.glb", "Off-white pads/gloves gear shared by all 12 player/umpire GLBs."),
    ]
    for nm, _, h, part, srcp, usage in kit:
        add(CAT_PLAYER, SEC_PLAYER, sub, nm, hx(h), "Primary" if part in ("Jersey", "Trousers") else ("Accent" if part == "Accent" else "Secondary"), O_GLTF, S_ASSETPACK,
            srcp, "materials[*].pbrMetallicRoughness.baseColorFactor (shown as raw 0-1 x 255 hex)", os.path.basename(srcp),
            usage + " Referenced by CricketAnimation asset-pack prefabs only, not by the active stadium scene.",
            "glTF baseColorFactor is defined in linear space; the hex here is the raw stored factor x255 for comparison with source values. See Appendix G for the factor list.")
    sub = "CricketAnimation Pack Skin Tones (GLB)"
    for nm, h, srcp in [("Batsman LH Skin", "#D6A885", "Batsman/Cricket_Batsman_LH.glb"), ("Batsman RH / Test Skin", "#C28F6B", "Batsman/Cricket_Batsman_RH.glb"),
                        ("Non-Striker Skin", "#9E6E4F", "Batsman/Cricket_NonStriker_Batsman.glb"), ("Fast Bowler Skin", "#B88561", "Bowler/Cricket_FastBowler.glb"),
                        ("Spin Bowler Skin", "#AD7A5C", "Bowler/Cricket_SpinBowler.glb"), ("Fielder Diving Skin", "#946345", "Fielder/Cricket_Fielder_Diving.glb"),
                        ("Fielder Regular Skin", "#BD8A66", "Fielder/Cricket_Fielder_Regular.glb"), ("ODI Base Skin", "#A37352", "Players/Cricket_Player_Base_ODIKit_Blue.glb"),
                        ("T20 Red Base Skin", "#D1A17D", "Players/Cricket_Player_Base_T20Kit_Red.glb"), ("Umpire Skin", "#C79473", "Umpire/Cricket_Umpire.glb"),
                        ("Wicketkeeper Skin", "#CC9975", "Wicketkeeper/Cricket_Wicketkeeper.glb")]:
        add(CAT_PLAYER, SEC_PLAYER, sub, nm, hx(h), "Secondary", O_GLTF, S_ASSETPACK, ga + srcp, "materials[*].baseColorFactor (raw x255 hex)", os.path.basename(srcp),
            "Skin tone on the CricketAnimation asset-pack GLB; used only by the animation pack, not the active stadium scene.")
    sub = "CricketAnimation Pack Kit Textures (sampled)"
    for h, pct, nm, srcp in [("#144AA4", 42.496, "Team Blue Jersey Blue", "Kit_TeamBlue_Albedo.png"), ("#1C52AC", 25.488, "Team Blue Brighter Blue", "Kit_TeamBlue_Albedo.png"), ("#F2A900", 27.845, "Team Blue Amber Trim", "Kit_TeamBlue_Albedo.png"),
                             ("#12683C", 25.541, "Team Green Dark Green", "Kit_TeamGreen_Albedo.png"), ("#1C7246", 21.231, "Team Green Mid Green", "Kit_TeamGreen_Albedo.png"), ("#F0D434", 27.845, "Team Green Yellow Trim", "Kit_TeamGreen_Albedo.png"),
                             ("#EDEBE5", 33.59, "Test White Cloth", "Kit_TestWhite_Albedo.png"), ("#F4F2EC", 33.536, "Test White Cloth Light", "Kit_TestWhite_Albedo.png"), ("#183E2A", 4.883, "Test White Green Trim", "Kit_TestWhite_Albedo.png"),
                             ("#262A32", 27.794, "Umpire Charcoal Mid", "Kit_Umpire_Albedo.png"), ("#1A1E26", 22.485, "Umpire Charcoal Dark", "Kit_Umpire_Albedo.png"), ("#EBEBEB", 4.883, "Umpire White Trim", "Kit_Umpire_Albedo.png")]:
        add(CAT_PLAYER, SEC_PLAYER, sub, srcp.replace(".png", "") + " - " + nm, tex_val(h), "Primary" if "Trim" not in nm and "White" not in nm else "Accent", O_TEX, S_ASSETPACK,
            "Assets/CricketAnimation/Textures/" + srcp, "4-bit pixel cluster, " + str(pct) + "% of 262,144 px", srcp,
            "Sampled colour from the CricketAnimation pack kit texture (separate animation asset pack).")
    sub = "Legacy Flat Material Palette (unreferenced)"
    for nm, val, fn in [("Legacy Jersey Blue", (0.2, 0.4, 0.75), "Jersey.mat"), ("Legacy Player Skin", (0.6, 0.42, 0.32), "PlayerSkin.mat"), ("Legacy Pad White", (0.9, 0.9, 0.9), "Pad.mat"),
                        ("Legacy Glove White", (0.85, 0.85, 0.85), "Glove.mat"), ("Legacy Shoe Black", (0.1, 0.1, 0.1), "Shoe.mat"), ("Legacy Umpire Coat", (0.15, 0.15, 0.2), "UmpireCoat.mat")]:
        add(CAT_PLAYER, SEC_PLAYER, sub, nm, fl(*val), "Secondary", O_MAT, S_SUPERSEDED, "Assets/_Cricket/CricketAnimation/Materials/" + fn, "m_Colors._BaseColor", fn,
            "Flat colour material created by CricketAnimationBuilder.cs; not referenced by any scene or prefab.")
    # =====================================================================
    # 4. EQUIPMENT PALETTE (Category B)
    # =====================================================================
    sub = "Cricket Ball - Active Match Ball (Red Leather)"
    add(CAT_EQUIP, SEC_EQUIP, sub, "Match Ball Leather Tint", fl(0.58, 0.085, 0.075), "Primary", O_MAT, S_ACTIVE,
        "Assets/CricketArena/Generated/Materials/CricketBallLeather_AAA.mat", "m_Colors._BaseColor", "CricketBallLeather_AAA.mat (URP/Lit + BallLeather_Albedo.png)",
        "Deep red leather tint of the active match ball prefab (CricketBall.prefab), multiplied over BallLeather_Albedo.png. Runtime variant RedTest overrides with (0.56, 0.08, 0.07).")
    add(CAT_EQUIP, SEC_EQUIP, sub, "Match Ball Seam Tint (active material)", fl(0.88, 0.85, 0.76), "Secondary", O_MAT, S_ACTIVE,
        "Assets/CricketArena/Generated/Materials/CricketBallSeam_AAA.mat", "m_Colors._BaseColor", "CricketBallSeam_AAA.mat (Stitched Seam renderer)",
        "Cream thread tint of the stitched seam ring on the active ball prefab, with BoundaryRope_Normal as a bump map.")
    for h, pct, nm in [("#8A1214", 56.473, "Deep Leather Red"), ("#840F11", 19.955, "Shaded Leather Red"), ("#921315", 16.88, "Lit Leather Red"), ("#7C0E10", 3.789, "Quarter-Seam Groove")]:
        add(CAT_EQUIP, SEC_EQUIP, sub, "BallLeather_Albedo.png - " + nm, tex_val(h), "Primary" if pct > 20 else "Secondary", O_TEX, S_ACTIVE,
            "Assets/CricketArena/Generated/Textures/BallLeather_Albedo.png", "4-bit pixel cluster, " + str(pct) + "% of 262,144 px", "BallLeather_Albedo.png (512x512, sRGB)",
            "Sampled colour of the active ball leather albedo texture (mean #891113; top exact pixel #8B1013 3.19%).")
    add(CAT_EQUIP, SEC_EQUIP, sub, "Ball Leather Seed - Base", fl(0.46, 0.045, 0.055), "Primary", O_TEXSEED, S_ACTIVE,
        "Assets/CricketArena/Editor/CricketPbrTextureGenerator.cs", "line 241 (GenerateBallLeatherTextures)", "BallLeather_Albedo.png generator", "Darker base leather seed blended per pebble noise.")
    add(CAT_EQUIP, SEC_EQUIP, sub, "Ball Leather Seed - Lit", fl(0.62, 0.08, 0.09), "Primary", O_TEXSEED, S_ACTIVE,
        "Assets/CricketArena/Editor/CricketPbrTextureGenerator.cs", "line 241 (GenerateBallLeatherTextures)", "BallLeather_Albedo.png generator", "Lighter pebble-highlight leather seed.")
    add(CAT_EQUIP, SEC_EQUIP, sub, "Ball Leather Seed - Quarter Seam", fl(0.35, 0.05, 0.05), "Secondary", O_TEXSEED, S_ACTIVE,
        "Assets/CricketArena/Editor/CricketPbrTextureGenerator.cs", "line 242 (GenerateBallLeatherTextures)", "BallLeather_Albedo.png generator", "Dark groove colour along the equator quarter seam.")
    add(CAT_EQUIP, SEC_EQUIP, sub, "Ball Leather Seed - Scuff", fl(0.55, 0.24, 0.18), "Accent", O_TEXSEED, S_ACTIVE,
        "Assets/CricketArena/Editor/CricketPbrTextureGenerator.cs", "line 243 (GenerateBallLeatherTextures)", "BallLeather_Albedo.png generator", "Warm worn-leather scuff tint on one hemisphere.")
    sub = "Cricket Ball - Runtime Variants"
    bv = "Assets/CricketArena/Scripts/Visuals/CricketBallVisual.cs"
    add(CAT_EQUIP, SEC_EQUIP, sub, "Red Test Ball - Leather", fl(0.56, 0.08, 0.07), "Primary", O_CS, S_RUNTIME, bv, "line 68 (default / RedTest)", "CricketBallVisual.ApplyVariant", "Default match ball variant (enum 0, serialized on CricketBall.prefab): lacquered red Test leather.")
    add(CAT_EQUIP, SEC_EQUIP, sub, "Red Test Ball - Seam", fl(0.88, 0.85, 0.76), "Secondary", O_CS, S_RUNTIME, bv, "line 69", "CricketBallVisual.ApplyVariant", "Cream seam stitching of the RedTest ball variant.")
    add(CAT_EQUIP, SEC_EQUIP, sub, "White ODI Ball - Leather", fl(0.88, 0.87, 0.83), "Primary", O_CS, S_RUNTIME, bv, "line 58 (WhiteOdi)", "CricketBallVisual.ApplyVariant", "White ODI leather ball variant (enum 1); smoothness 0.56.")
    add(CAT_EQUIP, SEC_EQUIP, sub, "White ODI Ball - Seam", fl(0.14, 0.28, 0.16), "Accent", O_CS, S_RUNTIME, bv, "line 59", "CricketBallVisual.ApplyVariant", "Dark green seam of the White ODI ball variant.")
    add(CAT_EQUIP, SEC_EQUIP, sub, "Pink Day/Night Ball - Leather", fl(0.86, 0.28, 0.44), "Primary", O_CS, S_RUNTIME, bv, "line 63 (PinkDayNight)", "CricketBallVisual.ApplyVariant", "Pink day/night leather ball variant (enum 2); smoothness 0.64.")
    add(CAT_EQUIP, SEC_EQUIP, sub, "Pink Day/Night Ball - Seam", fl(0.14, 0.12, 0.14), "Secondary", O_CS, S_RUNTIME, bv, "line 64", "CricketBallVisual.ApplyVariant", "Dark charcoal seam of the Pink Day/Night ball variant.")
    add(CAT_EQUIP, SEC_EQUIP, sub, "Legacy SeamRed Material", fl(0.48, 0.035, 0.045), "Accent", O_MAT, S_SUPERSEDED, "Assets/CricketArena/Generated/SeamRed.mat", "m_Colors._BaseColor", "SeamRed.mat",
        "Old stitched-seam material from the VisualUpgrade pass; replaced on CricketBall.prefab by CricketBallSeam_AAA.mat and not referenced by scenes.")
    sub = "Cricket Ball - Legacy & Asset-Pack"
    add(CAT_EQUIP, SEC_EQUIP, sub, "Legacy Animation Red Ball", fl(0.75, 0.07, 0.05), "Primary", O_MAT, S_ASSETPACK, "Assets/_Cricket/CricketAnimation/Materials/BallRed.mat", "m_Colors._BaseColor", "BallRed.mat (RedCricketBall.prefab)",
        "Flat red for the legacy animation-pack red ball prefab (uses _BaseColor while _Color stays white).")
    add(CAT_EQUIP, SEC_EQUIP, sub, "Legacy Tennis Ball", fl(0.75, 0.85, 0.2), "Primary", O_MAT, S_ASSETPACK, "Assets/_Cricket/CricketAnimation/Materials/BallTennis.mat", "m_Colors._BaseColor", "BallTennis.mat (TennisCricketBall.prefab)", "Fluorescent yellow-green tennis ball material.")
    add(CAT_EQUIP, SEC_EQUIP, sub, "Legacy White Ball", hx("#FFFFFF"), "Primary", O_MAT, S_ASSETPACK, "Assets/_Cricket/CricketAnimation/Materials/BallWhite.mat", "m_Colors._BaseColor", "BallWhite.mat (WhiteCricketBall.prefab)", "Plain white ball material.")
    add(CAT_EQUIP, SEC_EQUIP, sub, "Prototype Red Ball", fl(0.72, 0.06, 0.04), "Primary", O_MAT, S_PROTO, "Assets/_Cricket/Materials/Ball.mat", "m_Colors._BaseColor", "Ball.mat (graybox prototype)", "Red ball material of the graybox prototype (CricketPrototypeBuilder.cs).")
    sub = "CricketAnimation Pack Balls (textures & factors)"
    for nm, h, usage in [("Pack Red Ball - Leather Base", "#98161A", "Dominant pixel (95.1%) of CricketBall_Red_Albedo.png; GLB factor #99141A."),
                         ("Pack Red Ball - Seam", "#F2EEE0", "Cream seam pixels (1.36%) of CricketBall_Red_Albedo.png; GLB seam factor #F2EDE0."),
                         ("Pack Red Ball - Stitch Red", "#7F0001", "Dark red stitch shading (3.53%) of CricketBall_Red_Albedo.png."),
                         ("Pack Tennis Ball - Base", "#C2DE2A", "Dominant pixel (95.1%) of CricketBall_Tennis_Albedo.png; GLB factor #C7E62E."),
                         ("Pack Tennis Ball - Seam", "#F5F5F0", "Cream seam pixels (1.36%) of CricketBall_Tennis_Albedo.png."),
                         ("Pack Tennis Ball - Stitch Shade", "#A9C511", "Darker tennis-ball stitch shading (3.53%)."),
                         ("Pack White Ball - Base", "#F0F0EC", "Dominant pixel (95.1%) of CricketBall_White_Albedo.png; GLB factor #F0F0EB."),
                         ("Pack White Ball - Green Seam", "#226030", "Green seam pixels (1.36%) of CricketBall_White_Albedo.png; GLB seam factor #266B33."),
                         ("Pack White Ball - Stitch Shade", "#D7D7D3", "Shaded white stitch pixels (3.53%).")]:
        srcp = {"Red": "CricketBall_Red_Albedo.png", "Tennis": "CricketBall_Tennis_Albedo.png", "White": "CricketBall_White_Albedo.png"}[nm.split()[1] if nm.split()[1] in ("Red", "Tennis", "White") else "Red"]
        add(CAT_EQUIP, SEC_EQUIP, sub, nm, tex_val(h), "Primary" if "Base" in nm else "Secondary", O_TEX, S_ASSETPACK, "Assets/CricketAnimation/Textures/" + srcp,
            "sampled exact/cluster pixel", srcp, usage + " Used only by the CricketAnimation pack materials Mat_Ball_*.mat.")
    add(CAT_EQUIP, SEC_EQUIP, sub, "Pack Ball Material Tint", hx("#FFFFFF"), "Utility", O_MAT, S_ASSETPACK, "Assets/CricketAnimation/Materials/Mat_Ball_Red.mat", "m_Colors._BaseColor", "Mat_Ball_*.mat (12 pack materials)",
        "White _BaseColor multiplier on the CricketAnimation pack materials; all colour comes from the texture maps.",
        "Pack material tints that are not pure white: Mat_Kit_TestWhite #F5F2EB, Mat_ProtectiveGear #F2F2F0, Mat_Stumps_Wood #F2E0B8 (listed below/adjacent).")
    add(CAT_EQUIP, SEC_EQUIP, sub, "Pack Stumps Wood Material Tint", fl(0.95, 0.88, 0.72), "Primary", O_MAT, S_ASSETPACK, "Assets/CricketAnimation/Materials/Mat_Stumps_Wood.mat", "m_Colors._BaseColor", "Mat_Stumps_Wood.mat",
        "Warm pale tint over CricketBat_Willow_Albedo.png for the CricketAnimation pack's stumps material.")
    add(CAT_EQUIP, SEC_EQUIP, sub, "Pack Protective Gear Material Tint", fl(0.95, 0.95, 0.94), "Primary", O_MAT, S_ASSETPACK, "Assets/CricketAnimation/Materials/Mat_ProtectiveGear.mat", "m_Colors._BaseColor", "Mat_ProtectiveGear.mat",
        "Off-white tint over Kit_TestWhite_Albedo.png for the CricketAnimation pack's protective gear material.")
    add(CAT_EQUIP, SEC_EQUIP, sub, "Pack Test Whites Material Tint", fl(0.96, 0.949, 0.921), "Primary", O_MAT, S_ASSETPACK, "Assets/CricketAnimation/Materials/Mat_Kit_TestWhite.mat", "m_Colors._BaseColor", "Mat_Kit_TestWhite.mat",
        "Warm off-white tint over Kit_TestWhite_Albedo.png for the CricketAnimation pack's Test whites material.")

    sub = "Cricket Bat"
    add(CAT_EQUIP, SEC_EQUIP, sub, "Bat Willow Tint", fl(0.94, 0.91, 0.86), "Primary", O_MAT, S_ACTIVE, "Assets/CricketArena/Generated/BatWillow.mat", "m_Colors._BaseColor", "BatWillow.mat (URP/Lit + Willow_Albedo/Normal)",
        "Warm pale tint over the generated English-willow grain texture for the bat blade and handle.")
    for h, pct, nm in [("#8A663B", 46.431, "Warm Willow Grain"), ("#987344", 25.091, "Light Willow Grain"), ("#936E41", 16.905, "Mid Willow Grain")]:
        add(CAT_EQUIP, SEC_EQUIP, sub, "Willow_Albedo.png - " + nm, tex_val(h), "Primary" if pct > 35 else "Secondary", O_TEX, S_ACTIVE,
            "Assets/CricketArena/Generated/Textures/Willow_Albedo.png", "4-bit pixel cluster, " + str(pct) + "% of 262,144 px", "Willow_Albedo.png (512x512, sRGB; mean #8F6B3F)",
            "Sampled colour of the active bat willow albedo texture (top exact #906C3F 2.05%).")
    add(CAT_EQUIP, SEC_EQUIP, sub, "Willow Seed - Pale", fl(0.62, 0.48, 0.29), "Primary", O_TEXSEED, S_ACTIVE, "Assets/CricketArena/Editor/CricketPbrTextureGenerator.cs", "line 179 (GenerateWillowTextures)", "Willow_Albedo.png generator", "Pale willow sapwood seed.")
    add(CAT_EQUIP, SEC_EQUIP, sub, "Willow Seed - Warm Heartwood", fl(0.46, 0.32, 0.17), "Secondary", O_TEXSEED, S_ACTIVE, "Assets/CricketArena/Editor/CricketPbrTextureGenerator.cs", "line 180 (GenerateWillowTextures)", "Willow_Albedo.png generator", "Warm heartwood grain seed blended toward the blade edges.")
    add(CAT_EQUIP, SEC_EQUIP, sub, "Willow Seed - Ball Scuff", fl(0.52, 0.14, 0.11), "Accent", O_TEXSEED, S_ACTIVE, "Assets/CricketArena/Editor/CricketPbrTextureGenerator.cs", "line 183 (GenerateWillowTextures)", "Willow_Albedo.png generator", "Subtle red-leather ball scuff tint around the sweet spot.")
    add(CAT_EQUIP, SEC_EQUIP, sub, "Bat Grip Tint (texture-driven)", hx("#FFFFFF"), "Utility", O_MAT, S_ACTIVE, "Assets/CricketArena/Generated/BatGrip.mat", "m_Colors._BaseColor", "BatGrip.mat (URP/Lit + BatGrip_Albedo/Normal)", "White material tint; grip colour comes from BatGrip_Albedo.png.")
    for h, pct, nm in [("#182429", 63.867, "Charcoal Rubber Base"), ("#1D2D32", 17.432, "Raised Dimple Teal-Grey"), ("#213338", 7.584, "Light Dimple Teal-Grey")]:
        add(CAT_EQUIP, SEC_EQUIP, sub, "BatGrip_Albedo.png - " + nm, tex_val(h), "Secondary", O_TEX, S_ACTIVE, "Assets/CricketArena/Generated/Textures/BatGrip_Albedo.png",
            "4-bit pixel cluster, " + str(pct) + "% of 262,144 px", "BatGrip_Albedo.png (512x512, sRGB; mean #1A272C)", "Sampled colour of the active bat grip texture.")
    add(CAT_EQUIP, SEC_EQUIP, sub, "Bat Grip Seed - Dark Rubber", fl(0.08, 0.12, 0.14), "Secondary", O_TEXSEED, S_ACTIVE, "Assets/CricketArena/Editor/CricketPbrTextureGenerator.cs", "line 211 (GenerateGripTextures)", "BatGrip_Albedo.png generator", "Dark rubber groove seed of the chevron/diamond grip pattern.")
    add(CAT_EQUIP, SEC_EQUIP, sub, "Bat Grip Seed - Dimple", fl(0.14, 0.22, 0.24), "Secondary", O_TEXSEED, S_ACTIVE, "Assets/CricketArena/Editor/CricketPbrTextureGenerator.cs", "line 211 (GenerateGripTextures)", "BatGrip_Albedo.png generator", "Lighter teal-grey rubber highlight seed on raised dimples.")
    add(CAT_EQUIP, SEC_EQUIP, sub, "Bat Material Fallback - Willow", fl(0.94, 0.91, 0.86), "Utility", O_CS, S_SUPERSEDED, "Assets/CricketArena/Editor/CricketBatAttacher.cs", "line 43 (LoadOrFallbackMaterial)", "CricketBatAttacher", "Fallback colour if BatWillow.mat is missing (same as the material tint).")
    add(CAT_EQUIP, SEC_EQUIP, sub, "Bat Material Fallback - Grip", fl(0.16, 0.15, 0.14), "Utility", O_CS, S_SUPERSEDED, "Assets/CricketArena/Editor/CricketBatAttacher.cs", "line 44 (LoadOrFallbackMaterial)", "CricketBatAttacher", "Fallback grip colour if BatGrip.mat is missing.")
    add(CAT_EQUIP, SEC_EQUIP, sub, "Legacy VisualUpgrade Bat Willow Seed", fl(0.60, 0.40, 0.20), "Secondary", O_CS, S_SUPERSEDED, "Assets/CricketArena/Editor/CricketArenaVisualUpgrade.cs", "line 404 (ApplyMaterials)", "Legacy BatWillow.mat base before PBR upgrade", "Superseded flat willow colour; overwritten by (0.94, 0.91, 0.86) + Willow_Albedo.png.")
    add(CAT_EQUIP, SEC_EQUIP, sub, "Legacy VisualUpgrade Bat Grip Seed", fl(0.12, 0.20, 0.19), "Secondary", O_CS, S_SUPERSEDED, "Assets/CricketArena/Editor/CricketArenaVisualUpgrade.cs", "line 405 (ApplyMaterials)", "Legacy BatGrip.mat base before PBR upgrade", "Superseded grip colour; overwritten by white + BatGrip_Albedo.png.")
    add(CAT_EQUIP, SEC_EQUIP, sub, "Legacy Animation Bat Wood", fl(0.7, 0.5, 0.25), "Primary", O_MAT, S_ASSETPACK, "Assets/_Cricket/CricketAnimation/Materials/BatWood.mat", "m_Colors._BaseColor", "BatWood.mat (CricketBat.prefab)", "Flat golden-brown bat wood in the legacy animation-pack bat prefab.")
    add(CAT_EQUIP, SEC_EQUIP, sub, "Prototype Bat Wood", fl(0.68, 0.48, 0.23), "Primary", O_MAT, S_PROTO, "Assets/_Cricket/Materials/BatWood.mat", "m_Colors._BaseColor", "BatWood.mat (graybox prototype)", "Bat wood material on the graybox prototype scene's Bat Placeholder.")
    add(CAT_EQUIP, SEC_EQUIP, sub, "Pack Bat Grip (GLB factor)", hx("#1F1F24"), "Secondary", O_GLTF, S_ASSETPACK, "Assets/CricketAnimation/Equipment/Bat/Cricket_Bat.glb", "Bat_Grip baseColorFactor", "Cricket_Bat.glb", "Dark charcoal grip material factor in the CricketAnimation bat GLB.")
    add(CAT_EQUIP, SEC_EQUIP, sub, "Pack Bat Willow (GLB factor)", hx("#E0BF8C"), "Primary", O_GLTF, S_ASSETPACK, "Assets/CricketAnimation/Equipment/Bat/Cricket_Bat.glb", "Bat_Willow baseColorFactor", "Cricket_Bat.glb", "Pale willow material factor in the CricketAnimation bat GLB.")
    add(CAT_EQUIP, SEC_EQUIP, sub, "CricketBat_Willow_Albedo.png - Mean", tex_val("#DEBC8A"), "Primary", O_TEX, S_ASSETPACK, "Assets/CricketAnimation/Textures/CricketBat_Willow_Albedo.png", "mean (range #CDAB79-#EFCD9B; clusters #DAB886 41.2%, #E9C795 29.1%)", "CricketBat_Willow_Albedo.png (512x512)", "Mean of the CricketAnimation pack's flat-illustrated bat willow texture.")

    sub = "Stumps & Bails"
    add(CAT_EQUIP, SEC_EQUIP, sub, "Stump / Bail Wood Tint", fl(0.92, 0.90, 0.86), "Primary", O_MAT, S_ACTIVE, "Assets/CricketArena/Generated/Wood.mat", "m_Colors._BaseColor", "Wood.mat (Stump and Bail renderers in main scene; URP/Lit + WoodStump_Albedo.png)",
        "Light wood tint multiplying WoodStump_Albedo.png on the six stumps, three bails and spare wicket pieces.")
    for h, pct, nm in [("#936A39", 21.294, "Warm Ash Wood"), ("#AD844A", 19.555, "Lit Wood Grain"), ("#14334D", 15.82, "Navy Sponsor Band"), ("#A47B44", 14.24, "Mid Wood Grain"), ("#C28F1F", 4.297, "Gold Band Stripe")]:
        add(CAT_EQUIP, SEC_EQUIP, sub, "WoodStump_Albedo.png - " + nm, tex_val(h), "Primary" if "Wood" in nm else "Accent", O_TEX, S_ACTIVE,
            "Assets/CricketArena/Generated/Textures/WoodStump_Albedo.png", "4-bit pixel cluster, " + str(pct) + "% of 262,144 px", "WoodStump_Albedo.png (512x512, sRGB; mean #8B6D41; top exact #14334D 15.82%)",
            "Sampled colour of the active stump/bail wood texture, including the painted sponsor band and gold pinstripes.")
    add(CAT_EQUIP, SEC_EQUIP, sub, "WoodStump Seed - Wood Dark", fl(0.56, 0.40, 0.21), "Primary", O_TEXSEED, S_ACTIVE, "Assets/CricketArena/Editor/CricketPbrTextureGenerator.cs", "line 455 (GenerateWoodStumpTextures)", "WoodStump_Albedo.png generator", "Darker wood grain seed for the stumps/bails.")
    add(CAT_EQUIP, SEC_EQUIP, sub, "WoodStump Seed - Wood Light", fl(0.69, 0.53, 0.30), "Primary", O_TEXSEED, S_ACTIVE, "Assets/CricketArena/Editor/CricketPbrTextureGenerator.cs", "line 455 (GenerateWoodStumpTextures)", "WoodStump_Albedo.png generator", "Lighter wood grain seed for the stumps/bails.")
    add(CAT_EQUIP, SEC_EQUIP, sub, "WoodStump Seed - Sponsor Band Navy", fl(0.08, 0.20, 0.30), "Accent", O_TEXSEED, S_ACTIVE, "Assets/CricketArena/Editor/CricketPbrTextureGenerator.cs", "line 456 (GenerateWoodStumpTextures)", "WoodStump_Albedo.png generator", "Navy painted sponsor collar band (vertical 42%-58% of stump texture).")
    add(CAT_EQUIP, SEC_EQUIP, sub, "WoodStump Seed - Gold Pinstripe", fl(0.76, 0.56, 0.12), "Accent", O_TEXSEED, S_ACTIVE, "Assets/CricketArena/Editor/CricketPbrTextureGenerator.cs", "line 457 (GenerateWoodStumpTextures)", "WoodStump_Albedo.png generator", "Gold stripe framing the navy sponsor band.")
    add(CAT_EQUIP, SEC_EQUIP, sub, "Legacy Stump Wood (CricketAnimation)", fl(0.55, 0.38, 0.2), "Primary", O_MAT, S_ASSETPACK, "Assets/_Cricket/CricketAnimation/Materials/StumpWood.mat", "m_Colors._BaseColor", "StumpWood.mat (Wicket.prefab)", "Warm brown flat wood on the legacy animation-pack wicket prefab.")
    add(CAT_EQUIP, SEC_EQUIP, sub, "Legacy Stumps Wood (StadiumMaterials)", fl(0.86, 0.70, 0.45), "Primary", O_CS, S_SUPERSEDED, "Assets/CricketArena/Editor/StadiumMaterials.cs", "line 31 (Wood)", "Phase-1 Wood.mat material", "Golden wood material of the original stadium pass; later overwritten with WoodStump_Albedo.png + #EBE6DB tint.")
    sub = "Protective Gear - Helmet"
    add(CAT_EQUIP, SEC_EQUIP, sub, "Batting Helmet Shell", fl(0.08, 0.24, 0.27), "Primary", O_MAT, S_ACTIVE, EQ + "BattingHelmetShell.mat", "m_Colors._BaseColor", "BattingHelmetShell.mat (Protective Shell renderer)",
        "Dark teal composite helmet shell (EquipmentUpgrader value; overwritten in the runtime by per-team Helmet colour through MPB when a team kit resolves).")
    add(CAT_EQUIP, SEC_EQUIP, sub, "Batting Helmet Face Grille", fl(0.76, 0.78, 0.82), "Secondary", O_MAT, S_ACTIVE, EQ + "BattingHelmetGrille.mat", "m_Colors._BaseColor", "BattingHelmetGrille.mat (Metal Face Grille renderer)",
        "Light brushed-steel metallic colour for the titanium face grille (metallic 0.86, smoothness 0.72); excluded from team recolouring.")
    add(CAT_EQUIP, SEC_EQUIP, sub, "Batting Helmet Internal Padding", fl(0.11, 0.12, 0.14), "Secondary", O_MAT, S_ACTIVE, EQ + "BattingHelmetPadding.mat", "m_Colors._BaseColor", "BattingHelmetPadding.mat (Internal Padding renderer)",
        "Dark charcoal foam padding inside the helmet; excluded from team recolouring.")
    sub = "Protective Gear - Pads, Gloves & Straps"
    add(CAT_EQUIP, SEC_EQUIP, sub, "Batting Pad Shell", fl(0.86, 0.85, 0.81), "Primary", O_MAT, S_ACTIVE, EQ + "BattingPadShell.mat", "m_Colors._BaseColor", "BattingPadShell.mat (Left/Right Batting Pad Shell)",
        "Off-white leather pad face on LeatherPad_Albedo/Normal textures; authored texture keeps pads from team-kit MPB recolouring.")
    add(CAT_EQUIP, SEC_EQUIP, sub, "Batting Pad Ribs", fl(0.88, 0.87, 0.84), "Secondary", O_MAT, S_ACTIVE, EQ + "BattingPadRibs.mat", "m_Colors._BaseColor", "BattingPadRibs.mat (Raised Ribs renderers)",
        "Slightly brighter off-white raised bolster ribs on the batting pads, with LeatherPad textures.")
    add(CAT_EQUIP, SEC_EQUIP, sub, "Batting Pad Straps", fl(0.08, 0.24, 0.28), "Accent", O_MAT, S_ACTIVE, EQ + "BattingPadStraps.mat", "m_Colors._BaseColor", "BattingPadStraps.mat (Pad Straps renderers)",
        "Dark teal webbing straps for the batting pads (LeatherPad_Normal bump only).")
    add(CAT_EQUIP, SEC_EQUIP, sub, "Batting Glove Shell", fl(0.85, 0.84, 0.80), "Primary", O_MAT, S_ACTIVE, EQ + "BattingGloveShell.mat", "m_Colors._BaseColor", "BattingGloveShell.mat (Left/Right Batting Glove Palm)",
        "Off-white leather palm of the batting gloves on LeatherPad textures.")
    add(CAT_EQUIP, SEC_EQUIP, sub, "Batting Glove Finger Pads", fl(0.88, 0.87, 0.83), "Secondary", O_MAT, S_ACTIVE, EQ + "BattingGloveFingerPads.mat", "m_Colors._BaseColor", "BattingGloveFingerPads.mat (22 Back Pad / Finger Guard renderers)",
        "Slightly brighter off-white finger roll pads and sausage guards on LeatherPad textures; the most-used equipment material in the scene (22 renderers).")
    sub = "Protective Gear - Leather & Sources"
    for h, pct, nm in [("#F9F4EA", 74.319, "Warm Off-White Leather"), ("#F3EEE4", 19.697, "Shaded Leather"), ("#FFFDF7", 4.901, "Leather Highlight")]:
        add(CAT_EQUIP, SEC_EQUIP, sub, "LeatherPad_Albedo.png - " + nm, tex_val(h), "Primary" if "Warm" in nm else "Secondary", O_TEX, S_ACTIVE,
            "Assets/CricketArena/Generated/Textures/LeatherPad_Albedo.png", "4-bit pixel cluster, " + str(pct) + "% of 262,144 px", "LeatherPad_Albedo.png (512x512, sRGB; mean #F9F4EA)",
            "Sampled colour of the shared leather albedo for pads, gloves, arm guards and boundary cushions; multiplied by each material's tint.")
    add(CAT_EQUIP, SEC_EQUIP, sub, "LeatherPad Seed (white shade base)", fl(0.92, 0.9016, 0.8648), "Primary", O_TEXSEED, S_ACTIVE, "Assets/CricketArena/Editor/CricketPbrTextureGenerator.cs", "line 374 (GenerateLeatherPadTextures; shade 0.92 x (1, 0.98, 0.94))", "LeatherPad_Albedo.png generator",
        "Base leather colour before pebble/stitch brightening (shade 0.92-1.10); stored as white-ish leather with red/green/blue ratios 1 : 0.98 : 0.94.")
    add(CAT_EQUIP, SEC_EQUIP, sub, "Equipment Builder Legacy Helmet Shell", fl(0.025, 0.045, 0.052), "Secondary", O_CS, S_SUPERSEDED, "Assets/CricketArena/Editor/CricketCharacterEquipmentBuilder.cs", "line 101 (AddBattingEquipment)", "CricketCharacterEquipmentBuilder", "Initial near-black helmet shell value; superseded by EquipmentUpgrader (#143D45).")
    add(CAT_EQUIP, SEC_EQUIP, sub, "Equipment Builder Legacy Helmet Grille", fl(0.59, 0.63, 0.62), "Secondary", O_CS, S_SUPERSEDED, "Assets/CricketArena/Editor/CricketCharacterEquipmentBuilder.cs", "line 102", "CricketCharacterEquipmentBuilder", "Initial grey-green grille value; superseded by EquipmentUpgrader (#C2C7D1).")
    add(CAT_EQUIP, SEC_EQUIP, sub, "Equipment Builder Legacy Helmet Padding", fl(0.085, 0.09, 0.082), "Secondary", O_CS, S_SUPERSEDED, "Assets/CricketArena/Editor/CricketCharacterEquipmentBuilder.cs", "line 103", "CricketCharacterEquipmentBuilder", "Initial padding value; superseded by EquipmentUpgrader (#1C1F24).")
    add(CAT_EQUIP, SEC_EQUIP, sub, "Equipment Builder Legacy Pad Shell", fl(0.86, 0.84, 0.77), "Secondary", O_CS, S_SUPERSEDED, "Assets/CricketArena/Editor/CricketCharacterEquipmentBuilder.cs", "line 104", "CricketCharacterEquipmentBuilder", "Initial pad shell value; superseded by EquipmentUpgrader (#DBD9CF).")
    add(CAT_EQUIP, SEC_EQUIP, sub, "Equipment Builder Legacy Pad Ribs", fl(0.95, 0.94, 0.88), "Secondary", O_CS, S_SUPERSEDED, "Assets/CricketArena/Editor/CricketCharacterEquipmentBuilder.cs", "line 105", "CricketCharacterEquipmentBuilder", "Initial rib value; superseded by EquipmentUpgrader (#E0DED6).")
    add(CAT_EQUIP, SEC_EQUIP, sub, "Equipment Builder Legacy Pad Straps", fl(0.18, 0.20, 0.20), "Secondary", O_CS, S_SUPERSEDED, "Assets/CricketArena/Editor/CricketCharacterEquipmentBuilder.cs", "line 106", "CricketCharacterEquipmentBuilder", "Initial strap value; superseded by EquipmentUpgrader (#143D47).")
    add(CAT_EQUIP, SEC_EQUIP, sub, "Equipment Builder Legacy Glove Shell", fl(0.89, 0.87, 0.80), "Secondary", O_CS, S_SUPERSEDED, "Assets/CricketArena/Editor/CricketCharacterEquipmentBuilder.cs", "line 107", "CricketCharacterEquipmentBuilder", "Initial glove value; superseded by EquipmentUpgrader (#D9D6CC).")
    add(CAT_EQUIP, SEC_EQUIP, sub, "Equipment Builder Legacy Glove Finger Pads", fl(0.97, 0.95, 0.89), "Secondary", O_CS, S_SUPERSEDED, "Assets/CricketArena/Editor/CricketCharacterEquipmentBuilder.cs", "line 108", "CricketCharacterEquipmentBuilder", "Initial finger pad value; superseded by EquipmentUpgrader (#E0DED4).")
    sub = "CricketAnimation Pack Equipment (GLB factors)"
    for nm, h, fn, usage in [("Pack Batting Gloves", "#F0F0EB", "CricketAnimation/Equipment/ProtectiveGear/Cricket_BattingGloves.glb", "Off-white batting gloves material factor."),
                             ("Pack Batting Pads", "#F2F2ED", "CricketAnimation/Equipment/ProtectiveGear/Cricket_BattingPads.glb", "Off-white batting pads material factor."),
                             ("Pack Leg Guard", "#EBEBE6", "CricketAnimation/Equipment/ProtectiveGear/Cricket_LegGuard.glb", "Off-white leg guard material factor."),
                             ("Pack Shoes", "#F5F5F7", "CricketAnimation/Equipment/ProtectiveGear/Cricket_Shoes.glb", "Off-white shoes material factor."),
                             ("Pack Wicketkeeping Gloves", "#1F7A47", "CricketAnimation/Equipment/ProtectiveGear/Cricket_WicketkeepingGloves.glb", "Green wicketkeeping gloves material factor."),
                             ("Pack Helmet Shell", "#143370", "CricketAnimation/Equipment/ProtectiveGear/Cricket_Helmet.glb", "Navy blue helmet shell material factor."),
                             ("Pack Helmet Grille", "#BFC2C7", "CricketAnimation/Equipment/ProtectiveGear/Cricket_Helmet.glb", "Light steel helmet grille factor (metallic 0.8, roughness 0.25)."),
                             ("Pack Stump Wood", "#E6C78F", "CricketAnimation/Equipment/Stumps/Cricket_Stumps_Set.glb", "Pale wood stump material factor (also Cricket_Stump_Single.glb)."),
                             ("Pack Bail Wood", "#D9B27A", "CricketAnimation/Equipment/Stumps/Cricket_Bail.glb", "Warm pale wood bail material factor.")]:
        add(CAT_EQUIP, SEC_EQUIP, sub, nm, hx(h), "Secondary", O_GLTF, S_ASSETPACK, "Assets/" + fn, "materials[*].baseColorFactor (raw x255 hex)", os.path.basename(fn),
            usage + " Used only by the separate CricketAnimation asset pack.")
