using System.Numerics;
using SimsEngine.Character;
using SimsEngine.Content;
using SimsEngine.Formats;
using SimsEngine.Simulation;
using MeshPart = SimsSimulation.AvatarSceneGeometry.Part;

namespace SimsSimulation;

internal sealed class FarewellStage(AvatarSceneGeometry geometry, AvatarAnimations.SharedCharacterIndex index, bool doorOnly, XPerson elder, XPerson grim, string skin, IReadOnlyList<XPerson> witnesses)
{
    internal XPerson Elder => elder;
    internal XPerson Grim => grim;
    internal bool Alone { get; set; } = witnesses.Count == 0;
    internal bool Inside(bool lead) => StartZ-Travel(time,lead) < ParadiseDoor.Threshold;
    internal double Seconds => doorOnly ? 9 : Alone ? 29.3 - Skip : 29.3;

    private readonly record struct Cue(string Clip, float Start, float Rate = 1, float Enter = .42f, float Leave = .42f, bool Planted = false,
        float From = 0, float To = 0);

    private const float ShakeStart = 2.45f, ShakeRate = .85f, ShakeFrom = 1.2f, ShakeTo = 5.1f;
    private const float RitualStart = 9.75f;
    private const float RiseStart = 11.35f;
    private const float GrimStep = 21.3f, ElderStep = 21.8f, Pace = 1.08f, Closing = .465f;
    private const float SpinStart = 7.85f;
    private const float Lean = OldAgeFarewell.Lean, ApproachEnd = 2.36f, StepBack = 6.95f;
    private const float SkipFrom = 18.6f, Skip = 1.4f;

    private static readonly Cue[] GrimScript = [
        new("a2a-handshaker", ShakeStart, ShakeRate, .85f, .6f, true, ShakeFrom, ShakeTo),
        new("a2o-reaper-ritual-start", RitualStart),
        new("a2o-reaper-ritual-loop1", RitualStart + .6f, Enter: 0),
        new("a2o-reaper-ritual-stop", RitualStart + 4.05f, Enter: 0),
        new("a2o-soc-greet-bow1", 15.55f)];

    private Cue[] ElderScript => Alone
        ? [.. Arrival, new("a2o-snowman-standback-admire-stop", 14.95f, 1.5f, 0),
            new("a2o-soc-greet-bow1", 16.35f)]
        : [.. Arrival, new("a2o-snowman-standback-admire-stop", 14.95f, 1.5f, 0),
            new("a2o-npcvaccost-wave-rhand", 16.5f, 1.4f)];

    private static readonly Cue[] Arrival = [
        new("a2a-handshakee", ShakeStart + .1f, ShakeRate, .85f, .6f, false, ShakeFrom, ShakeTo),
        new("a2o-clotheschange", SpinStart, 1, .2f, .3f),
        new("a2o-mirror-admire-self-approve", 9.8f, 1.7f),
        new("a2o-snowman-standback-admire-start", 13.25f, 1.5f, .35f)];

    private static Cue[] Mourning(int slot, bool child)
    {
        var late = slot * .23f;
        if (child) return [
            new("c2a-playfight-stop-cry-sniffle", 1.7f + late), new("c2o-cake-react-gawk", 11.3f + late * .5f),
            new("c2c-goodbye-byebye", 17.2f + late * .3f), new("c2a-playfight-stop-cry-sniffle", 21.6f + late * .4f)];
        Cue first = slot switch
        {
            0 => new("a2o-clown-weep-big", 1.35f),
            1 => new("a2o-bear-mourn", 1.8f),
            2 => new("a2o-pupsad-whyme", 1.6f),
            3 => new("a2o-soc-puppet-fight-cry", 1.4f),
            4 => new("a2o-clown-picture-weep", 1.9f),
            _ => new("a2o-tv1-watchcry-stand", 2.6f)
        };
        return (slot % 3) switch
        {
            0 => [first, new("a2a-palmreadee-reaction-horror", 11.5f + late * .4f),
                new("a2o-soc-romance-blowkiss", 17.3f + late * .2f), new("a2o-pupsad-whyme", 21.3f + late * .4f)],
            1 => [first, new("a2c-showoff-handstand-reaction-good", 11.3f + late * .4f),
                new("a2o-npcvaccost-wave-rhand", 17.1f + late * .2f), new("a2o-clown-weep-big", 21.7f + late * .3f)],
            _ => [first, new("a2a-palmreader-reaction-horror", 11.4f + late * .4f),
                new("a2a-goodbye-byebye", 17.4f + late * .2f), new("a2o-bear-mourn", 21.5f + late * .3f)]
        };
    }

    private static readonly string[] Resting = [.. from move in new[] { "breathe", "look", "breathe", "fidget" }
        from part in "abcd" select $"a2o-idle-neutral-rstand-{move}-1{part}"];

    private (string Name, float Phase) Rest(float at)
    {
        float Seconds(string name) => Clip(name).Animation.PlaybackFrameCount / 30f;
        at %= Resting.Sum(Seconds);
        foreach (var name in Resting)
        {
            var length = Seconds(name);
            if (at < length) return (name, at / length);
            at -= length;
        }
        return (Resting[^1], 1);
    }

    private AvatarSceneGeometry.AnimationSource Clip(string name) =>
        geometry.ResolveAnimation(name) ?? throw new InvalidDataException($"Missing installed animation {name}");

    private readonly Dictionary<XPerson, int> audience = witnesses.Select((person, slot) => (person, slot))
        .ToDictionary(item => item.person, item => item.slot);

    private static (float X, float Z) Seat(int slot) => OldAgeFarewell.Seat(slot);

    private const float Gap = .56f;
    private static float Facing(int slot)
    {
        var (x,z) = Seat(slot);
        return slot < 2 ? -MathF.PI / 2 : MathF.Atan2(Gap - x, StartZ - z);
    }
    private const float StartZ = .74f;
    private const float Stride = 1.4f;
    private readonly HashSet<int> hidden = [];
    private readonly ParadiseDoor door = new();
    internal static XPerson StandInReaper()
    {
        var grim = new XPerson(2, new short[XObject.DefinitionCount])
        {
            SavedCharacter = new PersonCharacter(0, 0, [
                ("ReaperMSkn_grim.apr", "BODY=ReaperMSkn_grim"), ("", ""),
                ("HMLO.apr", "HAND=_GUAO_Grim"), ("HMRO.apr", "HAND=_GUAO_Grim"),
                ("C_Grim.apr", "HEAD-HEAD=C_Grim")], [], ["", "", ""], 3, new float[9])
        };
        grim[PersonData.PersonAge] = 27;
        return grim;
    }

    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<OldAgeFarewell, FarewellStage> stages = [];

    internal static FarewellStage For(OldAgeFarewell scene, string game, ObjectRegistry registry) => stages.GetValue(scene, _ =>
        new(AvatarSceneGeometry.For(game, registry), AvatarAnimations.GetSharedIndex(game, registry), false, scene.Elder, StandInReaper(),
            scene.Elder[PersonData.SkinColor] switch { 2 => "drk", 3 => "med", _ => "lgt" }, []));

    internal (MeshPart Mesh, short Id)[] Frame(OldAgeFarewell scene, float ahead)
    {
        var walk = Vector2.Distance(scene.ElderStart, new(Gap, StartZ)) / OldAgeFarewell.WalkSpeed;
        ElderWalk = new(scene.ElderStart, scene.ElderStartFacing, Gap, walk);
        if (scene.Started) GrimWalk = new(scene.ReaperStart, scene.ReaperStartFacing, Lean - Gap, ApproachEnd);
        Alone = scene.Alone;
        GrimHere = scene.Reaper is { } reaper && scene.Draws(reaper);
        Sinking = scene.Reprieved ? (int)((2.1f - scene.Closing) * 30) : int.MaxValue;
        var (moment, waited) = At(scene, ahead);
        return Frame(moment, waited);
    }

    private static (float Moment, float Waited) At(OldAgeFarewell scene, float ahead) =>
        (MathF.Max(-100, scene.Paused || scene.Reprieved ? scene.Time : scene.Time + ahead), scene.Clock + ahead);

    internal readonly record struct Approach(Vector2 From, float Facing, float Mark, float End)
    {
        internal float Distance { get; } = Vector2.Distance(From, new(Mark, StartZ));
        internal float Seconds => Distance < .05f ? 0 : Distance / OldAgeFarewell.WalkSpeed;
        internal float Start => End - Seconds;

        internal float Covered(float t) => Seconds == 0 ? 0 : OldAgeFarewell.WalkSpeed *
            (Accelerate(t - Start, OldAgeFarewell.WalkRamp) - Accelerate(t - End, OldAgeFarewell.WalkRamp));

        internal float Stepping(float t) => Seconds == 0 ? 0 : Ease((t - Start) / .23f) * Ease((End + .3f - t) / .3f);

        internal (Vector2 At, float Direction) Locate(float t, float rest)
        {
            var mark = new Vector2(Mark, StartZ);
            if (Seconds == 0) return (mark, Turned(Facing, rest, Ease((t - End) / .5f)));
            var heading = AvatarDirection.Toward(mark.Y - From.Y, mark.X - From.X);
            var direction = Turned(Facing, heading, Ease((t - Start) / .3f));
            return (Vector2.Lerp(From, mark, Covered(t) / Distance), Turned(direction, rest, Ease((t - End + .2f) / .4f)));
        }

        private static float Turned(float from, float to, float amount) =>
            from + AvatarDirection.ShortestDelta(from, to) * amount;
    }

    internal Approach GrimWalk { get; set; } = new(new(-Gap - 1.59f, StartZ), 4, Lean - Gap, ApproachEnd);
    internal Approach ElderWalk { get; set; } = new(new(Gap, StartZ), 0, Gap, 0);
    private readonly PersonCharacter vacation = Beachwear(elder, skin);
    private MeshPart? originalBody, vacationBody;
    private Matrix4x4 headTransform;
    private MeshPart? strawHat;

    private MeshPart FitHat(IEnumerable<MeshPart> parts)
    {
        Matrix4x4.Invert(headTransform, out var local);
        var points = parts.SelectMany(part => part.Vertices).Select(v => Vector3.Transform(new Vector3(v.X, v.Y, v.Z), local))
            .Where(v => v.Length() < .8f).ToArray();
        var top = points.Max(v => v.X);
        return SunHat.Build(points.Where(v => v.X > top - .27f).ToArray(), elder[PersonData.Gender] == 1, name =>
            BitmapCodec.Read((index.Textures.Find(name) ?? throw new InvalidDataException($"Missing {name}")).Read().ToArray()));
    }
    private float time, clock, held;
    private const float FamilyTurn = 2;
    private float FaceFamily => Alone ? 0 : (time - 15.75f) / .95f;
    private float ReturnToDoor => Alone ? 0 : (time - 19.5f) / .9f;

    private static PersonCharacter Beachwear(XPerson sim, string skin)
    {
        var parts = (sim.PresentationCharacter ?? sim.SavedCharacter)!.Parts.ToArray();
        parts[0] = sim[PersonData.Gender] == 1
            ? ("B024FAFit_uber.apr", $"BODY=B024FAFit{skin}_srong")
            : ("B011MAFit_01.apr", $"BODY=B011MAFit{skin}_beachguy2");
        return sim.SavedCharacter! with { Parts = parts };
    }

    internal bool GrimHere { get; set; } = true;
    internal int DoorStage { get; private set; }
    internal int Sinking { get; set; } = int.MaxValue;

    internal bool Hidden(int index) => hidden.Contains(index);

    private static float Ease(float t)
    {
        t = Math.Clamp(t, 0, 1);
        return t * t * (3 - 2 * t);
    }

    internal (MeshPart Mesh, short Id)[] Frame(float elapsed)
    {
        clock = elapsed;
        time = !doorOnly && Alone && elapsed > SkipFrom ? elapsed + Skip : elapsed;
        return Compose();
    }

    internal (MeshPart Mesh, short Id)[] Frame(float moment, float waited)
    {
        clock = waited;
        time = moment;
        return Compose();
    }

    private (MeshPart Mesh, short Id)[] Compose()
    {
        hidden.Clear();
        var result = new List<(MeshPart, short)>();
        if (!doorOnly)
        {
            var dressed = time >= SpinStart + .65f;
            var worn = elder.PresentationCharacter;
            IReadOnlyList<MeshPart> body;
            try
            {
                if (dressed) elder.PresentationCharacter = vacation;
                body = Build(elder);
            if (originalBody == null)
            {
                originalBody = body[0];
                strawHat = FitHat(body.Skip(1));
                elder.PresentationCharacter = vacation;
                vacationBody = Build(elder)[0];
            }
            }
            finally { elder.PresentationCharacter = worn; }
            hidden.Add(dressed ? 0 : 1);
            result.Add((dressed ? originalBody : body[0], 1));
            result.Add((dressed ? body[0] : vacationBody!, 1));
            foreach (var mesh in body.Skip(1)) result.Add((mesh, 1));
            if (!dressed) hidden.Add(result.Count);
            result.Add((ParadiseDoor.Move(strawHat!, headTransform), 1));
            if (GrimHere)
                foreach (var mesh in Build(grim)) result.Add((mesh, 2));
            foreach (var sim in witnesses)
                foreach (var mesh in Build(sim)) result.Add((mesh, sim.Id));
        }
        var frame = (int)MathF.Round(time * 30);
        var since = frame - (doorOnly ? 15 : (int)(RiseStart * 30));
        var remaining = (doorOnly ? 266 : 868) - frame;
        DoorStage = Math.Min(Math.Min(Lift(since), remaining <= 0 ? -1 : Lift(remaining)), Sinking <= 0 ? -1 : Lift(Math.Min(Sinking, 999)));
        result.AddRange(door.Parts(DoorStage, doorOnly ? 0 : -1.05f));
        return result.ToArray();
    }

    private static int Lift(int frames) => frames < 0 ? -1
        : (int)MathF.Round(ParadiseDoor.Open * (.35f * Math.Clamp(frames / 58f, 0, 1) + .65f * Ease(frames / 58f)));

    private static float Inward(float distance) => Closing * Ease(distance / 1.04f);

    private static float Accelerate(float elapsed, float ramp)
    {
        var t = Math.Clamp(elapsed / ramp, 0, 1);
        return ramp * t * t * .5f + Math.Max(0, elapsed - ramp);
    }

    private static float Travel(float time, bool elder) =>
        Accelerate(time - (elder ? ElderStep : GrimStep), .32f) * Pace;

    private IReadOnlyList<MeshPart> Build(XPerson sim)
    {
        bool lead = sim == elder;
        int side = lead ? 1 : -1;
        var turn = Ease(TurnPhase(lead));
        var distance = Travel(time, lead);
        var walk = lead ? ElderWalk : GrimWalk;
        var now = lead ? clock : time;
        var (spot, direction) = walk.Locate(now, lead ? 0 : 4);
        var x = lead ? spot.X : spot.X - Lean * Retreat;
        x -= side * Inward(distance);
        var z = spot.Y - distance;
        direction -= side * 2 * turn;
        if (lead) direction -= FamilyTurn * (Ease(FaceFamily) - Ease(ReturnToDoor));
        if (audience.TryGetValue(sim, out var slot))
        {
            (x,z) = Seat(slot);
            direction = 2 + Facing(slot) * 4 / MathF.PI;
        }
        var root = new Vector3(z, x, 0);
        return geometry.Build(sim, 1, 0, (_, _) => 0, new LotCamera(0, 128, 128), attachmentRoot: root,
            inheritedRootDirection: direction, worldSpace: true, studioPose: skeleton =>
        {
            var bones = PoseFor(sim, skeleton, distance);
            if (lead)
            {
                var head = bones[Pose.BoneIndices(skeleton)["HEAD"]];
                headTransform = Matrix4x4.CreateFromQuaternion(head.WorldRotation) * Matrix4x4.CreateTranslation(head.WorldTranslation) *
                    Matrix4x4.CreateRotationY(AvatarDirection.LotFacingAngle(direction)) * Matrix4x4.CreateScale(1f / 3) *
                    Matrix4x4.CreateTranslation(root.Y, root.Z, root.X);
            }
            return bones;
        });
    }

    private float Retreat => Ease((time - StepBack) / .8f);

    internal IReadOnlyList<BonePose> Mourn(OldAgeFarewell scene, OldAgeFarewell.Mourner mourner, Skeleton skeleton,
        IReadOnlyList<BonePose> usual, float ahead)
    {
        audience[mourner.Sim] = mourner.Slot;
        (time, clock) = At(scene, ahead);
        held = Ease(scene.Held);
        var bones = PoseFor(mourner.Sim, skeleton, 0);
        var weight = Ease((mourner.Settling + ahead) / .5f);
        if (weight >= 1) return bones;
        for (var i = 0; i < bones.Length; i++)
            bones[i] = bones[i] with
            {
                LocalRotation = Quaternion.Slerp(usual[i].LocalRotation, bones[i].LocalRotation, weight),
                LocalTranslation = Vector3.Lerp(usual[i].LocalTranslation, bones[i].LocalTranslation, weight)
            };
        Pose.ApplyHeadAdjustment(skeleton, bones, 0, bones);
        return bones;
    }

    private float TurnPhase(bool lead) => lead ? (time - 12.25f) / .95f : (time - 8.75f) / .95f;

    private BonePose[] PoseFor(XPerson sim, Skeleton skeleton, float distance)
    {
        var t = time;
        float Beat(float start, float apex, float release, float end) =>
            Ease((t - start) / (apex - start)) * Ease((end - t) / (end - release));
        var bones = new BonePose[skeleton.Bones.Count];
        void Sample(string name, float phase, float weight = 1, bool loop = false, bool planted = false)
        {
            var clip = Clip(name);
            var previous = weight < 1 ? bones.ToArray() : null;
            Pose.Sample(skeleton, clip.Animation, clip.Curves, loop ? phase % clip.Animation.Motions[0].FrameCount : Math.Clamp(phase, 0, 1) * (clip.Animation.PlaybackFrameCount - 1),
                bones[0].Name == null ? null : bones, loop: loop, destination: bones);
            if (planted)
            {
                var rest = Pose.Sample(skeleton, clip.Animation, clip.Curves, 0);
                foreach (var anchor in new[] { "ROOT", "PELVIS" })
                    if (Pose.BoneIndices(skeleton).TryGetValue(anchor, out var bone))
                        bones[bone] = bones[bone] with
                        {
                            LocalTranslation = rest[bone].LocalTranslation with { Y = bones[bone].LocalTranslation.Y }
                        };
                Pose.ApplyHeadAdjustment(skeleton, bones, 0, bones);
            }
            if (previous == null) return;
            for (var i = 0; i < bones.Length; i++)
                bones[i] = bones[i] with
                {
                    LocalRotation = Quaternion.Slerp(previous[i].LocalRotation, bones[i].LocalRotation, weight),
                    LocalTranslation = Vector3.Lerp(previous[i].LocalTranslation, bones[i].LocalTranslation, weight)
                };
            Pose.ApplyHeadAdjustment(skeleton, bones, 0, bones);
        }
        bool lead = sim == elder;
        var child = PersonAgeCategory.IsChild(sim);
        var offset = audience.TryGetValue(sim, out var slot) ? slot * 1.37f : lead ? .6f : 0;
        if (audience.ContainsKey(sim) && !child)
        {
            var (idle, done) = Rest(clock + offset);
            Sample(idle, done);
        }
        else Sample(child ? "c2o-standing-loop" : "a2o-standing-loop", (clock + offset) * 30, loop: true);
        var script = audience.ContainsKey(sim) ? Mourning(slot, child) : lead ? ElderScript : GrimScript;
        var busy = 0f;
        for (var i = 0; i < script.Length; i++)
        {
            var (name, start, rate, enter, leave, planted, from, to) = script[i];
            var whole = (Clip(name).Animation.PlaybackFrameCount - 1) / 30f;
            var length = ((to > 0 ? to : whole) - from) / rate;
            var chained = i + 1 < script.Length && script[i + 1].Enter == 0;
            var end = chained ? script[i + 1].Start : start + length + leave * .5f;
            if (t < start || t >= end) continue;
            var weight = enter == 0 ? 1 : Ease((t - start) / enter);
            if (!chained) weight *= 1 - Ease((t - end + leave) / leave);
            if (audience.ContainsKey(sim)) weight *= 1 - held;
            if (weight <= 0) continue;
            Sample(name, (from + (t - start) * rate) / whole, weight, planted: planted);
            busy = Math.Max(busy, weight);
        }
        var rest = 1 - busy;
        var breath = MathF.Sin((clock + offset) * 2.4f);
        if (audience.ContainsKey(sim)) return bones;
        var step = lead ? ElderStep : GrimStep;
        var approach = lead ? ElderWalk : GrimWalk;
        var now = lead ? clock : t;
        var stepping = approach.Stepping(now);
        var back = lead ? 0 : Beat(StepBack, StepBack + .2f, StepBack + .55f, StepBack + .8f);
        if (stepping > 0 || back > 0 || t > step)
        {
            var (weight, stride) = t > step ? (Ease((t - step) / .32f), distance)
                : back > 0 ? (back, Stride - Lean * Retreat) : (stepping, approach.Covered(now));
            Sample("a2o-walking-loop", stride * 38 / Stride, weight, true);
            if (t > step && distance < 1.2f)
            {
                var index = Pose.BoneIndices(skeleton);
                var sign = lead ? 1 : -1;
                Plant("R_", .18f * Ease((distance - .055f) / .31f) + (Closing - .18f) * Ease((distance - 1f) / .2f));
                Plant("L_", Closing * Ease((distance - .44f) / .63f));
                Pose.ApplyHeadAdjustment(skeleton, bones, 0, bones);

                void Plant(string side, float landing)
                {
                    int leg = index[side+"LEG"], knee = index[side+"LEG1"], foot = index[side+"FOOT"];
                    var delta = sign * (landing - Inward(distance));
                    var target = bones[foot].WorldTranslation + Vector3.UnitX * (3 * delta);
                    AvatarSceneGeometry.AimLimb(bones, index[bones[leg].Parent], leg, knee, foot, target,
                        1, Vector3.UnitZ * MathF.Min(1, MathF.Abs(delta) * 10));
                }
            }
        }
        var phase = TurnPhase(lead);
        if (phase is > 0 and < 1) Turn(phase, lead ? -2 : 2);
        if (lead && FaceFamily is > 0 and < 1) Turn(FaceFamily, -FamilyTurn);
        if (lead && ReturnToDoor is > 0 and < 1) Turn(ReturnToDoor, FamilyTurn);

        if (!lead)
        {
            var ritual = Beat(RitualStart, RitualStart+.55f, RitualStart+4.1f, RitualStart+4.9f);
            if (ritual > 0)
            {
                var hand = bones[Pose.BoneIndices(skeleton)["L_HAND"]];
                var toward = Vector3.Transform(Vector3.UnitX, hand.WorldRotation);
                var contact = (hand.WorldTranslation + toward * .19f) / 3;
                Grip(false, contact with { X = -contact.X }, toward with { X = -toward.X }, ritual);
            }
        }
        var stroll = Ease((t - step) / .4f);
        var join = Beat(20.05f,20.75f,21.2f,22.4f);
        if (lead)
        {
            var notice = Beat(.7f,1.25f,2f,2.6f);
            var hear = Beat(12.05f,12.35f,12.6f,13.2f);
            var last = Alone ? 0 : Beat(22.15f,22.6f,22.85f,23.5f);
            Act(.014f*breath*rest - .07f*notice*rest + .05f*stroll, -.3f*hear + .1f*join + .26f*last,
                0, -.08f*notice*rest - .12f*hear + .08f*join, -.62f*hear + .42f*join + .55f*last, -.06f*join);
        }
        else
        {
            var watch = Beat(8f,8.35f,8.7f,9.2f);
            var check = Alone ? Beat(16.9f,17.3f,17.9f,18.5f) : Beat(17.7f,18.2f,19.5f,20.1f);
            Act(.018f*breath*rest + .05f*stroll, -.12f*check - .16f*join, 0,
                .11f*watch + .06f*check + .1f*join, -.55f*check - .62f*join, .08f*watch + .07f*join);
        }
        if (t is > ShakeStart and < 7.2f)
        {
            var clip = ShakeFrom + (t - ShakeStart) * ShakeRate;
            var held = Ease((clip - 1.25f) / .75f) * Ease((4.6f - clip) / .6f);
            var pump = .04f * MathF.Sin((clip - 2f) * 5f) * Ease((clip - 2f) / .3f) * Ease((4.1f - clip) / .4f);
            Grip(false, new(0, 1.02f + pump, lead ? .45f : .67f - Lean), new(-.3f, -.12f, 1), held);
            if (!lead) Grip(true, new(-.03f, 1.075f + pump, .27f), new(.55f, -.35f, 1),
                Ease((clip - 1.25f) / .75f) * Ease((5.2f - clip) / .5f));
        }
        if (t > 20)
        {
            float side = lead ? 1 : -1;
            var inward = (Inward(Travel(t, true)) + Inward(Travel(t, false))) * .5f;
            var narrow = inward / Closing;
            var follow = (Travel(t, false) - Travel(t, true)) / ((ElderStep - GrimStep) * Pace);
            var sway = MathF.Sin(Math.Max(0, t - ElderStep) * MathF.Tau * Pace / Stride);
            var reach = .26f * side * follow + .13f * (1 - follow) + .06f * sway;
            var squeeze = Beat(20.85f,21.08f,21.14f,21.5f);
            Grip(!lead, new(side * (Gap - inward), 1.01f + .034f * sway + .06f * squeeze, reach),
                new(side * (.73f - .95f * narrow), -.59f, .34f + follow * (side * .68f - .34f)),
                Ease((t - (lead ? 20.45f : 20.1f)) / .55f));
        }
        return bones;

        void Turn(float progress, float amount)
        {
            AvatarSceneGeometry.TurnStep(skeleton, bones, progress, amount);
            Pose.ApplyHeadAdjustment(skeleton, bones, 0, bones);
        }

        void Act(float lean, float twist, float bank, float nod, float gaze, float tilt)
        {
            var index = Pose.BoneIndices(skeleton);
            Bend("SPINE1", Quaternion.CreateFromYawPitchRoll(twist, lean, bank));
            Bend("HEAD", Quaternion.CreateFromYawPitchRoll(gaze, nod, tilt));
            Pose.ApplyHeadAdjustment(skeleton, bones, 0, bones);

            void Bend(string name, Quaternion delta)
            {
                var i = index[name];
                var bone = bones[i];
                bones[i] = bone with { LocalRotation = Quaternion.Conjugate(delta * bone.WorldRotation) *
                    bones[index[bone.Parent]].WorldRotation };
            }
        }

        void Grip(bool left, Vector3 contact, Vector3 toward, float weight)
        {
            if (weight <= 0) return;
            var index = Pose.BoneIndices(skeleton);
            var arm = index[left ? "L_ARM1" : "R_ARM1"];
            var elbow = index[left ? "L_ARM2" : "R_ARM2"];
            var hand = index[left ? "L_HAND" : "R_HAND"];
            var axis = Vector3.Transform(Vector3.UnitX, bones[hand].WorldRotation);
            toward = Vector3.Normalize(toward);
            var rotate = Quaternion.Slerp(Quaternion.Identity, AvatarSceneGeometry.Swing(axis, toward), weight);
            var wrist = contact * 3 - toward * .19f;
            if (AvatarSceneGeometry.AimLimb(bones, index[bones[arm].Parent], arm, elbow, hand, wrist, weight,
                new Vector3(left ? -1 : 1, -.6f, -1) * (t > 20 ? 4 : 1), rotate))
                Pose.ApplyHeadAdjustment(skeleton, bones, 0, bones);
        }
    }
}
