using SimsEngine.Simulation;
using SimsSimulation;
using Xunit;

namespace SimsEngine.Tests.E2E;

public sealed partial class GenerationsE2ETests
{
    [Fact]
    public void GenerationsYouthCareChangesNeedsAndTeachesIndependence()
    {
        var game = E2EHarness.RequireGameDir(5);
        using var profile = E2EHarness.CreateIsolatedProfile(game, 5);
        var pack = TrustedPack(profile);
        using var server = E2EHarness.StartServer(profile, house: 5, packOverlay: pack);
        var host = Host(server);
        host.Tick(0);
        var world = server.World!;
        var child = YouthMember(server);
        var adult = world.WalkOrder.OfType<XPerson>().First(p => p[PersonData.FamilyNumber] > 0 && !PersonAgeCategory.IsChild(p));
        server.HandleJson("freeWill", new { enabled = false });
        var geometry = AvatarSceneGeometry.For(game, world.ObjectRegistry!);
        var camera = new LotCamera(0, 128, 128);
        var dialogs = new List<string>();
        var tick = 0;
        float Height(XPerson sim)
        {
            var points = geometry.Build(sim, 1, 0, (_, _) => 0, camera, updates: tick, worldSpace: true)
                .SelectMany(part => part.Vertices).Select(v => v.Y).ToArray();
            Assert.InRange(points.Min(), -.045f, .045f);
            return points.Max();
        }
        var original = Height(child);
        AgeYouth(server, child, 1);
        host.Tick(15);
        var standing = Height(child);
        Assert.InRange(standing / original, .52f, .64f);
        Assert.InRange(standing / Height(adult), .41f, .49f);
        void Step()
        {
            server.BatchRun(1);
            Answer(server, world, dialogs);
            if (++tick % 15 == 0) host.Tick(tick);
        }
        void Until(Func<bool> done)
        {
            for (var i = 0; i < 1600 && !done(); i++) Step();
            Assert.True(done(), $"Tick {tick}, carry {child.ToddlerCarry?.Frame}, care {child.ToddlerCarry?.ActionFrame}");
        }
        void Select(XPerson actor) => server.HandleJson("selectSim", new { objectID = actor.Id });
        string[] Menu(XPerson other) => server.HandleJson("menu", new { objectID = other.Id }).GetProperty("result").EnumerateArray()
            .Select(item => item.GetProperty("name").GetString()!).ToArray();
        void Choose(XPerson other, string entry)
        {
            var response = server.HandleJson("interact", new { objectID = other.Id, plugin = "local.generations", entry });
            Assert.True(response.GetProperty("ok").GetBoolean(), response.ToString());
        }
        void Finish()
        {
            Until(() => child.ToddlerCarry == null && tick % 15 == 0);
            Assert.Null(adult.ToddlerCarry);
            Assert.NotEqual(adult.Position, child.Position);
        }

        Until(() => tick == 45);
        Assert.True(Height(child) < standing * .6f);
        Assert.Contains("Ask.../For Food", Menu(adult));
        Assert.DoesNotContain("Talk.../Jabber", Menu(adult));
        Assert.DoesNotContain("Use Potty", Menu(child));
        child.Motives[(int)Motive.Hunger] = -30;
        Choose(adult, "tend-bottle");
        Until(() => child.ToddlerCarry?.ActionFrame == 20);
        Assert.True(child[Motive.Hunger] < 0);
        var token = server.State().GetProperty("sims").EnumerateArray().Single(s => s.GetProperty("id").GetInt32() == child.Id)
            .GetProperty("actions").EnumerateArray().Single(a => a.GetProperty("name").GetString() == "Give Bottle").GetProperty("token").GetString();
        Assert.True(server.HandleJson("cancelAction", new { objectID = child.Id, token }).GetProperty("ok").GetBoolean());
        Finish();
        Assert.True(child[Motive.Hunger] < 0);
        Choose(adult, "tend-bottle");
        Until(() => child.ToddlerCarry?.ActionFrame > 0 && child[Motive.Hunger] > 30);
        var recovery = server.State().GetProperty("sims").EnumerateArray().Single(s => s.GetProperty("id").GetInt32() == adult.Id)
            .GetProperty("actions").EnumerateArray().Single(a => a.GetProperty("name").GetString() == "Give Bottle");
        Assert.False(recovery.GetProperty("cancellable").GetBoolean());
        Assert.False(recovery.GetProperty("cancelRequested").GetBoolean());
        Finish();
        child.Motives[(int)Motive.Hygiene] = -40;
        Choose(adult, "tend-diaper");
        Finish();
        Assert.True(child[Motive.Hygiene] > 10);
        Select(adult);
        Assert.DoesNotContain("Play.../Rough House", Menu(child));
        Choose(child, "tend-rhyme");
        Finish();
        Assert.True(child.KnowsRhyme);
        Assert.Contains("Play.../Sing Nursery Rhyme", Menu(child));
        for (var i = 1; i <= 3; i++)
        {
            child.Motives[(int)Motive.Bladder] = -50;
            Assert.Contains("Teach.../Potty Training", Menu(child));
            Choose(child, "tend-potty");
            Until(() => child.ToddlerCarry?.ActionFrame == 47);
            Assert.InRange(Height(child), .53f, .76f);
            Height(adult);
            Finish();
            Assert.Equal(i, child.PottyLessons);
            Assert.True(child[Motive.Bladder] > 65);
        }
        Assert.DoesNotContain("Teach.../Potty Training", Menu(child));
        Select(child);
        Assert.Contains("Use Potty", Menu(child));
        child.Motives[(int)Motive.Bladder] = -45;
        Choose(child, "use-potty");
        Until(() => child.PottyFrame == 35);
        Assert.True(server.HandleJson("cancelAction", new { objectID = child.Id, token = child.Potty!.Token }).GetProperty("ok").GetBoolean());
        Until(() => child.PottyFrame == 0);
        Assert.True(child[Motive.Bladder] < 0);
        Choose(child, "use-potty");
        Assert.True(child.PottyFrame > 0);
        Until(() => child.PottyFrame == 0);
        Assert.True(child[Motive.Bladder] > 65);
        People(server, profile);
        using var loaded = E2EHarness.StartServer(profile, house: 5, packOverlay: pack);
        Host(loaded).Tick(0);
        var trained = YouthMember(loaded);
        Assert.True(trained.KnowsRhyme);
        Assert.Equal(3, trained.PottyLessons);
        Assert.Null(trained.ToddlerCarry);
    }
}
