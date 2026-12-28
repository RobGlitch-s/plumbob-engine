using System.Numerics;
using SimsEngine.Simulation;
using SimsSimulation;
using Xunit;

namespace SimsEngine.Tests.E2E;

public sealed partial class GenerationsE2ETests
{
    [Fact]
    public void GenerationsYouthPlayClothesAndCarrying()
    {
        var game = E2EHarness.RequireGameDir(5);
        using var profile = E2EHarness.CreateIsolatedProfile(game, 5);
        var pack = TrustedPack(profile);
        using var server = E2EHarness.StartServer(profile, house: 5, packOverlay: pack);
        var host = Host(server);
        host.Tick(0);
        var world = server.World!;
        var young = YouthMember(server);
        var adult = world.WalkOrder.OfType<XPerson>().First(p => p[PersonData.FamilyNumber] > 0 && !PersonAgeCategory.IsChild(p));
        AgeYouth(server, young, 1);
        host.Tick(15);
        server.HandleJson("freeWill", new { enabled = false });
        var geometry = AvatarSceneGeometry.For(game, world.ObjectRegistry!);
        var camera = new LotCamera(0, 128, 128);
        var dialogs = new List<string>();
        var tick = 0;
        List<string?> Menu(XPerson target) => server.HandleJson("menu", new { objectID = target.Id })
            .GetProperty("result").EnumerateArray().Where(a => a.TryGetProperty("entry", out _))
            .Select(a => a.GetProperty("entry").GetString()).ToList();
        void Choose(XPerson target, string entry)
        {
            Assert.Contains(entry, Menu(target));
            var action = server.HandleJson("interact", new { objectID = target.Id, plugin = "local.generations", entry });
            Assert.True(action.GetProperty("ok").GetBoolean(), action.ToString());
        }
        void Step()
        {
            tick++;
            server.BatchRun(1);
            Answer(server, world, dialogs);
            if (tick % 15 == 0) host.Tick(tick);
        }
        IReadOnlyList<AvatarSceneGeometry.Part> Parts(XPerson sim) =>
            geometry.Build(sim, 1, 0, (_, _) => 0, camera, subTickAlpha: 1, updates: tick, worldSpace: true);
        string Body() => Parts(young).MaxBy(p => p.Vertices.Length)!.TextureHash;
        while (tick < 30) Step();
        var textures = new HashSet<string> { Body() };
        for (var n = 1; n <= 3; n++)
        {
            Choose(young, "playwear-" + n);
            for (var i = 0; i < 250 && (young.PendingYouth != null || young.NativeOutfitTransitionActive); i++) Step();
            Assert.Null(young.PendingYouth);
            Assert.True(textures.Add(Body()));
            Assert.DoesNotContain("playwear-" + n, Menu(young));
        }
        Assert.Equal(4, textures.Count);
        var outfit = Body();
        Assert.Contains("tend-words", Menu(adult));
        Choose(adult, "up");
        Assert.NotNull(young.ToddlerCarry);
        var grounded = 0;
        for (var i = 0; i < 1000 && young.ToddlerCarry is not { Walking: true }; i++)
        {
            Step();
            if (young.ToddlerCarry is not { Frame: >= 13 and <= 38, Kneeling: true }) continue;
            Parts(adult);
            var sole = Parts(young).SelectMany(part => part.Vertices).Min(v => v.Y);
            Assert.InRange(sole, -.08f, .05f);
            grounded++;
        }
        Assert.True(grounded >= 20);
        Assert.True(young.ToddlerCarry is { Walking: true }, $"Carry frame {young.ToddlerCarry?.Frame}, {young.Position}, {adult.Position}, {adult.NativeRoute != null}");
        Assert.Equal(adult.Position, young.Position);
        Assert.True(Parts(young).SelectMany(p => p.Vertices).Min(v => v.Y) > .5f);
        server.HandleJson("selectSim", new { objectID = adult.Id });
        Assert.Contains("down", Menu(young));
        Assert.Contains("down", Menu(adult));
        Assert.DoesNotContain("tend-walk", Menu(young));
        Assert.DoesNotContain("tend-tickle", Menu(young));
        People(server, profile);
        using (var loaded = E2EHarness.StartServer(profile, house: 5, packOverlay: pack))
        {
            Host(loaded).Tick(0);
            var held = YouthMember(loaded);
            Assert.True(held.ToddlerCarry?.Attached);
            var reloaded = AvatarSceneGeometry.For(game, loaded.World!.ObjectRegistry!);
            Assert.Equal(outfit, reloaded.Build(held, 1, 0, (_, _) => 0, camera, worldSpace: true).MaxBy(p => p.Vertices.Length)!.TextureHash);
        }
        var start = adult.Position;
        const int x = 15 * 16 + 8, y = 18 * 16 + 8;
        var choice = server.HandleJson("groundMenu", new { x, y, level = 1 }).GetProperty("result").EnumerateArray().First();
        server.HandleJson("groundInteract", new
        {
            x, y, level = 1, interaction = choice.GetProperty("interaction").GetInt32(), param0 = choice.GetProperty("param0").GetInt32()
        });
        for (int i = 0; i < 1300; i++)
        {
            Step();
            Assert.Equal(adult.Position, young.Position);
            if (adult.Position != start && adult.NativeRoute == null && adult.CurrentActionRecord?.Owner == null) break;
        }
        Assert.NotEqual(start, adult.Position);
        Choose(young, "down");
        for (var i = 0; i < 140 && young.ToddlerCarry != null; i++) Step();
        Assert.Null(young.ToddlerCarry);
        Assert.Null(adult.ToddlerCarry);
        Assert.NotEqual(adult.Position, young.Position);
        Assert.Equal(outfit, Body());
        Assert.False(young.Crawl!.Learned);
        server.HandleJson("selectSim", new { objectID = young.Id });
        const int nextX = 12 * 16 + 8;
        var go = server.HandleJson("groundMenu", new { x = nextX, y, level = 1 }).GetProperty("result").EnumerateArray().First();
        server.HandleJson("groundInteract", new
        {
            x = nextX, y, level = 1, interaction = go.GetProperty("interaction").GetInt32(), param0 = go.GetProperty("param0").GetInt32()
        });
        for (var i = 0; i < 120 && young.NativeRoute == null; i++) Step();
        Assert.NotNull(young.NativeRoute);
        server.HandleJson("selectSim", new { objectID = adult.Id });
        Choose(young, "up");
        Assert.Equal(0, young.ToddlerCarry?.Frame);
        for (var i = 0; i < 1700 && young.ToddlerCarry is not { Walking: true }; i++) Step();
        Assert.True(young.ToddlerCarry?.Walking);
        server.HandleJson("selectSim", new { objectID = young.Id });
        Choose(adult, "down");
        for (var i = 0; i < 140 && young.ToddlerCarry != null; i++) Step();
        Assert.Null(young.ToddlerCarry);
        Assert.NotEqual(adult.Position, young.Position);
        for (var i = 0; i < 20; i++) Step();
        People(server, profile);
        using var released = E2EHarness.StartServer(profile, house: 5, packOverlay: pack);
        Host(released).Tick(0);
        Assert.Null(YouthMember(released).ToddlerCarry);
    }
}
