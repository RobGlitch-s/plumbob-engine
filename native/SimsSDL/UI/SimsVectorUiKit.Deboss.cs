using Image = SimsSDL.UI.OriginalGameplayOverlay.Image;

namespace SimsSDL.UI;

public static partial class SimsVectorUiKit
{
    public const int DebossPadding = 4;

    public static VectorBannerRenderer.RasterImage RenderDeboss(int width, int height,
        Func<float, float, float> signedDistance, int scale = 4)
    {
        ArgumentNullException.ThrowIfNull(signedDistance);
        if (width is < 1 or > 800 || height is < 1 or > 600 || scale is < 1 or > 6)
            throw new ArgumentOutOfRangeException(nameof(width), "Invalid deboss dimensions or scale");

        int w = width + 2 * DebossPadding, h = height + 2 * DebossPadding;
        int pw = w * scale, ph = h * scale;
        var pixels = new byte[pw * ph * 4];
        Parallel.For(0, ph, py =>
        {
            float y = (py + .5f) / scale - DebossPadding;
            for (int px = 0; px < pw; px++)
            {
                float x = (px + .5f) / scale - DebossPadding;
                float d = signedDistance(x, y);
                if (d is <= -3 or >= 4) continue;
                float nx = signedDistance(x + .65f, y) - signedDistance(x - .65f, y);
                float ny = signedDistance(x, y + .65f) - signedDistance(x, y - .65f);
                float length = MathF.Sqrt(nx * nx + ny * ny);
                if (length < .001f) continue;
                nx /= length;
                ny /= length;
                float light = Math.Clamp(.7071f * (nx + ny), -1, 1);
                float shadow = SmoothStep(.05f, .9f, -light);
                float groove = Bell((d - 1.05f) / 1.5f) * (.17f + .72f * shadow);
                float reflection = Math.Max(0, 2 * Math.Max(nx, 0) * Math.Max(ny, 0));
                float intensity = Math.Clamp(.035f * Math.Max(0, light) + 1.1f * reflection * reflection, 0, 1);
                float rim = Bell((d - 1.62f) / .38f) * intensity;
                float fade = SmoothStep(-3, -1.7f, d) * (1 - SmoothStep(2.7f, 4, d));
                float alpha = (groove + rim * (1 - groove)) * fade;
                if (alpha < .002f) continue;
                float shine = rim * fade / alpha;
                var color = Vector3.Lerp(new(0, 3, 29), new(242, 248, 255), MathF.Sqrt(shine));
                int i = (py * pw + px) * 4;
                pixels[i] = Byte(color.X);
                pixels[i + 1] = Byte(color.Y);
                pixels[i + 2] = Byte(color.Z);
                pixels[i + 3] = Byte(255 * alpha);
            }
        });
        return new(pw, ph, pixels, new(w, h));
    }

    internal static Image ImageDeboss(Image source, int columns, int width, int height)
    {
        var tex = source.Texture;
        int frame = tex.Width / columns;
        const int border = DebossPadding + 2;
        int w = width + 2 * border, h = height + 2 * border;
        var mask = new float[w * h];
        for (int y = 0; y < height; y++)
        for (int x = 0; x < width; x++)
        {
            int u = (int)((x + .5) * frame / width), v = (int)((y + .5) * tex.Height / height);
            mask[(y + border) * w + x + border] = tex.Pixels[(v * tex.Width + u) * 4 + 3] / 255f;
        }
        var coverage = SepGaussianBlur(mask, w, h, 1.5f);
        for (int i = 0; i < coverage.Length; i++)
        {
            float a = Math.Clamp(coverage[i], .005f, .995f);
            coverage[i] = .9f * MathF.Log((1 - a) / a);
        }
        float Distance(float x, float y)
        {
            float u = x + border - .5f, v = y + border - .5f;
            int ix = (int)u, iy = (int)v, i = iy * w + ix;
            return Lerp(Lerp(coverage[i], coverage[i + 1], u - ix),
                Lerp(coverage[i + w], coverage[i + w + 1], u - ix), v - iy);
        }
        return ToOverlayImage(RenderDeboss(width, height, Distance, width * height > 65536 ? 2 : 4));
    }
}
