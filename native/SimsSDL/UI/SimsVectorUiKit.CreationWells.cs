using Image = SimsSDL.UI.OriginalGameplayOverlay.Image;

namespace SimsSDL.UI;

public static partial class SimsVectorUiKit
{
    internal sealed class CreationWells(GameContent content)
    {
        private readonly Dictionary<string, Image> _bitmaps = new(StringComparer.Ordinal);
        private SimsBitmap? _source;
        internal static readonly CGRect Name = new(259, 43, 284, SimsNative.Plugins.PlumbobUI.NameFieldHeight);
        internal static CGRect NameText(CGRect area) => new(area.X + 20, area.Y + 9, area.Width - 33, 25);
        internal static readonly CGRect Traits = new(79, 118, 225, 206);
        internal static readonly CGRect Remaining = new(104, 329, 175, 48);
        internal static readonly CGRect Biography = new(12, 418, 776, 106);

        internal static readonly CGRect Preview = new(559, 100, 212, 295);
        internal static readonly CGRect PhoneBanner = new(49, 1, 570, 40);
        internal static readonly CGRect PhoneList = new(4, 53, 303, 299);
        internal static readonly CGRect Picker = new(17, 65, 726, 446);
        internal static readonly CGRect Family = new(70, 100, 518, 313);

        private readonly record struct Profile(float Radius, float Right, float Bottom,
            float GlintX, float GlintY, float GlintRadius, float Offset, float Spread, float BandY, bool NameField = false, float SecondaryBand = 21,
            float Left = 4, float Top = 3, byte Blue = 57);

        private static CGRect Reference(int height) => height <= 52 ? Remaining : height >= 160 ? Traits : Biography;

        private static Profile Lighting(CGRect reference)
        {
            if (reference == PhoneBanner) return new(11, 3.8f, 2.2f, 15, 14.25f, 9.18f, 4.1f, 3.55f, 5.2f, SecondaryBand: 1);
            if (reference == PhoneList) return new(12, 4, 4, 15.5f, 14.75f, 8.3f, 4.2f, 3.5f, 6.85f);
            if (reference == Picker) return new(12, 3, 3.5f, 15, 13, 8.2f, 4.1f, 4.5f, 4.18f,
                SecondaryBand: 1, Left: 1, Top: 1, Blue: 59);
            if (reference == Name) return new(11, 3.25f, 3.55f, 16.83f, 17.46f, 12.33f, 4.37f, 4.35f, 5.17f, true);
            if (reference == Preview) return new(12.5f, 3.8f, 3.85f, 14.33f, 14.67f, 8.06f, 2.43f, 2.95f, 6.62f, SecondaryBand: 6);
            if (reference == Remaining) return new(12, 4.1f, 2.45f, 15.4f, 13.75f, 8.57f, 4.1f, 3, 5.95f);
            if (reference == Family) return new(12.5f, 5, 5, 16.19f, 17.05f, 9.82f, 2.59f, 2.87f, 7.86f);
            if (reference == Traits) return new(12.5f, 4.45f, 4, 17, 15.9f, 9.83f, 4.58f, 3.45f, 6.1f);
            return new(11, 3.65f, 3.35f, 14.93f, 14.68f, 9.45f, 3.31f, 3.06f, 5.91f);
        }

        private const int Scale = 4;
        private static readonly Lazy<Image> Backdrop = new(RenderBackdrop);
        internal static Image Background => Backdrop.Value;

        private static float Grain(int x, int y)
        {
            uint n = unchecked((uint)(x / 2) * 0x9e3779b1u + (uint)(y / 2) * 0x85ebca77u);
            n = unchecked((n ^ (n >> 16)) * 0x7feb352du);
            return (n >> 24) / 127.5f - 1;
        }

        private static Image RenderBackdrop() =>
            new(new UITexture(800 * Scale, 600 * Scale, BackdropPixels(Scale)), new(800, 600));

        internal static byte[] BackdropPixels(int scale)
        {
            int width = 800 * scale, height = 600 * scale;
            var pixels = new byte[width * height * 4];
            Parallel.For(0, height, py =>
            {
                float y = (py + .5f) / scale;
                float top = y < 10 ? 40 * Bell((y - 4.45f) / 1.12f) : 0;
                float bottom = .69f + .31f * SmoothStep(2.63f, 8.76f, 600 - y);
                for (int px = 0; px < width; px++)
                {
                    float x = (px + .5f) / scale;
                    float light = top * SmoothStep(8, 15, 800 - x);
                    if (x < 14)
                    {
                        light *= SmoothStep(1, 7, x);
                        light += 6 * Bell((x - 5.55f) / .86f);
                        if (y < 12)
                            light += 187 * Bell((x - 1.04f * y - .67f) / 2.24f) * Bell((y + 1.66f) / 3.21f)
                                + 127 * Bell((x - 6.23f) / 1.51f) * Bell((y - 4.83f) / 1.34f);
                    }
                    float shade = Math.Min(bottom, .728f + .272f * SmoothStep(2.65f, 8.71f, 800 - x));
                    if (x < 8) shade *= .94f + .06f * SmoothStep(3, 8, x);
                    float noise = 5.5f * Grain(px, py);
                    int i = (py * width + px) * 4;
                    pixels[i] = Byte(light);
                    pixels[i + 1] = Byte((-2 + .0365f * x + .0274f * y + noise) * shade + light);
                    pixels[i + 2] = Byte((80.5f + .0443f * x + .0329f * y + noise) * shade + .91f * light);
                    pixels[i + 3] = 255;
                }
            });
            return pixels;
        }

        private static void DrawStage(byte[] pixels, int width, int height)
        {
            float halfWidth = (width - 28.7f) / 2, halfHeight = (height - 29.65f) / 2;
            Parallel.For(15 * Scale, (height - 13) * Scale, py =>
            {
                float y = (py + .5f) / Scale;
                float t = (y - 16) / (2 * halfHeight);
                var color = new Vector3(55.1f, 68.6f, 125.2f) - new Vector3(45.5f, 58.8f, 49.8f) * t
                    + new Vector3(36.6f, 31.3f, 18.3f) * MathF.Exp(-8 * t);
                var rim = Vector3.Lerp(new(138, 141, 171), new(42, 42, 98), t);
                for (int px = 13 * Scale; px < (width - 14) * Scale; px++)
                {
                    float x = (px + .5f) / Scale;
                    float d = SdRoundedBox4(x, y, 13.8f + halfWidth, 16 + halfHeight, halfWidth, halfHeight, 9, 9, 9, 9);
                    if (d >= .35f) continue;
                    var value = Vector3.Lerp(color + new Vector3(6 * Grain(px, py)), rim, SmoothStep(-1.9f, -1.2f, d));
                    value = Vector3.Lerp(value, new(0, 0, 57), SmoothStep(-.35f, .35f, d));
                    int i = (py * width * Scale + px) * 4;
                    pixels[i] = Byte(value.X);
                    pixels[i + 1] = Byte(value.Y);
                    pixels[i + 2] = Byte(value.Z);
                }
            });
        }

        internal Image Frame(string id, int width, int height, bool sharp, bool name = false, bool preview = false)
        {
            var source = preview ? Preview : name ? Name : Reference(height);
            if (sharp && !preview && !name && width == Picker.Width && height == Picker.Height)
                return OriginalSize(Picker);
            if (sharp) return ToOverlayImage(Render(width, height, source));
            if (_bitmaps.TryGetValue(id, out var cached) && cached.Size.Width == width && cached.Size.Height == height)
                return cached;
            _source ??= new SimsBitmap(content.Read("UIGraphics/Nbhd/CreateACharBack.bmp"));
            if (_source.Width != 800 || _source.Height != 600) throw new ContentError("Unexpected Create a Sim background");
            var pixels = new byte[width * height * 4];
            float radius = Lighting(source).Radius;
            for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                float edge = SdRoundedBox4(x + .5f, y + .5f, width / 2f, height / 2f, width / 2f, height / 2f,
                    radius, radius, radius, radius);
                if (edge > 0) continue;
                int sx = (int)source.X + Slice(x, width, (int)source.Width);
                int sy = (int)source.Y + Slice(y, height, (int)source.Height);
                int target = (y * width + x) * 4;
                if (!preview && x >= 10 && x < width - 10 && y >= 11 && y < height - 10)
                    pixels[target + 2] = 57;
                else
                    _source.Rgba.AsSpan((sy * _source.Width + sx) * 4, 3).CopyTo(pixels.AsSpan(target));
                pixels[target + 3] = 255;
            }
            return _bitmaps[id] = ToOverlayImage(new(width, height, pixels, new(width, height)));

            int Slice(int pos, int size, int original)
            {
                int border = preview ? 26 : 20;
                if (pos < border) return pos;
                if (pos >= size - border) return original - size + pos;
                return border + (pos - border) * (original - border * 2) / (size - border * 2);
            }
        }

        internal static Image OriginalSize(CGRect source) => ToOverlayImage(Render((int)source.Width, (int)source.Height, source));

        internal static Image SearchField(int width, int height)
        {
            int h = Math.Max(height, (int)Name.Height);
            int w = (int)Math.Round((double)width * h / height);
            return new(ToTexture(Render(w, h, Name)), new(width, height));
        }

        private static readonly LruCache<string, VectorBannerRenderer.RasterImage> ColourCache = new(8);

        internal static Image ColourWell(int width, int height, int? rgb, int? accent = null) =>
            ToOverlayImage(Render(width, height, Name, rgb: rgb, accent: accent));

        internal static VectorBannerRenderer.RasterImage PickerWell(int scale) =>
            Render((int)Picker.Width, (int)Picker.Height, Picker, scale);

        private static VectorBannerRenderer.RasterImage Render(int width, int height, CGRect source, int scale = Scale, int? rgb = null, int? accent = null)
        {
            bool preview = source == Preview;
            int minimum = preview ? SimsNative.Plugins.PlumbobUI.MinimumPreviewSize : SimsNative.Plugins.PlumbobUI.MinimumWellSize;
            ArgumentOutOfRangeException.ThrowIfLessThan(width, minimum);
            ArgumentOutOfRangeException.ThrowIfLessThan(height, minimum);
            string key = $"creation-well:{scale}:{width}:{height}:{source.X}:{source.Y}:{rgb}:{accent}";
            var cache = rgb.HasValue ? ColourCache : Cache;
            if (cache.TryGetValue(key, out var cached)) return cached;
            int pw = width * scale, ph = height * scale;
            var pixels = new byte[pw * ph * 4];
            var lighting = Lighting(source);
            Vector3? fill = rgb is int value ? new Vector3(value >> 16, value >> 8 & 255, value & 255) : null;
            var baseColour = fill ?? new Vector3(0, 0, lighting.Blue);
            var second = accent is int tone ? new Vector3(tone >> 16, tone >> 8 & 255, tone & 255) : baseColour;
            Parallel.For(0, ph, py =>
            {
                float y = (py + .5f) / scale;
                float v = Math.Min(y, height - y);
                for (int px = 0; px < pw; px++)
                {
                    float x = (px + .5f) / scale;
                    float u = Math.Min(x, width - x);
                    int i = (py * pw + px) * 4;
                    var centre = accent.HasValue
                        ? Vector3.Lerp(baseColour, second, SmoothStep(-.6f, .6f, x + .55f * y - .86f * width))
                        : baseColour;
                    if (u >= 14 && v >= 14)
                    {
                        pixels[i] = (byte)centre.X;
                        pixels[i + 1] = (byte)centre.Y;
                        pixels[i + 2] = (byte)centre.Z;
                        pixels[i + 3] = 255;
                        continue;
                    }
                    var c = Surface(u, v, x < width / 2f, y < height / 2f, lighting, fill.HasValue ? centre : null);
                    pixels[i] = Byte(c.X);
                    pixels[i + 1] = Byte(c.Y);
                    pixels[i + 2] = Byte(c.Z);
                    pixels[i + 3] = Byte(c.W * 255);
                }
            });
            if (preview) DrawStage(pixels, width, height);
            var raster = new VectorBannerRenderer.RasterImage(pw, ph, pixels, new(width, height));
            cache[key] = raster;
            return raster;
        }

        private static Vector4 Surface(float u, float v, bool left, bool top, Profile p, Vector3? fill)
        {
            float dx = Math.Max(0, p.Radius - u), dy = Math.Max(0, p.Radius - v);
            float d = MathF.Sqrt(dx * dx + dy * dy);
            float depth = p.Radius - d;
            float coverage = SmoothStep(-.2f, .8f, depth);
            if (coverage == 0) return default;
            float nx = d > 0 ? dx / d : 0, ny = d > 0 ? dy / d : 0;
            float east = left ? 0 : nx, south = top ? 0 : ny;
            float lit = Math.Min(1, east + south);
            float lip = nx * nx * (left ? p.Left : p.Right) + ny * ny * (top ? p.Top : p.Bottom);
            float inner = SmoothStep(lip - .55f, lip + .55f, depth);
            float blue = Lerp(66, p.Blue, SmoothStep(lip + 1.8f, lip + 3.7f, depth));
            var color = new Vector3(0, 0, blue);
            if (fill is { } pigment)
            {
                float shadow = (1 - SmoothStep(0, 4.5f, depth - lip)) * (.52f - .36f * lit);
                color = Vector3.Lerp(pigment, new(0, 0, 31), shadow);
            }
            float alpha = 1;
            if (inner < 1)
            {
                float light = 6 * east + 10 * south;
                float glint = !left && !top ? 139 * Bell((u - 4.6f) / 3.85f) * Bell((v - 4.2f) / 3.5f) : 0;
                float opacity = .68f - .42f * lit + glint / 205;
                var outer = Vector3.Lerp(new(0, 0, 31), new(0, 12, 54), lit);
                outer += new Vector3(light + .95f * glint, 9 * lit + glint, 3 * lit + 1.31f * glint) / opacity;
                alpha = Lerp(opacity, 1, inner);
                color = Vector3.Lerp(outer, color, inner / alpha);
            }
            if (top && v < 14)
            {
                float line = p.NameField ? 51 * Bell((v - p.BandY) / .73f) : 54 * Bell((v - p.BandY) / .81f);
                if (!p.NameField && p.Bottom != 4) line += p.SecondaryBand * Bell((v - p.BandY + 2.35f) / .7f);
                line *= SmoothStep(p.GlintX - 5, p.GlintX + 3, u);
                if (left && u < 26)
                {
                    float x = Math.Max(0, p.GlintX - u), y = p.GlintY - v;
                    float arc = MathF.Sqrt(x * x + y * y) - p.GlintRadius;
                    float along = u - v - p.Offset;
                    line += (p.NameField ? 286 : p.Bottom == 4 ? 298 : 264) * Bell(along / p.Spread) * Bell(arc / .89f)
                        + 180 * Bell((along + (p.NameField ? 1.16f : -.5f)) / 3.5f) * Bell((arc - 2.06f) / .49f);
                }
                color += new Vector3(Math.Min(240, line), Math.Min(248, line * 1.06f), line * 1.08f);
            }
            return new(color, coverage * alpha);
        }
    }
}
