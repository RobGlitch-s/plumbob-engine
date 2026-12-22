using SimsNative.Plugins;
using Image = SimsSDL.UI.OriginalGameplayOverlay.Image;
using Part = SimsSDL.UI.OriginalGameplayOverlay.Part;

namespace SimsSDL.UI;

public static partial class SimsVectorUiKit
{
    internal sealed class CreationButton
    {
        private const int Height = PlumbobUI.CreationButtonHeight;
        private const int Scale = 4;
        private const int Cap = 45;
        private readonly GameContent _content;
        private readonly UIDevice _device;
        private readonly SimsBitmapFont[] _fonts;
        private readonly Dictionary<int, Image> _original = new();
        private readonly Dictionary<(string, int, int, bool), Image> _captions = new();
        private SimsBitmap? _sheet;

        internal CreationButton(GameContent content, UIDevice device, params SimsBitmapFont[] fonts)
        {
            _content = content;
            _device = device;
            _fonts = fonts.Length > 0 ? fonts : new[] { "12", "10", "09", "08" }
                .Select(size => new SimsBitmapFont(content.Read($"UIGraphics/Fonts/variablesans_{size}.ffn"))).ToArray();
        }

        internal bool Contains(CGRect rect, CGPoint point) => rect.Contains(point) &&
            SelectorContains(Strip((int)rect.Width, SimsBitmapFont.SharpTextEnabled), rect, point);

        internal (Part Face, Part Label) Draw(CGRect rect, string caption, int state)
        {
            bool sharp = SimsBitmapFont.SharpTextEnabled;
            int width = (int)rect.Width;
            var face = ClassicUi.Frame(Strip(width, sharp), rect, state);
            var key = (caption, width, state, sharp);
            if (!_captions.TryGetValue(key, out var label))
            {
                int span = width - 2 * PlumbobUI.ButtonMetrics(ButtonSize.Large).Inset;
                var font = _fonts.FirstOrDefault(f => f.TextWidth(caption) <= span) ?? _fonts[^1];
                var text = ClassicUi.FitLine(font, caption, span);
                (byte, byte, byte) color = state switch
                {
                    1 => (0, 255, 255),
                    2 => (255, 255, 255),
                    3 => (64, 93, 95),
                    _ => (195, 205, 205)
                };
                label = OriginalGameplayOverlay.CreateImage(_device, font.RasterizeHiDpi(text, color));
                if (_captions.Count >= 128) _captions.Clear();
                _captions[key] = label;
            }
            double shift = state == 1 ? 2 : 0;
            return (face, new(label, new(rect.MidX - label.Size.Width / 2 + shift,
                rect.MidY - label.Size.Height / 2 + shift, label.Size.Width, label.Size.Height)));
        }

        internal Image Strip(int width, bool sharp)
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(width, Cap * 2 + 1);
            if (sharp) return ToOverlayImage(Render(width));
            if (_original.TryGetValue(width, out var cached)) return cached;
            _sheet ??= new SimsBitmap(_content.Read("UIGraphics/Nbhd/NbhdTileBtn.bmp"));
            const int frame = Cap * 2 + 1;
            if (_sheet.Width != frame * 4 || _sheet.Height != Height)
                throw new ContentError("Unexpected creation button dimensions");
            var pixels = new byte[width * 4 * Height * 4];
            for (int row = 0; row < Height * 4; row++)
            for (int x = 0; x < width; x++)
            {
                int sx = Math.Min(x, Cap) + Math.Max(0, x - (width - Cap - 1));
                _sheet.Rgba.AsSpan((row * frame + sx) * 4, 4).CopyTo(pixels.AsSpan((row * width + x) * 4));
            }
            return _original[width] = OriginalGameplayOverlay.CreateImage(_device, width * 4, Height, pixels, magenta: true);
        }

        private enum Layer { Socket, Face, Reflection }

        private static float[] Outline(int width, Layer layer, string? picker)
        {
            bool squareLeft = picker is "deleteFamily" or "moveIn";
            bool squareRight = picker is "addFamily" or "deleteFamily";
            float extra = width - (picker == "moveIn" ? 92.5f : 91);
            var points = new List<float>();
            void Line(float x, float y)
            {
                points.Add(x);
                points.Add(y);
            }
            void Curve(float ax, float ay, float bx, float by, float x, float y)
            {
                var start = new Vector2(points[^2], points[^1]);
                for (int i = 1; i <= 32; i++)
                {
                    float t = i / 32f, u = 1 - t;
                    var p = start * (u * u * u) + new Vector2(ax, ay) * (3 * u * u * t)
                        + new Vector2(bx, by) * (3 * u * t * t) + new Vector2(x, y) * (t * t * t);
                    Line(p.X, p.Y);
                }
            }

            if (squareLeft)
            {
                if (layer == Layer.Reflection)
                {
                    Line(5.75f, 6.71f);
                    Line(5.75f, 61.6f);
                }
                else
                {
                    float x = layer == Layer.Face ? 2.65f : -.4f;
                    float top = layer == Layer.Face ? 4 : 1;
                    float bottom = layer == Layer.Face ? 58.6f : 62;
                    Line(x + 4, top);
                    Curve(x + 1, top, x, top + 1, x, top + 4);
                    Line(x, bottom - 4);
                    Curve(x, bottom - 1, x + 1, bottom, x + 4, bottom);
                }
            }
            else if (layer == Layer.Socket)
            {
                Line(38.9f, 1);
                Curve(26.5f, 1, 0, 28.63f, 0, 47);
                Curve(0, 56, 6, 62, 13, 62);
            }
            else if (layer == Layer.Face)
            {
                Line(42.47f, 4);
                Curve(28, 4, 4, 32.72f, 4, 47);
                Curve(4, 55, 10, 58.6f, 15, 58.6f);
            }
            else
            {
                Line(43.56f, 6.71f);
                Curve(30.63f, 6.71f, 7.5f, 32.74f, 7.5f, 47);
                Line(7.5f, 61.6f);
            }

            if (squareRight)
            {
                float x = layer == Layer.Face ? width - (picker == "addFamily" ? 3 : 2.4f)
                    : width - (picker == "addFamily" ? 1 : 0);
                float top = layer switch { Layer.Face => 4, Layer.Reflection => 6.71f, _ => 1 };
                float bottom = layer switch { Layer.Face => 58.6f, Layer.Reflection => 61.6f, _ => 62 };
                float radius = layer == Layer.Face ? 3 : 6;
                Line(x - radius, bottom);
                Curve(x - radius * .45f, bottom, x, bottom - radius * .45f, x, bottom - radius);
                Line(x, top + radius);
                Curve(x, top + radius * .45f, x - radius * .45f, top, x - radius, top);
            }
            else if (layer == Layer.Socket)
            {
                Line(extra + 52.16f, 62);
                Curve(extra + 57.4f, 62, extra + 91.6f, 38, extra + 91.6f, 15);
                Curve(extra + 91.6f, 5, extra + 89, 1, extra + 81, 1);
            }
            else if (layer == Layer.Face)
            {
                Line(extra + 45.08f, 58.6f);
                Curve(extra + 62.77f, 58.6f, extra + 88, 27.44f, extra + 88, 15);
                Curve(extra + 88, 6, extra + 85, 4, extra + 75, 4);
            }
            else
            {
                Line(extra + 47, 61.6f);
                Curve(extra + 62.1f, 61.6f, extra + 91.6f, 28, extra + 91.6f, 14);
                Line(extra + 91.6f, 6.71f);
            }
            if (picker != null)
                for (int i = 1; i < points.Count; i += 2) points[i]--;
            return points.ToArray();
        }

        internal static string Clip(int width, string? picker = null)
        {
            var path = Outline(width, Layer.Socket, picker);
            return "polygon(" + string.Join(",", Enumerable.Range(0, path.Length / 2).Select(i =>
                FormattableString.Invariant($"{100 * path[i * 2] / width:F2}% {100 * path[i * 2 + 1] / Height:F2}%"))) + ")";
        }

        internal static VectorBannerRenderer.RasterImage Render(int width, string? picker = null, bool deboss = true)
        {
            bool squareLeft = picker is "deleteFamily" or "moveIn";
            bool squareRight = picker is "addFamily" or "deleteFamily";
            string key = $"creation-button:{width}:{picker}:{deboss}";
            if (Cache.TryGetValue(key, out var cached)) return cached;
            int w = width * Scale, h = Height * Scale;
            var socket = PanelDistanceField([Outline(width, Layer.Socket, picker)], w, h, Scale, 8);
            var face = PanelDistanceField([Outline(width, Layer.Face, picker)], w, h, Scale, 8);
            var reflection = PanelDistanceField([Outline(width, Layer.Reflection, picker)], w, h, Scale, 5);
            var pixels = new byte[w * 4 * h * 4];
            Parallel.For(0, h, py =>
            {
                float y = (py + .5f) / Scale;
                for (int px = 0; px < w; px++)
                {
                    int i = py * w + px;
                    float depth = socket[i];
                    if (depth < -.125f) continue;
                    float x = (px + .5f) / Scale;
                    float right = width - x;
                    float east = squareRight ? SmoothStep(10, 5, right) : SmoothStep(53, 38, right);
                    float south = SmoothStep(44, 58, y);
                    float dark = Math.Max(south, east * SmoothStep(5, 23, y));
                    float glint = 240 * Bell(reflection[i] / .49f) * SmoothStep(10, 36, y)
                        * SmoothStep(50, 37, right) * SmoothStep(63, 53, y);
                    if (squareRight)
                    {
                        float dx = right - (picker == "addFamily" ? 7 : 6);
                        float dy = y - 54.6f;
                        float arc = MathF.Sqrt(MathF.Min(0, dx) * MathF.Min(0, dx) + MathF.Max(0, dy) * MathF.Max(0, dy));
                        glint = SmoothStep(9, 4, right) * Bell((arc - 5.57f) / .55f) * (picker == "addFamily" ? 231 * Bell((y - 58.5f) / 1.4f)
                            : 274 * Bell((y - 56.9f) / 2.05f));
                    }
                    var rim = Vector3.Lerp(new(0, 10, 46), new(0, 26, 108), dark);
                    rim += new Vector3(0, 7, 19) * SmoothStep(33, 45, x) * SmoothStep(10, 3, y);
                    rim += new Vector3(0, 14, 53) * Bell(depth / 1.16f) * (1 - dark);
                    rim += new Vector3(10, 14, 28) * east * SmoothStep(8, 24, y);
                    if (squareLeft) rim += new Vector3(0, 5, 14) * SmoothStep(10, 1, x);
                    rim += new Vector3(glint, glint, glint);
                    for (int state = 0; state < 2; state++)
                    {
                        int offset = state * 2 * Scale;
                        int j = i - offset * (w + 1);
                        float d = px < offset || py < offset ? -8 : face[j];
                        float edge = Math.Min(face[i], d);
                        if (state == 1)
                        {
                            float join = Math.Max(0, 3.2f - Math.Abs(face[i] - d));
                            edge -= join * join / 12.8f;
                        }
                        float coverage = SmoothStep(-.5f, .5f, edge);
                        var color = rim;
                        if (coverage > 0)
                        {
                            float u = x - state * 2, v = y - state * 2;
                            float shade = Math.Max(SmoothStep(39, 57, v), east * SmoothStep(2, 18, v));
                            float bevel = 1 - .5f * shade * (1 - SmoothStep(-.25f, 5.35f, d));
                            float line = reflection[j];
                            float peak = Lerp(75, 265, SmoothStep(44, 36, u)) * SmoothStep(48, 9, v);
                            float light = peak * Bell(line / .74f) * SmoothStep(10, 15, width - u)
                                * SmoothStep(48, 39, v);
                            if (squareLeft)
                            {
                                float cx = picker == "moveIn" ? 7.12f : 6.72f;
                                float dx = u - cx, dy = v - 6.21f;
                                float end = width - u - (squareRight ? 0 : 5);
                                light = 73 * Bell((v - 5.77f) / .59f) * SmoothStep(5, 9, u) * SmoothStep(7, 12, end)
                                    + 210 * Bell(dx / 1.17f) * Bell((dy + .52f * dx) / .84f)
                                    + 25 * Bell((u - 5.65f) / .57f) * SmoothStep(17, 7, v);
                            }
                            else if (squareRight)
                                light = peak * Bell(line / Lerp(.74f, .61f, SmoothStep(38, 45, u))) * SmoothStep(7, 13, width - u) * SmoothStep(48, 39, v);
                            var blue = new Vector3(0, picker == null ? 95 : 96, 165) * bevel + new Vector3(light, .96f * light, .91f * light);
                            color = deboss ? Vector3.Lerp(rim, blue, coverage) : blue;
                        }
                        int dst = (py * w * 4 + state * w + px) * 4;
                        pixels[dst] = Byte(color.X);
                        pixels[dst + 1] = Byte(color.Y);
                        pixels[dst + 2] = Byte(color.Z);
                        pixels[dst + 3] = Byte(255 * (deboss ? Math.Clamp(.5f + depth * Scale, 0, 1) : coverage));
                    }
                }
                var normal = pixels.AsSpan(py * w * 16, w * 4);
                normal.CopyTo(pixels.AsSpan((py * 4 + 2) * w * 4));
                normal.CopyTo(pixels.AsSpan((py * 4 + 3) * w * 4));
            });
            var result = new VectorBannerRenderer.RasterImage(w * 4, h, pixels, new(width * 4, Height));
            Cache[key] = result;
            return result;
        }
    }
}
