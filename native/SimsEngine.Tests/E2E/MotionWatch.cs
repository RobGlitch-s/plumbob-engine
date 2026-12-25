using System.Globalization;
using System.Numerics;
using SimsEngine.Character;
using SimsEngine.Formats;
using SimsEngine.Simulation;
using SimsSimulation;

namespace SimsEngine.Tests.E2E;

internal sealed class MotionWatch
{
    internal const float Jump = .5f, Speed = .9f, Slide = .05f, Sink = .15f, Press = 1.1f, Contact = .5f, Twitch = .12f, Settled = .12f, Frozen = 1.5f;
    private const int Brief = 4;
    private const float Margin = 1.12f;
    private const string Turn = "-standing-turn-";
    private const float Unit = 3f;

    internal sealed record Finding(string Kind, int Tick, string Sim, string Part, float Amount, float Limit, string Clip)
    {
        public bool Ours => Clip.Contains(PerformanceScenes.Mark);
        public bool Bad => Ours && Amount > Limit;
        public override string ToString() => string.Create(CultureInfo.InvariantCulture,
            $"{(Bad ? "FIX" : Ours ? "ok" : "game"),-5}{Kind,-7}{Tick * .042f,7:0.00}s  {Sim,-6}{Part,-22}{Amount,5:0.00} / {Limit:0.00}  {Clip}");
    }

    private readonly record struct Limb(string Name, string From, string To, string Group);
    private sealed class Track
    {
        public readonly Dictionary<string, Vector3> Body = [];
        public readonly Dictionary<string, float> Thickness = [];
        public Dictionary<string, Vector3> Last = [];
        public Vector3 Root;
        public float Floor, Lowest;
        public string Clip = "", Handover = "", Held = "", HeldBefore = "";
        public int HeldSince = -Brief, StillSince;
        public Dictionary<string, Vector3> Still = [];
        public readonly Queue<Dictionary<string, Vector3>> Trail = new();
    }

    private static readonly string[] Joints = ["L_FOOT", "R_FOOT", "L_HAND", "R_HAND", "HEAD"];
    private const string Face = "FACE";
    private static readonly Limb[] Limbs =
    [
        new("left hand", "L_HAND", "L_HAND", "arm"), new("right hand", "R_HAND", "R_HAND", "arm"),
        new("left forearm", "L_ARM2", "L_HAND", "arm"), new("right forearm", "R_ARM2", "R_HAND", "arm"),
        new("head", "HEAD", "HEAD", "core"), new("chest", "SPINE1", "NECK", "core"), new("belly", "PELVIS", "SPINE1", "core"),
        new("left thigh", "L_LEG", "L_LEG1", "leg"), new("right thigh", "R_LEG", "R_LEG1", "leg"),
        new("left shin", "L_LEG1", "L_FOOT", "leg"), new("right shin", "R_LEG1", "R_FOOT", "leg")
    ];

    private readonly AvatarSceneGeometry geometry;
    private readonly Dictionary<string, PerformanceScenes.Beat[]> recipes;
    private readonly Dictionary<(XPerson Sim, string Clip), Dictionary<(string Kind, string Part), float>> originals = [];
    private readonly LotCamera camera = new(0, 128, 128);
    private readonly Dictionary<XPerson, Track> tracks = [];
    private readonly Dictionary<(string Kind, string Sim, string Part, string Clip), Finding> worst = [];
    internal IReadOnlyCollection<Finding> Findings => worst.Values;
    internal IReadOnlyDictionary<string, PerformanceScenes.Beat[]> Recipes => recipes;

    internal string Report(string title)
    {
        var bad = worst.Values.Where(finding => finding.Bad).OrderBy(finding => finding.Tick).ToArray();
        var close = worst.Values.Where(finding => finding is { Ours: true, Bad: false }).GroupBy(finding => finding.Kind)
            .Select(group => group.MaxBy(finding => finding.Amount / finding.Limit)!);
        return $"{(bad.Length == 0 ? "PASS" : "FAIL")}  {title}\n  " + string.Join("\n  ", bad.Concat(close)) + "\n";
    }

    internal MotionWatch(string game, SimulationWorld world)
    {
        geometry = AvatarSceneGeometry.For(game, world.ObjectRegistry!);
        recipes = PerformanceScenes.Recipes(PerformanceSceneTests.Recipe);
    }

    internal float Between(XPerson first, string part, XPerson second, string other) =>
        Vector3.Distance(tracks[first].Body[part], tracks[second].Body[other]);

    internal void See(int tick, IReadOnlyList<XPerson> sims)
    {
        foreach (var sim in sims)
        {
            if (!tracks.TryGetValue(sim, out var track)) tracks[sim] = track = new();
            var clip = sim.AnimationPlayback?.Clip.Name ?? "standing";
            if (clip != track.Clip) (track.Handover, track.Clip) = ($"{track.Clip} > {clip}", clip);
            var held = $"{sim[PersonData.HandGestureLeft]}/{sim[PersonData.HandGestureRight]} " + string.Join(",", sim.TransientExtraParts.Select(part => part.Appearance));
            if (held != track.Held)
            {
                if (tick - track.HeldSince < Brief && held == track.HeldBefore)
                    Note(new("flash", tick, Who(sim), "hand or prop", (Brief - tick + track.HeldSince) * .042f, 0, clip));
                (track.HeldBefore, track.Held, track.HeldSince) = (track.Held, held, tick);
            }
            foreach (var alpha in new[] { 0f, .5f, .999f })
            {
                Draw(sim, track, tick, alpha);
                if (alpha > 0) Twitches(sim, track, tick, clip);
                if (alpha == .5f) continue;
                if (track.Last.Count > 0)
                    foreach (var joint in Joints)
                        Note(alpha == 0 ? new("jump", tick, Who(sim), joint, Vector3.Distance(track.Last[joint], track.Body[joint]), AsOriginal("jump", sim, joint, track.Handover, Math.Max(Jump, StartingATurn(track.Handover))), track.Handover)
                            : new("speed", tick, Who(sim), joint, Vector3.Distance(track.Last[joint], track.Body[joint]), Limit(sim, clip, "speed", joint, Speed), clip));
                track.Last = new(track.Body);
            }
            if (track.Still.Count == 0 || !clip.Contains(AvatarAnimationClip.SceneMark) || clip.Contains("-sit-") ||
                Joints.Append(Face).Any(joint => Vector3.Distance(track.Still[joint], track.Body[joint]) > Settled))
                (track.Still, track.StillSince) = (new(track.Body), tick);
            else Note(new("frozen", tick, Who(sim), "whole body", (tick - track.StillSince) * .042f, Frozen, clip));
            Note(new("floor", tick, Who(sim), "sole", track.Floor - track.Lowest, AsOriginal("floor", sim, "sole", clip, Limit(sim, clip, "floor", "sole", Sink)), clip));
        }
        for (var a = 0; a < sims.Count; a++)
        for (var b = a; b < sims.Count; b++)
            Overlaps(tick, sims[a], sims[b]);
    }

    private void Twitches(XPerson sim, Track track, int tick, string clip)
    {
        track.Trail.Enqueue(new(track.Body));
        if (track.Trail.Count > 5) track.Trail.Dequeue();
        if (track.Trail.ToArray() is not [var first, _, var middle, _, var third] || sim.NativeRoute is not null) return;
        foreach (var joint in Joints)
            Note(new("twitch", tick, Who(sim), joint, Jerk(first[joint], middle[joint], third[joint]), Limit(sim, clip, "twitch", joint, Twitch), clip));
    }

    private static float Jerk(Vector3 first, Vector3 middle, Vector3 third) =>
        Math.Max(0, Math.Min(Vector3.Distance(first, middle), Vector3.Distance(middle, third)) - Vector3.Distance(first, third));

    private static string Who(XPerson sim) => PersonAgeCategory.IsChild(sim) ? "child" : "adult";

    private float Limit(XPerson sim, string clip, string kind, string part, float floor) =>
        Math.Max(floor, Originals(sim, clip).GetValueOrDefault((kind, part)) * Margin);

    private Dictionary<(string Kind, string Part), float> Originals(XPerson sim, string clip)
    {
        if (originals.TryGetValue((sim, clip), out var known)) return known;
        var peaks = originals[(sim, clip)] = [];
        if (!recipes.TryGetValue(clip, out var beats)) return peaks;
        var track = tracks[sim];
        foreach (var beat in beats)
        {
            var source = geometry.ResolveAnimation(beat.Clip)!;
            var frames = source.Animation.PlaybackFrameCount;
            var length = source.Animation.Floats[0];
            for (var offset = 0; offset < 42; offset += 2)
            {
                var last = new Dictionary<string, Vector3>();
                var earlier = new Dictionary<string, Vector3>();
                for (var time = (double)offset; time < length * (beat.Loop ? 1.5 : 1); time += 42 * Math.Max(1, beat.Speed))
                {
                    var body = new Dictionary<string, Vector3>();
                    var lowest = Pose(sim, body, out _, 0, 1, skeleton => SimsEngine.Character.Pose.Sample(skeleton, source.Animation, source.Curves, beat.Loop ? time / length % 1 * frames : time / length * (frames - 1), loop: beat.Loop));
                    Peak("floor", "sole", track.Floor - lowest);
                    foreach (var joint in Joints) if (last.Count > 0) Peak("speed", joint, Vector3.Distance(last[joint], body[joint]));
                    foreach (var (part, share) in Pressed(track, body, track, body, true)) Peak("self", part, share);
                    if (earlier.Count > 0) foreach (var joint in Joints) Peak("twitch", joint, Jerk(earlier[joint], last[joint], body[joint]));
                    (earlier, last) = (last, body);
                }
            }
        }
        return peaks;

        void Peak(string kind, string part, float amount) => peaks[(kind, part)] = Math.Max(amount, peaks.GetValueOrDefault((kind, part)));
    }

    private float AsOriginal(string kind, XPerson sim, string part, string clip, float limit) =>
        worst.TryGetValue((kind, Who(sim), part, string.Join(" > ", clip.Split(" > ").Select(PerformanceScenes.Host))), out var original)
            ? Math.Max(limit, original.Amount * Margin) : limit;

    private float StartingATurn(string handover) => !handover.Split(" > ")[^1].Contains(Turn) ? 0 :
        worst.Values.Where(found => found is { Kind: "jump", Ours: false } && found.Clip.Split(" > ")[^1].Contains(Turn))
            .Select(found => found.Amount * Margin).DefaultIfEmpty().Max();

    private void Note(Finding found)
    {
        var key = (found.Kind, found.Sim, found.Part, found.Clip);
        if (!worst.TryGetValue(key, out var known) || known.Amount < found.Amount) worst[key] = found;
    }

    private float Pose(XPerson sim, Dictionary<string, Vector3> body, out Vector3 root, float alpha, int tick,
        Func<Skeleton, IReadOnlyList<BonePose>>? pose, List<Vector3>? points = null)
    {
        var place = Vector3.Zero;
        body.Clear();
        geometry.Posed = (person, _, bones, matrix) =>
        {
            if (person != sim) return;
            foreach (var bone in bones) body[bone.Name] = Vector3.Transform(bone.WorldTranslation, matrix) * Unit;
            var head = bones.First(bone => bone.Name == "HEAD");
            body[Face] = Vector3.Transform(head.WorldTranslation + Vector3.Transform(new Vector3(.4f), head.WorldRotation), matrix) * Unit;
            place = matrix.Translation * Unit;
        };
        IReadOnlyList<AvatarSceneGeometry.Part> parts;
        try { parts = geometry.Build(sim, sim.Position.Height, 0, (_, _) => 0, camera, subTickAlpha: alpha, updates: tick, worldSpace: true, studioPose: pose); }
        finally { geometry.Posed = null; }
        root = place;
        var lowest = float.MaxValue;
        foreach (var part in parts)
        foreach (var vertex in part.Vertices)
        {
            lowest = Math.Min(lowest, vertex.Y * Unit);
            points?.Add(new Vector3(vertex.X, vertex.Y, vertex.Z) * Unit);
        }
        return lowest;
    }

    private void Draw(XPerson sim, Track track, int tick, float alpha)
    {
        var points = track.Thickness.Count == 0 ? new List<Vector3>() : null;
        track.Lowest = Pose(sim, track.Body, out var root, alpha, tick + 1, null, points);
        if (alpha > 0 && sim.NativeRoute is null && track.Last.Count > 0)
            Note(new("slide", tick, Who(sim), "whole body", Vector2.Distance(new(root.X, root.Z), new(track.Root.X, track.Root.Z)), Slide, track.Clip));
        track.Root = root;
        if (points is null) return;
        track.Floor = track.Lowest;
        foreach (var group in points.GroupBy(point => Limbs.MinBy(limb => Distance(point, point, track.Body[limb.From], track.Body[limb.To]))))
        {
            var spread = group.Select(point => Distance(point, point, track.Body[group.Key.From], track.Body[group.Key.To])).Order().ToArray();
            track.Thickness[group.Key.Name] = spread[spread.Length / 2];
        }
    }

    private void Overlaps(int tick, XPerson first, XPerson second)
    {
        var (a, b) = (tracks[first], tracks[second]);
        var alone = first == second;
        foreach (var (part, share) in Pressed(a, a.Body, b, b.Body, alone))
            Note(new(alone ? "self" : "touch", tick, alone ? Who(first) : $"{Who(first)[0]}+{Who(second)[0]}", part, share,
                alone ? Limit(first, a.Clip, "self", part, Press) : Contact, alone ? a.Clip : $"{a.Clip} & {b.Clip}"));
    }

    private static IEnumerable<(string Part, float Share)> Pressed(Track a, Dictionary<string, Vector3> first, Track b,
        Dictionary<string, Vector3> second, bool alone)
    {
        foreach (var limb in Limbs)
        foreach (var other in Limbs)
        {
            if (alone ? limb.Group != "arm" || other.Group != "core" : limb.Group != "core" && other.Group != "core") continue;
            if (!a.Thickness.TryGetValue(limb.Name, out var thick) || !b.Thickness.TryGetValue(other.Name, out var broad)) continue;
            var depth = thick + broad - Distance(first[limb.From], first[limb.To], second[other.From], second[other.To]);
            if (depth > 0) yield return ($"{limb.Name} in {other.Name}", depth / Math.Min(thick * 2, broad * 2));
        }
    }

    private static float Distance(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
    {
        var (u, v, w) = (b - a, d - c, a - c);
        float uu = u.LengthSquared(), vv = v.LengthSquared(), uv = Vector3.Dot(u, v), uw = Vector3.Dot(u, w), vw = Vector3.Dot(v, w);
        var span = uu * vv - uv * uv;
        var s = uu < 1e-6f ? 0 : span < 1e-6f ? 0 : Math.Clamp((uv * vw - vv * uw) / span, 0, 1);
        var t = vv < 1e-6f ? 0 : Math.Clamp((uv * s + vw) / vv, 0, 1);
        if (uu >= 1e-6f) s = Math.Clamp((uv * t - uw) / uu, 0, 1);
        return Vector3.Distance(a + u * s, c + v * t);
    }
}
