import json, os, sys
sys.path.insert(0, os.path.dirname(__file__))
from common import *

ys = json.load(open(os.path.join(DATA, 'yaml_scan.json'), encoding='utf-8'))
out = []
for y in ys:
    if y['kind'] == 'unity':
        continue
    has_interesting = bool(y['colors']) or bool(y['monobehaviours']) or bool(y['materials_used'])
    if not has_interesting:
        continue
    out.append("=" * 90)
    out.append(f"{y['kind'].upper()} {y['path']}")
    if y.get('render_settings'):
        for k, v in y['render_settings'].items():
            if v is not None:
                cm = COLOR_RE.search(v)
                ex = ""
                if cm:
                    ex = " -> " + floats_to_hex(float(cm.group(1)), float(cm.group(2)), float(cm.group(3)))
                out.append(f"  RS {k}: {v}{ex}")
    for l in y['lights']:
        out.append(f"  LIGHT {l['name']} type={l.get('m_Type')} color={l.get('color_hex')} intensity={l.get('m_Intensity')} enabled={l.get('m_Enabled')}")
    for c in y['cameras']:
        out.append(f"  CAM {c['name']} clear={c.get('m_ClearFlags')} bg={c.get('bg_hex')} rgba={c.get('bg_rgba')}")
    for mb in y['monobehaviours']:
        if mb['colors'] or (mb['script'] not in ('Volume.cs', 'AssetVersion(URP)', '') and False):
            extra = {k: v for k, v in mb.items() if k not in ('colors', 'id', 'script_guid', 'script', 'name', 'owner')}
            out.append(f"  MB [{mb['script']}] owner='{mb['owner']}' name='{mb['name']}' extra={extra}")
            for cf in mb['colors']:
                out.append(f"      color {cf['path']} = {cf['hex']} rgba={cf['rgba']}" + (" HDR" if cf['hdr'] else ""))
    for mat, users in sorted(y['materials_used'].items()):
        out.append(f"  MAT {mat} <- {len(users)} renderer(s): {', '.join(users[:10])}{' ...' if len(users) > 10 else ''}")
with open(os.path.join(AUDIT, 'prefabs_assets_report.txt'), 'w', encoding='utf-8') as f:
    f.write('\n'.join(out))
print(len(out))
