namespace SimsSDL.UI;

internal static class LightingPanelIcon
{
    private const int Pixels = 40;
    private const float Art = 11f;
    private static readonly OriginalGameplayOverlay.Image?[] Images = new OriginalGameplayOverlay.Image?[4];

    private const double Size = 10;
    private const double Gap = 3.5;

    public static (CGRect Icon, CGRect Clock) Place(CGRect clock, double rightLimit)
    {
        double shift = Math.Max(0, Math.Min((Size + Gap) / 2, rightLimit - Gap - clock.MaxX));
        var moved = clock.OffsetBy(shift, 0);
        return (new(moved.X - Gap - Size, 88.25, Size, Size), moved);
    }

    public static OriginalGameplayOverlay.Image Image(int index, UIDevice device) =>
        Images[index] ??= OriginalGameplayOverlay.CreateImage(device, Pixels, Pixels, Paint(index), new CGSize(10, 10));

    private static byte[] Paint(int index)
    {
        const int sub = 4;
        var color = ClassicUi.Captions.LcdColor;
        var rgba = new byte[Pixels * Pixels * 4];
        for (int y = 0; y < Pixels; y++)
        for (int x = 0; x < Pixels; x++)
        {
            int hits = 0;
            for (int sy = 0; sy < sub; sy++)
            for (int sx = 0; sx < sub; sx++)
                if (Mask(index, (x + (sx + 0.5f) / sub) * Art / Pixels, (y + (sy + 0.5f) / sub) * Art / Pixels))
                    hits++;
            int i = (y * Pixels + x) * 4;
            rgba[i] = color.Item1;
            rgba[i + 1] = color.Item2;
            rgba[i + 2] = color.Item3;
            rgba[i + 3] = (byte)(hits * 255 / (sub * sub));
        }
        return rgba;
    }

    private static bool Mask(int index, float x, float y)
    {
        const float c = 5.5f;
        float d = Distance(x, y, c, c);
        switch (index)
        {
            case 0:
                return d is > 3.9f and < 5.1f
                    || FanSeasonsPanelIcon.SegmentDistance(x, y, c, c, c, 2.9f) < 0.55f
                    || FanSeasonsPanelIcon.SegmentDistance(x, y, c, c, 7.4f, 6.4f) < 0.55f;
            case 1:
                return d is > 1.5f and < 2.7f || Rays(x, y, c, 8);
            case 2:
                return y is > 8.1f and < 9.3f && x is > 0.6f and < 10.4f
                    || y < 7.4f && (Distance(x, y, c, 7.4f) < 2.7f || Rays(x, y, 7.4f, 4));
            default:
                return d < 4.8f && Distance(x, y, 7.6f, 4.1f) > 4.1f;
        }
    }

    private static bool Rays(float x, float y, float cy, int last)
    {
        const float cx = 5.5f;
        for (int i = 0; i <= last; i++)
        {
            float a = -i * MathF.PI / 4f, ux = MathF.Cos(a), uy = MathF.Sin(a);
            if (FanSeasonsPanelIcon.SegmentDistance(x, y, cx + ux * 3.9f, cy + uy * 3.9f, cx + ux * 4.8f, cy + uy * 4.8f) < 0.6f)
                return true;
        }
        return false;
    }

    private static float Distance(float x, float y, float cx, float cy) =>
        MathF.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy));
}
