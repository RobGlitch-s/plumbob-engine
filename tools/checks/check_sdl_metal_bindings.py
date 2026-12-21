#!/usr/bin/env python3
import json
from pathlib import Path
import re
import subprocess
import sys


def check(source: Path, output: str) -> list[str]:
    reflection = json.loads(subprocess.check_output(["spirv-cross", str(source), "--reflect"], text=True))
    problems = []
    for resource in reflection.get("textures", []):
        name = resource["name"]
        binding = resource["binding"]
        for variable, kind in ((name, "texture"), (name + "Smplr", "sampler")):
            match = re.search(r"\b" + re.escape(variable) + r"\s*\[\[" + kind + r"\((\d+)\)\]\]", output)
            actual = int(match[1]) if match else None
            if actual != binding:
                problems.append(f"{source.name}: {variable} {kind} slot {actual}, expected {binding}")
    return problems


def main() -> int:
    directory = Path(sys.argv[1]) if len(sys.argv) > 1 else Path(__file__).resolve().parents[2] / "native/SimsSDL/Shaders"
    problems = []
    for source in sorted(directory.glob("*.spv")):
        metal = source.with_suffix(".msl")
        if not metal.exists():
            problems.append(f"{source.name}: Metal translation is missing")
        else:
            problems.extend(check(source, metal.read_text()))
    if problems:
        print("\n".join(problems))
        return 1
    print("Metal texture and sampler slots match the SPIR-V bindings.")
    return 0


if __name__ == "__main__":
    sys.exit(main())
