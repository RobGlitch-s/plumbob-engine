using System.IO.Compression;
using System.Text.Json;
using SimsEngine.Formats;
using SimsEngine.Simulation;
using SimsEngine.World;
using SimsSDL.Client;
using SimsSDL.Core;
using SimsSDL.UI;
using Town = SimsSimulation.Neighborhoods;
using TownExport = SimsSimulation.NeighborhoodExport;

namespace SimsEngine.Tests.Client;

[Collection("Neighborhoods")]
public sealed class NeighborhoodImportTests : IDisposable
{
    private readonly DirectoryInfo _temp = Directory.CreateTempSubdirectory("plumbob-town-");
    private string Profile => SaveManager.ProfileDirectory(_temp.FullName, "player");
    public void Dispose()
    {
        Town.Current = 1;
        _temp.Delete(true);
    }

    private static void Add(ZipArchive zip, string name, byte[] bytes)
    {
        using var entry = zip.CreateEntry(name).Open();
        entry.Write(bytes);
    }

    [Theory]
    [InlineData("../outside.iff")]
    [InlineData("D:/UserData/Houses/House07.iff")]
    [InlineData("/outside.iff")]
    [InlineData("Town/Houses/..\\House01.iff")]
    [InlineData("Town/NEIGHBORHOOD.iff")]
    public void RejectsUnsafeAndDuplicateEntriesWithoutPublishing(string entry)
    {
        string path = Path.Combine(_temp.FullName, "bad.zip");
        using (var zip = ZipFile.Open(path, ZipArchiveMode.Create))
        {
            Add(zip, "Town/Neighborhood.iff", []);
            Add(zip, entry, []);
        }
        Assert.Throws<InvalidDataException>(() => SaveManager.TryImportNeighborhood(_temp.FullName, _temp.FullName, "player", path));
        Assert.False(Directory.Exists(Profile) && Directory.EnumerateFileSystemEntries(Profile).Any());
    }

    [Fact]
    public void LeavesModsAloneAndRejectsAnIncompleteProject()
    {
        var path = Path.Combine(_temp.FullName, "objects.zip");
        using (var zip = ZipFile.Open(path, ZipArchiveMode.Create))
            Add(zip, "Downloads/Clock.iff", []);
        Assert.Null(SaveManager.TryImportNeighborhood(_temp.FullName, _temp.FullName, "player", path));
        path = Path.Combine(_temp.FullName, "island.nhood");
        using (var zip = ZipFile.Open(path, ZipArchiveMode.Create))
            Add(zip, "neighbourhood.json", "{}"u8.ToArray());
        Assert.Throws<InvalidDataException>(() => SaveManager.TryImportNeighborhood(_temp.FullName, _temp.FullName, "player", path));
        Assert.Empty(Directory.GetDirectories(Profile));
    }

    [InstalledFact]
    public void UnleashedBitmapWithoutNeighborhoodFileSurvivesImportAndReopening()
    {
        string game = TestGameLocator.Locate()!;
        var content = new GameContent(game);
        var bitmap = content.Read("UIGraphics/Community/NScreen_unleashed.bmp");
        string path = Path.Combine(_temp.FullName, "Bay.zip");
        using (var zip = ZipFile.Open(path, ZipArchiveMode.Create))
        {
            Add(zip, "Bay/neighborhoodul.bmp", bitmap);
            Add(zip, "Bay/neighborhoodul0.jpg", []);
            Add(zip, "Bay/LotLocations.iff", File.ReadAllBytes(Path.Combine(game, "TemplateCommunity", "LotLocations.iff")));
        }
        var result = SaveManager.TryImportNeighborhood(game, _temp.FullName, "player", path)!;
        string town = Path.Combine(Profile, Town.DirectoryName(result.Number));
        Assert.Equal("unleashed", Town.ImportedLayout(town));
        Assert.True(File.Exists(Path.Combine(town, "Neighborhood.iff")));
        foreach (int mode in new[] { 1, 4 })
        {
            var export = SimsSDL.Client.NeighborhoodExport.CreateSynchronously(content, _temp.FullName, _temp.FullName,
                mode: mode, neighborhood: result.Number, nativeEngine: true);
            using var manifest = JsonDocument.Parse(File.ReadAllBytes(export.Manifest));
            var root = manifest.RootElement;
            Assert.Empty(root.GetProperty("animationLayers").EnumerateArray());
            Assert.Equal(bitmap, File.ReadAllBytes(Path.Combine(export.Session, root.GetProperty("backgroundImagePath").GetString()!)));
            if (mode == 1) File.Move(Town.CustomMap(town)!, Path.Combine(town, "NeighborhoodUL.BMP"));
        }
    }

    [InstalledFact]
    public void ProjectBecomesPlayableLotsAndSurvivesReopening()
    {
        string game = TestGameLocator.Locate()!;
        TestGameLocator.RequireFile(Path.Combine(game, "TemplateUserData", "Houses", "House51.iff"));
        string path = Path.Combine(_temp.FullName, "Bay.nhood");
        var project = new
        {
            Version = 1,
            Settings = new { Region = "OldTown", WaterLevel = -1, TileHalfWidthPx = 2 },
            TerrainCells = 60, TerrainSpacing = 10, SplatResolution = 61, SplatSpacing = 10,
            RoadGridSize = 54, RoadCellSize = 11, Roads = new[] { new[] { 25, 20 } },
            Lots = new[]
            {
                new { HouseId = 7, Name = "Dunes", Kind = "Residential", TileX = 275, TileY = 220, Size = 55,
                    RoadEdge = "MinX", SideMargin = 2, BackMargin = 2, ExtraRoadEdges = new[] { "MaxY" } },
                new { HouseId = 56, Name = "Park", Kind = "Community", TileX = 275, TileY = 330, Size = 44,
                    RoadEdge = "MaxY", SideMargin = 2, BackMargin = 2, ExtraRoadEdges = Array.Empty<string>() }
            }
        };
        using (var zip = ZipFile.Open(path, ZipArchiveMode.Create))
        {
            Add(zip, "neighbourhood.json", JsonSerializer.SerializeToUtf8Bytes(project));
            Add(zip, "heights.f32", new byte[61 * 61 * 4]);
            Add(zip, "materials.u8", new byte[61 * 61]);
        }
        var result = SaveManager.TryImportNeighborhood(game, _temp.FullName, "player", path)!;
        Assert.Equal("Bay", result.Name);
        string town = Path.Combine(Profile, Town.DirectoryName(result.Number));
        var zones = TownExport.ReadZoningDictionary(town, game);
        Assert.Equal(0, zones[7]);
        Assert.Equal(1, zones[56]);
        var file = IffFile.Open(Path.Combine(town, "Houses", "House07.iff"));
        var state = SimulationState.Read(file, file.Find(ResourceType.Parse("SIMI"), 1)!);
        Assert.Equal(7, state.Globals[(int)SimulationGlobal.CurrentHouse]);
        Assert.Equal(55, state.Globals[(int)SimulationGlobal.LotSize]);
        Assert.Equal(9, LotFloors.Read(file, 1)[4, 25]);
        Assert.Equal(12, LotFloors.Read(file, 1)[25, 44]);
        var water = LotWater.Read(file);
        for (int x = 0; x < 64; x++)
        for (int y = 0; y < 64; y++)
            Assert.False(water.IsWater(x, y));
        File.Delete(path);
        SaveManager.RenameNeighborhood(game, _temp.FullName, "player", result.Number, "Harbor");
        var export = SimsSDL.Client.NeighborhoodExport.CreateSynchronously(new GameContent(game), _temp.FullName, _temp.FullName,
            neighborhood: result.Number, nativeEngine: true);
        using var manifest = JsonDocument.Parse(File.ReadAllBytes(export.Manifest));
        var root = manifest.RootElement;
        Assert.True(File.Exists(Path.Combine(export.Session, root.GetProperty("backgroundImagePath").GetString()!)));
        var overlay = new OriginalNeighborhoodOverlay(new GameContent(game), new(), export.Manifest, export.Session);
        var canvas = new CGSize(800, 660);
        Assert.False(overlay.IsEnabled(BannerAction.Credits));
        Assert.Null(overlay.BannerActionAt(new CGPoint(212, 615), canvas));
        Assert.Equal(BannerAction.SimsLogo, overlay.BannerActionAt(new CGPoint(30, 12), canvas));
        var entries = root.GetProperty("entries").EnumerateArray().ToArray();
        Assert.Equal(new[] { 7, 56 }, entries.Select(e => e.GetProperty("house").GetInt32()));
        Assert.True(entries[1].GetProperty("community").GetBoolean());
        Assert.Equal(new[] { 84, 84 }, entries[0].GetProperty("footprint").EnumerateArray().Select(e => e.GetInt32()));
        Assert.Equal(7, overlay.HouseAt(new CGPoint(300, 296), canvas));
        Assert.Null(overlay.HouseAt(new CGPoint(222, 258), canvas));
        SaveManager.ResetNeighborhood(game, _temp.FullName, "player", result.Number, includeStartingFamilies: false);
        Assert.True(File.Exists(Town.CustomMap(town)));
        Assert.Equal(new[] { 7, 56 }, TownExport.ReadLotLocations(town, game, 4).Select(l => l.House));
    }

    [InstalledFact]
    public void FolderAndWrappedZipAreIndependentAndNeverOverwriteAnExistingSlot()
    {
        string game = TestGameLocator.Locate()!;
        string original = Path.Combine(game, "TemplateUserData");
        string source = Directory.CreateDirectory(Path.Combine(_temp.FullName, "Bay", "UserData2")).FullName;
        Directory.CreateDirectory(Path.Combine(source, "houses"));
        foreach (var name in new[] { "Neighborhood.iff", "Houses/House51.iff" })
        {
            TestGameLocator.RequireFile(Path.Combine(original, name));
            File.Copy(Path.Combine(original, name), Path.Combine(source, name.ToLowerInvariant()));
        }
        File.WriteAllText(Path.Combine(source, "Town.json"), """{"name":"Bay","layout":"classic"}""");
        File.WriteAllText(Path.Combine(source, "houses", "ignore.dll"), "ignore");
        string path = Path.Combine(_temp.FullName, "Bay.zip");
        ZipFile.CreateFromDirectory(Path.GetDirectoryName(source)!, path, CompressionLevel.Fastest, true);
        var first = SaveManager.TryImportNeighborhood(game, _temp.FullName, "player", source)!;
        string folder = Path.Combine(Profile, Town.DirectoryName(first.Number));
        Assert.False(File.Exists(Path.Combine(folder, "Houses", "ignore.dll")));
        Assert.Equal("classic", Town.ImportedLayout(folder));
        var second = SaveManager.TryImportNeighborhood(game, _temp.FullName, "player", path)!;
        Assert.NotEqual(first.Number, second.Number);
        Assert.NotEqual(first.Name, second.Name);
        var list = SaveManager.DiscoverNeighborhoods(game, _temp.FullName, "player", first.Number);
        Assert.Contains(list, t => t.Number == first.Number && t.Name == "Bay" && t.IsActive);
        Assert.Contains(list, t => t.Number == second.Number && t.Name == second.Name && !t.IsActive);
    }
}
