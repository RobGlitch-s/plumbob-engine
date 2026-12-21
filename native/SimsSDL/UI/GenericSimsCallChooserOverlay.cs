using System.Numerics;
using System.Text.Json.Serialization;
using SimsSDL;
using static SimsNative.Plugins.PlumbobUI;
using static SimsSDL.UI.ClassicScrollbar;
using DrawItem = SimsSDL.UI.OriginalGameplayOverlay.Part;

namespace SimsSDL.UI;

public sealed class GenericSimsCallChooserOverlay
{
    public sealed record Candidate(
        [property: JsonPropertyName("personRecordIndex")] int PersonRecordIndex,
        [property: JsonPropertyName("livePersonId")] int? LivePersonId,
        [property: JsonPropertyName("neighborName")] string? NeighborName,
        [property: JsonPropertyName("catalogName")] string? CatalogName,
        [property: JsonPropertyName("typeName")] string TypeName)
    {
        [JsonIgnore]
        public string Title => NeighborName ?? CatalogName ?? TypeName;
    }

    private readonly record struct RowAssets(
        OriginalGameplayOverlay.Image Normal,
        OriginalGameplayOverlay.Image Selected,
        OriginalGameplayOverlay.Image Hover,
        OriginalGameplayOverlay.Image Disabled,
        OriginalGameplayOverlay.Image? Portrait,
        int PortraitColumns,
        int PortraitRows);

    private readonly record struct ButtonLabels(
        OriginalGameplayOverlay.Image Normal,
        OriginalGameplayOverlay.Image Pressed,
        OriginalGameplayOverlay.Image Hover,
        OriginalGameplayOverlay.Image Disabled);

    private const int MaxVisibleRows = 6;
    private const double RowHeight = 49.0;

    private readonly IReadOnlyList<Candidate> _candidates;
    private readonly OriginalGameplayOverlay.Image _frame;
    private readonly double _frameEdge;
    private readonly OriginalGameplayOverlay.Image? _peopleTemplate;
    private readonly OriginalGameplayOverlay.Image? _unknownFace;
    private readonly ClassicScrollbar? _scrollbar;
    private readonly OriginalGameplayOverlay.Image _button;
    private readonly OriginalGameplayOverlay.Image _title;
    private readonly RowAssets[] _rows;
    private readonly string _okCaption;
    private readonly ButtonLabels _okLabels;
    private readonly CGSize _okSize;
    private readonly double _preferredListWidth;
    private int _scroll;
    private CGPoint? _hoveredPoint;

    public SimsBitmapFont TitleFont { get; }
    public SimsBitmapFont ButtonFont { get; }
    public int Selected { get; private set; }
    public int? Hovered { get; private set; }
    public bool OkHovered { get; private set; }
    public bool OkPressed { get; private set; }

    public int? SelectedPersonRecordIndex =>
        Selected >= 0 && Selected < _candidates.Count && _candidates[Selected].LivePersonId is not null
            ? _candidates[Selected].PersonRecordIndex
            : null;

    public GenericSimsCallChooserOverlay(
        IReadOnlyList<Candidate> candidates,
        SimsBitmapFont font,
        UIDevice device,
        GameContent? content = null,
        OriginalUIStrings? strings = null,
        IReadOnlyList<GameplayPanelState.Sim>? sims = null,
        string? sceneDirectory = null)
    {
        ArgumentNullException.ThrowIfNull(candidates);
        ArgumentNullException.ThrowIfNull(font);
        _candidates = candidates;

        SimsBitmapFont loadedTitleFont = font;
        if (content is not null)
        {
            try
            {
                loadedTitleFont = new SimsBitmapFont(content.Read("UIGraphics/Fonts/variablesans_12.ffn"));
            }
            catch
            {
                loadedTitleFont = font;
            }
        }

        ButtonFont = font;
        TitleFont = loadedTitleFont;

        (byte R, byte G, byte B) normalColor = SimsVectorUiKit.TextNormal;
        (byte R, byte G, byte B) selectedColor = SimsVectorUiKit.TextSelected;
        (byte R, byte G, byte B) hoverColor = SimsVectorUiKit.TextHover;
        (byte R, byte G, byte B) disabledColor = SimsVectorUiKit.TextDialogDisabled;

        SimsBitmap? TryReadBitmap(string path)
        {
            if (content is null)
            {
                return null;
            }

            try
            {
                return new SimsBitmap(content.Read(path));
            }
            catch
            {
                return null;
            }
        }

        if (TryReadBitmap(ClassicUi.PopupResource) is { } popup)
        {
            _frame = OriginalGameplayOverlay.CreateImage(device, popup.Width, popup.Height, popup.Rgba, magenta: false);
            _frameEdge = Math.Max(1, popup.Width / 3);
        }
        else
        {
            var fallback = new byte[36];
            Array.Fill(fallback, (byte)48);
            _frame = OriginalGameplayOverlay.CreateImage(device, 3, 3, fallback);
            _frameEdge = 12.0;
        }

        _peopleTemplate = TryReadBitmap("UIGraphics/cpanel/People/PeopleTemplate.bmp") is { } peopleBmp
            ? OriginalGameplayOverlay.CreateImage(device, peopleBmp.Width, peopleBmp.Height, peopleBmp.Rgba, magenta: true)
            : null;

        _unknownFace = TryReadBitmap("UIGraphics/cpanel/Buttons/UnknownFace.bmp") is { } unknownBmp
            ? OriginalGameplayOverlay.CreateImage(device, unknownBmp.Width, unknownBmp.Height, unknownBmp.Rgba, magenta: true)
            : null;

        _scrollbar = TryReadBitmap(ClassicScrollbar.Resource) is { } scrollBmp ? new(scrollBmp) : null;

        if (TryReadBitmap(ClassicUi.DialogButtonResource) is { } btnBmp)
        {
            _button = OriginalGameplayOverlay.CreateImage(device, btnBmp.Width, btnBmp.Height, btnBmp.Rgba, magenta: true);
        }
        else
        {
            var fallbackBtn = new byte[64 * 33 * 4];
            Array.Fill(fallbackBtn, (byte)80);
            _button = OriginalGameplayOverlay.CreateImage(device, 64, 33, fallbackBtn);
        }

        _title = OriginalGameplayOverlay.Text("Choose a Sim", loadedTitleFont, device, normalColor);

        var simPortraitsById = new Dictionary<int, (OriginalGameplayOverlay.Image Image, int Columns, int Rows)>();
        if (sims is not null)
        {
            foreach (var sim in sims)
            {
                if (sim.Portrait is not { } reference)
                {
                    continue;
                }

                try
                {
                    if (GameDialog.ReadBitmap(reference, sceneDirectory) is { } bmp)
                    {
                        var img = OriginalGameplayOverlay.CreateImage(device, bmp.Width, bmp.Height, bmp.Rgba, magenta: true);
                        simPortraitsById[sim.Id] = (img, Math.Max(1, reference.Columns), Math.Max(1, reference.Rows));
                    }
                }
                catch
                {
                }
            }
        }

        var loadedRows = new RowAssets[candidates.Count];
        double widestLabel = 0.0;
        for (int i = 0; i < candidates.Count; i++)
        {
            var candidate = candidates[i];
            string text = candidate.LivePersonId is null ? $"{candidate.Title}  (not available yet)" : candidate.Title;
            var normal = OriginalGameplayOverlay.Text(text, font, device, normalColor);
            var sel = OriginalGameplayOverlay.Text(text, font, device, selectedColor);
            var hov = OriginalGameplayOverlay.Text(text, font, device, hoverColor);
            var dis = OriginalGameplayOverlay.Text(text, font, device, disabledColor);
            widestLabel = Math.Max(widestLabel, Math.Max(normal.Size.Width, dis.Size.Width));

            if (candidate.LivePersonId is { } liveId && simPortraitsById.TryGetValue(liveId, out var loadedPortrait))
            {
                loadedRows[i] = new RowAssets(
                    normal,
                    sel,
                    hov,
                    dis,
                    loadedPortrait.Image,
                    loadedPortrait.Columns,
                    loadedPortrait.Rows);
            }
            else
            {
                loadedRows[i] = new RowAssets(normal, sel, hov, dis, null, 1, 1);
            }
        }

        _rows = loadedRows;

        _okCaption = strings?.OkButton() ?? "OK";
        _okLabels = new ButtonLabels(
            OriginalGameplayOverlay.Text(_okCaption, ButtonFont, device, normalColor),
            OriginalGameplayOverlay.Text(_okCaption, ButtonFont, device, selectedColor),
            OriginalGameplayOverlay.Text(_okCaption, ButtonFont, device, hoverColor),
            OriginalGameplayOverlay.Text(_okCaption, ButtonFont, device, disabledColor));
        _okSize = ClassicUi.DialogButtonSize(_okLabels.Normal.Size.Width, _button.Size.Height);

        double effectiveWidest = candidates.Count > 0 ? widestLabel : 160.0;
        double reserve = candidates.Count > MaxVisibleRows ? ScrollbarReservedWidth + 8.0 : 12.0;
        _preferredListWidth = Math.Max(300.0, Math.Ceiling(effectiveWidest) + 56.0 + reserve);

        for (int i = 0; i < candidates.Count; i++)
        {
            if (candidates[i].LivePersonId is not null)
            {
                Selected = i;
                break;
            }
        }
    }

    private int VisibleCount(CGSize canvas)
    {
        if (_candidates.Count == 0)
        {
            return 1;
        }

        int maxFit = canvas.Height > 0.0
            ? Math.Max(1, (int)Math.Floor((canvas.Height - 140.0) / RowHeight))
            : MaxVisibleRows;
        return Math.Min(_candidates.Count, Math.Min(MaxVisibleRows, maxFit));
    }

    private int MaxScroll(CGSize canvas) =>
        Math.Max(0, _candidates.Count - VisibleCount(canvas));

    private int ClampedScroll(CGSize canvas) =>
        Math.Min(Math.Max(0, _scroll), MaxScroll(canvas));

    private ClassicMenuLayout? _layout;
    private CGSize _layoutCanvas;

    internal ClassicMenuLayout Layout(CGSize canvas)
    {
        if (_layout != null && _layoutCanvas == canvas) return _layout;
        double listHeight = VisibleCount(canvas) * RowHeight;
        double preferred = Math.Max(_preferredListWidth + 40, Math.Max(Math.Ceiling(_title.Size.Width), _okSize.Width) + 48);
        double width = canvas.Width > 0 ? Math.Min(preferred, Math.Max(240, canvas.Width - 32)) : preferred;
        double height = 44 + listHeight + 14 + _okSize.Height + 16;
        var layout = new ClassicMenuLayout("chooser", "Choose a Sim", width, height);
        layout.Place(Label("heading", "Choose a Sim", 12, "center", "top"),
            new(Math.Floor((width - _title.Size.Width) / 2), 14, _title.Size.Width, _title.Size.Height));
        layout.Place(Well("candidates"), new(20, 44, width - 40, listHeight));
        for (int i = 0; i < VisibleCount(canvas); i++)
        {
            double top = 44 + i * RowHeight;
            layout.Place(FramedPortrait("face" + i, "choose"), new(22, top + 2, PortraitSize, PortraitSize));
            layout.Place(Label("name" + i, "", 10, binding: "name" + i), new(22 + PortraitSize + 8, top, width - 99, RowHeight));
        }
        layout.Action("ok", _okCaption, Math.Floor((width - _okSize.Width) / 2), height - _okSize.Height - 16, _okSize);
        _layoutCanvas = canvas;
        return _layout = layout;
    }

    private CGRect PanelRect(CGSize canvas) => Layout(canvas).Frame(canvas, new(80, 60));
    private CGRect ListRect(CGSize canvas) => Layout(canvas).At("candidates", PanelRect(canvas));
    private CGRect OkRect(CGSize canvas) => Layout(canvas).At("ok", PanelRect(canvas));

    private CGRect ScrollbarRect(CGSize canvas)
    {
        var list = ListRect(canvas);
        return new CGRect(list.MaxX - ScrollbarWidth, list.MinY, ScrollbarWidth, list.Height);
    }

    private CGRect RowRect(int visibleOffset, CGSize canvas)
    {
        var list = ListRect(canvas);
        bool hasScroll = MaxScroll(canvas) > 0 && _scrollbar is not null;
        double rowW = hasScroll ? Math.Max(1.0, list.Width - ScrollbarReservedWidth) : list.Width;
        return new CGRect(list.MinX, list.MinY + visibleOffset * RowHeight, rowW, RowHeight);
    }

    public IReadOnlyList<DrawItem> DrawItems(CGSize canvas)
    {
        var items = new List<DrawItem>();
        var panel = PanelRect(canvas);
        ClassicUi.DrawPopupFrame(_frame, panel, items.Add, edge: _frameEdge);

        items.Add(new DrawItem(_title, Layout(canvas).At("heading", panel)));

        var list = ListRect(canvas);
        items.Add(new DrawItem(_frame, list, new Vector4(1f / 3f, 1f / 3f, 1f / 3f, 1f / 3f)));

        int currentScroll = ClampedScroll(canvas);
        int visible = VisibleCount(canvas);
        for (int offset = 0; offset < visible; offset++)
        {
            int index = currentScroll + offset;
            if (index < 0 || index >= _candidates.Count)
            {
                break;
            }

            var row = RowRect(offset, canvas);
            var candidate = _candidates[index];
            var asset = _rows[index];
            bool isDisabled = candidate.LivePersonId is null;
            bool isSelected = index == Selected && !isDisabled;
            bool isHovered = Hovered == index && !isDisabled;

            var thumbRect = Layout(canvas).At("face" + offset, panel);
            if (_peopleTemplate is { } template)
            {
                var frame = ClassicUi.Frame(ClassicUi.PortraitStrip(template), thumbRect, ClassicUi.PortraitState(isSelected, isHovered, isDisabled));
                items.Add(new DrawItem(frame.Image, frame.Rect, frame.UV));
            }

            if ((asset.Portrait ?? _unknownFace) is { } portrait)
            {
                int cols = asset.Portrait == null ? 4 : Math.Max(1, asset.PortraitColumns);
                int rows = asset.Portrait == null ? 3 : Math.Max(1, asset.PortraitRows);
                var face = ClassicUi.PortraitFace(portrait, thumbRect, cols, rows);
                items.Add(new DrawItem(face.Image, face.Rect, face.UV));
            }

            var label = isDisabled ? asset.Disabled : isSelected ? asset.Selected : isHovered ? asset.Hover : asset.Normal;
            var name = Layout(canvas).At("name" + offset, panel);
            double maxTextW = Math.Max(0, name.Width - (list.Width - row.Width));
            double drawW = Math.Min(label.Size.Width, maxTextW);
            if (drawW > 0.0 && label.Size.Width > 0.0)
            {
                items.Add(new DrawItem(
                    label,
                    new CGRect(
                        name.X,
                        Math.Floor(name.MidY - label.Size.Height / 2.0),
                        drawW,
                        label.Size.Height),
                    new Vector4(0f, 0f, (float)(drawW / label.Size.Width), 1f)));
            }
        }

        int maxScr = MaxScroll(canvas);
        if (maxScr > 0 && _scrollbar is not null)
        {
            AppendVerticalScrollbar(ScrollbarRect(canvas), currentScroll, maxScr, items);
        }

        var ok = OkRect(canvas);
        bool okDisabled = SelectedPersonRecordIndex is null;
        int okState = ClassicUi.ButtonState(OkHovered, OkPressed && OkHovered, okDisabled);
        ClassicUi.DrawDialogButton(ok, okState, _button, items.Add);
        var okLabel = okState == 3
            ? _okLabels.Disabled
            : okState == 1
                ? _okLabels.Pressed
                : okState == 2
                    ? _okLabels.Hover
                    : _okLabels.Normal;
        items.Add(ClassicUi.Centered(okLabel, ok));
        return items;
    }

    private void AppendVerticalScrollbar(CGRect bar, int scroll, int maxScroll, List<DrawItem> items) =>
        _scrollbar?.Draw(bar, scroll, maxScroll, _hoveredPoint, (image, rect) => items.Add(new(image, rect)));

    public IReadOnlyList<(string Label, CGRect Rect)> Controls(CGSize canvas)
    {
        int currentScroll = ClampedScroll(canvas);
        int visible = VisibleCount(canvas);
        var result = new List<(string Label, CGRect Rect)>();
        for (int offset = 0; offset < visible; offset++)
        {
            int index = currentScroll + offset;
            if (index < 0 || index >= _candidates.Count)
            {
                break;
            }

            result.Add((_candidates[index].Title, RowRect(offset, canvas)));
        }

        if (MaxScroll(canvas) > 0 && _scrollbar is not null)
        {
            var bar = ScrollbarRect(canvas);
            const double btnH = ScrollbarButtonHeight;
            result.Add(("Scroll Up", new CGRect(bar.MinX, bar.MinY, bar.Width, btnH)));
            result.Add(("Scroll Down", new CGRect(bar.MinX, bar.MaxY - btnH, bar.Width, btnH)));
        }

        result.Add((_okCaption, OkRect(canvas)));
        return result;
    }

    public bool BeginOKPress(CGPoint point, CGSize canvas)
    {
        if (SelectedPersonRecordIndex is null || !ContainsRect(OkRect(canvas), point))
        {
            OkPressed = false;
            return false;
        }

        OkPressed = true;
        OkHovered = true;
        return true;
    }

    public bool EndOKPress()
    {
        bool wasPressed = OkPressed;
        OkPressed = false;
        return wasPressed;
    }

    public int? Click(CGPoint point, CGSize canvas)
    {
        _scroll = ClampedScroll(canvas);
        if (ContainsRect(OkRect(canvas), point))
        {
            return SelectedPersonRecordIndex;
        }

        int maxScr = MaxScroll(canvas);
        if (_scrollbar is not null && ApplyScrollbarClick(point, ScrollbarRect(canvas), ref _scroll, maxScr, VisibleCount(canvas)))
            return null;

        int visible = VisibleCount(canvas);
        for (int offset = 0; offset < visible; offset++)
        {
            int index = _scroll + offset;
            if (index < 0 || index >= _candidates.Count)
            {
                break;
            }

            if (ContainsRect(RowRect(offset, canvas), point))
            {
                Selected = index;
                return _candidates[index].LivePersonId is null ? null : _candidates[index].PersonRecordIndex;
            }
        }

        return null;
    }

    public void Hover(CGPoint point, CGSize canvas)
    {
        _hoveredPoint = point;
        OkHovered = ContainsRect(OkRect(canvas), point);
        int currentScroll = ClampedScroll(canvas);
        int visible = VisibleCount(canvas);
        int? hitRow = null;
        for (int offset = 0; offset < visible; offset++)
        {
            int index = currentScroll + offset;
            if (index < 0 || index >= _candidates.Count)
            {
                break;
            }

            if (ContainsRect(RowRect(offset, canvas), point))
            {
                hitRow = index;
                break;
            }
        }

        Hovered = hitRow;
    }

    public void ClearHover()
    {
        _hoveredPoint = null;
        Hovered = null;
        OkHovered = false;
        if (!OkPressed)
        {
            OkPressed = false;
        }
    }

    public void Scroll(int delta) => Scroll(delta, CGSize.Zero);

    public void Scroll(int delta, CGSize canvas)
    {
        int maxScr = canvas.Width > 0.0
            ? MaxScroll(canvas)
            : Math.Max(0, _candidates.Count - MaxVisibleRows);
        _scroll = Math.Min(Math.Max(0, _scroll + delta), maxScr);
    }

    public void MoveSelection(int delta)
    {
        if (_candidates.Count == 0)
        {
            return;
        }

        Selected = Math.Min(Math.Max(0, Selected + delta), _candidates.Count - 1);
        if (Selected < _scroll)
        {
            _scroll = Selected;
        }
        else if (Selected >= _scroll + MaxVisibleRows)
        {
            _scroll = Selected - MaxVisibleRows + 1;
        }
    }

    private static bool ContainsRect(CGRect rect, CGPoint point) =>
        rect.Width > 0.0 && rect.Height > 0.0 &&
        point.X >= rect.MinX && point.X < rect.MaxX &&
        point.Y >= rect.MinY && point.Y < rect.MaxY;
}
