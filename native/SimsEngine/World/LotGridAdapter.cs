using SimsEngine.Formats;

namespace SimsEngine.World;

/// <summary>
/// Moves a lot file between its saved 64 × 64 grid and the world grid (LotGrid). Expand places every 64 × 64
/// array of the lot at LotGrid.Origin inside a LotGrid.Size array; the tiles round the lot are off-lot ground
/// (its terrain and grass carried on from the lot's edge, no floors, walls or objects). Crop takes the lot back
/// out, so a saved lot keeps its original format and never holds the town round it.
/// </summary>
public static class LotGridAdapter
{
    private static readonly ResourceType Arry = ResourceType.Parse("Arry");

    // Tile flags of the ground round the lot: off the lot (0x20) and not buildable.
    public const byte OffLotFlags = 0x20;

    public static IffFile Expand(IffFile lot)
    {
        int size = LotGrid.Size, origin = LotGrid.Origin, file = LotGrid.FileSize;
        if (size == file) return lot;
        foreach (var id in lot.OfType(Arry).Select(static chunk => chunk.Id).ToArray())
        {
            if (lot.Find(Arry, id) is not { } chunk) continue;
            var array = LotArray.Read(lot, chunk);
            if (array.Rows != file || array.Width != file || array.ElementSize <= 0) continue;
            var shape = array.Reshaped(size, size);
            var data = shape.Data;
            int element = array.ElementSize;
            var fill = FillFor(id, array);
            for (int x = 0; x < size; x++)
            for (int y = 0; y < size; y++)
            {
                int lx = x - origin, ly = y - origin;
                bool inside = lx >= 0 && ly >= 0 && lx < file && ly < file;
                var target = data.AsSpan((x * size + y) * element, element);
                if (inside || fill is null)
                    array.Element(Math.Clamp(lx, 0, file - 1), Math.Clamp(ly, 0, file - 1)).CopyTo(target);
                else
                    target.Fill(fill.Value);
            }
            lot = lot.WithChunkDataResized(Arry, id, shape.ToChunkData(data));
        }
        return lot;
    }

    public static IffFile Crop(IffFile lot)
    {
        int size = LotGrid.Size, origin = LotGrid.Origin, file = LotGrid.FileSize;
        if (size == file) return lot;
        foreach (var id in lot.OfType(Arry).Select(static chunk => chunk.Id).ToArray())
        {
            if (lot.Find(Arry, id) is not { } chunk) continue;
            var array = LotArray.Read(lot, chunk);
            if (array.Rows != size || array.Width != size || array.ElementSize <= 0) continue;
            var shape = array.Reshaped(file, file);
            var data = shape.Data;
            int element = array.ElementSize;
            for (int x = 0; x < file; x++)
            for (int y = 0; y < file; y++)
                array.Element(x + origin, y + origin).CopyTo(data.AsSpan((x * file + y) * element, element));
            lot = lot.WithChunkDataResized(Arry, id, shape.ToChunkData(data));
        }
        return lot;
    }

    // What fills the ground round the lot, by array (null: carry on the lot's edge, as for terrain and grass).
    private static byte? FillFor(ushort id, LotArray array) => (id % 100) switch
    {
        1 or 11 or 3 or 12 => 0,                                  // floors, objects, walls
        8 => id == 8 ? OffLotFlags : (byte)0,                     // tile flags
        9 or 10 => array.Element(0, 0)[0] == 0 ? (byte)0 : (byte)0xff, // pool, water: none
        _ => null,
    };

    // Fixed-point coordinates (16 per tile) between the saved lot and the world grid.
    public static int ToWorld(int fixedCoordinate) => fixedCoordinate + LotGrid.Origin * 16;
    public static int ToFile(int fixedCoordinate) => fixedCoordinate - LotGrid.Origin * 16;
}
