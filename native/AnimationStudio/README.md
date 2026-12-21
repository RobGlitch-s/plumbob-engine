# Plumbob Engine Animation Studio

On macOS, double-click **Open Studio.command** or run `./tools/dev studio animation`. Both refresh the build before opening a preview. The server closes after 15 minutes without a request. From the repository root on any supported platform with the .NET 9 SDK, run the following command.

```sh
dotnet run --project native/AnimationStudio -c Release
```

The studio opens a local browser tab and reads the installation under `runtime/game`. To choose another installation, append `-- --game "/path/to/installation"` to the dotnet command. To leave the browser closed, use `-- --no-open` and follow the address printed in the terminal. Stop the local server with Control+C.

## Reviewing a motion

1. Choose a subject and an animation.
2. Drag the stage to orbit. Scroll to zoom. Use the curved arrow to return to the starting camera. Choose **Grey** for a plain, neutral background with soft shadows, or try **Studio**, **Garden** and **Parlor**. The selected background appears in recordings.
3. Press Space to pause. Use the arrow buttons to move one frame, or drag the timeline to a specific moment. The menu beside the time display changes playback speed.
4. Choose **Record clip** to save one pass at the selected speed, or stop early. The browser saves a silent stage video in WebM or MP4, depending on browser support.

The catalog includes individual installed adult and child motions. Search by label or by the original animation name.

## Checking a hold

1. Select **Two views** for synchronized cameras 90° apart. Pause at first contact and choose **Measure**.
2. Click the support point on the visible shoe or hand in either view. The green mark follows that point on the mesh. Height is measured from the floor and horizontal travel is displacement from the starting frame, in tiles.
3. For paired contact, mark a second surface at the same frame. The amber mark follows it. Gap is the straight-line distance between the marks. A third click starts a new measurement.
4. Scrub to the end of the hold and choose **Check hold**. The preview jumps to the largest displacement for one mark or largest gap for two. If the surface disappears, inspect the reported frame. **Save CSV** exports all sampled frames. **Clear** removes the marks.

Use the readings to find frames to inspect. A planted foot may roll and two clicked points may separate intentionally. Watch the motion at speed and confirm physical contact in play.

## How closely the preview matches gameplay

The studio creates temporary characters from the installed wardrobe. It uses the engine's animation clock, pose sampling, skinning and textures. It samples poses at 60 frames per second for up to 15 seconds per preview. The browser displays the resulting 3D meshes.

The four backgrounds and the chair are review scenery. Walking stays in place. A single animation pulled from the catalog may expect other objects or a partner on the lot. Use live play to check routing, object scripts, interruptions, sound, speech bubbles, save behavior and rewards. The studio never enters a household or writes to a save.
