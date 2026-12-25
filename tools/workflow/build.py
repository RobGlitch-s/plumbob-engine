import hashlib
import json
from pathlib import Path
import shutil
import sys
import tempfile

from guard import ROOT, STATE

NATIVE = ROOT / "native"
OUTPUT = Path("bin/Release/net9.0")
CLIENT = NATIVE / "SimsSDL" / OUTPUT / "SimsSDL"
APP = ROOT / "Plumbob Engine.app"
SIGNED = APP / "Contents/MacOS/SimsSDL"
SHADERS = NATIVE / "SimsSDL/Shaders"
TOOLS = ROOT / "tools"
PACKS = {
    "cc-browser": "CcBrowser", "smart-free-will": "SmartFreeWill", "generations": "Generations",
    "lighting": "Lighting", "seasons": "Seasons",
}


def digest(file):
    return hashlib.sha256(file.read_bytes()).hexdigest()


def fingerprint(paths):
    files = sorted({f for p in paths for f in (p.rglob("*") if p.is_dir() else [p])
                    if f.is_file() and f.name not in {".DS_Store", ".gitkeep"}})
    data = [(str(f), digest(f)) for f in files]
    return hashlib.sha256(json.dumps(data).encode()).hexdigest()


def seal_data(files):
    result = {}
    for file in files.rglob("*"):
        if not file.is_file() or file.name.lower() in {".ds_store", ".gitkeep"}:
            continue
        key = file.relative_to(files).as_posix().lower()
        if key in result:
            raise ValueError(f"Case collision in {files}: {key}")
        result[key] = digest(file)
    return result


def pack_paths(name):
    source = NATIVE / "Plugins" / PACKS[name]
    folder = ROOT / "packs" / name
    manifest = json.loads((folder / "pack.json").read_text())
    assembly = folder / manifest["plugin"]["assembly"]
    if assembly.resolve().parent != (folder / "plugin").resolve():
        raise ValueError(f"Unexpected plugin destination: {assembly}")
    return source, folder, assembly, folder / "files/Downloads" / manifest["id"] / "shaders"


def verify_pack(name):
    source, folder, target, _ = pack_paths(name)
    if digest(source / OUTPUT / target.name) != digest(target):
        raise ValueError(f"Stale plugin assembly for {name}")
    manifest = folder / "plugin/resources.json"
    expected = seal_data(folder / "files")
    if (expected or manifest.exists()) and json.loads(manifest.read_text()) != expected:
        raise ValueError(f"Stale resource manifest for {name}")


def replace_if_different(source, destination):
    if destination.exists() and digest(source) == digest(destination):
        return
    with tempfile.NamedTemporaryFile(dir=destination.parent, delete=False) as tmp:
        path = Path(tmp.name)
    try:
        shutil.copy2(source, path)
        path.replace(destination)
    finally:
        path.unlink(missing_ok=True)


def shader_state():
    common = [TOOLS / f for f in ("build_sdl_shaders.sh", "build_sdl_msl_shaders.py",
              "build_sdl_hlsl_shaders.py", "checks/check_sdl_metal_bindings.py")]
    common.append(NATIVE / "SimsSDL/Client/PackTool.cs")
    state = {"core": fingerprint([*common, SHADERS])}
    for name in PACKS:
        source, folder, _, outputs = pack_paths(name)
        if (source / "Shaders").is_dir():
            state[name] = fingerprint([*common, source / "Shaders", outputs, folder / "shaders-hlsl",
                                       SHADERS / "sdl", SHADERS / "hlsl"])
    return state


def build(run, signed=False):
    cache = STATE / f"shaders-{sys.platform}.json"
    try:
        previous = json.loads(cache.read_text())
    except (OSError, ValueError):
        previous = {}
    if signed:
        run("Signed build", TOOLS / "build_all.command")
        run("Check signature", "codesign", "--verify", "--deep", "--strict", APP)
    else:
        current = shader_state()
        if current["core"] != previous.get("core"):
            run("Core shaders", TOOLS / "build_sdl_shaders.sh")
        run("Build solution", "dotnet", "build", "PlumbobEngine.sln", "-c", "Release", "-m:1",
            "--disable-build-servers", "-p:EnableWindowsTargeting=true", "-p:NuGetAudit=false",
            "-nologo", "-clp:ErrorsOnly")
        for name in PACKS:
            source, folder, target, _ = pack_paths(name)
            if name in current and (current[name] != previous.get(name) or current["core"] != previous.get("core")):
                run(f"Build {name}", CLIENT, "--build-pack", folder, "--pack-source", source)
                continue
            replace_if_different(source / OUTPUT / target.name, target)
            deps = target.with_suffix(".deps.json")
            if deps.exists():
                replace_if_different(source / OUTPUT / deps.name, deps)
            manifest = target.parent / "resources.json"
            if seal_data(folder / "files") != (json.loads(manifest.read_text()) if manifest.exists() else {}):
                run(f"Seal {name}", CLIENT, "--seal-pack", folder)
    for name in PACKS:
        verify_pack(name)
    cache.write_text(json.dumps(shader_state(), indent=2))
    print("Verified five plugin assemblies and resource manifests.", flush=True)
    return SIGNED if signed else CLIENT
