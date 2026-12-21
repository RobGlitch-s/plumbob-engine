namespace SimsSDL.UI;

internal sealed class StudioCanvas(int width, int height)
{
    private readonly Vector4[] _pixels = new Vector4[width * height];

    internal void Draw(UIDraw draw, Vector2 origin)
    {
        var tex = draw.Texture;
        var r = draw.Rect;
        if (r.Z <= 0 || r.W <= 0) return;
        var uv = draw.UV;
        float x0 = r.X - origin.X, y0 = r.Y - origin.Y;
        int left = Math.Max(0, (int)Math.Ceiling(x0 - .5f));
        int right = Math.Min(width, (int)Math.Ceiling(x0 + r.Z - .5f));
        int top = Math.Max(0, (int)Math.Ceiling(y0 - .5f));
        int bottom = Math.Min(height, (int)Math.Ceiling(y0 + r.W - .5f));
        Vector4 Read(int x, int y)
        {
            int i = (Math.Clamp(y, 0, tex.Height - 1) * tex.Width + Math.Clamp(x, 0, tex.Width - 1)) * 4;
            var p = tex.Pixels;
            return new(SpritePixels.DecodeSrgb(p[i]), SpritePixels.DecodeSrgb(p[i + 1]),
                SpritePixels.DecodeSrgb(p[i + 2]), p[i + 3] / 255f);
        }
        for (int y = top; y < bottom; y++)
        {
            float v = (uv.Y + (y + .5f - y0) / r.W * uv.W) * tex.Height - .5f;
            int iy = (int)MathF.Floor(v);
            for (int x = left; x < right; x++)
            {
                float u = (uv.X + (x + .5f - x0) / r.Z * uv.Z) * tex.Width - .5f;
                int ix = (int)MathF.Floor(u);
                Vector4 src = Vector4.Lerp(
                    Vector4.Lerp(Read(ix, iy), Read(ix + 1, iy), u - ix),
                    Vector4.Lerp(Read(ix, iy + 1), Read(ix + 1, iy + 1), u - ix), v - iy) * draw.Opacity;
                ref var dst = ref _pixels[y * width + x];
                dst = src + dst * (1 - src.W);
            }
        }
    }

    internal byte[] Png()
    {
        var rgba = new byte[_pixels.Length * 4];
        for (int i = 0; i < _pixels.Length; i++)
        {
            var c = _pixels[i];
            if (c.W <= 0) continue;
            rgba[i * 4] = SpritePixels.EncodeSrgb(c.X / c.W);
            rgba[i * 4 + 1] = SpritePixels.EncodeSrgb(c.Y / c.W);
            rgba[i * 4 + 2] = SpritePixels.EncodeSrgb(c.Z / c.W);
            rgba[i * 4 + 3] = (byte)Math.Clamp(MathF.Round(255 * c.W), 0, 255);
        }
        return PNGEncoder.Encode(rgba, width, height);
    }
}
