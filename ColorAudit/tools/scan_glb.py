import os, json, struct, io, sys
import numpy as np
from PIL import Image
sys.path.insert(0, os.path.dirname(__file__))
from common import *

def read_glb(path):
    with open(path, "rb") as f:
        data = f.read()
    magic, version, length = struct.unpack_from("<4sII", data, 0)
    if magic != b"glTF":
        return None
    off = 12
    jchunk = None
    bchunk = None
    while off < length:
        clen, ctype = struct.unpack_from("<I4s", data, off)
        off += 8
        chunk = data[off:off + clen]
        off += clen
        if ctype == b"JSON":
            jchunk = json.loads(chunk.decode("utf-8"))
        elif ctype[:3] == b"BIN":
            bchunk = chunk
    return jchunk, bchunk

def img_stats(img):
    im = img.convert("RGB")
    arr = np.asarray(im).astype(np.int32)
    h, w, _ = arr.shape
    flat = arr.reshape(-1, 3)
    packed = (flat[:, 0] << 16) | (flat[:, 1] << 8) | flat[:, 2]
    uniq, counts = np.unique(packed, return_counts=True)
    order = np.argsort(-counts)
    top = []
    for idx in order[:6]:
        v = int(uniq[idx]); c = int(counts[idx])
        top.append({"hex": "#%06X" % v, "pct": round(100.0 * c / len(packed), 2)})
    mean = flat.mean(axis=0)
    return {"size": [w, h], "mean_hex": "#%02X%02X%02X" % tuple(int(round(x)) for x in mean), "mean_rgb": [int(round(x)) for x in mean], "unique": int(len(uniq)), "top": top}

os.makedirs(os.path.join(AUDIT, "glb_images"), exist_ok=True)
results = []
all_glbs = sorted(iter_files({".glb"}))
for path in all_glbs:
    rp = rel(path)
    try:
        parsed = read_glb(path)
    except Exception as e:
        results.append({"path": rp, "error": str(e)})
        print("ERR", rp, e)
        continue
    if parsed is None:
        continue
    j, b = parsed
    info = {"path": rp, "size_bytes": os.path.getsize(path), "asset": j.get("asset", {}), "materials": [], "images": [], "nodes": len(j.get("nodes", [])), "meshes": len(j.get("meshes", [])), "textures": len(j.get("textures", [])), "has_vertex_color": False, "animations": len(j.get("animations", [])), "skins": len(j.get("skins", []))}
    for m in j.get("meshes", []):
        for p in m.get("primitives", []):
            if "COLOR_0" in p.get("attributes", {}):
                info["has_vertex_color"] = True
    for mat in j.get("materials", []):
        pbr = mat.get("pbrMetallicRoughness", {})
        bc = pbr.get("baseColorFactor", [1, 1, 1, 1])
        em = mat.get("emissiveFactor", [0, 0, 0])
        mi = {
            "name": mat.get("name", ""),
            "baseColorFactor": bc,
            "baseColorHex": floats_to_hex(*bc[:3]),
            "baseColorAlpha": bc[3] if len(bc) > 3 else 1.0,
            "metallicFactor": pbr.get("metallicFactor", 1.0),
            "roughnessFactor": pbr.get("roughnessFactor", 1.0),
            "emissiveFactor": em,
            "emissiveHex": floats_to_hex(*em) if any(em) else "#000000",
            "baseColorTexture": pbr.get("baseColorTexture"),
            "alphaMode": mat.get("alphaMode", "OPAQUE"),
            "doubleSided": mat.get("doubleSided", False),
        }
        info["materials"].append(mi)
    # images
    for i, im in enumerate(j.get("images", [])):
        rec = {"index": i, "name": im.get("name", ""), "mimeType": im.get("mimeType", ""), "uri": im.get("uri", "")}
        if "bufferView" in im and b is not None:
            bv = j["bufferViews"][im["bufferView"]]
            start = bv.get("byteOffset", 0)
            raw = b[start:start + bv["byteLength"]]
            try:
                img = Image.open(io.BytesIO(raw))
                rec.update(img_stats(img))
                rec["bytes"] = len(raw)
                ext = "png" if "png" in (im.get("mimeType") or "png") else "jpg"
                safe = re.sub(r"[^A-Za-z0-9_.-]+", "_", rp.replace("Assets/", "").replace("/", "__"))
                out = os.path.join(AUDIT, "glb_images", f"{safe}__img{i}.{ext}")
                with open(out, "wb") as f:
                    f.write(raw)
                rec["extracted"] = out
            except Exception as e:
                rec["error"] = str(e)
        elif "uri" in im and im["uri"].startswith("data:"):
            rec["embedded_data_uri"] = True
            try:
                import base64
                raw = base64.b64decode(im["uri"].split(",", 1)[1])
                img = Image.open(io.BytesIO(raw))
                rec.update(img_stats(img))
            except Exception as e:
                rec["error"] = str(e)
        info["images"].append(rec)
    results.append(info)
    print(rp, "mats", len(info["materials"]), "imgs", len(info["images"]), "meshes", info["meshes"], "nodes", info["nodes"], "vc", info["has_vertex_color"])

with open(os.path.join(DATA, "glbs.json"), "w", encoding="utf-8") as f:
    json.dump(results, f, indent=1)
print("done", len(results))
