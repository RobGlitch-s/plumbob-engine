using System.Numerics;
using SimsSDL.Core;
using SimsSimulation;
using Xunit;

namespace SimsEngine.Tests.Client;

public sealed class EyedropperTests
{
    [Fact]
    public void FocusUsesThePageContainingTheExactKindOfItem()
    {
        (uint? Guid, int Id)[] items = [(null, 1), (null, 4), (1, 0), (4, 0), (5, 0)];
        int Offset(CatalogFocus focus) => focus.Offset(items, 2, 2, item => item.Guid, item => item.Id);
        Assert.Equal(0, Offset(new(null, 4)));
        Assert.Equal(2, Offset(new(4, null)));
        Assert.Equal(4, Offset(new(5, null)));
        Assert.Equal(2, Offset(default));
        Assert.Equal(2, Offset(new(999, null)));
    }

    [Fact]
    public void FloorBrushSelectionPicksAndPreviewsOnlyVisibleStairTreads()
    {
        static LotScene.MeshVertex At(int x, int y, float u, float v) => new(x, y, 0.4f, u, v, 0, 1, 0);
        var steps = new LotScene.Mesh(0, 0, 1, [At(1, 2, 0.5f, 0), At(11, 2, 1, 0.5f), At(1, 8, 0, 0.5f)], layer: 0, unlit: true)
        {
            Raised = true, Treads = new(4, 5, 0, 731),
        };
        var next = steps with { Treads = new(4, 6, 0, 0), Vertices = steps.Vertices.Select(v => v with { X = v.X + 12 }).ToArray() };
        var scene = new LotScene
        {
            SchemaVersion = 1, House = 1, Width = 32, Height = 32, Limitations = [],
            Textures = [new("solid", 1, 1, "rgba")], Sprites = [],
            Meshes = [steps, next, steps with { Treads = new(4, 7, 1, 731, 2.6f), Vertices = steps.Vertices.Select(v => v with { Y = v.Y + 12 }).ToArray() }],
        };
        var picker = new ScenePicker(scene, new byte[][] { [0, 0, 0, 255] });
        Assert.Equal(new GroundTile(4, 5), picker.StepsAt(new(3, 3), LotZoom.Near));
        Assert.Equal<ushort?>(731, picker.Hit(new(3, 3), LotZoom.Near)?.Floor);
        Assert.Equal(new GroundTile(4, 6), picker.StepsAt(new(15, 3), LotZoom.Far));
        Assert.Null(picker.StepsAt(new(10, 7), LotZoom.Near));
        var wallpaper = picker.Hit(new(3, 15), LotZoom.Near);
        Assert.Equal<ushort?>(731, wallpaper?.Wall);
        Assert.Null(wallpaper?.Floor);
        var selection = FloorBrushSelection.Create(FloorBrushRectangle.Create(4, 5, 4, 5)!, 0, roomFill: true, treads: true)!;
        var preview = selection.TexturedGeometry(scene);
        Assert.Equal(6, preview.Count);
        Assert.Equal((1f, 2f, new Vector2(0.5f, 0)), (preview[0].Vertex.X, preview[0].Vertex.Y, preview[0].UV));
        Assert.Equal(13f, preview[3].Vertex.X);
    }

    [Theory]
    [InlineData(LotZoom.Far)]
    [InlineData(LotZoom.Medium)]
    [InlineData(LotZoom.Near)]
    public void PicksOnlyTheVisibleSurfaceOrObjectAtEachPixel(LotZoom zoom)
    {
        static LotScene.MeshVertex At(int x, int y) => new(x, y, 0.9f, 0, 0, 0, 0, 1);
        var wall = new LotScene.Sprite
        {
            Texture = 0, X = 0, Y = 0, Width = 20, Height = 10, Flip = false, Layer = 1, Depth = 1,
            ArchitectureDepth = new(0, 0, 1, 7) { Style = 1, Pattern = 330, LeftPattern = 22 },
        };
        var scene = new LotScene
        {
            SchemaVersion = 1, House = 1, Width = 32, Height = 32, Limitations = [],
            Textures = [new("solid", 1, 1, "rgba"), new("object", 2, 1, "rgba")],
            Sprites =
            [
                wall,
                wall with { X = 20, ArchitectureDepth = new(1, 0, 1, 4) { Style = 13, Pattern = 250 } },
                wall with { Texture = 1, Height = 6, ObjectID = 45, ArchitectureDepth = null, Depth = 2 },
            ],
            Meshes =
            [
                new(0, 0, 0, [At(0, 0), At(32, 0), At(0, 32)], floor: new(0, 0, 731, 3), layer: 0),
                new(0, 0, 0, [At(32, 32), At(32, 0), At(0, 32)], floor: new(0, 0, 4, 4), layer: 0),
            ],
        };
        var picker = new ScenePicker(scene, new byte[][] { [0, 0, 0, 255], [0, 0, 0, 0, 0, 0, 0, 255] });
        Assert.Equal<ushort?>(22, picker.Hit(new Vector2(2, 5), zoom)?.Wall);
        Assert.Equal<ushort?>(330, picker.Hit(new Vector2(18, 8), zoom)?.Wall);
        Assert.Equal(45, picker.Hit(new Vector2(18, 5), zoom)?.ObjectID);
        Assert.Equal<ushort?>(13, picker.Hit(new Vector2(25, 5), zoom)?.Style);
        Assert.Equal<ushort?>(731, picker.Hit(new Vector2(3, 15), zoom)?.Floor);
        Assert.Equal<ushort?>(4, picker.Hit(new Vector2(28, 15), zoom)?.Floor);
        Assert.Null(picker.ObjectAt(new Vector2(28, 15), zoom));
        Assert.Null(picker.Hit(new Vector2(-1, 0), zoom));
    }
}
