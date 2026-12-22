using System.Buffers;
using System.Numerics;
using System.Runtime.CompilerServices;
using SimsEngine.Formats;

namespace SimsSimulation;

internal static partial class SceneExporter
{
    private const int PlaneBins = 1024;
    private const int PlaneOrigin = PlaneBins / 2;
    private readonly record struct DepthBand(float Sum, int Count);

    private static bool FitWallPlanes(DepthFrame frame, int slope, Span<float> planes)
    {
        // Subtract the known isometric depth slope. Parallel planes become peaks in the residual.
        var w = frame.Width;
        var h = frame.Height;
        if (w < 2 || h < 2 || w > 384 || h > 512) return false;
        Span<DepthBand> bins = stackalloc DepthBand[PlaneBins];
        bins.Clear();
        for (var y = 0; y < h; y++)
        for (var x = 0; x < w; x++)
        {
            var i = y * w + x;
            if (frame.Alpha[i] < 4 || frame.Depth[i] is 0 or 255) continue;
            var intercept = frame.Depth[i] - DepthSlope(x, y, slope);
            var j = (int)MathF.Round(intercept) + PlaneOrigin;
            if ((uint)j >= bins.Length) continue;
            ref var band = ref bins[j];
            band = new DepthBand(band.Sum + intercept, band.Count + 1);
        }

        planes.Fill(float.NaN);
        var found = false;
        for (var j = 1; j < bins.Length - 1; j++)
        {
            var peak = bins[j];
            if (peak.Count < Math.Max(16, w * h / 32) || peak.Count < bins[j - 1].Count ||
                peak.Count <= bins[j + 1].Count) continue;
            var sum = peak.Sum;
            var count = peak.Count;
            for (var k = j - 1; k <= j + 1; k += 2)
            {
                var other = bins[k];
                if (other.Count == 0 || Math.Abs(other.Sum / other.Count - peak.Sum / peak.Count) > 1.05f) continue;
                sum += other.Sum;
                count += other.Count;
            }
            var center = sum / count;
            for (var k = j - 1; k <= j + 1; k++)
                if (float.IsNaN(planes[k]) || Math.Abs(center - (k - PlaneOrigin)) < Math.Abs(planes[k] - (k - PlaneOrigin)))
                    planes[k] = center;
            found = true;
        }
        return found;
    }

    private static bool FitSurfaceDepth(DepthFrame frame, int i, int slope, int view, ReadOnlySpan<float> planes,
        ref float depth, out float surface)
    {
        surface = float.NaN;
        var w = frame.Width;
        var x = i % w;
        var alpha = frame.Alpha;
        if (i < w || i >= alpha.Length - w || x == 0 || x == w - 1 ||
            alpha[i - 1] == 0 || alpha[i + 1] == 0 || alpha[i - w] == 0 || alpha[i + w] == 0) return true;
        var z = frame.Depth;
        var raw = z[i];
        if (z[i - w] - raw is not (-1 or 0) || z[i + w] - raw is not (0 or 1)) return true;

        // A vertical side has the opposite depth slope and projects to zero width head-on.
        if (view == 4 && z[i - 1] == raw + slope && z[i + 1] == raw - slope &&
            z[i - w - 1] - z[i - w + 1] == 2 * slope && z[i + w - 1] - z[i + w + 1] == 2 * slope)
            return false;

        if (Math.Abs(z[i - 1] + slope - raw) > 1 || Math.Abs(z[i + 1] - slope - raw) > 1) return true;
        var delta = DepthSlope(x, i / w, slope);
        var bin = (int)MathF.Round(raw - delta) + PlaneOrigin;
        if ((uint)bin < planes.Length && Math.Abs(planes[bin] + delta - raw) <= 0.8f)
        {
            surface = planes[bin];
            depth = surface + delta;
        }
        return true;
    }

    private readonly struct WallCamera
    {
        private readonly DepthFrame? frame;
        private readonly DrawGroupSprite part;
        private readonly int sign;

        public WallCamera(IffFile file, DrawGroupSprite part, int sign)
        {
            (frame, _, _, _, _) = ReadDgrpPart(file, part, 0, null);
            this.part = part;
            this.sign = sign;
        }

        public bool Contradicts(int x, int y, float relief)
        {
            if (frame == null) return false;
            var scale = 64 * MathF.Sqrt(2);
            var along = ((x - (DiagonalWidth - 1) * 0.5f) / scale + part.Offset2 / 16) * sign;
            var outward = relief / scale + part.Offset3 / 16 - 0.5f;
            var z = (DiagonalHeight - 0.5f + relief * 0.5f - y) / 80 - part.Offset1 / 5;
            var u = (int)MathF.Floor(64 * sign * (along - outward) - part.X);
            var v = (int)MathF.Floor(32 * (along + outward) - 80 * z - part.Y + frame.Height);
            if ((part.Flags & 1) != 0) u = frame.Width - 1 - u;
            if (u < 1 || v < 1 || u >= frame.Width - 1 || v >= frame.Height - 1) return false;
            var expected = 200 - (along + outward + 0.8f * z) / (2 * OrthoDepthHalfStep);
            var i = v * frame.Width + u;
            // A closer observation can hide this point. Only clear space in front of an opaque surface rules it out.
            return Behind(frame, i, expected) && Behind(frame, i - 1, expected) && Behind(frame, i + 1, expected)
                && Behind(frame, i - frame.Width, expected) && Behind(frame, i + frame.Width, expected);
        }

        private static bool Behind(DepthFrame frame, int i, float depth) =>
            frame.Alpha[i] >= 28 && frame.Depth[i] is > 0 and < 255 && frame.Depth[i] > depth + 3;
    }

    private static void CompleteShelfBack(WallArtView panel)
    {
        var (color, depth, w) = panel;
        var height = depth.Length / w;
        Span<int> columns = stackalloc int[w];
        Span<int> ledges = stackalloc int[height];
        columns.Clear();
        ledges.Clear();
        var peak = 0;
        var rows = 0;
        for (var y = 12; y < height - 12; y++)
        {
            for (var x = 0; x < w; x++)
            {
                var i = y * w + x;
                if (color[4 * i + 3] < 128) continue;
                peak = Math.Max(peak, ++columns[x]);
                if (color[4 * (i + w) + 3] >= 128 || color[4 * (i - 9 * w) + 3] < 128 ||
                    depth[i - 9 * w] - depth[i] < 5) continue;
                var j = i + w;
                while (j < i + 10 * w && color[4 * j + 3] < 128) j += w;
                if (color[4 * j + 3] >= 128 && depth[j] - depth[i] > 14 &&
                    color[4 * (j + 2 * w) + 3] >= 128 && Math.Abs(depth[j + 2 * w] - depth[j] - 1) <= 2)
                    ledges[y]++;
            }
            if (ledges[y] >= w / 4 && ledges[y - 1] < w / 4) rows++;
        }
        if (rows < 2) return;

        var left = 0;
        var right = w - 1;
        while (left < w && columns[left] < peak * 0.75f) left++;
        while (right > left && columns[right] < peak * 0.75f) right--;
        if (right - left < w / 3) return;
        for (var x = left; x <= right; x++)
            if (columns[x] < peak * 0.65f) return;
        for (var y = 12; y < height - 12; y++)
        {
            if (ledges[y] < w / 4) continue;
            for (var x = left; x <= right; x++)
            {
                var i = y * w + x;
                if (color[4 * i + 3] < 128) i -= w;
                if (color[4 * (i + w) + 3] >= 128) i += w;
                if (color[4 * i + 3] < 128) continue;
                var j = i + w;
                while (j < i + 9 * w && color[4 * j + 3] < 192) j += w;
                if (color[4 * j + 3] < 192 || depth[j] - depth[i] < 14 || color[4 * (j + 2 * w) + 3] < 192) continue;
                color[4 * i + 3] = 255;
                for (var k = j; k > i; k -= w)
                {
                    color.AsSpan(4 * (j + 2 * w), 4).CopyTo(color.AsSpan(4 * k));
                    depth[k] = (byte)(depth[j] - (j - k) / w / 2);
                }
            }
        }
        for (var y = 1; y < height - 1; y++)
        {
            var row = y * w;
            var opaque = 0;
            for (var x = left; x <= right; x++)
                if (color[(row + x) * 4 + 3] >= 180) opaque++;
            if (opaque * 5 < (right - left) * 4)
            {
                if (opaque * 5 < right - left && (color[4 * (row + w / 2 - w) + 3] >= 180 ||
                    color[4 * (row + w / 2 + w) + 3] >= 180))
                    for (var x = left + 3; x <= right - 3; x++)
                        color[(row + x) * 4 + 3] = 0;
                continue;
            }
            for (var side = 0; side < 2; side++)
            {
                var edge = row + (side == 0 ? left : right);
                var step = side == 0 ? 1 : -1;
                for (var k = 1; k <= 2 && (uint)(edge - row - k * step) < w; k++)
                    color[(edge - k * step) * 4 + 3] = 0;
                for (var k = 2; k >= 0; k--)
                {
                    var i = edge + step * k;
                    if (color[i * 4 + 3] < 128 && color[(i + step) * 4 + 3] >= 192)
                    {
                        color.AsSpan((i + step) * 4, 4).CopyTo(color.AsSpan(i * 4));
                        depth[i] = depth[i + step];
                    }
                    if (color[i * 4 + 3] >= 128) color[i * 4 + 3] = 255;
                }
            }
        }
    }

    internal static void RefineWallCoverage(WallArtView panel)
    {
        var w = panel.Width;
        var count = panel.Depth.Length;
        var color = panel.Color;
        var alpha = ArrayPool<byte>.Shared.Rent(count);
        try
        {
            for (var i = 0; i < count; i++) alpha[i] = color[4 * i + 3];
            for (var y = 3; y < count / w - 3; y++)
            for (var x = 3; x < w - 3; x++)
            {
                var i = y * w + x;
                if (alpha[i] < 128 && alpha[i - 1] >= 180)
                    BridgeSurface(panel, alpha, i, x);
                if (alpha[i] < 128 && color[i * 4 + 3] >= 128) continue;
                var left = alpha[i - 1];
                var right = alpha[i + 1];
                var up = alpha[i - w];
                var down = alpha[i + w];
                if (left == 0 && right >= 160 || right == 0 && left >= 160)
                    RefineRim(panel, alpha, i, w, left == 0 ? 1 : -1);
                else if (up == 0 && down >= 160 || down == 0 && up >= 160)
                    RefineRim(panel, alpha, i, 1, up == 0 ? w : -w);
                else if (alpha[i] != 0 && (left | right | up | down) == 0 &&
                    alpha[i - w - 1] == 0 && alpha[i - w + 1] == 0 && alpha[i + w - 1] == 0 && alpha[i + w + 1] == 0)
                    color[4 * i + 3] = 0;
            }
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(alpha);
        }
    }

    private static void BridgeSurface(WallArtView panel, byte[] alpha, int start, int x)
    {
        var w = panel.Width;
        var end = start;
        while (end - start < 6 && x + end - start < w - 3 && alpha[end] < 128) end++;
        var span = end - start;
        if (span > 5 || x + span >= w - 3 || alpha[end] < 180) return;
        var z = panel.Depth;
        var narrow = span <= 3;
        var margin = narrow ? 2 : 5;
        if (x < margin || x + span > w - margin || Math.Abs(z[start - 1] - z[end]) > 3) return;
        var bottom = start;
        var limit = narrow ? 12 : 6;
        var missing = false;
        while (bottom < z.Length - margin * w && bottom - start < limit * w &&
               alpha.AsSpan(bottom, span).ContainsAnyInRange((byte)0, (byte)127))
        {
            for (var d = 1; d <= margin; d++)
                if (alpha[bottom - d] < 150 || alpha[bottom + span - 1 + d] < 150) return;
            missing |= alpha.AsSpan(bottom, span).Contains((byte)0);
            bottom += w;
        }
        if (!missing || start < margin * w || bottom >= z.Length - margin * w) return;
        var threshold = narrow ? (byte)111 : (byte)149;
        for (var d = 0; d < (narrow ? 1 : margin); d++)
        {
            if (alpha.AsSpan(start - (d + 1) * w - margin, span + 2 * margin).ContainsAnyInRange((byte)0, threshold) ||
                alpha.AsSpan(bottom + d * w - margin, span + 2 * margin).ContainsAnyInRange((byte)0, threshold)) return;
        }
        if (!narrow || bottom - start <= span * w)
        {
            for (var d = margin; d <= 8; d++)
            {
                if (start >= (d + 1) * w && alpha[start - (d + 1) * w] == 0) return;
                if (bottom < z.Length - d * w && alpha[bottom + d * w] == 0) return;
            }
        }
        var rgba = panel.Color;
        for (var i = 0; i < span; i++)
        {
            var a = start - w + i;
            var b = bottom + i;
            if (Math.Abs(z[b] - z[a] - (b - a) / w * WallDepthConfig[2][4]) > 3 ||
                Math.Abs(z[a] - z[start - 1]) > 3) return;
        }
        for (var i = 0; i < span; i++)
        {
            var a = start - w + i;
            var b = bottom + i;
            for (var j = a + w; j < b; j += w)
            {
                if (alpha[j] >= 128) continue;
                for (var c = 0; c < 4; c++)
                    rgba[4 * j + c] = (byte)(((b - j) * rgba[4 * a + c] + (j - a) * rgba[4 * b + c]) / (b - a));
                z[j] = (byte)(((b - j) * z[a] + (j - a) * z[b]) / (b - a));
            }
        }
    }

    private static void RefineRim(WallArtView panel, byte[] alpha, int i, int stride, int inward)
    {
        var full = 0;
        var empty = 0;
        var support = 0;
        for (var d = -3; d <= 3; d++)
        {
            if (d == 0) continue;
            var j = i + d * stride;
            if (alpha[j] >= 180) full++;
            if (alpha[j] < 64) empty++;
            if (alpha[j + inward] >= 150 && alpha[j - inward] < 64) support++;
        }
        if (support < 5) return;
        var rgba = panel.Color;
        if (empty >= 5 || empty >= 2 && full == 0 && alpha[i] < 128)
            rgba[i * 4 + 3] = 0;
        else if (full >= 5 && alpha[i] < 160)
        {
            var a = i - stride;
            var b = i + stride;
            if (alpha[a] < 180 || alpha[b] < 180 || Math.Abs(panel.Depth[a] - panel.Depth[b]) > 3) return;
            for (var c = 0; c < 4; c++)
                rgba[i * 4 + c] = (byte)((rgba[4 * a + c] + rgba[4 * b + c]) / 2);
            panel.Depth[i] = (byte)((panel.Depth[a] + panel.Depth[b]) / 2);
        }
    }

    private sealed record PanelShading(byte[]? Left, byte[]? Right, WallArtView Result);
    private static readonly ConditionalWeakTable<WallArtView, PanelShading> panelShading = new();

    internal static WallArtView MatchPanelSlopes(WallArtView panel, WallArtView? left, WallArtView? right)
    {
        if (panelShading.TryGetValue(panel, out var cached) &&
            cached.Left == left?.Color && cached.Right == right?.Color) return cached.Result;
        byte[]? color = null;
        if (left != null) MatchSlope(panel, left, 1, ref color);
        if (right != null) MatchSlope(panel, right, -1, ref color);
        var result = color == null ? panel : panel with { Color = color };
        panelShading.AddOrUpdate(panel, new PanelShading(left?.Color, right?.Color, result));
        return result;
    }

    private static void MatchSlope(WallArtView panel, WallArtView neighbor, int step, ref byte[]? color)
    {
        const int w = DiagonalWidth;
        const int radius = 6;
        var edge = step > 0 ? PanelPadding : w - PanelPadding - 1;
        var height = Math.Min(panel.Depth.Length, neighbor.Depth.Length) / w;
        for (var y = 0; y < height; y++)
        {
            var a = y * w + edge;
            var b = a + step * (PanelWidth - 1);
            if (panel.Color[4 * a + 3] < 220 || neighbor.Color[4 * b + 3] < 220) continue;
            if (FlatRun(panel, a, step) && FlatRun(neighbor, b, -step))
                BlendRow(panel, neighbor, a, step, ref color, 7);
            else
                BlendCurvedEdge(panel, neighbor, a, step, ref color);
        }

        static bool FlatRun(WallArtView panel, int start, int step)
        {
            var anchor = start + step * 7;
            for (var d = 5; d <= 10; d++)
            {
                var j = start + step * d;
                if (panel.Color[j * 4 + 3] < 220 || Math.Abs(panel.Depth[j] - panel.Depth[anchor]) > 3 ||
                    Math.Abs(panel.Color[j * 4 + 1] - panel.Color[anchor * 4 + 1]) > 15) return false;
            }
            return true;
        }

        var first = -1;
        var last = -1;
        var support = 0;
        for (var y = radius; y <= height; y++)
        {
            var a = y * w + edge;
            var b = a + step * (PanelWidth - 1);
            if (y < height - radius && Slopes(panel, a) && Slopes(neighbor, b) &&
                Math.Abs(panel.Depth[a] - neighbor.Depth[b]) <= 5)
            {
                if (first < 0) first = y;
                last = y;
                support++;
            }
            if (first < 0 || y - last <= radius) continue;
            if (support >= 2 * radius)
                for (var row = Math.Max(0, first - 2 * radius); row <= last + radius; row++)
                    BlendRow(panel, neighbor, row * w + edge, step, ref color);
            first = last = -1;
            support = 0;
        }

        static bool Slopes(WallArtView panel, int i)
        {
            var top = i - radius * w;
            var bottom = i + radius * w;
            return panel.Color[top * 4 + 3] >= 220 && panel.Color[bottom * 4 + 3] >= 220 &&
                panel.Depth[top] - panel.Depth[bottom] is >= 3 and <= 16;
        }
    }

    private static void BlendCurvedEdge(WallArtView panel, WallArtView neighbor, int a, int step, ref byte[]? color)
    {
        var b = a + step * (PanelWidth - 1);
        if (Math.Abs(panel.Depth[a] - neighbor.Depth[b]) > 5) return;
        var reach = 0;
        for (; reach < 10; reach++)
        {
            var u = a + reach * step;
            var v = b - reach * step;
            if (panel.Color[4 * u + 3] < 150 || neighbor.Color[4 * v + 3] < 150 ||
                Math.Abs(panel.Depth[u] - panel.Depth[a]) > 5 || Math.Abs(neighbor.Depth[v] - neighbor.Depth[b]) > 5) break;
            var d = panel.Color[4 * u + 1] - neighbor.Color[4 * v + 1];
            if (Math.Abs(d) > 110 || Math.Abs(panel.Color[4 * u] - neighbor.Color[4 * v] - d) > 22 ||
                Math.Abs(panel.Color[4 * u + 2] - neighbor.Color[4 * v + 2] - d) > 22) break;
        }
        if (reach < 2) return;
        color ??= (byte[])panel.Color.Clone();
        for (var k = 0; k < reach; k++)
        for (var c = 0; c < 3; c++)
        {
            var u = 4 * (a + k * step) + c;
            var v = 4 * (b - k * step) + c;
            var weight = (reach - k) / (float)(reach * 2 + 1);
            color[u] = (byte)MathF.Round(panel.Color[u] + weight * (neighbor.Color[v] - panel.Color[u]));
        }
    }

    private static void BlendRow(WallArtView panel, WallArtView neighbor, int a, int step, ref byte[]? color, int width = 4)
    {
        var b = a + step * (PanelWidth - 1);
        if (Math.Abs(panel.Depth[a] - neighbor.Depth[b]) > 5) return;
        for (var k = 0; k <= width; k++)
        {
            var u = a + k * step;
            var v = b - k * step;
            if (panel.Color[u * 4 + 3] < 220 || neighbor.Color[v * 4 + 3] < 220 ||
                Math.Abs(panel.Depth[u] - panel.Depth[a]) > 7 || Math.Abs(neighbor.Depth[v] - neighbor.Depth[b]) > 7) return;
        }
        for (var c = 0; c < 3; c++)
        {
            if (Math.Abs(panel.Color[(a + width * step) * 4 + c] - neighbor.Color[(b - width * step) * 4 + c]) <= 80) continue;
            if (width > 4) return;
            width = 1;
            break;
        }
        color ??= (byte[])panel.Color.Clone();
        for (var c = 0; c < 3; c++)
        {
            var start = panel.Color[(a + width * step) * 4 + c];
            var end = neighbor.Color[(b - width * step) * 4 + c];
            for (var k = 0; k < width; k++)
            {
                var t = (width - k) / (float)(width * 2 + 1);
                var index = (a + k * step) * 4 + c;
                var target = start + t * (end - start);
                var weight = 1 - k / (float)width;
                color[index] = (byte)MathF.Round(panel.Color[index] + weight * (target - panel.Color[index]));
            }
        }
    }

    private static bool MatchingSculptedSurface(ReadOnlySpan<WallSample> a, ReadOnlySpan<WallSample> b, int shift)
    {
        var count = 0;
        var single = 0;
        var different = 0;
        var sum = 0f;
        var squares = 0f;
        for (var i = 0; i < a.Length; i++)
        {
            if ((uint)(i % DiagonalWidth - shift) >= DiagonalWidth) continue;
            ref readonly var first = ref a[i];
            ref readonly var second = ref b[i - shift];
            if (first.Weight < 0.12f || second.Weight < 0.12f)
            {
                if (first.Weight >= 0.12f || second.Weight >= 0.12f) single++;
                continue;
            }
            var delta = first.Color / first.Weight - second.Color / second.Weight;
            var light = (delta.X + 2 * delta.Y + delta.Z) * 0.25f;
            if (Math.Abs(delta.X - light) + Math.Abs(delta.Y - light) + Math.Abs(delta.Z - light) > 45 ||
                Math.Abs(light) > 70) different++;
            count++;
            sum += first.Relief;
            squares += first.Relief * first.Relief;
        }
        return count >= 64 && different * 6 < count && single * 6 > count && squares - sum * sum / count > 9 * count;
    }

    internal static void RefineWallMatte(WallArtView panel, MountJoin joins = MountJoin.None, bool overlapping = false, int view = 4)
    {
        var (rgba, depth, w) = panel;
        if (depth.Length < 7 * w || w < 7) return;
        RefineRailAlpha(panel);
        var matteStart = view == 2 ? w / 2 + WallHalfThickness : (joins & MountJoin.Left) != 0 ? PanelPadding + 2 : 1;
        var matteEnd = view == 6 ? w / 2 - WallHalfThickness : (joins & MountJoin.Right) != 0 ? w - PanelPadding - 2 : w - 1;
        Span<byte> rows = stackalloc byte[3 * w * 4];
        rgba.AsSpan(0, rows.Length).CopyTo(rows);
        for (var y = 1; y < depth.Length / w - 1; y++)
        {
            if (y > 1)
            {
                rows[(4 * w)..].CopyTo(rows);
                rgba.AsSpan((y + 1) * 4 * w, w * 4).CopyTo(rows[(8 * w)..]);
            }
            for (var x = 1; x < w - 1; x++)
            {
                var i = y * w + x;
                var p = (w + x) * 4;
                var alpha = rows[p + 3];
                if (alpha < 64) continue;
                if (alpha >= 96 && alpha < 224)
                {
                    for (var axis = 0; axis < 2; axis++)
                    {
                        var step = axis == 0 ? 1 : w;
                        var along = axis == 0 ? w : 1;
                        if (rows[p + 3 - 4 * along] == alpha && rows[p + 3 + 4 * along] == alpha) continue;
                        var a = rows[p + 3 - step * 4];
                        var b = rows[p + 3 + step * 4];
                        if (Math.Min(a, b) < 180 || Math.Max(a, b) < 224 ||
                            Math.Abs(depth[i] - depth[i - step]) > 3 || Math.Abs(depth[i] - depth[i + step]) > 3) continue;
                        alpha = Math.Max(alpha, (byte)((a + b) / 2));
                    }
                    rgba[i * 4 + 3] = alpha;
                }
            }
        }
        FeatherOutline(panel, matteStart, matteEnd, overlapping);
    }

    private static void FeatherOutline(WallArtView panel, int start, int end, bool overlapping)
    {
        static bool ThinRun(byte[] mask, int i, int step, int position, int size, bool solid)
        {
            var before = (mask[i - step] >= 128) != solid;
            var after = (mask[i + step] >= 128) != solid;
            return before && after ||
                   before && position > 1 && (mask[i - 2 * step] >= 128) == solid ||
                   after && position < size - 2 && (mask[i + 2 * step] >= 128) == solid;
        }

        static bool NarrowGap(byte[] mask, int i, int step, int position, int size)
        {
            var left = 1;
            while (left <= 4 && position >= left && mask[i - left * step] < 128) left++;
            if (left > 4 || position < left) return false;
            for (var right = 1; right + left <= 5 && position + right < size; right++)
                if (mask[i + right * step] >= 128) return true;
            return false;
        }

        var (color, depth, w) = panel;
        var height = depth.Length / w;
        var mask = ArrayPool<byte>.Shared.Rent(depth.Length);
        try
        {
            for (var i = 0; i < depth.Length; i++) mask[i] = color[4 * i + 3];
            for (var y = 1; y < height - 1; y++)
            for (var x = start; x < end; x++)
            {
                var i = y * w + x;
                var alpha = mask[i];
                var lo = alpha;
                var hi = alpha;
                var strongest = i;
                for (var dy = -1; dy <= 1; dy++)
                for (var dx = -1; dx <= 1; dx++)
                {
                    var q = i + dy * w + dx;
                    lo = Math.Min(lo, mask[q]);
                    if (mask[q] <= hi) continue;
                    hi = mask[q];
                    strongest = q;
                }
                if (lo >= 64 || hi < 128) continue;
                var solid = alpha >= 128;
                if (mask[i - w] == alpha && mask[i + w] == alpha && ThinRun(mask, i, 1, x, w, solid) ||
                    mask[i - 1] == alpha && mask[i + 1] == alpha && ThinRun(mask, i, w, y, height, solid)) continue;

                var radius = !solid && (NarrowGap(mask, i, 1, x, w) || NarrowGap(mask, i, w, y, height)) ? 1 : 4;
                var sum = 0;
                for (var dy = -radius; dy <= radius; dy++)
                {
                    var q = Math.Clamp(y + dy, 0, height - 1) * w;
                    var row = 0;
                    for (var dx = -radius; dx <= radius; dx++)
                        row += mask[q + Math.Clamp(x + dx, 0, w - 1)] * (radius + 1 - Math.Abs(dx));
                    sum += row * (radius + 1 - Math.Abs(dy));
                }
                var weight = radius == 1 ? 16f : 625f;
                var t = Math.Clamp((sum / (weight * 255) - 0.5f) * 2.325f + 0.5f, 0, 1);
                var matte = (int)MathF.Round(255 * t * t * (3 - 2 * t));
                var minimum = overlapping ? Math.Min(210, (int)alpha) : 128;
                var coverage = solid ? Math.Max(minimum, matte) : Math.Min(127, matte);
                if (alpha < 64 && coverage > alpha)
                {
                    color.AsSpan(strongest * 4, 3).CopyTo(color.AsSpan(i * 4));
                    depth[i] = depth[strongest];
                }
                color[i * 4 + 3] = (byte)coverage;
            }
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(mask);
        }
    }

    private static void StraightenBars(WallArtView panel)
    {
        var (color, depth, width) = panel;
        var height = depth.Length / width;
        Span<int> filled = stackalloc int[height];
        filled.Clear();
        for (var i = 0; i < depth.Length; i++)
            if (color[i * 4 + 3] >= 128) filled[i / width]++;
        var top = 0;
        var bottom = height - 1;
        while (top < height && filled[top] < 6) top++;
        while (bottom > top && filled[bottom] < 6) bottom--;
        var margin = (bottom - top) / 9;
        var rails = 0;
        for (var y = 2; y < height - 2; y++)
            if (filled[y] >= PanelWidth * 0.85f && filled[y - 1] < PanelWidth * 0.85f &&
                filled[y + 1] >= PanelWidth * 0.85f) rails++;
        for (var pass = 0; pass < 2; pass++)
        {
            var stride = pass == 0 ? 1 : width;
            var across = pass == 0 ? width : 1;
            var length = pass == 0 ? width : height;
            for (var row = 3; row < (pass == 0 ? height : width) - 3; row++)
            for (var sign = -1; sign <= 1; sign += 2)
            {
                var inward = sign * across;
                var origin = row * across;
                var first = 0;
                var filledCount = 0;
                var last = -1;
                for (var x = 0; x <= length; x++)
                {
                    var i = origin + x * stride;
                    if (x < length && color[4 * (i + inward) + 3] >= 120 &&
                        color[4 * (i + 2 * inward) + 3] >= 120 &&
                        color[4 * (i - 2 * inward) + 3] < 105 && color[4 * (i - 3 * inward) + 3] < 105)
                    {
                        if (color[4 * i + 3] >= 150) filledCount++;
                        last = x;
                        continue;
                    }
                    if (x < length && last >= first && x - last <= 1) continue;
                    var size = last - first + 1;
                    if (size >= (height == DiagonalHeight ? 32 : 16) && filledCount > 0)
                    {
                        var solid = filledCount * 2 >= size;
                        for (var k = first; k <= last; k++)
                        {
                            var at = origin + k * stride;
                            if (at / width < top + margin || at / width > bottom - margin) continue;
                            if (color[4 * (at + inward) + 3] < 100 || color[4 * (at - 2 * inward) + 3] >= 105) continue;
                            if (!solid && color[4 * (at + 3 * inward) + 3] < 128) continue;
                            if (solid && color[4 * at + 3] < 128)
                            {
                                color.AsSpan(4 * (at + inward), 4).CopyTo(color.AsSpan(4 * at));
                                depth[at] = depth[at + inward];
                            }
                            color[4 * at + 3] = solid ? (byte)255 : (byte)0;
                            if (!solid || color[4 * (at - inward) + 3] < 128) color[4 * (at - inward) + 3] = 0;
                        }
                    }
                    first = x + 1;
                    filledCount = 0;
                }
            }
        }
        if (rails >= 4 && height > DiagonalHeight)
        {
            for (var y = 2; y < height - 2; y++)
            {
                if (filled[y] < PanelWidth * 0.78f)
                {
                    if (filled[y] > PanelWidth / 2) continue;
                    for (var x = PanelPadding; x < width - PanelPadding; x++)
                    {
                        var p = y * width + x;
                        if (color[4 * (p - width) + 3] < 90 && color[4 * (p + width) + 3] < 90)
                            color[4 * p + 3] = 0;
                    }
                    var direction = filled[y - 1] > filled[y + 1] ? width : -width;
                    if (filled[y - Math.Sign(direction)] < PanelWidth * 0.78f) continue;
                    for (var x = PanelPadding; x < width - PanelPadding; x++)
                    {
                        var p = y * width + x;
                        if (color[4 * (p + direction) + 3] < 128 ||
                            color[4 * (p + 2 * direction) + 3] < 128)
                            color[4 * p + 3] = 0;
                    }
                    continue;
                }
                var row = y * width;
                for (var x = PanelPadding; x < width - PanelPadding; x++)
                {
                    var i = row + x;
                    if (color[4 * i + 3] < 128)
                    {
                        var j = filled[y - 1] > filled[y + 1] ? i - width : i + width;
                        if (color[j * 4 + 3] < 180) continue;
                        color.AsSpan(4 * j, 4).CopyTo(color.AsSpan(4 * i));
                        depth[i] = depth[j];
                    }
                    color[4 * i + 3] = 255;
                }
            }
        }
    }

    private static void RefineRailAlpha(WallArtView panel)
    {
        var guide = ArrayPool<byte>.Shared.Rent(panel.Color.Length);
        try
        {
            panel.Color.CopyTo(guide, 0);
            RefineRailGuide(guide, panel.Depth, panel.Width);
            for (var p = 3; p < panel.Color.Length; p += 4) panel.Color[p] = guide[p];
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(guide);
        }
    }

    private static void RefineRailGuide(byte[] color, byte[] depth, int width)
    {
        var height = depth.Length / width;
        Span<Vector4> scan = stackalloc Vector4[Math.Max(width, height)];
        for (var axis = 1; axis >= 0; axis--)
        {
            var step = axis == 0 ? 1 : width;
            var across = axis == 0 ? width : 1;
            var size = axis == 0 ? width : height;
            for (var row = 3; row < (axis == 0 ? height : width) - 3; row++)
            {
                var start = row * across;
                for (var x = 0; x < size; x++)
                {
                    var p = 4 * (start + x * step);
                    scan[x] = new Vector4(color[p], color[p + 1], color[p + 2], color[p + 3]);
                }
                for (var x = 0; x < size;)
                {
                    var first = x++;
                    var seed = scan[first];
                    if (seed.W < 48) continue;
                    var origin = start + first * step;
                    var contrast = 0;
                    var rim = 0;
                    var trough = 0;
                    var sum = seed;
                    for (; x < size; x++)
                    {
                        var i = start + x * step;
                        var sample = scan[x];
                        if (sample.W < 48 || Math.Abs(depth[i] - depth[origin] - axis * (x - first) * 0.5f) > 5) break;
                        var mean = sum / (x - first);
                        var ratio = (sample.Y + 16) / (mean.Y + 16);
                        if (ratio is < 0.55f or > 1.8f ||
                            Math.Abs(sample.X - mean.X * ratio) + Math.Abs(sample.Z - mean.Z * ratio) > 27 ||
                            Math.Abs(mean.Y - sample.Y) > (axis == 0 ? 92 : 36) || Math.Abs(mean.W - sample.W) > 116) break;
                        if (sample.W >= 96 && sample.W + 32 < Math.Min(color[4 * (i + across) + 3], color[4 * (i - across) + 3])) trough++;
                        if (color[4 * (i + 3 * across) + 3] < 128 || color[4 * (i - 3 * across) + 3] < 128) rim++;
                        else
                        {
                            var difference = color[4 * (i + 3 * across) + 1] - color[4 * (i - 3 * across) + 1];
                            if (Math.Abs(difference) >= 26) contrast += Math.Sign(difference);
                        }
                        sum += sample;
                    }
                    var length = x - first;
                    var support = Math.Max(trough, rim + Math.Abs(contrast));
                    if (length < 12 || support * 2 < length) continue;
                    var strength = Math.Clamp(1.3f * support / length, 0.7f, 0.95f);
                    var average = sum / length;
                    for (var j = first; j < x; j++)
                    {
                        var at = start + j * step;
                        if (axis == 1 && color[4 * (at + 3) + 3] >= 128 && color[4 * (at - 3) + 3] >= 128) continue;
                        var lo = Math.Max(first, j - 5);
                        var hi = Math.Min(x, j + 6);
                        var local = Vector4.Zero;
                        for (var k = lo; k < hi; k++) local += scan[k];
                        var value = Vector4.Lerp(scan[j], Vector4.Lerp(local / (hi - lo), average, 0.64f), strength);
                        var p = 4 * at;
                        color[p] = (byte)MathF.Round(value.X);
                        color[p + 1] = (byte)MathF.Round(value.Y);
                        color[p + 2] = (byte)MathF.Round(value.Z);
                        if (scan[j].W >= 112 && value.W >= 112 || scan[j].W < 112 && value.W < 112)
                            color[p + 3] = (byte)MathF.Round(value.W);
                    }
                }
            }
        }
    }
}
