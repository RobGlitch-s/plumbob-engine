using System.Globalization;
using System.Numerics;
using System.Text;
using SimsEngine.Simulation;
using SimsSimulation;
using Xunit;

namespace SimsEngine.Tests.E2E;

public sealed partial class GenerationsE2ETests
{
    private sealed class Film(Nursery home, string folder)
    {
        private const float Tick = .042f;
        private static readonly string[] Followed = ["HEAD", "L_HAND", "R_HAND", "PELVIS", "L_LEG1", "R_LEG1", "L_FOOT", "R_FOOT"];
        private readonly AvatarSceneGeometry geometry = AvatarSceneGeometry.For(home.Game, home.World.ObjectRegistry!);
        private readonly LotCamera camera = new(0, 128, 128);
        private readonly List<(int Tick, string Doing, string Clip, bool Route, float Hip, float Hands, float Head, (float Size, string Joint) Pop)> rows = [];
        private readonly List<(int Tick, short Sim, string Cue)> sounds = [];
        private readonly List<string> stills = [];
        private readonly Dictionary<string, Vector3> last = [];
        private readonly MotionWatch watch = new(home.Game, home.World);
        private Dictionary<string, Vector3> joints = [];
        private float hip;
        private int start = -1;

        internal void Roll(XPerson subject, Func<bool> done, float tail, float limit, int every, params XPerson[] cast)
        {
            Directory.CreateDirectory(folder);
            home.World.AnimationSound += (sim, sound) => { if (sound.Cue is not ("1" or "2" or "0")) sounds.Add((home.Tick, sim, sound.Cue)); };
            Vector3 centre = default, forward = default;
            Action<XPerson, SimsEngine.Formats.Skeleton, IReadOnlyList<SimsEngine.Character.BonePose>, Matrix4x4> measure = (sim, _, pose, root) =>
            {
                if (sim != subject) return;
                joints = pose.Where(bone => Followed.Contains(bone.Name)).ToDictionary(bone => bone.Name, bone => Vector3.Transform(bone.WorldTranslation, root));
                hip = pose.First(bone => bone.Name == "PELVIS").WorldTranslation.Y;
                centre = joints["PELVIS"];
                forward = Vector3.TransformNormal(Vector3.UnitZ, root);
            };
            start = home.Tick;
            var ending = -1;
            while (home.Tick - start < limit / Tick && (ending < 0 || home.Tick - ending < tail / Tick))
            {
                var partners = new[] { subject, subject.ToddlerCarry?.Actor, subject.Play?.Partner }.Concat(cast).OfType<XPerson>().Distinct().ToArray();
                if (ending < 0 && done()) ending = home.Tick;
                geometry.Posed = measure;
                var mesh = partners.Select(sim => (sim, geometry.Build(sim, sim.Position.Height, 0, (_, _) => 0, camera, updates: home.Tick, worldSpace: true))).ToArray();
                float Travel(string joint) => last.TryGetValue(joint, out var before) ? Vector3.Distance(before, joints[joint]) : 0;
                rows.Add((home.Tick, Doing(subject), subject.AnimationPlayback?.Clip.Name ?? "-", subject.NativeRoute != null, hip, (Travel("L_HAND") + Travel("R_HAND")) / 2, Travel("HEAD"), joints.Keys.Select(joint => (Travel(joint), joint)).Max()));
                foreach (var (name, place) in joints) last[name] = place;
                watch.See(home.Tick, partners);
                if ((home.Tick - start) % every == 0) Still(mesh.SelectMany(entry => entry.Item2), centre, forward);
                home.Step();
            }
            Write(subject);
        }

        private static string Doing(XPerson sim) =>
            sim.ToddlerCarry is { Playing: true } or null && (sim.Play is { Playing: true } || sim.ToddlerCarry is { Playing: true }) ? sim.AnimationPlayback?.Clip.Name ?? "-"
            : sim.Crawl is { Weight: > .5f } ? "crawling pose"
            : sim.Crawl is { Sit: > .5f, Rest: { } rest } ? rest.Clip.Name
            : sim.AnimationPlayback?.Clip.Name ?? "-";

        private void Still(IEnumerable<AvatarSceneGeometry.Part> parts, Vector3 centre, Vector3 forward)
        {
            var text = new StringBuilder(string.Create(CultureInfo.InvariantCulture, $"C {(home.Tick - start) * Tick:0.00} {centre.X} {centre.Y} {centre.Z} {forward.X} {forward.Y} {forward.Z}\n"));
            foreach (var part in parts)
            {
                var skin = Path.Combine(folder, part.TextureHash + ".bmp");
                if (!File.Exists(skin)) File.WriteAllBytes(skin, part.Encoding == "rgba" ? BitmapCodec.Write(part.Width, part.Height, part.Texture) : part.Texture);
                text.Append("T " + part.TextureHash + "\n");
                foreach (var v in part.Vertices) text.Append(string.Create(CultureInfo.InvariantCulture, $"{v.X} {v.Y} {v.Z} {v.U} {v.V}\n"));
            }
            var name = $"still-{stills.Count:000}.txt";
            stills.Add(name);
            File.WriteAllText(Path.Combine(folder, name), text.ToString());
        }

        private void Write(XPerson subject)
        {
            var text = new StringBuilder("start\tend\tlasts\tposture\ton screen\tgame clip\twalking\thip height\thand travel/s\thead travel/s\tbiggest one-tick move\tsounds\n");
            static string Posture(float height) => height < .6f ? "down" : height < 1.4f ? "low" : "up";
            for (int from = 0, i = 1; i <= rows.Count; i++)
            {
                if (i < rows.Count && rows[i].Doing == rows[from].Doing && rows[i].Route == rows[from].Route && Posture(rows[i].Hip) == Posture(rows[from].Hip)) continue;
                var beat = rows[from..i];
                var seconds = beat.Count * Tick;
                var worst = beat.MaxBy(row => row.Pop.Size);
                text.AppendLine(string.Create(CultureInfo.InvariantCulture,
                    $"{(beat[0].Tick - start) * Tick:0.00}\t{(beat[0].Tick - start) * Tick + seconds:0.00}\t{seconds:0.00}\t{Posture(beat[0].Hip)}\t{beat[0].Doing}\t{string.Join(" > ", beat.Select(row => row.Clip).Distinct())}\t{(beat[0].Route ? "yes" : "")}\t{beat.Min(row => row.Hip):0.00}-{beat.Max(row => row.Hip):0.00}\t{beat.Sum(row => row.Hands) / seconds:0.0}\t{beat.Sum(row => row.Head) / seconds:0.0}\t{worst.Pop.Size:0.00} {worst.Pop.Joint}@{(worst.Tick - start) * Tick:0.0}\t{string.Join(" ", sounds.Where(sound => sound.Sim == subject.Id && sound.Tick >= beat[0].Tick && sound.Tick <= beat[^1].Tick).Select(sound => $"{sound.Cue}@{(sound.Tick - start) * Tick:0.0}"))}"));
                from = i;
            }
            File.WriteAllText(Path.Combine(folder, "beats.tsv"), text.ToString());
            File.WriteAllText(Path.Combine(folder, "motion.txt"), watch.Report(Path.GetFileName(folder)));
        }
    }

    private static void Order(Nursery home, XObject target, string entry)
    {
        home.Server.HandleJson("selectSim", new { objectID = home.Adult.Id });
        var response = home.Server.HandleJson("interact", new { objectID = target.Id, plugin = "local.generations", entry });
        Assert.True(response.GetProperty("ok").GetBoolean(), $"{entry}: {response}");
    }

    [Fact]
    public void FilmsRequestedScenes()
    {
        var wanted = Environment.GetEnvironmentVariable("PLUMBOB_FILM") ?? "cry";
        var every = int.Parse(Environment.GetEnvironmentVariable("PLUMBOB_FILM_EVERY") ?? "6", CultureInfo.InvariantCulture);
        var target = Path.Combine(Environment.GetEnvironmentVariable("PLUMBOB_REPORT_DIR") ?? Path.GetTempPath(), "film");
        foreach (var request in wanted.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var parts = request.Split(':');
            var (kind, what, walks) = (parts[0], parts.ElementAtOrDefault(1) ?? "", parts.Contains("walks"));
            using var home = new Nursery(walks, parts.Contains("teen"));
            var film = new Film(home, Path.Combine(target, request.Replace(':', '-')));
            var child = home.Child;
            void Rest(float seconds) { for (var i = 0; i < seconds / .042f; i++) home.Step(); }
            Rest(35);
            switch (kind)
            {
                case "clip":
                {
                    var catalog = AvatarAnimations.GetCatalog(home.Game, home.World.ObjectRegistry!);
                    var adult = home.Adult;
                    var clip = catalog[what];
                    if (what.StartsWith("c2", StringComparison.OrdinalIgnoreCase)) { child.Youth = YouthStage.Child; child.Crawl = null; }
                    var actor = what.StartsWith("c2", StringComparison.OrdinalIgnoreCase) ? child : adult;
                    home.World.BeginPrimaryAnimation(actor, new AvatarAnimationPlayback(clip, false, false, actor.AnimatorMilliseconds));
                    film.Roll(actor, () => { if (actor == child) { child.Youth = YouthStage.Child; child.Crawl = null; } return actor.AnimationPlayback?.Clip.Name != what; }, 0, 20, every);
                    break;
                }
                case "need":
                {
                    var motive = (int)Enum.Parse<Motive>(what, true);
                    void Need() { foreach (var other in new[] { 5, 6, 7, 8, 9, 14, 15 }) child.Motives[other] = other == motive ? -88 : 50; }
                    home.Server.HandleJson("freeWill", new { enabled = true });
                    film.Roll(child, () => { Need(); return false; }, 0, 34, every);
                    break;
                }
                case "tend":
                    home.Server.HandleJson("selectSim", new { objectID = home.Adult.Id });
                    Assert.True(home.Server.HandleJson("interact", new { objectID = child.Id, plugin = "local.generations", entry = "tend-" + what }).GetProperty("ok").GetBoolean());
                    home.Until(() => child.ToddlerCarry is { Playing: true } or { Attached: true } or null);
                    film.Roll(child, () => child.ToddlerCarry == null, 4, 45, every, home.Adult);
                    break;
                case "nurse":
                {
                    var item = home.Buy(what switch { "chair" => HighChairGuid, "bath" => ToddlerBathGuid, "potty" => 0xec5a4001u, _ => 0xec5a2020u }, 27, 36, 16);
                    home.World.SetObjectPosition(child, new(25 * 16 + 8, 37 * 16 + 8, 1));
                    home.World.SetObjectPosition(home.Adult, new(25 * 16 + 8, 38 * 16 + 8, 1));
                    child.Motives[(int)Motive.Energy] = -55;
                    Order(home, item, what switch { "chair" or "bath" => $"nurse-{child.Id}-{home.Adult.Id}", "potty" => $"chair-{child.Id}-{home.Adult.Id}", _ => $"crib-{child.Id}-{home.Adult.Id}-0" });
                    home.Until(() => child.Crib is { Moving: true } or { Tending: true } || what == "potty" && child.ToddlerCarry is { Attached: true } or { ActionFrame: > 0 } || child.Crib == null && child.ToddlerCarry == null);
                    if (what == "wake")
                    {
                        home.Until(() => child.Crib?.Rest == 48);
                        Order(home, item, $"crib-{child.Id}-{home.Adult.Id}-1");
                        Rest(1);
                    }
                    film.Roll(child, () => what == "wake" ? child.Crib == null : child.ToddlerCarry == null && (what is "crib" ? child.Crib is null or { Rest: 48 } : child.Crib == null), 4, 45, every, home.Adult);
                    break;
                }
                case "crawl":
                {
                    var stops = new Queue<(int X, int Y)>([(0, 32), (32, 32), (32, 64), (0, 64)]);
                    var origin = child.Position;
                    home.Server.HandleJson("selectSim", new { objectID = child.Id });
                    film.Roll(child, () =>
                    {
                        if (child.NativeRoute != null || child.Crawl is not { Sit: 1, Weight: 0 } || home.Tick % 40 != 0) return false;
                        if (!stops.TryDequeue(out var stop)) return true;
                        var (x, y) = (origin.X + stop.X, origin.Y + stop.Y);
                        var here = home.Server.HandleJson("groundMenu", new { x, y, level = 1 }).GetProperty("result").EnumerateArray().First();
                        home.Server.HandleJson("groundInteract", new { x, y, level = 1, interaction = here.GetProperty("interaction").GetInt32(), param0 = here.GetProperty("param0").GetInt32() });
                        return false;
                    }, 2, 45, every);
                    break;
                }
                case "story":
                    Order(home, home.World.ObjectById(132)!, $"read-{child.Id}");
                    home.Until(() => child.Story == null || home.Adult[PersonData.Sitting] == 1 && child.NativeRoute == null);
                    film.Roll(child, () => child.Story == null, 4, 45, every, home.Adult);
                    break;
                case "toy":
                {
                    var (guid, label) = what switch
                    {
                        "sorter" => (ShapeSorterGuid, "Sort Shapes"),
                        "gym" => (BabyGymGuid, "Bat Toys"),
                        "blocks" => (BlockWagonGuid, "Stack Blocks"),
                        _ => (PushWagonGuid, walks ? "Push Wagon" : "Practice Walking")
                    };
                    if (parts.Contains("together")) label = "Play Together...";
                    Pick(home, child, home.Buy(guid, 27, 36, 1), label);
                    home.Until(() => child.Play is { Playing: true } or null);
                    film.Roll(child, () => child.Play == null, 4, 45, every, parts.Contains("together") ? [home.Adult] : []);
                    break;
                }
                default:
                    Assert.True(ToddlerPlay.Begin(home.World, child, Enum.Parse<ToddlerPlayKind>(kind, true), kind, kind == "ask" ? home.Adult : null), request);
                    film.Roll(child, () => child.Play == null, 4, 30, every);
                    break;
            }
        }
    }
}
