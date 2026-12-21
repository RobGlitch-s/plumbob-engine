namespace SimsSDL.UI;

public static partial class SimsVectorUiKit
{
    internal static VectorBannerRenderer.RasterImage RenderToolbar(int width, int height, int scale = 4)
    {
        string key = $"toolbar:{width}:{height}:{scale}";
        if (Cache.TryGetValue(key, out var cached)) return cached;
        var master = FittedPanels.GetOrAdd("universalback", LoadFittedPanel);
        var points = new List<float>();
        void Bend(float x, float y, float cx, float cy, float endX, float endY)
        {
            for (int i = 0; i <= 8; i++)
            {
                float t = i / 8f, u = 1 - t;
                points.Add(u * u * x + 2 * t * u * cx + t * t * endX);
                points.Add(u * u * y + 2 * t * u * cy + t * t * endY);
            }
        }
        var housing = master.Layers[2];
        var funds = master.Layers[3].Contours[1];
        Bend(0, height, 7.5f, height, 9.6f, height - 7);
        // Keep the funds display's two shoulders at their original widths and extend only the flat span.
        for (int i = 0; i < funds.Length; i += 2)
        {
            float x = funds[i], y = funds[i + 1];
            if (y >= 174) continue;
            points.Add(x < 125 ? x - 50 : width - (200 - x));
            points.Add((y - 151) * (height - 7) / 23);
        }
        Bend(width - 8.8f, height - 7, width - 8.2f, height, width, height);
        points.AddRange([width, height + 2, 0, height + 2]);

        var panel = master with
        {
            Width = width, Height = height + 2, Zones = [],
            Layers = [housing with { Contours = [[.. points]] }]
        };
        var fitted = RasterizeFittedPanel(panel, scale, key + ":relief");
        byte[] pixels = (byte[])fitted.Rgba.Clone();
        for (int y = 0; y < fitted.PixelHeight; y++)
        {
            float light = 1 - SmoothStep(height * 0.28f, height, (y + 0.5f) / scale);
            for (int x = 0; x < fitted.PixelWidth; x++)
            {
                int i = (y * fitted.PixelWidth + x) * 4;
                pixels[i] = Byte(light * pixels[i]);
                pixels[i + 1] = Byte(light * pixels[i + 1]);
                pixels[i + 2] = Byte(Lerp(82f, pixels[i + 2], light));
                if (y >= height * scale) pixels[i + 3] = 255;
            }
        }
        var result = new VectorBannerRenderer.RasterImage(fitted.PixelWidth, fitted.PixelHeight, pixels, fitted.LogicalSize);
        Cache[key] = result;
        return result;
    }
}
