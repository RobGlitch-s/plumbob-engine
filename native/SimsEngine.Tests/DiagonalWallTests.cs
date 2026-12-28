using System.Buffers.Binary;
using System.Numerics;
using System.Text.Json;
using SimsEngine.Content;
using SimsEngine.Formats;
using SimsEngine.Simulation;
using SimsEngine.Tests.E2E;
using SimsSimulation;

namespace SimsEngine.Tests;

[Collection("Neighborhoods")]
public sealed class DiagonalWallTests
{
    [Fact]
    public void DiagonalTextureLightingSurvivesSceneConversion()
    {
        SceneExporter.Texture[] source =
        [
            new("base.rgba", 128, 240, "rgba"),
            new("side.rgba", 128, 240, "rgba") { ProjectedArt = true },
            new("front.rgba", 128, 240, "rgba") { ProjectedArt = true, DiagonalOpening = true }
        ];
        var direct = SimsSDL.Core.LotScene.ToTextures(source);
        var json = JsonSerializer.Serialize(source, JsonSerializerOptions.Web);
        var loaded = JsonSerializer.Deserialize<SimsSDL.Core.LotScene.Texture[]>(json)!;
        Assert.Equal(direct, loaded);
        Assert.False(direct[0].ProjectedArt);
        Assert.True(direct[1].ProjectedArt);
        Assert.False(direct[1].DiagonalOpening);
        Assert.True(direct[2].ProjectedArt && direct[2].DiagonalOpening);
    }

    [Theory]
    [InlineData(128, 24, 255)]
    [InlineData(176, 24, 128)]
    [InlineData(128, 9, 255)]
    public void WallMattePreservesTextureAcrossRailsGlassAndDepth(int width, int height, byte alpha)
    {
        var view = new SceneExporter.WallArtView(new byte[width * height * 4], new byte[width * height], width);
        var center = 4 * width + width - 18;
        for (var i = 0; i < view.Depth.Length; i++)
        {
            var x = i % width - center % width;
            view.Depth[i] = (byte)(x >= 9 ? 120 : 100);
            var shade = (byte)(x switch
            {
                -6 => 124,
                -9 => 245,
                -3 => 15,
                3 or 6 or >= 9 => 120,
                _ => 100
            });
            view.Color.AsSpan(4 * i, 3).Fill(shade);
            view.Color[4 * i + 3] = x switch { 3 => 0, 6 => (byte)(alpha == 255 ? 128 : 255), _ => alpha };
        }
        view.Color.AsSpan(4 * center, 3).Fill(124);
        var depth = view.Depth.ToArray();
        var original = view.Color.ToArray();

        SceneExporter.RefineWallMatte(view);

        Assert.Equal(depth, view.Depth);
        Assert.Equal(original, view.Color);
    }

    [Fact]
    public void WallViewsBlendCorrespondingSamplesWithoutChangingCoverageOrCrossingDepth()
    {
        var a = new Vector4(80, 90, 100, 240);
        var b = new Vector4(120, 130, 140, 220);
        Assert.Equal(new Vector4(100, 110, 120, 240), SceneExporter.BlendWallViews(a, a, b, 0, 1, 1, 0.5f));
        Assert.Equal(new Vector4(90, 100, 110, 240), SceneExporter.BlendWallViews(a, a, b, 0, 1, 1, 0.75f));
        Assert.Equal(a, SceneExporter.BlendWallViews(a, a, b, 6, 1, 1, 0.5f));
        Assert.Equal(a, SceneExporter.BlendWallViews(a, a, b with { W = 80 }, 0, 1, 1, 0.5f));
        Assert.Equal(a, SceneExporter.BlendWallViews(a, a, b with { X = 255 }, 0, 1, 1, 0.5f));
    }

    [Fact]
    public void MatteFeathersBothSidesAndPreservesThinRails()
    {
        const int width = 20;
        var panel = new SceneExporter.WallArtView(new byte[width * width * 4], new byte[width * width], width);
        for (var y = 2; y <= 13; y++)
        for (var x = 2; x <= 17; x++)
            if (x <= 8 || x == 16) panel.Color[(y * width + x) * 4 + 3] = 255;

        SceneExporter.RefineWallMatte(panel);

        byte Alpha(int x, int y) => panel.Color[(y * width + x) * 4 + 3];
        Assert.InRange(Alpha(8, 2), 128, 138);
        Assert.Equal(255, Alpha(7, 6));
        Assert.InRange(Alpha(8, 6), 209, 213);
        Assert.Equal(255, Alpha(8, 6) + Alpha(9, 6));
        Assert.Equal(0, Alpha(10, 6));
        Assert.Equal(255, Alpha(16, 6));
        Assert.Equal(0, Alpha(9, 2));
        Assert.Equal(0, Alpha(15, 6));
    }

    [Fact]
    public void JoinedSlopesMatchShadingWithoutChangingCutoutsOrCachedSources()
    {
        const int width = 128;
        static SceneExporter.WallArtView Panel(byte shade, int offset)
        {
            var panel = new SceneExporter.WallArtView(new byte[width * 80 * 4], new byte[width * 80]);
            for (var i = 0; i < panel.Depth.Length; i++)
            {
                var y = i / width;
                panel.Depth[i] = (byte)(140 + offset - y / 2);
                panel.Color[i * 4] = shade;
                panel.Color[i * 4 + 3] = y == 46 ? (byte)0 : (byte)255;
            }
            return panel;
        }
        var left = Panel(100, 0);
        var right = Panel(140, 1);
        var a = SceneExporter.MatchPanelSlopes(left, null, right);
        var b = SceneExporter.MatchPanelSlopes(right, left, null);
        const int u = (width * 32 + 108) * 4;
        const int v = (width * 32 + 19) * 4;
        Assert.InRange(Math.Abs(a.Color[u] - b.Color[v]), 0, 6);
        Assert.Equal(100, left.Color[u]);
        Assert.Equal(140, right.Color[v]);
        Assert.Same(left.Depth, a.Depth);
        Assert.Equal(0, a.Color[(width * 46 + 108) * 4 + 3]);
        Assert.Equal(100, a.Color[(width * 46 + 108) * 4]);
        Assert.Same(a, SceneExporter.MatchPanelSlopes(left, null, right));
        Assert.Same(left, SceneExporter.MatchPanelSlopes(left, null, Panel(140, 20)));
    }

    [Fact]
    public void SurfaceRepairPreservesGlassRepeatingOpeningsAndDepthBoundaries()
    {
        const int w = 88;
        var view = new SceneExporter.WallArtView(new byte[w * 40 * 4], new byte[w * 40], w);
        for (var y = 0; y < 40; y++)
        for (var x = 0; x < w; x++)
        {
            var i = y * w + x;
            view.Depth[i] = (byte)(100 + y / 2 + (x >= 72 ? 20 : 0));
            view.Color[4 * i] = 174;
            view.Color[4 * i + 3] = 255;
        }
        void Gap(int left, int top, byte alpha = 0)
        {
            for (var y = top; y < top + 4; y++)
            for (var x = left; x < left + 4; x++)
                view.Color[(y * w + x) * 4 + 3] = alpha;
        }
        Gap(10, 15);
        Gap(30, 15, 80);
        Gap(50, 15);
        Gap(50, 23);
        Gap(70, 15);
        SceneExporter.RefineWallCoverage(view);
        for (var y = 15; y < 19; y++)
        for (var x = 10; x < 14; x++)
        {
            int Alpha(int dx) => view.Color[(y * w + x + dx) * 4 + 3];
            Assert.Equal(255, Alpha(0));
            Assert.Equal(80, Alpha(20));
            Assert.Equal(0, Alpha(40));
            Assert.Equal(0, Alpha(60));
        }
    }

    [Theory]
    [InlineData(26, 71)]
    [InlineData(32, 70)]
    public void DiagonalWindowCentersTheOuterFrameWithoutMirroringSimilarJambs(int left, int width)
    {
        var pixels = new byte[128 * 240 * 4];
        Span<byte> Pixel(int x, int y) => pixels.AsSpan((y * 128 + x) * 4, 4);
        for (var y = 30; y < 160; y++)
        {
            for (var x = 0; x < 11; x++) Pixel(left + x, y).Fill(170);
            for (var x = 0; x < 10; x++) Pixel(left + width - 1 - x, y).Fill(220);
        }
        for (var x = left - 4; x < left + width; x++) Pixel(x, 160).Fill(255);
        var shift = SceneExporter.RectifyOpening(pixels, []);
        Assert.InRange(Math.Abs(left + shift - (128 - (left + width + shift))), 0, 1);
        Assert.Equal(170, Pixel(left + shift, 80)[0]);
        Assert.Equal(220, Pixel(left + width + shift - 1, 80)[0]);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DiagonalWindowBalancesTheJambsAndPreservesOffCenterPaneDetails(bool flipped)
    {
        const int width = 128;
        var pixels = new byte[width * 240 * 4];
        Span<byte> Pixel(int x, int y) => pixels.AsSpan((y * width + (flipped ? width - 1 - x : x)) * 4, 4);
        for (var y = 40; y < 150; y++)
        {
            for (var x = 20; x < 42; x++) Pixel(x, y).Fill(150);
            for (var x = 90; x < 102; x++) Pixel(x, y).Fill(255);
        }
        Pixel(74, 80).Fill(187);
        Assert.Equal(flipped ? 2 : -2, SceneExporter.RectifyOpening(pixels, []));
        Assert.Equal(0, Pixel(27, 80)[3]);
        for (var x = 28; x < 40; x++)
        {
            Assert.Equal(255, Pixel(x, 80)[3]);
            Assert.True(Pixel(x, 80).SequenceEqual(Pixel(width - 1 - x, 80)));
        }
        Assert.Equal(0, Pixel(40, 80)[3]);
        Assert.Equal(187, Pixel(72, 80)[3]);
        Assert.Equal(0, Pixel(55, 80)[3]);
    }

    [Fact]
    public void IntermediateViewMovesSeparatedBarsToTheirMidpoints()
    {
        var left = new byte[128 * 240 * 4];
        var right = new byte[left.Length];
        left.AsSpan(20 * 4, 4 * 4).Fill(150);
        left.AsSpan(80 * 4, 6 * 4).Fill(160);
        right.AsSpan(30 * 4, 4 * 4).Fill(210);
        right.AsSpan(74 * 4, 6 * 4).Fill(220);
        var view = SceneExporter.MidpointView(left, right);
        for (var x = 0; x < 128; x++)
            Assert.Equal(x is >= 25 and < 29 ? 180 : x is >= 77 and < 83 ? 190 : 0, view[x * 4]);
    }

    [Theory]
    [InlineData(40, -84, 167, 1)]
    [InlineData(-8, -100, 191, -1)]
    public void BothSpriteCamerasRecoverTheSameWallPoint(float sx, float sy, byte depth, int sign)
    {
        var point = SceneExporter.UnprojectWallPoint(sx, sy, depth, sign);
        Assert.InRange(point.X, 0.245f, 0.255f);
        Assert.InRange(point.Y, 0.12f, 0.13f);
        Assert.InRange(point.Z, 0.995f, 1.005f);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CustomStripedPanelsStayStraightAcrossDepthSteps(bool flipped)
    {
        const int width = 48;
        const int height = 100;
        var colors = new byte[768];
        byte[] palette = [28, 40, 55, 231, 205, 124];
        palette.CopyTo(colors, 0);
        var pixels = new byte[width * height * 4];
        var depth = new byte[width * height];
        for (var y = 0; y < height; y++)
        for (var x = 0; x < width; x++)
        {
            var i = y * width + (flipped ? width - 1 - x : x);
            var sx = x + 8.5f;
            var sy = y - 157.5f;
            var relief = y < 50 ? 0.06f : 0.16f;
            var along = sx / 64 + relief - 0.5f;
            var z = (32 * (along + relief - 0.5f) - sy) / 80;
            depth[i] = (byte)MathF.Round(200 - (along + relief - 0.5f + 0.8f * z) * MathF.Sqrt(2400));
            if (y is >= 46 and < 54) continue;
            palette.AsSpan(x / 2 % 2 * 3, 3).CopyTo(pixels.AsSpan(i * 4));
            pixels[i * 4 + 3] = 255;
        }
        var group = new ChunkBuilder().S16(20004).U32(1)
            .U32((uint)SceneExporter.FacingFlag(4)).U32(3).U32(1)
            .U32(1).S32(0).S32(8).S32(-58).F32(0).U32(flipped ? 1u : 0u).F32(0).F32(0);
        var frame = new SpriteArt.Frame { Width = width, Height = height, Rgba = pixels, Depth = depth };
        var file = new IffFile(ChunkBuilder.File(("OBJD", 1, new byte[256]), ("DGRP", 1, group.ToArray()),
            ("PALT", 1, new ChunkBuilder().U32(1).U32(256).U32(0).U32(0).Raw(colors).ToArray()),
            ("SPR2", 1, SpriteArt.EncodeSprite([frame], 1, colors))), "striped-panels.iff");
        var chunk = file.Find(ResourceType.Objd, 1)!;
        var entry = new ObjectEntry(0, ObjectScan.Downloads, file.Source, file, chunk, Objd.Read(file, chunk), null);
        var draw = DrawGroup.Read(file, file.Find(ResourceType.Dgrp, 1)!);
        var source = SceneExporter.SelectedImage(draw, 4, 0, 3)!;
        var result = SceneExporter.DiagonalArt(entry, 1, source, null, 4)!;
        foreach (var row in new[] { 105, 166 })
        {
            var stripe = new List<int>();
            for (var x = 54; x < 82; x++)
            {
                var column = Enumerable.Range(row, 13).Select(y => (y * 128 + x) * 4).ToArray();
                Assert.All(column, i => Assert.True(result.Color[i + 3] >= 254));
                var red = column.Select(i => result.Color[i]).ToArray();
                Assert.InRange(red.Max() - red.Min(), 0, 2);
                stripe.Add(red[0]);
            }
            Assert.True(stripe.Max() - stripe.Min() > 185);
        }
        Assert.Contains(Enumerable.Range(120, 35), y => result.Color[(y * 128 + 64) * 4 + 3] == 0);
        Assert.NotSame(result, SceneExporter.DiagonalArt(entry, 1, source with { Zoom = 2 }, null, 4));
    }

    [Theory]
    [InlineData(0.25f)]
    [InlineData(0.82f)]
    public void CustomBoxKeepsItsDepthAndOffCenterMarkFromFourViews(float projection)
    {
        const int size = 128;
        const float radius = 0.32f;
        var colors = new byte[768];
        byte[] palette = [120, 55, 24, 246, 202, 32, 32, 58, 160, 38, 156, 63];
        palette.CopyTo(colors, 0);
        var group = new ChunkBuilder().S16(20004).U32(4);
        var frames = new List<SpriteArt.Frame>();
        foreach (var direction in new[] { 4, 2, 0, 6 })
        {
            var rear = direction is 0 or 6;
            var sign = direction is 4 or 0 ? 1 : -1;
            var front = rear ? 1 : projection;
            var back = rear ? 1 - projection : 0;
            var pixels = new byte[size * size * 4];
            var depth = new byte[size * size];
            Array.Fill(depth, byte.MaxValue);
            for (var y = 0; y < size; y++)
            for (var x = 0; x < size; x++)
            {
                var sx = sign * (x + 0.5f - 64);
                var sy = y + 0.5f - 176;
                var normal = Math.Min(front, Math.Min(radius + 0.5f - sx / 64, (sy + 128 - sx / 2 + 32) / 64));
                var along = sx / 64 + normal - 0.5f;
                var z = (32 * (along + normal - 0.5f) - sy) / 80;
                if (normal < back || along < -radius || z < 1) continue;
                var i = y * size + x;
                depth[i] = (byte)MathF.Round(200 - (along + normal - 0.5f + 0.8f * z) * MathF.Sqrt(2400));
                var material = z >= 1.599f ? 0 : normal < front ? (sign > 0 ? 2 : 3) : sign * along < -0.1f ? 1 : 0;
                palette.AsSpan(material * 3, 3).CopyTo(pixels.AsSpan(i * 4));
                pixels[i * 4 + 3] = 255;
            }
            group.U32((uint)SceneExporter.FacingFlag(direction)).U32(3).U32(1)
                .U32(1).S32(frames.Count).S32(-64).S32(-48).F32(0).U32(0).F32(0).F32(0);
            frames.Add(new SpriteArt.Frame { Width = size, Height = size, Rgba = pixels, Depth = depth });
        }
        var file = new IffFile(ChunkBuilder.File(("OBJD", 1, new byte[256]), ("DGRP", 1, group.ToArray()),
            ("PALT", 1, new ChunkBuilder().U32(1).U32(256).U32(0).U32(0).Raw(colors).ToArray()),
            ("SPR2", 1, SpriteArt.EncodeSprite(frames, 1, colors))), "custom-box.iff");
        var chunk = file.Find(ResourceType.Objd, 1)!;
        var entry = new ObjectEntry(0, ObjectScan.Downloads, file.Source, file, chunk, Objd.Read(file, chunk), null);
        var draw = DrawGroup.Read(file, file.Find(ResourceType.Dgrp, 1)!);
        SceneExporter.WallArtView View(int v) => SceneExporter.DiagonalArt(entry, 1,
            SceneExporter.SelectedImage(draw, 4, 0, 3), SceneExporter.SelectedImage(draw, 2, 0, 3), v)!;

        var face = View(4);
        var row = (int)Math.Round(136 + 32 * Math.Sqrt(2) * projection);
        Assert.True(face.Color[(row * size + 45) * 4 + 1] > 170);
        Assert.True(face.Color[(row * size + 83) * 4 + 1] < 80);
        foreach (var direction in new[] { 2, 6 })
        {
            var profile = View(direction);
            Assert.Equal(profile.Width * 240, profile.Depth.Length);
            Assert.Equal(4 * profile.Depth.Length, profile.Color.Length);
            var expected = (int)Math.Round(projection * 64 * Math.Sqrt(2));
            for (var y = 136; y <= 160; y++)
            {
                var columns = Enumerable.Range(0, profile.Width)
                    .Where(x => profile.Color[(y * profile.Width + x) * 4 + 3] >= 128).ToArray();
                Assert.InRange(columns.Length, expected - 2, expected + 2);
                Assert.Equal(columns.Length, columns[^1] - columns[0] + 1);
                Assert.Equal(8, direction == 2 ? columns[0] - profile.Width / 2 : profile.Width / 2 - columns[^1] - 1);
                var center = y * profile.Width + columns[columns.Length / 2];
                Assert.True(profile.Color[4 * center + (direction == 2 ? 1 : 2)] > 145);
            }
        }
    }

    [InstalledFact]
    public void DiagonalArtReconstructsTheBoxFaceAndBothHornTipsFromInstalledDepth()
    {
        var registry = ObjectRegistry.Scan(E2EHarness.RequireGameDir(5));
        SceneExporter.WallArtView View(uint guid, int view = 4)
        {
            var entry = Assert.IsType<ObjectEntry>(registry.Find(guid));
            var id = entry.Definition[ObjdField.BaseGraphic];
            var group = DrawGroup.Read(entry.File, entry.File.Find(ResourceType.Dgrp, id)!);
            var first = SceneExporter.SelectedImage(group, 4, 0, 3)!;
            var second = SceneExporter.SelectedImage(group, 2, 0, 3)!;
            var result = SceneExporter.DiagonalArt(entry, id, first, second, view);
            Assert.NotNull(result);
            Assert.Same(result, SceneExporter.DiagonalArt(entry, id, first, second, view));
            return result;
        }

        static IEnumerable<int> Solid(SceneExporter.WallArtView view) =>
            Enumerable.Range(0, 128 * 240).Where(i => view.Color[i * 4 + 3] >= 128);

        var phone = View(0x6b264238);
        var receiver = Solid(phone).Where(i => i / 128 == 140 && phone.Depth[i] < 149).ToArray();
        Assert.NotEmpty(receiver);
        Assert.All(receiver, i => Assert.True(i % 128 < 64));
        foreach (var x in new[] { 66, 69, 72 })
            Assert.True(phone.Color[(140 * 128 + x) * 4 + 1] < 118);

        var mask = View(0x06fe9fa5);
        int MaskGreen(int x, int y) => mask.Color[(y * 128 + x) * 4 + 1];
        for (var y = 96; y <= 106; y++)
            Assert.InRange(Math.Abs(MaskGreen(53, y) - MaskGreen(74, y)), 0, 20);
        Assert.True(MaskGreen(53, 84) - MaskGreen(53, 87) > 60);

        var shield = View(0xa13f39cf);
        Assert.True(shield.Color[(83 * 128 + 58) * 4 + 1] < 70);
        Assert.True(shield.Color[(83 * 128 + 69) * 4 + 1] > 175);

        var portrait = View(0x7d2089b6);
        var rightHalf = View(0xa1716327);
        var leftHalf = View(0xa1931c1d);
        var soda = View(0xc7d177e1);
        var poster = View(0x724ca405);
        foreach (var y in new[] { 75, 90, 105 })
        {
            var row = y * 128;
            var frame = Solid(portrait).Where(i => i / 128 == y).ToArray();
            Assert.InRange(frame.Length, 42, 44);
            Assert.InRange(frame[0] + frame[^1] - 2 * row, 126, 128);
            Assert.InRange(Math.Abs(portrait.Color[frame[0] * 4] - portrait.Color[frame[^1] * 4]), 0, 10);
            for (var x = 0; x < 128 - 90; x++)
                Assert.True(leftHalf.Color[4 * (row + x + 90) + 3] >= 128 || rightHalf.Color[4 * (row + x) + 3] >= 128);
            var gold = Solid(rightHalf).Last(i => i / 128 == y);
            Assert.True(rightHalf.Color[gold * 4] > 220);
            foreach (var print in new[] { soda, poster })
            {
                var pixels = Solid(print).Where(i => i / 128 == y).ToArray();
                Assert.Equal(pixels[^1] - pixels[0] + 1, pixels.Length);
                var edge = pixels[^1] * 4;
                if (print == soda) Assert.True(print.Color[edge] > print.Color[edge + 1] + 40);
                else Assert.True(print.Color[edge] < 16);
            }
        }

        var box = View(0x2f92cd8f);
        var columns = Solid(box).Select(i => i % 128).ToArray();
        Assert.InRange(columns.Max() - columns.Min(), 75, 92);
        Assert.InRange(columns.Average(), 62, 65);
        var relief = Solid(box).Select(i => 89 + i / 128 / 2 - box.Depth[i]).ToArray();
        Assert.True(relief.Max() - relief.Min() > 10);

        foreach (var side in new[] { 2, 6 })
        {
            var profile = Solid(View(0x2f92cd8f, side)).Select(i => i % 128).ToArray();
            Assert.InRange(profile.Max() - profile.Min(), 15, 44);
            Assert.Equal(side == 2 ? 72 : 55, side == 2 ? profile.Min() : profile.Max());
        }

        var mount = View(0x89173b24);
        for (var y = 95; y <= 101; y++)
        for (var x = 52; x <= 74; x++)
            Assert.True(mount.Color[(y * 128 + x) * 4 + 3] >= 128);
        var horns = Solid(mount).Where(i => i / 128 < 83).ToArray();
        Assert.True(horns.Count(i => i % 128 < 38) > 25);
        Assert.True(horns.Count(i => i % 128 > 89) > 25);

        var frames = Solid(View(0x8dab571f)).Select(i => i / 128).Distinct().ToArray();
        Assert.Equal(2, frames.Zip(frames.Skip(1)).Count(pair => pair.Second - pair.First > 3));
        foreach (var side in new[] { 2, 6 })
        {
            var profile = Solid(View(0x8dab571f, side)).Select(i => i % 128).ToArray();
            Assert.InRange(profile.Max() - profile.Min(), 1, 4);
        }
    }

    [InstalledFact]
    public void LayeredPanelsStayCenteredAndProfilesMeetTheWall()
    {
        var registry = ObjectRegistry.Scan(E2EHarness.RequireGameDir(5));
        SceneExporter.WallArtView View(uint guid, int facing)
        {
            var entry = registry.Find(guid)!;
            var id = entry.Definition[ObjdField.BaseGraphic];
            var group = DrawGroup.Read(entry.File, entry.File.Find(ResourceType.Dgrp, id)!);
            return SceneExporter.DiagonalArt(entry, id, SceneExporter.SelectedImage(group, 4, 0, 3),
                SceneExporter.SelectedImage(group, 2, 0, 3), facing)!;
        }
        static int[] Columns(SceneExporter.WallArtView view, int y) =>
            Enumerable.Range(0, 128).Where(x => view.Color[(y * 128 + x) * 4 + 3] >= 128).ToArray();

        var mirror = Columns(View(0x9d4b03a5, 4), 105);
        Assert.InRange(mirror.Length, 42, 48);
        Assert.InRange(mirror[0] + mirror[^1], 126, 128);
        var door = View(0x0d066722, 4);
        foreach (var y in new[] { 70, 100, 150, 195 })
        {
            var frame = Columns(door, y);
            Assert.InRange(frame[0] + frame[^1], 126, 128);
            var bars = frame.Where(x => x is >= 46 and < 82).ToArray();
            Assert.InRange(bars.Length, 6, 8);
            Assert.InRange(bars[0] + bars[^1], 126, 128);
            Assert.InRange(Math.Abs(door.Color[(y * 128 + bars[0]) * 4] - door.Color[(y * 128 + bars[3]) * 4]), 0, 18);
        }
        foreach (var guid in new[] { 0x9d4b03a5u, 0x0d066722u, 0x70ba06bfu, 0xf3e2a8bcu })
        foreach (var facing in new[] { 2, 6 })
        {
            var side = Columns(View(guid, facing), 100);
            Assert.Equal(facing == 2 ? 72 : 55, facing == 2 ? side[0] : side[^1]);
            Assert.Equal(side[^1] - side[0] + 1, side.Length);
        }
    }

    [InstalledFact]
    public void DiagonalPanelsKeepOpaqueDoorsOpenPanesAndContinuousWideFixtures()
    {
        var registry = ObjectRegistry.Scan(E2EHarness.RequireGameDir(5));
        const int width = 128;
        const SceneExporter.MountJoin left = SceneExporter.MountJoin.Left;
        const SceneExporter.MountJoin right = SceneExporter.MountJoin.Right;
        SceneExporter.WallArtView Front(uint guid, SceneExporter.MountJoin joins = SceneExporter.MountJoin.None, int view = 4, bool reverse = false)
        {
            var entry = Assert.IsType<ObjectEntry>(registry.Find(guid));
            var id = entry.Definition[ObjdField.BaseGraphic];
            var group = DrawGroup.Read(entry.File, entry.File.Find(ResourceType.Dgrp, id)!);
            return Assert.IsType<SceneExporter.WallArtView>(SceneExporter.DiagonalArt(entry, id,
                SceneExporter.SelectedImage(group, reverse ? 0 : 4, 0, 3),
                SceneExporter.SelectedImage(group, reverse ? 6 : 2, 0, 3), view, joins: joins));
        }
        static int[] Row(SceneExporter.WallArtView view, int y) =>
            Enumerable.Range(0, width).Where(x => view.Color[(y * width + x) * 4 + 3] >= 128).ToArray();

        var lamp = Assert.IsType<ObjectEntry>(registry.Find(0x2d773bf9));
        var unlit = Front(0x2d773bf9);
        var litGroup = (ushort)(lamp.Definition[ObjdField.BaseGraphic] + lamp.Definition.ThumbnailGraphicIndex);
        var litDraw = DrawGroup.Read(lamp.File, lamp.File.Find(ResourceType.Dgrp, litGroup)!);
        var lit = Assert.IsType<SceneExporter.WallArtView>(SceneExporter.DiagonalArt(lamp, litGroup,
            SceneExporter.SelectedImage(litDraw, 4, 0, 3), SceneExporter.SelectedImage(litDraw, 2, 0, 3), 4));
        static int WhitePixels(SceneExporter.WallArtView art) => Enumerable.Range(0, art.Depth.Length)
            .Count(i => art.Color[i * 4 + 3] >= 128 && art.Color[i * 4] >= 205 &&
                        art.Color[i * 4 + 1] >= 205 && art.Color[i * 4 + 2] >= 205);
        Assert.True(WhitePixels(lit) > WhitePixels(unlit) + 300);
        foreach (var state in new[] { lit, unlit })
        {
            var columns = Enumerable.Range(0, state.Depth.Length / width).SelectMany(y => Row(state, y)).Distinct().ToArray();
            Assert.True(columns.Length >= 50);
            Assert.Equal(columns.Max() - columns.Min() + 1, columns.Length);
        }

        var sconce = Front(0x92c87dc0);
        foreach (var x in new[] { 48, 49, 50 })
            Assert.True(sconce.Color[(width * 75 + x) * 4 + 1] > 220);
        for (var y = 80; y < 125; y++)
        for (var x = 69; x <= 80; x++)
            Assert.True(sconce.Color[(width * y + x) * 4 + 3] >= 128);

        var framed = Front(0x2e10faec);
        for (var y = 90; y < 136; y++)
        {
            foreach (var x in new[] { 26, 28, 99, 101 })
            {
                var pixel = (y * width + x) * 4;
                Assert.True(framed.Color[pixel + 3] >= 128);
                Assert.True(framed.Color[pixel] - framed.Color[pixel + 2] > 35);
            }
            if (y > 92) continue;
            for (var x = 33; x < 94; x++)
                Assert.InRange(Math.Abs(framed.Depth[y * width + x] - framed.Depth[93 * width + x]), 0, 4);
        }

        var cabinet = Front(0xd08e587d);
        var outliers = 0;
        for (var y = 114; y <= 120; y++)
        for (var x = 70; x <= 94; x++)
        {
            var p = (y * width + x) * 4 + 1;
            var rgb = cabinet.Color;
            Assert.True(rgb[p + 2] >= 128);
            var mean = (rgb[p - 8] + rgb[p - 4] + rgb[p + 4] + rgb[p + 8]) / 4f;
            if (Math.Abs(rgb[p] - mean) > 25) outliers++;
        }
        Assert.InRange(outliers, 0, 6);

        foreach (var shelf in new[] { Front(0x34bda724), Front(0xd114ad90) })
        {
            var outline = Row(shelf, 90);
            Assert.True(outline.Length >= 80);
            for (var y = 74; y <= 190; y++)
                Assert.Equal(outline, Row(shelf, y));
            foreach (var y in new[] { 121, 163 })
            {
                var back = width * y + 64;
                Assert.True(shelf.Depth[back] > shelf.Depth[back - 3 * width] + 20);
                Assert.InRange(shelf.Depth[back + 8 * width] - shelf.Depth[back], 2, 6);
            }
        }

        var rounded = Front(0x4008dbb7);
        Assert.InRange(Row(rounded, 56).Length, 10, 40);
        Assert.True(Row(rounded, 58).Length < Row(rounded, 62).Length);
        Assert.True(Row(rounded, 62).Length < Row(rounded, 72).Length);
        var casement = Front(0xec02001d);
        for (var y = 70; y <= 98; y++)
            Assert.Equal(Row(casement, 80), Row(casement, y));

        var shutter = Front(0x79934509, right);
        var crown = Front(0x3eb768ae, left | right);
        var trimLeft = SceneExporter.MatchPanelSlopes(shutter, null, crown);
        var trimCenter = SceneExporter.MatchPanelSlopes(crown, shutter, null);
        for (var y = 50; y <= 52; y++)
            Assert.InRange(Math.Abs(trimLeft.Color[(width * y + 108) * 4 + 1] -
                trimCenter.Color[(width * y + 19) * 4 + 1]), 0, 10);
        var recessedCrown = Front(0x1cc25f0f, left | right, 0);
        Assert.DoesNotContain(64, Row(recessedCrown, 98));
        Assert.DoesNotContain(64, Row(recessedCrown, 133));

        var loftLeft = Front(0x85881b72, right, 0);
        var loftCenter = Front(0xafd436e9, left | right, 0);
        var loftRight = Front(0x4b2955cd, left, 0);
        for (var y = 154; y <= 157; y++)
        for (var x = 86; x <= 87; x++)
            Assert.True(loftLeft.Color[(y * width + x) * 4 + 3] >= 180);
        Assert.True(Enumerable.Range(72, 16).Average(x => (int)loftLeft.Color[(166 * width + x) * 4 + 3]) >= 210);
        foreach (var y in new[] { 121, 190 })
        {
            double Rail(SceneExporter.WallArtView panel) => Enumerable.Range(48, 32)
                .Average(x => (int)panel.Color[(width * y + x) * 4 + 1]);
            Assert.InRange(Math.Abs(Rail(loftLeft) - Rail(loftCenter)), 0, 35);
            Assert.InRange(Math.Abs(Rail(loftCenter) - Rail(loftRight)), 0, 35);
        }
        foreach (var reverse in new[] { false, true })
        {
            var barred = Front(reverse ? 0x061eaa92u : 0x063cdd1fu, reverse: reverse);
            var bars = Row(barred, 45);
            Assert.Equal(7, bars.Count(x => !bars.Contains(x - 1)));
            foreach (var y in new[] { 85, 110, 150, 180, 215 })
                Assert.Equal(bars, Row(barred, y));
            for (var y = 0; y < 240; y++)
                Assert.DoesNotContain(Row(barred, y), x => x is < 16 or > 111);

            var semi = Front(reverse ? 0xcdfbdcc8u : 0x4d7ad5e2u, reverse: reverse);
            var middle = Row(semi, 90);
            Assert.True(middle[^1] - middle[0] >= 82);
            foreach (var y in new[] { 65, 134 })
            {
                var edge = Row(semi, y);
                Assert.InRange(Math.Abs(reverse ? edge[^1] - middle[^1] : edge[0] - middle[0]), 0, 3);
                Assert.True((reverse ? edge[0] - middle[0] : middle[^1] - edge[^1]) >= 12);
            }
        }
        var miniature = Front(0x6097b4ba);
        Assert.Contains(64, Row(miniature, 134));
        foreach (var y in new[] { 58, 59, 89 })
        {
            var trim = Enumerable.Range(42, 44).Select(x => (int)miniature.Color[(width * y + x) * 4 + 1]).ToArray();
            Assert.True(trim.Max() - trim.Min() > 0);
            Assert.All(Enumerable.Range(42, 44), x => Assert.Contains(x, Row(miniature, y)));
        }

        var factory = Front(0xf0051527);
        for (var y = 30; y < 225; y++)
        {
            var frame = Row(factory, y);
            Assert.InRange(frame[0], 18, 21);
            Assert.InRange(frame[^1], 106, 109);
        }
        foreach (var y in new[] { 40, 65, 90, 115, 140, 165 })
        foreach (var x in new[] { 40, 64, 87 })
            Assert.InRange((int)factory.Color[(y * width + x) * 4 + 3], 115, 145);

        var antlerLeft = Front(0x62b5e83d);
        var antlerRight = Front(0x62c3deff);
        int Coverage(int x, int y) => Math.Max(antlerLeft.Color[(y * width + x) * 4 + 3],
            antlerRight.Color[(y * width + x - 90) * 4 + 3]);
        for (var y = 52; y < 88; y++)
        for (var x = 98; x < 119; x++)
            Assert.True(Coverage(x, y) >= 210);
        Assert.Equal(0, Coverage(94, 29));
        Assert.Equal(0, Coverage(124, 29));
        Assert.DoesNotContain(Row(antlerRight, 49), x => x >= 70);

        var marquis = Front(0x160ae1d3);
        for (var y = 85; y < 220; y++)
        {
            var wood = Row(marquis, y);
            Assert.Equal(wood[^1] - wood[0] + 1, wood.Length);
        }

        var bubbles = Front(0x0dced295);
        var bands = 0;
        var previous = -10;
        for (var y = 0; y < 240; y++)
        {
            if (Row(bubbles, y).Length < 4) continue;
            if (y - previous > 3) bands++;
            previous = y;
        }
        Assert.Equal(5, bands);
        foreach (var y in new[] { 60, 117 })
        {
            var rim = Row(bubbles, y);
            Assert.DoesNotContain((rim[0] + rim[^1]) / 2, rim);
        }
        foreach (var y in new[] { 162, 183, 195 })
        {
            var rim = Row(bubbles, y);
            Assert.Equal(rim[^1] - rim[0] + 1, rim.Length);
        }

        var deko = Front(0xcff95c96);
        foreach (var y in new[] { 117, 162, 195, 230 })
        {
            var frame = Row(deko, y);
            Assert.InRange(frame[0] + frame[^1], 126, 128);
        }
        foreach (var reverse in new[] { false, true })
        {
            var arch = Front(reverse ? 0xee1d7354u : 0x0fbc2855u, reverse: reverse);
            Assert.Contains(64, Row(arch, 60));
            for (var y = 110; y < 240; y++)
                Assert.DoesNotContain(Row(arch, y), x => x is >= 40 and < 88);

            var gilded = Front(reverse ? 0x8e3a4c8eu : 0x8ff71c13u, reverse: reverse);
            var ornate = Front(reverse ? 0xb75d4e8au : 0xdd89268cu, reverse: reverse);
            for (var y = 90; y < 140; y++)
            {
                var pane = Row(gilded, y);
                Assert.Equal(pane[^1] - pane[0] + 1, pane.Length);
                var trim = Row(ornate, y);
                Assert.InRange(trim[0], 18, 22);
                Assert.InRange(trim[^1], 105, 109);
                Assert.Equal(trim[^1] - trim[0] + 1, trim.Length);
            }
            var glass = Front(reverse ? 0x41412eacu : 0x1f922962u, reverse: reverse);
            int Alpha(int x, int y) => glass.Color[(y * width + (reverse ? width - 1 - x : x)) * 4 + 3];
            for (var y = 25; y < 227; y++)
            {
                Assert.True(Alpha(28, y) >= 240 && Alpha(98, y) >= 240);
                Assert.InRange(Alpha(64, y), 70, 95);
            }
            for (var y = 135; y < 180; y++)
            {
                Assert.True(Alpha(89, y) >= 240 && Alpha(90, y) >= 240);
                for (var x = 78; x <= 86; x++) Assert.InRange(Alpha(x, y), 60, 110);
                Assert.InRange(Alpha(93, y), 60, 110);
            }
        }
        var stained = Front(0x0ef6a379);
        foreach (var y in new[] { 60, 117, 162 })
        {
            var stones = Row(stained, y);
            Assert.Equal(127, stones[0] + stones[^1]);
        }
        var shutterLeft = Row(Front(0xbd1167f0, right), 127);
        var shutterRight = Row(Front(0xf08b403e, left), 127);
        Assert.Equal(90, shutterLeft[^1] - shutterRight[0] + 1);
        Assert.InRange(Math.Abs(shutterLeft.Length - shutterRight.Length), 0, 2);
        var bay = Front(0xf283435c, left | right);
        Assert.InRange(Row(bay, 127).Length, 12, 26);
        for (var y = 180; y < 198; y++)
        {
            foreach (var x in new[] { 46, 47, 48 })
                Assert.True(bay.Color[(y * width + x) * 4 + 1] >= 140);
            for (var x = 52; x < 72; x++)
                Assert.True(bay.Color[(y * width + x) * 4 + 1] < 145);
        }
        var shutters = Front(0x58fc05e0);
        for (var y = 105; y <= 125; y++)
        {
            var row = Row(shutters, y);
            Assert.Contains(28, row);
            Assert.Contains(99, row);
            Assert.DoesNotContain(64, row);
        }
        var bamboo = Front(0xbc7b8666);
        for (var y = 160; y <= 163; y++)
        for (var x = 79; x <= 82; x++)
            Assert.True(bamboo.Color[(y * width + x) * 4 + 3] >= 200);
        Assert.DoesNotContain(75, Row(bamboo, 78));
        Assert.True(bamboo.Color[(78 * width + 74) * 4 + 3] < 64);
        foreach (var y in new[] { 183, 195, 260, 271 }) Assert.Equal(90, Row(bay, y).Length);
        foreach (var side in new[] { 2, 6 })
        {
            var profile = Front(0xf283435c, left | right, side);
            int Alpha(int x, int y)
            {
                var column = profile.Width / 2 + (side == 2 ? 8 + x : -9 - x);
                return profile.Color[(y * profile.Width + column) * 4 + 3];
            }
            Assert.True(profile.Width >= 154);
            Assert.True(Enumerable.Range(13, 56).Count(x => Alpha(x, 110) < 128) >= 50);
            for (var y = 160; y < 204; y++)
            for (var x = 13; x < 69; x++)
                Assert.True(Alpha(x, y) >= 128, $"Missing seat at ({x}, {y}) in view {side}");
        }
        var insideLeft = Front(0x14185ee3, right, reverse: true);
        var insideRight = Front(0x720e3358, left, reverse: true);
        for (var y = 80; y < 220; y++)
        {
            Assert.True(Row(insideLeft, y)[0] >= 19);
            Assert.True(Row(insideRight, y)[^1] <= 108);
        }
        var recessed = Front(0xf283435c, left | right, 0, reverse: true);
        for (var y = 74; y <= 88; y++)
        {
            var bars = Row(recessed, y);
            Assert.Contains(49, bars);
            Assert.Contains(77, bars);
            Assert.DoesNotContain(64, bars);
        }
        var grille = Front(0xcbfe4435, left | right, 0);
        var grilleLeft = Front(0x25df4a66, right, 0);
        var grilleRight = Front(0xf93b4034, left, 0);
        foreach (var y in new[] { 94, 110, 126, 142 })
        {
            Assert.Contains(108, Row(grilleLeft, y));
            Assert.Equal(90, Row(grille, y).Length);
            Assert.Contains(19, Row(grilleRight, y));
        }
        var fan = Front(0xe1c81ee2, left | right);
        Assert.Equal(90, Row(fan, 60).Length);
        Assert.Contains(Enumerable.Range(78, 88), y => Row(grille, y).Length > 60);
        Assert.Contains(Enumerable.Range(78, 88), y => Row(grille, y).Length < 30);
    }

    [InstalledFact]
    public void LoweredWallsReachBothJambsOfTheInstalledWoodDoor()
    {
        var game = E2EHarness.RequireGameDir(5);
        var walls = Assert.IsType<IffFile>(SimsEngine.World.FloorCatalog.TryOpenCoreIff(game, "walls.iff"));
        var registry = ObjectRegistry.Scan(game);
        foreach (var face in new[] { 0, 1 })
        {
            var (start, end) = SceneExporter.LoweredDoorStyle(walls, SceneExporter.WallStyleArt.Base(3), 1, face).DoorGap;
            Assert.InRange(start, 8, 20);
            Assert.InRange(end, 108, 120);
        }
        var mask = Sprite.Read(walls, walls.Find(ResourceType.Spr1, SceneExporter.WallMaskId(3, false, 2))!).Frames[1];
        foreach (var (guid, reverse) in new[] { (0xf3e2a8bcu, false), (0x6da6f675u, true) })
        {
            var entry = Assert.IsType<ObjectEntry>(registry.Find(guid));
            var style = new SceneExporter.WallStyleArt(null, 0, 3, entry, reverse);
            var (start, end) = SceneExporter.LoweredDoorStyle(walls, style, 1, 2).DoorGap;
            Assert.InRange(start, 24, 40);
            Assert.InRange(end, 88, 104);
            foreach (var scale in new[] { 1, 2, 4 })
            {
                var width = 128 / scale;
                var height = 64 / scale;
                var pixels = new byte[width * height * 4];
                pixels.AsSpan().Fill(255);
                SceneExporter.CutLoweredDoor(pixels, width, height, 2, start, end);
                byte Alpha(int x) => pixels[((height / 2) * width + x / scale) * 4 + 3];
                Assert.Equal(255, Alpha(12));
                Assert.Equal(0, Alpha(64));
                Assert.Equal(255, Alpha(116));
                pixels.AsSpan().Fill(255);
                SceneExporter.TrimDoorJunction(pixels, width, height, (ulong)start << 56);
                Assert.Equal(255, Alpha(76));
                Assert.Equal(0, Alpha(120));
            }
            var wall = new byte[128 * 240 * 4];
            wall.AsSpan().Fill(255);
            SceneExporter.CutDiagonalOpening(wall, 128, 240, mask, style);
            for (var x = 0; x < 128; x++)
                Assert.Equal(x < start || x >= end, wall[(224 * 128 + x) * 4 + 3] != 0);
        }
    }

    [InstalledFact]
    public void TwoTileWindowRepairsAnUnrelatedPanelMaskAndPreviewsBothDiagonalTiles()
    {
        var game = E2EHarness.RequireGameDir(5);
        var registry = ObjectRegistry.Scan(game);
        using var profile = E2EHarness.CreateIsolatedProfile(game, 5);
        using var session = new ServerSession(profile, 5);
        var commands = new Commands(session);
        commands.Run("mode", new { mode = "build" });
        commands.Run("view", new { editing = true });
        commands.Run("walls", new { mode = "up" });
        var world = session.World!;
        world.FamilyBudget!.AlterFamilyBudget(0, -50000);
        commands.Run("architecture", new { command = "WALL_LINE", x = 21, y = 38, x2 = 23, y2 = 36, level = 1, style = 1 });
        commands.Run("scene");
        var target = new { guid = 0x14ae1e58u, x = 22 * 16 + 8, y = 36 * 16 + 8, level = 1, direction = 16 };
        var preview = commands.Run("previewObject", target);
        Assert.True(preview.GetProperty("valid").GetBoolean());
        var opening = preview.GetProperty("wallPreview").GetProperty("scene");
        Assert.Equal(2, opening.GetProperty("sprites").GetArrayLength());
        var id = commands.Run("buyObject", target).GetProperty("objectID").GetInt16();
        var parts = world.MultiTileMembers(world.ObjectById(id)!);
        Assert.Equal(4, parts.Count);
        foreach (var part in parts)
        {
            var entry = registry.Find(unchecked((uint)part.TypeRecord!.Key))!;
            var original = new SceneExporter.WallStyleArt(entry.File, entry.Definition.Fields[81], 0);
            Assert.Equal(original, SceneExporter.WindowMask(world, part, entry, original));
            var wrong = original with { SpriteBase = 270 };
            var repaired = SceneExporter.WindowMask(world, part, entry, wrong);
            Assert.True(repaired.MirrorMask, entry.Guid.ToString("x8"));
            Assert.Equal(original.SpriteBase == 250 ? 240 : 250, repaired.SpriteBase);
        }
    }

    [InstalledFact]
    public void FullLengthCutoutStopsAtTheShortWindowSillOnBothFaces()
    {
        var registry = ObjectRegistry.Scan(E2EHarness.RequireGameDir(5));
        foreach (var (guid, reverse) in new[] { (0x51f8a92du, false), (0x5199b1bau, true) })
        {
            var entry = Assert.IsType<ObjectEntry>(registry.Find(guid));
            Assert.Equal(0, SceneExporter.WindowSill(entry, reverse, entry.Definition.Fields[81]));
            var sill = SceneExporter.WindowSill(entry, reverse, 350);
            Assert.InRange(sill, 145, 151);
            foreach (var face in new[] { 0, 1 })
            foreach (var zoom in new[] { 0, 1, 2 })
            {
                var scale = 4 >> zoom;
                var mask = Sprite.Read(entry.File, entry.File.Find(ResourceType.Spr1, (ushort)(350 + zoom))!).Frames[face];
                for (var x = 20 / scale; x < 44 / scale; x++)
                {
                    var slope = (face == 0 ? mask.Width - 1 - x : x) / 2;
                    var glass = 120 / scale + slope;
                    var wall = 172 / scale + slope;
                    Assert.False(mask.Opaque[wall * mask.Width + x]);
                    Assert.False(SceneExporter.BelowWindowSill(sill, face, zoom, x, glass));
                    Assert.True(SceneExporter.BelowWindowSill(sill, face, zoom, x, wall));
                }
            }
        }
        var tall = Assert.IsType<ObjectEntry>(registry.Find(0x6e908be7));
        Assert.Equal(0, SceneExporter.WindowSill(tall, true, 350));
    }

    [InstalledFact]
    public void SingleHungWindowKeepsTheWallOutsideItsProjectedJambsAtEveryZoom()
    {
        var registry = ObjectRegistry.Scan(E2EHarness.RequireGameDir(5));
        var entry = Assert.IsType<ObjectEntry>(registry.Find(0x70ba06bf));
        var style = new SceneExporter.WallStyleArt(entry.File, entry.Definition.Fields[81], 0, entry);
        var mask = Sprite.Read(entry.File, entry.File.Find(ResourceType.Spr1, (ushort)(style.SpriteBase + 2))!).Frames[1];
        foreach (var scale in new[] { 1, 2, 4 })
        {
            var width = 128 / scale;
            var height = 240 / scale;
            var wall = new byte[width * height * 4];
            wall.AsSpan().Fill(255);
            SceneExporter.CutDiagonalOpening(wall, width, height, mask, style);
            byte Alpha(int x) => wall[((100 / scale) * width + x / scale) * 4 + 3];
            Assert.Equal(255, Alpha(36));
            Assert.Equal(0, Alpha(64));
            Assert.Equal(255, Alpha(92));
        }
    }

    [InstalledFact]
    public void CustomMountKeepsLayerOffsetsAndDynamicVisibilitySeparateFromInstalledArt()
    {
        var registry = ObjectRegistry.Scan(E2EHarness.RequireGameDir(5));
        var entry = Assert.IsType<ObjectEntry>(registry.Find(0x8dab571f));
        var id = entry.Definition[ObjdField.BaseGraphic];
        var group = DrawGroup.Read(entry.File, entry.File.Find(ResourceType.Dgrp, id)!);
        var source = SceneExporter.SelectedImage(group, 4, 0, 3)!;
        var part = source.Sprites[0];
        var data = entry.Chunk.Data.ToArray();
        void Field(ObjdField field, ushort value) =>
            BinaryPrimitives.WriteUInt16LittleEndian(data.AsSpan(2 * (int)field), value);
        Field(ObjdField.Guid1, 0xbeef);
        Field(ObjdField.DynamicSpritesBaseId, (ushort)part.SpriteId);
        Field(ObjdField.NumDynamicSprites, 1);
        var file = entry.File.WithChunkData(ResourceType.Objd, entry.Chunk.Id, data);
        var chunk = file.Find(ResourceType.Objd, entry.Chunk.Id)!;
        var custom = entry with { File = file, Chunk = chunk, Definition = Objd.Read(file, chunk), Scan = ObjectScan.Downloads };
        var layered = source with { Sprites = [part, part with { Offset2 = part.Offset2 + 5 }] };
        var normal = SceneExporter.DiagonalArt(entry, id, source, null, 4)!;
        var shown = SceneExporter.DiagonalArt(custom, id, layered, null, 4, [1])!;
        static int Area(SceneExporter.WallArtView view) =>
            Enumerable.Range(0, view.Depth.Length).Count(i => view.Color[4 * i + 3] >= 128);
        Assert.True(Area(shown) > Area(normal) * 1.5);
        Assert.Null(SceneExporter.DiagonalArt(custom, id, layered, null, 4, [0]));
        Assert.Same(shown, SceneExporter.DiagonalArt(custom, id, layered, null, 4, [1]));
    }

    private sealed class Commands(ServerSession session)
    {
        public JsonElement Run(string op, object? args = null)
        {
            for (var i = 0; i < 16 && session.World!.HasVisibleBlockingDialog; i++)
            {
                var dialog = session.World.DialogRecords.First(d => d.Visible && d.Blocking && d.State < 2);
                var answer = session.HandleJson("dialogResponse", new { token = dialog.Token, code = 0 });
                Assert.True(answer.GetProperty("ok").GetBoolean(), answer.ToString());
            }
            var response = session.HandleJson(op, args);
            Assert.True(response.GetProperty("ok").GetBoolean(), response.ToString());
            return response.GetProperty("result");
        }
    }

    [InstalledTheory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void DiagonalDoorAdmitsWalkersFromBothRooms(bool raised, bool mirror)
    {
        using var profile = E2EHarness.CreateIsolatedProfile(E2EHarness.RequireGameDir(5), 5);
        using var session = new ServerSession(profile, 5);
        var commands = new Commands(session);
        JsonElement Run(string op, object? args = null) => commands.Run(op, args);
        Run("mode", new { mode = "build" });
        Run("view", new { editing = true });
        session.World!.FamilyBudget!.AlterFamilyBudget(0, -50000);
        int X(int x) => mirror ? 41 - x : x;
        int Vertex(int x) => mirror ? 42 - x : x;
        void Wall(int x, int y, int x2, int y2) =>
            Assert.True(Run("architecture", new { command = "WALL_LINE", x = Vertex(x), y, x2 = Vertex(x2), y2, level = 1, style = 1 })
                .GetProperty("changed").GetInt32() > 0);
        Wall(20, 38, 23, 35);
        Wall(23, 35, 23, 33);
        Wall(23, 33, 18, 33);
        Wall(18, 33, 18, 38);
        Wall(18, 38, 20, 38);
        var entrance = new { guid = 0x9a0d8249u, x = X(21) * 16 + 8, y = 36 * 16 + 8, level = 1, direction = mirror ? 64 : 16 };
        Assert.True(Run("previewObject", entrance).GetProperty("valid").GetBoolean());
        Run("buyObject", entrance);
        if (raised)
        {
            Run("architecture", new { command = "FOUNDATION_HOUSE", x = X(20), y = 34, x2 = 0, y2 = 0, level = 1, height = 4, pattern = 21 });
            Assert.True(session.World.LotFoundation!.HasDiagonalSteps(X(21), 36));
            var steps = new { command = "FOUNDATION_STEPS_ERASE", x = X(21), y = 36, x2 = 0, y2 = 0, level = 1 };
            Run("architecture", steps);
            Assert.False(session.World.LotFoundation!.HasDiagonalSteps(X(21), 36));
            Run("architecture", steps with { command = "FOUNDATION_STEPS" });
            var floor = Run("architecture", new { command = "FLOOR_RECT", x = X(21), y = 36, x2 = 0, y2 = 0, level = 1, treads = true, pattern = 5 });
            Assert.Equal(1, floor.GetProperty("changed").GetInt32());
            Assert.Equal(5, session.World.LotFoundation!.TreadFloor(X(21), 36));
            Run("undo");
            Assert.Equal(0, session.World.LotFoundation!.TreadFloor(X(21), 36));
            Run("redo");
            Assert.Equal(5, session.World.LotFoundation!.TreadFloor(X(21), 36));
            var paper = Run("architecture", new { command = "FOUNDATION_PAINT", x = X(21), y = 36, x2 = 0, y2 = 0, level = 1,
                side = SimsEngine.World.LotFoundation.TreadsSide, pattern = 7 });
            Assert.Equal(1, paper.GetProperty("changed").GetInt32());
            Run("save", new { slot = "door", lot = true });
            Run("load", new { slot = "door" });
            Assert.Equal(new SimsEngine.World.LotFoundation.TreadCovering(7, true), session.World!.LotFoundation!.Covering(X(21), 36));
            Assert.True(session.World!.LotFoundation!.HasDiagonalSteps(X(21), 36));
        }
        Run("view", new { editing = false });
        Run("mode", new { mode = "live" });
        var world = session.World!;
        var parts = world.ObjectsAtTile(X(21), 36, 1).Where(SimulationWorld.IsDoorPart).ToArray();
        Assert.Equal(2, parts.Length);
        Assert.NotEqual(parts[0].RoomWord84, parts[1].RoomWord84);
        var sim = Assert.IsType<XPerson>(world.ObjectById(Run("state").GetProperty("selectedSim").GetInt16()));
        world.PlaceObject(sim, new ObjectPosition(X(23) * 16 + 8, 39 * 16 + 8, 1));
        sim.CurrentActionRecord = null;
        sim.ActionQueueCurrent = sim.ActionQueueEnd = 0;

        void Walk(int tx, int ty)
        {
            var x = X(tx) * 16 + 8;
            var y = ty * 16 + 8;
            var go = Run("groundMenu", new { x, y, level = 1 }).EnumerateArray().First();
            Run("groundInteract", new { x, y, level = 1, interaction = go.GetProperty("interaction").GetInt32(), param0 = go.GetProperty("param0").GetInt32() });
            var crossed = false;
            for (var i = 0; i < 400; i++)
            {
                if (world.HasVisibleBlockingDialog) Run("state");
                session.BatchRun(1);
                if (sim.Position.X >> 4 == X(21) && sim.Position.Y >> 4 == 36 && parts[0][ObjectData.Graphic] != 0)
                    crossed = true;
                if (i > 20 && sim.NativeRoute == null && sim.NativeRouteParents.Count == 0 && sim.CurrentActionRecord == null) break;
            }
            Assert.Equal(new ObjectPosition(x, y, 1), sim.Position);
            Assert.True(crossed);
            Assert.All(parts, part => Assert.Equal(0, part[ObjectData.Graphic]));
        }
        Walk(19, 34);
        Walk(23, 39);
    }

    [InstalledFact]
    public void FurnishedRaisedCornerKeepsItsBackWallAndLetsWalkersClearTheSofa()
    {
        using var profile = E2EHarness.CreateIsolatedProfile(E2EHarness.RequireGameDir(5), 5);
        using var session = new ServerSession(profile, 5);
        var commands = new Commands(session);
        JsonElement Run(string op, object? args = null) => commands.Run(op, args);
        Run("mode", new { mode = "build" });
        Run("view", new { editing = true });
        Run("walls", new { mode = "up" });
        var world = session.World!;
        world.FamilyBudget!.AlterFamilyBudget(0, -50000);
        XObject Furnishing(int x, int y, uint guid) =>
            world.ObjectsAtTile(x, y, 1).Single(o => (uint)(o.TypeRecord?.Key ?? 0) == guid);
        world.PlaceObject(Furnishing(26, 32, 0xd5ca5425), new ObjectPosition(15 * 16 + 8, 40 * 16 + 8, 1));
        foreach (var guid in new[] { 0xfd746ad2u, 0x99e0a9b1u })
            Run("sellObject", new { objectID = Furnishing(26, 30, guid).Id });
        var entry = new { guid = 0x9a0d8249u, x = 26 * 16 + 8, y = 31 * 16 + 8, level = 1, direction = 16 };
        Assert.True(Run("previewObject", entry).GetProperty("valid").GetBoolean());
        Run("buyObject", entry);
        Run("architecture", new { command = "FOUNDATION_HOUSE", x = 24, y = 30, level = 1, x2 = 0, y2 = 0, pattern = 21, height = 4 });
        Assert.True(world.LotFoundation!.HasDiagonalSteps(26, 31));
        var rooms = world.LotRoomMaps[1];
        for (var orientation = 0; orientation < 4; orientation++)
        {
            var mask = SceneExporter.CutawayMatrix(rooms, new LotCamera(orientation, 64, 64), 64,
                [rooms.RoomAt(25, 30)], [], altitudePixels: world.LotFoundation.TileTopLift);
            Assert.Equal(orientation != 2, mask[31 * 64 + 26]);
        }

        Run("view", new { editing = false });
        Run("mode", new { mode = "live" });
        var sim = Assert.IsType<XPerson>(world.ObjectById(Run("state").GetProperty("selectedSim").GetInt16()));
        world.PlaceObject(sim, new ObjectPosition(28 * 16 + 8, 33 * 16 + 8, 1));
        sim.CurrentActionRecord = null;
        sim.ActionQueueCurrent = sim.ActionQueueEnd = 0;
        void Walk(int tx, int ty, bool throughDoor = false)
        {
            var x = tx * 16 + 8;
            var y = ty * 16 + 8;
            var go = Run("groundMenu", new { x, y, level = 1 }).EnumerateArray().First();
            Run("groundInteract", new { x, y, level = 1, interaction = go.GetProperty("interaction").GetInt32(), param0 = go.GetProperty("param0").GetInt32() });
            var crossed = false;
            for (var i = 0; i < 400; i++)
            {
                if (world.HasVisibleBlockingDialog) Run("state");
                session.BatchRun(1);
                crossed |= sim.Position.X == entry.x && sim.Position.Y == entry.y;
                if (i > 90 && sim.NativeRoute == null && sim.NativeRouteParents.Count == 0 && sim.CurrentActionRecord == null) break;
            }
            Assert.Equal(new ObjectPosition(x, y, 1), sim.Position);
            if (throughDoor) Assert.True(crossed);
        }
        Walk(25, 30, throughDoor: true);
        Walk(24, 29);
        Walk(28, 33, throughDoor: true);
        world.PlaceObject(sim, new ObjectPosition(26 * 16 + 3, 31 * 16 + 3, 1));
        Walk(24, 29);
    }

    [InstalledFact]
    public void StarryNightsAndMonticelloKeepDistinctOpeningsDespiteSharingMask250()
    {
        using var profile = E2EHarness.CreateIsolatedProfile(E2EHarness.RequireGameDir(5), 5);
        using var session = new ServerSession(profile, 5);
        var commands = new Commands(session);
        commands.Run("mode", new { mode = "build" });
        commands.Run("view", new { editing = true });
        commands.Run("walls", new { mode = "up" });
        session.World!.FamilyBudget!.AlterFamilyBudget(0, -50000);
        commands.Run("architecture", new { command = "WALL_LINE", x = 18, y = 36, x2 = 26, y2 = 36, level = 1, style = 1 });

        commands.Run("buyObject", new { guid = 0x14ae1e58u, x = 20 * 16 + 8, y = 35 * 16 + 8, level = 1, direction = 1 });
        commands.Run("buyObject", new { guid = 0x5199e127u, x = 24 * 16 + 8, y = 35 * 16 + 8, level = 1, direction = 1 });
        using var scene = session.ReadLatestScene();
        var textures = scene.RootElement.GetProperty("textures");
        var masks = scene.RootElement.GetProperty("sprites").EnumerateArray()
            .Where(sprite => sprite.TryGetProperty("wall", out var wall) && wall.ValueKind == JsonValueKind.Object &&
                wall.GetProperty("x").GetInt32() is >= 20 and <= 24 && wall.GetProperty("y").GetInt32() is 35 or 36)
            .Select(sprite => textures[sprite.GetProperty("texture").GetInt32()].GetProperty("file").GetString()!)
            .Where(file => file.Contains("-obj250-")).ToArray();
        Assert.Equal(2, masks.Length);
        Assert.NotEqual(masks[0], masks[1]);
    }

    [InstalledTheory]
    [InlineData(0x15717e80u, 6110)]
    [InlineData(0x41a50757u, 260)]
    public void WideWindowKeepsBothPanelJoinsOpenFromEveryCameraAngle(uint guid, int leftMask)
    {
        using var profile = E2EHarness.CreateIsolatedProfile(E2EHarness.RequireGameDir(5), 5);
        using var session = new ServerSession(profile, 5);
        var commands = new Commands(session);
        commands.Run("mode", new { mode = "build" });
        commands.Run("view", new { editing = true });
        commands.Run("walls", new { mode = "up" });
        session.World!.FamilyBudget!.AlterFamilyBudget(0, -50000);
        commands.Run("architecture", new { command = "WALL_LINE", x = 18, y = 36, x2 = 26, y2 = 36, level = 1, style = 1 });

        commands.Run("buyObject", new { guid, x = 22 * 16 + 8, y = 35 * 16 + 8, level = 1, direction = 1 });
        foreach (var orientation in new[] { 2, 3, 0, 1 })
        {
            commands.Run("cameraOrientation", new { value = orientation });
            using var scene = session.ReadLatestScene();
            var textures = scene.RootElement.GetProperty("textures");
            var masks = scene.RootElement.GetProperty("sprites").EnumerateArray()
                .Where(sprite => sprite.TryGetProperty("wall", out var wall) && wall.ValueKind == JsonValueKind.Object &&
                    wall.GetProperty("x").GetInt32() is >= 22 and <= 24 && wall.GetProperty("y").GetInt32() is 35 or 36)
                .OrderBy(sprite => sprite.GetProperty("x").GetSingle())
                .Select(sprite => textures[sprite.GetProperty("texture").GetInt32()].GetProperty("file").GetString()!)
                .Where(file => file.Contains("-obj")).ToArray();
            Assert.Equal(3, masks.Length);
            for (var panel = 0; panel < masks.Length; panel++)
                Assert.Contains($"-obj{leftMask + 10 * panel}-", masks[panel]);
        }
    }

    [InstalledFact]
    public void WideMountsRequireContinuousDiagonalWallsAndShareFrontAndBackTiles()
    {
        using var profile = E2EHarness.CreateIsolatedProfile(E2EHarness.RequireGameDir(5), 5);
        using var session = new ServerSession(profile, 5);
        var commands = new Commands(session);
        commands.Run("mode", new { mode = "build" });
        commands.Run("view", new { editing = true });
        commands.Run("walls", new { mode = "up" });
        session.World!.FamilyBudget!.AlterFamilyBudget(0, -50000);
        commands.Run("architecture", new { command = "WALL_LINE", x = 20, y = 38, x2 = 23, y2 = 35, level = 1, style = 1 });
        object Mount(uint guid, int offset = 0) =>
            new { guid, x = (22 - offset) * 16 + 8, y = (35 + offset) * 16 + 8, level = 1, direction = 16 };
        foreach (var (guid, width) in new[] { (0x1b490662u, 2), (0x55acb9e0u, 2), (0x15717e80u, 3), (0x88417facu, 2) })
        {
            var preview = commands.Run("previewObject", Mount(guid));
            Assert.True(preview.GetProperty("valid").GetBoolean(), guid.ToString("x8"));
            Assert.Equal(width, preview.GetProperty("tiles").GetArrayLength());
            Assert.False(commands.Run("previewObject", Mount(guid, 2)).GetProperty("valid").GetBoolean());
        }
        Assert.True(commands.Run("previewObject", Mount(0x39262c4c)).GetProperty("wallArt").GetBoolean());
        Assert.False(commands.Run("previewObject", Mount(0x84e0774c)).GetProperty("wallArt").GetBoolean());
        commands.Run("buyObject", Mount(0x15717e80));
        for (var i = 0; i < 3; i++)
            Assert.Equal(2, session.World.ObjectsAtTile(22 - i, 35 + i, 1).Count(o => session.World.DiagonalMount(o, o.Position) == 16));
    }

    [InstalledFact]
    public void DiagonalMountsSurviveMovingUndoAndReloadWithoutChangingTheWall()
    {
        using var profile = E2EHarness.CreateIsolatedProfile(E2EHarness.RequireGameDir(5), 5);
        using var session = new ServerSession(profile, 5);
        var commands = new Commands(session);
        JsonElement Run(string op, object? args = null) => commands.Run(op, args);
        void Edit()
        {
            Run("mode", new { mode = "build" });
            Run("view", new { editing = true });
            Run("walls", new { mode = "up" });
        }
        Edit();
        session.World!.FamilyBudget!.AlterFamilyBudget(0, -50000);
        const uint window = 0x2256ba70;
        const uint watercolor = 0x8dab571f;
        object Mount(uint guid, int x, int y, int direction) =>
            new { guid, x = x * 16 + 8, y = y * 16 + 8, level = 1, direction };
        var first = Mount(window, 21, 37, 16);
        var second = Mount(window, 22, 36, 16);
        var paint = Mount(watercolor, 21, 37, 16);
        var wall = new { command = "WALL_LINE", x = 21, y = 38, x2 = 23, y2 = 36, level = 1, style = 1 };
        Assert.Equal(2, Run("architecture", wall).GetProperty("changed").GetInt32());
        var preview = Run("previewObject", first);
        Assert.True(preview.GetProperty("valid").GetBoolean());
        Assert.Single(preview.GetProperty("tiles").EnumerateArray());
        var id = Run("buyObject", first).GetProperty("objectID").GetInt16();
        Assert.False(Run("previewObject", paint).GetProperty("valid").GetBoolean());
        Assert.False(Run("previewObject", first).GetProperty("valid").GetBoolean());
        Run("moveObject", new { objectID = id, level = 1, x = 22 * 16 + 8, y = 36 * 16 + 8, direction = 16 });
        Assert.False(Run("previewObject", second).GetProperty("valid").GetBoolean());
        Run("undo");
        Assert.False(Run("previewObject", first).GetProperty("valid").GetBoolean());
        Run("redo");
        Run("buyObject", paint);
        Assert.False(Run("previewObject", paint).GetProperty("valid").GetBoolean());
        Assert.True(Run("previewObject", Mount(watercolor, 21, 37, 1)).GetProperty("valid").GetBoolean());
        Run("save", new { slot = "diagonal", lot = true });
        Run("load", new { slot = "diagonal" });
        Edit();
        var parts = session.World!.ObjectsAtTile(22, 36, 1).Where(o => session.World.DiagonalMount(o, o.Position) == 16).ToArray();
        Assert.Equal(2, parts.Length);
        Assert.Single(session.World.ObjectsAtTile(21, 37, 1), SimulationWorld.IsWallArt);
        Run("sellObject", new { objectID = parts.Single(o => o.MultiTileMasterId == 0).Id });
        Assert.True(Run("previewObject", second).GetProperty("valid").GetBoolean());
        Assert.Equal(1, Run("architecture", wall with { command = "WALL_ERASE" }).GetProperty("changed").GetInt32());
        Assert.Equal(16, session.World.LotRoomMaps[1].DiagonalKind(21, 37));
        Assert.Equal(0, session.World.LotRoomMaps[1].DiagonalKind(22, 36));
        var across = wall with { x = 22, y = 36, x2 = 23, y2 = 37 };
        Assert.Equal(1, Run("architecture", across).GetProperty("changed").GetInt32());
        Assert.False(Run("previewObject", second).GetProperty("valid").GetBoolean());
        Assert.True(Run("previewObject", Mount(watercolor, 22, 36, 64)).GetProperty("valid").GetBoolean());
        Run("cameraOrientation", new { value = 1 });
        Run("buyObject", Mount(window, 22, 36, 4));
        Assert.Equal(2, session.World.ObjectsAtTile(22, 36, 1).Count(o => session.World.DiagonalMount(o, o.Position) == 32));
        Run("walls", new { mode = "down" });
        Run("walls", new { mode = "cutaway" });
        Run("walls", new { mode = "up" });
    }
}
