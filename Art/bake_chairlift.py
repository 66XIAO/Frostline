"""Bake the downloaded Chairlift Kit viewer for the playable Unity trial."""
import json
from pathlib import Path
import subprocess
import zipfile
from PIL import Image

root = Path(__file__).resolve().parents[1]
with zipfile.ZipFile(root / "Builds/ThirdPartyAssets/chairlift-kit-all.zip") as archive:
    source = root / "Builds/resort-source"
    for name in archive.namelist():
        if any(part in name for part in ("/viewer/", "/glb/", "/textures/")):
            archive.extract(name, source)
kit = source / "chairlift-kit-all"
viewer = kit / "viewer"
(viewer / "package.json").write_text(json.dumps({
    "name": "three", "type": "module", "exports": {
        ".": "./vendor/three/three.module.js", "./addons/*": "./vendor/three/addons/*"}}))
image = Image.open(kit / "textures/Chairlift_Palette_Classic.png").convert("RGB")
(viewer / "palette.rgb").write_bytes(image.width.to_bytes(4, "little") +
    image.height.to_bytes(4, "little") + image.tobytes())
subprocess.run(["node", str(root / "Art/bake_chairlift.mjs"), str(viewer),
                str(root / "Assets/Resources/ChairliftMountain.bytes")], check=True)

