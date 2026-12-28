namespace SimsSDL.UI;

internal sealed class EyedropperOverlay
{
    private const string Glyph = "CPanel.eyedropper";
    private readonly OriginalGameplayOverlay.Image _button = Button();
    private (string Text, OriginalGameplayOverlay.Image Image)? _label;
    private (string Text, CGPoint Point)? _tip;

    public bool Active { get; set; }
    public bool Hovered { get; set; }

    public const int ButtonSize = 24;

    internal static OriginalGameplayOverlay.Image Button() => SimsVectorUiKit.ToOverlayImage(
        SvgIconRenderer.RenderStateStrip(Glyph, SvgIconRenderer.IconTheme.OptionsButton, ButtonSize, ButtonSize, fitInset1x: 4.5f));

    public void ShowTip(string text, CGPoint point) => _tip = (text, point);
    public void ClearTip() => _tip = null;

    public OriginalGameplayOverlay.Part Control(CGRect bounds) =>
        ClassicUi.Icon(_button, bounds, Hovered, Active);

    public OriginalGameplayOverlay.Part? Tooltip(CGSize canvas, UIDevice device, SimsBitmapFont font)
    {
        if (!Active || _tip is not { } tip) return null;
        if (_label is not { } cached || cached.Text != tip.Text)
        {
            string label = string.Join("\n", font.WrappedLines(tip.Text, 300));
            _label = (tip.Text, OriginalGameplayOverlay.CreateImage(device, PlacementTooltip.RasterizeHiDpi(label, font)));
        }
        var image = _label.Value.Image;
        double x = tip.Point.X + 26;
        if (x + image.Size.Width > canvas.Width) x = tip.Point.X - 8 - image.Size.Width;
        var anchor = new CGPoint(x, Math.Max(image.Size.Height, tip.Point.Y + 4));
        return new(image, PlacementTooltip.Rect(image.Size, anchor, canvas));
    }

    public static OriginalCursors.CursorSprite Cursor(string glyph = Glyph, int tip = 0x00ffff)
    {
        const int size = 32;
        var source = SvgIconRenderer.RenderSingle(glyph, 48, 48, scale: 1);
        var pixels = new byte[size * size * 4];
        int Alpha(int x, int y) => source.Rgba[((y + 8) * 48 + x + 8) * 4 + 3];
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            int alpha = Alpha(x, y);
            int outline = alpha;
            for (int j = -1; j <= 1; j++)
            for (int i = -1; i <= 1; i++)
                outline = Math.Max(outline, Alpha(x + i, y + j));
            int offset = (y * size + x) * 4;
            int colour = y >= (glyph == Glyph ? 24 : 21) ? tip : 0xffffff;
            pixels[offset] = (byte)(alpha * (colour >> 16) / 255);
            pixels[offset + 1] = (byte)(alpha * (colour >> 8 & 255) / 255);
            pixels[offset + 2] = (byte)Math.Max(alpha * (colour & 255) / 255, 54);
            pixels[offset + 3] = (byte)outline;
        }
        return new(size, size, 3, 29, pixels);
    }
}
