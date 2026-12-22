using System.Diagnostics;
using System.Numerics;
using SimsSDL;
using SimsNative.Plugins;
using static SimsNative.Plugins.PlumbobUI;
using DrawItem = SimsSDL.UI.OriginalGameplayOverlay.Part;

namespace SimsSDL.UI;

public sealed class OriginalCreditsOverlay
{
    private readonly record struct CreditLinePair(OriginalGameplayOverlay.Image Base, OriginalGameplayOverlay.Image White);

    private readonly record struct CreditItem(IReadOnlyList<CreditLinePair> Sublines, double LineHeight);

    public static readonly CGRect CloseRect = Arrange("OK", new(MinimumButtonWidth, ButtonHeight))["ok"];
    internal ClassicMenuLayout Layout { get; }

    internal static ClassicMenuLayout Arrange(string caption, CGSize button)
    {
        var layout = new ClassicMenuLayout("credits", "Credits", 800, 600);
        layout.Place(Label("credits", "", 14, "center", binding: "credits"), new(0, 12, 800, 576));
        layout.Action("ok", caption, (layout.Size.Width - button.Width) / 2, layout.Size.Height - button.Height - 20, button);
        return layout;
    }
    public const double ScrollSpeed = 35.0;
    public const double LineInterval = 0.75;
    public const double StartDelay = 1.0;
    public const double FadeDuration = 0.4;
    public const double SpawnY = 400.0;
    public const double TopY = 100.0;
    public const string Music = "bkground_credits";

    private static readonly (byte R, byte G, byte B) BaseTextColor = SimsVectorUiKit.TextNormal;
    private static readonly (byte R, byte G, byte B) HighlightTextColor = SimsVectorUiKit.TextHover;

    public static string MusicForNeighborhoodMode(int mode) =>
        OriginalCreditsLayout.Music(mode);

    public static IReadOnlyList<ushort> Blocks(IEnumerable<string> installedFolders) =>
        OriginalCreditsLayout.Blocks(installedFolders);

    public static IReadOnlyList<string> TokenizeEntry(string entry) =>
        OriginalCreditsLayout.TokenizeEntry(entry);

    private readonly OriginalGameplayOverlay.Image _outerFill;
    private readonly OriginalGameplayOverlay.Image _backgroundTile;
    private readonly IReadOnlyList<CreditItem> _items;
    private readonly OriginalGameplayOverlay.Image _systemButton;
    private readonly string _okLabel;
    private readonly OriginalGameplayOverlay.Image _okCaptionNormal;
    private readonly OriginalGameplayOverlay.Image _okCaptionHover;
    private readonly double _opened = MonotonicNow();

    public bool HoveredClose { get; private set; }

    public OriginalCreditsOverlay(GameContent content, SimsBitmapFont font, UIDevice device, OriginalUIStrings strings)
    {
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(font);
        ArgumentNullException.ThrowIfNull(strings);

        SimsBitmapFont LoadFont(string path)
        {
            try
            {
                return new SimsBitmapFont(content.Read(path));
            }
            catch
            {
                return font;
            }
        }

        OriginalGameplayOverlay.Image Render(string value, SimsBitmapFont targetFont, (byte R, byte G, byte B) color) =>
            OriginalGameplayOverlay.CreateImage(device, targetFont.RasterizeHiDpi(value, color));

        var creditsFont = LoadFont("UIGraphics/Fonts/variablesans_14.ffn");
        var buttonFont = LoadFont("UIGraphics/Fonts/variablesans_12.ffn");

        _outerFill = OriginalGameplayOverlay.CreateImage(device, 1, 1, [0, 0, 0, 255]);
        var bgBitmap = new SimsBitmap(content.Read(ClassicUi.PopupResource));
        _backgroundTile = OriginalGameplayOverlay.CreateImage(device, bgBitmap.Width, bgBitmap.Height, bgBitmap.Rgba, magenta: true);

        var folders = new HashSet<string>(StringComparer.Ordinal);
        try
        {
            foreach (string entry in Directory.EnumerateFileSystemEntries(content.Root))
            {
                string name = Path.GetFileName(entry);
                string lower = name.ToLowerInvariant();
                if (lower.StartsWith("expansionpack", StringComparison.Ordinal) ||
                    string.Equals(lower, "deluxe", StringComparison.Ordinal))
                {
                    folders.Add(name);
                }
            }
        }
        catch
        {
        }

        var tables = OriginalUIStrings.CreditBlocks(content);
        var textCache = new Dictionary<string, CreditLinePair>(StringComparer.Ordinal);
        CreditLinePair CachedImages(string line)
        {
            if (textCache.TryGetValue(line, out var existing))
            {
                return existing;
            }

            var pair = new CreditLinePair(
                Render(line, creditsFont, BaseTextColor),
                Render(line, creditsFont, HighlightTextColor));
            textCache[line] = pair;
            return pair;
        }

        const int wrapWidth = 768;
        double lineH = creditsFont.LineHeight;
        var builtItems = new List<CreditItem>();
        foreach (ushort id in Blocks(folders))
        {
            if (!tables.TryGetValue(id, out var entries))
            {
                continue;
            }

            foreach (string entry in entries)
            {
                foreach (string rawLine in TokenizeEntry(entry))
                {
                    if (string.IsNullOrWhiteSpace(rawLine))
                    {
                        builtItems.Add(new CreditItem([], lineH));
                    }
                    else
                    {
                        IReadOnlyList<string> wrapped;
                        try
                        {
                            wrapped = creditsFont.WrappedLines(rawLine, wrapWidth);
                        }
                        catch
                        {
                            wrapped = [rawLine];
                        }

                        var sublines = new List<CreditLinePair>();
                        foreach (string wrappedLine in wrapped)
                        {
                            if (!string.IsNullOrWhiteSpace(wrappedLine))
                            {
                                sublines.Add(CachedImages(wrappedLine));
                            }
                        }

                        builtItems.Add(new CreditItem(sublines, lineH));
                    }
                }
            }
        }
        _items = builtItems;

        byte[]? sysData = null;
        try
        {
            sysData = content.Read(ClassicUi.DialogButtonResource);
        }
        catch
        {
            sysData = null;
        }

        if (sysData is not null)
        {
            var sysBitmap = new SimsBitmap(sysData);
            _systemButton = OriginalGameplayOverlay.CreateImage(device, sysBitmap.Width, sysBitmap.Height, sysBitmap.Rgba, magenta: true);
        }
        else
        {
            var fallbackBitmap = new SimsBitmap(content.Read("UIGraphics/Nbhd/NbhdTileBtn.bmp"));
            _systemButton = OriginalGameplayOverlay.CreateImage(device, fallbackBitmap.Width, fallbackBitmap.Height, fallbackBitmap.Rgba, magenta: true);
        }

        string label = strings.OkButton();
        _okLabel = label;
        Layout = Arrange(label, new(ButtonMetrics(ButtonSize.Standard).Fit(buttonFont.TextWidth(label)), _systemButton.Size.Height));
        _okCaptionNormal = Render(label, buttonFont, BaseTextColor);
        _okCaptionHover = Render(label, buttonFont, HighlightTextColor);
    }

    private static (double Left, double Top, double Factor) Transform(CGSize canvas, float uiScale = 1f)
    {
        _ = uiScale;
        double factor = Math.Max(0.001, Math.Min(canvas.Width / 800.0, canvas.Height / 600.0));
        double left = (canvas.Width - 800.0 * factor) / 2.0;
        double top = (canvas.Height - 600.0 * factor) / 2.0;
        return (left, top, factor);
    }

    private static (double Y, float BaseAlpha, float Spotlight)? ItemState(int index, double elapsed)
    {
        double age = elapsed - StartDelay - index * LineInterval;
        if (age < 0.0)
        {
            return null;
        }
        if (age < FadeDuration)
        {
            return (SpawnY, (float)(age / FadeDuration), 0f);
        }

        double scrollAge = age - FadeDuration;
        const double distance = SpawnY - TopY;
        const double scrollDuration = distance / ScrollSpeed;
        if (scrollAge < scrollDuration)
        {
            double y = SpawnY - scrollAge * ScrollSpeed;
            float t = (float)((SpawnY - y) / distance);
            float spotlight = Math.Clamp(t <= 0.5f ? 2f * t : 2f - 2f * t, 0f, 1f);
            return (y, 1f, spotlight);
        }

        double fadeOutAge = scrollAge - scrollDuration;
        if (fadeOutAge >= FadeDuration)
        {
            return null;
        }
        return (TopY, (float)(1.0 - fadeOutAge / FadeDuration), 0f);
    }

    public bool IsFinished
    {
        get
        {
            if (_items.Count == 0)
            {
                return true;
            }
            double elapsed = MonotonicNow() - _opened;
            const double distance = SpawnY - TopY;
            const double totalItemLifetime = FadeDuration + distance / ScrollSpeed + FadeDuration;
            double finishTime = StartDelay + (_items.Count - 1) * LineInterval + totalItemLifetime;
            return elapsed >= finishTime;
        }
    }

    public IReadOnlyList<DrawItem> DrawItems(CGSize canvas, float uiScale = 1f)
    {
        var (left, top, factor) = Transform(canvas, uiScale);
        CGRect Screen(CGRect rect) =>
            new(left + rect.MinX * factor, top + rect.MinY * factor, rect.Width * factor, rect.Height * factor);

        var whole = new Vector4(0f, 0f, 1f, 1f);

        var draws = new List<DrawItem>();
        if (left > 0.0 || top > 0.0)
        {
            draws.Add(new DrawItem(_outerFill, new CGRect(0, 0, canvas.Width, canvas.Height), whole, 1f));
        }

        ClassicUi.DrawTiles(_backgroundTile, Screen(new CGRect(CGPoint.Zero, Layout.Size)), new(12 * factor, 12 * factor), draws.Add);

        var area = Layout["credits"];
        double elapsed = MonotonicNow() - _opened;
        for (int index = 0; index < _items.Count; index++)
        {
            var item = _items[index];
            if (item.Sublines.Count == 0)
            {
                continue;
            }
            if (ItemState(index, elapsed) is not { } state || state.BaseAlpha <= 0.001f)
            {
                continue;
            }

            for (int subIndex = 0; subIndex < item.Sublines.Count; subIndex++)
            {
                var pair = item.Sublines[subIndex];
                double y = state.Y + subIndex * item.LineHeight - 3.0;
                if (y < area.MinY || y + pair.Base.Size.Height > area.MaxY)
                {
                    continue;
                }

                var rect = Screen(new CGRect(
                    area.MidX - pair.Base.Size.Width / 2.0,
                    y,
                    pair.Base.Size.Width,
                    pair.Base.Size.Height));
                if (state.Spotlight >= 0.999f)
                {
                    draws.Add(new DrawItem(pair.White, rect, whole, state.BaseAlpha));
                }
                else
                {
                    draws.Add(new DrawItem(pair.Base, rect, whole, state.BaseAlpha));
                    if (state.Spotlight > 0.001f)
                    {
                        draws.Add(new DrawItem(pair.White, rect, whole, state.Spotlight * state.BaseAlpha));
                    }
                }
            }
        }

        var okRect = Layout["ok"];
        ClassicUi.DrawDialogButton(okRect, ClassicUi.ButtonState(HoveredClose), _systemButton,
            part => draws.Add(new(part.Image, Screen(part.Rect), part.UV)));

        var caption = HoveredClose ? _okCaptionHover : _okCaptionNormal;
        draws.Add(new DrawItem(
            caption,
            Screen(new CGRect(
                okRect.MidX - caption.Size.Width / 2.0,
                okRect.MidY - caption.Size.Height / 2.0,
                caption.Size.Width,
                caption.Size.Height)),
            whole,
            1f));

        return draws;
    }

    public IReadOnlyList<(string Label, CGRect Rect)> Controls(CGSize canvas, float uiScale = 1f)
    {
        var (left, top, factor) = Transform(canvas, uiScale);
        var rect = Layout["ok"];
        return
        [
            (_okLabel, new CGRect(left + rect.MinX * factor, top + rect.MinY * factor, rect.Width * factor, rect.Height * factor))
        ];
    }

    public void Hover(CGPoint point, CGSize canvas, float uiScale = 1f)
    {
        HoveredClose = Contains(Controls(canvas, uiScale)[0].Rect, point);
    }

    public bool Click(CGPoint point, CGSize canvas, float uiScale = 1f) =>
        Contains(Controls(canvas, uiScale)[0].Rect, point);

    private static bool Contains(CGRect rect, CGPoint point) =>
        rect.Width > 0.0 && rect.Height > 0.0 &&
        point.X >= rect.MinX && point.X < rect.MaxX &&
        point.Y >= rect.MinY && point.Y < rect.MaxY;

    private static double MonotonicNow() =>
        Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency;
}
