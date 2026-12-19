import json, os, sys
sys.path.insert(0, os.path.dirname(__file__))
from common import *

glbs = json.load(open(os.path.join(DATA, 'glbs.json'), encoding='utf-8'))
out = []
for g in glbs:
    out.append(f"### {g['path']}  ({g['size_bytes']}B, meshes={g['meshes']}, nodes={g['nodes']}, vc={g['has_vertex_color']}, anims={g.get('animations')})")
    seen = {}
    for m in g['materials']:
        key = (m['name'], m['baseColorHex'], round(m['baseColorAlpha'], 3), m['metallicFactor'], m['roughnessFactor'], m['emissiveHex'])
        seen[key] = seen.get(key, 0) + 1
    for k, c in seen.items():
        out.append(f"  mat x{c}: {k[0]} | base={k[1]} a={k[2]} metal={k[3]} rough={k[4]} emis={k[5]}")
    for im in g['images']:
        if 'top' in im:
            out.append(f"  img[{im['index']}] {im['name']} {im.get('size')} mean={im.get('mean_hex')} top=" + ", ".join(f"{t['hex']} {t['pct']}%" for t in im['top'][:4]))
        else:
            out.append(f"  img[{im['index']}] {im['name']} ERR {im.get('error')}")
with open(os.path.join(AUDIT, 'glbs_summary.txt'), 'w', encoding='utf-8') as f:
    f.write('\n'.join(out))
print(len(out))
