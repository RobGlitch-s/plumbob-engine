#!/usr/bin/env python3
"""Validate standalone macOS, Windows, and Linux release bundles for Plumbob Engine."""

from __future__ import annotations

import argparse
import hashlib
import json
import shutil
import subprocess
import sys
from pathlib import Path

GAME_ASSET_EXTENSIONS = {
    ".bmf",
    ".cfp",
    ".cmx",
    ".fam",
    ".far",
    ".iff",
    ".pub",
    ".skn",
    ".spf",
    ".utk",
    ".xa",
}
IGNORED_HASH_NAMES = {".ds_store", "thumbs.db", "desktop.ini"}
FORBIDDEN_BUNDLE_EXTENSIONS = {".log", ".pdb", ".dsym"}


def sha256_file(path: Path) -> str:
    digest = hashlib.sha256()
    with path.open("rb") as handle:
        for chunk in iter(lambda: handle.read(1024 * 1024), b""):
            digest.update(chunk)
    return digest.hexdigest()


def collect_game_hashes(game_dirs: list[Path]) -> dict[str, str]:
    hashes: dict[str, str] = {}
    for game_dir in game_dirs:
        if not game_dir.is_dir():
            continue
        for item in game_dir.rglob("*"):
            if not item.is_file():
                continue
            if item.name.lower() in IGNORED_HASH_NAMES or item.stat().st_size == 0:
                continue
            hashes.setdefault(sha256_file(item), str(item))
    return hashes


def detect_platform(bundle: Path, platform_arg: str) -> str:
    if platform_arg != "auto":
        return platform_arg
    if bundle.suffix == ".app" or (bundle / "Contents" / "MacOS").is_dir():
        return "macos"
    if (bundle / "SimsSDL.exe").is_file() or (bundle / "SDL3.dll").is_file():
        return "windows"
    if (bundle / "SimsSDL").is_file() or (bundle / "libSDL3.so.0").is_file():
        return "linux"
    raise SystemExit(f"Could not detect bundle platform for: {bundle}")


def require_file(path: Path, label: str) -> None:
    if not path.is_file():
        raise SystemExit(f"Missing {label}: {path}")


def require_license_files(path: Path) -> None:
    for name in ("LICENSE", "NOTICE.md"):
        require_file(path / name, name)


def require_non_empty_shaders(path: Path, label: str) -> None:
    if not path.is_dir():
        raise SystemExit(f"Missing {label}: {path}")
    has_compiled = any(
        item.is_file() and item.suffix in {".msl", ".spv"} for item in path.iterdir()
    )
    if not has_compiled:
        raise SystemExit(f"Missing compiled shaders (.msl/.spv) in {label}: {path}")


def require_metallibs(path: Path, label: str) -> None:
    missing = sorted(item.stem for item in path.glob("*.msl") if not item.with_suffix(".metallib").is_file())
    if missing:
        raise SystemExit(f"Missing precompiled .metallib shaders in {label} ({path}): {missing}")


def require_direct3d_shaders(shaders: Path) -> None:
    sources = list(shaders.glob("*.spv"))
    if not sources:
        raise SystemExit(f"Missing SPIR-V shaders in {shaders}")
    for source in sources:
        for extension, chunk in ((".dxil", b"DXIL"), (".dxbc", b"SHEX")):
            path = source.with_suffix(extension)
            require_file(path, "Direct3D shader")
            data = path.read_bytes()
            if data[:4] != b"DXBC" or chunk not in data:
                raise SystemExit(f"Invalid Direct3D shader: {path}")


def require_bundled_packs(packs_dir: Path, require_direct3d: bool = False, require_metallib: bool = False) -> None:
    plugin_dlls = {
        "lighting": "LocalLighting.dll",
        "seasons": "LocalSeasons.dll",
    }
    for pack_name in ("lighting", "seasons"):
        pack_dir = packs_dir / pack_name
        require_file(pack_dir / "pack.json", f"bundled {pack_name} pack.json")
        require_file(pack_dir / "plugin" / plugin_dlls[pack_name], f"bundled {pack_name} plugin dll")
        shaders = pack_dir / "files" / "Downloads" / f"local.{pack_name}" / "shaders"
        require_non_empty_shaders(shaders, f"bundled {pack_name} shaders")
        if require_metallib:
            require_metallibs(shaders, f"bundled {pack_name} pack")
        if require_direct3d:
            require_direct3d_shaders(shaders)

    cc_browser_dir = packs_dir / "cc-browser"
    require_file(cc_browser_dir / "pack.json", "bundled cc-browser pack.json")
    require_file(cc_browser_dir / "plugin" / "LocalCcBrowser.dll", "bundled cc-browser plugin dll")

    generations_dir = packs_dir / "generations"
    require_file(generations_dir / "pack.json", "bundled generations pack.json")
    require_file(generations_dir / "plugin" / "LocalGenerations.dll", "bundled generations plugin dll")

    check_sealed_resources(packs_dir)

    smart_fw_dir = packs_dir / "smart-free-will"
    require_file(smart_fw_dir / "pack.json", "bundled smart-free-will pack.json")
    require_file(smart_fw_dir / "plugin" / "LocalSmartFreeWill.dll", "bundled smart-free-will plugin dll")



def check_sealed_resources(packs_dir: Path) -> None:
    for manifest in packs_dir.glob("*/plugin/resources.json"):
        files = manifest.parent.parent / "files"
        present = {item.relative_to(files).as_posix().lower(): item for item in files.rglob("*") if item.is_file()}
        for name, digest in json.loads(manifest.read_text(encoding="utf-8")).items():
            if name not in present or sha256_file(present[name]) != digest:
                raise SystemExit(f"Pack resource is missing or differs from its sealed digest: {files / name}")


def check_plugin_api_version(api_dll: Path) -> None:
    data = api_dll.read_bytes()
    if b"\x071.0.0.0" not in data:
        raise SystemExit(
            f"SimsPluginApi.dll must keep AssemblyVersion/FileVersion 1.0.0.0 so sealed plugins bind cleanly: {api_dll}"
        )


def own_generations_hashes(bundle: Path) -> dict[Path, str]:
    own: dict[Path, str] = {}
    for manifest in bundle.rglob("Packs/generations/plugin/resources.json"):
        files = manifest.parent.parent / "files"
        hashes = json.loads(manifest.read_text(encoding="utf-8"))
        nursery = files / "Downloads" / "local.generations"
        objects = ("blocks", "crib", "highchair", "playmat", "sorter", "trainer", "tub", "walker")
        for item in [*files.rglob("gen-*.cfp"), *(nursery / f"family-{name}.iff" for name in objects)]:
            if item.suffix == ".iff" and (not item.is_file() or item.read_bytes()[64:68] != b"PVAR"):
                continue
            digest = hashes.get(item.relative_to(files).as_posix().lower())
            if digest is not None:
                own[item] = digest
    return own


def check_common(bundle: Path, game_dirs: list[Path]) -> None:
    if not bundle.is_dir():
        raise SystemExit(f"Release bundle directory not found: {bundle}")

    game_hashes = collect_game_hashes(game_dirs)
    generations_files = own_generations_hashes(bundle)
    for item in bundle.rglob("*"):
        if not item.is_file():
            continue
        name = item.name
        if item.suffix.lower() in GAME_ASSET_EXTENSIONS and generations_files.get(item) != sha256_file(item):
            raise SystemExit(f"Original game asset extension leaked into bundle: {item}")
        if item.suffix.lower() in FORBIDDEN_BUNDLE_EXTENSIONS:
            raise SystemExit(f"Forbidden debug/log artifact leaked into bundle: {item}")
        if game_hashes and name.lower() not in IGNORED_HASH_NAMES and item.stat().st_size > 0:
            match = game_hashes.get(sha256_file(item))
            if match is not None:
                raise SystemExit(f"Original game file leaked into bundle: {item} (matches {match})")


def check_otool_dependencies(binary: Path) -> None:
    otool_bin = shutil.which("otool") or shutil.which("llvm-otool") or shutil.which("llvm-otool-18")
    if not otool_bin:
        raise SystemExit("Missing otool / llvm-otool to inspect Mach-O dependencies")
    result = subprocess.run(
        [otool_bin, "-L", str(binary)],
        check=True,
        capture_output=True,
        text=True,
    )
    lines = [line.strip().split(" (", 1)[0] for line in result.stdout.splitlines()[1:] if line.strip()]
    for dep in lines:
        if dep.startswith("/opt/homebrew/") or dep.startswith("/usr/local/") or "@@HOMEBREW" in dep:
            raise SystemExit(f"Non-portable dependency in {binary}: {dep}")


def check_macos(bundle: Path) -> None:
    contents = bundle / "Contents"
    macos_dir = contents / "MacOS"
    exe = macos_dir / "SimsSDL"
    sdl_dylib = contents / "Frameworks" / "libSDL3.0.dylib"
    shaders_dir = contents / "Resources" / "Shaders"

    require_file(contents / "Info.plist", "Info.plist")
    require_license_files(contents / "Resources")
    require_file(exe, "macOS executable (SimsSDL)")
    require_file(contents / "Resources" / "AppIcon.icns", "AppIcon.icns")
    require_non_empty_shaders(shaders_dir, "bundled Shaders directory")
    require_metallibs(shaders_dir, "bundled Shaders directory")
    require_bundled_packs(contents / "Resources" / "Packs", require_direct3d=False, require_metallib=True)
    require_file(sdl_dylib, "bundled libSDL3.0.dylib")

    for entry in macos_dir.iterdir():
        if entry.is_dir():
            raise SystemExit(f"Unexpected directory inside Contents/MacOS (breaks codesign): {entry}")

    for name in (
        "SimsSDL.dll",
        "SimsSDL.deps.json",
        "SimsSDL.runtimeconfig.json",
        "SimsSimulation.dll",
        "SimsEngine.dll",
        "SimsPluginApi.dll",
        "libhostfxr.dylib",
    ):
        require_file(macos_dir / name, f"macOS runtime file {name}")
    check_plugin_api_version(macos_dir / "SimsPluginApi.dll")

    for mach in (exe, sdl_dylib):
        file_out = subprocess.run(["file", str(mach)], check=True, capture_output=True, text=True).stdout
        if "arm64" not in file_out and "aarch64" not in file_out:
            raise SystemExit(f"Expected arm64 Mach-O binary at {mach}, got: {file_out.strip()}")
        check_otool_dependencies(mach)


def check_windows(bundle: Path) -> None:
    require_file(bundle / "SimsSDL.exe", "Windows executable")
    require_file(bundle / "SDL3.dll", "bundled SDL3.dll")
    require_license_files(bundle)
    shaders = bundle / "Shaders"
    require_non_empty_shaders(shaders, "Windows Shaders directory")
    require_file(bundle / "PlumbobD3D11.dll", "Direct3D 11 renderer")
    require_direct3d_shaders(shaders)
    require_bundled_packs(bundle / "Packs", require_direct3d=True)

    for name in (
        "SimsSDL.dll",
        "SimsSDL.deps.json",
        "SimsSDL.runtimeconfig.json",
        "SimsSimulation.dll",
        "SimsEngine.dll",
        "SimsPluginApi.dll",
        "hostfxr.dll",
    ):
        require_file(bundle / name, f"Windows runtime file {name}")
    check_plugin_api_version(bundle / "SimsPluginApi.dll")


def check_linux(bundle: Path) -> None:
    require_file(bundle / "SimsSDL", "Linux executable")
    require_file(bundle / "libSDL3.so.0", "bundled libSDL3.so.0")
    require_license_files(bundle)
    require_non_empty_shaders(bundle / "Shaders", "Linux Shaders directory")
    require_bundled_packs(bundle / "Packs", require_direct3d=False)

    for name in (
        "SimsSDL.dll",
        "SimsSDL.deps.json",
        "SimsSDL.runtimeconfig.json",
        "SimsSimulation.dll",
        "SimsEngine.dll",
        "SimsPluginApi.dll",
        "libhostfxr.so",
    ):
        require_file(bundle / name, f"Linux runtime file {name}")
    check_plugin_api_version(bundle / "SimsPluginApi.dll")


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("bundle", type=Path, help="Path to Plumbob Engine.app or Windows/Linux dist directory")
    parser.add_argument("--platform", choices=("auto", "macos", "windows", "linux"), default="auto")
    parser.add_argument("--game", type=Path, action="append", default=[], help="Original Sims 1 game dir to verify zero overlap")
    args = parser.parse_args()

    platform = detect_platform(args.bundle, args.platform)
    check_common(args.bundle, args.game)
    if platform == "macos":
        check_macos(args.bundle)
    elif platform == "windows":
        check_windows(args.bundle)
    else:
        check_linux(args.bundle)
    print(f"Release bundle OK ({platform}): {args.bundle}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
