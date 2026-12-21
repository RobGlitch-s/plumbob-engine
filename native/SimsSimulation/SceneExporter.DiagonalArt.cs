using System.Buffers;
using System.Collections.Concurrent;
using System.Numerics;
using SimsEngine.Content;
using SimsEngine.Formats;

namespace SimsSimulation;

internal static partial class SceneExporter
{
    [Flags]
    internal enum MountJoin { None = 0, Left = 1, Right = 2 }

    private const int WallHalfThickness = 8;
    internal sealed record WallArtView(byte[] Color, byte[] Depth, int Width = DiagonalWidth);
    private readonly record struct WallArtKey(IffFile File, uint Guid, ushort Group, int View, MountJoin Joins,
        int Direction, int OtherDirection, int Zoom, int OtherZoom, string Variant);
    private static readonly ConcurrentDictionary<WallArtKey, WallArtView> wallArtViews = new();
    private static readonly Queue<WallArtKey> wallArtOrder = new();

    private static float ViewSupport(ReadOnlySpan<WallSample> view, int i, Vector4 color)
    {
        var support = 1;
        var x = i % DiagonalWidth;
        for (var dy = -1; dy <= 1; dy++)
        for (var dx = -1; dx <= 1; dx++)
        {
            var j = i + dy * DiagonalWidth + dx;
            if (j == i || (uint)(x + dx) >= DiagonalWidth || (uint)j >= view.Length) continue;
            ref readonly var neighbor = ref view[j];
            if (neighbor.Weight < 0.1f || Math.Abs(neighbor.Relief - view[i].Relief) > 3) continue;
            if (Vector4.DistanceSquared(neighbor.Color / neighbor.Weight, color) < 3 * 28 * 28) support++;
        }
        return support;
    }

    internal static Vector4 BlendWallViews(Vector4 selected, Vector4 a, Vector4 b,
        float depthDelta, float weightA, float weightB, float primaryShare)
    {
        if (Math.Abs(depthDelta) >= 4 || Math.Abs(a.W - b.W) >= 48 || Math.Min(a.W, b.W) < 64)
            return selected;
        var delta = a - b;
        var chroma = Math.Abs(delta.X - delta.Y) + Math.Abs(delta.Y - delta.Z);
        var agreement = Math.Clamp(4 - Math.Abs(depthDelta), 0, 1) *
                        Math.Clamp(2 - chroma / 32, 0, 1);
        var left = primaryShare * Math.Min(weightA, 1);
        var right = (1 - primaryShare) * Math.Min(weightB, 1);
        if (left + right <= 0) return selected;
        var mixed = Vector4.Lerp(a, b, right / (left + right));
        return Vector4.Lerp(selected, mixed, agreement) with { W = selected.W };
    }

    private struct WallSample
    {
        public Vector4 Color;
        public float Relief;
        public float Weight;
        public bool Surface;

        private float underDepth;
        private uint underColor;

        private void KeepBehind(Vector4 color, float relief)
        {
            if (underColor != 0 && relief <= underDepth) return;
            underDepth = relief;
            underColor = (uint)color.X | (uint)color.Y << 8 | (uint)color.Z << 16 | (uint)color.W << 24;
        }

        public void RestoreSurface()
        {
            if (Weight >= 0.2f || underColor >> 24 < 240 || Relief - underDepth > 4) return;
            Color = new Vector4(underColor & 255, (underColor >> 8) & 255, (underColor >> 16) & 255, underColor >> 24);
            Weight = 1;
            Relief = underDepth;
            Surface = true;
        }

        public readonly WallSample ResolveEdge(in WallSample other)
        {
            if (underColor >> 24 < 240 || Surface || Weight >= 0.5f || !other.Surface ||
                Math.Abs(underDepth - other.Relief) > 1.5f) return this;
            var back = new Vector4(underColor & 255, (underColor >> 8) & 255,
                (underColor >> 16) & 255, underColor >> 24);
            var alpha = Color.W / 255;
            var background = back.W * (1 - alpha) / 255;
            var total = alpha + background;
            if (total <= 0) return this;
            var result = (Color * (alpha / Weight) + back * background) / total;
            result.W = total * 255;
            return new WallSample { Color = result, Weight = 1, Relief = underDepth, Surface = true };
        }

        public void SetSurface(Vector4 color, float relief)
        {
            if (Weight > 0 && Relief > relief + (Surface ? 0 : 1.5f))
            {
                if (Relief > relief + 1.5f) KeepBehind(color, relief);
                return;
            }
            if (Surface && relief > Relief + 1.5f) KeepBehind(Color, Relief);
            Color = color;
            Relief = relief;
            Weight = 1;
            Surface = true;
        }

        public void AddVertex(Vector4 color, float relief, float coverage)
        {
            if (coverage <= 0 || Weight > 0 && relief < Relief - 1.5f) return;
            if (Surface && relief <= Relief + 1.5f) return;
            if (relief > Relief + 1.5f)
            {
                if (Surface) KeepBehind(Color, Relief);
                Weight = 0;
                Color = default;
                Surface = false;
            }
            Relief = Weight == 0 ? relief : Math.Max(Relief, relief);
            Color += color * coverage;
            Weight += coverage;
        }
    }

    private static string MountVariant(ObjectEntry entry, short[]? flags)
    {
        if (entry.Definition[ObjdField.NumDynamicSprites] == 0 || flags is not { Length: > 0 }) return "";
        return string.Create(flags.Length, flags, static (s, values) =>
        {
            for (var i = 0; i < values.Length; i++) s[i] = values[i] == 0 ? '0' : '1';
        });
    }

    private static bool IsWallOpening(int style) => style is 3 or 5 or 6 or 15 or 22 or 23;

    internal static WallArtView? DiagonalArt(ObjectEntry entry, ushort groupId, DrawGroupImage? image,
        DrawGroupImage? other, int view, short[]? flags = null, MountJoin joins = MountJoin.None)
    {
        var wide = joins != MountJoin.None;
        var paired = image is { Sprites.Count: > 0 } && other is { Sprites.Count: > 0 };
        var key = new WallArtKey(entry.File, entry.Guid, groupId, view, joins, image?.Direction ?? -1,
            other?.Direction ?? -1, image?.Zoom ?? -1, other?.Zoom ?? -1, MountVariant(entry, flags));
        if (wallArtViews.TryGetValue(key, out var cached)) return cached;
        var definition = entry.Definition;
        var dynamicBase = definition[ObjdField.DynamicSpritesBaseId];
        var dynamicCount = definition[ObjdField.NumDynamicSprites];
        var second = other is { Sprites.Count: > 0 } && (view == 2 || image is not { Sprites.Count: > 0 });
        var source = second ? other : image;
        if (source is not { Sprites.Count: > 0 }) return null;
        var opening = IsWallOpening(definition[ObjdField.WallStyle]);
        WallArtView? result = null;
        var fitted = false;
        var closedDoor = view == 4 && !wide && paired && definition[ObjdField.WallStyle] == 23 &&
            groupId == definition[ObjdField.BaseGraphic] && source.Sprites.Count == 1;
        var passage = false;
        var asymmetric = false;
        for (var i = 0; i < source.Sprites.Count; i++)
        {
            var part = source.Sprites[i];
            if (!DynamicSpriteVisible(part.SpriteId, dynamicBase, dynamicCount, flags)) continue;
            DrawGroupSprite? pair = null;
            if (view is 0 or 4 && !second && other != null && other.Sprites.Count == source.Sprites.Count &&
                DynamicSpriteVisible(other.Sprites[i].SpriteId, dynamicBase, dynamicCount, flags))
                pair = other.Sprites[i];
            var layer = RenderArtLayer(entry.File, part, pair, source.Zoom, other?.Zoom ?? source.Zoom,
                second ? -1 : 1, view, opening, i == 0, joins, out var sheet, closedDoor,
                definition[ObjdField.MasterId] != 0, source.Sprites.Count == 1);
            if (layer is null) continue;
            fitted |= sheet;
            if (opening && !wide && view == 4 && i == 0 && !sheet)
            {
                var plane = new float[layer.Depth.Length];
                var ramp = WallDepthConfig[2];
                for (var j = 0; j < plane.Length; j++)
                    plane[j] = ramp[2] + ramp[4] * (j / DiagonalWidth) - layer.Depth[j];
                passage = closedDoor && pair is { } alt && part.SpriteId == alt.SpriteId && part.Frame == alt.Frame &&
                    ((part.Flags ^ alt.Flags) & 1) != 0 && OpenPassage(layer);
                asymmetric = !closedDoor && paired && HasStraightAndCurvedEdges(layer);
                if (!passage && !asymmetric) RectifyOpening(layer.Color, plane);
                for (var j = 0; j < plane.Length; j++)
                    layer.Depth[j] = (byte)(ramp[2] + ramp[4] * (j / DiagonalWidth) - 5);
            }
            if (result == null) result = layer;
            else
            {
                var closed = view == 4 && !wide && i == 1 && groupId == definition[ObjdField.BaseGraphic];
                if (closed) FitFrontPanel(result, layer, opening);
                OverlayArt(result, layer, opening && closed);
                if (closed && opening)
                {
                    CloseArtGaps(result.Color, result.Depth, 1);
                    CloseArtGaps(result.Color, result.Depth, DiagonalWidth);
                }
            }
        }
        if (result == null) return null;
        if (!fitted && paired && entry.File.Find(ResourceType.Dgrp, groupId) is { } groupChunk)
        {
            var group = CachedGroup(entry.File, groupChunk);
            var reversed = image!.Direction == 1;
            var backLeft = MountImage(group, reversed ? 4 : 0);
            var backRight = MountImage(group, reversed ? 2 : 6);
            CompleteWallSurfaces(entry, result, backLeft, backRight, flags, view, joins);
        }
        if (passage) TrimPassage(result);
        if (fitted || view == 4 && (wide || !opening && paired)) RestoreCoverage(result.Color, fitted);
        if (view is 2 or 6) result = SealMountProfile(result, view, opening);
        else if (!passage && !asymmetric && !fitted && opening && !wide && paired && HasGlazing(result) &&
                 DiagonalArt(entry, groupId, null, other, view, flags) is { } alternate)
            AlignGlazing(result, alternate);
        if (wide && view == 4) FilterCrossbarEdges(result);
        if (view == 4 && !opening && paired) CompleteShelfBack(result);
        if (!fitted) RefineWallCoverage(result);
        if (view is 0 or 4 && opening && !closedDoor && !fitted && source.Sprites.Count == 1 &&
            (!wide || joins == (MountJoin.Left | MountJoin.Right))) StraightenBars(result);
        RefineWallMatte(result, joins, !opening && definition[ObjdField.MasterId] != 0, view);
        lock (wallArtOrder)
        {
            if (wallArtViews.TryGetValue(key, out cached)) return cached;
            if (wallArtOrder.Count == 128) wallArtViews.TryRemove(wallArtOrder.Dequeue(), out _);
            wallArtOrder.Enqueue(key);
            wallArtViews[key] = result;
        }
        return result;
    }

    private static bool HasStraightAndCurvedEdges(WallArtView panel)
    {
        Span<int> left = stackalloc int[DiagonalHeight];
        Span<int> right = stackalloc int[DiagonalHeight];
        var n = 0;
        for (var y = 0; y < DiagonalHeight; y++)
        {
            var row = y * DiagonalWidth;
            var a = 0;
            var b = DiagonalWidth - 1;
            while (a <= b && panel.Color[(row + a) * 4 + 3] < 128) a++;
            while (a < b && panel.Color[(row + b) * 4 + 3] < 128) b--;
            if (b - a < 12) continue;
            left[n] = a;
            right[n++] = b;
        }
        if (n < 24) return false;
        var mid = n / 2;
        var top = n / 12;
        var bottom = n - 1 - top;
        var span = right[mid] - left[mid];
        var inset = Math.Max(10, span / 6);
        var curvedLeft = Math.Min(left[top], left[bottom]) - left[mid] >= inset;
        var curvedRight = right[mid] - Math.Max(right[top], right[bottom]) >= inset;
        if (curvedLeft == curvedRight) return false;
        var edge = curvedLeft ? right : left;
        var stable = 0;
        for (var i = 0; i < n; i++)
            if (Math.Abs(edge[i] - edge[mid]) <= 3) stable++;
        return stable * 10 >= 9 * n;
    }

    private static bool OpenPassage(WallArtView panel)
    {
        for (var y = DiagonalHeight / 2; y < DiagonalHeight; y++)
        for (var x = DiagonalWidth / 2 - 8; x < DiagonalWidth / 2 + 8; x++)
            if (panel.Color[(y * DiagonalWidth + x) * 4 + 3] >= 128) return false;
        return true;
    }

    private static void TrimPassage(WallArtView panel)
    {
        const int half = DiagonalWidth / 2;
        var pixels = panel.Color;
        Span<int> edges = stackalloc int[DiagonalHeight];
        for (var step = -1; step <= 1; step += 2)
        {
            var start = step > 0 ? 0 : DiagonalWidth - 1;
            var top = DiagonalHeight;
            while (top > 0 && pixels[((top - 1) * DiagonalWidth + half) * 4 + 3] < 128)
            {
                var row = --top * DiagonalWidth + start;
                var longest = 0;
                var run = 0;
                edges[top] = half;
                for (var x = 0; x < half; x++)
                {
                    if (pixels[(row + step * x) * 4 + 3] < 128) run = 0;
                    else if (++run > longest && run >= 4)
                    {
                        longest = run;
                        edges[top] = x + 1;
                    }
                }
            }
            for (var y = top; y < DiagonalHeight; y++)
            {
                var edge = edges[y];
                for (var d = 1; d <= 2 && y - d >= top && y + d < DiagonalHeight; d++)
                    edge = Math.Min(edge, Math.Max(edges[y - d], edges[y + d]));
                var row = y * DiagonalWidth + start;
                for (var x = edge; x < half; x++) pixels[(row + step * x) * 4 + 3] = 0;
            }
        }
    }

    private static bool HasInteriorGap(byte[] rgba)
    {
        for (var y = 1; y < DiagonalHeight - 1; y++)
        {
            var previous = -DiagonalWidth;
            for (var x = 0; x < DiagonalWidth; x++)
            {
                if (rgba[(y * DiagonalWidth + x) * 4 + 3] < 128) continue;
                if (x - previous is >= 2 and <= 8) return true;
                previous = x;
            }
        }
        return false;
    }

    private static void CompleteWallSurfaces(ObjectEntry entry, WallArtView output, DrawGroupImage? left,
        DrawGroupImage? right, short[]? flags, int view, MountJoin joins)
    {
        var area = output.Depth.Length;
        var front = view is 0 or 4;
        if (left == null && right == null) return;
        if (joins == MountJoin.None && view != 0 && !HasInteriorGap(output.Color)) return;
        var storage = ArrayPool<WallSample>.Shared.Rent(front ? area * 2 : area);
        try
        {
            bool Back(DrawGroupImage? source, int sign, Span<WallSample> samples, Span<int> levels = default, int plane = -1)
            {
                if (source == null) return false;
                var valid = false;
                foreach (var part in source.Sprites)
                {
                    if (!DynamicSpriteVisible(part.SpriteId, entry.Definition[ObjdField.DynamicSpritesBaseId],
                        entry.Definition[ObjdField.NumDynamicSprites], flags)) continue;
                    valid |= ProjectArt(entry.File, part, source.Zoom, sign, view, samples,
                        rear: true, joined: joins != MountJoin.None, elevation: plane, levels: levels);
                }
                return valid;
            }

            storage.AsSpan(0, front ? area * 2 : area).Clear();
            var a = storage.AsSpan(0, area);
            var b = front ? storage.AsSpan(area, area) : default;
            Span<int> levels = !front && joins != MountJoin.None ? stackalloc int[DiagonalHeight] : default;
            levels.Clear();
            var haveA = Back(view == 6 ? right : left, view == 6 ? -1 : 1, a, levels);
            var haveB = front && Back(right, -1, b);
            if (front && joins != MountJoin.None && (haveA || haveB))
                RepairRepeatedRows(output.Color, output.Depth, a, b, joins, view == 0);
            if (view == 0)
            {
                if (haveA || haveB)
                {
                    CompleteRecess(output, a, b);
                    JoinRecessedRails(output, a, b);
                }
                return;
            }
            if (!haveA || front && !haveB) return;
            var color = output.Color;
            var depth = output.Depth;
            for (var y = 1; y < DiagonalHeight - 1; y++)
            {
                var row = y * DiagonalWidth;
                var first = view == 2 ? WallHalfThickness : 0;
                var last = DiagonalWidth - 1 - (view == 6 ? WallHalfThickness : 0);
                while (first <= last && color[(row + first) * 4 + 3] < 128) first++;
                while (last > first && color[(row + last) * 4 + 3] < 128) last--;
                for (var x = first + 1; x < last; x++)
                {
                    var i = row + x;
                    if (color[i * 4 + 3] >= 128 || a[i].Weight < 0.35f) continue;
                    if (view == 4 && (b[i].Weight < 0.35f || Math.Abs(a[i].Relief - b[i].Relief) > 5)) continue;
                    if (view == 4)
                    {
                        var above = i - DiagonalWidth;
                        var below = i + DiagonalWidth;
                        while (above >= 0 && i - above <= 4 * DiagonalWidth && color[above * 4 + 3] < 128) above -= DiagonalWidth;
                        while (below < area && below - i <= 4 * DiagonalWidth && color[below * 4 + 3] < 128) below += DiagonalWidth;
                        if (above < 0 || below >= area || below - above > 5 * DiagonalWidth) continue;
                    }
                    var l = i - 1;
                    var r = i + 1;
                    while (i - l <= 6 && l > row + first && color[l * 4 + 3] < 128) l--;
                    while (r - i <= 6 && r < row + last && color[r * 4 + 3] < 128) r++;
                    if (r - l > 8 || Math.Abs(depth[l] - depth[r]) > 5 ||
                        color[l * 4 + 3] < 128 || color[r * 4 + 3] < 128) continue;
                    for (var c = 0; c < 4; c++)
                        color[i * 4 + c] = (byte)(((r - i) * color[l * 4 + c] + (i - l) * color[r * 4 + c]) / (r - l));
                    depth[i] = (byte)((depth[l] + depth[r]) / 2);
                }
            }
            if (!levels.IsEmpty)
            {
                var plane = DominantElevation(levels);
                if (plane < 0) return;
                a.Clear();
                levels.Clear();
                Back(view == 6 ? left : right, view == 6 ? 1 : -1, a, levels, plane);
                if (DominantElevation(levels) < 0) return;
                Back(view == 6 ? right : left, view == 6 ? -1 : 1, a, plane: plane);
                CompleteHorizontalSurface(output, a, view, plane);
            }
        }
        finally
        {
            ArrayPool<WallSample>.Shared.Return(storage);
        }
    }

    private static bool ReconcilePlanes(Span<WallSample> first, Span<WallSample> second, int shift)
    {
        const int w = DiagonalWidth;
        Span<int> a = stackalloc int[DiagonalHeight];
        Span<int> b = stackalloc int[DiagonalHeight];
        var found = false;
        Count(first, a);
        Count(second, b);
        for (var level = 2; level < a.Length - 2; level++)
        {
            var left = a[level] + a[level - 1] + a[level + 1];
            var right = b[level] + b[level - 1] + b[level + 1];
            if (Math.Max(left, right) < 160 || Math.Min(left, right) < 50) continue;
            var total = a[level] + b[level];
            if (total <= a[level - 1] + b[level - 1] || total < a[level + 1] + b[level + 1]) continue;
            found = true;
            var main = left >= right ? first : second;
            var other = left >= right ? second : first;
            var delta = left >= right ? -shift : shift;
            var start = DiagonalHeight - level;
            for (var y = Math.Max(0, start - 1); y < Math.Min(DiagonalHeight, start + w / 2); y++)
            {
                var expected = (y - start) * 2 + 1;
                var prev = -1;
                for (var x = 0; x < w; x++)
                {
                    var i = y * w + x;
                    ref var v = ref main[i];
                    if (v.Weight < 0.2f || v.Color.W < 170 * v.Weight || Math.Abs(v.Relief - expected) > 4) continue;
                    if (prev >= 0 && i - prev <= 6)
                    {
                        var u = main[prev];
                        for (var k = prev + 1; k < i; k++)
                        {
                            if (main[k].Weight > 0.2f) continue;
                            var t = (k - prev) / (float)(i - prev);
                            main[k].SetSurface(Vector4.Lerp(u.Color / u.Weight, v.Color / v.Weight, t), expected);
                        }
                    }
                    prev = i;
                }
                for (var x = Math.Max(0, -delta); x < Math.Min(w, w - delta); x++)
                {
                    var i = y * w + x;
                    ref var source = ref main[i];
                    ref var dest = ref other[i + delta];
                    if (source.Weight < 0.05f || Math.Abs(source.Relief - expected) > 5 ||
                        dest.Weight < 0.035f || Math.Abs(dest.Relief - source.Relief) > 6) continue;
                    if (dest.Color.W < 170 * dest.Weight || source.Color.W < 170 * source.Weight) continue;
                    dest.Color = source.Color * (dest.Weight / source.Weight);
                }
            }
        }

        return found;

        static void Count(ReadOnlySpan<WallSample> samples, Span<int> counts)
        {
            counts.Clear();
            for (var i = 0; i < samples.Length; i++)
            {
                ref readonly var v = ref samples[i];
                if (v.Weight < 0.06f || v.Color.W < 170 * v.Weight) continue;
                if (i < 3 * w || samples[i - 3 * w].Weight < 0.06f || v.Relief - samples[i - 3 * w].Relief is < 3 or > 9) continue;
                var level = (int)MathF.Round(DiagonalHeight - i / w - 0.5f + v.Relief * 0.5f);
                if ((uint)level < counts.Length) counts[level]++;
            }
        }
    }

    private static void CleanPlaneSamples(byte[] color, int width)
    {
        Span<int> group = stackalloc int[12];
        for (var i = 0; i < color.Length / 4; i++)
        {
            if (color[4 * i + 3] == 0) continue;
            var count = 1;
            group[0] = i;
            for (var j = 0; j < count && count < group.Length; j++)
            {
                var at = group[j];
                var x = at % width;
                for (var dy = -1; dy <= 1 && count < group.Length; dy++)
                for (var dx = -1; dx <= 1 && count < group.Length; dx++)
                {
                    var p = at + dy * width + dx;
                    if ((uint)(x + dx) >= width || (uint)p >= color.Length / 4 || color[4 * p + 3] == 0) continue;
                    if (p < i) { count = group.Length; break; }
                    if (!group[..count].Contains(p)) group[count++] = p;
                }
            }
            if (count < group.Length)
                foreach (var p in group[..count]) color[4 * p + 3] = 0;
        }
    }

    private static int DominantElevation(ReadOnlySpan<int> levels)
    {
        var peak = PanelWidth * 2;
        var plane = -1;
        for (var i = 1; i < levels.Length - 1; i++)
        {
            var count = levels[i - 1] + 2 * levels[i] + levels[i + 1];
            if (count <= peak) continue;
            plane = i;
            peak = count;
        }
        return plane;
    }

    private static void CompleteHorizontalSurface(WallArtView panel, ReadOnlySpan<WallSample> rear,
        int view, int plane)
    {
        var ramp = WallDepthConfig[2];
        var first = view == 2 ? WallHalfThickness : 0;
        var last = view == 6 ? DiagonalWidth - WallHalfThickness : DiagonalWidth;
        var center = DiagonalHeight - plane;
        var radius = PanelWidth / 4 + 2;
        var end = Math.Min(center + radius, panel.Depth.Length / DiagonalWidth);
        for (var y = Math.Max(0, center - radius); y < end; y++)
        {
            var relief = (y - center) * 2 + 1;
            var z = (byte)Math.Clamp(ramp[2] + ramp[4] * y - 5 - relief, 0, 254);
            var prior = -1;
            var previous = Vector4.Zero;
            for (var x = first; x < last; x++)
            {
                var i = y * DiagonalWidth + x;
                ref readonly var sample = ref rear[i];
                if (sample.Weight <= 0) continue;
                var color = sample.Color / sample.Weight;
                if (color.W < 128) continue;
                var start = prior >= 0 && i - prior <= PanelWidth / 4 ? prior + 1 : i;
                for (var j = start; j <= i; j++)
                {
                    if (panel.Color[j * 4 + 3] >= 128) continue;
                    var value = j == i ? color : Vector4.Lerp(previous, color, (j - prior) / (float)(i - prior));
                    panel.Color[j * 4] = (byte)value.X;
                    panel.Color[j * 4 + 1] = (byte)value.Y;
                    panel.Color[j * 4 + 2] = (byte)value.Z;
                    panel.Color[j * 4 + 3] = (byte)value.W;
                    panel.Depth[j] = z;
                }
                prior = i;
                previous = color;
            }
        }
    }

    private readonly record struct GlazingBar(int Left, int Right)
    {
        public int Width => Right - Left + 1;
    }

    private static int GlazingBars(WallArtView view, int y, Span<GlazingBar> bars)
    {
        var offset = y * DiagonalWidth;
        var count = 0;
        var x = 0;
        var previous = -1;
        while (x < DiagonalWidth)
        {
            while (x < DiagonalWidth && view.Color[(offset + x) * 4 + 3] < 112) x++;
            var start = x;
            while (x < DiagonalWidth && view.Color[(offset + x) * 4 + 3] >= 112) x++;
            var end = x;
            while (x < DiagonalWidth && view.Color[(offset + x) * 4 + 3] < 112) x++;
            if (previous >= 0 && start - previous >= 3 && x < DiagonalWidth && x - end >= 3 &&
                end - start is >= 2 and <= 14 && count < bars.Length)
                bars[count++] = new GlazingBar(start, end - 1);
            previous = end;
        }
        return count;
    }

    private static bool HasGlazing(WallArtView view)
    {
        Span<GlazingBar> bars = stackalloc GlazingBar[1];
        var rows = 0;
        for (var y = 0; y < DiagonalHeight; y++)
            if (GlazingBars(view, y, bars) > 0 && ++rows >= 6) return true;
        return false;
    }

    private static void AlignGlazing(WallArtView front, WallArtView other)
    {
        Span<GlazingBar> first = stackalloc GlazingBar[DiagonalWidth / 5];
        Span<GlazingBar> second = stackalloc GlazingBar[DiagonalWidth / 5];
        var tracks = new List<List<(int Row, GlazingBar A, GlazingBar B)>>();
        for (var y = 0; y < DiagonalHeight; y++)
        {
            var n = GlazingBars(front, y, first);
            if (n == 0 || GlazingBars(other, y, second) != n) continue;
            for (var i = 0; i < n; i++)
            {
                var a = first[i];
                var b = second[i];
                if (Math.Abs(a.Left - b.Left) > 8 || Math.Abs(a.Width - b.Width) > 6) continue;
                var center = a.Left + a.Right + b.Left + b.Right;
                var track = tracks.FindLast(t => y - t[^1].Row is > 0 and <= 12 &&
                    Math.Abs(t[0].A.Left + t[0].A.Right + t[0].B.Left + t[0].B.Right - center) <= 6);
                if (track is null) tracks.Add(track = []);
                track.Add((y, a, b));
            }
        }
        foreach (var track in tracks)
        {
            if (track.Count < 10) continue;
            var center = track.Average(t => (t.A.Left + t.A.Right + t.B.Left + t.B.Right + 2) * 0.25);
            var width = Math.Max(2, (int)Math.Round(track.Average(t => (t.A.Width + t.B.Width) * 0.32)));
            var left = (int)Math.Round(center - width * 0.5);
            var right = left + width;
            var lo = Math.Min(left, track.Min(t => t.A.Left));
            var hi = Math.Max(right - 1, track.Max(t => t.A.Right));
            if (lo < 2 || hi >= DiagonalWidth - 2 || hi - lo > 15) continue;
            var from = Math.Max(0, track[0].Row - 3);
            var to = Math.Min(DiagonalHeight - 1, track[^1].Row + 7);
            for (var y = from; y <= to; y++)
            {
                var row = y * DiagonalWidth;
                var l = row + lo - 1;
                var r = row + hi + 1;
                if (front.Color[l * 4 + 3] < 128 || front.Color[r * 4 + 3] < 128) continue;
                for (var x = lo; x <= hi; x++)
                {
                    var pixel = row + x;
                    for (var c = 0; c < 4; c++)
                        front.Color[pixel * 4 + c] = (byte)(((r - pixel) * front.Color[l * 4 + c] +
                            (pixel - l) * front.Color[r * 4 + c]) / (r - l));
                    front.Depth[pixel] = (byte)((front.Depth[l] + front.Depth[r]) / 2);
                }
            }
            foreach (var (y, a, b) in track)
            {
                var row = y * DiagonalWidth;
                var near = (row + a.Left) * 4;
                var far = (row + b.Right) * 4;
                var z = front.Depth[row + a.Left];
                for (var c = 0; c < 3; c++)
                {
                    var primary = Math.Max(front.Color[near + c], front.Color[near + 4 + c]);
                    var alternate = Math.Max(other.Color[far + c], other.Color[far - 4 + c]);
                    for (var x = left; x < right; x++)
                    {
                        var shade = x == left || x == right - 1 ? 0.89f : 0.98f;
                        front.Color[(row + x) * 4 + c] = (byte)((primary + alternate) * 0.5f * shade);
                    }
                }
                for (var x = lo; x <= hi; x++)
                {
                    var pixel = row + x;
                    front.Color[pixel * 4 + 3] = (byte)(x >= left && x < right ? 255 : 0);
                    front.Depth[pixel] = z;
                }
            }
            foreach (var (y, _, _) in track)
            {
                for (var step = -1; step <= 1; step += 2)
                {
                    if ((uint)(y + step) >= DiagonalHeight) continue;
                    var row = (y + step) * DiagonalWidth;
                    if (front.Color[(row + lo - 1) * 4 + 3] >= 128 && front.Color[(row + hi + 1) * 4 + 3] >= 128) continue;
                    var source = y * DiagonalWidth + lo;
                    front.Color.AsSpan(source * 4, (hi - lo + 1) * 4).CopyTo(front.Color.AsSpan((row + lo) * 4));
                    front.Depth.AsSpan(source, hi - lo + 1).CopyTo(front.Depth.AsSpan(row + lo));
                }
            }
        }
    }

    private static void FitFrontPanel(WallArtView body, WallArtView panel, bool opening)
    {
        static (int Left, int Right, int Top, int Bottom, int Count) Bounds(WallArtView layer)
        {
            var left = DiagonalWidth;
            var right = -1;
            var top = DiagonalHeight;
            var bottom = -1;
            var count = 0;
            for (var i = 0; i < layer.Depth.Length; i++)
            {
                if (layer.Color[i * 4 + 3] < 128) continue;
                left = Math.Min(left, i % DiagonalWidth);
                right = Math.Max(right, i % DiagonalWidth);
                top = Math.Min(top, i / DiagonalWidth);
                bottom = i / DiagonalWidth;
                count++;
            }
            return (left, right, top, bottom, count);
        }

        var outer = Bounds(body);
        var face = Bounds(panel);
        var width = face.Right - face.Left + 1;
        var height = face.Bottom - face.Top + 1;
        if (width < 12 || height < 12 || outer.Count == 0 ||
            width * 4 < (outer.Right - outer.Left + 1) * 3 || height * 4 < (outer.Bottom - outer.Top + 1) * 3) return;
        var shift = (int)MathF.Round((outer.Left + outer.Right - face.Left - face.Right) * 0.5f);
        if (Math.Abs(shift) > 14) return;
        if (!opening && (face.Count < 0.85f * width * height || face.Count < outer.Count * 0.55f ||
            face.Bottom < outer.Bottom - 3 || face.Top < outer.Top || width > outer.Right - outer.Left - 2)) return;
        for (var y = 0; y < DiagonalHeight; y++)
        {
            var row = y * DiagonalWidth;
            var left = face.Left + shift;
            var right = face.Right + shift;
            if (opening)
            {
                left = 0;
                right = DiagonalWidth - 1;
                while (left < DiagonalWidth && body.Color[(row + left) * 4 + 3] < 128) left++;
                while (right >= 0 && body.Color[(row + right) * 4 + 3] < 128) right--;
            }
            else
            {
                left = Math.Clamp(left, 0, DiagonalWidth - 1);
                right = Math.Clamp(right, left, DiagonalWidth - 1);
                body.Color.AsSpan(row * 4, left * 4).Clear();
                body.Color.AsSpan((row + right + 1) * 4, (DiagonalWidth - right - 1) * 4).Clear();
            }
            left = Math.Max(left, shift);
            right = Math.Min(right, DiagonalWidth - 1 + shift);
            if (left > right)
            {
                panel.Color.AsSpan(row * 4, DiagonalWidth * 4).Clear();
                continue;
            }
            var length = right - left + 1;
            panel.Color.AsSpan((row + left - shift) * 4, length * 4).CopyTo(panel.Color.AsSpan((row + left) * 4));
            panel.Depth.AsSpan(row + left - shift, length).CopyTo(panel.Depth.AsSpan(row + left));
            panel.Color.AsSpan(row * 4, left * 4).Clear();
            panel.Color.AsSpan((row + right + 1) * 4, (DiagonalWidth - right - 1) * 4).Clear();
            if (!opening && shift != 0)
            {
                var step = Math.Sign(shift);
                for (var k = 0; k < Math.Min(2, Math.Abs(shift)); k++)
                {
                    var from = row + (step > 0 ? left + k : right - k);
                    var to = row + (step > 0 ? right - k : left + k);
                    if (body.Color[from * 4 + 3] < 128) continue;
                    body.Color.AsSpan(from * 4, 4).CopyTo(body.Color.AsSpan(to * 4));
                    panel.Color.AsSpan(from * 4, 4).CopyTo(panel.Color.AsSpan(to * 4));
                    body.Depth[to] = body.Depth[from];
                    panel.Depth[to] = panel.Depth[from];
                }
            }
        }
    }

    private static void OverlayArt(WallArtView result, WallArtView layer, bool frame)
    {
        for (var i = 0; i < result.Depth.Length; i++)
        {
            var p = i * 4;
            var alpha = layer.Color[p + 3];
            if (alpha == 0) continue;
            var under = result.Color[p + 3];
            if (under >= 128 && (frame || result.Depth[i] + 1 < layer.Depth[i])) continue;
            var background = under * (255 - alpha) / 255;
            for (var c = 0; c < 3; c++)
                result.Color[p + c] = (byte)((layer.Color[p + c] * alpha + result.Color[p + c] * background) / (alpha + background));
            result.Color[p + 3] = (byte)(alpha + background);
            if (alpha >= under) result.Depth[i] = layer.Depth[i];
        }
    }

    private static WallArtView? RenderArtLayer(IffFile file, DrawGroupSprite part, DrawGroupSprite? other,
        int zoom, int otherZoom, int sign, int view, bool opening, bool first, MountJoin joins, out bool sheet, bool closedDoor,
        bool multiTile, bool singleLayer)
    {
        sheet = false;
        var wide = joins != MountJoin.None;
        const int projectionMargin = 48;
        var area = DiagonalWidth * (wide ? DiagonalHeight + projectionMargin : DiagonalHeight);
        var front = view is 0 or 4;

        var buffer = ArrayPool<WallSample>.Shared.Rent(front ? area * 2 : area);
        try
        {
            PanelPlane? left = null, right = null;
            var grille = false;
            if (opening && first && !wide && view == 4 && other is { } pair)
            {
                left = FindPanelPlane(file, part, zoom, sign, closedDoor);
                if (left.HasValue) right = FindPanelPlane(file, pair, otherZoom, -1, closedDoor);
                grille = !left.HasValue && singleLayer && !closedDoor && zoom == 3 && otherZoom == 3 &&
                    part.SpriteId == pair.SpriteId && part.Frame == pair.Frame && ((part.Flags ^ pair.Flags) & 1) != 0 &&
                    IsPlanarGrille(file, part, sign);
                if (grille) left = right = new PanelPlane(0, -1, 0, 0, false, false);
                sheet = grille || left is { } l && right is { } r && l.Solid == r.Solid && (l.Glazed || r.Glazed);
            }
            var primary = buffer.AsSpan(0, area);
            primary.Clear();
            if (!ProjectArt(file, part, zoom, sign, view, primary,
                frameLayer: opening && first && !wide, joined: wide, panel: sheet ? left : null)) return null;
            var decor = !opening && front && other.HasValue;
            var relief = decor && HasRelief(primary);
            var picture = decor && !wide && view == 4 && singleLayer ? PictureFace(primary) : null;
            var reflected = other is { } alt && part.SpriteId == alt.SpriteId &&
                part.Frame == alt.Frame && ((part.Flags ^ alt.Flags) & 1) != 0;
            if (relief && !first && reflected && OffCenterLayer(primary)) relief = false;
            var alternate = Span<WallSample>.Empty;
            var shift = 0;
            var solidLeaf = opening && !first && front && SolidLeaf(primary);
            if (front && other.HasValue && (opening ? first || solidLeaf : picture.HasValue || relief))
            {
                alternate = buffer.AsSpan(area, area);
                alternate.Clear();
                if (ProjectArt(file, other.Value, otherZoom, -1, view, alternate,
                    frameLayer: opening && first && !wide, panel: sheet ? right : null))
                {
                    if (picture is { } face && PictureFace(alternate) is { } opposite &&
                        FitPicture(primary, alternate, face, opposite, multiTile))
                        alternate = default;
                    else if (!opening && !relief) alternate = default;
                    else shift = wide || sheet ? 0 : AlignArt(primary, alternate);
                }
                else alternate = default;
            }

            if (view == 4 && relief && reflected && singleLayer && !multiTile && !alternate.IsEmpty &&
                FitSteppedFrame(primary, alternate))
            {
                alternate = default;
                shift = 0;
            }
            var planes = view == 4 && relief && !reflected && !alternate.IsEmpty &&
                ReconcilePlanes(primary, alternate, shift);
            var mirrored = !wide && !alternate.IsEmpty && reflected;
            var center = 0f;
            var split = mirrored && relief && !multiTile && view == 4 && DetachedProjection(primary, out center) &&
                ContinuousSource(file, part);
            if (split)
            {
                primary.Clear();
                alternate.Clear();
                if (!ProjectArt(file, part, zoom, sign, view, primary, centerDepth: center) ||
                    !ProjectArt(file, other!.Value, otherZoom, -1, view, alternate, centerDepth: center)) return null;
                shift = AlignArt(primary, alternate);
            }
            var mirroredRelief = split || mirrored && relief && picture is null &&
                MatchingSculptedSurface(primary, alternate, shift);

            var offset = front ? (solidLeaf ? 0 : shift / 2) : ProfileOffset(primary, view, wide);
            var blend = 0f;
            var secondary = wide && !alternate.IsEmpty && PreferOtherPanel(primary, alternate, joins, out blend);
            if (wide && view == 4 && !alternate.IsEmpty)
                ResolveParallax(secondary ? alternate : primary, secondary ? primary : alternate, joins == (MountJoin.Left | MountJoin.Right));
            var shallow = view == 0 && wide && !alternate.IsEmpty && ShallowPanel(primary, alternate);
            var centerShift = !sheet && opening && mirrored ? SolidPanelOffset(primary) : null;
            var rgba = new byte[area * 4];
            var depth = new byte[area];
            if (!sheet && front && !wide && opening && first && !alternate.IsEmpty &&
                InterpolateApertures(primary, alternate, rgba, depth))
                return new WallArtView(rgba, depth);
            var independent = !wide && view == 4 && !sheet && !alternate.IsEmpty && other is { } next &&
                (next.SpriteId != part.SpriteId || next.Frame != part.Frame) && zoom == 3 && otherZoom == 3;
            var firstCamera = independent ? new WallCamera(file, part, sign) : default;
            var secondCamera = independent ? new WallCamera(file, other!.Value, -1) : default;
            var ramp = WallDepthConfig[2];
            for (var i = 0; i < area; i++)
            {
                var x = i % DiagonalWidth;
                if (view == 2 && x < WallHalfThickness || view == 6 && x >= DiagonalWidth - WallHalfThickness) continue;
                var a = (uint)(x + offset) < DiagonalWidth ? primary[i + offset] : default;
                var b = !alternate.IsEmpty && (uint)(x + offset - shift) < DiagonalWidth ? alternate[i + offset - shift] : default;
                if (independent && a.Weight > 0 && b.Weight > 0 && Math.Abs(a.Relief - b.Relief) > 2)
                {
                    if (a.Relief > b.Relief)
                        a = b.Surface && b.Color.W >= 245 && secondCamera.Contradicts(x + offset - shift, i / DiagonalWidth, a.Relief)
                            ? default : a.ResolveEdge(b);
                    else
                        b = a.Surface && a.Color.W >= 245 && firstCamera.Contradicts(x + offset, i / DiagonalWidth, b.Relief)
                            ? default : b.ResolveEdge(a);
                }
                var useAlternate = b.Weight > 0.12f && (a.Weight < 0.12f || !wide && (!opening || first) && (b.Relief > a.Relief + 3 ||
                    a.Weight < 0.55f && b.Surface && b.Relief > a.Relief - 2 ||
                    a.Weight < 0.25f && b.Weight > a.Weight && Math.Abs(a.Relief - b.Relief) < 3));
                var sample = useAlternate ? b : a;
                if (sheet)
                {
                    var near = x < DiagonalWidth / 2 ? b : a;
                    var far = x < DiagonalWidth / 2 ? a : b;
                    sample = left is { Solid: true } && near.Weight < 0.035f && far.Surface &&
                        Math.Abs(x - DiagonalWidth / 2) < PanelWidth / 3 && far.Color.W > 128 ? far : near;
                }
                if (centerShift is { } displacement)
                {
                    var sx = Math.Max(x, DiagonalWidth - 1 - x) + displacement;
                    sample = (uint)sx < DiagonalWidth ? primary[i - x + sx] : default;
                }
                if (wide && !alternate.IsEmpty)
                {
                    var main = secondary ? b : a;
                    var extra = secondary ? a : b;
                    sample = main;
                    if (main.Weight < 0.08f && extra.Weight > 0.12f &&
                        (shallow || view == 0 && joins == (MountJoin.Left | MountJoin.Right) ||
                         Supported(primary, alternate, secondary, i, view == 0 && extra.Relief < -20)))
                        sample = extra;
                }
                if (sample.Weight < 0.035f) continue;
                var color = sample.Color / sample.Weight;
                if (centerShift is null && a.Weight > 0.035f && b.Weight > 0.035f)
                {
                    var primaryShare = wide ? (secondary ? blend : 1 - blend) :
                        mirroredRelief || sheet ? Math.Clamp((x - (DiagonalWidth - 1) * 0.5f) / 18 + 0.5f, 0, 1) : 0.5f;
                    var ca = a.Color / a.Weight;
                    var cb = b.Color / b.Weight;
                    if (primaryShare is > 0 and < 1 && Math.Abs(a.Relief - b.Relief) < 4 &&
                        Vector4.DistanceSquared(ca, cb) > 3 * 28 * 28)
                    {
                        var confidenceA = primaryShare * ViewSupport(primary, i + offset, ca);
                        var confidenceB = (1 - primaryShare) * ViewSupport(alternate, i + offset - shift, cb);
                        primaryShare = confidenceA / (confidenceA + confidenceB);
                    }
                    color = BlendWallViews(color, ca, cb, a.Relief - b.Relief, a.Weight, b.Weight, primaryShare);
                }
                rgba[i * 4] = (byte)color.X;
                rgba[i * 4 + 1] = (byte)color.Y;
                rgba[i * 4 + 2] = (byte)color.Z;
                rgba[i * 4 + 3] = (byte)(sheet ? color.W : color.W * Math.Min(1, sample.Weight * 5));
                var forward = view == 0 ? Math.Min(-4, sample.Relief) : front ? Math.Max(5, sample.Relief) : 5 + sample.Relief;
                depth[i] = (byte)Math.Clamp(ramp[2] + ramp[4] * (i / DiagonalWidth) - forward, 0, 254);
            }
            if (planes) CleanPlaneSamples(rgba, DiagonalWidth);
            if (wide && front && !alternate.IsEmpty)
                CleanPanelCoverage(rgba, depth, secondary ? alternate : primary, secondary ? primary : alternate);
            if (sheet)
            {
                if (!grille) FillPane(rgba, depth);
                return new WallArtView(rgba, depth);
            }
            CloseArtGaps(rgba, depth, DiagonalWidth);
            CloseArtGaps(rgba, depth, 1);
            if (view == 4 && (wide || solidLeaf)) RepairOcclusions(rgba, depth);
            if (wide && front)
            {
                for (var row = 0; row < area; row += DiagonalWidth)
                {
                    if (!alternate.IsEmpty && joins is MountJoin.Left or MountJoin.Right)
                    {
                        var step = joins == MountJoin.Left ? -1 : 1;
                        var edge = row + (step < 0 ? DiagonalWidth - 1 : 0);
                        for (var x = 0; x < PanelPadding; x++)
                        {
                            var at = edge + step * x;
                            if (primary[at].Weight > 0.1f && alternate[at].Weight > 0.1f) break;
                            rgba[at * 4 + 3] = 0;
                        }
                    }
                    if ((joins & MountJoin.Left) != 0)
                    {
                        rgba.AsSpan(row * 4, PanelPadding * 4).Clear();
                        ExtendEdge(rgba, depth, row + PanelPadding, 1);
                    }
                    if ((joins & MountJoin.Right) != 0)
                    {
                        rgba.AsSpan((row + DiagonalWidth - PanelPadding) * 4, PanelPadding * 4).Clear();
                        ExtendEdge(rgba, depth, row + DiagonalWidth - PanelPadding - 1, -1);
                    }
                }
            }
            return new WallArtView(rgba, depth);
        }
        finally
        {
            ArrayPool<WallSample>.Shared.Return(buffer);
        }
    }

    private static bool InterpolateApertures(ReadOnlySpan<WallSample> primary, ReadOnlySpan<WallSample> alternate,
        byte[] color, byte[] depth)
    {
        static (int Left, int Start, int End, int Right) SpanAt(ReadOnlySpan<WallSample> row)
        {
            var left = 0;
            var right = DiagonalWidth;
            while (left < right && row[left].Weight < 0.1f) left++;
            while (right > left && row[right - 1].Weight < 0.1f) right--;
            var start = left;
            var end = right;
            while (start < end && row[start].Weight >= 0.1f) start++;
            while (end > start && row[end - 1].Weight >= 0.1f) end--;
            return (left, start, end, right);
        }

        var bands = 0;
        var last = -10;
        var opposed = 0;
        for (var y = 0; y < DiagonalHeight; y++)
        {
            var a = SpanAt(primary.Slice(y * DiagonalWidth, DiagonalWidth));
            if (a.Right - a.Left < 4) continue;
            if (y - last > 3) bands++;
            last = y;
            var b = SpanAt(alternate.Slice(y * DiagonalWidth, DiagonalWidth));
            if (a.End - a.Start >= 4 && b.End - b.Start >= 4 && a.Start - b.Start > 6 && a.End - b.End > 6)
                opposed++;
        }
        if (bands < 2 || opposed < 8) return false;

        for (var y = 0; y < DiagonalHeight; y++)
        {
            var row = y * DiagonalWidth;
            var a = SpanAt(primary.Slice(row, DiagonalWidth));
            var b = SpanAt(alternate.Slice(row, DiagonalWidth));
            if (a.Right <= a.Left || b.Right <= b.Left) continue;
            var left = (a.Left + b.Left) / 2;
            var right = (a.Right + b.Right + 1) / 2;
            var hollow = a.End > a.Start && b.End > b.Start;
            var start = hollow ? (a.Start + b.Start) / 2 : (left + right) / 2;
            var end = hollow ? (a.End + b.End + 1) / 2 : start;
            for (var x = left; x < right; x++)
            {
                if (x >= start && x < end) continue;
                var near = x < start;
                var u = near ? a.Left + (x - left) * (hollow ? a.Start - a.Left : (a.Right - a.Left + 1) / 2) / (start - left)
                    : b.Right - 1 - (right - x - 1) * (hollow ? b.Right - b.End : (b.Right - b.Left + 1) / 2) / (right - end);
                var sample = near ? primary[row + u] : alternate[row + u];
                if (sample.Weight < 0.03f) continue;
                var pixel = sample.Color / sample.Weight;
                var offset = (row + x) * 4;
                color[offset] = (byte)pixel.X;
                color[offset + 1] = (byte)pixel.Y;
                color[offset + 2] = (byte)pixel.Z;
                color[offset + 3] = (byte)pixel.W;
                depth[row + x] = (byte)(WallDepthConfig[2][2] + WallDepthConfig[2][4] * y - 5);
            }
        }
        return true;
    }

    private static bool SolidLeaf(ReadOnlySpan<WallSample> samples)
    {
        var occupied = 0;
        var area = 0;
        for (var row = 0; row < samples.Length; row += DiagonalWidth)
        {
            var left = DiagonalWidth;
            var right = -1;
            for (var x = 0; x < DiagonalWidth; x++)
            {
                if (samples[row + x].Weight < 0.08f) continue;
                left = Math.Min(left, x);
                right = x;
                occupied++;
            }
            if (right >= left) area += right - left + 1;
        }
        return area > 0 && occupied >= area * 0.9f;
    }

    private static bool SurfaceAt(ReadOnlySpan<WallSample> a, ReadOnlySpan<WallSample> b, int i, float relief)
    {
        return a[i].Weight > 0.1f && Math.Abs(a[i].Relief - relief) <= 8 ||
               b[i].Weight > 0.1f && Math.Abs(b[i].Relief - relief) <= 8;
    }

    private static void CompleteRecess(WallArtView panel, ReadOnlySpan<WallSample> a, ReadOnlySpan<WallSample> b)
    {
        var depth = panel.Depth;
        var color = panel.Color;
        var plane = WallDepthConfig[2];
        for (var x = PanelPadding; x < DiagonalWidth - PanelPadding; x++)
        {
            for (var i = 12 * DiagonalWidth + x; i < depth.Length - 6 * DiagonalWidth; i += DiagonalWidth)
            {
                if (color[i * 4 + 3] < 128) continue;
                var relief = plane[2] + plane[4] * (i / DiagonalWidth) - depth[i];
                if (relief > -16) continue;
                var run = 1;
                for (; run <= 5; run++)
                {
                    var q = i + run * DiagonalWidth;
                    if (color[q * 4 + 3] < 128 || Math.Abs(depth[q] - depth[i] - run * plane[4]) > 4) break;
                }
                if (run <= 5) break;
                var source = i + 3 * DiagonalWidth;
                if (color[(source - 1) * 4 + 3] < 128 && color[(source + 1) * 4 + 3] < 128) break;
                for (var j = i - DiagonalWidth; j >= 10 * DiagonalWidth && color[j * 4 + 3] < 128 &&
                     i - j <= (4 - relief / 2) * DiagonalWidth; j -= DiagonalWidth)
                {
                    var supported = false;
                    for (var dx = -3; dx <= 3 && !supported; dx++)
                        supported = SurfaceAt(a, b, j + dx, relief) || SurfaceAt(a, b, j + dx + DiagonalWidth, relief);
                    if (!supported) break;
                    color.AsSpan(source * 4, 4).CopyTo(color.AsSpan(j * 4));
                    depth[j] = (byte)Math.Clamp(plane[2] + plane[4] * (j / DiagonalWidth) - relief, 0, 254);
                }
                break;
            }
        }
    }

    private static void JoinRecessedRails(WallArtView panel, ReadOnlySpan<WallSample> a, ReadOnlySpan<WallSample> b)
    {
        var plane = WallDepthConfig[2];
        var color = panel.Color;
        var depth = panel.Depth;
        for (var y = 10; y < DiagonalHeight - 4; y++)
        for (var x = PanelPadding + 5; x < DiagonalWidth - PanelPadding - 5; x++)
        {
            var i = y * DiagonalWidth + x;
            if (color[i * 4 + 3] < 128) continue;
            var relief = plane[2] + plane[4] * y - depth[i];
            if (relief > -16) continue;
            for (var step = -1; step <= 1; step += 2)
            {
                if (color[(i + step) * 4 + 3] >= 128) continue;
                var prior = i - 4 * step + 2 * DiagonalWidth;
                if (color[prior * 4 + 3] < 128 || Math.Abs(depth[i] - depth[prior] - 3) > 2) continue;
                for (var distance = 1; distance <= 10; distance++)
                {
                    var column = x + step * distance;
                    if (column < PanelPadding || column >= DiagonalWidth - PanelPadding) break;
                    var j = i + step * distance - distance / 2 * DiagonalWidth;
                    var expected = relief - distance;
                    if (color[j * 4 + 3] >= 128)
                    {
                        if (Math.Abs(plane[2] + plane[4] * (j / DiagonalWidth) - depth[j] - expected) > 6) break;
                        for (var t = 1; t < distance; t++)
                        {
                            var k = i + step * t - t / 2 * DiagonalWidth;
                            color.AsSpan(i * 4, 4).CopyTo(color.AsSpan(k * 4));
                            depth[k] = (byte)Math.Clamp(plane[2] + plane[4] * (k / DiagonalWidth) - relief + t, 0, 254);
                        }
                        break;
                    }
                    var guide = j + step * 3;
                    if (!SurfaceAt(a, b, guide, expected) && !SurfaceAt(a, b, guide + DiagonalWidth, expected)) break;
                }
            }
        }
    }

    private static void RepairRepeatedRows(byte[] color, byte[] depth, ReadOnlySpan<WallSample> a,
        ReadOnlySpan<WallSample> b, MountJoin joins, bool far)
    {
        var height = depth.Length / DiagonalWidth;
        Span<int> coverage = stackalloc int[height];
        coverage.Clear();
        for (var i = 0; i < depth.Length; i++)
            if (color[i * 4 + 3] >= 128) coverage[i / DiagonalWidth]++;
        var period = 0;
        var best = 0;
        for (var step = 8; step <= 28; step++)
        {
            var score = 0;
            var confirmed = 0;
            for (var y = step; y < height - step; y++)
            {
                var peak = Math.Min(coverage[y - step], coverage[y + step]);
                var trough = Math.Max(coverage[y - step / 2], coverage[y + step / 2]);
                var shared = Math.Max(0, Math.Min(coverage[y], peak) - trough);
                confirmed += shared;
                score += Math.Max(0, peak - trough) + shared;
            }
            if (score <= best || confirmed * 5 < score) continue;
            best = score;
            period = step;
        }
        if (best < (far ? 280 : 1000)) return;
        var stride = period * DiagonalWidth;
        var plane = WallDepthConfig[2];
        for (var y = period; y < height - period; y++)
        {
            var trough = Math.Max(coverage[y - period / 2], coverage[y + period / 2]);
            var peak = Math.Max(coverage[y - period], coverage[y + period]);
            var repeated = far && Math.Min(coverage[y], peak) >= trough + 4;
            var solid = coverage[y] >= trough + 14;
            if (!repeated && !solid && peak < trough + 8) continue;
            var row = y * DiagonalWidth;
            for (var x = PanelPadding; far && x < DiagonalWidth - PanelPadding; x++)
            {
                var i = row + x;
                if (color[i * 4 + 3] >= 128) continue;
                var above = color[(i - stride) * 4 + 3] >= 128;
                var below = color[(i + stride) * 4 + 3] >= 128;
                if (!above && !below) continue;
                var first = above ? i - stride : i + stride;
                var second = below ? i + stride : i - stride;
                var relief = plane[2] + (first / DiagonalWidth) * plane[4] - depth[first];
                if (first == second || Math.Abs(depth[second] - depth[first] - 2 * period * plane[4]) > 8)
                {
                    if (!SurfaceAt(a, b, i, relief) && !SurfaceAt(a, b, i + DiagonalWidth, relief) &&
                        !SurfaceAt(a, b, i + 2 * DiagonalWidth, relief)) continue;
                    second = first;
                }
                for (var c = 0; c < 4; c++)
                    color[i * 4 + c] = (byte)((color[first * 4 + c] + color[second * 4 + c]) / 2);
                depth[i] = (byte)Math.Clamp(plane[2] + y * plane[4] - relief, 0, 254);
            }
            if (!solid && !repeated && (coverage[y] < trough + 6 || peak < trough + 14)) continue;
            var start = row + PanelPadding;
            var end = start + PanelWidth;
            if ((joins & MountJoin.Left) != 0) ContinueRail(color, depth, start, 1, stride, repeated);
            if ((joins & MountJoin.Right) != 0) ContinueRail(color, depth, end - 1, -1, stride, repeated);
            var prev = -1;
            for (var i = start; i < end; i++)
            {
                if (color[i * 4 + 3] < 128) continue;
                if (prev >= 0 && i - prev <= PanelWidth / 3 && Math.Abs(depth[i] - depth[prev]) < 12)
                {
                    for (var k = prev + 1; k < i; k++)
                    {
                        for (var c = 0; c < 4; c++)
                            color[k * 4 + c] = (byte)(((i - k) * color[prev * 4 + c] + (k - prev) * color[i * 4 + c]) / (i - prev));
                        depth[k] = (byte)((depth[i] + depth[prev]) / 2);
                    }
                }
                prev = i;
            }
        }
    }

    private static void ContinueRail(byte[] color, byte[] depth, int edge, int step, int stride, bool repeated)
    {
        if (color[edge * 4 + 3] >= 128 ||
            !repeated && color[(edge - stride) * 4 + 3] < 128 && color[(edge + stride) * 4 + 3] < 128) return;
        var reach = repeated ? PanelWidth / 2 : PanelWidth / 3;
        for (var distance = 1; distance <= reach; distance++)
        {
            var source = edge + step * distance;
            if (Math.Abs(depth[source] - depth[source + step * 3]) > 5 ||
                color[source * 4 + 3] < 128 || color[(source + step) * 4 + 3] < 128 ||
                color[(source + step * 2) * 4 + 3] < 128 || color[(source + step * 3) * 4 + 3] < 128)
                continue;
            for (var i = edge; i != source; i += step)
            {
                if (color[i * 4 + 3] >= 128) continue;
                color.AsSpan((source + step) * 4, 4).CopyTo(color.AsSpan(i * 4));
                depth[i] = depth[source + step];
            }
            break;
        }
    }

    private static void RepairOcclusions(byte[] rgba, byte[] depth)
    {
        for (var y = 1; y < depth.Length / DiagonalWidth - 1; y++)
        {
            var row = y * DiagonalWidth;
            for (var x = 1; x < DiagonalWidth - 1; x++)
            {
                if (rgba[(row + x) * 4 + 3] >= 128 || rgba[(row + x - 1) * 4 + 3] < 128) continue;
                var left = row + x - 1;
                while (x < DiagonalWidth && rgba[(row + x) * 4 + 3] < 128) x++;
                var right = row + x;
                if (x == DiagonalWidth || right - left > 19) continue;
                var up = left + (right - left) / 2;
                var down = up;
                while (up >= DiagonalWidth && rgba[up * 4 + 3] < 128) up -= DiagonalWidth;
                while (down < depth.Length - DiagonalWidth && rgba[down * 4 + 3] < 128) down += DiagonalWidth;
                if (down - up > 13 * DiagonalWidth || rgba[up * 4 + 3] < 128 || rgba[down * 4 + 3] < 128) continue;
                for (var i = left + 1; i < right; i++)
                {
                    var src = depth[left] > depth[right] + 4 ? left : depth[right] > depth[left] + 4 ? right :
                        i - left <= right - i ? left : right;
                    rgba.AsSpan(src * 4, 4).CopyTo(rgba.AsSpan(i * 4));
                    depth[i] = depth[src];
                }
            }
        }
    }

    private static void FilterCrossbarEdges(WallArtView panel)
    {
        const int w = DiagonalWidth;
        var depth = panel.Depth;
        var rgba = panel.Color;
        var ramp = WallDepthConfig[2];
        Span<byte> row = stackalloc byte[4 * w];
        for (var y = 1; y < depth.Length / w - 1; y++)
        {
            var start = y * w;
            var plane = ramp[2] + ramp[4] * y;
            rgba.AsSpan(4 * start, row.Length).CopyTo(row);
            for (var x = PanelPadding + 2; x < w - PanelPadding - 2; x++)
            {
                var i = start + x;
                if (row[4 * x + 3] < 128 || plane - depth[i] < 16) continue;
                if (Math.Abs(depth[i] - depth[i - w]) < 8 && Math.Abs(depth[i] - depth[i + w]) < 8 &&
                    rgba[4 * (i - w) + 3] >= 128 && rgba[4 * (i + w) + 3] >= 128) continue;
                var count = 0;
                var sum = 0;
                for (var dx = -3; dx <= 3; dx++)
                {
                    var p = 4 * (x + dx);
                    if (Math.Abs(depth[i + dx] - depth[i]) > 4 || row[p + 3] < 128) continue;
                    sum += row[p + 3];
                    count++;
                }
                if (count >= 5) rgba[i * 4 + 3] = (byte)(sum / count);
            }
        }
    }

    private static void RecoverCrossbars(Span<WallSample> main, ReadOnlySpan<WallSample> other)
    {
        for (var y = 0; y < main.Length; y += DiagonalWidth)
        {
            var end = y + DiagonalWidth - PanelPadding;
            for (var i = y + PanelPadding; i < end;)
            {
                ref readonly var first = ref other[i];
                if (first.Weight < 0.12f || first.Relief < 16)
                {
                    i++;
                    continue;
                }
                var last = i + 1;
                while (last < end && other[last].Weight > 0.04f && Math.Abs(other[last].Relief - first.Relief) < 4)
                    last++;
                var shared = 0;
                for (var j = i; j < last; j++)
                    if (main[j].Weight > 0.1f && Math.Abs(main[j].Relief - other[j].Relief) < 4) shared++;
                if (last - i >= 12 && shared * 3 >= last - i)
                    for (var j = i; j < last; j++)
                        if (main[j].Weight < 0.04f || main[j].Relief + 8 < other[j].Relief)
                            main[j] = other[j];
                i = last;
            }
        }
    }

    private static void ResolveParallax(Span<WallSample> main, Span<WallSample> other, bool central)
    {
        if (central) RecoverCrossbars(main, other);
        const int w = DiagonalWidth;
        for (var y = 5; y < main.Length / w - 5; y++)
        for (var x = PanelPadding; x < w - PanelPadding; x++)
        {
            var i = y * w + x;
            ref var a = ref main[i];
            ref var b = ref other[i];
            a.RestoreSurface();
            if (a.Weight >= 0.2f) continue;
            ref readonly var l = ref main[i - 1];
            ref readonly var r = ref main[i + 1];
            if (l.Weight >= 0.2f && r.Weight >= 0.2f && Math.Abs(l.Relief - r.Relief) <= 3 &&
                (a.Weight == 0 || Math.Abs(a.Relief - l.Relief) <= 3))
            {
                a = Between(l, r, 0.5f);
                continue;
            }
            if (a.Weight > 0 && a.Relief > 16 && a.Color.W >= 240 * a.Weight &&
                (Near(main[i - w], a.Relief) || Near(main[i + w], a.Relief)))
            {
                a.Color /= a.Weight;
                a.Weight = 1;
                continue;
            }
            if (a.Weight >= 0.08f) continue;
            var up = 1;
            var down = 1;
            while (up < 5 && main[i - up * w].Weight < 0.12f) up++;
            while (down < 5 && main[i + down * w].Weight < 0.12f) down++;
            ref readonly var top = ref main[i - up * w];
            ref readonly var bottom = ref main[i + down * w];
            if (top.Relief > 16 && top.Weight > 0.12f && Near(bottom, top.Relief) && up + down <= 7 &&
                (b.Weight < 0.08f || top.Relief > b.Relief + 8))
            {
                a = Between(top, bottom, (float)up / (up + down));
                continue;
            }
            if (central && (x < PanelPadding + 5 || x >= w - PanelPadding - 5) && b.Weight > 0.12f &&
                b.Relief > 16 && Near(other[i - 3 * w], b.Relief) && Near(other[i + 3 * w], b.Relief))
            {
                a = b;
                continue;
            }
            if (b.Weight < 0.12f || b.Relief < 16 || Near(main[i - w], b.Relief) || Near(main[i + w], b.Relief)) continue;
            for (var dx = -6; dx <= 6; dx++)
            {
                var j = i + dx;
                if (Near(main[j], b.Relief) && Near(main[j - 3 * w], b.Relief) && Near(main[j + 3 * w], b.Relief))
                {
                    b = default;
                    break;
                }
            }
        }

        static bool Near(in WallSample s, float relief) => s.Weight > 0.1f && Math.Abs(s.Relief - relief) <= 3;

        static WallSample Between(in WallSample a, in WallSample b, float t) =>
            new() { Weight = 1, Color = Vector4.Lerp(a.Color / a.Weight, b.Color / b.Weight, t),
                Relief = a.Relief + (b.Relief - a.Relief) * t };
    }

    private static void CleanPanelCoverage(byte[] rgba, byte[] depth, ReadOnlySpan<WallSample> main,
        ReadOnlySpan<WallSample> other)
    {
        for (var i = 3 * DiagonalWidth; i < main.Length - 3 * DiagonalWidth; i++)
        {
            if (i % DiagonalWidth is < 3 or >= DiagonalWidth - 3) continue;
            var alpha = i * 4 + 3;
            if (rgba[alpha] >= 100)
            {
                if (other[i].Weight > 0.1f) continue;
                if (main[i - DiagonalWidth].Weight > 0.12f &&
                    main[i + DiagonalWidth].Weight > 0.12f) continue;
                if (main[i - 2 * DiagonalWidth].Weight < 0.05f && main[i + 2 * DiagonalWidth].Weight < 0.05f &&
                    other[i - DiagonalWidth].Weight < 0.05f && other[i + DiagonalWidth].Weight < 0.05f)
                    rgba[alpha] = 0;
                continue;
            }
            if (rgba[alpha - 4] < 128 && rgba[alpha + 4] < 128 && rgba[alpha - 4 * DiagonalWidth] < 128 &&
                rgba[alpha + 4 * DiagonalWidth] < 128) continue;
            var neighbors = 0;
            var nearest = -1;
            var distance = 20;
            for (var dy = -3; dy <= 3; dy++)
            for (var dx = -3; dx <= 3; dx++)
            {
                var j = i + dx + dy * DiagonalWidth;
                if (main[j].Weight < 0.2f && other[j].Weight < 0.2f || rgba[4 * j + 3] < 128) continue;
                neighbors++;
                if (dx * dx + dy * dy >= distance) continue;
                distance = dx * dx + dy * dy;
                nearest = j;
            }
            if (neighbors < 30 || nearest < 0) continue;
            rgba.AsSpan(nearest * 4, 4).CopyTo(rgba.AsSpan(i * 4));
            depth[i] = depth[nearest];
        }
    }

    private static bool Supported(ReadOnlySpan<WallSample> a, ReadOnlySpan<WallSample> b, bool second, int index, bool recessed)
    {
        var samples = second ? b : a;
        if (recessed)
        {
            var relief = (second ? a : b)[index].Relief;
            for (var k = -2; k <= 2; k++)
            {
                var j = index + k;
                if ((uint)j < samples.Length && j / DiagonalWidth == index / DiagonalWidth &&
                    samples[j].Weight > 0.1f && Math.Abs(relief - samples[j].Relief) < 4) return true;
            }
            return false;
        }
        var left = false;
        var right = false;
        var up = false;
        var down = false;
        for (var i = 1; i <= 12; i++)
        {
            left |= index % DiagonalWidth >= i && samples[index - i].Weight > 0.15f;
            right |= index % DiagonalWidth + i < DiagonalWidth && samples[index + i].Weight > 0.15f;
            up |= index >= i * DiagonalWidth && samples[index - i * DiagonalWidth].Weight > 0.15f;
            down |= index + i * DiagonalWidth < samples.Length && samples[index + i * DiagonalWidth].Weight > 0.15f;
            if (left && right || up && down) return true;
        }
        return false;
    }

    private static bool ShallowPanel(ReadOnlySpan<WallSample> a, ReadOnlySpan<WallSample> b)
    {
        var count = 0;
        var deep = 0;
        for (var i = 0; i < a.Length; i++)
        {
            if (a[i].Weight < 0.1f && b[i].Weight < 0.1f) continue;
            count++;
            if (a[i].Relief < -PanelWidth / 3 || b[i].Relief < -PanelWidth / 3) deep++;
        }
        return deep * 20 < count;
    }

    private static bool PreferOtherPanel(ReadOnlySpan<WallSample> a, ReadOnlySpan<WallSample> b,
        MountJoin joins, out float blend)
    {
        var overlap = 0;
        var bias = 0f;
        var variation = 0f;
        var countA = 0;
        var countB = 0;
        var excessA = 0;
        var excessB = 0;
        for (var i = 0; i < a.Length; i++)
        {
            var x = i % DiagonalWidth;
            var outside = joins == MountJoin.Left && x >= DiagonalWidth - PanelPadding ||
                joins == MountJoin.Right && x < PanelPadding;
            if (!outside && a[i].Weight > 0.15f && b[i].Weight > 0.15f && Math.Abs(a[i].Relief - b[i].Relief) <= 5)
            {
                var delta = a[i].Color / a[i].Weight - b[i].Color / b[i].Weight;
                var light = (delta.X + 2 * delta.Y + delta.Z) * 0.25f;
                bias += light;
                variation += Math.Abs(light);
                overlap++;
            }
            if (a[i].Weight > 0.15f)
            {
                if (outside) excessA++;
                else countA++;
            }
            if (b[i].Weight > 0.15f)
            {
                if (outside) excessB++;
                else countB++;
            }
        }
        blend = overlap >= 64 && 3 * overlap >= Math.Max(countA, countB)
            ? Math.Clamp((Math.Abs(bias) - variation * 0.35f) / (24 * overlap), 0, 0.5f)
            : 0;
        if (countB < countA * 0.85f) return false;
        if (Math.Abs(excessA - excessB) > Math.Min(countA, countB) * 0.05f)
            return excessA > excessB;
        return countB > countA * 1.15f || joins == MountJoin.Right;
    }

    private static int? SolidPanelOffset(ReadOnlySpan<WallSample> samples)
    {
        var total = 0f;
        var center = 0f;
        var rows = 0;
        var solid = 0;
        for (var y = 0; y < DiagonalHeight; y++)
        {
            int first = DiagonalWidth, last = -1, count = 0;
            for (var x = 0; x < DiagonalWidth; x++)
            {
                ref readonly var sample = ref samples[y * DiagonalWidth + x];
                if (sample.Weight < 0.15f) continue;
                first = Math.Min(x, first);
                last = x;
                count++;
                var color = sample.Color / sample.Weight;
                var chroma = Math.Max(color.X, Math.Max(color.Y, color.Z)) - Math.Min(color.X, Math.Min(color.Y, color.Z));
                if (chroma < 34) continue;
                total += chroma;
                center += chroma * x;
            }
            if (count == 0) continue;
            rows++;
            if (count > 0.94f * (last - first + 1)) solid++;
        }
        if (solid < rows * 0.8f || total < 4000) return null;
        return (int)Math.Clamp(MathF.Round(center / total - (DiagonalWidth - 1) * 0.5f), -10, 10);
    }

    private static void ExtendEdge(byte[] rgba, byte[] depth, int edge, int step)
    {
        for (var distance = 0; distance <= 5; distance++)
        {
            var source = edge + distance * step;
            if (rgba[source * 4 + 3] < 128) continue;
            for (var i = edge; i != source; i += step)
            {
                rgba.AsSpan(source * 4, 4).CopyTo(rgba.AsSpan(i * 4));
                depth[i] = depth[source];
            }
            break;
        }
    }

    private static WallArtView SealMountProfile(WallArtView view, int facing, bool opening)
    {
        const int reach = DiagonalWidth - WallHalfThickness;
        var step = facing == 2 ? 1 : -1;
        var edge = step > 0 ? WallHalfThickness : reach - 1;
        var color = view.Color;
        var depth = view.Depth;
        var height = depth.Length / DiagonalWidth;
        Span<int> widths = stackalloc int[height];
        Span<int> histogram = stackalloc int[reach + 1];
        histogram.Clear();
        var rows = 0;
        for (var y = 0; y < height; y++)
        {
            var start = y * DiagonalWidth + edge;
            var width = reach;
            while (width > 0 && color[(start + step * (width - 1)) * 4 + 3] < 96) width--;
            widths[y] = width;
            if (width == 0) continue;
            histogram[width]++;
            rows++;
        }
        if (rows == 0)
        {
            Array.Clear(color);
            Array.Clear(depth);
            return view;
        }
        var median = 1;
        for (var count = rows / 2; median < reach && count >= histogram[median]; median++)
            count -= histogram[median];

        const int standardReach = DiagonalWidth / 2 - WallHalfThickness;
        var shallow = median <= standardReach;
        var extent = 0;
        var extendedRows = 0;
        for (var y = 0; y < height; y++)
        {
            var start = y * DiagonalWidth + edge;
            var width = widths[y];
            if (width == 0) continue;
            var before = widths[Math.Max(y - 1, 0)];
            var after = widths[Math.Min(y + 1, height - 1)];
            if (width > Math.Max(before, after) + 2 && before > 0 && after > 0)
            {
                var limit = Math.Max(before, after) + 1;
                for (var x = limit; x < width; x++) color[(start + step * x) * 4 + 3] = 0;
                width = limit;
            }
            var back = width;
            for (var x = width - 1; x >= 0; x--)
            {
                var i = start + step * x;
                if (color[i * 4 + 3] >= 96) back = x;
            }
            if (back == width) continue;
            if (opening && width > median + 5 && Math.Min(before, after) + 5 < width)
            {
                var limit = Math.Max(median, Math.Min(before, after)) + 1;
                for (var x = limit; x < width; x++) color[(start + step * x) * 4 + 3] = 0;
                width = limit;
            }
            extent = Math.Max(extent, width);
            if (width > standardReach) extendedRows++;
            var flush = opening && shallow && width <= Math.Max(24, median + 5) || back <= 3 || median <= 8 && back <= 7;
            var solid = flush && (opening && shallow || median <= 8);
            var next = -1;
            for (var x = width - 1; x >= 0; x--)
            {
                var i = start + step * x;
                var alpha = color[i * 4 + 3];
                if (alpha >= 96)
                {
                    var wallContact = x == 0 && next == i + step && color[next * 4 + 3] >= 240;
                    if (wallContact || solid && (x < width - 1 || width == 1)) color[i * 4 + 3] = 255;
                    next = i;
                }
                else if (next >= 0 && (solid || flush && x < back))
                {
                    var shade = x < back ? 0.82f + 0.18f * x / back : 1f;
                    for (var c = 0; c < 3; c++)
                        color[i * 4 + c] = (byte)(color[next * 4 + c] * shade);
                    color[i * 4 + 3] = 255;
                    depth[i] = depth[next];
                }
            }
        }
        return CenterProfile(view, step, extendedRows > 2 ? extent : standardReach);
    }

    private static WallArtView CenterProfile(WallArtView view, int step, int extent)
    {
        var (color, depth, _) = view;
        var height = depth.Length / DiagonalWidth;
        var half = Math.Max(DiagonalWidth / 2, (extent + WallHalfThickness + 3) & ~3);
        var area = 2 * half * height;
        var result = half == DiagonalWidth / 2 ? view : new WallArtView(new byte[area * 4], new byte[area], 2 * half);
        for (var y = 0; y < height; y++)
        {
            var src = y * DiagonalWidth + (step > 0 ? 0 : DiagonalWidth - half);
            var dst = y * result.Width + (step > 0 ? half : 0);
            color.AsSpan(src * 4, half * 4).CopyTo(result.Color.AsSpan(dst * 4));
            depth.AsSpan(src, half).CopyTo(result.Depth.AsSpan(dst));
            if (result.Width != DiagonalWidth) continue;
            color.AsSpan(src * 4, half * 4).Clear();
            depth.AsSpan(src, half).Clear();
        }
        return result;
    }

    private static int ProfileOffset(ReadOnlySpan<WallSample> samples, int view, bool wide)
    {
        Span<int> columns = stackalloc int[DiagonalWidth];
        columns.Clear();
        var peak = 0;
        var beyond = 0;
        var sign = view == 2 ? 1 : -1;
        var center = sign == 1 ? 0 : DiagonalWidth - 1;
        for (var y = 0; y < DiagonalHeight; y++)
        for (var x = 0; x < columns.Length; x++)
        {
            ref readonly var sample = ref samples[y * DiagonalWidth + center + sign * x];
            if (sample.Weight <= 0.15f) continue;
            peak = Math.Max(peak, ++columns[x]);
            if (x >= DiagonalWidth / 2) beyond++;
        }
        if (peak == 0 || wide && beyond >= 8) return 0;
        for (var x = 0; x < DiagonalWidth / 2; x++)
            if (columns[x] * 3 >= peak) return sign * (x - WallHalfThickness);
        return 0;
    }

    private readonly record struct Picture(int Left, int Right, int Top, int Bottom, float Depth, int Corner);

    private static bool ContinuousSource(IffFile file, DrawGroupSprite part)
    {
        var (frame, _, w, h, _) = ReadDgrpPart(file, part, 0, null);
        if (frame == null) return false;
        var started = false;
        var gap = 0;
        for (var x = 0; x < w; x++)
        {
            var y = 0;
            while (y < h && frame.Alpha[y * w + x] < 4) y++;
            if (y == h)
            {
                if (started) gap++;
                continue;
            }
            if (gap >= 3) return false;
            started = true;
            gap = 0;
        }
        return started;
    }

    private static bool DetachedProjection(ReadOnlySpan<WallSample> samples, out float center)
    {
        Span<int> columns = stackalloc int[DiagonalWidth];
        columns.Clear();
        var sum = 0f;
        var count = 0;
        for (var i = 0; i < samples.Length; i++)
        {
            ref readonly var v = ref samples[i];
            if (v.Weight < 0.1f || v.Color.W < 128 * v.Weight) continue;
            columns[i % DiagonalWidth]++;
            sum += v.Relief;
            count++;
        }
        center = sum / (Math.Max(1, count) * 64 * MathF.Sqrt(2));
        if (count < 128 || center < 0.2f) return false;
        var outside = 0;
        var gap = 0;
        foreach (var column in columns)
        {
            if (column == 0) gap++;
            else
            {
                if (gap >= 3 && outside >= 10 && outside < count / 12) return true;
                outside += column;
                gap = 0;
            }
        }
        return false;
    }

    private static bool FitSteppedFrame(Span<WallSample> primary, ReadOnlySpan<WallSample> alternate)
    {
        const int w = DiagonalWidth;
        Span<int> columns = stackalloc int[w];
        Span<int> rows = stackalloc int[DiagonalHeight];
        columns.Clear();
        rows.Clear();
        var width = 0;
        var height = 0;
        var count = 0;
        for (var i = 0; i < primary.Length; i++)
        {
            var v = primary[i];
            if (v.Weight < 0.2f || v.Color.W < 200 * v.Weight) continue;
            width = Math.Max(width, ++rows[i / w]);
            height = Math.Max(height, ++columns[i % w]);
            count++;
        }
        if (width < 24 || height < 24 || count < width * height * 0.88f) return false;
        var narrowRows = 0;
        foreach (var occupied in rows)
            if (occupied > 0 && occupied < width / 2 && ++narrowRows > 6) return false;
        var left = 0;
        var right = w - 1;
        while (columns[left] < height * 0.7f) left++;
        while (columns[right] < height * 0.7f) right--;
        if (right - left + 1 < width - 4 || Math.Abs(left + right + 1 - w) > 10) return false;
        width = right - left + 1;
        Span<float> planes = stackalloc float[DiagonalHeight];
        planes.Clear();
        var low = float.MaxValue;
        var high = float.MinValue;
        var flat = 0;
        for (var y = 0; y < rows.Length; y++)
        {
            if (rows[y] < width * 0.85f) continue;
            var sum = 0f;
            var square = 0f;
            var n = 0;
            for (var x = left + width / 8; x <= right - width / 8; x++)
            {
                var v = primary[y * w + x];
                if (v.Weight < 0.2f) continue;
                sum += v.Relief;
                square += v.Relief * v.Relief;
                n++;
            }
            if (n < width * 0.6f) continue;
            var mean = sum / n;
            if (square / n - mean * mean > 4) continue;
            planes[y] = mean;
            low = Math.Min(low, mean);
            high = Math.Max(high, mean);
            flat++;
        }
        if (flat < height * 0.7f || high - low < 6) return false;
        var border = width / 8;
        var start = (w - width) / 2;
        for (var y = 0; y < rows.Length; y++)
        {
            var row = primary.Slice(y * w, w);
            var far = alternate.Slice(y * w + w - right - 1, width);
            row.Slice(left, width).CopyTo(row[start..]);
            row[..start].Clear();
            row[(start + width)..].Clear();
            for (var x = 0; x < width; x++)
                if ((x >= width - border || row[start + x].Weight < 0.1f) && far[x].Weight > 0.1f)
                    row[start + x] = far[x];
        }
        for (var y = 1; y < rows.Length; y++)
        {
            if (rows[y] >= width * 0.85f || planes[y - 1] == 0) continue;
            var end = y;
            while (end < rows.Length && rows[end] < width * 0.85f) end++;
            if (end == rows.Length || end - y > 5 || planes[end] == 0 || planes[y - 1] - planes[end] < 6) continue;
            for (var j = y; j < end; j++)
                primary.Slice(end * w, w).CopyTo(primary.Slice(j * w, w));
        }
        return true;
    }

    private static Picture? PictureFace(ReadOnlySpan<WallSample> samples)
    {
        if (samples.Length != DiagonalWidth * DiagonalHeight) return null;
        Span<int> columns = stackalloc int[DiagonalWidth];
        Span<int> rows = stackalloc int[DiagonalHeight];
        columns.Clear();
        rows.Clear();
        var count = 0;
        var depth = 0f;
        var square = 0f;
        var width = 0;
        var height = 0;
        for (var i = 0; i < samples.Length; i++)
        {
            ref readonly var v = ref samples[i];
            if (v.Weight < 0.2f || v.Color.W < 160 * v.Weight) continue;
            count++;
            depth += v.Relief;
            square += v.Relief * v.Relief;
            width = Math.Max(width, ++rows[i / DiagonalWidth]);
            height = Math.Max(height, ++columns[i % DiagonalWidth]);
        }
        if (width < 18 || height < 18 || count < width * height * 0.91f) return null;
        depth /= count;
        if (depth < 0 || depth > 14 || square / count - depth * depth > 3) return null;
        var l = 0;
        var r = DiagonalWidth - 1;
        var t = 0;
        var b = DiagonalHeight - 1;
        while (columns[l] < height * 0.8f) l++;
        while (columns[r] < height * 0.8f) r--;
        while (rows[t] < width * 0.8f) t++;
        while (rows[b] < width * 0.8f) b--;
        if (r - l < 17 || b - t < 17 || count < (r - l + 1) * (b - t + 1) * 0.95f) return null;
        var corner = 0;
        while (corner < width / 4 && samples[b * DiagonalWidth + r - corner].Weight < 0.2f) corner++;
        return new Picture(l, r, t, b, depth, corner);
    }

    private static bool FitPicture(Span<WallSample> primary, ReadOnlySpan<WallSample> alternate,
        Picture a, Picture b, bool multiTile)
    {
        if (Math.Abs(a.Left - b.Left) > 10 || Math.Abs(a.Right - b.Right) > 10 ||
            Math.Abs(a.Top - b.Top) > 4 || Math.Abs(a.Bottom - b.Bottom) > 4 ||
            a.Corner > a.Depth + 1 || b.Corner > b.Depth + 1) return false;

        if (multiTile)
        {
            // Keep the shared edge in tile coordinates. Only the outer edge can expose a side face.
            if (a.Right + b.Right >= 2 * (DiagonalWidth - PanelPadding) - a.Depth - b.Depth ||
                a.Left + a.Right >= DiagonalWidth) return false;
            var end = a.Right - a.Corner;
            var edge = Math.Min((int)MathF.Ceiling(a.Depth), Math.Min(end - a.Left, b.Right - b.Left));
            for (var y = 0; y < DiagonalHeight; y++)
            {
                var row = y * DiagonalWidth;
                primary.Slice(row + end + 1, DiagonalWidth - end - 1).Clear();
                for (var x = 0; x < edge; x++)
                {
                    var v = alternate[row + b.Right - x];
                    if (v.Weight >= 0.1f || x < a.Corner) primary[row + end - x] = v;
                }
            }
            return true;
        }

        // A mirrored pair can contain reversed lettering. Keep one print and borrow only its far frame.
        var width = Math.Min(a.Right - a.Left, b.Right - b.Left) + 1;
        if (a.Corner >= 3) width -= Math.Min(a.Corner, (int)MathF.Round(a.Depth));
        var left = (a.Left + a.Right + b.Left + b.Right + 4 - 2 * width) / 4;
        if (Math.Abs(2 * left + width - DiagonalWidth) <= 6) left = (DiagonalWidth - width) / 2;
        var cap = 0;
        for (var y = 1; y <= Math.Min(16, Math.Min(a.Top, b.Top)); y++)
        {
            var count = 0;
            for (var x = 0; x < width; x++)
                if (primary[(a.Top - y) * DiagonalWidth + a.Left + x].Weight >= 0.2f &&
                    alternate[(b.Top - y) * DiagonalWidth + b.Right - x].Weight >= 0.2f) count++;
            if (count < width / 5) break;
            cap++;
        }
        if (cap >= 3)
        {
            a = a with { Top = a.Top - cap };
            b = b with { Top = b.Top - cap };
        }
        var top = (a.Top + b.Top) / 2;
        var height = Math.Min(a.Bottom - a.Top, b.Bottom - b.Top) + 1;
        var border = Math.Min(width / 6, Math.Max(2, a.Corner + 1));
        primary.Slice(a.Top * DiagonalWidth, height * DiagonalWidth).CopyTo(primary[(top * DiagonalWidth)..]);
        primary[..(top * DiagonalWidth)].Clear();
        primary[((top + height) * DiagonalWidth)..].Clear();
        for (var y = 0; y < height; y++)
        {
            var row = primary.Slice((top + y) * DiagonalWidth, DiagonalWidth);
            row.Slice(a.Left, width).CopyTo(row[left..]);
            row[..left].Clear();
            row[(left + width)..].Clear();
            var far = alternate.Slice((b.Top + y) * DiagonalWidth + b.Right + 1 - width, width);
            if (cap >= 3 && y < cap + border * 4)
            {
                for (var x = 0; x < width / 2 && x < cap * 4; x++)
                    row[left + width - 1 - x] = far[width - 1 - x];
                continue;
            }
            for (var x = 0; x < width; x++)
                if ((x >= width - border || row[left + x].Weight < 0.1f) && far[x].Weight > 0.1f)
                    row[left + x] = far[x];
        }
        return true;
    }

    private static bool OffCenterLayer(ReadOnlySpan<WallSample> samples)
    {
        var left = 0;
        var right = 0;
        for (var i = 0; i < samples.Length; i++)
        {
            if (samples[i].Weight < 0.15f) continue;
            if (i % DiagonalWidth < DiagonalWidth / 2) left++;
            else right++;
        }
        return Math.Min(left, right) * 4 < Math.Max(left, right);
    }

    private static bool HasRelief(ReadOnlySpan<WallSample> samples)
    {
        var raised = 0;
        foreach (ref readonly var sample in samples)
            if (sample.Weight > 0.3f && sample.Relief > 10 && ++raised > 30) return true;
        return false;
    }

    private static int AlignArt(ReadOnlySpan<WallSample> primary, ReadOnlySpan<WallSample> alternate)
    {
        Span<float> scores = stackalloc float[17];
        scores.Clear();
        for (var i = 0; i < primary.Length; i++)
        {
            ref readonly var a = ref primary[i];
            if (a.Weight < 0.15f) continue;
            var x = i % DiagonalWidth;
            for (var dx = Math.Max(-8, x + 1 - DiagonalWidth); dx <= Math.Min(8, x); dx++)
            {
                ref readonly var b = ref alternate[i - dx];
                if (b.Weight >= 0.15f) scores[dx + 8] += 1 / (1 + Math.Abs(a.Relief - b.Relief));
            }
        }
        var shift = 0;
        var best = 0f;
        for (var i = 0; i < scores.Length; i++)
        {
            if (scores[i] <= best) continue;
            best = scores[i];
            shift = i - 8;
        }
        return shift;
    }

    private static void RestoreCoverage(byte[] color, bool onlyIslands)
    {
        var alpha = ArrayPool<byte>.Shared.Rent(color.Length / 4);
        try
        {
            for (var i = 0; i < color.Length / 4; i++) alpha[i] = color[i * 4 + 3];
            for (var y = 2; y < color.Length / (4 * DiagonalWidth) - 2; y++)
            for (var x = 2; x < DiagonalWidth - 2; x++)
            {
                var i = y * DiagonalWidth + x;
                if (alpha[i] == 0) continue;
                if (onlyIslands && (alpha[i - 2] != 0 || alpha[i + 2] != 0 || alpha[i - 2 * DiagonalWidth] != 0 ||
                    alpha[i + 2 * DiagonalWidth] != 0)) continue;
                if (alpha[i] >= 245 && alpha[i - 1] >= 245 && alpha[i + 1] >= 245 &&
                    alpha[i - DiagonalWidth] >= 245 && alpha[i + DiagonalWidth] >= 245) continue;
                var occupied = 0;
                var opaque = 0;
                var connected = false;
                for (var dy = -2; dy <= 2; dy++)
                for (var dx = -2; dx <= 2; dx++)
                {
                    var value = alpha[i + dy * DiagonalWidth + dx];
                    if (value == 0) continue;
                    if (Math.Abs(dx) == 2 || Math.Abs(dy) == 2) connected = true;
                    if (value >= 128) occupied++;
                    if (value >= 245) opaque++;
                }
                if (!connected && occupied <= 4) color[i * 4 + 3] = 0;
                else if (!onlyIslands && occupied >= 23 && opaque >= 12) color[i * 4 + 3] = 255;
            }
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(alpha);
        }
    }

    private static void CloseArtGaps(byte[] rgba, byte[] depth, int stride)
    {
        for (var i = stride; i < depth.Length - stride; i++)
        {
            if (rgba[i * 4 + 3] >= 128 || rgba[(i - stride) * 4 + 3] < 128) continue;
            var first = i - stride;
            var last = i + stride;
            while (last < depth.Length && last - first <= 4 * stride && rgba[last * 4 + 3] < 128)
                last += stride;
            if (last >= depth.Length || last - first > 4 * stride) continue;
            if (stride == 1 && first / DiagonalWidth != last / DiagonalWidth) continue;
            var a = first;
            var b = last;
            if (Math.Abs(depth[a] - depth[b]) > 4)
            {
                if (depth[a] > depth[b]) b = a;
                else a = b;
            }
            else if (last - first > 3 * stride) continue;
            for (var j = i; j < last; j += stride)
            {
                for (var c = 0; c < 4; c++)
                    rgba[j * 4 + c] = (byte)((rgba[a * 4 + c] + rgba[b * 4 + c]) / 2);
                depth[j] = (byte)((depth[a] + depth[b]) / 2);
            }
        }
    }

    internal static Vector3 UnprojectWallPoint(float sx, float sy, float depth, int sign)
    {
        const float tileWidth = 64;
        const float tileRise = 32;
        const float unitHeight = 80;
        var key = (200 - depth) * (2 * OrthoDepthHalfStep);
        var z = (tileRise * key - sy) / (unitHeight + tileRise * 0.8f);
        var sum = key - 0.8f * z;
        var along = sign * (sum + sign * sx / tileWidth) * 0.5f;
        var outward = (sum - sign * sx / tileWidth) * 0.5f + 0.5f;
        return new Vector3(along, outward, z);
    }

    private static Vector3 RotateWallPoint(Vector3 point, int view) => view switch
    {
        2 => new Vector3(point.Y, -point.X, point.Z),
        6 => new Vector3(-point.Y, point.X, point.Z),
        _ => point
    };

    private readonly record struct ArtVertex(Vector3 Position, Vector4 Color, float Plane);

    private static float FilterDepth(DepthFrame frame, int index, int slope)
    {
        var width = frame.Width;
        var depth = frame.Depth[index];
        if (index < width || index >= frame.Depth.Length - width || index % width == 0 || index % width == width - 1)
            return depth;
        var sum = 0f;
        var count = 0;
        var near = 0;
        var low = 255f;
        var high = 0f;
        for (var y = -1; y <= 1; y++)
        for (var x = -1; x <= 1; x++)
        {
            var j = index + y * width + x;
            if (j == index || frame.Alpha[j] < 8 || frame.Depth[j] is 0 or 255) continue;
            var plane = frame.Depth[j] - x * slope - y * 0.5f;
            low = Math.Min(low, plane);
            high = Math.Max(high, plane);
            count++;
            if (Math.Abs(plane - depth) > 1) continue;
            sum += plane;
            near++;
        }
        if (near == 0 && count >= 4 && high - low <= 3) return (high + low) * 0.5f;
        return (sum + depth * 2) / (near + 2);
    }

    private static void FillPane(byte[] color, byte[] depth)
    {
        for (var y = 0; y < DiagonalHeight; y++)
        {
            var row = y * DiagonalWidth;
            var prior = -1;
            for (var i = row; i < row + DiagonalWidth; i++)
            {
                if (color[i * 4 + 3] < 64) continue;
                if (prior >= 0 && i - prior is > 1 and <= 12)
                {
                    var a = prior;
                    var b = i;
                    if (color[a * 4 + 3] > color[b * 4 + 3] + 32) a = b;
                    if (color[b * 4 + 3] > color[a * 4 + 3] + 32) b = a;
                    for (var j = prior + 1; j < i; j++)
                    {
                        for (var c = 0; c < 4; c++)
                            color[j * 4 + c] = (byte)(((i - j) * color[a * 4 + c] + (j - prior) * color[b * 4 + c]) / (i - prior));
                        depth[j] = depth[a];
                    }
                }
                prior = i;
            }
        }
    }

    private readonly record struct PanelPlane(int Start, int End, float Depth, float Relief, bool Solid, bool Glazed);

    private static PanelPlane? FindPanelPlane(IffFile file, DrawGroupSprite part, int zoom, int sign, bool closedDoor)
    {
        if (zoom != 3) return null;
        var (frame, _, w, h, _) = ReadDgrpPart(file, part, 0, null);
        if (frame == null || !FrameHasPixels(w, h) || w > DiagonalWidth) return null;
        Span<int> columns = stackalloc int[w];
        columns.Clear();
        var slope = (part.Flags & 1) != 0 ? sign : -sign;
        var count = 0;
        var sum = 0f;
        for (var i = 0; i < frame.Alpha.Length; i++)
        {
            if (frame.Alpha[i] is < 4 or > 14 || frame.Depth[i] is 0 or 255) continue;
            columns[i % w]++;
            sum += frame.Depth[i] - DepthSlope(i % w, i / w, slope);
            count++;
        }
        if (count * 2 <= w * h)
        {
            if (!closedDoor) return null;
            var opaque = 0;
            var empty = 0;
            var translucent = 0;
            var flat = 0;
            for (var i = 0; i < frame.Alpha.Length; i++)
            {
                var x = i % w;
                if (frame.Alpha[i] == 0 && x > w / 4 && x < 3 * w / 4 && i / w > h / 3 && i / w < 2 * h / 3) empty++;
                if (frame.Alpha[i] < 16 || frame.Depth[i] is 0 or 255) continue;
                opaque++;
                var sx = part.X + (slope == sign ? w - 1 - x : x) + 0.5f;
                var point = UnprojectWallPoint(sx, part.Y - h + i / w + 0.5f, frame.Depth[i], sign);
                if (Math.Abs(point.Y) < 0.1f) flat++;
                if (frame.Alpha[i] < 27 && x > w / 6 && x < 5 * w / 6) translucent++;
            }
            if (opaque * 3 < w * h * 2 || flat < opaque * 0.7f) return null;
            return new PanelPlane(0, 0, 0, 0, true, translucent > w * h / 60 && empty < w * h / 100);
        }
        var intercept = sum / count;
        var start = 0;
        var end = w - 1;
        while (start < w && columns[start] < h / 2) start++;
        while (end > start && columns[end] < h / 2) end--;
        if (end - start < w / 2) return null;
        var total = 0f;
        var raised = 0;
        var support = 0;
        for (var i = 0; i < frame.Alpha.Length; i++)
        {
            var x = i % w;
            if (x < start || x > end || frame.Depth[i] is 0 or 255) continue;
            var delta = intercept + DepthSlope(x, i / w, slope) - frame.Depth[i];
            if (frame.Alpha[i] is >= 4 and <= 14 && Math.Abs(delta) < 3) support++;
            if (frame.Alpha[i] < 15 || delta < 4) continue;
            total += delta;
            raised++;
        }
        if (support < count * 0.85f) return null;
        var relief = raised < 8 ? 0 : total / raised * OrthoDepthHalfStep / 1.32f;
        return new PanelPlane(start, end, intercept, relief, false, true);
    }

    private static bool IsPlanarGrille(IffFile file, DrawGroupSprite part, int sign)
    {
        var (frame, _, w, h, _) = ReadDgrpPart(file, part, 0, null);
        if (frame == null || w < 12 || w > DiagonalWidth || h < w) return false;
        var slope = (part.Flags & 1) != 0 ? sign : -sign;
        var split = (part.Flags & 1) != 0 ? part.X + w - 32 : 32 - part.X;
        if (split < 1 || split >= w) return false;
        var runs = 0;
        var gap = 0;
        var prior = false;
        var intercept = 0f;
        var support = 0;
        for (var x = 0; x < w; x++)
        {
            var count = 0;
            for (var y = h / 5; y < h - h / 5; y++)
            {
                var i = y * w + x;
                if (frame.Alpha[i] < 15 || frame.Depth[i] is 0 or 255) continue;
                count++;
                intercept += frame.Depth[i] - DepthSlope(x, y, slope);
                support++;
            }
            var solid = count * 2 >= h;
            if ((x == split - 1 || x == split) && !solid) return false;
            if (solid && !prior) runs++;
            if (count * 5 < h) gap++;
            prior = solid;
        }
        if (runs < 5 || gap * 4 < w) return false;
        intercept /= support;
        var aligned = 0;
        for (var y = h / 5; y < h - h / 5; y++)
        for (var x = 0; x < w; x++)
        {
            var i = y * w + x;
            if (frame.Alpha[i] >= 15 && Math.Abs(frame.Depth[i] - DepthSlope(x, y, slope) - intercept) <= 4) aligned++;
        }
        return aligned >= support * 0.85f;
    }

    private static bool SparseRails(DepthFrame frame)
    {
        var clear = 0;
        var rails = 0;
        for (var y = 0; y < frame.Height; y++)
        {
            var row = y * frame.Width;
            if (frame.Alpha[row + frame.Width / 2] == 0) clear++;
            if (frame.Alpha[row + 1] > 0 && frame.Alpha[row + frame.Width - 2] > 0) rails++;
        }
        return clear > frame.Height * 0.8f && rails > frame.Height * 0.55f;
    }

    private static float DepthSlope(int x, int y, int slope) =>
        (1.32f * x * slope / 64 + 0.01f * y) / (2 * OrthoDepthHalfStep);

    private static float? StipplePlane(DepthFrame frame, int slope)
    {
        var w = frame.Width;
        var alpha = frame.Alpha;
        var z = frame.Depth;
        var count = 0;
        var sum = 0f;
        for (var y = 1; y < frame.Height - 1; y++)
        for (var x = 1; x < w - 1; x++)
        {
            var i = y * w + x;
            if (alpha[i] < 28 || alpha[i - 1] + alpha[i + 1] + alpha[i - w] + alpha[i + w] != 0 ||
                alpha[i - w - 1] + alpha[i - w + 1] + alpha[i + w - 1] + alpha[i + w + 1] < 112 ||
                z[i] is 0 or 255) continue;
            sum += z[i] - DepthSlope(x, y, slope);
            count++;
        }
        if (count < 32) return null;
        var intercept = sum / count;
        var support = 0;
        var total = 0;
        for (var i = 0; i < alpha.Length; i++)
        {
            if (alpha[i] < 16) continue;
            total++;
            if (Math.Abs(z[i] - DepthSlope(i % w, i / w, slope) - intercept) < 3) support++;
        }
        return support >= total * 0.75f ? intercept : null;
    }

    private static void FilterStipple(DepthFrame frame, byte[] rgba, int i, ref Vector4 color)
    {
        var w = frame.Width;
        var alpha = frame.Alpha;
        if (i < w || i >= alpha.Length - w || i % w == 0 || i % w == w - 1) return;
        var cardinal = alpha[i - 1] + alpha[i + 1] + alpha[i - w] + alpha[i + w];
        var diagonal = alpha[i - w - 1] + alpha[i - w + 1] + alpha[i + w - 1] + alpha[i + w + 1];
        if (alpha[i] == 0 && cardinal >= 112 && diagonal <= 62)
        {
            Vector4 Read(int j) => new(rgba[4 * j], rgba[4 * j + 1], rgba[4 * j + 2], 128);
            color = (Read(i - 1) + Read(i + 1) + Read(i - w) + Read(i + w)) * 0.25f;
        }
        else if (alpha[i] >= 28 && cardinal <= 62 && diagonal >= 93)
        {
            color.W = 128;
        }
    }

    private static bool ProjectArt(IffFile file, DrawGroupSprite part, int zoom, int sign, int view,
        Span<WallSample> samples, bool rear = false, bool frameLayer = false, bool joined = false,
        int elevation = -1, Span<int> levels = default, PanelPlane? panel = null, float? centerDepth = null)
    {
        var (frame, legacy, w, h, palette) = ReadDgrpPart(file, part, 0, null);
        if (frame == null && legacy == null || !FrameHasPixels(w, h)) return false;
        var rgba = GetPartRgbaBytes(file, part, frame, legacy, w, h, palette);
        if (rgba is null) return false;
        if (rear && frame is null) return false;
        var flip = (part.Flags & 1) != 0;
        var slope = flip ? sign : -sign;
        var stipple = frame != null && zoom == 3 ? StipplePlane(frame, slope) : null;
        var plane = frameLayer && h > 2 * w && w > 0 && frame != null && SparseRails(frame);
        var scale = 1 << (3 - zoom);
        var origin = new Vector3(-part.Offset2 / 16, -part.Offset3 / 16, part.Offset1 / 5);
        if (!float.IsFinite(origin.LengthSquared())) return false;
        var count = 0;
        const int shift = DiagonalWidth / 2 - WallHalfThickness;
        var edge = view is 0 or 4 ? 0 : view == 2 ? -shift : shift;
        var faceSlope = view is 2 or 6 ? -slope : slope;
        Span<float> planes = stackalloc float[PlaneBins];
        var usePlanes = zoom == 3 && frame != null && !plane && panel == null && !stipple.HasValue &&
            (!rear || view is 2 or 6) && FitWallPlanes(frame, faceSlope, planes);
        var rows = ArrayPool<ArtVertex>.Shared.Rent(w * 2);
        try
        {
            for (var y = 0; y < h; y++)
            {
                var row = rows.AsSpan((y & 1) * w, w);
                var prior = rows.AsSpan(((y + 1) & 1) * w, w);
                row.Clear();
                for (var x = 0; x < w; x++)
                {
                    var index = y * w + (flip ? w - 1 - x : x);
                    var pixel = index * 4;
                    var color = new Vector4(rgba[pixel], rgba[pixel + 1], rgba[pixel + 2], rgba[pixel + 3]);
                    if (stipple.HasValue) FilterStipple(frame!, rgba, index, ref color);
                    if (color.W == 0) continue;
                    var surface = float.NaN;
                    float depth;
                    if (stipple.HasValue)
                    {
                        var fitted = stipple.Value + DepthSlope(index % w, y, slope);
                        var raw = frame!.Depth[index];
                        depth = view is 2 or 6 && Math.Abs(raw - fitted) < 10 ? raw : fitted;
                    }
                    else
                    {
                        var raw = frame?.Depth[index] ?? 0;
                        if (rear && raw is 0 or 255) continue;
                        depth = raw;
                        if (zoom == 3 && raw is > 0 and < 255)
                        {
                            if (usePlanes && !FitSurfaceDepth(frame!, index, faceSlope, view, planes, ref depth, out surface))
                                continue;
                            if (float.IsNaN(surface)) depth = FilterDepth(frame!, index, slope);
                        }
                    }
                    var sx = (part.X + x + 0.5f) * scale;
                    var sy = (part.Y - h + y + 0.5f) * scale;
                    var point = depth is > 0 and < 255
                        ? UnprojectWallPoint(sx, sy, depth, sign)
                        : new Vector3(sx / 64 - sign * 0.5f, 0, (sx * sign * 0.5f - 32 - sy) / 80);
                    if (plane || panel.HasValue)
                    {
                        var normal = panel.HasValue ? 0f : 0.045f;
                        if (panel is { Solid: false } pane && index % w >= pane.Start && index % w <= pane.End &&
                            color.W > 112 && pane.Depth + DepthSlope(index % w, y, slope) - depth > 3)
                            normal = pane.Relief;
                        if (panel is { Solid: true } && Math.Abs(point.X - sign * point.Y) < 0.28f && point.Y < 0.23f)
                            normal = Math.Clamp(point.Y - 0.025f, 0, 0.12f);
                        point = new Vector3(sx / 64 + sign * (normal - 0.5f), normal,
                            (sx * sign * 0.5f + 64 * (normal - 0.5f) - sy) / 80);
                    }
                    if (centerDepth is { } middle)
                    {
                        var delta = (middle - origin.Y - point.Y) * 0.4f;
                        point += new Vector3(delta * sign, delta, delta * 0.8f);
                    }
                    point += origin;
                    if (elevation >= 0 && (color.W < 128 || Math.Abs(80 * point.Z - elevation) > 2.5f)) continue;
                    if (rear) point = new Vector3(-point.X, 1 - point.Y, point.Z);
                    if (view == 0) point.Y -= 1;

                    if (joined && (view is 2 or 6) && point.Y > 0.25f && Math.Abs(point.X) > 0.55f) continue;
                    if (!levels.IsEmpty && point.Y > 1f / 3 && color.W >= 128)
                    {
                        var level = (int)MathF.Round(80 * point.Z);
                        if ((uint)level < levels.Length) levels[level]++;
                    }
                    var rotated = RotateWallPoint(point, view);
                    var relief = rotated.Y * 64 * MathF.Sqrt(2);
                    var px = (DiagonalWidth - 1) * 0.5f + edge + rotated.X * 64 * MathF.Sqrt(2);
                    var py = DiagonalHeight - 0.5f + relief * 0.5f - 80 * rotated.Z;
                    if (px < -8 || px >= DiagonalWidth + 8 || py < -8 || py >= samples.Length / DiagonalWidth + 8) continue;
                    count++;
                    row[x] = new ArtVertex(new Vector3(px, py, relief), color, surface);
                    for (var v = Math.Max(0, (int)py); v <= py + 1 && v < samples.Length / DiagonalWidth; v++)
                    for (var u = Math.Max(0, (int)px); u <= px + 1 && u < DiagonalWidth; u++)
                    {
                        var weight = (1 - Math.Abs(px - u)) * (1 - Math.Abs(py - v));
                        samples[v * DiagonalWidth + u].AddVertex(color, relief, weight);
                    }
                }
                if (y == 0) continue;
                for (var x = 1; x < w; x++)
                {
                    ref var a = ref prior[x - 1];
                    ref var b = ref prior[x];
                    ref var c = ref row[x - 1];
                    ref var d = ref row[x];
                    if (a.Plane == b.Plane && a.Plane == c.Plane && a.Plane == d.Plane &&
                        a.Color.W > 0 && b.Color.W > 0 && c.Color.W > 0 && d.Color.W > 0)
                    {
                        SampleWallPlane(a, b, c, d, samples);
                    }
                    else if (EdgeLengthSquared(a, d) < EdgeLengthSquared(b, c))
                    {
                        RasterizeArtTriangle(a, b, d, samples);
                        RasterizeArtTriangle(a, d, c, samples);
                    }
                    else
                    {
                        RasterizeArtTriangle(a, b, c, samples);
                        RasterizeArtTriangle(b, d, c, samples);
                    }
                }
            }
        }
        finally
        {
            ArrayPool<ArtVertex>.Shared.Return(rows);
        }
        return count > 0;
    }

    private static float EdgeLengthSquared(in ArtVertex a, in ArtVertex b) =>
        a.Color.W == 0 || b.Color.W == 0 ? float.PositiveInfinity : Vector3.DistanceSquared(a.Position, b.Position);

    private static void SampleWallPlane(in ArtVertex a, in ArtVertex b, in ArtVertex c, in ArtVertex d,
        Span<WallSample> samples)
    {
        // Inverse of a projected source texel quad. Vertical source lines stay vertical.
        var dx = b.Position.X - a.Position.X;
        var dy = c.Position.Y - a.Position.Y;
        if (dx <= 0 || dy <= 0) return;
        var height = samples.Length / DiagonalWidth;
        var left = Math.Max(0, (int)MathF.Ceiling(a.Position.X));
        var right = Math.Min(DiagonalWidth, (int)MathF.Ceiling(b.Position.X));
        for (var x = left; x < right; x++)
        {
            var u = (x - a.Position.X) / dx;
            var top = a.Position.Y + u * (b.Position.Y - a.Position.Y);
            var y = (int)MathF.Ceiling(top);
            if ((uint)y >= height || y >= top + dy) continue;
            var v = (y - top) / dy;
            var alpha = float.Lerp(float.Lerp(a.Color.W, b.Color.W, u), float.Lerp(c.Color.W, d.Color.W, u), v);
            var su = u * u / (u * u + (1 - u) * (1 - u));
            var sv = v * v / (v * v + (1 - v) * (1 - v));
            var color = Vector4.Lerp(Vector4.Lerp(a.Color, b.Color, su), Vector4.Lerp(c.Color, d.Color, su), sv);
            color.W = alpha;
            samples[y * DiagonalWidth + x].SetSurface(color, a.Position.Z);
        }
    }

    private static void RasterizeArtTriangle(in ArtVertex a, in ArtVertex b, in ArtVertex c, Span<WallSample> samples)
    {
        if (a.Color.W == 0 || b.Color.W == 0 || c.Color.W == 0) return;
        var ab = b.Position - a.Position;
        var ac = c.Position - a.Position;
        var area = ab.X * ac.Y - ab.Y * ac.X;
        const float maxEdgeSquared = 8 * 8;
        if (area < 0.05f || ab.LengthSquared() > maxEdgeSquared || ac.LengthSquared() > maxEdgeSquared ||
            (ab - ac).LengthSquared() > maxEdgeSquared) return;
        var lo = Vector3.Max(Vector3.Zero, Vector3.Min(a.Position, Vector3.Min(b.Position, c.Position)));
        var hi = Vector3.Min(new Vector3(DiagonalWidth - 1, samples.Length / DiagonalWidth - 1, 0),
            Vector3.Max(a.Position, Vector3.Max(b.Position, c.Position)));
        for (var y = (int)MathF.Ceiling(lo.Y); y <= hi.Y; y++)
        for (var x = (int)MathF.Ceiling(lo.X); x <= hi.X; x++)
        {
            var dx = x - a.Position.X;
            var dy = y - a.Position.Y;
            var u = (dx * ac.Y - dy * ac.X) / area;
            var v = (ab.X * dy - ab.Y * dx) / area;
            if (u < 0 || v < 0 || u + v > 1) continue;
            var z = a.Position.Z + u * ab.Z + v * ac.Z;
            samples[y * DiagonalWidth + x].SetSurface(a.Color * (1 - u - v) + b.Color * u + c.Color * v, z);
        }
    }
}
