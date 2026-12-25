# Plumbob Engine development

Run these commands from the repository root on macOS with Python 3.9 or newer, the .NET 9 SDK, SDL3, glslangValidator, SPIRV-Cross and the Metal toolchain available. Use a local installation under `runtime/game` or set `SIMS_GAME_DIR` to its absolute path. Keep game files, captures and profiles local.

## Start small

1. Run `./tools/dev status`. Check the current job, available space, recent evidence and `git status --short`. Coordinate ownership when another task is changing the same files. The runner serializes builds and tests. Editors can still change files.
2. Choose one player action, the closest installed example and one observable outcome. Save a baseline capture before changing the behavior. Pick the most difficult pose, tile join or interaction state first.
3. Make one complete pass from source to the game. Compare the result at play size. Check the failure path, interruption, pause, fast-forward and return to normal play where applicable. Fix problems at their source before producing variations.
4. Save the observation with the run. Review the diff for that change and checkpoint only the relevant source and required shipping outputs. Finish when the acceptance criterion is met and the relevant checks pass. Reuse valid run evidence for unchanged behavior.

## Short feedback loop

| Task | Command |
| --- | --- |
| Refresh the executable, shaders and four bundled plugins | `./tools/dev build` |
| Run a test by name or VSTest expression | `./tools/dev test PlumbobUiTests` |
| Reproduce the asset-free CI suite locally | `./tools/dev test --asset-free` |
| Exercise an installed interaction | `./tools/dev test --e2e SharpPortraitE2ETests` |
| Find a scripted check | `./tools/dev flows` |
| Play and capture the current build | `./tools/dev play walk-frames catalog-search` |
| Compare the same frames after an edit | `./tools/dev play walk-frames --before logs/workflow/RUN_ID` |
| Record a decision and keep its evidence | `./tools/dev note RUN_ID "Left foot drifts during frames 12–17. Rework the hold."` |
| Rebuild the signed app and check the affected behavior | `./tools/dev play --signed catalog-search` |
| Verify a release or broad cross-subsystem change | `./tools/dev verify` |

Replace `RUN_ID` with the directory name printed by the command. Each build, test or capture refreshes the Release solution once. Shader builds are cached by file content, including outputs. The runner compares plugin assemblies with the solution output and verifies the hashes of pack files against the sealed resource manifests. The short loop leaves the signed app untouched. Use `play --signed` for a specific check against a newly built app.

The runner waits up to three minutes for another shared job and names its owner. A reservation from an older workstream is respected. Check the owner before intervening and let the waiting command run. Check progress again for a meaningful state change or when the wait expires. Ctrl+C cancels the current command. The lock ends after studio preparation so an open preview does not hold up the next build.

## Visual review

- **[Animation Studio](../../native/AnimationStudio/README.md)** opens with `./tools/dev studio animation`. Watch one action at speed, pause, select **Two views**, then check the planted foot or contact across the hold with **Measure**. Inspect the baked result from both directions. Verify the whole action in the live lot with its actual participants and props.
- **[UI Studio](../../native/SimsPluginApi/PlumbobUI.md)** opens with `./tools/dev studio ui`. Pin an installed reference at 1×. Check the new layout in split and difference views. Verify selection, hover, disabled states, long text and scaling in the running client.
- **Objects** use `./tools/dev object chair.iff ChairDining.iff`. Supply a candidate IFF path. The reference is an installed IFF name. The sheet decodes sprites with the engine's depth and tile placement at all three zooms and four directions. Multi-tile defaults come from PTIL or OBJD. A single tile defaults to the first draw group. Use `--groups 300,301` or `--reference-groups 100,200:0:1` for another state. A bare group uses its position in the list as X and zero as Y. An explicit entry uses `group:x:y`. Inspect material depth and joins at 1×. Check scale, floor contact, lighting and use beside installed furniture and people on the same lot.
- **Gameplay** opens a native window using a temporary profile. Review `index.html` in the printed evidence directory. At 1×, scroll within an image to inspect individual pixels. With `--before`, hover to see the earlier frame or choose **Difference**. Use the same display and window size. A changed image can reflect simulation timing. Read the script and simulation logs alongside it.

Studios take `--no-open` to print the local address. Close them with Ctrl+C or let them exit after 15 minutes without a request. Open tabs send a heartbeat. Save edits and recordings before closing the tab.

## Handoff and diagnosis

For routine changes, use the relevant focused tests and `./tools/dev play --signed <flow>` if a signed app is needed for handoff. Inspect the affected result in play and confirm the necessary shipping outputs are synchronized. Then finish the task. Use full verification for release candidates and changes with broad effects across subsystems.

`./tools/dev verify` runs the workflow checks and rebuilds shaders, the solution, four packs and the signed macOS app. The bundle is staged and signature-checked before replacing the previous app. The installed app then validates the packs. The runner executes the asset-free suite, the installed non-E2E suite, portrait and household integration tests and three live checks covering walking, catalog search and the eyedropper. Run any specific checks still required for your change. Coordinate across workstreams before starting this command so its source snapshot stays stable.

Use `./tools/dev status` in another terminal for the current stage, elapsed time, latest test and log location. Use `./tools/dev test --e2e` with no filter for the complete installed test suite. Set `--timeout` in seconds for a long test job. Use the platform packaging commands in the [contributing guide](../../CONTRIBUTING.md#build-and-test) for release builds.

Each job writes a separate folder in `logs/workflow`. Read `run.json` for the command, source revision, hashes, durations, test counts and failures. The source fingerprint covers native code, project inputs, workflow scripts and pack definitions in the Git workspace. The runner checks it again at completion. A passed command still needs visual inspection. Use `note` to record what you actually saw. The note lives in the run's `keep` file.

A missing game leaves installed-only unit cases visibly skipped. E2E requires its installation and house fixtures. Empty selections, all-skipped test runs, missing reports and failed assertions return a nonzero exit code. The optional recorded simulation comparison uses `SIMS_TRACE_BASELINE` or `SIMS_TRACE_OUT`. A trace recorded from the current change cannot establish earlier behavior.

Automatic cleanup is limited to this runner's older successful folders. It preserves failed jobs, the latest success per command, the last 24 hours, the selected comparison and folders containing `keep`. Older redundant runs can be retired when retained evidence exceeds 2 GiB or free space falls below 3 GiB. Other logs, game files, profiles and working directories stay untouched.

Run `python3 -m unittest discover -s tools/workflow` after changing the runner. These checks use temporary files and need no installation.
