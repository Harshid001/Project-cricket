import os, json, sys, re, math
sys.path.insert(0, os.path.dirname(__file__))
from common import *

# Category constants (task sections A-F)
CAT_GROUND = "A. Cricket Ground"
CAT_EQUIP = "B. Cricket Equipment"
CAT_PLAYER = "C. Player Models"
CAT_STADIUM = "D. Stadium & Environment"
CAT_UI = "E. Game UI"
CAT_FX = "F. Visual Effects"

# Visual palette sections (task section 7)
SEC_GROUND = "1. Ground Palette"
SEC_PITCH = "2. Pitch Palette"
SEC_PLAYER = "3. Player Palette"
SEC_EQUIP = "4. Equipment Palette"
SEC_STADIUM = "5. Stadium Palette"
SEC_UI = "6. UI Palette"
SEC_ENV = "7. Environment Palette"
SEC_FX = "8. Effects Palette"
SEC_NONE = "Not part of visible palette"

ENTRIES = []
_used_ids = set()

def _slug(s):
    s = re.sub(r"[^A-Za-z0-9]+", "-", s).strip("-").lower()
    return s

def _from_float(r, g, b, a=1.0, alpha255=False):
    if alpha255:
        # Color32-like ints 0..255 passed as floats
        rf, gf, bf, af = r / 255.0, g / 255.0, b / 255.0, a / 255.0
    else:
        rf, gf, bf, af = r, g, b, a
    hdr = is_hdr(rf, gf, bf)
    R, G, B = floats_to_rgb255(rf, gf, bf)
    R, G, B = max(0, min(255, R)), max(0, min(255, G)), max(0, min(255, B))
    hexv = "#%02X%02X%02X" % (R, G, B)

    return {
        "hex": hexv, "rgb": [R, G, B], "rgba": [round(rf, 6), round(gf, 6), round(bf, 6), round(af, 6)],
        "raw_floats": [r, g, b, a], "alpha": round(af, 4), "hdr": hdr,
        "hsl": list(rgb_to_hsl(clamp01(rf) if not hdr else rf, clamp01(gf) if not hdr else gf, clamp01(bf) if not hdr else bf)),
    }

def fl(r, g, b, a=1.0):
    return _from_float(r, g, b, a)

def c32(r, g, b, a=255):
    return _from_float(r, g, b, a, alpha255=True)

def hx(h, alpha=None):
    h = h.strip().lstrip("#")
    if len(h) == 8:
        R, G, B, A = int(h[0:2], 16), int(h[2:4], 16), int(h[4:6], 16), int(h[6:8], 16)
        af = A / 255.0
    else:
        R, G, B = int(h[0:2], 16), int(h[2:4], 16), int(h[4:6], 16)
        af = 1.0
    if alpha is not None:
        af = alpha
    return {
        "hex": "#%02X%02X%02X" % (R, G, B), "rgb": [R, G, B], "rgba": [round(R / 255.0, 6), round(G / 255.0, 6), round(B / 255.0, 6), round(af, 6)],
        "raw_floats": [round(R / 255.0, 6), round(G / 255.0, 6), round(B / 255.0, 6), af], "alpha": round(af, 4), "hdr": False,
        "hsl": list(rgb_to_hsl(R / 255.0, G / 255.0, B / 255.0)),
    }

def add(cat, sec, sub, name, val, role, origin, status, src, loc, comp, usage, notes="", also=None):
    """Register one canonical palette entry."""
    base = {"category": cat, "section": sec, "subcategory": sub, "name": name}
    key = _slug("-".join([cat[:1], sec[:2], sub, name]))
    base["id"] = key
    n = 2
    while base["id"] in _used_ids:
        base["id"] = key + "-" + str(n); n += 1
    _used_ids.add(base["id"])
    base.update(val)
    base.update({
        "role": role, "origin": origin, "status": status, "source_file": src, "source_location": loc,
        "component": comp, "usage": usage, "notes": notes, "also_sources": also or [],
    })
    ENTRIES.append(base)
    return base

def tex_val(hexv, alpha=None):
    return hx(hexv, alpha)

# Origin labels
O_CS = "Source-declared (C# literal)"
O_YAML = "Source-declared (serialized scene/prefab/asset)"
O_MAT = "Source-declared (material asset property)"
O_SHADER = "Source-declared (shader property/hardcoded)"
O_TEX = "Texture-sampled (raster pixels)"
O_TEXSEED = "Source-declared (procedural texture seed)"
O_GEN = "Runtime-generated / interpolated"
O_GLTF = "glTF material factor"

# Status labels
S_ACTIVE = "Active (main scene)"
S_RUNTIME = "Runtime / dynamic"
S_SUPERSEDED = "Superseded / unreferenced"
S_PROTO = "Prototype scene"
S_ASSETPACK = "CricketAnimation asset pack"
S_EDITOR = "Editor-only / template"
S_NONVIS = "Non-visual data"
S_GLTF = "glTF asset / snapshot"

ROLES = {"Primary", "Secondary", "Accent", "Background", "Utility"}
