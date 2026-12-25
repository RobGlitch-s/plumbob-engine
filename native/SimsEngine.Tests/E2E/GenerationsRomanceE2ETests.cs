using SimsEngine.Simulation;
using Xunit;

namespace SimsEngine.Tests.E2E;

public sealed partial class GenerationsE2ETests
{
    [Theory]
    [InlineData("vows", "a2a-marryer", "a2a-marryee", false)]
    [InlineData("serenade", "a2o-serenade-kneel", "a2c-showoff-dancespazzy-reaction-good", false)]
    [InlineData("vows", "a2o-soc-kisser-handsface-reject", "a2o-soc-kissee-handsface-reject", true)]
    public void ElderRomanceUsesMatchedPerformancesAndSpeakerCues(string entry, string lead, string follow, bool reject)
    {
        var gameDir = E2EHarness.RequireGameDir(5);
        using var profile = E2EHarness.CreateIsolatedProfile(gameDir, 5);
        using var server = E2EHarness.StartServer(profile, house: 5, packOverlay: TrustedPack(profile));
        var world = server.World!;
        var (elder, step) = AgeHouseholdAdult(server);
        var adult = world.WalkOrder.OfType<XPerson>().First(sim => sim != elder && !PersonAgeCategory.IsChild(sim) &&
            sim[PersonData.FamilyNumber] == elder[PersonData.FamilyNumber]);
        var actor = entry == "vows" ? elder : adult;
        var partner = actor == elder ? adult : elder;
        foreach (var sim in new[] { actor, partner })
        {
            foreach (var motive in new[] { 3, 5, 6, 7, 8, 9, 14, 15 }) sim.Motives[motive] = 85;
            var other = sim == actor ? partner : actor;
            InLove(world, sim, other);
            var mutual = sim == actor || entry == "vows";
            sim.Relationships.Set(other.Id, 3, mutual ? 1 : 0);
            world.Neighbors[sim[PersonData.NeighborId]].Relationships.Set(other[PersonData.NeighborId], 3, mutual ? 1 : 0);
        }
        server.HandleJson("selectSim", new { objectID = actor.Id });
        var menu = server.HandleJson("menu", new { objectID = partner.Id }).GetProperty("result").EnumerateArray()
            .Where(item => item.TryGetProperty("plugin", out _)).Select(item => item.GetProperty("entry").GetString()).ToArray();
        Assert.Contains(entry, menu);
        Assert.Equal(entry == "vows", menu.Contains("vows"));
        var cues = new List<(short Owner, string Cue, int Time)>();
        world.AnimationSound += (owner, cue) =>
        {
            if (owner == actor.Id || owner == partner.Id) cues.Add((owner, cue.Cue, cue.TimeMilliseconds));
        };
        var choice = server.HandleJson("interact", new { objectID = partner.Id, plugin = "local.generations", entry });
        Assert.True(choice.GetProperty("ok").GetBoolean(), choice.ToString());
        if (reject)
        {
            partner.Motives[(int)Motive.Mood] = -100;
            partner[PersonData.NiceLoyalPersonality] = 0;
            var contacts = world.Neighbors[partner[PersonData.NeighborId]].Relationships;
            foreach (var (table, key) in new[] { (partner.Relationships, actor.Id), (contacts, actor[PersonData.NeighborId]) })
            {
                table.Set(key, 0, -100);
                table.Set(key, 1, 0);
                table.Set(key, 2, -100);
                table.Set(key, 3, 0);
            }
        }
        var played = false;
        for (var tick = 0; tick < 1600; tick++)
        {
            step();
            var first = actor.AnimationPlayback?.Clip;
            var second = partner.AnimationPlayback?.Clip;
            if (first?.Name == lead && second?.Name == follow)
            {
                if (!reject)
                {
                    Assert.Empty(first.Events);
                    Assert.Empty(second.Events);
                    Assert.Equal(first.DurationMilliseconds, second.DurationMilliseconds);
                }
                played = true;
            }
            if (played && actor.CurrentActionRecord?.Owner == null && partner.CurrentActionRecord?.Owner == null) break;
        }
        Assert.True(played);
        Assert.DoesNotContain(cues, cue => cue.Cue is "vox_facekisser_pos" or "vox_facekissee_pos");
        if (reject)
        {
            Assert.DoesNotContain(cues, cue => cue.Cue == "vox_marry_I_do");
            Assert.Contains((partner.Id, "vox_facekissee_neg", 33), cues);
        }
        else if (entry == "vows")
        {
            Assert.Contains((actor.Id, "vox_marry_I_do", 2333), cues);
            Assert.Contains((partner.Id, "vox_marry_I_do", 4700), cues);
        }
        else Assert.Contains((actor.Id, "vox_sing_serenade", 1333), cues);
    }
}
