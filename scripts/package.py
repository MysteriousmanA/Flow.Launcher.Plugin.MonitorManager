"""Package a tested Release build for Flow Launcher. Run from the repository root."""
import hashlib
import json
import re
import sys
from pathlib import Path
from zipfile import ZIP_DEFLATED, ZipFile

build = Path("src/bin/Release/net9.0-windows10.0.19041.0")
manifest = build / "plugin.json"
meta = json.loads(manifest.read_bytes())
version = meta["Version"]
if not re.fullmatch(r"[0-9]+\.[0-9]+\.[0-9]+", version) or sys.argv[1:] != ["v" + version]:
    raise SystemExit("Pass a tag matching the plugin version, e.g. v0.5.4")

dll = build / meta["ExecuteFileName"]
deps = dll.with_suffix(".deps.json")
if f"{dll.stem}/{version}" not in json.loads(deps.read_bytes())["libraries"]:
    raise SystemExit("The built assembly and plugin.json versions differ")
if meta != json.loads(Path("src/plugin.json").read_bytes()):
    raise SystemExit("Rebuild the plugin before packaging")

archive = Path("artifacts") / f"MonitorManager-{version}.zip"
archive.parent.mkdir(exist_ok=True)
with ZipFile(archive, "w", ZIP_DEFLATED) as package:
    for file in (manifest, build / meta["IcoPath"], dll, deps, Path("LICENSE")):
        package.write(file, file.name)

print(f"{hashlib.sha256(archive.read_bytes()).hexdigest()}  {archive}")
