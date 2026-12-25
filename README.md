# Plumbob Engine

![Plumbob Engine — Summer, Autumn, and Winter](.github/assets/seasons-banner.jpg)

**Play *The Sims 1* natively on modern Macs, Windows, and Linux — with seasons, real lighting, taller houses, and safer saves.**

Plumbob Engine is a new engine for *The Sims 1*. It reads the game you already own and runs it as a normal app on Mac, Windows, and Linux. It keeps the original art, sounds, interface, and Sim behavior, and adds new features on top. Every addition can be switched off if you want the classic experience.

> **Disclaimer**: Plumbob Engine is an independent engine reimplementation and is not affiliated with, endorsed by, or sponsored by Electronic Arts Inc. or Maxis. All trademarks belong to their respective owners.

## Get Started

You need your own copy of *The Sims 1* (for example *Complete Collection* or *Legacy Collection*). Plumbob Engine includes no game files, and it never changes the files in your game folder.

1. Download the latest version for your computer from the [Releases page](https://github.com/testinglol/plumbob-engine/releases/latest):

   | Computer | Download | How to open |
   | --- | --- | --- |
   | Mac (Apple Silicon, macOS 14 or later) | `Plumbob-Engine-macOS-arm64.zip` | Unzip, then open **Plumbob Engine.app**. The first time, Control-click the app and choose **Open**. |
   | Windows (64-bit) | `Plumbob-Engine-Windows-x64.zip` | Unzip, then run **SimsSDL.exe**. |
   | Linux (64-bit) | `Plumbob-Engine-Linux-x64.zip` | Unzip, then run `./SimsSDL`. |

2. On first launch, choose the folder where *The Sims 1* is installed (the folder that has `GameData` and `UIGraphics` in it).
3. Play. Your neighborhoods from the installed game are copied into Plumbob Engine's own save folder, so your original saves stay as they were.

Nothing else to install. Updates are built in: the game tells you when a new version is out and can update itself.

## What's New

### Made for today's computers

- Native app for Apple Silicon Macs, 64-bit Windows, and Linux.
- Any window size. Resize freely, or press **Alt+Enter** for borderless fullscreen.
- Made for high-resolution screens: automatic **UI Scale** (adjust with **Ctrl/Cmd +** and **Ctrl/Cmd −**), sharp high-resolution text in menus, tooltips, and pie menus, and crisp redrawn buttons and icons.
- Neighborhood backdrops fill wide and 4K screens.

### Enhanced Graphics

The pack is enabled by default, with all four effects off. In **Options → Graphics → Enhanced Graphics**, turn on **Enhanced Lighting** to unlock the other three options.

- Real sunlight and moonlight that move across the sky through the day, with warm sunrises and sunsets and dark, starry nights.
- Real-time shadows from walls, roofs, trees, furniture, Sims, and even cars that pull up to the house.
- Soft shading in room corners and under furniture.

### Seasons (on by default)

- Spring, Summer, Autumn, and Winter, each lasting 3, 7, or 14 Sim days — your choice.
- Weather: clouds, rain and puddles, and snow that builds up on the ground and roofs, with footprints left behind by Sims.
- Leaves change color and fall in autumn; trees and bushes go bare in winter.
- A weather forecast in the Live Mode panel.
- Pick a **Mild**, **Temperate**, or **Harsh** climate for each neighborhood.

### Build bigger

- Place doors, windows and wall decorations on diagonal walls. Wide fixtures need a continuous stretch of wall.
- Press **E** to match furniture or finishes, or click the magnifying glass in Buy or Build Mode to search both catalogs.

- Houses up to **16 floors** tall. New floors unlock as you build, and stairs work between all of them.
- A story picker in the control panel that still shows the classic 2-story buttons when you only have 2 floors.

### A world around your lot

- Streets, sidewalks, hills, and trees continue past the edge of the lot, matched to your neighborhood.
- Neighboring houses appear around your lot. Turn them off or change their detail in **Options → Graphics**.
- Cars, the school bus, carpools, and people pass by on the street.
- Visit another family: click your own Sim at home and choose **Visit...**, or call the bus to Old Town from the phone.

### Neighborhoods and saving

- **Choose Neighborhood**: a new button on the neighborhood screen lets you switch between all 8 built-in neighborhoods and your own towns, with previews of each one and its families.
- Drag a **.nhood** file (version 1 Old Town project), a complete **UserData** folder, or a ZIP containing either into the Plumbob Engine window. Each drop creates a separate save. On the neighborhood screen, choose **Play** to enter it. If you drop a town while playing a lot, open **Choose Neighborhood** when you return to the map.
- Project maps use the terrain, roads, lot sizes and zoning saved by the creator. Some scenery from external model libraries is approximated when the models are missing.
- Choose **Manage** to create, rename, copy, reset (with or without Sims) or delete a neighborhood.
- Automatic backups before any reset, plus rolling save backups.
- Crash-safe saving: a crash or power cut during a save will not damage your neighborhood.
- Fast saves, under a second on most lots.
- Leaving without saving undoes everything that happened, including trips Downtown, on Vacation, or to Studio Town.
- Neighborhoods and houses with damaged data still open, keeping everything that can be read.
- Lot pictures on the neighborhood map are drawn fresh from the actual houses.

### Mods and custom content

- A **Mods** menu in the game to turn add-on packs on and off.
- Custom content in `Downloads` loads faster, and skins, wallpapers, and floors inside subfolders are found automatically.
- Optional **CC Folder Browser** pack: a Buy Mode tab that groups your custom content by the folder it came from.

## Controls

The original controls all work. In addition:

| Action | Keys |
| --- | --- |
| Move the camera | Right-click and drag |
| Zoom | Mouse wheel, or `+` / `-` |
| Rotate the view | `[` / `]` or `,` / `.` |
| Pause / game speed | `Space` or `P` / `1`, `2`, `3` |
| Next Sim | `Tab` |
| Change floor | `Page Up` / `Page Down` |
| Walls up, cutaway, down | `W`, or `Home` / `End` for walls and roofs |
| Live / Buy / Build / Camera / Options | `F1` – `F5` |
| Save | `S` |
| Preview the lot in daylight, at sunset or at night | Click the clock or press `L` in Buy or Build mode |
| Copy an object or finish in Buy or Build | Press `E` or click the eyedropper. Hold the mouse button to preview the name and price, then release to select. |
| Search the Buy and Build catalogs | Click **Search catalog** beside the eyedropper. Combine a name, category, expansion (`EP1`–`EP7`) or need. Try `Hot Date energy` or `EP2 wallpaper`. Click a thumbnail or use ↑ and ↓ with `Enter`. Browse with the arrows or mouse wheel. Results stay visible while you place items. Clear the field with × to restore the catalog. |
| Find custom content | Type `custom`, `custom content` or `cc` to browse player-made items available on this lot. Search by catalog name or filename, or combine filters like `cc chair` and `custom wallpaper`. Type `maxis` to browse official bonus downloads separately. |
| Find items by need | Search for `energy`, `comfort`, `hunger`, `hygiene`, `bladder`, `fun` or `room` to see the highest ratings first. Combine needs to require both. `social` finds objects with interactions that advertise a Social benefit. `mood` finds items that help any of these needs. |
| Edit a household Sim’s biography | Hold `Ctrl` and click their portrait in Live Mode. |
| Rotate a held object | `R` |
| Place a held object off the grid | Hold `Alt` (`Option` on Mac) |
| Sell a held object | `Delete` or `Backspace` |
| Fill a room / draw a box of walls | Hold `Shift` in Build mode |
| Fullscreen | `Alt+Enter` |
| UI Scale | `Ctrl/Cmd +`, `Ctrl/Cmd −`, `Ctrl/Cmd 0` to reset |
| Open the log folder | `Ctrl+Shift+L` (`Cmd+Shift+L` on Mac) |

The classic cheats (such as `rosebud`, `klapaucius`, and `motherlode`) are available too. Press `Ctrl+Shift+C` and type `help` for the full list. Enter `edit_char` with a Sim selected at home to change their name, biography, personality and looks.

## Needs decay

Press **F5**, open **Play Options** and turn to **Needs Decay**. Select **25%**, **50%**, **75%** or **100%** of the original rate. The default is **100%**.

The setting takes effect immediately and applies to the household you play, including pets. Eating, sleeping and other activities still restore needs at their usual rates. Work and school keep their own effects.

## Language and clock

Press **F5**, open **Play Options**, and turn to **Language & Time**. Choose **Automatic** to follow your installation or select any of the 20 language slots. Restart Plumbob Engine to apply a language change. **Use 24-hour time format** changes the clock immediately in any language.

Translations come from your installed files. Russian and Hebrew are available for community translations. Plumbob Engine decodes the original text to Unicode, uses the installed Russian and Polish bitmap fonts when present, and can use system fonts for missing characters.

## Where Your Saves Are

Plumbob Engine keeps its saves, settings, and logs in its own folder, separate from the game:

- **Mac:** `~/Library/Application Support/PlumbobEngine`
- **Windows:** `%LOCALAPPDATA%\PlumbobEngine`
- **Linux:** `~/.local/share/PlumbobEngine`

Your families and houses are in `runtime/profiles`, and backups are in `Saves/backups` inside each profile.

When you first open a neighborhood with Legacy Collection, Plumbob Engine looks for a matching save in `Saved Games/Electronic Arts/The Sims 25` under your Windows or Steam Proton user folder. It copies the town into your profile and leaves existing Plumbob Engine neighborhoods alone. To bring in a later save, drag its complete `UserData` or `UserData2` folder into the window to create a separate neighborhood.

To import a single household and its house, put a **copy** of the exported `.FAM` file in `runtime/profiles/player/UserData/Import` inside the Plumbob Engine folder. Create the Import folder if needed. Open the destination neighborhood and choose **Import Family**. For a house saved only as `HouseXX.iff`, bring over the whole neighborhood so the game can find its Sims.

## If Something Goes Wrong

1. Press **Ctrl+Shift+L** (**Cmd+Shift+L** on Mac). This works at any time, even on the loading screen, and opens the folder with `latest.log`.
2. Attach `latest.log` when you [report a problem](https://github.com/testinglol/plumbob-engine/issues).

On Windows, these can help if the game will not start:

- Plumbob Engine tries Direct3D 12, Vulkan, then Direct3D 11 and remembers a working fallback. If the graphics driver fails while presenting a frame, restart Plumbob Engine to try another driver automatically. An explicit driver choice disables automatic fallback. Use `SimsSDL.exe --gpu-driver direct3d11` to select Direct3D 11 explicitly. The other choices are `vulkan` and `direct3d12`.
- Direct3D 11 requires a GPU with feature level 11_0 or higher. Windows 8.1 remains unverified and is outside Microsoft's .NET 9 support.
- `SimsSDL.exe --no-audio` starts without sound, to rule out audio problems.

---

## For Developers

On macOS, start with `./tools/dev status`. The [development workflow](tools/workflow/README.md) covers focused builds, side-by-side reviews, testing and signed verification.

Use the [Plumbob Engine UI guide](native/SimsPluginApi/PlumbobUI.md) to build classic windows in C# or JSON. The [Savings Goal example](native/Examples/SavingsGoal) shows both in one pack.

Plumbob Engine uses C# (.NET 9) and SDL3. SDL GPU provides Metal on macOS, Direct3D 12 and Vulkan on Windows, and Vulkan on Linux. A Windows C++ renderer implements the same rendering operations on Direct3D 11.

The Windows package build needs CMake, Visual Studio with Desktop development with C++, and the Windows SDK with DXC. `tools/build_windows_sdl.ps1` prepares SDL 3.4.22 with [a fix for a Direct3D 12 crash](native/SDL3/d3d12-descriptor-heaps.patch). Point `-SdlDir` at its output. Packaging compiles the core and pack shaders to both DXBC and DXIL before sealing each pack.

Requirements: the .NET 9 SDK and SDL3 (`brew install sdl3` on macOS; `SDL3_DIR` / `-SdlDir` on Windows; `SDL3_DIR` or `SDL3_LIB` on Linux).

```sh
# Refresh the development client and run a focused check
./tools/dev test PlumbobUiTests
./tools/dev play catalog-search

# Build the signed macOS app, check installed content and play selected flows
./tools/dev verify
SIMS_GAME_DIR="/path/to/The Sims 1" ./tools/play_sdl.command

# Package release archives into dist/
./tools/package_release.command <version>
pwsh -File tools/build_windows_sdl.ps1 -OutDir C:\path\to\SDL3
pwsh -File tools/package_windows.ps1 -Version <version> -SdlDir C:\path\to\SDL3
./tools/package_linux.sh <version>

# Run unit and client tests on any supported platform
dotnet test native/SimsEngine.Tests/SimsEngine.Tests.csproj -c Release -p:EnableWindowsTargeting=true --filter "FullyQualifiedName!~E2E" --nologo
```

| Folder | Contents |
| --- | --- |
| `native/SimsEngine` | SimAntics VM, routing, file formats, lot state |
| `native/SimsSimulation` | Lot host, scene exporter, catalog and neighborhood services |
| `native/SimsSDL` | SDL3 client, GPU renderer, interface, audio, shaders |
| `native/SimsPluginApi` | Plugin SDK for packs |
| `native/Plugins` | Bundled plugin packs |
| `native/SimsEngine.Tests` | xUnit tests |
| `tools/` | Build, shader, and packaging scripts |

## License and credit

Plumbob Engine is created by [testinglol](https://github.com/testinglol) with [contributors](https://github.com/testinglol/plumbob-engine/graphs/contributors). It is free software under the [GNU General Public License v3](LICENSE) with the [additional terms in NOTICE.md](NOTICE.md).

- If you share a modified version, publish its source under the same license, keep the credit and say that it is based on Plumbob Engine.
- Packs built only on the [plugin SDK](native/SimsPluginApi) can use any license. The SDK and [examples](native/Examples) are under the MIT License.
- Version 0.9.23 and earlier were released under the MIT License.

Making a video or writing about it? Please name Plumbob Engine and link to https://github.com/testinglol/plumbob-engine.
