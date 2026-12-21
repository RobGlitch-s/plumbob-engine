import datetime
import json
import os
from pathlib import Path
import shutil
import subprocess
import time
import uuid

from guard import ROOT, launch

RUNS = ROOT / "logs/workflow"
GIB = 1024**3


def size(folder):
    return sum(f.stat().st_size for f in folder.rglob("*") if f.is_file() and not f.is_symlink())


def history():
    for path in sorted(RUNS.glob("*/run.json")):
        if path.is_symlink() or path.parent.is_symlink():
            continue
        try:
            data = json.loads(path.read_text())
            if (isinstance(data, dict) and data.get("format") == "plumbob-review-1"
                    and data.get("id") == path.parent.name and isinstance(data.get("started"), (int, float))
                    and isinstance(data.get("seconds"), (int, float)) and isinstance(data.get("command"), list)
                    and all(isinstance(s, str) for s in data["command"]) and "status" in data):
                yield path.parent, data
        except (OSError, ValueError):
            continue


def note(directory, text):
    target = Path(directory).resolve()
    if not text.strip():
        raise ValueError("Include an observation or a reason to keep this run.")
    for path, _ in history():
        if target != path.resolve() and directory != path.name:
            continue
        marker = path / "keep"
        if marker.is_symlink():
            raise ValueError(f"Expected a local note at {marker}")
        with marker.open("a") as out:
            print(datetime.datetime.now().isoformat(timespec="seconds"), text.strip(), file=out)
        print(f"Saved review note and pinned {path}")
        return
    raise ValueError(f"No recorded run at {directory}")


def prune(before=None):
    protected_path = Path(before).resolve() if before else None
    total = 0
    kept = set()
    for path, data in reversed(list(history())):
        key = tuple(data["command"])
        total += size(path)
        protected = (path / "keep").exists() or data["status"] != "passed" or key not in kept
        if data["status"] == "passed":
            kept.add(key)
        if protected or time.time() - data["started"] < 86400 or (
                protected_path and (path.resolve() == protected_path or path.resolve() in protected_path.parents)):
            continue
        if total > 2 * GIB or shutil.disk_usage(ROOT).free < 3 * GIB:
            print(f"Retiring older successful capture {path.name}")
            shutil.rmtree(path)


class Run:
    def __init__(self, command):
        self.started = time.monotonic()
        name = datetime.datetime.now().strftime("%Y%m%d-%H%M%S-") + uuid.uuid4().hex[:6]
        self.path = RUNS / name
        self.path.mkdir(parents=True)
        self.data = dict(format="plumbob-review-1", id=name, started=time.time(), command=command,
                         status="running", steps=[])
        self.save()
        print(f"Evidence  {self.path}", flush=True)

    def save(self):
        self.data["seconds"] = round(time.monotonic() - self.started, 2)
        temp = self.path / "run.tmp"
        temp.write_text(json.dumps(self.data, indent=2) + "\n")
        temp.replace(self.path / "run.json")

    def __call__(self, title, *args, env=None, timeout=900):
        index = len(self.data["steps"]) + 1
        log = self.path / f"{index:02}-{title.lower().replace(' ', '-')}.log"
        print(f"  {title}…", end="", flush=True)
        step = dict(name=title, log=log.name, status="running")
        self.data["steps"].append(step)
        self.save()
        start = time.monotonic()
        try:
            with log.open("w") as out:
                code = launch(args, cwd=ROOT, env=dict(os.environ, **(env or {})), stdout=out,
                              stderr=subprocess.STDOUT, timeout=timeout)
            if code:
                raise subprocess.CalledProcessError(code, args)
            step["status"] = "passed"
        finally:
            if step["status"] == "running":
                step["status"] = "failed"
                print(f"\n{log}\n{log.read_text(errors='replace')[-2400:]}")
            step["seconds"] = round(time.monotonic() - start, 2)
            print(f" {step['seconds']:.1f}s", flush=True)
            self.save()
        return log
