import contextlib
import fcntl
import json
import os
from pathlib import Path
import signal
import subprocess
import sys
import time
import uuid

ROOT = Path(__file__).resolve().parents[2]
STATE = ROOT / "runtime/workflow"
LEGACY = ROOT / "runtime/build-handoff/build.lock"
_held = ()


def _record():
    try:
        return json.loads((STATE / "active.json").read_text())
    except (OSError, ValueError):
        return {}


def owner():
    if not STATE.exists():
        return {}
    with (STATE / "workspace.lock").open("a+") as lock:
        try:
            fcntl.flock(lock, fcntl.LOCK_SH | fcntl.LOCK_NB)
        except BlockingIOError:
            return _record()
    return {}


def interrupt(*_):
    raise KeyboardInterrupt


def launch(args, *, timeout=None, **options):
    with subprocess.Popen(args, start_new_session=True, pass_fds=_held, **options) as proc:
        try:
            return proc.wait(timeout)
        except (KeyboardInterrupt, subprocess.TimeoutExpired):
            try:
                os.killpg(proc.pid, signal.SIGINT)
                proc.wait(8)
            except subprocess.TimeoutExpired:
                os.killpg(proc.pid, signal.SIGKILL)
                proc.wait()
            except ProcessLookupError:
                pass
            raise


@contextlib.contextmanager
def exclusive(name, timeout=180, reserve=False):
    global _held
    STATE.mkdir(parents=True, exist_ok=True)
    identity = os.environ.get("PLUMBOB_JOB")
    if identity and identity == owner().get("token"):
        yield
        return
    started = time.monotonic()
    token = uuid.uuid4().hex
    job = dict(pid=os.getpid(), command=name, started=time.time(), token=token)
    active = STATE / "active.json"
    held = False
    warned = False
    with (STATE / "workspace.lock").open("a+") as lock:
        while True:
            try:
                fcntl.flock(lock, fcntl.LOCK_EX | fcntl.LOCK_NB)
                break
            except BlockingIOError:
                other = owner()
                label = f"{other.get('command', 'another build')} (PID {other.get('pid', '?')})"
                if time.monotonic() - started >= timeout:
                    raise SystemExit(f"Workspace busy with {label}. No work started.")
                if not warned:
                    print(f"Waiting for {label}…", flush=True)
                    warned = True
                time.sleep(.25)
        marker = LEGACY / "owner"
        previous = _record()
        if previous.get("token") and marker.is_file() and marker.read_text() == json.dumps(previous):
            marker.unlink()
            LEGACY.rmdir()
        old_handler = signal.signal(signal.SIGTERM, interrupt)
        try:
            if reserve:
                LEGACY.parent.mkdir(parents=True, exist_ok=True)
                try:
                    LEGACY.mkdir()
                except FileExistsError:
                    desc = marker.read_text().strip() if marker.is_file() else "unidentified job"
                    raise SystemExit(f"Existing build reservation by {desc}. Check the owner before retrying.")
                held = True
            active.write_text(json.dumps(job))
            if held:
                marker.write_text(json.dumps(job))
            os.environ["PLUMBOB_JOB"] = token
            _held = (lock.fileno(),)
            yield
        finally:
            _held = ()
            signal.signal(signal.SIGTERM, old_handler)
            if identity is None:
                os.environ.pop("PLUMBOB_JOB", None)
            else:
                os.environ["PLUMBOB_JOB"] = identity
            if held and marker.is_file() and marker.read_text() == json.dumps(job):
                marker.unlink()
                LEGACY.rmdir()
            active.unlink(missing_ok=True)


if __name__ == "__main__":
    try:
        with exclusive(Path(sys.argv[1]).name):
            raise SystemExit(launch(sys.argv[1:]))
    except KeyboardInterrupt:
        raise SystemExit(130)
