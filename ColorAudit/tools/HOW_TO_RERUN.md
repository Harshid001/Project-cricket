# Audit Tools — How the Reports Were Produced

These scripts are copies of the analysis and report-generation tools used for the read-only colour audit of the `Cricket` Unity project. They are provided for reproducibility. **They were not run from inside this folder during the audit** and they never write into the Unity project (`Cricket/`); all output goes to `ColorAudit/` and a temp workspace.

## Requirements

- Python 3.12 with `pillow` and `numpy` (a throwaway venv was created under the OS temp folder with `uv venv` + `uv pip install pillow numpy`; the broken system Python had no working PIL/NumPy).
- Read access to `Cricket/Assets`, `Cricket/Packages`, `Cricket/ProjectSettings`.

## Paths

The scripts use three constants defined in `common.py` / `gen_common.py`:

```python
ROOT  = r"D:\NewVolumeE\Cricket game Project\Cricket"          # Unity project (read-only)
AUDIT = r"C:\Users\apela\AppData\Local\Temp\opencode\cricket_audit"  # scratch + data
OUT   = r"D:\NewVolumeE\Cricket game Project\ColorAudit"        # deliverables (sibling folder)
DATA  = os.path.join(AUDIT, "data")
```

Adjust `ROOT`, `AUDIT` (and the `DATA_OUT`/`RAW_OUT` constants in `gen_common.py` if needed) for another machine. `DATA` holds the intermediate JSON registries (`guid_map.json`, `materials.json`, `yaml_scan.json`, `textures.json`, `glbs.json`, `screenshots.json`, `fbx_embedded.json`, `refs.json`, `cs_literals.json`, `palette_canonical.json`, …).

## Pipeline order

1. **Scans (read-only over the Unity project)**
   - `scan_materials.py` → `data/materials.json` (219 `.mat` files: shader, colours, textures, floats, keywords)
   - `scan_yaml.py` → `data/yaml_scan.json` (5 scenes, 25 prefabs, 62 YAML assets: RenderSettings, lights, cameras, MonoBehaviours, colour fields, material refs)
   - `scan_textures.py` → `data/textures.json` (29 albedo + 18 technical maps; pixel clusters with NumPy/Pillow; saves full coverage) — requires a `data/tex_assets.json` from `list_tex_assets.py` for the 8 embedded Texture2D `.asset` files
   - `scan_glb.py` → `data/glbs.json` + extracted embedded images
   - `scan_screenshots.py` → `data/screenshots.json` (rendered verification frames only)
   - `scan_fbx_png.py` → `data/fbx_embedded.json` (PNG payloads inside the 3 character FBX)
   - `refs.py` → `data/refs.json` (GUID/YAML/script reference index)
   - `scan_cs_literals.py` → `data/cs_literals.json` (505 C# colour literals)
2. **Canonical palette curation**
   - `build_inventory.py` imports `entries_ground_pitch.py`, `entries_player_equip.py`, `entries_stadium_env.py`, `entries_ui_fx.py` and validates coverage against `cs_literals.json` → `data/palette_canonical.json` (642 rows).
3. **Reports**
   - `gen_d1.py` → `Deliverable_1_Complete_Palette_Report.md`
   - `gen_d2.py` → `Deliverable_2_Visual_Color_Reference.html`
   - `gen_d3.py` → `Deliverable_3_Source_Mapping.md`
   - `gen_d4.py` → `Deliverable_4_Color_Architecture.md`
   - `gen_d5.py` → `Deliverable_5_Dynamic_Color_Report.md`
   - `gen_d6.py` → `Deliverable_6_Missing_or_Unresolved_Colors.md`
   - `gen_data_exports.py` → CSV/JSON files in `ColorAudit/data/`
4. **Integrity + README**
   - `verify_hashes.py` re-hashes `Assets/`, `Packages/`, `ProjectSettings/` and compares with the baseline manifest (`…\Temp\opencode\cricket_baseline_hash.txt`, taken 2026-12-19 12:04:57) → `data/project_integrity_check.json`. **Note:** the live Unity Editor / another process changed a small number of files concurrently during the audit; see `README.md §5`.
   - `gen_readme.py` → `README.md`.

## Conversion conventions

- `Color(r,g,b,a)` floats → 8-bit sRGB bytes with **round-half-up** (`floor(clamp01(c) × 255 + 0.5)`); `Color32` bytes used directly.
- HDR floats (> 1.0) are kept exact in notes/JSON; HEX is a clamped preview flagged **HDR**.
- Texture clusters are 4-bit-per-channel quantised buckets (4096 bins); the reported HEX/RGB is the **mean actual RGB** of the pixels in each bucket, with percentage of total pixels; top exact pixels are also recorded.
- glTF `baseColorFactor` is shown as raw stored factor × 255 (linear for spec-compliant exports); see Deliverable 1 Appendix G / Deliverable 6.
