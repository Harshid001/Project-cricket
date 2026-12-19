# Deliverable 4 — Color Architecture

**How colours are organised, related and applied across the Cricket project — and how colour management / rendering settings shape the final image.**  
Read-only analysis · 2026-12-19 · Project `D:\NewVolumeE\Cricket game Project\Cricket`

---

## 1. Overall Visual Identity

The existing game's identity is a **clean, daylight broadcast-simulation look** built from four cooperating palettes:

| Layer | Identity | Anchor colours (actual values) |
|---|---|---|
| **Playing surface (organic)** | Healthy cool-to-warm ryegrass outfield with mowing stripes, a worn rolled-clay pitch, chalk-white creases, and navy/gold/cream boundary dressing. | Turf `#214D15` / `#245116` / `#1F4913` (albedo) × `#D6F2C7` lush / `#F5E39E` dry; Grass blades `#204512`→`#3B6E1D`; Pitch `#947954` / `#8B724E` / `#856C4B` × `#F5F0E6`; crease `#F2F2EB`; rope `#132D59` / `#C99821` / `#D7D5C9`. |
| **Stadium architecture (cool, engineered)** | Cool slate/steel/concrete bowl and roof with teal/slate/gold seating, tinted glass, warm interior glow, cool-white floodlights and an off-white sightscreen. | Roof `#C7D1D9`, trusses `#47525C`, concrete `#797D83` × `#D6D9DE`, seats `#0F5761` / `#242B38` / `#C28F24`, glass `#1C2E3D`, sightscreen `#EBEBE3`, interior glow `#3D3629` + HDR `(1.35,1.05,0.65)`. |
| **Teams (two complementary identities)** | Meridian = deep teal + warm gold + blue-charcoal trousers; Redcliff = muted crimson + ivory + charcoal-plum trousers. Both share natural skin/hair tones and near-black/brown kit accessories. | Meridian `#176C73` / `#E8BC67` / `#23383A` / `#123B41`; Redcliff `#8B3343` / `#E6D8C3` / `#35323A` / `#48202B`. |
| **Broadcast UI, LED & VFX (cool navy + semantic status)** | Translucent navy panels with white / pale-blue text, one dominant gold accent for titles and free-hit, and a consistent semantic status code (green/cyan for boundaries, red for wicket, orange/amber for extras & mistimed timing) echoed on banners, jumbotron and LED boards. Tactical overlays switch to dark green chrome with neon role/ball colours. | Navy `#0B131F` / `#0D1421`; text `#FFFFFF` / `#B8D1F2`; gold `#F5E02E`; wicket red `#EB2924` / `#F22E29`; four `#40D961` / `#2EB84D`; six cyan `#33D9F2` / `#5ED4E0` (and cyan `#1AD9E6` LED boundary flash); extras orange `#FF9926` / `#FFB833`; tactical frame `#0D5929`. |

No neon/arcade saturation is used on surfaces: the brightest chroma is reserved for **UI semantic feedback** and **event flashes**, while the world uses muted, textured, physically-lit colours (turf luma ≈ 64, clay luma ≈ 119, concrete ≈ 124, roof ≈ 190 on sRGB 0–255 scale).

## 2. Colour Architecture — Source-of-Truth Layers

Colours reach the screen through four layers. Knowing which layer owns a value is essential to reusing the palette without changing the game's look.

| Layer | Primary files | What it owns | Mutability |
|---|---|---|---|
| **L1 · Authoring / generators (Editor C#)** | `CricketCharacterCatalogBuilder.cs`, `CricketPbrTextureGenerator.cs`, `CricketStadiumArchitectureBuilder.cs`, `CricketGraphicsFoundationBuilder.cs`, `CricketCharacterPbrUpgrader.cs`, `CricketEquipmentUpgrader.cs`, `CricketArenaVisualUpgrade.cs`, `StadiumMaterials.cs` | Team/player identity hex values, procedural texture seeds, material tints and metadata, scene wiring. Generators write assets; they do not render. | Only changes look when a generator menu is executed; otherwise values remain in source as history. |
| **L2 · Serialized assets (the effective static state)** | `Assets/CricketArena/Generated/**.mat`, `Assets/CricketArena/Generated/Textures/*.png`, `Assets/CricketArena/Generated/*.asset`, `Assets/_Cricket/Prefabs/Players/Materials/*.mat`, `Assets/_Cricket/Art/Equipment/*.mat`, `Assets/_Cricket/Config/Teams/*.asset`, `Assets/_Cricket/Config/Players/*.asset`, `Assets/Settings/CricketMatchVolume.asset`, scenes/prefabs | The authoritative current colours: material `_BaseColor`/tints, texture pixels, kit colours, profile skin/hair, post-process volume values, scene lighting/ambient/fog. | Static unless re-run builders or edited in Inspector. **Treat these as the palette of record.** |
| **L3 · Runtime controllers & shaders (dynamic state)** | `CricketAtmosphereController`, `CricketPostProcessDirector`, `CricketPlayerAppearanceApplier` (+ `CricketStadiumMatchController`, `FieldingManager`), `StadiumCrowdRenderer`, `CricketGrassRenderer`, `CricketVfxManager`, `CricketLiveScoreboardDisplay`, `StadiumLedBoardController`, `CricketBallVisual`, `BowlerInputController`, HUD/banner/panel scripts, tactical map scripts, 12 custom shaders | Weather/time-of-day states, floodlight/emission values, kit overrides via MaterialPropertyBlock, player face/skin/kit blending, runtime spectator palette, particle colours, scoreboard pixels, event flashes, UI state colours, wetness/night shader globals. | Per-frame / per-event; **never writes back to asset files** (MPB + runtime textures/materials marked DontSave; volume profile cloned at runtime). |
| **L4 · Frame pipeline (transform, not palette)** | URP `PC_High_RPAsset` + `PC_High_Renderer` (SSAO), Main Camera, `CricketMatchVolume` (ACES, ColorAdjustments, SplitToning, Bloom, Vignette, FilmGrain), linear colour space, directional sun + flood/point lights, Trilight ambient, linear fog, skybox shader | Converts L2+L3 colours to final pixels: linear lighting, shadows, SSAO, ACES compression, split-tone grading, bloom on HDR pixels, vignette, grain, fog blending. | Settings only; changes the *appearance* of every colour without changing values. |

**Key precedence findings (important for future work):**

1. **Weather presets override the sky/sun/ambient/fog every time the scene loads.** `CricketAtmosphereController` (`[ExecuteAlways]`) calls `ApplyImmediate(activePreset)` in `OnEnable`; `activePreset = 0` (ClearAfternoon). Serialized `CricketAtmosphericSky.mat` colours and `RenderSettings` ambient/fog match ClearAfternoon, so the saved state agrees — but the material file's colours are not what drives other presets. Edit preset values in `BuildState()`, not in the `.mat`.
2. **Player uniform colours are applied at runtime with MaterialPropertyBlocks, not by editing materials.** `CricketStadiumMatchController` assigns `teamKitPlayer1` (Meridian) / `teamKitPlayer2` (Redcliff) per innings to batters, keeper and fielders; `CricketPlayerAppearanceApplier` maps slots (`jersey/shirt` → Primary + jersey pattern texture, `collar/cuff/number/trim` → Secondary, `trousers` → Trousers, `helmet` → Helmet, `pad strap` → Helmet, `shoes` → Shoes, `skin` → profile SkinTone, `hair` → HairColor, face features → fixed palette) and never mutates shared materials. The `_BaseColor` values serialized on `Ayaan_Roy_*`/`Kofi_Mensah_*` materials are therefore only the pre-override defaults (and the fallback when no profile/applier is present).
3. **Authored-texture materials are exempt from team recolouring.** Imported humanoid materials with a `_BaseMap`/`_MainTex` that are not facial features keep their texture (pads/gloves on `LeatherPad_Albedo.png`, eyes on `EyeIris_Albedo.png`); the jersey is the exception: the applier swaps its `_BaseMap` to the team's generated pattern texture and sets `_BaseColor` to white.
4. **The active crowd is not the legacy `Crowd*.mat` palette.** `StadiumCrowdRenderer` draws GPU-instanced spectators with its own 10-shirt / 5-skin / 4-trouser palette and vertex-colour masks; legacy `Crowd_0..3` renderers (using `CrowdBlue/Yellow/Red/White.mat`) are disabled by the AAA architecture pass and remain only as serialized objects.
5. **The grass is a composition, not one colour.** Final outfield colour = `Grass_Albedo.png` pixels × `lerp(_DryPatchColor, _LushColor, macroNoise)` × mowing stripe multiplier × round/rect wear tint × wetness darkening × vertex-probe GI × sun/floodlight/sky lighting × fog × ACES/split-tone/saturation. Each of those inputs is documented in Deliverables 1 and 5.
6. **Older passes remain in source/assets as superseded history.** Phase-1/VisualUpgrade values were overwritten by later passes in most cases (e.g., `Wood.mat` tint now `#EBE6DB` over `WoodStump_Albedo.png`, not `#DBB373`; `Concrete.mat` now `#D6D9DE` over `Concrete_Albedo.png`, not `#73787F`). Deliverable 1 marks each as `Superseded`; do not mix superseded values into new work unless intentionally restoring an older pass.

### 2.1 Asset dependency chain (textures → materials → renderers)

```
CricketPbrTextureGenerator seeds ──► Generated/Textures/*.png (albedo sRGB, normal/mask linear)
CricketCharacterCatalogBuilder  ──► MeridianUniform.asset / RedcliffUniform.asset ──► *JerseyPattern.asset
CricketCharacterPbrUpgrader     ──► EyeIris_Albedo.png, FabricWeave_Normal.png, Player materials
CricketGraphicsFoundation + CricketStadiumArchitectureBuilder ──► Generated/Materials/*.mat
                                                                      │
   textures (GUID) ───────────────────────────────────────────────────┘
                                                                      ▼
CricketPrototypeStadium.unity (90 material references)  +  Character prefabs (Ayaan / Kofi / Elias)
                                                                      │
Runtime controllers (Atmosphere, PostProcess, Applier/MPB, Crowd, Grass, VFX, Scoreboard, LED, HUD)
                                                                      ▼
URP High (Forward, SSAO) → ACES Tonemap → ColorAdjustments → SplitToning → Bloom → Vignette → FilmGrain → screen
```

## 3. Colour Relationships

### 3.1 Dominant, secondary and accent families (active + runtime rows, approximate hue families)

Counts below are the number of **active/runtime canonical rows** whose sRGB falls into each hue family (a measure of palette presence, not screen area). They show how strongly the palette leans on greens/teals/blues/earthy neutrals, with gold and red reserved for accents and status.

| Family | Active/runtime rows | Share | Representative HEX values (from the inventory) |
|---|---|---|---|
| Neutrals & off-whites (black / white / grey / ivory / cream) | 150 | 34.2% | `#F0EDE8`, `#EBE8DB`, `#D7D5C9`, `#E9E6DA`, `#F5F0E6`, `#DBD9CC` |
| Blues (sky, navy panels, denim, steel blue) | 75 | 17.1% | `#143061`, `#132D59`, `#153163`, `#1A242E`, `#14334D`, `#1C2E3D` |
| Earth Brown / Clay / Terracotta | 52 | 11.8% | `#524D2E`, `#947954`, `#8B724E`, `#856C4B`, `#8E7451`, `#796945` |
| Greens (turf, foliage, four-banner green) | 35 | 8.0% | `#D6F2C7`, `#6BA32E`, `#255316`, `#183E10`, `#475C21`, `#214D15` |
| Teals & Cyans (Meridian teal, six/four cyan, tactical glow) | 34 | 7.7% | `#0F5C66`, `#176C73`, `#23383A`, `#123B41`, `#18292A`, `#196E75` |
| Reds & Crimsons (Redcliff, wicket, ball leather) | 33 | 7.5% | `#8B3343`, `#48202B`, `#8D3545`, `#8E3646`, `#52211F`, `#802630` |
| Golds, Ambers & Yellows (free hit, gold accents, willow, warning UI) | 31 | 7.1% | `#F5E39E`, `#DBA624`, `#C99821`, `#CC9924`, `#E8BC67`, `#EABE69` |
| Oranges, Terracotta & Skin Tones (skin, extras, reticle) | 26 | 5.9% | `#F0E5D4`, `#D0A27B`, `#C68B67`, `#A68075`, `#C7967A`, `#D6AD91` |
| Purples & Mauves (crowd shirts, skin undertones) | 3 | 0.7% | `#6B3357`, `#6B4D61`, `#3D3347` |

**Reading the relationships:**

- **Dominant cool–neutral field.** Greens + teals/cyans + blues + neutral greys make up the majority of rows; the world is dominated by low-to-mid lightness surfaces (turf, clay, concrete, steel, navy UI), which lets warm accents pop cleanly.
- **Warm accents are deliberately scarce and semantic.** Golds/yellows mark titles, free hits, jersey trim, stadium gold seats and sponsor accents; oranges mark extras, mistimed timing feedback, the bowler's aim reticle and role markers; reds mark wicket/ball/Redcliff.
- **Meridian teal is the brand spine.** `#176C73`/`#0F5761`/`#0F5C66`/`#0C444C`/`#196E75` recur across the Meridian kit, teal seats, boundary cushions, crowd shirts, jumbo scoreboard header and tactical minimap frame — a deliberate repeated teal family.
- **Gold is the second recurring signature.** `#E8BC67` (Meridian trim), `#C28F24`/`#CC9924` (gold seats & cushions), `#ECB834` (scoreboard gold), `#F5E02E` (UI gold), `#FFD126` (perfect timing), `#FFD933` (LED material default flash) / `#FFC724` (LED controller idle flash) share a single warm-gold role.
- **Brick/willow whites are never pure white.** Match whites and pads use warm off-whites (`#F2EBDD`, `#F5F0E6`, `#EBEBE3`, `#F9F4EA`), while pure `#FFFFFF` is mostly reserved for UI text, shader defaults and texture tints — avoiding glare under floodlights.

### 3.2 Contrasting colour combinations already in use

| Combination | Actual pair | Where used / why it works |
|---|---|---|
| Crimson ball on buff clay | Ball `#941613` / `#8A1214` vs pitch `#947954` / `#8B724E` | Red leather separates from warm clay; seam `#E0D9C2` adds a crisp light accent. |
| Off-white creases & sightscreen vs green/clay | Crease `#F2F2EB`, sightscreen `#EBEBE3` vs turf `#214D15`, pitch `#8B724E` | Maximum luminance contrast for line calls and ball visibility behind the bowler. |
| Meridian teal vs gold | `#176C73` vs `#E8BC67` | Near-complementary warm/cool pairing carries the jersey, crowd clusters and stadium branding. |
| Redcliff crimson vs ivory | `#8B3343` vs `#E6D8C3` | Deep warm primary with a high-lightness neutral accent; red distinguishes fielders from Meridian teal at a glance. |
| Navy UI + white/pale-blue text | `#0B131F` / `#0D1421` vs `#FFFFFF` / `#B8D1F2` | High contrast, broadcast-graphics legibility over bright turf and sky. |
| Gold titles on navy | `#F5E02E` on `#0D1421` | Strong warm-on-cool focal accent for titles/prompts/free hit. |
| Wicket red on navy | `#EB2924` / `#F22E29` on `#0B131F` | High-salience alarm colour used consistently for wicket text, banner, scoreboard flash and LED flash. |
| Jinx/avoid confusion: four green vs six cyan | Four `#40D961`/`#2EB84D` vs Six `#33D9F2`/`#5ED4E0` cyan (and LED boundary cyan `#1AD9E6`) | Distinct hues for boundary feedback across banners, HUD meter and LED boards (note: perimeter LED boards flash cyan for four as well as six-coloured cyan). |
| Tactical green chrome + neon markers | Frame `#0D5929` / `#081A0D` vs striker `#1AD9FF`, bowler `#FF731A`, fielder `#33F273`, boundary `#FFD91A` | Dark pitch-green minimap backdrop makes bright role markers and lines readable in the tactical view. |

### 3.3 Repeated colours, duplicates and near-duplicates

- **56 HEX values appear in more than one canonical row** (141 rows). The largest groups are generated by families of near-identical character materials (e.g. `#140F0D` hair/brows/lashes across all characters, `#E0B847` laces, `#D6D6D1` midsoles, `#1F2126` outsoles, `#D6CFC7` eye tint, `#52211F` mouth/tongue, `#756E61` teeth, `#C23D24` skin subsurface, `#596166` cloth sheen) and by shared UI golds/reds.
- **Duplicates are semantically meaningful.** E.g. `#F5E02E` is used for HUD free-hit gold, panel title gold and the FREE HIT banner; `#EB2924`-family reds encode wicket across HUD/banners/LEDs. They are intentionally kept as separate rows (not merged) so each system's source can be audited.
- **Stale duplicate material families exist on disk** (62 double-suffix `*_Skin_0_0.mat`-style files in `_Cricket/Prefabs/Players/Materials`); they are unreferenced and several contain white placeholder `_BaseColor` values. They are listed as `Superseded / unreferenced` in the material registry and must not be mistaken for active character colours.

#### Top repeated HEX values (canonical rows)

| HEX | Rows | Example roles / files |
|---|---|---|
| `#FFFFFF` | 21 | Applier Pattern Recolour White (`_Cricket/Scripts/Presentation/CricketPlayerAppearanceApplier.cs`); Legacy White Ball (`_Cricket/CricketAnimation/Materials/BallWhite.mat`); Pack Ball Material Tint (`CricketAnimation/Materials/Mat_Ball_Red.mat`); +18 more |
| `#000000` | 8 | Vignette Color (`Settings/CricketMatchVolume.asset`); HUD Meter Frame (`_Cricket/Scripts/Presentation/UI/CricketMatchHud.cs`); Event Banner Text Shadow (`_Cricket/Scripts/Presentation/UI/CricketHudEventBanner.cs`); +5 more |
| `#ADBDD1` | 3 | ClearAfternoon - Cloud Shadow Tint (`CricketArena/Scripts/Visuals/CricketAtmosphereController.cs`); Cloud Shadow Tint (material serialized) (`CricketArena/Generated/Materials/CricketAtmosphericSky.mat`); Sky Shader Default Cloud Tint (`CricketArena/Shaders/CricketAtmosphericSky.shader`) |
| `#EBF2FF` | 3 | Floodlight Lamp Base Tint (`CricketArena/Generated/Materials/FloodlightLampArray.mat`); Floodlight Beam Color (material) (`CricketArena/Generated/Materials/FloodlightBeam.mat`); OvercastCloudy - Sun Color (`CricketArena/Scripts/Visuals/CricketAtmosphereController.cs`) |
| `#F5E02E` | 3 | HUD Free Hit / Gold (`_Cricket/Scripts/Presentation/UI/CricketMatchHud.cs`); Event Banner FREE HIT (`_Cricket/Scripts/Presentation/UI/CricketHudEventBanner.cs`); Panel Title / Prompt Gold (`_Cricket/Scripts/Presentation/UI/InningsSummaryPanel.cs`) |
| `#FF0000` | 3 | Vertex Mask - Shirt Channel (Red) (`CricketArena/Scripts/Visuals/StadiumCrowdRenderer.cs`); Gizmo - Ball Release Point (`CricketArena/Scripts/Stadium/PitchAnchors.cs`); Gizmo - IK Target Red (`_Cricket/Scripts/Gameplay/Animation/CricketAnimationIK.cs`) |
| `#0000FF` | 2 | Vertex Mask - Trouser Channel (Blue) (`CricketArena/Scripts/Visuals/StadiumCrowdRenderer.cs`); Readme Editor Link CSS Blue (`TutorialInfo/StyleSheets/ReadmeEditor.uss`) |
| `#00FF00` | 2 | Prototype Swing Cue Green (disabled) (`_Cricket/Scripts/CricketPrototypeGame.cs`); Vertex Mask - Skin Channel (Green) (`CricketArena/Scripts/Visuals/StadiumCrowdRenderer.cs`) |
| `#050814` | 2 | Night Fallback Camera Background (`CricketArena/Scripts/Stadium/StadiumLighting.cs`); Main Camera Background (serialized) (`CricketArena/Scenes/CricketPrototypeStadium.unity`) |
| `#0A1F47` | 2 | SponsorAtlas - Sponsor Panel 1 Background - Navy (`CricketArena/Editor/CricketPbrTextureGenerator.cs`); SponsorAtlas_Albedo.png - Panel 1 Deep Navy (`CricketArena/Generated/Textures/SponsorAtlas_Albedo.png`) |
| `#0A3D29` | 2 | SponsorAtlas - Sponsor Panel 3 Background - Deep Green (`CricketArena/Editor/CricketPbrTextureGenerator.cs`); SponsorAtlas_Albedo.png - Panel 3 Deep Green (`CricketArena/Generated/Textures/SponsorAtlas_Albedo.png`) |
| `#0B131F` | 2 | HUD Scoreboard Background (`_Cricket/Scripts/Presentation/UI/CricketMatchHud.cs`); Tactical Panel Background (`_Cricket/Scripts/Presentation/TacticalMap/TacticalMapUI.cs`) |
| `#0F5761` | 2 | Seat Teal (`CricketArena/Generated/Materials/SeatTeal.mat`); Spectator Shirt - Meridian Teal Shirt (`CricketArena/Scripts/Visuals/StadiumCrowdRenderer.cs`) |
| `#141721` | 2 | SponsorAtlas - Sponsor Panel 4 Background - Charcoal (`CricketArena/Editor/CricketPbrTextureGenerator.cs`); SponsorAtlas_Albedo.png - Panel 4 Charcoal (`CricketArena/Generated/Textures/SponsorAtlas_Albedo.png`) |
| `#14334D` | 2 | WoodStump_Albedo.png - Navy Sponsor Band (`CricketArena/Generated/Textures/WoodStump_Albedo.png`); WoodStump Seed - Sponsor Band Navy (`CricketArena/Editor/CricketPbrTextureGenerator.cs`) |
| `#2159B8` | 2 | ClearAfternoon - Sky Zenith (Top) (`CricketArena/Scripts/Visuals/CricketAtmosphereController.cs`); Sky Top Color (material serialized) (`CricketArena/Generated/Materials/CricketAtmosphericSky.mat`) |
| `#2E3333` | 2 | Applier Pad Strap Fallback (no team) (`_Cricket/Scripts/Presentation/CricketPlayerAppearanceApplier.cs`); Equipment Builder Legacy Pad Straps (`CricketArena/Editor/CricketCharacterEquipmentBuilder.cs`) |
| `#2EB84D` | 2 | HUD Meter Green (`_Cricket/Scripts/Presentation/UI/CricketMatchHud.cs`); Tactical Toggle On (`_Cricket/Scripts/Presentation/TacticalMap/TacticalMapUI.cs`) |

#### Near-duplicate clusters (distinct HEX values within ΔRGB ≤ 9, active/runtime rows)

These are **distinct source values**, kept separate on purpose or by accident of authoring; they are listed to document similarity without normalising anything.

| ΔRGB | Colour A | Colour B | Context |
|---|---|---|---|
| 1.0 | `#17120F` — Jamil Cruz - Hair Color | `#17120E` — Kofi Mensah - Hair Color | Player Profiles - Skin & Hair / Player Profiles - Skin & Hair |
| 1.0 | `#0D0806` — Kofi Skin Details Tint | `#0D0906` — Eye Atlas Seed - Iris Limbal Ring Dark | Character Materials - Kofi Mensah / Eye Iris Texture Seeds |
| 1.0 | `#B3D4ED` — ClearAfternoon - Sky Horizon | `#B2D4ED` — Sky Horizon Color (material serialized) | Weather Preset - ClearAfternoon / Skybox Material - Serialized |
| 1.4 | `#998E89` — Eye Iris Atlas Mean (sampled) | `#998F8A` — Eye Atlas Seed - Sclera Base | Character Materials - Shared / Eye Iris Texture Seeds |
| 1.4 | `#040405` — Eye Atlas Seed - Pupil Black | `#040506` — NightFloodlit - Sky Ground Bounce | Eye Iris Texture Seeds / Weather Preset - NightFloodlit |
| 1.7 | `#8D3545` — Jersey Pattern - Redcliff Crimson Weave | `#8E3646` — Jersey Pattern - Redcliff Crimson (top exact pixel) | Jersey Pattern Textures (sampled) / Jersey Pattern Textures (sampled) |
| 1.7 | `#20150F` — Ayaan Roy - Hair Color | `#21140E` — Elias Skin Details Tint | Player Profiles - Skin & Hair / Character Materials - Elias Okoro |
| 1.7 | `#797D83` — Concrete_Albedo.png - Mid Grey Concrete | `#787C82` — Concrete Albedo Seed (cool grey) | Structure - Concrete & Masonry / Structure - Concrete & Masonry |
| 1.7 | `#0E1322` — NightFloodlit - Sky Horizon | `#0D1421` — Panel Background | Weather Preset - NightFloodlit / Overlay Panels (Innings Summary / Match Result / Match Mode Menu) |
| 2.0 | `#EBE8DB` — Boundary Rope Seed - Cream | `#EBE6DB` — Stump / Bail Wood Tint | Boundary Area / Stumps & Bails |
| 2.0 | `#DBD9D1` — Elias Goalkeeper Gloves Latex | `#DBD9CF` — Batting Pad Shell | Character Materials - Elias Okoro / Protective Gear - Pads, Gloves & Straps |
| 2.0 | `#E0DED4` — White ODI Ball - Leather | `#E0DED6` — Batting Pad Ribs | Cricket Ball - Runtime Variants / Protective Gear - Pads, Gloves & Straps |
| 2.0 | `#EBE6DB` — Stump / Bail Wood Tint | `#EBE6DD` — LeatherPad Seed (white shade base) | Stumps & Bails / Protective Gear - Leather & Sources |
| 2.0 | `#143D45` — Batting Helmet Shell | `#143D47` — Batting Pad Straps | Protective Gear - Helmet / Protective Gear - Pads, Gloves & Straps |
| 2.0 | `#C2C7D1` — Batting Helmet Face Grille | `#C2C9D1` — Roof Cladding Seed | Protective Gear - Helmet / Structure - Metal, Roof & Glass |
| 2.0 | `#E0DED6` — Batting Pad Ribs | `#E0DED4` — Batting Glove Finger Pads | Protective Gear - Pads, Gloves & Straps / Protective Gear - Pads, Gloves & Straps |
| 2.0 | `#C2C7D1` — Metal Tint (_BaseColor) | `#C2C9D1` — Roof Cladding Seed | Structure - Metal, Roof & Glass / Structure - Metal, Roof & Glass |
| 2.0 | `#C7D1D9` — Roof Metal Tint (_BaseColor) | `#C7D1DB` — OvercastCloudy - Cloud Lit Color | Structure - Metal, Roof & Glass / Weather Preset - OvercastCloudy |
| 2.2 | `#255316` — Grass Albedo Seed - Lush | `#245116` — Grass_Albedo.png - Mid Green | Outfield / Turf / Outfield / Turf |
| 2.2 | `#E9E6DA` — BoundaryRope_Albedo.png - Cream Highlight | `#EBE6DB` — Stump / Bail Wood Tint | Boundary Area / Stumps & Bails |
| 2.2 | `#FFFDF7` — LeatherPad_Albedo.png - Leather Highlight | `#FFFCF5` — ClearAfternoon - Cloud Lit Color | Protective Gear - Leather & Sources / Weather Preset - ClearAfternoon |
| 2.2 | `#FFFDF7` — LeatherPad_Albedo.png - Leather Highlight | `#FFFCF5` — Cloud Lit Color (material serialized) | Protective Gear - Leather & Sources / Skybox Material - Serialized |
| 2.2 | `#050508` — SponsorAtlas - Sponsor Atlas Divider Seam | `#040506` — NightFloodlit - Sky Ground Bounce | LED Boards & Sponsor Atlas / Weather Preset - NightFloodlit |
| 2.4 | `#143061` — Boundary Rope Seed - Navy | `#153163` — BoundaryRope_Albedo.png - Navy Lit | Boundary Area / Boundary Area |
| 2.4 | `#8E7451` — Pitch_Albedo.png - Warm Clay | `#8F734F` — Pitch Seed - Fresh Clay | Pitch Surface / Pitch Surface |
| 2.4 | `#20150F` — Ayaan Roy - Hair Color | `#211710` — Ravi Sen - Hair Color | Player Profiles - Skin & Hair / Player Profiles - Skin & Hair |
| 2.4 | `#060916` — NightFloodlit - Sky Mid | `#050814` — Main Camera Background (serialized) | Weather Preset - NightFloodlit / Active Scene Camera |
| 2.8 | `#EBE8DB` — Boundary Rope Seed - Cream | `#EBE6DD` — LeatherPad Seed (white shade base) | Boundary Area / Protective Gear - Leather & Sources |

Examples of near-duplicate families worth knowing: **semantic reds** (`#EB2924` HUD Wicket, `#F22E29` banner Wicket / scoreboard event, `#D12924` HUD MeterRed, `#EB3329` TimingMissed), **golds** (`#F5E02E` UI gold, `#FFD91A` tactical accent/boundary, `#FFD126` TimingPerfect, `#F2B824` scoreboard default, `#FFD933` LED material default / `#FFC724` LED controller idle), **teals** (`#176C73` Meridian primary, `#0F5761` SeatTeal, `#0F5C66` CushionTeal, `#0C444C` scoreboard header, `#0D5929` minimap frame — the last is noticeably greener), and **whites** (`#FFFFFF` UI pure white, `#F2F2EB` crease, `#EBEBE3` sightscreen, `#F5F0E6` pitch tint, `#EBEDEB` unused WhitePaint).

### 3.4 Unused / superseded colour inventory

| Status | Rows | Meaning / representative examples |
|---|---|---|
| Superseded / unreferenced | 101 | Values left from Phase-1, VisualUpgrade, old sky pass, old EquipmentBuilder colours, legacy flat animation materials, empty Boards_Sponsor/ConcreteShade slots. Examples: Wood `#DBB373`, Rope `#F2F2F2`, Phase-1 CrowdBlue `#1F59CC`, old sky tint `#B8D1E8`, `CricketCharacterEquipmentBuilder` helmet seed `#060B0D`. |
| CricketAnimation asset pack | 77 | 77 rows belonging to the separate legacy animation asset pack (25 GLBs, 11 PNGs, 26 flat materials). Present in the project but not referenced by the active stadium scene. |
| Prototype scene | 12 | 12 rows for the graybox physics prototype (`CricketPrototype.unity` / `CricketPrototypeBuilder.cs`). |
| Editor-only / template | 8 | 5 gizmo colours + 3 TutorialInfo stylesheet link colours. |
| Non-visual data | 5 | 4 spectator vertex-colour masks + `HiddenSlot` transparent sentinel. |

At asset level, **96 of 219 materials** are unreferenced by any YAML asset (see Deliverable 3 §6), **9 root-level GLB files** are unreferenced snapshots, and **2 volume profiles** (`DefaultVolumeProfile.asset`, `SampleSceneProfile.asset`) belong to the URP template rather than the match.

## 4. Layer-by-Layer Colour Application

### 4.1 Ground (outfield, grass, boundary)

- **Outfield**: the `Grass` renderer uses `TurfOutfield.mat` with `Cricket/TurfOutfield`. `Grass_Albedo.png` (mean `#224E15`, 64% `#214D15`) is sampled at two scales (0.19 and 0.043) and blended 64/36; tinted by `lerp(_DryPatchColor #F5E39E, _LushColor #D6F2C7, smoothstep(macroNoise))`; modulated by analytic mowing stripes (`_StripeWidth 6.2 m`, `_StripeContrast 0.145`, cross-stripe 0.032, 30-yard ring bias 0.045); soil wear `#524C2E` blended in the run-up/apron (`_WearStrength 0.18`, factor 0.42); specular and environment reflections suppressed (`_SpecularHighlights` off, `_EnvReflections 0`, `_BacklitStrength 0.18`).
- **3D grass tufts**: `CricketGrassRenderer` builds `CricketGrassBladeRuntime` from `Cricket/GrassBlade` defaults — root `#204512`, tip `#3B6E1D`, matching mow stripes, wind bending, distance shrink 20–34 m, tip subsurface translucency; no colour overrides are set.
- **Boundary**: `BoundaryRope.mat` tint `#F0EDE8` over `BoundaryRope_Albedo.png` (navy `#132D59`/`#153163`, cream `#D7D5C9`/`#E9E6DA`, gold `#C99821`); alternating `CushionTeal.mat #0F5C66` and `CushionGold.mat #CC9924` pads on `LeatherPad_Albedo.png`.

### 4.2 Pitch & creases

- `PitchPBR.mat` uses `Cricket/PitchSurface`: `Pitch_Albedo.png` (mean `#8D7450`, dominant `#947954` 54.6%) × `_BaseColor #F5F0E6`; `Pitch_Mask.png` channels darken cracks (×0.22) and footmarks (×0.26), drive smoothness (`_BaseSmoothness 0.13`) and sheen; white chalk creases are preserved via a luma threshold (`isChalk` 0.68–0.84); outer edges blend to `_EdgeTurfColor #244A14` (`_EdgeGrassBlend 0.74`).
- **Crease markings** are separate matte `CreasePaint.mat #F2F2EB` renderers (`PoppingCrease`, `BowlingCrease`, `ReturnCrease`, `WideGuide`, `InnerCircle`); there is no emission.

### 4.3 Equipment

- **Ball**: `CricketBallLeather_AAA.mat` `#941613` × `BallLeather_Albedo.png` (mean `#891113`) + `CricketBallSeam_AAA.mat` `#E0D9C2`; `CricketBallVisual` can swap leather/seam via MPB to WhiteOdi (leather `#E0DED4`, seam `#244729`) or PinkDayNight (leather `#DB4770`, seam `#241F24`); default serialized variant is `RedTest`.
- **Bat**: `BatWillow.mat` tint `(0.94,0.91,0.86)` × `Willow_Albedo.png` (mean `#8F6B3F`, ball-scuff accent `#85241C`-class seed `(0.52,0.14,0.11)`); `BatGrip.mat` white × `BatGrip_Albedo.png` (charcoal `#182429` / teal-grey dimples `#1D2D32`/`#213338`).
- **Stumps/bails**: `Wood.mat` `(0.92,0.90,0.86)` × `WoodStump_Albedo.png` (wood mean `#8B6D41`, navy sponsor band `#14334D` 15.8%, gold pinstripe `#C28F1F`).
- **Protective gear**: helmet shell `#143D45` (team Helmet colour overlays at runtime when a kit resolves), grille `#C2C7D1` (metallic 0.86), padding `#1C1F24`, pads `#DBD9CF`/`#E0DED6` on `LeatherPad_Albedo.png` (mean `#F9F4EA`), straps `#143D47`, gloves `#D9D6CC`/`#E0DED4`; authored leather textures keep these from team recolouring.

### 4.4 Players

- **Serialized character materials** use three custom shaders: `Cricket/CharacterSkin` (skin `_BaseColor` × texture, subsurface `#C23D24`, smoothness 0.27–0.29), `Cricket/CharacterEye` (`EyeIris_Albedo.png` × `_BaseColor #D6CFC7`, luma darkening, filmic clamp), `Cricket/CharacterCloth` (pattern texture × `_BaseColor`, clamp 0.86, sheen `#596166`), `Cricket/ArmSleeve` (`_SleeveColor` `#0D2B30` Ayaan / `#1C1A1F` Kofi, weave normal), plus URP/Lit for hair, mouth, teeth, numbers, sneakers.
- **Runtime identity**: `CricketPlayerAppearanceApplier` sets per-slot colours via MPB from the player profile (`Assets/_Cricket/Config/Players/*.asset`) and team (`MeridianUniform.asset` / `RedcliffUniform.asset` or the innings override). It binds the team `JerseyPatternTexture` to jersey materials with white `_BaseColor`, derives pad-rib highlight `lerp(team.Gloves, white, 0.55)`, brow/lash `lerp(HairColor, black, 0.35)`, keeps eyes/teeth/mouth/tongue/grille/padding un-recoloured, and applies physical finish values (smoothness/metallic) per slot.
- **Squad mapping**: scene batters are Ayaan Roy profile + prefab; non-striker is Tomas Vale profile on Ayaan Roy prefab (runtime); bowler is Kofi Mensah profile + prefab; keeper is Elias Okoro profile/prefab; fielders cycle appearances (Kofi/Ravi/Mateo/etc. profiles on Kofi/Ayaan prefabs) with the fielding side's kit override. The three prefabs' serialized clothes default to Meridian teal (Ayaan/Elias) or Redcliff crimson (Kofi).

### 4.5 Stadium, crowd & exterior

- **Architecture PBR**: each structural material multiplies a sampled texture by a cool tint (see table below). `InteriorGlow.mat` adds warm HDR emission `(1.35,1.05,0.65)`; `TintedGlass.mat` uses metallic 0.18 / smoothness 0.90 to reflect the sky.
| Surface | Tint | Texture mean | Effective visual role |
|---|---|---|---|
| Concrete | `#D6D9DE` | `#797D83` | Bowl, aisles, stands |
| DarkConcrete | `#70757D` | `#797D83` | Lower bowl fascia |
| Metal / RoofTruss | `#C2C7D1` / `#47525C` | `#9DA5AD` (steel) | Trim, trusses, pylons, frames |
| RoofMetal | `#C7D1D9` | `#B8BFC6` | Roof cladding |
| PavilionStone / Timber | `#B8B5AD` / `#7A5430` | `#797D83` / `#8F6B3F` | Pavilion, soffit, tree trunks |

- **Seats & branding**: `SeatTeal #0F5761`, `SeatSlate #242B38`, `SeatGold #C28F24`; `Sightscreen #EBEBE3`; `LedPerimeter`/`LedRibbon` tint white/`#EBF5FF` over the 4-panel sponsor atlas (`#0A1F47` navy, `#610D14` deep red, `#0A3D29` deep green, `#141721` charcoal, accents `#F2B81F`, `#F5F0E6`, `#3DDB8F`, `#2EB8F5`-class blue, white wordmark).
- **Floodlights**: hardware base `#EBF2FF`, serialized HDR emission `(3.6,3.8,4.2)`, runtime lamp emission `lerp((0.18,0.20,0.22), (3.6,3.8,4.1), floodlightFactor)`; additive beam cone `(0.90,0.94,1.0)` with alpha = preset volumetricAlpha (0.045–0.12) × Fresnel × axial fade; spot light colours `#F5FAFF`, roof pods `#F2F7FF`, concourse points `#FFE0AD`.
- **Crowd**: runtime palette (Section D in Deliverable 1): 10 supporter shirts including Meridian teal (`0.06,0.34,0.38`), gold (`0.76,0.56,0.14`) and Redcliff crimson (`0.68,0.14,0.16`); 42% of seats cluster to the local team by quadrant (sin θ ≥ 0 half: 72% teal / otherwise gold; other half: crimson), the rest random; per-instance `shade = 0.85..1.15`; skin/trouser random; `_CricketNightFactor` brightens GI ×1.15 at night; vertex R/G/B/A select shirt/skin/trousers/AO.

### 4.6 UI, HUD & LED broadcast graphics

- **Match HUD**: full-width top bar `#0B131F` @ 0.94 alpha; white primary text, `#B8D1F2` muted, `#A6E6B3` guard, `#F5E02E` free-hit/run-rate; wicket flash `#EB2924`; timing feedback uses a 4-colour semantic ramp (`#FFD126` perfect, `#4DE659` good, `#FF8C1A` mistimed, `#EB3329` missed); bowler meter lerps `#2EB84D → #D12924` and turns `#EB2924` in the red zone; legend panel `#080D17` @ 0.88; meter frame black @ 0.62.
- **Event banners**: 8 semantic colours (FOUR `#40D961`, SIX `#33D9F2`, WICKET `#F22E29`, NO BALL `#FF9926`, FREE HIT `#F5E02E`, WIDE `#FFB833`, DOT BALL `#C7D6E6`, OVER COMPLETE `#66BFFF`) on a hard black 0.85 shadow; alpha pops/fades over 0.15 s hold 0.4 s.
- **Overlay panels**: black scrims (0.82–0.88 alpha) + `#0D1421` @ 0.97 panel + gold `#F5E02E` titles + ice-blue `#D9EDFF` highlights + sage `#B8DBC7` RRR/bowler stats + slate `#C7DBF2` role/batter rows + white body.
- **Tactical map**: panel `#0B131F` @ 0.90, accent `#FFD91A`, muted `#B8D1F2`, toggles ON `#2EB84D` / OFF `#404D61`; minimap frame `#0D5929` @ 0.96, header `#052912` @ 0.98, camera background `#081A0D` @ 0.88, title `#B8FFCC`, hint `#8CD9A6` @ 0.90; pitch lines white / 30-yard circle white @ 0.55 / boundary gold `#FFD91A` @ 0.90.
- **Jumbo LED scoreboard**: runtime 512×256 `Color32` texture — background `#0A111D`, header `#0C444C`, cards `#121D2E`, gold `#ECB834`, cyan `#5ED4E0`, white `#F2F6FC`, muted `#9EB2C8`, rendered via `Cricket/LedBoard` (emission ×1.25 day, ×2.2 night). Event banners tint the texture border and flash the screen (`#F22E29` wicket, `#FAB81A` six, `#1FC7D6` four).
- **Perimeter LED boards**: `StadiumLedBoardController` drives `_FlashColor`/`_FlashWeight` - controller idle flash `#FFC724` (weight 0, so no tint until an event), LED material/shader default `_FlashColor #FFD933`; event flashes wicket `#FA2924`, six `#FFC71A`, four `#1AD9E6`; the shader pulses brightness 0.75-1.20 and lerps over the scrolling sponsor atlas.

### 4.7 Environment & atmosphere

Six presets in `CricketAtmosphereController` drive 13 colour properties each (sky top/mid/horizon/ground, sun disc, sun halo, cloud shadow, cloud light, ambient sky/equator/ground, fog, sun light) plus scalars (sun angle/intensity/shadow strength, cloud coverage/opacity, star & city glow intensity, sky exposure, fog range, floodlight factor, volumetric alpha, rain, wetness, wind, post exposure). The skybox shader reconstructs the dome analytically: `lerp(horizon, mid, pow(up, 0.42))` → `lerp(..., top, pow(up, 1.25))`, below-horizon ground blend, Mie-like sun halo (`sunDot^14 × 0.65 + sunDot^3 × 0.14`), sun disc `+ sunDisc × 4.5`, night stars, horizon city glow `#F29447`, layered clouds mixed between cloud shadow and cloud light plus halo silver-lining, all multiplied by sky exposure. Default ClearAfternoon: top `#2159B8`, mid `#5796DE`, horizon `#B2D4ED`, ground `#333D29`, sun disc `#FFF2D1`, halo `#FFDBA8`, clouds `#ADBDD1` / `#FFFCF5`, sun `#FFF2DE` (intensity 2.25), ambient `#85ADE6` / `#617357` / `#38402B`, fog `#ADC9E6` 155–360 m.

### 4.8 Effects

VFX colours are warm and low-alpha so they read as dust/chalk rather than cartoon effects (pitch dust `0.72,0.58,0.42` α0.24, bat chalk `0.90,0.87,0.78` α0.32, stump dust `0.84,0.72,0.52` α0.38; motes `0.95,0.94,0.88` α0.14; rain `0.75,0.83,0.92` α0.36 / material `0.80,0.88,0.96` α0.45). Tactical effects are the only saturated neon accents: ball halo red-orange `#FF4033` → amber `#FFCC1A` → cyan `#26F2FF`, trail gradient `#FF5933` @ 0.25 → `#33F2FF` @ 0.95, role markers cyan/sky/orange/gold/green, aim reticle `#FF8C1A`.

## 5. Colour Management & Rendering Pipeline

This section documents **existing** settings only; nothing was modified. Raw values were read from `ProjectSettings/`, `Assets/Settings/` and scene YAML.

### 5.1 Colour space, gamma and lighting units

| Setting | Value (source) | Influence on final colours |
|---|---|---|
| Active colour space | **Linear** (`ProjectSettings.asset: m_ActiveColorSpace: 1`) | All lighting, blending, tonemapping and post-processing happen in linear light; sRGB colours are linearised when sampled/uploaded and the final image is encoded back to sRGB for display. Lighter/darker values blend physically instead of in gamma space. |
| Gamma / display transfer | Project-wide Linear; no gamma override found in URP assets | Output uses standard sRGB transfer after ACES tonemapping. Shader math operates on linear values. |
| Light intensity units | `GraphicsSettings.asset: m_LightsUseLinearIntensity: 1` and `m_LightsUseColorTemperature: 1` | Light intensities (sun 2.25, floodlight spots 26,000, pods 5,200, concourse 180–220) are physical-scale in linear space; enabling linear intensity prevents double gamma brightening. |
| Material/serialized colour inputs | LDR `Color` values are authored/serialized as sRGB-encoded floats; HDR `_EmissionColor`/`_BeamColor` values are linear multipliers (>1) | LDR colours are converted to linear for shading; the clamped HEX previews in Deliverables 1–2 represent the sRGB-encoded stored values. HDR emission values exceed 1.0 and become bloom sources. |
| Texture colour spaces | Albedos: `sRGBTexture: 1` (sRGB). Normal maps: `textureType: NormalMap`, `sRGBTexture: 0`. Mask maps: `sRGBTexture: 0`. Embedded `Pitch_Worn_Normal`/`Grass_Detail_Normal` `.asset` `m_ColorSpace: 0` (linear) | sRGB albedos are decoded to linear before lighting; normal/mask maps are read as raw linear data. Mis-flagging a texture would change lighting/tint behaviour. |
| HDR rendering | `m_SupportsHDR: 1` in all RP assets; `m_HDRColorBufferPrecision: 0` (32-bit option); `allowHDR = true` on cameras (runtime rigs too) | Highlights (sun glints, lamp emission 3.6–4.2, emissive LED/interior glow, sky sun disc ×4.5) are preserved above 1.0 before ACES and drive Bloom (threshold 1.18 day / 0.96 night). |
| Colour grading LUT | `m_ColorGradingMode: 0` (LDR), `m_ColorGradingLutSize: 32` on all RP assets | URP performs grading through a 32³ LDR LUT after tonemapping; LDR grading limits HDR grading headroom (no HDR grading mode). |

### 5.2 Active quality tier and URP configuration

`QualitySettings.asset` sets `m_CurrentQuality: 2` → **High** (`PC_High_RPAsset.asset` + `PC_High_Renderer.asset`).

| Parameter | Low | Medium | **High (current)** | Ultra | PC_RPAsset (extra) | Mobile |
|---|---|---|---|---|---|---|
| Render scale | 0.78 | 0.9 | 1 | 1 | 1.1 | 0.8 |
| MSAA | 1 | 1 | 2 | 4 | 4 | 1 |
| Main light shadowmap | 1024 | 2048 | 2048 | 4096 | 4096 | 1024 |
| Shadow distance | 48 | 75 | 110 | 140 | 95 | 50 |
| Shadow cascades | 2 | 2 | 4 | 4 | 4 | 1 |
| Soft shadows | 0 | 1 | 1 | 1 | 1 | 0 |
| Depth texture | 1 | 1 | 1 | 1 | 1 | 0 |
| Opaque texture | 1 | 1 | 1 | 1 | 1 | 0 |
| HDR | 1 | 1 | 1 | 1 | 1 | 1 |
| Colour grading mode | 0 | 0 | 0 | 0 | 0 | 0 |
| LUT size | 32 | 32 | 32 | 32 | 32 | 32 |

All PC renderers contain the single **ScreenSpaceAmbientOcclusion** feature; current High renderer values: `AOMethod 0`, `Source 1` (DepthNormals), `Downsample 0`, `AfterOpaque 0`, `Intensity 0.28`, `DirectLightingStrength 0.25`, `Radius 0.25 m`, `Falloff 100`, `BlurQuality 2` (High), `NormalSamples 1`, `SampleCount -1` (auto), `GTAOMinimumRadiusInPixels 40`. This darkens creases, turf tufts, equipment seams and character contact points, boosting perceived contrast between surfaces. The Mobile renderer has no SSAO feature.

### 5.3 Sky, ambient, fog and direct lighting

| Element | Current configuration (ClearAfternoon in active scene) | How it affects colour |
|---|---|---|
| Skybox | `CricketAtmosphericSky.mat` (`Cricket/AtmosphericSky`), driven by `CricketAtmosphereController` | Analytic gradient dome + sun disc ×4.5 + halo + clouds + stars/city glow, output multiplied by `_Exposure` (0.92–1.05). Sky colour also feeds reflections on glass/metal/eyes via reflection probes. |
| Ambient GI | `RenderSettings.ambientMode = Trilight`; ClearAfternoon sky `#85ADE6`, equator `#617357`, ground `#38402B`, intensity 1.0 | Adds cool sky light from above, neutral green from the horizon, warm earth bounce from below — keeps shadowed player faces and equipment readable without extra lights. |
| Sun | Directional light, Euler (38, −34, 0), colour `#FFF2DE` (1.0, 0.95, 0.87), intensity 2.25, soft shadows, strength 0.78 | Primary key light; warm afternoon tone is slightly cooled by ACES + split-toning. At night becomes low-intensity cool moon rim `(0.55, 0.68, 0.95)` at 0.14. |
| Floodlights | 4 `FloodSpot` spots (colour `#F5FAFF`, base 34,000, range 240, spot 82°/44°); 8 `RoofPod` spots (`#F2F7FF`, 5,200 × 0.12 scale, range 140); 6 `ConcourseLight` points (`#FFE0AD`, 160–220, range 24) | Off in ClearAfternoon (`floodlightFactor 0`). When any preset with factor > 0.02 is active: tower intensity = 26,000 × factor (29,000+ at night factor 1.10), pods × 0.12, concourse 180 × max(0.22, factor); neutralises night darkness on pitch/players and gives warm concourse accents. |
| Fog | Linear, `#ADC9E6`, start 155 m, end 360 m (ClearAfternoon); preset range 95–360 m | Only far skyline/stand tops are hazed; fog colour is written into every custom Cricket shader via `BlendDistanceFog` so lit surfaces integrate with the horizon. Night fog is dark blue `(0.04, 0.055, 0.10)`. |
| Reflection / light probes | `Light Probes` object with realtime `ReflectionProbe` (box projection/blending enabled) + `LightProbeGroup` across pitch/stands | Dynamic SkinnedMeshRenderers, glass, metal and eyes pick up sky/turf/floodlight bounce instead of black ambient. |

### 5.4 Post-processing stack (effective values)

Global Volume `Cricket Cinematic Post Process` → `Assets/Settings/CricketMatchVolume.asset` (priority 1, weight 1). `CricketPostProcessDirector` clones the profile at runtime and animates a subset of values.

| Effect | Active | Serialized values | Runtime modulation (`CricketPostProcessDirector`) | Colour effect |
|---|---|---|---|---|
| **Tonemapping** | Yes | ACES (`mode: 2`), neutralHDRRangeReductionMode 2, acesPreset 3 | static | Filmic highlight roll-off (HDR values compress smoothly to white), increases mid-tone contrast, slightly desaturates very bright colours; keeps lamp bloom and sun disc from clipping. |
| **Color Adjustments** | Yes | postExposure 0, contrast **+11**, saturation **+8**, colorFilter `#FFFFFF`, hueShift 0 | `postExposure` = active preset `postExposure` (0 → 0.05/0.10 dusk/rain, 0.02 night) | Broadcast punch: +11 contrast, +8% saturation deepen greens/teals and make whites cleaner; exposure lifts rain/dusk scenes. |
| **Split Toning** | Yes | shadows `(0.47, 0.50, 0.55)` `#78808C`, highlights `(0.54, 0.51, 0.47)` `#8A8278`, balance **+6** | static | Cool blue-grey cast in shadows/midtones and warm cream cast in highlights — classic teal–orange cinematic separation. |
| **Bloom** | Yes | threshold **1.18**, intensity **0.16**, scatter **0.65**, tint white, high-quality filtering, clamp 65472, skipIterations 1, maxIterations 6, no dirt | threshold `lerp(1.18, 0.96, floodlightFactor)`, intensity `lerp(0.16, 0.36, floodlightFactor)` | Only HDR pixels (>1.18 day, >0.96 night) bloom: sun glints, lamps, interior glow, LED emissives. At night threshold drops and intensity more than doubles so floodlights/LEDs glow strongly. |
| **Vignette** | Yes | colour black, intensity **0.09**, smoothness **0.55**, rounded off | intensity `lerp(0.09, 0.22, cinematicModeWeight)` | Subtle edge darkening focuses the centre; doubles on Replay/Boundary cinematic cameras. |
| **Film Grain** | Yes | type Thin1 (0), intensity **0.012**, response 0.8 | static | Very light temporal dither/grain; keeps large sky/turf gradients from banding. |
| **Depth of Field** | No (inactive by default) | mode Bokeh, focus 18, focal 50, aperture 5.6, bladeCount 5, bladeCurvature 1 | active only for Replay/Boundary cameras (`cinematicMode`); focus distance tracks camera-to-pitch distance clamped 4–45 m, aperture `lerp(16, 4.2, weight)` | Blurs background/foreground for cinematic replays/boundary shots; no effect during normal batting/bowling. |
| **Motion Blur** | No (inactive by default) | mode 0, quality 1 (Medium), intensity 0.2, clamp 0.05 | active when cinematic weight > 0.05; intensity 0.22 × weight | Adds filmic smear only in cinematic cameras. |

### 5.5 Transparency, emission and special material behaviours

- **Opaque PBR materials** use URP/Lit or custom Cricket shaders with `_Surface 0`, `_SrcBlend 1`, `_DstBlend 0`, `_ZWrite 1`; several architecture materials still carry the legacy `_SPECULAR_SETUP` keyword from the builder, harmless for appearance.
- **Skybox / beam / LED**: Skybox shader writes opaque background; `Cricket/VolumetricLightBeam` is transparent additive (`Blend SrcAlpha One`, `ZWrite Off`, `Cull Back`) with `_BeamColor` alpha driving strength; `Cricket/LedBoard` is opaque and **emissive** (texture × `_BaseColor` × `_EmissionColor` × day/night emission × diode mask × angle term; event flash blends `_FlashColor × (0.75 + 0.45 × pulse)` by `_FlashWeight`).
- **Particles** use URP/Particles/Unlit transparent alpha (`_Surface 1`, `_SrcBlend SrcAlpha`, `_DstBlend OneMinusSrcAlpha`, `_ZWrite 0`, queue 3000); burst pools fade alpha from start alpha to 0 over lifetime; rain uses Stretch billboard mode; shadows off.
- **HDR emissives**: `InteriorGlow` (1.35,1.05,0.65), `FloodlightLampArray` serialized (3.6,3.8,4.2) and runtime (0.18,0.20,0.22)→(3.6,3.8,4.1), sky sun disc ×4.5, LED emission scales 1.28/2.35 (perimeter) & 1.15/2.0 (ribbon), scoreboard 1.25/2.2 — all intentionally above the 1.0 bloom threshold.
- **Shader-level colour transforms** that shift base colours: cloth albedo clamped to 0.86; eye shader darkens luma (up to ×0.52) and applies `col/(1+0.4col)`; skin adds subsurface wrap and peach-fuzz rim; turf wetness darkens ×0.84 (alpha 0.16) at wetness 1.0; pitch wetness darkens clay ×0.76 (1 − 0.24) and raises smoothness; grass blades darken ×0.85 at wetness 1.0; crowd GI boosts ×1.15 at night; shaders add linear fog via `BlendDistanceFog`.
- **UI alpha**: HUD/panels use alpha-blended uGUI Images (0.62–0.97 alpha); banners animate `Text.color.a`; no UI shaders or post-processing volume masks — UI is drawn in overlay canvas space unaffected by scene lighting/bloom.

### 5.6 Config / rendering influence chain (summary)

```
Serialized material colour (sRGB) ──► linearised ──┐
Albedo texture (sRGB) ──► linearised ──────────────┼─► × material / shader tints & procedural masks
Normal/mask textures (linear) ────────────────────┘            │
Direct lights (sun/flood, linear intensity) + Trilight ambient + probes + fog ─► linear lit radiance (HDR)
Skybox (shader, exposure) ─► background (HDR)                  │
                                                               ▼
SSAO (High) ─► ACES tonemap (HDR→LDR) ─► +11 contrast / +8 saturation / exposure ─► split toning (#78808C shadows / #8A8278 highlights) ─► bloom (1.18/0.16 day, 0.96/0.36 night) ─► vignette (black 0.09→0.22) ─► grain 0.012 ─► LDR LUT 32³ ─► sRGB output
```

## 6. Reuse & Preservation Guidance (no changes made)

1. **Pull colours from the assets, not from generator scripts**, unless you intend to rebuild assets: `MeridianUniform.asset` / `RedcliffUniform.asset` for kits, `Config/Players/*.asset` for identity, `Generated/Materials/*.mat` + `Generated/Textures/*.png` for surfaces, `CricketMatchVolume.asset` + `PC_High_RPAsset/Renderer` for grading, and the runtime scripts listed in Deliverable 5 for dynamic states.
2. **Do not normalise similar hues.** The reds (`#EB2924`, `#F22E29`, `#D12924`, `#FA2924`, `#EB3329`), golds (`#F5E02E`, `#FFD126`, `#FFD91A`, `#ECB834`, `#E8BC67`) and teals (`#176C73`, `#0F5761`, `#0F5C66`, `#0C444C`) belong to different systems and brightness levels by design. Replace them only with their own source value.
3. **Keep sRGB/linear flags intact** on any new texture (albedo sRGB, normal/mask linear) and keep HDR emission values >1 as linear floats; do not hex-replace HDR colours.
4. **Team/kit content** should be authored as `CricketTeamUniform` assets (7 colours + pattern) and `CricketPlayerAppearance` assets (skin/hair/facial hair + kit reference), letting the existing `CricketPlayerAppearanceApplier` drive materials via MPB. Use existing IDs (`Meridian`, `Redcliff`) for the shipped clubs.
5. **UI** should reuse the established semantic tokens in `CricketMatchHud`/`CricketHudEventBanner` (navy background, white/muted/pale-blue text, gold `#F5E02E`, wicket red, four green, six cyan, extras orange) rather than inventing new status colours.
6. **Atmosphere / time-of-day** extensions belong in `CricketAtmosphereController.BuildState()` as new presets (all 13 colour fields + scalars + postExposure), so the controller, post-process director and shaders stay in sync automatically.
7. **Never treat `Texture sampled` rows as material colours.** If you need a material colour, use the `.mat` `_BaseColor`/tint; if you need what an albedo looks like, use the sampled clusters. The 18 normal/mask maps are technical data and must not be used as paint colours.
8. **Leave unreferenced legacy assets untouched** unless a separate cleanup task explicitly requests deletion; several are still referenced by C# builders or the graybox prototype.

## 7. Summary of Extracted Colours per Category

| Category | Canonical rows | Distinct HEX in category | Active/Runtime rows |
|---|---|---|---|
| A. Cricket Ground | 65 | 65 | 38 |
| B. Cricket Equipment | 98 | 90 | 51 |
| C. Player Models | 139 | 135 | 89 |
| D. Stadium & Environment | 235 | 199 | 177 |
| E. Game UI | 71 | 56 | 61 |
| F. Visual Effects | 34 | 28 | 23 |
| **Total** | **642** | **557** | **439** |

No project files were modified. Final SHA-256 comparison is recorded in `README.md`.
