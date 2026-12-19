import json, os, sys
sys.path.insert(0, os.path.dirname(__file__))
from common import *

ys = json.load(open(os.path.join(DATA, 'yaml_scan.json'), encoding='utf-8'))
by_path = {y['path']: y for y in ys}

def dump_scene(path, out):
    y = by_path[path]
    out.append("=" * 100)
    out.append("SCENE " + path)
    rs = y['render_settings']
    if rs:
        out.append("-- RenderSettings --")
        for k, v in rs.items():
            cm = COLOR_RE.search(v or "")
            extra = ""
            if cm:
                r, g, b = float(cm.group(1)), float(cm.group(2)), float(cm.group(3)); a = float(cm.group(4) or 1)
                extra = f"   -> {floats_to_hex(r,g,b)} rgba=({r},{g},{b},{a})"
            out.append(f"  {k}: {v}{extra}")
    out.append("-- Lights --")
    for l in y['lights']:
        out.append(f"  {l['name']} | id={l['id']} | type={l.get('m_Type')} color={l.get('color_hex')} rgba={l.get('color_rgba')} intensity={l.get('m_Intensity')} range={l.get('m_Range')} spot={l.get('m_SpotAngle')}/{l.get('m_InnerSpotAngle')} shadows={l.get('m_Shadows')} strength={l.get('m_ShadowStrength')} enabled={l.get('m_Enabled')}" + (" HDR" if l.get('hdr') else ""))
    out.append("-- Cameras --")
    for c in y['cameras']:
        out.append(f"  {c['name']} | clear={c.get('m_ClearFlags')} bg={c.get('m_BackGroundColor')} hex={c.get('bg_hex')} fov={c.get('m_FieldOfView')} depth={c.get('m_Depth')} enabled={c.get('m_Enabled')}")
    out.append("-- MonoBehaviours --")
    for mb in y['monobehaviours']:
        extra = {k: v for k, v in mb.items() if k not in ('colors', 'id', 'script_guid', 'script', 'name', 'owner')}
        out.append(f"  [{mb['script']}] name='{mb['name']}' owner='{mb['owner']}' id={mb['id']} extra={extra}")
        for cf in mb['colors']:
            out.append(f"      color {cf['path']} = {cf['hex']} rgba={cf['rgba']}" + (" HDR" if cf['hdr'] else ""))
    out.append("-- Material references (by renderer count) --")
    for mat, users in sorted(y['materials_used'].items()):
        out.append(f"  {mat} <- {len(users)} renderer(s): {', '.join(users[:8])}{' ...' if len(users) > 8 else ''}")

out = []
for p in ["Assets/CricketArena/Scenes/CricketPrototypeStadium.unity", "Assets/CricketArena/Scenes/Stadium.unity", "Assets/_Cricket/Scenes/CricketPrototype.unity", "Assets/CricketAnimation/Scenes/Cricket_Animation_Demo.unity", "Assets/Scenes/SampleScene.unity"]:
    dump_scene(p, out)
with open(os.path.join(AUDIT, 'scenes_report.txt'), 'w', encoding='utf-8') as f:
    f.write('\n'.join(out))
print(len(out))
