using System.Buffers.Binary;
using System.Text.Json;
using SimsEngine.Content;
using SimsEngine.Formats;
using SimsSDL.Core;
using SimsSimulation;

namespace SimsEngine.Tests;

public class CatalogThumbnailAntialiasingTests
{
    private static byte[] PaletteBytes(byte red, byte green, byte blue) =>
        new ChunkBuilder().U32(1).U32(1).U32(0).U32(0).Raw([red, green, blue]).ToArray();

    private static byte[] SpriteWithTransparentBorder(ushort palette) =>
        new ChunkBuilder().U32(1000).U32(1).U32(palette).U32(16)
            .U16(3).U16(1).U32(1).U16(palette).U16(255).S16(0).S16(0)
            .U16(0).U16(0x6001).U16(0xC001).U8(0).U8(0).U16(0xA000).ToArray();

    [Fact]
    public void ObjectPreviewUsesTheSpritesHighPaletteIdEvenWhenPaletteZeroExists()
    {
        var group = new ChunkBuilder().S16(20004).U32(1).U32(1).U32(3).U32(1)
            .U32(128).U32(0).S32(0).S32(0).F32(0).U32(0).F32(0).F32(0);
        var file = new IffFile(ChunkBuilder.File(
            ("PALT", 0, PaletteBytes(160, 90, 30)),
            ("PALT", 1000, PaletteBytes(45, 120, 35)),
            ("SPR2", 128, SpriteWithTransparentBorder(1000)),
            ("DGRP", 100, group.ToArray())), "shrub.iff");

        var preview = ObjectCatalog.RenderGroups(file, [(file.Find(ResourceType.Dgrp, 100)!, 0, 0)], 0, 3, true);

        Assert.NotNull(preview);
        Assert.Equal([0, 0, 0, 0, 45, 120, 35, 255, 0, 0, 0, 0], preview.Value.Canvas);
    }

    [Fact]
    public void CarpetPreviewAndBothThumbnailStatesKeepPinkPixelsAndTransparentBorders()
    {
        var root = Directory.CreateTempSubdirectory();
        try
        {
            var data = root.CreateSubdirectory("GameData");
            var floors = data.CreateSubdirectory("Floors");
            File.WriteAllBytes(Path.Combine(data.FullName, "Build.iff"), new ChunkBuilder().S16(-3).S16(0).FileBytes("STR#", 0x82));
            File.WriteAllBytes(Path.Combine(floors.FullName, "pink.flr"), ChunkBuilder.File(
                ("PALT", 0, PaletteBytes(210, 56, 190)), ("SPR2", 513, SpriteWithTransparentBorder(0))));

            var page = JsonSerializer.SerializeToElement(FloorCatalogPage.Page(root.FullName, 1, 0, 10, root.FullName));
            var item = Assert.Single(page.GetProperty("items").EnumerateArray());
            foreach (var field in new[] { "icon", "preview" })
            {
                var name = item.GetProperty(field).GetProperty("file").GetString()!;
                var bitmap = new SimsBitmap(File.ReadAllBytes(Path.Combine(root.FullName, name)));
                var pixels = SpritePixels.PremultipliedSRGB(bitmap.Rgba, removeMagenta: !bitmap.HasAlpha);
                var visible = Enumerable.Range(0, pixels.Length / 4).Where(i => pixels[i * 4 + 3] != 0);
                Assert.Equal(field == "icon" ? [18 * 74 + 18, 18 * 74 + 55] : new[] { 1 }, visible);
            }
        }
        finally
        {
            root.Delete(true);
        }
    }

    private static byte[] Make32BitBmp(int width, int height, (byte R, byte G, byte B, byte A)[] pixels)
    {
        var data = new byte[54 + width * height * 4];
        data[0] = (byte)'B';
        data[1] = (byte)'M';
        BinaryPrimitives.WriteInt32LittleEndian(data.AsSpan(2), data.Length);
        BinaryPrimitives.WriteInt32LittleEndian(data.AsSpan(10), 54);
        BinaryPrimitives.WriteInt32LittleEndian(data.AsSpan(14), 40);
        BinaryPrimitives.WriteInt32LittleEndian(data.AsSpan(18), width);
        BinaryPrimitives.WriteInt32LittleEndian(data.AsSpan(22), -height);
        BinaryPrimitives.WriteUInt16LittleEndian(data.AsSpan(26), 1);
        BinaryPrimitives.WriteUInt16LittleEndian(data.AsSpan(28), 32);
        BinaryPrimitives.WriteInt32LittleEndian(data.AsSpan(34), width * height * 4);
        for (int i = 0; i < pixels.Length; i++)
        {
            int off = 54 + i * 4;
            data[off] = pixels[i].B;
            data[off + 1] = pixels[i].G;
            data[off + 2] = pixels[i].R;
            data[off + 3] = pixels[i].A;
        }
        return data;
    }

    [Fact]
    public void SimsBitmap_32BitRgba_PreservesSemiTransparentAlphaAndSetsHasAlpha()
    {
        var bmpBytes = Make32BitBmp(2, 2, [
            (0, 0, 0, 0),
            (200, 100, 50, 128),
            (255, 0, 255, 255),
            (40, 80, 120, 255),
        ]);

        var bitmap = new SimsBitmap(bmpBytes);
        Assert.True(bitmap.HasAlpha);
        Assert.Equal(0, bitmap.Rgba[3]);
        Assert.Equal(128, bitmap.Rgba[7]);
        Assert.Equal(255, bitmap.Rgba[11]);
        Assert.Equal(255, bitmap.Rgba[15]);
    }

    [Fact]
    public void SimsBitmap_32BitLegacyZeroOrOpaqueAlpha_KeepsHasAlphaFalse()
    {
        var legacyBgrx = new SimsBitmap(Make32BitBmp(2, 1, [
            (10, 20, 30, 0),
            (40, 50, 60, 0),
        ]));
        Assert.False(legacyBgrx.HasAlpha);
        Assert.Equal(255, legacyBgrx.Rgba[3]);
        Assert.Equal(255, legacyBgrx.Rgba[7]);

        var colorKeyed = new SimsBitmap(Make32BitBmp(2, 1, [
            (255, 0, 255, 255),
            (10, 20, 30, 255),
        ]));
        Assert.False(colorKeyed.HasAlpha);
        Assert.Equal(255, colorKeyed.Rgba[3]);
        Assert.Equal(255, colorKeyed.Rgba[7]);
    }

    [InstalledFact]
    public void ObjectCatalog_RenderedPreview_ProducesAntialiasedAlphaWithTransparentBorder()
    {
        var gameDir = SimsEngine.Tests.E2E.E2EHarness.RequireGameDir();

        var registry = ObjectRegistry.Scan(gameDir);

        byte[]? previewBmp = null;
        foreach (var entry in registry.Entries)
        {
            if (entry.Definition[SimsEngine.Formats.ObjdField.FunctionSort] == 0) continue;
            var candidate = SimsSimulation.ObjectCatalog.RenderedIcon(entry);
            if (candidate is null) continue;
            var decoded = new SimsBitmap(candidate);
            if (!decoded.HasAlpha) continue;
            bool hasSemiTransparent = false;
            for (int i = 3; i < decoded.Rgba.Length; i += 4)
            {
                if (decoded.Rgba[i] is > 0 and < 255)
                {
                    hasSemiTransparent = true;
                    break;
                }
            }
            if (hasSemiTransparent)
            {
                previewBmp = candidate;
                break;
            }
        }

        Assert.NotNull(previewBmp);
        var bmp = new SimsBitmap(previewBmp!);
        Assert.True(bmp.HasAlpha);
        // 1px transparent border around the rendered object prevents CLAMP_TO_EDGE clipping.
        for (int x = 0; x < bmp.Width; x++)
        {
            Assert.Equal(0, bmp.Rgba[x * 4 + 3]);
            Assert.Equal(0, bmp.Rgba[((bmp.Height - 1) * bmp.Width + x) * 4 + 3]);
        }
        for (int y = 0; y < bmp.Height; y++)
        {
            Assert.Equal(0, bmp.Rgba[y * bmp.Width * 4 + 3]);
            Assert.Equal(0, bmp.Rgba[(y * bmp.Width + bmp.Width - 1) * 4 + 3]);
        }
    }
}
