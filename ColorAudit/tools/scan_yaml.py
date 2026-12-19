import os, re, json, sys
from collections import defaultdict, Counter
sys.path.insert(0, os.path.dirname(__file__))
from common import *

gmap = load_guids()

def resolve_script(guid):
    p = gmap.get(guid, "")
    if p:
        return os.path.basename(p)
    known = {
        "d0353a89b1f911e48b9e16bdc9f2e058": "AssetVersion(URP)",
        "0000000000000000e000000000000000": "UnityEngine builtin extra",
    }
    return known.get(guid, guid)

def parse_doc_header(body):
    m = re.search(r"^(\w+):\s*$", body, flags=re.M)
    return m.group(1) if m else ""

def get_field(body, name):
    m = re.search(r"^\s*" + re.escape(name) + r":\s*(.*)$", body, flags=re.M)
    return m.group(1).strip() if m else None

COLOR_LINE_RE = re.compile(r"^(\s*)(?:-\s*)?([A-Za-z_][\w ]*?):\s*(\{[^}]*r:\s*[-0-9.eE]+[^}]*\})")

def extract_color_fields(body):
    """Return list of (field_path, color_dict). field_path is e.g. 'shadows.m_Value' or '_BaseColor'."""
    out = []
    stack = []  # (indent, key)
    for raw in body.splitlines():
        line = raw.rstrip()
        if not line.strip() or line.strip().startswith("#"):
            continue
        m = re.match(r"^(\s*)-\s+([A-Za-z_][\w]*):\s*(.*)$", line)
        if m:
            indent = len(m.group(1))
            key, val = m.group(2), m.group(3)
            cm = COLOR_RE.search(val)
            if cm:
                out.append((key, cm))
            # list item may contain nested mapping; push with indent
            while stack and stack[-1][0] >= indent:
                stack.pop()
            stack.append((indent + 2, "-"))
            continue
        m2 = re.match(r"^(\s*)([A-Za-z_][\w]*):\s*(.*)$", line)
        if m2:
            indent = len(m2.group(1))
            key, val = m2.group(2), m2.group(3)
            while stack and stack[-1][0] >= indent:
                stack.pop()
            cm = COLOR_RE.search(val)
            if cm:
                path = ".".join([k for _, k in stack if k != "-"] + [key])
                out.append((path, cm))
            # if val empty, push as possible parent
            if val == "":
                stack.append((indent + 1, key))
            else:
                # value may continue on next lines (e.g. m_Value: {r..}); parent not needed
                pass
    res = []
    for path, cm in out:
        r, g, b = float(cm.group(1)), float(cm.group(2)), float(cm.group(3))
        a = float(cm.group(4)) if cm.group(4) is not None else 1.0
        res.append({"path": path, "rgba": [r, g, b, a], "hex": floats_to_hex(r, g, b), "hdr": is_hdr(r, g, b), "raw": cm.group(0)})
    return res

def parse_yaml_file(path):
    docs = split_unity_docs(path)
    info = {"path": rel(path), "kind": os.path.splitext(path)[1][1:], "objects": {}, "render_settings": None, "lights": [], "cameras": [], "monobehaviours": [], "materials_used": defaultdict(list), "colors": []}
    go_names = {}
    tf_go = {}
    # first pass names
    for cid, fid, body in docs:
        if cid == "1":
            go_names[fid] = get_field(body, "m_Name") or ""
        elif cid == "4":
            g = get_field(body, "m_GameObject") or ""
            m = re.search(r"fileID:\s*(-?\d+)", g)
            if m:
                tf_go[fid] = m.group(1)
    def go_name_of(body):
        g = get_field(body, "m_GameObject") or ""
        m = re.search(r"fileID:\s*(-?\d+)", g)
        if not m:
            return ""
        gid = m.group(1)
        return go_names.get(gid, tf_go.get(gid, "") if gid in tf_go else gid)
    for cid, fid, body in docs:
        header = parse_doc_header(body)
        if cid == "104":
            rs = {}
            for k in ["m_Fog", "m_FogColor", "m_FogMode", "m_FogDensity", "m_LinearFogStart", "m_LinearFogEnd", "m_AmbientSkyColor", "m_AmbientEquatorColor", "m_AmbientGroundColor", "m_AmbientIntensity", "m_AmbientMode", "m_SubtractiveShadowColor", "m_SkyboxMaterial", "m_Sun", "m_ReflectionIntensity", "m_DefaultReflectionMode"]:
                rs[k] = get_field(body, k)
            info["render_settings"] = rs
        elif cid == "108":
            l = {"id": fid, "name": go_name_of(body)}
            for k in ["m_Type", "m_Color", "m_Intensity", "m_Range", "m_SpotAngle", "m_InnerSpotAngle", "m_Shadows", "m_ShadowStrength", "m_Enabled", "m_Lightmapping", "m_ColorTemperature", "m_UseColorTemperature"]:
                l[k] = get_field(body, k)
            cm = COLOR_RE.search(l.get("m_Color") or "")
            if cm:
                r, g, b = float(cm.group(1)), float(cm.group(2)), float(cm.group(3))
                a = float(cm.group(4) or 1)
                l["color_hex"] = floats_to_hex(r, g, b)
                l["color_rgba"] = [r, g, b, a]
                l["hdr"] = is_hdr(r, g, b)
                info["colors"].append({"owner": l["name"], "owner_type": "Light", "field": "m_Color", "rgba": [r, g, b, a], "hex": l["color_hex"], "hdr": l["hdr"], "raw": cm.group(0)})
            info["lights"].append(l)
        elif cid == "20":
            c = {"id": fid, "name": go_name_of(body)}
            for k in ["m_ClearFlags", "m_BackGroundColor", "m_FieldOfView", "m_Depth", "m_Enabled", "m_HDR", "m_AllowMSAA", "m_AllowDynamicResolution", "m_TargetTexture"]:
                c[k] = get_field(body, k)
            cm = COLOR_RE.search(c.get("m_BackGroundColor") or "")
            if cm:
                r, g, b = float(cm.group(1)), float(cm.group(2)), float(cm.group(3))
                a = float(cm.group(4) or 1)
                c["bg_hex"] = floats_to_hex(r, g, b)
                c["bg_rgba"] = [r, g, b, a]
                info["colors"].append({"owner": c["name"], "owner_type": "Camera", "field": "m_BackGroundColor", "rgba": [r, g, b, a], "hex": c["bg_hex"], "hdr": is_hdr(r, g, b), "raw": cm.group(0)})
            info["cameras"].append(c)
        elif cid in ("23", "137"):
            mats = re.findall(r"-\s*\{fileID:\s*\d+,\s*guid:\s*([0-9a-f]+),\s*type:\s*2\}", body)
            nm = go_name_of(body)
            for g in mats:
                info["materials_used"][gmap.get(g, g)].append(nm + ("(skinned)" if cid == "137" else ""))
        elif cid == "114":
            sg = get_field(body, "m_Script") or ""
            m = re.search(r"guid:\s*([0-9a-f]+)", sg)
            sguid = m.group(1) if m else ""
            sname = resolve_script(sguid)
            mname = get_field(body, "m_Name") or header
            owner = go_name_of(body) or mname
            cfs = extract_color_fields(body)
            mb = {"id": fid, "script_guid": sguid, "script": sname, "name": mname, "owner": owner, "colors": cfs}
            # keep interesting non-color fields for known scripts
            for key in ["activePreset", "primaryFloodlightIntensity", "concourseLightIntensity", "transitionSpeed", "enableHotkeyCycle", "windDirectionXZ", "isGlobal", "priority", "weight", "sharedProfile", "m_EditorClassIdentifier", "m_Enabled"]:
                v = get_field(body, key)
                if v is not None:
                    mb[key] = v
            info["monobehaviours"].append(mb)
            for cf in cfs:
                info["colors"].append({"owner": owner, "owner_type": sname, "field": cf["path"], "rgba": cf["rgba"], "hex": cf["hex"], "hdr": cf["hdr"], "raw": cf["raw"]})
        elif cid in ("21",):
            # material (prefabs/assets may embed?) skip
            pass
    info["materials_used"] = {k: sorted(set(v)) for k, v in info["materials_used"].items()}
    return info

results = []
for ext in (".unity", ".prefab", ".asset"):
    for path in sorted(iter_files({ext})):
        rp = rel(path)
        if "Generated/" in rp and rp.endswith(".asset"):
            # skip huge mesh/texture assets; only scan YAML files that are small-ish or look like MonoBehaviour/VolumeProfile
            try:
                sz = os.path.getsize(path)
            except Exception:
                sz = 0
            if sz > 1_500_000:
                continue
        try:
            with open(path, "r", encoding="utf-8", errors="ignore") as f:
                head = f.read(400)
        except Exception:
            continue
        if not head.startswith("%YAML"):
            continue
        try:
            info = parse_yaml_file(path)
        except Exception as e:
            print("ERR", rp, e)
            continue
        results.append(info)

with open(os.path.join(DATA, "yaml_scan.json"), "w", encoding="utf-8") as f:
    json.dump(results, f, indent=1)
print("scanned", len(results))
for r in results:
    if r["kind"] == "unity":
        print("SCENE", r["path"], "lights", len(r["lights"]), "cams", len(r["cameras"]), "colors", len(r["colors"]), "mbs", len(r["monobehaviours"]), "mats", len(r["materials_used"]))
