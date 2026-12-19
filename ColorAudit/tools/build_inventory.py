import os, sys, json, importlib
sys.path.insert(0, os.path.dirname(__file__))
import palette_lib as P
import entries_ground_pitch, entries_player_equip, entries_stadium_env, entries_ui_fx
from common import *

for mod in (entries_ground_pitch, entries_player_equip, entries_stadium_env, entries_ui_fx):
    mod.build()

entries = P.ENTRIES
# basic validation
for e in entries:
    assert e["role"] in P.ROLES, e
    assert e["source_file"], e
    if e["hex"].count("#") != 1 or len(e["hex"]) != 7:
        raise ValueError("bad hex " + str(e))

with open(os.path.join(DATA, "palette_canonical.json"), "w", encoding="utf-8") as f:
    json.dump(entries, f, indent=1, ensure_ascii=False)

from collections import Counter, defaultdict
print("TOTAL canonical entries:", len(entries))
print("\nBy category:")
for k, v in Counter(e["category"] for e in entries).most_common():
    print(f"  {v:4d}  {k}")
print("\nBy visual section:")
for k, v in Counter(e["section"] for e in entries).most_common():
    print(f"  {v:4d}  {k}")
print("\nBy status:")
for k, v in Counter(e["status"] for e in entries).most_common():
    print(f"  {v:4d}  {k}")
print("\nBy origin:")
for k, v in Counter(e["origin"] for e in entries).most_common():
    print(f"  {v:4d}  {k}")
uniq = len(set(e["hex"] for e in entries))
print("\nUnique HEX values in canonical entries:", uniq, "of", len(entries))

# Coverage check against raw C# literal hexes
lit = json.load(open(os.path.join(DATA, "cs_literals.json"), encoding="utf-8"))
canon_hex = set(e["hex"] for e in entries)
skip_files = {"Assets/CricketArena/Scripts/Visuals/CricketAtmosphereController.cs"}
missing = defaultdict(list)
for x in lit:
    if x["hex"] not in canon_hex:
        missing[x["file"]].append((x["line"], x["hex"], x["statement"][:90]))
print("\nC# literal HEXes not represented in canonical entries:", sum(len(v) for v in missing.values()))
for k, v in sorted(missing.items(), key=lambda kv: -len(kv[1])):
    print(" ", k, len(v), "e.g.", v[:4])
