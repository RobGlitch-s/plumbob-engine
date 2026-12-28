using System.Buffers.Binary;
using SimsEngine.Formats;

namespace SimsEngine.Simulation;

public sealed partial class SimulationWorld
{
    private static readonly ResourceType RecolourChunk = ResourceType.Parse("PClr");
    private const int LegacyRecordSize = 14, RecolourRecordSize = 22;

    private IffFile WriteRecolours(IffFile lot, IEnumerable<short> savedIds)
    {
        using var buffer = new MemoryStream();
        using var writer = new BinaryWriter(buffer);
        foreach (short id in savedIds)
        {
            if (ObjectById(id) is not { } item || item.Recolour == 0 || item is XPerson) continue;
            writer.Write(id);
            writer.Write(ObjectGuid(item));
            writer.Write((ulong)item.Recolour);
            writer.Write((ulong)(item.Recolour >> 64));
        }
        if (lot.Find(RecolourChunk, 1) is not null) lot = lot.WithoutChunk(RecolourChunk, 1);
        if (buffer.Length == 0)
            return lot.Find(RecolourChunk, 2) is null ? lot : lot.WithoutChunk(RecolourChunk, 2);
        return lot.WithAddedOrReplacedChunk(RecolourChunk, 2, buffer.ToArray(), label: "Plumbob Engine object colours");
    }

    internal void ReadRecolours(IffFile lot)
    {
        var chunk = lot.Find(RecolourChunk, 2) ?? lot.Find(RecolourChunk, 1);
        if (chunk is null) return;
        int stride = chunk.Id == 1 ? LegacyRecordSize : RecolourRecordSize;
        if (chunk.Data.Length % stride != 0) return;
        for (var data = chunk.Data.Span; !data.IsEmpty; data = data[stride..])
        {
            short id = BinaryPrimitives.ReadInt16LittleEndian(data);
            uint guid = BinaryPrimitives.ReadUInt32LittleEndian(data[2..]);
            UInt128 colour = chunk.Id == 1 ? BinaryPrimitives.ReadUInt64LittleEndian(data[6..])
                : BinaryPrimitives.ReadUInt128LittleEndian(data[6..]);
            if (ObjectById(id) is { } item && item is not XPerson && ObjectGuid(item) == guid)
                item.Recolour = colour;
        }
    }
}
