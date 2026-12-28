using SimsEngine.Formats;
using SimsSimulation;

namespace SimsEngine.Tests.E2E;

[Trait("Suite", "E2E")]
public sealed class BraidedRugTests
{
    [InstalledFact]
    public void BraidedRugHasContinuousRowsAtEveryZoomAndRotation()
    {
        var archive = FarArchive.Open(Path.Combine(E2EHarness.RequireGameDir(5), "ExpansionPack2", "ExpansionPack2.far"));
        var file = archive.ReadIff(archive.Entries.Single(e => e.Name.EndsWith("rugs2.iff", StringComparison.OrdinalIgnoreCase)));
        var parts = file.OfType(ResourceType.Objd).Select(chunk => Objd.Read(file, chunk))
            .Where(o => o[ObjdField.BaseGraphic] is >= 200 and <= 207).ToArray();
        Assert.Equal(6, parts.Length);
        for (int rotation = 0; rotation < 4; rotation++)
        for (int zoom = 1; zoom <= 3; zoom++)
        {
            var rows = new Dictionary<int, HashSet<int>>();
            foreach (var part in parts)
            {
                var group = DrawGroup.Read(file, file.Find(ResourceType.Dgrp, part[ObjdField.BaseGraphic])!);
                var sprite = Assert.Single(group.Images.Single(i => i.Direction == 1 << (rotation * 2) && i.Zoom == zoom).Sprites);
                var frame = SceneExporter.ReadDgrpPart(file, sprite, 0, null).Frame!;
                int x = part[ObjdField.SubIndex] >> 8, y = part[ObjdField.SubIndex] & 255;
                for (int turn = 0; turn < rotation; turn++) (x, y) = (-y, x);
                int left = (x - y) * (8 << zoom) + sprite.X;
                int top = (x + y) * (4 << zoom) + sprite.Y - frame.Height;
                for (int p = 0; p < frame.Alpha.Length; p++)
                {
                    if (frame.Alpha[p] < 8 || frame.Depth[p] == 255) continue;
                    int row = top + p / frame.Width, col = p % frame.Width;
                    if (!rows.TryGetValue(row, out var pixels)) rows[row] = pixels = [];
                    pixels.Add(left + ((sprite.Flags & 1) == 0 ? col : frame.Width - 1 - col));
                }
            }
            Assert.NotEmpty(rows);
            foreach (var (row, pixels) in rows)
                Assert.True(pixels.Max() - pixels.Min() + 1 == pixels.Count, $"Hole at rotation {rotation}, zoom {zoom}, row {row}");
        }
    }
}
