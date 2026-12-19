import os, sys, json, re, csv, html
from collections import Counter, defaultdict, OrderedDict
sys.path.insert(0, os.path.dirname(__file__))
from common import *
from entries_stadium_env import parse_presets, PRESET_ORDER, PRESET_FIELD_META

OUT = r"D:\NewVolumeE\Cricket game Project\ColorAudit"
DATA_OUT = os.path.join(OUT, "data")
RAW_OUT = os.path.join(DATA_OUT, "raw")
os.makedirs(DATA_OUT, exist_ok=True)
os.makedirs(RAW_OUT, exist_ok=True)

# ---------- load raw data ----------
CANON = json.load(open(os.path.join(DATA, "palette_canonical.json"), encoding="utf-8"))
MATERIALS = json.load(open(os.path.join(DATA, "materials.json"), encoding="utf-8"))
TEXTURES = json.load(open(os.path.join(DATA, "textures.json"), encoding="utf-8"))
GLBS = json.load(open(os.path.join(DATA, "glbs.json"), encoding="utf-8"))
YAML = json.load(open(os.path.join(DATA, "yaml_scan.json"), encoding="utf-8"))
REFS = json.load(open(os.path.join(DATA, "refs.json"), encoding="utf-8"))
LITERALS = json.load(open(os.path.join(DATA, "cs_literals.json"), encoding="utf-8"))
SHOTS = json.load(open(os.path.join(DATA, "screenshots.json"), encoding="utf-8"))
FBXEMB = json.load(open(os.path.join(DATA, "fbx_embedded.json"), encoding="utf-8"))
PRESETS = parse_presets()

PRESET_POST_EXPOSURE = {"ClearAfternoon": 0.0, "OvercastCloudy": 0.05, "GoldenSunset": 0.05, "DuskTwilight": 0.10, "NightFloodlit": 0.02, "LightRain": 0.10}
PRESET_SUN_EULER = {"ClearAfternoon": (38, -34, 0), "OvercastCloudy": (48, -35, 0), "GoldenSunset": (14, -62, 0), "DuskTwilight": (4, -74, 0), "NightFloodlit": (52, -32, 0), "LightRain": (44, -40, 0)}

LIGHT_TYPE = {"0": "Spot", "1": "Directional", "2": "Point"}
CLEAR_FLAGS = {"0": "Skybox?", "1": "Skybox", "2": "SolidColor", "3": "DepthOnly", "4": "Nothing"}

def esc(s):
    return str(s).replace("|", "\\|").replace("\n", " ").strip()

def cell(s):
    return esc(s)

def rgbstr(e):
    rgb = e["rgb"]
    a = e.get("alpha", 1.0)
    s = f"{rgb[0]}, {rgb[1]}, {rgb[2]}"
    if abs(a - 1.0) > 0.001:
        s += f", α {a:.2f}"
    return s

def rgba_floats(e):
    r = e.get("raw_floats") or e.get("rgba")
    return "(" + ", ".join(f"{x:g}" for x in r[:3]) + (f", {r[3]:g}" if abs(r[3] - 1.0) > 0.0001 or e.get("alpha", 1) != 1 else "") + ")"

def hex_cell(e):
    extra = ""
    if e.get("hdr"):
        extra = " **HDR**"
    if abs(e.get("alpha", 1.0) - 1.0) > 0.001:
        extra += f" (α {e['alpha']:.2f})"
    return f"`{e['hex']}`{extra}"

def short_origin(o):
    return (o.replace("Source-declared ", "").replace("Texture-sampled ", "Texture ")
            .replace("(C# literal)", "C#").replace("(material asset property)", "Material asset")
            .replace("(serialized scene/prefab/asset)", "Serialized YAML").replace("(shader property/hardcoded)", "Shader")
            .replace("(procedural texture seed)", "Texture seed").replace("(raster pixels)", "Sampled")
            .replace("Runtime-generated / interpolated", "Derived").replace("glTF material factor", "glTF factor"))

def short_status(s):
    return s.replace("Active (main scene)", "Active").replace("Runtime / dynamic", "Runtime").replace("Superseded / unreferenced", "Superseded").replace("CricketAnimation asset pack", "Asset pack").replace("Prototype scene", "Prototype").replace("Editor-only / template", "Editor-only").replace("Non-visual data", "Non-visual")

def origin_category(o):
    if "C# literal" in o: return "C# literal"
    if "material asset" in o: return "Material asset"
    if "serialized" in o: return "Serialized YAML"
    if "shader" in o: return "Shader"
    if "procedural texture seed" in o: return "Texture seed"
    if "raster pixels" in o: return "Texture sample"
    if "Runtime" in o: return "Derived"
    if "glTF" in o: return "glTF factor"
    return o

# ---------- duplicate index (canonical) ----------
by_hex = defaultdict(list)
for e in CANON:
    by_hex[e["hex"]].append(e)

DUP_GROUPS = {h: es for h, es in by_hex.items() if len(es) > 1}
DUP_SORTED = sorted(DUP_GROUPS.items(), key=lambda kv: (-len(kv[1]), kv[0]))

# ---------- raw literal duplicates (same hex across different files) ----------
lit_by_hex = defaultdict(list)
for x in LITERALS:
    lit_by_hex[x["hex"]].append(x)

def md_table(headers, rows):
    out = ["| " + " | ".join(headers) + " |", "|" + "|".join(["---"] * len(headers)) + "|"]
    for r in rows:
        out.append("| " + " | ".join(str(x).replace("\n", "<br>") for x in r) + " |")
    return "\n".join(out)

def write(path, text):
    os.makedirs(os.path.dirname(path), exist_ok=True)
    with open(path, "w", encoding="utf-8", newline="\n") as f:
        f.write(text)
    return path

# ---------- material registry ----------
def material_color_rows():
    rows = []
    for m in MATERIALS:
        for prop, c in m["colors"].items():
            if prop == "_SunDirection":  # vector, not a colour
                continue
            if prop == "_SpecColor" and c["hex"] == "#333333":
                continue
            if prop == "_EmissionColor" and c["hex"] == "#000000":
                continue
            refs = REFS["refs"].get(m["path"], [])
            rows.append({
                "material_path": m["path"], "material": m["name"], "shader": m["shader"].split("/")[-1],
                "property": prop, "hex": c["hex"], "rgba": c["rgba"], "hdr": c["hdr"],
                "keywords": ",".join(m["keywords"]), "referenced_by_yaml": "; ".join(refs),
                "textures": "; ".join(f"{k}={v.replace('Assets/', '')}" for k, v in m["textures"].items() if k in ("_BaseMap", "_MainTex", "_BumpMap", "_MaskMap")),
            })
    return rows

MAT_ROWS = material_color_rows()

# ---------- texture categories ----------
def texture_kind(t):
    low = t["path"].lower()
    if "normal-map" in t["kind"]:
        return "technical-normal"
    if "mask" in t["kind"] or "mask" in low:
        return "technical-mask"
    return "albedo"

ALBEDO_TEX = [t for t in TEXTURES if texture_kind(t) == "albedo"]
TECH_TEX = [t for t in TEXTURES if texture_kind(t) != "albedo"]

def tex_cat(t):
    p = t["path"]
    if "CricketAnimation" in p:
        if "Kit_" in p or "CricketBat_Willow" in p or "CricketBall" in p:
            return "CricketAnimation asset pack"
        return "CricketAnimation asset pack"
    if any(k in p for k in ("Grass", "Pitch", "BoundaryRope", "EyeIris", "LeatherPad", "Willow", "BatGrip", "WoodStump", "SponsorAtlas")):
        return "Core game textures"
    if any(k in p for k in ("BallLeather", "BrushedSteel", "Concrete", "RoofCladding")):
        return "Stadium & ball PBR textures"
    if "JerseyPattern" in p:
        return "Team jersey patterns"
    return "Other"

# ---------- counts ----------
def counts():
    c = {}
    c["total_entries"] = len(CANON)
    c["unique_hex"] = len(set(e["hex"] for e in CANON))
    c["by_category"] = OrderedDict(Counter(e["category"] for e in CANON).most_common())
    c["by_section"] = OrderedDict((k, Counter(e["section"] for e in CANON)[k]) for k in
        ["1. Ground Palette", "2. Pitch Palette", "3. Player Palette", "4. Equipment Palette", "5. Stadium Palette", "6. UI Palette", "7. Environment Palette", "8. Effects Palette", "Not part of visible palette"])
    c["by_origin"] = OrderedDict(Counter(origin_category(e["origin"]) for e in CANON).most_common())
    c["by_status"] = OrderedDict((k, Counter(e["status"] for e in CANON)[k]) for k in ["Active (main scene)", "Runtime / dynamic", "CricketAnimation asset pack", "Prototype scene", "Superseded / unreferenced", "Editor-only / template", "Non-visual data"])
    c["materials_total"] = len(MATERIALS)
    c["material_color_rows"] = len(MAT_ROWS)
    c["materials_unreferenced"] = sum(1 for m in MATERIALS if not REFS["refs"].get(m["path"]))
    c["textures_total"] = len(TEXTURES)
    c["textures_albedo"] = len(ALBEDO_TEX)
    c["textures_technical"] = len(TECH_TEX)
    c["glb_total"] = len(GLBS)
    c["glb_pack"] = sum(1 for g in GLBS if "CricketAnimation" in g["path"])
    c["glb_root_snapshots"] = sum(1 for g in GLBS if "CricketAnimation" not in g["path"])
    c["cs_literals"] = len(LITERALS)
    c["duplicate_groups"] = len(DUP_GROUPS)
    c["duplicate_entries"] = sum(len(v) for v in DUP_GROUPS.values())
    c["screenshots"] = len(SHOTS)
    c["cs_files_with_colors"] = len(set(x["file"] for x in LITERALS))
    return c

COUNTS = counts()

if __name__ == "__main__":
    print(json.dumps(COUNTS, indent=1))
