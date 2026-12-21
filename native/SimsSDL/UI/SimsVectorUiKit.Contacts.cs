namespace SimsSDL.UI;

public static partial class SimsVectorUiKit
{
    internal static VectorBannerRenderer.RasterImage RenderPhoneBook()
    {
        const int scale = 4, width = 620 * scale, height = 356 * scale;
        const string key = "phonebook";
        if (Cache.TryGetValue(key, out var cached)) return cached;
        var pixels = new byte[width * height * 4];
        for (int i = 0; i < pixels.Length; i += 4)
        {
            pixels[i + 2] = 82;
            pixels[i + 3] = 255;
        }
        void Well(CGRect bounds, int offset)
        {
            var image = CreationWells.OriginalSize(bounds).Texture;
            int x = ((int)bounds.X + offset) * scale, y = (int)bounds.Y * scale;
            for (int py = 0; py < image.Height; py++)
            for (int px = 0; px < image.Width; px++)
            {
                int i = (py * image.Width + px) * 4, j = ((py + y) * width + px + x) * 4;
                pixels[j] = image.Pixels[i];
                pixels[j + 1] = image.Pixels[i + 1];
                pixels[j + 2] = Byte(image.Pixels[i + 2] + 82 * (1 - image.Pixels[i + 3] / 255f));
            }
        }
        Well(CreationWells.PhoneBanner, 0);
        Well(CreationWells.PhoneList, 0);
        Well(CreationWells.PhoneList, 313);
        return Cache[key] = new(width, height, pixels, new(620, 356));
    }

    private static float Telephone(float x, float y)
    {
        float dx = Math.Abs(x - 15.95f);
        float arch = .0105f * dx * dx;
        float seam = dx - 10.77f + .34f * (y - 2);
        float bridge = Math.Min(-seam - .24f, 1.75f - Math.Abs(y - 2.13f - arch));
        float ear = -SdRoundedBox4(dx, y, 12.63f, 6.12f, 3.16f, 4.61f, 2.1f, 3.2f, 1, 1);
        ear = Math.Min(ear, Math.Max(seam - .24f, y - 5.7f));
        ear = Math.Min(ear, Math.Abs(y - 8.15f - (dx - 13) * .17f) - .55f);
        float body = -SdRoundedBox4(x, y, 16, 13.2f, 10.36f, 8.15f, 1.8f, 1.8f, 1.1f, 1.1f);
        body = Math.Min(body, 10.13f + .23f * (y - 14) - dx);
        body = Math.Min(body, Math.Abs(y - 19.45f) - .48f);
        float well = -SdRoundedBox4(x, y, 16, 10.5f, 7.16f, 3.9f, .6f, .6f, .6f, .6f);
        float keys = Math.Min(1.08f - Math.Abs(MathF.IEEERemainder(x - 16, 3)),
            .79f - Math.Abs(MathF.IEEERemainder(y - 10.5f, 2.30f)));
        keys = Math.Min(keys, Math.Min(4.2f - dx, 3.4f - Math.Abs(y - 10.5f)));
        return Math.Max(Math.Max(bridge, ear), Math.Max(Math.Min(body, -well), keys));
    }

    internal static VectorBannerRenderer.RasterImage RenderPhoneIcon()
    {
        const string key = "phone-icon";
        if (Cache.TryGetValue(key, out var cached)) return cached;
        const int scale = 4, width = 33 * scale, height = 23 * scale;
        var pixels = new byte[width * height * 4];
        for (int py = 0; py < height; py++)
        for (int px = 0; px < width; px++)
        {
            float x = (px + .5f) / scale, y = (py + .5f) / scale;
            float shadow = SmoothStep(-.75f, .2f, Telephone(x - .83f, y - 1.12f));
            float light = Math.Clamp(.5f + Telephone(x, y) * scale, 0, 1);
            int i = (py * width + px) * 4;
            float recess = SmoothStep(-.2f, .2f, -SdRoundedBox4(x, y, 16, 10.5f, 7.16f, 3.9f, .6f, .6f, .6f, .6f));
            pixels[i] = Byte(Lerp(recess * (42 - shadow * 24), 201, light));
            pixels[i + 1] = Byte(Lerp(recess * (42 - shadow * 24), 207, light));
            pixels[i + 2] = Byte(Lerp(82 * (1 - shadow) + recess * (43 + 36 * shadow), 215, light));
            pixels[i + 3] = 255;
        }
        return Cache[key] = new(width, height, pixels, new(33, 23));
    }

    private static float[] RelationshipSymbol(int index, int scale)
    {
        int n = 20 * scale;
        if (index == 0)
        {
            float[] Person(string glyph, float center, float top, float height)
            {
                var outline = SelectorOutline(glyph);
                var xs = outline.Where((_, i) => i % 2 == 0).ToArray();
                var ys = outline.Where((_, i) => i % 2 == 1).ToArray();
                float middle = (xs.Min() + xs.Max()) / 2, start = ys.Min(), factor = height / (ys.Max() - start);
                for (int i = 0; i < outline.Length; i += 2)
                {
                    outline[i] = center + (outline[i] - middle) * factor * (glyph == "child" ? .935f : 1.012f);
                    outline[i + 1] = top + (outline[i + 1] - start) * factor;
                }
                return outline;
            }
            return PanelDistanceField([Person("adult", 5.16f, 2.37f, 14.84f), Person("child", 9.98f, 6.42f, 10.8f),
                Person("adult", 14.79f, 2.37f, 14.84f)], n, n, scale, 2);
        }
        if (index == 2)
            return PanelDistanceField([[9.85f, 1.62f, 11.84f, 7.63f, 18.8f, 7.63f, 13.21f, 11.53f,
                15.33f, 17.96f, 9.85f, 13.99f, 4.31f, 17.96f, 6.45f, 11.53f, .95f, 7.63f, 7.8f, 7.63f]], n, n, scale, 2);

        var field = new float[n * n];
        for (int py = 0; py < n; py++)
        for (int px = 0; px < n; px++)
        {
            float x = (px + .5f) / scale - 9.93f, y = (py + .5f) / scale - 9.83f;
            float u = Math.Abs(x);
            if (index == 1)
            {
                x -= .35f;
                y -= .12f;
                float circle = 7.18f - MathF.Sqrt(x * x + y * y);
                float eye = new Vector2(Math.Abs(x) - 2.72f, (y + 2.3f) * .60f).Length() - 1.05f;
                float smile = Math.Min(5.83f - new Vector2(x - .06f, y).Length(), y - 1.65f + .052f * x * x);
                field[py * n + px] = Math.Min(circle, Math.Min(eye, -smile));
            }
            else
            {
                float v = Math.Abs(y + .09f);
                float line = u < 4.48f ? Math.Abs(v - 2.71f * MathF.Sin(u * .3506f)) /
                    MathF.Sqrt(1 + .9f * MathF.Pow(MathF.Cos(u * .3506f), 2))
                    : Math.Abs(new Vector2((u - 4.48f) * .93f, v).Length() - 2.71f);
                field[py * n + px] = .74f - line;
            }
        }
        return field;
    }

    public static VectorBannerRenderer.RasterImage RenderRelationshipFilterStrip(int index, int scale = 4) =>
        RenderFilterStrip(index, scale, inventory: false);

    private static VectorBannerRenderer.RasterImage RenderFilterStrip(int index, int scale, bool inventory)
    {
        if ((uint)index > 3) throw new ArgumentOutOfRangeException(nameof(index));
        scale = Math.Clamp(scale, 1, 8);
        string key = $"filter:{inventory}:{index}:{scale}";
        if (Cache.TryGetValue(key, out var cached)) return cached;
        int n = 20 * scale;
        var pixels = new byte[n * n * 16];
        var glyph = inventory ? InventorySymbol(index, scale) : RelationshipSymbol(index, scale);
        if (!inventory && index == 0)
            for (int i = 0; i < glyph.Length; i++) glyph[i] += .084f;
        for (int state = 0; state < 4; state++)
        {
            var ink = state switch
            {
                1 => new Vector3(0, 255, 255),
                2 => new Vector3(255),
                3 => new Vector3(105, 107, 156),
                _ => new Vector3(202, 209, 214)
            };
            for (int py = 0; py < n; py++)
            for (int px = 0; px < n; px++)
            {
                float x = (px + .5f) / scale, y = (py + .5f) / scale;
                float rim = SdRoundedBox4(x, y, 10, 10, 10, 10, 1.5f, 1.5f, 1.5f, 1.5f);
                float outline = Math.Clamp(.5f + (.47f - Math.Abs(rim + .49f)) * scale, 0, 1);
                float shadow = state == 3 || px < scale || py < scale ? 0 :
                    SmoothStep(-.93f, .56f, glyph[(py - scale) * n + px - scale]);
                float coverage = Math.Clamp(.5f + glyph[py * n + px] * scale, 0, 1);
                var back = new Vector3(8, 8, 82) * (1 - shadow * .88f);
                float shade = Math.Clamp(1 - x, 0, 1) * .3f + Math.Clamp(y - 19, 0, 1) * .4f;
                var edge = state == 3 ? new Vector3(130, 130, 168) : Vector3.Lerp(ink, new(8, 8, 82), shade);
                var c = Vector3.Lerp(Vector3.Lerp(back, ink, coverage), edge, outline);
                int i = ((py * 4 + state) * n + px) * 4;
                pixels[i] = Byte(c.X);
                pixels[i + 1] = Byte(c.Y);
                pixels[i + 2] = Byte(c.Z);
                pixels[i + 3] = 255;
            }
        }
        return Cache[key] = new(n * 4, n, pixels, new(80, 20));
    }
}
