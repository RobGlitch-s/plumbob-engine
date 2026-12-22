using SimsEngine.Formats;
using SimsEngine.Simulation;
using SimsSimulation;
namespace SimsEngine.Tests;

public sealed class AvatarOutfitGenderTests
{
    [InstalledFact]
    public void WomanWithMaleSuitsInSavedBodyStrings_WearsHerOwnSwimsuitAndPajamas()
    {
        var gameDir = TestGameLocator.Locate();
        var house = gameDir is null ? null : Path.Combine(gameDir, "UserData", "Houses", "House05.iff");
        Assert.NotNull(gameDir);
        TestGameLocator.RequireFile(house);

        var boot = WorldBootstrap.Load(gameDir, house);
        var bella = boot.World.WalkOrder.OfType<XPerson>()
            .First(p => p[PersonData.PersonAge] >= 18 && (p[PersonData.Gender] & 1) != 0);
        var entry = boot.Registry.Find(unchecked((uint)bella.TypeRecord!.Key))!;
        var stringsId = entry.Definition[ObjdField.BodyStringsId];
        var table = StringTable.Read(entry.File, entry.File.Find(ResourceType.Str, stringsId)!);
        var values = table.ForLanguage(1).ToList();
        while (values.Count < 35) values.Add(string.Empty);
        values[30] = "f100mafat_original,BODY=F100MaFatlgt_original";
        values[31] = "S100MaFat_original,BODY=S100MaFatlgt_original";
        values[32] = "L100mafat_original,BODY=L100MaFatlgt_original";
        boot.Registry.ReplaceEntryFile(entry.Guid,
            entry.File.WithChunkDataResized(ResourceType.Str, stringsId, table.WriteLanguageValues(values, 1)));

        var geometry = AvatarSceneGeometry.For(gameDir, boot.Registry);
        var original = bella[PersonData.CurrentOutfit];
        try
        {
            bella[PersonData.CurrentOutfit] = 2;
            var swim = geometry.ResolveEffectivePartsForTest(bella, null).Body.Item1;
            bella[PersonData.CurrentOutfit] = 5;
            var pajamas = geometry.ResolveEffectivePartsForTest(bella, null).Body.Item1;

            Assert.StartsWith("nf", swim, StringComparison.OrdinalIgnoreCase);
            Assert.StartsWith("pajamaf", pajamas, StringComparison.OrdinalIgnoreCase);
        }
        finally
        {
            bella[PersonData.CurrentOutfit] = original;
        }
    }
}
