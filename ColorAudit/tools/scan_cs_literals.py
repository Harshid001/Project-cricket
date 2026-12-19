import os, re, json, sys
sys.path.insert(0, os.path.dirname(__file__))
from common import *

num = r"([-+]?\d*\.?\d+)(?:f|F)?"
nc_re = re.compile(r"new\s+Color\s*\(\s*" + num + r"\s*,\s*" + num + r"\s*,\s*" + num + r"(?:\s*,\s*" + num + r")?\s*\)")
nc32_re = re.compile(r"new\s+Color32\s*\(\s*(\d+)\s*,\s*(\d+)\s*,\s*(\d+)\s*,\s*(\d+)\s*\)")
hex_re = re.compile(r'Hex\s*\(\s*"(#[0-9A-Fa-f]{6,8})"\s*\)|TryParseHtmlString\s*\(\s*"(#[0-9A-Fa-f]{6,8})"')
named_re = re.compile(r"\bColor\.(white|black|gray|grey|green|red|blue|yellow|cyan|magenta|clear|greenYellow)\b")
NAMED = {"white": (1, 1, 1), "black": (0, 0, 0), "gray": (0.5, 0.5, 0.5), "grey": (0.5, 0.5, 0.5), "green": (0, 1, 0), "red": (1, 0, 0), "blue": (0, 0, 1), "yellow": (1, 0.92, 0.016), "cyan": (0, 1, 1), "magenta": (1, 0, 1), "clear": (0, 0, 0), "greenYellow": (0.68, 1, 0.18)}

out = []
for path in sorted(iter_files({".cs"})):
    rp = rel(path)
    with open(path, "r", encoding="utf-8", errors="ignore") as f:
        lines = f.readlines()
    for i, line in enumerate(lines, 1):
        stripped = line.strip()
        if stripped.startswith("//"):
            continue
        for m in nc_re.finditer(line):
            r, g, b = float(m.group(1)), float(m.group(2)), float(m.group(3))
            a = float(m.group(4)) if m.group(4) is not None else 1.0
            out.append({"file": rp, "line": i, "kind": "Color", "text": m.group(0), "rgba": [r, g, b, a], "hex": floats_to_hex(r, g, b), "hdr": is_hdr(r, g, b), "statement": stripped[:220]})
        for m in nc32_re.finditer(line):
            r, g, b, a = int(m.group(1)), int(m.group(2)), int(m.group(3)), int(m.group(4))
            out.append({"file": rp, "line": i, "kind": "Color32", "text": m.group(0), "rgba": [r / 255, g / 255, b / 255, a / 255], "hex": "#%02X%02X%02X" % (r, g, b), "hdr": False, "statement": stripped[:220]})
        for m in hex_re.finditer(line):
            h = m.group(1) or m.group(2)
            out.append({"file": rp, "line": i, "kind": "Hex", "text": h, "rgba": None, "hex": h.upper(), "hdr": False, "statement": stripped[:220]})
        for m in named_re.finditer(line):
            nm = m.group(1)
            r, g, b = NAMED[nm]
            a = 0.0 if nm == "clear" else 1.0
            out.append({"file": rp, "line": i, "kind": "Named", "text": m.group(0), "rgba": [r, g, b, a], "hex": floats_to_hex(r, g, b), "hdr": False, "statement": stripped[:220]})

with open(os.path.join(DATA, "cs_literals.json"), "w", encoding="utf-8") as f:
    json.dump(out, f, indent=1)
print("literals", len(out))

# report lines with Color usage NOT matched by any literal (potential dynamic/expressions)
pat = re.compile(r"\bColor\b|\bcolor\b")
skipped = []
for path in sorted(iter_files({".cs"})):
    rp = rel(path)
    with open(path, "r", encoding="utf-8", errors="ignore") as f:
        lines = f.readlines()
    for i, line in enumerate(lines, 1):
        s = line.strip()
        if s.startswith("//") or s.startswith("///"):
            continue
        if re.search(r"\bnew Color\s*\(|new Color32\s*\(|Hex\(|TryParseHtmlString|Color\.(white|black|gray|grey|green|red|blue|yellow|cyan|magenta|clear|greenYellow)\b", line):
            continue
        if re.search(r"Color\.(Lerp|HSVToRGB|RGBToHSV)|Color32\[\]|Color\[\]|: Color\b|Color\s+\w+\s*=|SetColor\(|\.color\s*=|textColor|backgroundColor|GradientColorKey|GradientAlphaKey|Color\.clear|== Color\.clear", line):
            skipped.append(f"{rp}:{i}: {s[:180]}")
with open(os.path.join(AUDIT, "cs_dynamic_color_lines.txt"), "w", encoding="utf-8") as f:
    f.write("\n".join(skipped))
print("dynamic lines", len(skipped))
