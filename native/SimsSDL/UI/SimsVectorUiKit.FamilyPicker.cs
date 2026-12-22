using SimsNative.Plugins;

namespace SimsSDL.UI;

public static partial class SimsVectorUiKit
{
    private static float[] PickerSymbol(string glyph, SelectorFace face, Vector2 origin, float scale, int resolution)
    {
        var contours = new List<float[]>();
        void Add(float[] path, float sx = 1, float sy = 1, float x = 0, float y = 0)
        {
            for (int i = 0; i < path.Length; i += 2)
            {
                path[i] = origin.X + (x + path[i] * sx) * scale;
                path[i + 1] = origin.Y + (y + path[i + 1] * sy) * scale;
            }
            contours.Add(path);
        }
        void Person(float center, float top, float width, float height)
        {
            float sx = width / 23.3f, sy = height / 71.1f;
            Add(SelectorOutline("familyBody"), sx, sy, center - 34.2f * sx, top - 14.1f * sy);
        }

        float first = glyph switch { "addFamily" => 50.25f, "deleteFamily" => 14, _ => 15.75f };
        Person(first, 14.1f, 11.65f, 35.1f);
        Add(SelectorOutline("child"), .5f, .51f, first + 12.3f - 31, 27.2f - 32 * .51f);
        Person(first + 24.75f, 14.1f, 11.65f, 35.1f);
        switch (glyph)
        {
            case "addFamily":
                Add([31.8f,23, 35.5f,23, 35.5f,29.3f, 41.5f,29.3f, 41.5f,32.7f, 35.5f,32.7f,
                     35.5f,38.9f, 31.8f,38.9f, 31.8f,32.7f, 25.8f,32.7f, 25.8f,29.3f, 31.8f,29.3f]);
                break;
            case "deleteFamily":
                Add(SelectorOutline("pickerArrow"));
                break;
            case "moveIn":
                Add([51.75f,31.25f, 67.25f,31.25f, 67.25f,24.4f, 92.15f,35.7f, 67.25f,46.9f, 67.25f,40.2f, 51.75f,40.2f]);
                Add([93.2f,25.9f, 111.45f,15.2f, 117.3f,18.55f, 117.3f,14.85f, 123,14.85f, 123,21.9f,
                     130.95f,25.9f, 126.45f,25.9f, 111.45f,17.4f, 97.4f,25.9f]);
                Add([96.5f,27.65f, 111.45f,18.95f, 127,27.65f, 127,48.95f,
                     115,48.95f, 115,39.15f, 109.5f,39.15f, 109.5f,48.95f, 96.5f,48.95f]);
                var window = new float[48];
                for (int i = 0; i < window.Length; i += 2)
                {
                    float angle = MathF.Tau * i / window.Length;
                    window[i] = 111.55f + 2.36f * MathF.Cos(angle);
                    window[i + 1] = 25.5f + 2.36f * MathF.Sin(angle);
                }
                Add(window);
                break;
        }

        int w = face.Width * resolution, h = face.Height * resolution;
        var field = PanelDistanceField([.. contours], w, h, resolution, 3);
        if (glyph == "deleteFamily")
        {
            float sx = .508f * scale, sy = .515f * scale;
            for (int py = 0; py < h; py++)
            for (int px = 0; px < w; px++)
            {
                float x = ((px + .5f) / resolution - origin.X - 72.46f * scale) / sx + 98.85f;
                float y = ((py + .5f) / resolution - origin.Y - 26.39f * scale) / sy + 42;
                int i = py * w + px;
                field[i] = Math.Max(field[i], sx * (PersonBin(x, y) + .1f));
            }
        }
        return field;
    }

    private static VectorBannerRenderer.RasterImage RenderPickerButton(string shape, string glyph, bool deboss)
    {
        string key = $"family-picker:{shape}:{glyph}:{deboss}";
        if (Cache.TryGetValue(key, out var saved)) return saved;
        var slot = PluginSelectorFrame.For(shape);
        var baseStrip = CreationButton.Render(slot.Width, shape, deboss);
        int scale = baseStrip.PixelHeight / slot.Height;
        var symbol = new SelectorSymbol(glyph, SelectorGeometry(shape, slot), glyph == shape, scale);
        var pixels = (byte[])baseStrip.Rgba.Clone();
        int width = baseStrip.PixelWidth / 4;
        Vector3[] inks = [new(204, 211, 216), new(0, 255, 255), new(255), new(96, 156, 199)];
        Parallel.For(0, baseStrip.PixelHeight, py =>
        {
            for (int px = 0; px < width; px++)
            {
                float ink = symbol.Sample(px, py).X;
                float shadow = symbol.Sample(px - scale, py - scale, shadow: true).X;
                if (ink == 0 && shadow == 0) continue;
                for (int state = 0; state < 4; state++)
                {
                    int shift = state == 1 ? 2 * scale : 0;
                    if (px + shift >= width || py + shift >= baseStrip.PixelHeight) continue;
                    int i = ((py + shift) * baseStrip.PixelWidth + state * width + px + shift) * 4;
                    var color = new Vector3(pixels[i], pixels[i + 1], pixels[i + 2]);
                    if (state != 3) color *= 1 - shadow;
                    color = Vector3.Lerp(color, inks[state], ink);
                    pixels[i] = Byte(color.X);
                    pixels[i + 1] = Byte(color.Y);
                    pixels[i + 2] = Byte(color.Z);
                }
            }
        });
        var result = new VectorBannerRenderer.RasterImage(baseStrip.PixelWidth, baseStrip.PixelHeight, pixels, baseStrip.LogicalSize);
        Cache[key] = result;
        return result;
    }
}
