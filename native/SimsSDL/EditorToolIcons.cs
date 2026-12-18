using SimsSDL.UI;

namespace SimsSDL;

// Ícones desenhados no código: conta-gotas (painel, canto da tela e cursor) e hora de visualização.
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

    // ---------- Conta-gotas do painel de Construir (abaixo de Desfazer/Refazer) e cursor ----------

    public const string EyedropperCursorName = "plumbob-eyedropper";
    public const double PanelEyedropperSize = 26;

    private const int PanelPixels = 104;
    private static readonly OriginalGameplayOverlay.Image?[] PanelImages = new OriginalGameplayOverlay.Image?[2];
    private static OriginalCursors.CursorSprite? s_cursor;

    private readonly record struct DropperColors((byte R, byte G, byte B) Body, (byte R, byte G, byte B) Collar, (byte R, byte G, byte B) Outline);

    private static readonly DropperColors Silver = new((215, 219, 226), (160, 165, 178), (64, 66, 88));
    private static readonly DropperColors Cyan = new((0, 232, 240), (0, 160, 180), (0, 62, 84));

    // Estado 0: normal (prata). Estado 1: ativo ou com o mouse em cima (ciano), igual ao conta-gotas da DLC Estações.
    public static OriginalGameplayOverlay.Image PanelEyedropper(UIDevice device, bool highlighted) =>
        PanelImages[highlighted ? 1 : 0] ??= OriginalGameplayOverlay.CreateImage(
            device, PanelPixels, PanelPixels,
            RenderDropper(PanelPixels, 26f, highlighted ? Cyan : Silver, (78, 70, 140), 150),
            new CGSize(PanelEyedropperSize, PanelEyedropperSize));

    public static OriginalCursors.CursorSprite EyedropperCursor()
    {
        if (s_cursor is { } cached)
        {
            return cached;
        }

        const int size = 32;
        const float unit = 24f;
        byte[] rgba = RenderDropper(size, unit, Silver, (20, 20, 30), 110);
        // A ponta do conta-gotas é o ponto do clique.
        int hotX = (int)MathF.Round(4.6f * size / unit);
        int hotY = (int)MathF.Round(21.0f * size / unit);
        var sprite = new OriginalCursors.CursorSprite(size, size, hotX, hotY, rgba);
        s_cursor = sprite;
        return sprite;
    }

    private static void DropperParts(float x, float y, out float bulb, out float collar, out float tube, out float tip)
    {
        bulb = Distance(x, y, 18.6f, 7.0f) - 4.3f;
        collar = SegmentDistance(x, y, 14.6f, 10.9f, 16.4f, 9.1f) - 2.9f;
        tube = SegmentDistance(x, y, 7.9f, 17.6f, 14.4f, 11.1f) - 1.95f;
        tip = SegmentDistance(x, y, 4.6f, 21.0f, 8.0f, 17.5f) - 0.95f;
    }

    private static byte[] RenderDropper(int pixels, float unit, DropperColors colors, (byte R, byte G, byte B) halo, int haloAlpha)
    {
        const int sub = 4;
        const float outlineWidth = 0.75f;
        const float haloWidth = 1.9f;
        const float nx = 0.7071f, ny = 0.7071f;
        float scale = pixels / unit;
        var rgba = new byte[pixels * pixels * 4];
        for (int j = 0; j < pixels; j++)
        {
            for (int i = 0; i < pixels; i++)
            {
                long r = 0, g = 0, b = 0, a = 0;
                for (int sy = 0; sy < sub; sy++)
                {
                    for (int sx = 0; sx < sub; sx++)
                    {
                        float x = (i + (sx + 0.5f) / sub) / scale;
                        float y = (j + (sy + 0.5f) / sub) / scale;
                        DropperParts(x, y, out float bulb, out float collar, out float tube, out float tip);
                        float d = MathF.Min(MathF.Min(bulb, collar), MathF.Min(tube, tip));
                        int cr, cg, cb, ca;
                        if (d < -outlineWidth)
                        {
                            bool isCollar = collar <= MathF.Min(bulb, MathF.Min(tube, tip));
                            var c = isCollar ? colors.Collar : colors.Body;
                            bool isBulb = bulb == d;
                            float off = isBulb
                                ? (x - 18.6f) * nx + (y - 7.0f) * ny
                                : (x - 11.5f) * nx + (y - 14.0f) * ny;
                            float k = Math.Clamp(-off / 3.2f, -1f, 1f);
                            float f = 1f + 0.22f * k;
                            if (isBulb && Distance(x, y, 17.2f, 5.6f) < 1.3f)
                            {
                                f = 1.35f;
                            }

                            cr = Math.Min(255, (int)(c.R * f));
                            cg = Math.Min(255, (int)(c.G * f));
                            cb = Math.Min(255, (int)(c.B * f));
                            ca = 255;
                        }
                        else if (d < 0)
                        {
                            (cr, cg, cb, ca) = (colors.Outline.R, colors.Outline.G, colors.Outline.B, 255);
                        }
                        else if (d < haloWidth)
                        {
                            (cr, cg, cb, ca) = (halo.R, halo.G, halo.B, haloAlpha);
                        }
                        else
                        {
                            continue;
                        }

                        r += cr * ca;
                        g += cg * ca;
                        b += cb * ca;
                        a += ca;
                    }
                }

                if (a == 0)
                {
                    continue;
                }

                int o = (j * pixels + i) * 4;
                rgba[o] = (byte)(r / a);
                rgba[o + 1] = (byte)(g / a);
                rgba[o + 2] = (byte)(b / a);
                rgba[o + 3] = (byte)(a / (sub * sub));
            }
        }

        return rgba;
    }
}
