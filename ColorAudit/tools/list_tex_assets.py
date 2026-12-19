import os, re, sys, json
sys.path.insert(0, os.path.dirname(__file__))
from common import *

rows = []
for path in sorted(iter_files({".asset"})):
    with open(path, "r", encoding="utf-8", errors="ignore") as f:
        head = f.read(4000)
    if "Texture2D:" not in head and "!u!28 " not in head[:60]:
        continue
    m = {}
    for k in ("m_Name", "m_Width", "m_Height", "m_CompleteImageSize", "m_TextureFormat", "m_MipCount", "m_ColorSpace", "m_IsReadable"):
        mm = re.search(r"^\s*" + k + r":\s*(.*)$", head, flags=re.M)
        m[k] = mm.group(1).strip() if mm else ""
    rows.append({"path": rel(path), **m})
with open(os.path.join(AUDIO if False else AUDIT, "tex_assets.json"), "w", encoding="utf-8") as f:
    json.dump(rows, f, indent=1)
for r in rows:
    print(r["path"], r["m_Name"], r["m_Width"] + "x" + r["m_Height"], "fmt=" + r["m_TextureFormat"], "mips=" + r["m_MipCount"], "cs=" + r["m_ColorSpace"], "size=" + r["m_CompleteImageSize"])
