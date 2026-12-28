using System.Buffers.Binary;
using SimsEngine.Formats;
using SimsEngine.Simulation;

namespace SimsEngine.Content;

internal static class ObjectVariant
{
    internal static IffFile? Resolve(IffFile file, IffChunk link, IReadOnlyDictionary<uint, ObjectEntry> objects)
    {
        var data = link.Data.Span;
        if (data.Length is not (10 or 12 or 14 or 16) || !objects.TryGetValue(BinaryPrimitives.ReadUInt32LittleEndian(data), out var source) ||
            source.Scan is ObjectScan.Downloads or ObjectScan.People or ObjectScan.UserObjects ||
            source.Definition[ObjdField.MasterId] != 0) return null;
        var guid = BinaryPrimitives.ReadUInt32LittleEndian(data[4..]);
        if (guid == 0 || objects.ContainsKey(guid)) return null;
        var fields = source.Chunk.Data.ToArray();
        if (fields.Length < 2 * ((int)ObjdField.Price + 1)) return null;
        data[4..8].CopyTo(fields.AsSpan(2 * (int)ObjdField.Guid1));
        data[8..10].CopyTo(fields.AsSpan(2 * (int)ObjdField.Price));
        if (data.Length >= 12)
        {
            var count = BinaryPrimitives.ReadUInt16LittleEndian(data[10..]);
            var first = (ushort)source.Definition[ObjdField.BaseGraphic];
            if (count < source.Definition[ObjdField.NumGraphics] || count > short.MaxValue ||
                first + count > ushort.MaxValue + 1 ||
                Enumerable.Range(first, count).Any(id => file.Find(ResourceType.Dgrp, (ushort)id) == null)) return null;
            data[10..12].CopyTo(fields.AsSpan(2 * (int)ObjdField.NumGraphics));
        }
        if (data.Length >= 14)
        {
            if (data[12] == 0 || data[13] == 0 || fields.Length < 2 * ((int)ObjdField.FunctionSubsort + 1)) return null;
            fields[2 * (int)ObjdField.FunctionFlags] = data[12];
            fields[2 * (int)ObjdField.FunctionSubsort] = data[13];
        }
        if (data.Length == 16)
        {
            var slots = BinaryPrimitives.ReadUInt16LittleEndian(data[14..]);
            if (slots is < 8 or > 64 || slots < source.Definition[ObjdField.NumAttributes] ||
                fields.Length < 2 * ((int)ObjdField.NumAttributes + 1)) return null;
            data[14..16].CopyTo(fields.AsSpan(2 * (int)ObjdField.NumAttributes));
        }
        if (file.Find(ResourceType.Parse("PHGT"), 1) is { } heights &&
            (heights.Data.Length != 2 || BinaryPrimitives.ReadUInt16LittleEndian(heights.Data.Span) == 0 ||
             file.Find(ResourceType.Parse("PTIL"), 1) != null)) return null;
        if (file.Find(ResourceType.Parse("PFTP"), 1) is { } footprint)
        {
            if (footprint.Data.Length != 2 || (BinaryPrimitives.ReadUInt16LittleEndian(footprint.Data.Span) & 0x8888) != 0 ||
                fields.Length < 2 * ((int)ObjdField.FootprintMask + 1) ||
                file.Find(ResourceType.Parse("PTIL"), 1) != null) return null;
            footprint.Data.Span.CopyTo(fields.AsSpan(2 * (int)ObjdField.FootprintMask));
        }
        var art = file.Chunks.Where(c => c.Type == ResourceType.Dgrp || c.Type == ResourceType.Spr2 ||
            c.Type == ResourceType.Parse("PHGT") && c.Id == 1 ||
            c.Type == ResourceType.Palt || c.Type == ResourceType.Bmp || c.Type == ResourceType.Ctss);
        var parent = BinaryPrimitives.ReadUInt32LittleEndian(data);
        IffChunk Localize(IffChunk chunk)
        {
            if (chunk.Type != ResourceType.Bhav) return chunk;
            var tree = Bhav.Read(source.File, chunk);
            byte[]? copy = null;
            for (var index = 0; index < tree.Instructions.Count; index++)
            {
                var instruction = tree.Instructions[index];
                var operand = instruction.Operand.AsSpan();
                if (instruction.Opcode != (ushort)Primitive.TestObjectType || operand[6] != (byte)DataOwner.My ||
                    BinaryPrimitives.ReadInt16LittleEndian(operand[4..]) != (short)ObjectData.ObjectId ||
                    BinaryPrimitives.ReadUInt32LittleEndian(operand) != parent) continue;
                copy ??= chunk.Data.ToArray();
                var offset = copy.Length - tree.TrailingBytes - 12 * (tree.Instructions.Count - index) + 4;
                BinaryPrimitives.WriteUInt32LittleEndian(copy.AsSpan(offset), guid);
            }
            return copy == null ? chunk : chunk with { Data = copy };
        }
        var behavior = source.File.Chunks.Where(c => c.Type == ResourceType.Bhav || c.Type == ResourceType.Bcon ||
            c.Type == ResourceType.Str || c.Type == ResourceType.Slot || c.Type == ResourceType.Glob ||
            c.Type == ResourceType.Ttab || c.Type == ResourceType.Ttas || c.Type == ResourceType.Fwav ||
            c.Type == ResourceType.Objf && c.Id == source.Chunk.Id).Select(Localize);
        if (file.Find(ResourceType.Parse("PDIN"), 1) is { } surface)
        {
            if (surface.Data.Length != 4 || !objects.TryGetValue(BinaryPrimitives.ReadUInt32LittleEndian(surface.Data.Span), out var donor) ||
                donor.Scan is ObjectScan.Downloads or ObjectScan.People or ObjectScan.UserObjects ||
                donor.Definition[ObjdField.Type] != 4 || fields.Length < 2 * ((int)ObjdField.SlotsId + 1) ||
                donor.File.Find(ResourceType.Slot, (ushort)donor.Definition[ObjdField.SlotsId]) is not { } slots) return null;
            BinaryPrimitives.WriteUInt16LittleEndian(fields.AsSpan(2 * (int)ObjdField.SlotsId), slots.Id);
            if (donor.File.Find(ResourceType.Objf, donor.Chunk.Id) is not { } dining ||
                donor.File.Find(ResourceType.Bcon, 4096) is not { } tuning ||
                donor.File.Chunks.Any(c => c.Type == ResourceType.Bhav && c.Id >= 6144)) return null;
            var entries = Objf.Read(donor.File, dining).Functions;
            if (entries.Count <= 25 || entries[25].Action == 0) return null;
            var table = dining.Data.ToArray();
            static ushort Move(ushort id) => id is >= 4096 and < 6144 ? (ushort)(id + 2048) : id;
            for (var i = 0; i < entries.Count; i++)
            {
                BinaryPrimitives.WriteUInt16LittleEndian(table.AsSpan(16 + 4 * i), Move(entries[i].Guard));
                BinaryPrimitives.WriteUInt16LittleEndian(table.AsSpan(18 + 4 * i), Move(entries[i].Action));
            }
            var merged = behavior.Where(c => c.Type != ResourceType.Slot && c.Type != ResourceType.Objf &&
                (c.Type != ResourceType.Bcon || c.Id != tuning.Id)).ToList();
            merged.Add(dining with { Id = source.Chunk.Id, Data = table });
            merged.AddRange([slots, surface, tuning]);
            foreach (var script in donor.File.Chunks.Where(c => c.Type == ResourceType.Bhav))
            {
                if (script.Id < 4096 || merged.Any(c => c.Type == ResourceType.Bhav && c.Id == Move(script.Id))) return null;
                var tree = Bhav.Read(donor.File, script);
                var bytes = script.Data.ToArray();
                for (int j = 0; j < tree.Instructions.Count; j++)
                {
                    var offset = bytes.Length - tree.TrailingBytes - 12 * (tree.Instructions.Count - j);
                    BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(offset), Move(tree.Instructions[j].Opcode));
                }
                merged.Add(script with { Id = Move(script.Id), Data = bytes });
            }
            behavior = merged;
        }
        if (file.Find(ResourceType.Parse("PTIL"), 1) is { } layout)
            return ExpandLayout(file, layout, source, fields, guid, link.Label, objects, behavior, art);
        return file.Rebuild([source.Chunk with { Data = fields, Label = link.Label }, .. behavior, .. art]);
    }

    private static IffFile? ExpandLayout(IffFile file, IffChunk layout, ObjectEntry source, byte[] master,
        uint guid, string name, IReadOnlyDictionary<uint, ObjectEntry> objects, IEnumerable<IffChunk> behavior,
        IEnumerable<IffChunk> art)
    {
        if (layout.Data.Length is < 16 or > 512 || layout.Data.Length % 8 != 0 ||
            master.Length < 2 * ((int)ObjdField.MtLeadObject + 1) || source.Definition[ObjdField.Type] is not (1 or 4)) return null;
        static void Set(byte[] data, ObjdField field, ushort value) =>
            BinaryPrimitives.WriteUInt16LittleEndian(data.AsSpan(2 * (int)field), value);
        var count = BinaryPrimitives.ReadUInt16LittleEndian(master.AsSpan(2 * (int)ObjdField.NumGraphics));
        var ids = new HashSet<uint> { guid };
        var used = new HashSet<ushort>();
        var chunks = behavior.Concat(art).ToList();
        var functions = chunks.FirstOrDefault(c => c.Type == ResourceType.Objf && c.Id == source.Chunk.Id);
        Set(master, ObjdField.MasterId, 1);
        Set(master, ObjdField.SubIndex, ushort.MaxValue);
        chunks.Add(source.Chunk with { Data = master, Label = name });
        for (int i = 0; i < layout.Data.Length / 8; i++)
        {
            var row = layout.Data.Span.Slice(i * 8, 8);
            var part = BinaryPrimitives.ReadUInt32LittleEndian(row);
            var offset = (ushort)((row[4] << 8) | row[5]);
            var first = BinaryPrimitives.ReadUInt16LittleEndian(row[6..]);
            if (part == 0 || objects.ContainsKey(part) || !ids.Add(part) || row[4] > 127 || row[5] > 127 ||
                !used.Add(offset) || i == 0 && offset != 0 || first == 0 || first + count > ushort.MaxValue + 1 ||
                Enumerable.Range(first, count).Any(g => file.Find(ResourceType.Dgrp, (ushort)g) == null)) return null;
            var fields = master.ToArray();
            Set(fields, ObjdField.SubIndex, offset);
            Set(fields, ObjdField.MtLeadObject, (ushort)(i == 0 ? 1 : 0));
            Set(fields, ObjdField.BaseGraphic, first);
            Set(fields, ObjdField.InteractionGroup, 0);
            row[..4].CopyTo(fields.AsSpan(2 * (int)ObjdField.Guid1));
            var id = (ushort)(i + 1 >= source.Chunk.Id ? i + 2 : i + 1);
            chunks.Add(source.Chunk with { Data = fields, Id = id, Label = name });
            if (functions != null) chunks.Add(functions with { Id = id });
        }
        return file.Rebuild(chunks);
    }
}
