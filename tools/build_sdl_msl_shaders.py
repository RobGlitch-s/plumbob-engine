#!/usr/bin/env python3
from pathlib import Path
import json
import re
import shutil
import subprocess
import sys

sys.path.insert(0, str(Path(__file__).resolve().parent / "checks"))
from check_sdl_metal_bindings import check


def find_metal():
    if sys.platform != "darwin" or not shutil.which("xcrun"):
        return False
    return subprocess.run(["xcrun", "-sdk", "macosx", "-f", "metal"], capture_output=True).returncode == 0


if len(sys.argv) > 2 or (len(sys.argv) == 2 and sys.argv[1].startswith("-")):
    raise SystemExit("Usage: build_sdl_msl_shaders.py [SHADERS_DIR]")
directory = Path(sys.argv[1]) if len(sys.argv) == 2 else Path(__file__).resolve().parents[1] / "native/SimsSDL/Shaders"
if not directory.is_dir():
    raise SystemExit(f"Shader directory does not exist: {directory}")
has_metal = find_metal()
if not has_metal:
    print("Metal toolchain not found; skipping .metallib (run `xcodebuild -downloadComponent MetalToolchain`)", file=sys.stderr)
for source in sorted(directory.glob("*.spv")):
    reflection = json.loads(subprocess.check_output(["spirv-cross", str(source), "--reflect"], text=True))
    command = ["spirv-cross", str(source), "--msl", "--msl-version", "20100"]
    if not reflection.get("ssbos"):
        command.append("--msl-decoration-binding")
    output = subprocess.check_output(command, text=True)
    output = "\n".join(line.rstrip() for line in output.splitlines()).rstrip() + "\n"
    problems = check(source, output)
    if problems:
        raise RuntimeError("\n".join(problems))
    if source.name.endswith(".vert.spv") and any(block["name"] == "Quad" for block in reflection.get("ubos", [])):
        assert re.search(r"constant Quad& quad \[\[buffer\(0\)\]\]", output), source
        if reflection.get("ssbos"):
            assert re.search(r"const device Vertices& \w+ \[\[buffer\(1\)\]\]", output), source
    msl = source.with_suffix(".msl")
    msl.write_text(output)
    metallib = source.with_suffix(".metallib")
    if has_metal:
        subprocess.run(["xcrun", "-sdk", "macosx", "metal", "-x", "metal", "-mmacosx-version-min=14.0",
                        "-o", str(metallib), str(msl)], check=True)
    else:
        metallib.unlink(missing_ok=True)
    print(msl.name)
