using SimsNative.Plugins;
using Image = SimsSDL.UI.OriginalGameplayOverlay.Image;
using Part = SimsSDL.UI.OriginalGameplayOverlay.Part;

namespace SimsSDL.UI;

internal sealed class ClassicUi(UIDevice device, SimsBitmapFont font)
{
    public const string DialogButtonResource = "UIGraphics/Shared/Sys/WinBtn.bmp";
    public const string PopupResource = "UIGraphics/CPanel/Backgrounds/PopupInfoTiles.bmp";
    public const string DialogFrameResource = "UIGraphics/Shared/Dlg/GenDlg.bmp";

    internal sealed class Captions(GameContent content, UIDevice device, SimsBitmapFont fallback)
    {
        private readonly Dictionary<int, SimsBitmapFont> _fonts = new();
        private readonly LruCache<(int, string, double, (byte, byte, byte), bool, bool), Image> _cache = new(96);

        private SimsBitmapFont Font(int size)
        {
            if (_fonts.TryGetValue(size, out var font)) return font;
            try { font = new(content.Read($"UIGraphics/Fonts/variablesans_{size:00}.ffn")); }
            catch (ContentError) { font = size > 10 ? Font(size - 2) : fallback; }
            return _fonts[size] = font;
        }

        internal Part Draw(string text, CGRect bounds, SimsNative.Plugins.PluginLabelStyle style, (byte, byte, byte) color)
        {
            bool compact = style.Tone is "lcd" or "bright";
            if (style.Tone == "lcd") color = LcdColor;
            if (style.Tone == "bright") color = (255, 255, 255);
            var key = (style.Size, text, bounds.Width, color, SimsBitmapFont.SharpTextEnabled, compact);
            if (!_cache.TryGetValue(key, out var image))
            {
                var font = Font(style.Size);
                var line = FitLine(font, text, bounds.Width);
                if (line.Length == 0) line = " ";
                _cache[key] = image = compact ? OriginalGameplayOverlay.Text(line, font, device, color)
                    : OriginalGameplayOverlay.CreateImage(device, font.RasterizeHiDpi(line, color));
            }
            return Position(image, bounds, style);
        }

        internal static readonly (byte, byte, byte) LcdColor = (0x29, 0xe6, 0x5e);

        internal static Part Position(Image image, CGRect bounds, PluginLabelStyle style)
        {
            double x = style.Align switch
            {
                "center" => bounds.MidX - image.Size.Width / 2, "right" => bounds.MaxX - image.Size.Width, _ => bounds.X
            };
            double y = style.Vertical switch
            {
                "top" => bounds.Y, "bottom" => bounds.MaxY - image.Size.Height, _ => bounds.MidY - image.Size.Height / 2
            };
            return new(image, new CGRect(x, y, image.Size.Width, image.Size.Height));
        }
    }

    private readonly LruCache<(string, (byte, byte, byte), bool), Image> _labels = new(96);

    public static string Append(string current, string input, int limit)
    {
        var result = new StringBuilder(current);
        foreach (var rune in input.EnumerateRunes())
        {
            if (result.Length + rune.Utf16SequenceLength > limit) break;
            if (!Rune.IsControl(rune)) result.Append(rune);
        }
        return result.ToString();
    }

    internal static CGRect SearchClear(CGRect field) => new(field.MaxX - 19, field.Y, 19, field.Height);

    internal static CGRect SearchText(CGRect field) => new(field.X + 22, field.Y, field.Width - 41, field.Height);

    internal void DrawSearch(List<Part> parts, CGRect field, string value, string placeholder, SingleLineEditor? editor, CGPoint? pointer, bool showClear = false)
    {
        parts.Add(new(SimsVectorUiKit.CreationWells.SearchField((int)field.Width, (int)field.Height), field));
        var lens = SimsVectorUiKit.ToOverlayImage(SvgIconRenderer.RenderStateStrip(
            "CPanel.search", SvgIconRenderer.IconTheme.CloseBox, 11, 11));
        bool hover = pointer is { } p && field.Contains(p);
        parts.Add(Icon(lens, new(field.X + 7, Math.Floor(field.MidY - 5), 11, 11), hover, editor != null));
        if (editor is null)
        {
            var text = SearchText(field);
            parts.Add(InputText(showClear ? text : text with { Width = field.Width - 30 }, value, placeholder, false));
            if (!showClear) return;
        }
        else editor.Draw(SearchText(field), parts.Add);
        var clear = SearchClear(field);
        var close = SimsVectorUiKit.ToOverlayImage(SimsVectorUiKit.RenderWindowSmallBoxStrip(true));
        parts.Add(Icon(close, new(clear.X + 3, Math.Floor(clear.MidY - 4), 9, 8), pointer is { } pt && clear.Contains(pt)));
    }

    internal static Vector4 FrameUV(int index, int columns = 4, int row = 0, int rows = 1) =>
        new((float)index / columns, (float)row / rows, 1f / columns, 1f / rows);

    public static Part Frame(Image strip, CGRect bounds, int index, int count = 4) =>
        new(strip, bounds, FrameUV(index, count));

    internal static Part Icon(Image strip, CGRect bounds, bool hovered, bool selected = false, bool disabled = false) =>
        Frame(strip, bounds, ButtonState(hovered, selected, disabled));

    public static Image[] ScrollArrows(Func<string, Image> bitmap) => SimsBitmapFont.SharpTextEnabled
        ? [SimsVectorUiKit.ToOverlayImage(SimsVectorUiKit.RenderScrollArrowStrip(false)),
           SimsVectorUiKit.ToOverlayImage(SimsVectorUiKit.RenderScrollArrowStrip(true))]
        : [bitmap("Buttons/ScrollLeft.bmp"), bitmap("Buttons/ScrollRight.bmp")];

    public static (Part Icon, Part Count) InventoryTile(CGRect tile, Image sheet, int columns, int rows, Image count, bool hover = false)
    {
        double w = sheet.Size.Width / columns, h = sheet.Size.Height / rows;
        var iconRect = new CGRect(tile.X + Math.Floor((tile.Width - w) / 2), tile.Y, w, h);
        var countRect = new CGRect(tile.X + Math.Floor((tile.Width - count.Size.Width) / 2), tile.Y + h + 3,
            count.Size.Width, count.Size.Height);
        return (new(sheet, iconRect, new Vector4(hover && columns == 2 ? .5f : 0, 0, 1f / columns, 1f / rows)), new(count, countRect));
    }

    public static int PortraitState(bool selected, bool hovered, bool disabled = false) =>
        ButtonState(hovered, selected, disabled);

    public Part FamilyName(string name, CGRect area, (byte, byte, byte) color) =>
        Label(name, new(area.X + 22, area.Y, area.Width - 44, font.LineHeight), color);

    public static Image FamilyRowStrip(Image bitmap, int width) => SimsBitmapFont.SharpTextEnabled
        ? SimsVectorUiKit.ToOverlayImage(SimsVectorUiKit.RenderListRowStrip(width, SimsNative.Plugins.PlumbobUI.FamilyRowHeight))
        : bitmap;

    public static Image PortraitStrip(Image bitmap) => SimsBitmapFont.SharpTextEnabled
        ? SimsVectorUiKit.ToOverlayImage(SimsVectorUiKit.RenderPeopleTemplateStrip()) : bitmap;

    public static Part PortraitFace(Image face, CGRect bounds, int columns, int rows)
    {
        double w = face.Size.Width / columns, h = face.Size.Height / rows;
        if (w == h && w >= SimsNative.Plugins.PlumbobUI.PortraitSize)
        {
            const float size = SimsNative.Plugins.PlumbobUI.PortraitSize;
            const float x = SimsVectorUiKit.FaceLeft, y = SimsVectorUiKit.FaceTop;
            const float width = SimsVectorUiKit.FaceWidth, height = SimsVectorUiKit.FaceHeight;
            return new(face, new(bounds.X + x, bounds.Y + y, width, height),
                new(x / size / columns, y / size / rows, width / size / columns, height / size / rows));
        }

        double fit = Math.Min(1, Math.Min(SimsVectorUiKit.FaceWidth / w, SimsVectorUiKit.FaceHeight / h));
        double fw = Math.Round(w * fit), fh = Math.Round(h * fit);
        return new(face, new(bounds.X + Math.Floor((bounds.Width - fw) / 2), bounds.Y + Math.Floor((bounds.Height - fh) / 2), fw, fh),
            new(0, 0, 1f / columns, 1f / rows));
    }

    public static Part Panel(CGRect bounds)
    {
        var frame = SimsVectorUiKit.RenderPanelFrame((int)bounds.Width, (int)bounds.Height, SimsVectorUiKit.CurrentScale());
        return new(SimsVectorUiKit.ToOverlayImage(frame), bounds.InsetBy(
            (bounds.Width - frame.LogicalSize.Width) / 2, (bounds.Height - frame.LogicalSize.Height) / 2));
    }

    public static Image Well(int width, int height, float radius = 6f) => SimsVectorUiKit.ToOverlayImage(
        SimsVectorUiKit.RenderRecessedWell(Math.Max(16, width), Math.Max(16, height), radius, SimsVectorUiKit.CurrentScale()));

    public static Image Sheet(UITexture texture) => new(texture, new CGSize(texture.Width, texture.Height));

    public static void DrawTiles(Image sheet, CGRect rect, CGSize edge, Action<Part> add, double bottom = double.PositiveInfinity)
    {
        double w = Math.Min(edge.Width, Math.Floor(rect.Width / 3));
        double h = Math.Min(edge.Height, Math.Floor(rect.Height / 3));
        ReadOnlySpan<double> xs = [rect.MinX, rect.MinX + w, rect.MaxX - w, rect.MaxX];
        ReadOnlySpan<double> ys = [rect.MinY, rect.MinY + h, rect.MaxY - h, rect.MaxY];
        for (int row = 0; row < 3 && ys[row] < bottom; row++)
        {
            double full = ys[row + 1] - ys[row];
            if (full <= 0) continue;
            double visible = Math.Min(ys[row + 1], bottom) - ys[row];
            for (int col = 0; col < 3; col++)
            {
                double width = xs[col + 1] - xs[col];
                if (width <= 0) continue;
                add(new(sheet, new(xs[col], ys[row], width, visible),
                    new(col / 3f, row / 3f, 1f / 3f, (float)(visible / full) / 3f)));
            }
        }
    }

    public static void DrawPopupFrame(Image tiles, CGRect bounds, Action<Part> add,
        double bottom = double.PositiveInfinity, double? edge = null)
    {
        if (bounds.Y >= bottom || bounds.Height <= 0 || bounds.Width <= 0) return;
        if (!SimsBitmapFont.SharpTextEnabled)
        {
            DrawTiles(tiles, bounds, new(edge ?? tiles.Size.Width / 3, edge ?? tiles.Size.Height / 3), add, bottom);
            return;
        }
        int width = Math.Max(32, (int)Math.Round(bounds.Width));
        int height = Math.Max(32, (int)Math.Round(bounds.Height));
        var frame = SimsVectorUiKit.ToOverlayImage(SimsVectorUiKit.RenderPopupInfoFrame(width, height));
        double visible = Math.Min(bounds.MaxY, bottom) - bounds.Y;
        add(new(frame, new(bounds.X, bounds.Y, bounds.Width, visible), new(0, 0, 1, (float)(visible / bounds.Height))));
    }

    public static void DrawSlider(Image strip, CGRect track, double segment, double? fraction, Action<Part> add,
        MidpointRounding rounding = MidpointRounding.ToEven)
    {
        void Draw(int frame, double x, double width) =>
            add(Frame(strip, new CGRect(x, track.Y, width, track.Height), frame));
        Draw(0, track.X, segment);
        Draw(1, track.X + segment, track.Width - 2 * segment);
        Draw(2, track.MaxX - segment, segment);
        if (fraction.HasValue)
            Draw(3, track.X + Math.Round((track.Width - segment) * fraction.Value, rounding), segment);
    }

    public static CGSize DialogButtonSize(double textWidth, double sheetHeight, int inset = 10) =>
        new(PlumbobUI.ButtonMetrics(ButtonSize.Standard).Fit(textWidth, inset), sheetHeight);

    public static int ButtonCap(Image strip) => Math.Max(1, (strip.Texture.Width / 4 - 1) / 2);

    public static int ButtonState(bool hovered, bool pressed = false, bool disabled = false) =>
        disabled ? 3 : pressed ? 1 : hovered ? 2 : 0;

    public static Part Centered(Image label, CGRect bounds, double shift = 0) =>
        new(label, new(Math.Floor(bounds.MidX - label.Size.Width / 2) + shift,
            Math.Floor(bounds.MidY - label.Size.Height / 2) + shift, label.Size.Width, label.Size.Height));

    public static void DrawDialogButton(CGRect bounds, int state, Image? bitmap, Action<Part> add)
    {
        if (SimsBitmapFont.SharpTextEnabled || bitmap is null)
        {
            int w = Math.Max(24, (int)Math.Round(bounds.Width));
            int h = Math.Max(bitmap is null ? 18 : 20, (int)Math.Round(bounds.Height));
            int scale = bitmap is null ? SimsVectorUiKit.CurrentScale() : 4;
            add(Frame(SimsVectorUiKit.ToOverlayImage(SimsVectorUiKit.RenderSlantedButtonStrip(w, h, scale: scale)), bounds, state));
            return;
        }

        var strip = bitmap.Value;
        float width = strip.Texture.Width;
        int capPixels = ButtonCap(strip);
        float cap = capPixels / width;
        float start = state * .25f;
        double side = Math.Min(capPixels, Math.Floor(bounds.Width / 2));
        double middle = bounds.Width - 2 * side;
        add(new(strip, new(bounds.X, bounds.Y, side, bounds.Height), new(start, 0, cap, 1)));
        if (middle > 0)
            add(new(strip, new(bounds.X + side, bounds.Y, middle, bounds.Height), new(start + cap, 0, .25f - 2 * cap, 1)));
        add(new(strip, new(bounds.MaxX - side, bounds.Y, side, bounds.Height), new(start + .25f - cap, 0, cap, 1)));
    }

    internal static Part Toggle(Image strip, CGRect bounds, bool value, bool hovered, bool disabled = false) =>
        Frame(strip, bounds, (value ? 1 : 0) + (disabled ? 4 : hovered ? 2 : 0), 6);

    public static Part CheckBox(CGRect bounds, bool value, bool hovered)
    {
        var strip = SimsVectorUiKit.ToOverlayImage(SimsVectorUiKit.RenderCheckboxStrip(16, SimsVectorUiKit.CurrentScale()));
        return Toggle(strip, new CGRect(bounds.X, Math.Floor(bounds.MidY - 8), 16, 16), value, hovered);
    }

    internal static string FitLine(SimsBitmapFont font, string text, double width, bool tail = false, bool more = false)
    {
        string line = text.Replace('\r', ' ').Replace('\n', ' ');
        if (!more && line.Length <= 512 && font.TextWidth(line) <= width) return line;
        string suffix = tail ? "" : "...";
        if (font.TextWidth(suffix) > width) return "";
        int[] starts = StringInfo.ParseCombiningCharacters(line);
        string Fit(int n) => n == 0 ? suffix : tail ? line[starts[^n]..]
            : (n == starts.Length ? line : line[..starts[n]]) + suffix;
        int lo = 0, hi = Math.Min(512, starts.Length) + 1;
        while (hi > lo + 1)
        {
            int middle = (lo + hi) / 2;
            string candidate = Fit(middle);
            if (candidate.Length <= 512 && font.TextWidth(candidate) <= width) lo = middle;
            else hi = middle;
        }
        return Fit(lo);
    }

    public Part Label(string text, CGRect bounds, (byte, byte, byte) color, bool right = false, bool tail = false)
    {
        string line = FitLine(font, text, bounds.Width, tail);
        var key = (line, color, SimsBitmapFont.SharpTextEnabled);
        if (!_labels.TryGetValue(key, out var image))
            _labels[key] = image = OriginalGameplayOverlay.Text(line.Length == 0 ? " " : line, font, device, color);
        return new(image, new CGRect(Math.Round(right ? bounds.MaxX - image.Size.Width : bounds.X),
            Math.Round(bounds.MidY - image.Size.Height / 2), image.Size.Width, image.Size.Height));
    }

    public Part InputText(CGRect bounds, string value, string placeholder, bool focused)
    {
        var color = focused ? SimsVectorUiKit.TextHover : value.Length == 0 ? SimsVectorUiKit.TextNormal : SimsVectorUiKit.TextTitle;
        return Label(focused ? value + "|" : value.Length == 0 ? placeholder : value, bounds, color, tail: focused);
    }
}
