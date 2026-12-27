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

    // Tile flags of the ground round the lot: off the lot (0x20), open to the sky (0x06), not buildable. Without
    // the sky bits the town ring counts as indoors and Enhanced Lighting shades it as a dark room.
    public const byte OffLotFlags = 0x26;
    private const byte OpenSky = 0x06;
    private const byte VoidFlags = 0x20;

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
            if (id == GroundRooms && OutdoorRoom(array) is { } outdoor)
                lot = MarkVoidOutdoors(lot, data, element, size, origin, file, outdoor);
            if (id == GroundFlags && element == 1)
                lot = MarkVoidOpenSky(lot, data, size, origin, file);
            lot = lot.WithChunkDataResized(Arry, id, shape.ToChunkData(data));
        }
        return MoveEngineChunks(lot, file, size, origin);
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
            // The lot's unused tiles were outdoors only while on the larger grid: they are saved empty again.
            if (id == GroundRooms && lot.Find(VoidMask, 1) is { } mask && mask.Data.Length == file * file)
            {
                var voids = mask.Data.Span;
                for (int i = 0; i < voids.Length; i++)
                    if (voids[i] != 0) data.AsSpan(i * element, element).Clear();
            }
            if (id == GroundFlags && element == 1 && lot.Find(VoidMask, 2) is { } flagMask && flagMask.Data.Length == file * file)
            {
                var voids = flagMask.Data.Span;
                for (int i = 0; i < voids.Length; i++)
                    if (voids[i] != 0) data[i] = VoidFlags;
            }
            lot = lot.WithChunkDataResized(Arry, id, shape.ToChunkData(data));
        }
        if (lot.Find(VoidMask, 1) is not null) lot = lot.WithoutChunk(VoidMask, 1);
        if (lot.Find(VoidMask, 2) is not null) lot = lot.WithoutChunk(VoidMask, 2);
        return MoveEngineChunks(lot, size, file, -origin);
    }

    // The ground floor's rooms (Arry 2). A lot leaves the tiles it does not use (past its size, and its last
    // row and column) with no room at all; on the larger grid those tiles and the town round the lot are
    // outdoors, as the lot's corner is, or lighting would treat them as dark rooms.
    private const ushort GroundRooms = 2;
    private const ushort GroundFlags = 8;

    // The lot's unused tiles (flags 0x20 alone) open to the sky like the ring round them; saved back as they were.
    private static IffFile MarkVoidOpenSky(IffFile lot, byte[] data, int size, int origin, int file)
    {
        var mask = new byte[file * file];
        for (int lx = 0; lx < file; lx++)
        for (int ly = 0; ly < file; ly++)
        {
            int at = (lx + origin) * size + ly + origin;
            if (data[at] != VoidFlags) continue;
            data[at] = OffLotFlags;
            mask[lx * file + ly] = 1;
        }
        return lot.WithAddedOrReplacedChunk(VoidMask, 2, mask, label: "open world void flags");
    }
    private static readonly ResourceType VoidMask = ResourceType.Parse("PBvd");

    private static byte[]? OutdoorRoom(LotArray rooms)
    {
        var corner = rooms.Element(0, 0);
        if (corner.ContainsAnyExcept((byte)0)) return corner.ToArray();
        var counts = new Dictionary<string, (int Count, byte[] Value)>();
        for (int x = 0; x < rooms.Rows; x++)
        for (int y = 0; y < rooms.Width; y++)
        {
            var e = rooms.Element(x, y);
            if (!e.ContainsAnyExcept((byte)0)) continue;
            string k = Convert.ToHexString(e);
            counts[k] = counts.TryGetValue(k, out var c) ? (c.Count + 1, c.Value) : (1, e.ToArray());
        }
        return counts.Count == 0 ? null : counts.Values.MaxBy(static c => c.Count).Value;
    }

    private static IffFile MarkVoidOutdoors(IffFile lot, byte[] data, int element, int size, int origin, int file, byte[] outdoor)
    {
        var mask = new byte[file * file];
        for (int x = 0; x < size; x++)
        for (int y = 0; y < size; y++)
        {
            var cell = data.AsSpan((x * size + y) * element, element);
            if (cell.ContainsAnyExcept((byte)0)) continue;
            outdoor.AsSpan(0, Math.Min(element, outdoor.Length)).CopyTo(cell);
            int lx = x - origin, ly = y - origin;
            if (lx >= 0 && ly >= 0 && lx < file && ly < file) mask[lx * file + ly] = 1;
        }
        return lot.WithAddedOrReplacedChunk(VoidMask, 1, mask, label: "open world void");
    }

    // The engine's own chunks (foundations PBFd, drawn roofs PBRf and their selection, ghost and erase marks)
    // keep tile coordinates of their own: they move with the lot too.
    private static readonly ResourceType Foundation = ResourceType.Parse("PBFd");
    private static readonly ResourceType[] RoofMarks = [ResourceType.Parse("PBRs"), ResourceType.Parse("PBRg"), ResourceType.Parse("PBRe")];
    private static readonly ResourceType Roofs = ResourceType.Parse("PBRf");

    private static IffFile MoveEngineChunks(IffFile lot, int from, int to, int shift)
    {
        foreach (var chunk in lot.OfType(Foundation).ToArray())
            if (RegridFoundation(chunk.Data.Span, from, to, shift) is { } moved)
                lot = lot.WithChunkDataResized(Foundation, chunk.Id, moved);

        foreach (var chunk in lot.OfType(Roofs).ToArray())
        {
            var data = chunk.Data.ToArray();
            if (data.Length < 4 || data[0] is not (1 or 2 or 3)) continue;
            int header = data[0] == 3 ? 6 : 4, entry = data[0] == 1 ? 8 : 14;
            int count = data[2] | (data[3] << 8);
            for (int i = 0; i < count && header + (i + 1) * entry <= data.Length; i++)
                MoveRoof(data, header + i * entry, shift);
            lot = lot.WithChunkDataResized(Roofs, chunk.Id, data);
        }

        foreach (var type in RoofMarks)
        foreach (var chunk in lot.OfType(type).ToArray())
        {
            var data = chunk.Data.ToArray();
            for (int at = 0; at + 7 <= data.Length; at += 7)
                MoveRoof(data, at, shift);
            lot = lot.WithChunkDataResized(type, chunk.Id, data);
        }
        return lot;
    }

    // A roof entry keeps its level, then its corner tile (x, y) as bytes.
    private static void MoveRoof(byte[] data, int at, int shift)
    {
        data[at + 1] = (byte)Math.Clamp(data[at + 1] + shift, 0, 255);
        data[at + 2] = (byte)Math.Clamp(data[at + 2] + shift, 0, 255);
    }

    // Foundation chunk: a version byte, then per-tile sections (tiles x*size+y): version 1 the tile kinds; 2 adds
    // heights and one pattern (2 bytes) a tile; 3 heights and a pattern for each side (8 bytes a tile).
    private static byte[]? RegridFoundation(ReadOnlySpan<byte> data, int from, int to, int shift)
    {
        if (data.Length < 1) return null;
        int[] sizes = data[0] switch { 1 => [1], 2 => [1, 1, 2], 3 => [1, 1, 8], _ => [] };
        int fromTiles = from * from, toTiles = to * to;
        if (sizes.Length == 0 || data.Length < 1 + fromTiles * sizes.Sum()) return null;
        var result = new byte[1 + toTiles * sizes.Sum()];
        result[0] = data[0];
        int src = 1, dst = 1;
        foreach (int element in sizes)
        {
            for (int x = 0; x < to; x++)
            for (int y = 0; y < to; y++)
            {
                int sx = x - shift, sy = y - shift;
                if (sx < 0 || sy < 0 || sx >= from || sy >= from) continue;
                data.Slice(src + (sx * from + sy) * element, element).CopyTo(result.AsSpan(dst + (x * to + y) * element, element));
            }
            src += fromTiles * element;
            dst += toTiles * element;
        }
        return result;
    }

    // What fills the ground round the lot, by array (null: carry on the lot's edge, as for terrain and grass).
    private static byte? FillFor(ushort id, LotArray array) => (id % 100) switch
    {
        1 or 11 or 3 or 12 => 0,                                  // floors, objects, walls
        // Rooms and the other per-tile arrays hold what stands on the lot's own tiles: copied out from the lot's
        // edge they made strips of the lot's rooms (and its pond, drive or street) run on across the town ring.
        // The ring is empty (void rooms become the outdoor room in MarkVoidOutdoors). Only the terrain heights
        // carry on from the edge.
        0 or 2 or 4 => 0,
        8 => id == 8 ? OffLotFlags : OpenSky,                     // tile flags
        9 or 10 => array.Element(0, 0)[0] == 0 ? (byte)0 : (byte)0xff, // pool, water: none
        _ => null,
    };

    // Fixed-point coordinates (16 per tile) between the saved lot and the world grid.
    public static int ToWorld(int fixedCoordinate) => fixedCoordinate + LotGrid.Origin * 16;
    public static int ToFile(int fixedCoordinate) => fixedCoordinate - LotGrid.Origin * 16;
}
