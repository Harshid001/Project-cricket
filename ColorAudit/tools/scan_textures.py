import os, re, sys, json, time
import numpy as np
from PIL import Image
sys.path.insert(0, os.path.dirname(__file__))
from common import *

Image.MAX_IMAGE_PIXELS = None

def analyze_array(arr):
    """arr: HxWx3 uint8"""
    h, w, _ = arr.shape
    n = h * w
    flat = arr.reshape(-1, 3).astype(np.int32)
    packed = (flat[:, 0] << 16) | (flat[:, 1] << 8) | flat[:, 2]
    uniq, counts = np.unique(packed, return_counts=True)
    order = np.argsort(-counts)
    top_exact = []
    for idx in order[:8]:
        v = int(uniq[idx]); c = int(counts[idx])
        top_exact.append({"hex": "#%06X" % v, "rgb": [(v >> 16) & 255, (v >> 8) & 255, v & 255], "count": c, "pct": round(100.0 * c / n, 3)})
    # 4-bit quantized clusters (mean actual RGB per bucket)
    q = (flat >> 4)
    qkey = (q[:, 0] << 8) | (q[:, 1] << 4) | q[:, 2]
    # use bincount on 4096 bins
    bc = np.bincount(qkey, minlength=4096)
    qorder = np.argsort(-bc)[:10]
    clusters = []
    for qk in qorder:
        if bc[qk] == 0:
            continue
        mask = qkey == qk
        mean = flat[mask].mean(axis=0)
        r, g, b = [int(round(x)) for x in mean]
        c = int(bc[qk])
        clusters.append({"hex": "#%02X%02X%02X" % (r, g, b), "rgb": [r, g, b], "count": c, "pct": round(100.0 * c / n, 3)})
    mean = flat.mean(axis=0)
    # luminance stats (Rec.709 on sRGB bytes)
    lum = 0.2126 * flat[:, 0] + 0.7152 * flat[:, 1] + 0.0722 * flat[:, 2]
    stats = {
        "unique_colors": int(len(uniq)),
        "mean_rgb": [int(round(x)) for x in mean],
        "mean_hex": "#%02X%02X%02X" % tuple(int(round(x)) for x in mean),
        "min_rgb": [int(x) for x in flat.min(axis=0)],
        "max_rgb": [int(x) for x in flat.max(axis=0)],
        "luma_mean": round(float(lum.mean()), 1),
        "luma_p05": round(float(np.percentile(lum, 5)), 1),
        "luma_p95": round(float(np.percentile(lum, 95)), 1),
    }
    return top_exact, clusters, stats

results = []
t0 = time.time()
for path in sorted(iter_files({".png", ".jpg", ".jpeg"})):
    rp = rel(path)
    if rp.startswith("Assets/Screenshots/") or rp.startswith("Assets/TutorialInfo/"):
        continue
    meta = path + ".meta"
    meta_txt = ""
    if os.path.exists(meta):
        with open(meta, "r", encoding="utf-8", errors="ignore") as f:
            meta_txt = f.read()
    def mgrab(pat, default=""):
        m = re.search(pat, meta_txt, flags=re.M)
        return m.group(1).strip() if m else default
    srgb = mgrab(r"^\s*sRGBTexture:\s*(\d+)")
    ttype = mgrab(r"^\s*textureType:\s*(\d+)")
    comp = mgrab(r"^\s*textureCompression:\s*(\d+)")
    maxsize = mgrab(r"^\s*maxTextureSize:\s*(\d+)", "0")
    im = Image.open(path)
    mode = im.mode
    size = im.size
    if mode in ("RGBA", "LA", "P"):
        im2 = im.convert("RGBA")
        a = np.asarray(im2)
        alpha = a[:, :, 3]
        alpha_info = {"alpha_min": int(alpha.min()), "alpha_max": int(alpha.max()), "pct_transparent": round(float((alpha < 250).mean() * 100), 2)}
        arr = a[:, :, :3]
    elif mode == "L":
        im2 = im.convert("RGB")
        arr = np.asarray(im2)
        alpha_info = None
    else:
        arr = np.asarray(im.convert("RGB"))
        alpha_info = None
    top_exact, clusters, stats = analyze_array(arr)
    kind = "albedo"
    low = rp.lower()
    if "normal" in low or ttype == "1":
        kind = "normal-map (technical)"
    elif "mask" in low:
        kind = "mask/lookup-map (technical)"
    results.append({
        "path": rp, "size": [size[0], size[1]], "mode": mode, "kind": kind,
        "importer": {"sRGBTexture": srgb, "textureType": ttype, "textureCompression": comp, "maxTextureSize": maxsize},
        "alpha": alpha_info, "top_exact": top_exact, "dominant_clusters": clusters, "stats": stats,
    })
    print("png", rp, size, mode, round(time.time() - t0, 1), flush=True)

# Asset-embedded Texture2D (RGBA32 YAML)
for asset in json.load(open(os.path.join(AUDIT, "tex_assets.json"), encoding="utf-8")):
    path = os.path.join(ROOT, asset["path"])
    if asset["m_TextureFormat"] != "4":
        print("skip fmt", asset["path"], asset["m_TextureFormat"])
        continue
    w, h = int(asset["m_Width"]), int(asset["m_Height"])
    with open(path, "r", encoding="utf-8", errors="ignore") as f:
        txt = f.read()
    m = re.search(r"_typelessdata:\s*([0-9a-fA-F]+)", txt)
    if not m:
        continue
    raw = bytes.fromhex(m.group(1))
    need = w * h * 4
    if len(raw) < need:
        print("short data", asset["path"], len(raw), need)
        continue
    arr = np.frombuffer(raw[:need], dtype=np.uint8).reshape(h, w, 4)
    # Unity Texture2D raw RGBA is stored bottom-up, irrelevant for stats
    rgb = arr[:, :, :3].copy()
    top_exact, clusters, stats = analyze_array(rgb)
    low = asset["m_Name"].lower()
    kind = "normal-map (technical)" if "normal" in low else "albedo"
    results.append({
        "path": asset["path"], "size": [w, h], "mode": "RGBA32(asset)", "kind": kind,
        "importer": {"sRGBTexture": "1" if asset["m_ColorSpace"] == "1" else "0", "textureType": "0", "textureCompression": "n/a", "maxTextureSize": "n/a"},
        "alpha": {"alpha_min": int(arr[:, :, 3].min()), "alpha_max": int(arr[:, :, 3].max()), "pct_transparent": round(float((arr[:, :, 3] < 250).mean() * 100), 2)},
        "top_exact": top_exact, "dominant_clusters": clusters, "stats": stats,
    })
    print("asset-tex", asset["path"], w, h, round(time.time() - t0, 1), flush=True)

with open(os.path.join(DATA, "textures.json"), "w", encoding="utf-8") as f:
    json.dump(results, f, indent=1)
print("total textures:", len(results), "elapsed", round(time.time() - t0, 1))
