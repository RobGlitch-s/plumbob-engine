using SimsNative.Plugins;
using Image = SimsSDL.UI.OriginalGameplayOverlay.Image;

namespace SimsSDL.UI;

public static partial class SimsVectorUiKit
{
    internal static Image AppearanceArrow(GameContent content, UIDevice device, string direction, bool sharp)
    {
        const int scale = 4, width = PlumbobUI.ArrowWidth, height = PlumbobUI.ArrowHeight;
        string resource = PlumbobUI.ArrowResource(direction);
        if (!sharp)
        {
            var bitmap = new SimsBitmap(content.Read(resource));
            if (bitmap.Width != width * 4 || bitmap.Height != height)
                throw new ContentError($"Expected four {width} by {height} frames in {resource}");
            return OriginalGameplayOverlay.CreateImage(device, bitmap.Width, bitmap.Height, bitmap.Rgba, magenta: true);
        }

        string key = $"appearance-arrow:{direction}";
        if (Cache.TryGetValue(key, out var saved)) return ToOverlayImage(saved);
        bool right = direction == "right";
        float Coverage(float x, float y)
        {
            if (right) x = 16 - x;
            float dy = Math.Abs(y - 16);
            float front = (1.746f + .8154f * dy - x) * .775f;
            float back = (x - 10.84f - .239f * dy) * .973f;
            return 1 - SmoothStep(-.65f / scale, .65f / scale, Math.Max(front, back));
        }

        const int stride = width * scale * 4;
        var pixels = new byte[stride * height * scale * 4];
        ReadOnlySpan<Vector3> colors = [new(204, 211, 216), new(0, 255, 255), new(255), new(118, 124, 161)];
        for (int py = 0; py < height * scale; py++)
        for (int px = 0; px < width * scale; px++)
        {
            float x = (px + .5f) / scale, y = (py + .5f) / scale;
            float face = Coverage(x, y), shifted = Coverage(x - 1, y - 1);
            for (int state = 0; state < 4; state++)
            {
                float ink = state == 1 ? shifted : face;
                float alpha = state is 0 or 2 ? ink + shifted * (1 - ink) : ink;
                if (alpha <= 0) continue;
                var rgb = colors[state] * MathF.Sqrt(ink / alpha);
                int i = (py * stride + state * width * scale + px) * 4;
                pixels[i] = Byte(rgb.X);
                pixels[i + 1] = Byte(rgb.Y);
                pixels[i + 2] = Byte(rgb.Z);
                pixels[i + 3] = Byte(255 * alpha);
            }
        }
        var result = new VectorBannerRenderer.RasterImage(stride, height * scale, pixels, new(width * 4, height));
        Cache[key] = result;
        return ToOverlayImage(result);
    }
}
