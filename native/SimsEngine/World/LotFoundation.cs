using System.Buffers.Binary;
using SimsEngine.Formats;

namespace SimsEngine.World;

public sealed class LotFoundation
{
    public static readonly ResourceType ChunkType = ResourceType.Parse("PBFd");
    public const ushort ChunkId = 1;
    public const float UnitHeight = 7.5f;
    public const int DefaultUnits = 4;
    public const ushort DefaultPattern = 21;
    public static readonly int[] HeightChoices = [2, 4, 6];
    public const float Height = DefaultUnits * UnitHeight;
    private const byte Version = 3;
    private const byte Raised = 1;
    private const byte StepsBase = 0x10;
    private const byte HalfBase = 0x20;
    private const byte SteppedHalfBase = 0x30;
    public const float DiagonalStepWidth = 0.66f;
    private static int TileCount => LotWalls.Size * LotWalls.Size;
    public static readonly (int Dx, int Dy)[] Directions = [(-1, 0), (0, -1), (1, 0), (0, 1)];

    public const int StepsSide = 4;
    public const int TreadsSide = StepsSide + 4;

    public readonly record struct TreadCovering(ushort Pattern, bool Wallpaper = false);

    private readonly byte[] tiles;
    private readonly byte[] units;
    private readonly ushort[] patterns;
    private readonly TreadCovering[] treadCoverings;
    private static int TreadOffset => 1 + TileCount * 10;
    private static int TreadKindOffset => TreadOffset + TileCount * 2;

    private LotFoundation(byte[] tiles, byte[] units, ushort[] patterns, TreadCovering[] treadCoverings)
    {
        this.tiles = tiles;
        this.units = units;
        this.patterns = patterns;
        this.treadCoverings = treadCoverings;
    }

    public static LotFoundation Empty() => new(new byte[TileCount], new byte[TileCount], new ushort[TileCount * 4], new TreadCovering[TileCount]);

    public static LotFoundation Read(IffFile lot)
    {
        var result = Empty();
        if (lot.Find(ChunkType, ChunkId) is not { } chunk) return result;
        var data = chunk.Data.Span;
        if (data.Length < 1 + TileCount || data[0] is not (1 or 2 or Version)) return result;
        var detailed = data[0] >= 2 && data.Length >= 1 + TileCount * 4;
        var perSide = data[0] == Version && data.Length >= TreadOffset;
        var hasTreads = perSide && data.Length >= TreadKindOffset;
        for (var i = 0; i < TileCount; i++)
        {
            var value = data[1 + i];
            if (!(value == Raised || value is >= StepsBase and < StepsBase + 4 or > HalfBase and <= HalfBase + 4
                or > SteppedHalfBase and <= SteppedHalfBase + 4)) continue;
            result.tiles[i] = value;
            if (hasTreads && result.IsSteps(i / LotWalls.Size, i % LotWalls.Size))
            {
                var id = BinaryPrimitives.ReadUInt16LittleEndian(data.Slice(TreadOffset + i * 2, 2));
                var wallpaper = data.Length >= TreadKindOffset + TileCount && data[TreadKindOffset + i] == 1;
                if (id is > 0 and < 65534) result.treadCoverings[i] = new(id, wallpaper);
            }
            var height = detailed ? data[1 + TileCount + i] : (byte)DefaultUnits;
            result.units[i] = HeightChoices.Contains(height) ? height : (byte)DefaultUnits;
            for (var side = 0; side < 4; side++)
            {
                var pattern = perSide ? BinaryPrimitives.ReadUInt16LittleEndian(data.Slice(1 + TileCount * 2 + (i * 4 + side) * 2, 2))
                    : detailed ? BinaryPrimitives.ReadUInt16LittleEndian(data.Slice(1 + TileCount * 2 + i * 2, 2)) : DefaultPattern;
                result.patterns[i * 4 + side] = Valid(pattern);
            }
        }
        return result;
    }

    public IffFile WriteTo(IffFile lot)
    {
        if (!Any)
            return lot.Find(ChunkType, ChunkId) is null ? lot : lot.WithoutChunk(ChunkType, ChunkId);
        var hasWallpaper = Array.Exists(treadCoverings, t => t.Wallpaper);
        var hasTreads = hasWallpaper || Array.Exists(treadCoverings, t => t.Pattern != 0);
        var data = new byte[hasWallpaper ? TreadKindOffset + TileCount : hasTreads ? TreadKindOffset : TreadOffset];
        if (hasTreads)
            for (var i = 0; i < TileCount; i++)
            {
                BinaryPrimitives.WriteUInt16LittleEndian(data.AsSpan(TreadOffset + i * 2, 2), treadCoverings[i].Pattern);
                if (treadCoverings[i].Wallpaper) data[TreadKindOffset + i] = 1;
            }
        data[0] = Version;
        tiles.CopyTo(data, 1);
        units.CopyTo(data, 1 + TileCount);
        for (var i = 0; i < TileCount * 4; i++)
            BinaryPrimitives.WriteUInt16LittleEndian(data.AsSpan(1 + TileCount * 2 + i * 2, 2), patterns[i]);
        return lot.WithAddedOrReplacedChunk(ChunkType, ChunkId, data, label: "foundation");
    }

    public LotFoundation Clone() => new(tiles.ToArray(), units.ToArray(), patterns.ToArray(), treadCoverings.ToArray());

    public bool Any => tiles.AsSpan().ContainsAnyExcept((byte)0);

    public int Revision { get; private set; }

    public LotFoundation WithOverhangs(RoomMap? groundRooms, Func<int, int, bool>? builtAbove = null)
    {
        var slabs = new List<(int X, int Y, int Units)>();
        for (var x = 0; x < LotWalls.Size; x++)
        for (var y = 0; y < LotWalls.Size; y++)
            if (IsWholeFoundation(x, y)) slabs.Add((x, y, units[x * LotWalls.Size + y]));
        var spreading = new Queue<(int X, int Y, int Units)>(slabs.OrderByDescending(slab => slab.Units));
        LotFoundation? lifted = null;
        var reached = new HashSet<(int X, int Y)>();
        while (spreading.TryDequeue(out var source))
        for (var dx = -1; dx <= 1; dx++)
        for (var dy = -1; dy <= 1; dy++)
        {
            int x = source.X + dx, y = source.Y + dy;
            if (!InBounds(x, y) || (Value(x, y) != 0 && StepsDirection(x, y) < 0) || !reached.Add((x, y))) continue;
            if (groundRooms is not null && FoundationTool.Indoor(groundRooms, x, y)) continue;
            (lifted ??= Clone()).Set(x, y, Raised, source.Units, DefaultPattern);
            if (builtAbove?.Invoke(x, y) == true) spreading.Enqueue((x, y, source.Units));
        }
        return lifted ?? this;
    }

    public IEnumerable<ushort> Patterns()
    {
        var seen = new HashSet<ushort>();
        foreach (var t in treadCoverings)
            if (t.Wallpaper && seen.Add(t.Pattern)) yield return t.Pattern;
        for (var i = 0; i < TileCount * 4; i++)
            if (tiles[i / 4] != 0 && seen.Add(patterns[i])) yield return patterns[i];
    }

    private static ushort Valid(ushort pattern) => pattern is 0 or >= 65534 ? DefaultPattern : pattern;

    private byte Value(int x, int y) => InBounds(x, y) ? tiles[x * LotWalls.Size + y] : (byte)0;

    public bool IsFoundation(int x, int y) => IsWholeFoundation(x, y) || RaisedHalf(x, y) != 0;

    public bool IsWholeFoundation(int x, int y) => Value(x, y) == Raised;

    public int RaisedHalf(int x, int y) => Value(x, y) is var value and
        (> HalfBase and <= HalfBase + 4 or > SteppedHalfBase and <= SteppedHalfBase + 4) ? value & 15 : 0;

    public bool HasDiagonalSteps(int x, int y) => Value(x, y) is > SteppedHalfBase and <= SteppedHalfBase + 4;

    public static (int X, int Y) Outward(int half) => half switch
    {
        1 => (-1, 1),
        2 => (1, -1),
        3 => (1, 1),
        4 => (-1, -1),
        _ => throw new ArgumentOutOfRangeException(nameof(half)),
    };

    public static int StepPatternSide(int half) => half == 0 ? 0 : (DiagonalSide(half) + 1) & 3;

    public void SetDiagonalSteps(int x, int y, bool raised)
    {
        var half = RaisedHalf(x, y);
        if (half == 0 || HasDiagonalSteps(x, y) == raised) return;
        tiles[x * LotWalls.Size + y] = (byte)((raised ? SteppedHalfBase : HalfBase) + half);
        if (!raised) treadCoverings[x * LotWalls.Size + y] = default;
        if (raised) SetSidePattern(x, y, StepPatternSide(half), SidePattern(x, y, DiagonalSide(half)));
        Revision++;
    }

    public int Units(int x, int y)
    {
        if (IsFoundation(x, y)) return units[x * LotWalls.Size + y];
        var direction = StepsDirection(x, y);
        if (direction < 0) return 0;
        var (dx, dy) = Directions[direction];
        return IsFoundation(x + dx, y + dy) ? units[(x + dx) * LotWalls.Size + y + dy] : units[x * LotWalls.Size + y];
    }

    public ushort Pattern(int x, int y) => SidePattern(x, y, 0);

    public ushort SidePattern(int x, int y, int side)
    {
        if (side is >= StepsSide and < TreadsSide && IsSteps(x, y)) side = StepPatternSide(RaisedHalf(x, y));
        if (!InBounds(x, y) || tiles[x * LotWalls.Size + y] == 0 || side is < 0 or > 3) return DefaultPattern;
        return patterns[(x * LotWalls.Size + y) * 4 + side];
    }

    public bool SetSidePattern(int x, int y, int side, ushort pattern)
    {
        if (!(IsFoundation(x, y) || IsSteps(x, y)) || side is < 0 or > 3) return false;
        var index = (x * LotWalls.Size + y) * 4 + side;
        if (patterns[index] == Valid(pattern)) return false;
        patterns[index] = Valid(pattern);
        Revision++;
        return true;
    }

    public static int DiagonalSide(int half) => half switch
    {
        1 => 3,
        2 => 1,
        3 => 2,
        _ => 0,
    };

    public bool Matches(int x, int y, int height, ushort pattern)
    {
        if (!IsFoundation(x, y) || units[x * LotWalls.Size + y] != height) return false;
        for (var side = 0; side < 4; side++)
            if (patterns[(x * LotWalls.Size + y) * 4 + side] != pattern) return false;
        return true;
    }

    public float TileHeight(int x, int y) => Units(x, y) * UnitHeight;

    public static int StepCount(int height) => Math.Max(2, height - 1);

    public static bool InHalf(int half, float fx, float fy) => half switch
    {
        1 => fx >= fy,
        2 => fx <= fy,
        3 => fx + fy <= 1f,
        4 => fx + fy >= 1f,
        _ => true,
    };

    public static bool HalfTouches(int half, int direction) => half switch
    {
        1 => direction is 1 or 2,
        2 => direction is 0 or 3,
        3 => direction is 0 or 1,
        4 => direction is 2 or 3,
        _ => true,
    };

    public bool RaisedAtEdge(int x, int y, int direction) =>
        IsFoundation(x, y) && HalfTouches(RaisedHalf(x, y), direction);

    private float EdgeTop(int x, int y, int direction) => RaisedAtEdge(x, y, direction) ? TileHeight(x, y) : 0f;

    public float HalfLift(int x, int y, int half)
    {
        if (!IsFoundation(x, y)) return 0f;
        var raised = RaisedHalf(x, y);
        return raised == 0 || half == 0 || half == raised ? TileHeight(x, y) : 0f;
    }

    public bool IsSteps(int x, int y) => StepsDirection(x, y) >= 0 || HasDiagonalSteps(x, y);

    public TreadCovering Covering(int x, int y) => IsSteps(x, y) ? treadCoverings[x * LotWalls.Size + y] : default;

    public ushort TreadFloor(int x, int y) => Covering(x, y) is { Wallpaper: false } floor ? floor.Pattern : (ushort)0;

    public void SetTreadCovering(int x, int y, TreadCovering material)
    {
        if (!IsSteps(x, y) || material.Pattern >= 65534 || Covering(x, y) == material) return;
        treadCoverings[x * LotWalls.Size + y] = material.Pattern == 0 ? default : material;
        Revision++;
    }

    public readonly record struct TreadSurface(int X, int Y, int Facing, ushort Pattern, float WallHeight = 0)
    {
        public (float U, float V) WallUv(float u, float v) =>
            (u + v - 0.5f, 0.5f + (v - u) / WallHeight);

        public (float U, float V) FloorUv(float u, float v)
        {
            if (WallHeight <= 0) return (u, v);
            var offset = (v - 0.5f) * WallHeight;
            return ((u + 0.5f - offset) * 0.5f, (u + 0.5f + offset) * 0.5f);
        }
    }

    public int StepFacing(int x, int y) => HasDiagonalSteps(x, y) ? 3 + RaisedHalf(x, y) : StepsDirection(x, y);

    public static IEnumerable<(int X, int Y)> StepTargets(int x, int y, int endX, int endY, bool whole, Func<int, int, int> facing)
    {
        if (!whole)
        {
            for (var tx = Math.Min(x, endX); tx <= Math.Max(x, endX); tx++)
            for (var ty = Math.Min(y, endY); ty <= Math.Max(y, endY); ty++)
                if (facing(tx, ty) >= 0) yield return (tx, ty);
            yield break;
        }

        var direction = facing(x, y);
        if (direction < 0) yield break;
        foreach (var tile in Connected(x, y, (tx, ty) => facing(tx, ty) == direction)) yield return tile;
    }

    internal static IEnumerable<(int X, int Y)> Connected(int x, int y, Func<int, int, bool> joins)
    {
        var seen = new HashSet<(int, int)> { (x, y) };
        var pending = new Queue<(int X, int Y)>();
        pending.Enqueue((x, y));
        while (pending.TryDequeue(out var tile))
        {
            yield return tile;
            foreach (var (dx, dy) in Directions)
            {
                var next = (X: tile.X + dx, Y: tile.Y + dy);
                if (seen.Add(next) && joins(next.X, next.Y)) pending.Enqueue(next);
            }
        }
    }

    public bool Occupies(int x, int y) => Value(x, y) != 0;

    public int StepsDirection(int x, int y) => Value(x, y) is var value and >= StepsBase and < StepsBase + 4 ? value - StepsBase : -1;

    public void SetFoundation(int x, int y, bool raised, int height = DefaultUnits, ushort pattern = DefaultPattern) =>
        Set(x, y, raised ? Raised : (byte)0, height, pattern);

    public void SetHalfFoundation(int x, int y, int half, int height = DefaultUnits, ushort pattern = DefaultPattern)
    {
        if (half is >= 1 and <= 4) Set(x, y, (byte)(HalfBase + half), height, pattern);
    }

    public void SetSteps(int x, int y, int direction)
    {
        if (!InBounds(x, y)) return;
        if (direction is < 0 or >= 4)
        {
            Set(x, y, 0, 0, 0);
            return;
        }
        var (dx, dy) = Directions[direction];
        var target = (x + dx) * LotWalls.Size + y + dy;
        var leads = IsFoundation(x + dx, y + dy);
        Set(x, y, (byte)(StepsBase + direction), leads ? units[target] : DefaultUnits,
            leads ? SidePattern(x + dx, y + dy, (direction + 2) & 3) : DefaultPattern);
    }

    private void Set(int x, int y, byte value, int height, ushort pattern)
    {
        if (!InBounds(x, y)) return;
        Revision++;
        var index = x * LotWalls.Size + y;
        tiles[index] = value;
        if (!IsSteps(x, y)) treadCoverings[index] = default;
        units[index] = value == 0 ? (byte)0 : (byte)(HeightChoices.Contains(height) ? height : DefaultUnits);
        for (var side = 0; side < 4; side++) patterns[index * 4 + side] = value == 0 ? (ushort)0 : Valid(pattern);
    }

    public float TileLift(int x, int y, float fx, float fy)
    {
        if (IsFoundation(x, y))
        {
            if (InHalf(RaisedHalf(x, y), Math.Clamp(fx, 0f, 1f), Math.Clamp(fy, 0f, 1f))) return TileHeight(x, y);
            return DiagonalStepLift(x, y, fx - 0.5f, fy - 0.5f);
        }
        var direction = StepsDirection(x, y);
        if (direction < 0) return 0f;
        fx = Math.Clamp(fx, 0f, 1f);
        fy = Math.Clamp(fy, 0f, 1f);
        var rise = direction switch
        {
            0 => 1f - fx,
            1 => 1f - fy,
            2 => fx,
            _ => fy,
        };
        var height = Units(x, y);
        return height * UnitHeight * StepFraction(rise, height);
    }

    public static float StepFraction(float rise, int height)
    {
        var count = StepCount(height);
        return MathF.Min(1f, MathF.Floor(rise * count + 1f) / count);
    }

    private float DiagonalStepLift(int x, int y, float dx, float dy)
    {
        if (!HasDiagonalSteps(x, y)) return 0f;
        var normal = Outward(RaisedHalf(x, y));
        var distance = dx * normal.X + dy * normal.Y;
        var across = dx * normal.Y - dy * normal.X;
        if (distance is < 0f or >= 1f || Math.Abs(across) > DiagonalStepWidth) return 0f;
        return TileHeight(x, y) * StepFraction(1f - distance, Units(x, y));
    }

    public float PointLift(float x, float y)
    {
        var tx = (int)MathF.Floor(x);
        var ty = (int)MathF.Floor(y);
        var lift = TileLift(tx, ty, x - tx, y - ty);
        if (lift != 0f) return lift;
        foreach (var (dx, dy) in Directions)
        {
            lift = DiagonalStepLift(tx + dx, ty + dy, x - tx - dx - 0.5f, y - ty - dy - 0.5f);
            if (lift > 0) return lift;
        }
        return 0f;
    }

    public float TileTopLift(int x, int y) => IsFoundation(x, y) ? TileHeight(x, y) : 0f;

    public float VertexLift(int x, int y) =>
        MathF.Max(MathF.Max(TileTopLift(x - 1, y - 1), TileTopLift(x, y - 1)), MathF.Max(TileTopLift(x - 1, y), TileTopLift(x, y)));

    public float WallObjectLift(int x, int y, int direction, int placement)
    {
        var lift = TileTopLift(x, y);
        var facing = (direction & 7) >> 1;
        for (var bit = 0; bit < 4; bit++)
        {
            if ((placement & (1 << bit)) == 0) continue;
            var (dx, dy) = Directions[(facing + bit + 1) & 3];
            lift = MathF.Max(lift, TileTopLift(x + dx, y + dy));
        }
        return lift;
    }

    public float EdgeLift(int ax, int ay, int bx, int by)
    {
        var direction = DirectionBetween(ax, ay, bx, by);
        if (direction < 0) return MathF.Max(TileTopLift(ax, ay), TileTopLift(bx, by));
        return MathF.Max(EdgeTop(ax, ay, direction), EdgeTop(bx, by, (direction + 2) & 3));
    }

    private static int DirectionBetween(int ax, int ay, int bx, int by) => (bx - ax, by - ay) switch
    {
        (-1, 0) => 0,
        (0, -1) => 1,
        (1, 0) => 2,
        (0, 1) => 3,
        _ => -1,
    };

    public bool EdgeBlocked(int ax, int ay, int bx, int by)
    {
        var direction = DirectionBetween(ax, ay, bx, by);
        var raisedA = direction < 0 ? IsFoundation(ax, ay) : RaisedAtEdge(ax, ay, direction);
        var raisedB = direction < 0 ? IsFoundation(bx, by) : RaisedAtEdge(bx, by, (direction + 2) & 3);
        if (raisedA != raisedB)
            return raisedA ? !StepsLeadTo(bx, by, ax, ay) : !StepsLeadTo(ax, ay, bx, by);
        if (raisedA && Units(ax, ay) != Units(bx, by)) return true;
        return StepsSideBlocked(ax, ay, bx, by) || StepsSideBlocked(bx, by, ax, ay);
    }

    private bool StepsLeadTo(int sx, int sy, int fx, int fy)
    {
        var direction = StepsDirection(sx, sy);
        return direction >= 0 && sx + Directions[direction].Dx == fx && sy + Directions[direction].Dy == fy;
    }

    private bool StepsSideBlocked(int sx, int sy, int ox, int oy)
    {
        var direction = StepsDirection(sx, sy);
        if (direction < 0) return false;
        var (dx, dy) = Directions[direction];
        return !(ox == sx + dx && oy == sy + dy) && !(ox == sx - dx && oy == sy - dy);
    }

    private static bool InBounds(int x, int y) => (x >= 0 && x < LotWalls.Size) && (y >= 0 && y < LotWalls.Size);
}
