using System.Numerics;
using SimsEngine.Character;
using SimsEngine.Content;
using SimsEngine.Formats;
using SimsEngine.Simulation;
using SimsSimulation;

namespace SimsEngine.Tests;

public sealed class AvatarTextureRepeatTests
{
    [Theory]
    [InlineData(-0.988f, -0.5f, -0.016f, 1f)]
    [InlineData(-1f, -0.4f, 0f, 1f)]
    [InlineData(1.056f, 1.2f, 1.433f, -1f)]
    [InlineData(0f, 0.5f, 1f, 0f)]
    [InlineData(-0.003f, 0.1f, 0.2f, 0f)]
    [InlineData(1f, 1f, 1f, 0f)]
    [InlineData(-0.3f, -0.2f, 0.25f, 0f)]
    public void TrianglesInARepeatOfTheTextureMoveOntoIt(float a, float b, float c, float expected)
    {
        Assert.Equal(new Vector2(0, expected), AvatarSceneGeometry.TextureShift(new(0.2f, a), new(0.4f, b), new(0.6f, c)));
        Assert.Equal(new Vector2(expected, 0), AvatarSceneGeometry.TextureShift(new(a, 0.2f), new(b, 0.4f), new(c, 0.6f)));
    }

    [Fact]
    public void RaincoatKeepsItsTextureRowsInLotAndWorldVertices()
    {
        var root = Directory.CreateTempSubdirectory();
        try
        {
            var skins = root.CreateSubdirectory("GameData/Skins").FullName;
            const string suit = "b999mafit_coat";
            const string name = "xskin-" + suit;
            var skeleton = new Skeleton("adult",
            [
                new Bone("ROOT", "NULL", [], Vector3.Zero, Quaternion.Identity, [0, 0, 0], [0f, 0f]),
                new Bone("PELVIS", "ROOT", [], Vector3.UnitY, Quaternion.Identity, [0, 0, 0], [0f, 0f]),
            ]);
            var appearance = new Appearance(suit, [0, 0], [new Binding("PELVIS", name, [0, 0])]);
            using (var stream = File.Create(Path.Combine(skins, suit + ".cmx")))
                AnimationAuthor.WriteCharacterContainer(stream, [skeleton], [appearance], [], cmx: true);
            var mesh = new Mesh(name, suit, ["PELVIS"], [new MeshFace(0, 1, 2)],
                [new MeshBinding(0, 0, 3, -1, 0)],
                [new(0.25f, -0.75f), new(0.5f, -0.5f), new(0.75f, -0.125f)], [],
                [new(Vector3.Zero, Vector3.UnitZ), new(Vector3.UnitX, Vector3.UnitZ), new(Vector3.UnitY, Vector3.UnitZ)]);
            File.WriteAllBytes(Path.Combine(skins, name + ".skn"), OutfitMesh.Write(mesh));
            File.WriteAllBytes(Path.Combine(skins, suit + ".bmp"), OutfitAuthor.WriteBitmap(4, 4, new byte[64]));

            var geometry = AvatarSceneGeometry.For(root.FullName, new ObjectRegistry());
            var person = new XPerson(1, PrimitiveTestWorld.Definition(XPerson.PersonType))
            {
                SavedCharacter = new PersonCharacter(0, 0,
                    [(suit, suit), ("NONE", ""), ("NONE", ""), ("NONE", ""), ("NONE", "")], [], [], null, []),
                Position = new ObjectPosition(0x20, 0x20, 1),
            };
            foreach (var worldSpace in new[] { false, true })
            {
                var parts = geometry.Build(person, 1, 0, (_, _) => 0f, new LotCamera(0, 64, 64), worldSpace: worldSpace);
                var vertices = Assert.Single(parts).Vertices;
                Assert.Equal(mesh.TextureCoordinates.Select(uv => uv + Vector2.UnitY), vertices.Select(v => new Vector2(v.U, v.V)));
            }
        }
        finally
        {
            root.Delete(true);
        }
    }
}
