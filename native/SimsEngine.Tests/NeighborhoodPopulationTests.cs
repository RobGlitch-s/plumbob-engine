using SimsEngine.Content;
using SimsEngine.Formats;
using SimsEngine.Simulation;
using SimsSimulation;

namespace SimsEngine.Tests;

public class NeighborhoodPopulationTests : IDisposable
{
    private readonly DirectoryInfo temp = Directory.CreateTempSubdirectory();
    public void Dispose() => temp.Delete(true);

    [Fact]
    public void LegacySaveTakesPrecedenceOnlyOnFirstImport()
    {
        if (OperatingSystem.IsWindows()) return;
        var steam = temp.CreateSubdirectory("steamapps");
        var game = steam.CreateSubdirectory("common/The Sims 1").FullName;
        File.WriteAllText(Path.Combine(game, "The Sims 1 Launcher.exe"), "");
        var legacy = steam.CreateSubdirectory("compatdata/3314060/pfx/drive_c/users/steamuser/Saved Games/Electronic Arts/The Sims 25");
        var profile = temp.CreateSubdirectory("profile").FullName;
        foreach (var source in new[] { game, legacy.FullName })
        {
            var town = Path.Combine(source, "UserData2");
            Directory.CreateDirectory(Path.Combine(town, "Houses"));
            File.WriteAllText(Path.Combine(town, "Neighborhood.iff"), source);
        }
        Directory.CreateDirectory(Path.Combine(legacy.FullName, "UserData9", "Houses"));
        File.WriteAllText(Path.Combine(legacy.FullName, "UserData9", "Neighborhood.iff"), "");
        Assert.True(ProfileBootstrap.HasNeighborhoodSource(game, 9));
        Assert.False(ProfileBootstrap.HasNeighborhoodSource(game, 3));
        Assert.True(ProfileBootstrap.EnsureNeighborhoodImported(game, profile, 2));
        var copy = Path.Combine(profile, "UserData2", "Neighborhood.iff");
        Assert.Equal(legacy.FullName, File.ReadAllText(copy));
        File.WriteAllText(copy, "Played");
        Assert.False(ProfileBootstrap.EnsureNeighborhoodImported(game, profile, 2));
        Assert.Equal("Played", File.ReadAllText(copy));
        Assert.Equal(legacy.FullName, File.ReadAllText(Path.Combine(legacy.FullName, "UserData2", "Neighborhood.iff")));
    }

    [InstalledFact]
    public void LegacyUpdatesVacantHousesButPreservesLocalEditsAndFamilies()
    {
        if (OperatingSystem.IsWindows()) return;
        var installed = Path.Combine(TestGameLocator.Locate()!, "UserData");
        var steam = temp.CreateSubdirectory("steamapps");
        var game = steam.CreateSubdirectory("common/The Sims 1").FullName;
        File.WriteAllText(Path.Combine(game, "The Sims 1 Launcher.exe"), "");
        var legacy = steam.CreateSubdirectory("compatdata/3314060/pfx/drive_c/users/steamuser/Saved Games/Electronic Arts/The Sims 25/UserData").FullName;
        var profile = temp.CreateSubdirectory("profile").FullName;
        var user = Path.Combine(profile, "UserData");
        string Lot(string root, int house) => Path.Combine(root, "Houses", $"House{house:D2}.iff");
        foreach (var root in new[] { legacy, Path.Combine(game, "UserData"), user })
        {
            Directory.CreateDirectory(Path.Combine(root, "Houses"));
            File.Copy(Path.Combine(installed, "Neighborhood.iff"), Path.Combine(root, "Neighborhood.iff"));
            foreach (int house in new[] { 5, 10 })
                File.Copy(Lot(installed, house), Lot(root, house));
        }
        void Refresh() => ProfileBootstrap.EnsureNeighborhoodImported(game, profile, 1);
        byte[] replacement = File.ReadAllBytes(Lot(installed, 6));
        File.WriteAllBytes(Lot(legacy, 10), replacement);
        File.WriteAllBytes(Lot(legacy, 5), replacement);
        Refresh();
        Assert.Equal(replacement, File.ReadAllBytes(Lot(user, 10)));
        Assert.Equal(File.ReadAllBytes(Lot(installed, 5)), File.ReadAllBytes(Lot(user, 5)));
        File.WriteAllText(Lot(legacy, 10), "incomplete");
        Refresh();
        Assert.Equal(replacement, File.ReadAllBytes(Lot(user, 10)));
        byte[] next = File.ReadAllBytes(Lot(installed, 3));
        File.WriteAllBytes(Lot(legacy, 10), next);
        Refresh();
        Assert.Equal(next, File.ReadAllBytes(Lot(user, 10)));
        File.WriteAllText(Lot(user, 10), "my edits");
        File.WriteAllBytes(Lot(legacy, 10), replacement);
        Refresh();
        Assert.Equal("my edits", File.ReadAllText(Lot(user, 10)));
        Assert.Equal(replacement, File.ReadAllBytes(Lot(legacy, 10)));
    }

    [InstalledFact]
    public void OldTownPatchesOnlyPopulateUnchangedVacantLots()
    {
        string game = TestGameLocator.Locate()!;
        ProfileBootstrap.EnsureNeighborhoodImported(game, temp.FullName, 2);
        var user = Path.Combine(temp.FullName, "UserData2");
        string custom = Path.Combine(user, "Houses", "House69.iff");
        File.AppendAllText(custom, "custom");
        var expected = File.ReadAllBytes(custom);
        NeighborhoodPopulation.Ensure(temp.FullName, user, game, 1);
        var path = Path.Combine(user, "Neighborhood.iff");
        var town = IffFile.Open(path);
        var fami = ResourceType.Parse("FAMI");
        var households = town.OfType(fami).Where(c => c.Id != 0).Select(c => Family.Read(town, c)).ToList();
        Assert.Equal([9, 56, 63, 76, 77], households.Where(f => f.HouseNumber > 0).Select(f => f.HouseNumber).Order());
        Assert.Equal(expected, File.ReadAllBytes(custom));
        Assert.Equal(8, Family.Read(town, town.Find(fami, 4000)!).Members.Count);
        Assert.NotNull(town.Find(fami, 2000));
        NeighborhoodPopulation.Ensure(temp.FullName, user, game, 1);
        Assert.Equal(town.Bytes.ToArray(), File.ReadAllBytes(path));
    }

    [InstalledFact]
    public void MissingCharacterSlotsNeverTurnIntoTemplateNeighbors()
    {
        string game = TestGameLocator.Locate()!;
        var registry = ObjectRegistry.Scan(game, Path.Combine(game, "UserData2", "Characters"));
        var missing = new Neighbor(0, 10, "Missing", 0, null, 2, 0x12345678, new Dictionary<int, IReadOnlyList<int>>());
        var world = SavedLotObjectLoader.Restore([], [], registry.Find, _ => null, typeRegistry: registry,
            savedNeighbors: new Neighbors(73, 2, [missing]));
        Assert.Null(world.NeighborWalkOrder[0]);
        Assert.True(world.AllocateNeighborSlot() > 1);
        Assert.DoesNotContain((short)2, world.Neighbors.Keys);
        Assert.NotEmpty(world.Neighbors);
        Assert.DoesNotContain(world.Neighbors.Values, n => LotObjects.IsPlaceholder(unchecked((uint)n.TypeRecordKey)));
    }

    [InstalledFact]
    public void ImportedNamesSurviveConflictingCatalogAndReload()
    {
        var game = TestGameLocator.Locate()!;
        ProfileBootstrap.EnsureNeighborhoodImported(game, temp.FullName, 2);
        var user = Path.Combine(temp.FullName, "UserData2");
        var folder = Directory.CreateDirectory(Path.Combine(temp.FullName, "UserData", "Import"));
        var file = IffFile.Open(Path.Combine(game, "TemplateFamilyUnleashed", "Kat_6.FAM"))
            .WithChunkDataResized(ResourceType.Parse("FAMs"), 6, StringTable.CreateLanguageValues(["Rivera"]))
            .WithChunkDataResized(ResourceType.Ctss, 1000, StringTable.CreateLanguageValues(["Baker"]))
            .WithChunkDataResized(ResourceType.Ctss, 112, StringTable.CreateLanguageValues(["Pepper", "Curious cat"]));
        File.WriteAllBytes(Path.Combine(folder.FullName, "Cats.FAM"), file.Bytes.ToArray());
        var candidates = NeighborhoodEdits.EnumerateImportCandidates(user, temp.FullName, game, 12).Candidates;
        var index = Array.FindIndex(candidates, c => c.FamilyName == "Rivera");
        Assert.True(index >= 0);
        Assert.Contains("Pepper", candidates[index].Members);
        Assert.Contains("Scout", candidates[index].Members);
        NeighborhoodEdits.ImportCandidate(user, temp.FullName, game, index, 12);
        var town = IffFile.Open(Path.Combine(user, "Neighborhood.iff"));
        Assert.Contains("Rivera", NeighborhoodExport.ReadFamilyStrings(town, 1).Values);
        var setup = WorldBootstrap.Load(game, Path.Combine(user, "Houses", "House56.iff"), 12, lotKey: 56);
        var names = setup.ActiveFamily!.Members.Select(g => setup.Registry.Find(g)!.CatalogString(0, 12)).ToArray();
        Assert.Contains("Pepper", names);
        Assert.Contains("Scout", names);
        Assert.DoesNotContain("Luna", names);
        var live = setup.World.WalkOrder.OfType<XPerson>().Select(setup.World.SimDisplayName).ToArray();
        Assert.Contains("Pepper", live);
        Assert.Contains("Scout", live);
    }

    [InstalledFact]
    public void ImportedFamilyKeepsItsOwnIdentityAndLocalizedCatalog()
    {
        var game = TestGameLocator.Locate()!;
        ProfileBootstrap.EnsureNeighborhoodImported(game, temp.FullName, 2);
        var user = Path.Combine(temp.FullName, "UserData2");
        var folder = Directory.CreateDirectory(Path.Combine(temp.FullName, "UserData", "Import"));
        File.Copy(Path.Combine(game, "TemplateFamilyUnleashed", "Burb_11.FAM"), Path.Combine(folder.FullName, "Burb.FAM"));
        var candidates = NeighborhoodEdits.EnumerateImportCandidates(user, temp.FullName, game, 14).Candidates;
        Assert.Contains(candidates, c => c.FamilyName == "Campos");
        NeighborhoodEdits.ImportCandidate(user, temp.FullName, game, Array.FindIndex(candidates, c => c.FamilyName == "Campos"), 14);
        var setup = WorldBootstrap.Load(game, Path.Combine(user, "Houses", "House63.iff"), 14, lotKey: 63);
        Assert.Equal(4, setup.ActiveFamily!.Members.Count);
        foreach (var guid in setup.ActiveFamily.Members)
        {
            var entry = setup.Registry.Find(guid)!;
            Assert.DoesNotContain("Filename:", entry.CatalogString(1, 1));
            Assert.DoesNotContain("Template", entry.CatalogString(0, 14));
            Assert.Single(setup.World.Neighbors.Values, n => n.TypeRecordKey == unchecked((int)guid));
        }
        Assert.DoesNotContain(setup.World.WalkOrder.OfType<XPerson>(), sim => setup.World.SimDisplayName(sim).Contains("Template"));
    }

    [InstalledFact]
    public void ExpansionVisitorsHaveNamesPortraitsAndStableIdsInAnOlderTown()
    {
        string game = TestGameLocator.Locate()!;
        ProfileBootstrap.EnsureNeighborhoodImported(game, temp.FullName, 2);
        var user = Path.Combine(temp.FullName, "UserData2");
        var path = Path.Combine(user, "Neighborhood.iff");
        var before = IffFile.Open(path);
        var fami = ResourceType.Parse("FAMI");
        var old = before.OfType(fami).ToArray();
        int added = NeighborhoodPopulation.Populate(user, game, 1);
        Assert.InRange(added, 110, 130);
        var town = IffFile.Open(path);
        foreach (var chunk in old) Assert.Equal(chunk.Data.ToArray(), town.Find(fami, chunk.Id)!.Data.ToArray());
        var registry = ObjectRegistry.ScanPeopleOnly(game, Path.Combine(user, "Characters"));
        var roster = Neighbors.Read(town, town.OfType(ResourceType.Parse("NBRS")).Single());
        var records = roster.Entries.ToDictionary(n => n.NeighborId);
        var visitors = town.OfType(fami).Where(c => NeighborhoodPopulation.IsVisitorFamily(c.Id)).ToArray();
        Assert.Equal(14, visitors.Length);
        Assert.Equal(added, visitors.Sum(c => Family.Read(town, c).Members.Count));
        foreach (var chunk in visitors)
        {
            var family = Family.Read(town, chunk);
            Assert.Equal(chunk.Id, family.FamilyNumber);
            foreach (var guid in family.Members)
            {
                var sim = Assert.Single(records.Values, n => n.Guid == guid);
                Assert.Equal((short)chunk.Id, sim.PersonData![(int)PersonData.FamilyNumber]);
                var entry = registry.Find(guid)!;
                Assert.Equal(2, entry.Definition[ObjdField.Type]);
                Assert.False(string.IsNullOrWhiteSpace(entry.CatalogString(0, 1)));
                Assert.NotEqual("TemplatePerson", entry.CatalogString(0, 1));
                Assert.NotNull(entry.File.Find(ResourceType.Parse("BMP_"), 2003));
            }
        }
        var setup = WorldBootstrap.Load(game, Path.Combine(user, "Houses", "House09.iff"), lotKey: 9);
        Assert.DoesNotContain(setup.World.Neighbors.Values, n => LotObjects.IsPlaceholder(unchecked((uint)n.TypeRecordKey)));
        foreach (var group in visitors)
        foreach (var guid in Family.Read(town, group).Members)
        {
            var id = roster.Entries.Single(n => n.Guid == guid).NeighborId;
            Assert.Equal(guid, unchecked((uint)setup.World.Neighbors[id].TypeRecordKey));
        }
        var residents = setup.ActiveFamily!.Members.Select(guid => setup.Registry.Find(guid)!.CatalogString(0, 1));
        Assert.Equal(["Frankie", "Sylvia Marie"], residents.Order());
        Assert.DoesNotContain(setup.World.WalkOrder.OfType<XPerson>(), sim => setup.World.SimDisplayName(sim).Contains("Template"));
        Assert.Equal(0, NeighborhoodPopulation.Populate(user, game, 1));
        Assert.Equal(town.Bytes.ToArray(), File.ReadAllBytes(path));
        Assert.DoesNotContain(NeighborhoodExport.UnhousedFamilies(user, game), f => NeighborhoodPopulation.IsVisitorFamily(f.Id));
    }
}
