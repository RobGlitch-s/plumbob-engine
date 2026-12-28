using System.Numerics;
using SimsEngine.Simulation;
using SimsSimulation;
using Xunit;

namespace SimsEngine.Tests.E2E;

public sealed partial class GenerationsE2ETests
{
    [Theory]
    [InlineData(false, 0, 71, true)]
    [InlineData(true, 6, 21, true)]
    [InlineData(false, 5, 70, false)]
    [InlineData(true, 6, 20, false)]
    [InlineData(true, 7, 45, true, true)]
    [InlineData(true, 4, 69, false, true)]
    public void GenerationsYouthHuggleRespondsToMoodAndFriendship(bool walks, int lifetime, int mood, bool accepts, bool leadsWalking = false)
    {
        var game = E2EHarness.RequireGameDir(9);
        using var profile = E2EHarness.CreateIsolatedProfile(game, 9);
        using var server = E2EHarness.StartServer(profile, house: 0, packOverlay: TrustedPack(profile));
        CreateYoungFamily(server, 9);
        var host = Host(server);
        host.Tick(0);
        var world = server.World!;
        var partner = YouthMember(server);
        var actor = world.WalkOrder.OfType<XPerson>().First(p => p[PersonData.FamilyNumber] > 0 &&
            PersonAgeCategory.IsChild(p) && p != partner);
        server.HandleJson("freeWill", new { enabled = false });
        AgeYouth(server, actor, 1);
        AgeYouth(server, partner, 1);
        host.Tick(15);
        var geometry = AvatarSceneGeometry.For(game, world.ObjectRegistry!);
        var camera = new LotCamera(0, 128, 128);
        var dialogs = new List<string>();
        var tick = 0;
        void Step()
        {
            partner[Motive.Mood] = mood;
            server.BatchRun(1);
            Answer(server, world, dialogs);
            if (++tick % 15 == 0) host.Tick(tick);
            if (partner.Crawl != null) partner.Crawl.Learned = walks;
            if (actor.Crawl != null) actor.Crawl.Learned = leadsWalking;
        }
        void Until(Func<bool> done)
        {
            for (int i = 0; i < 1200 && !done(); i++) Step();
            Assert.True(done(), $"Tick {tick}, frame {actor.Huggle?.Frame}, positions {actor.Position}, {partner.Position}");
        }
        void Select(XPerson sim) => server.HandleJson("selectSim", new { objectID = sim.Id });
        bool Offered() => server.HandleJson("menu", new { objectID = partner.Id }).GetProperty("result").EnumerateArray()
            .Any(a => a.TryGetProperty("entry", out var entry) && entry.GetString() == "huggle");
        void Choose()
        {
            Select(actor);
            Assert.True(Offered());
            var response = server.HandleJson("interact", new { objectID = partner.Id, plugin = "local.generations", entry = "huggle" });
            Assert.True(response.GetProperty("ok").GetBoolean(), response.ToString());
            Assert.NotNull(actor.Huggle);
            Assert.Same(actor.Huggle, partner.Huggle);
            Assert.False(Offered());
        }
        void Cancel(XPerson sim)
        {
            Select(sim);
            var response = server.HandleJson("cancelAction", new { objectID = sim.Id, token = sim.Huggle!.Token });
            Assert.True(response.GetProperty("ok").GetBoolean(), response.ToString());
            Until(() => actor.Huggle == null);
            Assert.Null(partner.Huggle);
        }
        void SetLink(XPerson from, XPerson to, int daily, int lasting)
        {
            var n = world.Neighbors[from[PersonData.NeighborId]];
            short id = to[PersonData.NeighborId];
            if (n.Relationships.Count(id) < 3) n.Relationships.Resize(id, 3);
            n.Relationships.Set(id, 0, daily);
            n.Relationships.Set(id, 2, lasting);
        }
        int Daily(XPerson from, XPerson to) =>
            world.Neighbors[from[PersonData.NeighborId]].Relationships.Get(to[PersonData.NeighborId], 0);
        Until(() => tick >= 40 && actor.NativeRoute == null && partner.NativeRoute == null &&
            actor.ActionQueueCurrent == actor.ActionQueueEnd && partner.ActionQueueCurrent == partner.ActionQueueEnd);
        world.SetObjectPosition(actor, new(432, 632, 1));
        world.SetObjectPosition(partner, new(432, 584, 1));
        Select(actor);
        SetLink(actor, partner, -21, -1);
        Assert.False(Offered());
        SetLink(actor, partner, -20, -1);
        Choose();
        Cancel(actor);
        Assert.Null(actor.NativeRoute);
        SetLink(actor, partner, -21, 0);
        SetLink(partner, actor, 0, lifetime);
        Choose();
        Until(() => actor.Huggle?.Frame == 29);
        Assert.False(ToddlerCarry.UsePotty(world, partner, "Use Potty"));
        Cancel(partner);
        Assert.Equal(-21, Daily(actor, partner));
        Assert.Equal(0, Daily(partner, actor));
        var voices = new List<(short Speaker, int Frame, string Cue)>();
        world.AnimationSound += (id, sound) =>
        {
            if (actor.Huggle is { } pair && (id == actor.Id || id == partner.Id))
                voices.Add((id, pair.Frame, sound.Cue));
        };
        Choose();
        Until(() => actor.Huggle?.Frame == 33);
        var hug = actor.Huggle!;
        Assert.Equal(!accepts, hug.Declined);
        var contact = accepts ? 76 : 40;
        Until(() => hug.Frame == contact - 1);
        actor[Motive.Fun] = partner[Motive.Fun] = 0;
        Assert.Equal(-21, Daily(actor, partner));
        Step();
        if (accepts)
        {
            Assert.True(actor[Motive.Fun] > 10 && partner[Motive.Fun] > 10);
            Assert.Equal(-15, Daily(actor, partner));
            Assert.Equal(6, Daily(partner, actor));
        }
        else
        {
            Assert.True(actor[Motive.Fun] < 2 && partner[Motive.Fun] < 2);
            Assert.Equal(-24, Daily(actor, partner));
            Assert.Equal(-2, Daily(partner, actor));
        }
        var watch = new Footing(geometry);
        var floor = new List<string>();
        var knees = new List<string>();
        geometry.Posed = (sim, _, bones, _) =>
        {
            if (sim.Huggle == null || sim.Crawl is not { Learned: false }) return;
            foreach (var side in new[] { "L", "R" })
            {
                var ahead = bones.First(b => b.Name == side + "_LEG1").WorldTranslation.Z - bones.First(b => b.Name == side + "_LEG").WorldTranslation.Z;
                if (ahead < -.2f) knees.Add($"{side} {sim.Huggle.Frame} {ahead:0.00}");
            }
        };
        Until(() => actor.Huggle == null);
        SetLink(actor, partner, 0, 0);
        SetLink(partner, actor, 0, lifetime);
        Choose();
        hug = actor.Huggle!;
        while (actor.Huggle != null && tick < 5000)
        {
            watch.See(tick, actor, partner);
            var lead = geometry.Build(actor, 1, 0, (_, _) => 0, camera, subTickAlpha: .5f, updates: tick, worldSpace: true);
            var other = geometry.Build(partner, 1, 0, (_, _) => 0, camera, subTickAlpha: .5f, updates: tick, worldSpace: true);
            foreach (var parts in new[] { lead, other })
            {
                var sole = parts.SelectMany(p => p.Vertices).Min(v => v.Y);
                if (Math.Abs(sole) > .028f) floor.Add($"{(parts == lead ? "lead" : "partner")} {hug.Frame} {sole:0.000}");
            }
            var heads = Vector3.Distance(geometry.HeadPosition(actor)!.Value, geometry.HeadPosition(partner)!.Value);
            if (accepts && hug.Frame is >= 78 and <= 98) Assert.InRange(heads, .175f, .26f);
            if (!accepts && hug.Frame > 0) Assert.True(heads > .32f);
            Step();
        }
        for (var i = 0; i < 20; i++) { Step(); watch.See(tick, actor, partner); }
        geometry.Posed = null;
        var slides = watch.Slides() + watch.Jumps();
        Assert.True(floor.Count == 0, string.Join("; ", floor));
        Assert.True(slides.Length == 0, slides);
        Assert.True(knees.Count == 0, string.Join("; ", knees));
        Assert.Null(actor.Huggle);
        Assert.Null(partner.Huggle);
        Assert.Equal(accepts ? 164 : 88, hug.Frame);
        Assert.Contains((actor.Id, 24, "vox_hug_tent"), voices);
        Assert.Contains((partner.Id, 40, accepts ? "vox_char_actor_uhuh" : "vox_huggee_refuse"), voices);
        Assert.Equal(accepts, voices.Contains((partner.Id, 84, "vox_laugh_giggle")));
    }
}
