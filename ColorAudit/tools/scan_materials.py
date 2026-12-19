import os, re, json, sys
sys.path.insert(0, os.path.dirname(__file__))
from common import *

gmap = load_guids()

# built-in URP / engine shader guids likely used in materials
URP_LIT = "933532a4fcc9baf4fa0491de14d08ed7"

out = []
for path in sorted(iter_files({".mat"})):
    with open(path, "r", encoding="utf-8", errors="ignore") as f:
        text = f.read()
    docs = split_unity_docs(path)
    mat_body = None
    for cid, fid, body in docs:
        if cid == "21":
            mat_body = body
            break
    if mat_body is None:
        continue
    def grab(pattern, default=""):
        m = re.search(pattern, mat_body, flags=re.M)
        return m.group(1).strip() if m else default
    name = grab(r"^\s*m_Name:\s*(.*)$")
    shader_guid = grab(r"m_Shader:\s*\{fileID:\s*\d+,\s*guid:\s*([0-9a-f]+)")
    shader_file = gmap.get(shader_guid, "")
    # properties
    colors = {}
    floats = {}
    texs = {}
    floats_block = re.search(r"m_Floats:\s*\n((?:\s*-\s*.*\n)*)", mat_body)
    if floats_block:
        for m in re.finditer(r"-\s*(\w+):\s*([-0-9.eE]+)", floats_block.group(1)):
            floats[m.group(1)] = float(m.group(2))
    colors_block = re.search(r"m_Colors:\s*\n((?:\s*-\s*.*\n)*)", mat_body)
    if colors_block:
        for m in re.finditer(r"-\s*(\w+):\s*(\{[^}]*\})", colors_block.group(1)):
            c = COLOR_RE.search(m.group(2))
            if c:
                r, g, b = float(c.group(1)), float(c.group(2)), float(c.group(3))
                a = float(c.group(4)) if c.group(4) is not None else 1.0
                colors[m.group(1)] = {"rgba": [r, g, b, a], "hex": floats_to_hex(r, g, b), "hdr": is_hdr(r, g, b)}
    tex_block = re.search(r"m_TexEnvs:\s*\n((?:\s*(?:-\s*\w+:|-|m_|\s+).*\n)*?)\s*m_Ints:", mat_body)
    if tex_block:
        block = tex_block.group(1)
        for m in re.finditer(r"-\s*(\w+):\s*\n\s+m_Texture:\s*\{fileID:\s*(-?\d+)(?:,\s*guid:\s*([0-9a-f]+))?", block):
            texs[m.group(1)] = {"fileID": m.group(2), "guid": m.group(3) or "", "asset": gmap.get(m.group(3) or "", "")}
    keywords = re.findall(r"^\s*-\s*(\w+)\s*$", (re.search(r"m_ValidKeywords:\s*\n((?:\s*-\s*.*\n)*)", mat_body) or [None, ""])[1] if re.search(r"m_ValidKeywords:\s*\n((?:\s*-\s*.*\n)*)", mat_body) else "")
    out.append({
        "path": rel(path), "name": name, "shader_guid": shader_guid,
        "shader": ("URP/Lit" if shader_guid == URP_LIT else shader_file),
        "colors": colors, "floats": {k: floats[k] for k in floats if k in ("_Metallic", "_Smoothness", "_BumpScale", "_Glossiness", "_Surface", "_WorkflowMode", "_Cull", "_DayEmission", "_NightEmission", "_EmissionScale", "_BumpScale", "_Cutoff") or "Emission" in k or "Strength" in k or "Contrast" in k},
        "textures": {k: v["asset"] or v["guid"] for k, v in texs.items() if v["fileID"] != "0"},
        "keywords": keywords,
    })

with open(os.path.join(DATA, "materials.json"), "w", encoding="utf-8") as f:
    json.dump(out, f, indent=1)
print("materials:", len(out))
from collections import Counter
print(Counter(m["shader"].split("/")[-1] for m in out))
