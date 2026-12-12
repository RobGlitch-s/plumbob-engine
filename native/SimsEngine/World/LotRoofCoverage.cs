using SimsEngine.Formats;
using SimsEngine.Simulation;

namespace SimsEngine.World;

public sealed class LotRoofCoverage
{
    private readonly bool[] shaped;
    private readonly bool[]? upperFloors;
    private readonly bool[]? indoor;
    private readonly bool[]? upperIndoor;
    private readonly (int X, int Y, RoofCut Cut, bool Low, bool Left)[] diagonals;
    private readonly DrawnRoof? ghost;
    private readonly Dictionary<(DrawnRoof, float, bool), RoofMeshVertex[]> rawSurfaces = [];
    private readonly Dictionary<(DrawnRoof, float, float, float), RoofShapeGeometry> shapes = [];

    private LotRoofCoverage(RoofGrid? classic, DrawnRoof[] roofs, bool[] shaped, int size, bool[]? upperFloors,
        bool[]? indoor, bool[]? upperIndoor, (int X, int Y, RoofCut Cut, bool Low, bool Left)[] diagonals, DrawnRoof? ghost)
    {
        this.ghost = ghost;
        this.diagonals = diagonals;
        Classic = classic;
        Roofs = roofs;
        this.shaped = shaped;
        this.upperFloors = upperFloors;
        this.indoor = indoor;
        this.upperIndoor = upperIndoor;
        Size = size;
    }

    private RoofMeshVertex[] RawSurface(DrawnRoof roof, float lotPitch, bool footprintOnly)
    {
        if (!rawSurfaces.TryGetValue((roof, lotPitch, footprintOnly), out var surface))
        {
            surface = RoofShapeMesh.Build(roof, lotPitch, cuts: Cuts(roof)).Surface;
            if (footprintOnly) surface = RoofShapeMesh.Clip(surface, (x, y) => !roof.Covers(x, y));
            rawSurfaces[(roof, lotPitch, footprintOnly)] = surface;
        }
        return surface;
    }

    private (List<RoofMeshVertex> Earlier, List<RoofMeshVertex> Later) Neighbours(DrawnRoof roof, float lotPitch, bool footprintOnly)
    {
        var earlier = new List<RoofMeshVertex>();
        var later = new List<RoofMeshVertex>();
        var seenSelf = false;
        foreach (var other in Roofs)
        {
            if (other == roof) { seenSelf = true; continue; }
            if (other.Shape == RoofShape.Dormer || ghost is { } placing && other.SamePlace(placing)) continue;
            if (other.X - 1 >= roof.Right + 1 || roof.X - 1 >= other.Right + 1 || other.Y - 1 >= roof.Bottom + 1 || roof.Y - 1 >= other.Bottom + 1) continue;
            (seenSelf ? later : earlier).AddRange(RawSurface(other, lotPitch, footprintOnly));
        }
        return (earlier, later);
    }

    public IReadOnlyList<RoofCut> Cuts(DrawnRoof roof) => roof.Shape == RoofShape.Dormer ? [] : diagonals
        .Where(corner => corner.X == (corner.Left ? roof.X : roof.Right - 1) && corner.Y == (corner.Low ? roof.Bottom - 1 : roof.Y))
        .Select(corner => corner.Cut)
        .ToArray();

    private bool TileFlag(bool[]? mask, int x, int y) =>
        mask is not null && (uint)x < (uint)(Size / 2) && (uint)y < (uint)(Size / 2) && mask[y * (Size / 2) + x];

    public bool UnderUpperFloor(int x, int y) => TileFlag(upperFloors, x, y);

    public RoofShapeGeometry Shape(DrawnRoof roof, float lotPitch, float dormerBase = 0, float trimDepth = 0)
    {
        if (shapes.TryGetValue((roof, lotPitch, dormerBase, trimDepth), out var cached)) return cached;
        RoofShapeGeometry geometry;
        Func<float, float, float, bool>? trimHidden = null;
        if (roof.Shape == RoofShape.Dormer)
            geometry = RoofShapeMesh.Build(roof, lotPitch, dormerBase, trimDepth);
        else
        {
            var placing = ghost is { } preview && roof.SamePlace(preview);
            var (earlierWalls, laterWalls) = placing ? ([], []) : Neighbours(roof, lotPitch, footprintOnly: true);
            var (earlierWhole, laterWhole) = placing ? ([], []) : Neighbours(roof, lotPitch, footprintOnly: false);
            List<RoofMeshVertex> walls = [.. earlierWalls, .. laterWalls];
            List<RoofMeshVertex> whole = [.. earlierWhole, .. laterWhole];
            var ownRaw = walls.Count > 0 ? RawSurface(roof, lotPitch, footprintOnly: true) : [];
            bool BuriedOverhangAt(float x, float y)
            {
                if (walls.Count == 0 || roof.Covers((int)MathF.Floor(x), (int)MathF.Floor(y))) return false;
                var cx = Math.Clamp(x, roof.X + 0.05f, roof.Right - 0.05f);
                var cy = Math.Clamp(y, roof.Y + 0.05f, roof.Bottom - 0.05f);
                return RoofShapeMesh.HeightAt(walls, cx, cy) is { } neighbourTop
                    && RoofShapeMesh.HeightAt(ownRaw, cx, cy) is { } ownTop
                    && neighbourTop > ownTop + 1e-3f;
            }
            trimHidden = whole.Count == 0 ? null
                : (x, y, height) => (RoofShapeMesh.HeightAt(whole, x, y) is { } top && top > height + 1e-3f) || BuriedOverhangAt(x, y);
            geometry = RoofShapeMesh.Build(roof, lotPitch, dormerBase, trimDepth, trimHidden, Cuts(roof));
            if (whole.Count > 0)
            {
                var inside = RoofShapeMesh.Clip(geometry.Surface, (x, y) => !roof.Covers(x, y));
                var overhang = RoofShapeMesh.Clip(geometry.Surface, (x, y) => roof.Covers(x, y) || BuriedOverhangAt(x + 0.5f, y + 0.5f));
                inside = RoofShapeMesh.Above(RoofShapeMesh.Above(inside, earlierWalls, clipCoplanar: true), laterWalls, clipCoplanar: false);
                overhang = RoofShapeMesh.Above(RoofShapeMesh.Above(overhang, earlierWhole, clipCoplanar: true), laterWhole, clipCoplanar: false);
                geometry = geometry with { Surface = [.. inside, .. overhang] };
            }
        }
        bool WallFaceHidden(RoofWallFace face, int tx, int ty)
        {
            if (face.OutwardX != 0)
            {
                var insideX = face.OutwardX > 0 ? face.Line - 1 : face.Line;
                var outsideX = insideX + face.OutwardX;
                var cy = Math.Clamp(ty, face.From, face.To - 1);
                if (UnderUpperFloor(insideX, cy) || TileFlag(upperIndoor, outsideX, cy)) return true;
                return (ty < face.From || ty >= face.To)
                    && (TileFlag(indoor, insideX, ty) || TileFlag(indoor, outsideX, ty) || TileFlag(indoor, outsideX, cy)
                        || UnderUpperFloor(insideX, ty) || UnderUpperFloor(outsideX, ty));
            }
            if (face.OutwardY != 0)
            {
                var insideY = face.OutwardY > 0 ? face.Line - 1 : face.Line;
                var outsideY = insideY + face.OutwardY;
                var cx = Math.Clamp(tx, face.From, face.To - 1);
                if (UnderUpperFloor(cx, insideY) || TileFlag(upperIndoor, cx, outsideY)) return true;
                return (tx < face.From || tx >= face.To)
                    && (TileFlag(indoor, tx, insideY) || TileFlag(indoor, tx, outsideY) || TileFlag(indoor, cx, outsideY)
                        || UnderUpperFloor(tx, insideY) || UnderUpperFloor(tx, outsideY));
            }
            return UnderUpperFloor(tx, ty);
        }
        if (upperFloors is not null)
        {
            bool HiddenUnderUpper(int x, int y)
            {
                if (UnderUpperFloor(x, y)) return true;
                if (roof.Covers(x, y)) return false;
                var cx = Math.Clamp(x, roof.X, roof.Right - 1);
                var cy = Math.Clamp(y, roof.Y, roof.Bottom - 1);
                return UnderUpperFloor(cx, cy);
            }
            geometry = RoofShapeMesh.Without(geometry, HiddenUnderUpper, UnderUpperFloor, WallFaceHidden);
            if (trimDepth > 0 && roof.Shape != RoofShape.Dormer)
            {
                var cutTrim = RoofShapeMesh.ExposedCutTrim(geometry.Surface, HiddenUnderUpper, UnderUpperFloor, trimDepth, trimHidden);
                if (cutTrim.Length > 0) geometry = geometry with { Trim = [.. geometry.Trim, .. cutTrim] };
            }
            if (roof.Shape != RoofShape.Dormer)
            {
                var caps = RoofShapeMesh.CutCaps(geometry.Surface,
                    (x, y) => UnderUpperFloor(x, y) && diagonals.Any(corner => corner.X == x && corner.Y == y));
                if (caps.Length > 0) geometry = geometry with { Trim = [.. geometry.Trim, .. caps] };
            }
        }
        else if (indoor is not null && geometry.Walls.Length > 0)
        {
            geometry = RoofShapeMesh.Without(geometry, static (_, _) => false, static (_, _) => false, WallFaceHidden);
        }
        return shapes[(roof, lotPitch, dormerBase, trimDepth)] = geometry;
    }

    public RoofGrid? Classic { get; }

    public IReadOnlyList<DrawnRoof> Roofs { get; }

    public int Size { get; }

    public bool HasShaped(int row, int column) =>
        (uint)row < (uint)Size && (uint)column < (uint)Size && shaped[row * Size + column];

    public bool Has(int row, int column) =>
        (uint)row < (uint)Size && (uint)column < (uint)Size &&
        (shaped[row * Size + column] || Classic?.Has(row, column) == true);

    public float DormerBase(DrawnRoof dormer, float lotPitch)
    {
        var (near, far) = DormerEnds(dormer, lotPitch);
        return MathF.Min(near, far);
    }

    public int DormerFrontWall(DrawnRoof dormer, float lotPitch)
    {
        var (near, far) = DormerEnds(dormer, lotPitch);
        return near <= far ? 0 : 1;
    }

    public float? DormerRiseForWindow(DrawnRoof dormer, float lotPitch, int windowWidth, int windowHeight)
    {
        var pitch = dormer.Pitch ?? lotPitch;
        if (RoofShapeMesh.DormerRiseForWindow(windowWidth, windowHeight, pitch) is not { } rise) return null;
        if (rise <= RoofShapeMesh.DormerRise) return rise;
        var (near, far) = DormerEnds(dormer, lotPitch);
        var hostTop = MathF.Max(near, far) + pitch * 0.05f;
        return RoofShapeMesh.DormerRidge(dormer with { Rise = rise }, pitch, MathF.Min(near, far)) <= hostTop ? rise : null;
    }

    private (float A0, float A1) DormerEnds(DrawnRoof dormer, float lotPitch)
    {
        var (x0, y0, x1, y1) = dormer.Facing == 1
            ? (dormer.X + dormer.Width / 2f, dormer.Y + 0.05f, dormer.X + dormer.Width / 2f, dormer.Bottom - 0.05f)
            : (dormer.X + 0.05f, dormer.Y + dormer.Depth / 2f, dormer.Right - 0.05f, dormer.Y + dormer.Depth / 2f);
        return (HostHeight(x0, y0, lotPitch), HostHeight(x1, y1, lotPitch));
    }

    public DrawnRoof? PlaceDormer(int level, int x, int y, float lotPitch)
    {
        const float Step = 1e-3f;
        var tiles = Size / 2;
        float Height(int tx, int ty) =>
            tx >= 1 && ty >= 1 && tx < tiles - 1 && ty < tiles - 1 && Has(ty * 2 + 1, tx * 2 + 1)
                ? HostHeight(tx + 0.5f, ty + 0.5f, lotPitch)
                : -1f;
        var here = Height(x, y);
        if (here <= Step) return null;
        (int X, int Y)[] directions = [(-1, 0), (1, 0), (0, -1), (0, 1)];
        var down = directions
            .Select(d => (Direction: d, Height: Height(x + d.X, y + d.Y)))
            .Where(n => n.Height >= 0 && n.Height < here - Step)
            .OrderBy(n => n.Height)
            .Select(n => ((int X, int Y)?)n.Direction)
            .FirstOrDefault();
        down ??= directions
            .Select(d => (Direction: d, Height: Height(x - d.X, y - d.Y)))
            .Where(n => n.Height > here + Step)
            .OrderByDescending(n => n.Height)
            .Select(n => ((int X, int Y)?)n.Direction)
            .FirstOrDefault();
        if (down is not { } dir) return null;
        int fx = x, fy = y;
        while (Height(fx + dir.X, fy + dir.Y) is var next && next >= 0 && next < Height(fx, fy) - Step)
        {
            fx += dir.X;
            fy += dir.Y;
        }
        int rx = x, ry = y;
        while (Height(rx - dir.X, ry - dir.Y) > Height(rx, ry) + Step)
        {
            rx -= dir.X;
            ry -= dir.Y;
        }
        if (fx == rx && fy == ry && Height(rx - dir.X, ry - dir.Y) >= 0)
        {
            rx -= dir.X;
            ry -= dir.Y;
        }
        int x0 = Math.Min(fx, rx), y0 = Math.Min(fy, ry);
        var alongX = dir.X != 0;
        return new DrawnRoof(level, x0, y0, alongX ? Math.Abs(fx - rx) + 1 : 1, alongX ? 1 : Math.Abs(fy - ry) + 1,
            RoofShape.Dormer, alongX ? 0 : 1);
    }

    public float? SurfaceHeight(DrawnRoof roof, float x, float y, float lotPitch) =>
        roof.X - 1 <= x && x <= roof.Right + 1 && roof.Y - 1 <= y && y <= roof.Bottom + 1
            ? Sample(Shape(roof, lotPitch, roof.Shape == RoofShape.Dormer ? DormerBase(roof, lotPitch) : 0).Surface, x, y)
            : null;

    public float HostHeight(float x, float y, float lotPitch)
    {
        var best = 0f;
        foreach (var roof in Roofs)
        {
            if (roof.Shape == RoofShape.Dormer) continue;
            if (Sample(Shape(roof, lotPitch).Surface, x, y) is { } height) best = MathF.Max(best, height);
        }
        int row = (int)MathF.Floor(y * 2), column = (int)MathF.Floor(x * 2);
        if (Classic is { } grid && (uint)row < (uint)grid.Size && (uint)column < (uint)grid.Size && grid.Has(row, column) &&
            Sample(RoofCellMesh.Build(grid, row, column, lotPitch), x, y) is { } classicHeight)
            best = MathF.Max(best, classicHeight);
        return best;
    }

    private static float? Sample(IReadOnlyList<RoofMeshVertex> triangles, float x, float y)
    {
        float? best = null;
        for (var i = 0; i + 2 < triangles.Count; i += 3)
        {
            var (a, b, c) = (triangles[i], triangles[i + 1], triangles[i + 2]);
            var denom = (b.Y - c.Y) * (a.X - c.X) + (c.X - b.X) * (a.Y - c.Y);
            if (MathF.Abs(denom) < 1e-8f) continue;
            var wa = ((b.Y - c.Y) * (x - c.X) + (c.X - b.X) * (y - c.Y)) / denom;
            var wb = ((c.Y - a.Y) * (x - c.X) + (a.X - c.X) * (y - c.Y)) / denom;
            var wc = 1f - wa - wb;
            if (wa < -1e-4f || wb < -1e-4f || wc < -1e-4f) continue;
            var height = wa * a.Height + wb * b.Height + wc * c.Height;
            best = best is { } current ? MathF.Max(current, height) : height;
        }
        return best;
    }

    public static Dictionary<int, LotRoofCoverage> Build(IffFile lot, int stories, IReadOnlyList<XObject> objects,
        IReadOnlyDictionary<int, RoofGrid>? classicGrids = null)
    {
        var plan = LotRoofPlan.Read(lot);
        var size = LotWalls.Size * 2;
        var result = new Dictionary<int, LotRoofCoverage>(stories);
        RoofGrid? upper = null;
        for (var level = stories; level >= 1; level--)
        {
            RoofGrid? classic = null;
            if (plan.Auto == AutoRoofStyle.Classic)
            {
                classic = classicGrids?.GetValueOrDefault(level) ?? LotRoofGrid.Build(lot, level, objects, upper);
                upper = classic;
            }
            var indoor = IndoorRooms(lot, level);
            var upperFloors = level < stories ? UpperFloors(lot, level + 1) : null;
            var upperIndoor = level < stories ? IndoorRooms(lot, level + 1) : null;
            var cells = new bool[size * size];
            var roofs = plan.OnLevel(level).Concat(RoofFootprint.AutoRoofs(lot, level, objects, plan.Auto, upperFloors)).ToArray();
            foreach (var roof in roofs)
            {
                for (var row = Math.Max(0, roof.Y * 2 - 1); row <= Math.Min(size - 1, roof.Bottom * 2); row++)
                for (var column = Math.Max(0, roof.X * 2 - 1); column <= Math.Min(size - 1, roof.Right * 2); column++)
                    cells[row * size + column] |= upperFloors?[row / 2 * LotWalls.Size + column / 2] != true;
            }
            result[level] = new LotRoofCoverage(classic, roofs, cells, size, upperFloors, indoor, upperIndoor, Diagonals(lot, level), LotRoofPlan.Ghost(lot));
        }
        return result;
    }

    internal static (int X, int Y, RoofCut Cut, bool Low, bool Left)[] Diagonals(IffFile lot, int level)
    {
        if (!LotWalls.HasStoredArray(lot, level)) return [];
        var rooms = RoomMap.Build(lot, level, LotWalls.Size, LotWalls.Size);
        bool Open(ushort room) => room == RoomMap.NoRoom || rooms.IsOutside(room);
        var result = new List<(int, int, RoofCut, bool, bool)>();
        var root = MathF.Sqrt(0.5f);
        for (var y = 0; y < LotWalls.Size; y++)
        for (var x = 0; x < LotWalls.Size; x++)
        {
            var kind = rooms.DiagonalKind(x, y);
            if ((kind & 0x30) == 0 || rooms.AdjacentRoomsAtTile(x, y) is not { } pair || Open(pair.First) == Open(pair.Second)) continue;
            var firstOpen = Open(pair.First);
            if ((kind & 0x10) != 0)
            {
                var sum = x + y + 1;
                result.Add(firstOpen
                    ? (x, y, new RoofCut(root, root, -sum * root), false, true)
                    : (x, y, new RoofCut(-root, -root, sum * root), true, false));
            }
            else
            {
                var difference = x - y;
                result.Add(firstOpen
                    ? (x, y, new RoofCut(-root, root, difference * root), false, false)
                    : (x, y, new RoofCut(root, -root, -difference * root), true, true));
            }
        }
        return [.. result];
    }

    internal static bool[]? UpperFloors(IffFile lot, int level)
    {
        if (level > LotGeometry.MaxSupportedStories) return null;
        var floors = LotFloors.HasStoredArray(lot, level) ? LotFloors.Read(lot, level) : null;
        var rooms = RoomMap.Build(lot, level, LotWalls.Size, LotWalls.Size);
        var covered = new bool[LotWalls.Size * LotWalls.Size];
        var any = false;
        for (var y = 0; y < LotWalls.Size; y++)
        for (var x = 0; x < LotWalls.Size; x++)
        {
            var room = rooms.RoomAt(x, y);
            if ((floors?[x, y] ?? 0) == 0 && (room == RoomMap.NoRoom || rooms.IsOutside(room))) continue;
            covered[y * LotWalls.Size + x] = any = true;
        }
        return any ? covered : null;
    }

    internal static bool[]? IndoorRooms(IffFile lot, int level)
    {
        if (level > LotGeometry.MaxSupportedStories || !LotWalls.HasStoredArray(lot, level)) return null;
        var rooms = RoomMap.Build(lot, level, LotWalls.Size, LotWalls.Size);
        var covered = new bool[LotWalls.Size * LotWalls.Size];
        var any = false;
        for (var y = 0; y < LotWalls.Size; y++)
        for (var x = 0; x < LotWalls.Size; x++)
        {
            var room = rooms.RoomAt(x, y);
            if (room == RoomMap.NoRoom || rooms.IsOutside(room)) continue;
            covered[y * LotWalls.Size + x] = any = true;
        }
        return any ? covered : null;
    }
}
