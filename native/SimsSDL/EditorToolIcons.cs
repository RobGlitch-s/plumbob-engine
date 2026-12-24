using SimsSDL.UI;

namespace SimsSDL;

// Ícones desenhados no código: hora de visualização.
internal static class EditorToolIcons
{
    private const int Pixels = 52;
    private const float Art = 13f;
    private const int Sub = 4;

    private static readonly OriginalGameplayOverlay.Image?[] TimeImages = new OriginalGameplayOverlay.Image?[4];

    private static readonly (byte R, byte G, byte B) Green = (41, 230, 94);
    private static readonly (byte R, byte G, byte B) Gold = (255, 214, 64);
    private static readonly (byte R, byte G, byte B) Frame = (16, 36, 72);
    private static readonly (byte R, byte G, byte B) FrameActive = (40, 92, 150);

    public static OriginalGameplayOverlay.Image TimePreview(UIDevice device, int index)
    {
        index = Math.Clamp(index, 0, 3);
        Func<float, float, bool> mask = index switch
        {
            1 => SunMask,
            2 => SunsetMask,
            3 => MoonMask,
            _ => ClockMask,
        };
        return TimeImages[index] ??= OriginalGameplayOverlay.CreateImage(
            device, Pixels, Pixels, Paint(mask, index == 0 ? Green : Gold, index != 0), new CGSize(26, 26));
    }

    private static byte[] Paint(Func<float, float, bool> glyph, (byte R, byte G, byte B) color, bool active)
    {
        var rgba = new byte[Pixels * Pixels * 4];
        var frame = active ? FrameActive : Frame;
        for (int y = 0; y < Pixels; y++)
        {
            for (int x = 0; x < Pixels; x++)
            {
                int glyphHits = 0;
                int frameHits = 0;
                for (int sy = 0; sy < Sub; sy++)
                {
                    for (int sx = 0; sx < Sub; sx++)
                    {
                        float ax = (x + (sx + 0.5f) / Sub) * Art / Pixels;
                        float ay = (y + (sy + 0.5f) / Sub) * Art / Pixels;
                        if (RoundedSquare(ax, ay))
                        {
                            frameHits++;
                            if (glyph(ax, ay))
                                glyphHits++;
                        }
                    }
                }

                int i = (y * Pixels + x) * 4;
                float g = glyphHits / (float)(Sub * Sub);
                rgba[i] = (byte)(frame.R + (color.R - frame.R) * g);
                rgba[i + 1] = (byte)(frame.G + (color.G - frame.G) * g);
                rgba[i + 2] = (byte)(frame.B + (color.B - frame.B) * g);
                rgba[i + 3] = (byte)(frameHits * 235 / (Sub * Sub));
            }
        }

        return rgba;
    }

    private static bool RoundedSquare(float x, float y)
    {
        const float min = 0.3f, max = Art - 0.3f, radius = 2.4f;
        if (x < min || y < min || x > max || y > max)
            return false;
        float cx = Math.Clamp(x, min + radius, max - radius);
        float cy = Math.Clamp(y, min + radius, max - radius);
        float dx = x - cx, dy = y - cy;
        return dx * dx + dy * dy <= radius * radius;
    }

    private static float SegmentDistance(float px, float py, float ax, float ay, float bx, float by)
    {
        float vx = bx - ax, vy = by - ay, wx = px - ax, wy = py - ay;
        float t = Math.Clamp((wx * vx + wy * vy) / (vx * vx + vy * vy), 0f, 1f);
        float dx = wx - vx * t, dy = wy - vy * t;
        return MathF.Sqrt(dx * dx + dy * dy);
    }

    private static float Distance(float x, float y, float cx, float cy)
    {
        float dx = x - cx, dy = y - cy;
        return MathF.Sqrt(dx * dx + dy * dy);
    }

    private static bool SunMask(float x, float y)
    {
        const float cx = 6.5f, cy = 6.5f;
        float d = Distance(x, y, cx, cy);
        if (d < 2.4f) return true;
        for (int i = 0; i < 8; i++)
        {
            float a = i * 0.785398f, ux = MathF.Cos(a), uy = MathF.Sin(a);
            if (SegmentDistance(x, y, cx + ux * 3.4f, cy + uy * 3.4f, cx + ux * 4.9f, cy + uy * 4.9f) < 0.55f) return true;
        }
        return false;
    }

    private static bool SunsetMask(float x, float y)
    {
        const float cx = 6.5f, cy = 8.2f;
        if (SegmentDistance(x, y, 2.0f, 9.4f, 11.0f, 9.4f) < 0.5f) return true;
        if (y > 8.6f) return false;
        float d = Distance(x, y, cx, cy);
        if (d < 2.6f) return true;
        for (int i = 0; i < 5; i++)
        {
            float a = 3.14159f + i * 0.785398f, ux = MathF.Cos(a), uy = MathF.Sin(a);
            if (SegmentDistance(x, y, cx + ux * 3.5f, cy + uy * 3.5f, cx + ux * 4.8f, cy + uy * 4.8f) < 0.5f) return true;
        }
        return false;
    }

    private static bool MoonMask(float x, float y)
    {
        bool outer = Distance(x, y, 6.3f, 6.5f) < 3.9f;
        bool inner = Distance(x, y, 8.1f, 5.3f) < 3.3f;
        if (outer && !inner) return true;
        return Distance(x, y, 10.2f, 9.6f) < 0.5f || Distance(x, y, 9.0f, 2.4f) < 0.4f;
    }

    private static bool ClockMask(float x, float y)
    {
        const float cx = 6.5f, cy = 6.5f;
        float d = Distance(x, y, cx, cy);
        if (d < 4.6f && d > 3.7f) return true;
        if (SegmentDistance(x, y, cx, cy, cx, cy - 2.7f) < 0.45f) return true;
        return SegmentDistance(x, y, cx, cy, cx + 2.0f, cy + 0.6f) < 0.45f;
    }
}
