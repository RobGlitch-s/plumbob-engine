using System.Numerics;
using SimsEngine.Character;
using SimsEngine.Simulation;
using SimsEngine.Formats;

namespace SimsSimulation;

internal sealed partial class AvatarSceneGeometry
{
    private static bool StepsToSeat(XPerson child) => !ToddlerCrawl.IsDown(child) &&
        (child.Potty?.Seat != null || child.ToddlerCarry?.Seat != null);

    private static float SeatedWeight(XPerson child, float t) => StepsToSeat(child)
        ? Ease((Math.Min(t, 100 - t) - 14) / 11)
        : Ease((t - 5) / 17) * (1 - Ease((t - 78) / 17));

    private static float BackStep(float t) => Ease((Math.Min(t, 100 - t) - 2) / 12);

    private static Quaternion SeatStep(string name, float t)
    {
        var phase = Math.Min(t, 100 - t);
        var foot = Ease((phase - (name[0] == 'L' ? 1 : 8)) / 6);
        var offset = (BackStep(t) - foot) * 1.063f;
        var lift = .74f * foot * (1 - foot);
        const float upper = .827f, lower = .752f;
        var height = upper + lower - lift - .52f * BackStep(t) * (1 - BackStep(t));
        var distance = MathF.Sqrt(height * height + offset * offset);
        var lean = MathF.Atan2(offset, height);
        float Bend(float a, float b) => MathF.Acos(Math.Clamp((a*a + distance*distance - b*b) / (2*a*distance), -1, 1));
        var thigh = lean + Bend(upper, lower);
        var shin = lean - Bend(lower, upper);
        return Quaternion.CreateFromAxisAngle(Vector3.UnitX, name switch
        {
            "L_LEG" or "R_LEG" => thigh,
            "L_LEG1" or "R_LEG1" => shin - thigh,
            _ => -shin
        });
    }

    private static IReadOnlyList<BonePose> PottyPose(XPerson child, Skeleton skeleton, IReadOnlyList<BonePose> basis, float alpha)
    {
        var standing = StepsToSeat(child);
        var chair = child.Potty?.Seat != null || child.ToddlerCarry?.Seat != null;
        var alone = child.Potty?.Seat != null;
        var trackName = standing && alone ? "IndependentT" : "PottyT";
        if (!YouthClothing.TryGetValue(child, out var outfit) || outfit.Shape.Care?.GetValueOrDefault(trackName) is not { } keys)
            return basis;
        var bind = Pose.BindPose(skeleton);
        var indices = GetSkeletonInfo(skeleton).IndexByNameIgnoreCase;
        var waited = PottyWait(child);
        var t = PottyTime(child) + (waited > 0 ? 0 : alpha);
        var seat = SeatedWeight(child, t);
        var step = BackStep(t);
        var result = PoseScratch(basis.Count);
        for (var i = 0; i < basis.Count; i++)
        {
            var bone = basis[i];
            var rotation = bone.LocalRotation;
            var translation = bone.LocalTranslation;
            if (keys.TryGetValue(bone.Name, out var track))
            {
                if (child.PottyFrame > 0) rotation = CareRotation(rotation, track, t);
            }
            else
            {
                var target = bind[i].LocalRotation;
                if (bone.Name is "L_LEG" or "R_LEG" or "L_LEG1" or "R_LEG1" or "L_FOOT" or "R_FOOT")
                {
                    if (standing && seat < 1)
                    {
                        var delta = SeatStep(bone.Name, t);
                        var stepping = Quaternion.Conjugate(bind[i].WorldRotation) * delta * bind[indices[bone.Parent]].WorldRotation;
                        rotation = Quaternion.Slerp(rotation, stepping, Ease(Math.Min(t, 99 - t) / 3));
                    }
                    var angle = bone.Name switch
                    {
                        "L_LEG" or "R_LEG" => 1.48f,
                        "L_LEG1" or "R_LEG1" => -1.57f,
                        _ => .09f
                    };
                    target = Quaternion.Conjugate(bind[i].WorldRotation) *
                        Quaternion.CreateFromAxisAngle(Vector3.UnitX, angle) * bind[indices[bone.Parent]].WorldRotation;
                }
                rotation = Quaternion.Slerp(rotation, target, seat);
            }
            if (bone.Name == "ROOT")
            {
                translation = Vector3.Lerp(translation, new Vector3(0, .978f, 0), seat);
                translation.Y += (standing ? .75f : alone ? 1.90f : 1.34f) * seat * (1 - seat);
                if (chair)
                {
                    translation.Z += .083f * seat;
                    if (standing)
                    {
                        translation.Y -= .52f * step * (1 - step);
                        translation.Z -= (1.063f * step + .67f * seat) * (1 - seat);
                    }
                    else
                    {
                        translation.Z += (alone ? .041f : .02f) * MathF.Sin(MathF.Tau * seat);
                        if (alone) translation.Y += .07f * Ease((t - 90) / 5) * (1 - Ease((t - 95) / 4));
                    }
                }
            }
            result[i] = bone with { LocalRotation = rotation, LocalTranslation = translation };
        }
        if (waited > 0)
        {
            var w = waited + alpha;
            var pushing = Between(w, 14, 46, 9) + Between(w, 62, 88, 8);
            Lean(skeleton, result, .92f * pushing + .03f * MathF.Sin(w * 2.4f) * pushing - (.07f + .09f * MathF.Sin(w * .57f)) * Between(w, 92, ToddlerPotty.SitTicks, 10));
            Nod(skeleton, result, .52f * pushing);
            Shake(skeleton, result, .38f * Between(w, 46, 64, 7));
            var cheer = Between(w, 90, ToddlerPotty.SitTicks, 9);
            var wave = .24f * MathF.Sin(w * .57f) * cheer;
            foreach (var left in new[] { true, false })
            {
                var side = left ? -1 : 1;
                var hips = result[indices["PELVIS"]].WorldTranslation;
                var shoulder = result[indices[left ? "L_ARM1" : "R_ARM1"]].WorldTranslation;
                Palm(skeleton, result, left, hips + new Vector3(.27f * side, .24f, .52f), pushing, .16f);
                Palm(skeleton, result, left, shoulder + new Vector3((.34f + wave) * side, .66f + wave, .30f), cheer, .16f);
            }
        }
        return result;
    }

    private static Vector3 ToddlerBoneSize(string bone) => bone switch
    {
        "PELVIS" or "SPINE" or "SPINE1" or "SPINE2" => new(.735f, 1, 1),
        "NECK" => new(.6f, 1, 1),
        "HEAD" => new(1.1f),
        "R_ARM" or "L_ARM" => new(.8f, 1, 1),
        "R_LEG" or "L_LEG" or "R_LEG1" or "L_LEG1" => new(ShortLegs, 1, 1),
        "R_ARM1" or "L_ARM1" or "R_ARM2" or "L_ARM2" => new(.75f, 1, 1),
        "R_HAND" or "L_HAND" or "R_FINGER0" or "L_FINGER0" => new(.84f),
        "R_FOOT" or "L_FOOT" or "R_TOE0" or "L_TOE0" => new(.85f),
        _ => Vector3.One
    };

    private static (float Phase, float Delta) ScootOf(XPerson person, float alpha)
    {
        if (person.AnimationPlayback is not { Clip: { FrameCount: > 0 } clip } playback || !clip.Name.StartsWith("c2o-standing-turn-", StringComparison.Ordinal) ||
            clip.Name.Split('-') is not { Length: 5 } name || !float.TryParse(name[3], out var degrees)) return default;
        return (Math.Min(1, playback.Frame / clip.FrameCount + alpha * 42 / clip.DurationMilliseconds), degrees / 45 * (name[4] == "cw" ? 1 : -1));
    }

    private static Quaternion ClipTurn(XPerson person, float alpha) => ScootOf(person, alpha) is { Delta: not 0 } turn
        ? Quaternion.CreateFromAxisAngle(Vector3.UnitY, AvatarDirection.LotFacingAngle(0) - AvatarDirection.LotFacingAngle(turn.Delta * Ease(turn.Phase)))
        : Quaternion.Identity;

    private static float RestWeight(XPerson person, ToddlerCrawl floor, float alpha) =>
        person.ToddlerCarry is { Kneeling: true, Frame: > 0 } pair && (pair.Seat != null || pair.FloorCare) && floor.Sit > 0 ? 1 : Ease(float.Lerp(floor.LastSit, floor.Sit, alpha));

    internal const float FloorScale = XPerson.ToddlerStride / 3;
    private const float ShortLegs = .77f, SeatHeight = .45f, StandingHeight = 2.27f;

    private static IReadOnlyList<BonePose> ToddlerPose(XPerson person, Skeleton skeleton, IReadOnlyList<BonePose> pose, float alpha)
    {
        var result = PoseScratch(pose.Count);
        var motion = person.Crawl;
        var weight = 0f;
        var stride = 0f;
        var phase = 0f;
        var progress = 0f;
        var shifting = false;
        Dictionary<string, int[][]>? tracks = null;
        if (motion != null && YouthClothing.TryGetValue(person, out var outfit) && outfit.Shape.Crawl is { } crawl)
        {
            tracks = crawl;
            weight = float.Lerp(motion.LastWeight, motion.Weight, alpha);
            shifting = motion.Rest != null && weight is > 0 and < 1;
            progress = weight;
            weight = weight * weight * (3 - 2 * weight);
            stride = float.Lerp(motion.LastStride, motion.Stride, alpha);
            if (person.ToddlerCarry is { Kneeling: true, Frame: > 0 } pair && pair.Child == person && motion.Rest == null)
                weight = 1;
            phase = float.Lerp(motion.LastPhase, motion.Phase, alpha);
            phase = (phase - MathF.Floor(phase)) * 24;
        }
        var a = (int)phase % 24 + 1;
        var b = a % 24 + 1;
        var fraction = phase - MathF.Floor(phase);
        var turn = Quaternion.Identity;
        if (weight > 0) turn = ClipTurn(person, alpha);
        var time = (person.AnimatorMilliseconds + alpha * 42) * .001f;
        var sitting = shifting ? new BonePose[pose.Count] : null;
        for (var i = 0; i < pose.Count; i++)
        {
            var bone = pose[i];
            var translation = bone.LocalTranslation * ToddlerBoneSize(bone.Parent);
            var rotation = bone.LocalRotation;
            if (person.LooksUp && bone.Name is ("NECK" or "HEAD"))
                rotation = Quaternion.CreateFromAxisAngle(Vector3.UnitY, bone.Name == "NECK" ? -.08f : -.3f) * rotation;
            if (bone.Name == "ROOT") translation.Y -= .504f * Math.Clamp((translation.Y - SeatHeight) / (StandingHeight - SeatHeight), 0, 1.2f);
            if (bone.Name == "ROOT" && person.Potty == null && person.ToddlerCarry is not { Playing: false, Frame: > 0 })
            {
                translation.X *= ShortLegs;
                translation.Z *= ShortLegs;
            }
            if (bone.Name == "PELVIS" && motion is { Rest: null, RecoveryStart: { } start } &&
                unchecked((uint)(person.AnimatorMilliseconds - start)) < 6 * 42)
                translation *= Ease(((person.AnimatorMilliseconds - start) / 42f + alpha) / 6);
            if (sitting != null) sitting[i] = bone with { LocalTranslation = translation, LocalRotation = rotation };
            if (weight > 0 && tracks != null && tracks.TryGetValue(bone.Name, out var keys))
            {
                var moving = Quaternion.Slerp(Rotation(keys[a]), Rotation(keys[b]), fraction);
                var idle = Rotation(keys[0]);
                if (bone.Name == "HEAD")
                    idle = Quaternion.CreateFromAxisAngle(Vector3.UnitX, .21f * MathF.Sin(1.7f * time)) * idle;
                if (bone.Name == "SPINE2")
                    idle = Quaternion.CreateFromAxisAngle(Vector3.UnitY, .024f * MathF.Sin(3.2f * time)) * idle;
                var share = shifting ? 1 : weight;
                rotation = Quaternion.Slerp(rotation, Quaternion.Slerp(idle, moving, stride), share);
                if (bone.Name == "ROOT")
                {
                    rotation *= turn;
                    var path = tracks["offset"];
                    var position = Vector3.Lerp(Offset(path[a]), Offset(path[b]), fraction);
                    var location = Vector3.Transform(Vector3.Lerp(Offset(path[0]), position, stride), Quaternion.Conjugate(turn));
                    translation = Vector3.Lerp(translation, location, share);
                    if (!shifting && person.ToddlerCarry == null) translation.Y += (motion!.Rest == null ? 1.34f : .3f) * weight * (1 - weight);
                }
            }
            result[i] = bone with { LocalTranslation = translation, LocalRotation = rotation };
        }
        if (sitting == null)
        {
            if (weight == 1 && tracks != null && Pivot() is { Delta: not 0 } pivot) CrawlAround(skeleton, result, pivot.Phase, pivot.Delta);
            return result;
        }
        SitFromCrawl(skeleton, sitting, result, progress, turn, motion!.Side);
        return sitting;

        (float Phase, float Delta) Pivot() => person.Story is { Turning: true } story ? (story.TurnPhase(alpha), story.TurnDelta) : ScootOf(person, alpha);

        static Quaternion Rotation(int[] q) => Quaternion.Normalize(new Quaternion(q[0], q[1], q[2], q[3]));
        static Vector3 Offset(int[] t) => new(t[0] / 10000f, t[1] / 10000f, t[2] / 10000f);
    }
}
