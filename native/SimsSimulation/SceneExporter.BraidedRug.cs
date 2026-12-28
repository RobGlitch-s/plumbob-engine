using System.Runtime.CompilerServices;
using SimsEngine.Formats;

namespace SimsSimulation;

internal static partial class SceneExporter
{
    private static readonly ConditionalWeakTable<IffFile, Dictionary<(int, int), DepthFrame>> BraidedRugs = new();
    private const int RugJoinRows = 4;

    private static Dictionary<(int, int), DepthFrame> JoinBraidedRug(IffFile file)
    {
        var frames = new Dictionary<(int, int), DepthFrame>();
        // The other two views mirror these same six SPR2 frames. Their DGRP origins are bottom-aligned.
        foreach (int direction in new[] { 1, 4 })
        for (int zoom = 1; zoom <= 3; zoom++)
        {
            var tiles = new List<(DrawGroupSprite Part, DepthFrame Frame, int Left, int Top)>();
            for (int x = 0; x < 3; x++)
            for (int y = 0; y < 2; y++)
            {
                if (file.Find(ResourceType.Dgrp, (ushort)(200 + x * 3 + y)) is not { } group) return [];
                var image = CachedGroup(file, group).Images.FirstOrDefault(i => i.Direction == direction && i.Zoom == zoom);
                if (image?.Sprites is not [var part] || (part.Flags & 1) != 0 ||
                    file.Find(ResourceType.Spr2, (ushort)part.SpriteId) is not { } chunk) return [];
                var art = CachedDepthSprite(file, chunk);
                if ((uint)part.Frame >= art.Frames.Count) return [];
                var frame = art.Frames[part.Frame];
                var (u, v) = direction == 1 ? (x, y) : (-y, x);
                tiles.Add((part, frame, (u - v) * (8 << zoom) + part.X, (u + v) * (4 << zoom) + part.Y - frame.Height));
            }

            int left = tiles.Min(t => t.Left), top = tiles.Min(t => t.Top);
            int width = tiles.Max(t => t.Left + t.Frame.Width) - left;
            int height = tiles.Max(t => t.Top + t.Frame.Height) - top;
            if (width is <= 0 or > 256 || height is <= 0 or > 128) return [];
            var owners = new byte[width * height];
            var colors = new byte[owners.Length];
            for (int i = 0; i < tiles.Count; i++)
            {
                var (_, frame, x, y) = tiles[i];
                for (int p = 0; p < frame.Alpha.Length; p++)
                {
                    if (frame.Alpha[p] < 8) continue;
                    int at = (y - top + p / frame.Width) * width + x - left + p % frame.Width;
                    owners[at] = (byte)(i + 1);
                    colors[at] = frame.Indices[p];
                }
            }

            // The oval has no cutouts. Four rows at most are missing where a tile reaches depth 254.
            for (int row = width; row < owners.Length - width; row += width)
            {
                var line = owners.AsSpan(row, width);
                int start = line.IndexOfAnyExcept((byte)0), end = line.LastIndexOfAnyExcept((byte)0);
                if (start < 0) continue;
                var above = owners.AsSpan(row - width, width);
                var under = owners.AsSpan(row + width, width);
                int a = above.IndexOfAnyExcept((byte)0), b = under.IndexOfAnyExcept((byte)0);
                if (a >= 0 && b >= 0 && above[a] != under[b]) start = Math.Min(start, (a + b + 1) / 2);
                a = above.LastIndexOfAnyExcept((byte)0);
                b = under.LastIndexOfAnyExcept((byte)0);
                if (a >= 0 && b >= 0 && above[a] != under[b]) end = Math.Max(end, (a + b) / 2);
                for (int x = start; x <= end; x++)
                {
                    if (line[x] != 0) continue;
                    int at = row + x, below = at + width;
                    while (below < owners.Length && owners[below] == 0) below += width;
                    if (below >= owners.Length || below - at > RugJoinRows * width) continue;
                    var (part, original, tx, ty) = tiles[owners[below] - 1];
                    var key = (part.SpriteId, part.Frame);
                    if (!frames.TryGetValue(key, out var tile))
                        frames[key] = tile = ExtendRugTop(original);
                    int pixel = (row / width + top - ty + RugJoinRows) * tile.Width + x + left - tx;
                    int opposite = owners.Length - 1 - at;
                    tile.Indices[pixel] = owners[opposite] != 0 ? colors[opposite] : colors[below];
                    tile.Alpha[pixel] = 31;
                    tile.Depth[pixel] = 254;
                }
            }
        }
        return frames;
    }

    private static DepthFrame ExtendRugTop(DepthFrame frame)
    {
        byte[] Pad(byte[] source)
        {
            var padded = new byte[source.Length + RugJoinRows * frame.Width];
            source.CopyTo(padded, RugJoinRows * frame.Width);
            return padded;
        }
        return new DepthFrame
        {
            Width = frame.Width, Height = frame.Height + RugJoinRows, X = frame.X, Y = (short)(frame.Y - RugJoinRows),
            Flags = frame.Flags, PaletteId = frame.PaletteId, TransparentIndex = frame.TransparentIndex,
            Indices = Pad(frame.Indices), Alpha = Pad(frame.Alpha), Depth = Pad(frame.Depth)
        };
    }
}
