using System.IO.Compression;
using System.Text;
using SimsSDL;
using SimsSDL.Core;

namespace SimsEngine.Tests.Client;

public sealed class FanExpansionImportTests
{
    [Fact]
    public void FirstInstallCopiesSharedLocalChoicesOnlyOnce()
    {
        var root = Directory.CreateTempSubdirectory();
        try
        {
            var settings = FanSeasonsSettings.Load(root.FullName, "fan.expansionpack8");
            var local = new Dictionary<string, string>
            {
                ["ownCalendar"] = "off", ["daysPerSeason"] = "3", ["weather"] = "off",
                ["autumnLeaves"] = "off", ["seasons"] = "on", ["holidays"] = "off"
            };
            Assert.True(settings.ImportLocalOptions(local));
            Assert.True(settings.LegacyHolidays);
            Assert.Equal("3", settings.Values["seasonLength"]);
            Assert.Equal("off", settings.Values["weather"]);
            Assert.Equal("off", settings.Values["autumnLeaves"]);
            local["daysPerSeason"] = "14";
            Assert.False(settings.ImportLocalOptions(local));
            var reloaded = FanSeasonsSettings.Load(root.FullName, "fan.expansionpack8");
            Assert.False(reloaded.ImportLocalOptions(local));
            Assert.Equal("3", reloaded.Values["seasonLength"]);
        }
        finally { root.Delete(true); }
    }

    private static void Add(ZipArchive zip, string path, string text)
    {
        using var writer = new StreamWriter(zip.CreateEntry(path).Open(), Encoding.ASCII);
        writer.Write(text);
    }

    private static string MakeRelease(string folder, string version)
    {
        var path = Path.Combine(folder, $"Seasons-{version}.zip");
        using var zip = ZipFile.Open(path, ZipArchiveMode.Create);
        Add(zip, "README.txt", $"The Sims: Seasons {version} - manual installation\nCopy Game Files.\n");
        Add(zip, "Game Files/INSTALL.txt", "The Sims: Seasons - Seasons\n");
        Add(zip, "Game Files/ExpansionPack8/ExpansionPack8.far", "far");
        Add(zip, "Game Files/ExpansionPack8/SeasonsCareers.iff", "iff");
        Add(zip, "Game Files/ExpansionPack8/a001fafit_ssn.cmx", "cmx");
        Add(zip, "Game Files/GameData/Global/Global.iff", "global");
        Add(zip, "Game Files/ExpansionPack3/TreesHD.iff", "trees");
        Add(zip, "Mods - Complete Collection or CD/GameData/UIText2.iff", "other mod");
        Add(zip, "Mods - Complete Collection or CD/mods/seasons_cc.dll", "dll");
        return path;
    }

    [Fact]
    public void DroppedReleaseZipInstallsGameFilesAsOverlayPackAndUpdatesInPlace()
    {
        var temp = Directory.CreateTempSubdirectory("fan-expansion").FullName;
        try
        {
            var game = Path.Combine(temp, "game");
            var data = Path.Combine(temp, "data");
            Directory.CreateDirectory(game);

            var first = ModManager.ImportDroppedFile(game, data, MakeRelease(temp, "1.0.0-prerelease10"));
            Assert.True(first.Succeeded, first.Summary);
            Assert.Equal("Installed The Sims: Seasons 1.0.0-prerelease10.", first.Summary);

            var packDir = Path.Combine(data, "Packs", "fan.expansionpack8");
            var pack = new ContentPack(packDir);
            Assert.Equal("fan.expansionpack8", pack.Manifest.Id);
            Assert.True(pack.Manifest.IsGameFolderOverlay);
            Assert.Equal(
                ["expansionpack3/treeshd.iff", "expansionpack8/a001fafit_ssn.cmx", "expansionpack8/expansionpack8.far",
                 "expansionpack8/seasonscareers.iff", "gamedata/global/global.iff"],
                pack.Assets.Keys.Order(StringComparer.Ordinal));
            Assert.Equal("pack:" + pack.Directory, first.InstalledModKey);

            var stack = new PackStack([pack]);
            Assert.Empty(stack.Objects);
            Assert.Empty(stack.AvatarResources);

            var second = ModManager.ImportDroppedFile(game, data, MakeRelease(temp, "1.0.0-prerelease11"));
            Assert.True(second.Succeeded, second.Summary);
            Assert.Equal("Updated The Sims: Seasons from 1.0.0-prerelease10 to 1.0.0-prerelease11.", second.Summary);
            Assert.Equal("1.0.0-prerelease11", new ContentPack(packDir).Manifest.Version);
            Assert.Equal(["fan.expansionpack8"], Directory.EnumerateDirectories(Path.Combine(data, "Packs")).Select(Path.GetFileName).Where(n => !n!.StartsWith('.')));
            Assert.Empty(Directory.EnumerateDirectories(Path.Combine(data, "Packs", ".replaced")));
        }
        finally
        {
            Directory.Delete(temp, recursive: true);
        }
    }

    [Fact]
    public void ReleaseZipWithEscapingPathsIsRefused()
    {
        var temp = Directory.CreateTempSubdirectory("fan-expansion-escape").FullName;
        try
        {
            var path = Path.Combine(temp, "Seasons.zip");
            using (var zip = ZipFile.Open(path, ZipArchiveMode.Create))
            {
                Add(zip, "ExpansionPack8/ExpansionPack8.far", "far");
                Add(zip, "ExpansionPack8/../../../../escaped.iff", "iff");
            }

            var result = ModManager.ImportDroppedFile(Path.Combine(temp, "game"), Path.Combine(temp, "data"), path);
            Assert.False(result.Succeeded, result.Summary);
            Assert.Empty(Directory.EnumerateFiles(temp, "escaped.iff", SearchOption.AllDirectories));
            Assert.False(Directory.Exists(Path.Combine(temp, "data", "Packs", "fan.expansionpack8")));
        }
        finally
        {
            Directory.Delete(temp, recursive: true);
        }
    }

    [Fact]
    public void DroppedExpansionFolderIsRecognizedButOrdinaryFoldersAreNot()
    {
        var temp = Directory.CreateTempSubdirectory("fan-expansion-folder").FullName;
        try
        {
            var expansion = Path.Combine(temp, "ExpansionPack8");
            Directory.CreateDirectory(expansion);
            File.WriteAllText(Path.Combine(expansion, "SeasonsCareers.iff"), "iff");
            var plain = Path.Combine(temp, "Chairs");
            Directory.CreateDirectory(plain);
            File.WriteAllText(Path.Combine(plain, "Chair.iff"), "iff");

            Assert.True(GameFolderModImport.Recognizes(expansion));
            Assert.False(GameFolderModImport.Recognizes(plain));

            var result = ModManager.ImportDroppedFile(Path.Combine(temp, "game"), Path.Combine(temp, "data"), expansion);
            Assert.True(result.Succeeded, result.Summary);
            Assert.True(File.Exists(Path.Combine(temp, "data", "Packs", "fan.expansionpack8", "files", "ExpansionPack8", "SeasonsCareers.iff")));
        }
        finally
        {
            Directory.Delete(temp, recursive: true);
        }
    }

    [Fact]
    public void InstalledSeasonsOffersItsOptionsAndKeepsThemGameWide()
    {
        var temp = Directory.CreateTempSubdirectory("fan-expansion-options").FullName;
        try
        {
            var game = Path.Combine(temp, "game");
            var data = Path.Combine(temp, "data");
            Directory.CreateDirectory(game);
            Assert.True(ModManager.ImportDroppedFile(game, data, MakeRelease(temp, "1.0.0-prerelease10")).Succeeded);
            var pack = new ContentPack(Path.Combine(data, "Packs", "fan.expansionpack8"));

            var page = Assert.Single(FanSeasonsSettings.OptionsPages(pack)!);
            Assert.Equal(["seasons", "weather", "autumnLeaves", "seasonLength", "weatherVolume"], page.Items.Select(static item => item.Key));

            var settings = FanSeasonsSettings.Load(data, pack.Manifest.Id);
            Assert.True(settings.LegacyHolidays);
            Assert.Equal(false, settings.Request(false)["holidays"]);
            Assert.Equal(true, settings.Request(true)["holidays"]);
            Assert.Equal(true, settings.Request(false)["weather"]);
            Assert.Equal(10, settings.Request(false)["weatherVolume"]);
            Assert.True(settings.Apply("volume-0"));
            Assert.False(settings.Apply("volume-11"));
            Assert.True(settings.Apply("toggle-leaves"));
            Assert.True(settings.Apply("toggle-weather"));
            Assert.True(settings.Apply("length-21"));
            Assert.False(settings.Apply("length-20"));
            Assert.False(settings.Apply("length-21"));

            var reloaded = FanSeasonsSettings.Load(data, pack.Manifest.Id);
            Assert.Equal(false, reloaded.Request(false)["weather"]);
            Assert.Equal(21, reloaded.Request(false)["seasonLength"]);
            Assert.Equal("off", reloaded.Values["weather"]);
            Assert.Equal("on", reloaded.Values["seasons"]);
            Assert.Equal("off", reloaded.Values["weatherSounds"]);
            Assert.Equal(false, reloaded.Request(false)["autumnLeaves"]);
            Assert.Equal(0, reloaded.Request(false)["weatherVolume"]);
            Assert.True(reloaded.Apply("length-3"));
            Assert.Equal(3, FanSeasonsSettings.Load(data, pack.Manifest.Id).Request(false)["seasonLength"]);
        }
        finally
        {
            Directory.Delete(temp, recursive: true);
        }
    }
}
