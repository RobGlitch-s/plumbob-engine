namespace SimsSDL.UI;

public static partial class SimsVectorUiKit
{
    public static VectorBannerRenderer.RasterImage RenderInventorySortStrip(int index, int scale = 4) =>
        (uint)index < 3 ? RenderFilterStrip(index, scale, inventory: true) : throw new ArgumentOutOfRangeException(nameof(index));

    private static float[] InventorySymbol(int index, int scale)
    {
        static float Box(float x, float y, float cx, float cy, float w, float h, float radius = 0) =>
            -SdRoundedBox4(x, y, cx, cy, w, h, radius, radius, radius, radius);

        int width = 20 * scale;
        var field = new float[width * width];
        for (int py = 0; py < width; py++)
        for (int px = 0; px < width; px++)
        {
            float x = (px + .5f) / scale, y = (py + .5f) / scale;
            float d;
            if (index == 0)
            {
                float u = Math.Abs(x - 10.89f);
                float body = Math.Min(4.50f + .26f * (y - 11.6f) - u,
                    Box(x, y, 10.88f, 13.93f, 5.35f, 3.78f, 3.1f));
                float lip = Box(x, y, 10.77f, 10.76f, 4.65f, .69f, .7f);
                float thickness = Math.Clamp(.42f + .18f * (y - 7.5f), .31f, .88f);
                float handle = Math.Min(thickness - Math.Abs(new Vector2(u * .55f, y - 7.47f).Length() - 3.26f), y - 6.65f);
                float wand = Box(.83f * (x - 6.6f) + .56f * (y - 4.01f),
                    .83f * (y - 4.01f) - .56f * (x - 6.6f), 0, 0, 4.91f, .64f, .62f);
                float spark = 1.39f - new Vector2(x - 10.88f, y - 6.57f).Length();
                float rays = Math.Max(Math.Min(3.21f - u, .25f - Math.Abs(Math.Abs(y - 6.53f) - .8f * u)),
                    Math.Min(3.72f - u, .19f - Math.Abs(y - 6.54f)));
                d = Math.Max(Math.Max(body, lip), Math.Max(handle, Math.Max(wand, Math.Max(spark, rays))));
            }
            else if (index == 1)
            {
                float u = Math.Abs(x - 10.15f);
                float tube = Box(x, y, 10.15f, 8.94f, 1.1f, 2.71f);
                float stopper = Box(x, y, 10.15f, 3.78f, 1.62f, .92f, .22f);
                float rim = Box(x, y, 10.15f, 5.98f, 2.08f, .63f, .42f);
                float side = .83f * (1.17f + (y - 10.1f) * .652f - u);
                float glass = Math.Min(side, Box(x, y, 10.15f, 13.95f, 5.16f, 3.83f, 1.25f));
                float hole = Math.Min(side - 1.25f, Math.Min(y - 11.97f, 16.56f - y));
                d = Math.Max(Math.Max(stopper, rim), Math.Max(tube, Math.Min(glass, -hole)));
            }
            else
            {
                d = 2.82f - Math.Min(new Vector2(x - 9.84f, y - 6.33f).Length(),
                    new Vector2(Math.Abs(x - 9.84f) - 4.27f, y - 14.08f).Length());
            }
            field[py * width + px] = d;
        }
        return field;
    }

    public static VectorBannerRenderer.RasterImage RenderScrollArrowStrip(bool right, int w1x = 9, int h1x = 49, int scale = 4)
    {
        scale = Math.Clamp(scale, 1, 8);
        string key = $"scroll-arrow:{right}:{w1x}:{h1x}:{scale}";
        if (Cache.TryGetValue(key, out var cached)) return cached;
        int w = w1x * scale, h = h1x * scale;
        var pixels = new byte[w * h * 16];
        static float Triangle(float x, float y) => Math.Min(6.75f - x, x - 1.5f - .225f * Math.Abs(y - 24));
        Vector3[] colors = [new(204, 211, 216), new(0, 255, 255), new(255), new(96, 96, 146)];
        for (int py = 0; py < h; py++)
        for (int px = 0; px < w; px++)
        {
            float x = (px + .5f) * 9 / w, y = (py + .5f) * 49 / h;
            if (right) x = 9 - x;
            float face = Math.Clamp(.5f + Triangle(x, y) * scale, 0, 1);
            float shadow = SmoothStep(-.5f, .5f, Triangle(x - 1, y - 1));
            for (int state = 0; state < 4; state++)
            {
                float alpha = face + (1 - face) * (state == 3 ? 0 : shadow);
                var color = alpha == 0 ? Vector3.Zero : Vector3.Lerp(new(0, 0, 38), colors[state], face / alpha);
                int i = ((py * 4 + state) * w + px) * 4;
                pixels[i] = Byte(color.X);
                pixels[i + 1] = Byte(color.Y);
                pixels[i + 2] = Byte(color.Z);
                pixels[i + 3] = Byte(255 * alpha);
            }
        }
        return Cache[key] = new(4 * w, h, pixels, new(4 * w1x, h1x));
    }
}
