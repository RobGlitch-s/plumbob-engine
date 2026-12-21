using System.Numerics;
using static SimsNative.Plugins.PlumbobUI;
using SimsSDL;
using static SimsSDL.UI.ClassicScrollbar;
using DrawItem = SimsSDL.UI.OriginalGameplayOverlay.Part;

namespace SimsSDL.UI;

public sealed class OriginalHelpOverlay
{
    private const double DetailWidth = 340;
    private const int VisibleRows = 12;
    private const int PageStep = 12;

    private static readonly (byte R, byte G, byte B) NormalColor = SimsVectorUiKit.TextNormal;
    private static readonly (byte R, byte G, byte B) HoveredColor = SimsVectorUiKit.TextHover;
    private static readonly (byte R, byte G, byte B) SelectedColor = SimsVectorUiKit.TextSelected;

    private readonly IReadOnlyList<(string Title, string Text)> _topics;
    private readonly List<OriginalGameplayOverlay.Image> _topicLabels;
    private readonly List<OriginalGameplayOverlay.Image> _topicSelectedLabels;
    private readonly List<OriginalGameplayOverlay.Image> _topicHoveredLabels;
    private readonly OriginalGameplayOverlay.Image _frame;
    private readonly OriginalGameplayOverlay.Image _button;
    private readonly ClassicScrollbar _scrollbar;
    private readonly OriginalGameplayOverlay.Image _closeLabel;
    private readonly OriginalGameplayOverlay.Image _closeHoveredLabel;
    internal ClassicMenuLayout Layout { get; }
    private readonly string _closeCaption;
    private readonly UIDevice _device;

    private List<OriginalGameplayOverlay.Image> _detailLines = [];
    private int _scroll;
    private int _detailScroll;
    private CGPoint? _hoveredPoint;
    private CGSize _lastCanvas = CGSize.Zero;

    public SimsBitmapFont HelpFont { get; }
    public int Selected { get; private set; }
    public bool CloseHovered { get; private set; }

    private double RowHeight => HelpFont.LineHeight + 3;
    private double ListHeight => VisibleRows * RowHeight;
    private int VisibleDetailRows => Math.Max(1, (int)ListHeight / Math.Max(1, HelpFont.LineHeight));
    private bool HasTopicScrollbar => _topics.Count > VisibleRows;
    private bool HasDetailScrollbar => _detailLines.Count > VisibleDetailRows;
    private int MaxTopicScroll => Math.Max(0, _topics.Count - VisibleRows);
    private int MaxDetailScroll => Math.Max(0, _detailLines.Count - VisibleDetailRows);

    public OriginalHelpOverlay(GameContent content, SimsBitmapFont font, UIDevice device, OriginalUIStrings strings)
    {
        SimsBitmapFont loadedHelpFont;
        try
        {
            loadedHelpFont = new SimsBitmapFont(content.Read("UIGraphics/Fonts/variablesans_12.ffn"));
        }
        catch
        {
            loadedHelpFont = font;
        }

        HelpFont = loadedHelpFont;
        _device = device;
        _topics = strings.HelpTopics;
        _topicLabels = _topics
            .Select(t => OriginalGameplayOverlay.Text(t.Title, loadedHelpFont, device, NormalColor))
            .ToList();
        _topicSelectedLabels = _topics
            .Select(t => OriginalGameplayOverlay.Text(t.Title, loadedHelpFont, device, SelectedColor))
            .ToList();
        _topicHoveredLabels = _topics
            .Select(t => OriginalGameplayOverlay.Text(t.Title, loadedHelpFont, device, HoveredColor))
            .ToList();

        double maxLabelWidth = 0;
        foreach (var label in _topicLabels)
        {
            if (label.Size.Width > maxLabelWidth) maxLabelWidth = label.Size.Width;
        }
        double listWidth = Math.Max(200, maxLabelWidth + 25);

        var popup = new SimsBitmap(content.Read(ClassicUi.PopupResource));
        _frame = OriginalGameplayOverlay.CreateImage(device, popup.Width, popup.Height, popup.Rgba, magenta: false);

        var buttonBitmap = new SimsBitmap(content.Read(ClassicUi.DialogButtonResource));
        _button = OriginalGameplayOverlay.CreateImage(device, buttonBitmap.Width, buttonBitmap.Height, buttonBitmap.Rgba, magenta: true);

        _scrollbar = new(new SimsBitmap(content.Read(ClassicScrollbar.Resource)));

        _closeCaption = strings.OkButton();
        _closeLabel = OriginalGameplayOverlay.Text(_closeCaption, loadedHelpFont, device, NormalColor);
        _closeHoveredLabel = OriginalGameplayOverlay.Text(_closeCaption, loadedHelpFont, device, HoveredColor);
        var close = ClassicUi.DialogButtonSize(_closeLabel.Size.Width, buttonBitmap.Height);
        double width = listWidth + DetailWidth + 60;
        Layout = new("help", "Help", width, 20 + ListHeight + close.Height * 2);
        var topics = _topics.Take(256).Select((t, i) => Option("topic" + i, t.Title)).ToArray();
        Layout.Place(topics.Length > 0 ? SelectList("topics", (int)ListHeight, topics) : List("topics", (int)ListHeight),
            new(20, 20, listWidth, ListHeight));
        Layout.Place(Label("detail", "", "detail"), new(40 + listWidth, 20, DetailWidth, ListHeight));
        Layout.Action("ok", _closeCaption, Math.Floor((width - close.Width) / 2),
            20 + ListHeight + Math.Floor(close.Height / 2), close);
        Select(0);
    }

    private CGRect PanelRect(CGSize canvas) => Layout.Frame(canvas, new(50, 50));
    private CGRect ListRect(CGSize canvas) => Layout.At("topics", PanelRect(canvas));
    private CGRect DetailRect(CGSize canvas) => Layout.At("detail", PanelRect(canvas));
    private CGRect CloseRect(CGSize canvas) => Layout.At("ok", PanelRect(canvas));

    private double TopicRowWidth(CGRect list) =>
        HasTopicScrollbar ? Math.Max(1, list.Width - ScrollbarReservedWidth) : list.Width;

    private CGRect TopicScrollbarRect(CGSize canvas)
    {
        var list = ListRect(canvas);
        return new CGRect(list.MaxX - ScrollbarWidth, list.MinY, ScrollbarWidth, list.Height);
    }

    private CGRect DetailScrollbarRect(CGSize canvas)
    {
        var detail = DetailRect(canvas);
        return new CGRect(detail.MaxX - ScrollbarWidth, detail.MinY, ScrollbarWidth, detail.Height);
    }

    private void AppendVerticalScrollbar(CGRect bar, int scroll, int maxScroll, List<DrawItem> items) =>
        _scrollbar?.Draw(bar, scroll, maxScroll, _hoveredPoint, (image, rect) => items.Add(new(image, rect)));

    private void Select(int index)
    {
        if (_topics.Count == 0)
        {
            Selected = 0;
            _detailLines = [];
            _detailScroll = 0;
            return;
        }

        Selected = Math.Clamp(index, 0, _topics.Count - 1);
        _detailScroll = 0;

        var fullWrapWidth = Math.Max(40, (int)DetailWidth - 4);
        List<string> lines;
        try
        {
            lines = HelpFont.WrappedLines(_topics[Selected].Text, fullWrapWidth);
        }
        catch
        {
            lines = [];
        }

        if (lines.Count > VisibleDetailRows)
        {
            var scrollWrapWidth = Math.Max(40, (int)(DetailWidth - ScrollbarReservedWidth) - 4);
            try
            {
                lines = HelpFont.WrappedLines(_topics[Selected].Text, scrollWrapWidth);
            }
            catch
            {
            }
        }

        _detailLines = new List<OriginalGameplayOverlay.Image>(lines.Count);
        foreach (var line in lines)
        {
            try
            {
                _detailLines.Add(OriginalGameplayOverlay.Text(line, HelpFont, _device, NormalColor));
            }
            catch
            {
            }
        }

        if (Selected < _scroll) _scroll = Selected;
        if (Selected >= _scroll + VisibleRows) _scroll = Selected - VisibleRows + 1;
    }

    public void MoveSelection(int offset) => Select(Selected + offset);
    public void SelectFirst() => Select(0);
    public void SelectLast() => Select(_topics.Count - 1);

    public void MovePage(int direction) =>
        Select(Selected + (direction < 0 ? -PageStep : PageStep));

    public void Scroll(int offset)
    {
        if (HasDetailScrollbar && _lastCanvas.Width > 0 &&
            _hoveredPoint is { } point && Contains(DetailRect(_lastCanvas), point))
        {
            _detailScroll = Math.Clamp(_detailScroll + offset, 0, MaxDetailScroll);
            return;
        }
        _scroll = Math.Clamp(_scroll + offset, 0, MaxTopicScroll);
    }

    public void Hover(CGPoint? point, CGSize canvas = default)
    {
        if (canvas.Width > 0 && canvas.Height > 0) _lastCanvas = canvas;
        _hoveredPoint = point;
        var effectiveCanvas = canvas.Width > 0 && canvas.Height > 0 ? canvas : _lastCanvas;
        CloseHovered = point is { } p && Contains(CloseRect(effectiveCanvas), p);
    }

    public List<(string Label, CGRect Rect)> Controls(CGSize canvas = default)
    {
        if (canvas.Width > 0 && canvas.Height > 0) _lastCanvas = canvas;
        var list = ListRect(canvas);
        var rowW = TopicRowWidth(list);
        var items = new List<(string Label, CGRect Rect)>();
        var end = Math.Min(_topics.Count, _scroll + VisibleRows);
        for (var index = _scroll; index < end; index++)
        {
            items.Add((
                _topics[index].Title,
                new CGRect(list.MinX, list.MinY + (index - _scroll) * RowHeight, rowW, RowHeight)));
        }

        if (HasTopicScrollbar)
        {
            var bar = TopicScrollbarRect(canvas);
            items.Add(("Scroll Topics Up", new CGRect(bar.MinX, bar.MinY, bar.Width, ScrollbarButtonHeight)));
            items.Add(("Scroll Topics Down", new CGRect(bar.MinX, bar.MaxY - ScrollbarButtonHeight, bar.Width, ScrollbarButtonHeight)));
        }
        if (HasDetailScrollbar)
        {
            var bar = DetailScrollbarRect(canvas);
            items.Add(("Scroll Help Up", new CGRect(bar.MinX, bar.MinY, bar.Width, ScrollbarButtonHeight)));
            items.Add(("Scroll Help Down", new CGRect(bar.MinX, bar.MaxY - ScrollbarButtonHeight, bar.Width, ScrollbarButtonHeight)));
        }
        items.Add((_closeCaption, CloseRect(canvas)));
        return items;
    }

    public List<DrawItem> DrawItems(CGSize canvas = default)
    {
        if (canvas.Width > 0 && canvas.Height > 0) _lastCanvas = canvas;
        var result = new List<DrawItem>();
        var panel = PanelRect(canvas);
        var list = ListRect(canvas);
        var rowW = TopicRowWidth(list);
        var detail = DetailRect(canvas);
        var close = CloseRect(canvas);

        ClassicUi.DrawPopupFrame(_frame, panel, result.Add);

        result.Add(new DrawItem(_frame, list, new Vector4(1.0f / 3.0f, 1.0f / 3.0f, 1.0f / 3.0f, 1.0f / 3.0f)));

        var end = Math.Min(_topics.Count, _scroll + VisibleRows);
        for (var index = _scroll; index < end; index++)
        {
            var rowRect = new CGRect(list.MinX, list.MinY + (index - _scroll) * RowHeight, rowW, RowHeight);
            var isHovered = _hoveredPoint is { } hp && Contains(rowRect, hp);
            var label = index == Selected
                ? _topicSelectedLabels[index]
                : isHovered
                    ? _topicHoveredLabels[index]
                    : _topicLabels[index];

            var labelWidth = Math.Min(label.Size.Width, Math.Max(0, rowRect.MaxX - (rowRect.MinX + 4)));
            if (labelWidth <= 0) continue;
            result.Add(new DrawItem(
                label,
                new CGRect(
                    rowRect.MinX + 4,
                    Math.Floor(rowRect.MidY - label.Size.Height / 2),
                    labelWidth,
                    label.Size.Height),
                new Vector4(0f, 0f, (float)(labelWidth / label.Size.Width), 1f)));
        }

        if (HasTopicScrollbar)
        {
            AppendVerticalScrollbar(TopicScrollbarRect(canvas), _scroll, MaxTopicScroll, result);
        }

        var maxDetailRight = HasDetailScrollbar ? detail.MaxX - ScrollbarReservedWidth : detail.MaxX;
        var detailEnd = Math.Min(_detailLines.Count, _detailScroll + VisibleDetailRows);
        for (var i = _detailScroll; i < detailEnd; i++)
        {
            var offset = i - _detailScroll;
            var line = _detailLines[i];
            var lineWidth = Math.Min(line.Size.Width, Math.Max(0, maxDetailRight - (detail.MinX + 2)));
            if (lineWidth <= 0) continue;
            var rowRect = new CGRect(detail.MinX + 2, detail.MinY + offset * HelpFont.LineHeight, lineWidth, line.Size.Height);
            if (rowRect.MaxY > detail.MaxY + 2) break;
            result.Add(new DrawItem(
                line,
                rowRect,
                new Vector4(0f, 0f, (float)(lineWidth / line.Size.Width), 1f)));
        }

        if (HasDetailScrollbar)
        {
            AppendVerticalScrollbar(DetailScrollbarRect(canvas), _detailScroll, MaxDetailScroll, result);
        }

        var isCloseHovered = _hoveredPoint is { } chp && Contains(close, chp);
        CloseHovered = isCloseHovered;
        ClassicUi.DrawDialogButton(close, isCloseHovered ? 2 : 0, _button, result.Add);
        var activeCloseLabel = isCloseHovered ? _closeHoveredLabel : _closeLabel;
        result.Add(ClassicUi.Centered(activeCloseLabel, close));
        return result;
    }

    public bool Click(CGPoint point, CGSize canvas = default)
    {
        if (canvas.Width > 0 && canvas.Height > 0) _lastCanvas = canvas;
        if (Contains(CloseRect(canvas), point)) return true;
        if (HasTopicScrollbar)
        {
            var bar = TopicScrollbarRect(canvas);
            if (ApplyScrollbarClick(point, bar, ref _scroll, MaxTopicScroll, PageStep))
            {
                return false;
            }
        }
        if (HasDetailScrollbar)
        {
            var bar = DetailScrollbarRect(canvas);
            if (ApplyScrollbarClick(point, bar, ref _detailScroll, MaxDetailScroll, VisibleDetailRows))
            {
                return false;
            }
        }

        var list = ListRect(canvas);
        var rowW = TopicRowWidth(list);
        var end = Math.Min(_topics.Count, _scroll + VisibleRows);
        for (var index = _scroll; index < end; index++)
        {
            var rowRect = new CGRect(list.MinX, list.MinY + (index - _scroll) * RowHeight, rowW, RowHeight);
            if (Contains(rowRect, point))
            {
                Select(index);
                break;
            }
        }
        return false;
    }

    private static bool Contains(CGRect rect, CGPoint point) =>
        point.X >= rect.X && point.X < rect.X + rect.Width &&
        point.Y >= rect.Y && point.Y < rect.Y + rect.Height;
}
