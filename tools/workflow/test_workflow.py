import json
import os
from pathlib import Path
import struct
import subprocess
import sys
import tempfile
import time
from types import SimpleNamespace
import unittest
from unittest.mock import patch
import zlib

import build
import captures
import evidence
import guard
import install
import results
import review
import runs


def png(width=1):
    def chunk(kind, data):
        return struct.pack(">I", len(data)) + kind + data + struct.pack(">I", zlib.crc32(kind + data))
    return (b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", struct.pack(">IIBBBBB", width, 1, 8, 2, 0, 0, 0))
            + chunk(b"IDAT", zlib.compress(bytes(1 + 3 * width))) + chunk(b"IEND", b""))


class WorkflowTests(unittest.TestCase):
    def setUp(self):
        tmp = tempfile.TemporaryDirectory()
        self.addCleanup(tmp.cleanup)
        self.root = Path(tmp.name)
        for setting in (patch.object(guard, "STATE", self.root / "state"),
                        patch.object(guard, "LEGACY", self.root / "legacy"),
                        patch.object(runs, "RUNS", self.root / "runs"),
                        patch.dict(os.environ)):
            setting.start()
            self.addCleanup(setting.stop)
        os.environ.pop("PLUMBOB_JOB", None)

    def test_one_owner_with_nested_tools_and_cleanup_on_failure(self):
        with self.assertRaises(KeyboardInterrupt):
            with guard.exclusive("parent", reserve=True):
                with guard.exclusive("nested", timeout=0, reserve=True):
                    self.assertEqual(guard.owner()["command"], "parent")
                    self.assertTrue((guard.LEGACY / "owner").is_file())
                with patch.dict(os.environ, PLUMBOB_JOB="someone-else"):
                    with self.assertRaisesRegex(SystemExit, "parent"), guard.exclusive("other", timeout=0):
                        self.fail()
                raise KeyboardInterrupt
        self.assertEqual(guard.owner(), {})
        self.assertFalse(guard.LEGACY.exists())
        self.assertNotIn("PLUMBOB_JOB", os.environ)

    def test_foreign_reservation_is_never_released(self):
        guard.LEGACY.mkdir()
        marker = guard.LEGACY / "owner"
        marker.write_text("external")
        with self.assertRaisesRegex(SystemExit, "external"), guard.exclusive("build", reserve=True):
            self.fail()
        self.assertEqual(marker.read_text(), "external")

    def test_abandoned_lock_only_reclaimed_with_matching_record(self):
        guard.STATE.mkdir()
        guard.LEGACY.mkdir()
        record = json.dumps(dict(pid=99, token="old", command="abandoned"))
        (guard.STATE / "active.json").write_text(record)
        (guard.LEGACY / "owner").write_text(record)
        self.assertEqual(guard.owner(), {})
        with guard.exclusive("new", reserve=True):
            self.assertEqual(guard.owner()["command"], "new")

    def test_timeout_releases_workspace(self):
        with self.assertRaises(subprocess.TimeoutExpired), guard.exclusive("timeout", reserve=True):
            guard.launch([sys.executable, "-c", "import time; time.sleep(8)"],
                         timeout=.1, stderr=subprocess.DEVNULL)
        with guard.exclusive("next", timeout=0):
            self.assertEqual(guard.owner()["command"], "next")

    def test_prune_preserves_latest_success_failed_pinned_comparison_and_others(self):
        runs.RUNS.mkdir()
        for i in range(8):
            path = runs.RUNS / str(i)
            path.mkdir()
            data = dict(format="plumbob-review-1", id=str(i), started=time.time() if i == 6 else 0,
                        command=["play", "a" if i != 5 else "b"], seconds=1, status="failed" if i == 4 else "passed")
            if i != 2:
                (path / "run.json").write_text(json.dumps(data))
        runs.note("1", "checked the tile join")
        self.assertIn("tile join", (runs.RUNS / "1/keep").read_text())
        with patch.object(runs.shutil, "disk_usage", return_value=SimpleNamespace(free=0)):
            runs.prune(runs.RUNS / "3" / "shots")
        self.assertEqual(sorted(p.name for p in runs.RUNS.iterdir()), list("1234567"))

    def test_results_reject_missing_empty_skipped_and_failed(self):
        trx = self.root / "results.trx"
        with self.assertRaises(SystemExit):
            results.verify(trx)
        for outcomes in [[], ["NotExecuted"], ["Passed", "Failed"], ["Passed", "Timeout"], ["Passed", "NotExecuted"]]:
            trx.write_text('<TestRun xmlns="urn:trx"><Results>' + ''.join(
                f'<UnitTestResult testName="Case" outcome="{x}"/>' for x in outcomes) + '</Results></TestRun>')
            if outcomes == ["Passed", "NotExecuted"]:
                results.verify(trx)
                self.assertEqual(results.results(trx), (1, 1, []))
            else:
                with self.assertRaises(SystemExit):
                    results.verify(trx)

    def test_capture_must_be_fresh_and_complete(self):
        image = self.root / "frame.png"
        for damage in (b"", png()[:-2], png()[:-3] + b"bad", png()+b"garbage"):
            image.write_bytes(damage)
            with self.assertRaises(ValueError):
                captures.dimensions(image)
        image.write_bytes(png())
        self.assertEqual(captures.dimensions(image), (1, 1))
        with self.assertRaisesRegex(ValueError, "stale"):
            captures.dimensions(image, image.stat().st_mtime_ns)

    def test_arrival_alone_does_not_prove_a_walk_was_captured(self):
        def trace(xs):
            return "".join(f"SimsSDL: actions: Sim at {x},18.5, idle false [Go Here], speed 1\n" for x in xs)
        with self.assertRaises(ValueError):
            captures.check_walk(trace([26, 26, 26, 26, 15.5]))
        captures.check_walk(trace([26, 25.25, 23, 19, 15.5]))

    def test_comparison_requires_matching_dimensions(self):
        for width in (1, 2):
            run = SimpleNamespace(path=self.root / str(width), data={})
            (run.path / "shots").mkdir(parents=True)
            (run.path / "shots/frame.png").write_bytes(png(width))
            (self.root / "frame.png").write_bytes(png())
            if width == 1:
                review.screenshots(run, self.root)
                self.assertIn("before/frame.png", (run.path / "index.html").read_text())
                self.assertEqual(run.data["review"]["visualInspection"], "pending")
            else:
                with self.assertRaisesRegex(ValueError, "Cannot compare"):
                    review.screenshots(run, self.root)

    def test_files_are_hashed_even_when_timestamps_match(self):
        file = self.root / "shader"
        file.write_text("old")
        modified = file.stat().st_mtime_ns
        initial = build.fingerprint([self.root])
        file.write_text("new")
        os.utime(file, ns=(modified, modified))
        self.assertNotEqual(initial, build.fingerprint([self.root]))
        self.assertEqual(build.seal_data(self.root), {"shader":build.digest(file)})

    def test_installer_preserves_current_app_on_incomplete_build(self):
        app = self.root / "Plumbob Engine.app"
        app.mkdir()
        (app / "existing").touch()
        with self.assertRaises(ValueError):
            install.publish(self.root / "stage", app)
        self.assertTrue((app / "existing").is_file())

    def test_reject_edits_made_during_a_run(self):
        run = SimpleNamespace(data={"sources":"a","artifacts":{}})
        with patch.object(evidence, "sources", return_value="b"), self.assertRaisesRegex(ValueError, "Source"):
            evidence.finish(run, None)
        with patch.object(evidence, "sources", return_value="a"), patch.object(evidence, "artifacts", return_value={"app":"c"}):
            with self.assertRaisesRegex(ValueError, "Built"):
                evidence.finish(run, None)

    def test_installed_integration_tests_do_not_skip_silently(self):
        for source in (build.NATIVE / "SimsEngine.Tests/E2E").glob("*Tests.cs"):
            self.assertNotIn("TryLocateGameDir(", source.read_text(), str(source))
