import os
import re
import shutil
import subprocess
import sys
import tempfile
from pathlib import Path

example = Path(__file__).resolve().parent
root = example.parents[2]
game = Path(os.environ.get("SIMS_GAME_DIR", root / "runtime/game")).resolve()
app = root / "Plumbob Engine.app/Contents/MacOS/SimsSDL"
output = root / "logs/savings"
env = dict(os.environ, DOTNET_CLI_HOME=str(root / "runtime/dotnet"), NUGET_PACKAGES=str(root / "runtime/nuget"))


def run(logfile, *args):
    with logfile.open("w") as log:
        proc = subprocess.run([app, *args], cwd=root, env=env, stdout=log, stderr=subprocess.STDOUT, timeout=240)
    text = logfile.read_text()
    if proc.returncode or "script failed" in text or "Unhandled exception" in text:
        raise RuntimeError(f"See {logfile}\n{text[-1000:]}")
    return text


def verify(work, scale):
    folder = output / str(scale)
    folder.mkdir(parents=True, exist_ok=True)
    data = work / str(scale)
    args = ["--game", game, "--data-root", data, "--packs", work / "packs"]
    run(folder / "trust.log", *args, "--trust-plugin", "example.savings")

    def session(name, mode, number, factor, commands):
        script = folder / f"{name}.script"
        script.write_text(commands + "quit\n")
        return run(folder / f"{name}.log", *args, mode, number, "--no-audio", "--width", "1280",
                   "--height", "958", "--scale", str(factor), "--script", script)

    script = """autodismiss
waitfor lot
waitfor quiet
autodismiss off
cursor off
key p
centresim 2
wait 10
clicksim 2
waitfor menu 600
choose Savings
wait 6
choose Show Shortcuts
wait 24
controls
control Track savings
move 120 125
wait 24
controls
shot @/pinned.png
hover Track savings
wait 60
shot @/hover.png
control Show funds
move 120 125
wait 24
controls
shot @/funds.png
control Check progress
waitfor panel 300
controls
key escape
wait 24
control Set savings goal
waitfor panel 300
controls
control A new sofa
key delete
type Piano
key enter
wait 18
key escape
wait 24
controls
shot @/changed.png
key f2
wait 30
controls
key f1
wait 30
controls
control Close Shortcuts
wait 12
controls
shot @/tracker.png
control Close Savings
wait 12
controls
clicksim 2
waitfor menu 300
choose Savings
wait 6
choose Choose Goal
waitfor panel 300
wait 12
control name scroll down
wait 8
control A swimming pool
wait 14
control Custom amount
hover §2,500
wait 14
shot @/menu.png
key escape
wait 6
control Custom amount
control §2,500
wait 18
control Still to save
move 120 125
wait 20
controls
shot @/plans.png
key escape
wait 12
clicksim 2
waitfor menu 300
choose Savings
wait 6
choose Set Goal
waitfor panel 300
wait 12
controls
shot @/result.png
key escape
wait 6
"""
    if scale == 2.3:
        script = script.replace("hover Track savings", """press 1261 917
wait 8
shot @/pressed.png
dragmove 100 120
release 100 120
wait 8
hover Track savings""")
    log = session("session", "--house", "5", scale, script.replace("@", str(folder)))
    groups = re.findall(r"script [0-9]+: controls\n((?:SimsSDL: (?:panel bounds|control): .*\n)+)", log)
    pinned = [("Close Shortcuts at" in g, "Close Savings at" in g) for g in groups]
    expected = [(True, False), (True, True), (True, True), (False, False), (False, False),
                (True, True), (False, False), (True, True), (False, True), (False, False), (False, False), (False, False)]
    if pinned != expected or "Piano at" not in groups[5] or groups[1] == groups[2]:
        raise AssertionError(f"Unexpected HUD state at {scale}: {pinned}. See {folder / 'session.log'}")
    if "A swimming pool at" not in groups[-2] or "§2,500 at" not in groups[-1]:
        raise AssertionError(f"Goal selections failed at {scale}. See {folder / 'session.log'}")
    print(f"{scale}  List, dropdown, radio, HUD shortcuts, bindings, edit, mode switching, close and lot clicks passed", flush=True)


if __name__ == "__main__":
    if not game.is_dir() or not app.is_file():
        raise SystemExit("Build Plumbob Engine.app and set SIMS_GAME_DIR to the game installation.")
    output.mkdir(parents=True, exist_ok=True)
    with tempfile.TemporaryDirectory(prefix="plumbob-savings-") as directory:
        work = Path(directory)
        pack = work / "packs/savings"
        shutil.copytree(example / "pack", pack)
        (pack / "files").mkdir(exist_ok=True)
        run(output / "build.log", "--build-pack", pack, "--pack-source", example)
        for scale in map(float, sys.argv[1:] or ["1.65", "2.3", "3.1"]):
            verify(work, scale)
