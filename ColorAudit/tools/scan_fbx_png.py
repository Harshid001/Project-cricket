import os, sys, io, json
import numpy as np
from PIL import Image
sys.path.insert(0, os.path.dirname(__file__))
from common import *

out = []
for f in ['Ayaan_Roy.fbx', 'Kofi_Mensah.fbx', 'Elias_Okoro.fbx']:
    p = os.path.join(ROOT, 'Assets/_Cricket/Art/Characters/Players', f)
    b = open(p, 'rb').read()
    idx = 0
    n = 0
    seen = set()
    while True:
        s = b.find(b'\x89PNG\r\n\x1a\n', idx)
        if s < 0:
            break
        e = b.find(b'IEND\xaeB`\x82', s)
        if e < 0:
            break
        raw = b[s:e + 8]
        idx = e + 8
        try:
            im = Image.open(io.BytesIO(raw))
            w, h = im.size
            key = (w, h, len(raw))
            arr = np.asarray(im.convert('RGB')).astype(np.int32).reshape(-1, 3)
            mean = arr.mean(axis=0)
            rec = {"fbx": f, "index": n, "size": [w, h], "mode": im.mode, "bytes": len(raw), "mean_hex": "#%02X%02X%02X" % tuple(int(round(x)) for x in mean), "mean_rgb": [int(round(x)) for x in mean]}
            if key in seen:
                rec["duplicate_of_earlier"] = True
            seen.add(key)
            out.append(rec)
            print(f, n, w, h, im.mode, len(raw), rec['mean_hex'], 'DUP' if rec.get('duplicate_of_earlier') else '')
            n += 1
        except Exception as ex:
            print('ERR', ex)
with open(os.path.join(DATA, 'fbx_embedded.json'), 'w') as fp:
    json.dump(out, fp, indent=1)
