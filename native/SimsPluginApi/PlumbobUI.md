# Plumbob Engine UI

Build Live Mode controls, custom windows and game dialogs in C# or JSON. Place each element yourself or let rows, columns and grids handle spacing. Both approaches use the game’s UI scale. [0catt’s Sims2UIFramework](https://github.com/0catt/Sims2UIFramework) inspired the approach to composing windows. The implementation uses the Plumbob Engine plugin API and renderer.

## Preview controls in UI Studio

On macOS, run [ui_studio.command](../../tools/ui_studio.command) or `./tools/dev studio ui`. Both refresh the development build and open a local browser preview using the installation under `runtime/game`. Set `SIMS_GAME_DIR` to choose another installation. Restart the preview after editing engine code or the embedded studio. A preview closes after 15 minutes without a request.

The executable also accepts `--ui-studio --game "<installation>"`. Open the loopback address printed in the terminal. Stop the local server with Ctrl+C. The studio reads game resources locally and runs without a household, save or mod assembly.

Use **Category** to narrow the **Layout** list. **Game screens** contains menus and creation screens. **Gameplay** contains Live Mode, Buy Mode, Build Mode, Options and Camera. **Layouts** has blank windows, free placement, grids, form controls and button sizes. **Dialogs**, **Books**, **HUD**, **Sim controls**, **Families** and **Mod examples** group smaller examples. The address follows the selected layout and can be bookmarked for the current Studio session.

To start from scratch, choose **Layouts** and **Blank window**. Choose an element type, click **Add element**, then drag it into place. [Free placement](#place-individual-elements) explains how to position controls in C# and JSON.

1. Try **Savings tracker**, **Shortcut bar** or **Needs monitor**. Choose **Dock in panel** to see how the controls look against the Live Mode panel. For a dialog, start with **Custom choices**. The **Dialog** tab lets you change the type, title, message, picture, captions and action IDs. Use **+ Add button** or the × beside a button to change the number of choices. Choose **Window JSON** for custom panels or dialogs that read strings from installed objects. Use **Open JSON** to load an existing definition. To preview a C# window, export its declaration with `File.WriteAllText("window.json", window.ToJson())`.
2. Edit **Window JSON** or supply string bindings in **Values**. The preview updates as soon as the JSON is valid. Click a checkbox to toggle its binding. Hover over a button to see its active color. **Bounds** shows control positions in logical points.
3. Choose **Game bitmaps** at 1× to inspect the installed button artwork and fonts. Choose **Pin reference**, switch to **Sharp**, then use **Split view** or **Difference**. **Load PNG** accepts a local screenshot. Crop it to the window boundary first. Different sizes are centered without resizing.
4. **Save JSON** downloads the window declaration. Values are temporary preview data. **Export PNG** saves the current render at the selected scale without guides.

The studio uses the engine's layout, textures and draw commands. A software compositor produces the PNG, so sampling at fractional scales can differ from the GPU. Use the in-game check below for final comparisons. The studio does not execute C# source or callbacks. Live Sim portraits require a running household.

## Write a choice and open another dialog

Use **Save JSON** to save a single definition under `panels/` in your pack. Add its relative path to the `panels` array of `pack.json`. Set the menu entry to call `context.ShowPanel("outing")`. The plugin handles gameplay changes. Clicking a button in the studio only inspects the action.

```json
{
  "schemaVersion": 1,
  "id": "outing",
  "title": "A Day Out",
  "choice": {
    "message": "Where would you like to go this afternoon?",
    "buttons": [
      { "action": "park", "text": "The park" },
      { "action": "shops", "text": "Shopping" },
      { "action": "cancel" }
    ]
  }
}
```

Here is the same question defined in C# with a follow-up message. Register the question once. If you load `outing` from JSON, omit its C# declaration.

```csharp
public IEnumerable<PluginWindow> Windows =>
[
    Choice("outing", "A Day Out", "Where would you like to go this afternoon?",
        Answer("park", "The park"), Answer("shops", "Shopping"), new("cancel")),
    Notice("plan", "A Day Out", "Your outing is planned.", messageBinding: "summary")
];

public void OnPanelAction(string panelId, string action)
{
    if (panelId != "outing" || action is not ("park" or "shops")) return;
    context.SetPanelValue("plan", "summary",
        action == "park" ? "Pack a picnic for the park." : "Take your shopping list.");
    context.ShowPanel("plan");
}
```

- A choice has one to three buttons. Each action ID must be unique within the dialog. Enter selects the first button. Escape sends `cancel` even if there is no visible Cancel button. Omitting the caption on a `cancel` action uses the installed translation.
- Set `binding` on a button to replace its caption at opening time. Use `messageBinding` inside `choice` for the question and `titleBinding` on the window for the title. The callback always receives the action ID.
- For a portrait, set `"portraitBinding": "speaker"` on the window. Before opening it, call `context.SetPanelPortrait("outing", "speaker", target.Guid)` with a Sim as the menu target. The studio shows the installed unknown face. Alternatively, set `illustration` to an installed bitmap path under `UIGraphics/`, or use an object's `resource.bitmap`. Use one picture source and keep the bitmap within 512 × 512 pixels.
- To combine custom writing and installed art, use `"resource": {"expansion":5,"file":"NeighborhoodPhonePlugin.iff","message":0,"bitmap":5000}` with your own message. For installed captions, `stringIndex` selects a one-based entry from STR# 301. The [genie](../Examples/Confirmation/pack/panels/wish.json), [pet adoption](../Examples/Confirmation/pack/panels/adopt.json) and [shuttle](../Examples/Confirmation/pack/panels/ride.json) samples use the player's installation.
- Call `ShowPanel` from `OnPanelAction` or `OnPanelInput` to open a follow-up. The [Garden Club example](../Examples/Confirmation/ConfirmationDemo.cs) asks a question with a Sim portrait, collects a name, and shows it in the final message. Find it under **More Dialogs → Garden Club** in the sample pack.

## Match an existing confirmation dialog

Use the native confirmation template for a question with Yes and No buttons and an optional Cancel button. The same layout, text renderer, button states and frame used by the in-game Save prompt handle these dialogs. The game supplies the button labels in the installed language. Supply the title and question in the language of your mod.

```csharp
public IEnumerable<PluginWindow> Windows =>
[
    Confirmation("replace", "Replace item", "Replace the selected item?", includeCancel: true)
];
```

The same template works as a JSON panel file.

```json
{
  "schemaVersion": 1,
  "id": "replace",
  "title": "Replace item",
  "confirmation": {
    "message": "Replace the selected item?",
    "includeCancel": true
  }
}
```

Register one version and call `context.ShowPanel("replace")` from `OnMenuEntry`. The plugin receives `OnPanelAction("replace", action)` with `yes`, `no` or `cancel`. The dialog closes automatically. Only perform the requested change on `yes`. To supply live text, set `titleBinding` on the window or `messageBinding` inside `confirmation` and publish values before opening it. The game centers and sizes the dialog. Omit coordinates, width and layout controls.

## Ask for text or show a message

Use `TextEntry` for one editable line with OK. Set `includeCancel` to true for an optional Cancel button. Use `Notice` for an OK-only message. Both use the built-in dialog renderer, including keyboard handling, wrapping, localized button labels and UI scaling.

```csharp
public IEnumerable<PluginWindow> Windows =>
[
    TextEntry("rename", "Rename Album", "Enter an album name:", "Family Photos", textBinding: "current", includeCancel: true),
    Notice("help", "Photo Album", "Choose a photo to edit its caption.")
];
```

For JSON, put each dialog in its own file and add its path to the pack's `panels` array.

```json
{
  "schemaVersion": 1,
  "id": "rename",
  "title": "Rename Album",
  "textEntry": {
    "message": "Enter an album name:",
    "initialText": "Family Photos",
    "textBinding": "current",
    "includeCancel": true
  }
}
```

```json
{
  "schemaVersion": 1,
  "id": "help",
  "title": "Photo Album",
  "notice": { "message": "Choose a photo to edit its caption." }
}
```

Call `context.ShowPanel("rename")` or `context.ShowPanel("help")` in the menu handler. For a live initial value, call `context.SetPanelValue("rename", "current", name)` first. The field accepts one line of up to 64 UTF-16 code units. A bound empty string clears the field. Missing bindings fall back to the declared text. Both templates support `titleBinding` and `messageBinding`.

| Player input | Plugin callback |
| --- | --- |
| Submit text with OK or Enter | `IPluginPanelInput.OnPanelInput("rename", "submit", value)` |
| Cancel text entry or press Escape when Cancel is available | `ISimsPlugin.OnPanelAction("rename", "cancel")` |
| Dismiss the notice | `ISimsPlugin.OnPanelAction("help", "ok")` |

Implement `IPluginPanelInput` on the plugin to receive submitted text. Validate and save the value there. Cancel discards the draft.

### Edit a biography or another multiline note

Choose **Edit Biography** in UI Studio. The titleless editor uses the same writing area and buttons as Ctrl-clicking a household portrait in Live Mode. A mod receives the draft and controls where to store it.

```csharp
public IEnumerable<PluginWindow> Windows => [Biography("story", textBinding: "bio")];
```

```json
{
  "schemaVersion": 1,
  "id": "story",
  "biography": { "initialText": "A new beginning.\n", "textBinding": "bio" }
}
```

Set the starting value with `context.SetPanelValue("story", "bio", text)` before calling `context.ShowPanel("story")`. If the binding is absent, the editor uses `initialText`. A bound empty string opens a blank page.

Enter adds a line. OK delivers `IPluginPanelInput.OnPanelInput("story", "submit", value)`. Cancel and Escape send `ISimsPlugin.OnPanelAction("story", "cancel")`. Use `PluginBiography.ValidText` to check drafts. Plumbob Engine allows up to 2,048 UTF-8 bytes, including line feeds. Other control characters are rejected.

### Use text and illustrations from an installed object

For the Unleashed pet adoption prompt and Old Town Shuttle notice, the mod can reference the player's installation directly.

```csharp
public IEnumerable<PluginWindow> Windows =>
[
    TextEntry("pet", new PluginDialogResource(5, "DisplayFloorPetPen.iff", 3)),
    Notice("shuttle", new PluginDialogResource(5, "NeighborhoodPhonePlugin.iff", 3, 4, 5000))
];
```

`Expansion` selects the base game (0) or an expansion (1–7). `File` names an IFF in its object archive. Message and title numbers are one-based positions in STR# 301. A title number of zero leaves the title out. The optional bitmap is the object's BMP_ chunk ID. The engine reads the selected language and image when the dialog opens. Choose static lines for these templates. Use plugin bindings for text that depends on a Sim or the lot. The [pet prompt](../Examples/Confirmation/pack/panels/name.json) and [shuttle notice](../Examples/Confirmation/pack/panels/help.json) show the JSON equivalents.

## Repeat the visual check

The [dialog examples](../Examples/Confirmation) reproduce Save, pet naming, pet adoption, genie wishes and both Old Town Shuttle dialogs in C# and JSON. The same pack adds **Pet Guide → From Code** and **Pet Guide → From JSON** to a household Sim. Use **Show details** to expand the message, tick the checkbox, then choose **Hide details**. The test compares all four states in both versions and checks that the window returns to its original size. The sample records the last seven dialog answers under **Dialog Examples → Responses**. The check builds and trusts the example in a temporary profile. Review the example before running it.

On macOS, with an English Complete Collection installation, the .NET 9 SDK, Python 3 and Pillow, run from the repository root.

```sh
./tools/build_native_app.command
python3 native/Examples/Confirmation/verify.py
```

The check calls the Old Town Shuttle and declines the ride. To reproduce the pet prompt without adopting a pet it uses `objectdialog 5 DisplayFloorPetPen.iff 4113 7`. This script command runs the installed behavior's dialog instruction in an isolated simulation. The reference comes from the game's original dialog primitive. The example uses the plugin template and installed STR# entry. The genie and pet-choice references run the same isolated dialog instruction from their respective objects. They use static text without a live stack object. The album example tests cancellation through **Dialog Examples → Responses → Name Album**.

The script uses `SIMS_GAME_DIR` or `runtime/game`. It compares each example with the matching Plumbob Engine dialog at the same effective UI scale. It checks button centers, window bounds, every RGB pixel in normal and hover states, the edited text field, and all 17 responses. Screenshots and logs stay under `logs/confirmation`. To check a single UI scale, pass it as an argument, for example `python3 native/Examples/Confirmation/verify.py 2.3`.

## Try a complete pack

[Savings Goal](../Examples/SavingsGoal/SavingsGoal.cs) opens a C# form and a [JSON progress window](../Examples/SavingsGoal/pack/panels/progress.json). The plugin reads household funds and stores the goal in its own values. It never spends money.

From the repository root, build a separate copy of the pack. These commands use the .NET 9 SDK and a POSIX shell.

```sh
dotnet build native/SimsSDL/SimsSDL.csproj -c Release
app=native/SimsSDL/bin/Release/net9.0/SimsSDL.dll
demo=$(mktemp -d)
mkdir -p "$demo/packs/savings/files"
cp -R native/Examples/SavingsGoal/pack/. "$demo/packs/savings/"
dotnet "$app" --build-pack "$demo/packs/savings" --pack-source native/Examples/SavingsGoal
```

Set `SIMS_GAME_DIR` to your installation. Review the sample source before trusting it. Use a separate data folder to keep this example out of your normal save.

```sh
dotnet "$app" --game "$SIMS_GAME_DIR" --data-root "$demo/data" --packs "$demo/packs" --trust-plugin example.savings
dotnet "$app" --game "$SIMS_GAME_DIR" --data-root "$demo/data" --packs "$demo/packs"
```

On an occupied lot, click a household Sim and choose **Savings → Set Goal**. Enter a name, press Enter, move the slider and check **Show household funds**. Close the window and choose **Savings → Check Progress** to see how much remains.

## Add controls to Live Mode

Click a household Sim and choose **Savings → Show Shortcuts**. The [JSON toolbar](../Examples/SavingsGoal/pack/panels/tools.json) has three icons. Use the gift to pin the [C# tracker](../Examples/SavingsGoal/SavingsGoal.cs), the house to edit the goal, and the career icon to view progress. **Show funds** changes the tracker’s readout. Use the X to dismiss either strip. To run the scripted check against the built macOS app, use `python3 native/Examples/SavingsGoal/verify.py`.

Declare a HUD in `IPluginWindows.Windows`. This example displays two values supplied by the plugin.

```csharp
Hud("needs", "Needs", 192,
    Row(Icon("mood", "View needs", "UIGraphics/CPanel/Buttons/Mood.bmp", 32, 39),
        Column(Row(Label("food", "Hunger"), Need("hunger")),
               Row(Label("rest", "Energy"), Need("energy")))))
```

From a menu, client command or panel callback, set the initial values and open the strip.

```csharp
context.SetPanelValue("needs", "hunger", "64");
context.SetPanelValue("needs", "energy", "-55");
context.ShowPanel("needs");
```

Use `SetPanelValue` again when a value changes. The example numbers are preview data. To follow a household Sim, read `context.Simulation.GetMotive(simId, 7)` for Hunger and motive 5 for Energy. The icon sends `OnPanelAction("needs", "mood")`. Checkboxes send `"true"` or `"false"` through `IPluginPanelInput.OnPanelInput`. Update the checkbox binding to reflect the accepted value.

- In JSON use `"hud": true`, `"padding": 5`, `"gap": 3` and a `layout` array. The C# helper supplies these defaults. Choose a width of 140–400 logical pixels. Height follows the content up to 180 pixels. The title names the close action. Reserve the ID `close` for the engine.
- Plumbob Engine docks strips in unused space to the right of the classic 800-pixel interface when Needs is open. They float above the panel when space is tight. Strips stack newest first. Opening the same ID again brings it to the front. Strips that cannot fit stay hidden until space becomes available.
- The lot remains playable. The strips hide with the minimized panel, in other modes and during dialogs. They clear on lot changes. Use a button or icon to open a regular window for text fields and sliders.
- The HUD uses the Needs label font, Variable Sans 08. The installed `CloseBox.bmp` has four 12 × 11 frames. The original Windows Tile Info layout at `0x00535ae4` insets it by 5 pixels from the top and right. Picture-in-picture uses 4 at `0x00525256`. The two placements stay separate. Docking and stacking are Plumbob Engine additions.

## Define a window

For C#, implement `IPluginWindows` on your `ISimsPlugin`. Import `SimsNative.Plugins` and add a static import of `SimsNative.Plugins.PlumbobUI`. The host reads `Windows` before `Initialize`. Use stable definitions and supply live values when opening the window.

```csharp
public IEnumerable<PluginWindow> Windows =>
[
    Window("plan", "Family Plans", 300,
        Label("prompt", "What are we saving for?"),
        Input("name", "A new sofa"),
        Row(Checkbox("funds", "Show funds"),
            Button("reset", "Reset") with { Width = 100 }))
];
```

For JSON, add a file such as `panels/plan.json` to the pack and list its relative path in the `panels` array of `pack.json`. This example produces the same layout. Choose one definition per window ID.

```json
{
  "schemaVersion": 1,
  "id": "plan",
  "title": "Family Plans",
  "width": 300,
  "layout": [
    { "kind": "label", "id": "prompt", "text": "What are we saving for?" },
    { "kind": "input", "id": "name", "text": "A new sofa" },
    { "kind": "row", "children": [
      { "kind": "checkbox", "id": "funds", "text": "Show funds" },
      { "kind": "button", "id": "reset", "text": "Reset", "width": 100 }
    ] }
  ]
}
```

Use `window.ToJson()` for an editable layout that adjusts to the installed fonts and live text. The C# plugin host does this automatically. Use `window.ToPanelJson()` to export fixed coordinates in the older `frame` and `elements` format. The fixed export uses the declared or default heights and has no access to the game fonts. Use one layout format per file.

## Place individual elements

In UI Studio, open **Free placement** or choose **Arrange** on a custom window or HUD. Select an element on the canvas or by ID. Drag it or enter X and Y. Press Escape during a drag to cancel. Choose **Preview** to try the controls, then **Save JSON** to keep your layout.

Opening Arrange leaves your source intact. The first edit converts groups to individual elements at their measured positions, preserving their IDs, bindings and actions. **Undo** can restore the grouped source. For a group that should still resize with its contents, position the group in C# or **Window JSON** instead.

```csharp
Window("goal", "Household Budget", 320,
    Well("tray").At(0, 0, 288, 70),
    Label("name", "A new sofa").At(16, 10, 256),
    Meter("progress").At(16, 36, 256),
    Button("edit", "Edit Goal").At(166, 80, 122))
```

The same button in a JSON `layout` array looks like this.

```json
{ "kind": "button", "id": "edit", "text": "Edit Goal", "x": 166, "y": 80, "width": 122 }
```

- Coordinates start at the upper left of the content area, inside the padding and below the window title. Use nonnegative whole numbers in logical pixels. The game applies the UI scale once.
- Width and height are optional for most controls. A flexible control fills the space to the right when its width is omitted. Leave height automatic for wrapping text. Fixed-size controls such as arrows keep their original dimensions.
- Set `ContentHeight` in C# or `contentHeight` in JSON to reserve space, including for a blank window with `layout: []`. The window grows to fit the lowest element.
- Positioned elements leave the automatic stack unchanged. Use `.At(...)` on a row or grid to move the group. Inside a column or a well with children, positions are relative to that container’s content area.
- An empty well with a width and height draws a recessed background. When controls overlap, the last interactive control at the pointer gets the click. Use **Bring to front** to change the order. Wells stay behind the controls.

## Use a gameplay panel

In **Gameplay**, choose a mode and select **Arrange**. The canvas is 800 × 183 logical pixels. Select a control by ID to move it, including small controls like the speed buttons. The top left of the canvas is (0, 0). The lower strip starts at y = 83. Studio keeps the canvas size fixed so each mode lines up with its background.

The game and Studio share the panel artwork, control positions and button states. The game places the panel at the bottom of the viewport and adjusts the catalog to the available space. Studio shows a single state of each mode with sample values and empty catalog slots. Its Options example shows sound controls. The game supplies household data, catalog thumbnails, additional pages and input actions during play.

Choose **Preview** to check hover and pressed states. For a bound icon, set its value to `"selected"`, `"disabled"` or `"enabled"`. Labels support `labelStyle.tone` values of `"lcd"` for the green readout and `"bright"` for white text. Leave the tone unset for the standard caption color.

A mod can start with an empty panel or edit one of the Studio examples. The host supplies the background and a close button. The mod supplies the controls, bindings and actions. Saving JSON creates an independent panel and leaves the built-in controls unchanged.

```csharp
var tools = GameplayPanel("mytools", "Building tools", "build",
    Image("bar", "plumbob:toolbar", 256, 40).At(510, 45),
    Icon("sample", "Sample material", "plumbob:eyedropper", 24, 24).At(536, 53),
    SearchField("search", "Search catalog").At(566, 52, 168, 26));
```

In JSON, set `plain` to true, `width` to 800, `contentHeight` to 183 and `padding` to 0. Set `panelMode` to `"live"`, `"buy"`, `"build"`, `"options"` or `"camera"`. Use `plumbob:eyedropper` and `plumbob:foundation` as icon resources and `plumbob:toolbar` as an image. Other artwork comes from the player's installation.

Choose **Search** or **Eyedropper** in the Arrange palette to place either control separately. For a search field in JSON, use `"kind": "input"` with `"resource": "plumbob:search"` and allow at least 64 × 18 logical pixels. The field includes a magnifier and a clear button while editing. As with other text inputs, Enter commits the value and Escape cancels. Your mod handles filtering through `OnPanelInput` and the eyedropper action through `OnPanelAction`. In the built-in Buy and Build panels, Plumbob Engine searches as you type and samples from the lot.

## Place your own heading and actions

Choose **Game screens** and open **Help**, **Sound Options**, **Choose a Sim**, **Outfit picker**, **Pet picker**, **Budget report** or **Credits**. Choose **Arrange** to move their controls. These examples share the game's layout measurements. The game supplies its own artwork, live values, 3D previews and scrolling credits. Studio substitutes sample content and the standard panel controls. Selecting a Help topic or moving a sound slider in Studio changes only the preview.

Use `Panel` to place elements from the top left of a popup. The host draws the background and an X in the upper right. Leave room for it. You supply the title label and action buttons. The title argument names the panel for the host. Plain panels have zero padding, a minimum width of 140 and a minimum height of 32. The height grows to fit your controls, up to 600 logical pixels.

```csharp
Panel("options", "Options", 320, 140,
    Label("heading", "Options", 12, "center").At(24, 8, 272, 24),
    Slider("volume", 0, 10).At(50, 50, 220, 18),
    Button("done", "Done", ButtonSize.Standard).At(110, 93))
```

```json
{
  "schemaVersion": 1, "id": "options", "title": "Options",
  "plain": true, "width": 320, "contentHeight": 140, "padding": 0,
  "layout": [
    { "kind": "label", "id": "heading", "text": "Options",
      "labelStyle": { "size": 12, "align": "center" }, "x": 24, "y": 8, "width": 272, "height": 24 },
    { "kind": "slider", "id": "volume", "minimum": 0, "maximum": 10, "x": 50, "y": 50, "width": 220, "height": 18 },
    { "kind": "button", "id": "done", "text": "Done", "size": "standard", "x": 110, "y": 93 }
  ]
}
```

In a mod, handle the slider in `OnPanelInput` and the button in `OnPanelAction`. The sample game actions stay in the engine. A plain panel aligns wrapping labels to the top of their boxes. For single-line captions use `labelStyle` to control alignment.

## Use the whole 800 × 600 layout

In **Game screens**, choose **Create a Sim**, **Create a Family** or **Select a Family**. The [live creation pages](../SimsSDL/UI/HouseholdCreationLayout.cs) and [family picker](../SimsSDL/Core/OriginalUiLayouts.cs) share these layouts. The picker example uses sample households. The game supplies the live statistics, scrolling and move-in actions. **Fit** adjusts the browser preview without changing the saved coordinates. Choose **Arrange** to move controls and **Save JSON** to start a separate mod screen.

```csharp
Screen("plans", "Household Plans",
    Label("heading", "HOUSEHOLD PLANS", 16, "center", "top").At(0, 6, 800, 32),
    NameField("name").At(259, 43, 284),
    Button("done", "Done", ButtonSize.Large).At(100, 529),
    Button("cancel", "Cancel", ButtonSize.Large).At(500, 529))
```

```json
{
  "schemaVersion": 1, "id": "plans", "title": "Household Plans",
  "fullScreen": true, "width": 800, "padding": 0,
  "layout": [
    { "kind": "label", "id": "heading", "text": "HOUSEHOLD PLANS",
      "labelStyle": { "size": 16, "align": "center", "vertical": "top" },
      "x": 0, "y": 6, "width": 800, "height": 32 },
    { "kind": "nameField", "id": "name", "x": 259, "y": 43, "width": 284 },
    { "kind": "button", "size": "large", "id": "done", "text": "Done", "x": 100, "y": 529 },
    { "kind": "button", "size": "large", "id": "cancel", "text": "Cancel", "x": 500, "y": 529 }
  ]
}
```

A screen starts at (0, 0) and leaves the title and footer to you. Omit `contentHeight`. The host centers mod screens at the current UI scale and provides a close box at the upper right. The built-in creation pages fit the viewport and handle Done and Cancel themselves. Studio uses sample portraits and leaves the 3D preview to the game. Exporting a layout does not change the built-in pages or copy their gameplay callbacks.

For single-line labels with a fixed height, `labelStyle` accepts installed font sizes 8, 9, 10, 12, 14, 16 and 18. Horizontal alignment is `left`, `center` or `right`. Vertical alignment is `top`, `middle` or `bottom`. Omit the style for a standard wrapping label.

## Compose a grid

Try **Grid layout** in UI Studio. The example uses a well, two grids, six checkboxes and two buttons. Each child keeps its own ID, binding, tooltip and action. The grid only positions the children.

```csharp
Window("rooms", "Room Preferences", 352,
    Well("options", Grid(2, Checkbox("kitchen", "Kitchen"), Checkbox("living", "Living Room"),
        Checkbox("bedroom", "Bedroom"), Checkbox("study", "Study"),
        Checkbox("dining", "Dining Room"), Checkbox("outside", "Outside"))),
    Grid(2, Button("all", "Select All"), Button("clear", "Clear All")))
```

Use the same container anywhere a row or column fits. For example, this JSON places buttons side by side.

```json
{
  "kind": "grid", "columns": 2,
  "children": [
    { "kind": "button", "id": "all", "text": "Select All" },
    { "kind": "button", "id": "clear", "text": "Clear All" }
  ]
}
```

Rows fill from left to right with equal column widths. Each row grows with its tallest child, including wrapped labels and nested containers. Fixed-size children sit in the center of their cells. An incomplete last row keeps the same column positions. Use `Row` when controls should share the space left over after fixed widths.

The example buttons call the mod in game. Implement `IPluginPanelInput` for individual changes and handle the two buttons in `OnPanelAction`.

```csharp
public void OnPanelInput(string panelId, string action, string value)
{
    if (panelId == "rooms") context.SetPanelValue(panelId, action, value);
}

public void OnPanelAction(string panelId, string action)
{
    if (panelId != "rooms" || action is not ("all" or "clear")) return;
    foreach (var id in new[] { "kitchen", "living", "bedroom", "study", "dining", "outside" })
        context.SetPanelValue(panelId, id, action == "all" ? "true" : "false");
}
```

## Connect values and actions

JSON defines the view. The pack's C# plugin supplies behavior for both formats. Keep a reference to the `IPluginContext` received in `Initialize`. Call `ShowPanel` from the plugin menu handler. Pass an object ID as the second argument to anchor a window to it.

```csharp
public void OnMenuEntry(short simId, PluginObject target, string entryId)
{
    context.SetPanelValue("plan", "name", context.Values.TryGetValue("name", out var name) ? name : "");
    context.SetPanelValue("plan", "funds", context.Values.TryGetValue("funds", out var funds) ? funds : "false");
    context.ShowPanel("plan");
}

public void OnPanelInput(string panelId, string action, string value)
{
    if (panelId != "plan" || action is not ("name" or "funds")) return;
    context.Values[action] = value;
    context.SetPanelValue(panelId, action, value);
}

public void OnPanelAction(string panelId, string action)
{
    if (panelId != "plan" || action != "reset") return;
    OnPanelInput(panelId, "name", "");
    OnPanelInput(panelId, "funds", "false");
}
```

Implement `IPluginPanelInput` for editable controls. A binding reads the value set by `SetPanelValue`. An action names the event sent to the plugin. Validate incoming values and publish the accepted value back to its binding. Use `context.Values` for state that should persist. Buttons and clickable portraits use the existing `OnPanelAction` callback.

| Kind | Behavior |
| --- | --- |
| `label`, `list` | Labels grow to fit wrapped text. Lists show as many lines as their declared height allows. |
| `select` | Scrollable single selection. Set a height of at least 72 points. The default is 96. |
| `dropdown` | A 22-point field opens up to six rows. Use `text` as a placeholder when no value matches. |
| `radio` | One choice per 25-point row. The caption and circle share a click target. |
| `button` | Sends its action, which defaults to the control ID. Choose a [button size](#choose-a-button-size) or let the layout set its width. |
| `nameField` | Single-line name editor with the Create a Sim recess. The height is 42 logical pixels. |
| `input` | Single line with optional placeholder text. Enter, Tab or moving focus commits. Escape discards the draft. Delete clears it. Limit of 256 UTF-16 code units. |
| `checkbox` | Sends `true` or `false`. Its text is the caption. |
| `slider`, `meter` | Defaults to 0 through 100. A slider sends an integer on release. A meter is read-only. Set `minimum` and `maximum` to change the range. |
| `portrait` | Use `SetPanelPortrait` with the Sim GUID. Supply an action for a clickable portrait. |
| `inventory` | A paged row of catalog pictures with quantities and single selection. |
| `familyList` | A scrolling household picker with two to six visible rows. |
| `familyRow` | A selectable household with one to eight framed thumbnails. |
| `framedPortrait` | A 45 × 45 Sim portrait with normal, selected, hover and disabled states. |
| `icon` | A four-frame horizontal BMP or TGA strip under `UIGraphics/`. Supply `text` for the accessible label, a `tooltip`, and the width and height of one frame. The default action is the ID. |
| `need` | A red and green Needs bar. The C# helper sets width 60 and height 5. Use these dimensions in JSON for the same size. Supply a numeric binding from −100 to 100 or set `minimum` and `maximum`. |
| `image` | Set `resource` to a BMP or TGA under the installation's `UIGraphics/`. Keep game assets out of the pack. |
| `rule` | Draws a separator. An optional binding hides it when empty. |

Inputs, checkboxes and sliders default both binding and action to their ID. Lists, meters and portraits default the binding to their ID. Use `tooltip` for a short hover hint and `titleBinding` for a changing title.

## Add a name field

Choose **Name fields** in UI Studio. Click a name to select it, type to replace it, or use the arrow keys to position the caret. In the game, clicking places the caret and dragging selects a range. Shift extends the selection. Home and End reach either edge of the name. Use Ctrl or Command with A, C, X or V to select all, copy, cut or paste.

```csharp
Window("names", "Create a Sim", 316,
    Label("firstlabel", "First name"), NameField("first", "First name"),
    Label("lastlabel", "Last name"), NameField("last", "Last name"))
```

```json
{"kind":"nameField","id":"first","text":"First name"}
```

The editor takes its width from its parent, with a minimum of 60 logical pixels. A 316-pixel window with default padding gives the installed 284 × 42 field. Omit `height`. The optional `text` appears when the field is empty and unfocused. Use `SetPanelValue` to supply the initial name.

Binding and action default to the ID. In a mod window, pressing Enter or Tab, or clicking elsewhere in the window, sends changed text to `OnPanelInput`. Escape discards the draft. Validate the name before publishing it back to the binding. Mod fields accept up to 256 UTF-16 code units. Create a Sim keeps the game limits of 25 UTF-8 bytes for a first name and 24 for a family name, including the family name character restrictions.

## Show framed Sim portraits

Choose **Portrait frames** in UI Studio to try the control with three service Sims from the installed game. The frame uses 45 × 45 logical pixels at every UI scale. The game centers the face in a 35 × 41 opening. Sharp mode draws the frame procedurally. Bitmap mode uses the installed `PeopleTemplate.bmp`.

```csharp
Window("household", "Household", 179,
    Row(FramedPortrait("first", "choose-first"), FramedPortrait("second", "choose-second"),
        FramedPortrait("third", "choose-third")))
```

The equivalent first control in JSON is `{"kind":"framedPortrait","id":"first","action":"choose-first"}`. Omit `action` for a display-only portrait. The binding defaults to the ID. Keep it within 58 characters to leave space for `.state`.

```csharp
var sim = context.Simulation.AllSims.First(s => s.Household);
context.SetPanelPortrait("household", "first", sim.Guid, sim.Name);
context.SetPanelValue("household", "first.state", "selected");
```

Set the other faces with their own bindings. On a click, handle the action in `OnPanelAction` and update the bindings to reflect the new selection. A selected frame stays cyan while hovered. A clickable normal frame turns white on hover. Use `"disabled"` to dim the rim and block clicks, or `""` to restore normal behavior. Passing a Sim GUID of `0` clears the portrait and tooltip. The layout keeps its slot.

## Group controls in a recessed panel

`Well` wraps a column of controls in the dark blue recess from Create a Sim. Try **Personality** for clickable meters or **Biography field** for a paragraph that grows with its text. For an editable biography, use the separate **Edit Biography** dialog.

```csharp
Window("profile", "Biography", 380,
    Well("paper", Label("story", "A new arrival.", "bio")),
    Well("tray", PointPool("remaining")) with { Width = 175 })
```

```json
{
  "kind": "well",
  "id": "paper",
  "children": [
    { "kind": "label", "id": "story", "text": "A new arrival.", "binding": "bio" }
  ]
}
```

Set values and actions on the children. The well needs its own unique ID and takes its height from the contents. It reserves 13 logical pixels at the sides and top and 10 at the bottom. The minimum size is 40 × 40. An optional `width` centers a narrower well in a column. Use a `row` inside a well for side-by-side controls.

The renderer chooses the points tray for heights up to 52, the personality panel for heights of 160 and above, and the biography panel in between. Sharp mode calculates the curves and highlights at 4×. Game bitmaps mode reads the matching edges from the installed `CreateACharBack.bmp`.

## Frame a preview

Use the **Preview well** example in UI Studio for the inset silver rim and shaded background behind the Sim in Create a Sim. The frame holds your own images, portraits or controls. Your plugin supplies the content. The frame does not load a 3D Sim.

```csharp
Window("preview", "Choose a Sim", 223,
    PreviewWell("stage", Row(FramedPortrait("gardener", "gardener"),
        FramedPortrait("mail", "mail"), FramedPortrait("fire", "fire"))))
```

```json
{
  "kind": "previewWell",
  "id": "stage",
  "children": [
    { "kind": "framedPortrait", "id": "gardener", "action": "gardener" }
  ]
}
```

The preview grows with its children. Allow 22 logical pixels on each side and at the top, and 20 below. The minimum size is 64 × 64. Use a width of 89 for a single 45-pixel portrait. Sharp mode draws the rim and gradient at 4×. Game bitmaps mode preserves the installed corners.

## Recess an icon or image

Use `Deboss` to sink a control into its panel. The shadow follows its upper-left edge and a narrow reflection follows the lower-right curve. The recess stays fixed while the icon changes state. The effect uses the alpha outline of the first frame and extends up to four logical pixels around the control. It preserves the layout and click area.

```csharp
Deboss(Icon("job", "Work", "UIGraphics/CPanel/Buttons/Job.bmp", 27, 30))
```

```json
{
  "kind": "icon",
  "id": "job",
  "text": "Work",
  "resource": "UIGraphics/CPanel/Buttons/Job.bmp",
  "width": 27,
  "height": 30,
  "deboss": true
}
```

Try **Shortcut bar** in UI Studio. Set `"deboss": false` on an icon to compare. Images also accept this setting. Create a Sim selectors use the effect by default. To place one on artwork that already has a recess, use `Deboss(selector, false)` or `"deboss": false`.

Engine controls can use `SimsVectorUiKit.RenderDeboss(width, height, signedDistance, scale)`. Supply a distance function in logical pixels, negative inside the outline. Draw the result behind the control, offset left and up by `DebossPadding`.

## Show personality points

Try **Personality** in UI Studio. The example shares 25 points among five traits. Each 59 × 25 meter holds ten lights. A 149 × 25 pool shows the remaining points. Values are whole numbers.

```csharp
Window("traits", "Personality", 257,
    Well("ratings", Row(Label("tidy", "Neat"), PersonalityMeter("neat", "assign"))),
    Well("tray", PointPool("remaining")) with { Width = 175 })
```

```json
{"kind":"personality","id":"neat","action":"assign"}
```

```json
{"kind":"pointPool","id":"remaining"}
```

Omit the action for a read-only meter. With an action, clicking a lit segment requests one point less and clicking an empty segment requests one more. In a mod, handle the proposed value in `OnPanelInput`, enforce your budget and publish both bindings. For example, spending one of eight points to raise Neat from five to six sets `neat` to `"6"` and `remaining` to `"7"`.

## Show a spellbook or cookbook

Choose **Spellbook**, **Child spellbook**, **Cookbook** or **Custom recipes** in UI Studio. The window uses the family name for its heading. Leave out `entries` to browse the installed catalog in game order. A plugin book is a reference for the player. It does not change a Sim’s learned spells, inventory or cooking actions.

```csharp
Spellbook("spells", "Goth")
Spellbook("childspells", "Goth", child: true)
Cookbook("cookbook", "Newbie")
```

The JSON `book.kind` values are `spellbook`, `childSpellbook` and `cookbook`. For example, `{"schemaVersion":1,"id":"spells","title":"Goth","book":{"kind":"spellbook"}}` opens the adult spellbook.

To supply your own pages, use one to 128 entries. These C# and JSON examples create the same window.

```csharp
Cookbook("recipes", "Newbie", [
    new("Honey Biscuits", "Rub the butter into the baking mix. Stir in the honey and bake until golden.", [11, 27, 1], "oven"),
    new("Elderberry Fizz", "Crush the fruit together and sweeten to taste.", [26, 2, 25], "nectarPress")
])
```

```json
{
  "schemaVersion": 1,
  "id": "recipes",
  "title": "Newbie",
  "book": {
    "kind": "cookbook",
    "entries": [
      {
        "title": "Honey Biscuits",
        "description": "Rub the butter into the baking mix. Stir in the honey and bake until golden.",
        "ingredients": [11, 27, 1],
        "station": "oven"
      },
      {
        "title": "Elderberry Fizz",
        "description": "Crush the fruit together and sweeten to taste.",
        "ingredients": [26, 2, 25],
        "station": "nectarPress"
      }
    ]
  }
}
```

Each entry takes a title of up to 128 characters, a description of up to 2,048 characters and one to three ingredient IDs. Repeated ingredients occupy separate slots. Omit `station` for a text-only detail pane or choose `oven`, `nectarPress`, `charmMaker`, `childCharmMaker` or `wandCharger`. The game supplies the pictures and localized ingredient names. These IDs come from the Complete Collection installation.

| ID | Ingredient | ID | Ingredient | ID | Ingredient |
|---:|---|---:|---|---:|---|
| 1 | Honey | 12 | Wizard Eyelashes | 23 | Rubber Chicken |
| 2 | Grapes | 13 | Golden Thread | 24 | Black Roses |
| 3 | Pixie Dust | 14 | Llama Spit | 25 | Sugar |
| 4 | Garlic | 15 | Magic Beans | 26 | Elderberries |
| 5 | Toad Sweat | 16 | Four-Leaf Clover | 27 | Baking Mix |
| 6 | Dragon Tears | 17 | Diamond Dust | 28 | Grape Vine Sprig |
| 7 | Toadstools | 18 | Glacial Glass | 29 | Elderberry Sprig |
| 8 | Snake Venom | 19 | Pegasus Feather | 30 | Picked Carrots |
| 9 | Pet Treats! | 20 | Beeswax | 31 | Faerie Dust |
| 10 | Clown Confetti | 21 | Sands of Time | | |
| 11 | Butter | 22 | Dragon Scales | | |

In game, Up and Down select entries. Left and Right turn pages. Hover over an ingredient for its name. Scroll long descriptions with the wheel, arrows or thumb. Selecting a row stays within the book. OK, Enter and Escape close it and send `OnPanelAction("recipes", "ok")` for this example.

## Choose a phonebook contact

Use `PhoneBook` to let the player choose a Sim by family. Its second argument names the caller in the empty-state message. With contacts present, the banner follows the current selection.

```csharp
PhoneBook("phonebook", "Mortimer",
    new PluginPhoneFamily("Newbie", new("bob", "Bob"), new("betty", "Betty")),
    new PluginPhoneFamily("Roomies", new("chris", "Chris"), new("melissa", "Melissa")))
```

```json
{
  "schemaVersion": 1, "id": "phonebook", "title": "Mortimer",
  "phoneBook": {
    "families": [
      { "name": "Newbie", "contacts": [{"id":"bob","name":"Bob"}, {"id":"betty","name":"Betty"}] },
      { "name": "Roomies", "contacts": [{"id":"chris","name":"Chris"}, {"id":"melissa","name":"Melissa"}] }
    ]
  }
}
```

Declare up to 256 contacts in display order. Each family needs at least one contact. Use unique IDs of up to 60 characters across all families. An empty `families` array disables Call. To show a portrait, use the contact ID as its binding before opening the window. For example, given the matching `PluginSimProfile` for Betty, call `context.SetPanelPortrait("phonebook", "betty", betty.Guid, betty.Name)`. UI Studio uses the installed unknown face.

Left and Right change families. Up and Down change contacts. Each column scrolls independently after ten entries. Selecting Betty and pressing Call or Enter sends `IPluginPanelInput.OnPanelInput("phonebook", "call", "betty")`. Your plugin decides what to do with that ID. A mod phonebook does not start a telephone interaction automatically. Cancel or Escape sends `ISimsPlugin.OnPanelAction("phonebook", "cancel")`.

## Pick an inventory item

Try **Inventory** in UI Studio. The 264-pixel window fits five items with the default padding. Each slot is 42 × 60 logical pixels. Leave 22 pixels across the row for the arrows. The last page keeps the same slot positions.

```csharp
Window("pantry", "Inventory", 264,
    Inventory("items",
        InventoryItem("honey", "Honey", new(7, "TokensMagic.iff", 2000), 3),
        InventoryItem("grapes", "Grapes", new(7, "TokensMagic.iff", 2001), 12)))
```

```json
{
  "schemaVersion": 1, "id": "pantry", "title": "Inventory", "width": 264,
  "layout": [
    { "kind": "inventory", "id": "items", "options": [
      { "value": "honey", "text": "Honey", "count": 3,
        "icon": { "expansion": 7, "file": "TokensMagic.iff", "bitmap": 2000 } },
      { "value": "grapes", "text": "Grapes", "count": 12,
        "icon": { "expansion": 7, "file": "TokensMagic.iff", "bitmap": 2001 } }
    ] }
  ]
}
```

Supply 1–256 items with unique values. Each icon refers to a 74 × 37 two-frame catalog bitmap in an installed object IFF. Expansion 0 reads the base game. This example requires Makin’ Magic. Counts default to one and may range from 1 to 9999. The mod supplies the list and owns any changes to the Sim’s belongings.

Implement `IPluginPanelInput` to receive `OnPanelInput("pantry", "items", "grapes")`. After checking the value, call `context.SetPanelValue("pantry", "items", "grapes")` to mark the quantity in cyan. Hover shows the name and quantity. Clicking an arrow or using the wheel changes pages without choosing an item. Once focused, the picker supports arrow keys, Page Up, Page Down, Home and End.

**Inventory filters** in UI Studio shows the three Live Mode selectors. Use the same shapes in JSON with `"kind": "selector"`. Each click sends the selector ID to `OnPanelAction`. Set `filter` to that ID to show the selection. The mod decides which items to display.

```csharp
Window("invfilters", "Inventory", 168,
    SelectorGroup(Selector("magic", "Magic Items", "invMagic", "filter"),
        Selector("ingredients", "Ingredients", "invIngredients", "filter"),
        Selector("other", "Other Items", "invOther", "filter")))
```

## Filter relationships

Use the four Live Mode buttons together for their original spacing, or place individual selectors in a layout.

```csharp
Window("relfilters", "Relationships", 168,
    SelectorGroup(Selector("family", "Family", "relFamily", "filter"),
        Selector("friends", "Friends", "relFriends", "filter"),
        Selector("famous", "Famous", "relFamous", "filter"),
        Selector("all", "All", "relAll", "filter")))
```

In JSON, add `{"kind":"selector","id":"friends","text":"Friends","shape":"relFriends","binding":"filter"}` to a `selectorGroup`. Keep the four relationship shapes separate from Create a Sim controls. Each has a fixed symbol and border. A click sends its ID to `OnPanelAction`. Use `context.SetPanelValue("relfilters", "filter", "friends")` to keep Friends selected, or set `filter` to `"disabled"` to disable the group.

## List families

Try **Family rows** in UI Studio. Click a row or a portrait to change the selection. The example uses sample faces from the installed game.

```csharp
Window("familyrows", "Select a Family", 380,
    FamilyRow("roomies", "Roomies", "household", "chris", "melissa"),
    FamilyRow("pleasant", "Pleasant", "household", "jeff", "diane", "daniel", "jennifer")) with { Gap = 0 }
```

```json
{
  "schemaVersion": 1, "id": "familyrows", "title": "Select a Family", "width": 380, "gap": 0,
  "layout": [
    { "kind": "familyRow", "id": "roomies", "text": "Roomies", "binding": "household", "members": ["chris", "melissa"] },
    { "kind": "familyRow", "id": "pleasant", "text": "Pleasant", "binding": "household", "members": ["jeff", "diane", "daniel", "jennifer"] }
  ]
}
```

Supply each member with a separate portrait binding of up to 60 characters, for example `context.SetPanelPortrait("familyrows", "chris", sim.Guid, sim.Name)`. Missing portraits leave their frames in place. A click anywhere in the row sends its ID to `OnPanelAction` unless you override `action`. Publish the chosen ID with `context.SetPanelValue("familyrows", "household", action)` to keep it selected. Use an empty value to clear the selection.

A row is 68 logical pixels high. Set the window gap to zero for the original pitch. Allow `PlumbobUI.FamilyRowWidth(memberCount)` pixels inside the window padding, from 175 for one member to 511 for eight. The original picker uses 690. Frames are 45 pixels square with a three-pixel gap and a centered thumbnail up to 25 pixels square.

## Scroll through families

Try **Family list** in UI Studio. Use the wheel, click the arrows, click the track to move a page or drag the thumb. In game, Tab focuses the list and the arrow, Page Up, Page Down, Home and End keys change the selected family.

```csharp
Window("familylist", "Select a Family", 412,
    FamilyList("household", 2,
        FamilyOption("bachelor", "Bachelor", "michael"),
        FamilyOption("roomies", "Roomies", "chris", "melissa"),
        FamilyOption("newbie", "Newbie", "bob", "betty")))
```

```json
{
  "schemaVersion": 1, "id": "familylist", "title": "Select a Family", "width": 412,
  "layout": [
    {
      "kind": "familyList", "id": "household", "height": 136,
      "options": [
        { "value": "bachelor", "text": "Bachelor", "members": ["michael"] },
        { "value": "roomies", "text": "Roomies", "members": ["chris", "melissa"] },
        { "value": "newbie", "text": "Newbie", "members": ["bob", "betty"] }
      ]
    }
  ]
}
```

Set the height in JSON to 68 times the number of visible rows. The list reserves 32 logical pixels on the right only when the families outnumber the visible rows. Use `SetPanelPortrait` for each member as above. The list uses a single action and binding, both defaulting to its ID. Selecting Roomies sends `"household"` and `"roomies"` to `OnPanelInput`. Publish the choice with `context.SetPanelValue("familylist", "household", "roomies")`. Scrolling alone preserves the selection.

## Use the family picker buttons

Try **Move-in buttons** in UI Studio. The three buttons form a 348 × 62 strip. `addFamily` and `deleteFamily` each take 92 pixels. `moveIn` takes 164. Use `SelectorGroup` to keep the original spacing or use an individual selector on its own.

```csharp
Window("familypicker", "Select a Family", 380,
    SelectorGroup(Selector("add", "Create New Family", "addFamily", "create"),
                  Selector("delete", "Delete Family", "deleteFamily", "selection"),
                  Selector("move", "Move In Family", "moveIn", "selection")))
```

```json
{
  "kind": "selectorGroup",
  "children": [
    { "kind": "selector", "id": "add", "text": "Create New Family", "shape": "addFamily", "binding": "create" },
    { "kind": "selector", "id": "delete", "text": "Delete Family", "shape": "deleteFamily", "binding": "selection" },
    { "kind": "selector", "id": "move", "text": "Move In Family", "shape": "moveIn", "binding": "selection" }
  ]
}
```

Set `"selection": "disabled"` in **Values** to dim Delete and Move In together. Set it to `"enabled"` once a family is selected. Hold a button to depress its face. Release over the same button to send its ID to `OnPanelAction`. Your mod handles the action and any confirmation. Group these shapes separately from the family editor and appearance selectors.

## Add family management buttons

Choose **Family editing buttons** in UI Studio. The group reserves 150 × 307 logical pixels inside the window. Its original top-to-bottom order is Add, Delete, Edit. A single button also works on its own. Use a separate group for the seven appearance selectors because the two screens have different layouts.

```csharp
Window("family", "Create a Family", 192,
    SelectorGroup(Selector("add", "Add a new Sim", "addPerson", "create"),
                  Selector("delete", "Delete selected Sim", "deletePerson", "member"),
                  Selector("edit", "Edit selected Sim", "editPerson", "member")))
```

```json
{
  "kind": "selectorGroup",
  "children": [
    { "kind": "selector", "id": "add", "text": "Add a new Sim", "shape": "addPerson", "binding": "create" },
    { "kind": "selector", "id": "delete", "text": "Delete selected Sim", "shape": "deletePerson", "binding": "member" },
    { "kind": "selector", "id": "edit", "text": "Edit selected Sim", "shape": "editPerson", "binding": "member" }
  ]
}
```

Use `"member": "disabled"` until the player selects someone. Use `"create": "disabled"` when the family is full. Set the bindings to `"enabled"` to restore the actions. The icon moves on press while the recessed rim stays in place. Releasing outside the curved face cancels the action. The button ID goes to `OnPanelAction`. A mod handles the action itself.

## Browse with appearance arrows

Choose **Appearance arrows** in UI Studio. Hold either arrow to see it move down and right. Drag away before releasing to cancel. Each arrow uses the full 18 × 34 logical pixel slot from Create a Sim, including its transparent corners.

```csharp
Window("looks", "Choose a style", 192,
    Row(Arrow("previous", "Previous style", "left", "arrows"),
        Label("style", "Everyday clothing", "style"),
        Arrow("next", "Next style", "right", "arrows")))
```

```json
{"kind":"arrow","id":"next","text":"Next style","direction":"right","binding":"arrows"}
```

Handle `previous` and `next` in `OnPanelAction` and update `style` with the current name. The arrow label is its tooltip. Set `arrows` to `disabled` when only one choice remains. Use separate bindings to disable each direction independently.

## Choose a button size

Open **Button sizes** in UI Studio, choose **Arrange**, select a button and change **Button size**. The preset sets the width and height in logical pixels. Adjust **Width** afterward to fit a longer caption. Choose **Custom** to edit both dimensions with the regular button style.

| C# | JSON `size` | Default | Minimum width | Used for |
| --- | --- | --- | --- | --- |
| `ButtonSize.Compact` | `"compact"` | 65 × 33 | 65 | Book navigation |
| `ButtonSize.Standard` | `"standard"` | 100 × 33 | 100 | Dialog actions |
| `ButtonSize.Large` | `"large"` | 200 × 62 | 110 | Create a Sim and family actions |

```csharp
Button("back", "Back", ButtonSize.Compact).At(16, 20)
```

```json
{ "kind": "button", "id": "back", "text": "Back", "size": "compact", "x": 16, "y": 20 }
```

To keep the large shape with a shorter face, use `Button("cancel", "Cancel", ButtonSize.Large).At(128, 529, 144)` or set `"width": 144`. Omit `height` for presets. In a row or grid the preset keeps its width. A plain `Button("back", "Back")` takes the available width. Older `CreationButton` and `"creationButton"` layouts still work and retain their flexible width.

## Add Done and Cancel buttons

Choose **Done and Cancel** in UI Studio. The original Done and Cancel buttons are 200 × 62 logical pixels each. The 438-pixel window below leaves room for both buttons, the gap and the side margins.

```csharp
Window("creationbuttons", "Create a Family", 438,
    Row(Button("done", "Done", ButtonSize.Large), Button("cancel", "Cancel", ButtonSize.Large)))
```

```json
{
  "kind": "row",
  "children": [
    { "kind": "button", "size": "large", "id": "done", "text": "Done" },
    { "kind": "button", "size": "large", "id": "cancel", "text": "Cancel" }
  ]
}
```

The action and state binding both default to the ID. Set `done` to `"disabled"` in **Values** to dim its caption and block clicks. Set it to `"enabled"` to enable it again. Hold a button to depress it, then release over the same button to send its action to `OnPanelAction`. Dragging off the face cancels the click. Your handler decides when to close the window.

Use a width of at least 110 and omit `height`. Short captions start at 12 points. Longer captions step down to 10, 9 and 8 points before truncation. Sharp mode draws both curves and highlights at 4×. Game bitmaps mode uses the installed `NbhdTileBtn.bmp`.

## Use Create a Sim buttons

Choose **Sim controls** and **Age, skin and gender** in UI Studio to try the seven curved buttons. Click a button to preview the selection, then open **Values** to see its binding. Change **Rendering** to compare Sharp with Game bitmaps.

`SelectorGroup` places each button in its original slot and centers the group. It trims empty space around the group. A full seven-button group needs 160 × 294 logical pixels inside the window. You can also use a single `Selector` in a row or column.

```csharp
Window("age", "Age", 192,
    SelectorGroup(Selector("child", "Child", "child", "age"),
                  Selector("adult", "Adult", "adult", "age")))
```

```json
{
  "schemaVersion": 1,
  "id": "age",
  "title": "Age",
  "width": 192,
  "layout": [
    {
      "kind": "selectorGroup",
      "children": [
        { "kind": "selector", "id": "child", "text": "Child", "shape": "child", "binding": "age" },
        { "kind": "selector", "id": "adult", "text": "Adult", "shape": "adult", "binding": "age" }
      ]
    }
  ]
}
```

The button ID is the default action. To keep the chosen button pressed, set the shared binding to that ID. A plugin that handles the example can use the following callback.

```csharp
public void OnPanelAction(string panelId, string action)
{
    if (panelId == "age" && action is "child" or "adult")
        context.SetPanelValue(panelId, "age", action);
}
```

Set the binding to an empty string to clear the selection or to `"disabled"` to disable every button sharing that binding. Without a binding the button acts as a momentary action. The label supplies its tooltip and accessible name.

The appearance shapes are `child`, `adult`, `light`, `medium`, `dark`, `male` and `female`. When a pack [adds an age to Create a Sim](Sims.md#add-an-age-to-create-a-sim), `ageChild`, `ageAdult` and `ageExtra` share a single 160 × 100 selector group above the skin tones. In your own windows, give `ageExtra` a `glyph` from that list. Each shape can appear once per group. Set `glyph` to another name from that list to change the symbol while keeping the button outline. For example, `Selector("invite", "Invite a child", "medium", glyph: "child")` places the child symbol on the center button. Sharp mode draws the seven symbols from curves and geometric outlines. It calculates the bevel highlights and recessed reflections separately so the recess stays still when pressed. The kit rasterizes the shapes at 4× and caches the result. Game bitmaps uses the installed strips for the original combinations. Swapped symbols are drawn at the selected resolution.

## Select one value

Try **Selection controls** in UI Studio. Click a row, choose an amount or change the tracker setting, then look at **Values**. The [Savings Goal example](../Examples/SavingsGoal/pack/panels/plans.json) uses the same controls in **Savings → Choose Goal**. Its [plugin](../Examples/SavingsGoal/SavingsGoal.cs) checks the choices and updates the tracker and goal editor.

```csharp
Window("outing", "A Day Out", 260,
    SelectList("place", 108, Option("park", "The park"), Option("beach", "The beach")),
    Dropdown("time", Option("am", "Morning"), Option("pm", "Afternoon")),
    Radio("party", Option("solo", "Just me"), Option("all", "Whole family")))
```

The dropdown in JSON looks like this.

```json
{
  "kind": "dropdown",
  "id": "time",
  "options": [
    { "value": "am", "text": "Morning" },
    { "value": "pm", "text": "Afternoon" }
  ]
}
```

Set `context.SetPanelValue("outing", "time", "am")` before showing the window. Selecting Afternoon calls `OnPanelInput("outing", "time", "pm")`. Publish the accepted value back with `SetPanelValue`. Use stable, unique values so translated captions can change. Both `binding` and `action` default to the control ID. These controls need a window, at least 64 points of width and 1–256 options. Each caption and value must fit a single line of up to 256 UTF-16 code units. The window height limit also applies to radio groups.

In game, use Tab to focus a field or choice. Arrow keys move through choices. Home, End and Page Up or Page Down jump through long lists. Enter opens a dropdown or accepts its highlighted option. Escape or clicking outside dismisses it. Scroll with the wheel, arrow buttons, track or draggable thumb.

The scrollbar keeps the installed `WinScrol.bmp` frame size of 17 × 20 points. Sharp mode draws the arrow outlines, rounded caps, highlights, track and grip at four times that resolution. Game bitmaps mode uses the original frames separately so adjacent frames stay out of the scaled image. The dropdown combines a recessed blue field, a scrollbar arrow and a Live Mode popup frame. It is a Plumbob Engine control.

## Layout and styling

- Windows center on the 800 × 600 logical canvas. Width ranges from 140 to 800. The outer column uses 16 points of horizontal padding and a 6-point gap by default.
- In a row, fixed widths come out first. The remaining controls share the space. The tallest child sets the row height. Shorter children are centered vertically. Nest columns to stack controls alongside a portrait. Containers take their height from their children.
- Both rendering modes use advances and spaces from the installation’s FFN glyph table. Sharp mode centers each outline on the corresponding bitmap ink and preserves the same line breaks. For example, Variable Sans 08 measures “Hunger” at 40 pixels and “Energy” at 38. Sharp edges and the original bitmap will still differ under magnification.
- For a Live Mode icon use the dimensions of one frame. Mood is 32 × 39. House, Job, Gift, Personality, Interest and Relationship are 27 × 30. The sharp renderer keeps the rim and shadow offsets specific to each tab.
- Automatic windows use the installed Variable Sans 09 font for text and controls and Variable Sans 12 for titles. Labels, buttons and checkbox captions wrap within their usable width. Changing a bound label or button caption remeasures the window. Hit targets and tooltips move with the controls.
- Dialog buttons use the installed 33-point WinBtn height, center captions on the font’s capital letters and reserve 22 points at each end. Allow at least 100 points for a short button and more for longer captions. The pet guide uses 124 points for **Hide details**.
- Omit `height` for text that can grow. An explicit height stays fixed. If a caption exceeds its height or the window reaches the 600-point limit, the last visible line ends in an ellipsis where space allows. Hover for the full text. A supplied tooltip takes priority. Titles stay on one line.
- The [C# pet guide](../Examples/Confirmation/ConfirmationDemo.cs) and [JSON pet guide](../Examples/Confirmation/pack/panels/guide.json) show the same layout with a live message and a two-line checkbox caption.
- Each pack can register 32 windows. Each window can have 64 controls. Use unique IDs of 1–64 lowercase ASCII letters, digits, dots, underscores or hyphens.
- For engine windows, pass `window.ToJson()` to `PanelDescription.FromJson` and call `Validate()`. [OriginalPluginPanelOverlay](../SimsSDL/UI/OriginalPluginPanelOverlay.cs) handles drawing, hit testing, tooltips and input. For controls embedded in another screen, follow [the catalog search field](../SimsSDL/UI/CatalogSearchOverlay.cs) and use [ClassicUi](../SimsSDL/UI/ClassicUi.cs) for labels, recessed fields, buttons and icon states.
- Engine overlays can draw the same controls directly. `ClassicUi.DrawDialogButton` uses the installed four-state button sheet or its Sharp equivalent. `ClassicUi.DrawPopupFrame` accepts a bottom clip coordinate for sliding panels. Pass the full logical bounds throughout the slide so the frame keeps its proportions. `ClassicUi.DrawTiles` handles other three-by-three sheets. All three emit `OriginalGameplayOverlay.Part` and leave scaling to the caller.
- Keep new shapes in `SimsVectorUiKit`. [The catalog toolbar](../SimsSDL/UI/SimsVectorUiKit.Toolbar.cs) uses the fitted relief of the existing control panel and blends its base into the catalog. For new silhouettes use the panel fitting tools under `tools/ui` when available. Check the join, type size and pointer target in the running game at normal and enlarged UI scales.
