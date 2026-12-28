using System.Globalization;
using System.Text.RegularExpressions;
using SimsNative.Plugins;
using Image = SimsSDL.UI.OriginalGameplayOverlay.Image;

namespace SimsSDL.UI;

public static partial class SimsVectorUiKit
{
    private static readonly ConditionalWeakTable<GameContent, Dictionary<(string, string, int), Image>> SelectorCache = new();

    internal static Image SelectorStrip(GameContent content, UIDevice device, string shape, string? glyph, bool sharp, bool deboss = true,
        PluginGlyph? drawing = null)
    {
        if (sharp && PluginSelectorFrame.RelationshipIndex(shape) is >= 0 and var filter)
            return ToOverlayImage(RenderRelationshipFilterStrip(filter));
        if (sharp && PluginSelectorFrame.InventoryIndex(shape) is >= 0 and var sort)
            return ToOverlayImage(RenderInventorySortStrip(sort));
        glyph ??= drawing?.ToString() ?? shape;
        glyph = glyph switch { "ageChild" => "child", "ageAdult" => "adult", _ => glyph };
        if (PluginSelectorFrame.IsPicker(shape) && (sharp || glyph != shape || !deboss))
            return ToOverlayImage(RenderPickerButton(shape, glyph, deboss));
        int scale = sharp ? 4 : 1;
        var cache = SelectorCache.GetOrCreateValue(content);
        if (cache.TryGetValue((shape, glyph, scale), out var cached)) return cached;
        var slot = PluginSelectorFrame.For(shape);
        Image result;
        if (!sharp && glyph == shape && !PluginSelectorFrame.IsAgeRow(shape))
        {
            var bitmap = new SimsBitmap(content.Read(slot.Resource));
            result = bitmap.Width == slot.Width * 4 && bitmap.Height == slot.Height
                ? OriginalGameplayOverlay.CreateImage(device, bitmap.Width, bitmap.Height, bitmap.Rgba, magenta: true)
                : SelectorStrip(content, device, shape, glyph, sharp: true, deboss: deboss);
        }
        else
            result = ToOverlayImage(RenderSelector(shape, slot, glyph, scale, drawing));
        cache[(shape, glyph, scale)] = result;
        return result;
    }

    private readonly record struct SelectorFace(int Width, int Height, Vector3 Arc, Vector2 Center,
        float IconWidth, float IconHeight, Vector4 Corners, Vector2 Join, Vector4 Insets = default, float ArcAdjust = 0)
    {
        internal float Distance(float x, float y)
        {
            var pad = Insets == default ? new Vector4(2, 1, 2, 2) : Insets;
            float hw = (Width - pad.X - pad.Z) * .5f, hh = (Height - pad.Y - pad.W) * .5f;
            float box = SdRoundedBox4(x, y, pad.X + hw, pad.Y + hh, hw, hh, Corners.X, Corners.Y, Corners.Z, Corners.W);
            if (Arc.Z == 0) return box;
            float dx = x - Arc.X, dy = y - Arc.Y;
            float circle = MathF.Sqrt(dx * dx + dy * dy) - Arc.Z;
            if (ArcAdjust != 0)
                circle += ArcAdjust * Bell(ArcAdjust > 0 ? (x - 27) / 14.14f : (y - 65.086f) / 6.911f);
            float progress = ArcAdjust == 0 && Arc.X < Width ? x / Width : y / Height;
            float join = Lerp(Join.X, Join.Y, SmoothStep(.25f, .75f, progress));
            float overlap = Math.Max(0, join - Math.Abs(box - circle));
            return Math.Max(box, circle) + overlap * overlap / (4 * join);
        }
    }

    private static SelectorFace SelectorGeometry(string shape, PluginSelectorFrame slot) =>
        shape switch
        {
            "addFamily" => new(slot.Width, slot.Height, default, new(53, 31.5f), 55, 35, default, default),
            "deleteFamily" => new(slot.Width, slot.Height, default, new(44.5f, 28.5f), 73, 41, default, default),
            "moveIn" => new(slot.Width, slot.Height, default, new(70, 31.5f), 121, 35, default, default),
            "addPerson" => new(slot.Width, slot.Height, new(.176f, 143.433f, 143.87f), new(46, 56),
                66, 65, new(3.97f, 4, 3.11f, 2.95f), new(1.02f, .5f), new(4, 2.976f, 2.875f, 3.125f), 1.216f),
            "deletePerson" => new(slot.Width, slot.Height, new(-14.7753f, 49.4106f, 160.4309f), new(74, 49),
                104, 74, new(3.765f, 4, 8.678f, 2.329f), new(3.516f, 3.1f), new(3, 3.016f, 2.4956f, 3), -1.0795f),
            "editPerson" => new(slot.Width, slot.Height, new(-2.419f, -45.734f, 145.626f), new(47, 42),
                68, 64, new(3.42f, 2.984f, 4, 4.586f), new(.5f, 1.74f), new(3, 2.125f, 2.97f, 3), 1.294f),
            "child" => new(slot.Width, slot.Height, new(138.949f, 138.77f, 147.449f), new(62, 53.5f),
                38, 53, new(4, 4.875f, 3.125f, 2.375f), new(2.5f, .5f)),
            "adult" => new(slot.Width, slot.Height, new(40.731f, 115.176f, 113.646f), new(28.5f, 53),
                39, 70, new(2.992f, 8.472f, 2.236f, 2.839f), new(5.014f, .894f)),
            "toddler" => new(slot.Width, slot.Height, new(114, 82, 104), new(32.4f, 46.7f),
                15, 29.2f, new(4, 4, 3, 3), new(3, 1)),
            "ageChild" => new(slot.Width, slot.Height, new(67, 101, 104), new(18.5f, 58.5f),
                14.5f, 44, new(3, 4, 3, 3), new(3, 1)),
            "ageAdult" => new(slot.Width, slot.Height, new(30, 106, 104), new(18, 54.8f),
                20, 61.5f, new(3, 4, 3, 3), new(3, 1)),
            "ageExtra" => new(slot.Width, slot.Height, new(7, 111, 109), new(20, 56.25f),
                24.5f, 60.5f, new(3, 8, 3, 3), new(3, 1)),
            "male" => new(slot.Width, slot.Height, new(145.681f, -29.025f, 148.471f), new(61, 43),
                48, 48, new(2.4f, 3.213f, 3.2f, 4.248f), new(.602f, .941f)),
            "female" => new(slot.Width, slot.Height, new(39.95f, 14.31f, 104.76f), new(29.5f, 58),
                39, 70, new(3.125f, 2.3125f, 9.1875f, 4), new(3.25f, .75f)),
            "light" => new(slot.Width, slot.Height, new(118.526f, 42.985f, 116.661f), new(28, 37.5f),
                34, 42, new(4, 3.125f, 3.125f, 10.625f), new(3.1875f, .5f)),
            "medium" => new(slot.Width, slot.Height, default, new(23, 38),
                34, 42, new(2.3125f, 3.125f, 3.9375f, 2.3125f), default),
            "dark" => new(slot.Width, slot.Height, default, new(31, 38),
                34, 42, new(3.125f, 2.3125f, 2.3125f, 3.9375f), default),
            _ => throw new ArgumentOutOfRangeException(nameof(shape))
        };

    internal static Image SelectorDeboss(string shape)
    {
        string key = $"selector-deboss:{shape}";
        if (Cache.TryGetValue(key, out var saved)) return ToOverlayImage(saved);
        var face = SelectorGeometry(shape, PluginSelectorFrame.For(shape));
        var result = RenderDeboss(face.Width, face.Height, face.Distance);
        Cache[key] = result;
        return ToOverlayImage(result);
    }

    internal static string? SelectorClip(string shape, float scale)
    {
        if (PluginSelectorFrame.IsFilter(shape)) return null;
        if (PluginSelectorFrame.IsPicker(shape))
            return CreationButton.Clip(PluginSelectorFrame.For(shape).Width, shape);
        var arc = SelectorGeometry(shape, PluginSelectorFrame.For(shape)).Arc;
        return arc.Z == 0 ? null : FormattableString.Invariant($"circle({arc.Z * scale}px at {arc.X * scale}px {arc.Y * scale}px)");
    }

    private static void AddCurve(List<float> path, float ax, float ay, float bx, float by, float x, float y)
    {
        var start = new Vector2(path[^2], path[^1]);
        var a = new Vector2(ax, ay);
        var b = new Vector2(bx, by);
        var end = new Vector2(x, y);
        for (int i = 1; i <= 16; i++)
        {
            float t = i / 16f, s = 1 - t;
            var point = start * (s * s * s) + a * (3 * s * s * t) + b * (3 * s * t * t) + end * (t * t * t);
            path.Add(point.X);
            path.Add(point.Y);
        }
    }

    internal static void CheckGlyph(PluginGlyph glyph)
    {
        if (glyph is not { Width: > 0 and <= 512, Height: > 0 and <= 512 }) throw new InvalidDataException("Invalid glyph size");
        _ = GlyphOutline(glyph.Figure);
        if (glyph.Behind != null) _ = GlyphOutline(glyph.Behind);
    }

    private static float[] GlyphOutline(string data)
    {
        var path = new List<float>();
        foreach (Match part in Regex.Matches(data, "([A-Za-z])([^A-Za-z]*)"))
        {
            var n = part.Groups[2].Value.Split([' ', ',', '\n', '\r', '\t'], StringSplitOptions.RemoveEmptyEntries)
                .Select(value => float.Parse(value, CultureInfo.InvariantCulture)).ToArray();
            var command = part.Groups[1].Value[0];
            if (n.Any(value => !float.IsFinite(value) || Math.Abs(value) > 1024) || path.Count > 8192 ||
                command == 'M' != (path.Count == 0) || (command, n.Length) is not (('M' or 'L', 2) or ('C', 6)))
                throw new InvalidDataException("A glyph is one outline of absolute M, L and C");
            if (command == 'C') AddCurve(path, n[0], n[1], n[2], n[3], n[4], n[5]);
            else path.AddRange(n);
        }
        return path.Count >= 6 ? [.. path] : throw new InvalidDataException("A glyph needs an outline");
    }

    private static float[] SelectorOutline(string glyph)
    {
        var path = new List<float>();
        void Line(float x, float y)
        {
            path.Add(x);
            path.Add(y);
        }
        void Curve(float ax, float ay, float bx, float by, float x, float y) => AddCurve(path, ax, ay, bx, by, x, y);

        switch (glyph)
        {
            case "pickerArrow":
                Line(44.9f, 13.95f);
                Curve(50.7f, 4.65f, 68.9f, 6.74f, 70.45f, 18.8f);
                Line(74.2f, 17.1f);
                Line(69.15f, 24.65f);
                Line(64.9f, 17.15f);
                Line(68.25f, 18.95f);
                Curve(67, 10.1f, 56.15f, 9.2f, 48.5f, 17.45f);
                break;
            case "familyBody":
                Line(31.95f, 28.55f);
                Line(31.95f, 27.1f);
                Curve(28.55f, 23.8f, 29, 14.1f, 34.15f, 14.1f);
                Curve(39.35f, 14.1f, 40, 23.6f, 36.6f, 27.1f);
                Line(36.6f, 28.55f);
                Curve(42.4f, 28.55f, 45.85f, 31.7f, 45.85f, 35.8f);
                Line(45.85f, 53.1f);
                Curve(45.85f, 55.8f, 41.95f, 55.8f, 41.95f, 53.1f);
                Line(41.95f, 39.05f);
                Curve(41.95f, 38.05f, 40.55f, 38.05f, 40.55f, 39.05f);
                Line(40.55f, 82.4f);
                Curve(40.55f, 86.1f, 35.35f, 86.1f, 35.35f, 82.4f);
                Line(35.35f, 56.15f);
                Curve(35.35f, 54.35f, 32.95f, 54.35f, 32.95f, 56.15f);
                Line(32.95f, 82.4f);
                Curve(32.95f, 86.1f, 27.6f, 86.1f, 27.6f, 82.4f);
                Line(27.6f, 39.05f);
                Curve(27.6f, 38.05f, 26.45f, 38.05f, 26.45f, 39.05f);
                Line(26.45f, 53.1f);
                Curve(26.45f, 55.8f, 22.55f, 55.8f, 22.55f, 53.1f);
                Line(22.55f, 35.8f);
                Curve(22.55f, 31.4f, 26.2f, 28.55f, 31.95f, 28.55f);
                break;
            case "binArrow":
                Line(44, 17.45f);
                Curve(53, 3.9f, 91.25f, 7.8f, 94.2f, 27.3f);
                Line(101.3f, 25.35f);
                Line(91.9f, 37.3f);
                Line(83.4f, 25.15f);
                Line(90.5f, 27.25f);
                Curve(88.8f, 14.35f, 62.6f, 13.95f, 52.38f, 25.1f);
                break;
            case "toddler":
                Line(10, 0);
                Curve(13.6f, 0, 14, 5.8f, 12, 8.2f);
                Line(13, 8.2f);
                Curve(15, 8.2f, 16, 9.9f, 16.3f, 11.8f);
                Line(17.3f, 17.4f);
                Curve(17.5f, 19.1f, 15.3f, 19.5f, 15, 17.8f);
                Line(14.45f, 13.9f);
                Curve(14.4f, 13.3f, 13.8f, 13.3f, 13.8f, 13.9f);
                Line(13.8f, 27.6f);
                Curve(13.8f, 29.7f, 10.9f, 29.7f, 10.9f, 27.6f);
                Line(10.9f, 21.9f);
                Curve(10.9f, 20.9f, 9.1f, 20.9f, 9.1f, 21.9f);
                Line(9.1f, 27.6f);
                Curve(9.1f, 29.7f, 6.2f, 29.7f, 6.2f, 27.6f);
                Line(6.2f, 13.9f);
                Curve(6.2f, 13.3f, 5.6f, 13.3f, 5.55f, 13.9f);
                Line(5, 17.8f);
                Curve(4.7f, 19.5f, 2.5f, 19.1f, 2.7f, 17.4f);
                Line(3.7f, 11.8f);
                Curve(4, 9.9f, 5, 8.2f, 7, 8.2f);
                Line(8, 8.2f);
                Curve(6, 5.8f, 6.4f, 0, 10, 0);
                break;
            case "child":
                Line(60, 41.6f);
                Curve(57.8f, 38.6f, 58.55f, 32, 62, 32);
                Curve(65.45f, 32, 66.1f, 38.7f, 64, 41.6f);
                Curve(67, 41.6f, 69, 43.1f, 69, 46.5f);
                Line(69, 56.15f);
                Curve(69, 57.65f, 66.8f, 57.65f, 66.8f, 56.15f);
                Line(66.8f, 47.8f);
                Curve(66.8f, 47.3f, 66.2f, 47.3f, 66.2f, 47.8f);
                Line(66.2f, 73.1f);
                Curve(66.2f, 75.65f, 62.75f, 75.65f, 62.75f, 73.1f);
                Line(62.75f, 58);
                Curve(62.75f, 57, 61.25f, 57, 61.25f, 58);
                Line(61.25f, 73.1f);
                Curve(61.25f, 75.65f, 57.8f, 75.65f, 57.8f, 73.1f);
                Line(57.8f, 47.8f);
                Curve(57.8f, 47.3f, 57.2f, 47.3f, 57.2f, 47.8f);
                Line(57.2f, 56.15f);
                Curve(57.2f, 57.65f, 55, 57.65f, 55, 56.15f);
                Line(55, 46.5f);
                Curve(55, 43.1f, 57, 41.6f, 60, 41.6f);
                break;
            case "adult":
                Line(26.25f, 33.65f);
                Line(26.25f, 32.3f);
                Curve(23.3f, 29.1f, 23.9f, 20.45f, 28.5f, 20.45f);
                Curve(33.1f, 20.45f, 33.8f, 29.1f, 30.9f, 32.3f);
                Line(30.9f, 33.65f);
                Curve(36.2f, 33.65f, 39.25f, 35.8f, 39.25f, 40);
                Line(39.25f, 56.35f);
                Curve(39.25f, 58.55f, 35.75f, 58.55f, 35.75f, 56.35f);
                Line(35.75f, 43.4f);
                Curve(35.75f, 42.55f, 34.5f, 42.55f, 34.5f, 43.4f);
                Line(34.5f, 82.95f);
                Curve(34.5f, 86.55f, 29.75f, 86.55f, 29.75f, 82.95f);
                Line(29.75f, 59);
                Curve(29.75f, 57.53f, 27.5f, 57.53f, 27.5f, 59);
                Line(27.5f, 82.95f);
                Curve(27.5f, 86.55f, 22.5f, 86.55f, 22.5f, 82.95f);
                Line(22.5f, 43.4f);
                Curve(22.5f, 42.65f, 21.5f, 42.65f, 21.5f, 43.4f);
                Line(21.5f, 56.35f);
                Curve(21.5f, 58.55f, 18, 58.55f, 18, 56.35f);
                Line(18, 40);
                Curve(18, 35.8f, 21, 33.65f, 26.25f, 33.65f);
                break;
            case "light" or "medium" or "dark":
                Line(12, 49.5f);
                Curve(12, 44.6f, 15, 40.1f, 15, 33.7f);
                Curve(15, 30.9f, 16, 25.7f, 17.4f, 23);
                Curve(18.5f, 20.9f, 20.7f, 21.6f, 20.25f, 24.2f);
                Line(19.6f, 33.1f);
                Curve(19.55f, 34.2f, 20.4f, 34.4f, 20.65f, 33.1f);
                Line(24.6f, 19.7f);
                Curve(25.45f, 17, 29.15f, 17.6f, 28.55f, 20.85f);
                Line(25.55f, 31.7f);
                Curve(25.35f, 32.65f, 26, 32.95f, 26.45f, 31.7f);
                Line(31.55f, 19.1f);
                Curve(32.65f, 16.25f, 36.35f, 17.55f, 35.3f, 20.75f);
                Line(29.95f, 33.7f);
                Curve(29.4f, 35.2f, 30.25f, 35.42f, 31, 34.1f);
                Line(38.45f, 24.3f);
                Curve(40.65f, 21.8f, 43.2f, 24.15f, 41.6f, 27);
                Curve(38.3f, 32.9f, 34.5f, 37, 32.8f, 42.8f);
                Curve(31.4f, 47.8f, 33.7f, 49.3f, 36.8f, 46.95f);
                Curve(39.2f, 45, 40.8f, 43.45f, 42.85f, 43.45f);
                Curve(45.75f, 43.45f, 45.9f, 46.25f, 42.55f, 48.15f);
                Curve(36, 52.15f, 29.2f, 56, 23.85f, 57.8f);
                Curve(22, 58.55f, 20.2f, 58.2f, 17.7f, 56.6f);
                Curve(14.55f, 54.45f, 12, 53.8f, 12, 49.5f);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(glyph));
        }
        return path.ToArray();
    }

    private sealed class SelectorSymbol
    {
        private readonly string _glyph;
        private readonly float _scale;
        private readonly Vector2 _origin;
        private readonly float[]? _distance;
        private readonly float[]? _binArrow;
        private readonly float[]? _behind;
        private readonly int _stride;
        private readonly int _resolution;

        internal SelectorSymbol(string glyph, SelectorFace face, bool original, int resolution, PluginGlyph? drawing = null)
        {
            _glyph = glyph;
            _resolution = resolution;
            _stride = face.Width * resolution;
            (Vector2 center, float width, float height) = drawing != null ? (new(drawing.Width / 2, drawing.Height / 2), drawing.Width, drawing.Height) : glyph switch
            {
                "addFamily" => (new Vector2(53, 31.5f), 55, 35),
                "deleteFamily" => (new Vector2(44.5f, 28.5f), 73, 41),
                "moveIn" => (new Vector2(70, 31.5f), 121, 35),
                "addPerson" => (new Vector2(55.8f, 52), 65, 72),
                "deletePerson" => (new Vector2(69.25f, 47.4f), 94, 76),
                "editPerson" => (new Vector2(57, 46), 70, 72),
                "child" => (new Vector2(62, 53.5f), 14, 43),
                "adult" => (new Vector2(28.625f, 53), 21.25f, 65.25f),
                "toddler" => (new Vector2(10, 14.6f), 15, 29.2f),
                "ageExtra" => (new Vector2(12, 30), 24, 60),
                "male" => (new Vector2(61, 43.5f), 48, 48),
                "female" => (new Vector2(30, 58), 39, 59),
                "light" or "medium" or "dark" => (new Vector2(28.5f, 37.75f), 33, 41),
                _ => throw new ArgumentOutOfRangeException(nameof(glyph))
            };
            if (original)
            {
                _scale = glyph is "medium" or "dark" ? 1.04f : 1;
                _origin = glyph switch { "medium" => new(-5.65f, -1.86f), "dark" => new(1.46f, -1.76f), _ => default };
            }
            else
            {
                _scale = Math.Min(face.IconWidth / width, face.IconHeight / height);
                _origin = face.Center - center * _scale;
            }
            if (PluginSelectorFrame.IsPicker(glyph))
            {
                _distance = PickerSymbol(glyph, face, _origin, _scale, resolution);
                return;
            }
            if (glyph is "male" or "female") return;
            float[] Field(string symbol, float dx = 0, float dy = 0) => Drawn(SelectorOutline(symbol), dx, dy);
            float[] Drawn(float[] outline, float dx = 0, float dy = 0)
            {
                for (int i = 0; i < outline.Length; i += 2)
                {
                    outline[i] = (outline[i] + dx) * _scale + _origin.X;
                    outline[i + 1] = (outline[i + 1] + dy) * _scale + _origin.Y;
                }
                return PanelDistanceField([outline], _stride, face.Height * resolution, resolution, 3f);
            }
            if (drawing != null)
            {
                _distance = Drawn(GlyphOutline(drawing.Figure));
                if (drawing.Behind != null) _behind = Drawn(GlyphOutline(drawing.Behind));
                return;
            }
            _distance = glyph switch
            {
                "addPerson" => Field("familyBody", 1, 2.25f),
                "editPerson" => Field("familyBody", 0, -3.55f),
                "deletePerson" => Field("familyBody"),
                _ => Field(glyph)
            };
            if (glyph == "deletePerson") _binArrow = Field("binArrow");
        }

        internal Vector2 Sample(int px, int py, bool shadow = false)
        {
            if (px < 0 || py < 0) return default;
            float softness = shadow ? .52f : .65f / _resolution;
            if (_distance != null)
            {
                float depth = _distance[py * _stride + px];
                if (PluginSelectorFrame.IsFamily(_glyph))
                {
                    float u = ((px + .5f) / _resolution - _origin.X) / _scale;
                    float v = ((py + .5f) / _resolution - _origin.Y) / _scale;
                    float detail = _glyph switch
                    {
                        "addPerson" => PersonPlus(u, v),
                        "deletePerson" => Math.Max(_binArrow![py * _stride + px] / _scale, PersonBin(u, v)),
                        _ => PersonPencil(u, v)
                    };
                    if (_glyph == "editPerson")
                    {
                        depth = .54f * _scale - Math.Abs(depth);
                        if (u > 38.8f && v > 23 && v < 33.65f || u > 43 && v > 30 && v < 50.35f) depth = -3;
                    }
                    return new(SmoothStep(-softness, softness, Math.Max(depth, detail * _scale)), 0);
                }
                if (_glyph is "medium" or "dark")
                    return new(SmoothStep(-softness, softness, depth + .38f * _scale),
                        1 - SmoothStep(-softness, softness, depth - .83f * _scale));
                float ink = SmoothStep(-softness, softness, depth);
                if (_behind != null)
                {
                    float behind = SmoothStep(-softness, softness, _behind[py * _stride + px]);
                    float shade = shadow ? 0 : .5f * SmoothStep(-1.1f, 0, depth / _scale);
                    ink = Math.Max(ink, behind * (1 - shade));
                }
                if (!shadow && _glyph is "child" or "adult")
                {
                    bool child = _glyph == "child";
                    float u = ((px + .5f) / _resolution - _origin.X) / _scale;
                    float v = ((py + .5f) / _resolution - _origin.Y) / _scale;
                    float gap = child ? (u < 62 ? 57.5f : 66.5f) : (u < 28.5f ? 22 : 35.125f);
                    float start = child ? 47.5f : 42.8f;
                    float arm = SmoothStep(start - .5f, start + .4f, v) * (1 - SmoothStep(56, child ? 57 : 58, v))
                        * (1 - SmoothStep(.7f, 1.2f, Math.Abs(u - gap)));
                    float tint = child ? .4f : .45f;
                    ink = Lerp(ink, tint + (1 - tint) * SmoothStep(-.16f, .52f, depth / _scale), arm);
                }
                return new(ink, 0);
            }
            float x = ((px + .5f) / _resolution - _origin.X) / _scale;
            float y = ((py + .5f) / _resolution - _origin.Y) / _scale;
            bool male = _glyph == "male";
            float dx = x - (male ? 56.65f : 30.04f), dy = y - (male ? 48 : 47.72f);
            float radius = MathF.Sqrt(dx * dx + dy * dy);
            float d = Math.Abs(radius - 17.53f) - 1.75f;
            if (male && dx > 8 && dy < -8)
            {
                float shaft = Math.Max(Math.Abs(x + y - 104.5f) * .7071f - 1.68f,
                    Math.Max(17 - radius, x - y - 56));
                float head = Math.Max(Math.Max(19.65f + (84.8f - x) * .37f - y, x + (y - 19.65f) * .36f - 84.8f),
                    Math.Min(80 - x, y - 24.75f));
                d = Math.Min(d, Math.Min(shaft, head));
            }
            else if (!male)
            {
                float stem = Math.Max(Math.Abs(x - 29.875f) - 1.375f, Math.Abs(y - 76.75f) - 10.75f);
                float bar = Math.Max(Math.Abs(x - 29.875f) - 5.875f, Math.Abs(y - 79.125f) - 1.375f);
                d = Math.Min(d, Math.Min(stem, bar));
            }
            return new(1 - SmoothStep(-softness, softness, d * _scale), 0);
        }
    }

    private static Vector3 SelectorBevel(SelectorFace face, string shape, float x, float y, float d)
    {
        float nx = face.Distance(x + .5f, y) - face.Distance(x - .5f, y);
        float ny = face.Distance(x, y + .5f) - face.Distance(x, y - .5f);
        float shade = SmoothStep(-.6f, .9f, nx + ny);
        float roll = 1 - SmoothStep(.45f, 5.3f, -d);
        float edge = 1 - SmoothStep(.22f, 1.12f, -d);
        float brightness = 1 - roll * (.064f + .319f * shade) - edge * .13f * (1 - shade);
        var baseColor = new Vector3(0, 96, 165) * brightness;
        float end = SmoothStep(4, 11, face.Width - x);
        float shine;
        if (PluginSelectorFrame.IsFamily(shape))
            shine = FamilyReflection(shape, face, x, y);
        else if (shape is "toddler" or "child" or "ageChild" or "ageAdult" or "ageExtra")
        {
            float radius = Vector2.Distance(new(x, y), new(face.Arc.X, face.Arc.Y));
            float peak = 42 + 155 * Bell((y - 19) / 30);
            if (shape is "ageAdult" or "ageExtra") peak = 42 + 75 * Bell((x - 8) / 15);
            shine = peak * Bell((radius - face.Arc.Z + 3.92f) / .55f) * end * SmoothStep(5, 14, face.Height - y);
        }
        else if (shape == "adult")
        {
            float radius = Vector2.Distance(new(x, y), new(face.Arc.X, face.Arc.Y));
            float peak = 42 + 71 * (1 - SmoothStep(6, 39, x));
            shine = peak * Bell((radius - face.Arc.Z + 3.67f) / .56f) * SmoothStep(5, 10, x) * end
                + 142 * Bell((x - 7.25f) / 1.1f) * Bell((y - 10.95f + .55f * (x - 7.25f)) / .89f);
        }
        else
        {
            float start = shape switch { "light" => 12.8f, "dark" or "female" => 6.85f, "medium" => 6.05f, _ => 6.5f };
            float u = x - start;
            float v = y - 4.5f;
            shine = 41 * Bell(v / .49f) * SmoothStep(-1, 1, u) * end
                + 148 * Bell(u / 1.04f) * Bell((v + .37f * u - .22f) / .79f)
                + 22 * Bell((d + 3.6f) / .64f) * Math.Max(0, -nx) * (1 - SmoothStep(4, shape == "light" ? 29 : 14, y));
        }
        return baseColor + new Vector3(shine);
    }

    private static VectorBannerRenderer.RasterImage RenderSelector(string shape, PluginSelectorFrame slot, string glyph, int scale, PluginGlyph? drawing = null)
    {
        var face = SelectorGeometry(shape, slot);
        var symbol = new SelectorSymbol(glyph, face, shape == glyph && !PluginSelectorFrame.IsAgeRow(shape), scale, drawing);
        int width = slot.Width * scale, height = slot.Height * scale;
        var rgba = new byte[width * height * 16];
        Vector3[] ink = [new(204, 211, 216), new(0, 255, 255), new(255), new(93, 154, 198)];
        if (PluginSelectorFrame.IsFamily(glyph) || PluginSelectorFrame.IsPicker(glyph)) ink[3] = new(96, 155, 199);
        Vector3[] fill = glyph switch
        {
            "medium" => [new(92, 123, 146), new(0, 144, 164), new(115, 144, 165), new(41, 122, 180)],
            "dark" => [new(48, 64, 76), new(0, 0, 255), new(78, 96, 111), new(27, 96, 147)],
            _ => ink
        };
        Parallel.For(0, height, py =>
        {
            for (int px = 0; px < width; px++)
            {
                float x = (px + .5f) / scale, y = (py + .5f) / scale;
                float d = face.Distance(x, y);
                if (d * scale > .5f) continue;
                float alpha = Math.Clamp(.5f - d * scale, 0, 1);
                var color = d < -7 ? new Vector3(0, 96, 165) : SelectorBevel(face, shape, x, y, d);
                var mask = symbol.Sample(px, py);
                float shadow = symbol.Sample(px - scale, py - scale, shadow: true).X;
                for (int state = 0; state < 4; state++)
                {
                    int shift = state == 1 ? 2 * scale : 0;
                    if (px + shift >= width || py + shift >= height) continue;
                    float a = alpha;
                    if (shift > 0 && d > -4)
                    {
                        float clip = face.Distance(x + 2, y + 2);
                        if (shape == "addPerson") clip = Math.Max(clip, (x - y - 59.95f) * .707107f);
                        if (shape == "deletePerson")
                            clip = Math.Max(clip, Vector2.Distance(new(x + 2, y + 2), new(-26.545f, 48.74f)) - 171.869f);
                        a = Math.Min(alpha, Math.Clamp(.5f - clip * scale, 0, 1));
                    }
                    var baseColor = state == 3 ? color : color * (1 - shadow);
                    var rgb = Vector3.Lerp(baseColor, Vector3.Lerp(fill[state], ink[state], mask.Y), mask.X);
                    int offset = ((py + shift) * width * 4 + state * width + px + shift) * 4;
                    rgba[offset] = Byte(rgb.X);
                    rgba[offset + 1] = Byte(rgb.Y);
                    rgba[offset + 2] = Byte(rgb.Z);
                    rgba[offset + 3] = Byte(255 * a);
                }
            }
        });
        return new(width * 4, height, rgba, new(slot.Width * 4, slot.Height));
    }

    internal static bool SelectorContains(Image strip, CGRect rect, CGPoint point)
    {
        if (!rect.Contains(point)) return false;
        int width = strip.Texture.Width / 4, height = strip.Texture.Height;
        int x = (int)((point.X - rect.X) * width / rect.Width);
        int y = (int)((point.Y - rect.Y) * height / rect.Height);
        return (uint)x < width && (uint)y < height && strip.Texture.Pixels[(y * width * 4 + x) * 4 + 3] >= 128;
    }
}
