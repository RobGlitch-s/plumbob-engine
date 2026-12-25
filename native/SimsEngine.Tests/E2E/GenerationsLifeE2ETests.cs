using SimsEngine.Simulation;
using SimsSimulation;
using Xunit;

namespace SimsEngine.Tests.E2E;

public sealed partial class GenerationsE2ETests
{
    private sealed class Life : IDisposable
    {
        private readonly List<string> dialogs = [];
        private readonly IsolatedProfileScope profile;
        private PluginHost host;
        private long update;
        public ServerSession Server { get; }
        public SimulationWorld World => Server.World!;
        public int FamilyNumber { get; set; }
        public List<SimulationDialogRecord> Said { get; } = [];

        public Life(IsolatedProfileScope profile, short house, string? lifespan)
        {
            this.profile = profile;
            Server = E2EHarness.StartServer(profile, house: house, packOverlay: TrustedPack(profile));
            host = Host(Server, aging: false);
            FamilyNumber = World.WalkOrder.OfType<XPerson>().Select(sim => (int)sim[PersonData.FamilyNumber]).FirstOrDefault(number => number > 0);
            Choose(lifespan);
            Step(60);
        }

        public XPerson[] Family => World.WalkOrder.OfType<XPerson>()
            .Where(sim => sim[PersonData.FamilyNumber] == FamilyNumber && !PersonAgeCategory.IsPet(sim)).ToArray();

        public void Choose(string? lifespan)
        {
            if (lifespan is not null) host.PanelAction("local.generations", "generations-settings", lifespan);
        }

        public void Step(int ticks)
        {
            for (var tick = 0; tick < ticks; tick += 5)
            {
                Server.BatchRun(5);
                foreach (var dialog in World.DialogRecords.Where(dialog => !Said.Contains(dialog))) Said.Add(dialog);
                Answer(Server, World, dialogs);
                host.Tick(update += 15);
            }
        }

        public void Settle()
        {
            for (var tick = 0; tick < 6000 && World.WalkOrder.OfType<XPerson>().Any(sim =>
                     sim.NativeOutfitTransitionActive || sim.SceneMember is not null || sim.NaturalDeathCaption is not null); tick += 50) Step(50);
        }

        public void NextDay()
        {
            var day = World[SimulationGlobal.DaysRunning];
            foreach (var sim in Family)
            {
                sim[PersonData.JobType] = 0;
                foreach (var motive in Motives) Server.HandleJson("setMotive", new { objectID = sim.Id, motive, value = 100f });
            }
            Server.HandleJson("cheat", new { code = "set_hour 23 55" });
            for (var tick = 0; tick < 1500 && World[SimulationGlobal.DaysRunning] == day; tick += 25) Step(25);
            Assert.Equal(day + 1, World[SimulationGlobal.DaysRunning]);
            Server.HandleJson("cheat", new { code = "set_hour 9" });
            Step(100);
            Settle();
        }

        public Dictionary<uint, Stored> Ages() => People(Server, profile);

        public void Reload(short house)
        {
            var before = Ages();
            Assert.Empty(World.ThreadErrors);
            Assert.True(Server.HandleJson("openLot", new { house }).GetProperty("ok").GetBoolean());
            host = Host(Server, aging: false);
            Step(60);
            Assert.Equal(before.OrderBy(entry => entry.Key), Ages().OrderBy(entry => entry.Key));
        }

        public void Dispose() => Server.Dispose();
    }

    private static uint Key(XPerson sim) => unchecked((uint)sim.TypeRecord!.Key);

    [Theory]
    [InlineData("short", 7, 28, 7)]
    [InlineData("normal", 14, 56, 14)]
    [InlineData("long", 28, 112, 28)]
    public void AFamilyLivesItsWholeLifeThroughReloadsUntilTheLastOneIsGone(string lifespan, int childDays, int adultDays, int elderDays)
    {
        var game = E2EHarness.RequireGameDir(5);
        using var profile = E2EHarness.CreateIsolatedProfile(game, 5);
        using var life = new Life(profile, 5, lifespan);
        var born = life.Family.ToDictionary(Key, PersonAgeCategory.IsChild);
        Assert.Contains(true, born.Values);
        var stages = new Dictionary<uint, List<(string Stage, int Days)>>();
        var last = life.Ages();
        for (var day = 0; day < childDays + adultDays + 20 && life.Family.Length > 0; day++)
        {
            life.NextDay();
            var ages = life.Ages();
            var changed = false;
            foreach (var (guid, now) in ages.Where(entry => born.ContainsKey(entry.Key)))
            {
                var then = last[guid];
                var stage = now.Dead ? "dead" : now.Elder ? "elder" : now.Child ? "child" : "adult";
                var before = then.Dead ? "dead" : then.Elder ? "elder" : then.Child ? "child" : "adult";
                if (!now.Dead) Assert.Equal(then.Days + 1, now.Days);
                if (stage == before) continue;
                if (!stages.TryGetValue(guid, out var known)) stages[guid] = known = [];
                known.Add((stage, now.Days));
                changed = true;
            }
            last = ages;
            if (changed && life.Family.Length > 0) life.Reload(5);
            foreach (var sim in life.Family)
            {
                Assert.Equal(last[Key(sim)].Child, PersonAgeCategory.IsChild(sim));
                Assert.Equal(last[Key(sim)].Elder, sim.Manner is not null);
            }
        }

        var told = string.Join(" | ", stages.Select(life_ => $"{last[life_.Key].Name}: " + string.Join(", ", life_.Value)));
        Assert.True(life.Family.Length == 0, told);
        Assert.Empty(life.World.ThreadErrors);
        foreach (var (guid, child) in born)
        {
            var known = stages[guid];
            Assert.Equal(child ? ["adult", "elder", "dead"] : new[] { "elder", "dead" }, known.Select(item => item.Stage));
            if (child) Assert.InRange(known[0].Days, childDays, childDays + 1);
            Assert.InRange(known[^2].Days, childDays + adultDays - elderDays, childDays + adultDays - elderDays + 1);
            Assert.InRange(known[^1].Days, childDays + adultDays, childDays + adultDays + 1);
            var name = last[guid].Name;
            Assert.Equal(child ? 1 : 0, life.Said.Count(dialog => dialog.Title == "All Grown Up" && dialog.Message.Contains(name)));
            Assert.Single(life.Said, dialog => dialog.Title == "Golden Years" && dialog.Message.Contains(name));
            Assert.Single(life.Said, dialog => dialog.Message.StartsWith($"Deepest sympathy! {name} has just died of old age", StringComparison.Ordinal));
        }
    }

    [Fact]
    public void EldersSurviveThePackBeingTurnedOffAndOnAgain()
    {
        var game = E2EHarness.RequireGameDir(5);
        using var profile = E2EHarness.CreateIsolatedProfile(game, 5);
        Dictionary<uint, Stored> before;
        using (var life = new Life(profile, 5, "normal"))
        {
            var sim = life.Family.First(person => !PersonAgeCategory.IsChild(person));
            Assert.True(life.Server.HandleJson("selectSim", new { objectID = sim.Id }).GetProperty("ok").GetBoolean());
            life.Server.HandleJson("cheat", new { code = "age -10000" });
            life.Server.HandleJson("cheat", new { code = "age 60" });
            life.Step(400);
            life.Settle();
            Assert.NotNull(sim.Manner);
            before = life.Ages();
        }
        using (var plain = E2EHarness.StartServer(profile, house: 5))
        {
            plain.BatchRun(2000);
            Assert.Empty(plain.World!.ThreadErrors);
            Assert.DoesNotContain(plain.World.WalkOrder.OfType<XPerson>(), sim => sim.Manner is not null);
            Assert.True(plain.HandleJson("save", new { canonical = true }).GetProperty("ok").GetBoolean());
        }
        using (var life = new Life(profile, 5, null))
        {
            Assert.Equal(before.OrderBy(entry => entry.Key), life.Ages().OrderBy(entry => entry.Key));
            foreach (var sim in life.Family) Assert.Equal(before[Key(sim)].Elder, sim.Manner is not null);
            life.NextDay();
            Assert.All(life.Ages(), entry => Assert.Equal(before[entry.Key].Days + 1, entry.Value.Days));
        }
    }

    [Fact]
    public void ALargeFamilyOfEveryAgeAndSkinToneOnlyAgesOnceAgingIsTurnedOn()
    {
        var game = E2EHarness.RequireGameDir(9);
        using var profile = E2EHarness.CreateIsolatedProfile(game, 9);
        int family;
        using (var server = E2EHarness.StartServer(profile, house: 0, packOverlay: TrustedPack(profile)))
        {
            object Member(string name, string code, string skin, string? age = null) => age is null ? new { name, code, skin } : new { name, code, age, skin };
            var creation = server.HandleJson("createHousehold", new
            {
                familyName = "Elderberry", moveIn = false,
                members = new[]
                {
                    Member("Edith", "fafit", "lgt", "elder"), Member("Walter", "mafit", "med", "elder"), Member("Odessa", "fafit", "drk", "elder"),
                    Member("Nora", "fafit", "med"), Member("Miles", "mafit", "drk"),
                    Member("Ivy", "fcchd", "lgt"), Member("Otis", "mcchd", "med"), Member("June", "fcchd", "drk")
                }
            });
            Assert.True(creation.GetProperty("ok").GetBoolean(), creation.ToString());
            family = creation.GetProperty("result").GetProperty("family").GetInt32();
        }
        using var life = new Life(profile, 9, null);
        var moved = life.Server.HandleJson("moveInFamily", new { family });
        Assert.True(moved.GetProperty("ok").GetBoolean(), moved.ToString());
        life.FamilyNumber = family;
        life.Step(200);
        Assert.Equal(8, life.Family.Length);
        Assert.Equal(3, life.Family.Count(sim => sim.Manner is not null));
        var before = life.Ages();
        for (var day = 0; day < 3; day++) life.NextDay();
        Assert.Equal(before.OrderBy(entry => entry.Key), life.Ages().OrderBy(entry => entry.Key));
        life.Choose("short");
        var started = life.Ages();
        for (var day = 0; day < 9; day++) life.NextDay();
        var after = life.Ages();
        Assert.All(after.Values.Where(sim => sim.Name is "Edith" or "Walter" or "Odessa"), sim => Assert.True(sim.Dead));
        Assert.All(after.Values.Where(sim => sim.Name is "Ivy" or "Otis" or "June"), sim => Assert.False(sim.Child));
        Assert.All(after.Where(entry => !entry.Value.Dead), entry => Assert.Equal(started[entry.Key].Days + 9, entry.Value.Days));
        Assert.Empty(life.World.ThreadErrors);
    }

    [Fact]
    public void ABusySimBecomesAnElderBeforeTheNextActionAndTheGameSaysSo()
    {
        var game = E2EHarness.RequireGameDir(5);
        using var profile = E2EHarness.CreateIsolatedProfile(game, 5);
        using var life = new Life(profile, 5, "normal");
        var sim = life.Family.First(person => !PersonAgeCategory.IsChild(person));
        life.Server.HandleJson("cheat", new { code = "autonomy 0" });
        life.Server.HandleJson("selectSim", new { objectID = sim.Id });
        void KeepBusy()
        {
            while (sim.ActionQueueEnd - sim.ActionQueueCurrent < 3)
            {
                var tile = sim.Position.Y >> 4 == 24 ? 26 : 24;
                var spot = new { x = 30 * 16 + 8, y = tile * 16 + 8, level = 1 };
                var go = life.Server.HandleJson("groundMenu", spot).GetProperty("result").EnumerateArray()
                    .First(item => item.GetProperty("name").GetString()!.StartsWith("Go", StringComparison.Ordinal));
                var sent = life.Server.HandleJson("groundInteract", new
                {
                    spot.x, spot.y, spot.level, interaction = go.GetProperty("interaction").GetInt32(), param0 = go.GetProperty("param0").GetInt32()
                });
                if (!sent.GetProperty("ok").GetBoolean()) return;
            }
        }
        KeepBusy();
        life.Step(100);
        life.Server.HandleJson("cheat", new { code = "age -10000" });
        life.Server.HandleJson("cheat", new { code = "age 56" });
        for (var tick = 0; tick < 1500 && !sim.NativeOutfitTransitionActive; tick += 5)
        {
            KeepBusy();
            life.Step(5);
        }
        Assert.True(sim.NativeOutfitTransitionActive);
        life.Settle();
        life.Step(20);
        Assert.NotNull(sim.Manner);
        Assert.False(sim.LifeStageWaiting);
        var notice = Assert.Single(life.Said, dialog => dialog.Title == "Golden Years");
        Assert.StartsWith("Happy birthday! Mortimer is now an elder.", notice.Message);
        Assert.Contains("a pension of §", notice.Message);
        for (var tick = 0; tick < 600 && sim.ActionQueueEnd != sim.ActionQueueCurrent; tick += 5) life.Step(5);
        Assert.Equal(sim.ActionQueueEnd, sim.ActionQueueCurrent);
    }
}
