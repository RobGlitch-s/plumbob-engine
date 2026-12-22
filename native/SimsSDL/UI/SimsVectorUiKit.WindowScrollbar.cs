namespace SimsSDL.UI;

public static partial class SimsVectorUiKit
{
    internal static VectorBannerRenderer.RasterImage RenderPickerScrollCell(int frame, int scale = 4)
    {
        if ((uint)frame >= 6) throw new ArgumentOutOfRangeException(nameof(frame));
        scale = Math.Clamp(scale, 1, 8);
        int kind = frame switch { 1 => 0, 5 => 4, _ => frame };
        string key = $"picker-scroll:{kind}:{scale}";
        if (Cache.TryGetValue(key, out var cached)) return cached;
        const int w = 25, h = 30;
        int width = w * scale, height = h * scale;
        var pixels = new byte[width * height * 4];
        bool up = kind == 0, thumb = kind == 2, down = kind == 4;
        float Cover(float d) => Math.Clamp(.5f - d * scale, 0, 1);
        for (int px = 0; px < width; px++)
        {
            float x = (px + .5f) / scale;
            var rail = new Vector3(61, 90, 164)
                - new Vector3(5, 11, 34) * SmoothStep(6.7f, 1.5f, x)
                + new Vector3(13, 12, 6) * Bell((x - 21.5f) / 1.1f);
            rail = Vector3.Lerp(rail, new(99, 116, 156), Cover(x - 1));
            rail = Vector3.Lerp(rail, new(96, 119, 176), Cover(24 - x));
            for (int py = 0; py < height; py++)
            {
                float y = (py + .5f) / scale;
                var color = rail;
                float alpha = 1;
                if (kind != 3)
                {
                    if (!thumb)
                    {
                        float v = up ? y : h - y;
                        float arch = SdRoundedBox4(x, v, 12.5f, 20, 12.5f, 20, 10.1f, 10.1f, 0, 0);
                        alpha = Cover(arch);
                        color = Vector3.Lerp(rail, new(53, 80, 133), SmoothStep(10, 0, v));
                        color = Vector3.Lerp(color, new(99, 116, 156), Cover(-arch - 1.15f));
                        if (down)
                            color += new Vector3(73, 82, 91) * Bell((x - y + 5.7f) / 4.9f) * Bell((x + y - 46.25f) / 1.95f);
                    }
                    float d = thumb ? SdRoundedBox4(x, y, 12.3f, 14.9f, 11.25f, 14.45f, 10.08f, 9.7f, 9, 9)
                        : SdRoundedBox4(x, up ? y : h - y, 12.38f, 15.58f, 10.43f, 13.65f, 9.65f, 9.65f, 9.1f, 9.1f);
                    float u = x - 6.7f, vLight = y - (up ? 5 : 3.35f);
                    float glare = Bell((u + vLight) / 2.85f) * Bell((u - vLight) / 5.8f);
                    float left = Bell((x - 3.1f) / 2.65f) * Bell((vLight - 7) / 6.4f);
                    float shade = Math.Min(1.2f, Bell((x - 22.65f) / 3.45f) + Bell((y - (down ? 27 : 29)) / 3.5f));
                    var face = new Vector3(0, 81, 141) + new Vector3(129, 123, 101) * glare
                        + new Vector3(45, 40, 31) * left - new Vector3(0, 24, 42) * shade;
                    float crown = Bell((u - 3.75f) / 3.65f) * Bell((vLight + 1.65f) / 1.58f);
                    face += new Vector3(24, 31, 24) * crown;
                    if (thumb)
                    {
                        face += new Vector3(42, 36, 27) * Bell((u + vLight + .82f) / 1.05f) * Bell((u - vLight) / 5);
                        float grip = Cover(Math.Abs(x - 13) - 5.6f) * Cover(Math.Abs(y - 14.5f) - 6.5f);
                        float stripe = Cover(Math.Abs(MathF.IEEERemainder(y - 8.55f, 2.17f)) - .54f);
                        face = Vector3.Lerp(face, Vector3.Lerp(new(0, 40, 99), new(41, 126, 184), stripe), grip);
                    }
                    else
                    {
                        float dx = Math.Abs(x - 12.39f), dy = up ? y - 15 : 14 - y;
                        float slope = (dx - (dy + 9.45f) * .667f) * .832f;
                        float arrow = Math.Max(Math.Max(dy - 6, slope), Math.Min(dy, dx - 2.54f));
                        var ink = Vector3.Lerp(new(173, 198, 217), new(99, 148, 184), Cover(arrow + 1.08f));
                        face = Vector3.Lerp(face, ink, Cover(arrow));
                    }
                    color = Vector3.Lerp(color, face, Cover(d));
                }
                int i = (py * width + px) * 4;
                pixels[i] = Byte(color.X);
                pixels[i + 1] = Byte(color.Y);
                pixels[i + 2] = Byte(color.Z);
                pixels[i + 3] = Byte(alpha * 255);
            }
        }
        return Cache[key] = new VectorBannerRenderer.RasterImage(width, height, pixels, new(w, h));
    }

    internal static VectorBannerRenderer.RasterImage RenderWindowScrollCell(int frame, int scale = 4, bool standalone = false)
    {
        if ((uint)frame >= 12) throw new ArgumentOutOfRangeException(nameof(frame));
        scale = Math.Clamp(scale, 1, 8);
        string key = $"winscrol:{frame}:{scale}:{standalone}";
        if (Cache.TryGetValue(key, out var cached)) return cached;
        int kind = frame % 6;
        int width = 17 * scale, height = 20 * scale;
        var pixels = new byte[width * height * 4];
        bool up = kind < 2, down = kind >= 4, thumb = kind == 2;
        float shift = kind is 1 or 5 ? 1 : 0;
        var cap = kind switch
        {
            0 or 1 => new ScrollCap(8.36f, 10.36f, 7.04f, 9.12f, 6.1f, 6.1f, 4.9f, 3.37f),
            2 => new ScrollCap(8.5f, 9.91f, 7.56f, 9.67f, 6.25f, 5.75f, 4.85f, 2.38f),
            _ => new ScrollCap(8.51f, 9.45f, 7.03f, 9.07f, 6.2f, 6.5f, 4.92f, 2.6f)
        };
        float Cover(float distance) => Math.Clamp(0.5f - distance * scale, 0, 1);
        for (int py = 0; py < height; py++)
        for (int px = 0; px < width; px++)
        {
            float x = (px + 0.5f) / scale, y = (py + 0.5f) / scale;
            float u = x - shift, v = y - shift;
            var color = ScrollTrack(x, y, frame);
            float alpha = 1;
            if (kind != 3)
            {
                float arch = up ? SdRoundedBox4(x, y, 8.5f, 10, 8.5f, 10, 6.25f, 6.95f, 0, 0)
                    : down ? SdRoundedBox4(x, y, 8.5f, 10, 8.5f, 10, 0, 0, 7.35f, 7.75f) : -1;
                float mask = Cover(arch);
                if (up)
                    color = Vector3.Lerp(color, new(80, 97, 142), 1 - SmoothStep(1, 6, y));
                if (down)
                {
                    color = Vector3.Lerp(color, new(80, 102, 166), SmoothStep(14, 20, y));
                    color += new Vector3(66, 75, 79) * Bell((x - y + 2.1f) / 3.1f) * Bell((x + y - 31.7f) / 1.8f);
                }
                float face = Cover(cap.Distance(u, v));
                if (!standalone)
                {
                    if (shift > 0)
                    {
                        float shade = Cover(cap.Distance(x, y)) * 0.9f;
                        if (down) shade *= SmoothStep(0, 1, y);
                        color = Vector3.Lerp(color, new(23, 45, 112), shade);
                    }
                    face *= Cover(x - 16);
                }
                var surface = cap.Light(u, v);
                if (down && shift > 0)
                {
                    float top = SmoothStep(1, 0, y);
                    color = Vector3.Lerp(color, cap.Light(x, y), top * Cover(cap.Distance(x, y)));
                }
                if (thumb)
                {
                    float ribs = Cover(MathF.Abs(x - 9) - 4) * Cover(MathF.Abs(y - 9.5f) - 4.5f);
                    float band = Cover(MathF.Abs(MathF.IEEERemainder(y - 5.5f, 2)) - 0.5f);
                    var grip = Vector3.Lerp(new(16, 74, 132), new(24, 107, 165), band);
                    surface = Vector3.Lerp(surface, grip, ribs);
                }
                else
                {
                    float d = ScrollArrowDistance(u, v, up);
                    float fill = Cover(d + 0.98f);
                    var ink = Vector3.Lerp(new(145, 181, 205), new(94, 144, 182), fill);
                    surface = Vector3.Lerp(surface, ink, Cover(d));
                }
                color = standalone ? surface : Vector3.Lerp(new(0, 0, 82), Vector3.Lerp(color, surface, face), mask);
                if (standalone) alpha = face;
            }
            int offset = (py * width + px) * 4;
            pixels[offset] = Byte(color.X);
            pixels[offset + 1] = Byte(color.Y);
            pixels[offset + 2] = Byte(color.Z);
            pixels[offset + 3] = Byte(alpha * 255);
        }
        var image = new VectorBannerRenderer.RasterImage(width, height, pixels, new CGSize(17, 20));
        Cache[key] = image;
        return image;
    }

    private static float Bell(float d) => MathF.Exp(-0.5f * d * d);

    private readonly record struct ScrollCap(float X, float Y, float HalfWidth, float HalfHeight,
        float Top, float Bottom, float LightX, float LightY)
    {
        internal float Distance(float x, float y) =>
            SdRoundedBox4(x, y, X, Y, HalfWidth, HalfHeight, Top, Top, Bottom, Bottom);

        internal Vector3 Light(float x, float y)
        {
            float u = x - LightX, v = y - LightY;
            float glare = Bell((u + v) / 1.75f) * Bell((u - v) / 3.8f);
            float left = Bell((x - 2.5f) / 1.45f) * Bell((v - 5) / 5.5f);
            float upper = Bell((v + 1) / 1.4f) * Bell((u - 3) / 3.8f);
            float corner = Bell((u + 4) / 1.5f) * Bell((v + 1) / 1.8f);
            float shadow = Bell((x - 15) / 2.2f) + Bell((y - Y - HalfHeight) / 2.6f);
            float rim = Bell((Distance(x, y) + 0.2f) / 0.7f);
            return new Vector3(0, 77, 136) + new Vector3(125, 132, 114) * glare
                - new Vector3(12, 14, 14) * rim
                + new Vector3(46, 41, 32) * left + new Vector3(32, 31, 23) * upper
                + new Vector3(30, 46, 62) * corner - new Vector3(0, 18, 35) * shadow;
        }
    }

    private static float ScrollArrowDistance(float x, float y, bool up)
    {
        float dx = MathF.Abs(x - (up ? 8.31f : 8.62f));
        float dy = up ? y - 10 : 9.14f - y;
        float slope = up ? (dx - (dy + 6.25f) * 0.68f) * 0.827f
                         : (dx - (dy + 6.6f) * 0.68f) * 0.827f;
        float stem = dx - (up ? 1.78f : 1.86f);
        float join = dy < 0 && stem < 0 ? -MathF.Sqrt(dy * dy + stem * stem) : MathF.Min(dy, stem);
        return MathF.Max(dy - 4, MathF.Max(slope, join));
    }

    private static Vector3 ScrollTrack(float x, float y, int frame)
    {
        var track = new Vector3(66, 90, 165);
        track -= new Vector3(8, 0, 0) * SmoothStep(5, 8, x) * SmoothStep(13, 11, x) * SmoothStep(0, 7, y);
        track -= new Vector3(17, 16, 33) * Bell((x - 1.5f) / 1.12f);
        track += new Vector3(5, 9, 0) * Bell((x - 14.5f) / 1.28f);
        if (frame >= 10) track = Vector3.Lerp(track, new(66, 90, 165), 1 - SmoothStep(0, 2, y));
        return Vector3.Lerp(track, new(87, 107, 148), SmoothStep(7.4f, 7.6f, MathF.Abs(x - 8.5f)));
    }
}
