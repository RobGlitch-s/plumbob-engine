using SimsEngine.Simulation;
using SimsSimulation;
using Xunit;

namespace SimsEngine.Tests.E2E;

public sealed partial class GenerationsE2ETests
{
    [Fact]
    public void GenerationsStereoUsesNativeDanceAfterReturningFromTheNeighborhood()
    {
        var game = E2EHarness.RequireGameDir(5);
        using var profile = E2EHarness.CreateIsolatedProfile(game, 5);
        using var server = E2EHarness.StartServer(profile, house: 5, packOverlay: TrustedPack(profile));
        Assert.True(server.HandleJson("closeLot", new { save = false }).GetProperty("ok").GetBoolean());
        Assert.True(server.HandleJson("openLot", new { house = 5 }).GetProperty("ok").GetBoolean());
        server.HandleJson("freeWill", new { enabled = false });
        var (elder, step) = AgeHouseholdAdult(server);
        var world = server.World!;
        var adult = world.WalkOrder.OfType<XPerson>().First(p => p != elder &&
            p[PersonData.FamilyNumber] > 0 && !PersonAgeCategory.IsChild(p));
        foreach (var sim in new[] { elder, adult })
            foreach (var motive in new[] { 3, 5, 6, 7, 8, 9, 14, 15 }) sim.Motives[motive] = 65;
        server.HandleJson("cheat", new { code = "rosebud" });
        var buy = server.HandleJson("buyObject", new { guid = 0x29cb5a51u, x = 488, y = 392, level = 1, direction = 1 });
        Assert.True(buy.GetProperty("ok").GetBoolean(), buy.ToString());
        var id = buy.GetProperty("result").GetProperty("objectID").GetInt16();
        var stereo = world.ObjectById(id)!;
        System.Text.Json.JsonElement[] Menu() => server.HandleJson("menu", new { objectID = id })
            .GetProperty("result").EnumerateArray().ToArray();
        void Choose(string name)
        {
            var choice = Assert.Single(Menu(), item => item.GetProperty("name").GetString() == name);
            Assert.False(choice.TryGetProperty("plugin", out _));
            var response = server.HandleJson("interact", new
            {
                objectID = id, interaction = choice.GetProperty("interaction").GetInt32(),
                param0 = choice.GetProperty("param0").GetInt32()
            });
            Assert.True(response.GetProperty("ok").GetBoolean(), response.ToString());
        }
        for (var i = 0; i < 60; i++) step();
        Assert.DoesNotContain(Menu(), item => item.GetProperty("name").GetString() == "Dance");
        Choose("Turn On");
        for (var i = 0; i < 1200 && (stereo.Attributes[0] != 1 || elder.CurrentActionRecord?.Owner != null); i++) step();
        var rig = AvatarAnimations.GetSharedIndex(game, world.ObjectRegistry!).ParsedFiles.SelectMany(f => f.Data.Skeletons)
            .First(s => s.Name.Equals("adult", StringComparison.OrdinalIgnoreCase));
        foreach (var sim in new[] { elder, adult })
        {
            Assert.True(server.HandleJson("selectSim", new { objectID = sim.Id }).GetProperty("ok").GetBoolean());
            Assert.DoesNotContain(Menu(), item => item.TryGetProperty("entry", out var entry) && entry.GetString() == "solo");
            Choose("Dance");
            var loop = false;
            var altered = false;
            for (var i = 0; i < 1500; i++)
            {
                step();
                if (loop && sim.CurrentActionRecord?.Owner == null) break;
                if (sim.AnimationPlayback is not { } playback ||
                    !playback.Clip.Name.StartsWith("a2o-dance-inplace-", StringComparison.Ordinal) ||
                    !playback.Clip.Name.EndsWith("loop", StringComparison.Ordinal)) continue;
                loop = true;
                var source = AvatarSceneGeometry.For(game, world.ObjectRegistry!).ResolveAnimation(playback.Clip.Name)!;
                var pose = SimsEngine.Character.Pose.Sample(rig, source.Animation, source.Curves, playback.Frame);
                var result = SocialGestures.Apply(sim, playback, source, playback.Frame, 1, rig, pose, null);
                altered |= result.Where((b, index) => (b.WorldTranslation - pose[index].WorldTranslation).Length() > .001f).Any();
            }
            Assert.True(loop);
            Assert.Equal(sim == elder, altered);
        }
        var save = server.HandleJson("save", new { canonical = true });
        Assert.True(save.GetProperty("ok").GetBoolean(), save.ToString());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void DanceLeavesAMemoryOnlyAfterBothPerform(bool lesson)
    {
        var gameDir = E2EHarness.RequireGameDir(5);
        using var profile = E2EHarness.CreateIsolatedProfile(gameDir, 5);
        using var server = E2EHarness.StartServer(profile, house: 5, packOverlay: TrustedPack(profile));
        var world = server.World!;
        var family = world.WalkOrder.OfType<XPerson>().Where(p => p[PersonData.FamilyNumber] > 0).ToArray();
        var lead = family.First(p => !PersonAgeCategory.IsChild(p));
        var other = family.First(p => p != lead && PersonAgeCategory.IsChild(p) == lesson);
        foreach (var sim in family) sim[PersonData.JobType] = 0;
        if (!lesson)
        {
            InLove(world, lead, other);
            InLove(world, other, lead);
        }
        var dialogs = new List<string>();
        var host = Host(server);
        long update = 0;
        void Step()
        {
            server.BatchRun(1);
            Answer(server, world, dialogs);
            host.Tick(++update);
        }
        host.Tick(update);
        Assert.True(server.HandleJson("selectSim", new { objectID = lead.Id }).GetProperty("ok").GetBoolean());
        server.HandleJson("cheat", new { code = "age -10000" });
        server.HandleJson("cheat", new { code = "age 60" });
        for (var tick = 0; tick < 3000 && lead.WalkingLean == 0; tick++) Step();
        server.HandleJson("cheat", new { code = "set_hour 17" });
        string[] Menu() => server.HandleJson("menu", new { objectID = other.Id }).GetProperty("result").EnumerateArray()
            .Where(item => item.TryGetProperty("plugin", out _)).Select(item => item.GetProperty("entry").GetString()!).ToArray();
        var entry = lesson ? "dance" : "couple";
        var next = lesson ? "duet" : "recall";
        if (lesson) Assert.Contains(entry, Menu());
        else Assert.DoesNotContain(entry, Menu());
        Assert.DoesNotContain(next, Menu());
        other[PersonData.CreativitySkill] = 0;
        var response = lesson
            ? server.HandleJson("interact", new { objectID = other.Id, plugin = "local.generations", entry })
            : server.HandleJson("interact", new { objectID = other.Id, interaction = 53, param0 = 0 });
        Assert.True(response.GetProperty("ok").GetBoolean());
        bool paired = false, staged = false;
        for (var tick = 0; tick < 1800; tick++)
        {
            Step();
            if (lead.AnimationPlayback is { } a && other.AnimationPlayback is { } b &&
                a.Clip.Name.StartsWith(lesson ? "a2c-joker1-tell" : "a2o-soc-slodancer-loop") &&
                b.Clip.Name.StartsWith(lesson ? "c2a-jokee1" : "a2o-soc-slodancee-loop"))
            {
                paired = true;
                staged |= a.Clip.Name.EndsWith("+dance-lesson", StringComparison.Ordinal) && b.Clip.Name.EndsWith("+dance-lesson", StringComparison.Ordinal);
            }
            if (paired && lead.CurrentActionRecord?.Owner == null) break;
        }
        Assert.True(paired);
        Assert.Equal(lesson, staged);
        Assert.Equal(lesson ? 25 : 0, other[PersonData.CreativitySkill]);
        Assert.Contains(next, Menu());
    }
}
