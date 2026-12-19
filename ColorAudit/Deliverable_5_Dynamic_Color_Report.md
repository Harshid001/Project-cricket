# Deliverable 5 — Dynamic Color Report

**Every colour that changes during gameplay, its source, trigger, formula and when it is applied.**  
Read-only audit · 2026-12-19 · Active scene `Assets/CricketArena/Scenes/CricketPrototypeStadium.unity`

This report separates **runtime / animated / shader-driven / lighting-dependent** colours from the static serialized palette in Deliverable 1. All values below are exact source values. Dynamic colours are produced by C# controllers and shaders at runtime; they do not modify the serialized palette assets (no shared material, texture or ScriptableObject is written at play time).

## 1. Inventory of Dynamic Colour Systems

| # | System / script | Trigger | Colours affected | Mechanism |
|---|---|---|---|---|
| 1 | `CricketAtmosphereController` | Scene enable, F5 key, `StadiumLighting.NightMatch`, `SetPreset()`; continuous lerp per frame | 6 presets × 13 colours (sun, sky top/mid/horizon/ground, sun disc, halo, cloud shadow/light, ambient sky/equator/ground, fog) + HDR lamp emission + beam colour/alpha | `Light.color`, `RenderSettings.*`, `skyboxMaterial.SetColor`, `MaterialPropertyBlock` on lamps/beams, `Shader.SetGlobal*` |
| 2 | `CricketPostProcessDirector` | Every `LateUpdate` in play mode; camera preset Replay/Boundary | Exposure, bloom threshold/intensity, vignette intensity, DOF state/focus/aperture, motion blur state/intensity | Mutates cloned `VolumeProfile` overrides at runtime |
| 3 | `CricketBallVisual` | `OnEnable` + `ApplyVariant(variant)` | Leather & seam `_BaseColor`, smoothness for Red/White/Pink ball variants | `MaterialPropertyBlock` on ball / seam renderers |
| 4 | `CricketPlayerAppearanceApplier` + `CricketStadiumMatchController` + `FieldingManager` | Spawn, role binding, innings change, team selection; every re-apply | Jersey/pattern, collar/cuffs/trim/numbers, trousers, helmet, sleeves, shoes, pad straps/rib highlights, skin, hair, brows/lashes, iris/sclera/teeth, kit overrides | `MaterialPropertyBlock` + `_BaseMap` pattern swap; shared assets untouched |
| 5 | `CricketHudEventBanner` | Match events (wicket, free hit, wide, no ball, six, four, dot ball, over complete) | 8 banner text colours + animated alpha | uGUI `Text.color` + coroutine scale/alpha |
| 6 | `CricketMatchHud` | Delivery outcomes, timing feedback, bowler meter updates, free-hit state, guard/aim labels | Timing text colours (5), wicket flash, meter fill green→red / red-zone red, free-hit gold, legend & frame | uGUI `Image.color` / `Text.color` |
| 7 | Overlay panels (`InningsSummaryPanel`, `MatchResultPanel`, `MatchModeMenu`) | Match phase changes / user input | Scrim/panel/text colours shown per phase (values static per panel) | uGUI Image/Text colours + activation |
| 8 | `CricketLiveScoreboardDisplay` | `DeliveryRecorded`, `PhaseChanged`, snapshot key change | Entire 512×256 LED scoreboard pixel palette + event flash colour & weight | Dynamic `Texture2D.SetPixels32` + `_FlashColor` / `_FlashWeight` material properties |
| 9 | `StadiumLedBoardController` | `DeliveryRecorded` (wicket / six / four) | Perimeter & ribbon LED event flash colour and weight | `MaterialPropertyBlock` `_FlashColor`, `_FlashWeight` on `Cricket/LedBoard` |
| 10 | `StadiumCrowdRenderer` | `OnEnable` / rebuild, `DeliveryRecorded`, `PhaseChanged`, wicket broken, day/night | Per-instance shirt brightness 0.85–1.15; night GI boost ×1.15; (excitement animates motion, not hue) | Instance vectors + `_CricketCrowdExcitement` / `_CricketNightFactor` globals |
| 11 | `CricketGrassRenderer` + grass/turf/pitch/cloth/skin shaders | Time, wind global, rain wetness, night factor | Blade wind sway; wet-surface darkening & sheen; sun translucency; night GI | Global shader vectors/floats consumed in `Cricket/*` shaders |
| 12 | `CricketVfxManager` | Ball bounce, bat contact, wicket break, rain preset, play start | Dust/chalk/motes/rain particle colours (alpha fades to 0) | ParticleSystem start colours + colour-over-lifetime gradient |
| 13 | Tactical overlays (`BallTrackingSystem`, `PlayerPositionTracker`, `TacticalMapUI`, `CameraSwitcher`, `CricketPitchVisualizer`) | Tactical view toggle (Tab / M), ball state changes, toggle clicks | Ball glow state colours, trail gradient, toggle on/off, minimap background/frame, role markers, pitch ring lines | Runtime materials / LineRenderer colours / uGUI colours |
| 14 | `BowlerInputController`, `FieldingManager` | Human bowler aiming; fallback fielders without applier | Aim reticle orange `#FF8C1A`; fielder capsule tint `#D95933` | Runtime URP/Unlit material; MPB fallback |
| 15 | Editor-time `[ExecuteAlways]` previews | Scene view / inspector edits (not gameplay) | Atmosphere applies preset in edit mode; crowd rebuilds; LED scoreboard shows pre-match card; team pattern textures regenerate `OnValidate` | Editor application only |

---

## 2. Weather, Time-of-Day & Stadium Lighting (`CricketAtmosphereController`)

**File:** `Assets/CricketArena/Scripts/Visuals/CricketAtmosphereController.cs` (on `Stadium`, `[ExecuteAlways]`). Serialized scene values: `activePreset: 0`, `transitionSpeed: 1.6`, `primaryFloodlightIntensity: 26000`, `concourseLightIntensity: 180` (scene override; code default 220), `windDirectionXZ: (0.85, 0.52)`, `enableHotkeyCycle: 1`.

### 2.1 Presets, enum values and triggers

| Enum | Preset | Active by default | Triggered by | sunIntensity | shadowStrength | skyExposure | floodlightFactor | postExposure |
|---|---|---|---|---|---|---|---|---|
| 0 | `ClearAfternoon` | **Yes** | serialized `activePreset=0`; `StadiumLighting` day toggle | 2.25 | 0.78 | 1 | 0 | 0 |
| 1 | `OvercastCloudy` | No | F5 cycle | 1.45 | 0.42 | 0.95 | 0.25 | 0.05 |
| 2 | `GoldenSunset` | No | F5 cycle | 2.35 | 0.82 | 1.05 | 0.55 | 0.05 |
| 3 | `DuskTwilight` | No | F5 cycle | 0.75 | 0.55 | 0.95 | 0.88 | 0.1 |
| 4 | `NightFloodlit` | No | `StadiumLighting.nightMatch=true`; `StadiumLighting.NightMatch` setter, F5 cycle | 0.14 | 0.35 | 0.95 | 1.1 | 0.02 |
| 5 | `LightRain` | No | F5 cycle | 1.15 | 0.35 | 0.92 | 0.68 | 0.1 |

- **F5 hotkey** (`enableHotkeyCycle`, play mode only): `CyclePreset()` advances enum +1 modulo 6 (`ClearAfternoon → OvercastCloudy → GoldenSunset → DuskTwilight → NightFloodlit → LightRain → ClearAfternoon`).
- **`StadiumLighting`** (`Assets/CricketArena/Scripts/Stadium/StadiumLighting.cs`): when its `nightMatch` bool changes (Inspector/`NightMatch` setter), calls `atmosphere.SetPreset(nightMatch ? NightFloodlit : ClearAfternoon, instant: !Application.isPlaying)`. Because the AtmosphereController is present on `Stadium`, the component's own fallback ambient/fog/camera code is skipped.
- **Transition:** `SetPreset(preset, instant=false)` sets `target = BuildState(preset)`; each play-mode `Update` moves `current` toward `target` with `t = 1 − exp(−transitionSpeed × dt)` (`dt = min(0.05, Time.deltaTime)`), using `Color.Lerp` on all 13 colour fields (and `Mathf.Lerp` on scalars, `LerpAngle` on sun Euler). `SetPreset(..., instant:true)` / `ApplyImmediate` snap directly. `OnEnable` and edit-mode `OnValidate` apply immediately.

### 2.2 Complete colour matrix — 6 presets × 13 colour fields

Cells show the sRGB HEX, exact RGBA floats and role. `sunColor` drives the directional light; `skyTop/Mid/Horizon/Ground`, `sunDisc`, `sunHalo`, `cloudShadow` (→`_CloudTint`), `cloudLight` drive the `Cricket/AtmosphericSky` skybox material; `ambient*` and `fogColor` drive `RenderSettings`.

| Field (target) | **ClearAfternoon** | **OvercastCloudy** | **GoldenSunset** | **DuskTwilight** | **NightFloodlit** | **LightRain** |
|---|---|---|---|---|---|---|
| **Sun Color** (`sunColor`) | `#FFF2DE`<br><sub>(1, 0.95, 0.87)</sub> | `#EBF2FF`<br><sub>(0.92, 0.95, 1)</sub> | `#FFA85C`<br><sub>(1, 0.66, 0.36)</sub> | `#F08A57`<br><sub>(0.94, 0.54, 0.34)</sub> | `#8CADF2`<br><sub>(0.55, 0.68, 0.95)</sub> | `#D6E3F5`<br><sub>(0.84, 0.89, 0.96)</sub> |
| **Sky Zenith (Top)** (`skyTop`) | `#2159B8`<br><sub>(0.13, 0.35, 0.72)</sub> | `#526680`<br><sub>(0.32, 0.4, 0.5)</sub> | `#243D7A`<br><sub>(0.14, 0.24, 0.48)</sub> | `#0A1438`<br><sub>(0.04, 0.08, 0.22)</sub> | `#03050E`<br><sub>(0.012, 0.02, 0.055)</sub> | `#334257`<br><sub>(0.2, 0.26, 0.34)</sub> |
| **Sky Mid** (`skyMid`) | `#5796DE`<br><sub>(0.34, 0.59, 0.87)</sub> | `#7A8A9E`<br><sub>(0.48, 0.54, 0.62)</sub> | `#756180`<br><sub>(0.46, 0.38, 0.5)</sub> | `#242957`<br><sub>(0.14, 0.16, 0.34)</sub> | `#060916`<br><sub>(0.022, 0.036, 0.085)</sub> | `#526173`<br><sub>(0.32, 0.38, 0.45)</sub> |
| **Sky Horizon** (`skyHorizon`) | `#B3D4ED`<br><sub>(0.7, 0.83, 0.93)</sub> | `#A3B0BD`<br><sub>(0.64, 0.69, 0.74)</sub> | `#F28F4D`<br><sub>(0.95, 0.56, 0.3)</sub> | `#7A4D57`<br><sub>(0.48, 0.3, 0.34)</sub> | `#0E1322`<br><sub>(0.055, 0.075, 0.135)</sub> | `#758594`<br><sub>(0.46, 0.52, 0.58)</sub> |
| **Sky Ground Bounce** (`skyGround`) | `#333D29`<br><sub>(0.2, 0.24, 0.16)</sub> | `#333B30`<br><sub>(0.2, 0.23, 0.19)</sub> | `#33291F`<br><sub>(0.2, 0.16, 0.12)</sub> | `#12141A`<br><sub>(0.07, 0.08, 0.1)</sub> | `#040506`<br><sub>(0.015, 0.018, 0.025)</sub> | `#242B24`<br><sub>(0.14, 0.17, 0.14)</sub> |
| **Sun Disc** (`sunDiscColor`) | `#FFF2D1`<br><sub>(1, 0.95, 0.82)</sub> | `#E6EBF5`<br><sub>(0.9, 0.92, 0.96)</sub> | `#FFC76B`<br><sub>(1, 0.78, 0.42)</sub> | `#FF9E52`<br><sub>(1, 0.62, 0.32)</sub> | `#B3CCFF`<br><sub>(0.7, 0.8, 1)</sub> | `#D1DBEB`<br><sub>(0.82, 0.86, 0.92)</sub> |
| **Sun Halo** (`sunHaloColor`) | `#FFDBA8`<br><sub>(1, 0.86, 0.66)</sub> | `#BFC9D9`<br><sub>(0.75, 0.79, 0.85)</sub> | `#FF8538`<br><sub>(1, 0.52, 0.22)</sub> | `#D96B42`<br><sub>(0.85, 0.42, 0.26)</sub> | `#334773`<br><sub>(0.2, 0.28, 0.45)</sub> | `#A6B3C7`<br><sub>(0.65, 0.7, 0.78)</sub> |
| **Cloud Shadow Tint** (`cloudShadow`) | `#ADBDD1`<br><sub>(0.68, 0.74, 0.82)</sub> | `#75808F`<br><sub>(0.46, 0.5, 0.56)</sub> | `#6B4D61`<br><sub>(0.42, 0.3, 0.38)</sub> | `#292942`<br><sub>(0.16, 0.16, 0.26)</sub> | `#080A14`<br><sub>(0.03, 0.04, 0.08)</sub> | `#475261`<br><sub>(0.28, 0.32, 0.38)</sub> |
| **Cloud Lit Color** (`cloudLight`) | `#FFFCF5`<br><sub>(1, 0.99, 0.96)</sub> | `#C7D1DB`<br><sub>(0.78, 0.82, 0.86)</sub> | `#FFB370`<br><sub>(1, 0.7, 0.44)</sub> | `#AD6B61`<br><sub>(0.68, 0.42, 0.38)</sub> | `#171C2E`<br><sub>(0.09, 0.11, 0.18)</sub> | `#8C99A8`<br><sub>(0.55, 0.6, 0.66)</sub> |
| **Ambient Sky** (`ambientSky`) | `#85ADE6`<br><sub>(0.52, 0.68, 0.9)</sub> | `#8F9EB3`<br><sub>(0.56, 0.62, 0.7)</sub> | `#70668C`<br><sub>(0.44, 0.4, 0.55)</sub> | `#2E385C`<br><sub>(0.18, 0.22, 0.36)</sub> | `#1C243D`<br><sub>(0.11, 0.14, 0.24)</sub> | `#758599`<br><sub>(0.46, 0.52, 0.6)</sub> |
| **Ambient Equator** (`ambientEquator`) | `#617357`<br><sub>(0.38, 0.45, 0.34)</sub> | `#616B66`<br><sub>(0.38, 0.42, 0.4)</sub> | `#7A5C47`<br><sub>(0.48, 0.36, 0.28)</sub> | `#2E2938`<br><sub>(0.18, 0.16, 0.22)</sub> | `#161A26`<br><sub>(0.085, 0.1, 0.15)</sub> | `#525C59`<br><sub>(0.32, 0.36, 0.35)</sub> |
| **Ambient Ground** (`ambientGround`) | `#38402B`<br><sub>(0.22, 0.25, 0.17)</sub> | `#333829`<br><sub>(0.2, 0.22, 0.16)</sub> | `#33291C`<br><sub>(0.2, 0.16, 0.11)</sub> | `#12140F`<br><sub>(0.07, 0.08, 0.06)</sub> | `#090B08`<br><sub>(0.035, 0.042, 0.032)</sub> | `#292E21`<br><sub>(0.16, 0.18, 0.13)</sub> |
| **Fog Color** (`fogColor`) | `#ADC9E6`<br><sub>(0.68, 0.79, 0.9)</sub> | `#9EABB8`<br><sub>(0.62, 0.67, 0.72)</sub> | `#C28C6B`<br><sub>(0.76, 0.55, 0.42)</sub> | `#3D3347`<br><sub>(0.24, 0.2, 0.28)</sub> | `#0A0E1A`<br><sub>(0.04, 0.055, 0.1)</sub> | `#738291`<br><sub>(0.45, 0.51, 0.57)</sub> |

### 2.3 Non-colour preset scalars

| Parameter | ClearAfternoon | OvercastCloudy | GoldenSunset | DuskTwilight | NightFloodlit | LightRain | Effect on colour / rendering |
|---|---|---|---|---|---|---|---|
| `sunIntensity` | 2.25 | 1.45 | 2.35 | 0.75 | 0.14 | 1.15 | Directional sun brightness; sun light disabled when ≤ 0.01 (never in any preset). |
| `shadowStrength` | 0.78 | 0.42 | 0.82 | 0.55 | 0.35 | 0.35 | Darkness of direct sun shadows (multiplier on shadow attenuation). |
| `cloudCoverage` | 0.34 | 0.82 | 0.42 | 0.35 | 0.28 | 0.92 | Cloud cover threshold; shifts sky between gradient and cloud colours. |
| `cloudOpacity` | 0.7 | 0.92 | 0.8 | 0.68 | 0.48 | 0.96 | Opacity of blended cloud colours. |
| `starIntensity` | 0 | 0 | 0.05 | 0.45 | 1.25 | 0 | Additive white star brightness at night (0–1.25). |
| `cityGlow` | 0 | 0 | 0.15 | 0.5 | 0.72 | 0 | Adds `_CityGlowColor #F29447` horizon glow. |
| `skyExposure` | 1 | 0.95 | 1.05 | 0.95 | 0.95 | 0.92 | Multiplies entire skybox output before tonemapping. |
| `fogStart` | 155 | 120 | 135 | 140 | 120 | 95 | Start distance of linear haze (m). |
| `fogEnd` | 360 | 310 | 330 | 340 | 330 | 260 | End distance of linear haze (m). |
| `floodlightFactor` | 0 | 0.25 | 0.55 | 0.88 | 1.1 | 0.68 | Master switch/brightness for floodlights, lamp emission, volumetric beams, night bloom & crowd GI boost. |
| `volumetricAlpha` | 0 | 0 | 0.045 | 0.09 | 0.12 | 0.06 | Alpha of the additive floodlight beam cones (0 = cones disabled). |
| `rainIntensity` | 0 | 0 | 0 | 0 | 0 | 0.65 | Rain particle emission rate = rainIntensity × 900/s; plays/stops rain system. |
| `surfaceWetness` | 0 | 0.1 | 0 | 0.05 | 0.1 | 0.75 | Global `_CricketRainWetness`: darkens turf/pitch/grass/cloth, raises smoothness, suppresses pitch dust VFX above 0.5. |
| `windStrength` | 0.32 | 0.55 | 0.35 | 0.25 | 0.22 | 0.85 | Global `_CricketWindStrength`: grass/cloud wind response. |
| `postExposure` | 0 | 0.05 | 0.05 | 0.1 | 0.02 | 0.1 | Added to ColorAdjustments.postExposure by CricketPostProcessDirector. |
| `sunEuler` (x,y,z) | (38, -34, 0) | (48, -35, 0) | (14, -62, 0) | (4, -74, 0) | (52, -32, 0) | (44, -40, 0) | Sun direction; moves sun disc/halo in the sky and rotates shadow direction. |

### 2.4 How each preset state is applied (`ApplyState`, lines 229–350)

| Target | Exact application rule | Affected colours |
|---|---|---|
| **Sun** | `RenderSettings.sun = sunLight`; rotation = `sunEuler`; `color = sunColor`; `intensity = sunIntensity`; `shadowStrength`; `enabled = sunIntensity > 0.01`. ClearAfternoon `#FFF2DE` 2.25; NightFloodlit `(0.55,0.68,0.95)` `#8CADF2` 0.14 (moon rim). | Sunlight & shadows |
| **Skybox** | `SetColor` for `_SkyTopColor`, `_SkyMidColor`, `_SkyHorizonColor`, `_GroundColor`, `_SunDiscColor`, `_SunHaloColor`, `_CloudTint` (cloudShadow), `_CloudLightColor`, `SetVector _SunDirection`, `_CloudCoverage`, `_CloudOpacity`, `_StarIntensity`, `_CityGlowIntensity`, `_Exposure`. `_CityGlowColor` stays `#F29447`. | Entire sky dome/clouds/sun/stars/city glow |
| **Ambient** | `ambientMode = Trilight`; `ambientSkyColor`, `ambientEquatorColor`, `ambientGroundColor`; `ambientIntensity = 1`. | GI in shadowed areas, underside fill, character faces |
| **Fog** | `fog = true`, `FogMode.Linear`, `fogColor`, `fogStartDistance`, `fogEndDistance`. | Distance haze & fog blend in all custom shaders |
| **Camera** | `Camera.main.clearFlags = Skybox` every apply. | Prevents flat void background |
| **Floodlights** | For each spot: `enabled = floodlightFactor > 0.02`; `intensity = 26000 × scale × floodlightFactor`, where `scale = 0.12` if object name contains `RoofPod` else 1.0. Light colours are fixed hardware colours (`#F5FAFF` spots, `#F2F7FF` roof pods). | Night visibility, cool white key/fill on pitch/players |
| **Concourse lights** | `enabled = floodOn OR ambientSky.grayscale < 0.45`; `intensity = 180 × max(0.22, floodlightFactor)` (scene override 180; code default 220). Colour `#FFE0AD`. | Warm fill around concourses/vomitories |
| **Lamp emissive panels** | `_EmissionColor = Color.Lerp((0.18, 0.20, 0.22), (3.6, 3.8, 4.1), floodlightFactor)` via `MaterialPropertyBlock` on renderers named `LampBank`/`LampPanel`. | Floodlight LED face glow + bloom source |
| **Volumetric beams** | `_BeamColor = (0.90, 0.94, 1.0, volumetricAlpha)` via MPB on `VolumetricBeam` renderers; renderers enabled only if `volumetricAlpha > 0.005`. (Shader adds Fresnel `pow(abs(N·V), 2.5)` and axial fade `pow(1−uv.y, 1.7)`, additive blend.) | Light shafts during sunset/dusk/night/rain |
| **Rain** | `emission.rateOverTime = rainIntensity × 900`; plays if `rainIntensity > 0.02`, otherwise stops emitting. | Rain only in LightRain (`0.65 → 585 particles/s`) |
| **Global shader inputs** | `_CricketWindDir = normalize(0.85, 0.52)` as `(x,0,z,0)`; `_CricketWindStrength`; `_CricketRainWetness`; `_CricketNightFactor = floodlightFactor`. | Grass wind, cloud drift, wet darkening, night GI/LED boost |

### 2.5 Shader response to dynamic globals

| Shader / material | Global read | Dynamic colour effect |
|---|---|---|
| `Cricket/TurfOutfield` (outfield) | `_CricketRainWetness`, `_CricketNightFactor` (via ambient/lighting) | Wetness: albedo × `(1 − wetness × 0.16)`; smoothness `lerp(0.03, 0.34, wetness × …)`; enables wet specular only when wetness > 0.18; backlit tint reduced by `(1 − wetness × 0.6)`. |
| `Cricket/PitchSurface` | `_CricketRainWetness` | Compacted clay darkened × `(1 − wetness × 0.24)`; smoothness adds wetness × `lerp(0.32, 0.14, microClay)`; wet specular enabled when wetness > 0.15. |
| `Cricket/GrassBlade` | `_CricketWindDir`, `_CricketWindStrength`, `_CricketRainWetness` | Wind bend/gust motion; albedo × `(1 − wetness × 0.15)`; smoothness `lerp(0.04, 0.25, wetness)`. |
| `Cricket/CharacterCloth` | `_CricketRainWetness` | Albedo × `(1 − wetness × 0.18)`; smoothness `lerp(_Smoothness, 0.28, wetness)`; wet specular if wetness > 0.2; sheen `#596166` rim. |
| `Cricket/CharacterSkin` | `_CricketRainWetness` | Smoothness + wetness × 0.24; subsurface `#C23D24` wrap unchanged. |
| `Cricket/CharacterEye` | — | No wetness; constant luma clamp & filmic response. |
| `Cricket/CrowdInstanced` | `_CricketNightFactor`, `_CricketCrowdExcitement` | `bakedGI × lerp(1.0, 1.15, nightFactor)` brightens spectators at night; excitement drives arm raise/jump/sway only. |
| `Cricket/LedBoard` | `_CricketNightFactor` | Emission multiplier `lerp(_DayEmission, _NightEmission, saturate(nightFactor))` (perimeter 1.28→2.35, ribbon 1.15→2.0, scoreboard 1.25→2.2); event flash pulse `0.75 + 0.45 × sin(t×8.5 − u×12)`. |
| `Cricket/AtmosphericSky` | `_Time` (cloud drift), `_StarIntensity`, `_CityGlowIntensity` | Twinkling additive white stars; `#F29447` city glow band; slow cloud motion. |
| `Cricket/TurfOutfield` / blades | `_CricketNightFactor` | Not read directly; night lighting/ambient changes plus bloom director drive the visible night look. |

### 2.6 Serialized vs dynamic environment values (what you see at load)

| Item | Serialized value | Runtime value at ClearAfternoon (default) |
|---|---|---|
| Skybox `CricketAtmosphericSky.mat` | top `#2159B8`, mid `#5796DE`, horizon `#B2D4ED`, ground `#333D29`, disc `#FFF2D1`, halo `#FFDBA8`, cloud `#ADBDD1`/`#FFFCF5` | Same values (preset matches material). |
| RenderSettings | ambient `#85ADE6`/`#617357`/`#38402B`, fog `#ADC9E6` 155–360 m, Trilight | Same (re-applied every OnEnable). |
| Sun Light | colour `#FFF2DE`, intensity 2.25, rotation (38, −34, 0) ClearAfternoon | Same. |
| Floodlights / concourse / lamps | lights disabled (`m_Enabled: 0`, intensity 0/39.6 serialized leftovers); lamp material emission HDR (3.6, 3.8, 4.2) | Lights disabled (`floodlightFactor 0`); concourse enabled condition `floodOn OR ambientSky.grayscale < 0.45` is false (ClearAfternoon `Color.grayscale = 0.299×0.52 + 0.587×0.68 + 0.114×0.90 ≈ 0.657`), so concourse lights are also disabled; lamp MPB emission set to `(0.18, 0.20, 0.22)`; beams disabled. |
| Main Camera | clearFlags Skybox, background `#050814` | Skybox visible; background unused. |

---

## 3. Post-Processing Director (`CricketPostProcessDirector`)

**File:** `Assets/CricketArena/Scripts/Visuals/CricketPostProcessDirector.cs` (`Cricket Cinematic Post Process`, Volume priority 1, weight 1). At runtime it clones `CricketMatchVolume.asset` (`Instantiate(sharedProfile)`) and mutates only the clone, so the serialized profile stays untouched.

| Output | Formula / trigger | Day (floodlightFactor 0) | Night (floodlightFactor 1.10) | Notes |
|---|---|---|---|---|
| `ColorAdjustments.postExposure` | `= atmosphere.CurrentPostExposure` (smoothed preset value) every `LateUpdate` | 0.0 (ClearAfternoon) / 0.05 (Overcast, Sunset) / 0.10 (Dusk, LightRain) / 0.02 (Night) | 0.02 | Directly raises/lowers overall luminance & bloom input. |
| `Bloom.threshold` | `lerp(1.18, 0.96, clamp01(floodlightFactor))` | 1.18 | 0.96 | Lower threshold at night lets more lit surfaces bloom. |
| `Bloom.intensity` | `lerp(0.16, 0.36, clamp01(floodlightFactor))` | 0.16 | 0.36 | Night bloom is 2.25× stronger. |
| `Vignette.intensity` | `lerp(0.09, 0.22, currentDofWeight)`; `currentDofWeight` moves toward 1 at 4/s for camera presets Replay or Boundary | 0.09 in gameplay; up to 0.22 in Replay/Boundary | same | Darkens edges for cinematic cameras. |
| `DepthOfField.active / focusDistance / aperture` | active when `currentDofWeight > 0.02`; focus tracks camera-to-pitch distance clamped 4–45 m, smoothed `1 − exp(−8 dt)`; aperture `lerp(16, 4.2, weight)` | inactive (aperture 16, focus 18) | inactive in gameplay | Only Replay/Boundary cameras blur background. |
| `MotionBlur.active / intensity` | active when weight > 0.05; `intensity = 0.22 × weight` | inactive (0) | inactive in gameplay | Cinematic cameras only. |
| Static grading | ACES, contrast +11, saturation +8, split-toning `#78808C` shadows / `#8A8278` highlights (balance 6), colorFilter white, film grain Thin1 0.012 | always | always | See Deliverable 4 §5.4 for full values. |

---

## 4. Cricket Ball Variants (`CricketBallVisual`)

**File:** `Assets/CricketArena/Scripts/Visuals/CricketBallVisual.cs` (on `Assets/_Cricket/Prefabs/CricketBall.prefab`; serialized `variant: 0`, `leatherRenderer` + `seamRenderer` wired to the ball and `Stitched Seam`). `OnEnable` applies `variant`; `ApplyVariant(CricketBallVariant v)` is the public runtime/Inspector switch. No gameplay script currently calls `ApplyVariant` — the match ball stays on enum 0 (`RedTest`) unless changed externally; the Editor `CricketEquipmentUpgrader` sets RedTest when rebuilding the prefab.

| Enum | Variant | Leather `_BaseColor` | Seam `_BaseColor` | Leather smoothness | Applied when |
|---|---|---|---|---|---|
| 0 (default) | `RedTest` | `(0.56, 0.08, 0.07)` `#8F1412` | `(0.88, 0.85, 0.76)` `#E0D9C2` | 0.60 | Serialized default on the active match ball; `OnEnable` re-applies on pool reuse. |
| 1 | `WhiteOdi` | `(0.88, 0.87, 0.83)` `#E0DED4` | `(0.14, 0.28, 0.16)` `#244729` | 0.56 | `ApplyVariant(WhiteOdi)` |
| 2 | `PinkDayNight` | `(0.86, 0.28, 0.44)` `#DB4770` | `(0.14, 0.12, 0.14)` `#241F24` | 0.64 | `ApplyVariant(PinkDayNight)` |

Both colours are written via `MaterialPropertyBlock` to `_BaseColor` + `_Smoothness` (leather) and `_BaseColor` (seam); the shared `CricketBallLeather_AAA.mat` (`#941613`) and `CricketBallSeam_AAA.mat` (`#E0D9C2`) assets are not modified. Note the active ball also has an HDR-free `SeamRed.mat` (`#7A090B`) legacy asset that is not applied.

---

## 5. Player Appearance & Team Kit Dynamics

### 5.1 Wiring in the active scene

| Field / object | Serialized reference | Role at runtime |
|---|---|---|
| `CricketStadiumMatchController.teamKitPlayer1` | `Assets/_Cricket/Config/Teams/MeridianUniform.asset` | Kit worn by Player 1's side in both innings. |
| `CricketStadiumMatchController.teamKitPlayer2` | `Assets/_Cricket/Config/Teams/RedcliffUniform.asset` | Kit worn by Player 2's side in both innings. |
| `nonStrikerAppearance` | `Assets/_Cricket/Config/Players/Tomas_Vale.asset` | Identity/appearance for the runtime-created `Non-Striker (Runtime)` (uses Ayaan Roy prefab geometry). |
| `Batter Placeholder` → `CricketPlayerAppearanceApplier` | `appearance = Ayaan_Roy.asset`, `importedModelPrefab = Ayaan_Roy.prefab` | Striker; base kit/identity then team kit override applied. |
| `Bowler Placeholder` → `CricketPlayerAppearanceApplier` | `appearance = Kofi_Mensah.asset`, `importedModelPrefab = Kofi_Mensah.prefab` | Current bowler (spawned/activated fielders also use the fielding kit). |
| `FieldingManager.keeperAppearance` / fielders | `Elias_Okoro.asset` + fielder profiles assigned by `CricketStadiumMatchController` (Kofi / Ravi / Mateo etc. on Kofi/Ayaan prefabs) | Keeper & fielders wear the fielding side's kit override. |

**Kit assignment logic (`ApplyRoleBindings`, lines 563–583):** `battingPlayer = Match.Players.BattingPlayerIndex`; `currentFieldingKit = battingPlayer == 1 ? teamKitPlayer2 : teamKitPlayer1`; `battingKit = battingPlayer == 1 ? teamKitPlayer1 : teamKitPlayer2`; `ApplyKitTo(batter, battingKit)`, `ApplyKitTo(nonStriker, battingKit)`; `fielding.Setup(fieldPreset, currentFieldingKit)` re-applies the kit to keeper and every fielder. `ApplyTeamOverride(kit)` calls `ApplyAppearance(appearance)` again so all MPB colours are recomputed immediately. Overrides flip automatically at the innings break when `ApplyRoleBindings` runs again. No asset is ever mutated.

### 5.2 Slot-to-colour resolution rules (`CricketPlayerAppearanceApplier.TryResolveColor`, method — line numbers shift with concurrent external edits)

| Renderer/material key contains (in order) | Resulting colour | Mechanism / exception |
|---|---|---|
| `grille`, `internal padding`, `helmetpadding`, `skin detail`, `tongue`, `mouth` | **No override** (serialized material colour / authored texture remains). | Return false. |
| `raised rib`, `padrib`, `finger guard`, `glovefingerpad`, `back pad` | `Lerp(Team.Gloves, white, 0.55)` (derived highlight) | MPB `_BaseColor` |
| `pad strap`, `padstrap` | `Team.Helmet` (fallback `(0.18,0.20,0.20)` `#2E3333` if no team) | MPB `_BaseColor` |
| `iris`, `pupil` | `(0.14, 0.09, 0.06)` `#24170F` | Facial fallback (authored EyeIris texture bypasses colour override and only receives finish). |
| `eyebrow`, `eyelash` | `Lerp(appearance.HairColor, black, 0.35)` (derived) | MPB `_BaseColor` |
| `eyes`, `sclera`, `eyeball` | `(0.92, 0.91, 0.89)` `#EBE8E3` | MPB `_BaseColor` when no authored eye atlas is bound. |
| `teeth` | `(0.90, 0.88, 0.84)` `#E6E0D6` | MPB `_BaseColor` when no authored texture. |
| `skin`, `face`, `neck`, `ear` | `appearance.SkinTone` | MPB `_BaseColor` |
| `facial hair`, `beard`, `moustache` | `appearance.FacialHairColor` | MPB `_BaseColor` |
| `hair` | `appearance.HairColor` | MPB `_BaseColor` |
| `helmet`, `cap` | `Team.Helmet` | MPB `_BaseColor` |
| `glove`, `keeper glove` | `Team.Gloves` | MPB `_BaseColor` |
| `shoe`, `boot`, `sneaker` (and not midsole/outsole/lace) | `Team.Shoes` | MPB `_BaseColor` |
| `trouser`, `pants`, `short`, `leg` | `Team.Trousers` | MPB `_BaseColor` |
| `sleeve` | `Team.Sleeves` | MPB `_BaseColor` (note: ArmSleeve shader actually reads `_SleeveColor`, so arm guards keep their material `_SleeveColor`; cloth sleeve renderers such as shirt sleeves are covered by jersey / cloth rules) |
| `pad`, `guard` | `Team.Gloves` | MPB `_BaseColor` |
| `number outline` | `Team.Primary` | MPB `_BaseColor` |
| `collar`, `cuff`, `jersey number`, `chest panel`, `trim`, `stripe`, `crest` | `Team.Secondary` | MPB `_BaseColor` |
| `jersey`, `shirt`, `torso`, `fabric`, `cloth` | `Team.Primary` | MPB `_BaseColor`; if Team has `JerseyPatternTexture`, it is bound to `_BaseMap`/`_MainTex` via MPB and `_BaseColor` becomes white (shown as `#FFFFFF`). Only materials without authored `_BaseMap` take this path (imported shirt/trouser/collar use bump-only maps). |
| anything else | No override | Returns false. |

**Authored-texture protection (`ApplyMaterialColors`, authored-texture skip block):** for imported models, materials with a `_BaseMap`/`_MainTex` are skipped (texture keeps its pixels) unless they are facial features (eyes/teeth/tongue/mouth), which only receive finish overrides. This is why batting pads/gloves on `LeatherPad_Albedo.png`, arm-sleeve bump-only materials, and the eye atlas keep their authored look while jerseys, collars, trousers, helmets and shoes are kit-coloured.

**Finish values (smoothness / metallic) pushed alongside colours:** eyes 0.85/0, iris 0.55/0, teeth 0.30/0, skin 0.29/0, hair 0.21/0, helmet 0.45/0.08, grille 0.55/0.85, pads/gloves 0.25/0, cloth 0.16/0, trousers 0.18/0, shoes 0.30/0, bat 0.22/0.

### 5.3 Team kit colour slots at runtime

| Slot | Meridian (Team 1) | Applied to | Redcliff (Team 2) | Applied to |
|---|---|---|---|---|
| Jersey base / pattern | `#176C73` (0.0901961, 0.423529, 0.45098) | jersey/shirt/torso/fabric/cloth; number outline | `#8B3343` (0.545098, 0.2, 0.262745) | jersey/shirt/torso/fabric/cloth; number outline |
| Collar, cuffs, numbers, chest panels, trims | `#E8BC67` (0.909804, 0.737255, 0.403922) | collar/cuff/jersey number/chest panel/trim/stripe/crest + identity markers | `#E6D8C3` (0.901961, 0.847059, 0.764706) | collar/cuff/jersey number/chest panel/trim/stripe/crest + identity markers |
| Sleeves | `#E8BC67` (0.909804, 0.737255, 0.403922) | sleeve-named cloth parts | `#E6D8C3` (0.901961, 0.847059, 0.764706) | sleeve-named cloth parts |
| Trousers | `#23383A` (0.137255, 0.219608, 0.227451) | trouser/pants/short/leg | `#35323A` (0.207843, 0.196078, 0.227451) | trouser/pants/short/leg |
| Helmet + pad straps | `#123B41` (0.0705882, 0.231373, 0.254902) | helmet/cap; pad strap/padstrap | `#48202B` (0.282353, 0.12549, 0.168627) | helmet/cap; pad strap/padstrap |
| Gloves, pads, pad-rib base | `#F2EBDD` (0.94902, 0.921569, 0.866667) | glove/keeper glove; pad/guard; base of rib highlight | `#F0E5D4` (0.941176, 0.898039, 0.831373) | glove/keeper glove; pad/guard; base of rib highlight |
| Shoes | `#18292A` (0.0941176, 0.160784, 0.164706) | shoe/boot/sneaker (not midsole/outsole/lace) | `#22242B` (0.133333, 0.141176, 0.168627) | shoe/boot/sneaker (not midsole/outsole/lace) |

**Generated jersey pattern textures:** `MeridianJerseyPattern.asset` (primary teal + weave 0.02–0.075 in normal regions, secondary gold in shoulder-band bands `v 0.69–0.73` and `0.76–0.87`) and `RedcliffJerseyPattern.asset` (crimson + weave, ivory chest hoop `v 0.40–0.57`). Sampled clusters in Deliverable 1 §C. The textures are regenerated by `CricketTeamUniform.OnValidate` / `SetDefinition` if edited.

### 5.4 Derived runtime blends (actual computed results)

| Derivation | Source formula | Inputs | Computed result |
|---|---|---|---|
| Brow / lash colour — Ayaan Roy | `Lerp(HairColor, black, 0.35)` | hair `#20150F` | `#150E0A` (0.0816, 0.0535, 0.0382) |
| Brow / lash colour — Tomas Vale | `Lerp(HairColor, black, 0.35)` | hair `#563B2D` | `#38261D` (0.2192, 0.1504, 0.1147) |
| Brow / lash colour — Jamil Cruz | `Lerp(HairColor, black, 0.35)` | hair `#17120F` | `#0F0C0A` (0.0586, 0.0459, 0.0382) |
| Brow / lash colour — Kofi Mensah | `Lerp(HairColor, black, 0.35)` | hair `#17120E` | `#0F0C09` (0.0586, 0.0459, 0.0357) |
| Brow / lash colour — Ravi Sen | `Lerp(HairColor, black, 0.35)` | hair `#211710` | `#150F0A` (0.0841, 0.0586, 0.0408) |
| Brow / lash colour — Mateo Silva | `Lerp(HairColor, black, 0.35)` | hair `#3B2419` | `#261710` (0.1504, 0.0918, 0.0637) |
| Brow / lash colour — Dev Nair | `Lerp(HairColor, black, 0.35)` | hair `#251A14` | `#18110D` (0.0943, 0.0663, 0.051) |
| Brow / lash colour — Elias Okoro | `Lerp(HairColor, black, 0.35)` | hair `#1A120D` | `#110C08` (0.0663, 0.0459, 0.0331) |
| Pad-rib / glove-back-pad highlight — Meridian | `Lerp(Team.Gloves, white, 0.55)` | gloves `#F2EBDD` | `#F9F6F0` (0.9771, 0.9647, 0.94) |
| Pad-rib / glove-back-pad highlight — Redcliff | `Lerp(Team.Gloves, white, 0.55)` | gloves `#F0E5D4` | `#F8F3EC` (0.9735, 0.9541, 0.9241) |

### 5.5 Serialized player material colour vs runtime-applied colour (examples)

| Slot | Serialized active material value | Runtime applied (Ayaan + Meridian day match) | Note |
|---|---|---|---|
| Skin | `Ayaan_Roy_Skin_0.mat` `#8F5E40` | Profile `skinTone` `#8D5C3F` (MPB) | Slight difference replaced at runtime. |
| Hair/brows/lashes | Hair_24 / Eyebrows_4 / Eyelashes_5 `#140F0D` | `HairColor` `#20150F`; brows/lashes derived `Lerp(#20150F, black, 0.35)` | Authored eye material stays texture-driven with `#D6CFC7` tint. |
| Shirt | `Football_shirt_9.mat` `#146169` (cloth shader) | Meridian jersey pattern texture + `_BaseColor` white | Pattern carries `#196E75` / `#EABE69` weave colours. |
| Collar/cuffs | `#0F474F` | Team Secondary `#E8BC67` | Serialized teal trim replaced by gold. |
| Trousers | `#1F3033` | Team Trousers `#23383A` | Subtle shift to Meridian slate teal. |
| Jersey number / outline | `#DBB247` / `#1A242E` | Number → Secondary `#E8BC67`; outline → Primary `#176C73` (the `number outline` rule matches before `jersey number`) | Serialized gold/navy number pair replaced by team Secondary/Primary. |
| Arm guard sleeve | `_SleeveColor #0D2B30` | `_SleeveColor` unchanged (ArmSleeve shader ignores MPB `_BaseColor`) | Static per-character sleeve. |
| Pads / gloves | `#DBD9CF`..`#F0E5D4` + `LeatherPad_Albedo.png` | No colour override (authored `_BaseMap` skip); finish 0.25 smoothness | Serialized warm off-whites remain. |
| Helmet shell | `#143D45` | Team Helmet `#123B41` (Meridian) / `#48202B` (Redcliff) | MPB override. |
| Grille / padding | `#C2C7D1` / `#1C1F24` | No override | Static. |
| Eyes (atlas) | `#D6CFC7` × `EyeIris_Albedo.png` | No colour override; finish 0.85/0 | Static texture. |

---

## 6. HUD, Banners & Panels

### 6.1 Match HUD state colours (`CricketMatchHud.cs`, built entirely at runtime)

| State / function | Trigger | Colour(s) | Duration / formula |
|---|---|---|---|
| Timing feedback `PERFECT` | `ShowTimingFeedback(TimingQuality.Perfect)` | `#FFD126` (1.0, 0.82, 0.15) | Text active 1.1 s then hidden. |
| Timing feedback `GOOD` | `TimingQuality.Good` | `#4DE659` (0.30, 0.90, 0.35) | Text active 1.1 s. |
| Timing feedback `EARLY` / `LATE` | `TimingQuality.Early` / `Late` | `#FF8C1A` (1.0, 0.55, 0.10) | Text active 1.1 s. |
| Timing feedback `MISSED` | default | `#EB3329` (0.92, 0.20, 0.16) | Text active 1.1 s. |
| Wicket flash `WICKET` | `OnDeliveryRecorded` when `outcome.IsWicket` | `#EB2924` (0.92, 0.16, 0.14) | Active 1.1 s (`wicketFlashRemaining`) and cleared by coroutine after 1.2 s real-time. |
| Free-hit call-out | `innings.IsNextBallFreeHit` true (shown) / false (hidden) on delivery & phase change | `#F5E02E` (0.96, 0.88, 0.18), 76 pt bold | Static colour; visibility toggles. |
| Run-rate line | always | `#F5E02E` gold | Static. |
| Bowler timing meter fill | `ShowBowlerMeter(timing01, deliveryName, redZone)` | `Color.Lerp(MeterGreen #2EB84D, MeterRed #D12924, t)` with `t = clamp01(timing01)`; if `redZone` → `WicketColor #EB2924` | Continuous gradient on fill + width fraction; `HideBowlerMeter` hides. |
| Guard label | `BatterPositionController.GuardLabel` changes | `#A6E6B3` pale mint | Static. |
| Aim readout | `ShowAim(label)` / `HideAim()` while human bowler aims | White | Visibility toggled by control source. |
| Controls legend (H) | H key toggles | bg `#080D17` α0.88, white text | Static when visible. |

### 6.2 Event banner colours, triggers and animation (`CricketHudEventBanner.cs` + `CricketStadiumMatchController`)

| Event | Colour | Trigger in `CricketStadiumMatchController` | Default duration |
|---|---|---|---|
| `WICKET!` | `#F22E29` (0.95, 0.18, 0.16) | `ResolveOutcome(outcome)` when `outcome.IsWicket` — fired **before** `Match.RecordDelivery` | 1.6 s |
| `FREE HIT` | `#F5E02E` (0.96, 0.88, 0.18) | `OnDeliveryRecorded` when new `innings.IsNextBallFreeHit` is true (queued before the delivery's own banner) | 1.6 s |
| `WIDE` | `#FFB833` (1.0, 0.72, 0.2) | `OnDeliveryRecorded`, `outcome.Extra == Wide` (priority after free hit) | 1.6 s |
| `NO BALL` | `#FF9926` (1.0, 0.6, 0.15) | `OnDeliveryRecorded`, `Extra == NoBall` | 1.6 s |
| `SIX!` | `#33D9F2` (0.2, 0.85, 0.95) | `OnDeliveryRecorded`, `BatterRuns >= 6` (non-extra) | 1.6 s |
| `FOUR!` | `#40D961` (0.25, 0.85, 0.38) | `OnDeliveryRecorded`, `BatterRuns >= 4` | 1.6 s |
| `DOT BALL` | `#C7D6E6` (0.78, 0.84, 0.9) | `OnDeliveryRecorded`, `BatterRuns == 0 && !IsWicket` | 1.1 s |
| `OVER COMPLETE` | `#66BFFF` (0.4, 0.75, 1.0) | `OnOverCompleted(completedOvers)` | 1.4 s |

**Queue & animation:** banners queue (max 3; oldest dropped); each plays pop-in 0.15 s (scale 0.55→1.08, alpha 0→1), settle 0.08 s (1.08→1.0), hold, fade 0.4 s (alpha→0, scale→0.92). Text colour is the request colour with alpha animated (`new Color(r,g,b,alpha)`); hard drop shadow is black at 0.85 alpha, offset (4, −4).

### 6.3 Overlay panels (`InningsSummaryPanel`, `MatchResultPanel`, `MatchModeMenu`)

All three are `LocateOrAdd`ed at runtime by the match controller. Their colours are static per panel; only visibility changes. Differences: scrim alpha 0.85 (innings summary) / 0.88 (match result) / 0.82 (mode menu); panel background `#0D1421` α0.97 in all three. Titles & prompts `#F5E02E`; target/innings `#D9EDFF`; RRR/top bowlers `#B8DBC7`; role/top batters/hint1 `#C7DBF2`; mode-menu second hint `#99ADC7`; body/result/options white. See Deliverable 1 Category E.

---

## 7. Jumbo LED Scoreboard & Perimeter LED Boards

### 7.1 `CricketLiveScoreboardDisplay` (512×256 dynamic texture on `JumboScoreboardScreen_0/1`)

**Redraw triggers:** `OnEnable` (force), `PhaseChanged` (invalidate snapshot key), `DeliveryRecorded` (invalidate key + set event headline/colour/timer), and `Update` calls `RedrawIfNeeded(false)` which compares a snapshot key `phase | isSecondInnings | runs/wickets | legalBalls | strikerIndex | currentBowlerIndex | eventHeadline`. `LateUpdate`/`Update` outside play mode also redraw for the editor preview (`match == null` → `MATCH DAY LIVE BROADCAST` card).

| Element | Colour (exact Color32) | Dynamic condition |
|---|---|---|
| Background | `(10, 17, 29)` `#0A111D` | static |
| Header bar + gold rule / title | `(12, 68, 76)` `#0C444C` + gold `(236, 184, 52)` `#ECB834` | static |
| Cards (score, target/status, batter/bowler strip) | `(18, 29, 46)` `#121D2E` | static |
| Cyan accents (batting team, RRR, FREE HIT, bowler name, pre-match matchup) | `(94, 212, 224)` `#5ED4E0` | static |
| White values (score, batter/bowler figures, result, need) | `(242, 246, 252)` `#F2F6FC` | static |
| Muted (CRR, last-six strip, awaiting-toss line) | `(158, 178, 200)` `#9EB2C8` | static |
| Event banner | border `eventBannerColor × 210` (bytes), inner `bg`, headline gold | **Wicket** sets `(0.95, 0.18, 0.16)` `#F22E29`, timer 3.2 s; **Six** `(0.98, 0.72, 0.10)` `#FAB81A`, 3.0 s; **Four** `(0.12, 0.78, 0.84)` `#1FC7D6`, 2.6 s; default `(0.95, 0.72, 0.14)` `#F2B824`. While active `_FlashWeight = clamp01(timer × 0.6) × 0.25`, `_FlashColor = eventBannerColor`; when timer ends `eventHeadline=`, `_FlashWeight=0`. |

Scoreboard material properties: `_DayEmission 1.25`, `_NightEmission 2.2`, `_PixelDensityU 192`, `_PixelDensityV 96`, `_PixelMaskStrength 0.24`; the `LedBoard` shader scales emission by `_CricketNightFactor` and blends the pulsing `_FlashColor` over the whole screen by `_FlashWeight`.

### 7.2 `StadiumLedBoardController` (perimeter boards `PerimeterLedBoards` + `UpperBowlLedRibbon`)

Listens to `MatchController.DeliveryRecorded`. Initial `flashColor = (1, 0.78, 0.14)` `#FFC724`; `flashWeight = 0` → no tint until an event. Every frame (play mode) weight = `clamp01(flashTimer × 0.65)` while timer > 0, else decays toward 0 at 2.5/s; edit mode weight 0. MPB `_FlashColor` + `_FlashWeight` sent to all LED board renderers.

| Event (`DeliveryRecorded`) | Flash colour | Timer |
|---|---|---|
| Wicket (`outcome.IsWicket`) | `(0.98, 0.16, 0.14)` `#FA2924` | 3.0 s |
| Six (`BatterRuns >= 6`) | `(1.0, 0.78, 0.10)` `#FFC71A` | 3.0 s |
| Four (`BatterRuns >= 4`) | `(0.10, 0.85, 0.90)` `#1AD9E6` | 2.4 s |

The `Cricket/LedBoard` shader computes `tex = lerp(scrollingAtlas, _FlashColor × (0.75 + 0.45 × pulse), _FlashWeight)` where `pulse = 0.5 + 0.5 × sin(t × 8.5 − uv.x × 12)`, then multiplies by emission and day/night factor.

---

## 8. Crowd & Grass Dynamics

### 8.1 Crowd colour generation (`StadiumCrowdRenderer.RebuildCrowdData`)

- **When rebuilt:** `OnEnable`, when `dirty` (density change), if chunks/mesh/material missing, and during `HandleBeginCameraRendering` when dirty. `BuildTier` uses deterministic `System.Random(202607)`; rebuilding at the same quality density yields identical colours/placements.
- **Colour assignment per spectator:** shirt index: roll `rng.NextDouble()`; if `< 0.42` (cluster), `Mathf.Sin(theta) >= 0 ? (rng.NextDouble() < 0.72 ? 0 : 1) : 2` (teal / gold on the sin-positive half, crimson on the other half); else uniform random among the 10 shirts. Then `shade = 0.85 + rng × 0.30` multiplies RGB (brightness 0.85–1.15, alpha 1). Skin and trouser colours are uniform random from their arrays.
- **Excitement (motion, not colour):** `TriggerExcitement(level, duration)` from `DeliveryRecorded` (wicket 1.0/5.0 s; six 1.0/4.5 s; four 0.85/3.6 s; ≥2 runs 0.48/2.0 s), `PhaseChanged(Completed)` 1.0/8.0 s, `WicketActor.Broken` 1.0/4.5 s. Default target 0.14; after `surgeTimer` expires target returns to 0.14; `currentExcitement = Lerp(current, target, 1 − exp(−3.5 dt))`; pushed as global `_CricketCrowdExcitement`. Drives arm raise/bounce/sway in `CricketCrowdInstanced`.
- **Day/night colour:** the shader boosts ambient GI by `lerp(1.0, 1.15, saturate(_CricketNightFactor))`, lighting spectator colours slightly cooler/brighter at night under floodlights.
- **Density by quality (`CricketQualityManager`, F6 cycles tiers):** serialized scene `defaultTier: 2` = **High** (density multiplier 0.85, grass 0.78 scale/38 m, VFX 0.85, lodBias 1.25, streaming budget 768); Ultra 1.0 / 1.0 / 1.0 (52 m grass); Medium 0.60 / 0.45 (26 m); Low 0.32 / 0.0 (12 m, no 3D tufts). Density affects how many seat instances exist (which indices are drawn), not the palette.

### 8.2 Grass dynamics (`CricketGrassRenderer`)

- **Colour source:** runtime `CricketGrassBladeRuntime` material created from `Cricket/GrassBlade` defaults `_BaseColor #204512` / `_TipColor #3B6E1D`; no runtime colour properties are set.
- **Animated shading inputs:** `_CricketWindDir` + `_CricketWindStrength` drive wind bend/gust (position only); `_CricketRainWetness` darkens albedo up to 15% and raises smoothness from 0.04 toward 0.25; sun translucency adds `_TipColor × mainLight.color × trans`; vertex SH probes provide local GI. Density/quality changes tuft count and fade distance (High 0.78 scale, 38 m; Ultra 1.0, 52 m; Medium 0.45, 26 m; Low 0.0 — no tufts).

---

## 9. VFX Particle Colours (`CricketVfxManager`)

| Effect | Trigger / condition | Start colour (RGBA) | Emission / count | Colour over lifetime |
|---|---|---|---|---|
| `PitchBounceDust` | Ball vertical velocity flips from < −1.8 to > 0.8 within abs(x) < 2.2, abs(z) < 12.2, y < 0.22; cooldown 0.35 s; **skipped when `atmosphere.CurrentSurfaceWetness > 0.5`** | `(0.72, 0.58, 0.42, 0.24)` `#B8946B` α0.24 | `max(4, round(9 × qualityScale))` (High scale 0.85 → 8) | colour constant, alpha `col.a → 0` |
| `BatImpactChalk` | Sharp horizontal ball velocity reversal (`dot < 0.35`) near striker zone z 5.5–11.2, y 0.08–2.2, speed² > 25; cooldown 0.45 s | `(0.90, 0.87, 0.78, 0.32)` `#E6DEC7` α0.32 | `max(3, round(7 × qualityScale))` (High → 6) | alpha → 0 |
| `StumpImpactDust` | `WicketActor.Broken` event | `(0.84, 0.72, 0.52, 0.38)` `#D6B885` α0.38 | `max(5, round(14 × qualityScale))` (High → 12) | alpha → 0 |
| `StadiumDustMotes` | Always (play mode) | `(0.95, 0.94, 0.88, 0.14)` `#F2F0E0` α0.14 | `24 × qualityScale` per second (High → 20.4/s), max 140 particles | static alpha |
| `WeatherLightRain` | LightRain preset (`rainIntensity 0.65` → 585/s) or any preset with rainIntensity > 0.02 | `(0.75, 0.83, 0.92, 0.36)` `#BFD4EB` α0.36; material tint `(0.80, 0.88, 0.96, 0.45)` `#CCE0F5` | rate `rainIntensity × 900`; max 1600 | static |

All bursts use world-space simulation, gravity 0.25, random speed 0.45–1.0×speed, spread 25–45°, material `CricketPuffMat` (white × 64×64 soft radial alpha texture, URP/Particles/Unlit transparent, render queue 3000, shadows off). Quality scale: Ultra 1.0, High 0.85, Medium 0.60, Low 0.35.

---

## 10. Tactical Map, Camera & Gameplay Indicator Dynamics

| System | Dynamic behaviour | Colours involved |
|---|---|---|
| `CameraSwitcher` (Tab / M) | Toggles tactical view: enables/disables tactical camera, minimap frame, viewport and overlay LineRenderers; swaps the hint text `TAB / M: expand` ↔ `shrink` | Minimap camera background `#081A0D` α0.88; frame `#0D5929` α0.96; header `#052912` α0.98; title `#B8FFCC`; hint `#8CD9A6` α0.90; pitch lines `#FFFFFF` / circle `#FFFFFF` α0.55 / boundary `#FFD91A` α0.90 |
| `BallTrackingSystem` | Tracks ball state each frame: Delivery/Idle → `deliveryColor`; Pitched → `pitchedColor`; HitGround/HitLofted → `hitColor`. Halo pulses scale `1 + 0.14 sin(5 t)`; bounce marker appears when pitched; trail grows up to 220 points | Halo: `#FF4033` α0.90 → `#FFCC1A` α0.95 → `#26F2FF` α0.95; bounce marker `#FFCC1A`; trail gradient `#FF5933` α0.25 → `#33F2FF` α0.95 |
| `PlayerPositionTracker` | Builds/refreshes markers for each tracked player (role determines material colour); labels white with black outline; `labelsToggle` shows/hides labels; markers only visible in tactical view | Striker `#1AD9FF`, non-striker `#59A6FF`, bowler `#FF731A`, wicketkeeper `#FFD926`, fielder `#33F273`; label `#FFFFFF`, outline black α0.85 |
| `TacticalMapUI` | Visible only while tactical view is active; telemetry text updates at 0.06 s intervals; toggles change background ON/OFF | Panel `#0B131F` α0.90; title `#FFD91A`; speed white; state/coords `#B8D1F2`; toggle ON `#2EB84D`, OFF `#404D61`; toggle labels white |
| `BowlerInputController` | Human bowler aiming: reticle created lazily on first aim frame, moved to predicted bounce point each frame; hidden for AI bowling | Reticle orange `(1.0, 0.55, 0.10)` `#FF8C1A` on URP/Unlit material |
| `FieldingManager` | Fielders spawned with appearance/applier use kit MPBs; only a renderer without applier & null kit falls back to `fielderTint` | Fallback `(0.85, 0.35, 0.20)` `#D95933` |
| `CricketCameraDirector` | Creates runtime camera rigs for presets; sets `backgroundColor = Color.black` with `clearFlags = Skybox` (black only visible if skybox is unavailable) | `#000000` (inactive with skybox) |

---

## 11. Editor-Time Dynamic Behaviour (not gameplay)

| System | Editor-time behaviour |
|---|---|
| `CricketAtmosphereController` (`[ExecuteAlways]`) | `OnEnable` calls `ApplyImmediate(activePreset)` and `OnValidate` re-applies in edit mode, so the Scene view sky/lights/ambient/fog preview the selected preset live. Scene serialization keeps the last saved values (`ClearAfternoon`). |
| `StadiumCrowdRenderer` (`[ExecuteAlways]`) | Rebuilds crowd data and renders instanced spectators in the Scene view; excitement fixed to 0.18 outside play mode. |
| `CricketLiveScoreboardDisplay` (`[ExecuteAlways]`) | `OnEnable` force-redraws; with no match (edit mode) it renders the `MATCH DAY LIVE BROADCAST` card using the same Color32 palette. |
| `StadiumLedBoardController` (`[ExecuteAlways]`) | In edit mode `flashWeight = 0`, so the boards show the scrolling sponsor atlas without flash tint. |
| `CricketTeamUniform.OnValidate` / `SetDefinition` | Regenerates the 256² jersey pattern texture from primary/secondary + pattern when the asset is edited or created by the builder. |
| `CricketCharacterCatalogBuilder`, PBR/equipment/architecture/foundation builders (menu `Tools > Cricket Arena > …`) | Regenerate textures, materials, scenes and prefabs from seeds; running them changes serialized assets (outside the scope of this read-only audit). |

## 12. What Does NOT Change at Runtime

- **Serialized assets are never modified:** team/player `.asset` files, `.mat` files, `.png` textures and `CricketMatchVolume.asset` remain unchanged (the post-process director explicitly clones the profile; appliers use MaterialPropertyBlock; runtime materials/textures carry `HideFlags.DontSave`).
- **Crowd vertex-colour masks** (`(1,0,0,0.72)`, `(0,1,0,0.92)`, `(0,0,1,0.25)`, `(0.05,0.05,0.95,0.98)`) are constant data channels, not colours that animate.
- **Team kits selected by match mode / difficulty** do not change automatically by mode in the current code; ball variants are likewise not auto-selected by format. The only automatic runtime kit flips are Player 1 vs Player 2 kits at innings/role binding.
- **Unreferenced legacy materials and the CricketAnimation asset pack** are untouched by gameplay; they remain as authored.

## 13. Source Line Reference (quick index)

| Dynamic behaviour | File · lines |
|---|---|
| Weather presets / BuildState | `Assets/CricketArena/Scripts/Visuals/CricketAtmosphereController.cs` 352–561 |
| ApplyState / lamp & beam / globals | same file 229–350 |
| Preset transition LerpState | same file 563–600 |
| Post-process director | `Assets/CricketArena/Scripts/Visuals/CricketPostProcessDirector.cs` 36–88, 102–119 |
| Ball variants | `Assets/CricketArena/Scripts/Visuals/CricketBallVisual.cs` 32–85 |
| Kit binding | `Assets/_Cricket/Scripts/Gameplay/Match/CricketStadiumMatchController.cs` 563–583, 615–624, 1478–1510 |
| Applier mapping / blends | `Assets/_Cricket/Scripts/Presentation/CricketPlayerAppearanceApplier.cs` — methods ApplyMaterialColors / ApplyIdentityMarkers / TryResolveColor / ApplyFinish |
| HUD | `Assets/_Cricket/Scripts/Presentation/UI/CricketMatchHud.cs` 34–44, 157–176, 212–248, 383–399, 756–878 |
| Event banners | `Assets/_Cricket/Scripts/Presentation/UI/CricketHudEventBanner.cs` 139–146, 192–263 |
| Jumbo scoreboard | `Assets/CricketArena/Scripts/Visuals/CricketLiveScoreboardDisplay.cs` 78–153, 186–284 |
| LED boards | `Assets/CricketArena/Scripts/Visuals/StadiumLedBoardController.cs` 44–75, 98–116 |
| Crowd palette & rebuilding | `Assets/CricketArena/Scripts/Visuals/StadiumCrowdRenderer.cs` 141–212, 273–289, 458–512 |
| VFX | `Assets/CricketArena/Scripts/Visuals/CricketVfxManager.cs` 99–161, 163–283, 285–313 |
| Tactical overlays | `Assets/_Cricket/Scripts/Presentation/TacticalMap/BallTrackingSystem.cs` 225–243, 326–374; `PlayerPositionTracker.cs` 46–51, 195–226; `TacticalMapUI.cs` 36–40, 103–166; `CameraSwitcher.cs` 46–54, 243–252, 340–395; `CricketPitchVisualizer.cs` 35–40, 197–215 |
