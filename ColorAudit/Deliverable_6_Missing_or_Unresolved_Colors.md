# Deliverable 6 — Missing or Unresolved Colors

**Colours that cannot be reliably represented as a single static HEX value — why, where they come from, what IS known, and their impact on the visible palette.**  
Read-only audit · 2026-12-19 · Active scene `Assets/CricketArena/Scenes/CricketPrototypeStadium.unity`

No value in this report is guessed. Where an exact value could be extracted it is in Deliverable 1/2 and `data/color_inventory.csv`. This deliverable records only **genuinely unresolved, continuous, overridden, technical or out-of-scope** items, each marked **UNKNOWN** where appropriate.

## 1. Summary Table

| # | Item | Source asset / file | What is known exactly | What is UNKNOWN (reason) | Impact on visible palette |
|---|---|---|---|---|---|
| 1 | FBX-embedded source textures | `Assets/_Cricket/Art/Characters/Players/Ayaan_Roy.fbx` (16 PNG chunks), `Kofi_Mensah.fbx` (14), `Elias_Okoro.fbx` (14) | Chunk sizes (64×64 to 2048×2048), mean RGB/HEX of each embedded PNG (sampled from FBX binary), count of duplicates. | Texture/material names and per-slot bindings are **UNKNOWN** — binary FBX does not expose a readable material→texture-name map through the audit parser; several chunks are thumbnails/masks. | **None on the rendered game**: every material slot on the three character prefabs is remapped to persistent materials in `_Cricket/Prefabs/Players/Materials/*.mat` (PBR upgrader). FBX textures are source provenance only. |
| 2 | FBX-embedded transient materials | Same 3 FBX files | Material count is unknown from text scan; Unity `materialImportMode: 2` (import via material description) and prefab modifications replace FBX slot materials. | Original embedded material colours/names **UNKNOWN** (not serialized; transient). | None — overridden by persistent `*_Skin_0.mat`, `*_Football_shirt_9.mat`, etc. |
| 3 | Procedural noise / gradient / interpolated colours inside generated textures | `CricketPbrTextureGenerator.cs`, `CricketCharacterPbrUpgrader.cs` (eye atlas), `CricketArenaVisualUpgrade.cs` superseded seeds | All generator seed constants (Deliverable 1 `Texture seed` rows) and the actual exported PNG/embedded textures (sampled clusters + exact top pixels in Appendix T / `data/textures_sampled.json`). | Every intermediate per-pixel blend value is **UNKNOWN as a discrete list** — it is a continuous function of seeded value-noise, gradients and masks (hundreds of thousands of unique pixel colours per texture). | Album palette/clusters fully represent the visible result; the long tail is intentionally not enumerated pixel-by-pixel. |
| 4 | Continuous weather preset transitions | `CricketAtmosphereController.cs` (`LerpState`, `Update`) | All 6 target states (78 exact colour values) and the interpolation formula `Color.Lerp(current, target, 1 − exp(−1.6·dt))`. | Intermediate colours during a transition are **UNKNOWN** as static values — they depend on frame timing and previous preset. | Transient only (≈1–2 s); start/end states are exact. |
| 5 | HDR emission colours as HEX | `FloodlightLampArray.mat` (3.6,3.8,4.2), runtime lamp emission (3.6,3.8,4.1), `InteriorGlow.mat` (1.35,1.05,0.65), sun disc/star/glow additions in sky shader | Exact linear HDR floats (Stages 1–2 tables). | A faithful 8-bit HEX of an HDR (>1.0) colour does not exist; tables show **clamped sRGB previews only** (marked HDR). | Final on-screen colour after ACES + bloom is lower/desaturated than the clamped preview and is **UNKNOWN per frame**. |
| 6 | `EyeIris_Albedo.png` iris region and gameplay eye colour | `Assets/CricketArena/Generated/Textures/EyeIris_Albedo.png`, `CricketCharacterPbrUpgrader.GenerateExactEyeIrisTexture()` | Generator seeds (sclera `#99908A`-class (0.60,0.56,0.54), vein (0.65,0.50,0.46), iris deep brown (0.11,0.065,0.035), warm hazel (0.32,0.19,0.09), limbal dark (0.05,0.035,0.025), pupil (0.015,0.015,0.02)); sampled atlas mean `#998E89`; 98.9% of pixels fall in the `#998E89` cluster; material tint `#D6CFC7`. | The exact visible iris/pupil colour on the characters in motion is **UNRESOLVED** — the exported atlas is overwhelmingly socket-shaded sclera and the tiny iris regions were not individually pixel-measured/verified in a close-up render. | Eyes read as natural dark-dotted eyes; eye-white tint and finish are known; precise iris hue in gameplay is not asserted. |
| 7 | Crowd per-instance shaded shirt colours | `StadiumCrowdRenderer.cs` (`RebuildCrowdData`, `BuildTier`) | 10 base shirt colours, deterministic RNG seed 202607, clustering rule (42% → teal/gold/crimson by quadrant), shade formula `0.85 + rng × 0.30`, skin/trouser arrays. | Every one of thousands of per-instance shaded RGB values is **UNKNOWN** as a single HEX (continuous 0.85–1.15 multiplier × random pick). | Base palette + shading range documented; screen result also depends on lighting/probes/fog. |
| 8 | VFX particle colours on screen | `CricketVfxManager.cs`, runtime materials `CricketPuffMat`, `CricketRainMat`, procedural puff texture | Particle start RGBA, colour-over-lifetime (alpha fades to 0), material tints, 64×64 radial alpha profile. | Exact rendered pixel colour of a particle is **UNKNOWN** — it is `startColor × soft alpha texture × alpha-over-life × lighting/bloom/fog` over changing background. | Effects are intentionally soft/low-alpha; source colours are exact. |
| 9 | UI text edge pixels (font rasterisation) | `CricketMatchHud`, `CricketHudEventBanner`, panels, tactical UI (runtime `LegacyRuntime.ttf` / OS fallback) | Text fill colours (exact) and shadow colours. | Anti-aliased edge pixels are **UNKNOWN** — generated at runtime by Unity's font rasteriser/alpha coverage; not authorable colours. | None — any AA text introduces intermediate blends of fill colour and background. |
| 10 | Superseded textures/materials declared only in scripts (never persisted on disk) | `CricketArenaVisualUpgrade.cs`: `Boards_Sponsor.asset`, `BoundaryRope_Stripe.asset`, `Concrete_Grain.asset`; `StadiumMaterials.cs`: `CrowdGreen/Orange/Purple/Teal.mat`, `ConcreteShade.mat`; `CricketDaySky.mat` intended sky/ground values | Declared seed colours and algorithms (Deliverable 1 `Superseded` rows); the active replacements (`BoundaryRope_Albedo.png`, `Concrete_Albedo.png`, `Boards.mat #0D389E`, `CrowdRenderer`, Atmosphere sky). | Final pixel output of these **non-existent/superseded** textures is **UNKNOWN / not applicable** — the assets are absent from `Generated/` and the texture `.asset` files on disk are older 512² versions than the script requests (e.g. `Grass_Detail.asset` is 512², script asks 1024²; `Boards_Sponsor` never saved). | None for the active scene; listed as superseded history. Do not cite their textures as active palette. |
| 11 | Superseded script values vs serialized asset discrepancies | e.g. `CricketArenaVisualUpgrade` post-processing (contrast 7, saturation 10, bloom 1.25/0.15/0.60, vignette 0.08/0.50, grain 0.015) vs `CricketMatchVolume.asset` (contrast 11, saturation 8, 1.18/0.16/0.65, 0.09/0.55, 0.012); `CricketArenaVisualUpgrade` sun (1,0.96,0.88) × 2.6 vs scene/preset (1,0.95,0.87) × 2.25; `CricketDaySky.mat` serialized (0.72,0.82,0.91)/(0.34,0.36,0.32) vs script intended (0.62,0.76,0.93)/(0.30,0.33,0.26) | Both values are recorded exactly in Deliverable 1 with `Superseded` / `Active` status. | Which pass was visually intended at some historical point is **UNKNOWN**; the **currently effective** value is resolved from serialized assets (`CricketMatchVolume.asset`, scene RenderSettings, controller presets). | Active rendered palette uses only the serialized/effective values; discrepancies are historical. |
| 12 | Root-level GLB snapshot colours in linear space | `Assets/Stadium.glb`, `Assets/Batter Placeholder.glb`, `Assets/Bowler Placeholder.glb`, 6 root stubs | All raw material factors (Appendix G) and embedded images; the GLBs are unreferenced glTFast exports. | Because glTF `baseColorFactor` is linear, raw hex values are linear values; the exporter's exact original sRGB-shader inputs for every non-PBR/custom-shader material in `Stadium.glb` (e.g. custom Cricket/PitchSurface, TurfOutfield, LedBoard, sky, post effects) are **UNKNOWN/not representable** in glTF (only the closest exported factors exist). | None — snapshots are not used by the game. Active values come from the `.mat`/`.png` assets. |
| 13 | Technical normal/mask map pixel colours | 18 textures (e.g. `Pitch_Normal.png`, `Pitch_Mask.png`, `Grass_Normal.png`, `FabricWeave_Normal.png`, `BoundaryRope_Normal.png` …) | Mean/statistics; linear colour space (`sRGBTexture: 0`). | Their pixel RGB values are **NOT visible palette colours** (they encode surface normals or channel masks). Treated as technical data, intentionally not in the visual palette. | None — they affect lighting only, through shading. |
| 14 | Final rendered / post-processed pixel colours | 29 `Assets/Screenshots/**/*.png` (at audit snapshot); any live frame | Sampled rendered clusters/means (Appendix R) and the complete rendering chain (Deliverable 4 §5). | The exact on-screen colour of any surface at a pixel is **UNKNOWN analytically** — it is the product of lighting (sun/flood/ambient/probes), shadows/SSAO, wetness/night globals, specular BRDF, fog, skybox reflections, ACES tonemapping, colour adjustments, split toning, bloom, vignette, film grain, MSAA/HDR precision and display gamma. | Source palette is exact; screenshots only verify appearance. |
| 15 | Unity/URP built-in internals and package caches | `Library/PackageCache`, `Library/ShaderCache`, URP shader libraries, built-in `Skybox/Procedural`, font engine, OS/driver colour pipeline | Project-side configuration of these systems (color space, RP assets, volume values, quality tiers). | Built-in shader source colours / driver-specific presentation colours are **out of scope / UNKNOWN** (package/template internals are not project-authored palette). | Documented only through the settings that drive them. |
| 16 | `TutorialInfo/Icons/URP.png` and TutorialInfo stylesheet chrome | `Assets/TutorialInfo/Icons/URP.png`, `Assets/TutorialInfo/StyleSheets/*.uss` | Link colours `#7DA0FF`, `#3C28D2`, `#0000FF`; panel colours are Unity editor CSS variables. | Icon pixels were not sampled; editor theme variable values resolved at runtime by Unity are **UNKNOWN** and external to the game. | None — Unity Editor tutorial window only. |
| 17 | Alpha-composited UI over live scene | HUD/panels/LED overlays (alpha 0.62–0.97) and particle alphas | Base colours and alpha factors exact. | Final composited colour depends on what is behind the translucent element → **UNKNOWN** per frame. | Expected behaviour; alpha values documented. |
| 18 | Ray-traced / reflection probe feedback & bounce light | Realtime ReflectionProbe + LightProbeGroup, `_CricketNightFactor` & SSAO | Probe setup and intensities (0.85 / 1.0), SSAO parameters. | Exact secondary-bounce tint on every surface is **UNKNOWN** without per-pixel capture (probe captures depend on current sky/time-of-day/lighting). | Documented qualitatively in Deliverable 4 §5.3. |

## 2. FBX-Embedded Source Textures — Measured Data (not used at runtime)

The three character FBX files contain embedded PNG payloads. The table records each distinct payload's size and mean colour; duplicates (identical bytes repeated for multiple material slots) are flagged. **Role/name of each embedded image is UNKNOWN**; none of these images is referenced by the rendered prefab materials.

| FBX | # | Size | Mode | Bytes | Mean HEX | Mean RGB | Duplicate |
|---|---|---|---|---|---|---|---|
| `Ayaan_Roy.fbx` | 0 | 2048×2048 | RGBA | 34,438 | `#000000` | [0, 0, 0] |  |
| `Ayaan_Roy.fbx` | 1 | 1024×1024 | RGBA | 287,362 | `#97938D` | [151, 147, 141] |  |
| `Ayaan_Roy.fbx` | 2 | 512×512 | P | 21,658 | `#455E65` | [69, 94, 101] |  |
| `Ayaan_Roy.fbx` | 3 | 512×512 | P | 36,215 | `#41585F` | [65, 88, 95] |  |
| `Ayaan_Roy.fbx` | 4 | 2048×2048 | P | 665,747 | `#675F64` | [103, 95, 100] |  |
| `Ayaan_Roy.fbx` | 5 | 512×512 | RGB | 71,806 | `#1D2F33` | [29, 47, 51] |  |
| `Ayaan_Roy.fbx` | 6 | 512×512 | RGB | 528,193 | `#7F7FD6` | [127, 127, 214] |  |
| `Ayaan_Roy.fbx` | 7 | 512×512 | RGB | 100,705 | `#166B72` | [22, 107, 114] |  |
| `Ayaan_Roy.fbx` | 8 | 512×512 | RGB | 528,193 | `#7F7FD6` | [127, 127, 214] | yes (same payload) |
| `Ayaan_Roy.fbx` | 9 | 512×512 | RGB | 18,269 | `#E9E5DB` | [233, 229, 219] |  |
| `Ayaan_Roy.fbx` | 10 | 512×512 | RGB | 233,585 | `#7F7FFE` | [127, 127, 254] |  |
| `Ayaan_Roy.fbx` | 11 | 512×512 | RGB | 192,574 | `#CFA85C` | [207, 168, 92] |  |
| `Ayaan_Roy.fbx` | 12 | 512×512 | RGB | 593,647 | `#7F7FFA` | [127, 127, 250] |  |
| `Ayaan_Roy.fbx` | 13 | 512×512 | RGB | 225,254 | `#C6C7BE` | [198, 199, 190] |  |
| `Ayaan_Roy.fbx` | 14 | 512×512 | RGB | 41,157 | `#7F7FFB` | [127, 127, 251] |  |
| `Ayaan_Roy.fbx` | 15 | 2048×2048 | P | 1,278,593 | `#4C5657` | [76, 86, 87] |  |
| `Kofi_Mensah.fbx` | 0 | 2048×2048 | RGBA | 330,501 | `#030302` | [3, 3, 2] |  |
| `Kofi_Mensah.fbx` | 1 | 1024×1024 | RGBA | 287,362 | `#97938D` | [151, 147, 141] |  |
| `Kofi_Mensah.fbx` | 2 | 512×512 | P | 24,845 | `#425A61` | [66, 90, 97] |  |
| `Kofi_Mensah.fbx` | 3 | 512×512 | P | 36,215 | `#41585F` | [65, 88, 95] |  |
| `Kofi_Mensah.fbx` | 4 | 2048×2048 | P | 665,747 | `#675F64` | [103, 95, 100] |  |
| `Kofi_Mensah.fbx` | 5 | 512×512 | RGB | 81,009 | `#343139` | [52, 49, 57] |  |
| `Kofi_Mensah.fbx` | 6 | 512×512 | RGB | 528,193 | `#7F7FD6` | [127, 127, 214] |  |
| `Kofi_Mensah.fbx` | 7 | 512×512 | RGB | 109,880 | `#8A3242` | [138, 50, 66] |  |
| `Kofi_Mensah.fbx` | 8 | 512×512 | RGB | 528,193 | `#7F7FD6` | [127, 127, 214] | yes (same payload) |
| `Kofi_Mensah.fbx` | 9 | 512×512 | RGB | 212,103 | `#CEC1AE` | [206, 193, 174] |  |
| `Kofi_Mensah.fbx` | 10 | 512×512 | RGB | 593,647 | `#7F7FFA` | [127, 127, 250] |  |
| `Kofi_Mensah.fbx` | 11 | 512×512 | RGB | 222,941 | `#D0C3B6` | [208, 195, 182] |  |
| `Kofi_Mensah.fbx` | 12 | 512×512 | RGB | 41,157 | `#7F7FFB` | [127, 127, 251] |  |
| `Kofi_Mensah.fbx` | 13 | 64×64 | RGBA | 3,512 | `#878787` | [135, 135, 135] |  |
| `Elias_Okoro.fbx` | 0 | 2048×2048 | RGBA | 34,438 | `#000000` | [0, 0, 0] |  |
| `Elias_Okoro.fbx` | 1 | 1024×1024 | RGBA | 287,362 | `#97938D` | [151, 147, 141] |  |
| `Elias_Okoro.fbx` | 2 | 512×512 | P | 18,293 | `#445C63` | [68, 92, 99] |  |
| `Elias_Okoro.fbx` | 3 | 512×512 | P | 36,215 | `#41585F` | [65, 88, 95] |  |
| `Elias_Okoro.fbx` | 4 | 2048×2048 | P | 665,747 | `#675F64` | [103, 95, 100] |  |
| `Elias_Okoro.fbx` | 5 | 512×512 | RGB | 71,806 | `#1D2F33` | [29, 47, 51] |  |
| `Elias_Okoro.fbx` | 6 | 512×512 | RGB | 528,193 | `#7F7FD6` | [127, 127, 214] |  |
| `Elias_Okoro.fbx` | 7 | 512×512 | RGB | 100,705 | `#166B72` | [22, 107, 114] |  |
| `Elias_Okoro.fbx` | 8 | 512×512 | RGB | 528,193 | `#7F7FD6` | [127, 127, 214] | yes (same payload) |
| `Elias_Okoro.fbx` | 9 | 512×512 | RGB | 18,269 | `#E9E5DB` | [233, 229, 219] |  |
| `Elias_Okoro.fbx` | 10 | 512×512 | RGB | 233,585 | `#7F7FFE` | [127, 127, 254] |  |
| `Elias_Okoro.fbx` | 11 | 512×512 | RGB | 225,254 | `#C6C7BE` | [198, 199, 190] |  |
| `Elias_Okoro.fbx` | 12 | 512×512 | RGB | 41,157 | `#7F7FFB` | [127, 127, 251] |  |
| `Elias_Okoro.fbx` | 13 | 2048×2048 | P | 983,150 | `#354145` | [53, 65, 69] |  |

Observations: Ayaan and Elias share several identical embedded images (teal shirt `#166B72` mean, skin/normal pages), while Kofi's pack contains a crimson shirt page (`#8A3242` mean) and darker skin pages — matching the two team kits. But the active character materials derive their visible colours from the serialized PBR materials and `CricketPbrTextureGenerator` textures, not from these FBX payloads.

## 3. What Was Reliably Extracted (for contrast)

- Every C# colour literal (505 occurrences) → exact floats, HEX, RGB, file, line.
- Every serialized material colour property (465 rows) → exact RGBA from YAML.
- Every active sky/ambient/fog/light/post-process/kit/profile value → exact serialized or source floats.
- Every raster albedo texture (29) → measured clusters/exact pixels; technical maps (18) → excluded as non-palette.
- Every CricketAnimation pack GLB material factor and all glTF images → extracted; root snapshots → annotated as unreferenced/linear.
- Every shader property default and hardcoded colour constant → listed in Deliverable 1/3.

## 4. Rules for Interpretation

1. **UNKNOWN never means invented.** If a future task needs one of the unresolved values (e.g. gameplay iris hue), obtain it by direct inspection of a close-up render or by decoding the relevant source asset — do not substitute a similar colour from the palette.
2. **Use active/serialized values** from Deliverable 1 for any new work; treat `Superseded` and `UNKNOWN` items as historical or out-of-scope.
3. **Never treat sampled texture pixels, linear glTF factors, technical normal/mask values, or rendered screenshot pixels as the same class of colour** as material `_BaseColor` declarations.
