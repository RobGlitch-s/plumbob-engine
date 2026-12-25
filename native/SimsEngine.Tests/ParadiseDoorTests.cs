using System.Numerics;
using SimsSimulation;

namespace SimsEngine.Tests;

public sealed class ParadiseDoorTests
{
    private const int Width = 240, Height = 360, Open = 16;

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void NothingBehindTheOpenDoorShowsThroughFromTheFront(int rotation)
    {
        var (filling, camera, opening) = GenerationsPack.DoorFrom(rotation, Open);
        var mesh = Assert.Single(filling);
        var corners = mesh.Vertices.Select(vertex =>
        {
            var at = vertex.At + camera * ((opening - vertex.At.Z) / camera.Z);
            return new Vector2(at.X, at.Y);
        }).ToArray();
        for (var y = .12f; y < 2.1f; y += .09f)
        for (var x = -.3f; x <= .3f; x += .05f)
            Assert.True(Covered(new(x, y)), $"The lawn shows at {x:0.00}, {y:0.00}");

        bool Covered(Vector2 point)
        {
            for (var i = 0; i < corners.Length; i += 3)
            {
                float a = Side(corners[i], corners[i + 1]), b = Side(corners[i + 1], corners[i + 2]), c = Side(corners[i + 2], corners[i]);
                if (a >= 0 && b >= 0 && c >= 0 || a <= 0 && b <= 0 && c <= 0) return true;
            }
            return false;

            float Side(Vector2 from, Vector2 to) => (to.X - from.X) * (point.Y - from.Y) - (to.Y - from.Y) * (point.X - from.X);
        }
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void OnlyTheWaterMovesAndItNeverRunsOffThePicture(int rotation)
    {
        var still = Assert.Single(GenerationsPack.DoorFrom(rotation, Open).Filling).Vertices;
        var shore = GenerationsPack.DoorFrom(rotation, Open).Opening - .92f;
        var moved = 0;
        for (var time = .5f; time < 28; time += 1.3f)
        {
            var later = Assert.Single(GenerationsPack.DoorFrom(rotation, Open, time).Filling).Vertices;
            Assert.Equal(still.Select(v => v.At), later.Select(v => v.At));
            foreach (var (before, after) in still.Zip(later))
            {
                if (before.At.Z >= shore + .001f) Assert.Equal(before.Uv, after.Uv);
                else if (before.Uv != after.Uv) moved++;
                Assert.InRange(after.Uv.X, 0, 1);
                Assert.InRange(after.Uv.Y, 0, 1);
            }
        }
        Assert.True(moved > 100);
    }

    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    public void NoGardenIsDrawnFromBehind(int rotation) => Assert.Empty(GenerationsPack.DoorFrom(rotation, Open).Filling);

    [Theory]
    [InlineData("back", 1)]
    [InlineData("back-right", -1)]
    public void TheBackIsShutStoneAllTheWayUp(string view, int side)
    {
        const float wall = .5f, travel = 3.5f, archTop = 2.2f;
        var rise = Art($"paradise-rise-{view}.png", 8 * Width, 4 * Height);
        var open = Art($"paradise-open-{view}.png", 2 * Width, Height);
        for (var stage = 7; stage <= Open; stage++)
        for (var z = .15f; z < archTop - travel * (Open - stage) / Open; z += .05f)
        for (var x = -.3f; x <= .3f; x += .05f)
        {
            var column = (int)(Width / 2 + side * 64 * (wall - x));
            var row = (int)(304 + 32 * (wall + x) - 78.4f * z);
            var solid = Enumerable.Range(0, 2).Any(plane => stage == Open
                ? open[(row * 2 * Width + plane * Width + column) * 4 + 3] > 0
                : rise[(((plane * 2 + stage / 8) * Height + row) * 8 * Width + stage % 8 * Width + column) * 4 + 3] > 0);
            Assert.True(solid, $"The lawn shows through stage {stage} at {x:0.00}, {z:0.00}");
        }
    }

    private static byte[] Art(string name, int width, int height)
    {
        var path = Path.Combine(E2E.GenerationsE2ETests.PackPath("generations"), "files", "Downloads", "local.generations", name);
        var (w, h, rgba) = SpriteArt.ReadPng(File.ReadAllBytes(path), name);
        Assert.Equal((width, height), (w, h));
        return rgba;
    }
}
