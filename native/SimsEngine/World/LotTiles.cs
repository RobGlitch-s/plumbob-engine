using SimsEngine.Formats;
using SimsEngine.Simulation;

namespace SimsEngine.World;

public sealed class LotTiles
{
    private readonly LotArray?[] grids;

    private LotTiles(LotArray?[] grids) => this.grids = grids;

    public static ushort FlagsChunkId(int level) => checked((ushort)((level - 1) * 100 + 8));

    public static LotTiles Read(IffFile lot)
    {
        var arryType = ResourceType.Parse("Arry");
        LotArray? Grid(ushort id)
        {
            if (lot.Find(arryType, id) is not { } chunk) return null;
            var array = LotArray.Read(lot, chunk);
            return array.Rows == LotWalls.Size && array.Width == LotWalls.Size && array.ElementSize == 1 ? array : null;
        }

        var list = new LotArray?[LotGeometry.MaxSupportedStories];
        for (var level = 1; level <= LotGeometry.MaxSupportedStories; level++)
            list[level - 1] = Grid(FlagsChunkId(level));
        return new LotTiles(list);
    }

    internal short? PaddedLotSize()
    {
        if (grids[0] is not { } ground) return null;
        const int stride = LotWalls.Size;
        bool Active(int x, int y) => (ground.Element(x, y)[0] & ~0x20) != 0;

        int size = 0;
        while (size < stride && Active(size, 0)) size++;
        if (size < 4 || size == stride) return null;

        for (int x = 0; x < stride; x++)
        for (int y = 0; y < stride; y++)
        {
            if (x >= size || y >= size)
            {
                if (Active(x, y)) return null;
            }
            else if ((x == 0 || y == 0 || x == size - 1 || y == size - 1) && !Active(x, y))
                return null;
        }
        return (short)size;
    }

    public bool InsideLot(int x, int y) => grids[0] is not { } ground || (ground.Element(x, y)[0] & 0x20) == 0;

    public bool Buildable(int x, int y, int level) =>
        level < 1 || level > grids.Length || grids[level - 1] is not { } grid || (grid.Element(x, y)[0] & 1) != 0;

    public bool HasAnyBuildableTile(int level)
    {
        if (level < 1 || level > grids.Length) return false;
        if (grids[level - 1] is not { } grid) return level == 1;
        for (var x = 0; x < LotWalls.Size; x++)
        for (var y = 0; y < LotWalls.Size; y++)
            if (InsideLot(x, y) && (grid.Element(x, y)[0] & 1) != 0)
                return true;
        return false;
    }

    public static bool HasBasement(IffFile lot)
    {
        if (lot.Find(ResourceType.Parse("Arry"), FlagsChunkId(LotGeometry.BasementLevel)) is not { } chunk) return false;
        var array = LotArray.Read(lot, chunk);
        if (array.Rows != LotWalls.Size || array.Width != LotWalls.Size || array.ElementSize != 1) return false;
        foreach (var value in array.Data)
            if ((value & DugFlag) != 0) return true;
        return false;
    }

    private const byte DugFlag = 0x80;

    public bool AnyDug
    {
        get
        {
            if (grids[LotGeometry.BasementLevel - 1] is not { } grid) return false;
            for (var x = 0; x < LotWalls.Size; x++)
            for (var y = 0; y < LotWalls.Size; y++)
                if ((grid.Element(x, y)[0] & DugFlag) != 0) return true;
            return false;
        }
    }

    public bool Dug(int x, int y) =>
        (x >= 0 && x < LotWalls.Size) && (y >= 0 && y < LotWalls.Size) &&
        grids[LotGeometry.BasementLevel - 1] is { } grid && (grid.Element(x, y)[0] & DugFlag) != 0;

    public static int BuiltStories(IffFile lot, IEnumerable<XObject>? objects = null)
    {
        var arryType = ResourceType.Parse("Arry");
        var stories = lot.Find(arryType, 101) is not null ||
                      lot.Find(arryType, 102) is not null ||
                      lot.Find(arryType, 108) is not null ||
                      lot.Find(arryType, 111) is not null ||
                      lot.Find(arryType, 112) is not null
            ? 2
            : 1;

        for (var level = 3; level <= LotGeometry.MaxAboveGroundStories; level++)
        {
            if (LotFloors.HasNonEmptyFloor(lot, level) || LotWalls.HasNonEmptyWalls(lot, level))
                stories = level;
        }

        if (objects is not null)
        {
            foreach (var item in objects)
            {
                var level = item.Position.Height;
                if (level <= stories || level > LotGeometry.MaxAboveGroundStories) continue;
                if (item.Position.X < 0 || item.Position.Y < 0) continue;
                if ((item.SavedMultiTileState?.Value0x1A8 ?? 0) > 0) continue;
                stories = level;
            }
        }

        return stories;
    }

    public static IffFile RefreshStructuralFlags(IffFile lot, IEnumerable<XObject>? objects = null)
    {
        var arryType = ResourceType.Parse("Arry");
        if (lot.Find(arryType, 2) is null && lot.Find(arryType, 12) is null)
            return lot;

        var itemList = objects?.ToArray() ?? [];
        var builtStories = BuiltStories(lot, itemList);
        var maxEvalLevel = Math.Min(LotGeometry.MaxAboveGroundStories, builtStories + 1);

        var templateChunk = lot.Find(arryType, 8) ?? lot.Find(arryType, 2);
        var templateShape = templateChunk is not null
            ? LotArray.Read(lot, templateChunk)
            : LotArray.CreateEmpty(LotWalls.Size, LotWalls.Size, 1);
        if (templateShape.OldLayout || templateShape.Rows != LotWalls.Size || templateShape.Width != LotWalls.Size)
            templateShape = LotArray.CreateEmpty(LotWalls.Size, LotWalls.Size, 1);

        var existingFlag1 = lot.Find(arryType, 8) is { } chunk8 &&
                            LotArray.Read(lot, chunk8) is { ElementSize: 1 } arr8 && arr8.Rows == LotWalls.Size && arr8.Width == LotWalls.Size
            ? arr8
            : null;

        bool InactiveVoid(int x, int y) => existingFlag1 is not null && (existingFlag1.Element(x, y)[0] & ~0x20) == 0;
        bool OffLot(int x, int y) => existingFlag1 is not null && (existingFlag1.Element(x, y)[0] & 0x20) != 0;
        bool GroundBuildable(int x, int y) => existingFlag1 is null || (existingFlag1.Element(x, y)[0] & 0x01) != 0;

        var wallsByLevel = new LotWalls[maxEvalLevel + 1];
        var floorsByLevel = new LotFloors[maxEvalLevel + 1];
        var outsideByLevel = new bool[maxEvalLevel + 1][];
        var columnsByLevel = new HashSet<(int X, int Y)>[maxEvalLevel + 1];

        for (var level = 1; level <= maxEvalLevel; level++)
        {
            wallsByLevel[level] = LotWalls.Read(lot, level);
            floorsByLevel[level] = LotFloors.Read(lot, level);
            outsideByLevel[level] = RoomMap.ComputeWallOutsideMask(wallsByLevel[level]);
            columnsByLevel[level] = [];
        }

        foreach (var item in itemList)
        {
            var level = item.Position.Height;
            if (level < 1 || level > maxEvalLevel) continue;
            var tx = item.Position.X >> 4;
            var ty = item.Position.Y >> 4;
            if (tx <= 0 || ty <= 0 || tx >= LotWalls.Size - 1 || ty >= LotWalls.Size - 1) continue;
            var isColumn = (item.Definition is { Length: > (int)ObjdField.BuildModeType } &&
                            item.Definition[(int)ObjdField.BuildModeType] == 6) ||
                           item.TypeRecord?.AutonomyAlternativeTypeFlag == 6;
            if (isColumn)
                columnsByLevel[level].Add((tx, ty));
        }

        var updated = lot;
        var highestMaterialized = builtStories;

        for (var level = 1; level <= maxEvalLevel; level++)
        {
            var data = new byte[LotWalls.Size * LotWalls.Size];
            var anyBuildable = false;

            for (var x = 0; x < LotWalls.Size; x++)
            for (var y = 0; y < LotWalls.Size; y++)
            {
                var cellIdx = x * LotWalls.Size + y;
                if (InactiveVoid(x, y))
                {
                    data[cellIdx] = level == 1 ? existingFlag1!.Element(x, y)[0] : (byte)0;
                    continue;
                }

                var offLot = OffLot(x, y);
                var outside = outsideByLevel[level][y * LotWalls.Size + x];
                var hasCol = !offLot && columnsByLevel[level].Contains((x, y));

                if (level == 1)
                {
                    byte flags = existingFlag1 is not null
                        ? (byte)(existingFlag1.Element(x, y)[0] & ~(0x02 | 0x04 | 0x08))
                        : (byte)(GroundBuildable(x, y) ? 0x01 : 0x00);
                    if (offLot) flags |= 0x20;
                    if (outside) flags |= 0x06;
                    if (hasCol) flags |= 0x08;
                    data[cellIdx] = flags;
                    if (!offLot && (flags & 0x01) != 0) anyBuildable = true;
                }
                else
                {
                    var supported = false;
                    if (!offLot)
                    {
                        if (!outsideByLevel[level - 1][y * LotWalls.Size + x])
                        {
                            supported = true;
                        }
                        else if (floorsByLevel[level][x, y] != 0 || wallsByLevel[level][x, y][0] != 0)
                        {
                            supported = true;
                        }
                        else
                        {
                            for (var dx = -1; dx <= 1 && !supported; dx++)
                            for (var dy = -1; dy <= 1 && !supported; dy++)
                                if (columnsByLevel[level - 1].Contains((x + dx, y + dy)))
                                    supported = true;
                        }
                    }

                    byte flags = 0;
                    if (outside) flags |= 0x06;
                    if (supported)
                    {
                        flags |= 0x01;
                        anyBuildable = true;
                    }
                    if (hasCol) flags |= 0x08;
                    data[cellIdx] = flags;
                }
            }

            if (level > builtStories && !anyBuildable)
                break;

            highestMaterialized = Math.Max(highestMaterialized, level);
            var chunkId = FlagsChunkId(level);
            var body = templateShape.ToChunkData(data, 1);
            if (updated.Find(arryType, chunkId) is { } prevChunk && prevChunk.Data.Span.SequenceEqual(body))
                continue;
            updated = updated.WithAddedOrReplacedChunk(arryType, chunkId, body, label: $"flags{level}");
        }

        updated = RefreshBasementFlags(updated, templateShape, itemList);

        for (var level = Math.Max(3, builtStories + 1); level <= LotGeometry.MaxAboveGroundStories; level++)
        {
            if (level > highestMaterialized)
            {
                var flagsId = FlagsChunkId(level);
                if (updated.Find(arryType, flagsId) is not null)
                    updated = updated.WithoutChunk(arryType, flagsId);
            }
            if (!LotFloors.HasNonEmptyFloor(updated, level))
            {
                foreach (var fid in new[] { LotFloors.LegacyChunkId(level), LotFloors.AdvancedChunkId(level) })
                    if (updated.Find(arryType, fid) is not null)
                        updated = updated.WithoutChunk(arryType, fid);
            }
            if (!LotWalls.HasNonEmptyWalls(updated, level))
            {
                foreach (var wid in new[] { LotWalls.LegacyChunkId(level), LotWalls.AdvancedChunkId(level) })
                    if (updated.Find(arryType, wid) is not null)
                        updated = updated.WithoutChunk(arryType, wid);
            }
        }

        return updated;
    }

    private static IffFile RefreshBasementFlags(IffFile lot, LotArray templateShape, XObject[] items)
    {
        const int level = LotGeometry.BasementLevel;
        var arryType = ResourceType.Parse("Arry");
        var flagsId = FlagsChunkId(level);
        if (lot.Find(arryType, flagsId) is not { } chunk) return lot;
        var existing = LotArray.Read(lot, chunk);
        if (existing.Rows != LotWalls.Size || existing.Width != LotWalls.Size || existing.ElementSize != 1 || !HasBasement(lot))
        {
            var cleared = lot.WithoutChunk(arryType, flagsId);
            foreach (var id in new[] { LotFloors.LegacyChunkId(level), LotFloors.AdvancedChunkId(level), LotWalls.LegacyChunkId(level), LotWalls.AdvancedChunkId(level) })
                if (cleared.Find(arryType, id) is not null)
                    cleared = cleared.WithoutChunk(arryType, id);
            return cleared;
        }

        var columns = new HashSet<(int X, int Y)>();
        foreach (var item in items)
        {
            if (item.Position.Height != level) continue;
            var isColumn = (item.Definition is { Length: > (int)ObjdField.BuildModeType } &&
                            item.Definition[(int)ObjdField.BuildModeType] == 6) ||
                           item.TypeRecord?.AutonomyAlternativeTypeFlag == 6;
            if (isColumn) columns.Add((item.Position.X >> 4, item.Position.Y >> 4));
        }

        var data = new byte[LotWalls.Size * LotWalls.Size];
        for (var x = 0; x < LotWalls.Size; x++)
        for (var y = 0; y < LotWalls.Size; y++)
        {
            if ((existing.Element(x, y)[0] & DugFlag) == 0) continue;
            data[x * LotWalls.Size + y] = (byte)(DugFlag | (columns.Contains((x, y)) ? 0x09 : 0x01));
        }
        var body = templateShape.ToChunkData(data, 1);
        return chunk.Data.Span.SequenceEqual(body) ? lot : lot.WithAddedOrReplacedChunk(arryType, flagsId, body, label: "flags-basement");
    }

    public static IffFile WithDug(IffFile lot, IEnumerable<(int X, int Y)> tiles, bool dug)
    {
        var arryType = ResourceType.Parse("Arry");
        var flagsId = FlagsChunkId(LotGeometry.BasementLevel);
        var data = new byte[LotWalls.Size * LotWalls.Size];
        if (lot.Find(arryType, flagsId) is { } chunk &&
            LotArray.Read(lot, chunk) is { ElementSize: 1 } existing && existing.Rows == LotWalls.Size && existing.Width == LotWalls.Size)
        {
            for (var x = 0; x < LotWalls.Size; x++)
            for (var y = 0; y < LotWalls.Size; y++)
                data[x * LotWalls.Size + y] = existing.Element(x, y)[0];
        }
        foreach (var (x, y) in tiles)
        {
            if ((x < 0 || x >= LotWalls.Size) || (y < 0 || y >= LotWalls.Size)) continue;
            data[x * LotWalls.Size + y] = dug ? (byte)(data[x * LotWalls.Size + y] | DugFlag | 1) : (byte)0;
        }
        var body = LotArray.CreateEmpty(LotWalls.Size, LotWalls.Size, 1).ToChunkData(data, 1);
        return lot.WithAddedOrReplacedChunk(arryType, flagsId, body, label: "flags-basement");
    }
}
