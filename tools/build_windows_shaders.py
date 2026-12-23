import hashlib
import os
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile

ROOT = Path(__file__).resolve().parents[1]


def fingerprint(files):
    digest = hashlib.sha256()
    for path in files:
        digest.update(path.name.encode() + b"\0")
        digest.update(hashlib.sha256(path.read_bytes()).digest())
    return digest.hexdigest()


def toolchain(dxc):
    system = Path(os.environ["SystemRoot"]) / "System32"
    libraries = [dxc.with_name(name) for name in ("dxcompiler.dll", "dxil.dll")]
    return fingerprint([Path(__file__), ROOT / "native/SimsSDL/Interop/DxbcCompiler.cs",
                        system / "d3dcompiler_47.dll", dxc, *libraries])


def valid(files):
    for path, chunk in zip(files, (b"SHEX", b"DXIL")):
        if not path.is_file():
            return False
        data = path.read_bytes()
        if not data.startswith(b"DXBC") or chunk not in data:
            return False
    return True


def build(client, dxc, source, output, cache):
    output.mkdir(parents=True, exist_ok=True)
    inputs = sorted(source.glob("*.hlsl"))
    if not inputs:
        raise ValueError(f"No shaders in {source}")
    if cache:
        cache = cache / toolchain(dxc)
    with tempfile.TemporaryDirectory() as folder:
        pending = Path(folder)
        misses = {}
        for shader in inputs:
            files = [output / (shader.stem + ext) for ext in (".dxbc", ".dxil")]
            entry = cache / fingerprint([shader]) if cache else None
            if entry:
                saved = [entry / path.name for path in files]
                stamp = entry / "sha256"
                if valid(saved) and stamp.is_file() and stamp.read_bytes() == fingerprint(saved).encode():
                    for path in saved:
                        shutil.copyfile(path, output / path.name)
                    continue
            shutil.copyfile(shader, pending / shader.name)
            misses[shader] = (files, entry)

        print(f"{source}: {len(inputs) - len(misses)} cached, {len(misses)} to compile", flush=True)
        if not misses:
            return
        subprocess.run([client, "--compile-dxbc", pending, pending], check=True)
        for shader, (files, entry) in misses.items():
            profile = "vs_6_0" if shader.stem.endswith(".vert") else "ps_6_0"
            built = [pending / path.name for path in files]
            subprocess.run([dxc, "-T", profile, "-E", "main", "-O3", "-Fo", built[1], shader], check=True)
            if not valid(built):
                raise ValueError(f"Invalid Direct3D output for {shader.name}")
            for path in built:
                shutil.copyfile(path, output / path.name)
            if entry:
                entry.mkdir(parents=True, exist_ok=True)
                for path in built:
                    shutil.copyfile(path, entry / path.name)
                (entry / "sha256").write_bytes(fingerprint(built).encode())


if __name__ == "__main__":
    if sys.argv[1] == "--toolchain":
        print(toolchain(Path(sys.argv[2])))
    else:
        directory = os.environ.get("PLUMBOB_SHADER_CACHE")
        build(*map(Path, sys.argv[1:]), Path(directory) if directory else None)
