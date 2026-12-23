using SimsEngine.Simulation;
using SimsSimulation;

namespace SimsEngine.Tests.E2E;

[Collection("Neighborhoods")]
[Trait("Suite", "E2E")]
public sealed class CabTripTests
{
    [InstalledTheory]
    [InlineData(241, 3, 200, 0xe6656e6au)]
    [InlineData(258, 2, 50, 0x8ffbe3f2u)]
    public void DowntownShoppingChargesOnceAndAddsRosesToTheBuyersInventory(int display, int option, int price, uint gift)
    {
        var game = E2EHarness.RequireGameDir(5, 26);
        using var profile = E2EHarness.CreateIsolatedProfile(game, 5, 26);
        using var server = E2EHarness.StartServer(profile, house: 5, language: 5);
        var home = server.World!;
        var bella = Assert.IsType<XPerson>(home.ObjectById(18));
        var mortimer = Assert.IsType<XPerson>(home.ObjectById(21));
        home.InteractionExecutorScope(bella).AddOrIncrement(1, mortimer.TypeRecord!.Key, 1);
        home.RunGenericSimsCall11Native(bella, 26, 1, 0, 0);
        server.BatchRun(1);
        var world = server.World!;
        var buyer = world.WalkOrder.OfType<XPerson>().Single(o => o.TypeRecord?.Key == bella.TypeRecord!.Key);
        for (int i = 0; i < 20; i++)
        {
            server.BatchRun(10);
            AnswerDialogs(server, world, 26);
        }

        server.HandleJson("selectSim", new { objectID = buyer.Id });
        var budget = world.FamilyBudget!.ReadFamilyBudget();
        var menu = server.HandleJson("menu", new { objectID = display }).GetProperty("result");
        var response = server.HandleJson("interact", menu[option]);
        Assert.True(response.GetProperty("ok").GetBoolean(), response.ToString());
        for (int i = 0; i < 200; i++)
        {
            server.BatchRun(10);
            AnswerDialogs(server, world, 26);
        }

        Assert.Equal(budget - price, world.FamilyBudget.ReadFamilyBudget());
        var inventory = world.NeighborInventory(buyer[PersonData.NeighborId]).Entries;
        Assert.Contains(inventory, x => x.Key1 == 0 && unchecked((uint)x.Key2) == gift && x.Count == 1);
    }

    [InstalledFact]
    public void DowntownDateKeepsBothFormalOutfitsWhenThePassengerEntranceIsBlocked()
    {
        var game = E2EHarness.RequireGameDir(5, 26);
        using var profile = E2EHarness.CreateIsolatedProfile(game, 5, 26);
        using var server = E2EHarness.StartServer(profile, house: 5);
        var home = server.World!;
        var bella = Assert.IsType<XPerson>(home.ObjectById(18));
        var mortimer = Assert.IsType<XPerson>(home.ObjectById(21));
        for (var tick = 0; tick < 30; tick++)
        {
            server.BatchRun(1);
            AnswerDialogs(server, home, 26);
        }
        const short formal = 4;
        bella[PersonData.CurrentOutfit] = mortimer[PersonData.CurrentOutfit] = formal;
        Assert.True(server.HandleJson("selectSim", new { objectID = bella.Id }).GetProperty("ok").GetBoolean());
        var menu = server.HandleJson("menu", new { objectID = mortimer.Id }).GetProperty("result");
        var invite = menu.EnumerateArray().Single(item => item.GetProperty("name").GetString() == "Invite Downtown");
        Assert.True(server.HandleJson("interact", invite).GetProperty("ok").GetBoolean());

        ObjectPosition? blocked = null;
        var rerouted = false;
        var boarded = false;
        for (var tick = 0; tick < 5000 && server.World == home; tick++)
        {
            if (tick == 1250)
            {
                home.SetObjectPosition(bella, new ObjectPosition(38 * 16 + 8, 26 * 16 + 8, 1));
                home.SetObjectPosition(mortimer, new ObjectPosition(16 * 16 + 8, 24 * 16 + 8, 1));
            }
            if (mortimer.CurrentActionRecord?.ActionTree == 4106 && mortimer.NativeRoute is { } route &&
                mortimer.Position.X > 35 * 16)
            {
                if (blocked is null)
                {
                    blocked = route.Destination;
                    home.SetObjectPosition(home.ObjectById(224)!, route.Destination);
                    Assert.False(home.CanPlaceObject(mortimer, route.Destination));
                }
                else if (route.Destination != blocked) rerouted = true;
            }
            if (blocked is not null && bella.Position.X < 0)
            {
                Assert.True(mortimer.Position.X < 0);
                Assert.Equal(0, mortimer[PersonData.RouteResult]);
                boarded = true;
            }
            server.BatchRun(1);
            if (server.World == home) AnswerDialogs(server, home, 26);
        }
        Assert.True(rerouted);
        Assert.True(boarded);
        Assert.Equal(26, server.State().GetProperty("house").GetInt16());
        var visitors = server.World!.WalkOrder.OfType<XPerson>().ToArray();
        var leader = visitors.Single(p => p.TypeRecord?.Key == bella.TypeRecord!.Key);
        var partner = visitors.Single(p => p.TypeRecord?.Key == mortimer.TypeRecord!.Key);
        for (var tick = 0; tick < 100 && leader[PersonData.AutoFollowHotDate] == 0; tick++)
            server.BatchRun(1);
        Assert.Equal(-partner.Id, leader[PersonData.AutoFollowHotDate]);
        Assert.Equal(leader.Id, partner[PersonData.AutoFollowHotDate]);
        Assert.Equal(formal, leader[PersonData.CurrentOutfit]);
        Assert.Equal(formal, partner[PersonData.CurrentOutfit]);
    }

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
