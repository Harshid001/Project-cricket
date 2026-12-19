import os, re, json, sys
from collections import defaultdict
sys.path.insert(0, os.path.dirname(__file__))
from common import *

gmap = load_guids()
rev = defaultdict(list)
for g, p in gmap.items():
    rev[p].append(g)

refs = defaultdict(set)  # asset path -> set of referencing files (excluding its own .meta)
# scan all YAML assets (scenes, prefabs, assets, mats) for guid references
yaml_exts = {".unity", ".prefab", ".asset", ".mat", ".controller", ".mask", ".physicsMaterial"}
for path in iter_files(yaml_exts):
    rp = rel(path)
    try:
        if os.path.getsize(path) > 40_000_000:
            continue
        with open(path, "r", encoding="utf-8", errors="ignore") as f:
            txt = f.read()
    except Exception:
        continue
    if not txt.startswith("%YAML") and not txt.startswith("%TAG"):
        # binary asset (FBX, PNG etc.) skip
        continue
    guids = set(re.findall(r"guid: ([0-9a-f]{32})", txt))
    for g in guids:
        target = gmap.get(g)
        if target and target != rp:
            refs[target].add(rp)
    # eager self refs not counted

# scan C# scripts for asset path string references and guids
cs_texts = {}
for path in iter_files({".cs"}):
    rp = rel(path)
    with open(path, "r", encoding="utf-8", errors="ignore") as f:
        cs_texts[rp] = f.read()

asset_files = []
for ext in (".mat", ".asset", ".png", ".glb", ".prefab", ".unity", ".shader", ".fbx"):
    for p in iter_files({ext}):
        asset_files.append(rel(p))

script_refs = defaultdict(set)
for rp, txt in cs_texts.items():
    for target in asset_files:
        if target.endswith((".mat", ".asset", ".png", ".prefab", ".unity")):
            base = os.path.basename(target)
            if base in txt and len(base) > 5:
                # check folder context to reduce false positives
                if base in ("Grass.mat", "Pitch.mat", "Grass.asset", "Pitch.asset", "BatWood.mat", "Wood.mat", "Crease.mat", "Concrete.mat", "Metal.mat", "Lamp.mat", "Boards.mat", "BoundaryRope.mat", "Sightscreen.mat", "Bounce.asset"):
                    script_refs[target].add(rp + " (filename only)")
                    continue
                script_refs[target].add(rp)

out = {"refs": {k: sorted(v) for k, v in refs.items()}, "script_refs": {k: sorted(v) for k, v in script_refs.items()}}
with open(os.path.join(DATA, "refs.json"), "w", encoding="utf-8") as f:
    json.dump(out, f, indent=1)

# materials not referenced by any YAML
mats = [rel(p) for p in iter_files({".mat"})]
unref = [m for m in sorted(mats) if m not in refs]
print("materials total", len(mats), "unreferenced by any YAML:", len(unref))
for m in unref:
    print("  UNREF", m, "| script mentions:", len(script_refs.get(m, [])))
