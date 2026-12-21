import os
import re
import shutil
import subprocess
import sys
import tempfile
from pathlib import Path

from PIL import Image, ImageChops

example = Path(__file__).resolve().parent
root = example.parents[2]
game = Path(os.environ.get("SIMS_GAME_DIR", root / "runtime/game")).resolve()
app = root / "Plumbob Engine.app/Contents/MacOS/SimsSDL"
output = root / "logs/confirmation"
env = dict(os.environ, DOTNET_CLI_HOME=str(root / "runtime/dotnet"), NUGET_PACKAGES=str(root / "runtime/nuget"))


def run(logfile, *args):
    with logfile.open("w") as log:
        proc = subprocess.run([app, *args], cwd=root, env=env, stdout=log, stderr=subprocess.STDOUT, timeout=240)
    text = logfile.read_text()
    if proc.returncode or "script failed" in text or "Unhandled exception" in text:
        raise RuntimeError(f"See {logfile}\n{text[-1000:]}")
    return text


def capture(label, answer, hover="OK", edit=False, follow=False):
    typing = f"type Rexx\nkey backspace\nwait 4\nshot {label}-edited.png\n" if edit else ""
    return f"""waitfor dialog 300
centerground 0 0
centerground 4 20
move 120 125
wait 12
controls
shot {label}.png
{typing}hover {hover}
wait 8
shot {label}-hover.png
control {answer}
{"" if follow else "waitfor nodialog 300"}
wait 12
"""


def menu(choice, category="Dialog Examples"):
    return f"""centresim 2
wait 10
clicksim 2
waitfor menu 600
choose {category}
wait 6
choose {choice}
"""


def compare(folder, scale, name, frames, button_names):
    if len(frames) != 3 or len(set(frames)) != 1 or tuple(b[0] for b in frames[0][1]) != button_names:
        raise AssertionError(f"{name} dialog or button positions differ: {frames}")
    rect = frames[0][0]
    if rect[2] <= rect[0] or rect[3] <= rect[1]:
        raise AssertionError(f"Empty dialog at {rect}")

    def pixels(src, suffix):
        with Image.open(folder / f"{name}{src}{suffix}.png") as image:
            return image.crop(rect).convert("RGB")

    suffixes = ["", "-edited", "-hover"] if name == "name-" else ["", "-hover"]
    previous = None
    for suffix in suffixes:
        original = pixels("reference", suffix)
        if previous is not None and ImageChops.difference(original, previous).getbbox() is None:
            raise AssertionError(f"{suffix} did not change {name}reference")
        previous = original
        for label in ["code", "json"]:
            diff = ImageChops.difference(original, pixels(label, suffix))
            mismatch = diff.getbbox()
            print(f"{scale}  {name}{label}{suffix}  {original.width} × {original.height}  "
                  f"{'mismatch ' + str(mismatch) if mismatch else '0 different pixels'}", flush=True)
            if mismatch:
                raise AssertionError(f"Dialog differs in {folder}")


def compare_guides(folder, scale, log):
    states = ["short", "long", "checked", "collapsed"]
    bounds = [tuple(round(float(n)) for n in match.split(",")) for match in
              re.findall(r"panel bounds: ([0-9.,]+)\n(?:SimsSDL: control: .*\n)+SimsSDL: script \d+: shot .*guide-", log)]
    if len(bounds) != 8 or bounds[:4] != bounds[4:]:
        raise AssertionError(f"Expected matching C# and JSON window bounds, got {bounds}")
    short, long, checked, collapsed = bounds[:4]
    if short != collapsed or long != checked or long[1] >= short[1] or long[3] <= short[3]:
        raise AssertionError(f"Changing the message did not resize the guide correctly: {bounds}")
    captures = {}
    for state, box in zip(states, bounds[:4]):
        def read(source):
            with Image.open(folder / f"guide-{source}-{state}.png") as image:
                return image.crop(box).convert("RGB")
        captures[state] = read("code")
        mismatch = ImageChops.difference(captures[state], read("json")).getbbox()
        if mismatch:
            raise AssertionError(f"{state} guide differs at {mismatch}")
    for before, after in [("long", "checked"), ("short", "collapsed")]:
        diff = ImageChops.difference(captures[before], captures[after]).getbbox()
        if not diff or diff[2] > captures[before].width / 2:
            raise AssertionError(f"Expected the checkbox to change on the left, got {diff}")
    print(f"{scale}  guide  {short[3] - short[1]} → {long[3] - long[1]} → {short[3] - short[1]} px  "
          "all four states matched", flush=True)


def verify(work, scale):
    folder = output / str(scale)
    folder.mkdir(parents=True, exist_ok=True)
    data = work / str(scale)
    args = ["--game", game, "--data-root", data, "--packs", work / "packs"]
    run(folder / "trust.log", *args, "--trust-plugin", "example.confirmation")

    def session(name, mode, number, factor, commands):
        script = folder / f"{name}.script"
        script.write_text(commands + "quit\n")
        return run(folder / f"{name}.log", *args, mode, number, "--no-audio", "--width", "1280",
                   "--height", "958", "--scale", str(factor), "--script", script)

    def geometry(log):
        frames = {}
        for match in re.finditer(r"dialog bounds: ([0-9.,]+)\n((?:SimsSDL: control: .*\n)+)", log):
            coords = tuple(round(round(float(x), 3)) for x in match[1].split(","))
            buttons = tuple(re.findall(r"control: (Yes|No|Cancel|OK|Money|Love|Male|Female) at ([0-9]+,[0-9]+)", match[2]))
            shot = re.search(r"script [0-9]+: shot (.+?)[.]png", log[match.end():])
            if shot:
                frames[Path(shot[1]).name] = (coords, buttons)
        return frames

    commands = """autodismiss
waitfor lot
waitfor quiet
autodismiss off
cursor off
key f5
wait 24
control Neighborhood
""" + capture(folder / "reference", "Cancel", "Yes") + """key f1
centre phone
wait 24
clickobject phone
waitfor menu
choose Call Cab...
wait 20
choose Explore Old Town
keep-speed 3
waitfor dialog 800
wait 12
""" + capture(folder / "ride-reference", "No", "Yes", follow=True) + capture(folder / "help-reference", "OK") + """keep-speed off
autodismiss
wait 24
waitfor quiet
autodismiss off
key p
objectdialog 5 DisplayFloorPetPen.iff 4113 7
""" + capture(folder / "name-reference", "OK", edit=True)
    commands += menu("From Code") + capture(folder / "code", "Yes", "Yes")
    commands += menu("From JSON") + capture(folder / "json", "No", "Yes")
    commands += menu("Pet Code") + capture(folder / "name-code", "OK", edit=True)
    commands += menu("Pet JSON") + capture(folder / "name-json", "OK", edit=True)
    commands += menu("Shuttle Code") + capture(folder / "help-code", "OK")
    commands += menu("Shuttle JSON") + capture(folder / "help-json", "OK")
    commands += menu("Responses") + "waitfor panel 300\nwait 10\ncontrol Name Album\nwaitfor dialog 300\nwait 10\ntype Test\nkey escape\nwaitfor nodialog 300\nwait 10\n"
    commands += menu("Responses") + "waitfor panel 300\nwait 12\ncontrols\nkey escape\n"
    for label, choice in [("code", "From Code"), ("json", "From JSON")]:
        commands += menu(choice, "Pet Guide") + """waitfor panel 300
centerground 0 0
centerground 4 20
"""
        for state, command in [("short", ""), ("long", "control Show details"), ("checked", "control I have everything"),
                               ("collapsed", "control Hide details")]:
            commands += f"""{command}
move 120 125
wait 18
controls
shot {folder}/guide-{label}-{state}.png
"""
        commands += "key escape\nwait 10\n"
    commands += "objectdialog 1 GenieLantern.iff 4113 1\n" + capture(folder / "wish-reference", "Love", "Money")
    commands += "objectdialog 5 DisplayFloorPetPen.iff 4113 34\n" + capture(folder / "adopt-reference", "Cancel", "Female")
    for language, label in [("Code", "code"), ("JSON", "json")]:
        commands += menu("Wish " + language, "More Dialogs") + capture(folder / f"wish-{label}", "Money" if label == "code" else "Love", "Money")
        commands += menu("Adoption " + language, "More Dialogs") + capture(folder / f"adopt-{label}", "Female" if label == "code" else "Cancel", "Female")
        commands += menu("Pickup " + language, "More Dialogs") + capture(folder / f"ride-{label}", "Yes" if label == "code" else "No", "Yes")
    commands += menu("Wish Code", "More Dialogs") + "waitfor dialog 300\nkey escape\nwaitfor nodialog 300\nwait 10\n"
    commands += menu("Responses") + "waitfor panel 300\nwait 12\ncontrols\nkey escape\n"
    commands += menu("Garden Club", "More Dialogs") + f"""waitfor dialog 300
wait 12
shot {folder}/club-start.png
control Start a club
wait 30
waitfor dialog 300
type Green Thumbs
wait 8
shot {folder}/club-name.png
key enter
wait 30
waitfor dialog 300
shot {folder}/club-done.png
control OK
waitfor nodialog 300
wait 12
"""
    commands += menu("Responses") + "waitfor panel 300\nwait 12\ncontrols\nkey escape\n"
    log = session("session", "--house", "5", scale, commands)
    frames = geometry(log)
    for name, buttons in [("", ("Yes", "No", "Cancel")), ("name-", ("OK",)), ("help-", ("OK",)),
                          ("ride-", ("Yes", "No")), ("wish-", ("Money", "Love")), ("adopt-", ("Male", "Female", "Cancel"))]:
        compare(folder, scale, name, [frames[name + label] for label in ["reference", "code", "json"]], buttons)
    choices = ["wish-code money", "adopt-code female", "ride-code yes", "wish-json love", "adopt-json cancel", "ride-json no", "wish-code cancel"]
    if "\n".join(choices) not in log or "club start\nclub-name submit Green Thumbs\nclub-done ok" not in log:
        raise AssertionError(f"Unexpected choices or follow-up dialogs in {folder / 'session.log'}")
    expected = ["code yes", "json no", "name-code submit Rex", "name-json submit Rex", "help-code ok", "help-json ok", "optional cancel"]
    if "\n".join(expected) not in log:
        raise AssertionError(f"Unexpected plugin responses in {folder / 'session.log'}")
    print(f"{scale}  all 17 responses matched", flush=True)
    compare_guides(folder, scale, log)


if __name__ == "__main__":
    if not game.is_dir() or not app.is_file():
        raise SystemExit("Build Plumbob Engine.app and set SIMS_GAME_DIR to the game installation.")
    output.mkdir(parents=True, exist_ok=True)
    with tempfile.TemporaryDirectory(prefix="plumbob-confirmation-") as directory:
        work = Path(directory)
        pack = work / "packs/confirmation"
        shutil.copytree(example / "pack", pack)
        (pack / "files").mkdir(exist_ok=True)
        run(output / "build.log", "--build-pack", pack, "--pack-source", example)
        for scale in map(float, sys.argv[1:] or ["1.65", "2.3", "3.1"]):
            verify(work, scale)
