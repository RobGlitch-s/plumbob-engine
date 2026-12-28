using System.Numerics;
using SimsEngine.Content;
using SimsEngine.Formats;
using SimsEngine.Simulation;

namespace SimsSimulation;

internal static partial class SceneExporter
{
    private const int DiagonalWidth = 128;
    private const int DiagonalHeight = 240;

    private static int StraightColumn(float x) =>
        (int)MathF.Floor(32 + (x - DiagonalWidth / 2) / MathF.Sqrt(2));

    private static DrawGroupImage? MountImage(DrawGroup group, int direction) =>
        SelectedImage(group, direction, 0, 3) ?? SelectedImage(group, direction, 0, 2) ?? SelectedImage(group, direction, 0, 1);

    private const int PanelWidth = 90;
    private const int PanelPadding = (DiagonalWidth - PanelWidth) / 2;

    internal readonly record struct PanelLayout(int Inset, MountJoin Joins);

    private static PanelLayout MountLayout(SimulationWorld world, XObject? item, bool reverse) =>
        MountLayout(world, item, reverse, out _, out _);

    private static PanelLayout MountLayout(SimulationWorld world, XObject? item, bool reverse,
        out XObject? left, out XObject? right)
    {
        left = right = null;
        if (item?.SavedMultiTileState is not { } state ||
            item.RuntimeClass is not (ObjectClass.Portal or ObjectClass.MultiTileObject)) return default;
        var min = state.Value0x194;
        var max = min;
        foreach (var member in world.MultiTileMembers(item))
        {
            if (member.SavedMultiTileState is not { } neighbor) continue;
            min = Math.Min(min, neighbor.Value0x194);
            max = Math.Max(max, neighbor.Value0x194);
            if (neighbor.Value0x198 != state.Value0x198 || neighbor.Value0x19C != state.Value0x19C) continue;
            var offset = (neighbor.Value0x194 - state.Value0x194) * (reverse ? -1 : 1);
            if (offset == 1) left = member;
            if (offset == -1) right = member;
        }
        var joins = MountJoin.None;
        if (item.RuntimeClass == ObjectClass.Portal)
        {
            if (state.Value0x194 < max) joins |= reverse ? MountJoin.Right : MountJoin.Left;
            if (state.Value0x194 > min) joins |= reverse ? MountJoin.Left : MountJoin.Right;
        }
        var inset = (2 * state.Value0x194 - min - max) * PanelPadding;
        return new PanelLayout(reverse ? -inset : inset, joins);
    }

    private static WallArtView? PortalFrame(ObjectEntry entry, bool reverse, MountJoin joins)
    {
        var id = entry.Definition[ObjdField.BaseGraphic];
        if (entry.File.Find(ResourceType.Dgrp, id) is not { } chunk) return null;
        var group = CachedGroup(entry.File, chunk);
        return DiagonalArt(entry, id, MountImage(group, reverse ? 0 : 4), MountImage(group, reverse ? 6 : 2), 4, joins: joins);
    }

    internal static void CutLoweredDoor(Span<byte> pixels, int width, int height, int face, int gapStart, int gapEnd)
    {
        if (face == 3)
        {
            if (gapStart == 0) { pixels.Clear(); return; }
            var lift = Math.Min(height, (DiagonalWidth - gapStart) * width / 32);
            var offset = lift * width * 4;
            pixels[offset..].CopyTo(pixels);
            pixels[^offset..].Clear();
            return;
        }
        var start = (gapStart * width + DiagonalWidth / 2) / DiagonalWidth;
        var end = (gapEnd * width + DiagonalWidth / 2) / DiagonalWidth;
        for (var y = 0; y < height; y++)
            pixels.Slice((y * width + start) * 4, (end - start) * 4).Clear();
        if (face == 2 || (face == 1 ? start == 0 : end == width)) return;
        var depth = Math.Min(end - start, 3 * width / 16);
        for (var d = 0; d < depth; d++)
        {
            var x = face == 1 ? start + d : end - 1 - d;
            var reflected = face == 1 ? start - 1 - d : end + d;
            var sx = Math.Clamp(reflected, 0, width - 1);
            var rise = Math.Abs(sx - reflected) / 2;
            for (var y = 0; y < height - rise; y++)
            {
                var src = ((y + rise) * width + sx) * 4;
                var dst = (y * width + x) * 4;
                for (var c = 0; c < 3; c++) pixels[dst + c] = (byte)(pixels[src + c] * 3 / 4);
                pixels[dst + 3] = pixels[src + 3];
            }
        }
    }

    internal static void TrimDoorJunction(byte[] pixels, int width, int height, ulong trim, bool depth = false)
    {
        ReadOnlySpan<(int X, int Y)> arms = [(1, -1), (-1, -1), (-1, 1), (1, 1), (0, -1), (-1, 0), (0, 1), (1, 0)];
        for (var arm = 0; trim != 0; arm++, trim >>= 8)
        {
            var length = (byte)trim;
            if (length == 0) continue;
            var (dx, dy) = arms[arm];
            for (var y = 0; y < height; y++)
            for (var x = 0; x < width; x++)
            {
                var u = (x + 0.5f) * DiagonalWidth / width - DiagonalWidth / 2;
                var v = (y + 0.5f) * DiagonalWidth / height - DiagonalWidth / 2;
                if (dx * u + dy * v >= length && Math.Abs(dx * v - dy * u) <= (arm < 4 ? 26 : 16))
                {
                    int index = y * width + x;
                    if (depth) pixels[index] = byte.MaxValue;
                    else pixels[index * 4 + 3] = 0;
                }
            }
        }
    }

    internal static WallStyleArt LoweredDoorStyle(IffFile? walls, WallStyleArt? style, ushort storedStyle, int face)
    {
        var solid = WallStyleArt.Base(1);
        var empty = solid with { DoorGap = (0, DiagonalWidth) };
        style ??= WallStyleArt.Base(storedStyle);
        var file = style.File ?? walls;
        if (file is null || file.Find(ResourceType.Spr1, ResolveWallMaskId(style, false, 2)) is not { } chunk ||
            CachedSprite(file, chunk).Frames is not [var left, var right, ..] ||
            left.Width <= 0 || left.Height <= 0 || right.Width <= 0 || right.Height <= 0) return empty;
        const int row = 220;
        int start = DiagonalWidth, end = 0;
        if (face >= 2)
        {
            var strip = new byte[DiagonalWidth * 4];
            strip.AsSpan().Fill(255);
            CutDiagonalOpening(strip, DiagonalWidth, 1, right, style, row);
            for (var x = 0; x < DiagonalWidth; x++)
            {
                if (strip[x * 4 + 3] != 0) continue;
                start = Math.Min(start, x);
                end = x + 1;
            }
        }
        else
        {
            var mask = face == 0 ? left : right;
            for (var x = 0; x < 64; x++)
            {
                var y = row + (face == 0 ? (63 - x) / 2 : x / 2);
                if (mask.Opaque[y * mask.Height / (face == 0 ? 271 : 272) * mask.Width + x * mask.Width / 64]) continue;
                start = Math.Min(start, 2 * x);
                end = 2 * (x + 1);
            }
        }
        if (start >= end) return empty;
        return solid with { DoorGap = (start, end) };
    }

    internal static void CutDiagonalOpening(byte[] result, int width, int height, IndexedFrame mask, WallStyleArt style,
        int? sampleRow = null)
    {
        bool Cutout(int x, int row) =>
            !mask.Opaque[((row + x / 2) * mask.Height / 272) * mask.Width + (style.MirrorMask ? 63 - x : x) * mask.Width / 64];
        var spanning = false;
        for (var row = 10; row < DiagonalHeight && !spanning; row++)
            spanning = Cutout(0, row) || Cutout(63, row);
        var (inset, joins) = style.Layout;
        var wide = joins != MountJoin.None;
        var frame = (!spanning || wide) && style.DiagonalPortal is { } entry ? PortalFrame(entry, style.Reverse, joins) : null;
        var door = style.File is null || style.DiagonalPortal?.Definition[ObjdField.WallStyle] == 23;
        Span<int> top = stackalloc int[DiagonalWidth];
        Span<int> bottom = stackalloc int[DiagonalWidth];
        if (frame is not null)
        {
            top.Fill(DiagonalHeight);
            bottom.Fill(-1);
            for (var i = 0; i < frame.Depth.Length; i++)
            {
                if (frame.Color[i * 4 + 3] < 128) continue;
                var column = i % DiagonalWidth;
                top[column] = Math.Min(top[column], i / DiagonalWidth);
                bottom[column] = i / DiagonalWidth;
            }
        }
        for (var y = 0; y < height; y++)
        {
            var row = sampleRow ?? (int)((y + 0.5f) * DiagonalHeight / height);
            if (row < 10) continue;
            var left = 64;
            var right = -1;
            for (var sx = 0; sx < 64; sx++)
            {
                if (!Cutout(sx, row)) continue;
                left = Math.Min(left, sx);
                right = sx;
            }
            if (right < left) continue;
            var radius = (int)MathF.Round((right - left + 1) * (door ? 0.67f : 0.6f) * width / DiagonalWidth);
            var start = spanning ? left * width / 64 : width / 2 - radius;
            var end = spanning ? (right + 1) * width / 64 : width / 2 + radius;
            var openLeft = left == 0 && (joins & MountJoin.Left) != 0;
            var openRight = right == 63 && (joins & MountJoin.Right) != 0;
            if (wide)
            {
                start = openLeft ? 0 : (PanelPadding + inset + left * PanelWidth / 64) * width / DiagonalWidth;
                end = openRight ? width : (PanelPadding + inset + (right + 1) * PanelWidth / 64) * width / DiagonalWidth;
            }
            if (frame is not null)
            {
                var pixels = frame.Color.AsSpan(row * DiagonalWidth * 4, DiagonalWidth * 4);
                var first = 0;
                var last = DiagonalWidth - 1;
                while (first < DiagonalWidth && pixels[first * 4 + 3] < 128) first++;
                while (last >= 0 && pixels[last * 4 + 3] < 128) last--;
                if (!wide && first < last && (last < DiagonalWidth / 2 || first > DiagonalWidth / 2 ||
                    Math.Abs(first + last + 1 - DiagonalWidth) > 10))
                {
                    start = (first + last + 1) * width / (2 * DiagonalWidth) - radius;
                    end = start + 2 * radius;
                }
                if (!openLeft) start = Math.Max(start, (first + inset + 1) * width / DiagonalWidth);
                if (!openRight) end = Math.Min(end, ((last + inset) * width + DiagonalWidth - 1) / DiagonalWidth);
            }
            for (var x = Math.Max(0, start); x < Math.Min(width, end); x++)
            {
                var column = (int)((x + 0.5f) * DiagonalWidth / width) - inset;
                if (frame is not null && (uint)column < DiagonalWidth && (!wide || top[column] < DiagonalHeight) &&
                    (row < top[column] || !door && row > bottom[column])) continue;
                result[(y * width + x) * 4 + 3] = 0;
            }
        }
    }

    internal static void SelectMountPreviewLayer(ObjectEntry entry, XObject item)
    {
        var groupId = SelectedGraphic(entry.Definition[ObjdField.BaseGraphic], item[ObjectData.Graphic]);
        if (entry.File.Find(ResourceType.Dgrp, groupId) is not { } chunk) return;
        var source = MountImage(CachedGroup(entry.File, chunk), 4);
        var first = entry.Definition[ObjdField.DynamicSpritesBaseId];
        var flags = item.DynamicSpriteFlags;
        if (source is not { Sprites.Count: > 0 } ||
            source.Sprites.Any(part => (uint)(part.SpriteId - first) >= flags.Length)) return;
        flags[source.Sprites[0].SpriteId - first] = 1;
    }

    private static WallArtView? AdjacentPanel(SimulationWorld world, ObjectRegistry registry, XObject? member, bool reverse, int view)
    {
        if (member?.TypeRecord is not { } type || registry.Find(unchecked((uint)type.Key)) is not { } entry ||
            ((member[ObjectData.WallPlacementFlags] & 15) == 1) != reverse) return null;
        var id = SelectedGraphic(entry.Definition[ObjdField.BaseGraphic], member[ObjectData.Graphic]);
        if (entry.File.Find(ResourceType.Dgrp, id) is not { } chunk) return null;
        var group = CachedGroup(entry.File, chunk);
        var back = reverse != (view == 0);
        return DiagonalArt(entry, id, MountImage(group, back ? 0 : 4), MountImage(group, back ? 6 : 2),
            view, member.DynamicSpriteFlags, MountLayout(world, member, back).Joins);
    }

    private static void AppendDiagonalMount(SimulationWorld world, ObjectRegistry registry, ObjectEntry entry, XObject item, short graphic,
        Vector3 origin, LotCamera camera, int? room, List<Texture> textures, Dictionary<string, byte[]> files,
        Dictionary<SpriteTextureKey, int> spriteTextures, List<SceneSprite> sprites)
    {
        var reverse = (item[ObjectData.WallPlacementFlags] & 15) == 1;
        var view = (item[ObjectData.Direction] + (reverse ? 4 : 0) + camera.Orientation * 2) & 7;
        var back = reverse != (view == 0);
        var layout = MountLayout(world, item, back, out var leftPanel, out var rightPanel);
        if (view == 0 && (layout.Joins == MountJoin.None || entry.Definition[ObjdField.WallStyle] != 22)) return;
        var joins = layout.Joins;
        var inset = layout.Inset * (back ? 1f : -1f) / DiagonalWidth;
        var facing = item[ObjectData.Direction] & 7;
        origin.X += facing is 0 or 2 ? inset : -inset;
        origin.Y += facing is 2 or 4 ? inset : -inset;
        var groupId = SelectedGraphic(entry.Definition[ObjdField.BaseGraphic], graphic);
        var dynamic = entry.Definition[ObjdField.NumDynamicSprites] > 0;
        var key = new SpriteTextureKey(entry.Guid, -1 - (int)groupId, dynamic ? (ushort)item.Id * 8 + view : view, item.Recolour);
        if (!spriteTextures.TryGetValue(key, out var texture))
        {
            if (entry.File.Find(ResourceType.Dgrp, groupId) is not { } chunk) return;
            var group = CachedGroup(entry.File, chunk);
            var image = MountImage(group, back ? 0 : 4);
            var pair = MountImage(group, back ? 6 : 2);
            var projected = DiagonalArt(entry, groupId, image, pair, view, item.DynamicSpriteFlags, joins);
            if (projected == null && (image == null || view == 0)) return;
            if (projected != null && view is 0 or 4 && joins != MountJoin.None)
                projected = MatchPanelSlopes(projected, AdjacentPanel(world, registry, leftPanel, reverse, view),
                    AdjacentPanel(world, registry, rightPanel, reverse, view));
            var (rgba, depth, width) = projected ?? FlatMount(entry, item, graphic, view, group, image!, reverse);
            var name = $"diagonal-{entry.Guid:x8}-{groupId}-{view}";
            if (dynamic) name += "-" + MountVariant(entry, item.DynamicSpriteFlags);
            if (item.Recolour != 0) name += $"-c{item.Recolour:x6}";
            texture = textures.Count;
            var finish = new MaterialFinish(rgba, width, depth, FinishPalette(entry), 0, item.Recolour);
            files[name + ".rgba"] = finish.Render(item.Recolour);
            files[name + ".depth8"] = depth;
            textures.Add(new Texture(name + ".rgba", width, depth.Length / width, "rgba")
            {
                Finish = finish,
                ProjectedArt = true,
                DiagonalOpening = view is 0 or 4 && IsWallOpening(entry.Definition[ObjdField.WallStyle])
            });
            textures.Add(new Texture(name + ".depth8", width, depth.Length / width, "depth8"));
            spriteTextures[key] = texture;
        }
        var center = camera.CameraPoint(origin.X, origin.Y);
        var point = camera.ProjectCamera(center.X, center.Y, origin.Z * 40);
        var range = camera.SpriteDepthCamera(center.X - 0.5f, center.Y - 0.5f, origin.Z);
        var spriteWidth = textures[texture].Width / 2;
        var left = point.X - spriteWidth / 2;
        sprites.Add(new SceneSprite(texture, left, point.Y - 120, spriteWidth, textures[texture].Height / 2, false, item.Id,
            center.X + center.Y, 1, texture + 1, range.Near, range.Far, Level: item.Position.Height, Room: room));
    }

    private static WallArtView FlatMount(ObjectEntry entry, XObject item, short graphic, int view,
        DrawGroup group, DrawGroupImage image, bool reverse)
    {
        var rgba = new byte[DiagonalWidth * DiagonalHeight * 4];
        var facing = view == 4 && !SimulationWorld.IsWallArt(item);
        var pair = facing ? SelectedImage(group, reverse ? 6 : 2, 0, 3) : null;
        var firstShift = 0;
        var secondShift = 0;
        byte[]? casing = null;
        for (var index = 0; index < image.Sprites.Count; index++)
        {
            var part = image.Sprites[index];
            if (!DynamicSpriteVisible(part.SpriteId, entry.Definition[ObjdField.DynamicSpritesBaseId],
                    entry.Definition[ObjdField.NumDynamicSprites], item.DynamicSpriteFlags)) continue;
            var frame = facing && index == 0;
            var layer = DiagonalLayer(entry.File, part, item.Id, false, frame, ref firstShift);
            if (layer is null) continue;
            if (pair is not null && pair.Sprites.Count == image.Sprites.Count &&
                pair.Sprites[index].SpriteId == part.SpriteId &&
                DiagonalLayer(entry.File, pair.Sprites[index], item.Id, true, frame, ref secondShift) is { } alternate)
                layer = MidpointView(layer, alternate);
            if (index == 0)
            {
                rgba = layer;
                if (facing && graphic == 0 && SimulationWorld.IsDoorPart(item) && image.Sprites.Count > 1)
                    casing = rgba.ToArray();
                continue;
            }
            for (var i = 0; i < rgba.Length; i += 4)
            {
                var alpha = layer[i + 3];
                if (alpha == 0 || casing is not null && casing[i + 3] >= 128) continue;
                var under = rgba[i + 3] * (255 - alpha) / 255;
                for (var c = 0; c < 3; c++)
                    rgba[i + c] = (byte)((layer[i + c] * alpha + rgba[i + c] * under) / (alpha + under));
                rgba[i + 3] = (byte)(alpha + under);
            }
        }
        var depth = new byte[DiagonalWidth * DiagonalHeight];
        var ramp = WallDepthConfig[2];
        for (var y = 0; y < DiagonalHeight; y++)
            depth.AsSpan(y * DiagonalWidth, DiagonalWidth).Fill((byte)(ramp[2] + ramp[4] * y - 5));
        if (view != 4) rgba = DiagonalProfile(rgba, depth, view == 6, SimulationWorld.IsWallArt(item));
        var result = new WallArtView(rgba, depth);
        RefineWallMatte(result, view: view);
        return result;
    }

    private static byte[]? DiagonalLayer(IffFile file, DrawGroupSprite part, short id, bool opposite,
        bool casing, ref int shift)
    {
        var (frame, legacy, w, h, palette) = ReadDgrpPart(file, part, id, null);
        if ((frame is null && legacy is null) || !FrameHasPixels(w, h)) return null;
        var source = GetPartRgbaBytes(file, part, frame, legacy, w, h, palette);
        if (source is null) return null;
        var rgba = new byte[DiagonalWidth * DiagonalHeight * 4];
        var depth = casing && frame != null ? new float[DiagonalWidth * DiagonalHeight] : null;
        var plane = WallDepthConfig[1];
        for (var x = 0; x < DiagonalWidth; x++)
        {
            var sx = StraightColumn(x + 0.5f - shift);
            var column = (opposite ? -1 - sx : sx) - part.X;
            if ((uint)column >= w) continue;
            if ((part.Flags & 1) != 0) column = w - column - 1;
            var top = DiagonalHeight + part.Y - h + 32 - (sx >> 1);
            for (var y = Math.Max(0, -top); y < Math.Min(h, DiagonalHeight - top); y++)
            {
                var from = (y * w + column) * 4;
                var previous = (sx & 1) == 0 && y > 0 ? from - w * 4 : from;
                var a = source[from + 3];
                var b = source[previous + 3];
                if (a + b == 0) continue;
                var to = ((top + y) * DiagonalWidth + x) * 4;
                if (depth is not null && frame is not null)
                    depth[to / 4] = plane[2] + plane[3] * sx + plane[4] * (y + part.Y - h + 271) - frame.Depth[from / 4];
                for (var c = 0; c < 3; c++)
                    rgba[to + c] = (byte)((source[from + c] * a + source[previous + c] * b) / (a + b));
                rgba[to + 3] = (byte)((a + b) / 2);
            }
        }
        if (casing) shift = RectifyOpening(rgba, depth ?? []);
        if (opposite)
        {
            var pixels = System.Runtime.InteropServices.MemoryMarshal.Cast<byte, uint>(rgba);
            for (var y = 0; y < DiagonalHeight; y++)
                pixels.Slice(y * DiagonalWidth, DiagonalWidth).Reverse();
        }
        return rgba;
    }

    internal static byte[] MidpointView(byte[] first, byte[] second)
    {
        static int Edges(ReadOnlySpan<byte> row, Span<int> edges)
        {
            var count = 0;
            for (var x = 0; x < DiagonalWidth; x++)
                if ((row[x * 4 + 3] >= 96) != ((count & 1) != 0)) edges[count++] = x;
            if ((count & 1) != 0) edges[count++] = DiagonalWidth;
            return count;
        }

        static (int Top, int Height) Bounds(byte[] layer)
        {
            var top = DiagonalHeight;
            var bottom = -1;
            for (var i = 3; i < layer.Length; i += 4)
            {
                if (layer[i] < 96) continue;
                var row = i / (DiagonalWidth * 4);
                top = Math.Min(top, row);
                bottom = row;
            }
            return (top, bottom - top + 1);
        }

        var leftBounds = Bounds(first);
        var rightBounds = Bounds(second);
        if (leftBounds.Height <= 0 || rightBounds.Height <= 0 || Math.Abs(leftBounds.Top - rightBounds.Top) > 16 ||
            Math.Abs(leftBounds.Height - rightBounds.Height) > 12) return first;
        var top = (leftBounds.Top + rightBounds.Top) / 2;
        var height = (leftBounds.Height + rightBounds.Height + 1) / 2;
        Span<int> a = stackalloc int[DiagonalWidth + 1];
        Span<int> b = stackalloc int[DiagonalWidth + 1];
        var result = new byte[first.Length];
        for (var y = 0; y < height; y++)
        {
            var t = (y + 0.5f) / height;
            var row = (top + y) * DiagonalWidth * 4;
            var firstRow = (leftBounds.Top + (int)(t * leftBounds.Height)) * DiagonalWidth * 4;
            var secondRow = (rightBounds.Top + (int)(t * rightBounds.Height)) * DiagonalWidth * 4;
            first.AsSpan(firstRow, DiagonalWidth * 4).CopyTo(result.AsSpan(row));
            var count = Edges(first.AsSpan(firstRow), a);
            if (count == 0 || Edges(second.AsSpan(secondRow), b) != count) continue;
            var matched = true;
            for (var i = 0; i < count; i++)
                if (Math.Abs(a[i] - b[i]) > 16) matched = false;
            if (!matched) continue;
            result.AsSpan(row, DiagonalWidth * 4).Clear();
            for (var i = 0; i < count; i += 2)
            {
                var left = (a[i] + b[i]) / 2;
                var right = (a[i + 1] + b[i + 1] + 1) / 2;
                for (var x = left; x < right; x++)
                {
                    var fraction = (x - left + 0.5f) / (right - left);
                    var p = firstRow + 4 * (a[i] + (int)(fraction * (a[i + 1] - a[i])));
                    var q = secondRow + 4 * (b[i] + (int)(fraction * (b[i + 1] - b[i])));
                    for (var c = 0; c < 4; c++)
                        result[row + x * 4 + c] = (byte)((first[p + c] + second[q + c] + 1) / 2);
                }
            }
        }
        return result;
    }

    internal static int RectifyOpening(byte[] pixels, float[] depth)
    {
        const int center = DiagonalWidth / 2;
        Span<int> lefts = stackalloc int[DiagonalHeight];
        Span<int> rights = stackalloc int[DiagonalHeight];
        Span<int> starts = stackalloc int[DiagonalHeight];
        Span<int> ends = stackalloc int[DiagonalHeight];
        Span<int> returns = stackalloc int[DiagonalHeight];
        var count = 0;
        var top = DiagonalHeight;
        var head = DiagonalHeight;
        var foot = 0;
        var bands = 0;
        var headWidth = 0;
        var footWidth = 0;
        for (var y = 0; y < DiagonalHeight; y++)
        {
            var row = y * DiagonalWidth;
            bool Solid(int x) => pixels[(row + x) * 4 + 3] >= 128;
            var left = 0;
            var right = DiagonalWidth - 1;
            while (left < center && !Solid(left)) left++;
            while (right >= center && !Solid(right)) right--;
            if (right - left >= 8)
            {
                if (head == DiagonalHeight || y - foot > 3) bands++;
                if (head == DiagonalHeight) head = y;
                if (y <= head + 2) headWidth = Math.Max(headWidth, right - left + 1);
                foot = y;
                footWidth = right - left + 1;
            }
            var first = left;
            var last = right;
            while (first < center && Solid(first)) first++;
            while (last >= center && Solid(last)) last--;
            if (last - first < 16 || first == left || last == right) continue;
            var face = right;
            if (depth.Length != 0)
            {
                var plane = depth[row + last + 1];
                while (face > last && depth[row + face] < plane - 1.5f) face--;
            }
            lefts[count] = left;
            rights[count] = right;
            starts[count] = first;
            ends[count] = last + 1;
            returns[count++] = right - face;
            top = Math.Min(top, y);
        }
        if (count < 12 || bands > 1) return 0;
        int Median(Span<int> values)
        {
            values[..count].Sort();
            return values[count / 2];
        }
        var outside = Median(lefts);
        var rightEdge = Median(rights);
        var start = Median(starts);
        var end = Median(ends);
        var axis = (start + end) / 2;
        var shift = center - axis;
        var radius = (end - start) / 2;
        var near = start - outside;
        var far = rightEdge - end + 1;
        if (Math.Abs(shift) > 10 || near <= 0 || far <= 0) return 0;
        var side = Median(returns);
        var reversed = depth.Length == 0 ? near > far : near < far && side == 0;
        var splitHeaderRows = 0;
        if (depth.Length != 0 && Math.Min(near, far) >= 12 && radius >= 12 && Math.Abs(near - far) < 4)
        {
            for (var y = head; y < Math.Min(head + 8, foot); y++)
            {
                bool Filled(int x) => pixels[(y * DiagonalWidth + x) * 4 + 3] >= 128;
                if (!Filled(axis) || !Filled(outside + 4) || !Filled(rightEdge - 4)) continue;
                var left = outside + 4;
                var right = rightEdge - 4;
                while (left < axis && Filled(left)) left++;
                while (right > axis && Filled(right)) right--;
                if (left < start && right >= end) splitHeaderRows++;
            }
        }
        var widePanels = splitHeaderRows >= 2;
        var preserve = widePanels || side == 0 && Math.Abs(near - far) < 4 && depth.Length == 0;
        if (reversed) outside = DiagonalWidth - 1 - rightEdge;
        var trim = Math.Min(near, Math.Max(far - side, (Math.Min(near, far) * 2 + 1) / 3));
        if (depth.Length != 0) trim = Math.Clamp(trim, 3, 8);
        var arch = !widePanels && headWidth < radius * 2 && top - head >= 6;
        var round = arch && footWidth < radius && foot - head < 4 * radius;
        if (round) radius = (ends[count * 4 / 5] - starts[count / 5]) / 2;
        var spring = round ? (head + foot) / 2 : top + radius - 2;
        var rise = Math.Max(1, spring - top + 2);
        var profile = Math.Min(foot, spring + trim * 2);
        if (radius + trim > center) return 0;
        var source = pixels.ToArray();
        for (var y = 0; y < DiagonalHeight; y++)
        {
            var row = y * DiagonalWidth;
            for (var x = 0; x < DiagonalWidth; x++)
            {
                var distance = x < center ? center - x - 1 : x - center;
                var sample = x - shift;
                var dest = pixels.AsSpan((row + x) * 4, 4);
                if (arch && (round || y < spring))
                {
                    var dx = distance + 0.5f;
                    var dy = (y + 0.5f - spring) * radius / rise;
                    var arc = MathF.Sqrt(dx * dx + dy * dy) - radius;
                    if (arc >= trim)
                    {
                        dest.Clear();
                        continue;
                    }
                    if (arc >= 0)
                    {
                        var sx = outside + trim - 1 - (int)arc;
                        source.AsSpan((profile * DiagonalWidth + sx) * 4, 4).CopyTo(dest);
                        continue;
                    }
                    if (!round)
                    {
                        var axisAtRow = axis - 4f * (spring - y) / rise;
                        sample = (int)(axisAtRow + dx);
                    }
                }
                else if (!preserve && (distance >= radius || y < top))
                {
                    sample = outside + trim + radius - distance - 1;
                    if (y < top && distance < radius)
                        sample = outside + trim + (radius - distance - 1) * ((reversed ? DiagonalWidth - axis : axis) - outside - trim) / radius;
                    if (reversed) sample = DiagonalWidth - 1 - sample;
                }
                if ((uint)sample < DiagonalWidth) source.AsSpan((row + sample) * 4, 4).CopyTo(dest);
                else dest.Clear();
            }
        }
        return shift;
    }

    private static byte[] DiagonalProfile(byte[] front, byte[] depth, bool left, bool painting)
    {
        var profile = new byte[front.Length];
        var thickness = painting ? 4 : 6;
        for (var x = 0; x < DiagonalWidth; x++)
        {
            var column = left ? x : DiagonalWidth - 1 - x;
            var drop = (x - DiagonalWidth / 2) / 2;
            for (var y = Math.Max(0, -drop); y < Math.Min(DiagonalHeight, DiagonalHeight - drop); y++)
            {
                var from = (y * DiagonalWidth + column) * 4;
                if (front[from + 3] < 128) continue;
                for (var i = 0; i < thickness; i++)
                {
                    var to = ((y + drop) * DiagonalWidth + 64 + (left ? -9 - i : 8 + i)) * 4;
                    var shade = i == thickness - 1 ? 0.94f : 0.62f + 0.04f * i;
                    for (var c = 0; c < 3; c++) profile[to + c] = (byte)(front[from + c] * shade);
                    profile[to + 3] = 255;
                    depth[to / 4] = (byte)Math.Clamp(depth[from / 4] - drop * FlatDepthIncrement, 0, 254);
                }
            }
        }
        return profile;
    }
}
