using Key = SimsSDL.LiveController.Key;
using SimsNative.Plugins;
using SimsSDL.Core;
using SimsSDL.UI;
using SimsSimulation;
using Xunit;
using static SimsNative.Plugins.PlumbobUI;

namespace SimsEngine.Tests.Client;

[CollectionDefinition("UI rendering", DisableParallelization = true)]
public sealed class UiRenderingCollection;

[Collection("UI rendering")]
public sealed class PlumbobUiTests
{
    [InstalledFact]
    public void AddPersonUsesSharpFramesWhenBitmapDimensionsDiffer()
    {
        var game = E2E.E2EHarness.RequireGameDir();
        var temp = Directory.CreateTempSubdirectory("plumbob-add-person");
        try
        {
            var ui = temp.CreateSubdirectory("UIGraphics");
            File.Copy(Path.Combine(game, "UIGraphics", "UIGraphics.far"), Path.Combine(ui.FullName, "UIGraphics.far"));
            var folder = ui.CreateSubdirectory("Nbhd");
            var installed = new GameContent(game);
            File.WriteAllBytes(Path.Combine(folder.FullName, "AddPersonBtn.bmp"),
                installed.Read(PluginSelectorFrame.For("deletePerson").Resource));
            var content = new GameContent(temp.FullName);
            var strip = SimsVectorUiKit.SelectorStrip(content, new(), "addPerson", null, false);
            var sharp = SimsVectorUiKit.SelectorStrip(content, new(), "addPerson", null, true);
            Assert.Same(sharp.Texture, strip.Texture);
            Assert.Equal(139 * 4, strip.Size.Width);
            Assert.Equal(103, strip.Size.Height);
            Assert.True(SimsVectorUiKit.SelectorContains(strip, new(0, 0, 139, 103), new(46, 56)));
        }
        finally
        {
            temp.Delete(true);
        }
    }

    [InstalledFact]
    public void NeighborhoodPickerUsesScaledRowsAndCancelsReleasedButtonsOutside()
    {
        var game = E2E.E2EHarness.RequireGameDir();
        var temp = Directory.CreateTempSubdirectory("plumbob-picker");
        bool original = SimsBitmapFont.SharpTextEnabled;
        try
        {
            var picker = new OriginalSavesOverlay(new GameContent(game), new(), game, temp.FullName, "test", 1);
            foreach (var (sharp, scale) in new[] { (false, 1f), (true, 1.65f), (true, 4f) })
            {
                SimsBitmapFont.SharpTextEnabled = sharp;
                var canvas = new CGSize(800 * scale, 600 * scale);
                picker.Refresh("test", 1, 1);
                CGRect Find(string label) => picker.Controls(canvas, scale).Single(c => c.Label.StartsWith(label, StringComparison.Ordinal)).Rect;
                static CGPoint Center(CGRect r) => new(r.MidX, r.MidY);
                var rows = picker.Controls(canvas, scale).Where(c => c.Label.StartsWith("Select ", StringComparison.Ordinal)).ToArray();
                Assert.Equal(5, rows.Length);
                Assert.Equal(FamilyRowHeight * scale, rows[1].Rect.Height, 3);
                var point = Center(rows[1].Rect);
                Assert.Null(picker.Click(point, canvas, scale));
                var play = Center(Find("Play"));
                var manage = Center(Find("Manage"));
                Assert.DoesNotContain(picker.Controls(canvas, scale), c => c.Label == "Delete");
                Assert.Null(picker.Click(manage, canvas, scale));
                Assert.DoesNotContain(picker.Controls(canvas, scale), c => c.Label == "Play");
                Assert.True(picker.PointerDown(Center(Find("Delete")), canvas, scale));
                Assert.Null(picker.PointerReleased(Center(Find("Reset")), canvas, scale));
                Assert.Null(picker.KeyPress(false, false, false, true));
                Assert.Null(picker.Click(manage, canvas, scale));
                Assert.Null(picker.Click(Center(rows[0].Rect), canvas, scale));
                Assert.Equal(2, Assert.IsType<OriginalSavesOverlay.Action.PlayNeighborhood>(
                    picker.KeyPress(false, false, true, false)).Neighborhood);
                Assert.Null(picker.Click(manage, canvas, scale));
                picker.KeyPress(false, true, false, false);
                picker.KeyPress(false, true, false, false);
                Assert.Equal(2, Assert.IsType<OriginalSavesOverlay.Action.RequestRenameNeighborhood>(
                    picker.KeyPress(false, false, true, false)).Neighborhood);
                Assert.True(picker.PointerDown(play, canvas, scale));
                Assert.Contains(picker.DrawItems(canvas, scale), item => item.Rect.Contains(play));
                picker.PointerDragged(point, canvas, scale);
                Assert.Null(picker.PointerReleased(point, canvas, scale));
                Assert.True(picker.PointerDown(play, canvas, scale));
                var action = Assert.IsType<OriginalSavesOverlay.Action.PlayNeighborhood>(picker.PointerReleased(play, canvas, scale));
                Assert.Equal(2, action.Neighborhood);
                var thumb = Center(Find("Scroll Thumb"));
                Assert.True(picker.PointerDown(thumb, canvas, scale));
                var bottom = Center(Find("Next Neighborhoods"));
                picker.PointerDragged(bottom, canvas, scale);
                Assert.Null(picker.PointerReleased(bottom, canvas, scale));
                Assert.DoesNotContain(picker.Controls(canvas, scale), c => c.Label == rows[0].Label);
                picker.KeyPress(true, false, false, false);
                Assert.Equal(rows[0].Rect, Find(rows[0].Label));
                Assert.IsType<OriginalSavesOverlay.Action.Close>(picker.KeyPress(false, false, true, false));
            }
        }
        finally
        {
            SimsBitmapFont.SharpTextEnabled = original;
            temp.Delete(true);
        }
    }

    [Fact]
    public void CodeAndJsonResolveToTheSameClassicWindow()
    {
        var window = Window("example", "Household", 320,
            Row(Portrait("face", 44), Column(Label("name", "Name"), Input("nickname"))),
            Checkbox("show", "Show name"), Slider("volume", 1, 10), Button("save", "Save"));
        var json = PanelDescription.FromJson(window.ToJson());
        var code = PanelDescription.FromJson(window.ToPanelJson());
        json.Validate();
        code.Validate();
        Assert.True(code.AutoLayout && json.AutoLayout);
        Assert.Equal(code.Frame, json.Frame);
        Assert.Equal(code.Elements.ToArray(), json.Elements.ToArray());
        var face = json.Elements[0];
        var name = json.Elements[1];
        Assert.Equal(face.Frame.X + 44 + window.Gap, name.Frame.X);
        Assert.Equal(320 - 2 * window.Padding - 44 - window.Gap, name.Frame.Width);
        Assert.Equal("nickname", json.Elements[2].Action);
        Assert.Equal("nickname", json.Elements[2].Binding);
        Assert.Equal(0.5, json.MeterFraction(json.Elements[4], new Dictionary<string, string> { ["volume"] = "5.5" }));
        Assert.Equal(400, json.Frame.X + json.Frame.Width / 2);
    }

    [Fact]
    public void FreePlacementSharesTheContentOriginAndDoesNotAdvanceFlow()
    {
        var spec = Window("plan", "Family Plans", 320,
            Label("first", "Family"),
            Well("tray").At(7, 60, 244, 82),
            Button("save", "Save").At(23, 86, 100),
            Label("last", "Plans"),
            Column(Label("inside", "Notes").At(5, 6)).At(132, 72, 90));
        var panel = PanelDescription.FromJson(spec.ToJson());
        panel.Validate();
        Assert.Equal(panel.Elements.ToArray(), PanelDescription.FromJson(spec.ToPanelJson()).Elements.ToArray());
        var frames = panel.Elements.Select(e => e.Frame).ToArray();
        Assert.Equal((Padding + 7, TitleHeight + 60, 244, 82), (frames[1].X, frames[1].Y, frames[1].Width, frames[1].Height));
        Assert.Equal((Padding + 23, TitleHeight + 86, 100), (frames[2].X, frames[2].Y, frames[2].Width));
        Assert.Equal(TitleHeight + MinimumRowHeight + Gap, frames[3].Y);
        Assert.Equal((Padding + 137, TitleHeight + 78, 85), (frames[4].X, frames[4].Y, frames[4].Width));
        Assert.Equal(TitleHeight + 142 + FooterHeight, panel.Frame.Height);
        var blank = Window("blank", "Blank", 320) with { ContentHeight = 160 };
        Assert.Equal(TitleHeight + 160 + FooterHeight, blank.Arrange().Height);
        PanelDescription.FromJson(blank.ToJson()).Validate();
        var label = Label("test", "Test");
        foreach (var bad in new[] { label with { X = 1 }, label with { Y = 1 }, label.At(-1, 0), label.At(280, 0, 9),
            label.At(0, 590), Row(label.At(0, 0)), Grid(1, label.At(0, 0)), Well("tray").At(0, 0, 80, 20) })
            Assert.Throws<ArgumentException>(() => Window("bad", "Test", 320, bad).Arrange());
    }

    [InstalledFact]
    public void FreePlacementPicksTheFrontControlAtFractionalScale()
    {
        var game = E2E.E2EHarness.RequireGameDir();
        var content = new GameContent(game);
        var panel = PanelDescription.FromJson(Window("layers", "Layers", 320,
            Checkbox("behind", "Behind").At(10, 10, 110),
            Button("top", "Top").At(10, 10, 110),
            Label("caption", "Hi").At(10, 10, 110)).ToJson());
        var ui = new OriginalPluginPanelOverlay("test", panel, content,
            new SimsBitmapFont(content.Read(ClassicPanelLayout.BodyFont)), new(), "OK");
        var logical = new CGSize(800, 600);
        var r = ui.ElementRect(panel.Elements[0], logical);
        const double scale = 1.65;
        var canvas = new CGSize(800 * scale, 600 * scale);
        var point = new CGPoint(r.MidX * scale, r.MidY * scale);
        Assert.False(ui.BeginInput(new(r.MidX, r.MidY), logical));
        ui.Hover(point, canvas, scale);
        Assert.Equal("top", ui.Hovered);
        Assert.Equal("top", Assert.IsType<OriginalPluginPanelOverlay.Hit.Action>(ui.HitTest(point, canvas, scale)).Value);
    }

    [Fact]
    public void PlainPanelUsesItsWholeFrameAndKeepsOneHostCloseBox()
    {
        var spec = Panel("custom", "Custom panel", 340, 140,
            Label("title", "Account", 18, "center").At(0, 0, 340, 30),
            Button("done", "Done", ButtonSize.Standard).At(120, 107));
        var panel = PanelDescription.FromJson(spec.ToJson());
        panel.Validate();
        Assert.Equal(new PanelDescription.Rect(0, 0, 340, 140), panel.ContentArea);
        var flat = PanelDescription.FromJson(spec.ToPanelJson());
        Assert.True(flat.Plain);
        Assert.Equal(panel.Elements.ToArray(), flat.Elements.ToArray());
        Assert.Throws<ArgumentException>(() => (spec with { Hud = true }).Arrange());
        Assert.Throws<ArgumentException>(() => (spec with { FullScreen = true }).Arrange());
        Assert.Throws<ArgumentException>(() => (spec with { Padding = 1 }).Arrange());
        Assert.Throws<ArgumentException>(() => (spec with { ContentHeight = 31 }).Arrange());
        if (TestGameLocator.Locate() is not { } game) return;
        var content = new GameContent(game);
        var ui = new OriginalPluginPanelOverlay("test", panel, content,
            new SimsBitmapFont(content.Read(ClassicPanelLayout.BodyFont)), new(), "OK");
        var canvas = new CGSize(800, 600);
        var frame = ui.PanelRect(canvas);
        Assert.Equal(new CGSize(340, 140), frame.Size);
        var close = ui.CloseRect(canvas);
        Assert.True(close.MidY < frame.Y + 30);
        Assert.IsType<OriginalPluginPanelOverlay.Hit.Close>(ui.HitTest(new(close.MidX, close.MidY), canvas, 1));
    }

    [InstalledTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void OutfitAndPetPreviewsUseTheCatalogPopupBackground(bool sharp)
    {
        var content = new GameContent(E2E.E2EHarness.RequireGameDir());
        var bitmap = new SimsBitmap(content.Read("UIGraphics/CPanel/Backgrounds/PopupInfoTiles.bmp"));
        var tiles = OriginalGameplayOverlay.CreateImage(new(), bitmap.Width, bitmap.Height, bitmap.Rgba, magenta: true);
        var canvas = new CGSize(800, 600);
        var original = SimsBitmapFont.SharpTextEnabled;
        try
        {
            SimsBitmapFont.SharpTextEnabled = sharp;
            var font = new SimsBitmapFont(content.Read(ClassicPanelLayout.BodyFont));
            foreach (var pet in new[] { false, true })
            {
                var picker = new OriginalOutfitPickerOverlay("test", pet, ["first"], content, font, new(), new(content));
                var expected = new List<OriginalGameplayOverlay.Part>();
                ClassicUi.DrawPopupFrame(tiles, picker.Layout.Frame(canvas), expected.Add);
                var actual = picker.DrawItems(canvas);
                Assert.Equal(expected.Select(p => p.Rect), actual.Take(expected.Count).Select(p => p.Rect));
                Assert.Equal(expected[0].Image.Texture.Pixels, actual[0].Image.Texture.Pixels);
            }
        }
        finally { SimsBitmapFont.SharpTextEnabled = original; }
    }

    [InstalledTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void OutfitAndPetPickersSharePositionsWithTheEditablePanel(bool pet)
    {
        var game = E2E.E2EHarness.RequireGameDir();
        var content = new GameContent(game);
        var font = new SimsBitmapFont(content.Read("UIGraphics/Fonts/variablesans_10.ffn"));
        var picker = new OriginalOutfitPickerOverlay("test", pet, ["first", "second"], content, font, new(), new(content));
        var canvas = new CGSize(801, 603);
        var layout = picker.Layout;
        var frame = layout.Frame(canvas);
        var area = layout.At("next", frame);
        var target = new CGPoint(area.MidX, area.MidY);
        Assert.Equal(new CGSize(300, pet ? 300 : 400), frame.Size);
        Assert.Equal(pet ? 273 : 259, area.X - frame.X);
        Assert.Equal(new CGSize(18, 34), area.Size);
        Assert.Equal(layout.At("preview", frame), picker.PreviewRect(canvas));
        var actions = picker.Controls(canvas);
        foreach (var key in new[] { "previous", "next", "buy", "cancel" })
        {
            var control = layout.Definition().Arrange().Controls.Single(f => f.Control.Id == key);
            var expected = new CGRect(frame.X + control.X, frame.Y + control.Y, control.Width, control.Height);
            Assert.Contains(actions, c => c.Rect == expected);
            Assert.Contains(picker.DrawItems(canvas), p => expected.Contains(new(p.Rect.MidX, p.Rect.MidY)));
        }
        Assert.True(picker.BeginArrowPress(target, canvas));
        Assert.False(picker.EndArrowPress(new(frame.MidX, frame.MidY), canvas));
        Assert.True(picker.BeginArrowPress(target, canvas));
        Assert.True(picker.EndArrowPress(target, canvas));
        Assert.IsType<OriginalOutfitPickerOverlay.Action.Next>(picker.Click(target, canvas));
    }

    [InstalledFact]
    public void SoundMenuUsesSharedRowsForStandaloneAndEmbeddedInput()
    {
        var game = E2E.E2EHarness.RequireGameDir();
        var content = new GameContent(game);
        var sound = new OriginalSoundOptionsOverlay(content,
            new SimsBitmapFont(content.Read(ClassicPanelLayout.BodyFont)), new(), new(content));
        var canvas = new CGSize(800, 600);
        sound.Show();
        var area = sound.Layout.At("music", sound.Layout.Frame(canvas));
        Assert.Equal(new CGRect(318, 265, 220, 18), area);
        Assert.Equal("MUSIC", sound.PointerDown(new(area.X, area.MidY), canvas, 1)?.Group);
        sound.PointerUp(new(area.MaxX - 1, area.MidY), canvas, 1);
        Assert.Equal(1f, sound.Volumes["MUSIC"]);
        sound.ShowEmbedded((new(20, 20), new(130, 20)));
        var target = sound.Controls(canvas).First(c => c.Label.EndsWith("volume 0 of 10")).Rect;
        Assert.Equal("FX", sound.PointerDown(new(target.MidX, target.MidY), canvas, 1)?.Group);
        sound.PointerUp(new(target.MidX, target.MidY), canvas, 1);
        Assert.Equal(0f, sound.Volumes["FX"]);
    }

    [Fact]
    public void GameplayPanelPreservesModeAndRestrictsGeneratedResources()
    {
        var spec = PlumbobUI.GameplayPanel("tools", "Tools", "build",
            Icon("drop", "Eyedropper", "plumbob:eyedropper", 23, 23).At(82, 50));
        foreach (var source in new[] { spec.ToJson(), spec.ToPanelJson() })
        {
            var panel = PanelDescription.FromJson(source);
            panel.Validate();
            Assert.Equal("build", panel.PanelMode);
            Assert.Equal(new PanelDescription.Rect(0, 0, 800, 183), panel.ContentArea);
            Assert.Throws<ContentError>(() => (panel with { PanelMode = "unknown" }).Validate());
            Assert.Throws<ContentError>(() => (panel with { Plain = false }).Validate());
        }
        Assert.Throws<ArgumentException>(() => (spec with { PanelMode = "unknown" }).Arrange());
        Assert.Throws<ArgumentException>(() => (spec with { Width = 799 }).Arrange());
        Assert.Throws<ArgumentException>(() => (spec with { ContentHeight = 182 }).Arrange());
        var invalid = spec.ToJson().Replace("plumbob:eyedropper", "plumbob:other");
        Assert.Throws<ContentError>(() => PanelDescription.FromJson(invalid).Validate());
    }

    [Fact]
    public void PanelStripStatesPreserveFractionalColumnsAndPauseRows()
    {
        var disabled = ClassicUi.FrameUV(ClassicUi.ButtonState(true, true, true));
        Assert.Equal(0.75f, disabled.X);
        var selected = ClassicUi.FrameUV(ClassicUi.ButtonState(true, true), 4, 1, 2);
        Assert.Equal(0.25f, selected.X);
        Assert.Equal(0.5f, selected.Y);
        Assert.Equal(0.5f, selected.W);
    }

    [InstalledFact]
    public void StudioCanPlaceEveryCustomExampleWithoutChangingTheRenderedLayout()
    {
        var game = E2E.E2EHarness.RequireGameDir();
        var studio = new StudioRenderer(new GameContent(game));
        var examples = System.Text.Json.JsonSerializer.SerializeToElement(studio.Examples());
        int count = 0;
        var ids = new HashSet<string>();
        var screens = new HashSet<string>();
        var modes = new HashSet<string>();
        foreach (var example in examples.EnumerateArray())
        {
            var window = example.GetProperty("window");
            string id = window.GetProperty("id").GetString()!;
            Assert.True(ids.Add(id), id);
            string category = example.GetProperty("category").GetString()!;
            Assert.False(string.IsNullOrWhiteSpace(category));
            if (category == "Game screens") screens.Add(id);
            if (category == "Gameplay")
            {
                var panel = PanelDescription.FromJson(window.GetRawText());
                panel.Validate();
                Assert.Equal(id, panel.PanelMode);
                modes.Add(id);
                var canvas = new CGSize(800, 183);
                CGRect Bounds(string key) => panel.Elements.Single(e => e.Id == key).Frame.CGRect;
                Assert.Equal(OriginalCameraOverlay.CameraIcon.Rect(canvas.Height), Bounds("camera"));
                foreach (var control in OriginalUniversalControl.All.Where(c => c.Kind != OriginalUniversalControl.Action.Help))
                    Assert.Equal(control.Rect(canvas), Bounds("mode." + control.Kind.ToString().ToLowerInvariant()));
                foreach (var speed in OriginalSpeedControl.All)
                    Assert.Equal(new CGRect(speed.Position, speed.Size), Bounds("speed" + speed.Speed));
                if (id is "buy" or "build")
                {
                    Assert.Equal(CatalogSearchOverlay.Field(canvas), Bounds("search"));
                    Assert.Equal(CatalogSearchOverlay.Dropper(canvas), Bounds("eyedropper"));
                    if (id == "buy") Assert.Equal(RecolourOverlay.Brush(canvas), Bounds("recolour"));
                    Assert.Equal(CatalogSearchOverlay.HistoryIcon(canvas, ConstructionHistoryAction.Undo), Bounds("undo"));
                    Assert.Equal(CatalogSearchOverlay.HistoryIcon(canvas, ConstructionHistoryAction.Redo), Bounds("redo"));
                    var grid = id == "buy" ? OriginalBuyLayout.Grid(canvas) : OriginalBuildLayout.Grid(canvas);
                    for (int i = 0; i < grid.Capacity; i++) Assert.Equal(grid.Thumbnail(i), Bounds("tile" + i));
                }
                if (id == "build")
                {
                    void CheckRow(int y, params string[] tools)
                    {
                        for (int column = 0; column < tools.Length; column++)
                        {
                            var button = Bounds(tools[column]);
                            Assert.InRange(Math.Abs(button.MidX - (286 + column * 44)), 0, 1);
                            Assert.InRange(Math.Abs(button.MidY - y), 0, 1);
                        }
                    }
                    CheckRow(108, "tool.terrain", "tool.water", "tool.wall", "tool.wallpaper", "tool.stairs", "tool.fireplace", "tool.hand");
                    CheckRow(158, "tool.tree", "tool.floor", "tool.door", "tool.window", "tool.roof");
                    Assert.True(Bounds("previous").MinX - Bounds("tool.hand").MaxX >= 18);
                    Assert.Equal(33, Bounds("tile0").MinX - Bounds("tool.hand").MaxX);
                    var foundation = Bounds("foundation");
                    Assert.Equal(158, foundation.MidY);
                    Assert.Equal(9, foundation.MinX - Bounds("tool.roof").MaxX);
                }
                if (id == "live")
                    Assert.Equal(OriginalGameplayLayout.Portrait(0).OffsetBy(0, 33), Bounds("sim0"));
                if (id == "options")
                    Assert.Contains(panel.Elements, e => e.Id == "fx" && e.Kind == PanelDescription.Kind.Slider);
            }
            if (!window.TryGetProperty("layout", out _)) continue;
            var values = example.GetProperty("values").EnumerateObject().ToDictionary(p => p.Name, p => p.Value.GetString()!);
            var request = new StudioRenderer.Request(window, values, 1.65f, true, null, Arrange: true);
            var original = studio.Render(request);
            var placement = Assert.IsType<StudioRenderer.Placement>(original.Placement);
            if (category == "Gameplay") Assert.Equal(183, placement.MaxHeight);
            var placed = studio.Render(request with { Window = placement.Window });
            Assert.Equal(original.Controls.ToArray(), placed.Controls.ToArray());
            Assert.True(original.Png.AsSpan().SequenceEqual(placed.Png), example.GetProperty("name").GetString());
            count++;
        }
        Assert.True(count > 0);
        Assert.True(modes.SetEquals(["live", "buy", "build", "options", "camera"]));
        foreach (string screen in new[] { "createsim", "createfamily", "pickfamily", "help", "sound", "chooser",
            "outfit", "petpicker", "credits", "budget" })
            Assert.Contains(screen, screens);
    }

    [Fact]
    public void GridComposesExistingControlsAndLeavesLastRowAligned()
    {
        var spec = Window("prefs", "Rooms", 353, Grid(2, Label("name", "Name"),
            Column(Checkbox("a", "One"), Checkbox("b", "Two")), Button("save", "Save")));
        var panel = PanelDescription.FromJson(spec.ToJson());
        panel.Validate();
        Assert.Equal(panel.Elements.ToArray(), PanelDescription.FromJson(spec.ToPanelJson()).Elements.ToArray());
        var frames = panel.Elements.Select(e => e.Frame).ToArray();
        Assert.Equal(new[] { "name", "a", "b", "save" }, panel.Elements.Select(e => e.Id));
        Assert.Equal((Padding, 157), (frames[0].X, frames[0].Width));
        Assert.Equal((179, 158), (frames[1].X, frames[1].Width));
        Assert.Equal(frames[1].Y + (MinimumRowHeight + Gap) / 2, frames[0].Y);
        Assert.Equal(frames[1].X, frames[2].X);
        Assert.Equal(frames[2].Y + frames[2].Height + Gap, frames[3].Y);
        Assert.Equal((frames[0].X, frames[0].Width), (frames[3].X, frames[3].Width));
        var fixedCell = Window("fixed", "Nested", 320, Grid(2, Well("group", Grid(1, FramedPortrait("face"))),
            Arrow("next", "Next", "right"))).Arrange();
        Assert.Equal(141, fixedCell.Controls[0].Width);
        Assert.Equal(Padding + (141 - PortraitSize) / 2, fixedCell.Controls[1].X);
        Assert.Equal(Padding + 141 + Gap + (141 - ArrowWidth) / 2, fixedCell.Controls[2].X);
        Assert.Throws<ArgumentException>(() => Window("a", "A", 320, Grid(0, Label("a", "A"))).ToJson());
        Assert.Throws<ArgumentException>(() => Window("a", "A", 320, Grid(2, Label("a", "A") with { Width = 142 })).ToJson());
        Assert.Throws<ArgumentException>(() => Window("a", "A", 320, Row(Label("a", "A")) with { Columns = 2 }).ToJson());
    }

    [InstalledFact]
    public void BoundGridReflowsHitsAndWrappedCaptionsTogether()
    {
        var game = E2E.E2EHarness.RequireGameDir();
        var content = new GameContent(game);
        var spec = Window("prefs", "Rooms", 352, Well("rooms", Grid(2,
            Label("message", "Room", "message"), Checkbox("study", "Study"),
            Button("all", "Select All"), Button("clear", "Clear All"))));
        var panel = PanelDescription.FromJson(spec.ToJson());
        panel.Validate();
        var ui = new OriginalPluginPanelOverlay("test", panel, content,
            new SimsBitmapFont(content.Read(ClassicPanelLayout.BodyFont)), new(), "OK");
        var canvas = new CGSize(800, 600);
        var clear = panel.Elements.Single(e => e.Id == "clear");
        var before = ui.ElementRect(clear, canvas);
        ui.Update(new Dictionary<string, string> { ["message"] = "Select the rooms that the whole family should keep tidy every day." });
        var after = ui.ElementRect(clear, canvas);
        Assert.True(after.Y > before.Y);
        Assert.Equal(before.X, after.X);
        Assert.True(ui.ElementRect(panel.Elements[0], canvas).MaxY > after.MaxY);
        Assert.Contains(ui.Controls(canvas), row => row.Item1 == "Clear All" && row.Item2 == after);
        ui.Update(new Dictionary<string, string>());
        Assert.Equal(before, ui.ElementRect(clear, canvas));
    }

    [Theory]
    [InlineData(65)]
    [InlineData(112)]
    public void DialogButtonPressRecessesTheTopAndPreservesTheLowerLip(int width)
    {
        const int scale = 4;
        var strip = SimsVectorUiKit.RenderSlantedButtonStrip(width, 33, scale: scale);
        int Channel(int frame, float x, float y, int channel) =>
            strip.Rgba[4 * ((int)(y * scale) * strip.PixelWidth + frame * width * scale + (int)(x * scale)) + channel];

        int center = width / 2;
        Assert.InRange(Channel(0, center, 3, 1), 76, 90);
        Assert.InRange(Channel(1, center, 3, 1), 0, 5);
        for (int frame = 0; frame < 2; frame++)
        {
            int shift = frame * 2;
            Assert.InRange(Channel(frame, center, 4.5f + shift, 0), 75, 90);
            Assert.InRange(Channel(frame, 19.5f + shift, 6.25f + shift, 0), 180, 220);
            Assert.InRange(Channel(frame, center, 29, 0), 0, 5);
            Assert.InRange(Channel(frame, center, 30.5f, 0), 54, 65);
            Assert.InRange(Channel(frame, width - 18.5f, 29.25f, 0), 125, 160);
        }
    }

    [InstalledFact]
    public void DialogButtonKeepsOneLowerRimAndMovesOnlyTheFaceReflection()
    {
        var content = new GameContent(E2E.E2EHarness.RequireGameDir());
        var source = new SimsBitmap(content.Read(ClassicUi.DialogButtonResource));
        int capWidth = source.Width / 4;
        const int scale = 4;
        foreach (int width in new[] { capWidth, 100, 112 })
        {
            var strip = SimsVectorUiKit.RenderSlantedButtonStrip(width, source.Height, scale: scale);
            int Pixel(int frame, int x, int y) => 4 * (y * strip.PixelWidth + frame * width * scale + x);
            for (int frame = 0; frame < 4; frame++)
            {
                int shift = frame == 1 ? 2 : 0;
                foreach (var (x, y) in new[] { (9 + shift, 17 + shift), (11 + shift, 14 + shift), (43, 30), (45, 29), (56, 20) })
                {
                    int column = x < capWidth / 2 ? x : width - capWidth + x;
                    int src = 4 * (y * source.Width + frame * capWidth + x);
                    for (int channel = 0; channel < 3; channel++)
                    {
                        int sum = 0;
                        for (int dy = 0; dy < scale; dy++)
                        for (int dx = 0; dx < scale; dx++)
                            sum += strip.Rgba[Pixel(frame, column * scale + dx, y * scale + dy) + channel];
                        Assert.InRange(Math.Abs(sum / (scale * scale) - source.Rgba[src + channel]), 0, 24);
                    }
                }
            }

            for (int x = 14 * scale; x < (width - 24) * scale; x += scale)
            {
                double darkest = 255;
                for (int y = 24 * scale; y < 29 * scale; y++)
                {
                    int p = Pixel(0, x, y);
                    double light = .213 * strip.Rgba[p] + .715 * strip.Rgba[p + 1] + .072 * strip.Rgba[p + 2];
                    Assert.True(light <= darkest + 2, $"Second bevel at {x},{y} on {width}px button");
                    darkest = Math.Min(darkest, light);
                }
            }
        }
    }

    [InstalledFact]
    public void SharedFramesClipWithoutStretchingAndButtonsKeepFourStates()
    {
        var game = E2E.E2EHarness.RequireGameDir();
        var content = new GameContent(game);
        OriginalGameplayOverlay.Image Sheet(string path)
        {
            var bmp = new SimsBitmap(content.Read("UIGraphics/" + path));
            return OriginalGameplayOverlay.CreateImage(new(), bmp.Width, bmp.Height, bmp.Rgba, magenta: true);
        }
        var tiles = Sheet("CPanel/Backgrounds/PopupInfoTiles.bmp");
        var button = Sheet("Shared/Sys/WinBtn.bmp");
        var parts = new List<OriginalGameplayOverlay.Part>();
        bool original = SimsBitmapFont.SharpTextEnabled;
        try
        {
            foreach (bool sharp in new[] { true, false })
            {
                SimsBitmapFont.SharpTextEnabled = sharp;
                var frame = new CGRect(20, 40, 240, 120);
                foreach (double shown in new[] { 0, 3, 54, 119, 120 })
                {
                    parts.Clear();
                    ClassicUi.DrawPopupFrame(tiles, frame, parts.Add, frame.Y + shown);
                    Assert.Equal(frame.Width * shown, parts.Sum(p => p.Rect.Width * p.Rect.Height));
                    Assert.All(parts, p => Assert.True(p.Rect.MaxY <= frame.Y + shown && p.UV.W > 0));
                    if (shown == 3)
                        Assert.Equal(sharp ? 3f / 120 : 3f / (float)tiles.Size.Height, parts[0].UV.W, 5);
                }
                for (int state = 0; state < 4; state++)
                {
                    parts.Clear();
                    ClassicUi.DrawDialogButton(new(32, 24, 127, 33), state, button, parts.Add);
                    Assert.Equal(sharp ? 1 : 3, parts.Count);
                    Assert.Equal(127d, parts.Sum(p => p.Rect.Width));
                    Assert.Equal(state * .25f, parts[0].UV.X);
                    Assert.Equal((state + 1) * .25f, parts.Last().UV.X + parts.Last().UV.Z, 5);
                }
            }
        }
        finally { SimsBitmapFont.SharpTextEnabled = original; }
    }

    [Fact]
    public void MeasuredRowsKeepFixedHeightsAndMoveFollowingControls()
    {
        var spec = Window("plan", "Family Plans", 300,
            Row(Portrait("face", 44), Column(Label("name", "Name"), Label("info", "Details"))),
            Button("save", "Save") with { Height = 26 });
        var panel = PanelDescription.FromJson(spec.ToJson());
        var restored = PanelDescription.FromJson(panel.ToJson());
        Assert.NotNull(restored.Window);
        var layout = restored.Window.Arrange((item, width) =>
        {
            if (item.Id != "info") return 0;
            Assert.Equal(300 - 2 * Padding - 44 - Gap, width);
            return 60;
        });
        var details = layout.Controls[2];
        var save = layout.Controls[3];
        Assert.Equal(details.Y + 60 + Gap, save.Y);
        Assert.Equal(26, save.Height);
        Assert.Equal(save.Y + 26 + FooterHeight, layout.Height);
        Assert.Null(PanelDescription.FromJson(spec.ToPanelJson()).Window);
    }

    [InstalledFact]
    public void InstalledFontReflowsBoundCaptionsAndReturnsToOriginalSize()
    {
        var game = E2E.E2EHarness.RequireGameDir();
        var font = new SimsBitmapFont(new GameContent(game).Read(ClassicPanelLayout.BodyFont));
        var spec = Window("tips", "Pet care", 274, Label("body", "Short", "message"),
            Row(Checkbox("ready", "I have everything my pet needs"), Button("open", "Read the entire guide")),
            Label("fixed", "Short", "message") with { Height = 18 });
        var panel = PanelDescription.FromJson(spec.ToJson());
        var values = new Dictionary<string, string>();
        ClassicPanelLayout Measure() => new(panel, font, values);
        var compact = Measure();
        values["message"] = string.Join(" ", Enumerable.Repeat("Remember to feed your pet.", 6));
        var expanded = Measure();
        Assert.True(expanded.Text("body").Lines.Length > 1);
        Assert.True(expanded.Frame("ready").Y > compact.Frame("ready").Y);
        var check = expanded.Frame("ready");
        var button = expanded.Frame("open");
        Assert.InRange(Math.Abs(2 * check.Y + check.Height - 2 * button.Y - button.Height), 0, 1);
        Assert.True(expanded.Text("ready").Lines.Length > 1);
        Assert.All(expanded.Text("open").Lines, line =>
            Assert.True(font.TextWidth(line) <= expanded.Frame("open").Width - 2 * ButtonInset));
        Assert.Equal(18, expanded.Frame("fixed").Height);
        Assert.EndsWith("...", expanded.Text("fixed").Lines.Last());
        Assert.Equal(values["message"], expanded.Overflow("fixed"));
        values["message"] = new string('W', 4096);
        var full = Measure();
        Assert.True(full.Height <= PanelDescription.LogicalHeight);
        Assert.NotNull(full.Overflow("body"));
        Assert.True(full.Frame("fixed").Y + 18 <= full.Height - FooterHeight);
        values.Clear();
        Assert.Equal(compact.Height, Measure().Height);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ConfirmationUsesNativeSizingAndSurvivesRoundTrip(bool cancel)
    {
        var window = Confirmation("replace", "Replace item", "Replace it?", cancel, "question");
        var description = PanelDescription.FromJson(window.ToPanelJson());
        description.Validate();
        Assert.Equal(window.Confirmation, description.NativeDialog?.Confirmation);
        Assert.Equal(window.Confirmation, PanelDescription.FromJson(description.ToJson()).NativeDialog?.Confirmation);
        Assert.Empty(description.Elements);
        Assert.False(description.AutoLayout);
        Assert.Throws<ArgumentException>(() => Confirmation("replace", "Replace", "").ToPanelJson());
        Assert.Throws<ContentError>(() => PanelDescription.FromJson("""
            {"id":"replace","title":"Replace","confirmation":{"message":"Replace it?"},"layout":[]}
            """));
    }

    [Fact]
    public void NativeDialogsPreserveBindingsAndRejectConflictingLayouts()
    {
        foreach (var spec in new[]
        {
            Notice("info", "Funds", "Available", "balance"),
            Notice("ride", new PluginDialogResource(5, "NeighborhoodPhonePlugin.iff", 3, 4, 5000)),
            TextEntry("pet", new PluginDialogResource(5, "DisplayFloorPetPen.iff", 3)),
            TextEntry("album", "Name", "Name your album", includeCancel: true),
            TextEntry("edit", "Rename", "New name", "Goth", "name", "question")
        })
        {
            var panel = PanelDescription.FromJson(spec.ToPanelJson());
            panel.Validate();
            Assert.Equal(spec.Dialog, PanelDescription.FromJson(panel.ToJson()).NativeDialog?.Dialog);
            Assert.Equal(spec.Resource, panel.NativeDialog?.Resource);
            Assert.Empty(panel.Elements);
        }
        Assert.Throws<ArgumentException>(() => Notice("bad", new PluginDialogResource(5, "../other.iff", 1)).ToJson());
        Assert.Throws<ArgumentException>(() => Notice("bad", new PluginDialogResource(5, "other.iff", 0)).ToJson());
        Assert.Throws<ArgumentException>(() => TextEntry("a", "Title", "Name", new string('x', 65)).ToJson());
        Assert.Throws<ArgumentException>(() => TextEntry("a", "Title", "Name", "a\nb").ToJson());
        Assert.Throws<ContentError>(() => PanelDescription.FromJson("""
            {"id":"a","title":"Title","notice":{"message":"Notice"},"textEntry":{"message":"Name"}}
            """));
    }

    [Fact]
    public void CustomAnswersSurviveJsonAndRequireUnambiguousActions()
    {
        var spec = Choice("outing", "A Day Out", "Where?", Answer("park", "Park", "destination"),
            Answer("shops", "Shopping"), new("cancel")) with { PortraitBinding = "friend" };
        var panel = PanelDescription.FromJson(spec.ToJson());
        panel.Validate();
        var restored = PanelDescription.FromJson(panel.ToJson()).NativeDialog!;
        Assert.Equal("friend", restored.PortraitBinding);
        Assert.Equal(spec.Choice!.Buttons, restored.Choice!.Buttons);
        Assert.Throws<ArgumentException>(() => Choice("bad", "", "Choose").ToJson());
        Assert.Throws<ArgumentException>(() => Choice("bad", "", "Choose", Answer("a", "One"), Answer("a", "Two")).ToJson());
        Assert.Throws<ArgumentException>(() => Choice("bad", "", "Choose", Answer("a", 1)).ToJson());
        Assert.Throws<ArgumentException>(() => Choice("bad", "", "Choose", Answer("a", "A"), Answer("b", "B"),
            Answer("c", "C"), Answer("d", "D")).ToJson());
        Assert.Throws<ArgumentException>(() => (spec with { Illustration = "UIGraphics/example.bmp" }).ToJson());
        Assert.Throws<ArgumentException>(() => (Notice("bad", "", "Message") with { Illustration = "UIGraphics/../x.bmp" }).ToJson());
        Assert.Throws<ContentError>(() => PanelDescription.FromJson("""
            {"id":"a","title":"","choice":{"message":"Question","buttons":[{"action":"bad id","text":"Sure"}]}}
            """));
    }

    [Fact]
    public void SelectorsKeepTheOriginalOffsetsAndRejectDuplicateSlots()
    {
        var group = SelectorGroup(Selector("child", "Child", "child", "age"),
            Selector("adult", "Adult", "adult", "age"), Selector("woman", "Female", "female", "gender"));
        var spec = Window("appearance", "Create a Sim", 192, group);
        var panel = PanelDescription.FromJson(spec.ToJson());
        panel.Validate();
        Assert.Equal(panel.Elements.ToArray(), PanelDescription.FromJson(spec.ToPanelJson()).Elements.ToArray());
        var first = panel.Elements[0].Frame;
        var last = panel.Elements[2].Frame;
        Assert.Equal((92, 90), (first.Width, first.Height));
        Assert.Equal((93, 163), (last.X - first.X, last.Y - first.Y));
        Assert.Equal("age", panel.Elements[0].Binding);
        Assert.Throws<ArgumentException>(() => Window("bad", "Test", 200,
            SelectorGroup(Selector("one", "First", "male"), Selector("two", "Second", "male"))).ToJson());
        Assert.Throws<ArgumentException>(() => Window("bad", "Test", 200, Selector("one", "First", "unknown")).ToJson());
        Assert.Throws<ArgumentException>(() => Window("bad", "Test", 200, Selector("one", "First", "adult", glyph: "../test")).ToJson());
    }

    [Fact]
    public void DebossFollowsTheOutlineAndLightsTheLowerRight()
    {
        const int pad = SimsVectorUiKit.DebossPadding;
        foreach (int scale in new[] { 1, 4 })
        {
            var relief = SimsVectorUiKit.RenderDeboss(40, 40,
                (x, y) => MathF.Sqrt((x - 20) * (x - 20) + (y - 20) * (y - 20)) - 14, scale);
            Assert.Equal((40 + 2 * pad) * scale, relief.PixelWidth);
            int Pixel(int x, int y) => ((y + pad) * scale * relief.PixelWidth + (x + pad) * scale) * 4;
            Assert.Equal(0, relief.Rgba[Pixel(20, 20) + 3]);
            Assert.Equal(0, relief.Rgba[Pixel(2, 2) + 3]);
            Assert.True(relief.Rgba[Pixel(9, 9) + 3] > 150);
            Assert.True(relief.Rgba[Pixel(9, 9)] < 10);
            Assert.True(relief.Rgba[Pixel(31, 31)] > 160);
        }
    }

    [Fact]
    public void DebossIsStationaryAndDoesNotChangeTheControlFrame()
    {
        const string resource = "UIGraphics/CPanel/Buttons/Job.bmp";
        var icon = Icon("job", "Work", resource, 27, 30);
        var spec = Window("work", "Work", 190, Deboss(icon), Deboss(Selector("child", "Child", "child"), false));
        var panel = PanelDescription.FromJson(spec.ToJson());
        panel.Validate();
        Assert.Equal(panel.Elements.ToArray(), PanelDescription.FromJson(spec.ToPanelJson()).Elements.ToArray());
        Assert.True(panel.Elements[0].Deboss);
        Assert.False(panel.Elements[1].Deboss);
        Assert.Throws<ArgumentException>(() => Window("work", "Work", 190, Deboss(Label("text", "Hello"))).ToJson());
        if (TestGameLocator.Locate() is not { } game) return;
        var content = new GameContent(game);
        var ui = new OriginalPluginPanelOverlay("test", panel, content,
            new SimsBitmapFont(content.Read(ClassicPanelLayout.BodyFont)), new(), "OK");
        var canvas = new CGSize(800, 600);
        var area = ui.ElementRect(panel.Elements[0], canvas);
        const int pad = SimsVectorUiKit.DebossPadding;
        var outer = new CGRect(area.X - pad, area.Y - pad, 27 + 2 * pad, 30 + 2 * pad);
        var relief = ui.DrawItems(canvas).Single(d => d.Rect == outer);
        Assert.Contains(relief.Image.Texture.Pixels, p => p > 128);
        ui.Hover(new(area.MidX, area.MidY), canvas, 1);
        ui.Pressed = "job";
        var pressed = ui.DrawItems(canvas);
        Assert.Equal(relief, pressed.Single(d => d.Rect == outer));
        Assert.Equal(.25f, pressed.Single(d => d.Rect == area).UV.X);
        var child = ui.ElementRect(panel.Elements[1], canvas);
        Assert.DoesNotContain(pressed, d => d.Rect.Width == child.Width + 2 * pad && d.Rect.Height == child.Height + 2 * pad);
    }

    [InstalledTheory]
    [InlineData(false, 10)]
    [InlineData(true, 25)]
    public void PersonalityLightsKeepOriginalPitchAndBothEndpoints(bool pool, int count)
    {
        var game = E2E.E2EHarness.RequireGameDir();
        var content = new GameContent(game);
        var meters = SimsVectorUiKit.PersonalityMeters.For(content);
        int width = count * 6 - 1;
        foreach (int value in new[] { -1, 0, 1, 4, count - 1, count, count + 1 })
        {
            var original = meters.Frame(value, pool, false);
            var sharp = meters.Frame(value, pool, true);
            Assert.Equal(new CGSize(width, 25), original.Size);
            Assert.Equal(original.Size, sharp.Size);
            Assert.Equal(width * 4, sharp.Texture.Width);
            for (int i = 0; i < count; i++)
            {
                int x = i * 6 + 2;
                int center = (50 * sharp.Texture.Width + x * 4 + 2) * 4;
                int source = (12 * width + x) * 4;
                Assert.Equal(i < value ? 255 : 41, original.Texture.Pixels[source + 1]);
                Assert.Equal(original.Texture.Pixels[source + 1], sharp.Texture.Pixels[center + 1]);
                Assert.Equal(255, sharp.Texture.Pixels[center + 3]);
                Assert.Equal(0, sharp.Texture.Pixels[(x - 2) * 16 + 3]);
                if (i + 1 < count) Assert.Equal(0, sharp.Texture.Pixels[center + 3 * 16 + 3]);
            }
        }
    }

    [InstalledTheory]
    [InlineData(259, 43, 284, 42)]
    [InlineData(79, 118, 225, 206)]
    [InlineData(104, 329, 175, 48)]
    [InlineData(12, 418, 776, 106)]
    public void CreationWellsMatchInstalledEdgesAndBothReflections(int left, int top, int width, int height)
    {
        var game = E2E.E2EHarness.RequireGameDir();
        var content = new GameContent(game);
        var source = new SimsBitmap(content.Read("UIGraphics/Nbhd/CreateACharBack.bmp"));
        var backing = SimsVectorUiKit.CreationWells.Background.Texture;
        var wells = new SimsVectorUiKit.CreationWells(content);
        bool name = top == 43;
        var sharp = wells.Frame("sample", width, height, true, name).Texture;
        var bitmap = wells.Frame("sample", width, height, false, name).Texture;
        Assert.Equal((width * 4, height * 4), (sharp.Width, sharp.Height));
        Assert.Equal(0, sharp.Pixels[3]);
        Assert.Equal(57, bitmap.Pixels[((height / 2) * width + width / 2) * 4 + 2]);
        var error = new double[3];
        var count = new int[3];
        var peak = new double[2];
        for (int y = 0; y < height; y++)
        for (int x = 0; x < width; x++)
        {
            if (Math.Min(x, width - x - 1) >= 10 && Math.Min(y, height - y - 1) >= 10) continue;
            int region = x < 20 && y < 10 ? 0 : x >= width - 20 && y >= height - 10 ? 1 : 2;
            int sourceOffset = ((top + y) * source.Width + left + x) * 4;
            int dest = (y * width + x) * 4;
            for (int c = 0; c < 3; c++)
            {
                byte expected = source.Rgba[sourceOffset + c];
                if (bitmap.Pixels[dest + 3] != 0) Assert.Equal(expected, bitmap.Pixels[dest + c]);
                double value = 0;
                for (int dy = 0; dy < 4; dy++)
                for (int dx = 0; dx < 4; dx++)
                {
                    int i = ((y * 4 + dy) * sharp.Width + x * 4 + dx) * 4;
                    int b = (((top + y) * 4 + dy) * backing.Width + (left + x) * 4 + dx) * 4;
                    float background = SpritePixels.DecodeSrgb(backing.Pixels[b + c]);
                    float color = SpritePixels.DecodeSrgb(sharp.Pixels[i + c]);
                    value += SpritePixels.EncodeSrgb(color + (1 - sharp.Pixels[i + 3] / 255f) * background) / 16.0;
                }
                if (region < 2 && c == 0) peak[region] = Math.Max(peak[region], value);
                error[region] += Math.Abs(expected - value);
                count[region]++;
            }
        }
        Assert.InRange(peak[0], 205, 245);
        Assert.InRange(peak[1], 135, 165);
        for (int i = 0; i < 3; i++)
            Assert.True(error[i] / count[i] < (i == 2 ? 6 : 12), $"Region {i} mean channel error {error[i] / count[i]:F2}");
    }

    [Fact]
    public void ButtonPresetsShareDimensionsInScreensRowsAndGrids()
    {
        var back = Button("back", "Back", ButtonSize.Compact);
        var ok = Button("ok", "OK", ButtonSize.Standard);
        var done = Button("done", "Done", ButtonSize.Large);
        var screen = Screen("sizes", "Button sizes", back.At(50, 20), ok.At(180, 20), done.At(300, 20));
        foreach (var spec in new[] { screen, Window("rows", "Rows", 480, Row(back, ok, done)),
            Window("grid", "Grid", 680, Grid(3, back, ok, done)) })
        {
            var panel = PanelDescription.FromJson(spec.ToJson());
            panel.Validate();
            Assert.Equal(panel.Elements.ToArray(), PanelDescription.FromJson(spec.ToPanelJson()).Elements.ToArray());
            Assert.Equal(new[] { (65, 33), (100, 33), (200, 62) }, panel.Elements.Select(e => (e.Frame.Width, e.Frame.Height)));
            Assert.Equal(new ButtonSize?[] { ButtonSize.Compact, ButtonSize.Standard, ButtonSize.Large }, panel.Elements.Select(e => e.Size));
        }
        Assert.Equal(65, ButtonMetrics(ButtonSize.Compact).Fit(20));
        Assert.Equal(100, ButtonMetrics(ButtonSize.Standard).Fit(40));
        Assert.Equal(114, ButtonMetrics(ButtonSize.Large).Fit(44));
        foreach (var bad in new[] { back with { Height = 32 }, ok with { Width = 99 }, done with { Width = 109 },
            Label("bad", "Bad") with { Size = ButtonSize.Large } })
            Assert.Throws<ArgumentException>(() => Window("bad", "Test", 320, bad).Arrange());
        Assert.Throws<ArgumentOutOfRangeException>(() => ButtonMetrics((ButtonSize)99));
    }

    [InstalledTheory]
    [InlineData(ButtonSize.Compact)]
    [InlineData(ButtonSize.Standard)]
    [InlineData(ButtonSize.Large)]
    public void ButtonPresetUsesTheSameStateAndActionBindings(ButtonSize size)
    {
        var game = E2E.E2EHarness.RequireGameDir();
        var panel = PanelDescription.FromJson(Window("actions", "Actions", 320,
            Button("back", "Back", size, "leave", "ready")).ToJson());
        var content = new GameContent(game);
        var ui = new OriginalPluginPanelOverlay("test", panel, content,
            new SimsBitmapFont(content.Read(ClassicPanelLayout.BodyFont)), new(), "OK");
        var canvas = new CGSize(800, 600);
        var element = Assert.Single(panel.Elements);
        var area = ui.ElementRect(element, canvas);
        var center = new CGPoint(area.MidX, area.MidY);
        var values = new Dictionary<string, string> { ["ready"] = "disabled" };
        ui.Update(values);
        Assert.Equal("Back", panel.DisplayText(element, values));
        Assert.False(ui.BeginSelectorPress(center, canvas, 1));
        Assert.IsType<OriginalPluginPanelOverlay.Hit.Inside>(ui.HitTest(center, canvas, 1));
        ui.Update(new Dictionary<string, string> { ["ready"] = "enabled" });
        Assert.True(ui.BeginSelectorPress(center, canvas, 1));
        Assert.Equal("leave", Assert.IsType<OriginalPluginPanelOverlay.Hit.Action>(ui.HitTest(center, canvas, 1)).Value);
    }

    [Fact]
    public void SelectAFamilyUsesTheSharedScreenAndFitsLocalizedCancel()
    {
        var spec = OriginalFamilyPickerLayout.Definition(44, FamilyOption("family", "Family", "member"));
        var panel = PanelDescription.FromJson(spec.ToJson());
        panel.Validate();
        var cancel = panel.Elements.Single(e => e.Id == "cancel");
        Assert.Equal(ButtonSize.Large, cancel.Size);
        Assert.Equal((143, 529, 114, 62), (cancel.Frame.X, cancel.Frame.Y, cancel.Frame.Width, cancel.Frame.Height));
        Assert.Equal(200, OriginalFamilyPickerLayout.CancelButtonRect(96).MidX);
        Assert.Equal(OriginalFamilyPickerLayout.AddRect.X, panel.Elements.Single(e => e.Id == "add").Frame.X);
        Assert.Equal(OriginalFamilyPickerLayout.RowOrigin.Y, panel.Elements.Single(e => e.Id == "household").Frame.Y);
    }

    [Fact]
    public void CreationButtonsKeepTheirFixedHeightAndSendOnlyEnabledActions()
    {
        var spec = Window("actions", "Create a Family", 438,
            Row(CreationButton("done", "Done", "accept", "ready"), CreationButton("cancel", "Cancel")));
        var panel = PanelDescription.FromJson(spec.ToJson());
        panel.Validate();
        Assert.Equal(panel.Elements.ToArray(), PanelDescription.FromJson(spec.ToPanelJson()).Elements.ToArray());
        var done = panel.Elements[0];
        Assert.Equal((200, 62), (done.Frame.Width, done.Frame.Height));
        Assert.Equal("cancel", panel.Elements[1].Action);
        Assert.Throws<ArgumentException>(() => Window("bad", "Test", 141, CreationButton("ok", "Done")).ToJson());
        Assert.Throws<ArgumentException>(() => Window("bad", "Test", 232, CreationButton("ok", "Done") with { Height = 33 }).ToJson());
        if (TestGameLocator.Locate() is not { } game) return;
        var content = new GameContent(game);
        var ui = new OriginalPluginPanelOverlay("test", panel, content,
            new SimsBitmapFont(content.Read(ClassicPanelLayout.BodyFont)), new(), "OK");
        var canvas = new CGSize(800, 600);
        var area = ui.ElementRect(done, canvas);
        var center = new CGPoint(area.MidX, area.MidY);
        var corner = new CGPoint(area.X + 3, area.Y + 3);
        ui.Update(new Dictionary<string, string> { ["ready"] = "disabled" });
        Assert.Equal("Done", panel.DisplayText(done, new Dictionary<string, string> { ["ready"] = "disabled" }));
        Assert.False(ui.BeginSelectorPress(center, canvas, 1));
        Assert.IsType<OriginalPluginPanelOverlay.Hit.Inside>(ui.HitTest(center, canvas, 1));
        ui.Update(new Dictionary<string, string> { ["ready"] = "enabled" });
        Assert.False(ui.BeginSelectorPress(corner, canvas, 1));
        Assert.True(ui.BeginSelectorPress(center, canvas, 1));
        Assert.Equal("accept", Assert.IsType<OriginalPluginPanelOverlay.Hit.Action>(ui.HitTest(center, canvas, 1)).Value);
        Assert.Equal(.25f, ui.DrawItems(canvas).Single(d => d.Rect == area).UV.X);
        ui.Hover(corner, canvas, 1);
        Assert.Equal(0f, ui.DrawItems(canvas).Single(d => d.Rect == area).UV.X);
    }

    [InstalledFact]
    public void CreationButtonsKeepTheSocketFixedAndFollowTheInstalledReflections()
    {
        var game = E2E.E2EHarness.RequireGameDir();
        var content = new GameContent(game);
        var source = new SimsBitmap(content.Read("UIGraphics/Nbhd/NbhdTileBtn.bmp"));
        var button = new SimsVectorUiKit.CreationButton(content, new());
        var sharp = button.Strip(200, true).Texture;
        var bitmap = button.Strip(200, false).Texture;
        Assert.Equal((3200, 248), (sharp.Width, sharp.Height));
        Assert.Equal((800, 62), (bitmap.Width, bitmap.Height));
        for (int state = 0; state < 4; state++)
        {
            double error = 0, outline = 0;
            int samples = 0;
            for (int y = 0; y < 62; y++)
            for (int x = 0; x < 91; x++)
            {
                int dx = state * 200 + (x <= 45 ? x : x + 109);
                int original = (y * 364 + state * 91 + x) * 4;
                int index = (y * bitmap.Width + dx) * 4;
                for (int c = 0; c < 4; c++)
                {
                    if (bitmap.Pixels[index + 3] != 0)
                        Assert.Equal(source.Rgba[original + c], bitmap.Pixels[index + c]);
                    double sum = 0;
                    for (int j = 0; j < 4; j++)
                    for (int i = 0; i < 4; i++)
                        sum += sharp.Pixels[((4 * y + j) * sharp.Width + 4 * dx + i) * 4 + c] / 16d;
                    if (c == 3) outline += Math.Abs(bitmap.Pixels[index + c] - sum) / 255;
                    else if (bitmap.Pixels[index + 3] == 255)
                    {
                        error += Math.Abs(bitmap.Pixels[index + c] - sum);
                        samples++;
                    }
                }
            }
            Assert.InRange(outline, 0, 110);
            Assert.InRange(error / samples, 0, 7);
            int Red(int x, int y) => sharp.Pixels[((y * 4 + 2) * sharp.Width + state * 800 + x * 4 + 2) * 4];
            int shift = state == 1 ? 2 : 0;
            Assert.InRange(Red(100, 6 + shift), 60, 85);
            Assert.True(Red(30 + shift, 12 + shift) > 180);
            Assert.True(Enumerable.Range(190, 5).Max(x => Red(x, 32)) > 140);
            Assert.Equal(0, Red(100, 25));
        }
    }

    [InstalledFact]
    public void CreationButtonsCancelOnDragOutsideAtFractionalScale()
    {
        var game = E2E.E2EHarness.RequireGameDir();
        var creation = new OriginalHouseholdCreationOverlay(new GameContent(game), new());
        var canvas = new CGSize(1300, 900);
        var cancel = new CGPoint(950, 840);
        var corner = new CGPoint(803, 798);
        foreach (bool sim in new[] { false, true })
        {
            if (sim) creation.ShowSimPreview();
            Assert.False(creation.BeginSelectorPress(new(350, 840), canvas, false));
            Assert.False(creation.BeginSelectorPress(corner, canvas, false));
            Assert.True(creation.BeginSelectorPress(cancel, canvas, false));
            Assert.False(creation.EndSelectorPress(corner, canvas, false));
            Assert.True(creation.BeginSelectorPress(cancel, canvas, false));
            Assert.True(creation.EndSelectorPress(cancel, canvas, false));
        }
    }

    [Fact]
    public void PreviewWellPreservesTheRimAndPositionsChildrenInsideIt()
    {
        var spec = Window("preview", "Choose", 223, PreviewWell("stage",
            Row(FramedPortrait("first"), FramedPortrait("second"), FramedPortrait("third"))));
        var panel = PanelDescription.FromJson(spec.ToJson());
        panel.Validate();
        Assert.Equal(panel.Elements.ToArray(), PanelDescription.FromJson(spec.ToPanelJson()).Elements.ToArray());
        var frame = panel.Elements[0].Frame;
        Assert.Equal((191, 87), (frame.Width, frame.Height));
        Assert.Equal(frame.X + 22, panel.Elements[1].Frame.X);
        Assert.Equal(frame.Y + 22, panel.Elements[1].Frame.Y);
        Assert.Equal(frame.X + 191 - 22 - 45, panel.Elements[3].Frame.X);
        Assert.Throws<ArgumentException>(() => Window("bad", "Test", 200, PreviewWell("empty")).ToJson());
        Assert.Throws<ArgumentException>(() => Window("bad", "Test", 200,
            PreviewWell("small", FramedPortrait("face")) with { Width = 88 }).ToJson());
        if (TestGameLocator.Locate() is not { } game) return;
        var content = new GameContent(game);
        var source = new SimsBitmap(content.Read("UIGraphics/Nbhd/CreateACharBack.bmp"));
        var wells = new SimsVectorUiKit.CreationWells(content);
        var bitmap = wells.Frame("stage", 212, 295, false, preview: true).Texture;
        var sharp = wells.Frame("stage", 212, 295, true, preview: true).Texture;
        Assert.Equal((848, 1180), (sharp.Width, sharp.Height));
        foreach (int y in new[] { 15, 16, 20, 52, 124, 230, 279, 280, 282 })
        for (int c = 0; c < 3; c++)
        {
            double expected = 0, actual = 0;
            for (int x = 40; x < 170; x++)
            {
                byte sample = source.Rgba[((100 + y) * 800 + 559 + x) * 4 + c];
                Assert.Equal(sample, bitmap.Pixels[(y * 212 + x) * 4 + c]);
                expected += sample;
                for (int u = 0; u < 4; u++)
                for (int v = 0; v < 4; v++)
                    actual += sharp.Pixels[((4 * y + v) * sharp.Width + 4 * x + u) * 4 + c] / 16d;
            }
            Assert.InRange(Math.Abs(actual - expected) / 130, 0, 9);
        }
    }

    [Fact]
    public void CreationScreensUseTheSameControlsInCSharpJsonAndTheLiveEditor()
    {
        foreach (var layout in new[] { HouseholdCreationLayout.Sim, HouseholdCreationLayout.Family })
        {
            var spec = layout.Definition;
            var panel = PanelDescription.FromJson(spec.ToJson());
            panel.Validate();
            Assert.True(panel.FullScreen);
            Assert.Equal(new PanelDescription.Rect(0, 0, 800, 600), panel.ContentArea);
            Assert.Equal(panel.Elements.ToArray(), PanelDescription.FromJson(spec.ToPanelJson()).Elements.ToArray());
            foreach (var element in panel.Elements)
                Assert.Equal(layout[element.Id], element.Frame.CGRect);
            Assert.Equal(new PluginLabelStyle(16, "center", "top"), panel.Elements.Single(e => e.Id == "heading").LabelStyle);
            Assert.Equal(new CGRect(100, 529, 200, 62), layout["done"]);
            Assert.Equal(new CGRect(500, 529, 200, 62), layout["cancel"]);
        }
        Assert.Equal(8, HouseholdCreationLayout.Family.Portraits.Length);
        Assert.Equal(5, HouseholdCreationLayout.Sim.Rows.Length);
        Assert.Throws<ArgumentException>(() => Screen("bad", "Test", Button("save", "Save").At(0, 568)).Arrange());
        Assert.Throws<ArgumentException>(() => Screen("bad", "Test", Label("a", "A", 13).At(0, 0, 80, 20)).Arrange());
        Assert.Throws<ArgumentException>(() => (Screen("bad", "Test") with { Hud = true }).Arrange());
        if (TestGameLocator.Locate() is not { } game) return;
        var content = new GameContent(game);
        var live = new OriginalHouseholdCreationOverlay(content, new());
        var canvas = new CGSize(1200, 900);
        foreach (var page in new[] { HouseholdCreationLayout.Family, HouseholdCreationLayout.Sim })
        {
            if (page == HouseholdCreationLayout.Sim) live.ShowSimPreview();
            var controls = live.Controls(canvas);
            var draws = live.DrawItems(canvas);
            foreach (var area in page.Buttons.Select(b => b.Rect).Append(page["done"]).Append(page["cancel"]))
            {
                var rect = new CGRect(area.X * 1.5, area.Y * 1.5, area.Width * 1.5, area.Height * 1.5);
                Assert.Contains(controls, c => c.Rect == rect);
                Assert.Contains(draws, d => d.Rect == rect);
            }
        }
        Assert.Equal(new CGRect(855, 165, 294, 382.5), live.AppearancePreviewRect(canvas));
    }

    [InstalledFact]
    public void CreationPagesShareTheSharpBackdropAndPlacePreviewsAfterTheWells()
    {
        var game = E2E.E2EHarness.RequireGameDir();
        var content = new GameContent(game);
        bool original = SimsBitmapFont.SharpTextEnabled;
        try
        {
            SimsBitmapFont.SharpTextEnabled = true;
            var creation = new OriginalHouseholdCreationOverlay(content, new());
            var canvas = new CGSize(1200, 900);
            var family = creation.DrawItems(canvas, 1.5f, out int headLayer);
            Assert.Equal(new CGRect(105, 150, 777, 469.5), family[headLayer].Rect);
            creation.ShowSimPreview();
            var sim = creation.DrawItems(canvas, 1.5f, out int figureLayer);
            Assert.Equal(new CGRect(838.5, 150, 318, 442.5), sim[figureLayer].Rect);
            var surface = sim[0].Image.Texture;
            Assert.Same(surface, family[0].Image.Texture);
            Assert.Equal((3200, 2400), (surface.Width, surface.Height));
            SimsBitmapFont.SharpTextEnabled = false;
            var installed = creation.DrawItems(canvas, 1.5f, out int bitmapLayer);
            Assert.Equal(0, bitmapLayer);
            var bitmap = installed[0].Image.Texture;
            Assert.Equal((800, 600), (bitmap.Width, bitmap.Height));
            foreach (var (left, top, width, height) in new[] { (0, 0, 10, 10), (300, 0, 64, 10), (12, 72, 40, 8),
                (650, 400, 40, 8), (790, 445, 10, 64), (220, 590, 64, 10) })
            for (int c = 0; c < 3; c++)
            {
                double error = 0;
                for (int x = left; x < left + width; x++)
                for (int y = top; y < top + height; y++)
                {
                    double mean = 0;
                    for (int u = 0; u < 4; u++)
                    for (int v = 0; v < 4; v++)
                        mean += surface.Pixels[((4 * y + v) * surface.Width + 4 * x + u) * 4 + c] / 16d;
                    error += Math.Abs(mean - bitmap.Pixels[(y * 800 + x) * 4 + c]);
                }
                Assert.InRange(error / (width * height), 0, left == 0 ? 9 : 5);
            }
        }
        finally { SimsBitmapFont.SharpTextEnabled = original; }
    }

    [InstalledFact]
    public void NameEditorReplacesWholeGraphemesAndAppliesLimitsAfterSelection()
    {
        var game = E2E.E2EHarness.RequireGameDir();
        var content = new GameContent(game);
        var font = new SimsBitmapFont(content.Read("UIGraphics/Fonts/variablesans_10.ffn"));
        var editor = new SingleLineEditor(font, new());
        editor.Reset("Jose\u0301", HouseholdCreationRequest.TextField.FirstName);
        editor.Handle(new Key.Left(), true, false);
        Assert.Equal("e\u0301", editor.Selected);
        Assert.True(editor.Insert("é"));
        Assert.Equal("José", editor.Text);
        editor.Handle(new Key.Backspace(), false, false);
        Assert.Equal("Jos", editor.Text);
        editor.Reset(new string('A', 24), HouseholdCreationRequest.TextField.FamilyName);
        Assert.False(editor.Insert("B"));
        editor.Handle(new Key.Left(), true, false);
        Assert.False(editor.Insert("/"));
        Assert.False(editor.Insert("é"));
        Assert.Equal("A", editor.Selected);
        Assert.True(editor.Insert("B"));
        Assert.Equal(new string('A', 23) + "B", editor.Text);
        editor.Handle(new Key.Character("a"), false, true);
        Assert.Equal(editor.Text, editor.Selected);
        editor.Handle(new Key.Delete(), false, false);
        Assert.Empty(editor.Text);
        editor.Reset(new string('W', 25), HouseholdCreationRequest.TextField.FirstName);
        Assert.False(editor.Insert("A"));
        var bounds = new CGRect(20, 10, 80, 25);
        var parts = new List<OriginalGameplayOverlay.Part>();
        editor.Draw(bounds, parts.Add);
        Assert.NotEmpty(parts);
        Assert.All(parts, p => Assert.True(p.Rect.X >= bounds.X && p.Rect.MaxX <= bounds.MaxX));
        editor.Handle(new Key.Home(), false, false);
        editor.Handle(new Key.Right(), true, false);
        Assert.Equal("W", editor.Selected);
    }

    [Fact]
    public void NameFieldsPreserveOriginalHeightAndCommitOnlyAcceptedEdits()
    {
        var spec = Window("names", "Names", 316, NameField("first"), NameField("last"));
        var panel = PanelDescription.FromJson(spec.ToJson());
        panel.Validate();
        Assert.Equal(panel.Elements.ToArray(), PanelDescription.FromJson(spec.ToPanelJson()).Elements.ToArray());
        var first = panel.Elements[0];
        Assert.Equal((284, 42, "first", "first"), (first.Frame.Width, first.Frame.Height, first.Action, first.Binding));
        Assert.Throws<ArgumentException>(() => Window("bad", "Test", 300, NameField("bad") with { Height = 22 }).ToJson());
        Assert.Throws<ArgumentException>(() => Hud("bad", "Test", 300, NameField("bad")).ToJson());
        if (TestGameLocator.Locate() is not { } game) return;
        var content = new GameContent(game);
        var font = new SimsBitmapFont(content.Read("UIGraphics/Fonts/variablesans_10.ffn"));
        var ui = new OriginalPluginPanelOverlay("test", panel, content, font, new(), "OK");
        var canvas = new CGSize(800, 600);
        var changes = new List<(string, string)>();
        ui.Changed += (id, value) => changes.Add((id, value));
        ui.Update(new Dictionary<string, string> { ["first"] = "Isabella", ["last"] = "Goth" });
        var field = ui.ElementRect(first, canvas);
        var begin = new CGPoint(field.X + 20, field.MidY);
        Assert.True(ui.BeginInput(begin, canvas));
        Assert.True(ui.Dragging);
        ui.Slide(new(begin.X + font.TextWidth("Isa"), begin.Y), canvas, true);
        Assert.False(ui.Dragging);
        Assert.Contains(ui.DrawItems(canvas), d => d.Rect.X == begin.X && d.Rect.Width == font.TextWidth("Isa"));
        ui.Insert("B");
        ui.EditKey(new Key.Delete());
        ui.EditKey(new Key.Tab());
        Assert.Equal(("first", "Bella"), Assert.Single(changes));
        ui.EditKey(new Key.Home());
        ui.EditKey(new Key.End(), extend: true);
        ui.Insert("Cancelled");
        ui.EditKey(new Key.Escape());
        Assert.False(ui.Editing);
        Assert.Single(changes);
    }

    [Fact]
    public void WellsFollowWrappedLabelsAndKeepNestedControlsInteractive()
    {
        var spec = Window("sample", "Personality", 257,
            Well("details", Label("caption", "Neat", "info"), Row(Label("tidy", "Neat"), PersonalityMeter("neat", "assign"))),
            Well("tray", PointPool("remaining")) with { Width = 175 });
        var panel = PanelDescription.FromJson(spec.ToJson());
        panel.Validate();
        Assert.Equal(panel.Elements.ToArray(), PanelDescription.FromJson(spec.ToPanelJson()).Elements.ToArray());
        var tray = panel.Elements[4];
        Assert.Equal((41, 175, 48), (tray.Frame.X, tray.Frame.Width, tray.Frame.Height));
        Assert.Equal(tray.Frame.X + 13, panel.Elements[5].Frame.X);
        Assert.Throws<ArgumentException>(() => Window("bad", "Test", 200, Well("empty")).ToJson());
        Assert.Throws<ArgumentException>(() => Window("bad", "Test", 200, Well("box", Label("box", "Repeat"))).ToJson());
        Assert.Throws<ArgumentException>(() => Window("bad", "Test", 200, Well("box", PointPool("p")) with { Width = 174 }).ToJson());
        if (TestGameLocator.Locate() is not { } game) return;
        var content = new GameContent(game);
        var ui = new OriginalPluginPanelOverlay("test", panel, content,
            new SimsBitmapFont(content.Read(ClassicPanelLayout.BodyFont)), new(), "OK");
        var canvas = new CGSize(800, 600);
        var first = panel.Elements[0];
        var compact = ui.ElementRect(first, canvas);
        ui.Update(new Dictionary<string, string> { ["info"] = string.Join(" ", Enumerable.Repeat("Room to grow.", 10)), ["neat"] = "5" });
        var box = ui.ElementRect(first, canvas);
        Assert.True(box.Height > compact.Height);
        Assert.Equal(box.MaxY + Gap, ui.ElementRect(tray, canvas).Y);
        var meter = ui.ElementRect(panel.Elements[3], canvas);
        Assert.Equal(meter.MaxY + 10, box.MaxY);
        var parts = ui.DrawItems(canvas).ToList();
        Assert.True(parts.FindIndex(d => d.Rect == box) >= 0);
        Assert.True(parts.FindIndex(d => d.Rect == box) < parts.FindIndex(d => d.Rect == meter));
        var events = new List<(string, string)>();
        ui.Changed += (id, value) => events.Add((id, value));
        Assert.False(ui.BeginInput(new(box.X + 2, box.Y + 2), canvas));
        Assert.True(ui.BeginInput(new(meter.X + 30, meter.MidY), canvas));
        Assert.Equal(("assign", "6"), Assert.Single(events));
    }

    [Fact]
    public void PersonalityMetersChangeOnePointAtATimeAndRespectBindings()
    {
        var spec = Window("traits", "Personality", 192, Row(Label("tidy", "Neat"), PersonalityMeter("neat", "assign")),
            PersonalityMeter("nice"), PointPool("remaining"));
        var panel = PanelDescription.FromJson(spec.ToJson());
        panel.Validate();
        Assert.Equal(59, panel.Elements[1].Frame.Width);
        Assert.Equal(149, panel.Elements[3].Frame.Width);
        Assert.Equal("assign", panel.Elements[1].Action);
        Assert.Throws<ArgumentException>(() => Window("bad", "Test", 192, PointPool("pool") with { Action = "edit" }).ToJson());
        if (TestGameLocator.Locate() is not { } game) return;
        var content = new GameContent(game);
        var ui = new OriginalPluginPanelOverlay("test", panel, content,
            new SimsBitmapFont(content.Read(ClassicPanelLayout.BodyFont)), new(), "OK");
        var canvas = new CGSize(800, 600);
        var area = ui.ElementRect(panel.Elements[1], canvas);
        var events = new List<(string, string)>();
        ui.Changed += (id, value) => events.Add((id, value));
        ui.Update(new Dictionary<string, string> { ["neat"] = "5" });
        Assert.True(ui.BeginInput(new(area.X + 28, area.MidY), canvas));
        Assert.True(ui.BeginInput(new(area.X + 30, area.MidY), canvas));
        Assert.Equal(new[] { ("assign", "4"), ("assign", "6") }, events);
        foreach (int index in new[] { 2, 3 })
        {
            var readOnly = ui.ElementRect(panel.Elements[index], canvas);
            Assert.False(ui.BeginInput(new(readOnly.MidX, readOnly.MidY), canvas));
        }
    }

    [InstalledTheory]
    [InlineData("left")]
    [InlineData("right")]
    public void AppearanceArrowFramesMatchInstalledArtOnBlue(string direction)
    {
        var game = E2E.E2EHarness.RequireGameDir();
        var content = new GameContent(game);
        var reference = SimsVectorUiKit.AppearanceArrow(content, new(), direction, false);
        var sharp = SimsVectorUiKit.AppearanceArrow(content, new(), direction, true);
        Assert.Equal(reference.Size, sharp.Size);
        Assert.Equal(72 * 4, sharp.Texture.Width);
        Assert.Equal(34 * 4, sharp.Texture.Height);

        static double OnBlue(byte[] pixels, int i, int channel)
        {
            int blue = channel switch { 0 => 40, 1 => 48, _ => 107 };
            double alpha = pixels[i + 3] / 255.0;
            return Math.Sqrt(Math.Pow(pixels[i + channel], 2) + blue * blue * (1 - alpha));
        }

        for (int state = 0; state < 4; state++)
        {
            double error = 0;
            int samples = 0, outline = 0;
            for (int y = 0; y < 34; y++)
            for (int x = state * 18; x < (state + 1) * 18; x++)
            for (int channel = 0; channel < 3; channel++)
            {
                double target = OnBlue(reference.Texture.Pixels, (72 * y + x) * 4, channel);
                double actual = 0;
                for (int dy = 0; dy < 4; dy++)
                for (int dx = 0; dx < 4; dx++)
                    actual += OnBlue(sharp.Texture.Pixels, ((y * 4 + dy) * sharp.Texture.Width + x * 4 + dx) * 4, channel) / 16;
                if (channel == 1 && (actual > 90) != (target > 90)) outline++;
                if (reference.Texture.Pixels[(72 * y + x) * 4 + 3] == 0 && Math.Abs(actual - target) < .1) continue;
                error += Math.Abs(actual - target);
                samples++;
            }
            Assert.True(outline <= 8 && error / samples < 8,
                $"{direction} frame {state} outline differs at {outline} pixels, mean RGB difference {error / samples:F2}");
        }
    }

    [Fact]
    public void AppearanceArrowsKeepTheirSlotsAndActions()
    {
        var spec = Window("looks", "Choose a style", 192,
            Row(Arrow("previous", "Previous style", "left", "arrows"), Label("style", "Everyday clothing"),
                Arrow("next", "Next style", "right", "arrows")));
        var panel = PanelDescription.FromJson(spec.ToJson());
        panel.Validate();
        var next = panel.Elements[2];
        Assert.Equal("right", next.Direction);
        Assert.Equal(18, next.Frame.Width);
        Assert.Equal(34, next.Frame.Height);
        Assert.Equal(next.Frame, PanelDescription.FromJson(spec.ToPanelJson()).Elements[2].Frame);
        Assert.Throws<ArgumentException>(() => Window("bad", "Test", 192, Arrow("x", "Next", "up")).ToJson());
        Assert.Throws<ArgumentException>(() => Window("bad", "Test", 192, Arrow("x", "Next", "left") with { Width = 36 }).ToJson());
        if (TestGameLocator.Locate() is not { } game) return;
        var content = new GameContent(game);
        var ui = new OriginalPluginPanelOverlay("test", panel, content,
            new SimsBitmapFont(content.Read(ClassicPanelLayout.BodyFont)), new(), "OK");
        var canvas = new CGSize(800, 600);
        var area = ui.ElementRect(next, canvas);
        var corner = new CGPoint(area.X + 1, area.Y + 1);
        float State() => ui.DrawItems(canvas).Single(d => d.Rect == area).UV.X;
        Assert.Equal("next", Assert.IsType<OriginalPluginPanelOverlay.Hit.Action>(ui.HitTest(corner, canvas, 1)).Value);
        Assert.True(ui.BeginSelectorPress(corner, canvas, 1));
        Assert.Equal(.25f, State());
        ui.Hover(new(0, 0), canvas, 1);
        Assert.Equal(0f, State());
        ui.Pressed = null;
        ui.Update(new Dictionary<string, string> { ["arrows"] = "disabled" });
        Assert.False(ui.BeginSelectorPress(corner, canvas, 1));
        Assert.Equal(.75f, State());
        Assert.IsType<OriginalPluginPanelOverlay.Hit.Inside>(ui.HitTest(corner, canvas, 1));
        Assert.Equal("Next style", panel.DisplayText(next, new Dictionary<string, string> { ["arrows"] = "disabled" }));
    }

    [InstalledTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void OutfitArrowsCancelOffTargetAndDisableForSingleChoices(bool pet)
    {
        var game = E2E.E2EHarness.RequireGameDir();
        var content = new GameContent(game);
        var font = new SimsBitmapFont(content.Read(ClassicPanelLayout.BodyFont));
        var canvas = new CGSize(800, 600);
        OriginalOutfitPickerOverlay Picker(params string[] names) =>
            new("test", pet, names, content, font, new(), new OriginalUIStrings(content));
        var ui = Picker("A", "B");
        var area = ui.Controls(canvas)[1].Rect;
        var point = new CGPoint(area.MidX, area.MidY);
        float State() => ui.DrawItems(canvas).Single(d => d.Rect == area).UV.X;
        ui.Hover(point, canvas);
        Assert.Equal(.5f, State());
        Assert.True(ui.BeginArrowPress(point, canvas));
        Assert.Equal(.25f, State());
        Assert.False(ui.EndArrowPress(new(0, 0), canvas));
        Assert.Equal(0f, State());
        Assert.True(ui.BeginArrowPress(point, canvas));
        Assert.True(ui.EndArrowPress(point, canvas));
        Assert.IsType<OriginalOutfitPickerOverlay.Action.Next>(ui.Click(point, canvas));
        ui = Picker("A");
        Assert.False(ui.BeginArrowPress(point, canvas));
        Assert.Null(ui.Click(point, canvas));
        Assert.Null(ui.Key("\uf703"));
        Assert.Equal(.75f, State());
    }

    [InstalledFact]
    public void FamilySymbolsKeepTheirFineDetailsInEveryState()
    {
        var game = E2E.E2EHarness.RequireGameDir();
        var content = new GameContent(game);
        var add = SimsVectorUiKit.SelectorStrip(content, new(), "addPerson", null, true).Texture;
        var edit = SimsVectorUiKit.SelectorStrip(content, new(), "editPerson", null, true).Texture;
        var delete = SimsVectorUiKit.SelectorStrip(content, new(), "deletePerson", null, true).Texture;
        for (int state = 0; state < 4; state++)
        {
            int shift = state == 1 ? 8 : 0;
            bool Ink(UITexture texture, double x, double y)
            {
                int i = ((int)(4 * y) + shift) * texture.Width + state * texture.Width / 4 + shift + (int)(4 * x);
                return texture.Pixels[i * 4 + 1] > (state == 3 ? 126 : 156);
            }
            Assert.True(Ink(add, 72, 39));
            Assert.True(Ink(add, 60, 51));
            Assert.False(Ink(add, 60, 39));
            Assert.True(Ink(delete, 92, 33));
            Assert.True(Ink(delete, 96, 65));
            Assert.False(Ink(delete, 98.75, 65));
            Assert.True(Ink(delete, 101, 65));
            Assert.False(Ink(edit, 34, 17));
            Assert.False(Ink(edit, 46, 49));
            Assert.True(Ink(edit, 48.75, 46.75));
            int lines = 0;
            bool previous = false;
            for (int i = 68 * 4; i < 84 * 4; i++)
            {
                bool ink = Ink(edit, i / 4.0, 24.5);
                if (ink && !previous) lines++;
                previous = ink;
            }
            Assert.Equal(3, lines);
        }
    }

    [InstalledFact]
    public void PortraitRimsFollowInstalledPeopleTemplateAndPreserveLiveHeadOpening()
    {
        var game = E2E.E2EHarness.RequireGameDir();
        var sheet = new SimsBitmap(new GameContent(game).Read("UIGraphics/cpanel/People/PeopleTemplate.bmp"));
        var closed = SimsVectorUiKit.RenderPeopleTemplateStrip();
        var open = SimsVectorUiKit.RenderPeopleTemplateStrip(openFace: true);
        Assert.Equal((sheet.Width * 4, sheet.Height * 4), (closed.PixelWidth, closed.PixelHeight));
        for (int state = 0; state < 4; state++)
        {
            int Start(int x, int y) => (y * 4 * closed.PixelWidth + (state * 45 + x) * 4) * 4;
            int Alpha(int x, int y) => open.Rgba[Start(x, y) + 3];
            Assert.Equal(0, Alpha(0, 0));
            Assert.Equal(255, Alpha(4, 22));
            Assert.Equal(0, Alpha(5, 22));
            Assert.Equal(0, Alpha(39, 22));
            Assert.Equal(255, Alpha(40, 22));
            Assert.Equal(255, Alpha(22, 1));
            Assert.Equal(0, Alpha(22, 2));
            Assert.Equal(0, Alpha(22, 42));
            Assert.Equal(255, Alpha(22, 43));
            Assert.Equal(255, closed.Rgba[Start(22, 22) + 3]);
            double error = 0;
            int samples = 0;
            for (int y = 0; y < 45; y++)
            for (int x = 0; x < 45; x++)
            {
                int source = (y * sheet.Width + state * 45 + x) * 4;
                if (sheet.Rgba[source] == 255 && sheet.Rgba[source + 1] == 0) continue;
                for (int channel = 0; channel < 3; channel++)
                {
                    int background = sheet.Rgba[(22 * sheet.Width + 22) * 4 + channel];
                    double sum = 0;
                    for (int dy = 0; dy < 4; dy++)
                    for (int dx = 0; dx < 4; dx++)
                    {
                        int pixel = Start(x, y) + (dy * closed.PixelWidth + dx) * 4;
                        double coverage = closed.Rgba[pixel + 3] / 255.0;
                        sum += background + (closed.Rgba[pixel + channel] - background) * coverage;
                    }
                    samples++;
                    double delta = Math.Abs(sheet.Rgba[source + channel] - sum / 16.0);
                    if (x == 22 || y == 22)
                        Assert.InRange(delta, 0, x is 0 or 44 || y is 0 or 44 ? 1.5 : 0);
                    error += delta;
                }
            }
            Assert.InRange(error / samples, 0, .5);
        }
    }

    [Fact]
    public void FramedPortraitUsesFixedLayoutWithBoundSelectionAndAction()
    {
        var spec = Window("family", "Family", 210, Row(FramedPortrait("face", "pick"), Label("name", "Name")));
        var panel = PanelDescription.FromJson(spec.ToJson());
        panel.Validate();
        Assert.Equal(panel.Elements.ToArray(), PanelDescription.FromJson(spec.ToPanelJson()).Elements.ToArray());
        var element = panel.Elements[0];
        Assert.Equal((45, 45, "face"), (element.Frame.Width, element.Frame.Height, element.Binding));
        Assert.Equal(Padding + 45 + Gap, panel.Elements[1].Frame.X);
        Assert.Throws<ArgumentException>(() => Window("bad", "Test", 192, FramedPortrait("bad") with { Width = 70 }).ToJson());
        if (TestGameLocator.Locate() is not { } game) return;
        var content = new GameContent(game);
        var face = new SimsBitmap(content.Read("UIGraphics/cpanel/Buttons/UnknownFace.bmp"));
        var image = OriginalGameplayOverlay.CreateImage(new(), face.Width, face.Height, face.Rgba, magenta: true);
        var ui = new OriginalPluginPanelOverlay("test", panel, content,
            new SimsBitmapFont(content.Read(ClassicPanelLayout.BodyFont)), new(), "OK", loadSessionImage: _ => image);
        var canvas = new CGSize(800, 600);
        var area = ui.ElementRect(element, canvas);
        var center = new CGPoint(area.MidX, area.MidY);
        float State() => ui.DrawItems(canvas).Single(d => d.Rect.Equals(area)).UV.X;
        var values = new Dictionary<string, string> { ["face"] = "4x3:head.bmp", ["face.tip"] = "Ann" };
        ui.Update(values);
        Assert.Equal(0f, State());
        var part = ui.DrawItems(canvas).Single(d => d.Image.Equals(image));
        Assert.Equal(new CGRect(area.X + 5, area.Y + 2, 35, 41), part.Rect);
        Assert.Equal(5f / 180, part.UV.X, 6);
        Assert.Equal(41f / 135, part.UV.W, 6);
        Assert.Equal(part.Rect, ClassicUi.PortraitFace(image with { Size = new(420, 164) }, area, 3, 1).Rect);
        ui.Hover(center, canvas, 1);
        Assert.Equal(.5f, State());
        Assert.Equal("Ann", ui.Tooltip(canvas)?.Text);
        Assert.Equal("pick", Assert.IsType<OriginalPluginPanelOverlay.Hit.Action>(ui.HitTest(center, canvas, 1)).Value);
        values["face.state"] = "selected";
        ui.Update(values);
        Assert.Equal(.25f, State());
        values["face.state"] = "disabled";
        ui.Update(values);
        Assert.Equal(.75f, State());
        Assert.IsType<OriginalPluginPanelOverlay.Hit.Inside>(ui.HitTest(center, canvas, 1));
        ui.Update(new Dictionary<string, string>());
        Assert.DoesNotContain(ui.DrawItems(canvas), d => d.Rect.Equals(area));
        Assert.IsType<OriginalPluginPanelOverlay.Hit.Inside>(ui.HitTest(center, canvas, 1));
    }

    [Fact]
    public void FamilyRowsUsePickerSlotsAndSelectTheWholeHousehold()
    {
        var spec = Window("familyrows", "Families", 380, FamilyRow("first", "First", "selection", "one", "two"),
            FamilyRow("second", "Second", "selection", "three")) with { Gap = 0 };
        var panel = PanelDescription.FromJson(spec.ToJson());
        panel.Validate();
        var row = panel.Elements[0];
        Assert.Equal(row.Members, PanelDescription.FromJson(spec.ToPanelJson()).Elements[0].Members);
        Assert.Equal(68, row.Frame.Height);
        Assert.Equal(row.Frame.Y + 68, panel.Elements[1].Frame.Y);
        Assert.Throws<ArgumentException>(() => Window("bad", "Test", 300, FamilyRow("a", "A", "selection")).ToJson());
        Assert.Throws<ArgumentException>(() => Window("bad", "Test", 300, FamilyRow("a", "A", "selection", new string('b', 61))).ToJson());
        Assert.Throws<ArgumentException>(() => Window("bad", "Test", 300, FamilyRow("a", "A", "selection", "selection")).ToJson());
        Assert.Throws<ArgumentException>(() => Window("bad", "Test", 542, FamilyRow("a", "A", "selection",
            "a", "b", "c", "d", "e", "f", "g", "h")).ToJson());
        Assert.Throws<ArgumentException>(() => Window("bad", "Test", 600, FamilyRow("a", "A", "selection",
            "a", "b", "c", "d", "e", "f", "g", "h", "i")).ToJson());
        if (TestGameLocator.Locate() is not { } game) return;
        var content = new GameContent(game);
        var image = OriginalGameplayOverlay.CreateImage(new(), 135, 45, new byte[135 * 45 * 4]);
        var ui = new OriginalPluginPanelOverlay("test", panel, content,
            new SimsBitmapFont(content.Read(ClassicPanelLayout.BodyFont)), new(), "OK", loadSessionImage: _ => image);
        var canvas = new CGSize(800, 600);
        var area = ui.ElementRect(row, canvas);
        var slot = new CGRect(area.X + 158, area.Y + 20, 45, 45);
        var point = new CGPoint(slot.MidX * 1.5, slot.MidY * 1.5);
        var scaled = new CGSize(1200, 900);
        var values = new Dictionary<string, string> { ["selection"] = "first", ["two"] = "3:face.bmp", ["two.tip"] = "Ann" };
        ui.Update(values);
        float State() => ui.DrawItems(canvas).Single(d => d.Rect.Equals(slot)).UV.X;
        Assert.Equal("First", panel.DisplayText(row, values));
        Assert.Equal(.25f, State());
        Assert.Equal(new CGRect(slot.X + 10, slot.Y + 10, 25, 25), ui.DrawItems(canvas).Single(d => d.Image.Equals(image)).Rect);
        ui.Hover(point, scaled, 1.5);
        Assert.Equal(.5f, State());
        Assert.Equal("Ann", ui.Tooltip(canvas)?.Text);
        Assert.Equal("first", Assert.IsType<OriginalPluginPanelOverlay.Hit.Action>(ui.HitTest(point, scaled, 1.5)).Value);
        ui.ClearHover();
        ui.Update(new Dictionary<string, string> { ["selection"] = "second" });
        Assert.Equal(0f, State());
    }

    [InstalledFact]
    public void FamilyRowCapsAndGradientsFollowAllThreeInstalledFrames()
    {
        var game = E2E.E2EHarness.RequireGameDir();
        var sheet = new SimsBitmap(new GameContent(game).Read("UIGraphics/Nbhd/FamilyPickItemBkg.bmp"));
        var strip = SimsVectorUiKit.RenderListRowStrip(690, 68);
        Assert.Equal((sheet.Width * 4, sheet.Height * 4), (strip.PixelWidth, strip.PixelHeight));
        for (int state = 0; state < 3; state++)
        {
            double ends = 0, middle = 0;
            for (int y = state * 68; y < (state + 1) * 68; y++)
            for (int x = 0; x < 690; x++)
            for (int c = 0; c < 3; c++)
            {
                double sum = 0;
                for (int dy = 0; dy < 4; dy++)
                for (int dx = 0; dx < 4; dx++)
                {
                    int i = ((y * 4 + dy) * strip.PixelWidth + x * 4 + dx) * 4;
                    int bg = c == 2 ? 59 : 0;
                    sum += bg + (strip.Rgba[i + c] - bg) * strip.Rgba[i + 3] / 255.0;
                }
                double error = Math.Abs(sheet.Rgba[(y * sheet.Width + x) * 4 + c] - sum / 16);
                if (x < 20 || x >= 670) ends += error;
                else middle += error;
            }
            Assert.InRange(ends / (40 * 68 * 3), 0, 4);
            Assert.InRange(middle / (650 * 68 * 3), 0, 2);
        }
    }

    [InstalledFact]
    public void FamilyPickerUsesTheSameCurvesAndSelectionRulesInBothModes()
    {
        var game = E2E.E2EHarness.RequireGameDir();
        var content = new GameContent(game);
        var font = new SimsBitmapFont(content.Read(ClassicPanelLayout.BodyFont));
        var canvas = new CGSize(1300, 900);
        var add = new CGPoint(602, 841);
        var remove = new CGPoint(740, 841);
        var move = new CGPoint(932, 841);
        var corner = new CGPoint(536, 798);
        bool original = SimsBitmapFont.SharpTextEnabled;
        try
        {
            foreach (bool sharp in new[] { false, true })
            {
                SimsBitmapFont.SharpTextEnabled = sharp;
                var picker = new OriginalFamilyPickerOverlay(0,
                    [new(1, "First", 100, 100, 0, [], null, null), new(2, "Second", 100, 100, 0, [], null, null)],
                    content, font, new(), new(content), quickTips: false);
                float State(int left) => picker.DrawItems(canvas).Single(d => d.Rect.X == 50 + 1.5 * left && d.Rect.Y == 795).UV.X;
                Assert.Equal(.75f, State(414));
                Assert.False(picker.BeginPress(remove, canvas, 1));
                Assert.Null(picker.Click(move, canvas));
                Assert.Null(picker.Click(corner, canvas));
                Assert.True(picker.BeginPress(add, canvas, 1));
                Assert.Equal(.25f, State(322));
                Assert.False(picker.EndPress(corner, canvas, 1));
                Assert.IsType<OriginalFamilyPickerOverlay.Action.CreateFamily>(picker.Click(add, canvas));
                picker.MoveSelection(1);
                Assert.Equal(0f, State(414));
                picker.Hover(move, canvas);
                Assert.Equal(.5f, State(506));
                Assert.True(picker.BeginPress(move, canvas, 1));
                Assert.False(picker.EndPress(new(1050, 882), canvas, 1));
                Assert.True(picker.BeginPress(remove, canvas, 1));
                picker.MoveSelection(1);
                Assert.False(picker.EndPress(remove, canvas, 1));
                Assert.True(picker.BeginPress(move, canvas, 1));
                picker.CancelPress();
                Assert.False(picker.EndPress(move, canvas, 1));
                Assert.True(picker.BeginPress(remove, canvas, 1));
                Assert.True(picker.EndPress(remove, canvas, 1));
                Assert.Equal(2, Assert.IsType<OriginalFamilyPickerOverlay.Action.Delete>(picker.Click(remove, canvas)).Family.Id);
                Assert.Equal(2, Assert.IsType<OriginalFamilyPickerOverlay.Action.MoveIn>(picker.Click(move, canvas)).Family.Id);
            }
        }
        finally { SimsBitmapFont.SharpTextEnabled = original; }
    }

    [Fact]
    public void FamilyPickerSelectorsPackWithoutGapsAndRespectDisabledBindings()
    {
        var spec = Window("picker", "Select a Family", 380, SelectorGroup(
            Selector("add", "Add", "addFamily", "create"),
            Selector("remove", "Remove", "deleteFamily", "selection"),
            Selector("move", "Move In", "moveIn", "selection")));
        var panel = PanelDescription.FromJson(spec.ToJson());
        panel.Validate();
        Assert.Equal(panel.Elements.ToArray(), PanelDescription.FromJson(spec.ToPanelJson()).Elements.ToArray());
        Assert.Equal(new[] { 16, 108, 200 }, panel.Elements.Select(e => e.Frame.X));
        Assert.Equal(new[] { 92, 92, 164 }, panel.Elements.Select(e => e.Frame.Width));
        Assert.All(panel.Elements, e => Assert.Equal(62, e.Frame.Height));
        Assert.Throws<ArgumentException>(() => Window("bad", "Test", 380, SelectorGroup(
            Selector("one", "Add", "addFamily"), Selector("two", "Add", "addPerson"))).ToJson());
        if (TestGameLocator.Locate() is not { } game) return;
        var content = new GameContent(game);
        var ui = new OriginalPluginPanelOverlay("test", panel, content,
            new SimsBitmapFont(content.Read(ClassicPanelLayout.BodyFont)), new(), "OK");
        var canvas = new CGSize(800, 600);
        var move = ui.ElementRect(panel.Elements[2], canvas);
        var center = new CGPoint(move.MidX, move.MidY);
        Assert.False(ui.BeginSelectorPress(new(move.MaxX - 3, move.MaxY - 3), canvas, 1));
        ui.Update(new Dictionary<string, string> { ["selection"] = "disabled" });
        Assert.False(ui.BeginSelectorPress(center, canvas, 1));
        Assert.IsType<OriginalPluginPanelOverlay.Hit.Inside>(ui.HitTest(center, canvas, 1));
        ui.Update(new Dictionary<string, string> { ["selection"] = "enabled" });
        Assert.True(ui.BeginSelectorPress(center, canvas, 1));
        Assert.Equal(.25f, ui.DrawItems(canvas).Single(d => d.Rect == move).UV.X);
        Assert.Equal("move", Assert.IsType<OriginalPluginPanelOverlay.Hit.Action>(ui.HitTest(center, canvas, 1)).Value);
    }

    [InstalledTheory]
    [InlineData("addFamily", 25, 13, 57, 38)]
    [InlineData("deleteFamily", 7, 8, 75, 43)]
    [InlineData("moveIn", 9, 13, 123, 38)]
    public void PickerArtworkTracksInstalledGlyphsAndCornerReflections(string shape, int left, int top, int width, int height)
    {
        var game = E2E.E2EHarness.RequireGameDir();
        var content = new GameContent(game);
        var original = SimsVectorUiKit.SelectorStrip(content, new(), shape, null, false).Texture;
        var sharp = SimsVectorUiKit.SelectorStrip(content, new(), shape, null, true).Texture;
        Assert.Equal((original.Width * 4, original.Height * 4), (sharp.Width, sharp.Height));
        for (int state = 0; state < 4; state++)
        {
            int offset = state * original.Width / 4;
            double error = 0;
            for (int y = top; y < top + height; y++)
            for (int x = left + offset; x < left + width + offset; x++)
            for (int c = 0; c < 3; c++)
            {
                double mean = 0;
                for (int j = 0; j < 4; j++)
                for (int i = 0; i < 4; i++)
                    mean += sharp.Pixels[((4 * y + j) * sharp.Width + x * 4 + i) * 4 + c] / 16d;
                error += Math.Abs(mean - original.Pixels[(y * original.Width + x) * 4 + c]);
            }
            Assert.InRange(error / (width * height * 3), 0, 10);
            int Red(int x, int y) => sharp.Pixels[(y * sharp.Width + 4 * offset + x) * 4];
            if (shape != "moveIn")
            {
                Assert.True(Enumerable.Range(236, 8).Max(y => Red(160, y)) < 30);
                Assert.True(Enumerable.Range(216, 26).Max(y => Enumerable.Range(348, 20).Max(x => Red(x, y))) > 180);
            }
            else
            {
                int shift = state == 1 ? 8 : 0;
                Assert.True(Red(446 + shift, 102 + shift) < 20);
                int wall = ((115 + shift) * sharp.Width + offset * 4 + 470 + shift) * 4;
                Assert.True(sharp.Pixels[wall + 1] > 145);
            }
        }
    }

    [InstalledFact]
    public void FamilyButtonsUseOriginalSlotsAndCancelOutsideCurvedEdges()
    {
        var game = E2E.E2EHarness.RequireGameDir();
        var content = new GameContent(game);
        var spec = Window("family", "Create a Family", 192, SelectorGroup(
            Selector("add", "Add", "addPerson", "create"),
            Selector("remove", "Remove", "deletePerson", "member"),
            Selector("edit", "Edit", "editPerson", "member")));
        var panel = PanelDescription.FromJson(spec.ToJson());
        panel.Validate();
        var elements = panel.Elements;
        Assert.Equal((21, 36, 139, 103), (elements[0].Frame.X, elements[0].Frame.Y, elements[0].Frame.Width, elements[0].Frame.Height));
        Assert.Equal((22, 141, 149, 99), (elements[1].Frame.X, elements[1].Frame.Y, elements[1].Frame.Width, elements[1].Frame.Height));
        Assert.Equal((22, 244, 137, 99), (elements[2].Frame.X, elements[2].Frame.Y, elements[2].Frame.Width, elements[2].Frame.Height));
        Assert.Throws<ArgumentException>(() => Window("bad", "Test", 192, SelectorGroup(
            Selector("add", "Add", "addPerson"), Selector("child", "Child", "child"))).ToJson());
        var ui = new OriginalPluginPanelOverlay("test", panel, content,
            new SimsBitmapFont(content.Read(ClassicPanelLayout.BodyFont)), new(), "OK");
        var canvas = new CGSize(800, 600);
        var edit = ui.ElementRect(elements[2], canvas);
        var point = new CGPoint(edit.MidX, edit.MidY);
        Assert.IsType<OriginalPluginPanelOverlay.Hit.Inside>(ui.HitTest(new(edit.MaxX - 10, edit.MaxY - 10), canvas, 1));
        Assert.Equal("edit", Assert.IsType<OriginalPluginPanelOverlay.Hit.Action>(ui.HitTest(point, canvas, 1)).Value);
        ui.Update(new Dictionary<string, string> { ["member"] = "disabled" });
        Assert.False(ui.BeginSelectorPress(point, canvas, 1));

        var creation = new OriginalHouseholdCreationOverlay(content, new());
        var add = new CGPoint(654, 150);
        var outside = new CGPoint(720, 113);
        float State() => creation.DrawItems(canvas).Single(d => d.Rect.X == 593 && d.Rect.Y == 103).UV.X;
        Assert.Equal(.75f, State());
        Assert.False(creation.BeginSelectorPress(add, canvas, false));
        Assert.True(creation.Key("A"));
        Assert.False(creation.BeginSelectorPress(outside, canvas, false));
        creation.Click(outside, canvas, _ => { });
        Assert.True(creation.ShowsFamilyPage);
        Assert.True(creation.BeginSelectorPress(add, canvas, false));
        Assert.Equal(.25f, State());
        creation.Hover(outside, canvas, false);
        Assert.Equal(0f, State());
        Assert.False(creation.EndSelectorPress(outside, canvas, false));
        Assert.False(creation.BeginSelectorPress(new(650, 252), canvas, false));
        Assert.False(creation.BeginSelectorPress(new(650, 355), canvas, false));
        Assert.True(creation.BeginSelectorPress(add, canvas, false));
        Assert.True(creation.EndSelectorPress(add, canvas, false));
        creation.Click(add, canvas, _ => { });
        Assert.False(creation.ShowsFamilyPage);
    }

    [InstalledFact]
    public void SelectorGroupsRespectCurvesBindingsAndPressCancellation()
    {
        var game = E2E.E2EHarness.RequireGameDir();
        var content = new GameContent(game);
        var panel = PanelDescription.FromJson("""
            {"id":"appearance","title":"Test","width":192,"layout":[{"kind":"selectorGroup","children":[
              {"kind":"selector","id":"small","shape":"child","glyph":"light","binding":"age","text":"Small"},
              {"kind":"selector","id":"large","shape":"adult","binding":"age","text":"Large"}]}]}
            """);
        panel.Validate();
        var ui = new OriginalPluginPanelOverlay("test", panel, content,
            new SimsBitmapFont(content.Read(ClassicPanelLayout.BodyFont)), new(), "OK");
        var canvas = new CGSize(800, 600);
        var area = ui.ElementRect(panel.Elements[0], canvas);
        var point = new CGPoint(area.MidX, area.MidY);
        float State() => ui.DrawItems(canvas).Single(d => d.Rect == area).UV.X;
        Assert.IsType<OriginalPluginPanelOverlay.Hit.Inside>(ui.HitTest(new(area.X + 3, area.Y + 3), canvas, 1));
        Assert.Equal("small", Assert.IsType<OriginalPluginPanelOverlay.Hit.Action>(ui.HitTest(point, canvas, 1)).Value);
        ui.Hover(point, canvas, 1);
        Assert.Equal(.5f, State());
        Assert.True(ui.BeginSelectorPress(point, canvas, 1));
        Assert.Equal(.25f, State());
        ui.Pressed = null;
        ui.Update(new Dictionary<string, string> { ["age"] = "small" });
        Assert.Equal(.25f, State());
        Assert.Equal("Small", ui.Controls(canvas)[0].Label);
        ui.Update(new Dictionary<string, string> { ["age"] = "disabled" });
        Assert.Equal(.75f, State());
        Assert.IsType<OriginalPluginPanelOverlay.Hit.Inside>(ui.HitTest(point, canvas, 1));

        var creation = new OriginalHouseholdCreationOverlay(content, new());
        creation.ShowSimPreview();
        var child = new CGPoint(452, 156);
        Assert.False(creation.BeginSelectorPress(new(410, 115), canvas, false));
        Assert.True(creation.BeginSelectorPress(child, canvas, false));
        Assert.False(creation.EndSelectorPress(new(525, 151), canvas, false));
        Assert.True(creation.BeginSelectorPress(child, canvas, false));
        Assert.True(creation.EndSelectorPress(child, canvas, false));

        var next = new CGPoint(723, 177);
        Assert.False(creation.BeginSelectorPress(next, canvas, false));
        creation.SetAppearanceCatalog(new("m", "adult", "med", [new("a", "a", "fit"), new("b", "b", "fit")], [new("x", "x", "fit")]));
        Assert.True(creation.BeginSelectorPress(next, canvas, false));
        Assert.False(creation.EndSelectorPress(new(606, 177), canvas, false));
        Assert.True(creation.BeginSelectorPress(next, canvas, false));
        Assert.True(creation.EndSelectorPress(next, canvas, false));
        Assert.False(creation.BeginSelectorPress(new(738, 308), canvas, false));
    }

    [InstalledTheory]
    [InlineData("child", 55, 32, 15, 44)]
    [InlineData("adult", 18, 20, 23, 67)]
    public void AgeFiguresPreserveInstalledInkGapsAndShadows(string shape, int x, int y, int width, int height)
    {
        var game = E2E.E2EHarness.RequireGameDir();
        var content = new GameContent(game);
        var original = SimsVectorUiKit.SelectorStrip(content, new(), shape, null, false).Texture;
        var sharp = SimsVectorUiKit.SelectorStrip(content, new(), shape, null, true).Texture;
        int scale = sharp.Width / original.Width;
        for (int state = 0; state < 4; state++)
        {
            int shift = state == 1 ? 2 : 0;
            int left = state * original.Width / 4 + x + shift;
            double totalError = 0;
            int curvedPixels = 0;
            for (int row = y + shift; row < y + shift + height; row++)
            for (int column = left; column < left + width; column++)
            {
                int i = (row * original.Width + column) * 4;
                int low = 255, high = 0, sum = 0;
                for (int dy = 0; dy < scale; dy++)
                for (int dx = 0; dx < scale; dx++)
                {
                    int j = ((row * scale + dy) * sharp.Width + column * scale + dx) * 4;
                    int green = sharp.Pixels[j + 1];
                    low = Math.Min(low, green);
                    high = Math.Max(high, green);
                    sum += green;
                }
                if (high - low > 32) curvedPixels++;
                totalError += Math.Abs(sum / (double)(scale * scale) - original.Pixels[i + 1]);
            }
            Assert.True(curvedPixels > 20);
            Assert.True(totalError / (width * height) < 10, $"{shape} state {state} mean difference {totalError / (width * height):F2}");
            int Green(double column) => sharp.Pixels[((50 + shift) * scale * sharp.Width +
                (int)((left - x + column) * scale)) * 4 + 1];
            double[] gaps = shape == "child" ? [57.5, 66.5] : [22, 35.125];
            foreach (double gap in gaps)
                Assert.True(Green(gap) + (state == 3 ? 22 : 70) < Math.Min(Green(gap - 1.5), Green(gap + 1.5)));
        }
    }

    [InstalledFact]
    public void ChildReflectionFollowsTheArcAtSubpixelResolution()
    {
        var game = E2E.E2EHarness.RequireGameDir();
        var sharp = SimsVectorUiKit.SelectorStrip(new GameContent(game), new(), "child", null, true).Texture;
        int previous = 0;
        for (int x = 44 * 4; x < 64 * 4; x++)
        {
            int Red(int y) => sharp.Pixels[(y * sharp.Width + x) * 4];
            int peak = Enumerable.Range(10 * 4, 22 * 4).MaxBy(Red);
            Assert.True(Red(peak) > 140);
            if (previous != 0) Assert.InRange(previous - peak, 0, 1);
            previous = peak;
        }
    }

    [InstalledTheory]
    [InlineData("child")]
    [InlineData("adult")]
    [InlineData("light")]
    [InlineData("medium")]
    [InlineData("dark")]
    [InlineData("male")]
    [InlineData("female")]
    [InlineData("addPerson")]
    [InlineData("deletePerson")]
    [InlineData("editPerson")]
    [InlineData("invMagic")]
    [InlineData("invIngredients")]
    [InlineData("invOther")]
    [InlineData("relFamily")]
    [InlineData("relFriends")]
    [InlineData("relFamous")]
    [InlineData("relAll")]
    public void SharpSelectorsTrackEveryInstalledState(string shape)
    {
        var game = E2E.E2EHarness.RequireGameDir();
        var content = new GameContent(game);
        var original = SimsVectorUiKit.SelectorStrip(content, new(), shape, null, false);
        var sharp = SimsVectorUiKit.SelectorStrip(content, new(), shape, null, true);
        const int scale = 4;
        Assert.Equal(original.Size, sharp.Size);
        Assert.Equal(original.Texture.Width * scale, sharp.Texture.Width);
        Assert.Equal(original.Texture.Height * scale, sharp.Texture.Height);
        int width = original.Texture.Width / 4, height = original.Texture.Height;
        if (shape == "female")
        {
            foreach (int x in new[] { 24, 35 })
                Assert.True(sharp.Texture.Pixels[((79 * scale + 2) * sharp.Texture.Width + x * scale + 2) * 4] > 170);
        }
        for (int state = 0; state < 4; state++)
        {
            double error = 0;
            int samples = 0, mismatches = 0;
            for (int y = 0; y < height; y++)
            for (int x = state * width; x < (state + 1) * width; x++)
            {
                int i = (y * original.Texture.Width + x) * 4;
                if (original.Texture.Pixels[i + 3] == 0 && sharp.Texture.Pixels[((y * scale + 2) * sharp.Texture.Width + x * scale + 2) * 4 + 3] == 0) continue;
                for (int channel = 0; channel < 4; channel++)
                {
                    int sum = 0;
                    for (int dy = 0; dy < scale; dy++)
                    for (int dx = 0; dx < scale; dx++)
                        sum += sharp.Texture.Pixels[((y * scale + dy) * sharp.Texture.Width + x * scale + dx) * 4 + channel];
                    if (channel == 3 && (sum >= 128 * scale * scale) != (original.Texture.Pixels[i + channel] >= 128))
                        mismatches++;
                    error += Math.Abs(sum / (double)(scale * scale) - original.Texture.Pixels[i + channel]);
                    samples++;
                }
            }
            Assert.True(mismatches <= 12, $"{shape} frame {state} outline differs at {mismatches} pixels");
            Assert.True(error / samples < 10, $"{shape} frame {state} mean difference {error / samples:F2}");
        }
    }

    [Theory]
    [InlineData("spellbook", 1, 6)]
    [InlineData("childSpellbook", 0, 3)]
    [InlineData("cookbook", 2, 3)]
    public void BookPagesShareNativeRowsArtworkAndNavigation(string kind, int mode, int pages)
    {
        var spec = kind == "cookbook" ? Cookbook("book", "Goth") : Spellbook("book", "Goth", child: mode == 0);
        var panel = PanelDescription.FromJson(spec.ToPanelJson());
        panel.Validate();
        Assert.Equal(kind, panel.NativeDialog!.Book!.Kind);
        if (TestGameLocator.Locate() is not { } game) return;
        var content = new GameContent(game);
        var dialog = content.CreatePluginDialog(panel, new Dictionary<string, string>(), new(content),
            new SimsBitmapFont(content.Read(ClassicPanelLayout.BodyFont)), new());
        Assert.Equal((byte)mode, dialog.Dialog.BookMode);
        const double scale = 1.65;
        void Prepare() => dialog.Prepare(new(1320, 990), scale);
        Prepare();
        Assert.Equal(600, dialog.Rect.Width);
        Assert.Equal(382, dialog.Rect.Height);
        Assert.Equal(4, dialog.BookRows.Count);
        Assert.False(dialog.CanBookBack);
        Assert.True(dialog.CanBookNext);
        var row = dialog.BookRows[0];
        Assert.Equal(dialog.Rect.X + 49, row.Rect.X);
        Assert.Equal(dialog.Rect.Y + 54, row.Rect.Y);
        Assert.Equal(68, row.Rect.Height);
        Assert.Equal(3, row.Ingredients.Count);
        Assert.Equal(68, row.Ingredients[1].Rect.X - row.Ingredients[0].Rect.X);
        var slot = row.Ingredients[0];
        dialog.Hover(new(slot.Rect.MidX * scale, slot.Rect.MidY * scale), scale);
        Assert.NotNull(dialog.BookIngredientTooltip);
        Assert.NotNull(dialog.BookStationImage);
        var button = dialog.BookNextRect;
        Assert.True(dialog.BeginButtonPress(new(button.MidX * scale, button.MidY * scale), scale));
        dialog.Hover(new(slot.Rect.MidX * scale, slot.Rect.MidY * scale), scale);
        Assert.False(dialog.EndButtonPress());
        Assert.Equal(0, dialog.BookPage);
        for (int page = 0; page < pages; page++)
        {
            Assert.Equal(page, dialog.BookPage);
            Assert.Equal(page * 4, dialog.BookSelectedIndex);
            Assert.Equal(4, dialog.BookRows.Count + dialog.BookEmptyRowRects.Count);
            Assert.All(dialog.BookRows, r => Assert.All(r.Ingredients, ingredient => Assert.NotNull(ingredient.Icon)));
            if (!dialog.CanBookNext) break;
            button = dialog.BookNextRect;
            Assert.Null(dialog.Choice(new(button.MidX * scale, button.MidY * scale), scale));
            Assert.Null(dialog.BookIngredientTooltip);
            Prepare();
        }
        Assert.Equal(pages - 1, dialog.BookPage);
        Assert.False(dialog.CanBookNext);
        dialog.MoveBookSelection(-1);
        Assert.Equal(pages - 2, dialog.BookPage);
        dialog.MoveBookPage(-pages);
        Assert.Equal(0, dialog.BookSelectedIndex);
    }

    [Fact]
    public void CustomBookScrollsTheEntireDescriptionAndResetsBetweenRecipes()
    {
        var recipe = new PluginRecipe("Tea", string.Join(" ", Enumerable.Repeat("Long description.", 60)), [1, 1, 25], "oven");
        var spec = Cookbook("book", "Newbie", [recipe, new("Cake", "Mix well.", [11, 25, 27], "oven")]);
        var panel = PanelDescription.FromJson(spec.ToJson());
        panel.Validate();
        Assert.Equal(recipe.Ingredients, panel.NativeDialog!.Book!.Entries![0].Ingredients);
        Assert.Throws<ArgumentException>(() => Cookbook("bad", "Test", []).ToJson());
        Assert.Throws<ArgumentException>(() => Cookbook("bad", "Test", [recipe with { Ingredients = [0] }]).ToJson());
        Assert.Throws<ArgumentException>(() => Cookbook("bad", "Test", [recipe with { Station = "other" }]).ToJson());
        Assert.Throws<ArgumentException>(() => (spec with { PhoneBook = new([]) }).ToJson());
        if (TestGameLocator.Locate() is not { } game) return;
        var content = new GameContent(game);
        var dialog = content.CreatePluginDialog(panel, new Dictionary<string, string>(), new(content),
            new SimsBitmapFont(content.Read(ClassicPanelLayout.BodyFont)), new());
        dialog.Prepare(new(800, 600), 1);
        Assert.True(dialog.BookDetailMaximum > 1);
        var bar = dialog.BookDetailBar;
        Assert.True(dialog.BeginScrollbarDrag(new(bar.MidX, bar.Y + 23), 1));
        Assert.True(dialog.DragScrollbar(new(bar.MidX, bar.MaxY), 1, true));
        Assert.Equal(dialog.BookDetailMaximum, dialog.BookDetailFirst);
        dialog.MoveBookSelection(1);
        dialog.Prepare(new(800, 600), 1);
        Assert.Equal(0, dialog.BookDetailFirst);
        Assert.Empty(dialog.ScrollButtonDraws);
        Assert.Equal("Cake", dialog.BookRows[1].Title);
        using var source = System.Text.Json.JsonDocument.Parse(spec.ToJson());
        var preview = new StudioRenderer(content).Render(new(source.RootElement, new(), 1, true, "ingredient/1/0",
            Offsets: new() { ["entry"] = 1 }));
        Assert.DoesNotContain(preview.Controls, c => c.Kind == "thumb" || c.Kind == "page");
        Assert.Contains(preview.Controls, c => c.Label.EndsWith("(11)") && c.ScrollTo == 1);
    }

    [InstalledTheory]
    [InlineData("Nbhd/SpellPickItemBkg.bmp", 3)]
    [InlineData("CPanel/Catalog/ThumbTemplate1Frame.bmp", 1)]
    public void RecipeRimsFollowInstalledBevelsAcrossStates(string path, int states)
    {
        var game = E2E.E2EHarness.RequireGameDir();
        var bmp = new SimsBitmap(new GameContent(game).Read("UIGraphics/" + path));
        var sheet = states == 3 ? SimsVectorUiKit.RenderRecipeRows() : SimsVectorUiKit.RenderIngredientFrame();
        const int scale = 4;
        Assert.Equal(bmp.Width * scale, sheet.PixelWidth);
        Assert.Equal(bmp.Height * scale, sheet.PixelHeight);
        int height = bmp.Height / states;
        for (int state = 0; state < states; state++)
        {
            double total = 0;
            int samples = 0;
            for (int y = 0; y < height; y++)
            for (int x = 0; x < bmp.Width; x++)
            {
                if (y >= 7 && y < height - 7 && x >= 14 && x < bmp.Width - 12) continue;
                int row = y + state * height;
                for (int c = 0; c < 3; c++)
                {
                    int sum = 0;
                    for (int v = 0; v < scale; v++)
                    for (int u = 0; u < scale; u++)
                        sum += sheet.Rgba[((row * scale + v) * sheet.PixelWidth + x * scale + u) * 4 + c];
                    total += Math.Abs(sum / (double)(scale * scale) - bmp.Rgba[(row * bmp.Width + x) * 4 + c]);
                    samples++;
                }
            }
            Assert.True(total / samples < 8, $"Frame {state} rim difference {total / samples:F2}");
        }
    }

    [Fact]
    public void PhoneBookKeepsSelectionIndependentFromScrollingAndReturnsStableIds()
    {
        var contacts = Enumerable.Range(0, 12).Select(i => new PluginContact($"c{i}", new string('W', 100) + i)).ToArray();
        var families = Enumerable.Range(1, 11).Select(i =>
            new PluginPhoneFamily($"Family {i}", new PluginContact($"member{i}", "Chris"))).Prepend(new("First", contacts)).ToArray();
        var spec = PhoneBook("book", "Mortimer", families);
        var panel = PanelDescription.FromJson(spec.ToPanelJson());
        panel.Validate();
        var book = Assert.IsType<PluginPhoneBook>(panel.NativeDialog?.Dialog);
        Assert.Null(book.ContactId(0));
        Assert.Null(book.ContactId(24));
        Assert.Throws<ArgumentException>(() => PhoneBook("book", "Mortimer", families[0], families[0]).ToJson());
        Assert.Throws<ArgumentException>(() => PhoneBook("book", "Mortimer", new PluginPhoneFamily("Empty")).ToJson());
        Assert.Throws<ArgumentException>(() => (spec with { Biography = new() }).ToJson());
        if (TestGameLocator.Locate() is not { } game) return;
        var content = new GameContent(game);
        var font = new SimsBitmapFont(content.Read(ClassicPanelLayout.BodyFont));
        var values = new Dictionary<string, string>();
        var dialog = content.CreatePluginDialog(panel, values, new(content), font, new());
        const double scale = 1.65;
        void Prepare() => dialog.Prepare(new(1320, 990), scale);
        Prepare();
        Assert.Equal(652, dialog.Rect.Width);
        Assert.Equal(426, dialog.Rect.Height);
        Assert.Equal(10, dialog.PhoneBookContactRows.Count);
        Assert.All(dialog.PhoneBookContactRows, row => Assert.True(row.Image.Size.Width <= row.Rect.Width - 8));
        Assert.True(dialog.PhoneBookBannerLabel?.Size.Width <= 540);
        var area = dialog.PhoneBookContactRect;
        dialog.ScrollPhoneBook(-1, new(area.MidX * scale, area.MidY * scale), scale);
        dialog.ScrollPhoneBook(-2, new(0, 0), scale);
        dialog.ScrollPhoneBook(0, new(area.MidX * scale, area.MidY * scale), scale);
        Assert.Equal(1, dialog.FirstContact);
        Assert.Equal(0, dialog.FirstFamily);
        Assert.Equal(1, dialog.SelectedPhoneBookContact());
        Prepare();
        var left = dialog.PhoneBookFamilyRect;
        Assert.True(dialog.BeginScrollbarDrag(new((left.MaxX - 8) * scale, (left.Y + 25) * scale), scale));
        Assert.True(dialog.DragScrollbar(new(0, left.MaxY * scale), scale, true));
        Assert.False(dialog.DragScrollbar(new(0, 0), scale, false));
        Assert.Equal(2, dialog.FirstFamily);
        Assert.Equal(1, dialog.FirstContact);
        Prepare();
        var row = dialog.PhoneBookContactRows[9].Rect;
        Assert.IsType<OriginalDialogOverlay.PhoneBookAction.ChangedSelection>(
            dialog.PhoneBookActionAt(new(row.MidX * scale, row.MidY * scale), scale));
        var call = dialog.ButtonRects[0];
        var selected = Assert.IsType<OriginalDialogOverlay.PhoneBookAction.Call>(
            dialog.PhoneBookActionAt(new(call.MidX * scale, call.MidY * scale), scale));
        Assert.Equal("c10", book.ContactId(selected.NeighborId));
        dialog.MovePhoneBookSelection(1);
        Assert.Equal(2, dialog.FirstContact);
        dialog.MovePhoneBookFamily(11);
        Assert.Equal(0, dialog.FirstContact);
        Assert.Equal(2, dialog.FirstFamily);
        Assert.Equal("member11", book.ContactId(dialog.SelectedPhoneBookContact()!.Value));
        var empty = content.CreatePluginDialog(PanelDescription.FromJson(PhoneBook("empty", "Bella").ToJson()), values,
            new(content), font, new());
        empty.Prepare(new(1320, 990), scale);
        Assert.Null(empty.SelectedPhoneBookContact());
        Assert.Null(empty.PhoneBookActionAt(new(call.MidX * scale, call.MidY * scale), scale));
        var cancel = empty.ButtonRects[1];
        Assert.IsType<OriginalDialogOverlay.PhoneBookAction.Cancel>(
            empty.PhoneBookActionAt(new(cancel.MidX * scale, cancel.MidY * scale), scale));
    }

    [Fact]
    public void RelationshipGroupUsesInstalledOffsetsAndRejectsOtherShapes()
    {
        var family = Selector("family", "Family", "relFamily", "filter");
        var panel = PanelDescription.FromJson(Window("filters", "Relationships", 168,
            SelectorGroup(family, Selector("friends", "Friends", "relFriends", "filter"),
                Selector("famous", "Famous", "relFamous", "filter"), Selector("all", "All", "relAll", "filter"))).ToJson());
        panel.Validate();
        var frames = panel.Elements.Select(e => e.Frame).ToArray();
        Assert.Equal(4, frames.Length);
        Assert.Equal(frames[0].X - 1, frames[1].X);
        Assert.Equal(63, frames[3].Y - frames[0].Y);
        Assert.All(frames, f => Assert.Equal((20, 20), (f.Width, f.Height)));
        Assert.Throws<ArgumentException>(() => Window("bad", "Test", 300,
            SelectorGroup(family, Selector("child", "Child", "child"))).ToJson());
    }

    [InstalledTheory]
    [InlineData("phonebookbkg", 1.5)]
    [InlineData("phoneicon", 23)]
    public void SharpPhoneArtTracksInstalledSheets(string name, double limit)
    {
        var game = E2E.E2EHarness.RequireGameDir();
        var bmp = new SimsBitmap(new GameContent(game).Read($"UIGraphics/CPanel/Backgrounds/{name}.bmp"));
        var image = name == "phoneicon" ? SimsVectorUiKit.RenderPhoneIcon() : SimsVectorUiKit.RenderPhoneBook();
        const int scale = 4;
        Assert.Equal(bmp.Width * scale, image.PixelWidth);
        Assert.Equal(bmp.Height * scale, image.PixelHeight);
        double total = 0;
        for (int y = 0; y < bmp.Height; y++)
        for (int x = 0; x < bmp.Width; x++)
        for (int c = 0; c < 3; c++)
        {
            int sum = 0;
            for (int v = 0; v < scale; v++)
            for (int u = 0; u < scale; u++)
                sum += image.Rgba[((y * scale + v) * image.PixelWidth + x * scale + u) * 4 + c];
            total += Math.Abs(sum / (double)(scale * scale) - bmp.Rgba[(y * bmp.Width + x) * 4 + c]);
        }
        Assert.InRange(total / (bmp.Width * bmp.Height * 3), 0, limit);
    }

    [InstalledFact]
    public void SharpWritingAreaTracksInstalledCornersAndEdges()
    {
        var game = E2E.E2EHarness.RequireGameDir();
        var original = new SimsBitmap(new GameContent(game).Read("UIGraphics/CPanel/DialogEditBioDisplay.bmp"));
        const int scale = 4;
        int w = original.Width, h = original.Height;
        var sharp = SimsVectorUiKit.RenderWritingArea(w, h, scale);
        Assert.Equal(w * scale, sharp.PixelWidth);
        Assert.Equal(h * scale, sharp.PixelHeight);
        double Error(int left, int top, int width, int height)
        {
            double total = 0;
            for (int y = top; y < top + height; y++)
            for (int x = left; x < left + width; x++)
            for (int channel = 0; channel < 3; channel++)
            {
                int sum = 0;
                for (int dy = 0; dy < scale; dy++)
                for (int dx = 0; dx < scale; dx++)
                    sum += sharp.Rgba[((y * scale + dy) * sharp.PixelWidth + x * scale + dx) * 4 + channel];
                total += Math.Abs(sum / (double)(scale * scale) - original.Rgba[(y * w + x) * 4 + channel]);
            }
            return total / (width * height * 3);
        }
        foreach (int x in new[] { 0, w - 16 })
        foreach (int y in new[] { 0, h - 16 })
            Assert.InRange(Error(x, y, 16, 16), 0, 6);
        foreach (int y in new[] { 0, h - 10 })
            Assert.InRange(Error(16, y, w - 32, 10), 0, 3);
        foreach (int x in new[] { 0, w - 10 })
            Assert.InRange(Error(x, 16, 10, h - 32), 0, 3);
    }

    [Fact]
    public void BiographyUsesSameLayoutAndBoundTextInStudioAndGame()
    {
        var spec = Biography("story", "First\nSecond", "bio");
        var panel = PanelDescription.FromJson(spec.ToJson());
        panel.Validate();
        Assert.Equal(spec.Biography, PanelDescription.FromJson(panel.ToJson()).NativeDialog?.Biography);
        Assert.Throws<ArgumentException>(() => Biography("story", new string('é', 1025)).ToJson());
        Assert.Throws<ArgumentException>(() => Biography("story", "abc\0").ToJson());
        Assert.Throws<ArgumentException>(() => (spec with { Title = "Unexpected" }).ToJson());
        if (TestGameLocator.Locate() is not { } game) return;
        var content = new GameContent(game);
        var font = new SimsBitmapFont(content.Read(ClassicPanelLayout.BodyFont));
        var values = new Dictionary<string, string> { ["bio"] = "One\nTwo" };
        var dialog = content.CreatePluginDialog(panel, values, new(content), font, new());
        dialog.Prepare(new(1600, 1200), 2);
        Assert.Equal(369, dialog.Rect.Width);
        Assert.Equal(245, dialog.Rect.Height);
        Assert.Equal(337, dialog.InputRect.Width);
        Assert.Equal(164, dialog.InputRect.Height);
        Assert.Equal(dialog.Rect.Y + 16, dialog.InputRect.Y);
        Assert.Equal(dialog.InputRect.MaxY + 16, dialog.ButtonRects[0].Y);
        Assert.Equal("One\nTwo", dialog.Text);
        using var source = System.Text.Json.JsonDocument.Parse("""{"id":"story","biography":{"textBinding":"bio"}}""");
        var preview = new StudioRenderer(content).Render(new(source.RootElement, values, 1, SimsBitmapFont.SharpTextEnabled, null));
        Assert.Equal(new[] { "biography", "submit", "cancel" }, preview.Controls.Select(c => c.Id));
        Assert.Equal(dialog.Text, preview.Controls[0].Label);
        var editor = Assert.IsType<BiographyEditor>(dialog.Editor);
        editor.Handle(new Key.End(), true, false);
        Assert.Equal("One", editor.Selected);
        Assert.True(editor.Insert("Café"));
        editor.Handle(new Key.End(), false, true);
        editor.Handle(new Key.Enter(), false, false);
        editor.Insert("e\u0301");
        editor.Handle(new Key.Backspace(), false, false);
        Assert.Equal("Café\nTwo\n", dialog.Text);
        editor.Handle(new Key.Character("a"), false, true);
        Assert.False(editor.Insert(new string('a', 2049)));
        Assert.Equal(dialog.Text, editor.Selected);
        Assert.True(editor.Insert(new string('W', 2048)));
        editor.Handle(new Key.PageUp(), true, false);
        Assert.NotEmpty(editor.Selected);
        foreach (int length in new[] { 70, 800 })
        {
            editor.Reset(new string('W', length));
            var parts = new List<CGRect>();
            editor.Draw(null, (_, rect, _) => parts.Add(rect));
            var lines = parts.Where(r => r.Width > 1 && r.Height == dialog.InputFont.LineHeight).ToArray();
            Assert.NotEmpty(lines);
            Assert.All(lines, line =>
            {
                Assert.Equal(dialog.InputRect.X + 16, line.X);
                Assert.True(line.MaxX <= dialog.InputRect.MaxX - 16 - (length == 800 ? ClassicScrollbar.ScrollbarWidth : 0));
                Assert.True(line.Y >= dialog.InputRect.Y + 12 && line.MaxY <= dialog.InputRect.MaxY - 12);
            });
        }
        editor.Reset("hello\nworld");
        Assert.True(editor.Press(new(dialog.InputRect.X + 16, dialog.InputRect.Y + 12), false));
        editor.Drag(new(dialog.InputRect.X + 200, dialog.InputRect.Y + 12 + dialog.InputFont.LineHeight), true);
        Assert.Equal(dialog.Text, editor.Selected);
        Assert.False(editor.Dragging);
    }

    [InstalledFact]
    public void StudioUsesTheSameChoiceLabelsAndPictureFramesAsTheGame()
    {
        var game = E2E.E2EHarness.RequireGameDir();
        var content = new GameContent(game);
        var strings = new OriginalUIStrings(content);
        var font = new SimsBitmapFont(content.Read(ClassicPanelLayout.BodyFont));
        var spec = Choice("plan", "Family Day", "Where?", Answer("go", "Park", "destination"), new("cancel"))
            with { PortraitBinding = "friend" };
        var values = new Dictionary<string, string> { ["destination"] = "Beach" };
        var overlay = content.CreatePluginDialog(PanelDescription.FromJson(spec.ToJson()), values, strings, font, new());
        Assert.True(overlay.UsesPictureDialogStub);
        Assert.Equal(45, overlay.Illustration!.Value.FrameSize.Width);
        Assert.Equal(45, overlay.Illustration!.Value.FrameSize.Height);
        Assert.Equal("Beach", overlay.Dialog.Buttons[0].Label);
        Assert.Equal(strings.CancelButton(), overlay.Dialog.Buttons[1].Label);
        using var source = System.Text.Json.JsonDocument.Parse(spec.ToJson());
        var preview = new StudioRenderer(content).Render(new(source.RootElement, values, 1, SimsBitmapFont.SharpTextEnabled, "go"));
        Assert.Equal("go", preview.Controls[0].Id);
        Assert.Equal("Beach", preview.Controls[0].Label);
        Assert.True(preview.Controls[1].X >= preview.Controls[0].X + preview.Controls[0].Width);
    }

    [Fact]
    public void InvalidLayoutsAndCoordinatesAreRejected()
    {
        Assert.Throws<ArgumentException>(() => Window("a", "Title", 160, Row(Portrait("one", 100), Portrait("two", 100))).ToPanelJson());
        Assert.Throws<ArgumentException>(() => Window("a", "Title", 250, Label("repeat", "a"), Button("repeat", "b")).ToPanelJson());
        Assert.Throws<ArgumentException>(() => Window("a", "Title", 250, List("too-tall", 595)).ToPanelJson());
        var slider = PanelDescription.FromJson(Window("a", "Title", 250, Slider("range", 3, 3)).ToJson());
        Assert.Throws<ContentError>(() => slider.Validate());
        var bounds = new PanelDescription.Rect(0, 0, 800, 600);
        Assert.False(bounds.Contains(new(int.MaxValue, 0, 100, 100)));
    }

    [Fact]
    public void SelectionControlsValidateAndKeepReadOnlyListsSeparate()
    {
        PluginOption[] values = [Option("one", "First"), Option("two", "Second")];
        var window = Window("pick", "Pick", 238, SelectList("items", 88, values),
            Dropdown("price", values), Radio("show", values), List("legacy", 44));
        foreach (var source in new[] { window.ToJson(), window.ToPanelJson() })
        {
            var panel = PanelDescription.FromJson(source);
            panel.Validate();
            foreach (var item in panel.Elements.Take(3))
            {
                Assert.Equal(values, item.Options);
                Assert.Equal(item.Id, item.Binding);
                Assert.Equal(item.Id, item.Action);
            }
            Assert.Equal(22, panel.Elements[1].Frame.Height);
            Assert.Equal(50, panel.Elements[2].Frame.Height);
            Assert.Null(panel.Elements[3].Options);
            Assert.Null(panel.Elements[3].Action);
        }
        foreach (var invalid in new[] { Radio("empty"), SelectList("short", 55, values),
            Dropdown("twice", values[0], values[0]), Radio("bad", Option("bad", "one\ntwo")),
            Label("wrong", "Test") with { Options = values } })
            Assert.Throws<ArgumentException>(() => Window("pick", "Pick", 220, invalid).ToJson());
        Assert.Throws<ArgumentException>(() => Hud("pick", "Pick", 220, Dropdown("price", values)).ToJson());
    }

    [InstalledFact]
    public void ScrollbarCellsReassembleTheInstalledStripExactly()
    {
        var game = E2E.E2EHarness.RequireGameDir();
        var sheet = new SimsBitmap(new GameContent(game).Read(ClassicScrollbar.Resource));
        var bar = new ClassicScrollbar(sheet);
        var canvas = new StudioCanvas(204, 20);
        for (int i = 0; i < 12; i++)
        {
            var cell = bar.BitmapCell(i);
            Assert.Equal(new CGSize(17, 20), cell.Size);
            canvas.Draw(new(cell.Texture, new(i * 17, 0, 17, 20)), default);
        }
        Assert.Equal(sheet.Rgba, new PNGImage(canvas.Png(), 204, 20).Rgba);
        var parts = new List<OriginalGameplayOverlay.Image>();
        bar.Draw(new(0, 0, 17, 100), 1, 5, new(5, 6), (image, _) => parts.Add(image));
        Assert.Equal(new[] { bar.Cell(1), bar.Cell(3), bar.Cell(4), bar.Cell(2) }, parts);
    }

    [InstalledFact]
    public void SharpScrollGeometryTracksTheInstalledLightingAndStates()
    {
        var game = E2E.E2EHarness.RequireGameDir();
        var sheet = new SimsBitmap(new GameContent(game).Read(ClassicScrollbar.Resource));
        const int scale = 4;
        for (int i = 0; i < 12; i++)
        {
            var cell = SimsVectorUiKit.RenderWindowScrollCell(i, scale);
            Assert.Equal(new CGSize(17, 20), cell.LogicalSize);
            Assert.Equal(17 * scale, cell.PixelWidth);
            Assert.Equal(20 * scale, cell.PixelHeight);
            double error = 0;
            for (int y = 0; y < 20; y++)
            for (int x = 0; x < 17; x++)
            for (int channel = 0; channel < 3; channel++)
            {
                int sum = 0;
                for (int v = 0; v < scale; v++)
                for (int u = 0; u < scale; u++)
                    sum += cell.Rgba[((y * scale + v) * cell.PixelWidth + x * scale + u) * 4 + channel];
                int reference = sheet.Rgba[(y * sheet.Width + 17 * i + x) * 4 + channel];
                error += Math.Abs((double)sum / (scale * scale) - reference);
            }
            Assert.InRange(error / (17 * 20 * 3), 0, 9);
        }
        var arrow = SimsVectorUiKit.RenderWindowScrollCell(4, scale, standalone: true);
        Assert.Equal(0, arrow.Rgba[3]);
        Assert.Equal(255, arrow.Rgba[(10 * scale * arrow.PixelWidth + 8 * scale) * 4 + 3]);
    }

    [InstalledFact]
    public void PickerScrollCellsFollowTheInstalledArrowsGripAndTrack()
    {
        var game = E2E.E2EHarness.RequireGameDir();
        var sheet = new SimsBitmap(new GameContent(game).Read(ClassicScrollbar.PickerResource));
        var picker = new ClassicScrollbar(sheet, picker: true);
        for (int frame = 0; frame < 6; frame++)
        {
            var cell = SimsVectorUiKit.RenderPickerScrollCell(frame);
            Assert.Equal(new CGSize(25, 30), cell.LogicalSize);
            Assert.Equal((100, 120), (cell.PixelWidth, cell.PixelHeight));
            var bitmap = picker.BitmapCell(frame).Texture.Pixels;
            double error = 0;
            for (int y = 0; y < 30; y++)
            for (int x = 0; x < 25; x++)
            for (int c = 0; c < 3; c++)
            {
                int source = (y * sheet.Width + frame * 25 + x) * 4;
                int index = (y * 25 + x) * 4;
                if (bitmap[index + 3] == 0) continue;
                Assert.Equal(sheet.Rgba[source + c], bitmap[index + c]);
                double sum = 0;
                for (int v = 0; v < 4; v++)
                for (int u = 0; u < 4; u++)
                {
                    int i = ((y * 4 + v) * cell.PixelWidth + x * 4 + u) * 4;
                    sum += cell.Rgba[i + c] * cell.Rgba[i + 3] / 255.0;
                }
                error += Math.Abs(sum / 16 - bitmap[index + c]);
            }
            Assert.InRange(error / (25 * 30 * 3), 0, frame == 3 ? 2 : 8);
        }
        var arrow = SimsVectorUiKit.RenderPickerScrollCell(0);
        Assert.Equal(0, arrow.Rgba[3]);
        Assert.True(arrow.Rgba[((arrow.PixelHeight - 1) * arrow.PixelWidth + 18) * 4] < 80);
    }

    [InstalledFact]
    public void FamilyPickerDragsAtTheGrabPointAndKeepsSelection()
    {
        var game = E2E.E2EHarness.RequireGameDir();
        var content = new GameContent(game);
        var families = Enumerable.Range(1, 16).Select(i => new OriginalFamilyPickerOverlay.Family(
            i, $"Family {i}", 0, 0, 0, [], null, null)).ToArray();
        var font = new SimsBitmapFont(content.Read(ClassicPanelLayout.BodyFont));
        var picker = new OriginalFamilyPickerOverlay(0, families, content, font, new(), new(content));
        var canvas = new CGSize(1300, 900);
        CGPoint Point(double y) => new(50 + 775 * 1.5, y * 1.5);
        double Top() => picker.Controls(canvas).Single(c => c.Label == "Scroll Thumb").Rect.Y / 1.5;
        picker.MoveSelection(1);
        Assert.Equal(106, Top());
        Assert.True(picker.BeginPress(Point(108), canvas, 1));
        picker.Hover(Point(267), canvas);
        Assert.Equal(265, Top());
        picker.Scroll(1);
        Assert.Equal(265, Top());
        Assert.False(picker.EndPress(new(400, 895), canvas, 1));
        Assert.Equal(424, Top());
        Assert.Equal(1, picker.SelectedFamily!.Id);
        picker.Click(Point(200), canvas);
        Assert.Equal(233, Top());
        Assert.True(picker.BeginPress(Point(244), canvas, 1));
        picker.CancelPress();
        picker.Hover(Point(5), canvas);
        Assert.Equal(233, Top());
        var shortList = new OriginalFamilyPickerOverlay(0, families[..6], content, font, new(), new(content));
        Assert.DoesNotContain(shortList.Controls(canvas), c => c.Label == "Scroll Thumb");
    }

    [InstalledTheory]
    [InlineData(false, "ScrollLeft")]
    [InlineData(true, "ScrollRight")]
    public void InventoryArrowsFollowInstalledStates(bool right, string name)
    {
        var game = E2E.E2EHarness.RequireGameDir();
        var bitmap = new SimsBitmap(new GameContent(game).Read($"UIGraphics/CPanel/Buttons/{name}.bmp"));
        var original = OriginalGameplayOverlay.CreateImage(new(), bitmap.Width, bitmap.Height, bitmap.Rgba, magenta: true);
        var sharp = SimsVectorUiKit.ToOverlayImage(SimsVectorUiKit.RenderScrollArrowStrip(right));
        Assert.Equal(original.Size, sharp.Size);
        Assert.Equal(new CGSize(36, 49), sharp.Size);
        for (int state = 0; state < 4; state++)
        {
            double error = 0;
            for (int y = 0; y < 49; y++)
            for (int x = state * 9; x < (state + 1) * 9; x++)
            for (int c = 0; c < 3; c++)
            {
                double Composite(UITexture texture, int px, int py)
                {
                    int i = (py * texture.Width + px) * 4;
                    return texture.Pixels[i + c] + (c == 2 ? 82 : 0) * (1 - texture.Pixels[i + 3] / 255.0);
                }
                double sum = 0;
                for (int dy = 0; dy < 4; dy++)
                for (int dx = 0; dx < 4; dx++)
                    sum += Composite(sharp.Texture, x * 4 + dx, y * 4 + dy);
                error += Math.Abs(sum / 16 - Composite(original.Texture, x, y));
            }
            Assert.InRange(error / (9 * 49 * 3), 0, 8);
        }
    }

    [Fact]
    public void InventoryUsesWholePagesAndStableItemValues()
    {
        var options = Enumerable.Range(0, 8).Select(i =>
            InventoryItem($"item{i}", $"Ingredient {i}", new(7, "TokensMagic.iff", (ushort)(2000 + i)), i + 1)).ToArray();
        var spec = Window("picker", "Inventory", 264, Inventory("items", options));
        var panel = PanelDescription.FromJson(spec.ToJson());
        panel.Validate();
        PanelDescription.FromJson(spec.ToPanelJson()).Validate();
        Assert.Throws<ArgumentException>(() => Window("bad", "Test", 260, Inventory("bad", Option("a", "A"))).ToJson());
        Assert.Throws<ArgumentException>(() => Window("bad", "Test", 260, Inventory("bad",
            InventoryItem("a", "A", new(7, "../TokensMagic.iff", 2000)))).ToJson());
        Assert.Throws<ArgumentException>(() => Window("bad", "Test", 260, Inventory("bad", options[0] with { Count = 0 })).ToJson());
        Assert.Throws<ArgumentException>(() => Window("bad", "Test", 260, Dropdown("bad", options)).ToJson());
        Assert.Throws<ArgumentException>(() => Window("bad", "Test", 260,
            SelectorGroup(Selector("other", "Other Items", "invOther"), Selector("family", "Family", "relFamily"))).ToJson());
        if (TestGameLocator.Locate() is not { } game) return;
        var content = new GameContent(game);
        var ui = new OriginalPluginPanelOverlay("test", panel, content,
            new SimsBitmapFont(content.Read(ClassicPanelLayout.BodyFont)), new(), "OK");
        var events = new List<(string, string)>();
        ui.Changed += (key, value) => events.Add((key, value));
        var canvas = new CGSize(800, 600);
        var list = panel.Elements[0];
        var view = ui.ChoiceLayout(list, canvas);
        Assert.Equal((42, 5, 5), (view.Pitch, view.Count, view.Maximum));
        Assert.Equal(6, ui.ChoiceTargets(list, canvas).Count());
        Assert.True(ui.BeginInput(new(view.Arrow(true).MidX, view.Arrow(true).MidY), canvas));
        view = ui.ChoiceLayout(list, canvas);
        Assert.Equal((5, 3), (view.First, view.Count));
        Assert.Equal(4, ui.ChoiceTargets(list, canvas).Count());
        Assert.True(ui.BeginInput(new(view.Rows.MaxX + 1, view.Rows.MidY), canvas));
        Assert.Empty(events);
        var point = new CGPoint(view.Row(6).MidX, view.Rows.MidY);
        ui.Hover(point, canvas, 1);
        Assert.Equal("Ingredient 6 ×7", ui.Tooltip(canvas)?.Text);
        Assert.True(ui.BeginInput(point, canvas));
        Assert.Equal(("items", "item6"), Assert.Single(events));
        Assert.True(ui.EditKey(new Key.PageUp()));
        Assert.Equal(("items", "item1"), events.Last());
        Assert.Equal(0, ui.ChoiceLayout(list, canvas).First);
        ui.ScrollChoices(point, canvas, 1);
        Assert.Equal(5, ui.ChoiceLayout(list, canvas).First);
        ui.Update(new Dictionary<string, string> { ["items"] = "item2" });
        Assert.Equal(0, ui.ChoiceLayout(list, canvas).First);
        Assert.Equal(2, events.Count);
    }

    [Fact]
    public void FamilyListSharesPickerScrollingAndEmitsOnlySelectionChanges()
    {
        var options = Enumerable.Range(1, 12).Select(i => FamilyOption($"family{i}", $"Family {i}", $"member{i}")).ToArray();
        var spec = Window("picker", "Families", 300, FamilyList("families", 3, options));
        var panel = PanelDescription.FromJson(spec.ToJson());
        panel.Validate();
        PanelDescription.FromJson(spec.ToPanelJson()).Validate();
        Assert.Throws<ArgumentException>(() => Window("bad", "Test", 300, FamilyList("bad", 1, options)).ToJson());
        Assert.Throws<ArgumentException>(() => Window("bad", "Test", 238, FamilyList("bad", 2, options)).ToJson());
        Assert.Throws<ArgumentException>(() => Window("bad", "Test", 300, FamilyList("bad", 2, Option("a", "A"))).ToJson());
        Assert.Throws<ArgumentException>(() => Window("bad", "Test", 300, Dropdown("bad", options)).ToJson());
        if (TestGameLocator.Locate() is not { } game) return;
        var content = new GameContent(game);
        var ui = new OriginalPluginPanelOverlay("test", panel, content,
            new SimsBitmapFont(content.Read(ClassicPanelLayout.BodyFont)), new(), "OK");
        var events = new List<(string, string)>();
        ui.Changed += (key, value) => events.Add((key, value));
        var canvas = new CGSize(800, 600);
        var list = panel.Elements[0];
        var view = ui.ChoiceLayout(list, canvas);
        Assert.Equal((25d, 204d, 30d), (view.Bar.Width, view.Bar.Height, view.ButtonHeight));
        Assert.True(ui.BeginInput(new(view.Bar.MidX, view.Bar.Y + 32), canvas));
        Assert.True(ui.Dragging);
        ui.Slide(new(0, 600), canvas, true);
        Assert.False(ui.Dragging);
        Assert.Equal(9, ui.ChoiceLayout(list, canvas).First);
        ui.ScrollChoices(new(view.Rows.MidX, view.Rows.MidY), canvas, -1);
        Assert.Equal(8, ui.ChoiceLayout(list, canvas).First);
        Assert.Empty(events);
        Assert.True(ui.BeginInput(new(view.Rows.MidX, view.Rows.MidY), canvas));
        Assert.Equal(("families", "family10"), Assert.Single(events));
        Assert.True(ui.EditKey(new Key.End()));
        Assert.Equal(("families", "family12"), events.Last());
        Assert.Equal(9, ui.ChoiceLayout(list, canvas).First);
    }

    [InstalledFact]
    public void ChoicesHandleScrollingKeyboardAndPopupCapture()
    {
        var game = E2E.E2EHarness.RequireGameDir();
        var content = new GameContent(game);
        var options = Enumerable.Range(1, 14).Select(i => Option(i.ToString(), $"Choice {i}")).ToArray();
        var spec = Window("test", "Options", 260, SelectList("items", 108, options),
            Dropdown("price", options), Radio("group", options[..2]));
        var panel = PanelDescription.FromJson(spec.ToJson());
        var ui = new OriginalPluginPanelOverlay("test", panel, content,
            new SimsBitmapFont(content.Read(ClassicPanelLayout.BodyFont)), new(), "OK");
        var events = new List<(string, string)>();
        ui.Changed += (key, value) => events.Add((key, value));
        ui.Update(new Dictionary<string, string> { ["items"] = "14", ["price"] = "2" });
        var canvas = new CGSize(800, 600);
        var list = panel.Elements[0];
        var menu = panel.Elements[1];
        var radio = panel.Elements[2];
        static CGPoint Center(CGRect rect) => new(rect.MidX, rect.MidY);
        var view = ui.ChoiceLayout(list, canvas);
        Assert.Equal(view.Maximum, view.First);
        ui.ScrollChoices(Center(view.Rows), canvas, -1);
        Assert.Equal(view.Maximum - 1, ui.ChoiceLayout(list, canvas).First);
        ui.ScrollChoices(Center(view.Rows), canvas, -100);
        Assert.True(ui.BeginInput(Center(ClassicScrollbar.ScrollbarThumbRect(view.Bar, 0, view.Maximum)), canvas));
        Assert.True(ui.Dragging);
        ui.Slide(new(0, view.Bar.MaxY + 100), canvas, true);
        Assert.False(ui.Dragging);
        Assert.Equal(view.Maximum, ui.ChoiceLayout(list, canvas).First);
        Assert.Empty(events);
        Assert.True(ui.BeginInput(Center(ui.ElementRect(menu, canvas)), canvas));
        Assert.True(ui.EditKey(new SimsSDL.LiveController.Key.End()));
        Assert.True(ui.EditKey(new SimsSDL.LiveController.Key.Escape()));
        Assert.Empty(events);
        ui.BeginInput(Center(ui.ElementRect(menu, canvas)), canvas);
        ui.BeginInput(CGPoint.Zero, canvas);
        Assert.Empty(events);
        ui.BeginInput(Center(ui.ElementRect(menu, canvas)), canvas);
        var covered = Center(ui.CloseRect(canvas));
        int coveredIndex = ui.ChoiceLayout(menu, canvas).At(covered);
        Assert.True(coveredIndex >= 0);
        ui.BeginInput(covered, canvas);
        Assert.Equal(("price", options[coveredIndex].Value), Assert.Single(events));
        events.Clear();
        ui.BeginInput(Center(ui.ElementRect(menu, canvas)), canvas);
        ui.EditKey(new SimsSDL.LiveController.Key.End());
        ui.EditKey(new SimsSDL.LiveController.Key.Enter());
        ui.BeginInput(Center(ui.ChoiceLayout(radio, canvas).Row(1)), canvas);
        ui.BeginInput(Center(view.Row(view.First)), canvas);
        Assert.Equal(new[] { ("price", "14"), ("group", "2"), ("items", (view.First + 1).ToString()) }, events);
        ui.Anchor = new(0, 580, 10, 10);
        var popup = ui.ChoiceLayout(menu, canvas).Area;
        Assert.True(popup.Y >= 0 && popup.MaxY <= ui.ElementRect(menu, canvas).Y);
    }

    [InstalledFact]
    public void StudioUsesInstalledButtonHeightAndDialogSpacing()
    {
        var game = E2E.E2EHarness.RequireGameDir();
        var content = new GameContent(game);
        var sheet = new SimsBitmap(content.Read("UIGraphics/Shared/Sys/WinBtn.bmp"));
        Assert.Equal(ButtonHeight, sheet.Height);
        Assert.Equal(33, ButtonHeight);
        Assert.Equal(44, 2 * ButtonInset);
        var studio = new StudioRenderer(content);
        var window = Window("sample", "Preview", 320, Button("details", "Hide details") with { Width = 124 });
        using var source = System.Text.Json.JsonDocument.Parse(window.ToJson());
        var request = new StudioRenderer.Request(source.RootElement, new(), 1, SimsBitmapFont.SharpTextEnabled, null);
        var normal = studio.Render(request);
        var button = normal.Controls.Single(c => c.Id == "details");
        var close = normal.Controls.Single(c => c.Id == "close");
        Assert.Equal(124, button.Width);
        Assert.Equal(ButtonHeight, button.Height);
        Assert.Equal(MinimumButtonWidth, close.Width);
        Assert.Equal(ButtonBottomMargin, normal.Height - close.Height - close.Y);
        var hovered = studio.Render(request with { Hover = "details" });
        Assert.False(normal.Png.SequenceEqual(hovered.Png));
        var enlarged = studio.Render(request with { Scale = 2 });
        Assert.Equal(normal.Width, enlarged.Width);
        Assert.Equal(normal.Height, enlarged.Height);
        Assert.True(new PNGImage(enlarged.Png, (int)normal.Width * 2, (int)normal.Height * 2).Rgba.Length > 0);
        Assert.Throws<ContentError>(() => studio.Render(request with { Scale = 8 }));
    }

    [InstalledFact]
    public void SharpLabelsKeepTheInstalledAdvancesAndSpaces()
    {
        var game = E2E.E2EHarness.RequireGameDir();
        var content = new GameContent(game);
        bool original = SimsBitmapFont.SharpTextEnabled;
        try
        {
            foreach (string size in new[] { "07", "08", "09", "10", "12" })
            {
                var font = new SimsBitmapFont(content.Read($"UIGraphics/Fonts/variablesans_{size}.ffn"));
                if (size == "08")
                {
                    Assert.Equal(40, font.TextWidth("Hunger"));
                    Assert.Equal(38, font.TextWidth("Energy"));
                }
                foreach (string label in new[] { "Hunger", "Energy", "Hide details", "A new sofa", "§2,458 left", "Wii AV!" })
                {
                    SimsBitmapFont.SharpTextEnabled = false;
                    var bitmap = font.RasterizeHiDpi(label, (255, 255, 255), 0);
                    SimsBitmapFont.SharpTextEnabled = true;
                    var sharp = font.RasterizeHiDpi(label, (255, 255, 255), 0);
                    Assert.Equal(bitmap.LogicalWidth, sharp.LogicalWidth);
                    Assert.Equal(bitmap.LogicalHeight, sharp.LogicalHeight);
                    Assert.Equal(bitmap.LogicalWidth, font.TextWidth(label));
                    int origin = 0;
                    foreach (char ch in label)
                    {
                        var single = font.RasterizeHiDpi(ch.ToString(), (255, 255, 255), 0);
                        for (int y = 0; y < single.PixelHeight; y++)
                        for (int x = 1; x < single.PixelWidth - 1; x++)
                        {
                            int alpha = single.Rgba[(y * single.PixelWidth + x) * 4 + 3];
                            if (alpha > 127) Assert.True(sharp.Rgba[(y * sharp.PixelWidth + x + origin) * 4 + 3] > 127);
                        }
                        origin += single.PixelWidth;
                    }
                    Assert.Equal(sharp.PixelWidth, origin);
                }
            }
        }
        finally { SimsBitmapFont.SharpTextEnabled = original; }
    }

    [InstalledTheory]
    [InlineData("Mood", 32, 39)]
    [InlineData("House", 27, 30)]
    [InlineData("Job", 27, 30)]
    [InlineData("Relationship", 27, 30)]
    [InlineData("Interest", 27, 30)]
    [InlineData("Personality", 27, 30)]
    [InlineData("Gift", 27, 30)]
    public void TabRimFollowsInstalledNormalAndSelectedFrames(string name, int width, int height)
    {
        var game = E2E.E2EHarness.RequireGameDir();
        var bmp = new SimsBitmap(new GameContent(game).Read($"UIGraphics/CPanel/Buttons/{name}.bmp"));
        var sharp = SimsVectorUiKit.TryRenderSubpanelTabStrip(name, width, height, 4)!.Value;
        Assert.Equal(width * 4, bmp.Width);
        Assert.Equal(height, bmp.Height);
        double Channel(int x, int y, int state, int channel)
        {
            double total = 0;
            for (int dy = 0; dy < 4; dy++)
            for (int dx = 0; dx < 4; dx++)
            {
                int i = ((y * 4 + dy) * sharp.PixelWidth + (x + width * state) * 4 + dx) * 4;
                total += sharp.Rgba[i + channel] * (sharp.Rgba[i + 3] / 255.0);
            }
            return total / 16;
        }
        void CompareInk(int x, int y)
        {
            int i = (y * bmp.Width + x) * 4;
            double reference = bmp.Rgba[i] - bmp.Rgba[i + width * 4];
            double actual = Channel(x, y, 0, 0) - Channel(x, y, 1, 0);
            Assert.InRange(Math.Abs(actual - reference), 0, 8);
        }
        for (int i = 0; i < 3; i++)
        {
            CompareInk(i, 6);
            CompareInk(width - 1 - i, 6);
            CompareInk(6, i);
            CompareInk(4, height - 1 - i);
        }
        if (name == "Mood")
        {
            Assert.True(Channel(9, 2, 0, 2) < 8);
            Assert.True(Channel(9, 3, 0, 2) > 80);
            Assert.True(Channel(9, 2, 3, 2) > 80);
        }
    }

    [InstalledTheory]
    [InlineData("Buttons/Gift", 2)]
    [InlineData("Buttons/Interest", 2)]
    [InlineData("Buttons/Job", 2)]
    [InlineData("Buttons/House", 2)]
    [InlineData("Buttons/ToolBtnHand")]
    [InlineData("Buttons/ToolBtnRoof")]
    [InlineData("Buttons/Undo")]
    [InlineData("Buttons/Redo")]
    [InlineData("Buttons/OptSave")]
    [InlineData("Buttons/OptGraphics")]
    [InlineData("Buttons/CamFrameSmall")]
    [InlineData("Catalog/BuyFElectronics")]
    [InlineData("Catalog/BuyFDecorative")]
    [InlineData("Catalog/BuyFMisc")]
    [InlineData("Catalog/BuyRMisc")]
    [InlineData("Catalog/BuyRLiving")]
    public void GameplayGlyphFitsInstalledButton(string asset, int rim = 0)
    {
        var game = E2E.E2EHarness.RequireGameDir();
        string path = $"UIGraphics/CPanel/{asset}.bmp";
        var bmp = new SimsBitmap(new GameContent(game).Read(path));
        int width = bmp.Width / 4, height = bmp.Height;
        var sharp = ClassicControlPanel.SharpStrip(path, width, height)!.Value;
        Assert.Equal(bmp.Width * 4, sharp.PixelWidth);
        Assert.Equal(height * 4, sharp.PixelHeight);

        (CGRect Bounds, double Ink) Measure(byte[] pixels, int scale)
        {
            int left = width * scale, top = height * scale, right = 0, bottom = 0;
            double ink = 0;
            for (int y = rim * scale; y < (height - rim) * scale; y++)
            for (int x = rim * scale; x < (width - rim) * scale; x++)
            {
                int normal = (y * bmp.Width * scale + x) * 4;
                int selected = normal + width * scale * 4;
                double change = (pixels[normal] * pixels[normal + 3] - pixels[selected] * pixels[selected + 3]) / 255.0;
                ink += Math.Clamp(change / 198, 0, 1);
                if (change < 99) continue;
                left = Math.Min(x, left);
                top = Math.Min(y, top);
                right = Math.Max(x + 1, right);
                bottom = Math.Max(y + 1, bottom);
            }
            return (new((double)left / scale, (double)top / scale, (double)(right - left) / scale,
                (double)(bottom - top) / scale), ink / (scale * scale));
        }

        var original = Measure(bmp.Rgba, 1);
        var vector = Measure(sharp.Rgba, 4);
        Assert.InRange(vector.Ink / original.Ink, 0.87, 1.13);
        Assert.InRange(Math.Abs(vector.Bounds.MinX - original.Bounds.MinX), 0, 1);
        Assert.InRange(Math.Abs(vector.Bounds.MinY - original.Bounds.MinY), 0, 1);
        Assert.InRange(Math.Abs(vector.Bounds.MaxX - original.Bounds.MaxX), 0, 1);
        Assert.InRange(Math.Abs(vector.Bounds.MaxY - original.Bounds.MaxY), 0, 1);
    }

    [InstalledFact]
    public void SharpCloseBoxKeepsAllFourInstalledFlatColors()
    {
        var game = E2E.E2EHarness.RequireGameDir();
        var sheet = new SimsBitmap(new GameContent(game).Read("UIGraphics/Shared/Sys/CloseBox.bmp"));
        var sharp = SimsVectorUiKit.RenderWindowSmallBoxStrip(true, scale: 4);
        Assert.Equal(sheet.Width * 4, sharp.PixelWidth);
        Assert.Equal(sheet.Height * 4, sharp.PixelHeight);
        for (int state = 0; state < 4; state++)
        {
            int reference = (sheet.Width * (sheet.Height / 2) + state * 12 + 6) * 4;
            int solid = 0;
            for (int y = 0; y < sharp.PixelHeight; y++)
            for (int x = state * 48; x < (state + 1) * 48; x++)
            {
                int offset = (y * sharp.PixelWidth + x) * 4;
                if (sharp.Rgba[offset + 3] != 255) continue;
                Assert.True(sharp.Rgba.AsSpan(offset, 3).SequenceEqual(sheet.Rgba.AsSpan(reference, 3)));
                solid++;
            }
            Assert.True(solid > 0);
        }
    }

    [Fact]
    public void HudLayoutReservesTheOriginalTileInfoCloseBox()
    {
        var spec = Hud("shortcuts", "Tools", 180,
            Row(Icon("job", "Work", "UIGraphics/CPanel/Buttons/Job.bmp", 27, 30), Checkbox("funds", "Funds")));
        var panel = PanelDescription.FromJson(spec.ToJson());
        panel.Validate();
        Assert.True(panel.Hud);
        Assert.Equal(40, panel.Frame.Height);
        Assert.Equal(5, panel.Elements[0].Frame.Y);
        Assert.Equal("job", panel.Elements[0].Action);
        var frame = OriginalHudLayout.Frame(new(800, 600), 180, panel.Frame.Height, false, 0);
        Assert.Equal(new CGRect(615, 455, 180, 40), frame);
        var close = OriginalHudLayout.CloseBox(frame, new(48, 11));
        Assert.Equal(new CGRect(778, 460, 12, 11), close);
        Assert.Equal(5, close.MinX - frame.MinX - panel.Elements[1].Frame.CGRect.MaxX);
        Assert.Equal(new CGRect(779, 459, 12, 11), OriginalPictureInPictureLayout.CloseBoxRect(frame));
        Assert.Throws<ArgumentException>(() => Hud("a", "Tracker", 160, Slider("range")).ToJson());
        Assert.Throws<ArgumentException>(() => Hud("a", "Tracker", 160, Input("name")).ToJson());
        Assert.Throws<ArgumentException>(() => Hud("a", "Tracker", 160, List("items", 180)).ToJson());
        Assert.Throws<ArgumentException>(() => (Notice("a", "Hi", "Hello") with { Hud = true }).ToJson());
        var invalid = PanelDescription.FromJson(Hud("a", "Tracker", 160, Icon("bad", "Bad", "../foo.bmp", 27, 30)).ToJson());
        Assert.Throws<ContentError>(() => invalid.Validate());
    }

    [InstalledTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void StudioHudUsesInstalledIconFramesAndMotiveBars(bool sharp)
    {
        var game = E2E.E2EHarness.RequireGameDir();
        var content = new GameContent(game);
        var studio = new StudioRenderer(content);
        const string resource = "UIGraphics/CPanel/Buttons/Mood.bmp";
        var icon = new SimsBitmap(content.Read(resource));
        var sheet = new SimsBitmap(content.Read("UIGraphics/Shared/Sys/CloseBox.bmp"));
        var spec = Hud("needs", "Needs", 190, Row(Icon("mood", "Mood", resource, 32, 39), Need("energy")));
        using var source = System.Text.Json.JsonDocument.Parse(spec.ToJson());
        var request = new StudioRenderer.Request(source.RootElement, new() { ["energy"] = "-65" }, 1, sharp, null);
        var normal = studio.Render(request);
        var mood = normal.Controls.Single(c => c.Id == "mood");
        var need = normal.Controls.Single(c => c.Id == "energy");
        var close = normal.Controls.Single(c => c.Id == "close");
        Assert.Equal(icon.Width / 4, mood.Width);
        Assert.Equal(icon.Height, mood.Height);
        Assert.Equal(60, need.Width);
        Assert.Equal(5, need.Height);
        Assert.Equal(sheet.Width / 4, close.Width);
        Assert.Equal(sheet.Height, close.Height);
        Assert.Equal(5, close.Y);
        Assert.Equal(5, normal.Width - close.X - close.Width);
        Assert.False(normal.Png.SequenceEqual(studio.Render(request with { Hover = "mood" }).Png));
        Assert.False(normal.Png.SequenceEqual(studio.Render(request with { Hover = "close" }).Png));
        Assert.Equal(normal.Controls, studio.Render(request with { Scale = 3.1f }).Controls);
        var docked = studio.Render(request with { Docked = true });
        Assert.Equal(normal.Controls, docked.Controls);
        Assert.False(normal.Png.SequenceEqual(docked.Png));
        request.Values["energy"] = "70";
        Assert.False(normal.Png.SequenceEqual(studio.Render(request).Png));
    }

    [Fact]
    public void FieldsRejectControlsAndKeepSurrogatePairsTogether()
    {
        Assert.Equal("abc", ClassicUi.Append("a", "b\tc\n", 4));
        Assert.Equal("abc", ClassicUi.Append("abc", "😀", 4));
        Assert.Equal("abc😀", ClassicUi.Append("abc", "😀", 5));
    }

    [Fact]
    public void SearchRanksNamesAndMatchesCategoriesAcrossModes()
    {
        CatalogSample[] items = [new("Outdoor lamp", 10, 4, 7), new("Windsor Door", 300, 6, 8),
            new("Oak", 5, Pattern: 1, Kind: "floor"), new("Oak", 8, Pattern: 1, Kind: "wall")];
        Assert.Equal(6u, CatalogSearchOverlay.Match(items, "door")[0].Guid);
        Assert.Equal("floor", Assert.Single(CatalogSearchOverlay.Match(items, "oak FLOOR")).Kind);
        Assert.Equal("wall", Assert.Single(CatalogSearchOverlay.Match(items, "wallpaper")).Kind);
        Assert.Empty(CatalogSearchOverlay.Match(items, " "));
    }

    [Theory]
    [InlineData(1, "Livin' Large")]
    [InlineData(2, "House Party")]
    [InlineData(3, "Hot Date")]
    [InlineData(4, "Vacation")]
    [InlineData(5, "Unleashed")]
    [InlineData(6, "Superstar")]
    [InlineData(7, "Makin' Magic")]
    public void CatalogExpansionCodesAndNamesFindTheSameMaterials(int number, string pack)
    {
        string file = number == 1 ? "ExpansionPack" : $"ExpansionPack{number}";
        string origin = CatalogSample.MaterialPack($@"C:\Game\{file}.far:WallsAndFloors\paper.wll");
        Assert.Equal(pack, origin);
        CatalogSample[] items = [new("Paper", 4, Kind: "wall", Pack: origin), new(pack, 2, Kind: "wall", Pack: "Base Game")];
        Assert.Equal(items[0], Assert.Single(CatalogSearchOverlay.Match(items, $"ep{number} wallpaper")));
        Assert.Equal(items[0], Assert.Single(CatalogSearchOverlay.Match(items, "paper " + pack.Replace("'", "’"))));
        Assert.Empty(CatalogSearchOverlay.Match(items, pack + " floor"));
    }

    [Fact]
    public void CatalogPackSearchPrioritizesTheCurrentModeAndKeepsCrossModeResults()
    {
        CatalogSample[] items = [new("Oak", 3, Kind: "floor", Pack: "Hot Date"), new("Chair", 90, 4, Pack: "Hot Date"),
            new("Oak Door", 45, 5, 8, Pack: "Hot Date"), new("Chair", 10, 6, Pack: "Base Game")];
        Assert.Equal([items[1], items[0], items[2]], CatalogSearchOverlay.Match(items, "hot date"));
        Assert.Equal([items[0], items[2], items[1]], CatalogSearchOverlay.Match(items, "EP3", building: true));
        Assert.Equal(items[1], Assert.Single(CatalogSearchOverlay.Match(items, "chair Hot Date", building: true)));
    }

    [Fact]
    public void CustomSearchFindsDownloadsByTitleAndFileAndExcludesRegularCatalogNames()
    {
        string download = CatalogSample.PackName(Content.ObjectScan.Downloads);
        string userObject = CatalogSample.PackName(Content.ObjectScan.UserObjects);
        string wall = CatalogSample.MaterialPack(@"GameData\Walls\vine.wll");
        string? file = CatalogSample.CustomFileName(download, @"C:\Downloads\Collection.far::Chairs\Retro_Seat.iff");
        Assert.Equal("Retro_Seat.iff", file);
        Assert.Null(CatalogSample.CustomFileName("Base Game", "Objects.far::chair.iff"));
        CatalogSample[] items = [
            new("Custom Chair", 5, 1, Pack: "Base Game"),
            new("Daisy Chair", 20, 2, Pack: download, FileName: file),
            new("Table", 55, 3, 1, Pack: userObject),
            new("Leaves", 4, Kind: "wall", Pack: wall, FileName: "vine.wll"),
            new("Birthday Cake", 30, 4, Pack: "Maxis Downloads")];
        foreach (string query in new[] { "custom", "Custom   Content", "CC" })
            Assert.Equal([items[1], items[2], items[3]], CatalogSearchOverlay.Match(items, query));
        foreach (string query in new[] { "daisy chair", "custom chair", "retro seat", "cc retro_seat.iff" })
            Assert.Equal(items[1], Assert.Single(CatalogSearchOverlay.Match(items, query)));
        Assert.Equal(items[3], Assert.Single(CatalogSearchOverlay.Match(items, "vine custom content")));
        Assert.Equal(items[3], CatalogSearchOverlay.Match(items, "custom", building: true)[0]);
        Assert.Equal(items[4], Assert.Single(CatalogSearchOverlay.Match(items, "maxis")));
        Assert.Equal(items[4], Assert.Single(CatalogSearchOverlay.Match(items, "birthday cake")));
        Assert.Empty(CatalogSearchOverlay.Match(items, "cc birthday cake"));
    }

    [Fact]
    public void CatalogOriginsUseRelativeManifestPathsForLooseMaterials()
    {
        var root = Directory.CreateTempSubdirectory("catalog-origin");
        try
        {
            var support = root.CreateSubdirectory("Support");
            File.WriteAllLines(Path.Combine(support.FullName, "mnfst.txt"),
                ["\"GameData/Floors/FloorJadeTile.flr\"", @"GameData\Walls\WallFabric.wll"]);
            string mount = root.CreateSubdirectory("mount").FullName;
            var origins = new CatalogOrigins(mount, root.FullName);
            Assert.Equal("Maxis Downloads", origins.MaterialPack(Path.Combine(mount, "GameData", "Floors", "floorjadetile.flr")));
            Assert.Equal("Maxis Downloads", origins.MaterialPack("GameData/Walls/WallFabric.wll"));
            Assert.Equal("Custom Content", origins.MaterialPack("Downloads/MySet/WallFabric.wll"));
            Assert.Equal("Custom Content", origins.MaterialPack("GameData/Floors/MyTile.flr"));
            Assert.Equal("Hot Date", origins.MaterialPack("ExpansionPack3.far:floor.flr"));
        }
        finally { root.Delete(true); }
    }

    [InstalledFact]
    public void MaxisDownloadsStayOutOfCustomContentWithOrWithoutAnInstallerManifest()
    {
        string game = E2E.E2EHarness.RequireGameDir();
        string archive = Path.Combine(game, "Downloads", "BirthdayCake", "BirthdayCake.far");
        Assert.True(File.Exists(archive));
        foreach (string install in new[] { game, Path.Combine(game, "Downloads") })
        {
            var origins = new CatalogOrigins(game, install);
            Assert.True(origins.IsMaxisDownload(archive + "::birthdaycake.iff"));
            Assert.False(origins.IsMaxisDownload(Path.Combine(game, "Downloads", "BirthdayCake", "mycake.iff")));
        }
    }

    [Fact]
    public void CatalogSearchMatchesPositiveNeedRatingsAndRanksStrongestFirst()
    {
        CatalogSample[] items = [
            new("Energy poster", 1, 1, Pack: "Hot Date", Ratings: [0, 0, 0, 0, 0, 0, -1, 0]),
            new("Cot", 45, 2, Pack: "Hot Date", Ratings: [0, 1, 0, 0, 3, 0, 0, 0]),
            new("Luxury bed", 900, 3, Pack: "Hot Date", Ratings: [0, 7, 0, 0, 8, 0, 4, 0]),
            new("Double bed", 100, 4, Pack: "Base Game", Ratings: [0, 0, 0, 0, 5, 0, 0, 0]),
            new("Phone", 12, 5, Ratings: [0, 0, 0, 0, 0, 0, 0, 1]),
            new("Oak", 2, Kind: "floor")];
        Assert.Equal([items[2], items[3], items[1]], CatalogSearchOverlay.Match(items, "Energy"));
        Assert.Equal([items[2], items[1]], CatalogSearchOverlay.Match(items, "Hot Date energy"));
        Assert.Equal(items[2], Assert.Single(CatalogSearchOverlay.Match(items, "comfort bed energy")));
        Assert.Equal(items[2], Assert.Single(CatalogSearchOverlay.Match(items, "environment")));
        Assert.Equal(items[4], Assert.Single(CatalogSearchOverlay.Match(items, "social")));
        Assert.Equal(4, CatalogSearchOverlay.Match(items, "mood").Length);
    }

    [InstalledFact]
    public void CatalogSearchPagesRequestAndSelectOnlyVisibleThumbnails()
    {
        var content = new GameContent(E2E.E2EHarness.RequireGameDir());
        var font = new SimsBitmapFont(content.Read("UIGraphics/Fonts/variablesans_08.ffn"));
        var search = new CatalogSearchOverlay(content, new(), font);
        var canvas = new CGSize(800, 600);
        var grid = CatalogSearchOverlay.Grid(canvas);
        Assert.True(grid.Capacity > OriginalBuyLayout.Capacity(canvas));
        Assert.True(grid.Capacity > OriginalBuildLayout.Capacity(canvas));
        var field = ClassicUi.SearchText(CatalogSearchOverlay.Field(canvas));
        search.Press(field.Origin, canvas, false, building: true);
        search.Drag(field.Origin, canvas, true);
        var items = Enumerable.Range(1, grid.Capacity + 2).Select(i => new CatalogSample($"Tile {i}", i,
            Pattern: (ushort)i, Kind: "floor", Pack: "House Party")).ToArray();
        search.Load(items);
        search.Insert("EP2");
        search.RequestIcons(grid, page =>
        {
            Assert.Equal(items[..grid.Capacity], page);
            return "first";
        });
        Assert.Equal("first", search.PendingIcons);
        Assert.Null(search.Click(new(canvas.Width - 1, canvas.Height - 50), grid));
        Assert.Equal(items[^2], search.Selection);
        Assert.Null(search.Click(new(221, canvas.Height - 50), grid));
        Assert.Equal(items[0], search.Selection);
        search.Page(grid, 1);
        Assert.Equal(items[^1], search.Click(grid.Thumbnail(1).Origin, grid));
        Assert.Null(search.Click(grid.Thumbnail(2).Origin, grid));
        search.Blur();
        Assert.False(search.Focused);
        Assert.True(search.ShowingResults);
        Assert.Equal(items[^1], search.Selection);
        Assert.Equal(items[^2], search.Click(grid.Thumbnail(0).Origin, grid));
        search.ClearQuery();
        Assert.False(search.ShowingResults);
        Assert.Null(search.Selection);
    }

    [InstalledFact]
    public void CatalogEditsKeepTheCaretWhenTheIndexArrives()
    {
        var content = new GameContent(E2E.E2EHarness.RequireGameDir());
        var font = new SimsBitmapFont(content.Read("UIGraphics/Fonts/variablesans_08.ffn"));
        var search = new CatalogSearchOverlay(content, new(), font);
        var canvas = new CGSize(800, 600);
        var field = ClassicUi.SearchText(CatalogSearchOverlay.Field(canvas));
        search.Press(field.Origin, canvas, false);
        search.Drag(field.Origin, canvas, true);
        search.Insert("dor");
        search.Edit(new Key.Left(), false, false);
        search.Load([new("Windsor Door", 300, 6, 8), new("Chair", 90, 7, 0)]);
        search.Insert("o");
        Assert.Equal("door", search.Query);
        Assert.Equal("Windsor Door", search.Selection?.Name);
        search.Press(field.Origin, canvas, false);
        search.Drag(new(field.MaxX, field.MidY), canvas, true);
        search.Insert("chair");
        Assert.Equal("Chair", search.Selection?.Name);
        search.ClearQuery();
        Assert.Null(search.Selection);
        Assert.False(search.ShowingResults);
        search.Insert(new string('m', 79) + "😀");
        Assert.Equal(79, search.Query.Length);
        search.Close();
        Assert.False(search.Focused);
        Assert.Empty(search.Query);
    }

    [InstalledFact]
    public void SearchFieldsShareTheClearButtonAndCommitThroughPanelInput()
    {
        var spec = Window("filter", "Filter", 240, SearchField("query"));
        var panel = PanelDescription.FromJson(spec.ToJson());
        panel.Validate();
        Assert.Equal(panel.Elements.ToArray(), PanelDescription.FromJson(spec.ToPanelJson()).Elements.ToArray());
        var item = Assert.Single(panel.Elements);
        Assert.Equal("plumbob:search", item.Resource);
        Assert.Throws<ArgumentException>(() => Window("small", "Filter", 240, SearchField("query").At(0, 0, 63, 20)).Arrange());
        var content = new GameContent(E2E.E2EHarness.RequireGameDir());
        var overlay = new OriginalPluginPanelOverlay("test", panel, content,
            new SimsBitmapFont(content.Read(ClassicPanelLayout.BodyFont)), new(), "OK");
        overlay.Update(new Dictionary<string, string> { ["query"] = "chairs" });
        var canvas = new CGSize(800, 600);
        var field = overlay.ElementRect(item, canvas);
        var clear = ClassicUi.SearchClear(field);
        var edits = new List<(string, string)>();
        overlay.Changed += (id, value) => edits.Add((id, value));
        Assert.True(overlay.BeginInput(new(field.MidX, field.MidY), canvas));
        overlay.Slide(new(field.MidX, field.MidY), canvas, true);
        Assert.True(overlay.BeginInput(new(clear.MidX, clear.MidY), canvas));
        Assert.Empty(edits);
        overlay.Insert("doors");
        overlay.EditKey(new Key.Enter());
        Assert.Equal(("query", "doors"), Assert.Single(edits));
    }

    [Theory]
    [InlineData(800, 600)]
    [InlineData(1113, 833)]
    [InlineData(1920, 1080)]
    public void SearchControlsKeepTheCatalogAndTutorialClear(int width, int height)
    {
        var canvas = new CGSize(width, height);
        var field = CatalogSearchOverlay.Field(canvas);
        var dropper = CatalogSearchOverlay.Dropper(canvas);
        Assert.True(field.MinX > dropper.MaxX && field.MaxX < width - 46);
        Assert.True(dropper.MinY > height - 150 && Math.Max(dropper.MaxY, field.MaxY) < height - 100);
        Assert.True(field.Contains(CatalogSearchOverlay.Clear(canvas).Origin));
    }

    [Fact]
    public void ToolbarJoinsTheCatalogAndLeavesTheOuterCornersClear()
    {
        var image = SimsVectorUiKit.RenderToolbar(CatalogSearchOverlay.Width, CatalogSearchOverlay.Height, 3);
        Assert.Equal(0, image.Rgba[3]);
        int seam = ((image.PixelHeight - 1) * image.PixelWidth + image.PixelWidth / 2) * 4;
        Assert.Equal(new byte[] { 0, 0, 82, 255 }, image.Rgba[seam..(seam + 4)]);
    }
}
