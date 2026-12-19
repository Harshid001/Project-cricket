import os, sys, json, csv, shutil
sys.path.insert(0, os.path.dirname(__file__))
from gen_common import *

def csv_write(path, headers, rows):
    os.makedirs(os.path.dirname(path), exist_ok=True)
    with open(path, "w", encoding="utf-8-sig", newline="") as f:
        w = csv.writer(f)
        w.writerow(headers)
        for r in rows:
            w.writerow(r)

def export_all():
    # 1. canonical inventory CSV + JSON
    headers = ["id", "category", "visual_section", "subcategory", "color_name", "hex", "r", "g", "b", "alpha", "rgba_floats", "hsl", "role", "origin", "status", "hdr", "source_file", "source_location", "component", "usage", "notes", "also_sources", "same_hex_in_canonical_rows"]
    rows = []
    for e in CANON:
        rows.append([e["id"], e["category"], e["section"], e["subcategory"], e["name"], e["hex"], e["rgb"][0], e["rgb"][1], e["rgb"][2], e["alpha"],
                     " ".join(f"{x:g}" for x in e["raw_floats"]), "/".join(str(x) for x in e["hsl"]), e["role"], e["origin"], e["status"], "yes" if e["hdr"] else "no",
                     e["source_file"], e["source_location"], e["component"], e["usage"], e["notes"], "; ".join(e["also_sources"]), len(by_hex[e["hex"]])])
    csv_write(os.path.join(DATA_OUT, "color_inventory.csv"), headers, rows)
    write(os.path.join(DATA_OUT, "color_inventory.json"), json.dumps(CANON, indent=1, ensure_ascii=False))

    # 2. materials registry
    mheaders = ["material_path", "material", "shader", "property", "hex", "r", "g", "b", "alpha", "rgba_floats", "hdr", "referenced_by_yaml", "textures", "keywords"]
    mrows = []
    for r in MAT_ROWS:
        rgba = r["rgba"]
        mrows.append([r["material_path"], r["material"], r["shader"], r["property"], r["hex"], int(round(rgba[0] * 255)), int(round(rgba[1] * 255)), int(round(rgba[2] * 255)), rgba[3],
                      " ".join(f"{x:g}" for x in rgba), "yes" if r["hdr"] else "no", r["referenced_by_yaml"], r["textures"], r["keywords"]])
    csv_write(os.path.join(DATA_OUT, "materials_registry.csv"), mheaders, mrows)
    write(os.path.join(RAW_OUT, "materials.json"), json.dumps(MATERIALS, indent=1, ensure_ascii=False))

    # 3. textures sampled
    write(os.path.join(DATA_OUT, "textures_sampled.json"), json.dumps(TEXTURES, indent=1, ensure_ascii=False))
    csv_write(os.path.join(DATA_OUT, "textures_sampled.csv"),
              ["path", "width", "height", "mode", "kind", "sRGBTexture", "textureType", "mean_hex", "mean_r", "mean_g", "mean_b", "unique_colors", "luma_mean", "dominant_clusters_json", "top_exact_json"],
              [[t["path"], t["size"][0], t["size"][1], t["mode"], t["kind"], t["importer"]["sRGBTexture"], t["importer"]["textureType"], t["stats"]["mean_hex"], t["stats"]["mean_rgb"][0], t["stats"]["mean_rgb"][1], t["stats"]["mean_rgb"][2],
                t["stats"]["unique_colors"], t["stats"]["luma_mean"], json.dumps(t["dominant_clusters"]), json.dumps(t["top_exact"])] for t in TEXTURES])
    crows = []
    for t in TEXTURES:
        for i, c in enumerate(t["dominant_clusters"]):
            crows.append([t["path"], "cluster_" + str(i + 1), c["hex"], c["rgb"][0], c["rgb"][1], c["rgb"][2], c["pct"], c["count"], "technical" if texture_kind(t) != "albedo" else "albedo"])
        for i, c in enumerate(t["top_exact"]):
            crows.append([t["path"], "exact_" + str(i + 1), c["hex"], c["rgb"][0], c["rgb"][1], c["rgb"][2], c["pct"], c["count"], "technical" if texture_kind(t) != "albedo" else "albedo"])
    csv_write(os.path.join(DATA_OUT, "texture_clusters.csv"), ["texture_path", "rank_kind", "hex", "r", "g", "b", "pct", "pixel_count", "palette_class"], crows)

    # 4. glb registry
    grows = []
    irows = []
    for g in GLBS:
        if "error" in g:
            continue
        kind = "asset_pack" if "CricketAnimation" in g["path"] else "root_snapshot_or_stub"
        for m in g["materials"]:
            bc = m["baseColorFactor"]
            grows.append([g["path"], kind, m["name"], " ".join(f"{x:g}" for x in bc), m["baseColorHex"], m["baseColorAlpha"], m["metallicFactor"], m["roughnessFactor"], " ".join(f"{x:g}" for x in m["emissiveFactor"]), m["emissiveHex"], m["alphaMode"], m["doubleSided"]])
        for im in g["images"]:
            irows.append([g["path"], im.get("index"), im.get("name", ""), im.get("mimeType", ""), (im.get("size") or ["", ""])[0], (im.get("size") or ["", ""])[1], im.get("mean_hex", ""), " ".join(str(x) for x in im.get("mean_rgb", [])), im.get("unique", ""), json.dumps(im.get("top", []))])
    csv_write(os.path.join(DATA_OUT, "glb_materials.csv"), ["glb_path", "kind", "material_name", "baseColorFactor_rgba", "raw_hex_x255", "alpha", "metallic", "roughness", "emissiveFactor", "emissiveHex", "alphaMode", "doubleSided"], grows)
    csv_write(os.path.join(DATA_OUT, "glb_images.csv"), ["glb_path", "image_index", "name", "mimeType", "width", "height", "mean_hex", "mean_rgb", "unique_colors", "top_exact_json"], irows)
    write(os.path.join(RAW_OUT, "glbs.json"), json.dumps(GLBS, indent=1, ensure_ascii=False))

    # 5. weather presets
    wrows = []
    for p in PRESET_ORDER:
        for f, lbl, usage in PRESET_FIELD_META:
            r, g, b, a = PRESETS[p]["colors"][f]
            wrows.append([p, PRESET_ORDER.index(p), f, lbl, floats_to_hex(r, g, b), floats_to_rgb255(r, g, b)[0], floats_to_rgb255(r, g, b)[1], floats_to_rgb255(r, g, b)[2], a, " ".join(str(x) for x in PRESETS[p]["colors"][f]), PRESETS[p]["lines"][f]])
    csv_write(os.path.join(DATA_OUT, "weather_presets.csv"), ["preset", "enum", "field", "label", "hex", "r", "g", "b", "alpha", "rgba", "source_line"], wrows)
    srows = []
    for p in PRESET_ORDER:
        for k, v in PRESETS[p]["scalars"].items():
            srows.append([p, k, v, PRESETS[p]["scalar_lines"].get(k, "")])
        srows.append([p, "postExposure", PRESET_POST_EXPOSURE[p], 387 + 0])
        srows.append([p, "sunEuler", str(PRESET_SUN_EULER[p]), ""])
    csv_write(os.path.join(DATA_OUT, "weather_scalars.csv"), ["preset", "parameter", "value", "source_line"], srows)

    # 6. duplicates
    drows = []
    for h, es in DUP_SORTED:
        for e in es:
            drows.append([h, len(es), e["id"], e["category"], e["name"], e["source_file"], e["status"]])
    csv_write(os.path.join(DATA_OUT, "duplicate_hex_index.csv"), ["hex", "canonical_row_count", "entry_id", "category", "entry_name", "source_file", "status"], drows)
    lrows = []
    for h, xs in sorted(lit_by_hex.items()):
        if len(set(x["file"] for x in xs)) > 1:
            for x in xs:
                lrows.append([h, len(set(y["file"] for y in xs)), x["file"], x["line"], x["kind"], x["statement"]])
    csv_write(os.path.join(DATA_OUT, "duplicate_literals_csharp.csv"), ["hex", "distinct_files", "file", "line", "kind", "statement"], lrows)

    # 7. screenshots
    csv_write(os.path.join(DATA_OUT, "screenshots_sampled.csv"), ["path", "width", "height", "mean_hex", "dominant_clusters_json", "top_exact_json"],
              [[s["path"], s["size"][0], s["size"][1], s["mean_hex"], json.dumps(s["clusters"]), json.dumps(s["top_exact"])] for s in SHOTS])
    write(os.path.join(DATA_OUT, "screenshots_sampled.json"), json.dumps(SHOTS, indent=1))

    # 8. fbX embedded
    csv_write(os.path.join(DATA_OUT, "fbx_embedded_textures.csv"), ["fbx", "chunk_index", "width", "height", "mode", "bytes", "mean_hex", "mean_r", "mean_g", "mean_b", "duplicate_of_earlier"],
              [[r["fbx"], r["index"], r["size"][0], r["size"][1], r["mode"], r["bytes"], r["mean_hex"], r["mean_rgb"][0], r["mean_rgb"][1], r["mean_rgb"][2], r.get("duplicate_of_earlier", False)] for r in FBXEMB])

    # 9. raw registries
    write(os.path.join(RAW_OUT, "cs_literals.json"), json.dumps(LITERALS, indent=1, ensure_ascii=False))
    csv_write(os.path.join(DATA_OUT, "cs_literals.csv"), ["file", "line", "kind", "hex", "r", "g", "b", "alpha", "hdr", "source_text", "statement"],
              [[x["file"], x["line"], x["kind"], x["hex"], floats_to_rgb255(x["rgba"][0], x["rgba"][1], x["rgba"][2])[0] if x["rgba"] else "", floats_to_rgb255(x["rgba"][0], x["rgba"][1], x["rgba"][2])[1] if x["rgba"] else "", floats_to_rgb255(x["rgba"][0], x["rgba"][1], x["rgba"][2])[2] if x["rgba"] else "", x["rgba"][3] if x["rgba"] else "", x["hdr"], x["text"], x["statement"]] for x in LITERALS])
    write(os.path.join(RAW_OUT, "screenshots.json"), json.dumps(SHOTS, indent=1))
    # yaml colors flattened
    yrows = []
    for y in YAML:
        for c in y["colors"]:
            yrows.append([y["path"], y["kind"], c["owner_type"], c["owner"], c["field"], c["hex"], " ".join(f"{x:g}" for x in c["rgba"]), "yes" if c["hdr"] else "no"])
    csv_write(os.path.join(DATA_OUT, "yaml_serialized_colors.csv"), ["asset", "asset_kind", "owner_type", "owner", "field", "hex", "rgba", "hdr"], yrows)
    # refs
    rrows = []
    for target, refs in sorted(REFS["refs"].items()):
        rrows.append([target, "yaml", "; ".join(refs)])
    for target, refs in sorted(REFS["script_refs"].items()):
        rrows.append([target, "script", "; ".join(refs)])
    csv_write(os.path.join(DATA_OUT, "asset_references.csv"), ["asset_path", "reference_kind", "referenced_by"], rrows)
    write(os.path.join(RAW_OUT, "refs.json"), json.dumps(REFS, indent=0))

    # 10. counts
    write(os.path.join(DATA_OUT, "counts.json"), json.dumps(COUNTS, indent=1))
    print("exports done")

if __name__ == "__main__":
    export_all()
