using System.Globalization;
using System.Numerics;
using System.Text;
using SimsEngine.Simulation;
using SimsSimulation;
using Xunit;

namespace SimsEngine.Tests.E2E;

public sealed partial class GenerationsE2ETests
{
    private sealed class Footing(AvatarSceneGeometry geometry, bool skipWalks = false)
    {
        private readonly Dictionary<XPerson, Vector3[]> last = [];
        private readonly LotCamera camera = new(0, 128, 128);
        private readonly Dictionary<XPerson, (Vector3[] Pose, string State)> coming = [];
        private readonly StringBuilder pops = new();
        internal readonly List<(int Tick, XPerson Sim, string Clip, string State, float Slip, bool Routed)> Slips = [];

        private Vector3[] Pose(XPerson sim, int tick, float alpha) =>
            geometry.Build(sim, sim.Position.Height, 0, (_, _) => 0, camera, updates: tick, worldSpace: true, subTickAlpha: alpha)
                .SelectMany(part => part.Vertices).Select(vertex => new Vector3(vertex.X, vertex.Y, vertex.Z)).ToArray();

        private void Join(int tick, XPerson sim)
        {
            const float seam = .25f, sweep = .5f;
            var carry = sim.ToddlerCarry;
            var state = string.Create(CultureInfo.InvariantCulture, $"{sim.AnimationPlayback?.Clip.Name ?? "-"} carry {carry?.Frame}{(carry?.Lowering == true ? "v" : "")}{(carry?.Playing == true ? "s" : "")} act {carry?.ActionFrame} crawl {sim.Crawl?.Weight:0.00} sit {sim.Crawl?.Sit:0.00} crib {carry?.Child.Crib?.Stage}{carry?.Child.Crib?.StageFrame}/{carry?.Child.Crib?.Transfer}/{carry?.Child.Crib?.TendFrame} at {sim.AnimatorRootX},{sim.AnimatorRootY},{sim.Position.X},{sim.Position.Y},{sim.AnimatorRootDirection}");
            var now = Pose(sim, tick, 0);
            if (coming.TryGetValue(sim, out var before) && before.Pose.Length == now.Length)
            {
                var jump = now.Zip(before.Pose, Vector3.Distance).Max();
                if (jump > seam) pops.AppendLine(CultureInfo.InvariantCulture, $"{tick} jump {jump:0.00} {now.Zip(before.Pose, (a, b) => a - b).MaxBy(v => v.Length())} mean {now.Zip(before.Pose, (a, b) => a - b).Aggregate((a, b) => a + b) / now.Length} {(sim.Youth == YouthStage.Toddler ? "toddler" : "adult")} {before.State} -> {state}");
            }
            var next = Pose(sim, tick, .999f);
            var moved = next.Zip(now, Vector3.Distance).Max();
            if (moved > sweep) pops.AppendLine(CultureInfo.InvariantCulture, $"{tick} sweep {moved:0.00} {(sim.Youth == YouthStage.Toddler ? "toddler" : "adult")} {state}");
            coming[sim] = (next, state);
        }

        private static bool Strolling(XPerson sim) => sim.NativeRoute != null || sim.AnimationPlayback?.Clip.Name.Contains("-idle-neutral-") == true ||
            sim.AnimationPlayback == null && sim.LastAnimationPlayback?.Clip.Name.Contains("-walking-") == true;

        internal string Jumps() => pops.ToString();

        internal void See(int tick, params XPerson[] sims)
        {
            if (skipWalks)
            {
                foreach (var sim in sims.Where(Strolling))
                {
                    coming.Remove(sim);
                    last.Remove(sim);
                }
                sims = [.. sims.Where(sim => !Strolling(sim))];
            }
            foreach (var sim in sims) Join(tick, sim);
            foreach (var sim in sims)
            {
                var now = geometry.Build(sim, sim.Position.Height, 0, (_, _) => 0, camera, updates: tick, worldSpace: true)
                    .SelectMany(part => part.Vertices).Select(vertex => new Vector3(vertex.X, vertex.Y, vertex.Z)).ToArray();
                if (sim.Youth == YouthStage.Toddler && sim.ToddlerCarry is { Attached: true }) { last.Remove(sim); continue; }
                if (last.TryGetValue(sim, out var before) && before.Length == now.Length)
                {
                    var floor = Math.Min(before.Min(point => point.Y), now.Min(point => point.Y));
                    var slip = float.MaxValue;
                    for (var band = sim.Crawl is { Weight: > 0 and < 1 } ? .1f : .035f; slip == float.MaxValue; band *= 1.6f)
                        for (var i = 0; i < now.Length; i++)
                            if (now[i].Y < floor + band && before[i].Y < floor + band)
                                slip = Math.Min(slip, Vector2.Distance(new(now[i].X, now[i].Z), new(before[i].X, before[i].Z)));
                    var carry = sim.ToddlerCarry;
                    Slips.Add((tick, sim, sim.AnimationPlayback?.Clip.Name ?? "-", string.Create(CultureInfo.InvariantCulture,
                        $"{(sim.Youth == YouthStage.Toddler ? "toddler" : "adult")} carry {carry?.Frame}{(carry?.Lowering == true ? "v" : "")}{(carry?.Playing == true ? "s" : "")} act {carry?.ActionFrame} route {(sim.NativeRoute != null ? 1 : 0)} crawl {sim.Crawl?.Weight:0.00} sit {sim.Crawl?.Sit:0.00} "), slip,
                        sim.NativeRoute != null && sim.Crawl is not { Weight: > 0 and < 1 }));
                }
                last[sim] = now;
            }
        }

        internal string Slides()
        {
            const float still = .008f, tick = .1f, stretch = .4f;
            var text = new StringBuilder();
            foreach (var sim in Slips.Where(slip => !slip.Routed).GroupBy(slip => slip.Sim))
            {
                var total = 0f;
                var last = 0;
                foreach (var slip in sim.Where(slip => slip.Slip > still))
                {
                    total = slip.Tick > last + 3 ? slip.Slip : total + slip.Slip;
                    last = slip.Tick;
                    if (slip.Slip > tick || total > stretch)
                        text.AppendLine(CultureInfo.InvariantCulture, $"{slip.Tick} {slip.Slip:0.000} of {total:0.000} {slip.State}{slip.Clip}");
                }
            }
            return text.ToString();
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ToddlersAndCaregiversKeepTheirFootingInEveryActivity(bool learned)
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
        adult[ObjectData.WalkStyle] = 0;
        AgeYouth(server, child, 1);
        host.Tick(15);
        var dialogs = new List<string>();
        var tick = 0;
        var failures = new StringBuilder();
        void Step(Footing? watch = null)
        {
            server.BatchRun(1);
            Answer(server, world, dialogs);
            foreach (var sim in new[] { adult, child })
            foreach (var motive in new[] { 5, 6, 7, 8, 9, 14, 15 }) sim.Motives[motive] = 60;
            if (++tick % 15 == 0) host.Tick(tick);
            watch?.See(tick, child, adult);
        }
        for (var i = 0; i < 60; i++) Step();
        if (learned) child.ToddlerLessons.Add(ToddlerAction.Walk);
        for (var i = 0; i < 60; i++) Step();
        var geometry = AvatarSceneGeometry.For(game, world.ObjectRegistry!);
        void Run(string name, Action begin, Func<bool> done, int limit = 4500)
        {
            var watch = new Footing(geometry);
            begin();
            var settled = 0;
            for (var i = 0; i < limit && settled < 60; i++)
            {
                Step(watch);
                settled = done() ? settled + 1 : 0;
            }
            for (var i = 0; i < 40; i++) Step(watch);
            var slides = watch.Slides() + watch.Jumps();
            if (slides.Length > 0 || settled < 60) failures.AppendLine($"## {name}{(settled < 60 ? " never finished" : "")}").Append(slides);
        }
        void Interact(XPerson target, string entry)
        {
            var response = server.HandleJson("interact", new { objectID = target.Id, plugin = "local.generations", entry });
            Assert.True(response.GetProperty("ok").GetBoolean(), response.ToString());
        }
        void Go(XPerson sim, int tileX, int tileY)
        {
            server.HandleJson("selectSim", new { objectID = sim.Id });
            int x = tileX * 16 + 8, y = tileY * 16 + 8;
            var choice = server.HandleJson("groundMenu", new { x, y, level = 1 }).GetProperty("result").EnumerateArray().First();
            server.HandleJson("groundInteract", new { x, y, level = 1, interaction = choice.GetProperty("interaction").GetInt32(), param0 = choice.GetProperty("param0").GetInt32() });
        }
        bool Idle(XPerson sim) => sim.NativeRoute == null && sim.CurrentActionRecord?.Owner == null;
        Run("rest", () => { }, () => tick > 1200);
        Run("go", () => Go(child, 15, 18), () => Idle(child));
        for (int i = 0, settled = 0; i < 1500 && settled < 60; i++)
        {
            if (i == 0) Go(adult, 13, 18);
            Step();
            settled = Idle(adult) ? settled + 1 : 0;
        }
        Run("back", () => Go(child, 12, 18), () => Idle(child));
        server.HandleJson("selectSim", new { objectID = adult.Id });
        foreach (var action in new[] { "tickle", "peekaboo", "words", "talk", "rhyme", "bottle", "diaper", "snuggle", "kiss", "toss", "walk" })
        {
            if (learned && action == "walk") continue;
            Run(action, () => Interact(child, "tend-" + action), () => child.ToddlerCarry == null);
        }
        Assert.True(failures.Length == 0, failures.ToString());
    }

    [Fact]
    public void ToddlersRollOntoTheirKneesAndTurnBeforeCrawlingOff()
    {
        using var home = new Nursery(false, false);
        var child = home.Child;
        for (var i = 0; i < 833; i++) home.Step();
        var origin = child.Position;
        var footing = new Footing(AvatarSceneGeometry.For(home.Game, home.World.ObjectRegistry!));
        foreach (var (x, y) in new[] { (0, 32), (32, 32) })
        {
            home.Until(() => child.NativeRoute == null && child.Crawl is { Sit: 1, Weight: 0 });
            Assert.True(home.World.StartDirectPositionRoute(child, new(origin.X + x, origin.Y + y, origin.Height)));
            var turned = false;
            home.Until(() =>
            {
                footing.See(home.Tick, child);
                turned |= child.AnimationPlayback?.Clip.Name.StartsWith("c2o-standing-turn", StringComparison.Ordinal) == true;
                return child.NativeRoute == null && child.Crawl is { Sit: 1, Weight: 0 };
            });
            Assert.True(turned, $"She never turned toward {x},{y}.");
        }
        Assert.Equal("", footing.Jumps());
    }
}
