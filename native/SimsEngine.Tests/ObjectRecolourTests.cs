using SimsEngine.Simulation;
using SimsEngine.Formats;
using SimsSDL.Core;
using SimsEngine.Tests.E2E;
using SimsSDL.UI;

namespace SimsEngine.Tests;

[Collection("Neighborhoods")]
public sealed class ObjectRecolourTests
{
    [Fact]
    public void StockFinishStaysWithTheHeldItemAndResetsOnNextSelection()
    {
        var selection = new BuySelection();
        selection.ChooseCatalog(0x73d6180d);
        var original = selection.Target;
        selection.ChooseFinish(2);
        selection.Rotate(1);
        Assert.NotEqual(original, selection.Target);
        Assert.Equal(2, selection.Target?.Finish);
        selection.ChooseCatalog(0xd73d1f82);
        Assert.Equal(0, selection.Target?.Finish);
        Assert.Null(StockFinishes.Find(0xdeadbeef));
        selection.ChooseCatalog(0x835ba084);
        selection.ChooseFinish(2);
        selection.ChooseFinish(4);
        Assert.Equal(2, selection.Target?.Finish);
        Assert.Null(StockFinishes.Find(0xb79f3182));
        foreach (var originalOnly in new uint[] { 0x94d2df9d, 0x9c223167, 0x3d1f6466, 0x2768de7d, 0xbf51b5f3 })
        {
            Assert.Null(StockFinishes.Find(originalOnly));
            selection.ChooseCatalog(originalOnly);
            selection.ChooseFinish(1);
            Assert.Equal(0, selection.Target?.Finish);
        }
        foreach (int count in Enumerable.Range(1, 4))
        foreach (int width in new[] { 640, 800, 1160, 1920 })
        {
            var canvas = new CGSize(width, 600);
            foreach (double anchor in new[] { 242.0, 437.0, width - 49.0 })
            {
                var rect = OriginalCatalogPopup.FinishRow(canvas, anchor, count);
                Assert.Equal(32 * (count + 1), rect.Width);
                Assert.InRange(anchor, rect.MinX, rect.MaxX);
                Assert.InRange(rect.MaxX, 0, width);
                Assert.Equal(500, rect.MaxY);
            }
        }
    }

    [Fact]
    public void EdgeSmoothingBlendsPaintOnlyAcrossSimilarVisibleMaterials()
    {
        byte[] source = Enumerable.Range(0, 25).SelectMany(i =>
            new byte[] { 70, (byte)(i == 12 ? 94 : 80), 90, 255 }).ToArray();
        var depth = new byte[25];
        var slots = Enumerable.Range(0, 25).Select(i => (byte)(i % 5 > 2 ? 1 : 0)).ToArray();
        var material = new MaterialFinish(source, 5, depth, new(() => MaterialFinish.Palette.Learn([source])), 0, 0);
        byte[] Smoothed()
        {
            var pixels = source.ToArray();
            for (int i = 0; i < slots.Length; i++)
                if (i % 5 <= 2)
                    for (int c = 0; c < 3; c++) pixels[4 * i + c] += 100;
            material.SmoothMaterialEdges(slots, pixels);
            return pixels;
        }
        var blended = Smoothed();
        Assert.InRange(blended[4 * 12], 140, 165);
        Assert.Equal(24, blended[4 * 12 + 1] - blended[4 * 12]);
        Assert.Equal(170, blended[4 * 11]);
        Assert.Equal(70, blended[4 * 13]);
        depth[12] = 90;
        Assert.Equal(170, Smoothed()[4 * 12]);
        depth[12] = 0;
        foreach (int i in new[] { 8, 13, 18 }) slots[i] = byte.MaxValue;
        Assert.Equal(170, Smoothed()[4 * 12]);
        foreach (int i in new[] { 8, 13, 18 })
        {
            slots[i] = 1;
            source[4 * i + 3] = 0;
        }
        Assert.Equal(170, Smoothed()[4 * 12]);
        foreach (int i in new[] { 8, 13, 18 })
        {
            source[4 * i + 3] = 255;
            source[4 * i + 2] = 255;
        }
        Assert.Equal(170, Smoothed()[4 * 12]);
    }

    [Theory]
    [InlineData(0x9be0e2bfu)]
    [InlineData(0x4ef4ea16u)]
    public void ManualStripePaintBlendsAtTheBoundaryAndLeavesFeetAlone(uint guid)
    {
        byte[] source = [140,140,123,255, 140,140,123,255, 140,140,123,255,
                         189,189,132,255, 189,189,132,255, 189,189,132,255, 78,38,22,255];
        var finish = new MaterialFinish(source, 7, null, new(() => MaterialFinish.Palette.Learn([source], guid)), 0, 0);
        var dark = finish.Render(MaterialFinish.Paint(0, Colour("Rich teal"), 0));
        var pale = finish.Render(MaterialFinish.Paint(0, Colour("Rich rose"), 1));
        Assert.True(dark[12] < source[12] && pale[8] < source[8]);
        Assert.Equal(source.AsSpan(16), dark.AsSpan(16));
        Assert.Equal(source.AsSpan(0, 8), pale.AsSpan(0, 8));
        Assert.Equal(source.AsSpan(24), pale.AsSpan(24));
    }

    [Fact]
    public void LightOakPreservesTheDeskFaceShadowAcrossMatchingGrain()
    {
        var source = Enumerable.Repeat(new byte[] { 84, 42, 22, 255 }, 6).SelectMany(p => p).ToArray();
        var palette = new Lazy<MaterialFinish.Palette>(() => MaterialFinish.Palette.Learn([source], 0xd9a73952));
        var desk = new MaterialFinish(source, 2, [170,150,168,151,167,152], palette, 100, 0);
        var oak = desk.Render(MaterialFinish.Paint(0, Colour("Light oak"), 0));
        Assert.InRange(oak[9] - oak[13], 20, 60);
    }

    [InstalledFact]
    public void PaleOakRetainsTheShadowUnderTheDoubleSleeperQuilt()
    {
        var registry = SimsEngine.Content.ObjectRegistry.Scan(E2EHarness.RequireGameDir());
        var bed = registry.Find(0x3089d8d2)!;
        var (width, _, pixels) = ObjectCatalog.RenderWallObject(bed)!.Value;
        var finish = new MaterialFinish(pixels, width, null, SceneExporter.FinishPalette(bed), 0, 0);
        var painted = finish.Render(MaterialFinish.Paint(MaterialFinish.Paint(0, Colour("Rich cocoa"), 1), Colour("Pale oak"), 0));
        int Brightness(int x, int y)
        {
            int i = 4 * (width * y + x);
            return (int)Math.Round(.2126 * painted[i] + .7152 * painted[i + 1] + .0722 * painted[i + 2]);
        }
        int Median(int x, int y) => Enumerable.Range(0, 121)
            .Select(i => Brightness(x + i % 11, y + i / 11)).Order().ElementAt(60);

        int foot = Median(22, 144), head = Median(171, 45);
        Assert.InRange(foot, 138, 158);
        Assert.InRange(head, 214, 235);
        Assert.True(head - foot >= 65);
    }

    [InstalledFact]
    public void PaleVinylRetainsGrainAcrossSunlitAndShadedPanels()
    {
        var registry = SimsEngine.Content.ObjectRegistry.Scan(E2EHarness.RequireGameDir());
        var loveseat = registry.Find(0x9082401f)!;
        var (width, _, pixels) = ObjectCatalog.RenderWallObject(loveseat)!.Value;
        var finish = new MaterialFinish(pixels, width, null, SceneExporter.FinishPalette(loveseat), 0, 0);
        double Range(byte[] data, int start, int end, int offset)
        {
            var levels = (from x in Enumerable.Range(start, end - start)
                          from y in Enumerable.Range(x / 2 + offset, 15)
                          let i = 4 * (y * width + x)
                          select .213 * data[i] + .715 * data[i + 1] + .072 * data[i + 2]).Order().ToArray();
            return levels[19 * levels.Length / 20] - levels[levels.Length / 20];
        }
        foreach (var (vinyl, frame) in new[] { ("Soft jade", "Walnut"), ("Honey", "Deep grey") })
        {
            var painted = finish.Render(MaterialFinish.Paint(MaterialFinish.Paint(0, Colour(vinyl), 0), Colour(frame), 1));
            double seat = Range(painted, 36, 106, 35);
            double back = Range(painted, 53, 130, 2);
            Assert.InRange(seat / Range(pixels, 36, 106, 35), .8, 1.4);
            Assert.InRange(back / Range(pixels, 53, 130, 2), .8, 1.9);
            Assert.True(back < 1.9 * seat);
        }
    }

    [InstalledFact]
    public void StockFinishesTargetTheCurvedCabinetAndWovenQuilt()
    {
        var registry = SimsEngine.Content.ObjectRegistry.Scan(E2EHarness.RequireGameDir());
        int count = 0;
        foreach (var entry in registry.ByGuid.Values)
        {
            if (StockFinishes.Find(entry.Guid) is not { } set) continue;
            count++;
            Assert.Equal(3, set.Count);
            Assert.Equal(set.Count, set.Swatches.Distinct().Count());
            Assert.All(set.Swatches, index => Assert.InRange(index, 0, FinishPalette.Colours.Length - 2));
            var model = SceneExporter.FinishPalette(entry).Value;
            Assert.All(set.Slots, slot => Assert.InRange(slot, 0, model.Brocade ? 5 : model.Samples.Length - 1));
            if (StockFinishes.LinkedShades(entry.Guid) is { } bands)
            {
                Assert.Equal(bands, model.Linked);
                Assert.Contains(bands[0], set.Slots);
                Assert.All(bands.Skip(1), slot => Assert.DoesNotContain(slot, set.Slots));
            }
            Assert.Equal(set.Slots.Length > 1, set.Accents != null);
            Assert.Equal(set.Count, Enumerable.Range(1, set.Count).Select(set.Paint).Distinct().Count());
        }
        Assert.Equal(StockFinishes.ObjectCount, count);
        MaterialFinish Sprite(uint guid, ushort id, int frameIndex, out byte[] rgba)
        {
            var entry = registry.Find(guid)!;
            var file = entry.File;
            var sprite = DepthSprite.Read(file, file.Find(ResourceType.Spr2, id)!);
            var frame = sprite.Frames[frameIndex];
            var colours = Palette.Read(file, file.Find(ResourceType.Palt, (ushort)sprite.PaletteId)!).Colors;
            rgba = new byte[frame.Width * frame.Height * 4];
            for (int i = 0; i < frame.Indices.Length; i++)
            {
                var c = colours[frame.Indices[i]];
                rgba[4 * i] = c.Red;
                rgba[4 * i + 1] = c.Green;
                rgba[4 * i + 2] = c.Blue;
                rgba[4 * i + 3] = (byte)(frame.Alpha[i] * 255 / 31);
            }
            return new(rgba, frame.Width, frame.Depth, SceneExporter.FinishPalette(entry), id, 0);
        }

        var honeySeat = MaterialFinish.Paint(0, Colour("Soft honey"), 1);
        for (int zoom = 0; zoom < 3; zoom++)
        {
            var back = Sprite(0x7c21272e, 100, 2 * zoom, out var wood);
            Assert.Equal(wood, back.Render(honeySeat));
            var bolster = Sprite(0x7c21272e, 101, 2 * zoom, out _);
            int width = zoom == 2 ? 21 : 80 >> zoom;
            Assert.Equal(1, bolster.Sample((42 >> zoom) * width + (60 >> zoom)));
            var seat = Sprite(0x7c21272e, 100, 2 * zoom + 1, out _);
            width = (114 + (1 << zoom) - 1) >> zoom;
            for (int y = 62 >> zoom; y <= 96 >> zoom; y++)
                Assert.Equal(1, seat.Sample(y * width + (85 >> zoom)));
        }
        var settee = Sprite(0x7c21272e, 101, 1, out var originalSettee);
        var honey = settee.Render(honeySeat);
        Assert.Equal(originalSettee[..(112 * 42 * 4)], honey[..(112 * 42 * 4)]);
        Assert.Equal(0, settee.Sample(16 * 112 + 35));
        Assert.Equal(1, settee.Sample(58 * 112 + 84));
        Assert.Null(settee.Sample(94 * 112 + 105));

        foreach (var (guid, sprite, frame) in new (uint, ushort, int)[]
        {
            (0x3089d8d2, 1503, 0), (0x3089d8d2, 1506, 1),
            (0xe445b4a6, 400, 3), (0xeebceb18, 201, 1), (0x675c18af, 500, 1),
            (0x68af92a3, 104, 1), (0xf126ef7c, 204, 1),
            (0x663eaffc, 2000, 1), (0x835ba084, 1305, 1), (0x85e02a40, 200, 1),
            (0x6a8594ad, 501, 1), (0x6a8594ad, 201, 1),
            (0xa5c0bb1e, 200, 1), (0xa5c0bb1e, 208, 2), (0x2ecdb068, 202, 1),
            (0x56276590, 201, 1), (0x94aa32f4, 201, 1), (0x547f4934, 100, 1)
        })
        {
            var layer = Sprite(guid, sprite, frame, out var originalLayer);
            Assert.NotEmpty(originalLayer);
            var options = StockFinishes.Find(guid)!;
            for (int i = 1; i <= options.Count; i++)
                Assert.Equal(originalLayer, layer.Render(options.Paint(i)));
        }

        foreach (var (guid, sprite, frame, colour, dye) in new (uint, ushort, int, int, bool)[]
        {
            (0xdcb5a769, 101, 0, 0xd7d017, false), (0xdcb5a769, 102, 0, 0xfefe70, true),
            (0xeec5748a, 100, 1, 0xe79576, true), (0xeec5748a, 100, 1, 0x643023, true),
            (0xeec5748a, 100, 1, 0xce9e3f, false), (0xeec5748a, 100, 0, 0xb27237, false),
            (0x6bf6d402, 100, 0, 0xa6a692, false), (0x6bf6d402, 100, 0, 0x154d66, true),
            (0x663eaffc, 1101, 0, 0x312931, true), (0x663eaffc, 1102, 0, 0x634263, true),
            (0x96a5928b, 103, 1, 0xfb6f75, true), (0x96a5928b, 201, 1, 0xfd645f, true),
            (0x96a5928b, 201, 1, 0x575758, false), (0x85e02a40, 300, 1, 0x97cfca, false),
            (0xc041ed5b, 200, 1, 0x716a5d, false), (0x98e9cfe2, 100, 1, 0x7d7666, false),
            (0x5249b60e, 100, 1, 0x5c5347, false),
            (0xbcab486a, 300, 1, 0xc2ad66, true), (0xbcab486a, 300, 1, 0xbdfae4, true),
            (0xbcab486a, 300, 0, 0x55c289, true), (0xbcab486a, 300, 0, 0x5c615f, false),
            (0xbcab486a, 300, 1, 0x848d8a, false), (0xbcab486a, 300, 3, 0x323636, false),
            (0x7c5e5c6d, 100, 1, 0xb46d0b, true), (0x7c5e5c6d, 100, 1, 0x261a16, false),
            (0x7c5e5c6d, 100, 0, 0x46322a, false), (0x7c5e5c6d, 100, 3, 0x3a2e22, false),
            (0x12d9e6a3, 200, 1, 0x72211d, true), (0x12d9e6a3, 200, 1, 0xaa571b, false),
            (0x58dde126, 401, 1, 0xfe2222, true), (0x58dde126, 401, 1, 0xfafefe, false),
            (0x58dde126, 200, 1, 0xb74c9e, false), (0x58dde126, 200, 1, 0x763c15, true),
            (0x29eaef1f, 400, 1, 0x7ba46d, true), (0x29eaef1f, 400, 1, 0x6e9dbc, true),
            (0x29eaef1f, 400, 1, 0x8f1132, false), (0x29eaef1f, 400, 1, 0x643f04, false),
            (0x969bde47, 206, 1, 0x4a1757, true), (0x969bde47, 206, 1, 0x9c2cb4, true),
            (0xda87b38c, 200, 1, 0x37455e, true), (0xda87b38c, 200, 1, 0xdd4342, false),
            (0xda87b38c, 200, 1, 0x4e4e4e, false)
        })
        {
            var material = Sprite(guid, sprite, frame, out var rgba);
            var pixels = Enumerable.Range(0, rgba.Length / 4).Select(i => i * 4).Where(i =>
                rgba[i + 3] > 0 && (rgba[i] << 16 | rgba[i + 1] << 8 | rgba[i + 2]) == colour).ToArray();
            Assert.NotEmpty(pixels);
            var options = StockFinishes.Find(guid)!;
            for (int i = 1; i <= options.Count; i++)
            {
                var dyed = material.Render(options.Paint(i));
                Assert.All(pixels, p => Assert.Equal(dye, !rgba.AsSpan(p, 3).SequenceEqual(dyed.AsSpan(p, 3))));
            }
        }

        var barrel = Sprite(0xeec5748a, 100, 1, out var leather);
        var blueLeather = barrel.Render(StockFinishes.Find(0xeec5748a)!.Paint(3));
        int tuft = (21 * 72 + 31) * 4, stave = (61 * 72 + 22) * 4;
        Assert.Equal(leather.AsSpan(tuft, 3), leather.AsSpan(stave, 3));
        Assert.True(blueLeather[tuft + 2] > blueLeather[tuft]);
        Assert.Equal(leather.AsSpan(stave, 3), blueLeather.AsSpan(stave, 3));

        var print = Sprite(0x3089d8d2, 1104, 0, out var weave);
        for (int i = 0; i < weave.Length / 4; i++)
            if (weave[4 * i + 3] != 0) Assert.Equal(1, print.Sample(i));

        var vinyl = Sprite(0x9082401f, 121, 1, out var clear);
        var covered = vinyl.Render(StockFinishes.Find(0x9082401f)!.Paint(1));
        Assert.Equal(255, covered[4 * (96 * 102 + 56) + 3]);
        Assert.Equal(255, covered[4 * (102 * 102 + 43) + 3]);
        Assert.Equal(255, covered[4 * (103 * 102 + 44) + 3]);
        for (int i = 3; i < clear.Length; i += 4)
            if (clear[i] is 0 or 255) Assert.Equal(clear[i], covered[i]);
        var heart = Sprite(0x663eaffc, 1102, 0, out var heartPixels);
        int Part(int rgb) => heart.Sample(Enumerable.Range(0, heartPixels.Length / 4).First(i =>
            heartPixels[i * 4 + 3] > 0 && (heartPixels[i * 4] << 16 | heartPixels[i * 4 + 1] << 8 | heartPixels[i * 4 + 2]) == rgb))!.Value;
        Assert.Equal(Part(0x940000), Part(0xff7373));
        Assert.NotEqual(Part(0x940000), Part(0x634263));
        Assert.Equal(Part(0x421021), Part(0x634263));
        var sofaSet = StockFinishes.Find(0x254233ad)!;
        var chairSet = StockFinishes.Find(0xcbe53119)!;
        Assert.Equal(sofaSet.Swatches, chairSet.Swatches);
        Assert.Equal(sofaSet.Accents, chairSet.Accents);
        const uint neoRococo = 0xc25fcf86;
        Assert.Equal(new[] { 0, 1 }, StockFinishes.Find(neoRococo)!.Slots);
        foreach (ushort id in new ushort[] { 300, 310, 311, 312, 313, 314 })
        foreach (int side in new[] { 0, 1 })
        {
            var sconce = Sprite(neoRococo, id, side, out _);
            Assert.Equal(0, sconce.Sample(8 * 47 + 32));
            Assert.Equal(1, sconce.Sample(26 * 47 + 32));
            Assert.Equal(0, sconce.Sample(51 * 47 + 32));
        }
        const uint gasLight = 0xcb386e73;
        foreach (ushort layer in new ushort[] { 200, 201, 202, 203, 204 })
        foreach (int side in new[] { 0, 1 })
        {
            var lamp = Sprite(gasLight, layer, side, out var originalLamp);
            int width = originalLamp.Length / 4 / (layer == 200 && side == 0 ? 55 : 56);
            int plate = width * (side == 1 ? 28 : 41) + 7;
            Assert.Equal(2, lamp.Sample(plate));
            foreach (var paint in new[] { StockFinishes.Find(gasLight)!.Paint(1), MaterialFinish.Paint(0, Colour("Rose"), null) })
            {
                var recoloured = lamp.Render(paint);
                int glass = 25 * width * 4;
                Assert.Equal(originalLamp.AsSpan(0, glass), recoloured.AsSpan(0, glass));
                Assert.False(originalLamp.AsSpan(plate * 4, 3).SequenceEqual(recoloured.AsSpan(plate * 4, 3)));
            }
        }
        Assert.Null(StockFinishes.Find(0x00230edc));
        Assert.Null(StockFinishes.Find(0x12a45904));
        foreach (var (layer, view, width, x, y) in new (ushort, int, int, int, int)[]
        {
            (3100, 0, 63, 18, 60), (3100, 1, 87, 67, 60),
            (3110, 0, 92, 75, 60), (3110, 1, 89, 19, 60)
        })
        {
            var stereo = Sprite(0xaa2f9672, layer, view, out var raw);
            int i = y * width + x;
            Assert.NotEqual(0, raw[i * 4 + 3]);
            Assert.Null(stereo.Sample(i));
            foreach (var finish in new[] { StockFinishes.Find(0xaa2f9672)!.Paint(1), MaterialFinish.Paint(0, Colour("Rose"), null) })
            {
                var stereoPixels = stereo.Render(finish);
                Assert.Equal(raw.AsSpan(i * 4, 4), stereoPixels.AsSpan(i * 4, 4));
                Assert.NotEqual(raw, stereoPixels);
            }
        }
        Assert.Equal(3, StockFinishes.Find(0xda87b38c)!.Count);
        Assert.Equal(new[] { 4, 3 }, StockFinishes.Find(0x29eaef1f)!.Slots);
        var bear = Sprite(0x8a712a85, 400, 1, out var fur);
        var ivory = bear.Render(MaterialFinish.Paint(0, Colour("Soft ivory"), 0));
        double[] Levels(byte[] data) => Enumerable.Range(0, data.Length / 4).Select(i => 4 * i)
            .Where(i => data[i + 3] > 127)
            .Select(i => .2126 * data[i] + .7152 * data[i + 1] + .0722 * data[i + 2]).Order().ToArray();
        var originalLevels = Levels(fur);
        var ivoryLevels = Levels(ivory);
        int n = originalLevels.Length;
        Assert.Equal(n, ivoryLevels.Length);
        Assert.InRange(ivoryLevels[n / 10], originalLevels[n / 10] - 5, originalLevels[n / 10] + 5);
        Assert.True(ivoryLevels[n / 2] > originalLevels[n / 2] + 10);
        Assert.True(ivoryLevels[19 * n / 20] > originalLevels[19 * n / 20] + 20);
        const uint distressed = 0x3eed16b1;
        var easyChair = Sprite(distressed, 100, 1, out var wornCloth);
        var fabrics = StockFinishes.Find(distressed)!;
        static double FabricLight(byte[] pixels, int x, int y)
        {
            int p = 4 * (83 * y + x);
            return .2126 * pixels[p] + .7152 * pixels[p + 1] + .0722 * pixels[p + 2];
        }
        for (int i = 1; i <= fabrics.Count; i++)
        {
            var finish = easyChair.Render(fabrics.Paint(i));
            foreach (var (lit, shaded, y) in new[] { (54, 36, 71), (30, 42, 38) })
            {
                double contrast = FabricLight(wornCloth, lit, y) - FabricLight(wornCloth, shaded, y);
                Assert.InRange(FabricLight(finish, lit, y) - FabricLight(finish, shaded, y), .7 * contrast, 1.8 * contrast);
            }
        }
        foreach (ushort id in new ushort[] { 100, 101 })
        for (int view = 0; view < 4; view++)
        {
            var lamp = Sprite(0x2f42fc26, id, view, out var source);
            var metals = StockFinishes.Find(0x2f42fc26)!;
            Assert.Equal(3, metals.Count);
            for (int i = 1; i <= metals.Count; i++)
            {
                var dyed = lamp.Render(metals.Paint(i));
                int shade = source.Length / 3, baseStart = source.Length * 95 / 100;
                Assert.Equal(source.AsSpan(0, shade), dyed.AsSpan(0, shade));
                Assert.Equal(source.AsSpan(baseStart), dyed.AsSpan(baseStart));
                Assert.False(source.AsSpan().SequenceEqual(dyed));
            }
        }

        const uint fourPoster = 0x17579980;
        var posterPillow = Sprite(fourPoster, 1502, 0, out var pillowPixels);
        double PillowContrast(byte[] data)
        {
            var levels = Levels(data.AsSpan(4 * (53 * 10 + 16), 4 * 20).ToArray());
            return levels[^2] - levels[1];
        }
        double pillowRange = PillowContrast(pillowPixels);
        for (int choice = 1; choice <= 3; choice++)
        {
            var dyed = posterPillow.Render(StockFinishes.Find(fourPoster)!.Paint(choice));
            Assert.InRange(PillowContrast(dyed) / pillowRange, .6, 1.3);
        }
        var bedBoard = Sprite(fourPoster, 1105, 3, out _);
        var bedPaint = MaterialFinish.Paint(StockFinishes.Find(fourPoster)!.Paint(2), Colour("Deep cocoa"), 0);
        var paintedBoard = bedBoard.Render(bedPaint);
        foreach (var (x, y) in new[] { (31, 138), (32, 139), (38, 143), (32, 179), (34, 181), (35, 185), (41, 213) })
        {
            int pixel = 73 * y + x;
            Assert.Equal(0, bedBoard.Sample(pixel));
            Assert.True(paintedBoard[4 * pixel] < 90);
        }
        var footEdge = Sprite(fourPoster, 1100, 0, out _);
        foreach (var (x, y) in new[] { (2, 169), (1, 182), (6, 196), (3, 200) })
            Assert.Equal(2, footEdge.Sample(74 * y + x));
        var foldedSheet = Sprite(fourPoster, 1102, 1, out var rawSheet);
        foreach (var paint in new[] { bedPaint, StockFinishes.Find(fourPoster)!.Paint(3), MaterialFinish.Paint(0, Colour("Rose"), 0) })
        {
            var finished = foldedSheet.Render(paint);
            foreach (var (x, y) in new[] { (24, 177), (46, 177), (54, 186), (51, 195) })
            {
                int pixel = 100 * y + x;
                Assert.Equal(1, foldedSheet.Sample(pixel));
                Assert.Equal(rawSheet.AsSpan(4 * pixel, 4), finished.AsSpan(4 * pixel, 4));
            }
        }
        foreach (ushort id in new ushort[] { 1102, 1105, 1202, 1205, 1302, 1305 })
        for (int view = 0; view < 12; view++)
        {
            var head = Sprite(fourPoster, id, view, out var bedding);
            var stained = head.Render(bedPaint);
            for (int p = 0; p < bedding.Length; p += 4)
            {
                if (bedding[p + 3] == 0 || bedding[p] < 200 || bedding[p + 1] < 200 || bedding[p + 2] < 200) continue;
                Assert.Equal(1, head.Sample(p / 4));
                Assert.Equal(bedding.AsSpan(p, 4), stained.AsSpan(p, 4));
            }
        }
        foreach (ushort id in new ushort[] { 1101, 1104 })
        for (int view = 0; view < 12; view++)
        {
            var quilt = Sprite(fourPoster, id, view, out var rawQuilt);
            for (int p = 0; p < rawQuilt.Length; p += 4)
                if (rawQuilt[p + 3] != 0) Assert.True(quilt.Sample(p / 4) is 2 or 4);
        }

        const uint director = 0x87c44d57;
        for (int view = 0; view < 2; view++)
        {
            var canvas = Sprite(director, 500, view, out var rawChair);
            var light = canvas.Render(StockFinishes.Find(director)!.Paint(2));
            var blue = canvas.Render(MaterialFinish.Paint(0, Colour("Deep denim"), 1));
            for (int p = 0; p < rawChair.Length; p += 4)
            {
                if (rawChair[p + 3] == 0) continue;
                if (rawChair[p] > rawChair[p + 1] * 1.5f + 4)
                {
                    Assert.Equal(1, canvas.Sample(p / 4));
                    Assert.True(light[p] < light[p + 1] * 1.2f + 5);
                    Assert.True(blue[p + 2] + 3 >= blue[p]);
                }
                if (rawChair[p] < rawChair[p + 1] * 1.11f)
                    Assert.Equal(rawChair.AsSpan(p, 4), light.AsSpan(p, 4));
            }
        }
        const uint safari = 0xe94250e9;
        var zebra = StockFinishes.Find(safari)!;
        Assert.Equal(new[] { 0, 1 }, zebra.Slots);
        foreach (var (view, width, x, y) in new[] { (1, 107, 90, 50), (2, 102, 75, 80), (3, 112, 22, 56) })
        {
            var side = Sprite(safari, 212, view, out var rawSofa);
            int panel = y * width + x;
            Assert.NotEqual(0, rawSofa[panel * 4 + 3]);
            Assert.Null(side.Sample(panel));
            foreach (var dye in new[] { zebra.Paint(1), zebra.Paint(2), zebra.Paint(3), MaterialFinish.Paint(0, Colour("Rose"), null) })
            {
                var dyed = side.Render(dye);
                Assert.Equal(rawSofa.AsSpan(panel * 4, 4), dyed.AsSpan(panel * 4, 4));
                Assert.NotEqual(rawSofa, dyed);
            }
        }

        var chromalume = StockFinishes.Find(0xbcab486a)!;
        Assert.Equal(new[] { 0, 3 }, chromalume.Slots);
        Assert.All(Enumerable.Range(0, chromalume.Count), i =>
            Assert.NotEqual(chromalume.Swatches[i], chromalume.Accents![i]));

        foreach (var (guid, sprite) in new (uint, ushort)[] { (0xe0df7c0d, 300), (0x59c389bc, 5128) })
        {
            for (int frame = 0; frame < 6; frame++)
            {
                var chair = Sprite(guid, sprite, frame, out var originalChair);
                var pixels = Enumerable.Range(0, originalChair.Length / 4).Where(i => originalChair[4 * i + 3] > 127).ToArray();
                var fabric = pixels.Where(i => guid == 0xe0df7c0d
                    ? i * 4 < .65 * originalChair.Length && originalChair[4 * i + 1] > Math.Max(originalChair[4 * i], originalChair[4 * i + 2]) + 12
                    : i * 2 < originalChair.Length / 4 && originalChair[4 * i] > originalChair[4 * i + 1] + 5).ToArray();
                Assert.NotEmpty(fabric);
                Assert.All(fabric, i => Assert.Equal(guid == 0xe0df7c0d ? 2 : 1, chair.Sample(i)));
                var options = StockFinishes.Find(guid)!;
                for (int choice = 1; choice <= options.Count; choice++)
                {
                    var dyed = chair.Render(options.Paint(choice));
                    foreach (int i in pixels.Where(i => i * 4 > .8 * originalChair.Length))
                        Assert.Equal(originalChair.AsSpan(4 * i, 4), dyed.AsSpan(4 * i, 4));
                }
            }
        }

        foreach (uint guid in new[] { 0x5ede0bc4u, 0xad4d0d62u })
        {
            var entry = registry.Find(guid)!;
            var (width, _, pixels) = ObjectCatalog.RenderWallObject(entry)!.Value;
            var sofa = new MaterialFinish(pixels, width, null, SceneExporter.FinishPalette(entry), 0, 0);
            foreach (var fabric in new[] { "Teal", "Rose", "Honey", "Soft fern" })
            {
                var dyed = sofa.Render(MaterialFinish.Paint(0, Colour(fabric), 0));
                var brightness = Enumerable.Range(0, pixels.Length / 4).Where(i => dyed[4 * i + 3] > 127)
                    .Select(i => .213 * dyed[i * 4] + .715 * dyed[i * 4 + 1] + .072 * dyed[i * 4 + 2]).Order().ToArray();
                Assert.InRange(brightness[brightness.Length / 20], 32, 47);
                Assert.InRange(brightness[19 * brightness.Length / 20], fabric == "Soft fern" ? 180 : 120, 218);
            }
        }

        foreach (var (guid, sprite, width, railRows, minimumSeat) in new (uint, ushort, int, int, int)[]
        {
            (0x3c71d2e9, 100, 115, 55, 1800), (0x3c71d2e9, 101, 114, 55, 2800),
            (0x3c71d2e9, 102, 127, 44, 2000), (0x431d46c8, 100, 73, 33, 880)
        })
        {
            var wicker = Sprite(guid, sprite, 1, out var rgba);
            var fabric = wicker.Render(MaterialFinish.Paint(0, Colour("Teal"), 1));
            Assert.Equal(rgba.AsSpan(0, width * railRows * 4), fabric.AsSpan(0, width * railRows * 4));
            Assert.True(Enumerable.Range(0, rgba.Length / 4).Count(i => wicker.Sample(i) == 1) >= minimumSeat);
            var back = Sprite(guid, sprite, 0, out var rear);
            Assert.True(Enumerable.Range(0, rear.Length / 4).Count(i => back.Sample(i) == 1) >= 100);
        }

        var barcelona = StockFinishes.Find(0x73d6180d)!;
        Assert.Same(barcelona, StockFinishes.Find(0x47e917c4));
        Assert.Equal(new[] { 1, 3 }, barcelona.Slots);
        var cabinet = Sprite(0x73d6180d, 102, 1, out var original);
        var painted = cabinet.Render(barcelona.Paint(1));
        for (int x = 5; x <= 107; x++)
        {
            int start = Enumerable.Range(0, 130).First(y => cabinet.Sample(y * 116 + x) == 1);
            Assert.InRange(start, 60, 94);
            for (int y = start - 10; y < start; y++)
            {
                int i = (y * 116 + x) * 4;
                Assert.Equal(cabinet.Sample(i / 4) == 3, !original.AsSpan(i, 4).SequenceEqual(painted.AsSpan(i, 4)));
            }
        }
        var josephine = StockFinishes.Find(0xd73d1f82)!;
        var napoleon = StockFinishes.Find(0x82e04c5b)!;
        Assert.Equal(new[] { "Ivory", "Deep pine", "Deep rose" }.Select(FinishPalette.Named), napoleon.Swatches);
        Assert.Equal(new[] { "Light honey", "Walnut", "Deep stone" }.Select(FinishPalette.Named), napoleon.Accents);
        Assert.Equal(new[] { "Deep rose", "Bright pine", "Soft ivory" }.Select(FinishPalette.Named), josephine.Swatches);
        Assert.Equal(new[] { "Walnut", "Light ivory", "Deep stone" }.Select(FinishPalette.Named), josephine.Accents);
        for (int view = 0; view < 4; view++)
        {
            var quilt = Sprite(0xd73d1f82, 1101, view, out var cloth);
            var foot = Sprite(0xd73d1f82, 1100, view, out var wood);
            var head = Sprite(0xd73d1f82, 1102, view, out _);
            var pillow = Sprite(0xd73d1f82, 1600, view, out var linen);
            Assert.Equal(josephine.Count, napoleon.Count);
            for (int choice = 1; choice <= josephine.Count; choice++)
            {
                var paint = josephine.Paint(choice);
                Assert.Equal((byte)(paint >> 8), (byte)(paint >> 32));
                Assert.NotEqual(0, (byte)(paint >> 40));
                Assert.Equal(linen, pillow.Render(paint));
                var frame = foot.Render(paint);
                var changed = Enumerable.Range(0, wood.Length / 4).Count(i =>
                    foot.Sample(i) is 1 or 4 && !wood.AsSpan(i * 4, 3).SequenceEqual(frame.AsSpan(i * 4, 3)));
                Assert.True(changed > 500);
                var board = head.Render(paint);
                for (int i = 0; i < board.Length / 4; i++)
                    if (head.Sample(i) is 1 or 4)
                        Assert.True(board[i * 4 + 2] <= board[i * 4] + 8);
            }
            var dyedQuilt = quilt.Render(josephine.Paint(3));
            int blue = 0;
            for (int i = 0; i < cloth.Length; i += 4)
            {
                Assert.Equal(cloth[i + 3], dyedQuilt[i + 3]);
                if (cloth[i + 3] < 128 || cloth[i + 2] < cloth[i] + 30) continue;
                blue++;
                Assert.False(cloth.AsSpan(i, 3).SequenceEqual(dyedQuilt.AsSpan(i, 3)));
            }
            Assert.True(blue > 500);
        }
    }

    [InstalledFact]
    [Trait("Suite", "E2E")]
    public void StockPurchaseUsesOneTransactionForColourAndObject()
    {
        using var profile = E2EHarness.CreateIsolatedProfile(E2EHarness.RequireGameDir(5), 5);
        using var server = E2EHarness.StartServer(profile, house: 5);
        System.Text.Json.JsonElement Run(string op, object? args = null)
        {
            var response = server.HandleJson(op, args);
            Assert.True(response.GetProperty("ok").GetBoolean(), response.ToString());
            return response.GetProperty("result");
        }
        Run("speed", new { value = 0 });
        Run("mode", new { mode = "buy" });
        const uint guid = 0x26bfbb29;
        var budget = server.World!.FamilyBudget!.ReadFamilyBudget();
        var previews = Run("catalog", new { finishPreviews = guid });
        Assert.Equal(3, previews.EnumerateArray().Select(i => i.GetProperty("file").GetString()).Distinct().Count());
        Assert.Equal(3, Run("catalog", new { finishPreviews = 0x835ba084u }).GetArrayLength());
        Assert.False(server.HandleJson("previewObject", new { guid = 0x835ba084u, finish = 4, x = 520, y = 568, level = 1, direction = 1 }).GetProperty("ok").GetBoolean());
        var paint = StockFinishes.Find(guid)!.Paint(2);
        object Request(int finish) => new { guid, finish, x = 32 * 16 + 8, y = 35 * 16 + 8, level = 1, direction = 1 };
        Assert.False(server.HandleJson("buyObject", Request(4)).GetProperty("ok").GetBoolean());
        var ghost = Run("previewObject", Request(2));
        Assert.True(ghost.GetProperty("valid").GetBoolean());
        Assert.Contains($"-c{paint:x6}", ghost.GetProperty("ghost").ToString());
        Assert.Equal(budget, server.World.FamilyBudget.ReadFamilyBudget());
        var receipt = Run("buyObject", Request(2));
        int price = receipt.GetProperty("price").GetInt32();
        Assert.Equal(paint, server.World.ObjectById(receipt.GetProperty("objectID").GetInt16())!.Recolour);
        Run("undo");
        Assert.Equal(budget, server.World.FamilyBudget.ReadFamilyBudget());
        Assert.DoesNotContain(server.World.WalkOrder, item => item.Recolour == paint);
        Run("redo");
        Assert.Equal(budget - price, server.World.FamilyBudget.ReadFamilyBudget());
        Assert.Single(server.World.WalkOrder, item => item.Recolour == paint);
        Run("save", new { slot = "stock-colour", lot = true });
        Run("load", new { slot = "stock-colour" });
        Assert.Single(server.World!.WalkOrder, item => item.Recolour == paint);
    }

    [Fact]
    public void SwatchesPreserveLightAndCoverageWithoutChangingTheSource()
    {
        static double Linear(byte b) => b <= 10 ? b / 3294.6 : Math.Pow((b / 255.0 + .055) / 1.055, 2.4);
        static double Light(byte[] rgba, int i) =>
            .2126 * Linear(rgba[i]) + .7152 * Linear(rgba[i + 1]) + .0722 * Linear(rgba[i + 2]);

        var pixels = new byte[4096 * 4];
        new Random(979).NextBytes(pixels);
        byte[] source = [0, 0, 0, 255, 255, 255, 255, 255, 90, 180, 95, 0, .. pixels];
        var original = source.ToArray();
        foreach (var (_, colour) in ObjectRecolour.Colours)
        {
            var result = ObjectRecolour.Apply(source, ObjectRecolour.Paint(0, colour));
            Assert.Equal(original, source);
            Assert.Equal(original[..12], result[..12]);
            if (colour == 0) Assert.Same(source, result);
            else Assert.NotEqual(original, result);
            for (int i = 0; i < source.Length; i += 4)
            {
                Assert.Equal(source[i + 3], result[i + 3]);
                Assert.InRange(Math.Abs(Light(original, i) - Light(result, i)), 0, .0045);
            }
        }
    }

    [Fact]
    public void ReplacingBlueLeavesWoodAndWhiteAloneAndSupportsAnotherColour()
    {
        byte[] source = [37, 45, 80, 255, 131, 80, 35, 255, 239, 238, 230, 255];
        var first = ObjectRecolour.Paint(0, 0x20a8a0, 0x252d50);
        var fabric = ObjectRecolour.Apply(source, first);
        Assert.NotEqual(source[..4], fabric[..4]);
        Assert.Equal(source[4..], fabric[4..]);
        var second = ObjectRecolour.Paint(first, 0xdd3947, 0x835023);
        var trim = ObjectRecolour.Apply(source, second);
        Assert.Equal(fabric[..4], trim[..4]);
        Assert.NotEqual(source[4..8], trim[4..8]);
        Assert.Equal(source[8..], trim[8..]);
    }

    private static int Colour(string name) => FinishPalette.Colours[FinishPalette.Named(name)].Rgb;

    [Theory]
    [InlineData(90, "Ivory")]
    [InlineData(142, "Rose")]
    public void ColourFillsTheRoundedRecessWithoutPaintingOverItsRim(int width, string name)
    {
        int rgb = Colour(name);
        var sample = SimsVectorUiKit.CreationWells.ColourWell(width, 40, rgb).Texture;
        var empty = SimsVectorUiKit.CreationWells.ColourWell(width, 40, null).Texture;
        int scale = sample.Width / width;
        int Pixel(int x, int y) => ((y * scale + scale / 2) * sample.Width + x * scale + scale / 2) * 4;
        foreach (int x in new[] { 5, width - 6 })
        foreach (int y in new[] { 4, 35 })
        {
            int i = Pixel(x, y);
            Assert.Equal(empty.Pixels.AsSpan(i, 4), sample.Pixels.AsSpan(i, 4));
        }
        int centre = Pixel(width / 2, 20);
        Assert.Equal(new byte[] { (byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255 }, sample.Pixels[centre..(centre + 4)]);
        Assert.InRange(sample.Pixels[Pixel(5, 20)], 1, (rgb >> 16) - 1);
        Assert.True(sample.Pixels[Pixel(5, 20)] < sample.Pixels[Pixel(width - 6, 20)]);
    }

    [Fact]
    public void DiningChairHighlightsRetainTheUpholsteryColour()
    {
        var palette = new Lazy<MaterialFinish.Palette>(() => MaterialFinish.Palette.Known(0xd97681db)!);
        byte[] source = [189,156,132,255, 255,239,206,255, 255,255,222,255];
        var chair = new MaterialFinish(source, 3, null, palette, 100, 0);
        var denim = chair.Render(StockFinishes.Find(0xd97681db)!.Paint(3));
        Assert.True(denim[1] < denim[5] && denim[5] < denim[9]);
        Assert.True(denim[10] > denim[9] + 20);
        Assert.InRange(denim[9], 145, 190);
    }

    [Fact]
    public void CreamLeatherPreservesFoldsAndLeavesTheWoodenFeetAlone()
    {
        var palette = new Lazy<MaterialFinish.Palette>(() => MaterialFinish.Palette.Known(0x99120547)!);
        byte[] source = [15,15,15,255, 32,32,32,255, 62,62,62,255, 157,70,20,255];
        var chair = new MaterialFinish(source, 4, null, palette, 400, 0);
        var finishes = StockFinishes.Find(0x99120547)!;
        var cream = chair.Render(finishes.Paint(3));
        Assert.InRange(cream[1], 100, 180);
        Assert.True(cream[5] > cream[1] + 8);
        Assert.True(cream[9] > cream[5] + 8);
        Assert.Equal(source[12..], cream[12..]);
    }

    [Fact]
    public void EveryPaletteChoiceIsDistinctSelectableAndIndependent()
    {
        var colours = RecolourOverlay.Colours;
        Assert.Equal(225, colours.Length);
        Assert.Distinct(colours.Select(c => c.Name));
        Assert.Distinct(colours.Select(c => c.Rgb));
        foreach (int width in new[] { 640, 800, 1160, 1600 })
        {
            var canvas = new CGSize(width, 600);
            for (int i = 0; i < colours.Length; i++)
            {
                var cell = RecolourOverlay.Swatch(canvas, i);
                Assert.Equal(i, RecolourOverlay.SwatchAt(new CGPoint(cell.MidX, cell.MidY), canvas));
                Assert.True(cell.MaxX <= canvas.Width && cell.MaxY <= canvas.Height);
            }
        }
        var palette = new Lazy<MaterialFinish.Palette>(() => MaterialFinish.Palette.Known(0x99120547)!);
        var image = new MaterialFinish([37,37,37,255,157,70,20,255], 2, null, palette, 0, 0);
        var keep = MaterialFinish.Paint(0, Colour("Walnut"), 1);
        foreach (var (_, rgb) in colours[..^1])
        {
            var painted = MaterialFinish.Paint(keep, rgb, 0);
            Assert.Equal(keep & 0xff00, painted & 0xff00);
            byte[] bytes = image.Render(painted);
            Assert.Equal(rgb, bytes[0] << 16 | bytes[1] << 8 | bytes[2]);
        }
        Assert.Throws<ArgumentException>(() => MaterialFinish.Paint(0, 0xff00ff, null));
    }

    [InstalledFact]
    public void PaletteUsesVisiblePixelsFromInstalledFurniture()
    {
        var archive = FarArchive.Open(Path.Combine(E2EHarness.RequireGameDir(), "GameData", "Objects", "Objects.far"));
        var missing = FinishPalette.Colours[..^1].Select(c => c.Rgb).ToHashSet();
        foreach (var name in new[] { "Beds", "Bookcases", "ChairsLR1Tile", "ChessTable", "Counters", "Desks",
            "DiningChairs", "DiningTables", "Dressers", "Fridges", "Lamps", "Paintings", "piano", "Plants",
            "PoolTable", "Sofas", "Stereos", "Stoves", "TablesEnd", "ToyBox", "PinballMachine" })
        {
            var file = archive.ReadIff(archive.Find(name + ".iff")!);
            foreach (var chunk in file.OfType(ResourceType.Spr2))
            {
                var sprite = DepthSprite.Read(file, chunk);
                if (file.Find(ResourceType.Palt, (ushort)sprite.PaletteId) is not { } pal) continue;
                var colours = Palette.Read(file, pal).Colors;
                foreach (var frame in sprite.Frames)
                for (int i = 0; i < frame.Indices.Length; i++)
                {
                    if (frame.Alpha[i] != 31) continue;
                    var c = colours[frame.Indices[i]];
                    missing.Remove(c.Red << 16 | c.Green << 8 | c.Blue);
                }
            }
        }
        Assert.Empty(missing);
    }

    [Fact]
    public void QuiltAndEmbroideryCanBeFinishedIndependentlyWithoutDyeingThePillows()
    {
        byte[] source = [49,66,90,255, 24,33,41,192, 148,133,71,255, 247,239,206,255, 140,74,24,255, 0,0,0,0];
        var original = source.ToArray();
        var palette = new Lazy<MaterialFinish.Palette>(() => MaterialFinish.Palette.Known(0x82e04c5b)!);
        var bed = new MaterialFinish(source, 6, null, palette, 4102, 0);
        var pillow = new MaterialFinish(source, 6, null, palette, 4500, 0);
        Assert.Null(bed.Sample(-1));
        Assert.Null(bed.Sample(5));
        Assert.Null(bed.Sample(6));
        Assert.Equal(bed.Sample(0), bed.Sample(1));
        Assert.NotEqual(bed.Sample(0), bed.Sample(2));
        byte[] stitches = [99,99,82,255,107,99,74,255,99,107,107,255,115,115,82,255];
        var quilt = new MaterialFinish(stitches, 4, null, palette, 4101, 0);
        var sheets = MaterialFinish.Paint(0, Colour("Teal"), bed.Sample(3));
        Assert.Equal(stitches, quilt.Render(sheets));
        var rose = MaterialFinish.Paint(0, Colour("Rose"), bed.Sample(0));
        Assert.Equal(source, pillow.Render(rose));
        var output = bed.Render(rose);
        Assert.True(output[0] > output[2]);
        Assert.True(output[0] > output[4]);
        Assert.Equal(192, output[7]);
        Assert.Equal(source[12..], output[12..]);
        var thread = MaterialFinish.Paint(rose, Colour("Cobalt"), bed.Sample(2));
        Assert.NotEqual(output[8..12], bed.Render(thread)[8..12]);
        Assert.Equal(output[..4], bed.Render(thread)[..4]);
        Assert.Equal(source, bed.Render(MaterialFinish.Paint(thread, 0, null)));
        Assert.Equal(original, source);
    }

    [Theory]
    [InlineData(26, "Light ivory")]
    [InlineData(166, "Deep denim")]
    public void ManualPaintUsesTheSameShadingInReversedViews(int start, string name)
    {
        byte[] levels = Enumerable.Range(0, 18).Select(i => (byte)(start + i * 5)).ToArray();
        static byte[] Pixels(IEnumerable<byte> values) => values.SelectMany(v => new byte[] { v, v, v, 255 }).ToArray();
        var front = Pixels(levels);
        var back = Pixels(levels.Reverse());
        var palette = new Lazy<MaterialFinish.Palette>(() => MaterialFinish.Palette.Learn([front, back]));
        var dye = MaterialFinish.Paint(0, Colour(name), null);
        var a = new MaterialFinish(front, levels.Length, null, palette, 0, 0).Render(dye);
        var b = new MaterialFinish(back, levels.Length, null, palette, 1, 0).Render(dye);
        for (int i = 0; i < a.Length; i += 4)
        {
            Assert.Equal(a.AsSpan(i, 4), b.AsSpan(b.Length - i - 4, 4));
            if (i > 0) Assert.True(a[i + 1] >= a[i - 3]);
        }
        Assert.True(a[33] - a[1] > 12);
        Assert.True(a[^3] - a[33] > 12);
        Assert.True(a[^3] < 246);
    }

    [Fact]
    public void ManualPaintRetainsMidtoneTextureOnUncataloguedMaterials()
    {
        byte[] levels = [20, 40, 60, 80, 90, 100, 110, 120, 130, 140, 150, 160, 180, 210, 240];
        var source = levels.SelectMany(v => new byte[] { v, v, v, 255 }).ToArray();
        var palette = new Lazy<MaterialFinish.Palette>(() => MaterialFinish.Palette.Learn([source]));
        var tile = new MaterialFinish(source, levels.Length, null, palette, 0, 0);
        foreach (var name in new[] { "Soft sky", "Ivory", "Rose", "Rich teal", "Walnut", "White" })
        {
            var painted = tile.Render(MaterialFinish.Paint(0, Colour(name), null));
            double Light(int i) => .2126 * painted[4 * i] + .7152 * painted[4 * i + 1] + .0722 * painted[4 * i + 2];
            for (int i = 1; i < levels.Length; i++)
                Assert.True(Light(i) >= Light(i - 1), name);
            Assert.True(Light(8) - Light(4) > 18, name);
            Assert.True(Light(14) - Light(10) > 8, name);
        }
    }

    [Fact]
    public void LearnedMaterialsShareAnAssignmentAcrossTilesAndKeepShadowDetail()
    {
        byte[] source = [30,45,75,255, 60,85,125,255, 169,88,26,255, 230,140,41,255];
        var palette = new Lazy<MaterialFinish.Palette>(() => MaterialFinish.Palette.Learn([source]));
        var tile = new MaterialFinish(source, 2, [100,100,200,200], palette, 0, 0);
        var swatch = MaterialFinish.Paint(0, Colour("Ivory"), tile.Sample(1));
        var painted = tile.Render(swatch);
        Assert.Equal(source[8..], painted[8..]);
        Assert.True(painted[0] > source[0]);
        Assert.True(painted[4] > painted[0]);
        var other = new MaterialFinish(source[..4], 1, null, palette, 0, swatch);
        Assert.Equal(painted[..4], other.Render(swatch));
        var walnut = MaterialFinish.Paint(swatch, Colour("Walnut"), tile.Sample(2));
        Assert.Equal(painted[..8], tile.Render(walnut)[..8]);
        Assert.NotEqual(painted[8..], tile.Render(walnut)[8..]);
        Assert.Equal(walnut, MaterialFinish.Paint(walnut, Colour("Walnut"), tile.Sample(2)));
        var legacy = ObjectRecolour.Paint(0, 0xead8b8, 0x3c557d);
        Assert.Equal(walnut, tile.Choose(legacy, Colour("Walnut"), tile.Sample(2)));
    }

    [InstalledFact]
    [Trait("Suite", "E2E")]
    public void RecolourSurvivesHistoryAndLotReload()
    {
        using var profile = E2EHarness.CreateIsolatedProfile(E2EHarness.RequireGameDir(5), 5);
        using var server = E2EHarness.StartServer(profile, house: 5);
        var world = server.World!;
        void Run(string op, object? args = null)
        {
            var response = server.HandleJson(op, args);
            Assert.True(response.GetProperty("ok").GetBoolean(), response.ToString());
        }
        void DismissDialogs()
        {
            for (int i = 0; i < 10 && server.World!.DialogRecords.FirstOrDefault(d => d.Visible && d.Blocking && d.State < 2) is { } dialog; i++)
                Run("dialogResponse", new { token = dialog.Token, code = 0 });
        }

        Run("speed", new { value = 0 });
        Run("mode", new { mode = "buy" });
        var chair = world.WalkOrder.First(o => o.TypeRecord?.Name?.Contains("Chair", StringComparison.OrdinalIgnoreCase) == true &&
            world.CanSellObject(o) && world.WalkOrder.Count(other => other.TypeRecord?.Key == o.TypeRecord.Key) > 1);
        var position = chair.Position;
        XObject Current() => server.World!.WalkOrder.Single(o => o.TypeRecord?.Key == chair.TypeRecord!.Key && o.Position == position);
        var budget = world.FamilyBudget!.ReadFamilyBudget();
        int teal = Colour("Teal");
        UInt128 painted = MaterialFinish.Paint(0, teal, null);
        var paint = new { objectID = chair.Id, colour = teal };
        Assert.False(server.HandleJson("recolourObject", new { objectID = chair.Id, colour = 0xff00ff }).GetProperty("ok").GetBoolean());
        Run("recolourObject", paint);
        Assert.Equal(painted, chair.Recolour);
        Assert.Single(world.WalkOrder, o => o.Recolour != 0);
        Assert.False(server.HandleJson("recolourObject", paint).GetProperty("result").GetProperty("applied").GetBoolean());
        Run("sellObject", new { objectID = chair.Id });
        Run("undo");
        Assert.Equal(painted, Current().Recolour);
        Run("undo");
        Assert.Equal(UInt128.Zero, Current().Recolour);
        Run("redo");
        Assert.Equal(painted, Current().Recolour);
        Assert.Equal(budget, world.FamilyBudget.ReadFamilyBudget());
        var bed = world.WalkOrder.Where(o => o.TypeRecord?.Name?.StartsWith("Bed Double Moderate", StringComparison.Ordinal) == true).ToArray();
        Assert.Equal(6, bed.Length);
        var ids = bed.Select(o => (int?)o.Id).ToHashSet();
        void PaintPart(int colour, Func<int, int, int, bool> matches)
        {
            DismissDialogs();
            var (scene, pixels) = SimsSDL.Core.LotScene.Load(server.LatestScenePath());
            foreach (var sprite in scene.Sprites.Where(s => ids.Contains(s.ObjectID)))
            {
                var rgba = pixels[sprite.Texture];
                for (int i = 0; i < rgba.Length; i += 4)
                {
                    if (rgba[i + 3] != 255 || !matches(rgba[i], rgba[i + 1], rgba[i + 2])) continue;
                    Run("recolourObject", new { objectID = sprite.ObjectID, colour, texture = scene.Textures[sprite.Texture].File, pixel = i / 4 });
                    return;
                }
            }
            Assert.Fail("Bed colour missing from the scene.");
        }
        PaintPart(teal, (r, g, b) => b > r * 1.5 && b > g * 1.3);
        UInt128 fabric = bed[0].Recolour;
        Assert.NotEqual(UInt128.Zero, fabric);
        PaintPart(Colour("Cherry"), (r, g, b) => r > 80 && r > g * 1.5 && g > b * 1.4);
        UInt128 combined = bed[0].Recolour;
        Assert.NotEqual(fabric, combined);
        Assert.Equal(fabric, combined & fabric);
        DismissDialogs();
        Assert.All(bed, part => Assert.Equal(combined, part.Recolour));
        Run("save", new { slot = "recolour", lot = true });
        Run("load", new { slot = "recolour" });
        Assert.All(bed, part => Assert.Equal(combined, server.World!.ObjectById(part.Id)!.Recolour));
        Assert.Equal(painted, Current().Recolour);
        Run("speed", new { value = 0 });
        Run("mode", new { mode = "buy" });
        DismissDialogs();
        Run("recolourObject", new { objectID = Current().Id, colour = 0 });
        Assert.Equal(UInt128.Zero, Current().Recolour);
    }
}
