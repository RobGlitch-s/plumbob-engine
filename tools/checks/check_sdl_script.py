#!/usr/bin/env python3
"""Plays UI flows in the SimsSDL window with scripted input (`SimsSDL --script`) and keeps a screenshot of each step.

Builds nothing: build SimsSDL (`./tools/build_native_app.command`) first.
Do NOT set SDL_VIDEO_DRIVER=offscreen on macOS (Metal requires the native video driver). Screenshots of the installed game's art go to
logs/sdl-script/ (ignored by git); look at them to check what the player sees.

Flows:
  pie-first-frame  the first frame of a pie menu (before its head loads), then the head, for UI-42
  inventory     the Live panel's Inventory sub-panel: Gift button, sort buttons and item tiles for each sort
  house-panel   the Live panel's source-backed House size and square-foot readout
  old-town-bus  take the phone bus to lot 71 and check the family appears after loading
  old-town-save open lot 71 for editing and save from Options and on return to the map
  old-town-road take the shuttle to the Old Town pet shop and capture its street in two views
  pie-menu      open the household's control panel on load, click a Sim and show its pie menu
  plugin-panel  trust the example allowance pack, choose Allowance > Details on a child and open the plugin's panel
  catalog       every Buy category and Build tool: each thumbnail selects, including unaffordable items; then put a
                chair down turned with the . key and another turned by dragging, and check which way each faces
  build-tools   the wall tool's cursor before a stroke, a fence drawn by dragging, the error sound for a drag past
                the buildable area, then each terrain tool's cursor
  options       F5 options panel, its Graphics, Sound and Play pages, a Play checkbox, F1 back to live mode
  buy-rooms     F2 buy mode, a second click on the Buy button for room mode, the Kitchen room, and back to function mode
  modes         F2 buy mode and a catalog item's description box, F3 build mode, F1 live mode, Home to roofs, End to walls down, rotate and zoom out
  create-family from the neighborhood, Create a Family on a vacant lot, add two Sims and show their figures in the
                member slots
  map-switch    from the neighborhood to Downtown and back twice; the second round reuses each map's earlier export
                and must finish within 300 frames per switch
"""
import json, os, shutil, signal, subprocess, sys, tempfile, time
from dataclasses import dataclass
from pathlib import Path

root = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(root / "tools/workflow"))
from captures import dimensions
from guard import exclusive

def resolve_game_dir():
    candidates = []
    if env_dir := os.environ.get("SIMS_GAME_DIR"):
        return Path(env_dir)
    candidates.extend([
        root / "runtime/game",
        root / "The Sims 1",
        Path.home() / "Downloads/The Sims 1",
    ])
    for candidate in candidates:
        if candidate.is_dir():
            return candidate
    return candidates[0]

def build_env():
    extra_paths = [p for p in ("/opt/homebrew/bin", "/usr/local/bin", str(Path.home() / ".dotnet")) if os.path.isdir(p)]
    current_path = os.environ.get("PATH", "")
    merged_path = os.pathsep.join(extra_paths + ([current_path] if current_path else []))
    return {
        **os.environ,
        "PATH": merged_path,
        "SIMS_ENGINE": os.environ.get("SIMS_ENGINE", "native"),
        "DOTNET_CLI_HOME": str(root / "runtime/dotnet"),
        "DOTNET_ROLL_FORWARD": os.environ.get("DOTNET_ROLL_FORWARD", "Major"),
    }

game = resolve_game_dir()
app = root / "Plumbob Engine.app/Contents/MacOS/SimsSDL"
if not app.is_file():
    app = root / "native/SimsSDL/bin/Release/net9.0/osx-arm64/publish/SimsSDL"
app = Path(os.environ.get("PLUMBOB_CLIENT", app))
shots = Path(os.environ.get("PLUMBOB_SHOTS", root / "logs/sdl-script"))
pack_id = "local.example-allowance"
env = build_env()

@dataclass
class RunResult:
    returncode: int
    stdout: str
    stderr: str
    timed_out: bool = False

def run_app(cmd, run_env, timeout):
    proc = subprocess.Popen(
        cmd,
        stdout=subprocess.PIPE,
        stderr=subprocess.PIPE,
        text=True,
        env=run_env,
        start_new_session=True,
    )
    try:
        stdout, stderr = proc.communicate(timeout=timeout)
        return RunResult(proc.returncode, stdout or "", stderr or "", timed_out=False)
    except (subprocess.TimeoutExpired, KeyboardInterrupt) as error:
        try:
            os.killpg(proc.pid, signal.SIGKILL)
        except ProcessLookupError:
            pass
        except OSError:
            proc.kill()
        try:
            stdout, stderr = proc.communicate(timeout=5)
        except subprocess.TimeoutExpired:
            proc.kill()
            stdout, stderr = proc.communicate()
        if isinstance(error, KeyboardInterrupt):
            raise
        return RunResult(-1, stdout or "", stderr or "", timed_out=True)

def diagonal_openings(flow, *placements):
    script = """
        autodismiss
        waitfor lot
        waitfor quiet
        key f3
        centerground 22 36
        wait 30
        control Walls and fences
        waitfor catalog 120
        control Wall Tool —
        control Walls up
        wait 40
        move 380 410
        waitfor cursor 120
        press 380 410
        dragmove 580 410
        dragmove 1040 410
        wait 20
        release 1040 410
        waitfor built 300
        wait 40
"""
    category = None
    for group, name, x in placements:
        if category:
            script += "        control Clear catalog search\n"
        if group != category:
            control = "key f2" if group == "Buy" else f"control {group}"
            script += f"        {control}\n        waitfor catalog 120\n"
            category = group
        script += f"""        control Search catalog
        type {name}
        wait 40
        key enter
        waitfor catalog 300
        wait 20
        move {x} 330
        waitfor placement valid 180
        click {x} 330
        waitfor built 300
        wait 30
        key escape
"""
    return script + """        move 200 400
        wait 20
        shot {shots}/@flow-front.png
        zoom near
        centerground 22 36
        wait 25
        shot {shots}/@flow-near.png
        zoom medium
        centerground 22 36
        wait 25
        shot {shots}/@flow-medium.png
        zoom far
        centerground 22 36
        wait 25
        shot {shots}/@flow-far.png
        zoom near
        key ,
        waitfor scene 200
        wait 40
        centerground 22 36
        wait 20
        shot {shots}/@flow-left.png
        key ,
        waitfor scene 200
        wait 40
        centerground 22 36
        wait 20
        shot {shots}/@flow-back.png
        key ,
        waitfor scene 200
        wait 40
        centerground 22 36
        wait 20
        shot {shots}/@flow-right.png
        quit
    """.replace("@flow", flow)

flows = {
    "portrait-select": """
        autodismiss
        waitfor lot
        waitfor quiet
        key p
        control Personality
        wait 5
        shot {shots}/portrait-select-initial.png
        control Select Bella
        key 1
        wait 20
        key p
        wait 5
        shot {shots}/portrait-select-bella.png
        control Select Cassandra
        wait 10
        shot {shots}/portrait-select-cassandra.png
        quit
    """,
    "sharp-faces": """
        autodismiss
        waitfor lot
        waitfor quiet
        control Select Mortimer
        wait 20
        control Relationships
        wait 40
        shot {shots}/sharp-faces-relationships.png
        quit
    """,
    "sharp-faces-queue": """
        autodismiss
        waitfor lot
        waitfor quiet
        control Select Mortimer
        wait 20
        clicksim 1
        waitfor menu 200
        choose Invite Downtown
        wait 25
        shot {shots}/sharp-faces-queue.png
        quit
    """,
    "sharp-faces-7": """
        autodismiss
        waitfor lot
        waitfor quiet
        control Select Bob
        wait 200
        shot {shots}/sharp-faces-7-panel.png
        control Relationships
        wait 40
        shot {shots}/sharp-faces-7-relationships.png
        quit
    """,
    "sharp-faces-off": """
        autodismiss
        waitfor lot
        waitfor quiet
        control Select Mortimer
        wait 20
        control Relationships
        wait 40
        shot {shots}/sharp-faces-off.png
        quit
    """,
    "seasons-forecast": """
        autodismiss
        waitfor lot
        waitfor quiet
        key p
        snapshot before-forecast
        clicksim 0
        waitfor menu 600
        choose Seasons
        wait 5
        choose Forecast
        waitfor panel 600
        wait 5
        shot {shots}/seasons-forecast.png
        key escape
        wait 5
        clicksim 0
        waitfor menu 600
        choose Seasons
        wait 5
        choose Season Length
        waitfor panel 600
        control 14 days
        wait 5
        shot {shots}/seasons-settings.png
        snapshot after-forecast
        key escape
        key s
        waitfor nodialog 600
        wait 5
        quit
    """,
    "seasons-rink-buy": """
        autodismiss
        waitfor lot
        waitfor quiet
        cheat motherlode
        waitfor quiet
        snapshot before-rink-buy
        key f2
        control Buy: Misc
        waitfor catalog 300
        control Next catalog page
        waitfor catalog 300
        control Next catalog page
        waitfor catalog 300
        catalogitem Seasons Ice Rink
        shot {shots}/seasons-rink-held.png
        centerground 32 35
        moveground 32 35
        waitfor placement valid 600
        shot {shots}/seasons-rink-preview.png
        clickgroundcenter 32 35
        waitfor placed 1 1200
        waitfor built 180
        shot {shots}/seasons-rink-placed.png
        objects Seasons Ice Rink
        snapshot after-rink-buy
        quit
    """,
    "lighting-plants": """
        autodismiss
        waitfor lot
        waitfor quiet
        key p
        cheat motherlode
        waitfor quiet
        key f2
        control Buy: Decorative
        waitfor catalog 300
        control Buy: Three
        waitfor catalog 300
        catalogitem Rug
        centerground 17 29
        moveground 17 29
        waitfor placement valid 120
        clickgroundcenter 17 29
        waitfor placed 1 1200
        waitfor built 180
        key f1
        key p
        ui off
        cursor off
        timesweep 600 600 60
        key end
        key end
        key =
        key =
        centre Plant - Floor
        wait 60
        shot {shots}/lighting-plants-plant.png
        centre Rug
        wait 60
        shot {shots}/lighting-plants-rug.png
        quit
    """,
    "hover-highlight": """
        autodismiss
        waitfor lot
        waitfor quiet
        key p
        cursor off
        timesweep 1380 1380 60
        wait 60
        centre Fridge
        wait 20
        move 5 600
        waitfor unlit 120
        shot {shots}/hover-highlight-1-none.png
        hoverobject Fridge
        waitfor lit 120
        shot {shots}/hover-highlight-2-fridge.png
        hoversim 0
        waitfor lit 120
        move 5 600
        waitfor unlit 120
        shot {shots}/hover-highlight-3-sim-none.png
        hoversim 1
        waitfor lit 120
        shot {shots}/hover-highlight-3-sim.png
        clickobject Fridge
        waitfor menu 600
        waitfor lit 60
        move 40 40
        wait 20
        shot {shots}/hover-highlight-4-menu.png
        key escape
        centre Sofa
        wait 20
        shot {shots}/hover-highlight-5-sofa-none.png
        hoverobject Sofa
        waitfor lit 120
        shot {shots}/hover-highlight-6-sofa.png
        key f2
        wait 30
        move 5 600
        waitfor unlit 120
        shot {shots}/hover-highlight-7-buy-none.png
        hoverobject Sofa
        waitfor lit 120
        shot {shots}/hover-highlight-7-buy.png
        key f1
        wait 30
        zoom far
        wait 60
        centre Sofa
        move 5 600
        waitfor unlit 120
        wait 20
        shot {shots}/hover-highlight-8-far-none.png
        hoverobject Sofa
        waitfor lit 120
        shot {shots}/hover-highlight-8-far.png
        zoom near
        key .
        waitfor quiet
        wait 60
        centre Sofa
        move 5 600
        waitfor unlit 120
        wait 20
        shot {shots}/hover-highlight-9-turned-none.png
        hoverobject Sofa
        waitfor lit 120
        shot {shots}/hover-highlight-9-turned.png
        move 5 5
        waitfor unlit 120
        quit
    """,
    "hover-highlight-day": """
        autodismiss
        waitfor lot
        waitfor quiet
        key p
        cursor off
        timesweep 720 720 60
        wait 60
        centre Fridge
        wait 20
        move 5 600
        waitfor unlit 120
        shot {shots}/hover-highlight-day-1-none.png
        hoverobject Fridge
        waitfor lit 120
        shot {shots}/hover-highlight-day-2-fridge.png
        hoversim 0
        waitfor lit 120
        move 5 600
        waitfor unlit 120
        shot {shots}/hover-highlight-day-3-sim-none.png
        hoversim 1
        waitfor lit 120
        shot {shots}/hover-highlight-day-3-sim.png
        clickobject Fridge
        waitfor menu 600
        waitfor lit 60
        move 40 40
        wait 20
        shot {shots}/hover-highlight-day-4-menu.png
        key escape
        centre Sofa
        wait 20
        shot {shots}/hover-highlight-day-5-sofa-none.png
        hoverobject Sofa
        waitfor lit 120
        shot {shots}/hover-highlight-day-6-sofa.png
        key f2
        wait 30
        move 5 600
        waitfor unlit 120
        shot {shots}/hover-highlight-day-7-buy-none.png
        hoverobject Sofa
        waitfor lit 120
        shot {shots}/hover-highlight-day-7-buy.png
        key f1
        wait 30
        zoom far
        wait 60
        centre Sofa
        move 5 600
        waitfor unlit 120
        wait 20
        shot {shots}/hover-highlight-day-8-far-none.png
        hoverobject Sofa
        waitfor lit 120
        shot {shots}/hover-highlight-day-8-far.png
        zoom near
        key .
        waitfor quiet
        wait 60
        centre Sofa
        move 5 600
        waitfor unlit 120
        wait 20
        shot {shots}/hover-highlight-day-9-turned-none.png
        hoverobject Sofa
        waitfor lit 120
        shot {shots}/hover-highlight-day-9-turned.png
        move 5 5
        waitfor unlit 120
        quit
    """,
    "hover-highlight-lighting": """
        autodismiss
        waitfor lot
        waitfor quiet
        key p
        cursor off
        timesweep 1380 1380 60
        wait 60
        centre Fridge
        wait 20
        move 5 600
        waitfor unlit 120
        shot {shots}/hover-highlight-lighting-1-none.png
        hoverobject Fridge
        waitfor lit 120
        shot {shots}/hover-highlight-lighting-2-fridge.png
        hoversim 0
        waitfor lit 120
        move 5 600
        waitfor unlit 120
        shot {shots}/hover-highlight-lighting-3-sim-none.png
        hoversim 1
        waitfor lit 120
        shot {shots}/hover-highlight-lighting-3-sim.png
        clickobject Fridge
        waitfor menu 600
        waitfor lit 60
        move 40 40
        wait 20
        shot {shots}/hover-highlight-lighting-4-menu.png
        key escape
        centre Sofa
        wait 20
        shot {shots}/hover-highlight-lighting-5-sofa-none.png
        hoverobject Sofa
        waitfor lit 120
        shot {shots}/hover-highlight-lighting-6-sofa.png
        key f2
        wait 30
        move 5 600
        waitfor unlit 120
        shot {shots}/hover-highlight-lighting-7-buy-none.png
        hoverobject Sofa
        waitfor lit 120
        shot {shots}/hover-highlight-lighting-7-buy.png
        key f1
        wait 30
        zoom far
        wait 60
        centre Sofa
        move 5 600
        waitfor unlit 120
        wait 20
        shot {shots}/hover-highlight-lighting-8-far-none.png
        hoverobject Sofa
        waitfor lit 120
        shot {shots}/hover-highlight-lighting-8-far.png
        zoom near
        key .
        waitfor quiet
        wait 60
        centre Sofa
        move 5 600
        waitfor unlit 120
        wait 20
        shot {shots}/hover-highlight-lighting-9-turned-none.png
        hoverobject Sofa
        waitfor lit 120
        shot {shots}/hover-highlight-lighting-9-turned.png
        move 5 5
        waitfor unlit 120
        quit
    """,
    "hover-highlight-lighting-day": """
        autodismiss
        waitfor lot
        waitfor quiet
        key p
        cursor off
        timesweep 720 720 60
        wait 60
        centre Fridge
        wait 20
        move 5 600
        waitfor unlit 120
        shot {shots}/hover-highlight-lighting-day-1-none.png
        hoverobject Fridge
        waitfor lit 120
        shot {shots}/hover-highlight-lighting-day-2-fridge.png
        hoversim 0
        waitfor lit 120
        move 5 600
        waitfor unlit 120
        shot {shots}/hover-highlight-lighting-day-3-sim-none.png
        hoversim 1
        waitfor lit 120
        shot {shots}/hover-highlight-lighting-day-3-sim.png
        clickobject Fridge
        waitfor menu 600
        waitfor lit 60
        move 40 40
        wait 20
        shot {shots}/hover-highlight-lighting-day-4-menu.png
        key escape
        centre Sofa
        wait 20
        shot {shots}/hover-highlight-lighting-day-5-sofa-none.png
        hoverobject Sofa
        waitfor lit 120
        shot {shots}/hover-highlight-lighting-day-6-sofa.png
        key f2
        wait 30
        move 5 600
        waitfor unlit 120
        shot {shots}/hover-highlight-lighting-day-7-buy-none.png
        hoverobject Sofa
        waitfor lit 120
        shot {shots}/hover-highlight-lighting-day-7-buy.png
        key f1
        wait 30
        zoom far
        wait 60
        centre Sofa
        move 5 600
        waitfor unlit 120
        wait 20
        shot {shots}/hover-highlight-lighting-day-8-far-none.png
        hoverobject Sofa
        waitfor lit 120
        shot {shots}/hover-highlight-lighting-day-8-far.png
        zoom near
        key .
        waitfor quiet
        wait 60
        centre Sofa
        move 5 600
        waitfor unlit 120
        wait 20
        shot {shots}/hover-highlight-lighting-day-9-turned-none.png
        hoverobject Sofa
        waitfor lit 120
        shot {shots}/hover-highlight-lighting-day-9-turned.png
        move 5 5
        waitfor unlit 120
        quit
    """,
    "wide-window": """
        autodismiss
        waitfor lot
        waitfor quiet
        key f3
        centerground 22 36
        wait 30
        control Walls and fences
        waitfor catalog 120
        control Wall Tool —
        control Walls up
        wait 40
        move 470 305
        waitfor cursor 120
        press 470 305
        dragmove 650 395
        dragmove 950 545
        wait 20
        release 950 545
        waitfor built 300
        wait 40
        control Windows
        waitfor catalog 120
        control Search catalog
        type Corporate Plate Glass
        wait 40
        key enter
        waitfor catalog 300
        wait 20
        move 660 330
        waitfor placement valid 180
        click 660 330
        waitfor built 300
        wait 30
        key escape
        move 200 400
        zoom near
        centerground 22 36
        wait 40
        shot {shots}/window-0.png
        key ,
        waitfor scene 200
        wait 40
        centerground 22 36
        wait 30
        shot {shots}/window-1.png
        key ,
        waitfor scene 200
        wait 40
        centerground 22 36
        wait 30
        shot {shots}/window-2.png
        key ,
        waitfor scene 200
        wait 40
        centerground 22 36
        wait 30
        shot {shots}/window-3.png
        quit
    """,
    "cursor-availability": """
        autodismiss
        waitfor lot
        waitfor quiet
        key p
        centre Fridge
        wait 20
        hoverobject Fridge
        waitfor pointer LiveObjectAvail 120
        shot {shots}/cursor-availability-1-fridge.png
        hoverobject Table - End
        waitfor pointer LiveObjectUnavail 120
        waitfor unlit 60
        shot {shots}/cursor-availability-2-table.png
        hoverobject Fridge
        waitfor pointer LiveObjectAvail 120
        hoversim 1
        waitfor pointer LivePerson 120
        hoversim 0
        waitfor pointer LivePerson 120
        hoverobject Sofa
        waitfor pointer LiveObjectAvail 120
        move 500 350
        waitfor pointer LiveNothing 120
        centerground 2 2
        wait 60
        shot {shots}/cursor-availability-3-corner.png
        move 580 60
        waitfor pointer LiveObjectUnavail 120
        key f2
        centre Sofa
        wait 30
        hoverobject Sofa
        waitfor pointer SimsMove 120
        quit
    """,
    "lighting-views": """
        autodismiss
        waitfor lot
        waitfor quiet
        key f5
        wait 10
        control Graphics Options
        wait 10
        control Next Graphics Page
        wait 10
        control Next Graphics Page
        wait 10
        control Next Graphics Page
        wait 10
        shot {shots}/lighting-settings-default.png
        control Enhanced Lighting, on
        wait 15
        shot {shots}/lighting-settings-disabled.png
        control Enhanced Lighting, off
        wait 15
        shot {shots}/lighting-settings-enabled.png
        shot {shots}/lighting-settings-all.png
        key f1
        wait 10
        key p
        centre counter
        ui off
        cursor off
        timesweep 600 600 60
        wait 60
        shot {shots}/lighting-views-0-default.png
        key end
        wait 60
        shot {shots}/lighting-views-1-cutaway.png
        key end
        wait 60
        shot {shots}/lighting-views-2-down.png
        key home
        key home
        key pageup
        wait 60
        shot {shots}/lighting-views-3-level2.png
        key pagedown
        zoom far
        wait 90
        shot {shots}/lighting-views-4-far.png
        zoom closer
        wait 90
        shot {shots}/lighting-views-5-closer.png
        timesweep 180 180 60
        wait 60
        shot {shots}/lighting-views-night.png
        quit
    """,
    "contact-shadows": """
        autodismiss
        waitfor lot
        waitfor quiet
        key p
        centre counter
        snapshot before-contact
        shot {shots}/contact-shadows.png
        snapshot after-contact
        quit
    """,
    "shadow-stability": """
        autodismiss
        waitfor lot
        waitfor quiet
        key p
        centre mailbox
        snapshot before-shadow
        shot {shots}/shadow-stability-0.png
        pan 1 0
        shot {shots}/shadow-stability-1.png
        pan 1 0
        shot {shots}/shadow-stability-2.png
        pan 1 0
        shot {shots}/shadow-stability-3.png
        pan 1 0
        shot {shots}/shadow-stability-4.png
        pan -4 0
        shot {shots}/shadow-stability-return.png
        snapshot after-shadow
        quit
    """,
    "lot-surroundings": """
        autodismiss
        waitfor lot
        waitfor quiet
        snapshot before-scenery
        key p
        key -
        key -
        shot {shots}/lot-surroundings-0.png
        key ]
        waitfor camera 1 600
        shot {shots}/lot-surroundings-1.png
        key ]
        waitfor camera 2 600
        shot {shots}/lot-surroundings-2.png
        key ]
        waitfor camera 3 600
        shot {shots}/lot-surroundings-3.png
        pan 100000 100000
        shot {shots}/lot-surroundings-boundary.png
        pan 100000 100000
        pan -100 -100
        centre mailbox
        key =
        key =
        shot {shots}/lot-surroundings-road-close.png
        snapshot after-scenery
        quit
    """,
    "winter-road-edge": """
        autodismiss
        waitfor lot
        waitfor quiet
        key -
        key -
        shot {shots}/winter-road-edge-0.png
        key ]
        waitfor camera 1 600
        shot {shots}/winter-road-edge-1.png
        key ]
        waitfor camera 2 600
        shot {shots}/winter-road-edge-2.png
        key ]
        waitfor camera 3 600
        shot {shots}/winter-road-edge-3.png
        quit
    """,
    "winter-clothing": """
        autodismiss
        waitfor lot
        waitfor quiet
        snapshot before-winter-walk
        key f5
        control Play Options
        control Free Will
        key f1
        cancelactions
        keep-speed 3
        key 3
        waitfor idle 900
        key -
        key -
        shot {shots}/winter-clothing-start.png
        clickground 28 22
        waitfor menu 300
        choose Go Here
        keep-speed 3
        key 3
        waitfor walked 28.5 22.5 1800
        waitfor default-appearance 180
        waitfor quiet
        clickground 35 30
        waitfor menu 300
        choose Go Here
        keep-speed 3
        key 3
        waitfor walked 35.5 30.5 1800
        waitfor appearance-override 180
        waitfor quiet
        keep-speed off
        key p
        key =
        key =
        centresim 0
        shot {shots}/winter-clothing-outdoors.png
        key -
        key -
        clickground 28 22
        waitfor menu 300
        choose Go Here
        keep-speed 3
        key 3
        waitfor walked 28.5 22.5 1800
        waitfor default-appearance 180
        keep-speed off
        key p
        key =
        key =
        centresim 0
        shot {shots}/winter-clothing-indoors.png
        snapshot after-winter-walk
        quit
    """,
    "dialog-images": """
        autodismiss-until new cab company
        waitfor lot
        waitfor illustrated 600
        shot {shots}/dialog-images-cab.png
        key enter
        waitfor nodialog 60
        quit
    """,
    "photo-album": """
        autodismiss
        waitfor lot
        waitfor quiet
        snapshot before-photos
        key f4
        move 620 300
        wait 2
        shot {shots}/photo-album-1-camera.png
        click 620 300
        waitfor sound ui_camera_photo 60
        control View Photo Album
        waitfor album 60
        shot {shots}/photo-album-2-photo.png
        control Done
        move 800 350
        wait 2
        click 800 350
        waitfor sound ui_camera_photo 60
        control View Photo Album
        waitfor album 60
        control Previous Photo
        shot {shots}/photo-album-3-previous.png
        control Delete
        waitfor nodialog 60
        shot {shots}/photo-album-4-deleted.png
        control Done
        key f1
        snapshot after-photos
        quit
    """,
    "catalog-selection": """
        autodismiss
        waitfor lot
        waitfor quiet
        key f2
        waitfor catalog 120
        click 580 887
        move 400 300
        waitfor placement 300
        shot {shots}/catalog-selection-buy.png
        key escape
        key f3
        control Windows
        waitfor catalog 120
        click 788 887
        move 400 300
        waitfor placement 300
        shot {shots}/catalog-selection-window.png
        quit
    """,
    "snowman-build": """
        autodismiss
        waitfor lot
        waitfor nodialog 1800
        waitfor quiet
        clickground 24 23
        waitfor menu 300
        shot {shots}/snowman-build-1-menu.png
        choose Build Snowman
        key 2
        waitfor anim a-snowman-make-bottom 1200
        shot {shots}/snowman-build-2-bottom.png
        waitfor anim a-snowman-make-middle 2400
        shot {shots}/snowman-build-3-middle.png
        waitfor anim a-snowman-make-top 2400
        shot {shots}/snowman-build-4-head.png
        waitfor anim a2o-snowman-decorate 2400
        shot {shots}/snowman-build-5-decorate.png
        waitfor idle 2400
        key 1
        shot {shots}/snowman-build-6-done.png
        quit
    """,
    "snow-angel": """
        autodismiss
        waitfor lot
        waitfor nodialog 1800
        waitfor quiet
        clickground 23 17
        waitfor menu 300
        shot {shots}/snow-angel-1-menu.png
        choose Make Snow Angel
        key 2
        waitfor anim a2o-snowangel-start 1200
        centresim 0
        shot {shots}/snow-angel-2-start.png
        waitfor anim a2o-snowangel-loop 600
        wait 40
        shot {shots}/snow-angel-3-loop.png
        waitfor anim a2o-snowangel-stop 1200
        shot {shots}/snow-angel-4-stop.png
        waitfor idle 1200
        key 1
        shot {shots}/snow-angel-5-done.png
        quit
    """,
    "ground-walk": """
        autodismiss
        waitfor lot
        waitfor quiet
        clickground 26 26
        waitfor menu 300
        shot {shots}/ground-walk-menu.png
        choose Go Here
        key 3
        waitfor walked 26.5 26.5 900
        shot {shots}/ground-walk-arrived.png
        quit
    """,
    "downtown-formal": """
        autodismiss
        waitfor lot 900
        waitfor quiet
        control Select Bella
        wait 20
        clicksim 0
        waitfor menu 200
        choose Invite Downtown
        keep-speed 3
        waitfor neighborhood 4000
        waitfor quiet
        control Open house 26
        waitfor house 26 3000
        waitfor lot 900
        wait 60
        centerground 30 3
        wait 10
        clickobject 700
        waitfor menu 200
        choose Buy...
        wait 20
        choose For Self $149
        autodismiss off
        waitfor outfit 1100
        keep-speed off
        wait 30
        shot {shots}/downtown-formal.png
        key right
        wait 30
        shot {shots}/downtown-formal-next.png
        key escape
        quit
    """,
    "downtown-shopping": """
        autodismiss
        waitfor lot 900
        waitfor quiet
        control Select Bella
        wait 20
        clicksim 0
        waitfor menu 200
        choose Invite Downtown
        keep-speed 3
        waitfor neighborhood 4000
        waitfor quiet
        control Open house 26
        waitfor house 26 3000
        waitfor lot 900
        wait 60
        centerground 21 13
        wait 10
        clickobject 241
        waitfor menu 200
        choose Buy...
        wait 20
        choose Red Roses $200
        wait 200
        shot {shots}/downtown-roses.png
        centerground 30 3
        wait 10
        clickobject 700
        waitfor menu 200
        choose Buy...
        wait 20
        choose For Mortimer $149
        autodismiss off
        wait 15
        shot {shots}/downtown-approach.png
        waitfor outfit 1100
        keep-speed off
        wait 30
        shot {shots}/downtown-shopping.png
        key right
        wait 30
        shot {shots}/downtown-shopping-next.png
        key escape
        quit
    """,
    "downtown-date": """
        autodismiss
        waitfor lot 900
        waitfor quiet
        control Select Bella
        wait 20
        clicksim 0
        waitfor menu 200
        choose Invite Downtown
        keep-speed 3
        waitfor neighborhood 4000
        waitfor quiet
        control Open house 26
        waitfor house 26 3000
        waitfor lot 900
        keep-speed off
        key 1
        waitfor object Mortimer 900
        wait 30
        centre Mortimer
        wait 10
        shot {shots}/downtown-date.png
        quit
    """,
    "fence-faces": """
        autodismiss
        waitfor lot
        waitfor quiet
        centerground 29 32
        wait 15
        shot {shots}/fence-front.png
        key ,
        waitfor scene 300
        wait 30
        key ,
        waitfor scene 300
        wait 30
        centerground 29 32
        wait 15
        shot {shots}/fence-back.png
        quit
    """,
    "mystery-man": """
        autodismiss
        waitfor lot
        waitfor quiet
        key 3
        waitfor object Reisende 1800
        keep-speed 3
        wait 210
        keep-speed off
        key p
        wait 15
        centre Reisende
        wait 15
        shot {shots}/mystery-man.png
        quit
    """,
    "lot-ambience": """
        autodismiss
        waitfor lot 900
        waitfor quiet
        key 1
        waitfor ambience 900
        key f2
        wait 30
        waitfor no-ambience 300
        shot {shots}/ambience-buy.png
        key f3
        wait 30
        waitfor no-ambience 300
        shot {shots}/ambience-build.png
        key f1
        key 1
        waitfor ambience 900
        shot {shots}/ambience-live.png
        quit
    """,
    "studio-music": """
        autodismiss
        waitfor neighborhood
        waitfor quiet
        control Switch to Studio Town View
        waitfor map 5 900
        waitfor music sep6_trans_wall 600
        wait 20
        shot {shots}/studio-music.png
        control Return to Neighborhood View
        waitfor map 1 900
        waitfor music bkground_nhood1 600
        quit
    """,
    "walk-frames": """
        autodismiss
        waitfor lot
        waitfor quiet
        clickground 26 26
        waitfor menu 300
        choose Go Here
        key 3
        wait 5
        shot {shots}/walk-frames-0.png
        wait 8
        shot {shots}/walk-frames-1.png
        wait 8
        shot {shots}/walk-frames-2.png
        wait 8
        shot {shots}/walk-frames-3.png
        wait 8
        shot {shots}/walk-frames-4.png
        waitfor walked 26.5 26.5 900
        quit
    """,
    "soak": """
        autodismiss
        waitfor lot
        waitfor quiet
        keep-speed 3
        wait 4000
        shot {shots}/soak-a.png
        wait 4000
        shot {shots}/soak-b.png
        quit
    """,
    "pool-delete": """
        autodismiss
        waitfor lot
        waitfor quiet
        cheat motherlode
        key f3
        control Water
        waitfor catalog 300
        controls
        control Pool
        centerground 22 35
        wait 25
        press 640 360
        dragmove 640 436
        wait 15
        release 640 436
        waitfor built 300
        move 5 5
        wait 20
        shot {shots}/pool-built.png
        hold ctrl
        press 640 340
        dragmove 640 455
        wait 20
        shot {shots}/pool-preview.png
        release 640 455
        hold none
        waitfor built 300
        move 5 5
        wait 20
        shot {shots}/pool-erased.png
        quit
    """,
    "build-delete": """
        autodismiss
        waitfor lot
        waitfor quiet
        key f3
        control Doors
        waitfor catalog 120
        hold ctrl
        clickobject door
        waitfor sound ui_object_moneyback 120
        hold none
        waitfor built 120
        shot {shots}/build-delete-door.png
        quit
    """,
    "depth": """
        autodismiss
        waitfor lot
        waitfor quiet
        key p
        centre 114
        shot {shots}/depth-0-counter.png
        key ]
        waitfor camera 1 600
        centre 114
        shot {shots}/depth-1-counter.png
        key ]
        waitfor camera 2 600
        centre 114
        shot {shots}/depth-2-counter.png
        key ]
        waitfor camera 3 600
        centre 114
        shot {shots}/depth-3-counter.png
        quit
    """,
    "inventory": """
        autodismiss
        waitfor lot
        waitfor quiet
        control Show Inventory
        wait 10
        shot {shots}/inventory-1-gift.png
        control Show magic inventory
        wait 5
        shot {shots}/inventory-2-magic.png
        control Show other inventory
        wait 5
        shot {shots}/inventory-3-other.png
        quit
    """,
    "house-panel": """
        autodismiss
        waitfor lot
        waitfor quiet
        control Show House
        wait 5
        shot {shots}/house-panel.png
        quit
    """,
    "cursor-images": """
        autodismiss
        waitfor lot
        cursorshots {shots}/cursors
        quit
    """,
    "loading": """
        shot {shots}/loading-1-lot-open.png
        autodismiss
        waitfor lot
        waitfor quiet
        shot {shots}/loading-2-lot.png
        quit
    """,
    "cursors": """
        autodismiss
        waitfor lot
        waitfor quiet
        key p
        move 1000 700
        waitfor pointer LiveNothing 60
        hoversim 1
        waitfor pointer LivePerson 60
        move 40 1450
        waitfor pointer Arrow 60
        move 5 600
        waitfor pointer LEFT 60
        move 5 5
        waitfor pointer UPLEFT 60
        quit
    """,
    "socials": """
        autodismiss
        waitfor lot
        waitfor quiet
        keep-speed 3
        clicksim 1
        waitfor menu 600
        shot {shots}/socials-1-menu.png
        choose Talk...
        waitfor menu 600
        shot {shots}/socials-2-talk.png
        choose Gossip
        wait 900
        shot {shots}/socials-3-gossip.png
        quit
    """,
    "visit-menu": """
        autodismiss
        waitfor lot
        waitfor quiet
        key p
        clicksim 0
        waitfor menu 600
        waitfor head 120
        shot {shots}/visit-menu-1-self.png
        choose Visit...
        wait 12
        shot {shots}/visit-menu-2-families.png
        choose Newbie
        waitfor house 7 1200
        waitfor quiet
        shot {shots}/visit-menu-3-arrival.png
        quit
    """,
    "pie-menu": """
        autodismiss
        waitfor lot
        waitfor quiet
        key p
        shot {shots}/pie-menu-1-lot.png
        clicksim 1
        waitfor menu 600
        waitfor head 120
        shot {shots}/pie-menu-2-menu.png
        move 40 40
        waitfor head 120
        shot {shots}/pie-menu-3-head-turned.png
        key escape
        quit
    """,
    "pie-first-frame": """
        autodismiss
        waitfor lot
        waitfor quiet
        key p
        clicksim 1
        waitfor menu 600
        shot {shots}/pie-first-frame.png
        waitfor head 120
        shot {shots}/pie-first-frame-head.png
        key escape
        quit
    """,
    "ui-small": """
        autodismiss
        waitfor lot
        waitfor quiet
        key p
        clicksim 2
        waitfor menu 600
        choose Savings
        wait 5
        choose Set Goal
        waitfor panel 300
        wait 12
        control A new sofa
        type Vacation
        key enter
        control Show household funds
        move 360 310
        wait 15
        controls
        shot {shots}/small-form.png
        key escape
        key f2
        waitfor catalog
        wait 20
        control Search catalog
        type door
        wait 70
        controls
        shot {shots}/small-search.png
        key escape
        control Eyedropper
        move 360 310
        waitfor pointer Eyedropper 120
        key escape
        quit
    """,
    "ui-framework": """
        autodismiss
        waitfor lot
        waitfor quiet
        key p
        clicksim 2
        waitfor menu 600
        choose Savings
        wait 5
        choose Set Goal
        waitfor panel 300
        wait 12
        controls
        shot {shots}/framework-start.png
        control A new sofa
        type Vacation
        key enter
        wait 12
        control Show household funds
        wait 12
        hover amount
        wait 45
        shot {shots}/framework-edit.png
        drag 599 476 653 476
        wait 15
        move 360 310
        controls
        shot {shots}/framework-saved.png
        key escape
        wait 10
        clicksim 2
        waitfor menu 600
        choose Savings
        wait 5
        choose Check Progress
        waitfor panel 300
        wait 12
        controls
        shot {shots}/framework-progress.png
        key escape
        quit
    """,
    "plugin-panel": """
        autodismiss
        waitfor lot
        waitfor quiet
        key p
        clicksim 2
        waitfor menu 600
        choose Allowance
        wait 5
        shot {shots}/plugin-panel-1-submenu.png
        choose Details
        waitfor panel 600
        wait 5
        shot {shots}/plugin-panel-2-panel.png
        quit
    """,
    "generations-create-toddler": """
        autodismiss
        waitfor neighborhood
        waitfor quiet
        control vacant lot 10
        waitfor picker 120
        control Create New Family
        waitfor creation 900
        control Enter Last Name
        type Plum
        control Add a New Sim
        waitfor preview 300
        control First Name
        type Rosa
        control Female
        waitfor preview 300
        control Done
        waitfor quiet
        control Add a New Sim
        waitfor preview 300
        control First Name
        type Poppy
        control Toddler
        waitfor preview 300
        shot {shots}/generations-create-toddler-1-boy.png
        control Female
        waitfor preview 300
        control Next Head
        control Next Body
        waitfor preview 300
        shot {shots}/generations-create-toddler-2-girl.png
        control Dark
        waitfor preview 300
        control Next Body
        control Next Body
        waitfor preview 300
        shot {shots}/generations-create-toddler-3-dark.png
        control Child
        waitfor preview 300
        shot {shots}/generations-create-toddler-4-child.png
        control Toddler
        waitfor preview 300
        control Done
        waitfor quiet
        waitfor preview 300
        shot {shots}/generations-create-toddler-5-family.png
        control Done
        waitfor scene 900
        waitfor lot 60000
        key 1
        wait 90
        key space
        wait 30
        zoom near
        centresim 1
        wait 60
        hover age-indicator
        wait 30
        shot {shots}/generations-create-toddler-6-move-in.png
        key ctrl+shift+c
        type edit_char
        key enter
        waitfor creation 600
        waitfor preview 600
        shot {shots}/generations-create-toddler-7-edit.png
        control Next Head
        control Next Body
        waitfor preview 600
        shot {shots}/generations-create-toddler-8-changed.png
        control Done
        wait 90
        shot {shots}/generations-create-toddler-9-home.png
        quit
    """,
    "generations-create-elder": """
        autodismiss
        waitfor neighborhood
        waitfor quiet
        control vacant lot 10
        waitfor picker 120
        control Create New Family
        waitfor creation 900
        control Enter Last Name
        type Elderberry
        control Add a New Sim
        waitfor preview 300
        control First Name
        type Edith
        control Elder
        waitfor preview 300
        shot {shots}/generations-create-elder-1-male.png
        control Female
        waitfor preview 300
        shot {shots}/generations-create-elder-2-female.png
        control Child
        waitfor preview 300
        control Adult
        waitfor preview 300
        control Elder
        waitfor preview 300
        shot {shots}/generations-create-elder-3-restored.png
        control Done
        waitfor quiet
        waitfor preview 300
        shot {shots}/generations-create-elder-4-family.png
        control Edit
        waitfor preview 300
        shot {shots}/generations-create-elder-5-edit.png
        control Done
        waitfor quiet
        control Done
        waitfor scene 900
        waitfor lot 60000
        key 1
        wait 90
        clicksim 0
        hover age-indicator
        wait 30
        shot {shots}/generations-create-elder-6-move-in.png
        quit
    """,
    "object-recolour": """
        autodismiss
        waitfor lot
        waitfor quiet
        key f2
        waitfor catalog 300
        key end
        key end
        zoom near
        centre 132
        wait 40
        move 40 40
        shot {shots}/recolour-1-original.png
        hover Recolour
        wait 45
        shot {shots}/recolour-1a-tip.png
        control Recolour
        presscontrol Violet
        dragmove 400 320
        release 400 320
        control Teal
        clickobject bed
        waitfor canundo 180
        waitfor built 300
        move 40 40
        wait 15
        shot {shots}/recolour-2-teal.png
        control Undo construction
        waitfor canredo 180
        waitfor built 300
        move 40 40
        wait 10
        shot {shots}/recolour-3-undo.png
        control Redo construction
        waitfor built 300
        control Recolour
        control Cherry
        clickobject chair
        waitfor built 300
        move 40 40
        wait 10
        shot {shots}/recolour-4-chair.png
        control Rose
        move 600 308
        wait 15
        shot {shots}/recolour-4a-preview.png
        hover Ivory
        wait 15
        shot {shots}/recolour-4a-swatch.png
        move 40 40
        wait 10
        shot {shots}/recolour-4a-cancel.png
        click 600 308
        waitfor built 300
        move 40 40
        wait 10
        shot {shots}/recolour-4b-detail.png
        zoom medium
        key ,
        waitfor scene 300
        wait 30
        centre 124
        wait 10
        shot {shots}/recolour-4c-rotate.png
        control Cobalt
        hold shift
        clickobject bed
        hold none
        waitfor built 300
        move 40 40
        wait 10
        shot {shots}/recolour-4d-whole.png
        control Original colours
        clickobject bed
        waitfor built 300
        key escape
        move 40 40
        wait 10
        shot {shots}/recolour-5-reset.png
        key f1
        wait 30
        shot {shots}/recolour-6-live.png
        quit
    """,
    "object-history": """
        autodismiss
        waitfor lot
        waitfor quiet
        key f3
        waitfor catalog 300
        control Move objects
        key end
        key end
        zoom near
        centre 132
        wait 40
        snapshot furnished
        shot {shots}/history-1-furnished.png
        clickobject 132
        key delete
        waitfor sound ui_object_moneyback 180
        waitfor canundo 180
        waitfor built 300
        move 40 40
        snapshot sold
        shot {shots}/history-2-sold.png
        hold cmd
        key z
        hold none
        waitfor canredo 180
        waitfor matches furnished 300
        waitfor object Book 180
        shot {shots}/history-3-restored.png
        hold cmd shift
        key z
        hold none
        waitfor canundo 180
        waitfor matches sold 300
        key f2
        waitfor catalog 300
        wait 20
        hold ctrl
        key z
        hold none
        waitfor canredo 180
        waitfor matches furnished 300
        shot {shots}/history-4-buy-undo.png
        hold ctrl
        key y
        hold none
        waitfor canundo 180
        waitfor matches sold 300
        shot {shots}/history-5-buy-redo.png
        hover Undo construction
        wait 45
        shot {shots}/history-5a-hover.png
        presscontrol Undo construction
        shot {shots}/history-5b-press.png
        dragmove 400 320
        release 400 320
        wait 20
        waitfor canundo 120
        control Search catalog
        type chair
        wait 30
        control Undo construction
        waitfor canredo 180
        waitfor matches furnished 300
        shot {shots}/history-5c-search.png
        control Redo construction
        waitfor canundo 180
        waitfor matches sold 300
        key escape
        key f3
        waitfor catalog 300
        control Undo construction
        waitfor canredo 180
        waitfor matches furnished 300
        waitfor object Book 180
        shot {shots}/history-6-button.png
        control Redo construction
        waitfor canundo 180
        waitfor matches sold 300
        quit
    """,
    "catalog-finishes": """
        autodismiss
        waitfor lot
        waitfor quiet
        key f2
        waitfor catalog 300
        key end
        key end
        zoom near
        centerground 32 35
        wait 25
        hover Caveat Emptor
        waitfor popup 240
        wait 25
        shot {shots}/finishes-1-original.png
        hover Finish 1
        wait 12
        shot {shots}/finishes-2-hover.png
        control Finish 1
        hover Finish 3
        wait 10
        shot {shots}/finishes-3-preview.png
        control Original finish
        control Finish 2
        wait 8
        shot {shots}/finishes-4-picked.png
        moveground 32 35
        waitfor placement valid 300
        wait 8
        shot {shots}/finishes-5-ghost.png
        clickgroundcenter 32 35
        waitfor canundo 300
        waitfor built 300
        key escape
        move 40 40
        wait 10
        shot {shots}/finishes-6-placed.png
        control Undo construction
        waitfor canredo 300
        waitfor built 300
        control Redo construction
        waitfor built 300
        move 40 40
        wait 12
        shot {shots}/finishes-7-redo.png
        control Search catalog
        type josephine
        wait 45
        hover Josephine Sleigh Bed
        waitfor popup 240
        wait 30
        hover Finish 3
        wait 10
        shot {shots}/finishes-8-quilt.png
        control Finish 1
        waitfor catalog 300
        wait 8
        shot {shots}/finishes-8-frame.png
        moveground 32 38
        waitfor placement 300
        key .
        wait 15
        shot {shots}/finishes-8-held.png
        move 40 40
        key escape
        control Search catalog
        key delete
        type incurve
        wait 30
        control Incurve Counter
        waitfor catalog 300
        hover Incurve Counter
        waitfor popup 240
        wait 25
        control Finish 1
        wait 8
        shot {shots}/finishes-9-counter.png
        moveground 33 35
        waitfor placement 300
        key .
        waitfor placement 300
        shot {shots}/finishes-10-turn.png
        key escape
        control Search catalog
        key delete
        type pinstripe
        wait 25
        control Pinstripe Sofa
        waitfor catalog 300
        hover Pinstripe Sofa
        waitfor popup 240
        wait 25
        control Finish 3
        wait 8
        shot {shots}/finishes-11-sofa.png
        moveground 32 38
        waitfor placement 300
        key .
        key .
        waitfor placement 300
        shot {shots}/finishes-12-sofa-held.png
        key escape
        control Search catalog
        key delete
        type sammy
        wait 30
        control Stretch-out Sofa
        waitfor catalog 300
        hover Stretch-out Sofa
        waitfor popup 240
        wait 25
        control Finish 1
        wait 10
        shot {shots}/finishes-13-wicker.png
        moveground 32 38
        waitfor placement 300
        key .
        key .
        wait 20
        shot {shots}/finishes-14-wicker-held.png
        key escape
        control Search catalog
        key delete
        type double sleeper
        wait 30
        control Double Sleeper
        waitfor catalog 300
        hover Double Sleeper
        waitfor popup 240
        wait 25
        control Finish 3
        wait 10
        shot {shots}/finishes-15-sleeper.png
        centerground 31 40
        wait 15
        moveground 31 40
        waitfor placement 300
        key .
        wait 15
        waitfor placement valid 300
        shot {shots}/finishes-16-sleeper-held.png
        clickgroundcenter 31 40
        waitfor built 300
        key escape
        move 40 40
        wait 15
        shot {shots}/finishes-17-sleeper-placed.png
        control Search catalog
        key delete
        type covetta
        wait 30
        control Microscotch Covetta
        waitfor catalog 300
        hover Microscotch Covetta
        waitfor popup 240
        wait 25
        control Finish 2
        wait 10
        shot {shots}/finishes-18-computer.png
        key escape
        control Search catalog
        key delete
        type vibromatic
        wait 30
        control Vibromatic Heart Bed
        waitfor catalog 300
        hover Vibromatic Heart Bed
        waitfor popup 240
        wait 25
        control Finish 2
        wait 10
        shot {shots}/finishes-19-heart.png
        key escape
        control Search catalog
        key delete
        type chromalume
        wait 30
        control Chromalume Chair
        waitfor catalog 300
        hover Chromalume Chair
        waitfor popup 240
        wait 25
        control Finish 1
        wait 10
        shot {shots}/finishes-20-chromalume.png
        key escape
        control Search catalog
        key delete
        type chaisonal
        wait 30
        control Occasional Chaisonal
        waitfor catalog 300
        hover Occasional Chaisonal
        waitfor popup 240
        wait 25
        control Finish 2
        wait 10
        shot {shots}/finishes-21-chaisonal.png
        key escape
        control Search catalog
        key delete
        type cupidity
        wait 30
        control Cupidity
        waitfor catalog 300
        hover Cupidity
        waitfor popup 240
        wait 25
        control Finish 1
        wait 10
        shot {shots}/finishes-22-cupidity.png
        key escape
        control Search catalog
        key delete
        type niagara
        wait 30
        control Niagara Love Tub
        waitfor catalog 300
        hover Niagara Love Tub
        waitfor popup 240
        wait 25
        control Finish 2
        wait 10
        shot {shots}/finishes-23-niagara.png
        key escape
        control Search catalog
        key delete
        type checker
        wait 30
        control Checker Set Too
        waitfor catalog 300
        hover Checker Set Too
        waitfor popup 240
        wait 25
        control Finish 1
        wait 10
        shot {shots}/finishes-24-checker.png
        key escape
        control Search catalog
        key delete
        type workout
        wait 30
        control The Machine Workout Bench
        waitfor catalog 300
        hover The Machine Workout Bench
        waitfor popup 240
        wait 25
        control Finish 1
        wait 10
        shot {shots}/finishes-25-workout.png
        key escape
        control Search catalog
        key delete
        type pod light
        wait 30
        control LED Pod Light
        waitfor catalog 300
        hover LED Pod Light
        waitfor popup 240
        wait 25
        control Finish 1
        wait 10
        shot {shots}/finishes-26-pod-light.png
        key escape
        control Search catalog
        key delete
        type buster
        wait 30
        control Buster
        waitfor catalog 300
        hover Buster
        waitfor popup 240
        wait 25
        control Finish 1
        wait 10
        shot {shots}/finishes-27-buster.png
        key escape
        control Search catalog
        key delete
        type sun simulator
        wait 30
        control Sun Simulator
        waitfor catalog 300
        hover Sun Simulator
        waitfor popup 240
        wait 25
        shot {shots}/finishes-28-sun.png
        key escape
        control Search catalog
        key delete
        type deluge
        wait 30
        control Deluge Deflector
        waitfor catalog 300
        hover Deluge Deflector
        waitfor popup 240
        wait 25
        shot {shots}/finishes-29-deluge.png
        key escape
        control Search catalog
        key delete
        type neorococo
        wait 30
        control NeoRococo
        waitfor catalog 300
        hover NeoRococo
        waitfor popup 240
        wait 25
        control Finish 1
        wait 10
        shot {shots}/finishes-30-neorococo.png
        key escape
        control Search catalog
        key delete
        type tropi
        wait 30
        control Tropi-Cane Sofa
        waitfor catalog 300
        hover Tropi-Cane Sofa
        waitfor popup 240
        wait 25
        control Finish 1
        wait 10
        shot {shots}/finishes-31-tropi.png
        key escape
        control Search catalog
        key delete
        type tropi
        wait 30
        control Tropi-Cane Island Chair
        waitfor catalog 300
        hover Tropi-Cane Island Chair
        waitfor popup 240
        wait 25
        control Finish 2
        wait 10
        shot {shots}/finishes-32-tropi.png
        key escape
        control Search catalog
        key delete
        type vibromatic
        wait 30
        control Vibromatic
        waitfor catalog 300
        hover Vibromatic
        waitfor popup 240
        wait 25
        control Finish 1
        wait 10
        shot {shots}/finishes-33-vibromatic.png
        key escape
        control Search catalog
        key delete
        type loveseat
        wait 30
        control Indoor-Outdoor Loveseat
        waitfor catalog 300
        hover Indoor-Outdoor Loveseat
        waitfor popup 240
        wait 25
        control Finish 1
        wait 10
        shot {shots}/finishes-34-loveseat.png
        control Finish 3
        wait 10
        shot {shots}/finishes-34-rose.png
        key escape
        control Search catalog
        key delete
        type trendoid
        wait 30
        control Trendoid
        waitfor catalog 300
        hover Trendoid
        waitfor popup 240
        wait 25
        shot {shots}/finishes-35-trendoid.png
        key escape
        control Search catalog
        key delete
        type champignon
        wait 30
        control Champignon
        waitfor catalog 300
        hover Champignon
        waitfor popup 240
        wait 25
        shot {shots}/finishes-36-champignon.png
        key escape
        control Search catalog
        key delete
        type distressed
        wait 30
        control Comfortably Distressed
        waitfor catalog 300
        hover Comfortably Distressed
        waitfor popup 240
        wait 25
        control Finish 1
        wait 10
        shot {shots}/finishes-37-distressed.png
        key escape
        control Search catalog
        key delete
        type jock
        wait 30
        control Jock Bench
        waitfor catalog 300
        hover Jock Bench
        waitfor popup 240
        wait 25
        control Finish 2
        wait 10
        shot {shots}/finishes-38-jock.png
        key escape
        control Search catalog
        key delete
        type outcurve
        wait 30
        control Outcurve Counter
        waitfor catalog 300
        hover Outcurve Counter
        waitfor popup 240
        wait 25
        control Finish 2
        wait 10
        shot {shots}/finishes-39-outcurve.png
        key escape
        control Search catalog
        key delete
        type sarrbach
        wait 30
        control Sarrbach
        waitfor catalog 300
        hover Sarrbach
        waitfor popup 240
        wait 25
        control Finish 3
        wait 10
        shot {shots}/finishes-40-sarrbach.png
        key escape
        control Search catalog
        key delete
        type memo
        wait 30
        control Miss Memo Sleeper
        waitfor catalog 300
        hover Miss Memo Sleeper
        waitfor popup 240
        wait 25
        control Finish 2
        wait 10
        shot {shots}/finishes-41-memo.png
        key escape
        control Search catalog
        key delete
        type steeling
        wait 30
        control Steeling Beauty Deck Chair
        waitfor catalog 300
        hover Steeling Beauty Deck Chair
        waitfor popup 240
        wait 25
        control Finish 2
        wait 10
        shot {shots}/finishes-42-steeling.png
        key escape
        control Search catalog
        key delete
        type dinette
        wait 30
        control Touch of Teak Dinette
        waitfor catalog 300
        hover Touch of Teak Dinette
        waitfor popup 240
        wait 25
        control Finish 1
        wait 10
        shot {shots}/finishes-43-dinette.png
        quit
    """,
    "foundation-floors": """
        autodismiss
        waitfor lot
        waitfor quiet
        key f3
        control Foundation tool
        waitfor catalog 300
        centerground 23 36
        wait 25
        clickground 23 36
        wait 30
        clickground 23 37
        wait 30
        waitfor built 600
        control Foundation Steps mode
        clickground 24 36
        wait 30
        clickground 24 37
        wait 30
        waitfor built 600
        control Floor patterns
        waitfor catalog 300
        wait 20
        timesweep 720 720 60
        catalogitem Repurposed Boards
        move 200 300
        wait 20
        shot {shots}/foundation-floors-before.png
        move 660 402
        wait 12
        shot {shots}/foundation-floors-preview.png
        click 660 402
        move 200 300
        wait 35
        waitfor built 600
        shot {shots}/foundation-floors-single.png
        hold ctrl
        click 660 402
        hold none
        move 200 300
        wait 35
        waitfor built 600
        shot {shots}/foundation-floors-erased.png
        catalogitem Tribal Council
        hold shift
        move 627 418
        wait 12
        shot {shots}/foundation-floors-flight-preview.png
        click 627 418
        hold none
        move 200 300
        wait 35
        waitfor built 600
        shot {shots}/foundation-floors-flight.png
        click 640 386
        wait 35
        click 605 404
        wait 35
        waitfor built 600
        control Wallpaper patterns
        waitfor catalog 300
        control Banana Bricks
        hold shift
        click 660 412
        hold none
        move 200 300
        wait 35
        waitfor built 600
        shot {shots}/foundation-floors-landing.png
        hold shift
        move 660 402
        wait 20
        shot {shots}/foundation-floors-wall-preview.png
        click 660 402
        hold none
        move 200 300
        wait 35
        waitfor built 600
        shot {shots}/foundation-floors-wall.png
        hold ctrl
        click 660 402
        hold none
        move 200 300
        wait 35
        waitfor built 600
        shot {shots}/foundation-floors-wall-erase.png
        control Floor patterns
        waitfor catalog 300
        catalogitem Tribal Council
        hold shift
        click 660 402
        hold none
        move 200 300
        wait 35
        waitfor built 600
        zoom near
        centerground 23 36
        wait 30
        shot {shots}/foundation-floors-close.png
        key .
        wait 60
        waitfor scene 1200
        centerground 23 36
        wait 30
        shot {shots}/foundation-floors-turned.png
        quit
    """,
    "pet-refill": """
        autodismiss
        waitfor neighborhood
        waitfor quiet
        autodismiss off
        control Import Family
        waitfor dialog 300
        control Yes
        autodismiss
        waitfor neighborhood 1200
        waitfor quiet
        control house 63
        waitfor lot 900
        waitfor quiet
        key p
        control Walls down
        control Select Tucker
        zoom near
        setmotive Hunger -55
        center Food Bowl
        wait 15
        key f2
        waitfor catalog 600
        clickobject Food Bowl
        wait 20
        key delete
        wait 20
        control Search catalog
        type Annapurna
        wait 60
        key enter
        waitfor catalog 300
        wait 20
        moveground 15 30
        waitfor placement valid 600
        clickgroundcenter 15 30
        waitfor placed 1 1200
        key f1
        wait 20
        waitfor freewill 120
        keep-speed 3
        waitfor anim petbowl-fill 1800
        shot {shots}/pet-refill-owner.png
        waitfor anim petbowl-eat 1800
        keep-speed off
        key 1
        wait 45
        shot {shots}/pet-refill-meal.png
        quit
    """,
    "catalog-search": """
        autodismiss
        waitfor lot
        waitfor quiet
        key f2
        waitfor catalog
        move 515 402
        wait 15
        shot {shots}/search-idle.png
        control Search catalog
        type Hot Date
        wait 90
        controls
        shot {shots}/search-pack.png
        control Next catalog page
        wait 25
        shot {shots}/search-pack-next.png
        control Previous catalog page
        wait 10
        shot {shots}/search-pack-back.png
        key delete
        type custom
        wait 35
        controls
        shot {shots}/search-custom.png
        key delete
        type custom content
        wait 15
        controls
        shot {shots}/search-custom-content.png
        key delete
        type maxis
        wait 25
        controls
        shot {shots}/search-maxis.png
        key delete
        type cc birthday cake
        wait 15
        shot {shots}/search-cc-excluded.png
        key delete
        type FloorJadeTile.flr
        wait 20
        controls
        shot {shots}/search-custom-file.png
        key delete
        type energy
        wait 30
        controls
        shot {shots}/search-energy.png
        move 310 870
        wait 60
        shot {shots}/search-energy-hover.png
        key delete
        type comfort
        wait 45
        hover Antique Four-Poster Bed
        waitfor popup 120
        shot {shots}/search-comfort-popup.png
        hover Search catalog
        wait 20
        shot {shots}/search-comfort-dismissed.png
        move 515 402
        key delete
        type Hot Date energy
        wait 20
        shot {shots}/search-pack-energy.png
        key delete
        type social
        wait 20
        shot {shots}/search-social.png
        key delete
        type door
        wait 75
        shot {shots}/search-doors.png
        key pagedown
        wait 10
        shot {shots}/search-next.png
        key delete
        type Windsor Door
        wait 10
        hover Windsor Door
        waitfor popup 120
        shot {shots}/search-windsor.png
        control Windsor Door
        waitfor catalog 300
        wait 24
        shot {shots}/search-door-picked.png
        control Clear catalog search
        wait 10
        shot {shots}/search-door-cleared.png
        control Search catalog
        type Makin Magic floor
        wait 25
        controls
        shot {shots}/search-pack-floor.png
        key delete
        type ep2 wallpaper
        wait 25
        shot {shots}/search-pack-wall.png
        key delete
        shot {shots}/search-restored.png
        type zqzqzq
        wait 12
        shot {shots}/search-empty.png
        key delete
        type hardwood
        wait 10
        shot {shots}/search-hardwood.png
        hover hardwood
        waitfor popup 120
        shot {shots}/search-hardwood-popup.png
        key enter
        waitfor catalog 300
        move 854 606
        wait 20
        shot {shots}/search-floor.png
        key escape
        control Search catalog
        key delete
        type chair
        wait 15
        shot {shots}/search-chair.png
        key down
        key enter
        waitfor catalog 300
        move 880 574
        waitfor placement 300
        wait 12
        shot {shots}/search-chair-picked.png
        key escape
        control Clear catalog search
        wait 10
        shot {shots}/search-chair-cleared.png
        control Search catalog
        type hardwood
        key escape
        key e
        move 880 610
        waitfor pointer Eyedropper 120
        key escape
        waitfor noheld 60
        quit
    """,
    "eyedropper": """
        autodismiss
        waitfor lot
        waitfor quiet
        key f2
        waitfor catalog
        cursor on
        snapshot start
        key e
        move 880 610
        waitfor pointer Eyedropper 120
        press 337 591
        key escape
        release 337 591
        wait 10
        waitfor noheld 60
        key e
        rightclick 337 591
        waitfor pointer Arrow 60
        waitfor noheld 60
        control Eyedropper
        press 394 548
        waitfor pointer Eyedropper 120
        wait 15
        shot {shots}/eyedropper-stairs.png
        dragmove 337 591
        wait 15
        shot {shots}/eyedropper-floor.png
        release 337 591
        waitfor catalog 300
        move 854 606
        wait 25
        shot {shots}/eyedropper-floor-brush.png
        snapshot before-floor
        click 854 606
        waitfor spent before-floor 300
        wait 12
        shot {shots}/eyedropper-floor-placed.png
        key e
        press 357 314
        wait 20
        shot {shots}/eyedropper-table.png
        release 357 314
        waitfor catalog 300
        move 880 574
        waitfor placement valid 300
        wait 12
        shot {shots}/eyedropper-table-ghost.png
        key e
        control Walls up
        wait 45
        press 530 548
        wait 20
        shot {shots}/eyedropper-wall.png
        release 530 548
        waitfor catalog 300
        move 491 311
        wait 30
        shot {shots}/eyedropper-wall-brush.png
        snapshot before-wall
        click 491 311
        waitfor spent before-wall 300
        move 902 484
        wait 15
        shot {shots}/eyedropper-wall-placed.png
        snapshot end
        key e
        move 838 478
        wait 20
        shot {shots}/eyedropper-fence.png
        press 838 478
        release 838 478
        move 920 420
        waitfor cursor 300
        shot {shots}/eyedropper-fence-picked.png
        snapshot before-railing
        drag 920 420 1075 498
        waitfor spent before-railing 300
        snapshot railing
        shot {shots}/eyedropper-fence-built.png
        control Undo construction
        waitfor matches before-railing 300
        control Redo construction
        waitfor matches railing 300
        control Undo construction
        waitfor matches before-railing 300
        key escape
        key e
        click 409 435
        waitfor cursor 300
        wait 12
        shot {shots}/eyedropper-quick.png
        key escape
        hover Eyedropper
        wait 45
        shot {shots}/eyedropper-toolbar.png
        presscontrol Eyedropper
        dragmove 589 558
        waitfor pointer Eyedropper 120
        wait 12
        shot {shots}/eyedropper-door.png
        release 589 558
        waitfor catalog 300
        wait 15
        shot {shots}/eyedropper-door-picked.png
        key escape
        waitfor noheld 60
        snapshot finish
        quit
    """,
    "buy-categories": """
        autodismiss
        waitfor lot 60000
        waitfor quiet 6000
        wait 120
        waitfor quiet 600
        key f2
        wait 30
        control Buy: Seating
        wait 30
        shot {shots}/buy-categories-0-seating.png
        control Back to function categories
        wait 20
        control Buy: Surfaces
        wait 30
        shot {shots}/buy-categories-1-surfaces.png
        control Back to function categories
        wait 20
        control Buy: Decorative
        wait 30
        shot {shots}/buy-categories-2-decorative.png
        control Back to function categories
        wait 20
        control Buy: Electronics
        wait 30
        shot {shots}/buy-categories-3-electronics.png
        control Back to function categories
        wait 20
        control Buy: Appliances
        wait 30
        shot {shots}/buy-categories-4-appliances.png
        control Back to function categories
        wait 20
        control Buy: Plumbing
        wait 30
        shot {shots}/buy-categories-5-plumbing.png
        control Back to function categories
        wait 20
        control Buy: Lighting
        wait 30
        shot {shots}/buy-categories-6-lighting.png
        control Back to function categories
        wait 20
        control Buy: Misc
        wait 30
        shot {shots}/buy-categories-7-misc.png
        control Back to function categories
        wait 20
        quit
    """,
    "build-categories": """
        autodismiss
        waitfor lot 60000
        waitfor quiet 6000
        wait 120
        waitfor quiet 600
        key f3
        wait 30
        control Doors
        wait 40
        shot {shots}/build-categories-0.png
        control Windows
        wait 40
        shot {shots}/build-categories-1.png
        control Stairs
        wait 40
        shot {shots}/build-categories-2.png
        control Trees and plants
        wait 40
        shot {shots}/build-categories-3.png
        control Fireplaces
        wait 40
        shot {shots}/build-categories-4.png
        control Wallpaper patterns
        wait 40
        shot {shots}/build-categories-5.png
        control Floor patterns
        wait 40
        shot {shots}/build-categories-6.png
        control Water
        wait 40
        shot {shots}/build-categories-7.png
        quit
    """,
    "buy-subsort": """
        autodismiss
        waitfor lot 60000
        waitfor quiet 6000
        wait 120
        waitfor quiet 600
        key f2
        wait 30
        control Buy: Seating
        wait 30
        control Buy: One
        wait 40
        shot {shots}/buy-subsort-0.png
        control Buy: Two
        wait 40
        shot {shots}/buy-subsort-1.png
        control Buy: Three
        wait 40
        shot {shots}/buy-subsort-2.png
        control Buy: Four
        wait 40
        shot {shots}/buy-subsort-3.png
        control Buy: Other
        wait 40
        shot {shots}/buy-subsort-4.png
        quit
    """,
    "buy-rooms": """
        autodismiss
        waitfor lot 60000
        waitfor quiet 6000
        wait 120
        waitfor quiet 600
        key f2
        wait 20
        shot {shots}/buy-rooms-1-function.png
        click 91 819
        wait 20
        shot {shots}/buy-rooms-2-room-mode.png
        control Buy: Kitchen
        wait 20
        shot {shots}/buy-rooms-3-kitchen.png
        control Buy: Appliances
        wait 20
        shot {shots}/buy-rooms-3-kitchen-appliances.png
        control Back to rooms
        wait 20
        shot {shots}/buy-rooms-3-back.png
        click 91 819
        wait 20
        shot {shots}/buy-rooms-4-function.png
        quit
    """,
    "modes": """
        autodismiss
        waitfor lot
        waitfor quiet
        key f2
        control Buy: Seating
        waitfor catalog 120
        shot {shots}/modes-1-buy.png
        move 580 887
        waitfor popup 120
        shot {shots}/modes-1-buy-popup.png
        key f3
        control Doors
        waitfor catalog 120
        move 665 887
        waitfor popup 120
        shot {shots}/modes-2-build.png
        key f1
        key home
        key home
        key home
        waitfor scene 120
        wait 20
        shot {shots}/modes-3-live-roofs.png
        key end
        key end
        key end
        key ,
        key -
        waitfor scene 120
        wait 180
        shot {shots}/modes-4-walls-down.png
        quit
    """,
    "classic-cheats": """
        autodismiss
        waitfor lot
        waitfor quiet
        autodismiss off
        key p
        key ctrl+shift+c
        type money 4321;rosebud;motives off;rotation 1
        key enter
        wait 60
        snapshot classic-funds
        key ctrl+shift+c
        type edit_char
        key enter
        waitfor creation 600
        waitfor preview 600
        shot {shots}/original.png
        control Next Head
        waitfor preview 600
        key escape
        wait 20
        key ctrl+shift+c
        type edit_char
        key enter
        waitfor creation 600
        waitfor preview 600
        shot {shots}/cancelled.png
        control Next Body
        waitfor preview 600
        shot {shots}/changed.png
        control Done
        wait 90
        shot {shots}/live.png
        key ctrl+shift+c
        type edit_char
        key enter
        waitfor creation 600
        waitfor preview 600
        shot {shots}/reopened.png
        key escape
        wait 15
        key ctrl+shift+c
        type help
        key enter
        waitfor dialog 300
        shot {shots}/commands.png
        key escape
        waitfor nodialog 300
        key ctrl+shift+c
        type interests
        key enter
        waitfor dialog 300
        shot {shots}/interests.png
        key escape
        waitfor nodialog 300
        key ctrl+shift+c
        type dog_me
        key enter
        wait 60
        shot {shots}/dog.png
        key ctrl+shift+c
        type person_me
        key enter
        wait 60
        shot {shots}/person.png
        key ctrl+shift+c
        type water_tool
        key enter
        waitfor catalog 300
        wait 25
        shot {shots}/pond.png
        key ctrl+shift+c
        type edit_grass 12;grid off
        key enter
        wait 45
        shot {shots}/grass.png
        quit
    """,
    "cheat-console": """
        autodismiss
        waitfor lot
        waitfor quiet
        autodismiss off
        key p
        snapshot before-cheat
        key ctrl+shift+c
        wait 2
        shot {shots}/cheat-console-open.png
        type rosebud;!;!
        wait 2
        shot {shots}/cheat-console-typed.png
        key enter
        wait 30
        snapshot after-cheat
        key ctrl+shift+c
        type boguscheat
        key enter
        waitfor dialog 300
        shot {shots}/cheat-console-error.png
        key escape
        waitfor nodialog 300
        key escape
        wait 2
        quit
    """,
    "catalog": """
        autodismiss
        waitfor lot
        waitfor quiet
        key f3
        control Floor patterns
        waitfor catalog 120
        sweep
        control Wallpaper patterns
        waitfor catalog 120
        sweep
        control Walls and fences
        waitfor catalog 120
        sweep
        control Water
        waitfor catalog 120
        sweep
        control Doors
        waitfor catalog 120
        sweep
        control Windows
        waitfor catalog 120
        sweep
        control Stairs
        waitfor catalog 120
        sweep
        control Trees and plants
        waitfor catalog 120
        sweep
        control Fireplaces
        waitfor catalog 120
        sweep
        key f2
        control Buy: Seating
        waitfor catalog 120
        sweep
        control Back to function categories
        waitfor catalog 120
        control Buy: Surfaces
        waitfor catalog 120
        sweep
        control Back to function categories
        waitfor catalog 120
        control Buy: Decorative
        waitfor catalog 120
        sweep
        control Back to function categories
        waitfor catalog 120
        control Buy: Electronics
        waitfor catalog 120
        sweep
        control Back to function categories
        waitfor catalog 120
        control Buy: Appliances
        waitfor catalog 120
        sweep
        control Back to function categories
        waitfor catalog 120
        control Buy: Plumbing
        waitfor catalog 120
        sweep
        control Back to function categories
        waitfor catalog 120
        control Buy: Lighting
        waitfor catalog 120
        sweep
        control Back to function categories
        waitfor catalog 120
        control Buy: Misc
        waitfor catalog 120
        sweep
        control Back to function categories
        waitfor catalog 120
        control Buy: Seating
        waitfor catalog 120
        click 440 887
        move 700 350
        waitfor placement 120
        shot {shots}/catalog-1-held.png
        key .
        waitfor placement 120
        shot {shots}/catalog-2-turned.png
        click 700 350
        waitfor placed 4 120
        click 440 887
        move 300 200
        waitfor placement 120
        drag 300 200 200 260
        waitfor placed 16 120
        move 640 900
        shot {shots}/catalog-3-placed.png
        quit
    """,
    "tso-objects": """
        autodismiss
        waitfor lot
        waitfor quiet
        key f2
        control Buy: Surfaces
        waitfor catalog 120
        sweep
        shot {shots}/tso-objects-sprinklers.png
        controls
        control Back to function categories
        waitfor catalog 120
        control Buy: Decorative
        waitfor catalog 120
        sweep
        shot {shots}/tso-objects-borders.png
        controls
        quit
    """,
    "diagonal-door": """
        autodismiss
        waitfor lot
        waitfor quiet
        key f3
        centerground 22 36
        wait 30
        control Walls and fences
        waitfor catalog 120
        control Wall Tool —
        control Walls up
        wait 40
        drag 493 392 714 392
        waitfor built 300
        drag 714 392 787 355
        waitfor built 300
        drag 787 355 603 263
        waitfor built 300
        drag 603 263 419 355
        waitfor built 300
        drag 419 355 493 392
        waitfor built 300
        wait 30
        shot {shots}/diagonal-door-room.png
        control Doors
        waitfor catalog 120
        catalogitem Walnut Door
        move 603 335
        waitfor placement valid 180
        shot {shots}/diagonal-door-hover.png
        click 603 335
        waitfor built 300
        wait 30
        key escape
        move 200 400
        wait 20
        shot {shots}/diagonal-door-level.png
        control Foundation tool
        waitfor catalog 120
        hold shift
        clickground 20 34
        hold none
        waitfor built 300
        move 200 400
        wait 40
        shot {shots}/diagonal-door-raised.png
        control Foundation Steps mode
        wait 20
        hold ctrl
        click 603 385
        hold none
        waitfor built 300
        move 200 400
        wait 30
        shot {shots}/diagonal-door-removed.png
        click 603 367
        waitfor built 300
        move 200 400
        wait 30
        control Walls up
        zoom near
        centerground 22 36
        wait 35
        shot {shots}/diagonal-door-near.png
        key ,
        waitfor scene 200
        wait 40
        centerground 22 36
        wait 20
        shot {shots}/diagonal-door-side.png
        key ,
        waitfor scene 200
        wait 40
        centerground 22 36
        wait 20
        shot {shots}/diagonal-door-back.png
        key ,
        waitfor scene 200
        wait 40
        centerground 22 36
        wait 20
        shot {shots}/diagonal-door-right.png
        key ,
        waitfor scene 200
        wait 40
        centerground 22 36
        wait 20
        shot {shots}/diagonal-door-front.png
        key f1
        wait 30
        cheat set_hour 10
        key 1
        control Walls down
        wait 40
        clickground 19 34
        waitfor menu 300
        choose Go Here
        key 3
        waitfor walked 19.5 34.5 2200
        key p
        shot {shots}/diagonal-door-inside.png
        control Walls up
        wait 45
        clickground 23 39
        waitfor menu 300
        choose Go Here
        key 1
        waitfor walked 21.5 36.5 1600
        shot {shots}/diagonal-door-crossing.png
        wait 4
        shot {shots}/diagonal-door-threshold.png
        wait 5
        shot {shots}/diagonal-door-descent.png
        wait 5
        shot {shots}/diagonal-door-bottom.png
        waitfor walked 23.5 39.5 1600
        key p
        shot {shots}/diagonal-door-outside.png
        quit
    """,
    "diagonal-panels": """
        autodismiss
        waitfor lot
        waitfor quiet
        key f3
        centerground 22 36
        wait 30
        control Walls and fences
        waitfor catalog 120
        control Wall Tool —
        control Walls up
        wait 40
        move 380 410
        waitfor cursor 120
        press 380 410
        dragmove 580 410
        dragmove 1040 410
        wait 20
        release 1040 410
        waitfor built 300
        wait 40
        control Doors
        waitfor catalog 120
        control Search catalog
        type Grand Entrance Double Door
        wait 40
        key enter
        waitfor catalog 300
        wait 20
        move 540 330
        waitfor placement valid 180
        click 540 330
        waitfor built 300
        wait 30
        key escape
        control Clear catalog search
        control Search catalog
        type Monticello Door
        wait 40
        key enter
        waitfor catalog 300
        wait 20
        move 660 330
        waitfor placement valid 180
        click 660 330
        waitfor built 300
        wait 30
        key escape
        control Clear catalog search
        key f2
        waitfor catalog 120
        control Search catalog
        type Medicine Cabinet
        wait 40
        key enter
        waitfor catalog 300
        wait 20
        move 719 330
        waitfor placement valid 180
        click 719 330
        waitfor built 300
        wait 30
        key escape
        move 200 400
        wait 20
        shot {shots}/diagonal-panels-front.png
        zoom near
        centerground 22 36
        wait 25
        shot {shots}/diagonal-panels-near.png
        zoom medium
        centerground 22 36
        wait 25
        shot {shots}/diagonal-panels-medium.png
        zoom far
        centerground 22 36
        wait 25
        shot {shots}/diagonal-panels-far.png
        zoom near
        key ,
        waitfor scene 200
        wait 40
        centerground 22 36
        wait 20
        shot {shots}/diagonal-panels-left.png
        key ,
        waitfor scene 200
        wait 40
        centerground 22 36
        wait 20
        shot {shots}/diagonal-panels-back.png
        key ,
        waitfor scene 200
        wait 40
        centerground 22 36
        wait 20
        shot {shots}/diagonal-panels-right.png
        quit
    """,
    "diagonal-coverage": diagonal_openings("diagonal-coverage",
        ("Windows", "FenestraKing Factory Window", 660), ("Buy", "Beaver Pelt Moosehead", 810)),
    "diagonal-complex": diagonal_openings("diagonal-complex",
        ("Windows", "FenestraKing Ventilation System", 660), ("Windows", "Solana Vista Window", 860)),
    "diagonal-detail": diagonal_openings("diagonal-detail",
        ("Doors", "Marquis de Happ", 540), ("Windows", "Fut-tronic Bubble Window", 660)),
    "diagonal-prints": diagonal_openings("diagonal-prints",
        ("Buy", "Tragic Clown", 490), ("Buy", "Forgotten Guinea Pig", 810),
        ("Buy", "Ferby Soda Sign", 660), ("Buy", "Spunky Junky", 560)),
    "diagonal-stone": diagonal_openings("diagonal-stone",
        ("Doors", "Doorless Arch", 540), ("Doors", "Gaily Gilded Gypsy Door", 660), ("Doors", "Threshold of Trepidation", 810)),
    "diagonal-clear": diagonal_openings("diagonal-clear",
        ("Doors", "Facticious Glass Door", 660), ("Windows", "Plate Glass Window", 810)),
    "diagonal-glazing": diagonal_openings("diagonal-glazing",
        ("Doors", "Deko Door", 540), ("Windows", "Stained Glass Window", 660), ("Windows", "Shutter at the Thought", 810)),
    "diagonal-wide": """
        autodismiss
        waitfor lot
        waitfor quiet
        key f3
        centerground 22 36
        wait 30
        control Walls and fences
        waitfor catalog 120
        control Wall Tool —
        control Walls up
        wait 40
        move 380 410
        waitfor cursor 120
        press 380 410
        dragmove 580 410
        dragmove 1040 410
        wait 20
        release 1040 410
        waitfor built 300
        wait 40
        control Windows
        waitfor catalog 120
        control Search catalog
        type Loft Window
        wait 40
        key enter
        waitfor catalog 300
        wait 20
        move 660 330
        waitfor placement valid 180
        click 660 330
        waitfor built 300
        wait 30
        key escape
        control Clear catalog search
        key f2
        waitfor catalog 120
        control Search catalog
        type Forgotten Guinea Pig
        wait 40
        key enter
        waitfor catalog 300
        wait 20
        move 810 330
        waitfor placement valid 180
        click 810 330
        waitfor built 300
        wait 30
        key escape
        control Clear catalog search
        control Search catalog
        type Turkish Turmoil
        wait 40
        key enter
        waitfor catalog 300
        wait 20
        move 860 330
        wait 25
        shot {shots}/diagonal-wide-light.png
        waitfor placement valid 180
        click 860 330
        waitfor built 300
        wait 30
        key escape
        move 200 400
        wait 20
        shot {shots}/diagonal-wide-front.png
        zoom near
        centerground 22 36
        wait 25
        shot {shots}/diagonal-wide-near.png
        zoom medium
        centerground 22 36
        wait 25
        shot {shots}/diagonal-wide-medium.png
        zoom far
        centerground 22 36
        wait 25
        shot {shots}/diagonal-wide-far.png
        zoom near
        key ,
        waitfor scene 200
        wait 40
        centerground 22 36
        wait 20
        shot {shots}/diagonal-wide-left.png
        key ,
        waitfor scene 200
        wait 40
        centerground 22 36
        wait 20
        shot {shots}/diagonal-wide-back.png
        key ,
        waitfor scene 200
        wait 40
        centerground 22 36
        wait 20
        shot {shots}/diagonal-wide-right.png
        quit
    """,
    "diagonal-decor": """
        autodismiss
        waitfor lot
        waitfor quiet
        key f3
        centerground 22 36
        wait 30
        control Walls and fences
        waitfor catalog 120
        control Wall Tool —
        control Walls up
        wait 40
        move 380 410
        waitfor cursor 120
        press 380 410
        dragmove 580 410
        dragmove 940 410
        wait 20
        release 940 410
        waitfor built 300
        wait 40
        key f2
        waitfor catalog 120
        control Search catalog
        type Sandy Shoreline
        wait 40
        key enter
        waitfor catalog 300
        wait 20
        move 540 330
        waitfor placement valid 180
        click 540 330
        waitfor built 300
        wait 30
        key escape
        control Clear catalog search
        control Search catalog
        type Long Horn
        wait 40
        key enter
        waitfor catalog 300
        wait 20
        move 660 330
        waitfor placement valid 180
        click 660 330
        waitfor built 300
        wait 30
        key escape
        control Clear catalog search
        control Search catalog
        type Watercolor
        wait 40
        key enter
        waitfor catalog 300
        wait 20
        move 719 330
        waitfor placement valid 180
        click 719 330
        waitfor built 300
        wait 30
        key escape
        control Clear catalog search
        control Search catalog
        type Jungle Jumble
        wait 40
        key enter
        waitfor catalog 300
        wait 20
        move 810 330
        waitfor placement valid 180
        click 810 330
        waitfor built 300
        wait 30
        key escape
        move 200 400
        wait 20
        shot {shots}/diagonal-decor-front.png
        zoom near
        centerground 22 36
        wait 25
        shot {shots}/diagonal-decor-near.png
        zoom medium
        centerground 22 36
        wait 25
        shot {shots}/diagonal-decor-medium.png
        zoom far
        centerground 22 36
        wait 25
        shot {shots}/diagonal-decor-far.png
        zoom near
        key ,
        waitfor scene 200
        wait 40
        centerground 22 36
        wait 20
        shot {shots}/diagonal-decor-left.png
        key ,
        waitfor scene 200
        wait 40
        centerground 22 36
        wait 20
        shot {shots}/diagonal-decor-back.png
        key ,
        waitfor scene 200
        wait 40
        centerground 22 36
        wait 20
        shot {shots}/diagonal-decor-right.png
        quit
    """,
    "diagonal-wall": """
        autodismiss
        waitfor lot
        waitfor quiet
        key f3
        centerground 22 36
        wait 30
        control Walls and fences
        waitfor catalog 120
        control Wall Tool —
        control Walls up
        wait 40
        move 380 410
        waitfor cursor 120
        press 380 410
        dragmove 580 410
        dragmove 940 410
        wait 20
        release 940 410
        waitfor built 300
        wait 40
        control Windows
        waitfor catalog 120
        catalogitem Single-Hung
        move 540 330
        waitfor placement valid 180
        shot {shots}/diagonal-hover.png
        click 540 330
        waitfor built 300
        wait 30
        move 200 400
        shot {shots}/diagonal-window.png
        key escape
        control Search catalog
        type Monticello Window
        wait 40
        key enter
        waitfor catalog 300
        move 719 334
        waitfor placement valid 180
        click 719 334
        waitfor built 300
        wait 30
        key escape
        control Clear catalog search
        control Search catalog
        type Windsor Window
        wait 40
        key enter
        waitfor catalog 300
        move 810 334
        waitfor placement valid 180
        shot {shots}/diagonal-windsor-preview.png
        click 810 334
        waitfor built 300
        wait 30
        key escape
        control Clear catalog search
        key f2
        waitfor catalog 120
        control Search catalog
        type Watercolor
        wait 25
        key enter
        waitfor catalog 300
        wait 20
        move 660 330
        waitfor placement valid 180
        shot {shots}/diagonal-paint.png
        click 660 330
        waitfor built 300
        wait 30
        key escape
        move 200 400
        wait 20
        shot {shots}/diagonal-front.png
        zoom near
        centerground 22 36
        wait 25
        shot {shots}/diagonal-near.png
        zoom medium
        centerground 22 36
        wait 25
        shot {shots}/diagonal-medium.png
        zoom far
        centerground 22 36
        wait 25
        shot {shots}/diagonal-far.png
        zoom near
        key ,
        waitfor scene 200
        wait 40
        centerground 22 36
        wait 20
        shot {shots}/diagonal-left.png
        key ,
        waitfor scene 200
        wait 40
        centerground 22 36
        wait 20
        shot {shots}/diagonal-back.png
        key ,
        waitfor scene 200
        wait 40
        centerground 22 36
        wait 20
        shot {shots}/diagonal-right.png
        key ,
        waitfor scene 200
        wait 40
        key f1
        key 1
        wait 100
        control Walls up
        zoom medium
        centerground 22 36
        wait 40
        shot {shots}/diagonal-live.png
        key end
        key end
        wait 40
        shot {shots}/diagonal-down.png
        quit
    """,
    "wall-scaffold": """
        autodismiss
        waitfor lot
        waitfor quiet
        key f3
        control Walls and fences
        waitfor catalog 120
        shot {shots}/wall-scaffold-0-catalog.png
        control Wall Tool —
        control Walls up
        wait 60
        move 900 640
        waitfor cursor 120
        press 900 640
        dragmove 960 610
        dragmove 1020 580
        dragmove 1080 550
        wait 90
        shot {shots}/wall-scaffold-1-dragging.png
        snapshot before-wall
        release 1080 550
        waitfor sound ui_bld_dragtool_mouseup 10
        waitfor built 300
        wait 60
        shot {shots}/wall-scaffold-2-built.png
        quit
    """,
    "build-tools": """
        autodismiss
        waitfor lot
        waitfor quiet
        key f3
        control Walls and fences
        waitfor catalog 120
        control White Picket Fence
        move 920 420
        waitfor cursor 120
        control Undo construction
        move 920 420
        waitfor cursor 120
        shot {shots}/build-tools-1-wall-cursor.png
        hold ctrl
        move 930 430
        waitfor pointer SimsDelete 60
        hold none
        move 920 420
        snapshot before-fence
        drag 920 420 1075 498
        waitfor sound ui_bld_dragtool_mouseup 10
        waitfor built 300
        waitfor spent before-fence 300
        waitfor canundo 120
        snapshot with-fence
        control Undo construction
        waitfor matches before-fence 300
        waitfor canredo 120
        shot {shots}/build-tools-undo.png
        control Redo construction
        waitfor matches with-fence 300
        waitfor canundo 120
        shot {shots}/build-tools-redo.png
        centerground 4 20
        wait 60
        drag 500 420 520 430
        waitfor sound ui_error 10
        centerground 20 22
        wait 60
        move 300 250
        waitfor cursor 120
        shot {shots}/build-tools-2-wall.png
        centerground 24 37
        wait 60
        control Terrain
        control Raise terrain
        move 640 429
        waitfor cursor 120
        waitfor pointer SimsRaise 60
        shot {shots}/build-tools-3-raise.png
        snapshot before-terrain
        drag 640 429 640 424
        waitfor built 300
        waitfor spent before-terrain 300
        snapshot raised-terrain
        control Lower terrain
        move 640 429
        waitfor cursor 120
        waitfor pointer SimsLower 60
        control Level terrain
        move 640 429
        waitfor cursor 120
        waitfor pointer SimsLevel 60
        control Grass
        move 640 429
        waitfor cursor 120
        shot {shots}/build-tools-4-grass.png
        click 640 413
        waitfor greener raised-terrain 300
        snapshot painted-terrain
        shot {shots}/build-tools-5-painted-grass.png
        key s
        waitfor nodialog 120
        cheat load 5
        waitfor nodialog 120
        waitfor matches painted-terrain 600
        shot {shots}/build-tools-6-reloaded-grass.png
        quit
    """,
    "basement": """
        autodismiss
        waitfor lot
        waitfor quiet
        cheat motherlode
        wait 20
        key f3
        control Foundation tool
        waitfor catalog 2400
        control Basement mode
        wait 10
        hover Basement mode
        wait 20
        shot {shots}/basement-0-popup.png
        centerground 24 36
        wait 30
        clickground 22 33
        wait 12
        clickground 22 34
        wait 12
        clickground 22 35
        wait 12
        clickground 22 36
        wait 12
        clickground 22 37
        wait 12
        clickground 22 38
        wait 12
        clickground 23 33
        wait 12
        clickground 23 34
        wait 12
        clickground 23 35
        wait 12
        clickground 23 36
        wait 12
        clickground 23 37
        wait 12
        clickground 23 38
        wait 12
        clickground 24 33
        wait 12
        clickground 24 34
        wait 12
        clickground 24 35
        wait 12
        clickground 24 36
        wait 12
        clickground 24 37
        wait 12
        clickground 24 38
        wait 12
        clickground 25 33
        wait 12
        clickground 25 34
        wait 12
        clickground 25 35
        wait 12
        clickground 25 36
        wait 12
        clickground 25 37
        wait 12
        clickground 25 38
        wait 12
        clickground 26 33
        wait 12
        clickground 26 34
        wait 12
        clickground 26 35
        wait 12
        clickground 26 36
        wait 12
        clickground 26 37
        wait 12
        clickground 26 38
        wait 12
        clickground 27 33
        wait 12
        clickground 27 34
        wait 12
        clickground 27 35
        wait 12
        clickground 27 36
        wait 12
        clickground 27 37
        wait 12
        clickground 27 38
        wait 12
        waitfor built 300
        wait 30
        shot {shots}/basement-1-dug-ground.png
        key pagedown
        wait 90
        shot {shots}/basement-2-view.png
        control Stairs
        waitfor catalog 1200
        wait 30
        catalogitem Stone Staircase
        wait 20
        moveground 23 37
        wait 30
        shot {shots}/basement-3-stairs-ghost.png
        clickground 23 37
        wait 60
        key escape
        wait 20
        shot {shots}/basement-4-stairs-placed.png
        objects stair
        key pageup
        wait 30
        waitfor scene 1200
        wait 120
        shot {shots}/basement-5-ground-stairwell.png
        control Floor patterns
        waitfor catalog 1200
        wait 30
        catalogitem e
        wait 20
        clickground 24 33
        wait 6
        clickground 25 33
        wait 6
        clickground 26 33
        wait 6
        clickground 27 33
        wait 6
        clickground 24 34
        wait 6
        clickground 25 34
        wait 6
        clickground 26 34
        wait 6
        clickground 27 34
        wait 6
        clickground 24 35
        wait 6
        clickground 25 35
        wait 6
        clickground 26 35
        wait 6
        clickground 27 35
        wait 6
        wait 30
        key escape
        wait 30
        shot {shots}/basement-5a-floor-over.png
        key f1
        wait 30
        cheat set_hour 10
        wait 30
        shot {shots}/basement-5b-ground-live.png
        key pagedown
        wait 30
        waitfor scene 1200
        wait 60
        clickground 26 37
        waitfor menu 300
        choose Go Here
        key 3
        waitfor walked 26.5 37.5 2500
        key p
        shot {shots}/basement-7-arrived.png
        key pageup
        wait 30
        waitfor scene 1200
        wait 120
        shot {shots}/basement-8-ground-live.png
        quit
    """,
    "basement-house": """
        autodismiss
        waitfor lot
        waitfor quiet
        cheat motherlode
        wait 20
        key f3
        control Foundation tool
        waitfor catalog 2400
        centerground 22 36
        wait 30
        hold shift
        click 957 272
        hold none
        waitfor built 300
        wait 60
        control Basement mode
        wait 10
        clickground 22 33
        wait 12
        clickground 22 34
        wait 12
        clickground 22 35
        wait 12
        clickground 22 36
        wait 12
        clickground 23 33
        wait 12
        clickground 23 34
        wait 12
        clickground 23 35
        wait 12
        clickground 23 36
        wait 12
        clickground 24 33
        wait 12
        clickground 24 34
        wait 12
        clickground 24 35
        wait 12
        clickground 24 36
        wait 12
        clickground 25 33
        wait 12
        clickground 25 34
        wait 12
        clickground 25 35
        wait 12
        clickground 25 36
        wait 12
        wait 120
        shot {shots}/basement-house-0-dug.png
        control Floor 16
        wait 30
        waitfor scene 1200
        wait 120
        shot {shots}/basement-house-1-build-basement.png
        control Floor 1
        wait 30
        waitfor scene 1200
        wait 120
        key f1
        wait 120
        shot {shots}/basement-house-2-live-ground.png
        control Floor 16
        wait 30
        waitfor scene 1200
        wait 120
        shot {shots}/basement-house-3-live-basement.png
        control Floor 2
        wait 30
        waitfor scene 1200
        wait 120
        shot {shots}/basement-house-4-live-upper.png
        quit
    """,
    "foundation": """
        autodismiss
        waitfor lot
        waitfor quiet
        key f3
        control Foundation tool
        waitfor catalog 120
        hover Foundation mode
        wait 20
        shot {shots}/foundation-0-popup.png
        control Tall Foundation
        wait 10
        hover Tall Foundation
        wait 20
        shot {shots}/foundation-0-height.png
        centerground 22 36
        wait 30
        clickground 21 35
        wait 20
        clickground 21 36
        wait 20
        clickground 21 37
        wait 20
        clickground 22 35
        wait 20
        clickground 22 36
        wait 20
        clickground 22 37
        wait 20
        clickground 23 35
        wait 20
        clickground 23 36
        wait 20
        clickground 23 37
        wait 20
        waitfor built 300
        wait 30
        shot {shots}/foundation-1-laid.png
        control Foundation Steps mode
        clickground 24 36
        wait 30
        waitfor built 300
        wait 30
        shot {shots}/foundation-2-steps.png
        control Foundation mode
        click 1206 874
        wait 10
        clickground 21 35
        wait 20
        clickground 22 35
        wait 20
        control Low Foundation
        clickground 21 37
        wait 20
        waitfor built 300
        wait 30
        shot {shots}/foundation-2b-styles.png
        key s
        waitfor nodialog 120
        cheat load 5
        waitfor nodialog 120
        wait 120
        shot {shots}/foundation-3-reloaded.png
        quit
    """,
    "foundation-paint": """
        autodismiss
        waitfor lot
        waitfor quiet
        key f3
        control Foundation tool
        waitfor catalog 120
        control Tall Foundation
        centerground 22 36
        wait 30
        clickground 21 35
        wait 20
        clickground 21 36
        wait 20
        clickground 21 37
        wait 20
        clickground 22 35
        wait 20
        clickground 22 36
        wait 20
        clickground 22 37
        wait 20
        clickground 23 35
        wait 20
        clickground 23 36
        wait 20
        clickground 23 37
        wait 20
        waitfor built 300
        wait 30
        shot {shots}/foundation-paint-0-built.png
        control Wallpaper patterns
        waitfor catalog 120
        control Banana Bricks
        wait 10
        click 622 440
        waitfor built 300
        wait 30
        shot {shots}/foundation-paint-1-side.png
        control "Oceanic" Wall Paper
        wait 10
        hold shift
        click 735 393
        hold none
        waitfor built 300
        wait 30
        shot {shots}/foundation-paint-2-whole.png
        quit
    """,
    "foundation-slope": """
        autodismiss
        waitfor lot
        waitfor quiet
        key f3
        waitfor catalog 120
        control Terrain Tool
        wait 30
        centerground 22 36
        wait 30
        clickground 22 36
        wait 20
        clickground 22 36
        wait 20
        clickground 22 36
        wait 120
        shot {shots}/foundation-slope-0-bump.png
        control Foundation tool
        waitfor catalog 120
        clickground 21 35
        wait 20
        clickground 22 35
        wait 20
        clickground 21 36
        wait 20
        clickground 22 36
        waitfor built 300
        wait 30
        shot {shots}/foundation-slope-1-levelled.png
        quit
    """,
    "foundation-shadow": """
        autodismiss
        waitfor lot
        waitfor quiet
        key f3
        control Foundation tool
        waitfor catalog 120
        centerground 22 36
        wait 30
        hold shift
        click 957 272
        hold none
        waitfor built 300
        wait 60
        key f1
        waitfor nodialog 120
        key home
        key home
        key home
        centerground 24 27
        waitfor scene 120
        ui off
        cursor off
        timesweep 900 900 60
        wait 60
        shot {shots}/foundation-shadow-raised-900.png
        timesweep 600 600 60
        wait 60
        shot {shots}/foundation-shadow-raised-600.png
        timesweep 450 450 60
        wait 60
        shot {shots}/foundation-shadow-raised-450.png
        timesweep 1050 1050 60
        wait 60
        shot {shots}/foundation-shadow-raised-1050.png
        timesweep 600 600 60
        key end
        wait 60
        shot {shots}/foundation-shadow-raised-cut.png
        key end
        wait 60
        shot {shots}/foundation-shadow-raised-down.png
        quit
    """,
    "foundation-room": """
        autodismiss
        waitfor lot
        waitfor quiet
        key f3
        centerground 22 36
        wait 30
        control Walls and fences
        waitfor catalog 120
        control Wall Tool —
        wait 30
        move 640 330
        waitfor cursor 120
        hold shift
        press 640 330
        dragmove 640 400
        dragmove 640 477
        wait 30
        release 640 477
        hold none
        waitfor built 300
        wait 60
        shot {shots}/foundation-room-0-walls.png
        control Foundation tool
        waitfor catalog 120
        hold shift
        click 641 350
        hold none
        waitfor built 300
        wait 60
        shot {shots}/foundation-room-1-raised.png
        control Doors
        waitfor catalog 120
        catalogitem door
        wait 20
        move 680 340
        wait 30
        shot {shots}/foundation-room-2-door-hover.png
        click 680 340
        wait 60
        move 608 340
        wait 30
        shot {shots}/foundation-room-3-door2-hover.png
        click 608 340
        wait 60
        shot {shots}/foundation-room-4-doors.png
        quit
    """,
    "foundation-edge": """
        autodismiss
        waitfor lot
        waitfor quiet
        key f3
        centerground 22 36
        wait 30
        control Walls and fences
        waitfor catalog 120
        control Wall Tool —
        wait 30
        move 640 330
        waitfor cursor 120
        hold shift
        press 640 330
        dragmove 640 400
        dragmove 640 477
        wait 30
        release 640 477
        hold none
        waitfor built 300
        wait 60
        shot {shots}/foundation-edge-0-walls.png
        control Foundation tool
        waitfor catalog 120
        drag 620 340 650 385
        waitfor built 300
        wait 60
        shot {shots}/foundation-edge-1-raised.png
        control Doors
        waitfor catalog 120
        catalogitem door
        wait 20
        control Walls up
        wait 60
        probe 560 200
        probe 560 208
        probe 560 216
        probe 560 224
        probe 560 232
        probe 560 240
        probe 560 248
        probe 560 256
        probe 560 264
        probe 560 272
        probe 560 280
        probe 560 288
        probe 560 296
        probe 560 304
        probe 560 312
        probe 560 320
        probe 560 328
        probe 560 336
        probe 560 344
        probe 560 352
        probe 560 360
        probe 560 368
        probe 560 376
        probe 560 384
        probe 560 392
        probe 560 400
        probe 560 408
        probe 560 416
        probe 570 200
        probe 570 208
        probe 570 216
        probe 570 224
        probe 570 232
        probe 570 240
        probe 570 248
        probe 570 256
        probe 570 264
        probe 570 272
        probe 570 280
        probe 570 288
        probe 570 296
        probe 570 304
        probe 570 312
        probe 570 320
        probe 570 328
        probe 570 336
        probe 570 344
        probe 570 352
        probe 570 360
        probe 570 368
        probe 570 376
        probe 570 384
        probe 570 392
        probe 570 400
        probe 570 408
        probe 570 416
        probe 580 200
        probe 580 208
        probe 580 216
        probe 580 224
        probe 580 232
        probe 580 240
        probe 580 248
        probe 580 256
        probe 580 264
        probe 580 272
        probe 580 280
        probe 580 288
        probe 580 296
        probe 580 304
        probe 580 312
        probe 580 320
        probe 580 328
        probe 580 336
        probe 580 344
        probe 580 352
        probe 580 360
        probe 580 368
        probe 580 376
        probe 580 384
        probe 580 392
        probe 580 400
        probe 580 408
        probe 580 416
        probe 590 200
        probe 590 208
        probe 590 216
        probe 590 224
        probe 590 232
        probe 590 240
        probe 590 248
        probe 590 256
        probe 590 264
        probe 590 272
        probe 590 280
        probe 590 288
        probe 590 296
        probe 590 304
        probe 590 312
        probe 590 320
        probe 590 328
        probe 590 336
        probe 590 344
        probe 590 352
        probe 590 360
        probe 590 368
        probe 590 376
        probe 590 384
        probe 590 392
        probe 590 400
        probe 590 408
        probe 590 416
        probe 600 200
        probe 600 208
        probe 600 216
        probe 600 224
        probe 600 232
        probe 600 240
        probe 600 248
        probe 600 256
        probe 600 264
        probe 600 272
        probe 600 280
        probe 600 288
        probe 600 296
        probe 600 304
        probe 600 312
        probe 600 320
        probe 600 328
        probe 600 336
        probe 600 344
        probe 600 352
        probe 600 360
        probe 600 368
        probe 600 376
        probe 600 384
        probe 600 392
        probe 600 400
        probe 600 408
        probe 600 416
        probe 610 200
        probe 610 208
        probe 610 216
        probe 610 224
        probe 610 232
        probe 610 240
        probe 610 248
        probe 610 256
        probe 610 264
        probe 610 272
        probe 610 280
        probe 610 288
        probe 610 296
        probe 610 304
        probe 610 312
        probe 610 320
        probe 610 328
        probe 610 336
        probe 610 344
        probe 610 352
        probe 610 360
        probe 610 368
        probe 610 376
        probe 610 384
        probe 610 392
        probe 610 400
        probe 610 408
        probe 610 416
        probe 620 200
        probe 620 208
        probe 620 216
        probe 620 224
        probe 620 232
        probe 620 240
        probe 620 248
        probe 620 256
        probe 620 264
        probe 620 272
        probe 620 280
        probe 620 288
        probe 620 296
        probe 620 304
        probe 620 312
        probe 620 320
        probe 620 328
        probe 620 336
        probe 620 344
        probe 620 352
        probe 620 360
        probe 620 368
        probe 620 376
        probe 620 384
        probe 620 392
        probe 620 400
        probe 620 408
        probe 620 416
        probe 630 200
        probe 630 208
        probe 630 216
        probe 630 224
        probe 630 232
        probe 630 240
        probe 630 248
        probe 630 256
        probe 630 264
        probe 630 272
        probe 630 280
        probe 630 288
        probe 630 296
        probe 630 304
        probe 630 312
        probe 630 320
        probe 630 328
        probe 630 336
        probe 630 344
        probe 630 352
        probe 630 360
        probe 630 368
        probe 630 376
        probe 630 384
        probe 630 392
        probe 630 400
        probe 630 408
        probe 630 416
        probe 640 200
        probe 640 208
        probe 640 216
        probe 640 224
        probe 640 232
        probe 640 240
        probe 640 248
        probe 640 256
        probe 640 264
        probe 640 272
        probe 640 280
        probe 640 288
        probe 640 296
        probe 640 304
        probe 640 312
        probe 640 320
        probe 640 328
        probe 640 336
        probe 640 344
        probe 640 352
        probe 640 360
        probe 640 368
        probe 640 376
        probe 640 384
        probe 640 392
        probe 640 400
        probe 640 408
        probe 640 416
        probe 650 200
        probe 650 208
        probe 650 216
        probe 650 224
        probe 650 232
        probe 650 240
        probe 650 248
        probe 650 256
        probe 650 264
        probe 650 272
        probe 650 280
        probe 650 288
        probe 650 296
        probe 650 304
        probe 650 312
        probe 650 320
        probe 650 328
        probe 650 336
        probe 650 344
        probe 650 352
        probe 650 360
        probe 650 368
        probe 650 376
        probe 650 384
        probe 650 392
        probe 650 400
        probe 650 408
        probe 650 416
        probe 660 200
        probe 660 208
        probe 660 216
        probe 660 224
        probe 660 232
        probe 660 240
        probe 660 248
        probe 660 256
        probe 660 264
        probe 660 272
        probe 660 280
        probe 660 288
        probe 660 296
        probe 660 304
        probe 660 312
        probe 660 320
        probe 660 328
        probe 660 336
        probe 660 344
        probe 660 352
        probe 660 360
        probe 660 368
        probe 660 376
        probe 660 384
        probe 660 392
        probe 660 400
        probe 660 408
        probe 660 416
        probe 670 200
        probe 670 208
        probe 670 216
        probe 670 224
        probe 670 232
        probe 670 240
        probe 670 248
        probe 670 256
        probe 670 264
        probe 670 272
        probe 670 280
        probe 670 288
        probe 670 296
        probe 670 304
        probe 670 312
        probe 670 320
        probe 670 328
        probe 670 336
        probe 670 344
        probe 670 352
        probe 670 360
        probe 670 368
        probe 670 376
        probe 670 384
        probe 670 392
        probe 670 400
        probe 670 408
        probe 670 416
        probe 680 200
        probe 680 208
        probe 680 216
        probe 680 224
        probe 680 232
        probe 680 240
        probe 680 248
        probe 680 256
        probe 680 264
        probe 680 272
        probe 680 280
        probe 680 288
        probe 680 296
        probe 680 304
        probe 680 312
        probe 680 320
        probe 680 328
        probe 680 336
        probe 680 344
        probe 680 352
        probe 680 360
        probe 680 368
        probe 680 376
        probe 680 384
        probe 680 392
        probe 680 400
        probe 680 408
        probe 680 416
        probe 690 200
        probe 690 208
        probe 690 216
        probe 690 224
        probe 690 232
        probe 690 240
        probe 690 248
        probe 690 256
        probe 690 264
        probe 690 272
        probe 690 280
        probe 690 288
        probe 690 296
        probe 690 304
        probe 690 312
        probe 690 320
        probe 690 328
        probe 690 336
        probe 690 344
        probe 690 352
        probe 690 360
        probe 690 368
        probe 690 376
        probe 690 384
        probe 690 392
        probe 690 400
        probe 690 408
        probe 690 416
        probe 700 200
        probe 700 208
        probe 700 216
        probe 700 224
        probe 700 232
        probe 700 240
        probe 700 248
        probe 700 256
        probe 700 264
        probe 700 272
        probe 700 280
        probe 700 288
        probe 700 296
        probe 700 304
        probe 700 312
        probe 700 320
        probe 700 328
        probe 700 336
        probe 700 344
        probe 700 352
        probe 700 360
        probe 700 368
        probe 700 376
        probe 700 384
        probe 700 392
        probe 700 400
        probe 700 408
        probe 700 416
        probe 710 200
        probe 710 208
        probe 710 216
        probe 710 224
        probe 710 232
        probe 710 240
        probe 710 248
        probe 710 256
        probe 710 264
        probe 710 272
        probe 710 280
        probe 710 288
        probe 710 296
        probe 710 304
        probe 710 312
        probe 710 320
        probe 710 328
        probe 710 336
        probe 710 344
        probe 710 352
        probe 710 360
        probe 710 368
        probe 710 376
        probe 710 384
        probe 710 392
        probe 710 400
        probe 710 408
        probe 710 416
        probe 720 200
        probe 720 208
        probe 720 216
        probe 720 224
        probe 720 232
        probe 720 240
        probe 720 248
        probe 720 256
        probe 720 264
        probe 720 272
        probe 720 280
        probe 720 288
        probe 720 296
        probe 720 304
        probe 720 312
        probe 720 320
        probe 720 328
        probe 720 336
        probe 720 344
        probe 720 352
        probe 720 360
        probe 720 368
        probe 720 376
        probe 720 384
        probe 720 392
        probe 720 400
        probe 720 408
        probe 720 416
        probe 730 200
        probe 730 208
        probe 730 216
        probe 730 224
        probe 730 232
        probe 730 240
        probe 730 248
        probe 730 256
        probe 730 264
        probe 730 272
        probe 730 280
        probe 730 288
        probe 730 296
        probe 730 304
        probe 730 312
        probe 730 320
        probe 730 328
        probe 730 336
        probe 730 344
        probe 730 352
        probe 730 360
        probe 730 368
        probe 730 376
        probe 730 384
        probe 730 392
        probe 730 400
        probe 730 408
        probe 730 416
        move 684 300
        wait 20
        shot {shots}/foundation-edge-wallsup.png
        quit
    """,
    "foundation-pick": """
        autodismiss
        waitfor lot
        waitfor quiet
        key f3
        centerground 22 36
        wait 30
        control Walls and fences
        waitfor catalog 120
        control Wall Tool —
        wait 30
        move 640 330
        waitfor cursor 120
        hold shift
        press 640 330
        dragmove 640 400
        dragmove 640 477
        wait 30
        release 640 477
        hold none
        waitfor built 300
        wait 60
        shot {shots}/foundation-pick-0-walls.png
        control Foundation tool
        waitfor catalog 120
        drag 620 340 650 385
        waitfor built 300
        wait 60
        shot {shots}/foundation-pick-1-raised.png
        key f2
        control Buy: Seating
        waitfor catalog 120
        catalogitem a
        wait 20
        centerground 21 35
        waitfor scene 120
        wait 30
        moveground 20 34
        wait 15
        moveground 21 34
        wait 15
        moveground 20 35
        wait 15
        moveground 21 35
        wait 15
        shot {shots}/foundation-pick-r0.png
        key [
        wait 30
        centerground 21 35
        waitfor scene 120
        wait 30
        moveground 20 34
        wait 15
        moveground 21 34
        wait 15
        moveground 20 35
        wait 15
        moveground 21 35
        wait 15
        shot {shots}/foundation-pick-r1.png
        key [
        wait 30
        centerground 21 35
        waitfor scene 120
        wait 30
        moveground 20 34
        wait 15
        moveground 21 34
        wait 15
        moveground 20 35
        wait 15
        moveground 21 35
        wait 15
        shot {shots}/foundation-pick-r2.png
        key [
        wait 30
        centerground 21 35
        waitfor scene 120
        wait 30
        moveground 20 34
        wait 15
        moveground 21 34
        wait 15
        moveground 20 35
        wait 15
        moveground 21 35
        wait 15
        shot {shots}/foundation-pick-r3.png
        key [
        wait 30
        quit
    """,
    "foundation-hill": """
        autodismiss
        waitfor lot
        waitfor quiet
        key f3
        centerground 22 36
        wait 30
        control Terrain Tool
        wait 30
        clickground 23 35
        wait 20
        clickground 23 35
        wait 20
        clickground 23 35
        wait 120
        shot {shots}/foundation-hill-0-bump.png
        control Walls and fences
        waitfor catalog 120
        control Wall Tool —
        wait 30
        move 640 330
        waitfor cursor 120
        hold shift
        press 640 330
        dragmove 640 400
        dragmove 640 477
        wait 30
        release 640 477
        hold none
        waitfor built 300
        wait 60
        shot {shots}/foundation-hill-0-walls.png
        control Foundation tool
        waitfor catalog 120
        drag 620 340 650 385
        waitfor built 300
        wait 60
        shot {shots}/foundation-hill-1-raised.png
        control Doors
        waitfor catalog 120
        catalogitem door
        wait 20
        move 690 330
        wait 5
        probe 684 336
        probe 684 300
        move 684 336
        wait 30
        shot {shots}/foundation-hill-door.png
        click 684 336
        wait 60
        quit
    """,
    "foundation-first": """
        autodismiss
        waitfor lot
        waitfor quiet
        key f3
        centerground 22 36
        wait 30
        control Foundation tool
        waitfor catalog 120
        move 560 330
        wait 10
        drag 560 330 720 370
        waitfor built 300
        wait 60
        shot {shots}/foundation-first-0-slab.png
        control Walls and fences
        waitfor catalog 120
        control Wall Tool —
        wait 30
        move 640 300
        waitfor cursor 120
        hold shift
        press 640 300
        dragmove 640 380
        dragmove 640 447
        wait 30
        release 640 447
        hold none
        waitfor built 300
        wait 60
        shot {shots}/foundation-first-1-walls.png
        control Doors
        waitfor catalog 120
        catalogitem door
        wait 20
        move 684 336
        wait 30
        shot {shots}/foundation-first-2-hover.png
        click 684 336
        wait 60
        move 612 342
        wait 30
        click 612 342
        wait 60
        shot {shots}/foundation-first-3-doors.png
        quit
    """,
    "perf-play": """
        autodismiss
        waitfor lot
        waitfor quiet
        key f3
        control Foundation tool
        waitfor catalog 120
        centerground 22 36
        wait 30
        hold shift
        click 957 272
        hold none
        waitfor built 300
        wait 60
        key f1
        waitfor nodialog 120
        keep-speed 3
        key 3
        wait 900
        pan 200 0
        wait 300
        pan -200 100
        wait 300
        key home
        wait 600
        shot {shots}/perf-play.png
        quit
    """,
    "perf-pip": """
        autodismiss
        waitfor lot
        waitfor quiet
        key f3
        control Foundation tool
        waitfor catalog 120
        centerground 22 36
        wait 30
        hold shift
        click 957 272
        hold none
        waitfor built 300
        wait 60
        key f1
        waitfor nodialog 120
        keep-speed 3
        key 3
        waitfor pip 20000
        wait 40
        shot {shots}/perf-pip-0-open.png
        wait 240
        shot {shots}/perf-pip-1-later.png
        quit
    """,
    "perf-plain": """
        autodismiss
        waitfor lot
        waitfor quiet
        key f3
        control Foundation tool
        waitfor catalog 120
        centerground 22 36
        wait 30
        hold shift
        click 957 272
        hold none
        waitfor built 300
        wait 60
        key f1
        waitfor nodialog 120
        keep-speed 3
        key 3
        wait 900
        pan 200 0
        wait 300
        pan -200 100
        wait 300
        key home
        wait 600
        shot {shots}/perf-plain.png
        quit
    """,
    "foundation-house": """
        autodismiss
        waitfor lot
        waitfor quiet
        key f3
        control Foundation tool
        waitfor catalog 120
        centerground 22 36
        wait 30
        shot {shots}/foundation-house-0-before.png
        hold shift
        click 957 272
        hold none
        waitfor built 300
        wait 60
        shot {shots}/foundation-house-1-raised.png
        key f1
        waitfor nodialog 120
        key home
        key home
        key home
        centerground 24 27
        waitfor scene 120
        ui off
        cursor off
        wait 60
        shot {shots}/foundation-house-2-roofs.png
        key ,
        centerground 24 27
        waitfor scene 120
        wait 60
        shot {shots}/foundation-house-2-turned.png
        key ,
        centerground 24 27
        waitfor scene 120
        wait 60
        timesweep 540 540 60
        wait 60
        shot {shots}/foundation-house-r540.png
        timesweep 720 720 60
        wait 60
        shot {shots}/foundation-house-r720.png
        timesweep 900 900 60
        wait 60
        shot {shots}/foundation-house-r900.png
        timesweep 1050 1050 60
        wait 60
        shot {shots}/foundation-house-r1050.png
        timesweep 720 720 60
        zoom closer
        wait 90
        shot {shots}/foundation-house-close.png
        quit
    """,
    "language-restart": """
        autodismiss
        waitfor lot
        waitfor quiet
        key f5
        wait 10
        control Opções de Jogo
        wait 30
        shot {shots}/language-3-portuguese.png
        control Next Play Page
        wait 15
        control Next Play Page
        wait 15
        control Language
        key home
        key enter
        wait 10
        shot {shots}/language-4-automatic.png
        quit
    """,
    "needs-decay": """
        autodismiss
        waitfor lot
        waitfor quiet
        key f5
        wait 10
        control Play Options
        wait 20
        control Next Play Page
        wait 20
        shot {shots}/needs-decay-normal.png
        control Needs Decay 75%
        wait 10
        shot {shots}/needs-decay-75.png
        control Needs Decay 25%
        wait 10
        shot {shots}/needs-decay-25.png
        control Needs Decay 100%
        control Needs Decay 50%
        wait 10
        shot {shots}/needs-decay-50.png
        key f1
        key 3
        wait 90
        quit
    """,
    "view-lighting-seasons": """
        autodismiss
        waitfor lot
        waitfor quiet
        key p
        key f2
        waitfor catalog 120
        wait 60
        control View lighting
        wait 60
        shot {shots}/view-lighting-seasons.png
        cheat set_hour 12 33
        wait 60
        shot {shots}/view-lighting-seasons-wide.png
        quit
    """,
    "view-lighting": """
        autodismiss
        waitfor lot
        waitfor quiet
        autodismiss off
        key p
        key l
        waitfor nodialog 60
        key f2
        waitfor catalog 120
        wait 60
        shot {shots}/view-lighting-0-real.png
        control View lighting
        wait 60
        shot {shots}/view-lighting-1-day.png
        control View lighting
        wait 60
        shot {shots}/view-lighting-2-sunset.png
        key l
        wait 60
        shot {shots}/view-lighting-3-night.png
        cheat set_hour 12 33
        hover View lighting
        wait 60
        shot {shots}/view-lighting-3b-tip.png
        key q
        wait 10
        waitfor nodialog 60
        shot {shots}/view-lighting-4-after-q.png
        key f1
        wait 60
        shot {shots}/view-lighting-5-live.png
        quit
    """,
    "options": """
        autodismiss
        waitfor lot
        waitfor quiet
        key f5
        wait 10
        shot {shots}/options-1-panel.png
        control Graphics Options
        wait 30
        shot {shots}/options-2-graphics.png
        control Next Graphics Page
        wait 15
        shot {shots}/options-2b-display.png
        control Next Graphics Page
        wait 15
        shot {shots}/options-2c-quality.png
        control Sound Options
        wait 30
        shot {shots}/options-3-sound.png
        control Play Options
        wait 30
        shot {shots}/options-4-play.png
        control Quick Tips
        wait 5
        key f1
        wait 10
        shot {shots}/options-5-live.png
        quit
    """,
    "neighborhood-picker": """
        autodismiss
        waitfor neighborhood
        waitfor quiet
        control Choose Neighborhood
        wait 15
        controls
        shot {shots}/towns-open.png
        hover Manage
        wait 2
        shot {shots}/towns-button-hover.png
        control Manage
        hover Rename
        wait 4
        shot {shots}/towns-manage.png
        key escape
        key down
        wait 5
        shot {shots}/towns-second.png
        control Next Neighborhoods
        wait 5
        shot {shots}/towns-scroll.png
        control Previous Neighborhoods
        hover Select Neighborhood 3
        wait 3
        shot {shots}/towns-hover.png
        control Select Neighborhood 3
        wait 5
        shot {shots}/towns-empty.png
        autodismiss off
        control Manage
        control Rename
        waitfor dialog 120
        wait 10
        shot {shots}/towns-rename.png
        key escape
        wait 10
        control Cancel
        waitfor neighborhood
        control Select or Create Family
        waitfor picker 120
        shot {shots}/towns-family.png
        control Cancel
        quit
    """,
    "neighborhood-cursors": """
        autodismiss
        waitfor neighborhood
        waitfor quiet
        control Evict or Bulldoze
        move 640 400
        waitfor pointer BULLDOZE 60
        control Evict or Bulldoze
        move 640 402
        waitfor pointer Arrow 60
        quit
""",
    "create-family": """
        autodismiss
        waitfor neighborhood
        waitfor quiet
        control vacant lot 10
        waitfor picker 120
        control Create New Family
        waitfor creation 900
        waitfor quiet
        shot {shots}/create-family-1-empty.png
        control Enter Last Name
        type Tester
        control Add a New Sim
        waitfor preview 300
        control First Name
        type Ann
        control Next Head
        control Next Body
        control Dark
        waitfor preview 300
        control Medium
        waitfor preview 300
        control Child
        waitfor preview 300
        control Adult
        waitfor preview 300
        control Done
        waitfor quiet
        control Add a New Sim
        waitfor preview 300
        control First Name
        type Bo
        control Female
        waitfor preview 300
        shot {shots}/create-family-2-sim.png
        control Done
        waitfor quiet
        waitfor preview 300
        shot {shots}/create-family-3-members.png
        control Done
        waitfor scene 900
        waitfor lot 60000
        wait 10
        clicksim 0
        shot {shots}/create-family-after-move-in.png
        quit
    """,
    "import-family": """
        autodismiss
        waitfor neighborhood
        waitfor quiet
        control Import Family
        waitfor neighborhood
        waitfor quiet
        shot {shots}/import-family-1-done.png
        quit
    """,
    "pets": """
        autodismiss
        waitfor neighborhood
        waitfor quiet
        {pet_imports}
        control house 56
        waitfor lot 900
        waitfor quiet
        shot {shots}/pets-1-lot.png
        quit
    """,
    "old-town-bus": """
        autodismiss
        waitfor lot 1400
        waitfor quiet
        clickobject phone
        waitfor menu
        choose Call Bus to Old Town
        waitfor neighborhood 3000
        waitfor quiet
        control Open house 71
        waitfor house 71 1800
        waitfor lot 1200
        shot {shots}/old-town-bus.png
        quit
    """,
    "old-town-save": """
        autodismiss
        waitfor neighborhood 2000
        waitfor quiet
        control house 71
        waitfor house 71 1800
        wait 40
        key f5
        wait 20
        autodismiss off
        control Save
        waitfor dialog 200
        shot {shots}/old-town-save.png
        autodismiss
        waitfor nodialog 900
        wait 100
        autodismiss off
        control Neighborhood
        waitfor dialog 200
        shot {shots}/old-town-leave.png
        autodismiss
        waitfor neighborhood 1800
        quit
    """,
    "old-town-road": """
        autodismiss
        waitfor lot 900
        waitfor quiet
        clickobject phone
        waitfor menu
        choose Call Cab...
        wait 20
        choose Explore Old Town
        keep-speed 3
        waitfor neighborhood 3000
        waitfor quiet
        control Open house 70
        waitfor lot 3000
        waitfor quiet
        key p
        shot {shots}/old-town-road-0.png
        key ]
        waitfor camera 1 600
        shot {shots}/old-town-road-1.png
        quit
    """,
    "rollover": """
        autodismiss
        waitfor neighborhood
        waitfor quiet
        hover house 5
        shot {shots}/rollover-1-house5.png
        hover house 2
        shot {shots}/rollover-2-house2-top.png
        hover vacant lot 1
        wait 30
        shot {shots}/rollover-3-house1-vacant.png
        hover house 7
        wait 30
        shot {shots}/rollover-4-house7-tutorial.png
        quit
    """,
    "map-switch": """
        autodismiss
        waitfor neighborhood
        waitfor quiet
        control Switch to Downtown View
        waitfor map 2 900
        control Return to Neighborhood View
        waitfor map 1 900
        control Switch to Downtown View
        waitfor map 2 300
        shot {shots}/map-switch-1-downtown.png
        control Return to Neighborhood View
        waitfor map 1 300
        shot {shots}/map-switch-2-neighborhood.png
        quit
    """,
    "find-job": """
        autodismiss
        waitfor lot
        waitfor quiet
        centre Newspaper
        wait 60
        clickobject Newspaper
        waitfor menu 600
        choose Find a Job
        keep-speed 3
        wait 20
        shot {shots}/find-job-1.png
        autodismiss-until The only job offer
        waitfor dialog 3000
        shot {shots}/find-job-2.png
        quit
    """,
    "tutorial-flash": """
        waitfor lot
        waitfor dialog 1800
        key enter
        waitfor nodialog 300
        waitfor dialog 1800
        wait 30
        shot {shots}/tutorial-flash-1.png
        key enter
        waitfor nodialog 300
        control Zoom in
        waitfor dialog 1800
        wait 30
        shot {shots}/tutorial-flash-2.png
        key enter
        waitfor nodialog 300
        control Zoom in
        waitfor dialog 1800
        wait 30
        shot {shots}/tutorial-flash-3.png
        key enter
        waitfor nodialog 300
        pan 40 0
        waitfor dialog 1800
        wait 30
        shot {shots}/tutorial-flash-4.png
        key enter
        waitfor nodialog 300
        pan -40 0
        waitfor dialog 1800
        wait 30
        shot {shots}/tutorial-flash-5.png
        key enter
        waitfor nodialog 300
        control Rotate view clockwise
        waitfor dialog 1800
        wait 30
        shot {shots}/tutorial-flash-6.png
        key enter
        waitfor nodialog 300
        control Live mode
        waitfor dialog 1800
        wait 30
        shot {shots}/tutorial-flash-7.png
        key enter
        waitfor nodialog 300
        control Select user00000
        waitfor dialog 1800
        wait 30
        shot {shots}/tutorial-flash-8.png
        key enter
        waitfor nodialog 300
        waitfor dialog 1800
        wait 30
        shot {shots}/tutorial-flash-9.png
        key enter
        waitfor nodialog 300
        clickground 26 29
        waitfor menu 300
        choose Go Here
        waitfor dialog 1800
        wait 30
        shot {shots}/tutorial-flash-10.png
        key enter
        waitfor nodialog 300
        waitfor dialog 1800
        wait 30
        shot {shots}/tutorial-flash-11.png
        key enter
        waitfor nodialog 300
        waitfor idle 3000
        centre Toilet
        pan 0 200
        wait 60
        clickobject Toilet
        wait 40
        waitfor menu 300
        shot {shots}/tutorial-flash-12.png
        choose Use
        waitfor dialog 1800
        wait 30
        shot {shots}/tutorial-flash-13.png
        key enter
        waitfor nodialog 300
        waitfor dialog 1800
        wait 30
        shot {shots}/tutorial-flash-14.png
        key enter
        waitfor nodialog 300
        centre Shower
        pan 0 200
        wait 60
        clickobject Shower
        wait 40
        waitfor menu 300
        shot {shots}/tutorial-flash-15.png
        choose Take a Shower
        keep-speed 3
        waitfor dialog 3000
        wait 30
        shot {shots}/tutorial-flash-16.png
        key enter
        waitfor nodialog 300
        waitfor dialog 1800
        wait 30
        shot {shots}/tutorial-flash-17.png
        key enter
        waitfor idle 3000
        wait 60
        shot {shots}/tutorial-flash-18.png
        control Buy mode
        wait 240
        shot {shots}/tutorial-flash-19.png
        waitfor dialog 600
        wait 30
        shot {shots}/tutorial-flash-20.png
        key enter
        waitfor nodialog 300
        waitfor dialog 1800
        wait 30
        shot {shots}/tutorial-flash-21.png
        key enter
        wait 90
        shot {shots}/tutorial-flash-22.png
        key enter
        wait 90
        shot {shots}/tutorial-flash-23.png
        click 557 886
        wait 30
        centerground 26 29
        moveground 26 29
        waitfor placement valid 600
        shot {shots}/tutorial-flash-24.png
        waitfor dialog 600
        key enter
        wait 60
        moveground 26 29
        waitfor placement valid 600
        shot {shots}/tutorial-flash-24b.png
        clickgroundcenter 26 29
        waitfor dialog 1200
        wait 30
        shot {shots}/tutorial-flash-25.png
        key enter
        waitfor nodialog 300
        key escape
        clickobject Chair - Dining - Director Seat
        key .
        clickgroundcenter 26 29
        waitfor dialog 1200
        shot {shots}/tutorial-flash-26.png
        key enter
        waitfor nodialog 300
        control Live mode
        waitfor dialog 1800
        shot {shots}/tutorial-flash-27.png
        key enter
        waitfor nodialog 300
        control Personality
        waitfor dialog 1800
        shot {shots}/tutorial-flash-28.png
        control Trait Neat
        key enter
        wait 60
        shot {shots}/tutorial-flash-29.png
        waitfor dialog 1800
        shot {shots}/tutorial-flash-30.png
        key enter
        waitfor nodialog 300
        control Select Betty
        wait 90
        shot {shots}/tutorial-flash-31a.png
        control Select Betty
        waitfor dialog 1800
        wait 30
        shot {shots}/tutorial-flash-31.png
        key enter
        waitfor nodialog 300
        waitfor dialog 1800
        wait 30
        shot {shots}/tutorial-flash-32.png
        key enter
        waitfor nodialog 300
        centre Toilet
        pan 0 200
        wait 60
        clickobject Toilet
        wait 40
        waitfor menu 300
        shot {shots}/tutorial-flash-33.png
        choose Use
        keep-speed 3
        wait 900
        shot {shots}/tutorial-flash-34.png
        key enter
        wait 30
        rightclicksim 0
        waitfor dialog 1800
        wait 30
        shot {shots}/tutorial-flash-35.png
        key enter
        waitfor nodialog 300
        key space
        waitfor dialog 1800
        wait 30
        shot {shots}/tutorial-flash-36.png
        key enter
        waitfor nodialog 300
        clicksim 0
        waitfor menu 600
        shot {shots}/tutorial-flash-37.png
        choose Hug...
        waitfor menu 600
        shot {shots}/tutorial-flash-38.png
        choose Friendly
        wait 120
        shot {shots}/tutorial-flash-39.png
        waitfor dialog 1800
        wait 30
        shot {shots}/tutorial-flash-40.png
        key enter
        waitfor nodialog 300
        clicksim 0
        waitfor menu 600
        choose Hug...
        waitfor menu 600
        choose Friendly
        waitfor dialog 1800
        wait 30
        shot {shots}/tutorial-flash-41.png
        key enter
        waitfor nodialog 300
        control Relationships
        waitfor dialog 1800
        wait 30
        shot {shots}/tutorial-flash-42.png
        key enter
        waitfor nodialog 300
        pan 120 120
        rightrelationship 48
        shot {shots}/tutorial-flash-43.png
        relationshippopup 48
        shot {shots}/tutorial-flash-44.png
        waitfor dialog 1800
        shot {shots}/tutorial-flash-45.png
        key enter
        waitfor nodialog 300
        waitfor dialog 1800
        key enter
        waitfor nodialog 300
        autodismiss-until Now click on the Job button
        centre Newspaper
        wait 60
        clickobject Newspaper
        waitfor menu 300
        shot {shots}/tutorial-flash-46.png
        choose Find a Job
        actions
        wait 60
        actions
        shot {shots}/tutorial-flash-46b.png
        keep-speed 3
        wait 30
        actions
        wait 30
        actions
        wait 30
        actions
        wait 30
        actions
        wait 30
        actions
        wait 30
        actions
        wait 30
        actions
        wait 30
        actions
        wait 30
        actions
        wait 30
        actions
        waitfor dialog 3000
        wait 300
        waitfor dialog 1800
        shot {shots}/tutorial-flash-47.png
        key enter
        waitfor nodialog 300
        control Show Career
        waitfor dialog 600
        shot {shots}/tutorial-flash-48.png
        key enter
        waitfor nodialog 300
        waitfor dialog 1800
        shot {shots}/tutorial-flash-49.png
        key enter
        waitfor nodialog 300
        control Skill Cooking
        waitfor dialog 600
        shot {shots}/tutorial-flash-50.png
        quit
    """,
    "reset-tutorial": """
        autodismiss
        waitfor lot
        waitfor quiet
        key f5
        control Play Options
        wait 30
        shot {shots}/reset-tutorial-1-play.png
        control Reset Tutorial
        waitfor neighborhood 900
        waitfor quiet
        shot {shots}/reset-tutorial-2-map.png
        quit
    """,
    "select-family-credits": """
        autodismiss
        waitfor neighborhood
        waitfor quiet
        control Evict or Bulldoze
        control house 5
        waitfor neighborhood
        waitfor quiet
        control Evict or Bulldoze
        control house 7
        waitfor neighborhood
        waitfor quiet
        control Select or Create Family
        waitfor picker 120
        wait 10
        shot {shots}/wave6-1-select-family.png
        key down
        wait 10
        shot {shots}/wave6-2-family-selected.png
        control Cancel
        waitfor neighborhood 120
        control Credits
        wait 160
        shot {shots}/wave6-3-credits.png
        control OK
        waitfor neighborhood 120
        quit
    """,
    "help-and-dispose": """
        autodismiss
        waitfor lot
        waitfor quiet
        control Help
        wait 10
        shot {shots}/wave6-4-help-open.png
        control Scroll Topics Down
        wait 10
        shot {shots}/wave6-5-help-scrolled.png
        control OK
        wait 10
        key f2
        control Buy: Seating
        waitfor catalog 120
        click 440 887
        move 700 350
        waitfor placement 120
        click 700 350
        waitfor placed 1 120
        key escape
        wait 15
        click 700 350
        wait 20
        shot {shots}/wave6-6-dispose-panel.png
        click 600 900
        waitfor sound ui_object_moneyback 60
        wait 15
        shot {shots}/wave6-7-after-dispose.png
        quit
    """,
    "wave7-live-ui": """
        autodismiss
        waitfor lot
        waitfor quiet
        control Budget
        wait 15
        shot {shots}/wave7-1-budget.png
        key enter
        wait 10
        control Personality
        wait 10
        control Trait Neat
        wait 20
        shot {shots}/wave7-2-live-popup.png
        control Relationships
        wait 10
        hover Filter family relationships
        wait 40
        shot {shots}/wave7-3-relationships-hover.png
        quit
    """,
    "wave7-cloud-lot": """
        autodismiss
        waitfor scene 900
        wait 30
        key -
        wait 20
        shot {shots}/wave7-4-house99-cloud.png
        quit
    """,
    "connected-neighborhood": """
        autodismiss
        waitfor lot
        waitfor quiet
        connected-mode on
        waitfor adjacent-lots 900
        wait 15
        assert-adjacent-lots 3
        key -
        wait 20
        pan 940 -488
        wait 20
        shot {shots}/connected-1-goth-newbie.png
        pan 940 -488
        wait 25
        key 3
        wait 15
        shot {shots}/connected-2-newbie-closed.png
        visit-lot 7
        waitfor house 7
        wait 20
        shot {shots}/connected-3-uninvited-focused.png
        visit-lot 7 knock
        wait 50
        shot {shots}/connected-4-knock-open.png
        return-home
        waitfor house 5
        waitfor adjacent-lots 900
        key 2
        pan -700 364
        wait 15
        visit-lot 7 walk
        wait 52
        shot {shots}/connected-6-walking-sidewalk.png
        wait 34
        return-home
        waitfor house 5
        wait 15
        visit-lot 71
        waitfor house 71 1200
        waitfor adjacent-lots 900
        wait 30
        shot {shots}/connected-5-oldtown-community.png
        return-home
        waitfor house 5 1200
        wait 20
        connected-mode off
        wait 15
        quit
    """,
}

flows["neighborhood-picker-bitmap"] = flows["neighborhood-picker"].replace("towns-", "towns-bitmap-")
flows["ui-large"] = flows["ui-small"].replace("small-", "large-")

def run(name, work):
    data = work / "data"
    arguments = ["--game", str(game), "--data-root", str(data)]
    if name == "visit-menu":
        arguments += ["--packs", str(root / "packs")]
    if name in ("ui-framework","ui-small","ui-large"):
        packs = work / "packs"
        example = root / "native/Examples/SavingsGoal"
        shutil.copytree(example / "pack", packs / "savings")
        (packs / "savings/files").mkdir(exist_ok=True)
        built = run_app([str(app), *arguments, "--build-pack", str(packs / "savings"),
                         "--pack-source", str(example)], env, timeout=90)
        if built.returncode != 0:
            return f"example build failed: {built.stderr[-400:]}"
        arguments += ["--packs", str(packs)]
        trust = run_app([str(app), *arguments, "--trust-plugin", "example.savings"], env, timeout=30)
        if trust.returncode != 0:
            return f"trust failed: {trust.stderr[-400:]}"
    if name == "plugin-panel":
        packs = work / "packs"
        shutil.copytree(root / "examples/plugin-pack", packs / "plugin-pack")
        arguments += ["--packs", str(packs)]
        trust = run_app([str(app), *arguments, "--trust-plugin", pack_id], env, timeout=30)
        if trust.timed_out:
            return "trust timed out after 30s"
        if trust.returncode != 0:
            return f"trust failed: {trust.stderr[-400:]}"
    if name in ("winter-clothing", "winter-road-edge", "shadow-stability", "lot-surroundings", "contact-shadows", "seasons-forecast", "view-lighting-seasons", "seasons-rink-buy", "tso-objects", "snowman-build", "snow-angel"):
        packs = work / "packs"
        shutil.copytree(root / "packs/seasons", packs / "seasons")
        config = packs / "seasons/plugin/seasons.json"
        settings = json.loads(config.read_text())
        settings["initialDay"] = 15 if name in ("winter-clothing", "winter-road-edge", "shadow-stability", "seasons-forecast", "snowman-build", "snow-angel") else 0
        config.write_text(json.dumps(settings))
        arguments += ["--packs", str(packs)]
        trust = run_app([str(app), *arguments, "--trust-plugin", "local.seasons"], env, timeout=30)
        if trust.timed_out:
            return "Seasons trust timed out after 30s"
        if trust.returncode != 0:
            return f"Seasons trust failed: {trust.stderr[-400:]}"
    if name.startswith("generations"):
        packs = work / "packs"
        shutil.copytree(root / "packs/generations", packs / "generations")
        trust = run_app([str(app), *arguments, "--packs", str(packs), "--trust-plugin", "local.generations"], env, timeout=30)
        arguments += ["--packs", str(packs / "generations")]
        if trust.timed_out:
            return "Generations trust timed out after 30s"
        if trust.returncode != 0:
            return f"Generations trust failed: {trust.stderr[-400:]}"
    if name in ("foundation-house", "perf-play", "foundation-room", "foundation-first", "foundation-edge", "foundation-hill", "foundation-pick", "foundation-shadow", "lighting-views", "hover-highlight-lighting", "hover-highlight-lighting-day", "lighting-plants", "basement-house", "basement"):
        packs = work / "packs"
        shutil.copytree(root / "packs/lighting", packs / "lighting")
        arguments += ["--packs", str(packs)]
        trust = run_app([str(app), *arguments, "--trust-plugin", "local.lighting"], env, timeout=30)
        if trust.timed_out:
            return "Lighting trust timed out after 30s"
        if trust.returncode != 0:
            return f"Lighting trust failed: {trust.stderr[-400:]}"
    if name == "shadow-stability":
        boot = work / "boot.script"
        boot.write_text("autodismiss\nwaitfor neighborhood\nquit\n")
        seeded = run_app([str(app), "--neighborhood", "1", "--no-audio", *arguments,
                          "--script", str(boot)], env, timeout=90)
        if seeded.timed_out:
            return "profile seed timed out after 90s"
        if seeded.returncode != 0:
            return f"profile seed failed: {seeded.stderr[-400:]}"
        plugin_state = data / "runtime/profiles/player/UserData/PluginState"
        plugin_state.mkdir(parents=True, exist_ok=True)
        (plugin_state / "local.seasons.json").write_text(
            json.dumps({"packVersion": "1.15.0", "stateVersion": 2, "values": {"day": "15", "seed": "42"}})
        )
    if name in ("import-family", "pets", "select-family-credits"):
        # User profiles are seeded from the base installation on first launch before imported families can
        # be placed.
        boot = work / "boot.script"
        boot.write_text("autodismiss\nwaitfor neighborhood\nquit\n")
        boot_run = run_app([str(app), "--neighborhood", "1", "--no-audio", *arguments, "--script", str(boot)],
                           env, timeout=90)
        if boot_run.timed_out:
            return "profile seed timed out after 90s"
        if boot_run.returncode != 0:
            return f"profile seed failed: {boot_run.stderr[-400:]}"
        imports = data / "runtime/profiles/player/UserData/Import"
        imports.mkdir(parents=True, exist_ok=True)
        if name == "import-family":
            for existing in imports.glob("*.FAM"):
                existing.unlink()
            shutil.copyfile(game / "UserData/Tutorial.FAM", imports / "Imported.FAM")
    if name == "language-restart":
        settings = data / "Settings/options.json"
        settings.parent.mkdir(parents=True, exist_ok=True)
        settings.write_text(json.dumps({"language": 1}))
        select = work / "select-language.script"
        select.write_text(f"""autodismiss
waitfor lot
waitfor quiet
key f5
wait 10
control Play Options
wait 30
control Next Play Page
wait 15
control Next Play Page
wait 15
control Language
hover Portuguese
wait 5
shot {shots}/language-1-menu.png
key escape
control Language
control Portuguese
wait 10
shot {shots}/language-2-selected.png
quit
""")
        first = run_app([str(app), "--house", "5", "--no-audio", *arguments, "--script", str(select)], env, timeout=120)
        (shots / "language-selection.log").write_text(first.stdout + first.stderr)
        if first.returncode or first.timed_out or "script failed" in first.stderr:
            return f"language selection failed: {first.stderr[-400:]}"
        if json.loads(settings.read_text()).get("language") != 14:
            return "Play Options did not persist Portuguese"
    script = work / f"{name}.script"
    pet_imports = ""
    if name == "pets":
        pet_imports = "control Import Family\nwaitfor neighborhood\nwaitfor quiet\n" * len(list(imports.glob("*.FAM")))
    flow = flows[name].format(shots=shots, pet_imports=pet_imports)
    script.write_text("\n".join(line.strip() for line in flow.splitlines()) + "\n")
    expected = [Path(line.split(maxsplit=1)[1]) for line in script.read_text().splitlines() if line.startswith("shot ")]
    before = {path: path.stat().st_mtime_ns for path in expected if path.exists()}
    started = time.time()
    start = ["--neighborhood", "1"] if name in ("generations-create-toddler", "generations-create-elder", "pet-refill", "studio-music", "create-family", "neighborhood-cursors", "neighborhood-picker", "neighborhood-picker-bitmap", "import-family", "pets", "old-town-save", "rollover", "map-switch", "select-family-credits") else ["--house", "99" if name == "wave7-cloud-lot" else ("7" if name in ("fence-faces", "tutorial-flash", "depth", "ground-walk", "walk-frames", "winter-clothing", "contact-shadows", "snowman-build", "snow-angel", "seasons-rink-buy") else "5")]
    if name == "sharp-faces-7":
        start = ["--house", "7"]
    if name in ("object-recolour", "catalog-finishes"):
        start += ["--width", "1160", "--height", "820"]
    if name == "neighborhood-picker-bitmap":
        start += ["--scale", "1.65"]
    if name in ("sharp-faces-off", "neighborhood-picker-bitmap"):
        settings = data / "Settings"
        settings.mkdir(parents=True, exist_ok=True)
        (settings / "options.json").write_text((root / "Settings/options.json").read_text().replace('"sharpText":true', '"sharpText":false'))
    if name == "mystery-man":
        settings = data / "Settings/options.json"
        settings.parent.mkdir(parents=True, exist_ok=True)
        settings.write_text(json.dumps({"language": 4}))
    if name in ("fence-faces", "mystery-man"):
        start += ["--zoom", "near", "--width", "1280", "--height", "958"]
    if name == "tutorial-flash":
        start += ["--zoom", "far", "--width", "1280", "--height", "958"]
    if name == "shadow-stability":
        start += ["--width", "1280", "--height", "958", "--zoom", "near"]
    if name in ("pool-delete", "ui-framework", "catalog-search", "eyedropper", "modes", "cursors", "help-and-dispose", "catalog", "catalog-selection", "buy-rooms", "build-tools", "diagonal-panels", "diagonal-coverage", "diagonal-complex", "diagonal-detail", "diagonal-prints", "diagonal-stone", "diagonal-clear", "diagonal-glazing", "wide-window", "diagonal-wide", "diagonal-decor", "diagonal-wall", "diagonal-door", "wall-scaffold", "portrait-select", "foundation", "basement", "basement-house", "foundation-house", "perf-play", "perf-plain", "perf-pip", "perf-pip", "foundation-room", "foundation-first", "foundation-edge", "foundation-hill", "foundation-pick", "foundation-floors", "foundation-paint", "foundation-slope"):
        start += ["--width", "1280", "--height", "958"]
    if name in ("ui-small","ui-large"):
        start += ["--width","1280","--height","958","--scale", "1.65" if name == "ui-small" else "3.1"]
    check_audio = name in ("create-family", "studio-music", "lot-ambience")
    flow_env = env | {"SDL_AUDIO_DRIVER": "dummy"} if check_audio else env
    if name == "create-family":
        flow_env["SIMS_LOG_AUDIO"] = "1"
    if name == "lot-surroundings":
        settings = data / "Settings/options.json"
        settings.parent.mkdir(parents=True, exist_ok=True)
        options = json.loads(settings.read_text()) if settings.exists() else {}
        options.update(neighborLots=True, lotImpostorDetail=2)
        settings.write_text(json.dumps(options))
    if name in ("shadow-stability", "lot-surroundings", "contact-shadows"):
        flow_env = env | {"SIMS_SDL_CLOUDS": "0,0,0"}
    if name in ("shadow-stability", "contact-shadows", "winter-road-edge"):
        flow_env = flow_env | {"SIMS_EXPORT_SCENE": "1"}
    answer_dialogs = ["--answer-dialogs"] if env["SIMS_ENGINE"] == "legacy" else []
    flow_timeout = int(os.environ.get("SIMS_SDL_TIMEOUT", "120"))
    result = run_app([str(app), *start, *([] if check_audio else ["--no-audio"]), *answer_dialogs, *arguments, "--script", str(script)],
                     flow_env, timeout=flow_timeout)
    output = result.stdout + result.stderr
    (shots / f"{name}.log").write_text(output)
    sim_error = check_simulation_health(name, output, work)
    if result.timed_out:
        tail = [line.strip() for line in output.splitlines() if line.strip()][-5:]
        detail = " | ".join(tail) if tail else "no output"
        if sim_error:
            return f"timed out after {flow_timeout}s ({sim_error}); tail: {detail}"
        return f"timed out after {flow_timeout}s; tail: {detail}"
    if sim_error:
        return sim_error
    failure = next((line for line in result.stderr.splitlines() if "script failed" in line), None)
    if result.returncode != 0:
        return failure or f"exit {result.returncode}: {result.stderr[-400:]}"
    if name == "create-family":
        for cue in ("bkground_family", "ui_cac_cyclehead", "ui_cac_cycleparts"):
            if f"[Audio] play cue={cue} " not in output:
                return f"Missing Create a Sim audio cue {cue}"
    if name == "needs-decay":
        settings = data / "Settings/options.json"
        if json.loads(settings.read_text()).get("needsDecayPercent") != 50:
            return "Play Options did not save half-speed needs decay"
        script.write_text(f"""autodismiss
waitfor lot
waitfor quiet
key f5
wait 10
control Play Options
wait 20
control Next Play Page
wait 20
shot {shots}/needs-decay-restored.png
control Needs Decay 100%
wait 10
quit
""")
        second = run_app([str(app), *start, "--no-audio", *arguments, "--script", str(script)], flow_env, timeout=flow_timeout)
        (shots / "needs-decay-restart.log").write_text(second.stdout + second.stderr)
        if second.returncode or second.timed_out or "script failed" in second.stderr:
            return f"Needs decay restart failed: {second.stderr[-400:]}"
        if json.loads(settings.read_text()).get("needsDecayPercent") != 100:
            return "Play Options did not reset needs decay to the original rate"
    if name == "language-restart" and json.loads(settings.read_text()).get("language") != 0:
        return "Play Options did not restore automatic language detection"
    if name == "tutorial-flash" and "The tutorial encountered an error and could not continue" in result.stdout + result.stderr:
        return "the original tutorial reported a fatal error"
    if name == "tutorial-flash" and "This panel shows details about the selected character's job" not in result.stdout + result.stderr:
        return "the tutorial did not reach the Job panel step"
    if name == "tutorial-flash":
        import re
        output = result.stdout + result.stderr
        before = re.findall(r"SimsSDL: pan: ([-\d.]+),([-\d.]+)", output)
        after = re.findall(r"rightrelationship pan: ([-\d.]+),([-\d.]+)", output)
        if not before or not after or before[-1] == after[-1]:
            return "right-clicking Bob's relationship card did not center the view"
    if name == "seasons-forecast":
        import re
        budgets = re.findall(r"snapshot (?:before|after)-forecast: budget (\d+)", result.stdout + result.stderr)
        if len(budgets) != 2 or budgets[0] != budgets[1]:
            return "forecast/settings replay changed household funds"
        states = list((data / "runtime/profiles").glob("*/UserData/PluginState/local.seasons.json"))
        if not states or json.loads(states[0].read_text())["values"].get("daysPerSeason") != "14":
            return "season length selection did not persist"
    if name == "lot-surroundings":
        import re
        pans = [tuple(map(float, match)) for match in re.findall(r"pan: ([-\d.]+),([-\d.]+)", result.stdout + result.stderr)]
        budgets = re.findall(r"snapshot (?:before|after)-scenery: budget (\d+)", result.stdout + result.stderr)
        if len(budgets) != 2 or budgets[0] != budgets[1]:
            return "viewing the scenery changed household funds"
        if len(pans) != 3 or pans[0] != pans[1] or pans[1] == pans[2]:
            return f"camera did not stop at the boundary and immediately reverse: {pans}"
        from check_sdl_road_markings import check_road_markings
        error = check_road_markings(shots)
        if error:
            return error
    if name == "shadow-stability":
        from check_sdl_shadow_pixels import check_shadow_pixels, check_snow_occlusion
        import re
        budgets = re.findall(r"snapshot (?:before|after)-shadow: budget (\d+)", result.stdout + result.stderr)
        if len(budgets) != 2 or budgets[0] != budgets[1]:
            return "shadow replay changed household funds"
        error = check_shadow_pixels(shots)
        if error:
            return error
        manifests = list((data / "runtime/sessions").glob("*/scene-*.json"))
        pans = re.findall(r"pan: ([-\d.]+),([-\d.]+)", result.stdout + result.stderr)
        if not manifests or not pans:
            return "shadow replay did not export its scene and camera"
        error = check_snow_occlusion(app, max(manifests, key=lambda path: path.stat().st_mtime), shots,
                                    flow_env, tuple(map(float, pans[-1])))
        if error:
            return error
    if name == "contact-shadows":
        import re
        from check_sdl_contact_shadows import check_contact_shadows
        budgets = re.findall(r"snapshot (?:before|after)-contact: budget (\d+)", result.stdout + result.stderr)
        if len(budgets) != 2 or budgets[0] != budgets[1]:
            return "contact shading replay changed household funds"
        scenes = list((data / "runtime/sessions").glob("*/scene-*.json"))
        if not scenes:
            return "contact shading replay did not export a scene"
        try:
            check_contact_shadows(app, max(scenes, key=lambda path: path.stat().st_mtime), shots / "contact-shadows-debug.png")
        except AssertionError as error:
            return str(error)
    if name == "winter-road-edge":
        scenes = list((data / "runtime/sessions").glob("*/scene-*.json"))
        if not scenes:
            return "no terrain snapshots were exported"
        for manifest in scenes:
            scene = json.loads(manifest.read_text())
            width, height = scene["lotWidth"], scene["lotHeight"]
            vertices = scene["terrainVertices"]
            for y in range(height):
                for x in range(width):
                    if x not in (0, width - 1) and y not in (0, height - 1):
                        continue
                    a, b, c = vertices[(y * width + x) * 6:][:3]
                    area = (b["x"] - a["x"]) * (c["y"] - a["y"]) - (b["y"] - a["y"]) * (c["x"] - a["x"])
                    if abs(area) > 0.01:
                        return f"terrain padding is visible at {x},{y} in {manifest.name}"
    if name == "winter-clothing":
        import re
        budgets = re.findall(r"snapshot (?:before|after)-winter-walk: budget (\d+)", result.stdout + result.stderr)
        if len(budgets) != 2 or budgets[0] != budgets[1]:
            return "the winter walk changed household funds"
    if name == "classic-cheats" and "snapshot classic-funds: budget 5321" not in result.stdout + result.stderr:
        return "money and rosebud did not set the expected budget"
    if name == "cheat-console":
        import re
        budgets = re.findall(r"snapshot (?:before|after)-cheat: budget (\d+)", result.stdout + result.stderr)
        if len(budgets) != 2:
            return f"cheat-console did not record before/after budgets: {budgets}"
        before_budget, after_budget = int(budgets[0]), int(budgets[1])
        if after_budget != before_budget + 3000:
            return f"rosebud;!;! expected +3000 budget delta, got {before_budget} -> {after_budget}"
    if name == "photo-album":
        import re
        budgets = re.findall(r"snapshot (?:before|after)-photos: budget (\d+)", result.stdout + result.stderr)
        if len(budgets) != 2 or budgets[0] != budgets[1]:
            return "taking photos changed household funds"
        album = data / "runtime/profiles/player/UserData/PhotoAlbum"
        photos = [p for p in album.glob("Snapshot*.jpg") if not p.stem.endswith("_thumb")]
        if len(photos) != 1 or len(list(album.glob("Snapshot*_thumb.jpg"))) != 1:
            return "capture/delete did not leave exactly one photo and thumbnail"
    if name == "old-town-save":
        house = data / "runtime/profiles/player/UserData/Houses/House71.iff"
        if not house.is_file() or house.stat().st_mtime < started:
            return "the edited Old Town lot was not saved"
    if name == "map-switch":
        exports = list((data / "runtime/sessions").glob("neighborhood-*/neighborhood.json"))
        modes = sorted(json.loads(manifest.read_text())["mode"] for manifest in exports)
        if modes != [1, 2]:
            return f"repeat switches did not reuse exports: modes {modes}"
    if name == "import-family" and (imports / "Imported.FAM").exists():
        return "the family file is still in Import"
    if name == "pets" and list(imports.glob("*.FAM")):
        return f"Unleashed families left in Import: {sorted(path.name for path in imports.glob('*.FAM'))}"
    if name == "reset-tutorial":
        user = data / "runtime/profiles/player/UserData"
        if (user / "Import/Tutorial.FAM").exists():
            return "Tutorial.FAM was copied but not imported"
        if not (user / "Houses/House07.iff").exists() or (user / "Houses/House07.iff").stat().st_mtime < started:
            return "the tutorial house was not rewritten"
    if failure:
        return failure
    if "quit" in script.read_text().splitlines() and not any(
            line.startswith("SimsSDL: script ") and line.endswith(": quit") for line in output.splitlines()):
        return "script ended before quit"
    try:
        for path in expected:
            dimensions(path, before.get(path))
    except ValueError as error:
        return str(error)
    if name == "walk-frames":
        frames = [(shots / f"walk-frames-{i}.png").read_bytes() for i in range(5)]
        if len(set(frames)) < 3:
            return f"walk-frames screenshots did not visibly advance ({len(set(frames))} distinct frames out of 5)"
    if name == "ground-walk":
        if (shots / "ground-walk-menu.png").read_bytes() == (shots / "ground-walk-arrived.png").read_bytes():
            return "ground-walk arrived screenshot matched menu screenshot"
    if name == "portrait-select":
        from PIL import Image
        imgs = [
            Image.open(shots / "portrait-select-initial.png").convert("RGB"),
            Image.open(shots / "portrait-select-bella.png").convert("RGB"),
            Image.open(shots / "portrait-select-cassandra.png").convert("RGB"),
        ]
        w, h = imgs[0].size
        regions = [
            ("portrait-strip", (int(w * 0.178), int(h * 0.900), int(w * 0.285), int(h * 0.948)), 0.015),
            ("personality-panel", (int(w * 0.460), int(h * 0.895), int(w * 0.680), int(h * 0.990)), 0.015),
        ]
        for region_name, box, min_diff in regions:
            crops = [im.crop(box).tobytes() for im in imgs]
            npix = max(1, len(crops[0]) // 3)
            pairs = [("Mortimer->Bella", crops[0], crops[1]), ("Bella->Cassandra", crops[1], crops[2]), ("Mortimer->Cassandra", crops[0], crops[2])]
            for label, a, b in pairs:
                changed = sum(
                    abs(a[i] - b[i]) + abs(a[i + 1] - b[i + 1]) + abs(a[i + 2] - b[i + 2]) > 24
                    for i in range(0, len(a), 3)
                )
                diff_frac = changed / npix
                if diff_frac < min_diff:
                    return f"clicking portrait did not switch active Sim {region_name} ({label} diff={diff_frac:.2%})"
    return None

def collect_simulation_logs(name, work):
    logs = sorted(work.rglob("simulation.log"), key=lambda path: path.stat().st_mtime)
    dest = shots / f"{name}-simulation.log"
    if not logs:
        dest.unlink(missing_ok=True)
        return []
    if len(logs) == 1:
        shutil.copy(logs[0], dest)
    else:
        dest.write_text(
            "\n".join(f"=== {log.parent.name}/simulation.log ===\n{log.read_text(errors='replace')}" for log in logs)
        )
    return logs

def check_simulation_health(name, output, work):
    logs = collect_simulation_logs(name, work)
    for log in logs:
        text = log.read_text(errors="replace")
        if "Unhandled exception" in text:
            exc_line = next((line.strip() for line in text.splitlines() if "Unhandled exception" in line), "Unhandled exception")
            return f"Unhandled exception in {name}-simulation.log: {exc_line}"
    exited = next((line.strip() for line in output.splitlines() if "Simulation exited with status" in line), None)
    if exited:
        return f"simulation exited unexpectedly: {exited}"
    ngh_failed = next((line.strip() for line in output.splitlines() if "Neighborhood export failed" in line or "Unhandled exception." in line), None)
    if ngh_failed:
        return f"neighborhood/host error in {name}.log: {ngh_failed}"
    live_session_active = False
    for line in output.splitlines():
        if ": quit" in line and line.lstrip().startswith("SimsSDL: script "):
            break
        if "SimsSDL: live session " in line:
            live_session_active = True
        elif "control Reset Tutorial" in line or "SimsSDL: neighborhood " in line or "SimsSDL: create a family" in line:
            live_session_active = False
        elif "Simulation is not running" in line:
            if live_session_active or "viewScrolling: Simulation is not running" not in line:
                return f"simulation stopped running before quit: {line.strip()}"
    return None

def main():
    args = sys.argv[1:]
    if args == ["--list"]:
        for name in sorted(flows):
            print(name)
        return
    if not args or args == ["-h"] or args == ["--help"]:
        print("Usage: check_sdl_script.py <flow...> | --list | --all", file=sys.stderr)
        sys.exit(0 if args else 2)
    selected = list(flows) if args == ["--all"] else args
    unknown = [name for name in selected if name not in flows]
    if unknown:
        valid = ", ".join(sorted(flows))
        raise SystemExit(f"Unknown flow(s): {', '.join(unknown)}. Valid flows: {valid}")
    if not game.is_dir():
        raise SystemExit(f"Missing Sims 1 game directory (checked SIMS_GAME_DIR, runtime/game, The Sims 1, ~/Downloads/The Sims 1): {game}")
    if not app.exists():
        raise SystemExit(f"Missing {app}; build SimsSDL first")
    shots.mkdir(parents=True, exist_ok=True)
    failed = False
    for name in selected:
        work = Path(tempfile.mkdtemp(prefix=f"sims-sdl-{name}-"))
        try:
            error = run(name, work)
        finally:
            collect_simulation_logs(name, work)
            shutil.rmtree(work, ignore_errors=True)
        print(f"{'FAIL' if error else 'ok'}  {name}" + (f": {error}" if error else ""))
        failed |= error is not None
    print(f"screenshots in {shots}")
    sys.exit(1 if failed else 0)

if __name__ == "__main__":
    if "--list" in sys.argv or os.environ.get("PLUMBOB_JOB"):
        main()
    else:
        with exclusive("scripted play"):
            main()
