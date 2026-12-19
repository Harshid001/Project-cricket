import os, sys, json, html as H
sys.path.insert(0, os.path.dirname(__file__))
from gen_common import *

STATUS_CLASS = {
    "Active (main scene)": "Active", "Runtime / dynamic": "Runtime", "Superseded / unreferenced": "Superseded",
    "CricketAnimation asset pack": "Asset pack", "Prototype scene": "Prototype", "Editor-only / template": "Editor-only", "Non-visual data": "Non-visual",
}
ROLE_CLASS = {"Primary": "primary", "Secondary": "secondary", "Accent": "accent", "Background": "background", "Utility": "utility"}

def chip_html(e, extra_class=""):
    st = STATUS_CLASS[e["status"]]
    cls = "chip " + extra_class
    a = e.get("alpha", 1.0)
    style = ""
    if abs(a - 1.0) > 0.001:
        cls += " has-alpha"
        r, g, b = e["rgb"]
        style = f"background-color: rgba({r},{g},{b},{a:g});"
    else:
        style = f"background-color: {e['hex']};"
    badges = []
    if e.get("hdr"):
        badges.append('<span class="chip-badge hdr">HDR</span>')
    if abs(a - 1.0) > 0.001:
        badges.append(f'<span class="chip-badge alpha">α {a:.2f}</span>')
    badges.append(f'<span class="chip-hex">{e["hex"]}</span>')
    return f'<div class="{cls}" style="{style}"><div class="chip-badges">{"".join(badges)}</div></div>'

def swatch_html(e):
    st = STATUS_CLASS[e["status"]]
    rolec = ROLE_CLASS[e["role"]]
    origin = origin_category(e["origin"])
    search_blob = " ".join([e["name"], e["hex"], " ".join(map(str, e["rgb"])), e["subcategory"], e["source_file"], e["usage"], e["role"], st, origin]).lower()
    src_short = e["source_file"].replace("Assets/", "")
    notes = ""
    if e.get("notes"):
        notes = f'<div class="note">{H.escape(e["notes"])}</div>'
    return f'''<article class="swatch" data-role="{rolec}" data-status="{H.escape(st)}" data-search="{H.escape(search_blob)}">
  {chip_html(e)}
  <div class="body">
    <h4>{H.escape(e["name"])}</h4>
    <div class="codes"><code class="hex">{e["hex"]}</code><span class="rgb">rgb({e["rgb"][0]}, {e["rgb"][1]}, {e["rgb"][2]})</span></div>
    <div class="tags"><span class="tag role-{rolec}">{e["role"]}</span><span class="tag">{H.escape(origin)}</span><span class="tag st-{st.lower().replace(' ', '-')}">{H.escape(st)}</span></div>
    <p class="usage">{H.escape(e["usage"])}</p>
    {notes}
    <div class="src" title="{H.escape(e["source_file"] + ' · ' + e["source_location"])}">{H.escape(src_short)} · {H.escape(e["source_location"])}</div>
  </div>
</article>'''

def preset_card(p):
    st = PRESETS[p]
    c = st["colors"]
    def hx_(k): return floats_to_hex(*c[k][:3])
    sky = f"linear-gradient(to bottom, {hx_('skyTop')} 0%, {hx_('skyMid')} 36%, {hx_('skyHorizon')} 68%, {hx_('skyGround')} 100%)"
    scal = st["scalars"]
    scalar_rows = [
        ("sunIntensity", scal.get("sunIntensity")), ("shadowStrength", scal.get("shadowStrength")), ("skyExposure", scal.get("skyExposure")),
        ("cloudCoverage / cloudOpacity", f"{scal.get('cloudCoverage'):g} / {scal.get('cloudOpacity'):g}"), ("starIntensity", scal.get("starIntensity")), ("cityGlow", scal.get("cityGlow")),
        ("fogStart → fogEnd", f"{scal.get('fogStart'):g} → {scal.get('fogEnd'):g} m"), ("floodlightFactor", scal.get("floodlightFactor")), ("volumetricAlpha", scal.get("volumetricAlpha")),
        ("rainIntensity / surfaceWetness", f"{scal.get('rainIntensity'):g} / {scal.get('surfaceWetness'):g}"), ("windStrength", scal.get("windStrength")), ("postExposure", PRESET_POST_EXPOSURE[p]),
        ("sunEuler", str(PRESET_SUN_EULER[p])),
    ]
    sw = []
    for f, lbl, _ in PRESET_FIELD_META:
        r, g, b, a = c[f]
        h = floats_to_hex(r, g, b)
        sw.append(f'<div class="mini" title="{H.escape(lbl)} ({r:g}, {g:g}, {b:g})"><span class="mini-sw" style="background:{h}"></span><span class="mini-t"><b>{H.escape(lbl)}</b><code>{h}</code><em>({r:g}, {g:g}, {b:g})</em></span></div>')
    trs = "".join(f"<tr><td>{H.escape(k)}</td><td>{H.escape(str(v))}</td></tr>" for k, v in scalar_rows)
    default_badge = ' <span class="tag role-accent">DEFAULT</span>' if p == "ClearAfternoon" else ""
    return f'''<article class="preset">
  <div class="preset-head"><h3>{p}</h3>{default_badge}<span class="preset-enum">enum {PRESET_ORDER.index(p)}</span></div>
  <div class="sky-preview" style="background:{sky}">
     <span class="sky-sun" style="background:{hx_('sunDiscColor')}; box-shadow: 0 0 26px 10px {hx_('sunHaloColor')};"></span>
     <span class="sky-cloud" style="background:linear-gradient(90deg, {hx_('cloudShadow')}, {hx_('cloudLight')});"></span>
     <span class="sky-fog" style="background:{hx_('fogColor')};"></span>
  </div>
  <div class="mini-grid">{''.join(sw)}</div>
  <table class="scalar-table"><tbody>{trs}</tbody></table>
</article>'''

def texture_cards():
    out = []
    for t in sorted(ALBEDO_TEX, key=lambda t: (tex_cat(t), t["path"])):
        clusters = t["dominant_clusters"][:8]
        total = sum(cl["pct"] for cl in clusters) or 1
        bar = "".join(f'<span style="background:{cl["hex"]}; flex:{cl["pct"]}" title="{cl["hex"]} {cl["pct"]}%"></span>' for cl in clusters)
        chips = "".join(f'<div class="tchip"><span class="tchip-sw" style="background:{cl["hex"]}"></span><code>{cl["hex"]}</code><small>{cl["pct"]}%</small></div>' for cl in clusters[:6])
        ex = ", ".join(f"{x['hex']} {x['pct']}%" for x in t["top_exact"][:4])
        out.append(f'''<article class="texcard" data-search="{H.escape((t['path'] + ' ' + tex_cat(t) + ' ' + ' '.join(c['hex'] for c in clusters)).lower())}">
  <div class="tex-head"><h4>{H.escape(os.path.basename(t['path']))}</h4><span class="tag">{H.escape(tex_cat(t))}</span></div>
  <div class="tex-sub">{t['size'][0]}×{t['size'][1]} · {t['mode']} · mean <code>{t['stats']['mean_hex']}</code> · {t['stats']['unique_colors']:,} unique pixel colours</div>
  <div class="cluster-bar">{bar}</div>
  <div class="tchips">{chips}</div>
  <div class="tex-foot">Top exact pixels: {H.escape(ex)}</div>
  <div class="src">{H.escape(t['path'].replace('Assets/', ''))}</div>
</article>''')
    return "\n".join(out)

def build_html():
    sections = ["1. Ground Palette", "2. Pitch Palette", "3. Player Palette", "4. Equipment Palette", "5. Stadium Palette", "6. UI Palette", "7. Environment Palette", "8. Effects Palette"]
    sec_desc = {
        "1. Ground Palette": "Outfield turf seeds, tints, 3D grass-blade defaults, sampled albedo clusters and boundary rope/cushions (active + superseded history).",
        "2. Pitch Palette": "Rolled clay seeds, sampled Pitch_Albedo clusters, pitch tint and edge turf, crease/marking paints, superseded/asset-pack variants.",
        "3. Player Palette": "Meridian & Redcliff kits, jersey pattern samples, eight player skin/hair profiles, active character material colours, runtime applier constants, legacy proxy kit, CricketAnimation pack kits.",
        "4. Equipment Palette": "Match ball leather/seam, sampled leather clusters, runtime ball variants, bat willow/grip, stumps & bails wood, protective gear, asset-pack equipment.",
        "5. Stadium Palette": "Concrete, steel, roof, glass, pavilion, seats, sightscreen, boards, exterior, floodlight hardware, LED boards & sponsor atlas, runtime instanced crowd palette and legacy crowd palettes.",
        "6. UI Palette": "Match HUD, event banners, overlay panels, tactical map HUD & minimap frame, jumbo LED scoreboard palette, perimeter LED event flashes, legacy UI and template styles.",
        "7. Environment Palette": "Skybox material, 6 weather presets (13 colour fields each), active scene RenderSettings, floodlight fixtures, split-toning & grading colors, fallback lighting and superseded day-sky passes.",
        "8. Effects Palette": "VFX particle bursts, motes, rain, tactical ball glow/trail, role markers, pitch overlay lines, aim reticle and fielder fallback tint.",
    }
    parts = []
    for sec in sections:
        es = [e for e in CANON if e["section"] == sec]
        parts.append(f'<section class="pal-section" id="sec-{sec[0]}"><div class="sec-head"><div class="sec-num">{sec[0]}</div><div><h2>{H.escape(sec[3:])}</h2><p>{H.escape(sec_desc[sec])}</p></div><span class="count-pill" data-sec-count="{sec[0]}">{len(es)} colours</span></div>')
        subs = []
        for e in es:
            if e["subcategory"] not in subs: subs.append(e["subcategory"])
        for sub in subs:
            sub_es = [e for e in es if e["subcategory"] == sub]
            parts.append(f'<div class="subgroup"><h3>{H.escape(sub)} <span class="subcount">{len(sub_es)}</span></h3><div class="grid">')
            parts.append("\n".join(swatch_html(e) for e in sub_es))
            parts.append('</div></div>')
        parts.append('</section>')
    # Not visible
    nv = [e for e in CANON if e["section"] == "Not part of visible palette"]
    parts.append(f'<section class="pal-section" id="sec-nv"><div class="sec-head"><div class="sec-num">Ø</div><div><h2>Not Part of Visible Palette — data channels, gizmos, hidden markers, editor template</h2><p>Colours declared in source that are <b>not rendered as visible colour</b>: spectator vertex-colour masks, Scene-view gizmos, cutout sentinel and Unity tutorial stylesheet. Excluded from the visible palette by design.</p></div><span class="count-pill" data-sec-count="0">{len(nv)} entries</span></div>')
    subs = []
    for e in nv:
        if e["subcategory"] not in subs: subs.append(e["subcategory"])
    for sub in subs:
        sub_es = [e for e in nv if e["subcategory"] == sub]
        parts.append(f'<div class="subgroup"><h3>{H.escape(sub)} <span class="subcount">{len(sub_es)}</span></h3><div class="grid">')
        parts.append("\n".join(swatch_html(e) for e in sub_es))
        parts.append('</div></div>')
    parts.append('</section>')

    presets_html = "".join(preset_card(p) for p in PRESET_ORDER)
    tex_html = texture_cards()
    c = COUNTS
    html_doc = f'''<!DOCTYPE html>
<html lang="en">
<head>
<meta charset="utf-8">
<meta name="viewport" content="width=device-width, initial-scale=1">
<title>Cricket — Visual Color Reference (Deliverable 2)</title>
<style>
:root {{ --bg:#f3f4f6; --panel:#ffffff; --ink:#18181b; --muted:#52525b; --line:#e4e4e7; --chrome:#18181b; --chrome2:#27272a; }}
* {{ box-sizing:border-box; }}
html {{ scroll-behavior:smooth; }}
body {{ margin:0; font-family:"Segoe UI", system-ui, -apple-system, Roboto, Helvetica, Arial, sans-serif; background:var(--bg); color:var(--ink); line-height:1.45; }}
header.top {{ background:linear-gradient(135deg,#18181b,#27272a); color:#fafafa; padding:34px 34px 26px; }}
header.top .eyebrow {{ font-size:12px; letter-spacing:.18em; text-transform:uppercase; color:#a1a1aa; font-weight:700; }}
header.top h1 {{ margin:8px 0 6px; font-size:34px; line-height:1.1; letter-spacing:-.02em; }}
header.top p.lead {{ margin:0; max-width:1100px; color:#d4d4d8; font-size:14px; }}
.statrow {{ display:flex; flex-wrap:wrap; gap:10px; margin-top:18px; }}
.stat {{ background:rgba(255,255,255,.07); border:1px solid rgba(255,255,255,.14); border-radius:10px; padding:8px 12px; min-width:118px; }}
.stat b {{ display:block; font-size:20px; color:#fff; }}
.stat span {{ font-size:11px; color:#a1a1aa; text-transform:uppercase; letter-spacing:.08em; }}
.rule {{ height:3px; background:#a1a1aa; }}
nav.sticky {{ position:sticky; top:0; z-index:50; background:rgba(243,244,246,.96); backdrop-filter:blur(8px); border-bottom:1px solid var(--line); padding:10px 22px; display:flex; flex-wrap:wrap; gap:8px; align-items:center; }}
nav.sticky a {{ font-size:12px; font-weight:700; text-decoration:none; color:#27272a; background:#fff; border:1px solid var(--line); border-radius:999px; padding:5px 10px; white-space:nowrap; }}
nav.sticky a:hover {{ background:#18181b; color:#fff; }}
.tools {{ margin-left:auto; display:flex; flex-wrap:wrap; gap:8px; align-items:center; }}
.tools input[type=search] {{ border:1px solid #a1a1aa; border-radius:8px; padding:6px 10px; font-size:13px; width:230px; background:#fff; }}
.tools select {{ border:1px solid #a1a1aa; border-radius:8px; padding:6px 8px; font-size:13px; background:#fff; }}
.tools label.chk {{ font-size:12px; color:#3f3f46; display:flex; align-items:center; gap:4px; cursor:pointer; }}
main {{ padding:26px 30px 80px; max-width:1800px; margin:0 auto; }}
.legend {{ background:#fff; border:1px solid var(--line); border-radius:14px; padding:14px 18px; margin-bottom:26px; display:flex; flex-wrap:wrap; gap:18px; font-size:12.5px; color:#3f3f46; align-items:center; }}
.legend .lg {{ display:flex; gap:6px; align-items:center; flex-wrap:wrap; }}
.pal-section {{ margin:38px 0 44px; scroll-margin-top:78px; }}
.sec-head {{ display:flex; gap:14px; align-items:flex-start; border-bottom:2px solid #18181b; padding-bottom:10px; margin-bottom:16px; }}
.sec-num {{ flex:0 0 46px; height:46px; border-radius:12px; background:#18181b; color:#fff; display:flex; align-items:center; justify-content:center; font-weight:800; font-size:22px; }}
.sec-head h2 {{ margin:0; font-size:24px; letter-spacing:-.01em; }}
.sec-head p {{ margin:4px 0 0; font-size:13px; color:var(--muted); max-width:1200px; }}
.count-pill {{ margin-left:auto; background:#fff; border:1px solid var(--line); border-radius:999px; padding:5px 12px; font-size:12px; font-weight:700; white-space:nowrap; }}
.subgroup {{ margin:20px 0 8px; }}
.subgroup h3 {{ margin:0 0 10px; font-size:15px; letter-spacing:.01em; display:flex; align-items:center; gap:8px; }}
.subcount {{ background:#e4e4e7; color:#3f3f46; border-radius:999px; padding:1px 8px; font-size:11px; font-weight:700; }}
.grid {{ display:grid; grid-template-columns:repeat(auto-fill, minmax(292px, 1fr)); gap:14px; }}
.swatch {{ background:var(--panel); border:1px solid var(--line); border-radius:13px; overflow:hidden; display:flex; flex-direction:column; box-shadow:0 1px 2px rgba(0,0,0,.04); }}
.swatch.filtered {{ display:none; }}
.swatch[data-nonvisible="1"] {{ opacity:.92; border-style:dashed; }}
.chip {{ position:relative; height:92px; width:100%; }}
.chip.has-alpha {{ background-image:linear-gradient(45deg,#d4d4d8 25%,transparent 25%,transparent 75%,#d4d4d8 75%),linear-gradient(45deg,#d4d4d8 25%,transparent 25%,transparent 75%,#d4d4d8 75%); background-size:16px 16px; background-position:0 0,8px 8px; }}
.chip-badges {{ position:absolute; left:8px; right:8px; bottom:7px; display:flex; gap:5px; flex-wrap:wrap; align-items:center; }}
.chip-badge, .chip-hex {{ font-size:10.5px; font-weight:700; border-radius:5px; padding:2px 6px; background:rgba(24,24,27,.78); color:#fafafa; backdrop-filter:blur(3px); font-family:ui-monospace, Consolas, monospace; }}
.chip-badge.hdr {{ background:rgba(120,53,15,.9); }}
.body {{ padding:10px 12px 11px; display:flex; flex-direction:column; gap:6px; flex:1; }}
.body h4 {{ margin:0; font-size:13.5px; line-height:1.25; }}
.codes {{ display:flex; gap:8px; align-items:baseline; flex-wrap:wrap; }}
.codes .hex {{ font-family:ui-monospace, Consolas, monospace; font-size:13px; font-weight:700; background:#f4f4f5; border:1px solid var(--line); padding:1px 5px; border-radius:4px; color:#111; }}
.codes .rgb {{ font-size:11.5px; color:var(--muted); font-family:ui-monospace, Consolas, monospace; }}
.tags {{ display:flex; gap:5px; flex-wrap:wrap; }}
.tag {{ font-size:10.5px; font-weight:700; border-radius:999px; padding:2px 7px; background:#f4f4f5; color:#3f3f46; border:1px solid var(--line); white-space:nowrap; }}
.tag.role-primary {{ background:#18181b; color:#fff; border-color:#18181b; }}
.tag.role-secondary {{ background:#3f3f46; color:#fff; border-color:#3f3f46; }}
.tag.role-accent {{ background:#fef3c7; color:#713f12; border-color:#fde68a; }}
.tag.role-background {{ background:#e4e4e7; color:#18181b; }}
.tag.role-utility {{ background:#fff; color:#52525b; }}
.tag.st-superseded, .tag.st-asset-pack, .tag.st-prototype {{ background:#f4f4f5; color:#71717a; border-style:dashed; }}
.tag.st-non-visual, .tag.st-editor-only {{ background:#fafafa; color:#71717a; border-style:dotted; }}
.usage {{ margin:0; font-size:11.8px; color:#3f3f46; flex:1; }}
.note {{ font-size:11px; color:#52525b; background:#fafafa; border-left:2px solid #d4d4d8; padding:4px 7px; border-radius:0 5px 5px 0; }}
.src {{ font-size:10.5px; color:#71717a; font-family:ui-monospace, Consolas, monospace; overflow-wrap:anywhere; border-top:1px dashed var(--line); padding-top:5px; }}
/* Presets */
.presets-grid {{ display:grid; grid-template-columns:repeat(auto-fill, minmax(430px, 1fr)); gap:16px; margin-top:18px; }}
.preset {{ background:#fff; border:1px solid var(--line); border-radius:14px; padding:14px; }}
.preset-head {{ display:flex; align-items:center; gap:8px; margin-bottom:8px; }}
.preset-head h3 {{ margin:0; font-size:18px; }}
.preset-enum {{ margin-left:auto; font-size:11px; color:#71717a; font-family:ui-monospace, Consolas, monospace; }}
.sky-preview {{ position:relative; height:118px; border-radius:9px; overflow:hidden; border:1px solid var(--line); }}
.sky-sun {{ position:absolute; width:22px; height:22px; border-radius:50%; right:16%; top:24%; }}
.sky-cloud {{ position:absolute; left:8%; top:38%; width:36%; height:10px; border-radius:999px; opacity:.85; }}
.sky-fog {{ position:absolute; left:0; right:0; bottom:0; height:14px; opacity:.85; }}
.mini-grid {{ display:grid; grid-template-columns:repeat(2, minmax(0,1fr)); gap:5px 10px; margin-top:10px; }}
.mini {{ display:flex; align-items:center; gap:7px; min-width:0; }}
.mini-sw {{ width:20px; height:20px; border-radius:5px; border:1px solid rgba(0,0,0,.18); flex:0 0 20px; }}
.mini-t {{ display:flex; flex-direction:column; line-height:1.2; min-width:0; }}
.mini-t b {{ font-size:10.5px; font-weight:700; color:#3f3f46; }}
.mini-t code {{ font-size:11px; font-weight:700; color:#111; }}
.mini-t em {{ font-style:normal; font-size:10px; color:#71717a; font-family:ui-monospace, Consolas, monospace; }}
.scalar-table {{ width:100%; border-collapse:collapse; margin-top:10px; font-size:11px; }}
.scalar-table td {{ padding:3px 5px; border-top:1px solid #f1f1f3; }}
.scalar-table td:first-child {{ color:#71717a; font-family:ui-monospace, Consolas, monospace; }}
.scalar-table td:last-child {{ text-align:right; font-weight:700; }}
/* Textures */
.tex-grid {{ display:grid; grid-template-columns:repeat(auto-fill, minmax(390px, 1fr)); gap:13px; margin-top:16px; }}
.texcard {{ background:#fff; border:1px solid var(--line); border-radius:12px; padding:11px 13px; }}
.texcard.filtered {{ display:none; }}
.tex-head {{ display:flex; align-items:center; gap:8px; }}
.tex-head h4 {{ margin:0; font-size:13px; font-family:ui-monospace, Consolas, monospace; }}
.tex-head .tag {{ margin-left:auto; }}
.tex-sub {{ font-size:11.5px; color:#52525b; margin:4px 0 8px; }}
.cluster-bar {{ display:flex; height:22px; border-radius:6px; overflow:hidden; border:1px solid var(--line); }}
.cluster-bar span {{ display:block; height:100%; min-width:2px; }}
.tchips {{ display:flex; flex-wrap:wrap; gap:6px; margin-top:8px; }}
.tchip {{ display:flex; align-items:center; gap:5px; border:1px solid var(--line); border-radius:6px; padding:2px 6px; font-size:11px; background:#fafafa; }}
.tchip-sw {{ width:14px; height:14px; border-radius:3px; border:1px solid rgba(0,0,0,.15); }}
.tchip small {{ color:#71717a; font-weight:700; }}
.tex-foot {{ font-size:10.5px; color:#52525b; margin-top:7px; }}
.muted-note {{ font-size:12.5px; color:#52525b; background:#fff; border:1px solid var(--line); border-left:3px solid #a1a1aa; padding:8px 12px; border-radius:0 9px 9px 0; margin:12px 0; }}
footer {{ border-top:1px solid var(--line); padding:22px 30px 40px; color:#52525b; font-size:12.5px; max-width:1800px; margin:0 auto; }}
.no-results {{ display:none; background:#fff; border:1px dashed #a1a1aa; border-radius:12px; padding:22px; text-align:center; color:#52525b; margin:20px 0; }}
@media (max-width:760px) {{ header.top {{ padding:22px 16px; }} header.top h1 {{ font-size:25px; }} main {{ padding:16px 12px 60px; }} .tools {{ margin-left:0; }} .tools input[type=search] {{ width:100%; }} .presets-grid {{ grid-template-columns:1fr; }} }}
@media print {{ nav.sticky {{ display:none; }} .swatch.filtered {{ display:flex !important; }} body {{ background:#fff; }} }}
</style>
</head>
<body>
<header class="top">
  <div class="eyebrow">Deliverable 2 · Visual Color Reference · Existing Palette Only</div>
  <h1>Cricket — Visual Color Reference</h1>
  <p class="lead">Every swatch below is an <b>actual colour extracted from the existing project</b> (source code, serialized materials, shaders, sampled textures, config assets, glTF factors or lighting presets). No colour was invented, approximated, harmonised or replaced. Swatches are grouped into the eight required palette sections; use the filters to include superseded, prototype, asset-pack and non-visible entries.</p>
  <div class="statrow">
    <div class="stat"><b>{c['total_entries']}</b><span>canonical rows</span></div>
    <div class="stat"><b>{c['unique_hex']}</b><span>distinct HEX</span></div>
    <div class="stat"><b>{c['textures_albedo']}</b><span>albedo textures sampled</span></div>
    <div class="stat"><b>{c['materials_total']}</b><span>materials parsed</span></div>
    <div class="stat"><b>{len(PRESET_ORDER)}</b><span>weather presets × 13 colours</span></div>
    <div class="stat"><b>0</b><span>project files changed</span></div>
  </div>
</header>
<div class="rule"></div>
<nav class="sticky" aria-label="Sections and filters">
  <a href="#sec-1">1 Ground</a><a href="#sec-2">2 Pitch</a><a href="#sec-3">3 Player</a><a href="#sec-4">4 Equipment</a><a href="#sec-5">5 Stadium</a><a href="#sec-6">6 UI</a><a href="#sec-7">7 Environment</a><a href="#sec-8">8 Effects</a><a href="#presets">Presets</a><a href="#textures">Texture samples</a><a href="#sec-nv">Not visible</a>
  <div class="tools">
    <input id="q" type="search" placeholder="Search name, HEX, file, usage…" aria-label="Search colours">
    <select id="roleSel" aria-label="Filter by role"><option value="all">All roles</option><option value="primary">Primary</option><option value="secondary">Secondary</option><option value="accent">Accent</option><option value="background">Background</option><option value="utility">Utility</option></select>
    <select id="statusSel" aria-label="Filter by status"><option value="visible">Visible · Active + Runtime</option><option value="all">All statuses</option><option value="Active">Active (main scene)</option><option value="Runtime">Runtime / dynamic</option><option value="Asset pack">Asset pack</option><option value="Prototype">Prototype scene</option><option value="Superseded">Superseded / unreferenced</option><option value="Editor-only">Editor-only</option><option value="Non-visual">Non-visual data</option></select>
  </div>
</nav>
<main>
<div class="legend">
  <div class="lg"><b>Role:</b> <span class="tag role-primary">Primary</span><span class="tag role-secondary">Secondary</span><span class="tag role-accent">Accent</span><span class="tag role-background">Background</span><span class="tag role-utility">Utility</span></div>
  <div class="lg"><b>Origin:</b> <span class="tag">C#</span><span class="tag">Material asset</span><span class="tag">Serialized YAML</span><span class="tag">Shader</span><span class="tag">Texture seed</span><span class="tag">Texture sampled</span><span class="tag">glTF factor</span><span class="tag">Derived</span></div>
  <div class="lg"><b>Chip:</b> checkerboard = alpha &lt; 1 (rgba preview) · <span class="chip-badge hdr" style="display:inline-block">HDR</span> = emission/value &gt; 1, hex is clamped preview.</div>
</div>
<div class="muted-note"><b>Default filter:</b> only colours with status <b>Active (main scene)</b> or <b>Runtime / dynamic</b> are shown. Change the status filter above (or choose “All statuses” / print) to reveal superseded script values, the separate CricketAnimation asset pack, graybox prototype colours, editor-only template styles and non-visible data channels. Counts on each section pill reflect the currently visible cards.</div>
<div id="noResults" class="no-results">No swatches match the current search and filters.</div>
{"".join(parts)}
<section class="pal-section" id="presets">
  <div class="sec-head"><div class="sec-num">☀</div><div><h2>Dynamic Environment Presets — all six weather / time-of-day states</h2><p>Actual <code>CricketWeatherPreset</code> colours from <code>CricketAtmosphereController.BuildState()</code>: sky gradient preview, 13 colour fields, and non-colour scalars. ClearAfternoon is the serialized default. Sky preview gradients use only the extracted skyTop / skyMid / skyHorizon / skyGround colours; sun, cloud and fog chips use the extracted preset colours.</p></div><span class="count-pill">{len(PRESET_ORDER)} presets · {len(PRESET_ORDER)*len(PRESET_FIELD_META)} colours</span></div>
  <div class="presets-grid">{presets_html}</div>
</section>
<section class="pal-section" id="textures">
  <div class="sec-head"><div class="sec-num">▦</div><div><h2>Texture Samples — dominant colours and approximate pixel frequency</h2><p>{len(ALBEDO_TEX)} albedo / colour textures sampled pixel-by-pixel. Bars and chips use the measured 4-bit-quantised pixel clusters (mean actual RGB of each bucket) with their share of total pixels. These are <b>pixels in raster assets</b>, not material settings; normal and mask maps are technical data excluded from this palette (listed in Deliverable 1 Appendix T). Search filters this list too.</p></div><span class="count-pill" id="texCount">{len(ALBEDO_TEX)} textures</span></div>
  <div class="tex-grid">{tex_html}</div>
</section>
</main>
<footer>
  <b>Source-verified.</b> Generated from <code>ColorAudit/data/color_inventory.csv</code> (642 canonical rows). Deliverable 1 contains the full six-column inventory, line-level source references, material/glTF registries, duplicate index and verification notes. Deliverable 5 documents every dynamic/lighting/shader-driven colour change. This HTML file is presentation-only report chrome and introduces no project colours.
</footer>
<script>
(function(){{
  var cards = Array.prototype.slice.call(document.querySelectorAll('.swatch'));
  var texCards = Array.prototype.slice.call(document.querySelectorAll('.texcard'));
  var q = document.getElementById('q'), roleSel = document.getElementById('roleSel'), statusSel = document.getElementById('statusSel');
  var noRes = document.getElementById('noResults'), presets = document.getElementById('presets');
  function apply(){{
    var query = (q.value || '').trim().toLowerCase();
    var role = roleSel.value, st = statusSel.value;
    var shown = 0;
    cards.forEach(function(c){{
      var ok = true;
      if (role !== 'all' && c.getAttribute('data-role') !== role) ok = false;
      var cs = c.getAttribute('data-status');
      if (st === 'visible') {{ if (cs !== 'Active' && cs !== 'Runtime') ok = false; }}
      else if (st !== 'all') {{ if (cs !== st) ok = false; }}
      if (query && c.getAttribute('data-search').indexOf(query) === -1) ok = false;
      c.classList.toggle('filtered', !ok);
      if (ok) shown++;
    }});
    // section counts + hide empty subgroups/sections
    document.querySelectorAll('.subgroup').forEach(function(g){{ var any = g.querySelector('.swatch:not(.filtered)'); g.style.display = any ? '' : 'none'; }});
    document.querySelectorAll('.pal-section').forEach(function(sec){{
      var pill = sec.querySelector('[data-sec-count]'); if (!pill) return;
      var vis = sec.querySelectorAll('.swatch:not(.filtered)').length, tot = sec.querySelectorAll('.swatch').length;
      pill.textContent = vis + ' / ' + tot + ' shown';
      if (sec.id !== 'presets' && sec.id !== 'textures') sec.style.display = (vis > 0) ? '' : 'none';
    }});
    // presets dim when searching for something else
    presets.style.display = (query && 'clearafternoon overcastcloudy goldensunset dusktwilight nightfloodlit lightrain weather preset sky sun ambient fog'.indexOf(query) === -1) ? 'none' : '';
    var tshown = 0;
    texCards.forEach(function(c){{ var ok = !query || c.getAttribute('data-search').indexOf(query) !== -1; c.classList.toggle('filtered', !ok); if (ok) tshown++; }});
    document.getElementById('texCount').textContent = tshown + ' / ' + texCards.length + ' textures';
    noRes.style.display = (shown === 0) ? 'block' : 'none';
  }}
  q.addEventListener('input', apply); roleSel.addEventListener('change', apply); statusSel.addEventListener('change', apply);
  apply();
}})();
</script>
</body>
</html>'''
    write(os.path.join(OUT, "Deliverable_2_Visual_Color_Reference.html"), html_doc)
    print("D2 written", len(html_doc), "chars")

if __name__ == "__main__":
    build_html()
