using SimsEngine.Formats;
using SimsSDL.UI;
using System.Numerics;
using SimsSDL.Core;
using LotCamera = SimsSDL.Core.LotCamera;

namespace SimsEngine.Tests.Client;

public sealed class LotSurroundingsTests
{
    [Theory]
    [InlineData(44, 48, 255)]
    [InlineData(44, 41, 0)]
    [InlineData(48, 44, 65)]
    public void VacationGroundExtendsPastTheNeighborBeforeBlendingIntoTheSurroundings(int house, int neighbor, byte wear)
    {
        var scene = BuildTestScene(16, 16) with { House = house, TerrainHeights = new short[256] };
        var original = new LotSurroundings(scene, 40);
        var ground = new LotSurroundings(scene, 40, [new(neighbor, new(36, 0), new(48, 16))]);
        int Index(int x)
        {
            var point = new Vector2(x, 8);
            var size = new Vector2(16);
            var cam = scene.Camera.CameraPoint(point, size);
            var projected = scene.Camera.ProjectedPoint(point, size);
            return Enumerable.Range(0, ground.Terrain.Count).First(i =>
                ground.Terrain[i].X == projected.X && MathF.Abs(ground.Depths[i] - (0.62f - 0.003f * (cam.X + cam.Y))) < 0.00001f);
        }

        Assert.Equal(original.Terrain[Index(22)], ground.Terrain[Index(22)]);
        Assert.Equal(wear, ground.Terrain[Index(40)].Grass);
        Assert.Equal(wear, ground.Terrain[Index(34)].Grass);
        int middle = Index(30);
        Assert.NotEqual(wear, ground.Terrain[middle].Grass);
        Assert.NotEqual(original.Terrain[middle].Grass, ground.Terrain[middle].Grass);
    }

    [Fact]
    public void AdjacentBeachesAndWoodsShareTheTransitionBetweenThem()
    {
        LotSurroundings.NeighborGround beach = new(48, new(0, 0), new(30, 30));
        LotSurroundings.NeighborGround woods = new(44, new(34, 0), new(64, 30));
        var middle = LotSurroundings.VacationWeights([beach, woods], 32, 16);
        Assert.Equal(middle.X, middle.Y);
        Assert.True(middle.X > 0.4f);
        Assert.Equal(middle, LotSurroundings.VacationWeights([woods, beach], 32, 16));
    }

    [InstalledTheory]
    [InlineData(7, 48, 0, 3, 36, 41)]
    [InlineData(10, 50, 1, 0, 11, 52)]
    public void NeighborPathsMeetHouseFiveSidewalks(int house, int size, int cellX, int turns, int pathEdge, int sidewalkEdge)
    {
        var game = TestGameLocator.Locate();
        Assert.NotNull(game);
        IffFile Read(int number) => IffFile.Open(Path.Combine(game, "UserData", "Houses", $"House{number:D2}.iff"));
        var active = LotThumbnailGenerator.StreetBands(Read(5), 52, 52, out var rows, out var columns)[0];
        var own = LotThumbnailGenerator.StreetBands(Read(house), size, size, out _, out _)[0];
        var placement = LotThumbnailGenerator.PlaceNeighbor(cellX, 1, 52, 52, active, rows, columns, size, size, own, null);
        Assert.Equal(46.5f, active.Center);
        Assert.Equal(turns, placement.Turns);
        Assert.Equal(sidewalkEdge, pathEdge + placement.Offset.X);
        Assert.Equal(150f, placement.ElevationOffset);
    }

    private static LotScene BuildTestScene(
        int width,
        int height,
        int cameraOrientation = 0,
        List<LotScene.Mesh>? meshes = null,
        IReadOnlyList<IReadOnlyList<LotScene.Sprite>>? scenery = null)
    {
        var camera = (LotCamera)(((cameraOrientation % 4) + 4) % 4);
        var size = new Vector2(width, height);
        var vertices = new LotScene.TerrainVertex[width * height * 6];
        ReadOnlySpan<(int Dx, int Dy)> corners = [(0, 0), (1, 0), (1, 1), (1, 1), (0, 1), (0, 0)];
        for (int ty = 0; ty < height; ty++)
        {
            for (int tx = 0; tx < width; tx++)
            {
                bool padding = tx == 0 || ty == 0 || tx == width - 1 || ty == height - 1;
                for (int c = 0; c < 6; c++)
                {
                    int vx = tx + corners[c].Dx;
                    int vy = ty + corners[c].Dy;
                    Vector2 p = camera.ProjectedPoint(new Vector2(vx, vy), size);
                    byte r = padding ? (byte)10 : (byte)(50 + vx);
                    byte g = padding ? (byte)20 : (byte)(120 + vy);
                    byte b = padding ? (byte)30 : (byte)40;
                    vertices[(ty * width + tx) * 6 + c] = new LotScene.TerrainVertex(p.X, p.Y, r, g, b, 15, 60, 20, 80);
                }
            }
        }

        return new LotScene
        {
            SchemaVersion = 1,
            House = 5,
            Width = 2048f,
            Height = 1024f,
            LotWidth = width,
            LotHeight = height,
            CameraOrientation = cameraOrientation,
            OriginX = 0f,
            OriginY = 0f,
            Textures = [new LotScene.Texture("road0.bmp", 64, 32), new LotScene.Texture("road1.bmp", 64, 32), new LotScene.Texture("sidewalk.bmp", 64, 32)],
            Sprites = [],
            Limitations = [],
            TerrainVertices = vertices,
            Meshes = meshes ?? [],
            Scenery = scenery,
        };
    }

    [Fact]
    public void TerrainEditsOnlyInvalidateSurroundingsAtTheBoundary()
    {
        var scene = BuildTestScene(16, 16);
        var vertices = scene.TerrainVertices!.ToArray();
        var edited = scene with { TerrainVertices = vertices };
        vertices[6 * (8 * 16 + 8)] = new(0, 0, 0, 0, 0);
        Assert.True(LotSurroundings.SameTerrainBoundary(scene, edited));
        vertices[6 * (8 * 16 + 2)] = new(0, 0, 0, 0, 0);
        Assert.False(LotSurroundings.SameTerrainBoundary(scene, edited));
    }

    private static LotScene.Mesh RoadTileMesh(LotCamera camera, Vector2 lotSize, int x, int y, ushort pattern, int texture)
    {
        ReadOnlySpan<(int Dx, int Dy, float U, float V)> quad =
        [
            (0, 0, 0.5f, 0f),
            (1, 0, 1f, 0.5f),
            (1, 1, 0.5f, 1f),
            (1, 1, 0.5f, 1f),
            (0, 1, 0f, 0.5f),
            (0, 0, 0.5f, 0f),
        ];
        var verts = new LotScene.MeshVertex[6];
        for (int i = 0; i < 6; i++)
        {
            Vector2 p = camera.ProjectedPoint(new Vector2(x + quad[i].Dx, y + quad[i].Dy), lotSize);
            verts[i] = new LotScene.MeshVertex(p.X, p.Y, 1f, quad[i].U, quad[i].V, 0f, 1f, 0f);
        }

        return new LotScene.Mesh(
            texture: texture,
            objectID: 0,
            depth: 0f,
            vertices: verts,
            level: 1,
            unlit: true,
            floor: new LotScene.FloorSurface(x, y, pattern, 0, level: 1));
    }

    [Theory]
    [InlineData(0f)]
    [InlineData(0.6f)]
    [InlineData(1f)]
    public void TerrainExtensionKeepsSavedSnowAcrossTheMargin(float frost)
    {
        var scene = BuildTestScene(16, 16);
        var ground = new LotSurroundings(scene with
        {
            TerrainHeights = new short[256],
            TerrainFrost = frost,
            TerrainVertices = scene.TerrainVertices!.Select(v =>
                new LotScene.TerrainVertex(v.X, v.Y, 230, 240, 255, 161, 180, 210, 0)).ToArray()
        }, margin: 24);
        Assert.NotEmpty(ground.Terrain);
        Assert.InRange(ground.Terrain.Min(v => v.DB!.Value), (byte)(7 + 202 * frost), (byte)(15 + 202 * frost));
        if (frost == 1f)
            Assert.All(ground.Terrain, v => Assert.True(v.B > v.G && v.G > v.R));
    }

    [Fact]
    public void TerrainExtension_UsesInteriorBoundaryAndIgnoresPaddingRing()
    {
        var scene = BuildTestScene(16, 16);
        var surroundings = new LotSurroundings(scene, margin: 12);

        Assert.NotEmpty(surroundings.Terrain);
        Assert.Equal(surroundings.Terrain.Count, surroundings.Depths.Length);
        Assert.Equal(0, surroundings.Terrain.Count % 6);
        Assert.All(surroundings.Terrain, v =>
        {
            Assert.NotEqual((byte)10, v.R);
            Assert.InRange(v.R, (byte)51, (byte)65);
            Assert.InRange(v.G, (byte)121, (byte)135);
        });
        Assert.All(surroundings.Depths, d => Assert.InRange(d, 0.001f, 0.999f));
    }

    [Fact]
    public void Roads_MirrorLengthwiseEdgeAndContinuePerpendicularExitWithSixTileCycle()
    {
        const int size = 20;
        var lotSize = new Vector2(size, size);
        var camera = LotCamera.TopLeft;
        var meshes = new List<LotScene.Mesh>();

        for (int x = 1; x <= size - 2; x++)
        {
            int phase = (x - 1) % 6;
            int roadTex = phase < 3 ? 0 : 1;
            meshes.Add(RoadTileMesh(camera, lotSize, x, size - 2, 10, roadTex));
            meshes.Add(RoadTileMesh(camera, lotSize, x, size - 3, 11, roadTex));
            meshes.Add(RoadTileMesh(camera, lotSize, x, size - 4, 12, 2));
        }

        var scene = BuildTestScene(size, size, cameraOrientation: 0, meshes: meshes);
        var surroundings = new LotSurroundings(scene, margin: 24);

        Assert.NotEmpty(surroundings.Roads);
        int totalVertices = surroundings.Roads.Sum(m => m.Vertices.Count);
        int mirroredAlongBottom = (size - 2) * 3 * 6;
        int continuedLeftAndRight = 2 * 6 * 24 * 6;
        Assert.Equal(mirroredAlongBottom + continuedLeftAndRight, totalVertices);

        int tex0Verts = surroundings.Roads.Where(m => m.Texture == 0).Sum(m => m.Vertices.Count);
        int tex1Verts = surroundings.Roads.Where(m => m.Texture == 1).Sum(m => m.Vertices.Count);
        Assert.True(tex0Verts > 0);
        Assert.True(tex1Verts > 0);
    }

    [Fact]
    public void Roads_CenterlineBorderHalfStreet_CompletesCornerTurnOuterSidewalksAndDividedBoulevard()
    {
        const int size = 48;
        var lotSize = new Vector2(size, size);
        var camera = LotCamera.BottomLeft;
        var meshes = new List<LotScene.Mesh>();

        for (int y = 1; y <= 38; y++)
        {
            if (y <= 37)
                meshes.Add(RoadTileMesh(camera, lotSize, 41, y, 12, 2));
            meshes.Add(RoadTileMesh(camera, lotSize, 43, y, 9, 0));
            meshes.Add(RoadTileMesh(camera, lotSize, 44, y, 9, 0));
            meshes.Add(RoadTileMesh(camera, lotSize, 45, y, 9, 0));
            bool dash = ((y - 2) % 6) < 3 && y >= 2;
            meshes.Add(RoadTileMesh(camera, lotSize, 46, y, dash ? (ushort)11 : (ushort)9, dash ? 1 : 0));
        }

        for (int x = 1; x <= 41; x++)
            meshes.Add(RoadTileMesh(camera, lotSize, x, 37, 12, 2));

        for (int y = 39; y <= 45; y++)
        {
            for (int x = 1; x <= 46; x++)
            {
                bool dash = y == 42 && x < 43 && ((x - 1) % 6) < 3;
                meshes.Add(RoadTileMesh(camera, lotSize, x, y, dash ? (ushort)10 : (ushort)9, dash ? 1 : 0));
            }
        }

        meshes.Add(RoadTileMesh(camera, lotSize, 9, 46, 12, 2));
        meshes.Add(RoadTileMesh(camera, lotSize, 27, 46, 12, 2));
        for (int x = 11; x <= 17; x++)
            meshes.Add(RoadTileMesh(camera, lotSize, x, 46, x == 14 ? (ushort)11 : (ushort)9, x == 14 ? 1 : 0));
        for (int x = 19; x <= 25; x++)
            meshes.Add(RoadTileMesh(camera, lotSize, x, 46, x == 22 ? (ushort)11 : (ushort)9, x == 22 ? 1 : 0));

        Vector2 hedgeAnchor = camera.ProjectedPoint(new Vector2(18.5f, 46.5f), lotSize);
        var medianHedge = new LotScene.Sprite
        {
            Texture = 0,
            X = hedgeAnchor.X - 16f,
            Y = hedgeAnchor.Y - 32f,
            Width = 32f,
            Height = 32f,
            Flip = false,
            ObjectID = 42,
            Layer = 1,
            Level = 1,
        };

        var scene = BuildTestScene(size, size, cameraOrientation: 3, meshes: meshes) with
        {
            Sprites = [medianHedge],
        };
        var surroundings = new LotSurroundings(scene, margin: 18);

        bool HasTileNear(int tx, int ty, int expectedTex)
        {
            Vector2 c = (camera.ProjectedPoint(new Vector2(tx, ty), lotSize)
                       + camera.ProjectedPoint(new Vector2(tx + 1, ty + 1), lotSize)) * 0.5f;
            var batch = surroundings.Roads.FirstOrDefault(r => r.Texture == expectedTex);
            if (batch is null)
                return false;
            for (int i = 0; i + 5 < batch.Vertices.Count; i += 6)
            {
                Vector2 mc = Vector2.Zero;
                for (int k = 0; k < 6; k++)
                    mc += new Vector2(batch.Vertices[i + k].X, batch.Vertices[i + k].Y);
                mc /= 6f;
                if (Vector2.Distance(mc, c) < 1.5f)
                    return true;
            }
            return false;
        }

        Assert.True(HasTileNear(47, 20, 0));
        Assert.True(HasTileNear(49, 20, 0));
        Assert.False(HasTileNear(50, 20, 0));
        Assert.False(HasTileNear(50, 20, 2));
        Assert.True(HasTileNear(51, 20, 2));

        Assert.True(HasTileNear(48, 42, 0));
        Assert.False(HasTileNear(54, 42, 0));
        Assert.False(HasTileNear(55, 37, 2));

        Assert.True(HasTileNear(48, -6, 0));
        Assert.True(HasTileNear(51, -6, 2));

        Assert.True(HasTileNear(51, 47, 2));
        Assert.True(HasTileNear(35, 47, 2));
        Assert.True(HasTileNear(27, 47, 2));
        Assert.False(HasTileNear(26, 47, 2));
        Assert.False(HasTileNear(18, 47, 2));
        Assert.False(HasTileNear(10, 47, 2));
        Assert.True(HasTileNear(9, 47, 2));
        Assert.True(HasTileNear(-5, 47, 2));

        for (int y = 47; y <= 52; y++)
        {
            Assert.True(HasTileNear(14, y, 0));
            Assert.False(HasTileNear(14, y, 1));
            Assert.True(HasTileNear(22, y, 0));
            Assert.False(HasTileNear(22, y, 1));
        }

        Assert.Equal(18, surroundings.Decorations.Count);
        Assert.Equal(18, surroundings.SceneryInstances.Count);
        Assert.All(surroundings.SceneryInstances, inst => Assert.Equal(18.5f, inst.X));
    }

    [Fact]
    public void Roads_OneLaneClippedBorderStreet_RestoresSymmetricSeventhLaneAndOuterSidewalk()
    {
        const int size = 30;
        var lotSize = new Vector2(size, size);
        var camera = LotCamera.TopLeft;
        var meshes = new List<LotScene.Mesh>();

        for (int y = 1; y <= 28; y++)
        {
            bool dash = ((y - 1) % 6) < 3;
            meshes.Add(RoadTileMesh(camera, lotSize, 1, y, 9, 0));
            meshes.Add(RoadTileMesh(camera, lotSize, 2, y, 9, 0));
            meshes.Add(RoadTileMesh(camera, lotSize, 3, y, dash ? (ushort)11 : (ushort)9, dash ? 1 : 0));
            meshes.Add(RoadTileMesh(camera, lotSize, 4, y, 9, 0));
            meshes.Add(RoadTileMesh(camera, lotSize, 5, y, 9, 0));
            meshes.Add(RoadTileMesh(camera, lotSize, 6, y, 9, 0));
            meshes.Add(RoadTileMesh(camera, lotSize, 7, y, 12, 2));
        }

        var scene = BuildTestScene(size, size, cameraOrientation: 0, meshes: meshes);
        var surroundings = new LotSurroundings(scene, margin: 10);

        bool HasTileNear(int tx, int ty, int expectedTex)
        {
            Vector2 c = (camera.ProjectedPoint(new Vector2(tx, ty), lotSize)
                       + camera.ProjectedPoint(new Vector2(tx + 1, ty + 1), lotSize)) * 0.5f;
            var batch = surroundings.Roads.FirstOrDefault(r => r.Texture == expectedTex);
            if (batch is null)
                return false;
            for (int i = 0; i + 5 < batch.Vertices.Count; i += 6)
            {
                Vector2 mc = Vector2.Zero;
                for (int k = 0; k < 6; k++)
                    mc += new Vector2(batch.Vertices[i + k].X, batch.Vertices[i + k].Y);
                mc /= 6f;
                if (Vector2.Distance(mc, c) < 1.5f)
                    return true;
            }
            return false;
        }

        Assert.True(HasTileNear(0, 15, 0));
        Assert.True(HasTileNear(-1, 15, 2));
        Assert.True(HasTileNear(0, -4, 0));
        Assert.True(HasTileNear(-1, -4, 2));
        Assert.True(HasTileNear(7, -4, 2));
    }

    [Fact]
    public void Roads_SkipsBorderCrosswalksAndIgnoresPerimeterSidewalksAndDrivewayAprons()
    {
        const int size = 30;
        var lotSize = new Vector2(size, size);
        var camera = LotCamera.TopLeft;
        var meshes = new List<LotScene.Mesh>();

        for (int y = 1; y <= 28; y++)
        {
            meshes.Add(RoadTileMesh(camera, lotSize, 1, y, 12, 2));
            meshes.Add(RoadTileMesh(camera, lotSize, 23, y, (y is 13 or 14) ? (ushort)10 : (ushort)12, (y is 13 or 14) ? 1 : 2));
            for (int x = 24; x <= 28; x++)
                meshes.Add(RoadTileMesh(camera, lotSize, x, y, 9, 0));
        }

        for (int x = 2; x <= 22; x++)
        {
            meshes.Add(RoadTileMesh(camera, lotSize, x, 1, 12, 2));
            if (x >= 10)
            {
                meshes.Add(RoadTileMesh(camera, lotSize, x, 13, 9, 0));
                meshes.Add(RoadTileMesh(camera, lotSize, x, 14, 9, 0));
            }
        }

        var scene = BuildTestScene(size, size, cameraOrientation: 0, meshes: meshes);
        var surroundings = new LotSurroundings(scene, margin: 12);

        int expectedTiles = 2 * 6 * 12;
        Assert.Equal(expectedTiles * 6, surroundings.Roads.Sum(m => m.Vertices.Count));
    }

    [Fact]
    public void SceneryDecorations_StayOutsideBufferAndClearOfStreets()
    {
        const int size = 16;
        var lotSize = new Vector2(size, size);
        var meshes = new List<LotScene.Mesh>();
        for (int x = 1; x <= size - 2; x++)
        {
            meshes.Add(RoadTileMesh(LotCamera.TopLeft, lotSize, x, size - 2, 10, 0));
            meshes.Add(RoadTileMesh(LotCamera.TopLeft, lotSize, x, size - 3, 12, 2));
        }

        var prototypes = new IReadOnlyList<LotScene.Sprite>[]
        {
            [
                new LotScene.Sprite
                {
                    Texture = 0,
                    X = -16f,
                    Y = -48f,
                    Width = 32f,
                    Height = 64f,
                    Flip = false,
                    DepthTexture = 0,
                    DepthNear = -0.002f,
                    DepthFar = 0.002f,
                }
            ]
        };

        var scene = BuildTestScene(size, size, meshes: meshes, scenery: prototypes) with
        {
            SceneryTypes = [new LotScene.SceneryType(0x1468C3A7u, "Trees - Birch")],
        };
        var first = new LotSurroundings(scene, margin: 40);
        var second = new LotSurroundings(scene, margin: 40);
        var rotated = new LotSurroundings(scene with { CameraOrientation = 1 }, margin: 40);

        Assert.NotEmpty(first.Decorations);
        Assert.Equal(first.Decorations.Count, second.Decorations.Count);
        Assert.Equal(first.Decorations.Count, first.SceneryInstances.Count);
        Assert.Equal(first.SceneryInstances, rotated.SceneryInstances);
        Assert.All(first.SceneryInstances, inst =>
        {
            Assert.Equal(0x1468C3A7u, inst.Guid);
            Assert.Equal("Trees - Birch", inst.Name);
            Assert.True(inst.X < 0f || inst.X > size || inst.Y < 0f || inst.Y > size);
            Vector2 expectedAnchor = LotCamera.TopLeft.ProjectedPoint(new Vector2(inst.X, inst.Y), lotSize);
            Assert.Contains(first.Decorations, d => MathF.Abs(d.X - (expectedAnchor.X - 16f)) < 0.01f);
        });
        for (int i = 0; i < first.Decorations.Count; i++)
        {
            Assert.Equal(first.Decorations[i].X, second.Decorations[i].X);
            Assert.Equal(first.Decorations[i].Y, second.Decorations[i].Y);
            Assert.Equal(255, first.Decorations[i].Room);
            if (i > 0)
            {
                Assert.True((first.Decorations[i].Depth ?? 0f) >= (first.Decorations[i - 1].Depth ?? 0f));
            }
        }
    }

    [Fact]
    public void SceneryDecorations_FormOrganicGrovesWithOpenMeadowsAndPreserveInnerTreesOnZoomOut()
    {
        const int size = 32;
        static LotScene.Sprite MakeProtoSprite(int tex, float h) => new()
        {
            Texture = tex,
            X = -16f,
            Y = -h,
            Width = 32f,
            Height = h,
            Flip = false,
            DepthTexture = 0,
            DepthNear = -0.002f,
            DepthFar = 0.002f,
        };

        var prototypes = new IReadOnlyList<LotScene.Sprite>[]
        {
            [MakeProtoSprite(0, 120f)],
            [MakeProtoSprite(1, 110f)],
            [MakeProtoSprite(2, 105f)],
            [MakeProtoSprite(0, 36f)],
        };

        var scene = BuildTestScene(size, size, scenery: prototypes) with
        {
            SceneryTypes =
            [
                new LotScene.SceneryType(0x39319021u, "Trees - Pine"),
                new LotScene.SceneryType(0x1468C3A7u, "Trees - Birch"),
                new LotScene.SceneryType(0x5C198CBEu, "Trees - Willow"),
                new LotScene.SceneryType(0x154522AFu, "Shrub - Juniper Bush"),
            ],
        };

        var nearZoom = new LotSurroundings(scene, margin: 36);
        var farZoom = new LotSurroundings(scene, margin: 72);

        var nearTrees = nearZoom.SceneryInstances.Where(i => i.Guid != 0x154522AFu).ToList();
        var farTreeSet = farZoom.SceneryInstances.Where(i => i.Guid != 0x154522AFu).ToHashSet();
        Assert.NotEmpty(nearTrees);
        Assert.All(nearTrees, t => Assert.Contains(t, farTreeSet));

        var farTrees = farZoom.SceneryInstances.Where(i => i.Guid != 0x154522AFu).ToList();
        var farShrubs = farZoom.SceneryInstances.Where(i => i.Guid == 0x154522AFu).ToList();

        for (int i = 0; i < farTrees.Count; i++)
        {
            for (int j = i + 1; j < farTrees.Count; j++)
            {
                float dist = Vector2.Distance(new Vector2(farTrees[i].X, farTrees[i].Y), new Vector2(farTrees[j].X, farTrees[j].Y));
                Assert.True(dist >= 2.95f, $"Trees too close: {dist}");
            }
        }

        Assert.All(farShrubs, shrub =>
        {
            float nearestTree = farTrees.Min(t => Vector2.Distance(new Vector2(shrub.X, shrub.Y), new Vector2(t.X, t.Y)));
            Assert.True(nearestTree <= 3.6f);
        });

        int openPatches = 0;
        int woodedPatches = 0;
        for (int py = -60; py <= size + 48; py += 16)
        {
            for (int px = -60; px <= size + 48; px += 16)
            {
                if (px + 16 >= -5 && px <= size + 5 && py + 16 >= -5 && py <= size + 5)
                    continue;
                int count = farTrees.Count(t => t.X >= px && t.X < px + 16 && t.Y >= py && t.Y < py + 16);
                if (count == 0) openPatches++;
                else if (count >= 2) woodedPatches++;
            }
        }

        Assert.True(openPatches >= 8, $"Expected clear open meadows, got {openPatches} open 16x16 patches");
        Assert.True(woodedPatches >= 4, $"Expected clustered groves, got {woodedPatches} wooded 16x16 patches");

        int sameSpeciesNeighbors = 0;
        int closePairs = 0;
        for (int i = 0; i < farTrees.Count; i++)
        {
            for (int j = i + 1; j < farTrees.Count; j++)
            {
                float d = Vector2.Distance(new Vector2(farTrees[i].X, farTrees[i].Y), new Vector2(farTrees[j].X, farTrees[j].Y));
                if (d <= 8f)
                {
                    closePairs++;
                    if (farTrees[i].Guid == farTrees[j].Guid)
                        sameSpeciesNeighbors++;
                }
            }
        }

        Assert.True(closePairs >= 10);
        Assert.True(sameSpeciesNeighbors > closePairs / 2, $"Expected cohesive species stands, got {sameSpeciesNeighbors}/{closePairs}");
    }

    [Fact]
    public void HillBoundary_EasesSmoothlyTowardBaselineWithoutSeam()
    {
        const int size = 20;
        var lotSize = new Vector2(size, size);
        var camera = LotCamera.TopLeft;
        var heights = new short[size * size];
        for (int x = 1; x < size - 1; x++)
        {
            heights[1 * size + x] = 8;
        }

        var vertices = new LotScene.TerrainVertex[size * size * 6];
        ReadOnlySpan<(int Dx, int Dy)> corners = [(0, 0), (1, 0), (1, 1), (1, 1), (0, 1), (0, 0)];
        for (int ty = 0; ty < size; ty++)
        {
            for (int tx = 0; tx < size; tx++)
            {
                for (int c = 0; c < 6; c++)
                {
                    int vx = tx + corners[c].Dx;
                    int vy = ty + corners[c].Dy;
                    float elev = vy <= 2 ? 60f : 0f;
                    Vector2 p = camera.ProjectedPoint(new Vector2(vx, vy), lotSize, elev);
                    vertices[(ty * size + tx) * 6 + c] = new LotScene.TerrainVertex(p.X, p.Y, 60, 100, 50, 15, 50, 10, 90);
                }
            }
        }

        var scene = new LotScene
        {
            SchemaVersion = 1,
            House = 5,
            Width = 2048f,
            Height = 1024f,
            LotWidth = size,
            LotHeight = size,
            CameraOrientation = 0,
            OriginX = 0f,
            OriginY = 0f,
            TerrainHeights = heights,
            Textures = [new LotScene.Texture("road0.bmp", 64, 32)],
            Sprites = [],
            Limitations = [],
            TerrainVertices = vertices,
            Meshes = [],
        };

        var surroundings = new LotSurroundings(scene, margin: 28);
        Assert.NotEmpty(surroundings.Terrain);

        Vector2 seamExpected = camera.ProjectedPoint(new Vector2(10, 1), lotSize, 60f);
        Assert.Contains(surroundings.Terrain, v => MathF.Abs(v.X - seamExpected.X) < 0.01f && MathF.Abs(v.Y - seamExpected.Y) < 0.01f);

        Vector2 farFlat = camera.ProjectedPoint(new Vector2(10, -20), lotSize, 0f);
        var farMatches = surroundings.Terrain.Where(v => MathF.Abs(v.X - farFlat.X) < 0.5f && MathF.Abs(v.Y - farFlat.Y) < 80f).ToList();
        Assert.NotEmpty(farMatches);
        float farElev = farFlat.Y - farMatches[0].Y;
        Assert.InRange(farElev, 5f, 65f);

        var edgeCounts = new Dictionary<((int X, int Y) A, (int X, int Y) B), int>();
        static (int X, int Y) Quantize(LotScene.TerrainVertex v) =>
            ((int)MathF.Round(v.X * 16f), (int)MathF.Round(v.Y * 16f));

        for (int t = 0; t < surroundings.Terrain.Count; t += 3)
        {
            var p0 = Quantize(surroundings.Terrain[t]);
            var p1 = Quantize(surroundings.Terrain[t + 1]);
            var p2 = Quantize(surroundings.Terrain[t + 2]);
            ReadOnlySpan<((int X, int Y) U, (int X, int Y) V)> triEdges = [(p0, p1), (p1, p2), (p2, p0)];
            foreach (var (u, v) in triEdges)
            {
                var rev = (v, u);
                if (edgeCounts.TryGetValue(rev, out int revCnt) && revCnt > 0)
                {
                    if (revCnt == 1) edgeCounts.Remove(rev);
                    else edgeCounts[rev] = revCnt - 1;
                }
                else
                {
                    edgeCounts[(u, v)] = edgeCounts.GetValueOrDefault((u, v)) + 1;
                }
            }
        }

        int innerLo = -6;
        int innerHi = (size + 7) & ~1;
        int outerLo = Math.Min(innerLo - 2, -((28 + 7) & ~1));
        int outerHi = Math.Max(innerHi + 2, (size + 28 + 7) & ~1);
        int expectedInnerBoundaryEdges = (size - 2) * 4;
        int expectedOuterBoundaryEdges = ((outerHi - outerLo) / 2) * 4;
        Assert.Equal(expectedInnerBoundaryEdges + expectedOuterBoundaryEdges, edgeCounts.Count);
        Assert.All(edgeCounts.Values, c => Assert.Equal(1, c));
    }
}
