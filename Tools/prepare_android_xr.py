"""Prepare an isolated Android XR Unity project from the current Save Muse! sources."""
import argparse
import hashlib
import json
from pathlib import Path
import re
import shutil
import tempfile
import urllib.request

PACKAGE = "com.unity.xr.androidxr-openxr"
ARCHIVE = f"{PACKAGE}-1.5.1.tgz"
SHA256 = "68e63cf3fedf0eea2ad61834eb57a4aa84c55f9c7977c721f8c477fb4c0538b8"


def prepare(source, stage):
    assets = stage / "Assets"
    assets.mkdir(parents=True)
    for folder in ("Runeveil", "RuneveilContracts", "Settings", "XR"):
        shutil.copytree(source / "Assets" / folder, assets / folder)
        shutil.copy2(source / "Assets" / (folder + ".meta"), assets)
    for name in ("InputSystem_Actions.inputactions", "InputSystem_Actions.inputactions.meta"):
        shutil.copy2(source / "Assets" / name, assets)
    shutil.copytree(source / "ProjectSettings", stage / "ProjectSettings",
                    ignore=shutil.ignore_patterns("Packages"))
    # The Android XR scene is created by the Editor. Keep the loader configuration
    # but don't open Meta sample scenes that are absent from this project.
    scene_list = stage / "ProjectSettings/EditorBuildSettings.asset"
    scene_list.write_text(re.sub(r"(?ms)^  m_Scenes:.*?(?=^  m_configObjects:)",
                                 "  m_Scenes: []\n", scene_list.read_text(), count=1))

    packages = stage / "Packages"
    packages.mkdir()
    manifest = json.loads((source / "Packages/manifest.json").read_text())
    del manifest["dependencies"]["com.meta.xr.sdk.interaction.ovr"]
    with urllib.request.urlopen(f"https://packages.unity.com/{PACKAGE}/-/{ARCHIVE}", timeout=60) as response:
        data = response.read()
    if hashlib.sha256(data).hexdigest() != SHA256:
        raise ValueError("Unity Android XR 1.5.1 archive failed its integrity check")
    (packages / ARCHIVE).write_bytes(data)
    manifest["dependencies"][PACKAGE] = "file:" + ARCHIVE
    (packages / "manifest.json").write_text(json.dumps(manifest, indent=2) + "\n")

    settings = stage / "ProjectSettings/ProjectSettings.asset"
    text = settings.read_text()
    marker = "  scriptingDefineSymbols:\n    Android: "
    if text.count(marker) != 1:
        raise ValueError("Android scripting define configuration could not be identified")
    settings.write_text(text.replace(marker, marker + "RUNEVEIL_ANDROID_XR;"))


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("destination", type=Path)
    destination = parser.parse_args().destination.resolve()
    source = Path(__file__).resolve().parents[1]
    if destination.exists() or any(p in destination.parents for p in
                                   (source / "Assets", source / "Packages", source / "ProjectSettings")):
        parser.error("Choose a new staging directory outside Assets, Packages and ProjectSettings.")
    destination.parent.mkdir(parents=True, exist_ok=True)
    # Publish a complete snapshot so a failed package download can be retried at the same path.
    with tempfile.TemporaryDirectory(dir=destination.parent) as temporary:
        snapshot = Path(temporary) / "Project"
        prepare(source, snapshot)
        snapshot.rename(destination)
    print(destination)


if __name__ == "__main__":
    main()
