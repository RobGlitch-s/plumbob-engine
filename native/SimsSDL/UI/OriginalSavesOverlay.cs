using System.Diagnostics;
using System.Globalization;
using SimsNative.Plugins;
using Image = SimsSDL.UI.OriginalGameplayOverlay.Image;
using Part = SimsSDL.UI.OriginalGameplayOverlay.Part;
using static SimsSDL.UI.SimsVectorUiKit;
using SimsSDL.Client;

namespace SimsSDL.UI;

public sealed class OriginalSavesOverlay
{
    public abstract record Action
    {
        private protected Action() { }

        public sealed record Close : Action;
        public sealed record PlayNeighborhood(int Neighborhood) : Action;
        public sealed record RequestCreateNeighborhood : Action;
        public sealed record DuplicateNeighborhood(int SourceNeighborhood) : Action;
        public sealed record RequestRenameNeighborhood(int Neighborhood, string CurrentName) : Action;
        public sealed record RequestResetNeighborhood(int Neighborhood, string Name) : Action;
        public sealed record RequestDeleteNeighborhood(int Neighborhood, string Name) : Action;
    }

    private const int PanelW = 768, PanelH = 484;
    private const int VisibleRows = 5, MaxPortraits = 7;
    private const int RowHeight = PlumbobUI.FamilyRowHeight;
    private const int ArrowHeight = ClassicScrollbar.PickerHeight;
    private const string Title = "SELECT A NEIGHBORHOOD";

    private enum Command { Cancel, Manage, New, Rename, Copy, Reset, Delete, Play }

    private static readonly (Command Id, string Label, string Tip, int X, int Width)[] Buttons =
    [
        (Command.Cancel, "Cancel", "Back to Neighborhood", 16, 100),
        (Command.Manage, "Manage...", "Create or Edit Neighborhoods", 128, 112),
        (Command.Play, "Play", "Load Selected Neighborhood", 652, 100)
    ];

    private static readonly (Command Id, string Label)[] Menu =
    [
        (Command.New, "New Neighborhood"),
        (Command.Rename, "Rename"),
        (Command.Copy, "Copy"),
        (Command.Reset, "Reset"),
        (Command.Delete, "Delete")
    ];

    private static readonly Dictionary<string, PluginControlFrame> Frames = Definition().Arrange().Controls.ToDictionary(f => f.Control.Id!);

    internal static PluginWindow Definition()
    {
        List<PluginControl> controls =
        [
            PlumbobUI.Label("title", Title, 16, "center").At(16, 4, 736, 38),
            PlumbobUI.Well("list").At(16, 42, 342, 376),
            PlumbobUI.Well("preview").At(368, 42, 384, 376),
            PlumbobUI.Label("name", "Neighborhood", 12, "center", binding: "selection").At(382, 47, 356, 28)
        ];
        foreach (var b in Buttons)
            controls.Add(PlumbobUI.Button(b.Id.ToString().ToLowerInvariant(), b.Label, ButtonSize.Standard)
                .At(b.X, PanelH - PlumbobUI.ButtonBottomMargin - PlumbobUI.ButtonHeight, b.Width));
        return PlumbobUI.Panel("neighborhoods", "Select a Neighborhood", PanelW, PanelH, controls.ToArray());
    }

    private static CGRect Bounds(string id)
    {
        var f = Frames[id];
        return new(f.X, f.Y, f.Width, f.Height);
    }

    private static readonly Dictionary<Command, CGRect> ButtonBounds =
        Buttons.ToDictionary(b => b.Id, b => Bounds(b.Id.ToString().ToLowerInvariant()));
    private const int MenuPitch = PlumbobUI.DropdownHeight;
    private static readonly CGRect MenuRows = new(ButtonBounds[Command.Manage].MidX - 70,
        ButtonBounds[Command.Manage].Y - 8 - Menu.Length * MenuPitch, 140, Menu.Length * MenuPitch);
    private static CGRect MenuRow(int index) => new(MenuRows.X, MenuRows.Y + index * MenuPitch, MenuRows.Width, MenuPitch);
    private static readonly CGRect ListArea = Bounds("list").InsetBy(14, (Bounds("list").Height - VisibleRows * RowHeight) / 2);
    private static readonly CGRect Bar = new(ListArea.MaxX - ClassicScrollbar.PickerWidth, ListArea.Y,
        ClassicScrollbar.PickerWidth, ListArea.Height);

    private readonly GameContent _content;
    private readonly UIDevice _device;
    private readonly string _gameRoot, _dataRoot;
    private readonly bool _quickTips;
    private readonly SimsBitmapFont _body, _tooltipFont;
    private readonly SimsVectorUiKit.CreationWells _wells;
    private readonly ClassicScrollbar _scrollbar;
    private ClassicUi.Captions _captions;
    private readonly Image _dimBackdrop, _row, _peopleTemplate, _buttonSheet, _menuTiles;
    private readonly LruCache<string, Image?> _maps = new(8);
    private readonly Dictionary<string, IReadOnlyList<Image>> _portraitCache = new(StringComparer.Ordinal);
    private readonly Dictionary<string, Image> _tooltipCache = new(StringComparer.Ordinal);
    private (string Text, CGPoint Anchor)? _activeTooltip;
    private double? _tooltipStartedAt;
    private IReadOnlyList<SaveManager.NeighborhoodSummary> _towns = [];
    private int _selected, _scroll;
    private CGPoint? _pointer;
    private Command? _pressed;
    private int? _menuIndex;
    private double? _thumbGrab;
    private int? _lastClicked;
    private long _lastClickTime;

    private SaveManager.NeighborhoodSummary? Selected => _towns.Count == 0 ? null : _towns[_selected];
    private int MaxScroll => Math.Max(0, _towns.Count - VisibleRows);
    private CGRect Thumb => ClassicScrollbar.ScrollbarThumbRect(Bar, _scroll, MaxScroll, ArrowHeight);
    private CGRect Row(int slot)
    {
        var area = ListArea;
        return new(area.X, area.Y + slot * RowHeight, area.Width - (MaxScroll > 0 ? PlumbobUI.FamilyScrollReserve : 0), RowHeight);
    }

    public OriginalSavesOverlay(GameContent content, UIDevice device, string gameRoot, string dataRoot,
        string activeProfileId, int currentNeighborhood, bool quickTips = true, int? focusNeighborhood = null)
    {
        _content = content;
        _device = device;
        _gameRoot = gameRoot;
        _dataRoot = dataRoot;
        _quickTips = quickTips;
        _body = new(content.Read(ClassicPanelLayout.BodyFont));
        _tooltipFont = new(content.Read("UIGraphics/Fonts/variablesans_08.ffn"));
        _captions = new(content, device, _body);
        _wells = new(content);
        _scrollbar = new(new SimsBitmap(content.Read(ClassicScrollbar.PickerResource)), picker: true);
        _dimBackdrop = OriginalGameplayOverlay.CreateImage(device, 1, 1, [0, 4, 24, 138]);
        _row = UploadBitmap(content, device, "UIGraphics/Nbhd/FamilyPickItemBkg.bmp");
        _peopleTemplate = UploadBitmap(content, device, "UIGraphics/cpanel/People/PeopleTemplate.bmp");
        _buttonSheet = UploadBitmap(content, device, ClassicUi.DialogButtonResource);
        _menuTiles = UploadBitmap(content, device, ClassicUi.PopupResource);
        Refresh(activeProfileId, currentNeighborhood, focusNeighborhood ?? currentNeighborhood);
    }

    public void Refresh(string profileId, int activeNeighborhood, int? focusNeighborhood = null)
    {
        var wanted = focusNeighborhood ?? Selected?.Number;
        ClearHover();
        _lastClicked = null;
        _maps.Clear();
        _portraitCache.Clear();
        var towns = SaveManager.DiscoverNeighborhoods(_gameRoot, _dataRoot, profileId, activeNeighborhood,
            (byte)_content.Language.Code).ToList();
        _towns = towns;
        int index = towns.FindIndex(t => t.Number == wanted);
        Select(index >= 0 ? index : Math.Max(0, towns.FindIndex(t => t.IsActive)));
    }

    private void Select(int index)
    {
        _selected = index;
        _scroll = Math.Clamp(_scroll, Math.Max(0, index - VisibleRows + 1), Math.Min(index, MaxScroll));
    }

    public bool EditingText => false;
    public void TextInput(string text) { }

    public void ClearTextCaches()
    {
        _captions = new(_content, _device, _body);
        _tooltipCache.Clear();
    }

    private bool Enabled(Command command) => command switch
    {
        Command.Cancel or Command.Manage => true,
        Command.New => _towns.Count < SimsSimulation.Neighborhoods.Maximum,
        Command.Copy => Selected != null && Enabled(Command.New),
        Command.Delete => _towns.Count > 1,
        _ => Selected != null
    };

    private Action? Run(Command command)
    {
        if (!Enabled(command)) return null;
        _lastClicked = null;
        if (command == Command.Manage)
        {
            _menuIndex = _menuIndex.HasValue ? null : -1;
            SetActiveTooltip(null, default);
            return null;
        }
        _menuIndex = null;
        var town = Selected;
        return command switch
        {
            Command.Cancel => new Action.Close(),
            Command.New => new Action.RequestCreateNeighborhood(),
            Command.Rename => new Action.RequestRenameNeighborhood(town!.Number, town.Name),
            Command.Copy => new Action.DuplicateNeighborhood(town!.Number),
            Command.Reset => new Action.RequestResetNeighborhood(town!.Number, town.Name),
            Command.Delete => new Action.RequestDeleteNeighborhood(town!.Number, town.Name),
            Command.Play => town!.IsActive ? new Action.Close() : new Action.PlayNeighborhood(town.Number),
            _ => null
        };
    }

    public IReadOnlyList<(string Label, CGRect Rect)> Controls(CGSize canvas, float uiScale = 1f)
    {
        var (left, top, factor) = Transform(canvas, uiScale);
        CGRect Screen(CGRect r) => new(left + r.X * factor, top + r.Y * factor, r.Width * factor, r.Height * factor);
        var controls = new List<(string, CGRect)>();
        if (_menuIndex.HasValue)
        {
            for (int i = 0; i < Menu.Length; i++)
                if (Enabled(Menu[i].Id)) controls.Add((Menu[i].Label, Screen(MenuRow(i))));
            controls.Add((Frames["manage"].Control.Text!, Screen(ButtonBounds[Command.Manage])));
            return controls;
        }
        for (int i = 0; i < VisibleRows && _scroll + i < _towns.Count; i++)
            controls.Add(($"Select {_towns[_scroll + i].Name}", Screen(Row(i))));
        if (MaxScroll > 0)
        {
            if (_scroll > 0) controls.Add(("Previous Neighborhoods", Screen(new(Bar.X, Bar.Y, Bar.Width, ArrowHeight))));
            if (_scroll < MaxScroll) controls.Add(("Next Neighborhoods", Screen(new(Bar.X, Bar.MaxY - ArrowHeight, Bar.Width, ArrowHeight))));
            controls.Add(("Scroll Thumb", Screen(Thumb)));
        }
        foreach (var b in Buttons)
            if (Enabled(b.Id)) controls.Add((b.Label, Screen(ButtonBounds[b.Id])));
        return controls;
    }

    public void Hover(CGPoint point, CGSize canvas, float uiScale = 1f)
    {
        var local = Logical(point, canvas, uiScale);
        if (_menuIndex.HasValue)
        {
            if (_pointer != local) _menuIndex = MenuIndexAt(local);
            _pointer = local;
            return;
        }
        _pointer = local;
        foreach (var b in Buttons)
        {
            var rect = ButtonBounds[b.Id];
            if (!rect.Contains(local) || !Enabled(b.Id)) continue;
            SetActiveTooltip(b.Tip, new(rect.MidX, rect.Y));
            return;
        }
        for (int i = 0; i < VisibleRows && _scroll + i < _towns.Count; i++)
        {
            var row = Row(i);
            if (!row.Contains(local)) continue;
            SetActiveTooltip($"Double-click to play {_towns[_scroll + i].Name}", new(row.MidX, row.Y));
            return;
        }
        SetActiveTooltip(null, default);
    }

    public void ScrollWheel(double notches)
    {
        if (_menuIndex.HasValue || _thumbGrab.HasValue || Math.Abs(notches) < 0.01) return;
        _scroll = Math.Clamp(_scroll - Math.Sign(notches), 0, MaxScroll);
        SetActiveTooltip(null, default);
    }

    public Action? KeyPress(bool isUp, bool isDown, bool isEnter, bool isEscape, bool isBackspace = false)
    {
        if (_menuIndex is { } index)
        {
            if (isEscape) ClearHover();
            else if (_pressed == null && (isUp || isDown))
            {
                int step = isUp ? -1 : 1;
                if (index < 0 && isUp) index = 0;
                for (int i = 0; i < Menu.Length; i++)
                {
                    index = (index + step + Menu.Length) % Menu.Length;
                    if (!Enabled(Menu[index].Id)) continue;
                    _menuIndex = index;
                    break;
                }
            }
            else if (isEnter && _pressed == null && index >= 0) return Run(Menu[index].Id);
            return null;
        }
        if (isEscape) return Run(Command.Cancel);
        if (_pressed.HasValue || _thumbGrab.HasValue) return null;
        if (isBackspace) return Run(Command.Delete);
        if ((isUp || isDown) && _towns.Count > 0)
        {
            _lastClicked = null;
            Select(Math.Clamp(_selected + (isUp ? -1 : 1), 0, _towns.Count - 1));
        }
        return isEnter ? Run(Command.Play) : null;
    }

    public bool PointerDown(CGPoint point, CGSize canvas, float uiScale = 1f)
    {
        Hover(point, canvas, uiScale);
        var local = _pointer!.Value;
        if (!_menuIndex.HasValue && MaxScroll > 0 && Thumb.Contains(local))
        {
            _thumbGrab = local.Y - Thumb.Y;
            return true;
        }
        _pressed = CommandAt(local);
        return _menuIndex.HasValue || _pressed.HasValue;
    }

    public void PointerDragged(CGPoint point, CGSize canvas, float uiScale = 1f)
    {
        Hover(point, canvas, uiScale);
        if (_thumbGrab is { } grab)
            _scroll = ClassicScrollbar.DragOffset(Bar, _pointer!.Value.Y - grab, ArrowHeight, MaxScroll);
    }

    public Action? PointerReleased(CGPoint point, CGSize canvas, float uiScale = 1f)
    {
        var pressed = _pressed;
        _pressed = null;
        _thumbGrab = null;
        Hover(point, canvas, uiScale);
        return pressed is { } id && id == CommandAt(_pointer!.Value) ? Run(id) : null;
    }

    private static int MenuIndexAt(CGPoint local) =>
        MenuRows.Contains(local) ? (int)((local.Y - MenuRows.Y) / MenuPitch) : -1;

    private Command? CommandAt(CGPoint local)
    {
        if (_menuIndex.HasValue)
        {
            int index = MenuIndexAt(local);
            if (index >= 0) return Menu[index].Id;
            return MenuRows.InsetBy(-6, -6).Contains(local) ? null : Command.Manage;
        }
        foreach (var b in Buttons)
            if (Enabled(b.Id) && ButtonBounds[b.Id].Contains(local)) return b.Id;
        return null;
    }

    public Action? Click(CGPoint point, CGSize canvas, float uiScale = 1f)
    {
        var local = Logical(point, canvas, uiScale);
        if (CommandAt(local) is { } command) return Run(command);
        if (_menuIndex.HasValue) return null;
        if (!new CGRect(0, 0, PanelW, PanelH).Contains(local)) return Run(Command.Cancel);
        if (ClassicScrollbar.ApplyScrollbarClick(local, Bar, ref _scroll, MaxScroll, VisibleRows, ArrowHeight))
            return null;
        for (int i = 0; i < VisibleRows && _scroll + i < _towns.Count; i++)
        {
            if (!Row(i).Contains(local)) continue;
            Select(_scroll + i);
            var now = Stopwatch.GetTimestamp();
            if (_lastClicked == _selected && Stopwatch.GetElapsedTime(_lastClickTime, now).TotalSeconds <= .45)
                return Run(Command.Play);
            _lastClicked = _selected;
            _lastClickTime = now;
            return null;
        }
        return null;
    }

    public void ClearHover()
    {
        _pointer = null;
        _menuIndex = null;
        _pressed = null;
        _thumbGrab = null;
        SetActiveTooltip(null, default);
    }

    public IReadOnlyList<OriginalNeighborhoodOverlay.DrawItem> DrawItems(CGSize canvas, float uiScale = 1f, bool suppressTooltips = false)
    {
        if (suppressTooltips) ClearHover();
        var (left, top, factor) = Transform(canvas, uiScale);
        var items = new List<OriginalNeighborhoodOverlay.DrawItem>(64)
        {
            new(_dimBackdrop, new CGRect(0, 0, canvas.Width, canvas.Height))
        };
        void Add(Part part)
        {
            var r = part.Rect;
            var screen = new CGRect(left + r.X * factor, top + r.Y * factor, r.Width * factor, r.Height * factor);
            items.Add(new(part.Image, screen, part.Opacity, part.UV));
        }
        void Well(string id)
        {
            var r = Bounds(id);
            Add(new(_wells.Frame(id, (int)r.Width, (int)r.Height, SimsBitmapFont.SharpTextEnabled), r));
        }

        Add(ClassicUi.Panel(new(0, 0, PanelW, PanelH)));
        Add(_captions.Draw(UiText.T(Title), Bounds("title"), Frames["title"].Control.LabelStyle!, TextNormal));
        Well("list");
        Well("preview");

        var strip = ClassicUi.FamilyRowStrip(_row, (int)Row(0).Width);
        for (int i = 0; i < VisibleRows; i++)
        {
            int index = _scroll + i;
            var row = Row(i);
            bool selected = index == _selected && index < _towns.Count;
            bool hover = !_menuIndex.HasValue && index < _towns.Count && _pointer is { } p && row.Contains(p) && _thumbGrab == null;
            Add(new(strip, row, ClassicUi.FrameUV(0, 1, selected ? 2 : hover ? 1 : 0, 3)));
            if (index >= _towns.Count) continue;
            var town = _towns[index];
            var line = new CGRect(row.X + 20, row.Y + 5, row.Width - 40, 22);
            var name = new CGRect(line.X, line.Y, line.Width - (town.IsActive ? 60 : 0), line.Height);
            Add(_captions.Draw(town.Name, name, new(12), selected ? TextSelected : hover ? TextHover : TextNormal));
            if (town.IsActive) Add(_captions.Draw(UiText.T("Current"), line, new(9, "right"), TextSelected));
            string families = town.FamilyCount switch { 0 => "Empty Town", 1 => "1 Family", _ => $"{town.FamilyCount} Families" };
            string population = town.SimCount > 0 ? $"{families} · {town.SimCount} {(town.SimCount == 1 ? "Sim" : "Sims")}" : families;
            Add(_captions.Draw(UiText.T(population), line.OffsetBy(0, 19), new(10), selected ? TextHover : TextNormal));
            var time = FormatLastPlayed(town.LastModifiedUtc, town.HasSavedLots);
            if (time.Length > 0) Add(_captions.Draw(UiText.T(time), line.OffsetBy(0, 36), new(9), selected ? TextNormal : TextMuted));
        }
        if (MaxScroll > 0)
            _scrollbar.Draw(Bar, _scroll, MaxScroll, _thumbGrab.HasValue || _menuIndex.HasValue ? null : _pointer, (image, rect) => Add(new(image, rect)));

        if (Selected is { } current) DrawPreview(current, Add);
        var hint = new CGRect(250, ButtonBounds[Command.Play].Y, 392, ButtonBounds[Command.Play].Height);
        Add(_captions.Draw(UiText.T("Drop a .nhood file, folder or ZIP here to install it."), hint, new(9, "center"), TextNormal));
        foreach (var b in Buttons)
        {
            var rect = ButtonBounds[b.Id];
            bool hover = !_menuIndex.HasValue && _pointer is { } point && rect.Contains(point);
            bool pressed = _menuIndex.HasValue ? b.Id == Command.Manage : hover && _pressed == b.Id;
            bool disabled = !Enabled(b.Id);
            ClassicUi.DrawDialogButton(rect, ClassicUi.ButtonState(hover, pressed, disabled), _buttonSheet, Add);
            var color = disabled ? TextDialogDisabled : pressed ? TextSelected : hover ? TextHover : TextNormal;
            Add(_captions.Draw(UiText.T(b.Label), pressed ? rect.OffsetBy(1, 1) : rect, new(9, "center"), color));
        }
        if (_menuIndex is { } hot)
        {
            ClassicUi.DrawPopupFrame(_menuTiles, MenuRows.InsetBy(-6, -6), Add);
            for (int i = 0; i < Menu.Length; i++)
            {
                var (id, label) = Menu[i];
                var color = !Enabled(id) ? TextDisabled : i != hot ? TextNormal : _pressed == id ? TextSelected : TextHover;
                Add(_captions.Draw(UiText.T(label), MenuRow(i).InsetBy(6, 0), new(9), color));
            }
        }
        if (!suppressTooltips) AppendTooltipItem(left, top, factor, items);
        return items;
    }

    private void DrawPreview(SaveManager.NeighborhoodSummary town, System.Action<Part> add)
    {
        add(_captions.Draw(town.Name, Bounds("name"), Frames["name"].Control.LabelStyle!, TextNormal));
        var name = Bounds("name");
        var map = new CGRect(name.X, name.MaxY + 2, name.Width, 242);
        if (!_maps.TryGetValue(town.UserDataDirectory, out var preview))
        {
            var rendered = SaveManager.RenderNeighborhoodPreview(_content, _gameRoot, town.UserDataDirectory,
                (int)map.Width * 2, (int)map.Height * 2);
            _maps[town.UserDataDirectory] = preview = rendered is { } r
                ? OriginalGameplayOverlay.CreateImage(_device, r.Width, r.Height, r.Rgba, new CGSize(map.Width, map.Height)) : null;
        }
        if (preview is { } image) add(new(image, map));
        else add(_captions.Draw(UiText.T("Map unavailable"), map, new(10, "center"), TextMuted));

        var portraits = GetOrLoadPortraits(town);
        int count = Math.Min(portraits.Count, town.SimCount > MaxPortraits ? MaxPortraits - 1 : MaxPortraits);
        int extra = town.SimCount - count;
        int slots = count + (extra > 0 && count > 0 ? 1 : 0);
        const int pitch = PlumbobUI.FamilyMemberPitch, size = PlumbobUI.PortraitSize;
        double start = Math.Floor(map.MidX - ((slots - 1) * pitch + size) / 2.0);
        var people = ClassicUi.PortraitStrip(_peopleTemplate);
        for (int i = 0; i < slots; i++)
        {
            var rect = new CGRect(start + i * pitch, map.MaxY + 9, size, size);
            if (i == count) add(_captions.Draw($"+{extra}", rect, new(10, "center"), TextNormal));
            else
            {
                add(ClassicUi.Frame(people, rect, 0));
                add(ClassicUi.PortraitFace(portraits[i], rect, 1, 1));
            }
        }
        var names = string.Join(", ", town.FamilyNames);
        if (names.Length == 0) names = town.FamilyCount == 0 ? UiText.T("Ready for new Sims") : town.Name;
        var lines = _body.WrappedLines(names, (int)map.Width);
        double y = (slots == 0 ? map.MaxY + 48 : map.MaxY + 74) - (lines.Count > 1 ? 8 : 0);
        for (int i = 0; i < Math.Min(lines.Count, 2); i++)
        {
            var line = ClassicUi.FitLine(_body, lines[i], map.Width, more: i == 1 && lines.Count > 2);
            add(_captions.Draw(line, new(map.X, y - 8 + i * 16, map.Width, 16), new(9, "center"), TextNormal));
        }
    }

    private IReadOnlyList<Image> GetOrLoadPortraits(SaveManager.NeighborhoodSummary ngh)
    {
        if (_portraitCache.TryGetValue(ngh.UserDataDirectory, out var cached))
            return cached;

        var rawList = SaveManager.ReadNeighborhoodPortraits(ngh.UserDataDirectory, maxPortraits: MaxPortraits);
        if (rawList.Count == 0)
        {
            _portraitCache[ngh.UserDataDirectory] = [];
            return [];
        }

        var loaded = new List<Image>(rawList.Count);
        foreach (byte[] raw in rawList)
        {
            try
            {
                var bmp = new SimsBitmap(raw);
                if (bmp.Width > 0 && bmp.Height > 0)
                    loaded.Add(OriginalGameplayOverlay.CreateImage(_device, bmp.Width, bmp.Height, bmp.Rgba, magenta: true));
            }
            catch
            {
            }
        }

        _portraitCache[ngh.UserDataDirectory] = loaded;
        return loaded;
    }

    private static string FormatLastPlayed(DateTime utcTime, bool hasSavedLots)
    {
        if (utcTime <= DateTime.MinValue || utcTime.Year < 1999)
            return hasSavedLots ? string.Empty : "Not played yet";

        string verb = hasSavedLots ? "Saved" : "Updated";
        DateTime local = utcTime.ToLocalTime();
        DateTime today = DateTime.Now.Date;
        string timePart = local.ToString("h:mm tt", CultureInfo.InvariantCulture);

        if (local.Date == today)
            return $"{verb} Today, {timePart}";
        if (local.Date == today.AddDays(-1))
            return $"{verb} Yesterday, {timePart}";
        if (local.Year == today.Year)
            return $"{verb} {local.ToString("MMM d", CultureInfo.InvariantCulture)}, {timePart}";
        return $"{verb} {local.ToString("MMM d, yyyy", CultureInfo.InvariantCulture)}";
    }

    private void SetActiveTooltip(string? text, CGPoint anchor)
    {
        if (string.IsNullOrEmpty(text))
        {
            _activeTooltip = null;
            _tooltipStartedAt = null;
            return;
        }

        if (_activeTooltip is not { } cur || !string.Equals(cur.Text, text, StringComparison.Ordinal))
        {
            _activeTooltip = (text, anchor);
            _tooltipStartedAt = null;
        }
    }

    private void AppendTooltipItem(
        double left,
        double top,
        double factor,
        List<OriginalNeighborhoodOverlay.DrawItem> outItems)
    {
        if (_activeTooltip is not { } tip || PlacementTooltip.Progress(ref _tooltipStartedAt, _quickTips) is not { } progress)
            return;

        if (!_tooltipCache.TryGetValue(tip.Text, out var image))
        {
            try
            {
                image = OriginalGameplayOverlay.CreateImage(_device, PlacementTooltip.RasterizeHiDpi(UiText.T(tip.Text), _tooltipFont));
                _tooltipCache[tip.Text] = image;
            }
            catch
            {
                return;
            }
        }

        double tipScale = factor * Math.Min(1, (PanelW - 20) / image.Size.Width);
        double w = image.Size.Width * tipScale * progress;
        double h = image.Size.Height * tipScale * progress;
        double ax = left + tip.Anchor.X * factor;
        double ay = top + tip.Anchor.Y * factor;
        double x = Math.Clamp(ax - w * 0.5, left + 4 * factor, left + (PanelW - 4) * factor - w);
        double y = Math.Max(top + 4.0, ay - h - 6.0 * factor);
        outItems.Add(new OriginalNeighborhoodOverlay.DrawItem(image, new CGRect(x, y, w, h)));
    }

    private static (double Left, double Top, double Factor) Transform(CGSize canvas, float uiScale = 1f)
    {
        double fit = Math.Min((canvas.Width - 32.0) / PanelW, (canvas.Height - 32.0) / PanelH);
        double factor = Math.Max(0.5, Math.Min(uiScale > 0f ? uiScale : 1.0, fit));
        double left = Math.Round((canvas.Width - PanelW * factor) * 0.5);
        double top = Math.Round((canvas.Height - PanelH * factor) * 0.5);
        return (left, top, factor);
    }

    private static CGPoint Logical(CGPoint point, CGSize canvas, float uiScale = 1f)
    {
        var (left, top, factor) = Transform(canvas, uiScale);
        return new CGPoint((point.X - left) / factor, (point.Y - top) / factor);
    }

    private static Image UploadBitmap(GameContent content, UIDevice device, string path)
    {
        var bmp = new SimsBitmap(content.Read(path));
        return OriginalGameplayOverlay.CreateImage(device, bmp.Width, bmp.Height, bmp.Rgba, magenta: true);
    }
}
