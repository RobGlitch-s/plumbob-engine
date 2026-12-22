using System.Numerics;
using SimsSDL;
using static SimsNative.Plugins.PlumbobUI;

namespace SimsSDL.UI;

public sealed class OriginalBudgetReportOverlay
{
    public sealed record ReportValues(
        IReadOnlyList<int> Today,
        IReadOnlyList<int> ThreeDay,
        int DaysSinceMoveIn,
        int NetWorth);

    private struct RowData
    {
        public SimsBitmapFont Font;
        public int Indent;
        public bool Centered;
        public string Col0;
        public string Col1;
        public string Col2;
        public int Raw1;
        public int Raw2;
    }

    private readonly OriginalGameplayOverlay.Image _background;
    private readonly OriginalGameplayOverlay.Image _okButton;
    private readonly bool _usesTileButtonFallback;
    private readonly SimsBitmapFont _font10;
    private readonly SimsBitmapFont _font12;
    private readonly SimsBitmapFont _font18;
    private readonly SimsBitmapFont _font20;
    private readonly UIDevice _device;
    private readonly OriginalUIStrings _strings;
    private readonly double _marginLeft;
    private readonly double _marginTop;
    private readonly double _marginRight;
    private readonly double _marginBottom;
    private readonly Dictionary<int, string> _rowTooltips = new();

    private CGPoint? _hoverPoint;
    private CGRect _lastPanelRect = new(136, 15, 528, 396);
    private CGRect _lastOKRect = new(291, 345, 217, 52);
    private readonly List<CGRect> _lastRowRects = [];

    private static readonly int[] RowIndents =
    [
        0, 0, 0, 1, 1, 0, 0, 1, 1, 1,
        1, 2, 2, 1, 0, 0, 0, 0, 0, 0
    ];

    public SimsBitmapFont Font9 { get; }
    public SimsBitmapFont SmallFont => Font9;
    public bool HoveredOK { get; private set; }
    public bool PressedOK { get; private set; }
    public int? HoveredRow { get; private set; }

    public OriginalBudgetReportOverlay(GameContent content, SimsBitmapFont font, UIDevice device, OriginalUIStrings strings)
    {
        _device = device;
        _strings = strings;

        Font9 = TryLoadFont(content, "UIGraphics/Fonts/variablesans_09.ffn") ?? font;
        _font10 = font;
        _font12 = TryLoadFont(content, "UIGraphics/Fonts/variablesans_12.ffn") ?? font;
        _font18 = TryLoadFont(content, "UIGraphics/Fonts/variablesans_18.ffn") ?? _font12;
        _font20 = TryLoadFont(content, "UIGraphics/Fonts/variablesans_20.ffn") ?? _font18;

        var backData = TryRead(content, "UIGraphics/cpanel/Backgrounds/budgetback.bmp")
            ?? TryRead(content, "UIGraphics/CPanel/Backgrounds/budgetback.bmp");
        if (backData is not null)
        {
            var bmp = new SimsBitmap(backData);
            _background = OriginalGameplayOverlay.CreateImage(device, bmp.Width, bmp.Height, bmp.Rgba, magenta: true);
        }
        else
        {
            var bmp = new SimsBitmap(content.Read(ClassicUi.PopupResource));
            _background = OriginalGameplayOverlay.CreateImage(device, bmp.Width, bmp.Height, bmp.Rgba, magenta: true);
        }

        var okData = TryRead(content, "UIGraphics/cpanel/Buttons/budgetok.bmp")
            ?? TryRead(content, "UIGraphics/CPanel/Buttons/budgetok.bmp");
        if (okData is not null)
        {
            var bmp = new SimsBitmap(okData);
            _okButton = OriginalGameplayOverlay.CreateImage(device, bmp.Width, bmp.Height, bmp.Rgba, magenta: true);
            _usesTileButtonFallback = false;
        }
        else if (TryRead(content, ClassicUi.DialogButtonResource) is { } winBtnData)
        {
            var bmp = new SimsBitmap(winBtnData);
            _okButton = OriginalGameplayOverlay.CreateImage(device, bmp.Width, bmp.Height, bmp.Rgba, magenta: true);
            _usesTileButtonFallback = true;
        }
        else
        {
            _okButton = _background;
            _usesTileButtonFallback = true;
        }

        var topMarginPair = ParsePoint(strings.BudgetLabel(0, "(40;25)"), 40, 25);
        var bottomMarginPair = ParsePoint(strings.BudgetLabel(1, "(40;100)"), 40, 100);
        _marginLeft = topMarginPair.X;
        _marginTop = topMarginPair.Y;
        _marginRight = bottomMarginPair.X;
        _marginBottom = bottomMarginPair.Y;

        var strIdx = 6;
        for (var row = 2; row < 16; row++)
        {
            if (row != 5 && row != 14)
            {
                var tip = strings.BudgetLabel(strIdx + 1, string.Empty);
                if (!string.IsNullOrEmpty(tip)) _rowTooltips[row] = tip;
                strIdx += 2;
            }
        }

        var cashFlowTip = strings.BudgetLabel(29, "The sum of income and expenses");
        if (!string.IsNullOrEmpty(cashFlowTip)) _rowTooltips[15] = cashFlowTip;
        var totalTip = strings.BudgetLabel(31, "Current funds available");
        if (!string.IsNullOrEmpty(totalTip)) _rowTooltips[16] = totalTip;
        var daysTip = strings.BudgetLabel(33, "Sim days family has lived here");
        if (!string.IsNullOrEmpty(daysTip)) _rowTooltips[17] = daysTip;
        var netWorthTip = strings.BudgetLabel(35, "Value of house and belongings");
        if (!string.IsNullOrEmpty(netWorthTip)) _rowTooltips[18] = netWorthTip;
    }

    private static byte[]? TryRead(GameContent content, string path)
    {
        try
        {
            return content.Read(path);
        }
        catch
        {
            return null;
        }
    }

    private static SimsBitmapFont? TryLoadFont(GameContent content, string path)
    {
        try
        {
            return new SimsBitmapFont(content.Read(path));
        }
        catch
        {
            return null;
        }
    }

    private static (int X, int Y) ParsePoint(string text, int defaultX, int defaultY)
    {
        var trimmed = text.Trim('(', ')', ' ');
        var parts = trimmed.Split(';');
        if (parts.Length == 2 &&
            int.TryParse(parts[0].Trim(), out var x) &&
            int.TryParse(parts[1].Trim(), out var y))
        {
            return (x, y);
        }
        return (defaultX, defaultY);
    }

    private SimsBitmapFont RowFont(int row) => row switch
    {
        0 => _font18,
        2 or 6 or 15 or 16 => _font12,
        11 or 12 => Font9,
        _ => _font10
    };

    private static string FormatSimoleons(int amount) =>
        amount < 0
            ? "-" + OriginalUIStrings.Simoleons(Math.Abs(amount))
            : OriginalUIStrings.Simoleons(amount);

    public void ClearHover()
    {
        _hoverPoint = null;
        HoveredOK = false;
        PressedOK = false;
        HoveredRow = null;
    }

    public void Hover(CGPoint point)
    {
        _hoverPoint = point;
        HoveredOK = Contains(_lastOKRect, point);
        if (!HoveredOK) PressedOK = false;
        HoveredRow = FindHoveredRow(_lastRowRects, point);
    }

    public bool BeginPress(CGPoint point)
    {
        PressedOK = Contains(_lastOKRect, point);
        return PressedOK;
    }

    public void EndPress() => PressedOK = false;

    public bool Key(string key)
    {
        if (key is not ("\r" or "\n" or "\u001b")) return false;
        ClearHover();
        return true;
    }

    public bool Contains(CGPoint point) => Contains(_lastPanelRect, point);

    public bool IsOKButton(CGPoint point)
    {
        PressedOK = false;
        return Contains(_lastOKRect, point);
    }

    public List<(string Label, CGRect Rect)> Controls() =>
        [(_strings.BudgetLabel(2, "OK"), _lastOKRect)];

    private sealed record Report(ReportValues Values, int Funds, bool Sharp, ClassicMenuLayout Layout,
        List<CGRect> Rows, List<OriginalGameplayOverlay.Part> Text, string Caption, SimsBitmapFont CaptionFont);
    private Report? _report;

    internal ClassicMenuLayout Layout(ReportValues values, int budget) => Measure(values, budget).Layout;

    private Report Measure(ReportValues values, int budget)
    {
        if (_report is { } previous && previous.Funds == budget && previous.Sharp == SimsBitmapFont.SharpTextEnabled &&
            previous.Values.DaysSinceMoveIn == values.DaysSinceMoveIn && previous.Values.NetWorth == values.NetWorth &&
            previous.Values.Today.SequenceEqual(values.Today) && previous.Values.ThreeDay.SequenceEqual(values.ThreeDay))
            return previous;

        var rows = new RowData[20];
        for (var r = 0; r < 20; r++)
        {
            rows[r] = new RowData
            {
                Font = RowFont(r),
                Indent = RowIndents[r],
                Centered = r is 0 or 16 or 17 or 18,
                Col0 = string.Empty,
                Col1 = string.Empty,
                Col2 = string.Empty
            };
        }

        rows[0].Col0 = _strings.BudgetLabel(3, "Budget");
        rows[1].Col1 = _strings.BudgetLabel(4, "3 Days");
        rows[1].Col2 = _strings.BudgetLabel(5, "Today");

        var fallbacks = new Dictionary<int, string>
        {
            [6] = "Income:",
            [8] = "Job",
            [10] = "Miscellaneous",
            [12] = "Expenses:",
            [14] = "Bills Paid:",
            [16] = "Food:",
            [18] = "Repair/Cleaning/Gardening:",
            [20] = "New Purchases",
            [22] = "Household Items",
            [24] = "Architecture/Landscaping",
            [26] = "Miscellaneous Expenses"
        };

        var strIdx = 6;
        for (var r = 2; r < 16; r++)
        {
            if (r != 5 && r != 14)
            {
                rows[r].Col0 = _strings.BudgetLabel(strIdx, fallbacks.GetValueOrDefault(strIdx, string.Empty));
                strIdx += 2;
            }
        }
        rows[15].Col0 = _strings.BudgetLabel(28, "Cash Flow");

        // Saved BudgetDays stores expenses positive and income negative; negate for display.
        void SetAmounts(int row, int index)
        {
            var t3 = -(index >= 0 && index < values.ThreeDay.Count ? values.ThreeDay[index] : 0);
            var td = -(index >= 0 && index < values.Today.Count ? values.Today[index] : 0);
            rows[row].Raw1 = t3;
            rows[row].Raw2 = td;
            rows[row].Col1 = FormatSimoleons(t3);
            rows[row].Col2 = FormatSimoleons(td);
        }

        SetAmounts(3, 1);
        SetAmounts(4, 2);
        SetAmounts(7, 4);
        SetAmounts(8, 3);
        SetAmounts(9, 5);
        SetAmounts(11, 6);
        SetAmounts(12, 7);
        SetAmounts(13, 0);

        var sumThreeDay = values.ThreeDay.Take(8).Sum();
        var sumToday = values.Today.Take(8).Sum();
        rows[15].Raw1 = -sumThreeDay;
        rows[15].Raw2 = -sumToday;
        rows[15].Col1 = FormatSimoleons(-sumThreeDay);
        rows[15].Col2 = FormatSimoleons(-sumToday);

        var fundsTemplate = _strings.BudgetLabel(30, "Household Account Total: %s");
        rows[16].Col0 = fundsTemplate.Replace("%s", FormatSimoleons(budget), StringComparison.Ordinal);

        var daysTemplate = _strings.BudgetLabel(32, "Days Since Move-In: %s");
        var daysString = values.DaysSinceMoveIn.ToString();
        rows[17].Col0 = daysTemplate
            .Replace("%s", daysString, StringComparison.Ordinal)
            .Replace("%d", daysString, StringComparison.Ordinal);

        var worthTemplate = _strings.BudgetLabel(34, "Household Net Worth: %s");
        rows[18].Col0 = worthTemplate.Replace("%s", FormatSimoleons(values.NetWorth), StringComparison.Ordinal);

        double maxCol0 = 0;
        double maxCol1 = 0;
        double maxCol2 = 0;
        foreach (var row in rows)
        {
            if (row.Centered) continue;
            var w0 = string.IsNullOrEmpty(row.Col0) ? 0.0 : row.Font.TextWidth(row.Col0) + row.Indent * 12;
            var w1 = string.IsNullOrEmpty(row.Col1) ? 0.0 : row.Font.TextWidth(row.Col1);
            var w2 = string.IsNullOrEmpty(row.Col2) ? 0.0 : row.Font.TextWidth(row.Col2);
            maxCol0 = Math.Max(maxCol0, w0);
            maxCol1 = Math.Max(maxCol1, w1);
            maxCol2 = Math.Max(maxCol2, w2);
        }

        var rowWidth = Math.Max(400, maxCol0 + maxCol1 + maxCol2 + 120);
        double totalRowsHeight = 0;
        foreach (var row in rows) totalRowsHeight += row.Font.LineHeight;

        var dialogWidth = _marginLeft + rowWidth + _marginRight;
        var dialogHeight = _marginTop + totalRowsHeight + _marginBottom;

        var layout = new ClassicMenuLayout("budget", rows[0].Col0, dialogWidth, dialogHeight);
        var text = new List<OriginalGameplayOverlay.Part>();
        var areas = new List<CGRect>(rows.Length);
        double y = _marginTop;
        for (int i = 0; i < rows.Length; i++)
        {
            var row = rows[i];
            double h = row.Font.LineHeight;
            areas.Add(new(_marginLeft, y, rowWidth, h));
            int size = row.Font == Font9 ? 9 : row.Font == _font12 ? 12 : row.Font == _font18 ? 18 : 10;
            void Cell(string id, string value, double offset, double width, bool negative = false)
            {
                if (string.IsNullOrEmpty(value)) return;
                var color = negative ? ((byte)209, (byte)0, (byte)0) : SimsVectorUiKit.TextNormal;
                var image = OriginalGameplayOverlay.Text(value, row.Font, _device, color);
                var rect = new CGRect(_marginLeft + offset, y, width, h);
                layout.Place(Label(id, value, size, row.Centered ? "center" : "left", "top"), rect);
                double x = row.Centered ? Math.Floor(rect.MidX - image.Size.Width / 2) : rect.X;
                text.Add(new(image, new CGRect(new CGPoint(x, rect.Y), image.Size)));
            }

            Cell("row" + i, row.Col0, row.Centered ? 0 : 30 + row.Indent * 12,
                row.Centered ? rowWidth : maxCol0 - row.Indent * 12 + 12);
            Cell("threeday" + i, row.Col1, maxCol0 + 60, maxCol1 + 12, row.Raw1 < 0);
            Cell("today" + i, row.Col2, maxCol0 + maxCol1 + 90, maxCol2 + 12, row.Raw2 < 0);
            y += h;
        }

        string caption = _strings.BudgetLabel(2, "OK");
        var font = _usesTileButtonFallback ? _font12 : _font20;
        var button = _usesTileButtonFallback
            ? ClassicUi.DialogButtonSize(font.TextWidth(caption), _okButton.Size.Height, 12)
            : new CGSize(Math.Floor(_okButton.Size.Width / 4), _okButton.Size.Height);
        layout.Action("ok", caption, Math.Floor((dialogWidth - button.Width) / 2),
            Math.Floor(y + (_marginBottom - button.Height) / 2), button);
        var snapshot = values with { Today = values.Today.ToArray(), ThreeDay = values.ThreeDay.ToArray() };
        return _report = new(snapshot, budget, SimsBitmapFont.SharpTextEnabled, layout, areas, text, caption, font);
    }

    public List<OriginalGameplayOverlay.Part> DrawItems(
        ReportValues values,
        int budget,
        CGSize canvas,
        bool quickTips = true)
    {
        var report = Measure(values, budget);
        var layout = report.Layout;
        var parts = new List<OriginalGameplayOverlay.Part>();
        var panel = layout.Frame(new(canvas.Width, canvas.Height - 100));
        panel = panel with { Y = Math.Max(8, panel.Y) };
        _lastPanelRect = panel;
        ClassicUi.DrawTiles(_background, panel,
            new(Math.Floor(_background.Size.Width / 3), Math.Floor(_background.Size.Height / 3)), parts.Add);
        foreach (var part in report.Text)
            parts.Add(new(part.Image, part.Rect.OffsetBy(panel.X, panel.Y)));
        var rowRects = _lastRowRects;
        rowRects.Clear();
        foreach (var row in report.Rows) rowRects.Add(row.OffsetBy(panel.X, panel.Y));

        var okCaption = report.Caption;
        var captionFont = report.CaptionFont;
        var okRect = layout.At("ok", panel);
        _lastOKRect = okRect;

        if (_hoverPoint is { } hoverPoint)
        {
            HoveredOK = Contains(okRect, hoverPoint);
            if (!HoveredOK) PressedOK = false;
            HoveredRow = FindHoveredRow(rowRects, hoverPoint);
        }

        int state = ClassicUi.ButtonState(HoveredOK, PressedOK);
        if (_usesTileButtonFallback)
            ClassicUi.DrawDialogButton(okRect, state, _okButton, parts.Add);
        else
            parts.Add(ClassicUi.Frame(_okButton, okRect, state));

        if (!string.IsNullOrEmpty(okCaption))
        {
            var captionColor = PressedOK ? SimsVectorUiKit.TextSelected : HoveredOK ? SimsVectorUiKit.TextHover : SimsVectorUiKit.TextNormal;
            var okText = OriginalGameplayOverlay.Text(okCaption, captionFont, _device, captionColor);
            parts.Add(ClassicUi.Centered(okText, okRect, PressedOK ? 2 : 0));
        }

        if (quickTips && HoveredRow is { } hoveredRow &&
            hoveredRow >= 0 && hoveredRow < rowRects.Count &&
            _rowTooltips.TryGetValue(hoveredRow, out var tip))
        {
            try
            {
                var anchor = rowRects[hoveredRow];
                var tipImage = OriginalGameplayOverlay.CreateImage(_device, PlacementTooltip.RasterizeHiDpi(tip, Font9));
                var tipRect = PlacementTooltip.Rect(tipImage.Size, new CGPoint(anchor.MidX, anchor.MinY - 1), canvas);
                parts.Add(new OriginalGameplayOverlay.Part(tipImage, tipRect));
            }
            catch
            {
            }
        }

        return parts;
    }

    private static int? FindHoveredRow(IReadOnlyList<CGRect> rowRects, CGPoint point)
    {
        for (var i = 0; i < rowRects.Count; i++)
        {
            if (Contains(rowRects[i], point)) return i;
        }
        return null;
    }

    private static bool Contains(CGRect rect, CGPoint point) =>
        point.X >= rect.X && point.X < rect.X + rect.Width &&
        point.Y >= rect.Y && point.Y < rect.Y + rect.Height;
}
