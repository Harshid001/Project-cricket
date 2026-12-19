import os, re, json, sys
sys.path.insert(0, os.path.dirname(__file__))
from common import *

out = []
def section(t):
    out.append("\n===== " + t + " =====")

# Quality settings
q = open(os.path.join(ROOT, "ProjectSettings/QualitySettings.asset"), encoding="utf-8", errors="ignore").read()
section("QualitySettings")
m = re.search(r"m_CurrentQuality:\s*(\d+)", q)
out.append("m_CurrentQuality: " + (m.group(1) if m else "?"))
levels = re.split(r"\n  - serializedVersion: 5\n", q)
for lv in levels[1:]:
    name = re.search(r"name:\s*(\w+)", lv)
    rp = re.search(r"customRenderPipeline:\s*\{[^}]*guid:\s*([0-9a-f]+)", lv)
    vals = {k: (re.search(r"^\s*" + k + r":\s*(.*)$", lv, flags=re.M) or [None, ""])[1] for k in ["pixelLightCount", "shadows", "shadowResolution", "shadowProjection", "shadowCascades", "shadowDistance", "antiAliasing", "vSyncCount", "lodBias", "skinWeights", "realtimeReflectionProbes", "globalTextureMipmapLimit"]}
    gmap = load_guids()
    out.append(f"- {name.group(1) if name else '?'}: RP={gmap.get(rp.group(1), rp.group(1)) if rp else 'none'} | " + ", ".join(f"{k}={v.strip()}" for k, v in vals.items()))

# Project settings
ps = open(os.path.join(ROOT, "ProjectSettings/ProjectSettings.asset"), encoding="utf-8", errors="ignore").read()
section("ProjectSettings (rendering-related)")
for k in ["m_ActiveColorSpace", "m_ShowUnitySplashScreen", "m_ShowUnitySplashLogo", "usePlayerLog", "m_StackTraceTypes", "gpuSkinning", "graphicsJobs", "m_AllowUnsafeCode"]:
    m = re.search(r"^\s*" + k + r":\s*(.*)$", ps, flags=re.M)
    out.append(f"{k}: {m.group(1).strip() if m else 'n/a'}")

gs = open(os.path.join(ROOT, "ProjectSettings/GraphicsSettings.asset"), encoding="utf-8", errors="ignore").read()
section("GraphicsSettings")
for k in ["m_CustomRenderPipeline", "m_TransparencySortMode", "m_TransparencySortAxis", "m_DefaultRenderPipeline", "m_LogWhenShaderIsCompiled", "m_LightsUseLinearIntensity", "m_LightsUseColorTemperature", "m_AllowEnlightenSupportForUpgradedProject", "m_DefaultRenderingPath", "m_RenderPipelineGlobalSettingsMap"]:
    m = re.search(r"^\s*" + k + r":\s*(.*)$", gs, flags=re.M)
    out.append(f"{k}: {m.group(1).strip() if m else 'n/a'}")
for k in ["m_LightsUseLinearIntensity", "m_LightsUseColorTemperature"]:
    pass
# tier settings
m = re.search(r"m_TierSettings:(.*?)(?:\n  \w)", gs, flags=re.S)
# search lights settings anywhere
out.append("lightsLinearIntensity lines: " + str(re.findall(r".*LightsUse.*", gs))[:4])

# RP assets
gmap = load_guids()
section("URP Render Pipeline Assets")
for rp in ["PC_Low_RPAsset", "PC_Medium_RPAsset", "PC_High_RPAsset", "PC_Ultra_RPAsset", "PC_RPAsset", "Mobile_RPAsset"]:
    p = os.path.join(ROOT, "Assets/Settings", rp + ".asset")
    t = open(p, encoding="utf-8", errors="ignore").read()
    keys = ["m_RequireDepthTexture", "m_RequireOpaqueTexture", "m_SupportsHDR", "m_HDRColorBufferPrecision", "m_MSAA", "m_RenderScale", "m_MainLightShadowmapResolution", "m_AdditionalLightsShadowmapResolution", "m_ShadowDistance", "m_ShadowCascadeCount", "m_SoftShadowsSupported", "m_AdditionalLightsRenderingMode", "m_AdditionalLightsPerObjectLimit", "m_ColorGradingMode", "m_ColorGradingLutSize", "m_UseSRPBatcher", "m_SupportsLightLayers", "m_ReflectionProbeBlending", "m_ReflectionProbeBoxProjection", "m_SupportsTerrainHoles", "m_GPUResidentDrawerMode"]
    vals = []
    for k in keys:
        m = re.search(r"^\s*" + k + r":\s*(.*)$", t, flags=re.M)
        if m:
            vals.append(f"{k}={m.group(1).strip()}")
    out.append(f"- {rp}: " + ", ".join(vals))

# renderer features
section("Renderer assets")
for rnd in ["PC_Low_Renderer", "PC_Medium_Renderer", "PC_High_Renderer", "PC_Ultra_Renderer", "PC_Renderer", "Mobile_Renderer"]:
    p = os.path.join(ROOT, "Assets/Settings", rnd + ".asset")
    t = open(p, encoding="utf-8", errors="ignore").read()
    feats = re.findall(r"m_Name:\s*(.*)", t)
    names = [f for f in feats if f]
    comps = re.findall(r"m_RendererFeatures:\s*\n((?:\s*-\s*\{.*\}\n)*)", t)
    out.append(f"- {rnd}: names={names[:20]} featureCount={comps[0].count('-') if comps else 0}")

# Volume profile
section("CricketMatchVolume.asset components")
vp = open(os.path.join(ROOT, "Assets/Settings/CricketMatchVolume.asset"), encoding="utf-8", errors="ignore").read()
for cid, fid, body in split_unity_docs(os.path.join(ROOT, "Assets/Settings/CricketMatchVolume.asset")):
    if cid != "114": continue
    nm = re.search(r"m_Name:\s*(.*)", body)
    nm = nm.group(1).strip() if nm else "?"
    if nm in ("", "CricketMatchVolume"):
        continue
    out.append(f"--- {nm} (active={re.search(r'active:\s*(\d)', body).group(1) if re.search(r'active:\s*(\d)', body) else '?'})")
    # parse parameter blocks: key:\n    m_OverrideState: X\n    m_Value: Y
    for m in re.finditer(r"^  (\w+):\n    m_OverrideState: (\d)\n    m_Value: (.*)$", body, flags=re.M):
        out.append(f"    {m.group(1)}: override={m.group(2)} value={m.group(3).strip()}")
    # nested one-level params like shadows: color? already matched
# check for nested color params of split toning etc. (already matched because pattern works for shadows: m_Value color)

# Global settings color-related
section("UniversalRenderPipelineGlobalSettings.asset")
ug = open(os.path.join(ROOT, "Assets/Settings/UniversalRenderPipelineGlobalSettings.asset"), encoding="utf-8", errors="ignore").read()
for k in ["m_StripDebugVariants", "m_StripUnusedPostProcessingVariants", "m_StripUnusedVariants", "m_EnableRenderGraph", "m_SupportDefaultMaterial", "m_CurrentRenderPipeline", "m_RenderPipelineGlobalSettingsMap"]:
    m = re.search(r"^\s*" + k + r":\s*(.*)$", ug, flags=re.M)
    if m: out.append(f"{k}: {m.group(1).strip()}")
out.append("globalSettings names: " + str(re.findall(r"m_Name:\s*(\S+)", ug)[:10]))
# shader stripping / lightmap modes
for m in re.finditer(r"m_.*Color.*:.*", ug):
    out.append("UG color line: " + m.group(0)[:140])

# QualitySettings.asset URP global settings?
section("EditorBuildSettings")
out.append(open(os.path.join(ROOT, "ProjectSettings/EditorBuildSettings.asset"), encoding="utf-8", errors="ignore").read())

with open(os.path.join(AUDIT, "color_management_report.txt"), "w", encoding="utf-8") as f:
    f.write("\n".join(out))
print("\n".join(out)[:6000])
