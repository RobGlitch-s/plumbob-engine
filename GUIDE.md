# Player guide

[← Plumbob Engine](README.md)

- [First time on a Mac](#first-time-on-a-mac)
- [Controls](#controls)
- [Catalog search](#catalog-search)
- [Cheats](#cheats)
- [Settings](#settings)
- [Where your saves are](#where-your-saves-are)
- [Bring in a neighborhood](#bring-in-a-neighborhood)
- [Bring in a family](#bring-in-a-family)
- [If something goes wrong](#if-something-goes-wrong)

## First time on a Mac

macOS asks you to confirm an app that did not come from the App Store. You only do this once.

- **macOS 15 or later:** open **Plumbob Engine.app** and close the warning. Then go to **System Settings → Privacy & Security**, scroll down and choose **Open Anyway**.
- **macOS 14:** Control-click **Plumbob Engine.app** and choose **Open**.

## Controls

The original controls all work. These are the ones worth knowing.

### Camera and view

| Action | Keys |
| :-- | :-- |
| Move the camera | Right-click and drag |
| Zoom | Mouse wheel, or `+` / `-` |
| Rotate the view | `[` / `]` or `,` / `.` |
| Change floor | `Page Up` / `Page Down` |
| Walls up, cutaway, down | `W`, or `Home` / `End` for walls and roofs |
| Fullscreen | `Alt+Enter` |
| UI Scale | `Ctrl/Cmd +`, `Ctrl/Cmd −`, `Ctrl/Cmd 0` to reset |

### Playing

| Action | Keys |
| :-- | :-- |
| Pause | `Space` or `P` |
| Game speed | `1`, `2`, `3` |
| Next Sim | `Tab` |
| Live / Buy / Build / Camera / Options | `F1` – `F5` |
| Save | `S` |
| Edit a household Sim’s biography | Hold `Ctrl` and click their portrait in Live Mode |
| Open the cheat console | `Ctrl+Shift+C` |
| Open the log folder | `Ctrl+Shift+L` (`Cmd+Shift+L` on Mac) |

### Buying and building

| Action | Keys |
| :-- | :-- |
| Preview the lot in daylight, at sunset or at night | Click the clock or press `L` |
| Copy an object or finish | Press `E` or click the eyedropper. Hold the mouse button to preview the name and price, then release to select |
| Recolour a furnishing | Click **Recolour** in Buy Mode, choose a color and click a surface. Hold `Shift` for the whole item |
| Undo or redo in Buy and Build | `Ctrl+Z` or `Ctrl+Shift+Z` (`Command` on Mac) |
| Rotate a held object | `R` |
| Place a held object off the grid | Hold `Alt` (`Option` on Mac) |
| Sell a held object | `Delete` or `Backspace` |
| Fill a room / draw a box of walls | Hold `Shift` in Build Mode |
| Turn a selected roof | `,` / `.` |
| Remove a selected roof | `Delete` |
| Clear several roofs, or fill in a basement | Hold `Ctrl` and drag |

Doors, windows, wall-mounted items and stairs always stay on the grid. Wide fixtures on a diagonal need a continuous stretch of wall.

### Furniture finishes

Point at an item in the Buy Mode catalog. If the card shows swatches, move over them to preview the finishes and click one to buy that version. To change something already in the room, use **Recolour**. Point at the fabric or frame to preview the color before you click. Choose the eraser and click the object to restore its original finish.

## Raising a toddler

Enable **Generations** under **Mods & Custom Content** on the map. Add a toddler to a family with an adult, or let a baby grow into one. Open **Options → Play** and choose a lifespan under **Aging** when you want the family to grow older.

Select a grown-up and click the toddler to offer a bottle, change a diaper or teach them to walk. Select the toddler to ask for attention or play with a toy. Find nursery furniture under **Buy → Miscellaneous**. If a toddler goes hungry, look for a warning from Social Services and feed them before the social worker arrives.

## Catalog search

Click **Search catalog** beside the eyedropper in Buy or Build Mode. Results stay open while you place items. Clear the field with × to bring back the full catalog.

| To find | Type | Example |
| :-- | :-- | :-- |
| An item by name or category | Its name | `chair` |
| Items from an expansion | The expansion’s name, or `EP1`–`EP7` | `EP2 wallpaper` |
| The best items for a need | `energy`, `comfort`, `hunger`, `hygiene`, `bladder`, `fun` or `room` | `Hot Date energy` |
| Objects that help Sims socialize | `social` | |
| Items that help any need | `mood` | |
| Custom content | `custom`, `custom content` or `cc` | `cc chair` |
| Official bonus downloads | `maxis` | |

Need searches show the highest ratings first. Combine two needs to find items that help both. You can also search custom content by filename. Move through the results with the arrows, the mouse wheel, or `↑` and `↓` with `Enter`.

## Cheats

Press `Ctrl+Shift+C` and type `help` for the full list.

| Cheat | What it does |
| :-- | :-- |
| `rosebud`, `klapaucius`, `motherlode` | Add money |
| `edit_char` | Edit the selected Sim’s name, biography, personality and looks, at home |
| `transform_me` | Turn a Sim into an adult, child, dog or cat |
| `magic_book` | Open the Sim’s spellbook |
| `move_lots` | Rearrange lots until you leave the neighborhood map |
| `show_zones` | Outline residential and community lots on the neighborhood map |

`money`, `motives`, `sim_speed`, `all_menus`, `visitor_control`, `pet_control`, `lot_size` and `map_edit` work too.

## Settings

### Enhanced Graphics

Open **Options → Graphics → Enhanced Graphics** and turn on **Enhanced Lighting** first. That unlocks **Dynamic Shadows**, **Ambient Occlusion** and the **Day / Night Cycle**. All four start off, for the classic look. Your choices are saved with the neighborhood.

### Needs decay

Press **F5**, open **Play Options** and turn to **Needs Decay**. Select **25%**, **50%**, **75%** or **100%** of the original rate. The default is **100%**.

The setting takes effect immediately and applies to the household you play, including pets. Eating, sleeping and other activities still restore needs at their usual rates. Work and school keep their own effects.

### Language and clock

Press **F5**, open **Play Options**, and turn to **Language & Time**. Choose **Automatic** to follow your installation or select any of the 20 language slots. Restart Plumbob Engine to apply a language change. **Use 24-hour time format** changes the clock immediately in any language.

Translations come from your installed files. Russian and Hebrew are available for community translations. Plumbob Engine decodes the original text to Unicode, uses the installed Russian and Polish bitmap fonts when present, and can use system fonts for missing characters.

## Where your saves are

Plumbob Engine keeps its saves, settings and logs in its own folder, separate from the game:

| Computer | Folder |
| :-- | :-- |
| Mac | `~/Library/Application Support/PlumbobEngine` |
| Windows | `%LOCALAPPDATA%\PlumbobEngine` |
| Linux | `~/.local/share/PlumbobEngine` |

Your families and houses are in `runtime/profiles`, and backups are in `Saves/backups` inside each profile.

## Bring in a neighborhood

Drag any of these into the Plumbob Engine window:

- a complete **UserData** folder
- a **.nhood** project (version 1) from [Neighbourhood Creator](https://github.com/SimReMods/NeighbourhoodCreator) by SimReMods
- a ZIP containing either

Each drop creates a separate save. Choose **Play** on the neighborhood screen to enter it. If you drop a town while playing a lot, open **Choose Neighborhood** when you return to the map.

Project maps use the terrain, roads, lot sizes and zoning saved by the creator. Some scenery from external model libraries is approximated when the models are missing.

### From the Legacy Collection

When you first open a neighborhood, Plumbob Engine looks for a matching save in `Saved Games/Electronic Arts/The Sims 25` under your Windows or Steam Proton user folder. It copies the town into your profile and leaves existing Plumbob Engine neighborhoods alone.

To bring in a later save, drag its complete `UserData` or `UserData2` folder into the window.

## Bring in a family

1. Put a **copy** of the exported `.FAM` file in `runtime/profiles/player/UserData/Import` inside the Plumbob Engine folder. Create the `Import` folder if needed.
2. Open the neighborhood you want them in.
3. Choose **Import Family**.

This brings in one household and its house. For a house saved only as `HouseXX.iff`, bring in the whole neighborhood so the game can find its Sims.

## If something goes wrong

1. Press `Ctrl+Shift+L` (`Cmd+Shift+L` on Mac). This works at any time, even on the loading screen, and opens the folder with `latest.log`.
2. [Report the problem](https://github.com/testinglol/plumbob-engine/issues) and attach `latest.log`.

### The game won’t start on Windows

- **Restart it once.** Plumbob Engine tries Direct3D 12, Vulkan, then Direct3D 11, and remembers the one that works.
- **Pick a graphics driver yourself.** Run `SimsSDL.exe --gpu-driver direct3d11`. You can also use `vulkan` or `direct3d12`. Choosing one turns off the automatic fallback.
- **Rule out sound.** Run `SimsSDL.exe --no-audio`.

Direct3D 11 needs a graphics card with feature level 11_0 or higher. Windows 8.1 has not been tested and is outside Microsoft’s .NET 9 support.
