namespace SimsEngine.World;

/// <summary>
/// The size of the tile grid the simulation runs on. A lot is saved as a 64 × 64 grid (FileSize) and today the
/// world is exactly one lot, so Size is 64 too. Every grid array, bounds check and coordinate transform goes
/// through Size so the world can later grow past a single lot (the lot is then placed inside a larger grid).
/// </summary>
public static class LotGrid
{
    // The grid every saved lot file uses (Arry chunks, object positions).
    public const int FileSize = 64;

    // Tile coordinates are kept in signed bytes in places (sbyte), so the grid can never pass 128.
    public const int MaxSize = 128;

    public static int Size { get; private set; } = FileSize;

    // The last tile index and the largest fixed-point coordinate (16 units per tile).
    public static int Last => Size - 1;
    public static int MaxFixedCoordinate => Size * 16 - 1;

    /// <summary>Sets the grid size before a world is loaded. Not used yet: the world stays one lot.</summary>
    public static void Configure(int size)
    {
        if (size < FileSize || size > MaxSize)
            throw new ArgumentOutOfRangeException(nameof(size), $"The world grid must be {FileSize} to {MaxSize} tiles.");
        Size = size;
    }
}
