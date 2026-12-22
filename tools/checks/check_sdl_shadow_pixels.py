#!/usr/bin/env python3
from pathlib import Path
import json
import subprocess
from PIL import Image


def check_shadow_pixels(directory: Path) -> str | None:
    paths = [directory / f"shadow-stability-{frame}.png" for frame in range(5)]
    images = [Image.open(path).convert("RGB") for path in paths]
    width, height = images[0].size
    if (width, height) != (2560, 1916):
        return f"shadow pixel fixture requires a 2560x1916 drawable, got {width}x{height}"
    boxes = [(1295, 1070, 1365, 1135), (1340, 1070, 1410, 1135), (1605, 940, 1650, 985)]
    worst = 0.0
    contrast = []
    for x0, y0, x1, y1 in boxes:
        baseline = list(images[0].crop((x0, y0, x1, y1)).getdata())
        levels = sorted(sum(pixel) / 3 for pixel in baseline)
        contrast.append(levels[int(len(levels) * 0.95)] - levels[int(len(levels) * 0.1)])
        for frame in range(1, 5):
            shifted = images[frame].crop((x0 + frame, y0, x1 + frame, y1))
            changes = sum(sum(abs(a - b) for a, b in zip(left, right)) > 24
                          for left, right in zip(baseline, shifted.getdata()))
            worst = max(worst, changes / len(baseline))
    if worst > 0.005:
        return f"stationary ground shadows flicker under one-pixel pans: {worst:.2%} (limit 0.5%)"
    if min(contrast) < 10:
        return f"ground shadow disappeared or was blurred away: contrast {contrast}"
    x0, y0, x1, y1 = boxes[-1]
    patch = images[0].crop((x0, y0, x1, y1))
    data = list(patch.getdata())
    row_width, rows = patch.size
    edges = [abs(sum(data[y * row_width + x]) - sum(data[y * row_width + x - 1])) / 3
             for y in range(rows) for x in range(1, row_width)]
    edges += [abs(sum(data[y * row_width + x]) - sum(data[(y - 1) * row_width + x])) / 3
              for y in range(1, rows) for x in range(row_width)]
    rough = sum(edge > 8 for edge in edges) / len(edges)
    if rough > 0.005:
        return f"bin ground shadow has hard cell edges: {rough:.2%} (limit 0.5%)"
    return None


def check_bin_snow_edge(path: Path) -> str | None:
    image = Image.open(path).convert("RGB")
    edge = max(abs(sum(image.getpixel((x + 1, y))) - sum(image.getpixel((x, y)))) / 3
               for y in range(984, 1000) for x in range(1605, 1645))
    if edge > 6:
        return f"buried bin silhouette leaves a hard snow shading edge: {edge:.1f}/255 (limit 6)"
    return None


def check_snow_occlusion(app: Path, manifest: Path, directory: Path, environment: dict[str, str],
                         pan: tuple[float, float]) -> str | None:
    descriptor = json.loads(manifest.with_name("environment.json").read_text())
    assert descriptor["packId"] == "local.seasons" and descriptor["effect"]["surfaceMode"] == 2, "Snow fixture required"
    scene = json.loads(manifest.read_text())
    scene["width"] -= pan[0] / 2
    scene["height"] += (100 - pan[1]) / 2
    fixture = manifest.with_name("shadow-snow-fixture.json")
    fixture.write_text(json.dumps(scene))
    paths = [directory / "shadow-snow-ao.png", directory / "shadow-snow-no-ao.png"]
    try:
        for path, strength in zip(paths, (0.8, 0)):
            result = subprocess.run([str(app), "--scene", str(fixture), "--png", str(path),
                                     "--width", "2560", "--height", "1916", "--scale", "2", "--zoom", "near", "--no-audio"],
                                    env=environment | {"SIMS_SDL_AMBIENT": f"26,{strength},0.45,40,4"},
                                    capture_output=True, text=True, timeout=35)
            if result.returncode:
                return f"snow occlusion render failed: {result.stderr[-400:]}"
    finally:
        fixture.unlink(missing_ok=True)
    if error := check_bin_snow_edge(paths[0]):
        return error
    patches = [list(Image.open(path).convert("RGB").crop((980, 1100, 1100, 1140)).getdata()) for path in paths]
    difference = max(abs(a - b) for left, right in zip(*patches) for a, b in zip(left, right))
    if difference > 1:
        return f"buried ground occlusion shows through opaque snow: {difference}/255 (limit 1)"
    return None
