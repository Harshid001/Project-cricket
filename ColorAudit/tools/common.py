import os, re, json, math, sys

ROOT = r"D:\NewVolumeE\Cricket game Project\Cricket"
AUDIT = r"C:\Users\apela\AppData\Local\Temp\opencode\cricket_audit"
DATA = os.path.join(AUDIT, "data")
os.makedirs(DATA, exist_ok=True)

def rel(path):
    return os.path.relpath(path, ROOT).replace("\\", "/")

def load_guids():
    """Map guid -> asset path (relative, forward slashes) from all .meta files under Assets."""
    cache = os.path.join(DATA, "guid_map.json")
    if os.path.exists(cache):
        with open(cache, "r", encoding="utf-8") as f:
            return json.load(f)
    gmap = {}
    for base, dirs, files in os.walk(os.path.join(ROOT, "Assets")):
        for fn in files:
            if not fn.endswith(".meta"):
                continue
            p = os.path.join(base, fn)
            try:
                with open(p, "r", encoding="utf-8", errors="ignore") as f:
                    for line in f:
                        if line.startswith("guid:"):
                            g = line.split(":", 1)[1].strip()
                            gmap[g] = rel(p[:-5])
                            break
            except Exception:
                pass
    with open(cache, "w", encoding="utf-8") as f:
        json.dump(gmap, f, indent=0)
    return gmap

def parse_color_float(v):
    try:
        return float(v)
    except Exception:
        return None

COLOR_RE = re.compile(r"\{\s*r:\s*([-0-9.eE]+),\s*g:\s*([-0-9.eE]+),\s*b:\s*([-0-9.eE]+)(?:,\s*a:\s*([-0-9.eE]+))?\s*\}")

def clamp01(x):
    return max(0.0, min(1.0, x))

def _to255(x, clamp=True):
    # round half up, the convention used by common HEX/RGB converters
    if clamp:
        x = clamp01(x)
    return int(math.floor(x * 255.0 + 0.5))

def floats_to_hex(r, g, b, a=None, clamp=True):
    if clamp:
        r, g, b = clamp01(r), clamp01(g), clamp01(b)
    R, G, B = _to255(r, False), _to255(g, False), _to255(b, False)
    R, G, B = max(0, min(255, R)), max(0, min(255, G)), max(0, min(255, B))
    return "#%02X%02X%02X" % (R, G, B)

def floats_to_rgb255(r, g, b, clamp=True):
    if clamp:
        r, g, b = clamp01(r), clamp01(g), clamp01(b)
    R, G, B = _to255(r, False), _to255(g, False), _to255(b, False)
    return [max(0, min(255, R)), max(0, min(255, G)), max(0, min(255, B))]

def is_hdr(r, g, b):
    return r > 1.0001 or g > 1.0001 or b > 1.0001 or r < -0.0001 or g < -0.0001 or b < -0.0001

def rgb_to_hsl(r, g, b):
    # r,g,b in 0..1
    mx, mn = max(r, g, b), min(r, g, b)
    l = (mx + mn) / 2
    if mx == mn:
        h = s = 0.0
    else:
        d = mx - mn
        s = d / (2 - mx - mn) if l > 0.5 else d / (mx + mn)
        if mx == r:
            h = (g - b) / d + (6 if g < b else 0)
        elif mx == g:
            h = (b - r) / d + 2
        else:
            h = (r - g) / d + 4
        h /= 6
    return round(h * 360, 1), round(s * 100, 1), round(l * 100, 1)

def split_unity_docs(path):
    """Split a Unity YAML file into list of (class_id, file_id, body_text)."""
    docs = []
    with open(path, "r", encoding="utf-8", errors="ignore") as f:
        text = f.read()
    parts = re.split(r"^--- !u!(\d+) &(-?\d+)(?:\s+stripped)?\s*$", text, flags=re.M)
    # parts[0] header, then triples
    for i in range(1, len(parts), 3):
        cid = parts[i]
        fid = parts[i + 1]
        body = parts[i + 2] if i + 2 < len(parts) else ""
        docs.append((cid, fid, body))
    return docs

def iter_files(exts, under="Assets"):
    base = os.path.join(ROOT, under)
    for d, _, fs in os.walk(base):
        for fn in fs:
            if os.path.splitext(fn)[1].lower() in exts:
                yield os.path.join(d, fn)
