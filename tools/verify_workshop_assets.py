"""Check Unity graphics assets before the Android builder starts. No Unity installation needed."""
from pathlib import Path
import re

PROJECT = Path(__file__).resolve().parents[1] / "unity-project"
ASSETS = PROJECT / "Assets"
ROOT = ASSETS / "_Project"
SETTINGS = ROOT / "Settings"


def guid(path):
    meta = Path(str(path) + ".meta")
    match = re.search(r"^guid: ([a-f0-9]{32})$", meta.read_text(), re.M)
    assert match, f"Missing or invalid GUID in {meta}"
    return match[1]


def check_pipeline(name, hdr, msaa, scale, lights):
    path = SETTINGS / f"ForgeTax_URP_{name}.asset"
    data = path.read_text()
    assert guid(SETTINGS / "ForgeTax_URP_Renderer.asset") in data, f"Renderer missing from {path}"
    for key, expected in [("SupportsHDR", hdr), ("MSAA", msaa), ("RenderScale", scale),
                          ("AdditionalLightsPerObjectLimit", lights)]:
        value = re.search(rf"^  m_{key}: (.+)$", data, re.M)
        assert value and float(value[1]) == expected, f"{path.name} needs {key} = {expected}"
    return path


def check_assets():
    ids = {}
    for meta in ASSETS.rglob("*.meta"):
        key = guid(meta.with_suffix(""))
        assert key not in ids, f"Duplicate GUID in {meta} and {ids[key]}"
        ids[key] = meta

    lite = check_pipeline("Asset", 0, 1, .8, 2)
    high = check_pipeline("AppHigh", 1, 4, 1, 8)
    graphics = (PROJECT / "ProjectSettings/GraphicsSettings.asset").read_text()
    assert re.search(r"m_CustomRenderPipeline: .*" + guid(lite), graphics), "Default URP must be WeChatLite"

    native = {high, *ROOT.glob("Models/Artisan*.obj"), *ROOT.glob("Models/Characters/*/*.obj"),
              *ROOT.glob("Textures/RelicTex/*_normal.jpg")}
    assert len(list(ROOT.glob("Models/Characters/*/*.obj"))) == 28, "Expected four seven-part smiths"
    for model, groups in {"Anvil": 6, "Hammer": 5, "Barrel": 5, "Lantern": 3, "Chain": 2}.items():
        data = (ROOT / f"Models/Artisan{model}.obj").read_text()
        names = re.findall(r"^o (.+)$", data, re.M)
        assert names == re.findall(r"^g (.+)$", data, re.M) and len(names) == len(set(names)) == groups, model
        assert 0 < data.count("\nf ") < 10000, f"{model} exceeds its triangle budget"
    for texture in ("wood", "metal", "brick", "slate"):
        meta = (ROOT / f"Textures/RelicTex/{texture}_normal.jpg.meta").read_text()
        assert "textureType: 1\n" in meta and "sRGBTexture: 0" in meta, f"Invalid normal map: {texture}"

    # Resources includes even unreferenced copies with fresh GUIDs.
    resources = list(ASSETS.rglob("Resources"))
    for folder in resources:
        for path in folder.rglob("*"):
            assert not (path.match("Artisan*.obj") or path.match("Characters/*/*.obj")
                        or path.match("RelicTex/*_normal.jpg") or path.name == high.name), path

    # Check direct serialized references. Actual download size still requires a WeChat export.
    native_ids = {guid(path) for path in native}
    for folder in [*resources, ROOT / "Scenes", ROOT / "Materials", PROJECT / "ProjectSettings"]:
        for path in folder.rglob("*"):
            if path.suffix not in (".asset", ".meta", ".mat", ".prefab", ".unity"):
                continue
            leaked = native_ids.intersection(re.findall(r"guid: ([a-f0-9]{32})", path.read_text()))
            assert not leaked, f"{path} references native assets: {[ids[key] for key in leaked]}"
    print(f"Checked {len(ids)} GUIDs, both URP defaults and {len(native)} native-only assets")


if __name__ == "__main__":
    check_assets()
