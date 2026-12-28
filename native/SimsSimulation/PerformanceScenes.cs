using System.Buffers.Binary;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Text.Json;
using SimsEngine.Character;
using SimsEngine.Content;
using SimsEngine.Formats;
using SimsEngine.Simulation;

namespace SimsSimulation;

internal static class PerformanceScenes
{
    internal const char Mark = AvatarAnimationClip.SceneMark;
    private const string Extension = ".scenes";
    private const double FrameMilliseconds = 1000d / 30d;
    private const int MaximumMilliseconds = 30000;
    private const string Release = "release";
    private const double EaseIn = 700, EaseOut = 600;
    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNameCaseInsensitive = true, ReadCommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true
    };
    private static readonly HashSet<string> Carried = new(StringComparer.OrdinalIgnoreCase) { "sound", "footstep", "lefthand", "righthand" };

    internal sealed record Beat(string Clip, double From = 0, double? To = null, double Speed = 1, double Blend = .3,
        bool Loop = false, bool Mute = false, string? Voice = null, Prop[]? Props = null, Reach[]? Reaches = null, bool After = false, string? Hold = null, bool Legs = false, double Stride = 0, double Travel = 0, bool Back = false, string? Cue = null, float Lean = 0, float Nod = 0, double VoiceAt = 0);

    internal sealed record Prop(string Name, double From, double To);

    internal sealed record Reach(string Hand, Touch[] Path, double In = .5, double Out = .5);

    internal sealed record Touch(double At, float[] Wrist, float[] Fingers, float[] Palm);

    private static readonly ConditionalWeakTable<ObjectRegistry, List<CharacterFile>> Included = new();

    internal static void Include(ObjectRegistry registry, string path) =>
        Included.GetOrCreateValue(registry).Add(new(Path.GetFileName(path), "", path, () => File.ReadAllBytes(path)));

    internal static IEnumerable<CharacterFile> Extra(ObjectRegistry? registry) =>
        registry is not null && Included.TryGetValue(registry, out var files) ? files : [];

    internal static string Key(ObjectRegistry? registry) => string.Concat(Extra(registry).Select(file => "\0" + file.Source));

    internal static string Name(string source, string scene) => source + Mark + scene;

    internal static float? ReleaseOf(Animation animation) => animation.Name.Contains(Mark)
        ? animation.Motions.SelectMany(motion => motion.Events).Where(item => item.Properties.Any(p => p.Name == Release))
            .Select(item => (float?)item.Time).FirstOrDefault() : null;

    internal static string Host(string name) => name.IndexOf(Mark) is > 0 and var mark ? name[..mark] : name;

    internal static Dictionary<string, AvatarAnimationClip> Clips(Dictionary<string, AvatarAnimationClip> catalog, string scene) =>
        catalog.Where(entry => entry.Key.EndsWith(Mark + scene, StringComparison.OrdinalIgnoreCase))
            .ToDictionary(entry => entry.Key[..^(scene.Length + 1)], entry => entry.Value, StringComparer.OrdinalIgnoreCase);

    private static Dictionary<string, Dictionary<string, Beat[]>> Parse(ReadOnlySpan<byte> recipe) =>
        JsonSerializer.Deserialize<Dictionary<string, Dictionary<string, Beat[]>>>(recipe, Json) ?? [];

    internal static Dictionary<string, Beat[]> Recipes(string path) =>
        Parse(File.ReadAllBytes(path)).SelectMany(scene => scene.Value.Select(role => (Name: Name(role.Key, scene.Key), role.Value)))
            .ToDictionary(role => role.Name, role => role.Value, StringComparer.OrdinalIgnoreCase);

    internal static void Add(IEnumerable<CharacterFile> files, List<AvatarAnimations.ParsedCharacterFile> parsed, CharacterSearchPath path,
        Dictionary<string, List<Animation>> animations, Dictionary<string, List<CharacterFile>> curveFiles)
    {
        foreach (var file in files.Where(file => file.Extension.Equals(Extension, StringComparison.OrdinalIgnoreCase)).DistinctBy(file => file.Source).ToArray())
        {
            Dictionary<string, Dictionary<string, Beat[]>> scenes;
            try { scenes = Parse(file.Read().Span); }
            catch (JsonException) { continue; }
            var skeletons = parsed.SelectMany(item => item.Data.Skeletons).DistinctBy(item => item.Name).ToDictionary(item => item.Name, StringComparer.OrdinalIgnoreCase);
            var sources = new Dictionary<string, Source?>(StringComparer.OrdinalIgnoreCase);
            var added = new List<Animation>();
            foreach (var (scene, roles) in scenes)
            {
                var baked = new List<(Animation Animation, Lazy<ReadOnlyMemory<byte>> Curves)>();
                foreach (var (role, beats) in roles)
                    if (Plan(Name(role, scene), role, beats) is { } clip) baked.Add(clip);
                if (baked.Count != roles.Count) continue;
                foreach (var clip in baked)
                {
                    added.Add(clip.Animation);
                    animations[clip.Animation.Name] = [clip.Animation];
                    var name = clip.Animation.CurveName + ".cfp";
                    curveFiles[name] = [new(name, file.Folder, file.Source + "::" + name, () => clip.Curves.Value)];
                }
            }
            if (added.Count > 0) parsed.Add(new(path, file, new CharacterData([], [], added)));

            Source? Find(string name)
            {
                if (sources.TryGetValue(name, out var known)) return known;
                foreach (var animation in animations.GetValueOrDefault(name) ?? [])
                    if (animation.Floats[0] > 0 && curveFiles.TryGetValue(animation.CurveName + ".cfp", out var curves))
                        return sources[name] = new(animation, new(() => Read(animation, curves)));
                return sources[name] = null;
            }

            (Animation, Lazy<ReadOnlyMemory<byte>>)? Plan(string name, string role, Beat[] beats)
            {
                var child = role.StartsWith("c2", StringComparison.OrdinalIgnoreCase);
                if (beats.Length == 0 || !skeletons.TryGetValue(child ? "child" : "adult", out var skeleton) ||
                    Find(role) is not { } host || Find(child ? "c2o-standing-loop" : "a2o-standing-loop") is not { } standing) return null;
                var clips = new Source[beats.Length];
                var starts = new double[beats.Length + 1];
                for (var i = 0; i < beats.Length; i++)
                {
                    var beat = beats[i];
                    if (Find(beat.Clip) is not { } clip || beat.Speed <= 0 || beat.From < 0 || beat.Blend < 0) return null;
                    clips[i] = clip;
                    var end = beat.To * 1000 ?? clip.Animation.Floats[0];
                    starts[i + 1] = starts[i] + Math.Max(0, end - beat.From * 1000) / beat.Speed;
                }
                var duration = Math.Round(starts[^1]);
                if (duration is < 1000 or > MaximumMilliseconds) return null;
                var frames = (int)Math.Round(duration / FrameMilliseconds) + 1;
                var events = new List<MotionEvent>();
                var release = Array.FindIndex(beats, beat => beat.After) is > 0 and var after ? starts[after] : duration;
                if (release < duration) events.Add(new((int)release, [new(Release, "1")]));
                var staged = Array.FindIndex(beats, beat => beat.Clip.Equals(role, StringComparison.OrdinalIgnoreCase));
                foreach (var item in host.Animation.Motions.SelectMany(motion => motion.Events))
                    if (item.Properties.Where(p => p.Name.Equals("xevt", StringComparison.OrdinalIgnoreCase)).ToArray() is { Length: > 0 } waits)
                        events.Add(new((int)(staged < 0 ? item.Time * release / host.Animation.Floats[0]
                            : starts[staged] + (item.Time - beats[staged].From * 1000) / beats[staged].Speed), waits));
                for (var i = 0; i < beats.Length; i++)
                {
                    var beat = beats[i];
                    foreach (var hand in new[] { "lefthand", "righthand" })
                        if (beat.Reaches is not null || HeldAt(clips[i], hand, beat.From * 1000) is not { } held) events.Add(new((int)starts[i], [new(hand, "0")]));
                        else events.Add(new((int)starts[i], [new(hand, held)]));
                    if (beat.Travel != 0) events.Add(new((int)starts[i], [new("travel", FormattableString.Invariant($"{starts[i + 1] - starts[i]:0.###}:{beat.Travel:0.#####}"))]));
                    if (beat.Cue is { Length: > 0 } cue) events.Add(new((int)starts[i], [new("cue", cue)]));
                    if (beat.Voice is { Length: > 0 } voice) events.Add(new((int)(starts[i] + beat.VoiceAt * 1000) + 1, [new("sound", voice)]));
                    foreach (var prop in beat.Props ?? [])
                    {
                        events.Add(new(At(prop.From), [new("dress", prop.Name)]));
                        events.Add(new(At(prop.To), [new("undress", prop.Name)]));
                        int At(double seconds) => (int)Math.Clamp(starts[i] + (seconds - beat.From) * 1000 / beat.Speed, 0, duration - 1);
                    }
                    var length = clips[i].Animation.Floats[0];
                    foreach (var item in clips[i].Animation.Motions.SelectMany(motion => motion.Events))
                    {
                        var carried = item.Properties.Where(p => Carried.Contains(p.Name) &&
                            !(beat.Reaches is not null && p.Name.EndsWith("hand", StringComparison.OrdinalIgnoreCase)) &&
                            !(beat.Mute && p.Name.Equals("sound", StringComparison.OrdinalIgnoreCase))).ToArray();
                        if (carried.Length == 0) continue;
                        for (var at = (double)item.Time; at < beat.From * 1000 + (starts[i + 1] - starts[i]) * beat.Speed; at += length)
                        {
                            if (at >= beat.From * 1000)
                                events.Add(new((int)(beat.Back ? starts[i + 1] - (at - beat.From * 1000) / beat.Speed : starts[i] + (at - beat.From * 1000) / beat.Speed), carried));
                            if (!beat.Loop) break;
                        }
                    }
                }
                events.Add(new((int)duration, [new("lefthand", "0"), new("righthand", "0")]));
                events.Sort((a, b) => a.Time.CompareTo(b.Time));

                var bones = skeleton.Bones;
                var moving = bones.Select((bone, index) => (bone.Name, index)).Where(item => item.Name is "ROOT" or "PELVIS").Select(item => item.index).ToArray();
                var motions = bones.Select((bone, index) => new Motion(bone.Name, frames, (float)duration,
                    [Array.IndexOf(moving, index) >= 0 ? 1 : 0, 1, Array.IndexOf(moving, index) is >= 0 and var slot ? slot * frames : -1, index * frames],
                    [], index == 0 ? events : [])).ToArray();
                return (new Animation(name, name, [(float)duration, 0f], 0, moving.Length * frames, bones.Count * frames, motions),
                    new(() => Bake(skeleton, standing, host, clips, beats, starts, frames, moving)));
            }
        }
    }

    private static string? HeldAt(Source clip, string hand, double time) => clip.Animation.Motions.SelectMany(motion => motion.Events)
        .Where(item => item.Time <= time + 100).OrderBy(item => item.Time).SelectMany(item => item.Properties)
        .Where(p => p.Name.Equals(hand, StringComparison.OrdinalIgnoreCase)).Select(p => p.Value).LastOrDefault();

    private sealed record Source(Animation Animation, Lazy<AnimationCurves> Curves);

    private static AnimationCurves Read(Animation animation, List<CharacterFile> candidates)
    {
        foreach (var candidate in candidates)
            try
            {
                return AnimationCurveFile.Read(candidate.Read(), candidate.Name, animation.TranslationCount, animation.RotationCount);
            }
            catch (ResourceFormatException) { }
        throw new InvalidDataException($"{animation.Name} has no readable curves");
    }

    private static ReadOnlyMemory<byte> Bake(Skeleton skeleton, Source standing, Source host, Source[] clips, Beat[] beats, double[] starts,
        int frames, int[] moving)
    {
        var rest = Pose.Sample(skeleton, standing.Animation, standing.Curves.Value, 0).ToArray();
        var bones = skeleton.Bones;
        var duration = Math.Round(starts[^1]);
        var translations = new float[moving.Length * frames * 3];
        var rotations = new float[bones.Count * frames * 4];
        var previous = new Quaternion[bones.Count];
        var turns = new Quaternion[(beats.Length + 1) * bones.Count];
        var feet = Enumerable.Range(0, bones.Count).Where(bone => bones[bone].Name[1..] is "_FOOT" or "_TOE0" or "_TOE01" or "_TOE02").ToArray();
        var floor = feet.Min(bone => rest[bone].WorldTranslation.Y);
        var soles = feet.Select(bone => (Bone: bone, Offset: Vector3.Transform(
            new Vector3(0, floor - rest[bone].WorldTranslation.Y, 0), Quaternion.Conjugate(rest[bone].WorldRotation)))).ToArray();
        var opening = Pose.Sample(skeleton, host.Animation, host.Curves.Value, 0, rest).ToArray();
        var closing = Pose.Sample(skeleton, host.Animation, host.Curves.Value, host.Animation.PlaybackFrameCount - 1, rest).ToArray();

        var planted = beats.Any(beat => beat.Hold is not null);
        var hips = rest.Single(bone => bone.Name == "PELVIS").WorldTranslation.Y;
        string Rests(IReadOnlyList<BonePose> pose) => pose.Single(bone => bone.Name == "PELVIS").WorldTranslation.Y < hips * .5f ? "seat" : "feet";
        var (start, finish) = (Rests(opening), Rests(closing));
        if (planted && start == "seat") opening = Raw(0, 0).ToArray();
        var shifts = new Vector3[beats.Length + 1];
        var lower = Enumerable.Range(0, bones.Count).Where(bone => bones[bone].Name is "ROOT" or "PELVIS" ||
            bones[bone].Name.Contains("LEG") || bones[bone].Name.Contains("FOOT") || bones[bone].Name.Contains("TOE")).ToArray();
        var planting = new BonePose[beats.Length][];
        if (planted)
        {
            shifts[0] = Level(Contact(opening, start) - Contact(Raw(0, 0), start));
            for (var i = 1; i < beats.Length; i++)
            {
                var before = Sample(i - 1, starts[i]);
                shifts[i] = beats[i].Hold is { } hold ? Level(Contact(before, hold) - Contact(Raw(i, starts[i]), hold)) : shifts[i - 1];
                planting[i] = beats[i - 1].Legs ? planting[i - 1] : before;
            }
            shifts[^1] = Level(Contact(closing, finish) + Moved(duration) - Contact(Sample(beats.Length - 1, duration), finish));
            Shift(closing, Moved(duration));
        }

        Vector3 Moved(double time) => new(0, 0, (float)beats.Select((beat, i) =>
            beat.Travel / AvatarSceneGeometry.FloorScale * Math.Clamp((time - starts[i]) / (starts[i + 1] - starts[i]), 0, 1)).Sum());

        static void Shift(BonePose[] pose, Vector3 by)
        {
            for (var bone = 0; bone < pose.Length; bone++)
                pose[bone] = pose[bone] with
                {
                    LocalTranslation = pose[bone].LocalTranslation + (bone == 0 ? by : Vector3.Zero),
                    WorldTranslation = pose[bone].WorldTranslation + by
                };
        }

        static Vector3 Level(Vector3 value) => value with { Y = 0 };

        Vector3 Contact(IReadOnlyList<BonePose> pose, string hold)
        {
            var spots = hold switch { "seat" => ["PELVIS"], "knees" => (string[])["L_LEG1", "R_LEG1"], "left" => ["L_FOOT"], "right" => ["R_FOOT"], _ => (string[])["L_FOOT", "R_FOOT"] };
            var sum = Vector3.Zero;
            foreach (var bone in pose) if (spots.Contains(bone.Name)) sum += bone.WorldTranslation;
            return hold is not ("knees" or "seat") ? (sum / spots.Length) with { Y = 0 } : sum / spots.Length;
        }

        BonePose[] Sample(int beat, double time)
        {
            var pose = Raw(beat, time).ToArray();
            if (!planted) return pose;
            var settling = Array.FindLastIndex(beats, item => item.Stride != 0) is >= 0 and var walk ? walk : beats.Length - 1;
            var settle = beat < settling ? 0 : beat > settling ? 1 : Smooth(Math.Clamp((time - starts[beat]) / (starts[beat + 1] - starts[beat]), 0, 1));
            var shift = shifts[beat] + settle * shifts[^1] +
                new Vector3(0, 0, (float)((time - starts[beat]) / 1000 * beats[beat].Speed * beats[beat].Stride * (beats[beat].Back ? -1 : 1)));
            if (beats[beat].Legs)
            {
                foreach (var bone in lower) pose[bone] = planting[beat][bone];
                return Pose.Sample(skeleton, standing.Animation, standing.Curves.Value, 0, pose, 0f).ToArray();
            }
            Shift(pose, shift);
            return pose;
        }

        IReadOnlyList<BonePose> Raw(int beat, double time)
        {
            var (clip, plan) = (clips[beat], beats[beat]);
            var length = clip.Animation.Floats[0];
            var at = plan.From * 1000 + (plan.Back ? starts[beat + 1] - time : time - starts[beat]) * plan.Speed;
            var count = clip.Animation.PlaybackFrameCount;
            var position = plan.Loop ? (at % length + length) % length / length * count : Math.Clamp(at / length, 0, 1) * (count - 1);
            var pose = Pose.Sample(skeleton, clip.Animation, clip.Curves.Value, position, rest, loop: plan.Loop);
            if (plan.Lean == 0 && plan.Nod == 0) return pose;
            var bent = pose.ToArray();
            for (var bone = 0; bone < bent.Length; bone++)
                if (bent[bone].Name is "SPINE" or "NECK")
                    bent[bone] = bent[bone] with { LocalRotation = Quaternion.CreateFromAxisAngle(Vector3.UnitY, bent[bone].Name == "SPINE" ? plan.Lean : plan.Nod - .4f * plan.Lean) * bent[bone].LocalRotation };
            return Pose.Sample(skeleton, standing.Animation, standing.Curves.Value, 0, bent, 0f).ToArray();
        }

        static float Smooth(double amount) => (float)(amount * amount * (3 - 2 * amount));

        float Sole(IReadOnlyList<BonePose> pose) => soles.Min(sole =>
            pose[sole.Bone].WorldTranslation.Y + Vector3.Transform(sole.Offset, pose[sole.Bone].WorldRotation).Y);

        void Mix(BonePose[] pose, IReadOnlyList<BonePose> next, float amount, int slot, string? hold = null)
        {
            var spot = hold is null || !planted ? Vector3.Zero : Vector3.Lerp(Contact(pose, hold), Contact(next, hold), amount);
            var ground = float.Lerp(Sole(pose), Sole(next), amount);
            for (var bone = 0; bone < pose.Length; bone++)
                pose[bone] = pose[bone] with
                {
                    LocalTranslation = Vector3.Lerp(pose[bone].LocalTranslation, next[bone].LocalTranslation, amount),
                    LocalRotation = Turn(pose[bone].LocalRotation, next[bone].LocalRotation, amount, ref turns[slot * bones.Count + bone])
                };
            Stand();
            pose[0] = pose[0] with { LocalTranslation = pose[0].LocalTranslation + new Vector3(0, ground - Sole(pose), 0) };
            Stand();
            if (hold is null || !planted) return;
            pose[0] = pose[0] with { LocalTranslation = pose[0].LocalTranslation + spot - Contact(pose, hold) };
            Stand();
            pose[0] = pose[0] with { LocalTranslation = pose[0].LocalTranslation + new Vector3(0, Math.Max(0, ground - Sole(pose)), 0) };
            Stand();

            void Stand() => Pose.Sample(skeleton, standing.Animation, standing.Curves.Value, 0, pose.ToArray(), 0f).ToArray().CopyTo(pose, 0);
        }

        void Place(BonePose[] pose, Reach reach, double time, Vector3 moved)
        {
            var path = reach.Path;
            var weight = Smooth(Math.Clamp(Math.Min((time - path[0].At) / reach.In + 1, (path[^1].At - time) / reach.Out + 1), 0, 1));
            if (weight <= 0) return;
            var next = Math.Max(Array.FindIndex(path, touch => touch.At > time), 0);
            var (from, to) = time >= path[^1].At ? (path[^1], path[^1]) : (path[Math.Max(next - 1, 0)], path[next]);
            var along = to.At > from.At ? Smooth(Math.Clamp((time - from.At) / (to.At - from.At), 0, 1)) : 0;
            var side = reach.Hand[..1].ToUpperInvariant();
            int Bone(string name) => Array.FindIndex(pose, bone => bone.Name == side + "_" + name);
            var foot = reach.Hand.EndsWith("foot", StringComparison.OrdinalIgnoreCase);
            var (shoulder, elbow, wrist) = foot ? (Bone("LEG"), Bone("LEG1"), Bone("FOOT")) : (Bone("ARM1"), Bone("ARM2"), Bone("HAND"));
            var start = pose[shoulder].WorldTranslation;
            var upper = Vector3.Distance(start, pose[elbow].WorldTranslation);
            var lower = Vector3.Distance(pose[elbow].WorldTranslation, pose[wrist].WorldTranslation);
            var target = Vector3.Lerp(pose[wrist].WorldTranslation, Vector3.Lerp(Point(from.Wrist), Point(to.Wrist), along) + moved, weight);
            var length = Math.Clamp(Vector3.Distance(start, target), Math.Abs(upper - lower) + .05f, (upper + lower) * .995f);
            var direction = Vector3.Normalize(target - start);
            target = start + direction * length;
            var middle = (upper * upper - lower * lower + length * length) / (2 * length);
            var bend = Vector3.Lerp(pose[elbow].WorldTranslation - start, foot ? new Vector3(0, direction.Z, -direction.Y) : new Vector3(side == "R" ? .7f : -.7f, -.7f, -.1f), weight);
            bend = Vector3.Normalize(bend - direction * Vector3.Dot(bend, direction));
            var joint = start + direction * middle + bend * MathF.Sqrt(Math.Max(0, upper * upper - middle * middle));
            var turned = foot ? default : Quaternion.Slerp(pose[wrist].WorldRotation, Quaternion.Slerp(Facing(from), Facing(to), along), weight);
            Aim(shoulder, elbow, joint);
            if (foot) Aim(elbow, wrist, pose[elbow].WorldTranslation + Vector3.UnitZ);
            Aim(elbow, wrist, target);
            if (!foot) Turned(wrist, turned);

            static Vector3 Point(float[] value) => new(value[0], value[1], value[2]);

            static Quaternion Facing(Touch touch)
            {
                var x = Vector3.Normalize(Point(touch.Fingers));
                var z = Point(touch.Palm);
                z = Vector3.Normalize(z - x * Vector3.Dot(z, x));
                var y = Vector3.Cross(z, x);
                return Quaternion.CreateFromRotationMatrix(new(x.X, x.Y, x.Z, 0, y.X, y.Y, y.Z, 0, z.X, z.Y, z.Z, 0, 0, 0, 0, 1));
            }

            void Aim(int bone, int end, Vector3 toward)
            {
                var old = Vector3.Normalize(pose[end].WorldTranslation - pose[bone].WorldTranslation);
                var aim = Vector3.Normalize(toward - pose[bone].WorldTranslation);
                var axis = Vector3.Cross(old, aim);
                if (axis.LengthSquared() < 1e-10f) return;
                var turn = Quaternion.CreateFromAxisAngle(Vector3.Normalize(axis), MathF.Acos(Math.Clamp(Vector3.Dot(old, aim), -1, 1)));
                Turned(bone, turn * pose[bone].WorldRotation);
            }

            void Turned(int bone, Quaternion world)
            {
                var parent = Array.FindIndex(pose, item => item.Name == pose[bone].Parent);
                pose[bone] = pose[bone] with { LocalRotation = Quaternion.Normalize(Quaternion.Conjugate(world) * pose[parent].WorldRotation) };
                Pose.Sample(skeleton, standing.Animation, standing.Curves.Value, 0, pose.ToArray(), 0f).ToArray().CopyTo(pose, 0);
            }
        }

        for (var frame = 0; frame < frames; frame++)
        {
            var time = duration * frame / (frames - 1);
            var pose = Sample(0, time).ToArray();
            for (var i = 1; i < beats.Length && time > starts[i] - beats[i].Blend * 500; i++)
            {
                var span = beats[i].Blend * 1000;
                var amount = span <= 0 ? 1f : (float)Math.Clamp((time - starts[i]) / span + .5, 0, 1);
                amount = Smooth(amount);
                Mix(pose, Sample(i, time), amount, i, beats[i].Hold);
            }
            for (var i = 0; i < beats.Length; i++)
                foreach (var reach in beats[i].Reaches ?? []) Place(pose, reach, (time - starts[i]) / 1000, Moved(time));
            if (time < EaseIn) Mix(pose, opening, Smooth(1 - time / EaseIn), 0, start);
            if (time > duration - EaseOut) Mix(pose, closing, Smooth(1 - (duration - time) / EaseOut), beats.Length, finish);
            Shift(pose, -Moved(time));
            for (var bone = 0; bone < pose.Length; bone++)
            {
                var rotation = Quaternion.Normalize(pose[bone].LocalRotation);
                if (frame > 0 && Quaternion.Dot(previous[bone], rotation) < 0) rotation = -rotation;
                previous[bone] = rotation;
                new Vector4(rotation.X, rotation.Y, rotation.Z, rotation.W).CopyTo(rotations.AsSpan((bone * frames + frame) * 4));
            }
            for (var index = 0; index < moving.Length; index++)
                pose[moving[index]].LocalTranslation.CopyTo(translations.AsSpan((index * frames + frame) * 3));
        }
        return Encode(new AnimationCurves(translations, rotations));
    }

    private static Quaternion Turn(Quaternion from, Quaternion to, float amount, ref Quaternion last)
    {
        var turn = Quaternion.Normalize(Quaternion.Conjugate(from) * to);
        if (last == default ? turn.W < 0 : Quaternion.Dot(last, turn) < 0) turn = -turn;
        last = turn;
        var half = MathF.Acos(Math.Clamp(turn.W, -1f, 1f));
        var sine = MathF.Sin(half);
        if (sine < 1e-4f) return amount < .5f ? from : to;
        var part = MathF.Sin(half * amount) / sine;
        return from * new Quaternion(turn.X * part, turn.Y * part, turn.Z * part, MathF.Cos(half * amount));
    }

    private static byte[] Encode(AnimationCurves curves)
    {
        using var output = new MemoryStream();
        Channels(curves.Translations, 3);
        Channels(curves.Rotations, 4);
        return output.ToArray();

        void Channels(float[] values, int stride)
        {
            Span<byte> code = stackalloc byte[5];
            code[0] = 0xFF;
            for (var channel = 0; channel < stride; channel++)
                for (var index = channel; index < values.Length; index += stride)
                {
                    BinaryPrimitives.WriteSingleLittleEndian(code[1..], values[index]);
                    output.Write(code);
                }
        }
    }
}
