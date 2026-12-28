using System.Numerics;
using SimsEngine.Simulation;
using SimsSimulation;
using Xunit;

namespace SimsEngine.Tests.E2E;

public sealed partial class GenerationsE2ETests
{
    private const uint HighChairGuid = 0xec5a4002, ToddlerBathGuid = 0xec5a4003;

    private sealed class Nursery : IDisposable
    {
        private readonly IsolatedProfileScope profile;
        private SimsSimulation.PluginHost host;
        private readonly List<string> dialogs = [];
        internal ServerSession Server { get; private set; }
        internal SimulationWorld World { get; private set; }
        internal XPerson Child { get; private set; }
        internal XPerson Adult { get; private set; }
        internal readonly string Game;
        internal int Tick;

        internal Nursery(bool walks, bool teen = false)
        {
            short house = teen ? (short)9 : (short)5;
            Game = E2EHarness.RequireGameDir(house);
            profile = E2EHarness.CreateIsolatedProfile(Game, house);
            Server = E2EHarness.StartServer(profile, house: teen ? (short)0 : house, packOverlay: TrustedPack(profile));
            if (teen) CreateYoungFamily(Server, house);
            host = Host(Server);
            host.Tick(0);
            World = Server.World!;
            Child = YouthMember(Server);
            Adult = World.WalkOrder.OfType<XPerson>().First(p => p[PersonData.FamilyNumber] > 0 && p != Child && PersonAgeCategory.IsChild(p) == teen);
            Server.HandleJson("freeWill", new { enabled = false });
            Adult[ObjectData.WalkStyle] = 0;
            if (teen) AgeYouth(Server, Adult, 10);
            AgeYouth(Server, Child, 1);
            host.Tick(15);
            for (var i = 0; i < 60; i++) Step();
            if (walks) Child.ToddlerLessons.Add(ToddlerAction.Walk);
            for (var i = 0; i < 60; i++) Step();
        }

        internal void Reload()
        {
            Assert.True(Server.HandleJson("save", new { canonical = true }).GetProperty("ok").GetBoolean());
            var (child, adult) = (Child.TypeRecord!.Key, Adult.TypeRecord!.Key);
            Server.Dispose();
            Server = E2EHarness.StartServer(profile, house: 5, packOverlay: TrustedPack(profile));
            host = Host(Server);
            host.Tick(0);
            World = Server.World!;
            XPerson Find(int key) => World.WalkOrder.OfType<XPerson>().First(p => p.TypeRecord!.Key == key);
            (Child, Adult) = (Find(child), Find(adult));
            Server.HandleJson("freeWill", new { enabled = false });
            host.Tick(15);
            Server.HandleJson("speed", new { value = 1 });
            for (var i = 0; i < 120; i++) Step();
        }

        internal XObject Item(uint guid) => World.WalkOrder.First(o => o.TypeRecord?.Key == unchecked((int)guid));

        internal void Step(Footing? watch = null)
        {
            Server.BatchRun(1);
            Answer(Server, World, dialogs);
            foreach (var motive in new[] { 5, 6, 7, 8, 9, 14, 15 }) Adult.Motives[motive] = 60;
            if (++Tick % 15 == 0) host.Tick(Tick);
            watch?.See(Tick, Child, Adult);
        }

        internal XObject Buy(uint guid, int x, int y, int direction)
        {
            Server.HandleJson("speed", new { value = 0 });
            var response = Server.HandleJson("buyObject", new { guid, x = x * 16 + 8, y = y * 16 + 8, level = 1, direction });
            Assert.True(response.GetProperty("ok").GetBoolean(), response.ToString());
            Server.HandleJson("speed", new { value = 1 });
            return World.ObjectById(response.GetProperty("result").GetProperty("objectID").GetInt16())!;
        }

        internal string[] Menu(XPerson who, XObject item)
        {
            Server.HandleJson("selectSim", new { objectID = who.Id });
            return Server.HandleJson("menu", new { objectID = item.Id }).GetProperty("result").EnumerateArray()
                .Select(entry => entry.GetProperty("name").GetString()!).ToArray();
        }

        internal void Choose(XObject item)
        {
            var response = Server.HandleJson("interact", new { objectID = item.Id, plugin = "local.generations", entry = $"nurse-{Child.Id}-{Adult.Id}" });
            Assert.True(response.GetProperty("ok").GetBoolean(), response.ToString());
        }

        internal void Cancel() => Assert.True(Server.HandleJson("cancelAction", new { objectID = Adult.Id, token = Child.Crib!.Token }).GetProperty("ok").GetBoolean());

        internal void Until(Func<bool> done, Footing? watch = null, int limit = 4000)
        {
            for (var i = 0; i < limit && !done(); i++) Step(watch);
            Assert.True(done(), $"Tick {Tick}, child {Child.Position}, adult {Adult.Position}, carry {Child.ToddlerCarry?.Frame}, crib {Child.Crib?.Stage} {Child.Crib?.StageFrame} transfer {Child.Crib?.Transfer} tend {Child.Crib?.TendFrame}, {Adult.AnimationPlayback?.Clip.Name}, route {Adult.NativeRoute?.PendingPortalId} depth {Adult.NativeRoute?.PortalCallerDepth} direct {Adult.NativeRoute?.DirectPositionRequest} owner {Adult.NativeRoute?.OwnerFrame?.Waiting} parents {Adult.NativeRouteParents.Count}, stack {string.Join(" | ", World.SavedExecutionStacks.GetValueOrDefault(Adult.Id)?.Frames.Select(f => $"{f.TreeId}@{f.Instruction} on {f.StackObject} wait {f.Waiting}") ?? [])}, turn {Adult.AnimatorRootDirection} {Adult[ObjectData.Direction]}, fridges {string.Join(" ", World.WalkOrder.Where(o => o.TypeRecord?.Name?.StartsWith("Fridge - ") == true).Select(o => $"{o.Position} {o[ObjectData.Direction]}"))}");
        }

        internal int Funds => World.FamilyBudget!.ReadFamilyBudget();

        public void Dispose()
        {
            Server.Dispose();
            profile.Dispose();
        }
    }

    [Theory]
    [InlineData(HighChairGuid, false, 16)]
    [InlineData(HighChairGuid, true, 1)]
    [InlineData(ToddlerBathGuid, false, 4)]
    [InlineData(ToddlerBathGuid, true, 16)]
    public void CaregiversFeedAndBatheToddlers(uint guid, bool walks, int direction)
    {
        using var home = new Nursery(walks);
        var (child, adult, chair) = (home.Child, home.Adult, guid == HighChairGuid);
        var item = home.Buy(guid, 27, 36, direction);
        var need = chair ? Motive.Hunger : Motive.Hygiene;
        child.Motives[(int)need] = -80;
        Assert.Contains(home.Menu(child, item), s => s.StartsWith(chair ? "Ask for Food.../" : "Ask for a Bath.../"));
        Assert.Contains(home.Menu(adult, item), s => s.StartsWith(chair ? "Feed (§5).../" : "Give Bath.../"));
        Assert.DoesNotContain("View", home.Menu(adult, item));
        var funds = home.Funds;
        home.Choose(item);
        Assert.Empty(home.Menu(adult, item));
        Assert.False(home.World.CanSellObject(item));
        var graphics = new List<int>();
        var watch = new Footing(AvatarSceneGeometry.For(home.Game, home.World.ObjectRegistry!), true);
        home.Until(() =>
        {
            if (graphics.LastOrDefault(-1) != item[ObjectData.Graphic]) graphics.Add(item[ObjectData.Graphic]);
            return child.Crib == null && child.ToddlerCarry == null;
        }, watch);
        for (var i = 0; i < 60; i++) home.Step(watch);
        Assert.Equal(chair ? [0, 4, 6, 7, 8, 7, 6, 4, 5, 0, 1, 2, 3, 0] : [0, 1, 2, 3, 4, 3, 2, 1, 0], graphics);
        Assert.Equal(chair ? funds - 5 : funds, home.Funds);
        Assert.InRange(child[need], chair ? 55 : 80, 100);
        Assert.True(home.World.CanSellObject(item));
        Assert.True(home.World.WalkOrder.Where(o => o.TypeRecord?.Name?.StartsWith("Fridge - ") == true).All(o => o[ObjectData.Graphic] == 0));
        Assert.True(home.World.CanPlaceObject(child, child.Position) && adult.TransientExtraParts.Count == 0);
        var faults = watch.Slides() + watch.Jumps();
        Assert.True(faults.Length == 0, faults);
    }

    [Theory]
    [InlineData(HighChairGuid)]
    [InlineData(ToddlerBathGuid)]
    public void FeedingAndBathingStopCleanlyAtEveryStage(uint guid)
    {
        using var home = new Nursery(true);
        var child = home.Child;
        var item = home.Buy(guid, 27, 36, 16);
        var stages = new List<(string Name, Func<bool> Reached)> { ("start", () => true) };
        void Add(TendingStage stage, int frame) => stages.Add((stage.ToString(), () => child.Crib is { } bed && bed.Stage == stage && bed.StageFrame > frame));
        if (guid == HighChairGuid)
            foreach (var stage in new[] { TendingStage.ToFridge, TendingStage.Open, TendingStage.Take, TendingStage.Close, TendingStage.ToSide, TendingStage.Serve })
                Add(stage, stage is TendingStage.ToFridge or TendingStage.ToSide ? 0 : 12);
        else
            foreach (var stage in new[] { TendingStage.ToSide, TendingStage.Fill })
                Add(stage, stage == TendingStage.ToSide ? 0 : 90);
        stages.Add(("lifting in", new Func<bool>(() => child.Crib is { Moving: true, Transfer: > 60 })));
        stages.Add(("care", new Func<bool>(() => child.Crib is { Tending: true, TendFrame: > 100 })));
        foreach (var (name, reached) in stages)
        {
            home.Server.HandleJson("selectSim", new { objectID = home.Adult.Id });
            home.Choose(item);
            home.Until(reached);
            home.Cancel();
            var watch = new Footing(AvatarSceneGeometry.For(home.Game, home.World.ObjectRegistry!), true);
            home.Until(() => child.Crib == null && child.ToddlerCarry == null, watch, 1500);
            for (var i = 0; i < 40; i++) home.Step(watch);
            Assert.True(item[ObjectData.Graphic] == 0, $"{name} left graphic {item[ObjectData.Graphic]}");
            Assert.True(home.World.WalkOrder.Where(o => o.TypeRecord?.Name?.StartsWith("Fridge - ") == true).All(o => o[ObjectData.Graphic] == 0), name);
            Assert.True(home.Adult.TransientExtraParts.Count == 0 && home.World.CanSellObject(item) && home.World.CanPlaceObject(child, child.Position), name);
            var faults = watch.Slides() + watch.Jumps();
            Assert.True(faults.Length == 0, $"{name}\n{faults}");
        }
    }

    [Theory]
    [InlineData(HighChairGuid)]
    [InlineData(ToddlerBathGuid)]
    public void ASaveDuringAMealOrBathReopensCleanly(uint guid)
    {
        using var home = new Nursery(false);
        var item = home.Buy(guid, 27, 36, 16);
        home.Child.Motives[(int)(guid == HighChairGuid ? Motive.Hunger : Motive.Hygiene)] = -80;
        home.Choose(item);
        home.Until(() => home.Child.Crib is { TendFrame: > 60 });
        home.Reload();
        item = home.Item(guid);
        Assert.Equal(YouthStage.Toddler, home.Child.Youth);
        Assert.False(item.NurseryOccupied(home.World));
        Assert.True(home.Child.Crib == null && home.Child.ToddlerCarry == null && home.Adult.ToddlerCarry == null);
        Assert.Equal(0, item[ObjectData.Graphic]);
        Assert.Equal(1, home.Child.Position.Height);
        Assert.True(home.World.CanPlaceObject(home.Child, home.Child.Position), $"{home.Child.Position} by {item.Position}");
        Assert.Empty(home.Adult.TransientExtraParts);
        home.Choose(item);
        home.Until(() => home.Child.Crib == null && home.Child.ToddlerCarry == null);
        Assert.Empty(home.World.ThreadErrors);
    }

    [Theory]
    [InlineData(false)]
    public void TheBottleKeepsItsSizeWhenItChangesHands(bool teen)
    {
        using var home = new Nursery(false, teen);
        Order(home, home.Child, "tend-bottle");
        home.Until(() => home.Child.ToddlerCarry is { Playing: true } or null);
        Assert.NotNull(home.Child.ToddlerCarry);
        var geometry = AvatarSceneGeometry.For(home.Game, home.World.ObjectRegistry!);
        var camera = new LotCamera(0, 128, 128);
        var sizes = new Dictionary<XPerson, List<float>> { [home.Adult] = [], [home.Child] = [] };
        var usual = sizes.Keys.ToDictionary(sim => sim, sim => Parts(sim).Select(part => part.TextureHash).ToHashSet());
        AvatarSceneGeometry.Part[] Parts(XPerson sim) => geometry.Build(sim, sim.Position.Height, 0, (_, _) => 0, camera, updates: home.Tick, worldSpace: true).ToArray();
        for (var i = 0; i < 900 && home.Child.ToddlerCarry != null; i++)
        {
            home.Step();
            if (i % 6 != 0) continue;
            foreach (var (sim, seen) in sizes)
            foreach (var part in Parts(sim).Where(part => !usual[sim].Contains(part.TextureHash)))
            {
                var corners = part.Vertices.Select(v => new Vector3(v.X, v.Y, v.Z)).ToArray();
                seen.Add(corners.Max(a => corners.Max(b => Vector3.Distance(a, b))));
            }
        }
        Assert.All(sizes.Values, Assert.NotEmpty);
        var (held, drunk) = (sizes[home.Adult].Average(), sizes[home.Child].Average());
        Assert.True(held / drunk is > .88f and < 1.14f, $"Bottle is {held:0.000} long held out, {drunk:0.000} long in the toddler's hands");
    }
}
