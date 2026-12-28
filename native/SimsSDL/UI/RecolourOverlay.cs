using SimsSimulation;
using Image = SimsSDL.UI.OriginalGameplayOverlay.Image;
using Part = SimsSDL.UI.OriginalGameplayOverlay.Part;

namespace SimsSDL.UI;

internal sealed class RecolourOverlay(UIDevice device, SimsBitmapFont font)
{
    internal static readonly (string Name, int Rgb)[] Colours = FinishPalette.Colours;
    internal const string Glyph = "CPanel.recolour";
    internal const int Extension = 30;
    private const int Rows = FinishPalette.Rows, Columns = FinishPalette.Columns;
    private readonly ClassicUi _ui = new(device, font);
    private readonly Image _brush = Button();
    private readonly Image _eraser = SimsVectorUiKit.ToOverlayImage(SvgIconRenderer.RenderStateStrip(
        "CPanel.eraser", SvgIconRenderer.IconTheme.OptionsButton, 22, 22, fitInset1x: 3));
    private readonly Lazy<Image> _grid = new(SimsVectorUiKit.FinishGrid);
    private readonly Image _selection = SimsVectorUiKit.FinishOutline(true);
    private readonly Image _hover = SimsVectorUiKit.FinishOutline(false);
    public bool Active { get; set; }
    public int Selected { get; set; } = FinishPalette.Named("Teal");
    public int? Pressed { get; set; }
    public int Colour => Colours[Selected].Rgb;

    internal static Image Button() => SimsVectorUiKit.ToOverlayImage(SvgIconRenderer.RenderStateStrip(
        Glyph, SvgIconRenderer.IconTheme.OptionsButton, 24, 24, fitInset1x: 4.5f));

    internal static CGRect Brush(CGSize canvas) =>
        CatalogSearchOverlay.Dropper(canvas).OffsetBy(-3 * Extension, 0);

    internal static CGRect Tray(CGSize canvas) =>
        new(OriginalUIScalingLayout.PanelBackLayout.PanelOriginX, canvas.Height - 100,
            canvas.Width - OriginalUIScalingLayout.PanelBackLayout.PanelOriginX, 100);

    internal static CGRect Grid(CGSize canvas)
    {
        var tray = Tray(canvas);
        double x = tray.X + Math.Clamp(Math.Floor(tray.Width * .24), 114, 166);
        return new(x, tray.Y + 6, tray.MaxX - x - 12, 88);
    }

    private static CGRect Details(CGSize canvas)
    {
        var tray = Tray(canvas);
        return new(tray.X + 12, tray.Y + 6, Grid(canvas).X - tray.X - 24, 88);
    }

    internal static CGRect Swatch(CGSize canvas, int index)
    {
        if (index == Colours.Length - 1)
        {
            var area = Details(canvas);
            return new(area.X, area.MaxY - 24, area.Width, 24);
        }
        var grid = Grid(canvas);
        return new(grid.X + index % Columns * grid.Width / Columns, grid.Y + index / Columns * grid.Height / Rows,
            grid.Width / Columns, grid.Height / Rows);
    }

    internal static int? SwatchAt(CGPoint point, CGSize canvas)
    {
        var grid = Grid(canvas);
        if (!grid.Contains(point)) return Swatch(canvas, Colours.Length - 1).Contains(point) ? Colours.Length - 1 : null;
        int col = (int)((point.X - grid.X) * Columns / grid.Width);
        int row = (int)((point.Y - grid.Y) * Rows / grid.Height);
        return row * Columns + col;
    }

    public int? ControlAt(CGPoint point, CGSize canvas) =>
        Brush(canvas).Contains(point) ? -1 : Active ? SwatchAt(point, canvas) : null;

    public IEnumerable<(string Label, CGRect Rect)> Controls(CGSize canvas)
    {
        yield return ("Recolour", Brush(canvas));
        if (Active)
            for (int i = 0; i < Colours.Length; i++) yield return (Colours[i].Name, Swatch(canvas, i));
    }

    public void Draw(List<Part> parts, CGSize canvas, CGPoint? pointer)
    {
        int? over = pointer is { } point ? ControlAt(point, canvas) : null;
        parts.Add(ClassicUi.Icon(_brush, Brush(canvas), over == -1, Active || Pressed == -1 && over == -1));
        if (!Active) return;
        var grid = Grid(canvas);
        var area = Details(canvas);
        int reset = Colours.Length - 1;
        parts.Add(new(_grid.Value, grid));
        if (Selected != reset) parts.Add(new(_selection, Swatch(canvas, Selected).InsetBy(-1, -1)));
        if (over is >= 0 and int hot && hot != reset && hot != Selected)
            parts.Add(new(Pressed == hot ? _selection : _hover, Swatch(canvas, hot).InsetBy(-1, -1)));

        int shown = over is >= 0 and int index ? index : Selected;
        var well = new CGRect(area.X, area.Y, area.Width, 40);
        parts.Add(new(SimsVectorUiKit.CreationWells.ColourWell((int)well.Width, (int)well.Height,
            shown == reset ? null : Colours[shown].Rgb), well));
        if (shown == reset)
            parts.Add(ClassicUi.Icon(_eraser, new(well.MidX - 11, well.MidY - 11, 22, 22), false, true));
        var name = _ui.Label(Colours[shown].Name, new(area.X, area.Y + 41, area.Width, 18), (255, 255, 255));
        parts.Add(ClassicUi.Centered(name.Image, new(area.X, area.Y + 41, area.Width, 18)));
        var restore = Swatch(canvas, reset);
        var caption = _ui.Label("Restore", restore, Selected == reset ? SimsVectorUiKit.TextSelected
            : over == reset ? (byte.MaxValue, byte.MaxValue, byte.MaxValue) : SimsVectorUiKit.TextNormal);
        double start = Math.Round(restore.MidX - (caption.Rect.Width + 25) / 2);
        parts.Add(ClassicUi.Icon(_eraser, new(start, restore.Y + 1, 22, 22), over == reset, Selected == reset || Pressed == reset));
        parts.Add(new(caption.Image, caption.Rect with { X = start + 25 }));
    }
}

public static partial class SimsVectorUiKit
{
    internal static Image FinishGrid()
    {
        const int scale = 4, cell = 18, h = 11;
        const int w = cell * FinishPalette.Columns, height = h * FinishPalette.Rows;
        var rgba = new byte[w * height * scale * scale * 4];
        for (int y = 0; y < height * scale; y++)
        for (int x = 0; x < w * scale; x++)
        {
            int index = y / (h * scale) * FinishPalette.Columns + x / (cell * scale);
            int rgb = FinishPalette.Colours[index].Rgb;
            var colour = new Vector3(rgb >> 16, rgb >> 8 & 255, rgb & 255);
            float u = (x + .5f) / scale % cell, v = (y + .5f) / scale % h;
            float edge = SdRoundedBox4(u, v, cell / 2f, h / 2f, cell / 2f - .55f, h / 2f - .5f, 1, 1, 1, 1);
            float bevel = 1 - SmoothStep(.45f, 1.4f, Math.Min(v, h - v));
            colour = Vector3.Lerp(colour, v < h / 2f ? new Vector3(255) : Vector3.Zero, bevel * .22f);
            int i = (y * w * scale + x) * 4;
            rgba[i] = Byte(colour.X);
            rgba[i + 1] = Byte(colour.Y);
            rgba[i + 2] = Byte(colour.Z);
            rgba[i + 3] = Byte(255 * Math.Clamp(.5f - edge * scale, 0, 1));
        }
        return ToOverlayImage(new VectorBannerRenderer.RasterImage(w * scale, height * scale, rgba, new(w, height)));
    }

    internal static Image FinishOutline(bool selected, bool catalog = false)
    {
        const int scale = 4;
        int width = (catalog ? 30 : 20) * scale, height = (catalog ? 24 : 13) * scale;
        float halfW = width / (2f * scale), halfH = height / (2f * scale), radius = catalog ? 7 : 2;
        var rgba = new byte[width * height * 4];
        for (int y = 0; y < height; y++)
        for (int x = 0; x < width; x++)
        {
            float d = -SdRoundedBox4((x + .5f) / scale, (y + .5f) / scale, halfW, halfH, halfW, halfH, radius, radius, radius, radius);
            if (d < 0 || d > (catalog ? 2 : 2.75f)) continue;
            bool rim = d >= .5f && d < 2;
            int i = (y * width + x) * 4;
            rgba[i] = (byte)(rim && !selected ? 255 : 0);
            rgba[i + 1] = (byte)(rim ? 255 : 0);
            rgba[i + 2] = (byte)(rim ? 255 : 48);
            rgba[i + 3] = 255;
        }
        return ToOverlayImage(new VectorBannerRenderer.RasterImage(width, height, rgba, new(width / scale, height / scale)));
    }
}
