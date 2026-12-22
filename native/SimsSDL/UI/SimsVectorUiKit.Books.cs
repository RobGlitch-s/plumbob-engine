namespace SimsSDL.UI;

public static partial class SimsVectorUiKit
{
    internal static VectorBannerRenderer.RasterImage RenderIngredientFrame()
    {
        const string key = "book-ingredient";
        if (Cache.TryGetValue(key, out var saved)) return saved;
        const int scale = 4, size = 45 * scale;
        var pixels = new byte[size * size * 4];
        for (int py = 0; py < size; py++)
        for (int px = 0; px < size; px++)
        {
            float x = 22.5f - Math.Abs((px + .5f) / scale - 22.5f);
            float y = 22.5f - Math.Abs((py + .5f) / scale - 22.5f);
            float fill = SmoothStep(-.2f, 4.7f, -SdRoundedBox4(x, y, 22.5f, 22.5f, 22.5f, 22.5f, 5, 5, 5, 5));
            var c = Vector3.Lerp(new(0, 0, 82), new(107, 165, 189), fill);
            int i = (py * size + px) * 4;
            pixels[i] = Byte(c.X);
            pixels[i + 1] = Byte(c.Y);
            pixels[i + 2] = Byte(c.Z);
            pixels[i + 3] = 255;
        }
        return Cache[key] = new(size, size, pixels, new(45, 45));
    }

    internal static VectorBannerRenderer.RasterImage RenderRecipeRows()
    {
        const string key = "book-rows";
        if (Cache.TryGetValue(key, out var saved)) return saved;
        const int scale = 4, width = 240 * scale, height = 68 * scale;
        var pixels = new byte[width * height * 3 * 4];
        var navy = new Vector3(0, 0, 81);
        Parallel.For(0, height, py =>
        {
            float y = (py + .5f) / scale;
            for (int px = 0; px < width; px++)
            {
                float x = (px + .5f) / scale;
                float dx = x - 121.5f, dy = y - 34;
                float d = -SdRoundedBox4(x, y, 121.5f, 34, 114.5f, 34, 13.375f, 16, 17.125f, 14.75f);
                float edge = Math.Clamp(.5f + d * scale, 0, 1);
                var normal = new Vector2(MathF.CopySign(Math.Max(0, Math.Abs(dx) - 100.5f), dx),
                    MathF.CopySign(Math.Max(0, Math.Abs(dy) - 20), dy));
                float light = Math.Clamp(.5f - (normal.X + normal.Y) / Math.Max(1, 2 * normal.Length()), 0, 1);
                float bevel = -SdRoundedBox4(x, y, 121.2f, 33.9f, 110.9f, 30.6f, 14.125f, 14.375f, 14, 13);
                float inner = SmoothStep(-.45f, .35f, bevel);
                float reflection = (1 - SmoothStep(.15f, 2.85f, bevel)) * light;
                float shade = (1 - SmoothStep(-.3f, 2.68f, bevel)) * (1 - light);
                for (int state = 0; state < 3; state++)
                {
                    var face = state == 2 ? new Vector3(62, 158, 227) : new Vector3(0, 96, 165);
                    var rim = state switch
                    {
                        1 => Vector3.Lerp(new(128, 158, 177), new(216, 243, 255), SmoothStep(-.14f, 2.66f, d + light * 1.3f)),
                        2 => new Vector3(54, 79, 168),
                        _ => new Vector3(0, 25, 114)
                    };
                    if (state != 1)
                    {
                        rim = Vector3.Lerp(rim, state == 2 ? new(129, 137, 189) : new(89, 99, 155), light * (1 - SmoothStep(0, 2.35f, d)));
                        rim *= 1 - .34f * (1 - light) * (1 - SmoothStep(0, 2, d));
                    }
                    face = Vector3.Lerp(face, new(169, 197, 219), reflection * .48f) * (1 - shade * .38f);
                    var c = Vector3.Lerp(navy, Vector3.Lerp(rim, face, inner), edge);
                    int i = ((state * height + py) * width + px) * 4;
                    pixels[i] = Byte(c.X);
                    pixels[i + 1] = Byte(c.Y);
                    pixels[i + 2] = Byte(c.Z);
                    pixels[i + 3] = 255;
                }
            }
        });
        return Cache[key] = new(width, height * 3, pixels, new(240, 204));
    }
}
