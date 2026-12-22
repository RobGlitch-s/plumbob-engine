using System.Text.Json;
using SimsEngine.Simulation;
using Xunit;

namespace SimsEngine.Tests.E2E;

[Collection("Neighborhoods")]
[Trait("Suite", "E2E")]
public sealed class MarriageTests
{
    [InstalledTheory]
    [InlineData(0, 0)]
    [InlineData(1, 1)]
    [InlineData(0, 1)]
    public void MarriageProposalJoinsHouseholds(int hostGender, int guestGender)
    {
        var gameDir = E2EHarness.RequireGameDir(5);
        using var profile = E2EHarness.CreateIsolatedProfile(gameDir, 5);
        using var server = E2EHarness.StartServer(profile, house: 5);
        var world = server.World!;
        var adults = world.WalkOrder.OfType<XPerson>().Where(p => p[PersonData.FamilyNumber] > 0 && !PersonAgeCategory.IsChild(p)).ToArray();
        var actor = adults.First(p => p[PersonData.Gender] == hostGender);
        var key = world.NeighborhoodFamilies!.MemberGuids(1).First(guid =>
            world.Neighbors.Values.Any(n => n.TypeRecordKey == guid && n.PersonData[(int)PersonData.Gender] == guestGender));
        var visitor = VisitingNeighbor(world, actor, key);
        Assert.Equal(guestGender, visitor[PersonData.Gender]);
        server.HandleJson("selectSim", new { objectID = actor.Id });
        foreach (var sim in new[] { actor, visitor })
        {
            sim[PersonData.JobType] = 0;
            foreach (var motive in new[] { 3, 5, 6, 7, 8, 9, 14, 15 }) sim.Motives[motive] = 90;
        }
        JsonElement[] Menu() =>
            server.HandleJson("menu", new { objectID = visitor.Id }).GetProperty("result").EnumerateArray().ToArray();
        const string marriage = "Proposition.../Marriage";
        Assert.DoesNotContain(Menu(), item => item.GetProperty("name").GetString() == marriage);
        foreach (var (from, to) in new[] { (actor, visitor), (visitor, actor) })
        {
            InLove(world, from, to);
            from.Relationships.Set(to.Id, 3, 1);
            world.Neighbors[from[PersonData.NeighborId]].Relationships.Set(to[PersonData.NeighborId], 3, 1);
        }
        var age = visitor[PersonData.PersonAge];
        visitor[PersonData.PersonAge] = 15;
        Assert.DoesNotContain(Menu(), item => item.GetProperty("name").GetString() == marriage);
        visitor[PersonData.PersonAge] = age;
        var menu = Menu();
        var proposal = Assert.Single(menu, item => item.GetProperty("name").GetString() == marriage);
        if (hostGender == guestGender)
            Assert.Contains(menu, item => item.GetProperty("name").GetString() == "Proposition.../Move In");
        var result = server.HandleJson("interact", new
        {
            objectID = visitor.Id,
            interaction = proposal.GetProperty("interaction").GetByte(),
            param0 = proposal.GetProperty("param0").GetInt16(),
            global = proposal.GetProperty("global").GetBoolean()
        });
        Assert.True(result.GetProperty("ok").GetBoolean(), result.ToString());
        var dialogs = new List<string>();
        var home = actor[PersonData.FamilyNumber];
        for (var tick = 0; tick < 3000 && visitor[PersonData.FamilyNumber] != home; tick++)
        {
            server.BatchRun(1);
            Answer(server, world, dialogs);
        }
        Assert.True(visitor[PersonData.FamilyNumber] == home, string.Join(", ", dialogs));
        Assert.DoesNotContain(Menu(), item => item.GetProperty("name").GetString() == marriage);
        Assert.True(server.HandleJson("save", new { canonical = true }).GetProperty("ok").GetBoolean());
        using var loaded = E2EHarness.StartServer(profile, house: 5);
        var saved = loaded.World!;
        foreach (var (from, to) in new[] { (actor, visitor), (visitor, actor) })
        {
            var sim = saved.Neighbors[from[PersonData.NeighborId]];
            Assert.True(saved.NeighborhoodFamilies!.HasMember(home, sim.TypeRecordKey));
            Assert.Equal(1, sim.Relationships.Get(to[PersonData.NeighborId], 3));
        }
    }

    [InstalledFact]
    public void MarriageProposalSocialsUseTheSameAcceptanceThresholds()
    {
        var gameDir = E2EHarness.RequireGameDir(5);
        using var profile = E2EHarness.CreateIsolatedProfile(gameDir, 5);
        using var server = E2EHarness.StartServer(profile, house: 5);
        var world = server.World!;
        foreach (var guid in new[] { 0x3317A9CFu, 0xFD4FB8E4u })
        {
            var scope = world.ObjectFactory!(unchecked((int)guid))!.TypeRecord!.BehaviorScope!;
            foreach (var (tree, index, next) in new[] { (4124, 43, 3), (4126, 67, 23), (4172, 47, 3), (4228, 34, 9) })
            {
                var branch = scope.Find((short)tree)!.Instructions[index];
                Assert.Equal(next, branch.TrueTarget);
                Assert.Equal(next, branch.FalseTarget);
            }
            var baby = scope.Find(4262)!.Instructions[0];
            Assert.NotEqual(baby.TrueTarget, baby.FalseTarget);
        }
    }

    private static XPerson VisitingNeighbor(SimulationWorld world, XPerson host, int key)
    {
        var visitor = Assert.IsType<XPerson>(world.ObjectFactory!(key));
        world.Add(visitor);
        world.InitializeCreatedPerson(visitor);
        world.InitializeCreatedObject(visitor);
        world.InitializeCreatedPerson(visitor);
        world.RefreshNeighborInteractionManager();
        visitor[PersonData.GreetStatus] = 1;
        visitor[PersonData.PersonType] = 1;
        foreach (int motive in new[] { 5, 6, 7, 8, 9, 14, 15 }) visitor.Motives[motive] = 80;
        var choices = from x in Enumerable.Range(-2, 5)
                      from y in Enumerable.Range(-2, 5)
                      select new ObjectPosition((short)(host.Position.X + 16 * x), (short)(host.Position.Y + 16 * y), host.Position.Height);
        world.PlaceCreatedObject(visitor, choices.First(point => world.CanPlaceCreatedObject(visitor, point)));
        return visitor;
    }

    private static void InLove(SimulationWorld world, XPerson from, XPerson to)
    {
        var tables = new List<(RelationshipTable Table, short Key)> { (from.Relationships, to.Id) };
        var neighbor = to[PersonData.NeighborId];
        if (world.Neighbors.TryGetValue(from[PersonData.NeighborId], out var state)) tables.Add((state.Relationships, neighbor));
        foreach (var (table, key) in tables)
        {
            table.Resize(key, Math.Max(table.Count(key), 4));
            table.Set(key, 0, 100);
            table.Set(key, 1, 1);
            table.Set(key, 2, 100);
        }
    }

    private static void Answer(ServerSession server, SimulationWorld world, List<string> dialogs)
    {
        for (var guard = 0; guard < 16; guard++)
        {
            var blocking = world.DialogRecords.FirstOrDefault(dialog => dialog.Visible && dialog.Blocking && dialog.State < 2);
            if (blocking is null) return;
            dialogs.Add(blocking.Message.Length > 40 ? blocking.Message[..40] : blocking.Message);
            server.HandleJson("dialogResponse", new { token = blocking.Token, code = (byte)0, text = "Alexander" });
        }
    }
}
