from html import escape
import json
from pathlib import Path
import shutil

from build import NATIVE, OUTPUT, ROOT
from captures import dimensions


def page(run, heading, body):
    skeleton = Path(__file__).with_name("review.html").read_text()
    output = run.path / "index.html"
    output.write_text(skeleton.replace("@heading@", escape(heading)).replace("@body@", body))
    run.data["review"] = dict(page=output.name, visualInspection="pending")
    print(f"Review    {output}", flush=True)


def objects(run, game, args):
    item = Path(args.candidate)
    if not item.is_file():
        raise ValueError(f"No candidate IFF at {item}")
    options = []
    if args.groups:
        options.extend(["--groups", args.groups])
    if args.reference_groups:
        options.extend(["--reference-groups", args.reference_groups])
    run("Decode sprites", "dotnet", NATIVE / "AnimationStudio" / OUTPUT / "AnimationStudio.dll",
        "--object-review", run.path, "--candidate", item.resolve(), "--reference", args.reference,
        "--game", game, *options)
    data = json.loads((run.path / "objects.json").read_text())
    body = ['<p>Installed reference on the left. The range below each sprite is the 10th to 90th percentile of brightness on opaque pixels.</p>']
    for zoom, label in [(2, "Medium"), (3, "Near"), (1, "Far")]:
        body.append(f'<h2>{label}</h2><section>')
        for direction in (1, 4, 16, 64):
            body.append(f'<article><h3>Direction {direction}</h3><div class="pair">')
            for key in ("reference", "candidate"):
                obj = data[key]
                frame, = [f for f in obj["frames"] if f["zoom"] == zoom and f["direction"] == direction]
                text = escape(obj["name"]) + " · " + escape(obj["groups"])
                body.append(f'''<figure><img alt="{text}" src="{frame['image']}" width="{frame['width']}">
<figcaption>{text}<small>{frame['width']} × {frame['height']} px · {frame['low']}–{frame['high']}</small></figcaption></figure>''')
            body.append("</div></article>")
        body.append("</section>")
    page(run, "Object review", "".join(body))


def screenshots(run, before=None):
    after = run.path / "shots"
    files = sorted(after.glob("*.png"), key=lambda f: f.stat().st_mtime_ns)
    if not files:
        return
    body = []
    if before:
        previous = Path(before).resolve()
        if (previous / "shots").is_dir():
            previous /= "shots"
        if not previous.is_dir():
            raise ValueError(f"No reference captures at {previous}")
        (run.path / "before").mkdir()
        body.append('<p>Hold the pointer over a capture to see the earlier frame. Switch to Difference to isolate changed pixels.</p>')
    for i, current in enumerate(files):
        name = escape(current.name)
        layers = f'<img loading="lazy" src="shots/{name}" alt="{name}">'
        if before:
            source = previous / current.name
            earlier, latest = dimensions(source), dimensions(current)
            if earlier != latest:
                raise ValueError(f"Cannot compare {current.name} at {earlier} and {latest}. Use the same window size and display scale.")
            shutil.copyfile(source, run.path / "before" / current.name)
            layers += f'<img class="before" loading="lazy" src="before/{name}" alt="Earlier {name}">'
        body.append(f'<article><h3>{i+1:02} · {name}</h3><div class="shot">{layers}</div></article>')
    page(run, "Gameplay review", "".join(body))
