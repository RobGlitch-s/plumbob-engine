#!/usr/bin/env python3
from pathlib import Path
import os
import json
import subprocess
import sys
try:
    from PIL import Image
except ImportError:
    Image = None  # type: ignore[assignment]


def check_contact_shadows(app: Path, scene: Path, output: Path) -> None:
    descriptor = json.loads(scene.with_name("environment.json").read_text())
    assert descriptor["packId"] == "local.seasons" and descriptor["effect"]["shaders"], "Seasons fixture required"
    environment = os.environ | {"SIMS_SDL_CLOUDS": "0,0,0", "SIMS_SDL_AMBIENT_DEBUG": "7"}
    manifest = json.loads(scene.read_text())
    assert manifest["house"] == 7 and manifest["cameraOrientation"] == 0, "contact fixture requires House 7, camera 0"
    manifest["height"] = max(manifest["height"], 1594)
    fixture = scene.with_name("contact-shadow-fixture.json")
    fixture.write_text(json.dumps(manifest))
    try:
        subprocess.run([str(app), "--scene", str(fixture), "--png", str(output), "--width", "2560",
                        "--height", "1916", "--scale", "2", "--no-audio"],
                       env=environment, check=True, timeout=35, stdout=subprocess.DEVNULL)
    finally:
        fixture.unlink(missing_ok=True)
    if Image is not None:
        image = Image.open(output).convert("RGB")
        levels = [sum(pixel) / (3 * 255) for pixel in image.crop((180, 1280, 330, 1370)).getdata()]
    else:
        from e2e_parity_suite import decode_png_rgb
        w, h, rgb = decode_png_rgb(output, allow_pil=False)
        levels = [
            (rgb[(y * w + x) * 3] + rgb[(y * w + x) * 3 + 1] + rgb[(y * w + x) * 3 + 2]) / (3 * 255)
            for y in range(1280, min(1370, h))
            for x in range(180, min(330, w))
        ]
    darkest = min(levels)
    assert darkest >= 0.74, f"counter contact band is too dark: {darkest:.3f} light remaining (minimum 0.74)"
    assert darkest < 0.99, "counter contact shading disappeared"
    print(f"Counter contact shading: {darkest:.3f} light remaining")


if __name__ == "__main__":
    check_contact_shadows(*(Path(argument).resolve() for argument in sys.argv[1:]))
