import json, os, sys
sys.path.insert(0, os.path.dirname(__file__))
from common import *

ms = json.load(open(os.path.join(DATA, 'materials.json'), encoding='utf-8'))
out = []
for m in ms:
    parts = []
    for k, v in m['colors'].items():
        rgba = v['rgba']
        if k in ('_EmissionColor', '_SpecColor') and all(x == 0 for x in rgba[:3]):
            continue
        if v['hdr']:
            parts.append(f"{k}={v['hex']}(HDR {tuple(round(x,3) for x in rgba)})")
        else:
            parts.append(f"{k}={v['hex']} a={round(rgba[3],3)}")
    out.append(f"{m['path'].replace('Assets/','')} :: {m['name']} :: {m['shader'].split('/')[-1]} :: " + ' | '.join(parts))
with open(os.path.join(AUDIT, 'materials_summary.txt'), 'w', encoding='utf-8') as f:
    f.write('\n'.join(out))
print(len(out))
