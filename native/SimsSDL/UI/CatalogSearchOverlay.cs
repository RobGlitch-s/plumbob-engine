using Image = SimsSDL.UI.OriginalGameplayOverlay.Image;
using Part = SimsSDL.UI.OriginalGameplayOverlay.Part;

namespace SimsSDL.UI;

internal sealed class CatalogSearchOverlay(GameContent content, UIDevice device, SimsBitmapFont font)
{
    private const int FieldWidth = 168;
    private const int TutorialMargin = 50;
    private const int HistorySpan = 64;
    private const int HistoryWidth = 30, HistoryHeight = 24;
    private const int IconWidth = 22, IconHeight = 18;
    internal const int Width = HistorySpan + 56 + FieldWidth + 32, Height = 38;
    internal static readonly ConstructionHistoryAction[] HistoryActions = Enum.GetValues<ConstructionHistoryAction>();
    private readonly Image[] _historyIcons = HistoryActions.Select(action =>
        HistoryStrip(content, device, action, SimsBitmapFont.SharpTextEnabled)).ToArray();
    public ConstructionHistoryAction? PressedHistory { get; set; }
    private static readonly (string Token, string Pack)[] Packs = PackFilters().ToArray();
    private static readonly string[] Categories = ["Seating", "Surfaces", "Plumbing", "Electronics", "Appliances", "Decorative",
        "Misc.", "Lighting", "Doors", "Windows", "Stairs", "Plants", "Fireplaces", "Fences", "Water"];

    private readonly ClassicUi _ui = new(device, font);
    private readonly SingleLineEditor _editor = new(font, device, 80);
    private readonly Image _bar = Toolbar();
    private readonly Image _buyBar = Toolbar(buy: true);
    internal static Image Toolbar(bool buy = false) => SimsVectorUiKit.ToOverlayImage(SimsVectorUiKit.RenderToolbar(BarWidth(buy), Height));
    internal sealed record SearchImages(GameplayPanelState.Image? Icon, GameplayPanelState.Image? Preview);
    private readonly LruCache<CatalogSample, (Image? Icon, Image? Preview, SearchImages? Specs)> _icons = new(192);
    private CatalogSample[] _requested = [];
    public string? PendingIcons { get; private set; }
    private CatalogSample[]? _items;
    private CatalogSample[] _matches = [];
    private int[] _needs = [];
    private int _selected;
    private bool _building;
    public bool ShowingResults => !string.IsNullOrWhiteSpace(Query);
    internal static CatalogGrid Grid(CGSize canvas) => new(canvas, OriginalUIScalingLayout.PanelBackLayout.PanelOriginX + CatalogGrid.Gutter);
    private int First(CatalogGrid grid) => _selected / grid.Capacity * grid.Capacity;
    private int VisibleCount(CatalogGrid grid) => Math.Min(grid.Capacity, _matches.Length - First(grid));
    public bool Focused { get; private set; }
    public string Query => _editor.Text;
    public bool Dragging => _editor.Dragging;
    public CGPoint? Pointer { get; set; }
    public string? Pending { get; set; }
    public bool NeedsIndex => _items is null && Pending is null;
    public CatalogSample? Selection => _matches.Length == 0 ? null : _matches[_selected];
    private static int BarWidth(bool buy) => Width + (buy ? RecolourOverlay.Extension : 0);
    internal static CGRect BarRect(CGSize canvas, bool buy = false) =>
        new(canvas.Width - TutorialMargin - BarWidth(buy), canvas.Height - 100 - Height, BarWidth(buy), Height + 2);
    public static CGRect Field(CGSize canvas) => new(BarRect(canvas).X + HistorySpan + 56, BarRect(canvas).MidY - 13, FieldWidth, 26);
    public static CGRect Clear(CGSize canvas) => ClassicUi.SearchClear(Field(canvas));
    public static CGRect Dropper(CGSize canvas) => new(BarRect(canvas).X + HistorySpan + 26, BarRect(canvas).MidY - EyedropperOverlay.ButtonSize / 2,
        EyedropperOverlay.ButtonSize, EyedropperOverlay.ButtonSize);

    internal static CGRect HistoryRect(CGSize canvas, ConstructionHistoryAction action)
    {
        var dropper = Dropper(canvas);
        int columns = action == ConstructionHistoryAction.Undo ? 2 : 1;
        return new(dropper.MidX - (columns + 0.5) * HistoryWidth, dropper.MidY - HistoryHeight / 2, HistoryWidth, HistoryHeight);
    }

    internal static CGRect HistoryIcon(CGSize canvas, ConstructionHistoryAction action) =>
        HistoryRect(canvas, action).InsetBy((HistoryWidth - IconWidth) / 2, (HistoryHeight - IconHeight) / 2);

    internal static Image HistoryStrip(GameContent content, UIDevice device, ConstructionHistoryAction action, bool sharp)
    {
        if (sharp)
            return SimsVectorUiKit.ToOverlayImage(SvgIconRenderer.RenderStateStrip(
                "CPanel.Build." + action.RawValue(), SvgIconRenderer.IconTheme.OptionsButton, IconWidth, IconHeight, fitInset1x: 2.5f));

        var bmp = new SimsBitmap(content.Read($"UIGraphics/cpanel/Buttons/{action}.bmp"));
        // The original stacked arrows sit one row above and below the centre of their strips.
        int stride = bmp.Width * 4;
        bool undo = action == ConstructionHistoryAction.Undo;
        Buffer.BlockCopy(bmp.Rgba, undo ? 0 : stride, bmp.Rgba, undo ? stride : 0, bmp.Rgba.Length - stride);
        return OriginalGameplayOverlay.CreateImage(device, bmp.Width, bmp.Height, bmp.Rgba, magenta: true);
    }

    internal static ConstructionHistoryAction? HistoryAt(CGPoint point, CGSize canvas)
    {
        foreach (var action in HistoryActions)
            if (HistoryRect(canvas, action).Contains(point)) return action;
        return null;
    }

    public void Press(CGPoint point, CGSize canvas, bool extend, bool building = false)
    {
        Focused = true;
        _building = building;
        _editor.Press(point.X, ClassicUi.SearchText(Field(canvas)), extend);
    }

    public void Drag(CGPoint point, CGSize canvas, bool release) =>
        _editor.Drag(point.X, ClassicUi.SearchText(Field(canvas)), release);

    public void CancelDrag() => _editor.CancelDrag();

    public void Insert(string text)
    {
        if (_editor.Insert(text)) Refresh();
    }

    public void Edit(LiveController.Key key, bool extend, bool shortcut)
    {
        string before = Query;
        _editor.Handle(key, extend, shortcut);
        if (Query != before) Refresh();
    }

    public void Blur()
    {
        Focused = false;
        CancelDrag();
        Pointer = null;
    }

    public void Close()
    {
        Blur();
        ClearQuery();
    }

    public void Reset()
    {
        Close();
        Pending = null;
        _items = null;
        _requested = [];
        PendingIcons = null;
        _icons.Clear();
    }

    public void Load(CatalogSample[]? items)
    {
        Pending = null;
        _items = items;
        Refresh();
    }

    private static string Category(CatalogSample item) => item.Kind switch
    {
        "wall" => "Wallpaper",
        "floor" => "Floors",
        "wallStyle" => "Walls & fences",
        "water" => "Water",
        _ => Categories[item.Category],
    };

    private static string Normalize(string text) => text.Replace("’", "").Replace("'", "");

    private static IEnumerable<(string Token, string Pack)> PackFilters()
    {
        yield return ($" {CatalogSample.CustomContent} ", CatalogSample.CustomContent);
        yield return (" custom ", CatalogSample.CustomContent);
        yield return (" cc ", CatalogSample.CustomContent);
        yield return ($" {CatalogSample.MaxisDownloads} ", CatalogSample.MaxisDownloads);
        yield return (" maxis ", CatalogSample.MaxisDownloads);
        for (int i = 0; i < CatalogSample.SearchPacks.Count; i++)
        {
            string name = Normalize(CatalogSample.PackName(CatalogSample.SearchPacks[i]));
            yield return ($" {name} ", name);
            if (i is >= 1 and <= 7) yield return ($" ep{i} ", name);
        }
    }

    private static int NeedIndex(string word)
    {
        if (word.Equals("environment", StringComparison.OrdinalIgnoreCase)) word = "Room";
        for (int i = 0; i < CatalogSample.Needs.Count; i++)
            if (word.Equals(CatalogSample.Needs[i], StringComparison.OrdinalIgnoreCase)) return i;
        return -1;
    }

    internal static CatalogSample[] Match(IEnumerable<CatalogSample> items, string query, bool building = false) =>
        Match(items, query, building, out _);

    private static CatalogSample[] Match(IEnumerable<CatalogSample> items, string query, bool building, out int[] filters)
    {
        filters = [];
        string[] words = Normalize(query).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (words.Length == 0) return [];
        const StringComparison comparison = StringComparison.CurrentCultureIgnoreCase;
        string? pack = null;
        string phrase = " " + string.Join(' ', words) + " ";
        foreach (var (token, origin) in Packs)
        {
            if (!phrase.Contains(token, comparison)) continue;
            pack = origin;
            words = phrase.Replace(token, " ", comparison).Split(' ', StringSplitOptions.RemoveEmptyEntries);
            break;
        }
        bool mood = words.Contains("mood", StringComparer.OrdinalIgnoreCase);
        int[] needs = words.Select(NeedIndex).Where(i => i >= 0).Distinct().ToArray();
        filters = needs;
        if (mood || needs.Length > 0)
            words = words.Where(word => NeedIndex(word) < 0 && !word.Equals("mood", comparison)).ToArray();
        string term = string.Join(' ', words);
        bool Matches(CatalogSample item)
        {
            if (mood && item.Ratings?.Any(value => value > 0) != true) return false;
            foreach (int need in needs)
                if (item.Ratings == null || need >= item.Ratings.Length || item.Ratings[need] <= 0) return false;
            string origin = Normalize(item.Pack ?? "");
            if (pack != null && !origin.Equals(pack, comparison)) return false;
            string name = Normalize(item.Name);
            return words.All(word => name.Contains(word, comparison) || Category(item).Contains(word, comparison)
                || item.FileName?.Contains(word, comparison) == true
                || pack == null && word.Length >= 3 && (origin.StartsWith(word, comparison) || origin.Contains(" " + word, comparison)));
        }
        int Rank(CatalogSample item)
        {
            if (term.Length == 0) return 0;
            string name = Normalize(item.Name);
            return name.Equals(term, comparison) ? 0 : name.StartsWith(term, comparison) ? 1 :
                name.Contains(" " + term, comparison) ? 2 : Category(item).Contains(term, comparison) ? 3 : 4;
        }
        int Score(CatalogSample item)
        {
            int total = 0;
            foreach (int need in needs) total += item.Ratings![need];
            return total;
        }
        return items.Where(Matches)
            .OrderByDescending(Score)
            .ThenBy(Rank)
            .ThenBy(item => pack != null && (item.Kind != null || item.Category >= 8) != building)
            .ThenBy(item => item.Price)
            .ThenBy(item => item.Name, StringComparer.CurrentCultureIgnoreCase).ToArray();
    }

    public void ClearQuery()
    {
        _editor.Reset("");
        Refresh();
    }

    private void Refresh()
    {
        _selected = 0;
        _matches = _items is null ? [] : Match(_items, Query.Trim(), _building, out _needs);
    }

    public void Move(int delta)
    {
        if (_matches.Length == 0) return;
        _selected = Math.Clamp(_selected + delta, 0, _matches.Length - 1);
    }

    public void Page(CatalogGrid grid, int delta)
    {
        int first = First(grid) + delta * grid.Capacity;
        if (first >= 0 && first < _matches.Length) _selected = first;
    }

    public static bool InGrid(CGPoint point, CatalogGrid grid) =>
        point.Y >= grid.Canvas.Height - 100 && point.X >= OriginalUIScalingLayout.PanelBackLayout.PanelOriginX;

    private int IndexAt(CGPoint point, CatalogGrid grid)
    {
        int count = VisibleCount(grid);
        for (int i = 0; i < count; i++)
            if (grid.Thumbnail(i).Contains(point)) return First(grid) + i;
        return -1;
    }

    public CatalogSample? Click(CGPoint point, CatalogGrid grid)
    {
        if (grid.ArrowTarget(false).Contains(point)) Page(grid, -1);
        else if (grid.ArrowTarget(true).Contains(point)) Page(grid, 1);
        else
        {
            int index = IndexAt(point, grid);
            if (index < 0) return null;
            _selected = index;
            return Selection;
        }
        return null;
    }

    public (OriginalCatalogPopup.Item Item, Part Icon, double AnchorMidX)? PopupAt(CGPoint point, CatalogGrid grid,
        OriginalBuyOverlay buy, OriginalBuildOverlay build)
    {
        if (!ShowingResults || Dragging) return null;
        int index = IndexAt(point, grid);
        if (index < 0) return null;
        var item = _matches[index];
        var ratings = new List<string>(item.RatingLines ?? []);
        if (_needs.Contains(7)) ratings.Add(CatalogSample.Needs[7]);
        Part icon;
        if (item.Kind == "water")
        {
            var preview = build.WaterPreview(item.Pattern);
            icon = new(preview, new(CGPoint.Zero, preview.Size));
        }
        else
        {
            _icons.TryGetValue(item, out var images);
            icon = buy.ThumbnailIcon(images.Preview ?? images.Icon,
                images.Preview is null ? images.Specs?.Icon : images.Specs?.Preview, false);
        }
        return (new(item.Name, item.Price, item.Description, ratings, item.Kind == "floor", item.Pack) { BuyGuid = item.Category < 8 ? item.Guid : null }, icon,
            grid.Thumbnail(index - First(grid)).MidX);
    }

    internal CGRect? TileFor(CatalogGrid grid, uint guid)
    {
        int first = First(grid);
        for (int i = 0; i < VisibleCount(grid); i++)
            if (_matches[first + i].Guid == guid) return grid.Thumbnail(i);
        return null;
    }

    public IEnumerable<(string Label, CGRect Rect)> Controls(CatalogGrid grid)
    {
        int first = First(grid);
        for (int i = 0; i < VisibleCount(grid); i++)
        {
            var item = _matches[first + i];
            yield return (item.Name + " — §" + item.Price, grid.Thumbnail(i));
        }
        if (first > 0) yield return ("Previous catalog page", grid.ArrowTarget(false));
        if (first + grid.Capacity < _matches.Length) yield return ("Next catalog page", grid.ArrowTarget(true));
    }

    public void RequestIcons(CatalogGrid grid, Func<CatalogSample[], string?> request)
    {
        if (!ShowingResults || PendingIcons != null || _matches.Length == 0) return;
        List<CatalogSample>? missing = null;
        foreach (var item in _matches.AsSpan(First(grid), VisibleCount(grid)))
            if (item.Kind != "water" && !_icons.TryGetValue(item, out _)) (missing ??= []).Add(item);
        if (missing == null) return;
        _requested = [.. missing];
        PendingIcons = request(_requested);
    }

    public void LoadIcons(SearchImages?[]? specs, OriginalBuyOverlay buy, string? root)
    {
        PendingIcons = null;
        string? resolved = root == null ? null : PackContentPaths.ResolveSymlinksInPath(Path.GetFullPath(root));
        for (int i = 0; i < _requested.Length; i++)
        {
            var spec = specs?.ElementAtOrDefault(i);
            Image? Load(GameplayPanelState.Image? image)
            {
                if (resolved == null || image == null) return null;
                try { return buy.LoadThumbnail(image, resolved); }
                catch (Exception ex) when (ex is IOException or ContentError or InvalidDataException) { return null; }
            }
            var icon = Load(spec?.Icon);
            var preview = spec?.Preview == spec?.Icon ? icon : Load(spec?.Preview);
            _icons[_requested[i]] = (icon, preview, spec);
        }
        _requested = [];
    }

    public void Draw(List<Part> parts, CatalogGrid grid, OriginalBuyOverlay buy, OriginalBuildOverlay build, bool building, GameplayPanelState? state, bool recolouring = false)
    {
        var budget = state?.Budget;
        var canvas = grid.Canvas;
        parts.Add(new(building ? _bar : _buyBar, BarRect(canvas, !building)));
        foreach (var action in HistoryActions)
        {
            var bounds = HistoryRect(canvas, action);
            bool hovered = Pointer is { } cursor && bounds.Contains(cursor) && !Dragging;
            parts.Add(ClassicUi.Icon(_historyIcons[(int)action], HistoryIcon(canvas, action), hovered && PressedHistory is null,
                hovered && PressedHistory == action, disabled: !action.Available(state)));
        }
        _ui.DrawSearch(parts, Field(canvas), Query, "Search catalog", Focused ? _editor : null, Pointer, showClear: ShowingResults);
        if (recolouring || !ShowingResults) return;
        if (_matches.Length == 0)
        {
            string text = Pending != null ? "Searching..." : _items == null ? "Catalog unavailable" : "No matches";
            var start = grid.Thumbnail(0);
            parts.Add(_ui.Label(text, new(start.X, start.Y, grid.Columns * 45, 90), SimsVectorUiKit.TextNormal));
            return;
        }
        int first = First(grid);
        int over = Pointer is { } p && !Dragging ? IndexAt(p, grid) : -1;
        for (int i = 0; i < VisibleCount(grid); i++)
        {
            var item = _matches[first + i];
            var rect = grid.Thumbnail(i);
            bool hover = first + i == over;
            bool selected = first + i == _selected;
            if (item.Kind == "water")
                parts.Add(ClassicUi.Icon(build.WaterIcon(item.Pattern), rect, hover, selected));
            else
            {
                parts.Add(ClassicUi.Icon(buy.ActiveFrame, rect, hover, selected));
                if (selected && item.Guid is uint guid && buy.FinishIcon(guid) is { } finish)
                    parts.Add(OriginalBuildOverlay.Fit(finish, rect));
                else if (_icons.TryGetValue(item, out var icon))
                    parts.Add(OriginalBuildOverlay.Fit(buy.ThumbnailIcon(icon.Icon, icon.Specs?.Icon, hover || selected), rect));
            }
            if (hover && buy.PriceTooltip(item.Price, item.Price > budget) is { } price)
                parts.Add(new(price, new(rect.X, rect.MaxY - price.Size.Height, price.Size.Width, price.Size.Height)));
        }
        for (int direction = 0; direction < 2; direction++)
        {
            bool forward = direction == 1;
            var button = building ? build.PageArrow(forward) : buy.PageArrow(forward);
            var rect = grid.Arrow(forward, new(button.Size.Width / 4, button.Size.Height));
            bool enabled = forward ? first + grid.Capacity < _matches.Length : first > 0;
            parts.Add(ClassicUi.Icon(button, rect, Pointer is { } pt && grid.ArrowTarget(forward).Contains(pt), disabled: !enabled));
        }
    }
}
