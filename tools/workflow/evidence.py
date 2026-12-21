import hashlib
import subprocess

from build import NATIVE, OUTPUT, PACKS, ROOT, digest, pack_paths, verify_pack


def sources():
    files = subprocess.run(["git", "ls-files", "-z", "--cached", "--others", "--exclude-standard",
                            "--", "native", "PlumbobEngine.sln", "Directory.Build.*", "global.json",
                            "packs/*/pack.json", "tools/dev", "tools/workflow", "tools/checks/check_sdl*",
                            "tools/build*", "tools/test_native.command"], cwd=ROOT, capture_output=True)
    if files.returncode:
        return None
    paths = sorted(set(files.stdout.decode("utf-8", "surrogateescape").split("\0")) - {""})
    content = hashlib.sha256()
    for path in paths:
        file = ROOT / path
        if path != "tools/dev" and file.suffix.lower() not in {
            ".cs", ".csproj", ".props", ".targets", ".html", ".json", ".sln", ".frag", ".vert",
            ".glsl", ".cpp", ".h", ".resx", ".plist", ".command", ".sh", ".py"
        }:
            continue
        if file.is_file():
            content.update(path.encode("utf-8", "surrogateescape") + b"\0" + digest(file).encode())
    return content.hexdigest()


def revision():
    git = subprocess.run(["git", "rev-parse", "HEAD"], cwd=ROOT, capture_output=True, text=True)
    return git.stdout.strip() if not git.returncode else None


def artifacts(app):
    files = [app, NATIVE / "SimsEngine.Tests" / OUTPUT / "SimsEngine.Tests.dll"]
    for assembly in ("SimsSDL", "SimsEngine", "SimsSimulation", "SimsPluginApi"):
        files.append(app.parent / (assembly + ".dll"))
    for name in PACKS:
        _, folder, target, _ = pack_paths(name)
        files.extend([target, folder / "plugin/resources.json"])
    return {str(file.relative_to(ROOT)): digest(file) for file in files if file.is_file()}


def finish(run, app):
    if run.data.get("sources") != sources():
        raise ValueError("Source files changed during the job. Rerun this command with the current files.")
    if run.data["artifacts"] != artifacts(app):
        raise ValueError("Built files changed during the job. Rerun this command with the current files.")
    for name in PACKS:
        verify_pack(name)
