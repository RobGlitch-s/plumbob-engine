using SimsEngine.Character;
using SimsEngine.Simulation;
using SimsSimulation;
using Xunit;
using Xunit.Abstractions;

namespace SimsEngine.Tests.E2E;

[Collection("Neighborhoods")]
[Trait("Category", "E2E")]
public sealed class OldAgeFarewellE2ETests(ITestOutputHelper output)
{
    private const string Caption = "$Me has died of old age!";

    private static XPerson Dying(ServerSession server, Func<SimulationWorld, XPerson, ObjectPosition>? from = null)
    {
        server.HandleJson("freeWill", new { enabled = false });
        var world = server.World!;
        var elder = world.WalkOrder.OfType<XPerson>().First(person => person[PersonData.FamilyNumber] > 0 &&
            !PersonAgeCategory.IsPet(person) && !PersonAgeCategory.IsChild(person));
        if (from != null) world.SetObjectPosition(elder, from(world, elder));
        Assert.True(world.TryBeginNaturalDeath(elder, Caption));
        return elder;
    }

    private static bool Run(ServerSession server, int steps, Func<bool> until)
    {
        for (var step = 0; step < steps; step++)
        {
            if (until()) return true;
            server.BatchRun(3);
            foreach (var dialog in server.World!.DialogRecords.Where(d => d.Visible && d.Blocking && d.State < 2).ToArray())
                server.HandleJson("dialogResponse", new { token = dialog.Token, code = (byte)0, text = "Alexander" });
        }
        return until();
    }

    private static bool Grave(XObject item) => item.TypeRecord?.Key is 0x5a6fa529 or 0x4b15d4b0;

    [Fact]
    public void TheElderLeavesThroughTheDoorBeforeTheUrnIsSeen()
    {
        using var profile = E2EHarness.CreateIsolatedProfile(E2EHarness.RequireGameDir(5), 5);
        using var server = E2EHarness.StartServer(profile, house: 5);
        var world = server.World!;
        var old = world.WalkOrder.Where(Grave).ToHashSet();
        var elder = Dying(server);
        Assert.True(Run(server, 2000, () => elder.Farewell?.Started == true));
        var scene = elder.Farewell!;
        Assert.NotEmpty(scene.Mourners);
        Assert.False(scene.Alone);
        var mourners = scene.Mourners.Select(mourner => mourner.Sim).ToArray();
        var concealed = false;
        Assert.True(Run(server, 1500, () =>
        {
            foreach (var grave in world.WalkOrder.Where(Grave)) concealed |= scene.Conceals(grave);
            return scene.Over;
        }), $"stopped at {scene.Time}, paused {scene.Paused}");
        Assert.True(concealed);
        Assert.Null(world.ObjectById(elder.Id));
        var urn = Assert.Single(world.WalkOrder, item => Grave(item) && !old.Contains(item));
        Assert.False(scene.Conceals(urn));
        var door = scene.ToLot(0, OldAgeFarewell.DoorZ);
        Assert.Equal(((int)door.X, (int)door.Y), (urn.Position.X >> 4, urn.Position.Y >> 4));
        Assert.InRange(urn[ObjectData.Graphic], 1, 3);
        var reaper = scene.Reaper!;
        Assert.True(scene.Draws(reaper));
        Assert.True(Run(server, 1500, () => world.ObjectById(reaper.Id) != reaper));
        Assert.Equal(((int)door.X, (int)door.Y), (urn.Position.X >> 4, urn.Position.Y >> 4));
        Assert.False(world.CanPlaceObject(mourners[0], urn.Position));
        var mark = scene.ToLot(OldAgeFarewell.HalfGap, OldAgeFarewell.StartZ);
        Assert.True(world.CanPlaceObject(mourners[0], new((int)mark.X * 16 + 8, (int)mark.Y * 16 + 8, 1)));
        Assert.All(mourners, sim => Assert.Null(sim.Farewell));
        Assert.All(mourners, sim => Assert.Same(sim, world.ObjectById(sim.Id)));
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(7, 1)]
    [InlineData(19, 1)]
    [InlineData(31, 1)]
    [InlineData(47, 1)]
    [InlineData(0, 10)]
    [InlineData(7, 10)]
    [InlineData(19, 10)]
    [InlineData(31, 10)]
    public void PleadingHoldsTheFarewellUntilGrimAnswers(int delay, float moment)
    {
        using var profile = E2EHarness.CreateIsolatedProfile(E2EHarness.RequireGameDir(5), 5);
        using var server = E2EHarness.StartServer(profile, house: 5);
        var world = server.World!;
        for (var i = 0; i < delay; i++) server.BatchRun(1);
        var elder = Dying(server);
        Assert.True(Run(server, 2000, () => elder.Farewell is { Started: true } begun && begun.Time > moment));
        var scene = elder.Farewell!;
        var reaper = scene.Reaper!;
        var family = scene.Mourners.Select(mourner => mourner.Sim).First(sim => !PersonAgeCategory.IsChild(sim));
        var choices = InteractionMenus.Read(world, family, InteractionMenus.Target(world, reaper)).ToArray();
        Assert.NotEmpty(choices);
        Assert.True(world.EnqueueInteractionAction(family, choices.First(choice => choice.ActionText == "Plea")));
        var paused = false;
        var returned = false;
        Assert.True(Run(server, 4000, () =>
        {
            paused |= scene.Paused;
            returned |= paused && scene.MournerFor(family) is { Settled: true };
            if (scene.Reprieved && delay == 19) world.TryBeginNaturalDeath(elder, Caption);
            return scene.Over || elder.Farewell == null;
        }), $"stopped at {scene.Time}, paused {scene.Paused}, reprieved {scene.Reprieved}");
        output.WriteLine($"reprieved {scene.Reprieved}, time {scene.Time}");
        Assert.True(paused);
        if (scene.Reprieved)
        {
            Assert.Same(elder, world.ObjectById(elder.Id));
            Assert.Null(family.Farewell);
            if (moment < 7) Assert.InRange(scene.Time, 7f, 8f);
            else Assert.InRange(scene.Time, 19f, 20f);
            if (delay == 19) return;
            Assert.Null(elder.NaturalDeathCaption);
            Assert.True(elder[Motive.Hunger] > -100);
        }
        else
        {
            Assert.Null(world.ObjectById(elder.Id));
            Assert.True(returned);
        }
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void TheUrnStaysInTheRoomWhereTheElderDied(int which)
    {
        using var profile = E2EHarness.CreateIsolatedProfile(E2EHarness.RequireGameDir(5), 5);
        using var server = E2EHarness.StartServer(profile, house: 5);
        var world = server.World!;
        var old = world.WalkOrder.Where(Grave).ToHashSet();
        short room = 0;
        var elder = Dying(server, (lot, sim) =>
        {
            var rooms = Enumerable.Range(2, 60 * 60).Select(i => (X: i % 60 + 2, Y: i / 60 + 2))
                .Where(tile => lot.RoomAtTile(tile.X, tile.Y, 1) > 0 && !lot.RoomIsOutside(lot.RoomAtTile(tile.X, tile.Y, 1)))
                .Select(tile => new ObjectPosition(tile.X * 16 + 8, tile.Y * 16 + 8, 1))
                .Where(at => lot.CanPlaceObject(sim, at)).GroupBy(at => lot.RoomAtTile(at.X >> 4, at.Y >> 4, 1)).ToArray();
            var chosen = rooms[which % rooms.Length];
            room = chosen.Key;
            return chosen.ElementAt(chosen.Count() / 2);
        });
        OldAgeFarewell? scene = null;
        XObject? grave = null;
        Assert.True(Run(server, 4000, () =>
        {
            scene ??= elder.Farewell;
            grave ??= world.WalkOrder.FirstOrDefault(item => Grave(item) && !old.Contains(item));
            return scene is { Over: true } && grave != null;
        }), $"stopped at {scene?.Time}");
        Assert.Equal(room, world.RoomAtTile(grave!.Position.X >> 4, grave.Position.Y >> 4, 1));
        Assert.Equal(0, grave[ObjectData.Graphic]);
    }

    [Theory]
    [InlineData(1f)]
    [InlineData(12f)]
    public void ReloadingDuringTheFarewellStillEndsInAnUrn(float moment)
    {
        using var profile = E2EHarness.CreateIsolatedProfile(E2EHarness.RequireGameDir(5), 5);
        short id;
        int graves;
        using (var server = E2EHarness.StartServer(profile, house: 5))
        {
            var elder = Dying(server);
            id = elder.Id;
            graves = server.World!.WalkOrder.Count(Grave);
            Assert.True(Run(server, 2500, () => elder.Farewell is { Started: true } scene && scene.Time > moment));
            Assert.True(server.HandleJson("save", new { slot = "farewell", lot = true }).GetProperty("ok").GetBoolean());
        }
        using var reloaded = E2EHarness.StartServer(profile, house: 5);
        Assert.True(reloaded.HandleJson("load", new { slot = "farewell" }).GetProperty("ok").GetBoolean());
        Assert.True(reloaded.HandleJson("speed", new { value = 1 }).GetProperty("ok").GetBoolean());
        reloaded.HandleJson("freeWill", new { enabled = false });
        var world = reloaded.World!;
        if (world.ObjectById(id) is XPerson dying) Assert.True(world.TryBeginNaturalDeath(dying, Caption, 40));
        Assert.True(Run(reloaded, 4000, () => world.ObjectById(id) is null && world.WalkOrder.Count(Grave) == graves + 1 &&
            !world.WalkOrder.OfType<XPerson>().Any(sim => unchecked((uint)(sim.TypeRecord?.Key ?? 0)) == OldAgeFarewell.ReaperGuid)));
        Assert.All(world.WalkOrder.OfType<XPerson>(), sim => Assert.Null(sim.Farewell));
    }

    [Theory]
    [InlineData("generations")]
    [InlineData("smart-free-will")]
    public void TheFamilyVisitsTheGraveForUpToThreeDays(string pack)
    {
        var later = new[] { 0, 7, 90 }.Sum(delay => LaterGraveVisits(pack, delay));
        Assert.InRange(later, 1, 90);
    }

    private int LaterGraveVisits(string pack, int delay)
    {
        using var profile = E2EHarness.CreateIsolatedProfile(E2EHarness.RequireGameDir(5), 5);
        using var server = E2EHarness.StartServer(profile, house: 5, packOverlay: GenerationsE2ETests.TrustedPack(profile, pack));
        var world = server.World!;
        var old = world.WalkOrder.Where(Grave).ToHashSet();
        var elder = Dying(server);
        var family = elder[PersonData.FamilyNumber];
        Assert.True(Run(server, 4000, () => world.ObjectById(elder.Id) is null && elder.Farewell is not { Over: false }));
        var urn = Assert.Single(world.WalkOrder, item => Grave(item) && !old.Contains(item));
        Assert.Equal(elder[PersonData.NeighborId], urn.Attributes[1]);
        server.HandleJson("freeWill", new { enabled = true });
        server.BatchRun(delay + 1);
        var crying = new HashSet<short>();
        var visits = new Dictionary<int, int>();
        Assert.True(Run(server, 50000, () =>
        {
            foreach (var sim in world.WalkOrder.OfType<XPerson>().Where(sim => sim[PersonData.FamilyNumber] == family))
            {
                var cries = sim.CurrentActionRecord?.Owner?.Id == urn.Id &&
                    sim.AnimationPlayback?.Clip.Name.EndsWith("lonely2", StringComparison.Ordinal) == true;
                if (!cries) crying.Remove(sim.Id);
                else if (crying.Add(sim.Id)) visits[urn.Attributes[4] / 24] = visits.GetValueOrDefault(urn.Attributes[4] / 24) + 1;
            }
            return urn.Attributes[4] >= 78;
        }));
        output.WriteLine($"{pack} after {delay}: " + string.Join(", ", visits.Select(day => $"day {day.Key + 1} {day.Value}")));
        Assert.True(visits[0] >= 3);
        Assert.DoesNotContain(3, visits.Keys);
        return visits.GetValueOrDefault(1) + visits.GetValueOrDefault(2);
    }
}
