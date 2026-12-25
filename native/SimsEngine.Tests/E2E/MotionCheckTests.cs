using SimsEngine.Simulation;
using SimsSimulation;
using Xunit;
using static SimsEngine.Tests.E2E.GenerationsE2ETests;

namespace SimsEngine.Tests.E2E;

[Collection("Neighborhoods")]
public sealed class MotionCheckTests
{
    private static readonly object Writing = new();

    private sealed class Household : IDisposable
    {
        private readonly IsolatedProfileScope profile;
        private readonly List<string> dialogs = [];
        private readonly PluginHost host;
        private long update;
        public readonly string Game = E2EHarness.RequireGameDir(5);
        public readonly ServerSession Server;
        public readonly SimulationWorld World;
        public readonly XPerson Elder, Child;

        public Household()
        {
            profile = E2EHarness.CreateIsolatedProfile(Game, 5);
            Server = E2EHarness.StartServer(profile, house: 5, packOverlay: TrustedPack(profile));
            World = Server.World!;
            var family = World.WalkOrder.OfType<XPerson>().Where(person => person[PersonData.FamilyNumber] > 0).ToArray();
            Elder = family.First(person => !PersonAgeCategory.IsChild(person));
            Child = family.First(PersonAgeCategory.IsChild);
            foreach (var sim in family) sim[PersonData.JobType] = 0;
            host = Host(Server);
            host.Tick(update);
            Server.HandleJson("selectSim", new { objectID = Elder.Id });
            foreach (var code in new[] { "autonomy 0", "age -10000", "age 60" }) Server.HandleJson("cheat", new { code });
            Step(3000, () => Elder.Manner is not null && !Elder.NativeOutfitTransitionActive);
            Assert.NotNull(Elder.Manner);
            Step(400);
            Server.HandleJson("cheat", new { code = "set_hour 13" });
            foreach (var sim in new[] { Elder, Child })
            foreach (var motive in new[] { 3, 5, 6, 7, 8, 9, 14, 15 }) sim.Motives[motive] = 80;
        }

        public void Step(int ticks = 1, Func<bool>? until = null)
        {
            for (var tick = 0; tick < ticks && until?.Invoke() != true; tick++)
            {
                Server.BatchRun(1);
                Answer(Server, World, dialogs);
                host.Tick(++update);
            }
        }

        public void Sit()
        {
            foreach (var seat in World.WalkOrder.Where(item => item is not XPerson && item.Position.Height == Elder.Position.Height)
                         .OrderBy(item => Math.Abs(item.Position.X - Elder.Position.X) + Math.Abs(item.Position.Y - Elder.Position.Y)).ToArray())
            {
                var menu = Server.HandleJson("menu", new { objectID = seat.Id });
                if (!menu.GetProperty("ok").GetBoolean()) continue;
                foreach (var item in menu.GetProperty("result").EnumerateArray())
                    if (item.GetProperty("name").GetString() == "Sit")
                    {
                        Server.HandleJson("interact", new { objectID = seat.Id, interaction = item.GetProperty("interaction").GetInt32(), param0 = item.GetProperty("param0").GetInt32() });
                        return;
                    }
            }
            Assert.Fail("No free seat in the house");
        }

        public void Dispose()
        {
            Server.Dispose();
            profile.Dispose();
        }
    }

    [Theory]
    [InlineData("tale")]
    [InlineData("tale", "tale")]
    [InlineData("dance")]
    [InlineData("dance", "duet")]
    [InlineData("sit", "f-day")]
    [InlineData("f-height")]
    [InlineData("f-collar")]
    [InlineData("f-allowance")]
    public void InteractionsMoveCleanlyInAHousehold(params string[] entries)
    {
        using var home = new Household();
        var watch = new MotionWatch(home.Game, home.World);
        for (var entry = 0; entry < entries.Length; entry++)
        {
            if (entries[entry] == "sit")
            {
                home.Sit();
                for (var tick = 0; tick < 1500; tick++)
                {
                    home.Step();
                    home.Elder[Motive.Energy] = -60f;
                    watch.See(tick, [home.Elder]);
                }
                continue;
            }
            var response = home.Server.HandleJson("interact", new { objectID = home.Child.Id, plugin = "local.generations", entry = entries[entry] });
            Assert.True(response.GetProperty("ok").GetBoolean(), response.ToString());
            for (var tick = 0; tick < 800; tick++)
            {
                home.Step();
                if (entry == entries.Length - 1) watch.See(tick, [home.Elder, home.Child]);
            }
        }
        Check(watch, string.Join(" then ", entries));
    }

    private static bool Holds(XPerson sim, string money = "") =>
        sim.TransientExtraParts.Concat(sim.SavedCharacter?.ExtraParts ?? []).Any(part => part.Item1.StartsWith("accessory-money-" + money));

    [Theory]
    [InlineData("handed over")]
    [InlineData("cancelled")]
    [InlineData("elder stopped")]
    [InlineData("child stopped")]
    public void AllowancePassesFromHandToHandAndIsPutAway(string ending)
    {
        using var home = new Household();
        var watch = new MotionWatch(home.Game, home.World);
        Assert.True(home.Server.HandleJson("interact", new { objectID = home.Child.Id, plugin = "local.generations", entry = "f-allowance" }).GetProperty("ok").GetBoolean());
        var gap = float.MaxValue;
        var holder = ending == "child stopped" ? home.Child : home.Elder;
        for (var tick = 0; tick < 1200 && !Holds(holder); tick++) home.Step();
        Assert.True(Holds(holder));
        if (ending == "cancelled")
        {
            var token = home.Server.State().GetProperty("sims").EnumerateArray().First(sim => sim.GetProperty("id").GetInt32() == home.Elder.Id)
                .GetProperty("actions")[0].GetProperty("token").GetString();
            Assert.True(home.Server.HandleJson("cancelAction", new { objectID = home.Elder.Id, token }).GetProperty("ok").GetBoolean());
        }
        else if (ending != "handed over")
        {
            home.World.StopCurrentAnimation(holder);
            Assert.False(Holds(holder));
        }
        for (var tick = 0; tick < 1200; tick++)
        {
            var before = Holds(home.Child);
            home.Step();
            if (ending != "handed over") continue;
            watch.See(tick, [home.Elder, home.Child]);
            if (!before && Holds(home.Child)) gap = watch.Between(home.Elder, "R_HAND", home.Child, "R_HAND");
        }
        if (ending == "handed over") Assert.True(gap < 1f, $"The note crosses {gap:0.00} between the hands");
        Assert.False(Holds(home.Elder) || Holds(home.Child));
    }

    [Fact]
    public void EveryRecipeStartsAndEndsWithoutASnap()
    {
        using var home = new Household();
        var catalog = AvatarAnimations.GetCatalog(home.Game, home.World.ObjectRegistry!);
        var wanted = Environment.GetEnvironmentVariable("PLUMBOB_MOTION");
        var watch = new MotionWatch(home.Game, home.World);
        var tick = 0;
        watch.See(tick, [home.Elder]);
        watch.See(tick, [home.Child]);
        foreach (var name in watch.Recipes.Keys.Where(name => wanted is not { Length: > 0 } || name.Contains(wanted, StringComparison.OrdinalIgnoreCase)))
        {
            var sim = name.StartsWith("c2", StringComparison.OrdinalIgnoreCase) ? home.Child : home.Elder;
            var host = PerformanceScenes.Host(name);
            var seated = host.Contains("-sit-") || host.Contains("stand-front");
            var before = host.EndsWith("comfy") ? "a2o-sit-relaxed-loop1" : host.Contains("stand-front") ? "a2o-idle-sit-3" : seated ? host : null;
            var after = host.Contains("stand-front") ? null : before;
            foreach (var clip in new[] { before, host, after, before, name, after })
            {
                if (clip is null) home.World.StopCurrentAnimation(sim);
                else home.World.BeginPrimaryAnimation(sim, new AvatarAnimationPlayback(catalog[clip], false, false, sim.AnimatorMilliseconds));
                var ticks = clip == name || clip == host && clip != before ? (int)(catalog[clip].DurationMilliseconds / 42) + 2 : 24;
                for (var i = 0; i < ticks; i++)
                {
                    home.World.TickAvatarAnimations(sim);
                    watch.See(++tick, [sim]);
                }
            }
        }
        Check(watch, wanted is { Length: > 0 } ? $"recipes matching {wanted}" : "every recipe");
    }

    private static void Check(MotionWatch watch, string title)
    {
        var report = watch.Report(title);
        if (Environment.GetEnvironmentVariable("PLUMBOB_REPORT_DIR") is { Length: > 0 } folder && Directory.Exists(folder))
            lock (Writing) File.AppendAllText(Path.Combine(folder, "motion.txt"), report + "\n");
        Assert.Contains(watch.Findings, finding => finding.Ours);
        Assert.False(watch.Findings.Any(finding => finding.Bad), report);
    }
}
