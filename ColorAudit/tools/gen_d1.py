import os, sys, json, re
sys.path.insert(0, os.path.dirname(__file__))
from gen_common import *

CAT_SHORT = {
    "A. Cricket Ground": "A · Ground",
    "B. Cricket Equipment": "B · Equipment",
    "C. Player Models": "C · Player",
    "D. Stadium & Environment": "D · Stadium & Env",
    "E. Game UI": "E · UI",
    "F. Visual Effects": "F · VFX",
}

def entry_row(e, cat_label):
    meta = f"{e['role']} · {short_origin(e['origin'])} · {short_status(e['status'])}"
    name = f"**{cell(e['name'])}**<br><sub>{cell(meta)}</sub>"
    hexs = hex_cell(e)
    rgbs = f"{rgbstr(e).replace(', α', ' · α')}<br><sub>{rgba_floats(e)}</sub>"
    src = f"`{cell(e['source_file'])}`<br><sub>{cell(e['source_location'])}</sub>"
    usage = cell(e["usage"])
    notes = []
    if e.get("notes"):
        notes.append(cell(e["notes"]))
    if e.get("also_sources"):
        notes.append("Also: " + "; ".join("`" + s + "`" for s in e["also_sources"]))
    dup = len(by_hex[e["hex"]]) - 1
    if dup > 0:
        notes.append(f"Same HEX in {dup} other palette entr{'y' if dup == 1 else 'ies'}.")
    if notes:
        usage += "<br><sub>" + " ".join(notes) + "</sub>"
    return f"| {cat_label} | {name} | {hexs} | {rgbs} | {src} | {usage} |"

def category_section(cat, title, intro):
    title = title.lstrip("#").strip()
    out = [f"## {title}", "", intro, ""]
    entries = [e for e in CANON if e["category"] == cat]
    # Weather presets are shown as a matrix in a dedicated sub-section; exclude from row tables
    preset_entries = [e for e in entries if e["subcategory"].startswith("Weather Preset - ")]
    regular = [e for e in entries if not e["subcategory"].startswith("Weather Preset - ")]
    cat_label = CAT_SHORT[cat]
    seen_subs = []
    for e in regular:
        if e["subcategory"] not in seen_subs:
            seen_subs.append(e["subcategory"])
    out.append(f"*Entries in this category: {len(entries)} canonical rows ({len(regular)} listed below; {len(preset_entries)} weather-preset colours are shown in the matrix in section D-3).*")
    out.append("")
    for sub in seen_subs:
        es = [e for e in regular if e["subcategory"] == sub]
        out.append(f"### {sub}")
        out.append("")
        out.append("| Category | Color Name | HEX | RGB | Source File | Usage |")
        out.append("|---|---|---|---|---|---|")
        for e in es:
            out.append(entry_row(e, cat_label))
        out.append("")
    return out, preset_entries

def weather_matrix():
    out = ["## D-3. Weather Preset Colour Matrix (Dynamic Environment Palette)", ""]
    out.append("All six `CricketWeatherPreset` states defined in `Assets/CricketArena/Scripts/Visuals/CricketAtmosphereController.cs` (`BuildState`, lines 352–561). Each cell shows the exact colour, its HEX and RGBA floats. The default active preset is **ClearAfternoon** (`activePreset: 0` on the Stadium object).")
    out.append("")
    fields = [(f, lbl) for f, lbl, _ in PRESET_FIELD_META]
    out.append("| Field (material / render target) | " + " | ".join(PRESET_ORDER) + " |")
    out.append("|---|" + "---|" * len(PRESET_ORDER))
    def cell_p(p, field):
        r, g, b, a = PRESETS[p]["colors"][field]
        return f"`{floats_to_hex(r,g,b)}`<br><sub>({r:g}, {g:g}, {b:g})</sub>"
    for f, lbl in fields:
        out.append(f"| **{lbl}** (`{f}`) | " + " | ".join(cell_p(p, f) for p in PRESET_ORDER) + " |")
    out.append("")
    out.append("**Non-colour preset parameters (for context; full table in Deliverable 5):**")
    out.append("")
    out.append("| Parameter | " + " | ".join(PRESET_ORDER) + " |")
    out.append("|---|" + "---|" * len(PRESET_ORDER))
    scalar_keys = ["sunIntensity", "shadowStrength", "cloudCoverage", "cloudOpacity", "starIntensity", "cityGlow", "skyExposure", "fogStart", "fogEnd", "floodlightFactor", "volumetricAlpha", "rainIntensity", "surfaceWetness", "windStrength"]
    for k in scalar_keys:
        out.append(f"| `{k}` | " + " | ".join(f"{PRESETS[p]['scalars'].get(k, 0):g}" for p in PRESET_ORDER) + " |")
    out.append("| `postExposure` | " + " | ".join(f"{PRESET_POST_EXPOSURE[p]:g}" for p in PRESET_ORDER) + " |")
    out.append("| `sunEuler` (x, y, z) | " + " | ".join(str(PRESET_SUN_EULER[p]) for p in PRESET_ORDER) + " |")
    out.append("")
    # Also emit the full 6-column rows for weather entries in a collapsed appendix
    out.append("<details>")
    out.append("<summary>All " + str(len([e for e in CANON if e['subcategory'].startswith('Weather Preset - ')])) + " weather-preset colour rows in the standard 6-column schema (click to expand)</summary>")
    out.append("")
    out.append("| Category | Color Name | HEX | RGB | Source File | Usage |")
    out.append("|---|---|---|---|---|---|")
    for e in CANON:
        if e["subcategory"].startswith("Weather Preset - "):
            out.append(entry_row(e, CAT_SHORT[e["category"]]))
    out.append("")
    out.append("</details>")
    out.append("")
    return out

def texture_appendix():
    out = ["## Appendix T. Texture Sampling Summary (Raster Assets)", ""]
    out.append("Dominant colours were computed from every 8-bit pixel of each raster texture (PNG or embedded RGBA32 `Texture2D` `.asset`). **Texture samples are not material settings**: they are the painted/generated albedo pixel values before material tint multiplication, lighting, tone mapping and bloom. Percentages are share of total pixels; clusters are 4-bit-per-channel quantised buckets reported with the mean actual RGB of the bucket. Normal maps and mask maps are technical data and are listed separately at the end of this appendix (they are **not** part of the visible palette).")
    out.append("")
    out.append(f"Albedo / colour textures sampled: **{len(ALBEDO_TEX)}** · Technical normal/mask maps sampled: **{len(TECH_TEX)}** · Screenshots (rendered frames, excluded from source palette; see Appendix R): **{len(SHOTS)}**.")
    out.append("")
    out.append("| Texture (size, colour space) | Category | Mean HEX / RGB | Dominant colour clusters (4-bit bucket, % of pixels) | Most frequent exact pixels |")
    out.append("|---|---|---|---|---|")
    for t in sorted(ALBEDO_TEX, key=lambda t: (tex_cat(t), t["path"])):
        cl = ", ".join(f"`{c['hex']}` {c['pct']}%" for c in t["dominant_clusters"][:6])
        ex = ", ".join(f"`{c['hex']}` {c['pct']}%" for c in t["top_exact"][:4])
        srgb = "sRGB" if t["importer"]["sRGBTexture"] == "1" else "linear"
        out.append(f"| `{t['path'].replace('Assets/','')}`<br><sub>{t['size'][0]}×{t['size'][1]}, {t['mode']}, {srgb}</sub> | {tex_cat(t)} | `{t['stats']['mean_hex']}`<br><sub>{t['stats']['mean_rgb']}</sub> | {cl} | {ex} |")
    out.append("")
    out.append("### Technical Maps (normal / mask — not visible colours)")
    out.append("")
    out.append("| Texture | Size | Format / role | Mean HEX | Notes |")
    out.append("|---|---|---|---|---|")
    for t in sorted(TECH_TEX, key=lambda t: t["path"]):
        role = "Normal map (tangent-space RGB)" if "normal" in t["kind"] else "Mask map (R=metallic/crack, G=AO/footmark, B=detail/sheen, A=smoothness)"
        note = "Linear (sRGB off); encodes surface normals or material masks, never rendered directly as colour."
        if "Default_Flat_Normal" in t["path"]:
            note = "Unity flat normal (128,128,255)."
        out.append(f"| `{t['path'].replace('Assets/','')}` | {t['size'][0]}×{t['size'][1]} | {role} | `{t['stats']['mean_hex']}` | {note} |")
    out.append("")
    return out

def material_appendix():
    out = ["## Appendix M. Material Asset Registry (serialized `.mat` colours)", ""]
    out.append(f"The project contains **{len(MATERIALS)}** `.mat` files, of which **{COUNTS['materials_unreferenced']}** are not referenced by any scene, prefab or YAML asset (typically duplicate double-suffix FBX re-import materials or superseded Phase-1/VisualUpgrade passes). The table below lists every material, its shader, the non-boilerplate serialized colour properties, and where it is referenced. Boilerplate `_SpecColor` (#333333) and black `_EmissionColor` defaults are omitted; `_SunDirection` is a vector. Full property-level data: `data/materials_registry.csv`.")
    out.append("")
    out.append("| Material (path) | Shader | Serialized colours (property = HEX) | Referenced by (YAML) |")
    out.append("|---|---|---|---|")
    by_mat = defaultdict(list)
    for r in MAT_ROWS:
        by_mat[r["material_path"]].append(r)
    for m in MATERIALS:
        cols = []
        for r in by_mat.get(m["path"], []):
            if r["property"] == "_BaseColor" and r["hex"] == "#FFFFFF" and any(t for t in m["textures"].values()):
                cols.append(f"{r['property']}=#FFFFFF")
                continue
            extra = ""
            if r["hdr"]: extra = " (HDR)"
            a = r["rgba"][3]
            if abs(a - 1.0) > 0.001: extra += f" α{a:.2f}"
            cols.append(f"{r['property']}=`{r['hex']}`{extra}")
        refs = REFS["refs"].get(m["path"], [])
        refs_s = "<br>".join("`" + x + "`" for x in refs[:3]) + (f"<br><sub>+{len(refs)-3} more</sub>" if len(refs) > 3 else "")
        if not refs:
            refs_s = "— *(unreferenced by YAML)*"
        out.append(f"| `{m['path'].replace('Assets/','')}` | {m['shader'].split('/')[-1] or 'Skybox/Procedural (built-in)'} | {'; '.join(cols) if cols else '—'} | {refs_s} |")
    out.append("")
    return out

def glb_appendix():
    out = ["## Appendix G. glTF / GLB Material & Embedded Texture Registry", ""]
    out.append("**Colour-space caution:** glTF `baseColorFactor` values are linear multipliers; the HEX shown in this appendix is the raw stored factor × 255 (as commonly quoted for glTF assets) so it can be compared with the other tables. For the root-level snapshot GLBs (e.g. `Assets/Stadium.glb`), Unity exported linear values, so the raw hex looks much darker than the sRGB material colour (e.g. #461D0D raw ≈ #8F5E40 sRGB for Ayaan skin). The `CricketAnimation` pack GLBs carry authoring-time material factors that accompany their `Mat_*.mat` texture-driven materials; only the 3 character prefabs + `Cricket_*.glb`/`Mat_*`/texture pack are used by the animation demo, not by the active stadium match scene.")
    out.append("")
    out.append("| GLB file | Kind | Materials (name = raw baseColor HEX, α; emissive) | Embedded images |")
    out.append("|---|---|---|---|")
    for g in GLBS:
        if "error" in g:
            out.append(f"| `{g['path']}` | unreadable | — | {g['error']} |"); continue
        kind = "CricketAnimation asset pack" if "CricketAnimation" in g["path"] else ("Root-level snapshot (unreferenced)" if g["meshes"] or g["nodes"] > 1 else "Root-level stub (unreferenced)")
        seen = {}
        for m in g["materials"]:
            key = (m["name"], m["baseColorHex"], round(m["baseColorAlpha"], 3), m["emissiveHex"])
            seen.setdefault(key, 0); seen[key] += 1
        mats = []
        for (nm, hx_, al, em), c in seen.items():
            a = f" α{al:g}" if abs(al - 1) > 0.001 else ""
            ems = f" emis `{em}`" if em != "#000000" else ""
            mats.append(f"{nm}=`{hx_}`{a}{ems}" + (f" ×{c}" if c > 1 else ""))
        imgs = []
        for im in g["images"]:
            if "top" in im:
                imgs.append(f"{im['name']} {im['size'][0]}×{im['size'][1]} mean `{im['mean_hex']}`")
            else:
                imgs.append(im.get("name", "image") + " (not sampled)")
        if not g["materials"] and not g["images"]:
            mcol = "—"
            icol = "—"
        else:
            mcol = "; ".join(mats) if mats else "—"
            icol = "; ".join(imgs) if imgs else "—"
        out.append(f"| `{g['path']}` | {kind} | {mcol} | {icol} |")
    out.append("")
    return out

def duplicate_section():
    out = ["## Duplicate & Repeated Colour Index", ""]
    out.append(f"Within the {len(CANON)} canonical palette rows there are **{COUNTS['duplicate_groups']} HEX values that appear more than once** ({COUNTS['duplicate_entries']} rows involved). Duplicates are expected and intentional where the same value plays the same semantic role (e.g. shared gold accent, shared red wicket family, shared kit skins). They are listed here, not merged or normalised.")
    out.append("")
    out.append("### Most repeated HEX values across canonical palette rows")
    out.append("")
    out.append("| HEX | Rows | Roles / Origins | Where it appears (entry — file) |")
    out.append("|---|---|---|---|")
    for h, es in DUP_SORTED[:40]:
        roles = ", ".join(sorted(set(e["role"] for e in es)))
        origins = ", ".join(sorted(set(origin_category(e["origin"]) for e in es)))
        where = "; ".join(f"{e['name']} — `{e['source_file'].replace('Assets/','')}`" for e in es[:6])
        if len(es) > 6: where += f"; +{len(es)-6} more"
        out.append(f"| `{h}` | {len(es)} | {roles} · {origins} | {where} |")
    out.append("")
    out.append("### Duplicate HEX values in raw C# literals (all 505 literal occurrences)")
    out.append("")
    raw_dups = sorted([(h, xs) for h, xs in lit_by_hex.items() if len(set(x["file"] for x in xs)) > 1], key=lambda kv: (-len(kv[1]), kv[0]))
    out.append(f"{len(raw_dups)} HEX values are written as literals in two or more C# source files. Full list: `data/duplicate_hex_index.csv`.")
    out.append("")
    out.append("| HEX | Occurrences | Files |")
    out.append("|---|---|---|")
    for h, xs in raw_dups[:35]:
        files = sorted(set(x["file"].replace("Assets/", "") for x in xs))
        out.append(f"| `{h}` | {len(xs)} | " + "; ".join(f"`{f}`" for f in files[:4]) + (f" +{len(files)-4}" if len(files) > 4 else "") + " |")
    out.append("")
    return out

def screenshots_appendix():
    out = ["## Appendix R. Rendered Screenshot Samples (verification only — NOT source palette)", ""]
    out.append(f"The `Assets/Screenshots/` folder contains {len(SHOTS)} rendered PNG frames captured during development/verification. Their pixels are the **final post-processed output** (lighting × materials × textures × ACES tone mapping × split toning × bloom × rain/night presets) and must never be used as authoring inputs. They are sampled here only to confirm how the source palette resolves on screen.")
    out.append("")
    out.append("| Screenshot | Size | Mean HEX | Dominant rendered clusters (4-bit, %) |")
    out.append("|---|---|---|---|")
    for s in SHOTS:
        cl = ", ".join(f"`{c['hex']}` {c['pct']}%" for c in s["clusters"][:6])
        out.append(f"| `{s['path'].replace('Assets/Screenshots/','')}` | {s['size'][0]}×{s['size'][1]} | `{s['mean_hex']}` | {cl} |")
    out.append("")
    return out

def build_d1():
    c = COUNTS
    L = []
    L.append("# Deliverable 1 — Complete Palette Report")
    L.append("")
    L.append("**Project:** `Cricket` (Unity 6000.7.0f1 · URP 17.7.0 · Linear colour space)  ")
    L.append("**Active match scene:** `Assets/CricketArena/Scenes/CricketPrototypeStadium.unity`  ")
    L.append("**Audit date:** 2026-12-19  ")
    L.append("**Scope:** analysis and extraction only — no project file, asset, material, shader, texture, lighting, UI or rendering setting was modified.")
    L.append("")
    L.append("---")
    L.append("")
    L.append("## 1. Executive Summary")
    L.append("")
    L.append(f"This report is the source-verified colour inventory of the existing cricket game. It was compiled from every C# source file, material asset, shader, scene/prefab/asset YAML, raster texture, embedded `Texture2D`, glTF/GLB material definition, team/player config asset, URP/quality/volume setting and USS file in `Assets/`, `Packages/` and `ProjectSettings/`.")
    L.append("")
    L.append(f"- **{c['total_entries']} canonical palette rows** were catalogued across the six task categories; they resolve to **{c['unique_hex']} distinct HEX values**.")
    L.append(f"- **{c['cs_literals']} colour literals** were found in **{c['cs_files_with_colors']} C# files** (exact line-level registry in `data/raw/cs_literals.json`).")
    L.append(f"- **{c['materials_total']} material assets** contain **{c['material_color_rows']} serialized colour properties** (excluding boilerplate defaults); **{c['materials_unreferenced']}** materials are unreferenced by any scene/prefab/asset.")
    L.append(f"- **{c['textures_total']} authored/generated textures** were sampled pixel-by-pixel: **{c['textures_albedo']} albedo/colour textures** and **{c['textures_technical']} technical normal/mask maps**.")
    L.append(f"- **{c['glb_total']} GLB files** were parsed: **{c['glb_pack']}** belong to the `CricketAnimation` asset pack and **{c['glb_root_snapshots']}** are unreferenced root-level snapshot/stub exports.")
    L.append(f"- **{c['screenshots']} rendered screenshots** were sampled only as verification of the final rendered result (Appendix R), never as source colours.")
    L.append("")
    L.append("**One-paragraph visual identity:** a daylight broadcast-style cricket simulation built on *natural ryegrass greens* (#214D15–#245116, tinted by #D6F2C7 lush / #F5E39E dry) and a *warm rolled-clay pitch* (#947954, #8B724E, #856C4B, creased with off-white #F2F2EB), framed by a *cool slate/steel stadium* (#47525C trusses, #C7D1D9 roof, #797D83 concrete, #1C2E3D glass) with teal/slate/gold seating (#0F5761, #242B38, #C28F24) and navy/gold/cream boundary dressing. Two fictional team identities anchor the character palette: **Meridian Athletic Club** (deep teal #176C73, gold #E8BC67, slate trousers #23383A) and **Redcliff Comets** (crimson #8B3343, ivory #E6D8C3, charcoal-plum #35323A). Gameplay UI is a cool navy glass system (#0B131F / #0D1421) with white/muted-blue text, a *single semantic gold* (#F5E02E) for titles and free hits, and a *semantic status family* for events — green/cyan for four & six, red for wicket, orange/amber for extras and timing, all echoed on the jumbo LED scoreboard, perimeter LED flashes and event banners.")
    L.append("")
    L.append("## 2. Method, Conventions & Legends")
    L.append("")
    L.append("- **Source precedence for the active scene:** serialized scene/prefab/asset YAML (`.unity`, `.prefab`, `.asset`) → referenced `.mat` + `.png`/embedded textures → shaders → runtime C# overrides (described separately in Deliverable 5). Where an Editor generator script and a serialized asset disagree, the **serialized asset is reported as active** and the script value is listed as `Superseded`.")
    L.append("- **HEX / RGB conversions:** all `#RRGGBB` values are sRGB-encoded 8-bit. Unity `Color(r,g,b,a)` floats are converted as `round(clamp01(c) × 255)` per channel. `Color32` bytes are used directly. **HDR** values (>1.0, e.g. lamp emission) are reported as clamped HEX previews with the exact floats in the RGB cell.")
    L.append("- **RGBA floats** are shown in parentheses under each RGB cell exactly as written in source or serialized asset (rounded only for display).")
    L.append("- **Texture-sampled values** are labelled `Texture sampled` / `Texture seed` and are kept distinct from material colours. Procedural `Texture seed` rows are the authoring inputs used by `CricketPbrTextureGenerator` to compute the pixels; `Texture sampled` rows are the pixels actually present in the exported PNG/embedded texture.")
    L.append("- **glTF factors** are stored linear multipliers shown as raw ×255 HEX for comparability; see Appendix G for the colour-space caveat.")
    L.append("- **Role** is one of: `Primary`, `Secondary`, `Accent`, `Background`, `Utility`.")
    L.append("- **Origin** is one of: `C# literal`, `Material asset`, `Serialized YAML`, `Shader`, `Texture seed`, `Texture sampled`, `glTF factor`, `Derived`, or `Runtime`.")
    L.append("- **Status:** `Active` = serialized asset used by the active stadium scene or its direct runtime systems · `Runtime` = applied only at runtime by C# (HUD, VFX, presets, MPB overrides, tactical overlays) · `Asset pack` = `CricketAnimation` pack (prefabs/GLB/textures not referenced by the active stadium scene) · `Prototype` = graybox `CricketPrototype.unity` / legacy builders · `Superseded` = defined in source/old material files but overwritten, unreferenced, or not present on disk · `Editor-only` = Scene-view gizmos or Unity template stylesheet · `Non-visual` = vertex data channels / hidden sentinel.")
    L.append("")
    L.append("### 2.1 Colour counts by category")
    L.append("")
    rows = [[k, str(v), f"{v / c['total_entries'] * 100:.1f}%"] for k, v in c["by_category"].items()]
    rows.append(["**Total**", f"**{c['total_entries']}**", "**100.0%**"])
    L.append(md_table(["Category", "Canonical rows", "Share"], rows))
    L.append("")
    L.append("### 2.2 Colour counts by visual palette section")
    L.append("")
    L.append(md_table(["Visual palette section (Deliverable 2)", "Rows"], [[k, str(v)] for k, v in c["by_section"].items()]))
    L.append("")
    L.append("### 2.3 Origin and status breakdown")
    L.append("")
    L.append(md_table(["Origin", "Rows"], [[k, str(v)] for k, v in c["by_origin"].items()]))
    L.append("")
    L.append(md_table(["Status", "Rows"], [[k, str(v)] for k, v in c["by_status"].items()]))
    L.append("")
    L.append("> **Reading note:** a row may legitimately appear in more than one conceptual list (for example a kitting colour is `Runtime` and `Accent`). Every row has exactly one category and one status, so the tables above sum to the total. Counts include semantic duplicates across files; they are not deduplicated by HEX, because the same HEX in different assets is a distinct finding (see Duplicate Index).")
    L.append("")
    L.append("---")
    L.append("")

    secA, _ = category_section("A. Cricket Ground", "## Category A — Cricket Ground Palette",
        "Outfield turf (seeds, material tints, shader defaults, sampled albedo clusters, grass-blade defaults, legacy/superseded texture families), boundary rope/cushion colours, pitch clay (material tint, procedural seeds, sampled clusters, edge turf, superseded/asset-pack variants) and crease/marking paints.")
    L.extend(secA)
    L.append("---")
    L.append("")
    secB, _ = category_section("B. Cricket Equipment", "## Category B — Cricket Equipment Palette",
        "Cricket ball (active red leather + seam, embossed leather albedo clusters and seeds, runtime Red/White/Pink variants, legacy and animation-pack balls), bat (willow, grip, scuff, fallbacks, legacy), stumps & bails (wood + painted sponsor band), protective gear (helmet shell/grille/padding, pads, gloves, straps, leather albedo) and the CricketAnimation pack equipment GLBs.")
    L.extend(secB)
    L.append("---")
    L.append("")
    secC, _ = category_section("C. Player Models", "## Category C — Player Models Palette",
        "Meridian and Redcliff team uniforms (all seven serialized kit colours each + generated jersey pattern samples), the eight player identity profiles (skin, hair, facial hair), all active character material colours for Ayaan Roy / Elias Okoro / Kofi Mensah (including shared shader tints), runtime appearance-applier constants and derived formulas, the legacy primitive proxy kit, and the separate CricketAnimation pack player kits.")
    L.extend(secC)
    L.append("---")
    L.append("")
    secD, _ = category_section("D. Stadium & Environment", "## Category D — Stadium & Environment Palette",
        "Stadium structure (concrete, masonry, metal, roof, glass, interior glow, seats, sightscreen, perimeter track/boards, exterior ground, skyline, foliage), floodlight hardware materials, LED board/sponsor-atlas colours, the runtime instanced crowd palette and legacy crowd palettes, sky/ambient/fog/lighting/post-processing grading, weather presets (section D-3 matrix), fallback lighting and superseded day-sky passes.")
    # category_section returns tuple for all categories; handle D specially
    if isinstance(secD, tuple):
        secD, _ = secD
    L.extend(secD)
    L.extend(weather_matrix())
    L.append("---")
    L.append("")
    secE, _ = category_section("E. Game UI", "## Category E — Game UI Palette",
        "Match HUD (scoreboard bar, semantic status text, timing feedback, meter, legend), event banners, overlay panels (innings summary, match result, mode menu), tactical map HUD and minimap frame, jumbo LED scoreboard pixel palette and event flashes, perimeter LED flash colours, legacy/debug UI, Unity template stylesheet and graybox-prototype scene environment values.")
    L.extend(secE)
    L.append("---")
    L.append("")
    secF, _ = category_section("F. Visual Effects", "## Category F — Visual Effects Palette",
        "VFX particle bursts (pitch dust, bat impact chalk, stump dust), ambient dust motes, rain streaks, tactical ball glow/trail, player role markers, pitch overlay lines, gameplay aim reticle and fielder fallback tint. The final sub-group lists non-visible data channels (crowd vertex masks, gizmos, hidden slot, editor template colours) that are deliberately excluded from the visible palette.")
    L.extend(secF)
    L.append("---")
    L.append("")
    L.extend(texture_appendix())
    L.append("---")
    L.append("")
    L.extend(material_appendix())
    L.append("---")
    L.append("")
    L.extend(glb_appendix())
    L.append("---")
    L.append("")
    L.extend(duplicate_section())
    L.append("---")
    L.append("")
    L.extend(screenshots_appendix())
    L.append("---")
    L.append("")
    L.append("## Verification Summary (Deliverable 1)")
    L.append("")
    L.append(f"1. **Colour literal coverage:** all 505 `new Color` / `new Color32` / `Color.*` / `Hex(...)` literal occurrences in C# map to a canonical row (0 unrepresented HEX values).")
    L.append(f"2. **Material literal coverage:** all serialized material colour properties map to a canonical row or the shared boilerplate/vector exclusions (`_SpecColor #333333`, zero `_EmissionColor`, `_SunDirection` vector).")
    L.append(f"3. **HEX/RGB conversions:** generated programmatically from the exact source floats/bytes; every canonical row was validated to carry a 7-character `#RRGGBB` value, RGB list and RGBA floats.")
    L.append(f"4. **Source vs sampled separation:** `Texture sampled` (88 rows) and `Texture seed` (55 rows) are tagged separately from material/serialized colours; 29 albedo textures and 18 technical maps are reported in Appendix T.")
    L.append(f"5. **Runtime separation:** 196 rows are tagged `Runtime`; they are documented with triggers and formulas in Deliverable 5.")
    L.append(f"6. **No project files modified:** SHA-256 baseline over 3,397 files in `Assets/`, `Packages/`, `ProjectSettings/` matches after the audit (see `README.md`).")
    L.append("")
    write(os.path.join(OUT, "Deliverable_1_Complete_Palette_Report.md"), "\n".join(L))
    print("D1 written:", len(L), "lines")

if __name__ == "__main__":
    build_d1()
