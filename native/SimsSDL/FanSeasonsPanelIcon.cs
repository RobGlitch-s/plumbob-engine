using SimsNative.Plugins;
using SimsSDL.Client;
using SimsSDL.UI;

namespace SimsSDL;

internal static class FanSeasonsPanelIcon
{
    public const string WidgetId = "fan-seasons-calendar";
    private const int Pixels = 40;
    private const float Art = 11f;
    private static readonly string[] Names = ["Summer", "Autumn", "Winter", "Spring"];
    private static readonly OriginalGameplayOverlay.Image?[] Images = new OriginalGameplayOverlay.Image?[4];

    public static ClientPluginHost.HudWidget Widget(string packId, int season, UIDevice device)
    {
        season = Math.Clamp(season, 0, 3);
        var image = Images[season] ??= OriginalGameplayOverlay.CreateImage(device, Pixels, Pixels, Paint(season), new CGSize(10, 10));
        return new ClientPluginHost.HudWidget(packId, WidgetId, image, PluginHudAnchor.ControlPanel, new CGRect(149, 88, 10, 10), Names[season], 1f);
    }

    private static byte[] Paint(int season)
    {
        const int sub = 4;
        var rgba = new byte[Pixels * Pixels * 4];
        for (int y = 0; y < Pixels; y++)
            for (int x = 0; x < Pixels; x++)
            {
                int hits = 0;
                for (int sy = 0; sy < sub; sy++)
                    for (int sx = 0; sx < sub; sx++)
                        if (Mask(season, (x + (sx + 0.5f) / sub) * Art / Pixels, (y + (sy + 0.5f) / sub) * Art / Pixels))
                            hits++;
                int i = (y * Pixels + x) * 4;
                rgba[i] = 41;
                rgba[i + 1] = 230;
                rgba[i + 2] = 94;
                rgba[i + 3] = (byte)(hits * 255 / (sub * sub));
            }
        return rgba;
    }

    internal static float SegmentDistance(float px, float py, float ax, float ay, float bx, float by)
    {
        float vx = bx - ax, vy = by - ay, wx = px - ax, wy = py - ay;
        float t = Math.Clamp((wx * vx + wy * vy) / (vx * vx + vy * vy), 0f, 1f);
        float dx = wx - vx * t, dy = wy - vy * t;
        return MathF.Sqrt(dx * dx + dy * dy);
    }

    private static bool Mask(int season, float x, float y)
    {
        const float cx = 5.5f, cy = 5.5f;
        float dx = x - cx, dy = y - cy;
        float d = MathF.Sqrt(dx * dx + dy * dy);
        switch (season)
        {
            case 0:
                if (d < 2.7f) return true;
                for (int i = 0; i < 8; i++)
                {
                    float a = i * 0.785398f, ux = MathF.Cos(a), uy = MathF.Sin(a);
                    float length = (i & 1) != 0 ? 4.7f : 5.4f;
                    if (SegmentDistance(x, y, cx + ux * 3.8f, cy + uy * 3.8f, cx + ux * length, cy + uy * length) < 0.6f) return true;
                }
                return false;
            case 1:
            {
                const float ax = 2.6f, ay = 8.4f, bx = 9.4f, by = 1.6f;
                if (SegmentDistance(x, y, ax, ay, 1f, 10.2f) < 0.6f) return true;
                float mx = (ax + bx) * 0.5f, my = (ay + by) * 0.5f, lx = bx - ax, ly = by - ay;
                float length = MathF.Sqrt(lx * lx + ly * ly);
                float ux = lx / length, uy = ly / length, nx = -uy, ny = ux;
                float h = length * 0.5f, w = 3f;
                float r0 = (h * h - w * w) / (2f * w), r = r0 + w;
                float px = x - mx, py = y - my;
                float along = px * ux + py * uy, across = px * nx + py * ny;
                float d1 = MathF.Sqrt(along * along + (across - r0) * (across - r0));
                float d2 = MathF.Sqrt(along * along + (across + r0) * (across + r0));
                if (!(d1 < r && d2 < r)) return false;
                return !(MathF.Abs(across) < 0.4f && along > -h + 1f && along < h - 1.6f);
            }
            case 2:
                for (int i = 0; i < 6; i++)
                {
                    float a = -1.570796f + i * 1.047198f, ux = MathF.Cos(a), uy = MathF.Sin(a);
                    if (SegmentDistance(x, y, cx, cy, cx + ux * 5.1f, cy + uy * 5.1f) < 0.55f) return true;
                    float bx0 = cx + ux * 3f, by0 = cy + uy * 3f;
                    for (int sign = -1; sign <= 1; sign += 2)
                    {
                        float b = a + sign * 0.85f;
                        if (SegmentDistance(x, y, bx0, by0, bx0 + MathF.Cos(b) * 1.7f, by0 + MathF.Sin(b) * 1.7f) < 0.5f) return true;
                    }
                }
                return false;
            default:
            {
                if (d < 1f) return false;
                float angle = MathF.Atan2(dy, dx);
                for (int i = 0; i < 5; i++)
                {
                    float m = -1.570796f + (i + 0.5f) * 1.256637f;
                    float dd = MathF.Abs(((angle - m + 3.141593f + 6.283185f) % 6.283185f) - 3.141593f);
                    if (dd * d < 0.45f && d > 1.5f) return false;
                }
                for (int i = 0; i < 5; i++)
                {
                    float a = -1.570796f + i * 1.256637f;
                    float px = cx + MathF.Cos(a) * 3.1f, py = cy + MathF.Sin(a) * 3.1f;
                    if (MathF.Sqrt((x - px) * (x - px) + (y - py) * (y - py)) < 1.95f) return true;
                }
                return false;
            }
        }
    }
}
