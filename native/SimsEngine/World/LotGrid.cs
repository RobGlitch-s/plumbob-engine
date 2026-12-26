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

    private static int s_size = FileSize;
    private static int s_origin;

    // Work that reads other lots as they are saved (lot pictures, neighbor impostors) runs on the file grid even
    // while the open lot uses a larger one; the flag follows that work into its tasks and parallel loops.
    private static readonly AsyncLocal<bool> s_fileGrid = new();

    public static int Size => s_fileGrid.Value ? FileSize : s_size;

    // Where the lot's own 64 × 64 tiles start inside the world grid (0 when the world is just the lot).
    public static int Origin => s_fileGrid.Value ? 0 : s_origin;

    /// <summary>Runs the rest of the current task (and the tasks it starts) on the saved 64 × 64 grid.</summary>
    public static FileGridScope UseFileGrid()
    {
        bool previous = s_fileGrid.Value;
        s_fileGrid.Value = true;
        return new FileGridScope(previous);
    }

    public readonly struct FileGridScope : IDisposable
    {
        private readonly bool _previous;
        internal FileGridScope(bool previous) => _previous = previous;
        public void Dispose() => s_fileGrid.Value = _previous;
    }

    // Open World: the lot is placed in the middle of a larger grid whose outer ring is the town round it.
    public static bool OpenWorldRequested { get; set; }
    public const int OpenWorldSize = MaxSize;
    public static bool Expanded => Origin != 0;

    // The last tile index and the largest fixed-point coordinate (16 units per tile).
    public static int Last => Size - 1;
    public static int MaxFixedCoordinate => Size * 16 - 1;

    /// <summary>Sets the grid size before a world is loaded; the lot sits in its middle.</summary>
    public static void Configure(int size)
    {
        if (size < FileSize || size > MaxSize)
            throw new ArgumentOutOfRangeException(nameof(size), $"The world grid must be {FileSize} to {MaxSize} tiles.");
        s_size = size;
        s_origin = (size - FileSize) / 2;
    }

    /// <summary>The grid for the next lot loaded: the Open World grid when it is asked for, else one lot.</summary>
    public static void ConfigureForLot() => Configure(OpenWorldRequested ? OpenWorldSize : FileSize);

    public static void Reset() => Configure(FileSize);
}
