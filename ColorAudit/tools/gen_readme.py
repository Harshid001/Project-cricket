import os, sys, json, time
sys.path.insert(0, os.path.dirname(__file__))
from gen_common import *

OUT_DIR = OUT

def build_readme():
    c = COUNTS
    integ_path = os.path.join(DATA_OUT, "project_integrity_check.json")
    integ = json.load(open(integ_path, encoding="utf-8")) if os.path.exists(integ_path) else None
    L = []
    A = L.append
    A("# Cricket Game — Color Palette Extraction & Visual Design System Audit")
    A("")
    A("**Read-only colour audit of the existing Unity cricket game.** No colours, materials, shaders, textures, lighting, UI, rendering settings, components, assets or game logic were changed.  ")
    A("**Audit date:** 2026-12-19 · **Project:** `Cricket` (Unity **6000.7.0f1** · URP **17.7.0** · Linear colour space)  ")
    A("**Game project folder:** `D:\\NewVolumeE\\Cricket game Project\\Cricket` · **Deliverables folder (sibling, outside the Unity project):** `D:\\NewVolumeE\\Cricket game Project\\ColorAudit`")
    A("")
    A("---")
    A("")
    A("## 1. Deliverables")
    A("")
    A("| Deliverable | File | What it contains |")
    A("|---|---|---|")
    A("| **D1 · Complete Palette Report** | [`Deliverable_1_Complete_Palette_Report.md`](Deliverable_1_Complete_Palette_Report.md) | Every extracted colour in six required categories (A Ground, B Equipment, C Player Models, D Stadium & Environment, E Game UI, F Visual Effects): exact value, HEX, RGB(A) + floats, source file/line/property, component, usage, role, origin and status. Includes the 6×13 weather preset matrix, texture sampling appendix, full material registry appendix, glTF/GLB registry, duplicate index and rendered-screenshot samples. |")
    A("| **D2 · Visual Color Reference** | [`Deliverable_2_Visual_Color_Reference.html`](Deliverable_2_Visual_Color_Reference.html) | Self-contained interactive swatch board of the **actual** palette in 8 required sections: 1 Ground, 2 Pitch, 3 Player, 4 Equipment, 5 Stadium, 6 UI, 7 Environment, 8 Effects — plus dynamic weather-preset cards, texture cluster samples and non-visible entries. Search + role/status filters (default shows Active + Runtime). |")
    A("| **D3 · Source Mapping** | [`Deliverable_3_Source_Mapping.md`](Deliverable_3_Source_Mapping.md) | All files that define or reference colours (C# scripts, shaders, materials, scenes, prefabs, config assets, textures, FBX, GLB, settings, USS), active-scene material usage map, character-prefab GUID evidence, script path references, the 96 unreferenced materials and assets outside the active scene. |")
    A("| **D4 · Color Architecture** | [`Deliverable_4_Color_Architecture.md`](Deliverable_4_Color_Architecture.md) | How colours are organised and applied (4-layer source-of-truth architecture), colour relationships (dominant/secondary/accent/neutral/warm/cool, contrast pairs, duplicates, near-duplicates, unused), layer-by-layer application, full **Color Management & Rendering** audit (linear space, URP High, SSAO, ACES, ColorAdjustments, SplitToning, Bloom, Vignette, FilmGrain, DOF/MB, sky, ambient, lights, fog, HDR, texture colour spaces, transparency), and reuse/preservation guidance. |")
    A("| **D5 · Dynamic Color Report** | [`Deliverable_5_Dynamic_Color_Report.md`](Deliverable_5_Dynamic_Color_Report.md) | Every runtime, animated, shader-driven and lighting-dependent colour: 6 weather presets, transitions, floodlight/lamp/beam formulas, shader globals, post-process director, ball variants, team-kit MPB overrides, derived blends per player/team, HUD/state colours, event-banner triggers, LED scoreboard & perimeter flashes, crowd/grass/VFX dynamics, tactical overlays, editor-time preview behaviour, line-reference index. |")
    A("| **D6 · Missing or Unresolved Colors** | [`Deliverable_6_Missing_or_Unresolved_Colors.md`](Deliverable_6_Missing_or_Unresolved_Colors.md) | 18 categories of colours that cannot be reduced to a single static HEX or are out of scope (FBX-embedded textures, continuous noise/gradients/transitions, HDR-as-HEX, eye-iris atlas, per-instance crowd shading, particle output, font AA, superseded/absent textures, script-vs-asset discrepancies, linear GLB snapshots, technical maps, post-processed pixels, Unity internals) with what is known, what is UNKNOWN and why. |")
    A("")
    A("## 2. Data & Tooling")
    A("")
    A("| Path | Contents |")
    A("|---|---|")
    A("| `data/color_inventory.csv` / `.json` | **642 canonical palette rows** (master dataset that drives D1/D2/D4): id, category, visual section, subcategory, name, HEX, RGB, alpha, RGBA floats, HSL, role, origin, status, HDR flag, source file, source location, component, usage, notes, duplicate count. |")
    A("| `data/materials_registry.csv` | 465 non-boilerplate serialized colour properties across all 219 `.mat` files with YAML references. |")
    A("| `data/cs_literals.csv` / `raw/cs_literals.json` | All 505 C# colour literal occurrences (39 files) with exact line, source expression and normalized HEX/RGBA. |")
    A("| `data/textures_sampled.json` / `.csv`, `texture_clusters.csv` | Pixel-level sampling of 47 textures (29 albedo + 18 technical maps): mean, dominant 4-bit clusters, top exact pixels, importer colour-space flags. |")
    A("| `data/glb_materials.csv`, `glb_images.csv`, `raw/glbs.json` | All material factors / embedded images for 34 GLB files (25 CricketAnimation pack + 9 unreferenced root snapshots). |")
    A("| `data/weather_presets.csv`, `weather_scalars.csv` | 6 presets × 13 colour fields + all scalars with source lines. |")
    A("| `data/yaml_serialized_colors.csv`, `asset_references.csv` | Serialized scene/prefab/volume colours and GUID-resolved asset references. |")
    A("| `data/duplicate_hex_index.csv`, `duplicate_literals_csharp.csv` | Duplicate HEX index (canonical rows and raw C# literals). |")
    A(f"| `data/screenshots_sampled.csv` / `.json` | {c['screenshots']} rendered screenshot samples at the audit snapshot (verification only — not authoring palette). |")
    A("| `data/fbx_embedded_textures.csv` | Embedded PNG payloads found in the 3 character FBX files (sizes + mean colours; role UNKNOWN, overridden at runtime). |")
    A("| `data/counts.json`, `data/project_integrity_check.json` | Machine-readable counts and baseline-vs-final SHA-256 integrity check. |")
    A("| `tools/` | The Python analysis / generation scripts used for this audit (for reproducibility; paths are set for the original workspace and can be adjusted). |")
    A("")
    A("## 3. Headline Counts")
    A("")
    A("| Metric | Value |")
    A("|---|---|")
    A(f"| Canonical palette rows | **{c['total_entries']}** |")
    A(f"| Distinct HEX values | **{c['unique_hex']}** |")
    A(f"| C# colour literals (files) | **{c['cs_literals']}** ({c['cs_files_with_colors']} C# files) |")
    A(f"| Materials / non-boilerplate colour properties | **{c['materials_total']}** / **{c['material_color_rows']}** |")
    A(f"| Materials unreferenced by any YAML asset | **{c['materials_unreferenced']}** of {c['materials_total']} |")
    A(f"| Textures sampled (albedo + technical) | **{c['textures_total']}** ({c['textures_albedo']} albedo/colour + {c['textures_technical']} normal/mask) |")
    A(f"| GLB files parsed (CricketAnimation pack + root snapshots/stubs) | **{c['glb_total']}** ({c['glb_pack']} + {c['glb_root_snapshots']}) |")
    A(f"| Rendered screenshot samples (verification only) | **{c['screenshots']}** |")
    A(f"| Duplicate HEX values across canonical rows | **{c['duplicate_groups']}** HEX values / {c['duplicate_entries']} rows |")
    A("")
    A("### Colours per category (canonical rows / distinct HEX)")
    A("")
    A("| Category | Rows | Distinct HEX |")
    A("|---|---|---|")
    for cat in ["A. Cricket Ground", "B. Cricket Equipment", "C. Player Models", "D. Stadium & Environment", "E. Game UI", "F. Visual Effects"]:
        es = [e for e in CANON if e["category"] == cat]
        A(f"| {cat} | {len(es)} | {len(set(e['hex'] for e in es))} |")
    A(f"| **Total** | **{c['total_entries']}** | **{c['unique_hex']}** |")
    A("")
    A("### Colours per visual palette section (D2 swatch board)")
    A("")
    A("| Section | Rows |")
    A("|---|---|")
    for k, v in c["by_section"].items():
        A(f"| {k} | {v} |")
    A("")
    A("### Origin & status")
    A("")
    A("| Origin | Rows | | Status | Rows |")
    A("|---|---|---|---|---|")
    o_items = list(c["by_origin"].items()); s_items = list(c["by_status"].items())
    for i in range(max(len(o_items), len(s_items))):
        on, ov = (o_items[i][0], o_items[i][1]) if i < len(o_items) else ("", "")
        sn, sv = (s_items[i][0], s_items[i][1]) if i < len(s_items) else ("", "")
        A(f"| {on} | {ov} | | {sn} | {sv} |")
    A("")
    A("## 4. What Was Inspected")
    A("")
    A("- **Project structure:** `Assets/` (CricketAnimation, CricketArena, _Cricket, Settings, Scenes, Screenshots, TutorialInfo), `Packages/manifest.json`, `ProjectSettings/` (`ProjectSettings`, `GraphicsSettings`, `QualitySettings`, `EditorBuildSettings`, `ProjectVersion`), `Docs/`; `Library/`, `Temp/`, `Logs/`, `UserSettings/` excluded as generated caches / user state (not authoring palette).")
    A("- **All 118 C# scripts** were scanned by the literal/path scanners and every colour-bearing script was read in full (505 colour literals in 39 files + non-literal colour logic in post-process director, match controller, grass renderer, applier). **All 12 shaders** were read in full. **All 219 `.mat` files**, **5 scenes**, **25 prefabs**, **62 YAML assets/volume/RP profiles** were parsed. **47 textures** sampled pixel-by-pixel. **34 GLB** files parsed. **3 character FBX** inspected for embedded PNGs. **3 USS** files checked.")
    A("- **Active runtime context:** scene `Assets/CricketArena/Scenes/CricketPrototypeStadium.unity` (Build Settings index 0), quality **High** (index 2), URP `PC_High_RPAsset` + `PC_High_Renderer` (SSAO), global Volume `CricketMatchVolume.asset`, skybox `CricketAtmosphericSky.mat`, Atmosphere preset `ClearAfternoon` (0), team kits `MeridianUniform.asset` (Player 1) and `RedcliffUniform.asset` (Player 2), kit wiring verified from scene YAML (GUID-resolved).")
    A("- **Not modified:** the audit only performed read operations on `Cricket/`; all outputs were written to `ColorAudit/` (sibling folder) and the OS temp workspace.")
    A("")
    A("## 5. Verification & Preservation")
    A("")
    if integ:
        A(f"- **Integrity snapshot checked at:** {integ['checked_at']} (baseline taken 2026-12-19 12:04:57 over {integ['baseline_files']} files in `Assets/`, `Packages/`, `ProjectSettings/`; current file count {integ['current_files']}).")
        A(f"- **Files changed by this audit:** **{integ['changed_by_this_audit']}** — the audit process opened project files read-only and wrote only inside `ColorAudit/` and `C:\\Users\\apela\\AppData\\Local\\Temp\\opencode\\cricket_audit`.")
        A("- **Concurrent external modifications observed during the audit window** (not made by this audit — the Unity Editor remained open and another process/agent was actively editing the project; recorded for transparency, **not reverted**):")
        A("")
        A("| File | Baseline bytes → current bytes | Last write time | Nature / palette impact |")
        A("|---|---|---|---|")
        impact = {
            "Assets/_Cricket/Scripts/Presentation/CricketPlayerAppearanceApplier.cs": "External code edits during the audit; colour-resolution logic (`TryResolveColor`, `ApplyMaterialColors`, `ApplyFinish`, literals) verified unchanged — only line numbers shifted, so D1/D5 cite method names for this file.",
            "Assets/_Cricket/Scripts/Presentation/CricketProceduralPlayer.cs": "External pose/procedural-animation edits; file contains no colour code (no palette impact).",
            "Assets/Screenshots/GroundingAudit/ground_after_bowler.png": "Re-captured verification screenshot (not a palette source).",
            "Assets/Screenshots/GroundingAudit/ground_after_outfield.png": "Re-captured verification screenshot (not a palette source).",
            "Assets/Screenshots/GroundingAudit/ground_after_outfield_close.png": "Re-captured verification screenshot (not a palette source).",
            "Assets/Screenshots/GroundingAudit/ground_after_wicketkeeper.png": "Re-captured verification screenshot (not a palette source).",
            "Assets/Screenshots/GroundingAudit/ground_after_slip.png": "New verification screenshot added externally (not a palette source).",
            "Assets/Screenshots/GroundingAudit/ground_after_slip.png.meta": "Unity auto-generated .meta for the new screenshot.",
        }
        for ch in integ["changed_files"]:
            A(f"| `{ch['path']}` | {ch['baseline_bytes']:,} → {ch['current_bytes']:,} | {ch['mtime']} | {impact.get(ch['path'], 'External modification')} |")
        for ad in integ["added_files"]:
            A(f"| `{ad['path']}` (added) | — → {ad['bytes']:,} | {ad['mtime']} | {impact.get(ad['path'], 'External addition')} |")
        A("")
        A("  Machine-readable record: `data/project_integrity_check.json`.")
        A("- **Final verification statements:**")
    else:
        A("- Integrity check file missing.")
    A("  1. **Relevant directories inspected:** yes — Assets (all subfolders), Packages, ProjectSettings, Docs; generated caches excluded and documented.")
    A("  2. **Colour inventory contains source references:** yes — every canonical row has `source_file`, `source_location`, `component`; `data/color_inventory.csv` mirrors D1.")
    A("  3. **HEX/RGB conversions verified:** generated programmatically (round-half-up from exact floats/bytes); 0 invalid rows; all 505 C# literal HEX values represented (coverage check = 0 missing).")
    A("  4. **Source-defined vs texture-sampled distinguished:** yes — `Origin` column separates `C# literal`, `Material asset`, `Serialized YAML`, `Shader`, `Texture seed`, `Texture sampled`, `glTF factor`, `Derived`; normal/mask maps are listed as technical data only.")
    A("  5. **Dynamic colours documented separately:** yes — Deliverable 5 (196 canonical rows tagged `Runtime / dynamic` + all preset/flash/VFX formulas).")
    A("  6. **No project files modified (by this audit):** confirmed for all audit operations; any differences in `project_integrity_check.json` are concurrent external edits listed above and were deliberately left untouched.")
    A("  7. **Counts per category provided:** yes — see §3 and Deliverable 1 §2 / Deliverable 4 §7.")
    A("")
    A("## 6. Key Takeaways for Reuse")
    A("")
    A("- **Source of truth for static colours:** serialized assets — `MeridianUniform.asset` / `RedcliffUniform.asset`, `Config/Players/*.asset`, `Generated/Materials/*.mat` + `Generated/Textures/*.png`, `_Cricket/Prefabs/Players/Materials/*.mat`, `_Cricket/Art/Equipment/*.mat`, `Settings/CricketMatchVolume.asset`, `Settings/PC_High_RPAsset.asset` + `PC_High_Renderer.asset`, scene RenderSettings/Lights.")
    A("- **Source of truth for dynamic colours:** `CricketAtmosphereController.cs` presets (13 colours × 6), `CricketPostProcessDirector.cs`, `CricketPlayerAppearanceApplier.cs` mapping + kit/profile assets, `CricketMatchHud.cs`, `CricketHudEventBanner.cs`, `CricketLiveScoreboardDisplay.cs` (Color32 palette), `StadiumLedBoardController.cs`, `StadiumCrowdRenderer.cs`, `CricketVfxManager.cs`, tactical map scripts.")
    A("- **Four anchor identities:** turf greens `#214D15`/`#245116` × `#D6F2C7`/`#F5E39E`; clay `#947954`/`#8B724E` × `#F5F0E6`; Meridian teal/gold `#176C73`/`#E8BC67`; Redcliff crimson/ivory `#8B3343`/`#E6D8C3`; cool navy UI `#0B131F`/`#0D1421` + semantic gold `#F5E02E`, wicket red `#EB2924`/`#F22E29`, four green `#40D961`/`#2EB84D`, six cyan `#33D9F2`/`#5ED4E0`, extras orange `#FF9926`/`#FFB833`.")
    A("- **Do not normalise duplicates or near-duplicates** (e.g. `#EB2924`, `#F22E29`, `#D12924`, `#FA2924`, `#EB3329`; golds `#F5E02E`, `#FFD91A`, `#FFD126`, `#ECB834`, `#E8BC67`, `#FFD933`; teals `#176C73`, `#0F5761`, `#0F5C66`, `#0C444C`); each belongs to a specific system. Use the same source value for the same purpose.")
    A("- **Preserve colour-space flags, HDR floats and runtime MPB logic**; do not bake runtime kit/weather overrides into assets unless intentionally redesigning the look.")
    A("")
    A("---")
    A("*Generated by a read-only audit pipeline. All values are traceable to the cited project files/lines/properties or sampled pixels.*")
    A("")
    write(os.path.join(OUT_DIR, "README.md"), "\n".join(L))
    print("README written", len(L), "lines")

if __name__ == "__main__":
    build_readme()
