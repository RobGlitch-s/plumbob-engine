using SimsEngine.Formats;

namespace SimsEngine.Tests.E2E;

[Collection("Neighborhoods")]
[Trait("Suite", "E2E")]
public sealed class DecorativePlantTests
{
    [InstalledFact]
    public void PottedPlantsAreDecorativePlantsAndRugsAreNot()
    {
        var game = E2EHarness.RequireGameDir(5);
        using var profile = E2EHarness.CreateIsolatedProfile(game, 5);
        using var server = E2EHarness.StartServer(profile, house: 5);
        var sold = server.World!.ObjectRegistry!.Entries
            .Where(entry => entry.Definition[ObjdField.RoomSort] != 0 && entry.Chunk.Label is not null).ToArray();
        var plants = sold.Where(entry => entry.Chunk.Label!.StartsWith("Plant - Floor - ", StringComparison.Ordinal)).ToArray();
        var rugs = sold.Where(entry => entry.Chunk.Label!.StartsWith("Rug - ", StringComparison.Ordinal)).ToArray();

        Assert.NotEmpty(plants);
        Assert.NotEmpty(rugs);
        Assert.All(plants, entry => Assert.True(entry.Definition.DecorativePlant, entry.Chunk.Label));
        Assert.All(rugs, entry => Assert.False(entry.Definition.DecorativePlant, entry.Chunk.Label));
    }
}
