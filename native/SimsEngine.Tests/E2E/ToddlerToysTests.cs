using System.Numerics;
using SimsEngine.Simulation;
using SimsSimulation;
using Xunit;

namespace SimsEngine.Tests.E2E;

public sealed partial class GenerationsE2ETests
{
    private const uint PushWagonGuid = 0xec5a4004, ShapeSorterGuid = 0xec5a4005, BabyGymGuid = 0xec5a2012, BlockWagonGuid = 0xec5a2013;

    private static void Pick(Nursery home, XPerson who, XObject item, string label)
    {
        home.Server.HandleJson("selectSim", new { objectID = who.Id });
        var entry = home.Server.HandleJson("menu", new { objectID = item.Id }).GetProperty("result").EnumerateArray()
            .FirstOrDefault(option => option.GetProperty("name").GetString()!.StartsWith(label, StringComparison.Ordinal));
        Assert.True(entry.ValueKind != System.Text.Json.JsonValueKind.Undefined, $"No {label} among {string.Join(", ", home.Menu(who, item))}");
        var response = home.Server.HandleJson("interact", new { objectID = item.Id, plugin = "local.generations", entry = entry.GetProperty("entry").GetString() });
        Assert.True(response.GetProperty("ok").GetBoolean(), response.ToString());
        Assert.NotNull(home.Child.Play);
    }

    private static Footing PlayThrough(Nursery home, XObject item, List<int> graphics)
    {
        var watch = new Footing(AvatarSceneGeometry.For(home.Game, home.World.ObjectRegistry!), true);
        home.Until(() =>
        {
            if (graphics.LastOrDefault(-1) != item[ObjectData.Graphic]) graphics.Add(item[ObjectData.Graphic]);
            return home.Child.Play == null;
        }, watch);
        for (var i = 0; i < 60; i++) home.Step(watch);
        return watch;
    }

    [Theory]
    [InlineData(false, 0, 1)]
    [InlineData(true, 0, 4)]
    [InlineData(false, 1, 16)]
    [InlineData(true, 2, 64)]
    [InlineData(false, 1, 1)]
    [InlineData(false, 2, 4)]
    [InlineData(true, 1, 16)]
    [InlineData(false, 1, 64)]
    public void ToddlersSortShapesAloneOrWithACaregiver(bool walks, int joined, int direction)
    {
        using var home = new Nursery(walks);
        var item = home.Buy(ShapeSorterGuid, 27, 36, direction);
        home.Child.Motives[(int)Motive.Fun] = -40;
        var logic = home.Child[PersonData.LogicSkill];
        Pick(home, joined == 2 ? home.Adult : home.Child, item, joined switch { 0 => "Sort Shapes", 1 => "Play Together...", _ => "Help Sort Shapes..." });
        Assert.Empty(home.Menu(home.Adult, item));
        Assert.Equal(joined > 0, home.Adult.Play != null);
        Assert.False(home.World.CanSellObject(item));
        var graphics = new List<int>();
        var watch = PlayThrough(home, item, graphics);
        Assert.Equal([0, 1, 2, 3, 4, 0], graphics);
        Assert.InRange(home.Child[Motive.Fun], -25, 0);
        Assert.Equal(logic + (joined > 0 ? 12 : 8), home.Child[PersonData.LogicSkill]);
        Assert.Null(home.Adult.Play);
        Assert.True(home.World.CanSellObject(item));
        Assert.True(watch.Slides() + watch.Jumps() == "", watch.Slides() + watch.Jumps());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ToddlersBatTheBabyGym(bool walks)
    {
        using var home = new Nursery(walks);
        var item = home.Buy(BabyGymGuid, 27, 36, 1);
        home.Child.Motives[(int)Motive.Fun] = -40;
        Pick(home, home.Child, item, "Bat Toys");
        var graphics = new List<int>();
        var watch = PlayThrough(home, item, graphics);
        Assert.Contains(7, graphics);
        Assert.Equal(0, graphics[^1]);
        Assert.InRange(home.Child[Motive.Fun], -25, 0);
        Assert.True(watch.Slides() + watch.Jumps() == "", watch.Slides() + watch.Jumps());
    }

    [Theory]
    [InlineData(false, 1)]
    [InlineData(true, 4)]
    [InlineData(false, 16)]
    [InlineData(true, 64)]
    public void ToddlersBuildATowerAndKnockItDown(bool walks, int direction)
    {
        using var home = new Nursery(walks);
        var item = home.Buy(BlockWagonGuid, 27, 36, direction);
        home.Child.Motives[(int)Motive.Fun] = -40;
        Pick(home, home.Child, item, "Stack Blocks");
        var graphics = new List<int>();
        var watch = PlayThrough(home, item, graphics);
        Assert.Equal(Enumerable.Range(0, 13), graphics);
        Assert.Equal(12, item.Attributes[8]);
        Assert.InRange(home.Child[Motive.Fun], -25, 0);
        Pick(home, home.Child, item, "Knock Down Tower");
        graphics.Clear();
        var toppled = PlayThrough(home, item, graphics);
        Assert.Equal([12, 0], new[] { graphics[0], graphics[^1] });
        Assert.Equal(0, item.Attributes[8]);
        var report = watch.Slides() + watch.Jumps() + toppled.Slides() + toppled.Jumps();
        Assert.True(report == "", report);
    }

    [Fact]
    public void ToddlersDoNotBabbleNonstop()
    {
        using var home = new Nursery(false);
        var babble = new List<(int Tick, string Cue)>();
        var tick = 0;
        var play = home.World.AnimationSound;
        home.World.AnimationSound = (id, sound) =>
        {
            if (id == home.Child.Id && sound.Cue.StartsWith("vox_baby_", StringComparison.Ordinal)) babble.Add((tick, sound.Cue));
            play?.Invoke(id, sound);
        };
        var watch = new Footing(AvatarSceneGeometry.For(home.Game, home.World.ObjectRegistry!), true);
        for (; tick < 4000; tick++) home.Step(watch);
        var idle = string.Join(" ", babble);
        Assert.True(babble.Count is >= 1 and <= 4, idle);
        babble.Clear();
        tick = 0;
        var item = home.Buy(BlockWagonGuid, 27, 36, 1);
        home.Child.Motives[(int)Motive.Fun] = -40;
        Pick(home, home.Child, item, "Stack Blocks");
        home.Until(() => { tick++; return home.Child.Play == null; }, watch);
        var stacking = $"{tick}: " + string.Join(" ", babble);
        Assert.Contains(babble, sound => sound.Cue == "vox_baby_giggle");
        Assert.True(babble.Count <= 2 + tick / 330, stacking);
    }

    [Theory]
    [InlineData(Motive.Hunger, "ask", "hungry")]
    [InlineData(Motive.Hygiene, "smelly", "mope")]
    public void SeatedToddlersActOutTheirNeedsToTheEnd(Motive need, params string[] expected)
    {
        using var home = new Nursery(false);
        var (child, crawl) = (home.Child, home.Child.Crawl!);
        var geometry = AvatarSceneGeometry.For(home.Game, home.World.ObjectRegistry!);
        var watch = new Footing(geometry);
        for (var i = 0; i < 700; i++) home.Step(watch);
        var motion = new MotionWatch(home.Game, home.World);
        home.Server.HandleJson("freeWill", new { enabled = true });
        var shown = new List<(string Scene, int Ticks, float Length)>();
        AvatarAnimationPlayback? seen = null;
        var (settling, turnedLow, faults) = (0, false, "");
        Dictionary<string, Vector3> last = [];
        for (var i = 0; i < 1000; i++)
        {
            foreach (var motive in new[] { 5, 6, 7, 8, 9, 14, 15 }) child.Motives[motive] = motive == (int)need ? -88 : 50;
            geometry.Posed = null;
            home.Step(watch);
            motion.See(home.Tick, [child]);
            if (child.ToddlerCarry != null || child.Play != null) break;
            if (crawl.Rest is { Clip.IsScene: true } rest)
            {
                if (rest != seen) shown.Add((rest.Clip.Name.Split("toddler-")[^1], 0, rest.Clip.DurationMilliseconds / 42));
                shown[^1] = shown[^1] with { Ticks = shown[^1].Ticks + 1 };
                (seen, settling) = (rest, 400);
                if (crawl.Sit == 1 && child.AnimationPlayback is { Clip.IsScene: false } hidden && crawl.Voices(child, "afart_fartb_sfx")) faults += $"{home.Tick} {hidden.Clip.Name} heard over {rest.Clip.Name}; ";
            }
            else if (settling-- > 0 && crawl.Rest?.Clip.Name is "c2o-campfire-sit-laugh-1" or "c2o-campfire-sit-applaud" or "c2o-campfire-sit-enjoy-music")
                faults += $"{home.Tick} cheerful {crawl.Rest!.Clip.Name}; ";
            turnedLow |= crawl.Weight > 0 && child.AnimationPlayback?.Clip.Name.StartsWith("c2o-standing-turn", StringComparison.Ordinal) == true;
            geometry.Posed = (sim, _, pose, place) =>
            {
                if (sim != child) return;
                var bones = pose.ToDictionary(bone => bone.Name, bone => Vector3.Transform(bone.WorldTranslation, place));
                foreach (var joint in new[] { "HEAD", "L_HAND", "R_HAND", "L_FOOT", "R_FOOT" })
                    if (last.TryGetValue(joint, out var before) && Vector3.Distance(before, bones[joint]) > .35f)
                        faults += $"{home.Tick} {joint} snaps {Vector3.Distance(before, bones[joint]):0.00} in {crawl.Rest?.Clip.Name}; ";
                last = bones;
                if (crawl.Sit < 1) return;
                foreach (var hand in pose.Where(bone => bone.Name is "L_HAND" or "R_HAND"))
                    if (hand.WorldTranslation.Y < 0) faults += $"{home.Tick} {hand.Name} under the floor in {crawl.Rest?.Clip.Name}; ";
            };
            geometry.Build(child, 1, 0, (_, _) => 0, new LotCamera(0, 128, 128), updates: home.Tick, worldSpace: true);
        }
        geometry.Posed = null;
        var story = string.Join(", ", shown);
        Assert.True(expected.All(scene => shown.Any(entry => entry.Scene == scene)), story);
        Assert.True(shown.SkipLast(1).All(entry => entry.Ticks >= entry.Length * .97f), story);
        Assert.False(turnedLow, story);
        Assert.True(faults == "", faults);
        Assert.False(motion.Findings.Any(finding => finding.Bad), motion.Report("a seated toddler's needs"));
        var slips = string.Join('\n', (watch.Slides() + "\n" + watch.Jumps()).Split('\n').Where(line => line.Length > 0 && !line.Contains(" adult ")));
        Assert.True(slips == "", slips);
    }

    [Fact]
    public void WalkingToddlersStayDownBetweenThingsToDo()
    {
        using var home = new Nursery(true);
        var sorter = home.Buy(ShapeSorterGuid, 27, 36, 1);
        var gym = home.Buy(BabyGymGuid, 31, 36, 1);
        var wagon = home.Buy(PushWagonGuid, 35, 36, 1);
        var child = home.Child;
        var watch = new Footing(AvatarSceneGeometry.For(home.Game, home.World.ObjectRegistry!));
        var rises = 0;
        var rising = false;
        void Until(Func<bool> done) => home.Until(() =>
        {
            if (child.Crawl!.GettingUp && !rising) rises++;
            rising = child.Crawl.GettingUp;
            return done();
        }, watch);
        void Play(XObject item, string label)
        {
            Pick(home, child, item, label);
            Until(() => child.Play == null);
            var rest = home.Tick + 40;
            Until(() => home.Tick >= rest);
        }
        Play(sorter, "Sort Shapes");
        Assert.True(child.Crawl!.Settled);
        Play(sorter, "Sort Shapes");
        Assert.Equal(0, rises);
        home.Server.HandleJson("selectSim", new { objectID = home.Adult.Id });
        foreach (var action in new[] { "tickle", "diaper", "snuggle", "peekaboo" })
        {
            Assert.True(home.Server.HandleJson("interact", new { objectID = child.Id, plugin = "local.generations", entry = "tend-" + action }).GetProperty("ok").GetBoolean());
            Until(() => child.ToddlerCarry == null);
            Assert.True(child.Crawl.Settled, action);
        }
        Assert.Equal(0, rises);
        Play(gym, "Bat Toys");
        Assert.Equal((1, true), (rises, child.Crawl.Settled));
        Play(wagon, "Push Wagon");
        Assert.Equal((2, false), (rises, child.Crawl.Settled));
        Assert.True(watch.Slides() + watch.Jumps() == "", watch.Slides() + watch.Jumps());
        Assert.Empty(home.World.ThreadErrors);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(4)]
    [InlineData(16)]
    [InlineData(64)]
    public void ThreeGoodWagonSessionsTeachWalking(int direction)
    {
        using var home = new Nursery(false);
        var item = home.Buy(PushWagonGuid, 27, 35, direction);
        var parked = item.Position;
        var report = "";
        for (var session = 0; session < 4; session++)
        {
            home.Child.Motives[(int)Motive.Fun] = -40;
            Pick(home, home.Child, item, session < 3 ? "Practice Walking" : "Push Wagon");
            var watch = PlayThrough(home, item, []);
            var slips = watch.Slides() + watch.Jumps();
            if (slips != "") report += $"## {session}\n{slips}";
            Assert.InRange(home.Child[Motive.Fun], -25, 0);
            Assert.Equal(2 * 16, Math.Abs(item.Position.X - parked.X) + Math.Abs(item.Position.Y - parked.Y));
            Assert.InRange(Math.Abs(item.Position.X - home.Child.Position.X) + Math.Abs(item.Position.Y - home.Child.Position.Y), 8, 10);
            parked = item.Position;
            Assert.Equal(session < 2, home.Child.Crawl is { Learned: false });
        }
        Assert.True(report == "", report);
    }

    [Theory]
    [InlineData(ShapeSorterGuid, "Sort Shapes")]
    [InlineData(BabyGymGuid, "Bat Toys")]
    [InlineData(PushWagonGuid, "Practice Walking")]
    [InlineData(PushWagonGuid, "Push Wagon")]
    [InlineData(BlockWagonGuid, "")]
    public void ToyPlayStopsCleanly(uint guid, string label)
    {
        using var home = new Nursery(label == "Push Wagon");
        var item = home.Buy(guid, 27, 35, 1);
        var report = "";
        foreach (var wait in new[] { 0, 5, 70, 120, 160, 260, 400 })
        {
            Pick(home, home.Child, item, label != "" ? label : item.Attributes[8] < 12 ? "Stack Blocks" : "Knock Down Tower");
            var play = home.Child.Play!;
            if (wait > 0) home.Until(() => play.Frame >= wait || home.Child.Play == null);
            if (home.Child.Play == null) continue;
            Assert.True(home.Server.HandleJson("cancelAction", new { objectID = home.Child.Id, token = play.Token }).GetProperty("ok").GetBoolean());
            var watch = PlayThrough(home, item, []);
            var slips = watch.Slides() + watch.Jumps();
            if (slips != "") report += $"## {wait}\n{slips}";
            Assert.Equal(guid == BlockWagonGuid ? item.Attributes[8] : 0, item[ObjectData.Graphic]);
            Assert.False(item.NurseryOccupied(home.World));
        }
        Assert.True(report == "", report);
    }

    [Fact]
    public void WagonLessonsAndTowersSurviveASave()
    {
        using var home = new Nursery(false);
        var wagon = home.Buy(PushWagonGuid, 27, 35, 1);
        var blocks = home.Buy(BlockWagonGuid, 30, 38, 1);
        for (var session = 0; session < 2; session++)
        {
            Pick(home, home.Child, wagon, "Practice Walking");
            home.Until(() => home.Child.Play == null);
        }
        Pick(home, home.Child, blocks, "Stack Blocks");
        home.Until(() => blocks[ObjectData.Graphic] == 9);
        home.Reload();
        (wagon, blocks) = (home.Item(PushWagonGuid), home.Item(BlockWagonGuid));
        Assert.Equal([6, 6], new int[] { blocks.Attributes[8], blocks[ObjectData.Graphic] });
        Assert.False(blocks.NurseryOccupied(home.World));
        Assert.Equal(2, home.Child.WagonLessons);
        Pick(home, home.Child, blocks, "Stack Blocks");
        home.Until(() => home.Child.Play == null);
        Assert.Equal(12, blocks.Attributes[8]);
        home.Child.Motives[(int)Motive.Fun] = -40;
        Pick(home, home.Child, wagon, "Practice Walking");
        home.Until(() => home.Child.Play == null);
        Assert.False(home.Child.Crawl is { Learned: false });
        home.Reload();
        Assert.False(home.Child.Crawl is { Learned: false });
        Assert.Contains("Push Wagon", home.Menu(home.Child, home.Item(PushWagonGuid)));
        Assert.Contains("Knock Down Tower", home.Menu(home.Child, home.Item(BlockWagonGuid)));
        Assert.Empty(home.World.ThreadErrors);
    }
}
