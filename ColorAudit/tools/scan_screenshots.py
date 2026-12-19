import os, sys, json
import numpy as np
from PIL import Image
sys.path.insert(0, os.path.dirname(__file__))
from common import *

def analyze(arr):
    h, w, _ = arr.shape
    flat = arr.reshape(-1, 3).astype(np.int32)
    n = len(flat)
    packed = (flat[:, 0] << 16) | (flat[:, 1] << 8) | flat[:, 2]
    uniq, counts = np.unique(packed, return_counts=True)
    order = np.argsort(-counts)
    top = []
    for idx in order[:5]:
        v = int(uniq[idx]); c = int(counts[idx])
        top.append({"hex": "#%06X" % v, "pct": round(100.0 * c / n, 2)})
    q = flat >> 4
    qkey = (q[:, 0] << 8) | (q[:, 1] << 4) | q[:, 2]
    bc = np.bincount(qkey, minlength=4096)
    clusters = []
    for qk in np.argsort(-bc)[:10]:
        if bc[qk] == 0: continue
        mean = flat[qkey == qk].mean(axis=0)
        r, g, b = [int(round(x)) for x in mean]
        clusters.append({"hex": "#%02X%02X%02X" % (r, g, b), "pct": round(100.0 * int(bc[qk]) / n, 2)})
    mean = flat.mean(axis=0)
    return {"size": [w, h], "mean_hex": "#%02X%02X%02X" % tuple(int(round(x)) for x in mean), "top_exact": top, "clusters": clusters}

res = []
for p in sorted(iter_files({".png"})):
    rp = rel(p)
    if not rp.startswith("Assets/Screenshots/"):
        continue
    im = Image.open(p).convert("RGB")
    arr = np.asarray(im)
    a = analyze(arr)
    a["path"] = rp
    res.append(a)
    print(rp, a["size"], a["mean_hex"], [c["hex"] + " " + str(c["pct"]) + "%" for c in a["clusters"][:6]])
with open(os.path.join(DATA, "screenshots.json"), "w") as f:
    json.dump(res, f, indent=1)
