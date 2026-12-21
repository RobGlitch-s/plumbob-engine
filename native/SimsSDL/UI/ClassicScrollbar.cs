namespace SimsSDL.UI;

internal sealed class ClassicScrollbar
{
    internal const double ScrollbarWidth = 17;
    internal const double ScrollbarButtonHeight = 20;
    internal const double ScrollbarReservedWidth = 20;

    internal const string PickerResource = "UIGraphics/Nbhd/ScrollBar.bmp";
    internal const int PickerWidth = 25, PickerHeight = 30;
    private readonly bool _picker;

    internal static int DragOffset(CGRect bar, double thumbTop, double height, int maximum)
    {
        double travel = bar.Height - 3 * height;
        if (travel <= 0) return 0;
        double fraction = Math.Clamp((thumbTop - bar.Y - height) / travel, 0, 1);
        return (int)Math.Round(fraction * maximum, MidpointRounding.AwayFromZero);
    }

    internal static CGRect ScrollbarThumbRect(CGRect bar, int scroll, int maxScroll, double btnH = ScrollbarButtonHeight)
    {
        double minY = bar.MinY + btnH;
        double maxY = Math.Max(minY, bar.MaxY - btnH * 2);
        double fraction = maxScroll > 0 ? Math.Clamp(scroll, 0, maxScroll) / (double)maxScroll : 0;
        double thumbY = minY + Math.Round(fraction * (maxY - minY), MidpointRounding.AwayFromZero);
        return new CGRect(bar.MinX, thumbY, bar.Width, btnH);
    }

    internal static bool ApplyScrollbarClick(CGPoint point, CGRect bar, ref int scroll, int maxScroll, int pageStep, double btnH = ScrollbarButtonHeight)
    {
        if (maxScroll <= 0 || bar.Width <= 0 || !bar.Contains(point))
            return false;

        if (point.Y < bar.MinY + btnH)
        {
            scroll = Math.Max(0, scroll - 1);
            return true;
        }
        if (point.Y >= bar.MaxY - btnH)
        {
            scroll = Math.Min(maxScroll, scroll + 1);
            return true;
        }

        var thumb = ScrollbarThumbRect(bar, scroll, maxScroll, btnH);
        if (point.Y < thumb.MinY)
            scroll = Math.Max(0, scroll - pageStep);
        else if (point.Y >= thumb.MaxY)
            scroll = Math.Min(maxScroll, scroll + pageStep);
        return true;
    }

    internal const string Resource = "UIGraphics/Shared/Sys/WinScrol.bmp";
    internal static readonly Vector4 Whole = new(0, 0, 1, 1);
    private readonly OriginalGameplayOverlay.Image[] _cells = new OriginalGameplayOverlay.Image[12];
    internal OriginalGameplayOverlay.Image BitmapCell(int index) => _cells[index];
    internal OriginalGameplayOverlay.Image Cell(int index, bool standalone = false) => SimsBitmapFont.SharpTextEnabled
        ? SimsVectorUiKit.ToOverlayImage(_picker ? SimsVectorUiKit.RenderPickerScrollCell(index) :
            SimsVectorUiKit.RenderWindowScrollCell(index, standalone: standalone))
        : BitmapCell(index);

    internal ClassicScrollbar(SimsBitmap sheet, bool picker = false)
    {
        _picker = picker;
        int width = picker ? PickerWidth : (int)ScrollbarWidth;
        int height = picker ? PickerHeight : (int)ScrollbarButtonHeight;
        if (sheet.Width != width * _cells.Length || sheet.Height != height)
            throw new ContentError($"{(picker ? PickerResource : Resource)} needs twelve {width} by {height} frames");
        for (int i = 0; i < _cells.Length; i++)
        {
            var pixels = new byte[width * height * 4];
            for (int y = 0; y < height; y++)
                Buffer.BlockCopy(sheet.Rgba, (y * sheet.Width + i * width) * 4, pixels, y * width * 4, width * 4);
            if (picker) pixels = SpritePixels.PremultipliedSRGB(pixels, removeMagenta: true);
            _cells[i] = new(new UITexture(width, height, pixels), new CGSize(width, height));
        }
    }

    internal void Draw(CGRect bar, int scroll, int maxScroll, CGPoint? pointer, Action<OriginalGameplayOverlay.Image, CGRect> add)
    {
        double h = _picker ? PickerHeight : ScrollbarButtonHeight;
        var up = new CGRect(bar.X, bar.Y, bar.Width, h);
        var down = new CGRect(bar.X, bar.MaxY - h, bar.Width, h);
        var track = new CGRect(bar.X, bar.Y + h, bar.Width, bar.Height - 2 * h);
        add(Cell(scroll > 0 && pointer is { } p && up.Contains(p) ? 1 : 0), up);
        if (track.Height > 0) add(Cell(3), track);
        add(Cell(scroll < maxScroll && pointer is { } q && down.Contains(q) ? 5 : 4), down);
        if (maxScroll > 0 && track.Height >= h)
            add(Cell(2), ScrollbarThumbRect(bar, scroll, maxScroll, h));
    }
}
