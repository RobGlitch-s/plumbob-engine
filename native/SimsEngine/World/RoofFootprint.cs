using SimsEngine.Formats;
using SimsEngine.Simulation;

namespace SimsEngine.World;

public static class RoofFootprint
{
    public static IReadOnlyList<DrawnRoof> AutoRoofs(IffFile lot, int level, IEnumerable<XObject> objects, AutoRoofStyle style, bool[]? upperFloors = null)
    {
        if (style != AutoRoofStyle.Gable) return [];
        var seeded = LotRoofGrid.Seed(lot, level, objects);
        var size = LotWalls.Size;
        var mask = new bool[size * size];
        for (var y = 0; y < size; y++)
        for (var x = 0; x < size; x++)
            mask[y * size + x] = seeded.Has(y * 2, x * 2) || seeded.Has(y * 2, x * 2 + 1)
                || seeded.Has(y * 2 + 1, x * 2) || seeded.Has(y * 2 + 1, x * 2 + 1);
        var diagonals = LotRoofCoverage.Diagonals(lot, level);
        var pieces = Cover(mask, size, upperFloors ?? LotRoofCoverage.UpperFloors(lot, level + 1))
            .Select((rect, index) => (rect.X, rect.Y, rect.Width, rect.Depth, rect.Facing,
                Hip: index > 0 && diagonals.Any(corner =>
                    corner.X == (corner.Left ? rect.X : rect.X + rect.Width - 1) &&
                    corner.Y == (corner.Low ? rect.Y + rect.Depth - 1 : rect.Y))))
            .ToList();
        WrapBays(pieces);
        return pieces
            .Select(piece => new DrawnRoof(level, piece.X, piece.Y, piece.Width, piece.Depth,
                piece.Hip ? RoofShape.Hip : RoofShape.Gable, piece.Hip ? 0 : piece.Facing))
            .ToArray();
    }

    internal static void WrapBays(List<(int X, int Y, int Width, int Depth, int Facing, bool Hip)> pieces)
    {
        for (var b = 0; b < pieces.Count; b++)
        {
            var bay = pieces[b];
            if (!bay.Hip) continue;
            for (var g = 0; g < pieces.Count; g++)
            {
                var gable = pieces[g];
                if (gable.Hip) continue;
                var alongY = gable.Facing == 1 && (bay.X == gable.X + gable.Width || bay.X + bay.Width == gable.X) &&
                    bay.Y >= gable.Y && bay.Y + bay.Depth <= gable.Y + gable.Depth;
                var alongX = gable.Facing == 0 && (bay.Y == gable.Y + gable.Depth || bay.Y + bay.Depth == gable.Y) &&
                    bay.X >= gable.X && bay.X + bay.Width <= gable.X + gable.Width;
                if (!alongY && !alongX) continue;
                var before = alongY ? bay.Y > gable.Y : bay.X > gable.X;
                var after = alongY ? bay.Y + bay.Depth < gable.Y + gable.Depth : bay.X + bay.Width < gable.X + gable.Width;
                if (before && after) continue;
                var rest = new List<(int X, int Y, int Width, int Depth, int Facing, bool Hip)>();
                if (alongY)
                {
                    var into = bay.Depth / 2;
                    if (bay.Y > gable.Y) rest.Add(gable with { Depth = bay.Y - gable.Y + into });
                    if (bay.Y + bay.Depth < gable.Y + gable.Depth)
                        rest.Add(gable with { Y = bay.Y + bay.Depth - into, Depth = gable.Y + gable.Depth - bay.Y - bay.Depth + into });
                    bay = bay with { X = Math.Min(bay.X, gable.X), Width = bay.Width + gable.Width };
                }
                else
                {
                    var into = bay.Width / 2;
                    if (bay.X > gable.X) rest.Add(gable with { Width = bay.X - gable.X + into });
                    if (bay.X + bay.Width < gable.X + gable.Width)
                        rest.Add(gable with { X = bay.X + bay.Width - into, Width = gable.X + gable.Width - bay.X - bay.Width + into });
                    bay = bay with { Y = Math.Min(bay.Y, gable.Y), Depth = bay.Depth + gable.Depth };
                }
                pieces[b] = bay;
                pieces.RemoveAt(g);
                pieces.InsertRange(g, rest);
                if (g < b) b += rest.Count - 1;
                break;
            }
        }
    }

    public static List<(int X, int Y, int Width, int Depth, int Facing)> Cover(bool[] mask, int size, bool[]? blocked = null)
    {
        var result = new List<(int X, int Y, int Width, int Depth, int Facing)>();
        var uncovered = (bool[])mask.Clone();
        var allowed = new bool[size * size];
        var owner = new int[size * size];
        Array.Fill(owner, -1);
        while (Bounds(uncovered, size) is { } bounds)
        {
            for (var i = 0; i < allowed.Length; i++)
                allowed[i] = uncovered[i] || (blocked is not null && blocked[i]);
            var candidates = MaximalRectangles(allowed, size, bounds.MinX, bounds.MinY, bounds.MaxX, bounds.MaxY);
            if (candidates.Count == 0) break;
            (int X, int Y, int Width, int Depth, int Uncovered, int Blocked)? best = null;
            foreach (var rect in candidates)
            {
                var (rx, ry, rw, rd) = rect;
                while (rd > 0 && !RowHas(uncovered, size, rx, ry, rw)) { ry++; rd--; }
                while (rd > 0 && !RowHas(uncovered, size, rx, ry + rd - 1, rw)) rd--;
                while (rw > 0 && !ColHas(uncovered, size, rx, ry, rd)) { rx++; rw--; }
                while (rw > 0 && !ColHas(uncovered, size, rx + rw - 1, ry, rd)) rw--;
                if (rw <= 0 || rd <= 0) continue;
                var uCount = 0;
                for (var cy = ry; cy < ry + rd; cy++)
                for (var cx = rx; cx < rx + rw; cx++)
                    if (uncovered[cy * size + cx]) uCount++;
                var bCount = rw * rd - uCount;
                if (uCount == 0 || uCount * 2 < rw * rd) continue;
                var item = (X: rx, Y: ry, Width: rw, Depth: rd, Uncovered: uCount, Blocked: bCount);
                if (best is not { } cur
                    || item.Uncovered > cur.Uncovered
                    || (item.Uncovered == cur.Uncovered && (
                        item.Blocked < cur.Blocked
                        || (item.Blocked == cur.Blocked && (
                            Math.Min(item.Width, item.Depth) > Math.Min(cur.Width, cur.Depth)
                            || (Math.Min(item.Width, item.Depth) == Math.Min(cur.Width, cur.Depth) && (
                                item.Y < cur.Y || (item.Y == cur.Y && item.X < cur.X))))))))
                    best = item;
            }
            if (best is not { } pick) break;
            var (x, y, width, depth, _, _) = pick;
            int Span(int cx, int cy)
            {
                if (cx < 0 || cy < 0 || cx >= size || cy >= size || owner[cy * size + cx] < 0) return 0;
                var neighbour = result[owner[cy * size + cx]];
                return neighbour.Facing == 0 ? neighbour.Depth : neighbour.Width;
            }
            int SideSpan(int side) => side switch
            {
                0 => Enumerable.Range(y, depth).Max(cy => Span(x - 1, cy)),
                1 => Enumerable.Range(y, depth).Max(cy => Span(x + width, cy)),
                2 => Enumerable.Range(x, width).Max(cx => Span(cx, y - 1)),
                _ => Enumerable.Range(x, width).Max(cx => Span(cx, y + depth)),
            };
            int SideContact(int side) => side switch
            {
                0 => Enumerable.Range(y, depth).Count(cy => Span(x - 1, cy) > 0),
                1 => Enumerable.Range(y, depth).Count(cy => Span(x + width, cy) > 0),
                2 => Enumerable.Range(x, width).Count(cx => Span(cx, y - 1) > 0),
                _ => Enumerable.Range(x, width).Count(cx => Span(cx, y + depth) > 0),
            };
            int SideOwner(int side) => side switch
            {
                0 => Enumerable.Range(y, depth).Select(cy => x > 0 ? owner[cy * size + x - 1] : -1).Where(o => o >= 0).DefaultIfEmpty(int.MaxValue).Min(),
                1 => Enumerable.Range(y, depth).Select(cy => x + width < size ? owner[cy * size + x + width] : -1).Where(o => o >= 0).DefaultIfEmpty(int.MaxValue).Min(),
                2 => Enumerable.Range(x, width).Select(cx => y > 0 ? owner[(y - 1) * size + cx] : -1).Where(o => o >= 0).DefaultIfEmpty(int.MaxValue).Min(),
                _ => Enumerable.Range(x, width).Select(cx => y + depth < size ? owner[(y + depth) * size + cx] : -1).Where(o => o >= 0).DefaultIfEmpty(int.MaxValue).Min(),
            };
            bool SideJoins(int side) => SideSpan(side) > 0;
            var joinedX = Math.Max(SideSpan(0), SideSpan(1));
            var joinedY = Math.Max(SideSpan(2), SideSpan(3));
            var contactX = Math.Max(SideContact(0), SideContact(1));
            var contactY = Math.Max(SideContact(2), SideContact(3));
            var ownerX = Math.Min(SideOwner(0), SideOwner(1));
            var ownerY = Math.Min(SideOwner(2), SideOwner(3));
            var canCrossX = joinedX > 0 && depth <= joinedX;
            var canCrossY = joinedY > 0 && width <= joinedY;
            var facing = canCrossX && canCrossY
                ? (contactX != contactY ? (contactX > contactY ? 0 : 1)
                    : joinedX != joinedY ? (joinedX > joinedY ? 0 : 1)
                    : ownerX <= ownerY ? 0 : 1)
                : canCrossX ? 0
                : canCrossY ? 1
                : (joinedX > 0) == (joinedY > 0) ? DrawnRoof.DefaultFacing(RoofShape.Gable, width, depth)
                : joinedX > 0 ? 1 : 0;
            var crosses = facing == 0 ? canCrossX : canCrossY;
            for (var cy = y; cy < y + depth; cy++)
            for (var cx = x; cx < x + width; cx++)
            {
                uncovered[cy * size + cx] = false;
                owner[cy * size + cx] = result.Count;
            }
            var reach = ((facing == 0 ? depth : width) + 1) / 2;
            bool Filled(int cx, int cy) => cx >= 0 && cy >= 0 && cx < size && cy < size && mask[cy * size + cx];
            if (crosses && facing == 0)
            {
                var left = 0;
                while (left < reach && SideJoins(0) && Enumerable.Range(y, depth).All(cy => Filled(x - left - 1, cy))) left++;
                var right = 0;
                while (right < reach && SideJoins(1) && Enumerable.Range(y, depth).All(cy => Filled(x + width + right, cy))) right++;
                x -= left;
                width += left + right;
            }
            else if (crosses)
            {
                var top = 0;
                while (top < reach && SideJoins(2) && Enumerable.Range(x, width).All(cx => Filled(cx, y - top - 1))) top++;
                var bottom = 0;
                while (bottom < reach && SideJoins(3) && Enumerable.Range(x, width).All(cx => Filled(cx, y + depth + bottom))) bottom++;
                y -= top;
                depth += top + bottom;
            }
            result.Add((x, y, width, depth, facing));
        }
        return result;
    }

    private static bool RowHas(bool[] mask, int size, int x, int y, int width)
    {
        for (var cx = x; cx < x + width; cx++)
            if (mask[y * size + cx]) return true;
        return false;
    }

    private static bool ColHas(bool[] mask, int size, int x, int y, int depth)
    {
        for (var cy = y; cy < y + depth; cy++)
            if (mask[cy * size + x]) return true;
        return false;
    }

    private static (int MinX, int MinY, int MaxX, int MaxY)? Bounds(bool[] mask, int size)
    {
        int minX = size, minY = size, maxX = -1, maxY = -1;
        for (var y = 0; y < size; y++)
        for (var x = 0; x < size; x++)
        {
            if (!mask[y * size + x]) continue;
            minX = Math.Min(minX, x); maxX = Math.Max(maxX, x);
            minY = Math.Min(minY, y); maxY = Math.Max(maxY, y);
        }
        return maxX < 0 ? null : (minX, minY, maxX, maxY);
    }

    private static List<(int X, int Y, int Width, int Depth)> MaximalRectangles(bool[] mask, int size, int minX, int minY, int maxX, int maxY)
    {
        bool Filled(int x, int y) => mask[y * size + x];
        var right = new int[size * size];
        var down = new int[size * size];
        for (var y = maxY; y >= minY; y--)
        for (var x = maxX; x >= minX; x--)
        {
            if (!Filled(x, y)) continue;
            right[y * size + x] = 1 + (x < maxX ? right[y * size + x + 1] : 0);
            down[y * size + x] = 1 + (y < maxY ? down[(y + 1) * size + x] : 0);
        }
        bool RowFilled(int x, int y, int width) => right[y * size + x] >= width;
        bool ColumnFilled(int x, int y, int depth) => down[y * size + x] >= depth;
        var found = new HashSet<(int X, int Y, int Width, int Depth)>();
        for (var y0 = minY; y0 <= maxY; y0++)
        for (var x0 = minX; x0 <= maxX; x0++)
        {
            var width = right[y0 * size + x0];
            for (var w = width; w >= 1; w--)
            {
                var depth = 1;
                while (y0 + depth <= maxY && RowFilled(x0, y0 + depth, w)) depth++;
                var extendsLeft = x0 > minX && ColumnFilled(x0 - 1, y0, depth);
                var extendsUp = y0 > minY && RowFilled(x0, y0 - 1, w);
                var extendsRight = x0 + w <= maxX && ColumnFilled(x0 + w, y0, depth);
                if (!extendsLeft && !extendsUp && !extendsRight) found.Add((x0, y0, w, depth));
            }
        }
        return [.. found];
    }
}
