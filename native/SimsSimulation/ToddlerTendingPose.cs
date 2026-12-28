using System.Numerics;
using System.Security.Cryptography;
using SimsEngine.Character;
using SimsEngine.Formats;
using SimsEngine.Simulation;

namespace SimsSimulation;

internal sealed partial class AvatarSceneGeometry
{
    private const float HipToSeat = .337f;
    private const float TrayHeight = .744f;

    private static readonly NurseryProp MealBowl = TurnProp(
        new(0, 0, 0x265c86), new(0, .030f, 0x265c86), new(.012f, .040f, 0x336f98), new(.030f, .058f, 0x4180a7),
        new(.040f, .063f, 0x4f92bb), new(.043f, .061f, 0x79aecb), new(.040f, .057f, 0x4f92bb), new(.034f, .054f, 0xb8904f),
        new(.039f, .040f, 0xc9a262), new(.042f, 0, 0xd6b47c));

    private static readonly NurseryProp Suds = Foam(
        [.. Enumerable.Range(0, 13).Select(i => (Angle: i * MathF.Tau / 13, Size: .040f + .010f * MathF.Sin(i * 2.3f)))
            .Select(b => (new Vector3(.150f * MathF.Sin(b.Angle), .006f * MathF.Sin(b.Angle * 3), .135f * MathF.Cos(b.Angle)), b.Size))]);

    private static readonly NurseryProp SudsCap = Foam(
        (new(0, .030f, 0), .046f), (new(.034f, .010f, .012f), .034f), (new(-.034f, .012f, .006f), .036f),
        (new(.006f, .014f, -.036f), .036f), (new(-.004f, .014f, .034f), .030f), (new(.010f, .066f, -.004f), .026f));

    private static float SeatBase(ToddlerCrib bed) => bed.Kind switch
    {
        CribKind.HighChair => .5785f - HipToSeat,
        CribKind.Bath => .130f - HipToSeat,
        _ => CribBase
    };

    private static NurseryProp Foam(params (Vector3 At, float Size)[] bubbles)
    {
        const int slices = 10, stacks = 6;
        byte[] map = [0xc9, 0xe2, 0xea, 255, 0xe6, 0xf2, 0xf6, 255, 0xff, 0xff, 0xff, 255];
        var corners = new List<(Vector3, Vector3, float)>();
        foreach (var (at, size) in bubbles)
            for (var i = 0; i < stacks; i++)
                for (var j = 0; j < slices; j++)
                {
                    Add(i, j); Add(i + 1, j); Add(i + 1, j + 1);
                    Add(i, j); Add(i + 1, j + 1); Add(i, j + 1);

                    void Add(int stack, int slice)
                    {
                        var (up, around) = (stack * MathF.PI / stacks - MathF.PI / 2, slice * MathF.Tau / slices);
                        var normal = new Vector3(MathF.Cos(up) * MathF.Cos(around), MathF.Sin(up), MathF.Cos(up) * MathF.Sin(around));
                        corners.Add((at + normal * size, normal, stack < 2 ? 1 / 6f : stack < 4 ? .5f : 5 / 6f));
                    }
                }
        return new([.. corners], map, Convert.ToHexString(SHA1.HashData(map), 0, 6));
    }

    private static void AddMeal(XPerson adult, BonePose hand, Matrix4x4 root, LotCamera camera, bool worldSpace,
        List<Part> parts, SceneExporter.VertexArena? arena)
    {
        var palm = hand.WorldTranslation + Vector3.Transform(new Vector3(.19f, 0, 0), hand.WorldRotation);
        var spot = Vector3.Transform(palm, root) + new Vector3(0, .012f, 0);
        DrawProp(MealBowl, Matrix4x4.CreateTranslation(spot), camera, worldSpace, parts, arena);
    }

    private static void AddSuds(XPerson child, float alpha, BonePose head, Matrix4x4 root, LotCamera camera, bool worldSpace,
        List<Part> parts, SceneExporter.VertexArena? arena)
    {
        var (foam, cap) = Lather(child.Crib!, alpha);
        var turn = Matrix4x4.CreateRotationY(MathF.Atan2(root.M31, root.M33));
        var water = root.Translation with { Y = root.Translation.Y - SeatBase(child.Crib!) + .292f };
        if (foam > .05f) DrawProp(Suds, Matrix4x4.CreateScale(.55f + .45f * foam, foam, .55f + .45f * foam) * turn * Matrix4x4.CreateTranslation(water), camera, worldSpace, parts, arena);
        var crown = Vector3.Transform(head.WorldTranslation + Vector3.Transform(new Vector3(.60f, 0, 0), head.WorldRotation), root);
        if (cap > .05f) DrawProp(SudsCap, Matrix4x4.CreateScale(cap) * turn * Matrix4x4.CreateTranslation(crown), camera, worldSpace, parts, arena);
    }

    private static (float Foam, float Cap) Lather(ToddlerCrib bed, float alpha)
    {
        var t = (bed.LetGoTicks > 0 ? bed.LetGoFrame : bed.TendFrame + alpha) - ToddlerCrib.WashStart;
        var left = bed.Tending ? bed.LetGoTicks > 0 ? 1 - Ease((bed.LetGoTicks + alpha) / 20) : 1 : 0;
        return (left * Ease((t - 10) / 46) * (1 - Ease((t - 206) / 32)), left * Ease((t - 122) / 36) * (1 - Ease((t - 206) / 16)));
    }

    private static Vector3 MouthOf(ToddlerCrib bed, BonePose head, Matrix4x4 root)
    {
        var mouth = Vector3.Transform(head.WorldTranslation + Vector3.Transform(new Vector3(.02f, 0, .33f), head.WorldRotation), root);
        return mouth - new Vector3(bed.Center.Y / 16f, root.Translation.Y - SeatBase(bed), bed.Center.X / 16f);
    }

    private static void Bathe(ToddlerCrib bed, Skeleton skeleton, BonePose[] bones, float alpha)
    {
        if (bed.LetGoTicks > 0) return;
        var t = bed.TendFrame + alpha;
        var scrub = t - ToddlerCrib.WashStart;
        var ducking = Between(scrub, 116, 182, 14);
        var rinsing = Between(scrub, 196, 232, 8);
        Lean(skeleton, bones, .20f * ducking + .26f * rinsing);
        Nod(skeleton, bones, .22f * ducking + .30f * rinsing);
        Shake(skeleton, bones, .42f * MathF.Sin(scrub * .85f) * Between(scrub, 230, 254, 7));
        var splash = 0f;
        var height = 0f;
        foreach (var at in ToddlerCrib.Splashes)
        {
            var near = t - at;
            splash = MathF.Max(splash, Ease((near + 13) / 7) * (1 - Ease((near - 5) / 8)));
            if (near is > -13 and < 8) height = near < 0 ? Ease((near + 13) / 8) * (1 - Ease((near + 5) / 5)) : 0;
        }
        foreach (var left in new[] { true, false })
        {
            Hand(bed.Child, skeleton, bones, left, new(left ? -.055f : .055f, .60f, .115f), rinsing);
            Hand(bed.Child, skeleton, bones, left, new(left ? -.135f : .135f, .50f + .24f * height, .15f), splash * (1 - rinsing));
        }
    }

    private static void Stoop(Skeleton skeleton, BonePose[] bones, Vector3 shift)
    {
        if (shift.LengthSquared() < .000001f) return;
        Pose.ApplyHeadAdjustment(skeleton, bones, 0, bones);
        var index = GetSkeletonInfo(skeleton).IndexByNameIgnoreCase;
        var root = index["ROOT"];
        var (left, right) = (bones[index["L_FOOT"]].WorldTranslation, bones[index["R_FOOT"]].WorldTranslation);
        var turns = (bones[index["L_FOOT"]].WorldRotation, bones[index["R_FOOT"]].WorldRotation);
        bones[root] = bones[root] with { LocalTranslation = bones[root].LocalTranslation + shift };
        Pose.ApplyHeadAdjustment(skeleton, bones, 0, bones);
        foreach (var (thigh, shin, foot, planted, turn) in new[] { ("L_LEG", "L_LEG1", "L_FOOT", left, turns.Item1), ("R_LEG", "R_LEG1", "R_FOOT", right, turns.Item2) })
            AimLimb(bones, index[bones[index[thigh]].Parent], index[thigh], index[shin], index[foot], planted, 1, new(0, 0, 4),
                turn * Quaternion.Conjugate(bones[index[foot]].WorldRotation));
        Pose.ApplyHeadAdjustment(skeleton, bones, 0, bones);
    }

    private static void Shake(Skeleton skeleton, BonePose[] bones, float amount)
    {
        if (!GetSkeletonInfo(skeleton).IndexByNameIgnoreCase.TryGetValue("HEAD", out var head)) return;
        bones[head] = bones[head] with { LocalRotation = Quaternion.CreateFromAxisAngle(Vector3.UnitX, amount) * bones[head].LocalRotation };
        Pose.ApplyHeadAdjustment(skeleton, bones, 0, bones);
    }

    private static Func<float, float, float, Vector3> Bench(ToddlerCrib bed, XPerson adult)
    {
        var heading = AvatarDirection.Toward(bed.Center.X - adult.Position.X, bed.Center.Y - adult.Position.Y);
        var facing = Quaternion.Conjugate(Quaternion.CreateFromAxisAngle(Vector3.UnitY, AvatarDirection.LotFacingAngle(heading)));
        var (ax, ay) = bed.Along;
        var side = Math.Sign((adult.Position.X - bed.Place.X) * ay - (adult.Position.Y - bed.Place.Y) * ax);
        return (forward, near, height) =>
        {
            var x = (bed.Place.X - adult.Position.X) / 16f + ax * forward + ay * side * near;
            var y = (bed.Place.Y - adult.Position.Y) / 16f + ay * forward - ax * side * near;
            return Vector3.Transform(new Vector3(y, height, x), facing);
        };
    }

    private static void Hand(XPerson adult, Skeleton skeleton, BonePose[] bones, bool left, Vector3 at, float weight)
    {
        if (weight <= 0) return;
        Palm(skeleton, bones, left, at / (YouthSize(adult.Youth) * (adult.AnimatorBodyScale / 3)), weight);
    }

    private static void Palm(Skeleton skeleton, BonePose[] bones, bool left, Vector3 at, float weight, float offset = .195f)
    {
        if (weight > 0 && ReachPalm(skeleton, bones, left, at, weight, offset, -.3f, .985f))
            Pose.ApplyHeadAdjustment(skeleton, bones, 0, bones);
    }

    private static void Lean(Skeleton skeleton, BonePose[] bones, float amount)
    {
        var index = GetSkeletonInfo(skeleton).IndexByNameIgnoreCase;
        if (index.TryGetValue("SPINE", out var spine))
            bones[spine] = bones[spine] with { LocalRotation = Quaternion.CreateFromAxisAngle(Vector3.UnitY, amount) * bones[spine].LocalRotation };
        if (index.TryGetValue("NECK", out var neck))
            bones[neck] = bones[neck] with { LocalRotation = Quaternion.CreateFromAxisAngle(Vector3.UnitY, -.5f * amount) * bones[neck].LocalRotation };
        Pose.ApplyHeadAdjustment(skeleton, bones, 0, bones);
    }

    private static void Nod(Skeleton skeleton, BonePose[] bones, float amount)
    {
        if (!GetSkeletonInfo(skeleton).IndexByNameIgnoreCase.TryGetValue("HEAD", out var head)) return;
        bones[head] = bones[head] with { LocalRotation = Quaternion.CreateFromAxisAngle(Vector3.UnitY, amount) * bones[head].LocalRotation };
        Pose.ApplyHeadAdjustment(skeleton, bones, 0, bones);
    }

    private static float Between(float t, float from, float to, float ease) => Ease((t - from) / ease) * (1 - Ease((t - to + ease) / ease));

    private static Vector3 HeldBowl(XPerson adult, Skeleton skeleton, BonePose[] bones)
    {
        var index = GetSkeletonInfo(skeleton).IndexByNameIgnoreCase;
        var hips = bones[index["PELVIS"]];
        var turn = hips.WorldRotation * Quaternion.Conjugate(Pose.BindPose(skeleton)[index["PELVIS"]].WorldRotation);
        var front = Vector3.Transform(Vector3.UnitZ, turn);
        var level = Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.Atan2(front.X, front.Z));
        var size = YouthSize(adult.Youth) * (adult.AnimatorBodyScale / 3);
        var middle = hips.WorldTranslation * size;
        return new Vector3(middle.X, 0, middle.Z) + Vector3.Transform(new Vector3(.21f, 1.242f, .256f) * YouthSize(adult.Youth), level);
    }

    private static void Brace(XPerson adult, Skeleton skeleton, BonePose[] bones, Func<float, float, float, Vector3> at, bool right)
    {
        var hips = GetSkeletonInfo(skeleton).IndexByNameIgnoreCase["PELVIS"];
        var weight = Ease((.93f - bones[hips].WorldTranslation.Y / Pose.BindPose(skeleton)[hips].WorldTranslation.Y) / .16f);
        Hand(adult, skeleton, bones, true, at(right ? -.25f : .24f, .225f, .405f), weight);
        Hand(adult, skeleton, bones, false, at(right ? .24f : -.25f, .225f, .405f), weight);
    }

    private static void TuckLegs(Skeleton skeleton, BonePose[] bones, float weight)
    {
        Pose.ApplyHeadAdjustment(skeleton, bones, 0, bones);
        var index = GetSkeletonInfo(skeleton).IndexByNameIgnoreCase;
        var hips = bones[index["PELVIS"]].WorldTranslation;
        foreach (var (thigh, shin, foot) in new[] { ("L_LEG", "L_LEG1", "L_FOOT"), ("R_LEG", "R_LEG1", "R_FOOT") })
        {
            var side = MathF.Sign(bones[index[thigh]].WorldTranslation.X - hips.X);
            AimLimb(bones, index[bones[index[thigh]].Parent], index[thigh], index[shin], index[foot],
                hips + new Vector3(.22f * side, -.02f, .62f), weight, new(.1f * side, 3, .4f));
        }
        foreach (var (arm, elbow, hand) in new[] { ("L_ARM1", "L_ARM2", "L_HAND"), ("R_ARM1", "R_ARM2", "R_HAND") })
        {
            var wrist = bones[index[hand]].WorldTranslation;
            var kept = new Vector3(Math.Clamp(wrist.X, hips.X - .34f, hips.X + .34f), Math.Max(wrist.Y, hips.Y + .42f), Math.Clamp(wrist.Z, hips.Z - .1f, hips.Z + .8f));
            AimLimb(bones, index[bones[index[arm]].Parent], index[arm], index[elbow], index[hand], kept, weight, new(0, -.3f, -1));
        }
        Pose.ApplyHeadAdjustment(skeleton, bones, 0, bones);
    }

    private static void PrepareReach(ToddlerCarry pair, ToddlerCrib bed, Skeleton skeleton, BonePose[] bones, float alpha)
    {
        var adult = pair.Actor;
        var t = bed.StageFrame + alpha;
        if (bed.HoldingMeal && bed.Stage != TendingStage.Serve)
        {
            if (bed.Stage == TendingStage.ToSide) Hand(adult, skeleton, bones, false, HeldBowl(adult, skeleton, bones), 1);
            return;
        }
        if (bed.Stage == TendingStage.Serve)
        {
            var at = Bench(bed, adult);
            var forward = at(1, 0, 0).X > at(0, 0, 0).X;
            Lean(skeleton, bones, .34f * Between(t, 2, ToddlerCrib.ServeLength, 14));
            var set = Vector3.Lerp(HeldBowl(adult, skeleton, bones), at(.262f, .02f, TrayHeight + .01f), Ease(t / (ToddlerCrib.PutBowl - 1)));
            Hand(adult, skeleton, bones, false, set, 1 - Ease((t - ToddlerCrib.PutBowl) / 9));
            var open = ToddlerCrib.PutBowl + 12;
            Hand(adult, skeleton, bones, !forward, at(.25f + .13f * Ease((t - open) / 16), .215f, TrayHeight - .01f), Between(t, open - 10, ToddlerCrib.ServeLength, 10));
            return;
        }
        if (bed.Stage == TendingStage.Fill)
        {
            var at = Bench(bed, adult);
            var right = at(1, 0, 0).X > at(0, 0, 0).X;
            Brace(adult, skeleton, bones, at, right);
            var turn = .022f * MathF.Sin(t * .55f) * (Between(t, ToddlerCrib.TapOn - 8, ToddlerCrib.TapOn + 10, 6) + Between(t, ToddlerCrib.TapOff - 8, ToddlerCrib.TapOff + 10, 6));
            Hand(adult, skeleton, bones, !right, at(.352f + turn, .074f, .425f), Between(t, ToddlerCrib.TapOn - 18, ToddlerCrib.TapOff + 22, 14));
            var swirl = Between(t, ToddlerCrib.TapOn + 34, ToddlerCrib.TapOff - 6, 12);
            Hand(adult, skeleton, bones, right, at(.06f + .07f * MathF.Sin(t * .16f), .10f + .03f * MathF.Cos(t * .16f), .27f), swirl);
        }
    }

    private void TendReach(ToddlerCarry pair, ToddlerCrib bed, Skeleton skeleton, BonePose[] bones, float alpha)
    {
        if (!bed.Tending) return;
        var adult = pair.Actor;
        var at = Bench(bed, adult);
        var right = at(1, 0, 0).X > at(0, 0, 0).X;
        var loose = 1f;
        var t = bed.TendFrame + alpha;
        if (bed.LetGoTicks > 0 && bed.Kind != CribKind.HighChair)
        {
            t = bed.LetGoFrame;
            loose = 1 - Ease((bed.LetGoTicks + alpha) / 12);
        }
        if (bed.Kind == CribKind.HighChair)
        {
            var near = Between(t, 0, ToddlerCrib.FeedLength, 14);
            var (bite, u, raised, fly) = Spoonful(t);
            Lean(skeleton, bones, (.24f + .26f * raised + .05f * fly.Y) * near);
            Nod(skeleton, bones, (.46f - .20f * raised) * near);
            Hand(adult, skeleton, bones, !right, at(.38f - .13f * Ease((t - 3) / 13), .215f, TrayHeight - .01f), t < ToddlerCrib.TrayTicks + 6 ? Ease(t / 5) * (1 - Ease((t - 17) / 8)) : 0);
            var mouth = StateFor(bed.Child).Mouth is { } lips ? FromBed(bed, adult, lips) : (Vector3?)null;
            var stir = u < .22f ? MathF.Sin(u * 57) * Between(u, 0, .22f, .06f) : 0;
            var bowl = at(.262f + .022f * stir, .02f + .014f * stir, TrayHeight + .035f);
            var tip = Vector3.Lerp(bowl, mouth ?? at(.045f, .115f, .962f), raised) + new Vector3(0, .07f * raised * (1 - raised) * 4, 0) + at(.24f * fly.X, 0, .20f * fly.Y) - at(0, 0, 0);
            var level = Vector3.Normalize(at(0, 0, .02f) - at(.12f, .45f, .10f));
            var dip = Vector3.Normalize(at(.1f, 0, 0) - at(0, .32f, .34f));
            SpoonTo(adult, skeleton, bones, tip, Vector3.Normalize(Vector3.Lerp(dip, level, Ease(raised * 1.6f))), Between(t, ToddlerCrib.FirstBite - 14, ToddlerCrib.WipeStart + 12, 12));
            Hand(adult, skeleton, bones, false, at(.30f, right ? .10f : .215f, TrayHeight + .01f),
                bed.LetGoTicks > 0 ? 1 - Ease((bed.LetGoTicks - 1 + alpha) / 14) : Between(t, ToddlerCrib.FirstBite - 6, ToddlerCrib.WipeStart + 2, 14));
            var w = t - ToddlerCrib.WipeStart;
            var face = (mouth ?? at(.135f, .125f, .985f)) + at(.03f * MathF.Sin(w * .8f), .012f, .022f * MathF.Cos(w * .8f)) - at(0, 0, 0);
            var sweep = at(.27f + .035f * MathF.Sin(w * .19f), .02f + .14f * MathF.Cos(w * .30f), TrayHeight + .012f);
            var cloth = Vector3.Lerp(face, sweep, Ease((w - 32) / 12));
            Hand(adult, skeleton, bones, false, cloth, Between(w, 4, ToddlerCrib.WipeEnd - ToddlerCrib.WipeStart, 12));
            var o = t - ToddlerCrib.WipeEnd;
            Hand(adult, skeleton, bones, !right, at(.25f + .13f * Ease((o - 3) / 13), .215f, TrayHeight - .01f), Ease((o + 8) / 9) * (1 - Ease((o - 18) / 9)));
            return;
        }
        var working = loose * Between(t, ToddlerCrib.WashStart, ToddlerCrib.WashEnd - 10, 14);
        var hair = Between(t - ToddlerCrib.WashStart, 116, 182, 14);
        Lean(skeleton, bones, working * (.05f + .05f * MathF.Sin(t * .26f) + .10f * hair));
        Shake(skeleton, bones, working * .16f * MathF.Sin(t * .11f));
        Brace(adult, skeleton, bones, at, right);
        var scrub = (t - ToddlerCrib.WashStart) / 60;
        var place = MathF.Floor(scrub);
        var blend = Ease((scrub - place - .78f) / .22f);
        var scrubbing = Vector3.Lerp(Scrubbed((int)place), Scrubbed((int)place + 1), blend) +
            new Vector3(0, .026f * MathF.Sin(t * .52f), .020f * MathF.Cos(t * .52f));
        var pour = scrub - 3;
        if (pour > 0)
        {
            var scooped = Vector3.Lerp(at(.03f, .12f, .30f), at(-.08f, .16f, .74f), Ease((pour - .16f) / .24f) * (1 - Ease((pour - .72f) / .22f)));
            scrubbing = Vector3.Lerp(scrubbing, scooped, Ease(pour / .12f));
        }
        Hand(adult, skeleton, bones, false, scrubbing, loose * Between(t, ToddlerCrib.WashStart - 12, ToddlerCrib.WashEnd, 14));
        Hand(adult, skeleton, bones, true, at(right ? -.25f : .24f, .225f, .395f), loose * Between(t, ToddlerCrib.WashStart - 14, ToddlerCrib.WashEnd + 4, 14));

        Vector3 Scrubbed(int index) => (index % 4) switch
        {
            0 => at(-.05f, .13f, .44f),
            1 => at(-.17f, .06f, .47f),
            2 => at(-.10f, .06f, .70f),
            _ => at(.02f, .12f, .40f)
        };
    }

    private static (int Bite, float Through, float Raised, Vector2 Fly) Spoonful(float time)
    {
        var (bite, u) = ToddlerCrib.SpoonfulAt(time);
        if (bite != 2) return (bite, u, Ease((u - .20f) / .24f) - Ease((u - .70f) / .24f), default);
        var flying = Between(u, .16f, .62f, .10f);
        var (sin, cos) = MathF.SinCos((u - .20f) / .19f * MathF.Tau);
        return (bite, u, .55f * Ease((u - .10f) / .14f) + .45f * Ease((u - .60f) / .11f) - Ease((u - .84f) / .14f), flying * new Vector2(sin, cos));
    }

    private static Vector3 FromBed(ToddlerCrib bed, XPerson adult, Vector3 spot)
    {
        var heading = AvatarDirection.Toward(bed.Center.X - adult.Position.X, bed.Center.Y - adult.Position.Y);
        var facing = Quaternion.Conjugate(Quaternion.CreateFromAxisAngle(Vector3.UnitY, AvatarDirection.LotFacingAngle(heading)));
        return Vector3.Transform(spot + new Vector3((bed.Center.Y - adult.Position.Y) / 16f, 0, (bed.Center.X - adult.Position.X) / 16f), facing);
    }

    private static void SpoonTo(XPerson adult, Skeleton skeleton, BonePose[] bones, Vector3 tip, Vector3 along, float weight)
    {
        if (weight <= 0) return;
        var index = GetSkeletonInfo(skeleton).IndexByNameIgnoreCase;
        var (arm, wrist) = (index["L_ARM1"], index["L_HAND"]);
        var fingers = -Vector3.UnitY;
        fingers = Vector3.Normalize(fingers - along * Vector3.Dot(fingers, along));
        var palm = Vector3.Cross(fingers, along);
        var held = Quaternion.CreateFromRotationMatrix(new(fingers.X, fingers.Y, fingers.Z, 0, along.X, along.Y, along.Z, 0, palm.X, palm.Y, palm.Z, 0, 0, 0, 0, 1));
        var target = tip / (YouthSize(adult.Youth) * (adult.AnimatorBodyScale / 3)) - Vector3.Transform(new Vector3(.14f, .70f, .09f), held);
        var turn = Quaternion.Slerp(Quaternion.Identity, held * Quaternion.Conjugate(bones[wrist].WorldRotation), weight);
        if (AimLimb(bones, index[bones[arm].Parent], arm, index["L_ARM2"], wrist, target, weight, new(-1, -.4f, -.2f), turn))
            Pose.ApplyHeadAdjustment(skeleton, bones, 0, bones);
    }

    private static void EatAtTray(ToddlerCrib bed, Skeleton skeleton, BonePose[] bones, float alpha)
    {
        var t = bed.TendFrame + alpha;
        var (bite, u, raised, fly) = Spoonful(t);
        var wiped = Between(t - ToddlerCrib.WipeStart, 8, 46, 9);
        Lean(skeleton, bones, -.13f * wiped);
        Shake(skeleton, bones, wiped * (.34f + .22f * MathF.Sin((t - ToddlerCrib.WipeStart) * .34f)));
        var hungry = Between(t, ToddlerCrib.FirstBite - 24, ToddlerCrib.WipeStart + 50, 12);
        if (hungry <= 0) return;
        var chew = Between(u, .66f, 1, .08f) * MathF.Sin(t * .62f);
        Lean(skeleton, bones, hungry * (.05f + .44f * (bite == 2 ? MathF.Max(0, raised - .55f) / .45f : raised) - .16f * Between(u, .72f, 1, .08f) + .09f * chew + .10f * fly.Y));
        Shake(skeleton, bones, hungry * (.55f * fly.X + .30f * MathF.Sin((u - .72f) * 45) * (bite == 1 ? Between(u, .72f, 1, .07f) : 0)));
        Nod(skeleton, bones, -.30f * hungry * fly.Y);
        var drum = t > ToddlerCrib.WipeStart ? 0 : MathF.Max(Between(u, 0, .30f, .06f) * (bite == 1 ? 0 : 1), fly.Length());
        foreach (var left in new[] { true, false })
        {
            var beat = .5f + .5f * MathF.Sin(t * .42f + (left ? 0 : MathF.PI));
            beat *= beat;
            Hand(bed.Child, skeleton, bones, left, new(left ? -.085f : .085f, TrayHeight - .5785f + HipToSeat + .018f + .15f * beat * drum, .165f), hungry);
        }
    }

    private static float FacesHelper(ToddlerCrib bed, XPerson adult, float alpha)
    {
        if (bed is not { Kind: CribKind.HighChair, Tending: true }) return 0;
        var (ax, ay) = bed.Along;
        var side = Math.Sign((adult.Position.X - bed.Place.X) * ay - (adult.Position.Y - bed.Place.Y) * ax);
        return side * Between(bed.TendFrame + alpha, ToddlerCrib.FirstBite - 12, ToddlerCrib.WipeStart + 38, 14);
    }
}
