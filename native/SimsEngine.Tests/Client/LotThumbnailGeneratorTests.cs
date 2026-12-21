using System.Text.Json;
using SimsEngine.Content;
using SimsEngine.Formats;
using SimsEngine.Simulation;
using SimsSDL.Core;
using SimsSDL.UI;
using SimsSimulation;

namespace SimsEngine.Tests.Client;

public sealed class LotThumbnailGeneratorTests
{
    [Fact]
    public void DiskCacheRoundTripsAndInvalidatesWhenHouseBytesChange()
    {
        byte[] houseA = [1, 2, 3, 4, 5, 6, 7, 8];
        byte[] houseB = [1, 2, 3, 4, 5, 6, 7, 9];

        string keyA1 = LotThumbnailGenerator.ComputeCacheKey(houseA, "packs-v1", 280, 144, 0, -20);
        string keyA2 = LotThumbnailGenerator.ComputeCacheKey(houseA, "packs-v1", 280, 144, 0, -20);
        string keyB = LotThumbnailGenerator.ComputeCacheKey(houseB, "packs-v1", 280, 144, 0, -20);
        string keyPack = LotThumbnailGenerator.ComputeCacheKey(houseA, "packs-v2", 280, 144, 0, -20);

        Assert.Equal(keyA1, keyA2);
        Assert.NotEqual(keyA1, keyB);
        Assert.NotEqual(keyA1, keyPack);

        string tempDir = Path.Combine(Path.GetTempPath(), "plumbob-lthb-test-" + Guid.NewGuid().ToString("N"));
        try
        {
            string diskPath = Path.Combine(tempDir, keyA1 + ".lthb");
            byte[] closed = new byte[12 * 8 * 4];
            byte[] open = new byte[12 * 10 * 4];
            for (int i = 0; i < closed.Length; i++) closed[i] = (byte)(i * 17 + 3);
            for (int i = 0; i < open.Length; i++) open[i] = (byte)(i * 29 + 11);

            var expected = new LotThumbnailGenerator.CachedThumbnailPair(
                ClosedPixelWidth: 12,
                ClosedPixelHeight: 8,
                OpenPixelWidth: 12,
                OpenPixelHeight: 10,
                XOff: 0.5,
                BaseYOff: -19.75,
                AddYOff: 0.5,
                ClosedPremultipliedRgba: closed,
                OpenPremultipliedRgba: open);

            LotThumbnailGenerator.WriteDiskCacheSafe(diskPath, expected);
            Assert.True(LotThumbnailGenerator.TryReadDiskCache(diskPath, out var actual));
            Assert.Equal(expected.ClosedPixelWidth, actual.ClosedPixelWidth);
            Assert.Equal(expected.ClosedPixelHeight, actual.ClosedPixelHeight);
            Assert.Equal(expected.OpenPixelWidth, actual.OpenPixelWidth);
            Assert.Equal(expected.OpenPixelHeight, actual.OpenPixelHeight);
            Assert.Equal(expected.XOff, actual.XOff);
            Assert.Equal(expected.BaseYOff, actual.BaseYOff);
            Assert.Equal(expected.AddYOff, actual.AddYOff);
            Assert.Equal(expected.ClosedPremultipliedRgba, actual.ClosedPremultipliedRgba);
            Assert.Equal(expected.OpenPremultipliedRgba, actual.OpenPremultipliedRgba);
        }
        finally
        {
            if (Directory.Exists(tempDir))
                Directory.Delete(tempDir, recursive: true);
        }
    }

    [InstalledFact]
    public void LotThumbnailExportSkipsFlatTerrainPreservesStudioTownSlabsAndExcludesHouse99FromMagicTown()
    {
        var gameRoot = E2E.E2EHarness.RequireGameDir();
        string house01Path = Path.Combine(gameRoot, "UserData", "Houses", "House01.iff");
        string house24Path = Path.Combine(gameRoot, "UserData", "Houses", "House24.iff");
        string house28Path = Path.Combine(gameRoot, "UserData", "Houses", "House28.iff");
        string house82Path = Path.Combine(gameRoot, "UserData", "Houses", "House82.iff");
        TestGameLocator.RequireFile(house01Path);
        TestGameLocator.RequireFile(house24Path);
        TestGameLocator.RequireFile(house28Path);
        TestGameLocator.RequireFile(house82Path);

        string charactersPath = Path.Combine(gameRoot, "UserData", "Characters");
        var registry = ObjectRegistry.Scan(gameRoot, charactersPath);
        var library = WorldBootstrap.GetOrLoadGlobalLibrary(gameRoot);

        foreach (var (houseNum, path, expectTerrain) in new[]
                 {
                     ((short)1, house01Path, false),
                     ((short)24, house24Path, false),
                     ((short)28, house28Path, false),
                     ((short)82, house82Path, true),
                 })
        {
            string memDir = Path.Combine(Path.GetTempPath(), "plumbob-thumb-export-" + Guid.NewGuid().ToString("N"));
            InMemorySessionAssets.EnableRoot(memDir);
            try
            {
                var lot = IffFile.Open(path);
                var world = SavedLotObjectLoader.Load(lot, registry, library, language: 1);
                world.Clock.Restore(12, 0, 0);
                int stories = SceneExporter.Stories(lot, world);
                string scenePath = SceneExporter.Export(
                    lot,
                    world,
                    registry,
                    gameRoot,
                    memDir,
                    houseNum,
                    revision: 0,
                    viewLevel: stories,
                    wallMode: "up",
                    cameraOrientation: 0,
                    roofsVisible: true,
                    allowPlumbbob: false,
                    lotThumbnail: true);

                var (scene, _) = LotScene.Load(scenePath);
                Assert.True(scene.LotThumbnail);
                Assert.Null(scene.PlacementVertices);
                Assert.NotNull(scene.ThumbnailFootprintMinX);
                Assert.NotNull(scene.ThumbnailFootprintMaxX);
                Assert.NotNull(scene.ThumbnailFootprintMaxY);
                Assert.True(scene.ThumbnailFootprintMaxX > scene.ThumbnailFootprintMinX);
                Assert.NotNull(scene.TerrainVertices);

                if (expectTerrain)
                    Assert.True(scene.TerrainVertices!.Count > 0);
                else
                    Assert.Empty(scene.TerrainVertices!);

                if (houseNum == 24)
                {
                    Assert.Contains(scene.Sprites, s => s.Junction is { Down: false, Roofed: true });
                    Assert.NotNull(scene.Meshes);
                    Assert.Contains(scene.Meshes!, m => m.Unlit == true && m.Floor is null && m.Layer == 0);
                    Assert.Contains(scene.Meshes!, m => m.Roof is { Part: "edge" } && m.Layer == 2);
                }
            }
            finally
            {
                InMemorySessionAssets.DisableAndClearRoot(memDir);
            }
        }

        string sessionDir = Path.Combine(Path.GetTempPath(), "plumbob-mt-export-" + Guid.NewGuid().ToString("N"));
        try
        {
            string tempProfile = Path.Combine(sessionDir, "profile");
            string tempUserData = Path.Combine(tempProfile, "UserData");
            Directory.CreateDirectory(Path.Combine(tempUserData, "Houses"));
            Directory.CreateDirectory(Path.Combine(tempUserData, "Characters"));
            _ = NeighborhoodExport.Export(
                session: sessionDir,
                mode: 7,
                profile: tempProfile,
                gameRoot: gameRoot,
                includeRenderScenes: false,
                existingRegistry: registry);
            using var doc = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(sessionDir, "neighborhood.json")));
            var houses = doc.RootElement.GetProperty("entries").EnumerateArray()
                .Select(static e => e.GetProperty("house").GetInt32())
                .ToArray();
            Assert.DoesNotContain(99, houses);
            Assert.Contains(90, houses);
            Assert.Contains(98, houses);
        }
        finally
        {
            if (Directory.Exists(sessionDir))
                Directory.Delete(sessionDir, recursive: true);
        }
    }
}
