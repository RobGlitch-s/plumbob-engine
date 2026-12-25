using System.Numerics;
using SimsNative.Plugins;

namespace Local.Generations;

internal sealed class FarewellStage
{
    private readonly record struct Cue(string Clip, float Start, float Rate = 1, float Enter = .42f, float Leave = .42f, bool Planted = false,
        float From = 0, float To = 0);

    private const float ShakeStart = 2.45f, ShakeRate = .85f, ShakeFrom = 1.2f, ShakeTo = 5.1f;
    private const float RitualStart = 9.75f;
    private const float RiseStart = 11.35f;
    private const float GrimStep = 21.3f, ElderStep = 21.8f, Pace = 1.08f, Closing = .465f;
    private const float SpinStart = 7.85f;
    private const float Lean = .36f, ApproachEnd = 2.36f, StepBack = 6.95f;

    private static readonly Cue[] GrimScript = [
        new("a2a-handshaker", ShakeStart, ShakeRate, .85f, .6f, true, ShakeFrom, ShakeTo),
        new("a2o-reaper-ritual-start", RitualStart),
        new("a2o-reaper-ritual-loop1", RitualStart + .6f, Enter: 0),
        new("a2o-reaper-ritual-stop", RitualStart + 4.05f, Enter: 0),
        new("a2o-soc-greet-bow1", 15.55f)];

    private Cue[] ElderScript => alone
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

    private const float WalkSpeed = .9f, WalkRamp = .29f, Stride = 1.4f, FamilyTurn = 2;
    internal static Vector2 ReaperMark { get; } = new(Lean - FarewellPlan.HalfGap, FarewellPlan.StartZ);
    internal static float WalkSeconds(float distance) => distance < .05f ? 0 : distance / WalkSpeed + WalkRamp;

    private readonly IPluginContext context;
    private readonly PluginSimModel usual, vacation, grim;
    private readonly bool female;
    private readonly ParadiseDoor door;
    private readonly Dictionary<string, int> frames = [];
    private readonly Approach elderWalk;
    private Approach grimWalk = new(new(-FarewellPlan.HalfGap - 1.59f, FarewellPlan.StartZ), 4, ReaperMark.X, ApproachEnd);
    private PluginMesh? hat;
    private float time, clock, held;
    private bool alone;

    internal Vector2 ElderStart { get; }

    internal FarewellStage(IPluginContext context, PluginSimState elder, Vector2 start, float facing)
    {
        this.context = context;
        female = elder.Female;
        usual = context.ReadSimModel(elder.ObjectId);
        vacation = female ? usual.WithBody("B024FAFit_uber.apr", $"BODY=B024FAFit{usual.SkinTone}_srong")
            : usual.WithBody("B011MAFit_01.apr", $"BODY=B011MAFit{usual.SkinTone}_beachguy2");
        grim = context.CreateSimModel(("ReaperMSkn_grim.apr", "BODY=ReaperMSkn_grim"), ("HMLO.apr", "HAND=_GUAO_Grim"),
            ("HMRO.apr", "HAND=_GUAO_Grim"), ("C_Grim.apr", "HEAD-HEAD=C_Grim"));
        door = new(context);
        ElderStart = start;
        elderWalk = new(start, facing, FarewellPlan.HalfGap, Vector2.Distance(start, new(FarewellPlan.HalfGap, FarewellPlan.StartZ)) / WalkSpeed);
    }

    internal void Meet(Vector2 reaperStart, float facing) => grimWalk = new(reaperStart, facing, ReaperMark.X, ApproachEnd);

    private int Frames(string animation)
    {
        if (!frames.TryGetValue(animation, out var count)) frames[animation] = count = context.Simulation.AnimationFrames(animation);
        return count > 0 ? count : throw new InvalidDataException($"Missing installed animation {animation}");
    }

    private (string Name, float Phase) Rest(float at)
    {
        at %= Resting.Sum(name => Frames(name) / 30f);
        foreach (var name in Resting)
        {
            var length = Frames(name) / 30f;
            if (at < length) return (name, at / length);
            at -= length;
        }
        return (Resting[^1], 1);
    }

    private void Set(Farewell scene, float ahead)
    {
        time = MathF.Max(-100, scene.Paused || scene.Reprieved ? scene.Time : scene.Time + ahead);
        clock = scene.Clock + ahead;
        alone = scene.Alone;
    }

    internal static float Toward(float x, float y) => Wrap(MathF.Atan2(y, x) * (4f / MathF.PI) + 2);

    private static float Wrap(float direction) => (direction % 8 + 8) % 8;

    private static float ShortestTurn(float from, float to) => Wrap(to - from + 4) - 4;

    private static float Ease(float t)
    {
        t = Math.Clamp(t, 0, 1);
        return t * t * (3 - 2 * t);
    }

    private static Quaternion Swing(Vector3 from, Vector3 to)
    {
        var w = MathF.Sqrt(from.LengthSquared() * to.LengthSquared()) + Vector3.Dot(from, to);
        return w < 1e-7f ? Quaternion.Identity : Quaternion.Normalize(new Quaternion(Vector3.Cross(from, to), w));
    }

    private readonly record struct Approach(Vector2 From, float Facing, float Mark, float End)
    {
        internal float Distance { get; } = Vector2.Distance(From, new(Mark, FarewellPlan.StartZ));
        internal float Seconds => Distance < .05f ? 0 : Distance / WalkSpeed;
        internal float Start => End - Seconds;

        internal float Covered(float t) => Seconds == 0 ? 0 : WalkSpeed *
            (Accelerate(t - Start, WalkRamp) - Accelerate(t - End, WalkRamp));

        internal float Stepping(float t) => Seconds == 0 ? 0 : Ease((t - Start) / .23f) * Ease((End + .3f - t) / .3f);

        internal (Vector2 At, float Direction) Locate(float t, float rest)
        {
            var mark = new Vector2(Mark, FarewellPlan.StartZ);
            if (Seconds == 0) return (mark, Turned(Facing, rest, Ease((t - End) / .5f)));
            var heading = Toward(mark.Y - From.Y, mark.X - From.X);
            var direction = Turned(Facing, heading, Ease((t - Start) / .3f));
            return (Vector2.Lerp(From, mark, Covered(t) / Distance), Turned(direction, rest, Ease((t - End + .2f) / .4f)));
        }

        private static float Turned(float from, float to, float amount) =>
            from + ShortestTurn(from, to) * amount;
    }

    private float FaceFamily => alone ? 0 : (time - 15.75f) / .95f;
    private float ReturnToDoor => alone ? 0 : (time - 19.5f) / .9f;
    private float Retreat => Ease((time - StepBack) / .8f);

    private static float Inward(float distance) => Closing * Ease(distance / 1.04f);

    private static float Accelerate(float elapsed, float ramp)
    {
        var t = Math.Clamp(elapsed / ramp, 0, 1);
        return ramp * t * t * .5f + Math.Max(0, elapsed - ramp);
    }

    private static float Travel(float time, bool elder) =>
        Accelerate(time - (elder ? ElderStep : GrimStep), .32f) * Pace;

    internal void Draw(Farewell scene, IPluginSceneView view)
    {
        Set(scene, view.Ahead);
        var dressed = time >= SpinStart + .65f;
        var elder = Build(view, dressed ? vacation : usual, true);
        hat ??= FitHat(elder);
        var worn = elder.Meshes.ToList();
        if (dressed) worn.Add(hat.Move(elder.Bone("HEAD")));
        DrawSim(view, worn, scene.ElderId, true);
        if (scene.ReaperOnStage) DrawSim(view, Build(view, grim, false).Meshes, scene.ReaperId, false);
        door.Stage = DoorStage(scene);
        door.Draw(view);
        door.DrawGarden(view, time);
    }

    private int DoorStage(Farewell scene)
    {
        var frame = (int)MathF.Round(time * 30);
        var remaining = 868 - frame;
        var sinking = scene.Reprieved ? (int)((2.1f - scene.Closing) * 30) : 999;
        return Math.Min(Math.Min(Lift(frame - (int)(RiseStart * 30)), remaining <= 0 ? -1 : Lift(remaining)), sinking <= 0 ? -1 : Lift(sinking));

        static int Lift(int frames) => frames < 0 ? -1
            : (int)MathF.Round(ParadiseDoor.Open * (.35f * Math.Clamp(frames / 58f, 0, 1) + .65f * Ease(frames / 58f)));
    }

    private void DrawSim(IPluginSceneView view, IEnumerable<PluginMesh> meshes, short id, bool lead)
    {
        float? floor = null;
        var shadow = FarewellPlan.StartZ - Travel(time, lead) >= ParadiseDoor.Threshold;
        foreach (var mesh in meshes)
        {
            var passing = ParadiseDoor.Passing(view, mesh.Vertices);
            if (passing.Count == 0) continue;
            var center = Vector2.Zero;
            foreach (var v in passing) center += new Vector2(v.At.X, v.At.Z);
            center /= passing.Count;
            var stands = floor ??= center.Y < ParadiseDoor.Threshold ? view.FloorHeight(0, ParadiseDoor.Sill) : view.FloorHeight(center.X, center.Y);
            view.Draw(new(mesh.Texture, [.. passing.Select(v => v with { At = v.At with { Y = v.At.Y + stands } })]),
                new() { SimId = id, Shadow = shadow, Center = center });
            shadow = false;
        }
    }

    private PluginMesh FitHat(PluginSimMeshes elder)
    {
        Matrix4x4.Invert(elder.Bone("HEAD"), out var local);
        var points = elder.Meshes.Skip(1).SelectMany(mesh => mesh.Vertices).Select(v => Vector3.Transform(v.At, local))
            .Where(v => v.Length() < .8f).ToArray();
        var top = points.Max(v => v.X);
        return SunHat.Build(points.Where(v => v.X > top - .27f).ToArray(), female, context.ReadGameTexture);
    }

    private PluginSimMeshes Build(IPluginSceneView view, PluginSimModel model, bool lead)
    {
        int side = lead ? 1 : -1;
        var distance = Travel(time, lead);
        var (spot, direction) = (lead ? elderWalk : grimWalk).Locate(lead ? clock : time, lead ? 0 : 4);
        var x = (lead ? spot.X : spot.X - Lean * Retreat) - side * Inward(distance);
        direction -= side * 2 * Ease(TurnPhase(lead));
        if (lead) direction -= FamilyTurn * (Ease(FaceFamily) - Ease(ReturnToDoor));
        return view.BuildSim(model, new(x, 0, spot.Y - distance), direction, pose => PoseFor(pose, lead, distance));
    }

    internal void Mourn(Farewell scene, Farewell.Mourner mourner, IPluginPose pose)
    {
        Set(scene, pose.Ahead);
        held = Ease(scene.Held);
        PoseFor(pose, false, 0, (mourner.Slot, mourner.Child));
        pose.Restore(1 - Ease((mourner.Settling + pose.Ahead) / .5f));
    }

    private float TurnPhase(bool lead) => lead ? (time - 12.25f) / .95f : (time - 8.75f) / .95f;

    private void PoseFor(IPluginPose pose, bool lead, float distance, (int Slot, bool Child)? mourner = null)
    {
        var t = time;
        float Beat(float start, float apex, float release, float end) =>
            Ease((t - start) / (apex - start)) * Ease((end - t) / (end - release));
        void Sample(string name, float phase, float weight = 1, bool loop = false, bool planted = false) =>
            pose.Play(name, loop ? phase : Math.Clamp(phase, 0, 1) * (Frames(name) - 1), weight, loop, planted);
        var offset = mourner is { } seated ? seated.Slot * 1.37f : lead ? .6f : 0;
        pose.Clear();
        if (mourner is { Child: false })
        {
            var (idle, done) = Rest(clock + offset);
            Sample(idle, done);
        }
        else Sample(mourner != null ? "c2o-standing-loop" : "a2o-standing-loop", (clock + offset) * 30, loop: true);
        var script = mourner is { } crying ? Mourning(crying.Slot, crying.Child) : lead ? ElderScript : GrimScript;
        var busy = 0f;
        for (var i = 0; i < script.Length; i++)
        {
            var (name, start, rate, enter, leave, planted, from, to) = script[i];
            var whole = (Frames(name) - 1) / 30f;
            var length = ((to > 0 ? to : whole) - from) / rate;
            var chained = i + 1 < script.Length && script[i + 1].Enter == 0;
            var end = chained ? script[i + 1].Start : start + length + leave * .5f;
            if (t < start || t >= end) continue;
            var weight = enter == 0 ? 1 : Ease((t - start) / enter);
            if (!chained) weight *= 1 - Ease((t - end + leave) / leave);
            if (mourner != null) weight *= 1 - held;
            if (weight <= 0) continue;
            Sample(name, (from + (t - start) * rate) / whole, weight, planted: planted);
            busy = Math.Max(busy, weight);
        }
        var rest = 1 - busy;
        var breath = MathF.Sin((clock + offset) * 2.4f);
        if (mourner != null) return;
        var step = lead ? ElderStep : GrimStep;
        var approach = lead ? elderWalk : grimWalk;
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
                var sign = lead ? 1 : -1;
                Plant(PluginLimb.RightLeg, "R_FOOT", .18f * Ease((distance - .055f) / .31f) + (Closing - .18f) * Ease((distance - 1f) / .2f));
                Plant(PluginLimb.LeftLeg, "L_FOOT", Closing * Ease((distance - .44f) / .63f));

                void Plant(PluginLimb leg, string foot, float landing)
                {
                    var delta = sign * (landing - Inward(distance));
                    pose.Reach(leg, pose.Position(foot) + Vector3.UnitX * (3 * delta), 1, Vector3.UnitZ * MathF.Min(1, MathF.Abs(delta) * 10));
                }
            }
        }
        var phase = TurnPhase(lead);
        if (phase is > 0 and < 1) pose.StepAround(phase, lead ? -2 : 2);
        if (lead && FaceFamily is > 0 and < 1) pose.StepAround(FaceFamily, -FamilyTurn);
        if (lead && ReturnToDoor is > 0 and < 1) pose.StepAround(ReturnToDoor, FamilyTurn);

        if (!lead)
        {
            var ritual = Beat(RitualStart, RitualStart+.55f, RitualStart+4.1f, RitualStart+4.9f);
            if (ritual > 0)
            {
                var toward = Vector3.Transform(Vector3.UnitX, pose.Rotation("L_HAND"));
                var contact = (pose.Position("L_HAND") + toward * .19f) / 3;
                Grip(false, contact with { X = -contact.X }, toward with { X = -toward.X }, ritual);
            }
        }
        var stroll = Ease((t - step) / .4f);
        var join = Beat(20.05f,20.75f,21.2f,22.4f);
        if (lead)
        {
            var notice = Beat(.7f,1.25f,2f,2.6f);
            var hear = Beat(12.05f,12.35f,12.6f,13.2f);
            var last = alone ? 0 : Beat(22.15f,22.6f,22.85f,23.5f);
            Act(.014f*breath*rest - .07f*notice*rest + .05f*stroll, -.3f*hear + .1f*join + .26f*last,
                0, -.08f*notice*rest - .12f*hear + .08f*join, -.62f*hear + .42f*join + .55f*last, -.06f*join);
        }
        else
        {
            var watch = Beat(8f,8.35f,8.7f,9.2f);
            var check = alone ? Beat(16.9f,17.3f,17.9f,18.5f) : Beat(17.7f,18.2f,19.5f,20.1f);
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
            Grip(!lead, new(side * (FarewellPlan.HalfGap - inward), 1.01f + .034f * sway + .06f * squeeze, reach),
                new(side * (.73f - .95f * narrow), -.59f, .34f + follow * (side * .68f - .34f)),
                Ease((t - (lead ? 20.45f : 20.1f)) / .55f));
        }

        void Act(float lean, float twist, float bank, float nod, float gaze, float tilt) =>
            pose.Turn(("SPINE1", Quaternion.CreateFromYawPitchRoll(twist, lean, bank)), ("HEAD", Quaternion.CreateFromYawPitchRoll(gaze, nod, tilt)));

        void Grip(bool left, Vector3 contact, Vector3 toward, float weight)
        {
            if (weight <= 0) return;
            toward = Vector3.Normalize(toward);
            var axis = Vector3.Transform(Vector3.UnitX, pose.Rotation(left ? "L_HAND" : "R_HAND"));
            pose.Reach(left ? PluginLimb.LeftArm : PluginLimb.RightArm, contact * 3 - toward * .19f, weight,
                new Vector3(left ? -1 : 1, -.6f, -1) * (t > 20 ? 4 : 1), Quaternion.Slerp(Quaternion.Identity, Swing(axis, toward), weight));
        }
    }
}
