namespace SimsSDL.UI;

public static partial class SimsVectorUiKit
{
    internal static VectorBannerRenderer.RasterImage RenderWritingArea(int width, int height, int scale = 4)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(width, 32);
        ArgumentOutOfRangeException.ThrowIfLessThan(height, 32);
        scale = Math.Clamp(scale, 1, 6);
        string key = $"writing-area:{width}:{height}:{scale}";
        if (Cache.TryGetValue(key, out var cached)) return cached;
        int pw = width * scale, ph = height * scale;
        var pixels = new byte[pw * ph * 4];
        const float radius = 15.5f;
        Parallel.For(0, ph, py =>
        {
            float y = (py + 0.5f) / scale;
            float v = Math.Min(y, height - 1 - y);
            for (int px = 0; px < pw; px++)
            {
                float x = (px + 0.5f) / scale;
                float u = Math.Min(x, width - x);
                int offset = (py * pw + px) * 4;
                var color = u >= radius && v >= radius ? new Vector3(0, 0, 41)
                    : WritingAreaBevel(u, v, radius, x < width / 2f, y < (height - 1) / 2f);
                pixels[offset] = Byte(color.X);
                pixels[offset + 1] = Byte(color.Y);
                pixels[offset + 2] = Byte(color.Z);
                pixels[offset + 3] = 255;
            }
        });
        var result = new VectorBannerRenderer.RasterImage(pw, ph, pixels, new(width, height));
        Cache[key] = result;
        return result;
    }

    private static Vector3 WritingAreaBevel(float u, float v, float radius, bool left, bool top)
    {
        float dx = Math.Max(0, radius - u), dy = Math.Max(0, radius - v);
        float distance = MathF.Sqrt(dx * dx + dy * dy);
        float depth = radius - distance;
        if (depth < 0) return new(0, 0, 82);
        if (depth >= 11) return new(0, 0, 41);
        float nx = dx / distance, ny = dy / distance;
        float east = left ? 0 : nx, south = top ? 0 : ny;
        float lit = Math.Min(1, east + south);
        float shade = SmoothStep(0.65f, 2.45f + nx, depth);
        float light = SmoothStep(2.4f, 6.7f, depth);
        float blue = Lerp(82 - 41 * shade, 77 - 36 * light, lit);
        if (left) blue += 8 * nx * Bell((depth - 5.5f) / 1.25f);
        float rim = (24 * east + 8 * south) * Bell((depth - 1.45f) / 0.46f);
        if (top && !left) rim *= SmoothStep(7, 15.2f, v);
        var color = new Vector3(rim, rim, blue + rim * 0.9f);
        if (top)
        {
            float band = Bell((depth - 6.18f) / 0.9f) * ny * ny;
            if (!left) band *= SmoothStep(13.2f, 17.7f, u);
            color += new Vector3(51, 51, 61) * band;
            if (left && u < 32)
            {
                float inner = Bell((depth - 6.4f) / 0.77f) * Bell((u - v - 3.76f) / 3);
                float outer = Bell((depth - 4.28f) / 0.56f) * Bell((u - v - 4.27f) / 3.71f);
                color += new Vector3(273, 273, 283) * inner + new Vector3(177, 177, 186) * outer;
            }
        }
        else if (!left)
        {
            float glint = MathF.Pow(2 * nx * ny, 2.62f);
            float streak = Bell((depth - 1.17f) / 0.34f) * glint;
            color += new Vector3(318, 318, 300) * streak;
        }
        return color;
    }
}
