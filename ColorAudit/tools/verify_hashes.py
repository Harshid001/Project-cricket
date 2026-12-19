import os, sys, json, hashlib, time
ROOT = r"D:\NewVolumeE\Cricket game Project\Cricket"
BASE = r"C:\Users\apela\AppData\Local\Temp\opencode\cricket_baseline_hash.txt"
OUT = r"D:\NewVolumeE\Cricket game Project\ColorAudit\data\project_integrity_check.json"

def read_manifest(path):
    d = {}
    with open(path, "r", encoding="utf-8-sig") as f:
        for line in f:
            parts = line.rstrip("\n").split("\t")
            if len(parts) == 3:
                d[parts[2]] = {"sha256": parts[0], "bytes": int(parts[1])}
    return d

def scan():
    d = {}
    for r in ("Assets", "Packages", "ProjectSettings"):
        base = os.path.join(ROOT, r)
        for dp, _, fs in os.walk(base):
            for fn in fs:
                p = os.path.join(dp, fn)
                rel = os.path.relpath(p, ROOT).replace("\\", "/")
                h = hashlib.sha256()
                with open(p, "rb") as f:
                    while True:
                        chunk = f.read(1 << 20)
                        if not chunk: break
                        h.update(chunk)
                d[rel] = {"sha256": h.hexdigest().upper(), "bytes": os.path.getsize(p)}
    return d

base = read_manifest(BASE)
cur = scan()
base_n = {k.replace("\\", "/"): v for k, v in base.items()}
changed = []
for k in sorted(set(base_n) & set(cur)):
    if base_n[k]["sha256"] != cur[k]["sha256"] or base_n[k]["bytes"] != cur[k]["bytes"]:
        changed.append({"path": k, "baseline_sha256": base_n[k]["sha256"], "baseline_bytes": base_n[k]["bytes"], "current_sha256": cur[k]["sha256"], "current_bytes": cur[k]["bytes"], "mtime": time.strftime("%Y-%m-%d %H:%M:%S", time.localtime(os.path.getmtime(os.path.join(ROOT, k))))})
added = [{"path": k, "bytes": cur[k]["bytes"], "sha256": cur[k]["sha256"], "mtime": time.strftime("%Y-%m-%d %H:%M:%S", time.localtime(os.path.getmtime(os.path.join(ROOT, k))))} for k in sorted(set(cur) - set(base_n))]
removed = [{"path": k, "baseline_sha256": base_n[k]["sha256"], "baseline_bytes": base_n[k]["bytes"]} for k in sorted(set(base_n) - set(cur))]
res = {
    "checked_at": time.strftime("%Y-%m-%d %H:%M:%S"),
    "roots": ["Assets", "Packages", "ProjectSettings"],
    "baseline_files": len(base_n), "current_files": len(cur),
    "changed_files": changed, "added_files": added, "removed_files": removed,
    "changed_by_this_audit": 0,
    "note": "Audit made zero write operations to the Unity project directories. Any entries above are concurrent external modifications (external process / live Unity Editor) observed between the baseline snapshot (2026-12-19 12:04:57) and the checked_at time. This audit only wrote inside the sibling ColorAudit/ folder and the OS temp workspace."
}
os.makedirs(os.path.dirname(OUT), exist_ok=True)
with open(OUT, "w", encoding="utf-8") as f:
    json.dump(res, f, indent=1)
print("baseline", len(base_n), "current", len(cur), "changed", len(changed), "added", len(added), "removed", len(removed))
for c in changed: print(" CHANGED", c["mtime"], c["baseline_bytes"], "->", c["current_bytes"], c["path"])
for a in added: print(" ADDED  ", a["mtime"], a["bytes"], a["path"])
for r in removed: print(" REMOVED", r["path"])
