using SimsEngine.Simulation;
using Xunit;

namespace SimsEngine.Tests.E2E;

public sealed partial class GenerationsE2ETests
{
    private static readonly Motive[] EveryNeed =
        [Motive.Hunger, Motive.Bladder, Motive.Hygiene, Motive.Energy, Motive.Fun, Motive.Social, Motive.Comfort, Motive.Room];

    private static void Satisfy(XPerson sim)
    {
        foreach (var need in EveryNeed) sim.Motives[(int)need] = 80;
    }

    [Fact]
    public void ToddlersThinkOfWhatTheyNeed()
    {
        var game = E2EHarness.RequireGameDir(5);
        using var profile = E2EHarness.CreateIsolatedProfile(game, 5);
        using var server = E2EHarness.StartServer(profile, house: 5, packOverlay: TrustedPack(profile));
        var host = Host(server);
        host.Tick(0);
        var world = server.World!;
        var child = YouthMember(server);
        AgeYouth(server, child, 1);
        host.Tick(15);
        var slot = child.RuntimeSlots[0];
        foreach (var (need, thought) in new[]
        {
            (Motive.Hunger, ToddlerThought.Bottle), (Motive.Bladder, ToddlerThought.Diaper), (Motive.Hygiene, ToddlerThought.Bath),
            (Motive.Energy, ToddlerThought.Crib), (Motive.Fun, ToddlerThought.Toys)
        })
        {
            Satisfy(child);
            child.Motives[(int)need] = -60;
            Assert.True(ToddlerThoughts.Show(world, child, slot));
            Assert.Equal(world.ToddlerThoughts[thought].Id, slot.ReadWord(0x14));
        }
        Satisfy(child);
        Assert.False(ToddlerThoughts.Show(world, child, slot));
        child.PottyLessons = 3;
        Assert.Equal(ToddlerThought.Potty, ToddlerThoughts.For(child, Motive.Bladder));
        child.Motives[(int)Motive.Social] = -60;
        Assert.True(ToddlerThoughts.Show(world, child, slot));
        var favorite = ToddlerThoughts.Favorite(world, child);
        Assert.NotNull(favorite);
        Assert.False(PersonAgeCategory.IsChild(favorite) && favorite.Youth != YouthStage.Teen);
        Assert.Equal(child[PersonData.FamilyNumber], favorite[PersonData.FamilyNumber]);
    }

    [Fact]
    public void ToddlersGetHungryFasterButNeverStarve()
    {
        var game = E2EHarness.RequireGameDir(5);
        using var profile = E2EHarness.CreateIsolatedProfile(game, 5);
        using var server = E2EHarness.StartServer(profile, house: 5, packOverlay: TrustedPack(profile));
        var host = Host(server);
        host.Tick(0);
        var world = server.World!;
        server.HandleJson("freeWill", new { enabled = false });
        server.HandleJson("speed", new { value = 1 });
        var child = YouthMember(server);
        float Drop(Motive need)
        {
            Satisfy(child);
            Array.Copy(child.Motives, child.SavedPersonValues7CC, child.SavedPersonValues7CC.Length);
            world.PersonMotiveDecayTuning!.Apply(child, 12);
            return 80 - child.Motives[(int)need];
        }
        var before = new[] { Motive.Hunger, Motive.Bladder, Motive.Energy, Motive.Fun }.Select(Drop).ToArray();
        AgeYouth(server, child, 1);
        host.Tick(15);
        var after = new[] { Motive.Hunger, Motive.Bladder, Motive.Energy, Motive.Fun }.Select(Drop).ToArray();
        for (var i = 0; i < 3; i++) Assert.Equal(1.4f, after[i] / before[i], 2);
        Assert.Equal(before[3], after[3], 3);
        child.Motives[(int)Motive.Hunger] = -99.9f;
        server.BatchRun(200);
        Assert.InRange(child[Motive.Hunger], -97.5f, -90);
        Assert.Same(child, world.ObjectById(child.Id));
        child.Motives[(int)Motive.Hunger] = child.Motives[(int)Motive.Hygiene] = child.Motives[(int)Motive.Energy] = 60;
        child.Motives[(int)Motive.Bladder] = -96;
        server.BatchRun(1500);
        Assert.InRange(child[Motive.Bladder], -98, -90);
        Assert.InRange(child[Motive.Hygiene], 0, 45);
        Assert.DoesNotContain(world.WalkOrder, thing => thing.TypeRecord?.Name?.Contains("puddle", StringComparison.OrdinalIgnoreCase) == true);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void HungryToddlersAreFedByABusyCaregiver(bool walks)
    {
        var game = E2EHarness.RequireGameDir(5);
        using var profile = E2EHarness.CreateIsolatedProfile(game, 5);
        using var server = E2EHarness.StartServer(profile, house: 5, packOverlay: TrustedPack(profile));
        var host = Host(server);
        host.Tick(0);
        var world = server.World!;
        var child = YouthMember(server);
        AgeYouth(server, child, 1);
        host.Tick(15);
        if (walks) child.Crawl!.Learned = true;
        server.HandleJson("freeWill", new { enabled = true });
        server.HandleJson("speed", new { value = 1 });
        var dialogs = new List<string>();
        var tick = 15;
        var kinds = new HashSet<ToddlerPlayKind>();
        var fed = false;
        var grownUps = world.WalkOrder.OfType<XPerson>().Where(p => p[PersonData.FamilyNumber] == child[PersonData.FamilyNumber] && p != child).ToArray();
        for (var i = 0; i < 9000 && !fed; i++)
        {
            foreach (var sim in grownUps) Satisfy(sim);
            foreach (var need in EveryNeed.Where(need => need != Motive.Hunger)) child.Motives[(int)need] = 60;
            if (child.ToddlerCarry == null && !fed) child.Motives[(int)Motive.Hunger] = -70;
            server.BatchRun(1);
            Answer(server, world, dialogs);
            if (++tick % 15 == 0) host.Tick(tick);
            if (child.Play is { } play) kinds.Add(play.Kind);
            fed = child[Motive.Hunger] > 10;
        }
        Assert.True(fed, $"Pleas: {string.Join(", ", kinds)}; {child.Youth} {child.Position} hunger {child[Motive.Hunger]}, route {child.NativeRoute}, crib {child.Crib}, ; " +
            string.Join("; ", grownUps.Select(p => $"{p.Id} {p.Position} {p.Youth} busy {p.CurrentActionRecord?.Owner != null} hidden {p[ObjectData.Hidden]} sleep {p.Motives[(int)Motive.SleepState]}")));
    }

    [Fact]
    public void FreeWillChosenBeforeALotOpensIsKept()
    {
        var game = E2EHarness.RequireGameDir(5);
        using var profile = E2EHarness.CreateIsolatedProfile(game, 5);
        using var server = E2EHarness.StartServer(profile, house: 5);
        server.HandleJson("closeLot", new { save = false });
        server.HandleJson("freeWill", new { enabled = true });
        server.HandleJson("openLot", new { house = 5 });
        Assert.True(server.World!.AutonomyForced);
    }

    [Fact]
    public void AskingCanBeCancelledOrAnswered()
    {
        var game = E2EHarness.RequireGameDir(5);
        using var profile = E2EHarness.CreateIsolatedProfile(game, 5);
        using var server = E2EHarness.StartServer(profile, house: 5, packOverlay: TrustedPack(profile));
        var host = Host(server);
        host.Tick(0);
        var world = server.World!;
        var child = YouthMember(server);
        var adult = world.WalkOrder.OfType<XPerson>().First(p => p[PersonData.FamilyNumber] > 0 && !PersonAgeCategory.IsChild(p));
        AgeYouth(server, child, 1);
        host.Tick(15);
        server.HandleJson("freeWill", new { enabled = false });
        server.HandleJson("speed", new { value = 1 });
        var dialogs = new List<string>();
        var tick = 15;
        void Until(Func<bool> done)
        {
            for (var i = 0; i < 2000 && !done(); i++)
            {
                Satisfy(adult);
                Satisfy(child);
                child.Motives[(int)Motive.Hunger] = -40;
                server.BatchRun(1);
                Answer(server, world, dialogs);
                if (++tick % 15 == 0) host.Tick(tick);
            }
            Assert.True(done(), $"Tick {tick}, play {child.Play?.Kind} {child.Play?.Frame}");
        }
        Until(() => tick > 60 && ToddlerPlay.Available(child));
        Assert.True(ToddlerPlay.Begin(world, child, ToddlerPlayKind.Ask, "Ask for Attention", adult));
        Until(() => child.Play is { Playing: true, Frame: > 20 });
        Assert.Equal(world.ToddlerThoughts[ToddlerThought.Bottle].Id, child.RuntimeSlots[0].ReadWord(0x14));
        Assert.Equal(102, child.RuntimeSlots[0].ReadWord(0x2c));
        Until(() => child.Play == null);
        Assert.True(ToddlerPlay.Begin(world, child, ToddlerPlayKind.Cry, "Cry"));
        Until(() => child.Play is { Playing: true, Frame: > 20 });
        server.HandleJson("selectSim", new { objectID = adult.Id });
        Assert.True(server.HandleJson("interact", new { objectID = child.Id, plugin = "local.generations", entry = "tend-bottle" })
            .GetProperty("ok").GetBoolean());
        Assert.Null(child.Play);
        Assert.NotNull(child.ToddlerCarry);
        Until(() => child.ToddlerCarry == null);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void StarvedToddlersAreTakenAway(bool saved)
    {
        var game = E2EHarness.RequireGameDir(5);
        using var profile = E2EHarness.CreateIsolatedProfile(game, 5);
        using var server = E2EHarness.StartServer(profile, house: 5, packOverlay: TrustedPack(profile));
        var host = Host(server);
        host.Tick(0);
        var world = server.World!;
        var child = YouthMember(server);
        AgeYouth(server, child, 1);
        host.Tick(15);
        server.HandleJson("freeWill", new { enabled = false });
        server.HandleJson("speed", new { value = 1 });
        var guid = child.TypeRecord!.Key;
        var family = child[PersonData.FamilyNumber];
        var dialogs = new List<string>();
        var tick = 15;
        void Step()
        {
            foreach (var sim in world.WalkOrder.OfType<XPerson>().Where(p => p[PersonData.FamilyNumber] == family)) Satisfy(sim);
            if (!saved || tick % 6000 > 3000) child.Motives[(int)Motive.Hunger] = -96;
            server.BatchRun(1);
            Answer(server, world, dialogs);
            if (++tick % 15 == 0) host.Tick(tick);
        }
        var limit = saved ? 45000 : 60000;
        XPerson? worker = null;
        var visit = 0;
        while (tick < limit && world.ObjectById(child.Id) == child)
        {
            Step();
            worker ??= world.ToddlerRemoval?.Worker;
            if (worker != null) visit++;
        }
        if (saved)
        {
            Assert.Same(child, world.ObjectById(child.Id));
            Assert.Null(worker);
            return;
        }
        Assert.True(worker != null, $"{child.Youth} {tick} {world.Clock.Hour} hunger {child[Motive.Hunger]} removal {world.ToddlerRemoval}");
        Assert.NotSame(child, world.ObjectById(child.Id));
        Assert.InRange(visit, 600, 3000);
        Assert.False(world.NeighborhoodFamilies!.HasMember(family, guid));
        for (var i = 0; i < 300; i++)
        {
            server.BatchRun(1);
            Answer(server, world, dialogs);
        }
        Assert.NotSame(worker, world.ObjectById(worker.Id));
        Assert.Null(world.ToddlerRemoval);
        Assert.Empty(world.ThreadErrors);
    }
}
