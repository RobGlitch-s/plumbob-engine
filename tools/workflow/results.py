from pathlib import Path
import subprocess
import sys
import xml.etree.ElementTree as ET


def results(path):
    passed = skipped = 0
    failed = []
    for test in ET.parse(path).iterfind(".//{*}UnitTestResult"):
        outcome = test.get("outcome")
        if outcome == "Passed":
            passed += 1
        elif outcome == "NotExecuted":
            skipped += 1
        else:
            failed.append(test.get("testName", "Unknown test"))
    return passed, skipped, failed


def verify(path):
    if not path.is_file():
        raise SystemExit("No test report produced.")
    passed, skipped, failed = results(path)
    if failed:
        raise SystemExit(f"{len(failed)} failed tests. See {path}")
    if not passed:
        raise SystemExit(f"No tests passed ({skipped} skipped). Check the filter and installed game data.")


if __name__ == "__main__":
    if len(sys.argv) > 2:
        from guard import launch
        timeout = int(sys.argv[2])
        try:
            code = launch(sys.argv[3:], timeout=timeout)
        except KeyboardInterrupt:
            sys.exit(130)
        except subprocess.TimeoutExpired:
            sys.exit(f"Test run timed out after {timeout}s.")
        if code:
            sys.exit(code)
    verify(Path(sys.argv[1]))
