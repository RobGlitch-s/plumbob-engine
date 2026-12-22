using SimsEngine.Simulation;
using SimsSimulation;

namespace SimsEngine.Tests.E2E;

[Collection("Neighborhoods")]
[Trait("Suite", "E2E")]
public sealed class CabTripTests
{
    [InstalledTheory]
    [InlineData(5, 26, null)]
    [InlineData(63, 24, "Burb_11.FAM")]
    public void CabPhoneRoundTrip(short home, short downtown, string? family)
    {
        var game = E2EHarness.RequireGameDir(home, downtown);
        using var profile = E2EHarness.CreateIsolatedProfile(game, home, downtown);
        if (family is not null) ImportFamily(profile, game, family);
        using var server = E2EHarness.StartServer(profile, house: home);
        var world = server.World!;
        var actor = world.WalkOrder.OfType<XPerson>().First(p => p[PersonData.FamilyNumber] > 0 &&
            p[PersonData.PersonAge] >= 18 && !PersonAgeCategory.IsPet(p));
        var guid = actor.TypeRecord!.Key;
        Assert.True(server.HandleJson("selectSim", new { objectID = actor.Id }).GetProperty("ok").GetBoolean());
        CallCab("Phone - ", "Go Downtown -");
        Travel(downtown);
        for (var i = 0; i < 20 && !world.HasVisibleBlockingDialog; i++) server.BatchRun(20);
        CallCab("Phone - Pay Booth", "Go Home");
        Travel(home);
        Assert.Contains(world.WalkOrder.OfType<XPerson>(), person => person.TypeRecord?.Key == guid);

        void CallCab(string phoneName, string action)
        {
            var phone = world.WalkOrder.First(o => o.TypeRecord?.Name?.StartsWith(phoneName, StringComparison.Ordinal) == true &&
                o.Position.X > 0);
            var menu = server.HandleJson("menu", new { objectID = phone.Id }).GetProperty("result");
            var call = menu.EnumerateArray().First(x => x.GetProperty("name").GetString()!.Contains(action));
            Assert.True(server.HandleJson("interact", call).GetProperty("ok").GetBoolean());
        }

        void Travel(short target)
        {
            for (var i = 0; i < 300 && server.World == world; i++)
            {
                server.BatchRun(20);
                if (server.World == world) AnswerDialogs(server, world, downtown);
            }
            Assert.Equal(target, server.State().GetProperty("house").GetInt16());
            world = server.World!;
        }
    }

    private static void AnswerDialogs(ServerSession server, SimulationWorld world, short downtown)
    {
        foreach (var dialog in world.DialogRecords.Where(d => d.Visible && d.State < 2).ToArray())
        {
            var response = server.HandleJson("dialogResponse", new
            {
                token = dialog.Token, code = dialog.Kind == 5 ? 1 : 0,
                text = dialog.Kind == 5 ? downtown.ToString(System.Globalization.CultureInfo.InvariantCulture) : ""
            });
            Assert.True(response.GetProperty("ok").GetBoolean(), response.ToString());
        }
    }

    private static void ImportFamily(IsolatedProfileScope profile, string game, string family)
    {
        var copy = Path.Combine(profile.TempRoot, family);
        File.Copy(Path.Combine(game, "TemplateFamilyUnleashed", family), copy);
        NeighborhoodEdits.ImportFile(copy, profile.UserData, game);
    }

    [InstalledFact]
    public void BurbDogEatsAndSleepsWithInstalledObjects()
    {
        var game = E2EHarness.RequireGameDir(63);
        using var profile = E2EHarness.CreateIsolatedProfile(game, 63);
        ImportFamily(profile, game, "Burb_11.FAM");
        using var server = E2EHarness.StartServer(profile, house: 63);
        var world = server.World!;
        var dog = world.WalkOrder.OfType<XPerson>().Single(PersonAgeCategory.IsPet);
        dog[Motive.Hunger] = -82;
        dog[Motive.Energy] = 30;
        var ate = false;
        for (var i = 0; i < 90; i++)
        {
            server.BatchRun(20);
            AnswerDialogs(server, world, 0);
            ate |= dog.AnimationPlayback?.Clip.Name.StartsWith("d2o-petbowl-eat", StringComparison.Ordinal) == true;
        }
        Assert.True(ate);
        Assert.True(dog[Motive.Hunger] > -40);
        dog[Motive.Hunger] = 80;
        dog[Motive.Energy] = -84;
        float? restingEnergy = null;
        for (var i = 0; i < 220; i++)
        {
            server.BatchRun(20);
            AnswerDialogs(server, world, 0);
            if (dog.AnimationPlayback?.Clip.Name.Contains("sleep", StringComparison.Ordinal) != true) continue;
            restingEnergy ??= dog[Motive.Energy];
            if (dog[Motive.Energy] > restingEnergy + 3) return;
        }
        Assert.Fail("The dog did not regain energy while sleeping.");
    }
}
