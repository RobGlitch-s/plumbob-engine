using System.Numerics;
using SimsEngine.Simulation;
using SimsSimulation;
using Xunit;

namespace SimsEngine.Tests.E2E;

public sealed partial class GenerationsE2ETests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void GenerationsYouthCribCallsForHelpAndSettlesBeforePickup(bool autonomous)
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
        AgeYouth(server, child, 1);
        host.Tick(15);
        var tick = 0;
        var dialogs = new List<string>();
        void Step()
        {
            server.BatchRun(1);
            Answer(server, world, dialogs);
            if (++tick % 15 == 0) host.Tick(tick);
        }
        while (tick < 45) Step();
        server.HandleJson("speed", new { value = 0 });
        var purchase = server.HandleJson("buyObject", new { guid = 0xec5a2020u, x = 440, y = 584, level = 1, direction = 16 });
        var item = world.ObjectById(purchase.GetProperty("result").GetProperty("objectID").GetInt16())!;
        foreach (var guid in new[] { 0xec5a2020u, 0xec5a3200u, 0xec5a3201u, 0xec5a4001u })
        {
            var view = new SimsNative.Plugins.PluginAutonomyChoice(child.Id, true, item.Id, guid, 0, "View");
            Assert.Equal(0f, host.ScoreAutonomy(view, 100f));
            Assert.Equal(100f, host.ScoreAutonomy(view with { Global = true }, 100f));
        }
        world.SetObjectPosition(child, new(432, 584, 1));
        world.SetObjectPosition(adult, new(432, 600, 1));
        child[Motive.SleepState] = 0;
        Assert.True(ToddlerCrib.Use(world, item, child, null, "", CribAction.Restore));
        var bed = child.Crib!;
        var geometry = AvatarSceneGeometry.For(game, world.ObjectRegistry!);
        var camera = new LotCamera(0, 128, 128);
        var sounds = new List<(int Frame, string Cue)>();
        world.AnimationSound += (id, sound) =>
        {
            if (id == child.Id && sound.Cue is "vox_whinek" or "vox_cry_soft") sounds.Add((bed.CallFrame, sound.Cue));
        };
        void WaitFor(Func<bool> done)
        {
            for (var i = 0; i < 900 && !done(); i++) Step();
            Assert.True(done(), $"Crib age {bed.Age}, frame {bed.CallFrame}, release {bed.CallRelease}, rest {bed.Rest}");
        }
        float PalmHeight()
        {
            var parts = geometry.Build(child, 1, 0, (_, _) => 0, camera, subTickAlpha: .5f, updates: tick, worldSpace: true);
            var body = parts[0].Vertices;
            Assert.InRange(body.Min(v => v.Y), .391f, .403f);
            Assert.All(parts.SelectMany(p => p.Vertices), v => Assert.InRange(Math.Abs(v.X - bed.Center.Y / 16f), 0, .32f));
            return parts.Skip(1).Take(2).Max(part => part.Vertices.Max(v => v.Y));
        }
        child[Motive.Energy] = child[Motive.Hunger] = child[Motive.Bladder] = child[Motive.Social] = child[Motive.Hygiene] = 45;
        WaitFor(() => bed.Age >= 330);
        Assert.False(bed.Calling);
        Assert.Empty(sounds);
        var lap = PalmHeight();
        child[Motive.Hygiene] = -70;
        WaitFor(() => bed.CallFrame == 1);
        var pelvis = geometry.PelvisPosition(child);
        var peak = lap;
        while (bed.CallFrame > 0 && tick < 600)
        {
            peak = Math.Max(peak, PalmHeight());
            Assert.Equal(pelvis, geometry.PelvisPosition(child));
            Assert.Equal(bed.Center, child.Position);
            Step();
        }
        Assert.Equal(0, bed.CallFrame);
        Assert.True(peak > lap + .32f);
        Assert.Equal(lap, PalmHeight(), 4);
        Assert.Equal((24, "vox_cry_soft"), Assert.Single(sounds));
        Assert.True(bed.Calling);
        child[Motive.Hygiene] = 60;
        child[Motive.Energy] = 96;
        WaitFor(() => bed.CallFrame == 35);
        Assert.True(bed.Age >= 810);
        Assert.Equal((24, "vox_whinek"), sounds.Last());
        using (var audio = E2EHarness.CreateAudioSession(game))
        {
            audio.Runtime.SetSpeakerDemographic(child.Id, 'k');
            Assert.True(audio.Runtime.PlayForSimulationObject(sounds.Last().Cue, child.Id, true, true));
            var voice = Assert.Single(audio.PlayEvents());
            Assert.Contains("vox_whinek", voice.GetProperty("file").GetString(), StringComparison.OrdinalIgnoreCase);
        }
        Assert.True(ToddlerCrib.Use(world, item, child, null, "Sleep", CribAction.Sleep));
        WaitFor(() => bed.Rest == 48);
        Assert.False(bed.Calling);
        Assert.Equal(0, bed.CallFrame);
        child[Motive.Hunger] = -90;
        WaitFor(() => !bed.Sleeping);
        WaitFor(() => bed.CallFrame == 34);
        Assert.Equal(3, sounds.Count);
        if (autonomous)
        {
            server.HandleJson("speed", new { value = 1 });
            server.HandleJson("freeWill", new { enabled = true });
            tick += 120 - tick % 120;
            host.Tick(tick);
            Assert.NotNull(child.ToddlerCarry);
        }
        else Assert.True(ToddlerCrib.Use(world, item, child, adult, "Get Out", CribAction.PickUp));
        Step();
        Assert.True(bed.CallRelease > 0);
        Assert.False(bed.Moving);
        WaitFor(() => bed.Moving);
        Assert.Equal(0, bed.CallFrame);
        WaitFor(() => child.Crib == null);
        Assert.True(child.ToddlerCarry!.Walking);
        Assert.Equal(3, sounds.Count);
        if (autonomous)
        {
            var caregiver = child.ToddlerCarry.Actor;
            var position = caregiver.Position;
            WaitFor(() => child.ToddlerCarry == null);
            Assert.Equal(position, caregiver.Position);
            Assert.Null(caregiver.NativeRoute);
            Assert.NotEqual(bed.Center, child.Position);
        }
    }

    [Theory]
    [InlineData(1, false)]
    [InlineData(4, false)]
    [InlineData(16, false)]
    [InlineData(64, false)]
    public void GenerationsYouthCribBedtimeAndPickup(int orientation, bool teen)
    {
        short house = teen ? (short)9 : (short)5;
        var game = E2EHarness.RequireGameDir(house);
        using var profile = E2EHarness.CreateIsolatedProfile(game, house);
        var pack = TrustedPack(profile);
        using var server = E2EHarness.StartServer(profile, house: teen ? (short)0 : house, packOverlay: pack);
        if (teen) CreateYoungFamily(server, house);
        var host = Host(server);
        host.Tick(0);
        var world = server.World!;
        var child = YouthMember(server);
        var adult = world.WalkOrder.OfType<XPerson>().First(p => p[PersonData.FamilyNumber] > 0 &&
            p != child && PersonAgeCategory.IsChild(p) == teen);
        server.HandleJson("freeWill", new { enabled = false });
        var dialogs = new List<string>();
        var tick = 0;
        if (teen) AgeYouth(server, adult, 10);
        AgeYouth(server, child, 1);
        host.Tick(15);
        if (teen) Assert.Equal(YouthStage.Teen, adult.Youth);

        var geometry = AvatarSceneGeometry.For(game, world.ObjectRegistry!);
        var camera = new LotCamera(0, 128, 128);
        Vector3? previous = null;
        int contacts = 0, seen = -1;
        void Observe()
        {
            if (child.Crib is not { Moving: true } bed)
            {
                previous = null;
                return;
            }
            IReadOnlyList<AvatarSceneGeometry.Part> Draw(XPerson person) =>
                geometry.Build(person, 1, 0, (_, _) => 0, camera, subTickAlpha: .5f, updates: tick, worldSpace: true);
            if ((tick & 1) == 1) Draw(child);
            var adultParts = Draw(adult);
            var childParts = Draw(child);
            var pelvis = geometry.PelvisPosition(child)!.Value;
            if (previous is { } last)
                Assert.True(Vector3.Distance(last, pelvis) < .09f, $"Crib frame {bed.Transfer}, pelvis {last} to {pelvis}");
            previous = pelvis;
            if (bed.Transfer is < 50 or > 54)
            {
                seen = -1;
                return;
            }
            var center = new Vector3(bed.Center.Y / 16f, 0, bed.Center.X / 16f);
            var palms = adultParts.Select(part => new Vector3(part.Vertices.Average(v => v.X),
                part.Vertices.Average(v => v.Y), part.Vertices.Average(v => v.Z)) - center)
                .Where(p => p.Y is > .45f and < .75f && new Vector2(p.X, p.Z).Length() < .23f).ToArray();
            Assert.Equal(2, palms.Length);
            Assert.InRange(Vector3.Distance(palms[0], palms[1]), .13f, .42f);
            if (bed.Transfer >= 52) Assert.InRange(childParts.SelectMany(p => p.Vertices).Min(v => v.Y), .38f, .43f);
            if (seen != bed.Transfer) contacts++;
            seen = bed.Transfer;
        }

        void Until(Func<bool> done)
        {
            for (var i = 0; i < 1400 && !done(); i++)
            {
                server.BatchRun(1);
                Answer(server, world, dialogs);
                Observe();
                if (++tick % 15 == 0) host.Tick(tick);
            }
            Assert.True(done(), $"Tick {tick}, child {child.Position}, adult {adult.Position}, carry {child.ToddlerCarry?.Frame}, seat {child.PottyFrame}");
        }
        void Select(XPerson actor) => server.HandleJson("selectSim", new { objectID = actor.Id });
        string[] Menu(XObject item) => server.HandleJson("menu", new { objectID = item.Id }).GetProperty("result").EnumerateArray()
            .Select(entry => entry.GetProperty("name").GetString()!).ToArray();
        void Choose(XObject item, string entry)
        {
            var response = server.HandleJson("interact", new { objectID = item.Id, plugin = "local.generations", entry });
            Assert.True(response.GetProperty("ok").GetBoolean(), response.ToString());
        }
        XObject Buy(int x, int y, int direction)
        {
            var response = server.HandleJson("buyObject", new { guid = 0xec5a2020u, x = x * 16 + 8, y = y * 16 + 8, level = 1, direction });
            Assert.True(response.GetProperty("ok").GetBoolean(), response.ToString());
            return world.ObjectById(response.GetProperty("result").GetProperty("objectID").GetInt16())!;
        }
        Until(() => tick == 45);
        server.HandleJson("speed", new { value = 0 });

        var crib = orientation == 1 ? Buy(17, 19, orientation) : Buy(27, 36, orientation);
        if (orientation != 1)
        {
            world.SetObjectPosition(child, new(25 * 16 + 8, 37 * 16 + 8, 1));
            world.SetObjectPosition(adult, new(25 * 16 + 8, 38 * 16 + 8, 1));
        }
        child.Motives[(int)Motive.Energy] = -55;
        var place = $"crib-{child.Id}-{adult.Id}-0";
        var lift = $"crib-{child.Id}-{adult.Id}-1";
        Select(child);
        Assert.Contains(Menu(crib), s => s.StartsWith("Put Me to Bed.../"));
        Select(adult);
        Assert.Contains(Menu(crib), s => s.StartsWith("Put in Crib.../"));
        Assert.DoesNotContain("View", Menu(crib));
        Choose(crib, place);
        Assert.True(crib.NurseryOccupied(world));
        Assert.False(world.CanSellObject(crib));
        Assert.Empty(Menu(crib));
        void Cancel() => Assert.True(server.HandleJson("cancelAction", new { objectID = adult.Id, token = child.Crib!.Token }).GetProperty("ok").GetBoolean());
        Cancel();
        Until(() => child.ToddlerCarry == null);
        Assert.False(crib.NurseryOccupied(world));
        Choose(crib, place);
        Until(() => child.Crib?.Transfer == 25);
        if (orientation == 1) Assert.Equal(18, adult.Position.Y >> 4);
        Cancel();
        Until(() => child.Crib == null);
        Assert.True(child.ToddlerCarry!.Walking);
        Assert.True(world.CanSellObject(crib));
        Choose(crib, place);
        Until(() => child.Crib is { Rest: 48, Sleeping: true } && child.ToddlerCarry == null);
        Assert.Equal(child.Crib!.Center, child.Position);
        Assert.True(child.Crib.Sleeping);
        Assert.All(world.MultiTileMembers(crib), m => Assert.True(m.NurseryOccupied(world)));
        var energy = child.Motives[(int)Motive.Energy];
        Until(() => child.Crib.Age >= 160);
        Assert.True(child.Motives[(int)Motive.Energy] > energy);
        People(server, profile);
        using (var loaded = E2EHarness.StartServer(profile, house: house, packOverlay: pack))
        {
            Host(loaded).Tick(0);
            var sleeper = YouthMember(loaded);
            Assert.Equal(child.Position, sleeper.Position);
            Assert.True(sleeper.Crib?.Sleeping);
            Assert.False(loaded.World!.CanSellObject(loaded.World.ObjectById(sleeper.Crib!.Id)!));
        }
        Select(child);
        Assert.Contains("Wake Up", Menu(crib));
        Choose(crib, $"crib-{child.Id}-0-1");
        Until(() => child.Crib.Rest == 0);
        Assert.Contains("Sleep", Menu(crib));
        Choose(crib, $"crib-{child.Id}-0-0");
        Until(() => child.Crib.Rest == 48);
        Select(adult);
        Assert.Contains(Menu(crib), s => s.StartsWith("Get Out of Crib.../"));
        Choose(crib, lift);
        Until(() => child.Crib.Transfer == 42);
        Cancel();
        Until(() => child.ToddlerCarry == null);
        Assert.True(child.Crib.Inside);
        Choose(crib, lift);
        Until(() => child.Crib == null);
        Assert.Equal(adult.Position, child.Position);
        Assert.True(child.ToddlerCarry!.Walking);
        Assert.True(world.CanSellObject(crib));
        child.ToddlerCarry.PutDown();
        Until(() => child.ToddlerCarry == null);
        Assert.NotEqual(adult.Position, child.Position);
        Assert.Equal(20, contacts);
    }
}
