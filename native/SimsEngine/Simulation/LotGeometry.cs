namespace SimsEngine.Simulation;

public static class LotGeometry
{
    // The tile grid the world runs on (see World.LotGrid): one lot today.
    public static int LotDimension => global::SimsEngine.World.LotGrid.Size;
    public const int MaxSupportedStories = 16;
    public const int BasementLevel = MaxSupportedStories;
    public const int MaxAboveGroundStories = MaxSupportedStories - 1;
    public const int NoLevel = MaxSupportedStories + 1;

    public static bool IsBasement(int level) => level == BasementLevel;

    public static int Elevation(int level) => level == BasementLevel ? -1 : level - 1;

    public static int LevelAtElevation(int elevation) => elevation switch
    {
        -1 => BasementLevel,
        >= 0 and < MaxAboveGroundStories => elevation + 1,
        _ => NoLevel,
    };

    public static int OffsetLevel(int level, int offset) =>
        offset == 0 || level is < 1 or > MaxSupportedStories ? level + offset : LevelAtElevation(Elevation(level) + offset);

    public static int ElevationDelta(int fromLevel, int toLevel) =>
        fromLevel is >= 1 and <= MaxSupportedStories && toLevel is >= 1 and <= MaxSupportedStories
            ? Elevation(toLevel) - Elevation(fromLevel)
            : toLevel - fromLevel;

    public static int NormalizeOrientation(int orientation) => orientation & 3;

    public static ObjectPosition TransformSearchCenter(ObjectPosition position, int orientation)
    {
        orientation = NormalizeOrientation(orientation);
        return orientation switch
        {
            0 => position,
            1 => position with { X = global::SimsEngine.World.LotGrid.MaxFixedCoordinate - position.Y, Y = position.X },
            2 => position with { X = global::SimsEngine.World.LotGrid.MaxFixedCoordinate - position.X, Y = global::SimsEngine.World.LotGrid.MaxFixedCoordinate - position.Y },
            _ => position with { X = position.Y, Y = global::SimsEngine.World.LotGrid.MaxFixedCoordinate - position.X },
        };
    }

    public static bool TryTransformTile(sbyte x, sbyte y, int orientation, out sbyte transformedX, out sbyte transformedY)
    {
        transformedX = x;
        transformedY = y;
        int last = global::SimsEngine.World.LotGrid.Last;
        if (orientation is < 1 or > 3 || x < 0 || x > last || y < 0 || y > last) return false;

        (var tx, var ty) = orientation switch
        {
            1 => (last - y, (int)x),
            2 => (last - x, last - y),
            3 => ((int)y, last - x),
            _ => throw new InvalidOperationException("Validated lot orientation must be between 1 and 3."),
        };
        transformedX = (sbyte)tx;
        transformedY = (sbyte)ty;
        return true;
    }

    public static LotCoordinateBounds TransformLotBounds(int dimension, int orientation)
    {
        if (dimension < 1 || dimension > global::SimsEngine.World.LotGrid.Size) throw new ArgumentOutOfRangeException(nameof(dimension), "Lot dimension must fit the world grid's transform table.");
        orientation = NormalizeOrientation(orientation);
        var edge = (sbyte)(dimension - 1);
        Span<(sbyte X, sbyte Y)> corners = [(0, 0), (edge, 0), (0, edge), (edge, edge)];
        var minX = int.MaxValue;
        var maxX = int.MinValue;
        var minY = int.MaxValue;
        var maxY = int.MinValue;
        foreach (var corner in corners)
        {
            var x = corner.X;
            var y = corner.Y;
            if (orientation != 0 && !TryTransformTile(x, y, orientation, out x, out y))
                throw new InvalidOperationException("A validated lot corner must be covered by the transform table.");
            minX = Math.Min(minX, x);
            maxX = Math.Max(maxX, x);
            minY = Math.Min(minY, y);
            maxY = Math.Max(maxY, y);
        }
        return new LotCoordinateBounds(minX, maxX, minY, maxY);
    }

    public static (int X, int Y) FootprintOffset(short direction) => (direction & 7) switch
    {
        0 => (0, -16),
        1 => (16, -16),
        2 => (16, 0),
        3 => (16, 16),
        4 => (0, 16),
        5 => (-16, 16),
        6 => (-16, 0),
        7 => (-16, -16),
        _ => throw new InvalidOperationException("A three-bit direction must be between 0 and 7."),
    };

    public static ObjectPosition SlotPosition(ObjectPosition anchor, short direction, float slotX, float slotY)
    {
        var angle = (direction & 7) * (MathF.PI / 4f);
        var sin = MathF.Sin(angle);
        var cos = MathF.Cos(angle);
        var x = MathF.Round(cos * slotX - sin * slotY, MidpointRounding.AwayFromZero);
        var y = MathF.Round(sin * slotX + cos * slotY, MidpointRounding.AwayFromZero);
        return anchor with { X = checked(anchor.X + (int)x), Y = checked(anchor.Y + (int)y) };
    }
}
