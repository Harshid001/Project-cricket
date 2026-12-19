import json, os, sys
sys.path.insert(0, os.path.dirname(__file__))
from common import *

tex = json.load(open(os.path.join(DATA, 'textures.json'), encoding='utf-8'))
out = []
for t in tex:
    out.append(f"### {t['path']} | {t['size'][0]}x{t['size'][1]} {t['mode']} | kind={t['kind']} | sRGB={t['importer']['sRGBTexture']} type={t['importer']['textureType']} comp={t['importer']['textureCompression']}")
    out.append(f"  stats: mean={t['stats']['mean_hex']} {t['stats']['mean_rgb']} luma={t['stats']['luma_mean']} p05={t['stats']['luma_p05']} p95={t['stats']['luma_p95']} unique={t['stats']['unique_colors']} min={t['stats']['min_rgb']} max={t['stats']['max_rgb']}")
    if t.get('alpha'):
        out.append(f"  alpha: {t['alpha']}")
    out.append("  top exact: " + ", ".join(f"{e['hex']} {e['pct']}%" for e in t['top_exact'][:6]))
    out.append("  clusters : " + ", ".join(f"{e['hex']} {e['pct']}%" for e in t['dominant_clusters'][:8]))
with open(os.path.join(AUDIT, 'textures_summary.txt'), 'w', encoding='utf-8') as f:
    f.write('\n'.join(out))
print('ok')
