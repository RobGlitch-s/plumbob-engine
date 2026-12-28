using SimsEngine.Simulation;
using Xunit;

namespace SimsEngine.Tests.E2E;

public sealed partial class GenerationsE2ETests
{
    [Fact]
    public void GenerationsYouthBoundariesAndAffection()
    {
        var game = E2EHarness.RequireGameDir(5);
        using var profile = E2EHarness.CreateIsolatedProfile(game, 5);
        using var server = E2EHarness.StartServer(profile, house: 5, packOverlay: TrustedPack(profile));
        var host = Host(server);
        host.Tick(0);
        var world = server.World!;
        var child = YouthMember(server);
        var adult = world.WalkOrder.OfType<XPerson>().First(p => p[PersonData.FamilyNumber] > 0 && !PersonAgeCategory.IsChild(p));
        server.HandleJson("freeWill", new { enabled = false });
        var tub = world.WalkOrder.First(o => o.TypeRecord?.Name == "TubM");
        bool CanUse(XObject item) => InteractionMenus.Read(world, child, InteractionMenus.Target(world, item)).Count > 0;
        Assert.True(CanUse(tub));
        AgeYouth(server, child, 1);
        host.Tick(15);
        Assert.False(CanUse(tub));
        Assert.True(CanUse(world.WalkOrder.First(o => o.TypeRecord?.Name == "DollHouse")));
        Assert.True(CanUse(world.WalkOrder.First(o => o.TypeRecord?.Name == "Aquarium")));
        var dialogs = new List<string>();
        var tick = 15;
        void Step()
        {
            server.BatchRun(1);
            Answer(server, world, dialogs);
            if (++tick % 15 == 0) host.Tick(tick);
        }
        for (var i = 0; i < 40; ++i) Step();
        server.HandleJson("selectSim", new { objectID = adult.Id });
        string[] Menu() => server.HandleJson("menu", new { objectID = child.Id }).GetProperty("result").EnumerateArray()
            .Select(item => item.GetProperty("name").GetString()!).ToArray();
        var parent = world.Neighbors[adult[PersonData.NeighborId]];
        var toddler = world.Neighbors[child[PersonData.NeighborId]];
        void Relationship(short daily, short lifetime)
        {
            parent.Relationships.Set(toddler.Id, 0, daily);
            parent.Relationships.Set(toddler.Id, 2, lifetime);
            world.MarkRelationshipsChanged(parent, toddler);
        }
        Relationship(50, 1);
        Assert.DoesNotContain("Family Kiss", Menu());
        Assert.Contains("Play.../Tickle", Menu());
        Relationship(51, 1);
        Assert.Contains("Family Kiss", Menu());
        Relationship(-50, 0);
        var distant = Menu();
        Assert.DoesNotContain("Snuggle", distant);
        Assert.DoesNotContain("Play.../Tickle", distant);
        Assert.DoesNotContain("Play.../Toss in Air", distant);
        Assert.Contains("Change Diaper", distant);
        Assert.Contains("Give Bottle", distant);
        Relationship(75, 75);
        void Settle(int limit = 1200)
        {
            for (var i = 0; i < limit && child.ToddlerCarry != null; i++) Step();
            Assert.Null(child.ToddlerCarry);
            Assert.Null(adult.ToddlerCarry);
        }
        foreach (var (action, adultLoss, childLoss, longAdult, longChild) in new[]
        {
            (ToddlerAction.Toss, 10, 10, 3, 2), (ToddlerAction.Snuggle, 10, 10, 3, 2),
            (ToddlerAction.Kiss, 4, 5, 0, 0), (ToddlerAction.Tickle, 5, 8, 1, 2), (ToddlerAction.Talk, 4, 4, 0, 0)
        })
        {
            var a = parent.Relationships.Get(toddler.Id, 0);
            var b = toddler.Relationships.Get(parent.Id, 0);
            var lifeA = parent.Relationships.Get(toddler.Id, 2);
            var lifeB = toddler.Relationships.Get(parent.Id, 2);
            var pair = new ToddlerCarry(adult, child);
            var started = pair.StartCare(world, action);
            for (var i = 0; i < 600 && !started; i++)
            {
                Step();
                started = (pair = new ToddlerCarry(adult, child)).StartCare(world, action);
            }
            Assert.True(started, $"{action} {child.Position} {adult.Position} {child[PersonData.Sitting]} {child.Motives[(int)Motive.SleepState]} {child.CarryAnimationPlayback?.Clip.Name} {child.AnimationPlayback?.Clip.Name}");
            for (var i = 0; i < 1200 && pair.ActionFrame == 0; i++)
            {
                child[Motive.Mood] = -95;
                foreach (var need in new[] { Motive.Hunger, Motive.Comfort, Motive.Hygiene, Motive.Fun, Motive.Social }) child[need] = -90;
                Step();
            }
            Assert.True(pair.Refusing, action.ToString());
            Settle();
            Assert.Equal(a - adultLoss, parent.Relationships.Get(toddler.Id, 0));
            Assert.Equal(b - childLoss, toddler.Relationships.Get(parent.Id, 0));
            Assert.Equal(lifeA - longAdult, parent.Relationships.Get(toddler.Id, 2));
            Assert.Equal(lifeB - longChild, toddler.Relationships.Get(parent.Id, 2));
        }
        child[PersonData.NiceLoyalPersonality] = 500;
        foreach (var (action, mood) in new[] { (ToddlerAction.Tickle, -45), (ToddlerAction.Bottle, -99) })
        {
            var pair = new ToddlerCarry(adult, child);
            Assert.True(pair.StartCare(world, action));
            for (var i = 0; i < 1200 && pair.ActionFrame == 0; i++)
            {
                child[Motive.Mood] = (short)mood;
                Step();
            }
            Assert.False(pair.Refusing);
            Settle();
        }
    }
}
