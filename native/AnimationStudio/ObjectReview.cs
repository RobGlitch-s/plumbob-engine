using System.Buffers.Binary;
using System.Text.Json;
using SimsEngine.Formats;
using SimsSimulation;

namespace AnimationStudio;

internal static class ObjectReview
{
    private static string DefaultLayout(IffFile file, ushort first)
    {
        if (file.Find(ResourceType.Parse("PTIL"), 1) is { } layout)
        {
            if (layout.Data.Length is < 16 or > 512 || layout.Data.Length % 8 != 0)
                throw new InvalidDataException("Invalid linked object tile layout.");
            var groups = new List<string>();
            for (var i = 0; i < layout.Data.Length; i += 8)
            {
                var row = layout.Data.Span.Slice(i, 8);
                groups.Add($"{BinaryPrimitives.ReadUInt16LittleEndian(row[6..])}:{row[4]}:{row[5]}");
            }
            return string.Join(",", groups);
        }

        var parts = file.OfType(ResourceType.Objd).Select(chunk => Objd.Read(file, chunk))
            .Where(d => d[ObjdField.MasterId] != 0 && d[ObjdField.SubIndex] != ushort.MaxValue &&
                        d[ObjdField.NumGraphics] != 0).ToArray();
        if (parts.Length == 0) return first.ToString();
        var masters = parts.Select(d => d[ObjdField.MasterId]).Distinct().ToArray();
        if (masters.Length != 1)
            throw new InvalidDataException("Multiple tile layouts. Select the draw groups and tile positions explicitly.");
        return string.Join(",", parts.OrderBy(d => d[ObjdField.SubIndex]).Select(d =>
        {
            var offset = d[ObjdField.SubIndex];
            return $"{d[ObjdField.BaseGraphic]}:{unchecked((short)offset) >> 8}:{offset & 255}";
        }));
    }

    internal static void Export(string game, string directory, string candidate, string reference, string? groups, string? referenceGroups)
    {
        Directory.CreateDirectory(directory);
        var original = new IffFile(new ObjectAuthor.Templates(game).Read(reference), reference);
        var data = new
        {
            reference = Views(original, "installed", reference, referenceGroups),
            candidate = Views(IffFile.Open(candidate), "candidate", Path.GetFileName(candidate), groups)
        };
        File.WriteAllText(Path.Combine(directory, "objects.json"), JsonSerializer.Serialize(data));

        object Views(IffFile file, string label, string name, string? selection)
        {
            var available = file.OfType(ResourceType.Dgrp).Select(chunk => chunk.Id).Order().ToArray();
            if (available.Length == 0) throw new InvalidDataException($"No draw groups in {name}.");
            selection ??= DefaultLayout(file, available[0]);
            var tiles = selection.Split(',').Select((part, i) =>
            {
                var fields = part.Split(':');
                if (fields.Length is not (1 or 3)) throw new ArgumentException("Use group or group:x:y for each tile.");
                var id = ushort.Parse(fields[0]);
                var chunk = file.Find(ResourceType.Dgrp, id)
                    ?? throw new InvalidDataException($"No group {id} in {name}. Available groups include {string.Join(", ", available.Take(32))}.");
                return (chunk, x: fields.Length == 1 ? i : sbyte.Parse(fields[1]), y: fields.Length == 1 ? 0 : sbyte.Parse(fields[2]));
            }).ToArray();
            var frames = new List<object>();
            foreach (int d in new[] { 0, 2, 4, 6 })
            foreach (int zoom in new[] { 3, 2, 1 })
            {
                var parts = tiles.Select(t => d switch
                {
                    0 => (t.chunk, t.x, t.y),
                    2 => (t.chunk, -t.y, t.x),
                    4 => (t.chunk, -t.x, -t.y),
                    _ => (t.chunk, t.y, -t.x)
                }).ToArray();
                var (width, height, canvas) = ObjectCatalog.RenderGroups(file, parts, d, zoom, true)
                    ?? throw new InvalidDataException($"No usable layers for {name}.");
                var values = new List<int>();
                for (int p = 0; p < canvas.Length; p += 4)
                    if (canvas[p + 3] >= 128)
                        values.Add((54 * canvas[p] + 183 * canvas[p + 1] + 19 * canvas[p + 2]) >> 8);
                if (values.Count == 0) throw new InvalidDataException($"Transparent view in {name}.");
                values.Sort();
                var image = $"{label}-{d}-{zoom}.png";
                File.WriteAllBytes(Path.Combine(directory, image), SpriteArt.WritePng(width, height, canvas, false));
                frames.Add(new { direction = 1 << d, zoom, width, height, image,
                    low = values[values.Count / 10], high = values[values.Count * 9 / 10] });
            }
            return new { name, groups = selection, available, frames };
        }
    }
}
