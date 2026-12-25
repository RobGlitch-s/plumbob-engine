using System.Numerics;
using SimsEngine.Simulation;
using SimsSimulation;
using Xunit;

namespace SimsEngine.Tests.E2E;

public sealed partial class GenerationsE2ETests
{
    [Theory]
    [InlineData("f-height", "Measure Height", 16821)]
    [InlineData("f-collar", "Fix Collar", 16822)]
    [InlineData("f-day", "Ask About Day", 16802)]
    [InlineData("f-allowance", "Give Allowance (§5)", 16823)]
    [InlineData("f-hug", "Give a Bear Hug", 0)]
    [InlineData("f-tale", "Tell a Tall Tale", 0)]
    [InlineData("f-juggle", "Teach Juggling", 0)]
    public void FamilyActionsPairElderAndChild(string entry, string queued, int icon)
    {
        var gameDir = E2EHarness.RequireGameDir(5);
        using var profile = E2EHarness.CreateIsolatedProfile(gameDir, 5);
        using var server = E2EHarness.StartServer(profile, house: 5, packOverlay: TrustedPack(profile));
        var world = server.World!;
        var family = world.WalkOrder.OfType<XPerson>().Where(p => p[PersonData.FamilyNumber] > 0).ToArray();
        var elder = family.First(p => !PersonAgeCategory.IsChild(p));
        var child = family.First(PersonAgeCategory.IsChild);
        foreach (var sim in family) sim[PersonData.JobType] = 0;
        var dialogs = new List<string>();
        var host = Host(server);
        const string pack = "local.generations";
        long update = 0;
        void Step()
        {
            server.BatchRun(1);
            Answer(server, world, dialogs);
            host.Tick(++update);
        }
        string Notes(XPerson sim) => string.Join(" ", sim.TransientExtraParts.Select(part => part.Appearance)
            .Where(part => part.StartsWith("accessory-money-")).Select(part => part["accessory-money-".Length..]));
        void Select(XPerson sim) =>
            Assert.True(server.HandleJson("selectSim", new { objectID = sim.Id }).GetProperty("ok").GetBoolean());
        string[] Menu(XObject target) =>
            server.HandleJson("menu", new { objectID = target.Id }).GetProperty("result").EnumerateArray()
                .Where(item => item.TryGetProperty("plugin", out _)).Select(item => item.GetProperty("entry").GetString()!).ToArray();
        void Choose(XObject target, string id)
        {
            Assert.Contains(id, Menu(target));
            var result = server.HandleJson("interact", new { objectID = target.Id, plugin = pack, entry = id });
            Assert.True(result.GetProperty("ok").GetBoolean(), result.ToString());
        }
        static int Bubble(XPerson sim) => sim.RuntimeSlots[0] is { } speech && speech.ReadWord(0x10) > 0
            ? speech.ReadWord(0x14) : 0;

        host.Tick(update);
        Select(elder);
        Assert.DoesNotContain("f-height", Menu(child));
        server.HandleJson("cheat", new { code = "age -10000" });
        server.HandleJson("cheat", new { code = "age 60" });
        for (var tick = 0; tick < 3000 && elder.WalkingLean == 0; tick++) Step();
        Assert.NotEqual(0f, elder.WalkingLean);
        if (entry == "f-collar")
        {
            server.HandleJson("cheat", new { code = "set_hour 7" });
            Assert.DoesNotContain("f-collar", Menu(child));
        }
        if (entry is "f-collar" or "f-allowance" or "f-day")
            server.HandleJson("cheat", new { code = "set_hour 17" });
        if (entry is "f-hug" or "f-collar") child.Motives[6] = 0;
        if (entry is "f-height") child.Motives[15] = 0;
        if (entry == "f-day")
        {
            child.Motives[14] = elder.Motives[14] = -30;
            foreach (var topic in new[] { PersonData.IExerciseHotDate, PersonData.IFoodHotDate, PersonData.IPartiesHotDate,
                PersonData.IStyleHotDate, PersonData.IHollywoodHotDate, PersonData.ITravelToys, PersonData.IViolenceAliens,
                PersonData.IPoliticsPets, PersonData.I60sSchool, PersonData.IWeather, PersonData.ISports, PersonData.IMusic,
                PersonData.IOutdoors, PersonData.ITechnologyHotDate, PersonData.IRomanceHotDate })
                child[topic] = elder[topic] = 800;
        }
        child[PersonData.CreativitySkill] = 0;
        var funds = world.FamilyBudget!.ReadFamilyBudget();
        var spot = elder.Position;
        var wallet = $"allowance-{unchecked((uint)child.TypeRecord!.Key):X8}";
        if (icon == 0) Select(child);
        Choose(icon == 0 ? elder : child, entry);
        Assert.Contains(elder.ActionQueue, item => item.ActionText == queued);
        Assert.Equal(funds, world.FamilyBudget.ReadFamilyBudget());

        var elderIcons = new HashSet<int>();
        var childIcons = new HashSet<int>();
        var paired = false;
        var reviewed = false;
        var purse = new List<string>();
        var seen = new HashSet<string>();
        for (var tick = 0; tick < 2400; tick++)
        {
            Step();
            elderIcons.Add(Bubble(elder));
            childIcons.Add(Bubble(child));
            var lead = elder.AnimationPlayback?.Clip.Name ?? "";
            var reply = child.AnimationPlayback?.Clip.Name ?? "";
            if (lead.StartsWith("a2c-") || reply.StartsWith("c2a-")) seen.Add($"{lead} / {reply}");
            var acting = entry switch
            {
                "f-tale" => lead.StartsWith("a2c-joker") && reply.StartsWith("c2a-jokee"),
                "f-juggle" => lead.Contains("juggler-") && reply.Contains("enthralled"),
                "f-day" => lead.StartsWith("a2c-listen-") && reply.StartsWith("c2a-talk-"),
                _ => lead.StartsWith("a2c-hugger-") && reply.StartsWith("c2a-huggee-")
            };
            foreach (var (sim, who) in new[] { (elder, "elder"), (child, "child") })
                if (Notes(sim) is { Length: > 0 } notes && !purse.Contains($"{who} {notes}")) purse.Add($"{who} {notes}");
            if (paired && !acting) break;
            if (!acting) continue;
            paired = true;
            if (entry == "f-allowance" && elder.AnimationPlayback is { } transfer &&
                transfer.Frame < .50f * (transfer.Clip.FrameCount - 1))
                Assert.Equal(funds, world.FamilyBudget.ReadFamilyBudget());
            if (icon is 0 or 16802 || reviewed || elder.AnimationPlayback!.Frame < elder.AnimationPlayback.Clip.FrameCount * 0.48f) continue;
            var scene = entry switch { "f-height" => "+measure-up", "f-collar" => "+neat-collar", "f-allowance" => "+pocket-money", _ => "" };
            Assert.EndsWith(scene, lead);
            Assert.EndsWith(scene, reply);
            reviewed = true;
        }

        Assert.True(paired, $"No paired response for {entry}, icons {string.Join(",", elderIcons)}, clips {string.Join(" | ", seen)}");
        if (icon > 0) Assert.Contains(icon, elderIcons);
        if (icon is not (0 or 16802)) Assert.True(reviewed);
        switch (entry)
        {
            case "f-height": Assert.True(child.Motives[15] >= 8); break;
            case "f-collar": Assert.True(child.Motives[6] >= 6); break;
            case "f-hug": Assert.True(child.Motives[6] >= 10); break;
            case "f-juggle": Assert.Equal(25, child[PersonData.CreativitySkill]); break;
            case "f-tale": Assert.Contains(16801, elderIcons); break;
            case "f-day": Assert.True(childIcons.Contains(503) || childIcons.Contains(16802)); break;
            case "f-allowance":
                Assert.Equal(["elder left-wad", "elder left-open", "elder left-open right-fistcash", "child right-fistcash"], purse);
                Assert.Equal("", Notes(elder) + Notes(child));
                Assert.Equal(funds - 5, world.FamilyBudget.ReadFamilyBudget());
                Assert.Contains(16824, childIcons);
                var save = host.Save();
                Assert.Equal("5", save[pack].Values[wallet]);
                host.Restore(save);
                for (var tick = 0; tick < 30; tick++) Step();
                Assert.DoesNotContain("f-allowance", Menu(child));
                var location = new { x = spot.X, y = spot.Y, level = spot.Height };
                var go = server.HandleJson("groundMenu", location).GetProperty("result").EnumerateArray().First();
                var move = server.HandleJson("groundInteract", new
                {
                    location.x, location.y, location.level, interaction = go.GetProperty("interaction").GetInt32(),
                    param0 = go.GetProperty("param0").GetInt32()
                });
                Assert.True(move.GetProperty("ok").GetBoolean(), move.ToString());
                for (var tick = 0; tick < 500 && elder.Position != spot; tick++) Step();
                Select(child);
                child.Motives[7] = -25;
                var fridge = world.WalkOrder.First(item => item.TypeRecord?.Key == 0x675c18af);
                Choose(fridge, "f-snack");
                Assert.Contains(child.ActionQueue, item => item.ActionText == "Buy Snack (§5)");
                seen.Clear();
                var closed = false;
                for (var tick = 0; tick < 2400; tick++)
                {
                    Step();
                    seen.Add($"{child.AnimationPlayback?.Clip.Name} on {child.CurrentActionRecord?.Owner?.Id} q{child.ActionQueueCurrent}:{child.ActionQueueEnd} pri{child.ActivePriority}");
                    if (child.AnimationPlayback?.Clip.Name == "c2o-fridge-close") closed = true;
                    else if (closed) break;
                }
                Assert.True(closed, $"Snack route {child[PersonData.RouteResult]}, elder {elder.Position} from {spot}, clips {string.Join(" | ", seen)}");
                for (var tick = 0; tick < 30; tick++) Step();
                Assert.False(host.Save()[pack].Values.ContainsKey(wallet));
                Assert.Equal(funds - 5, world.FamilyBudget.ReadFamilyBudget());
                Assert.DoesNotContain("f-snack", Menu(fridge));
                break;
        }
        Assert.All(host.Statuses, status => Assert.Equal("loaded", status.State));
    }
}
