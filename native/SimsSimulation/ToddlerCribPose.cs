using System.Numerics;
using SimsEngine.Character;
using SimsEngine.Formats;
using SimsEngine.Simulation;

namespace SimsSimulation;

internal sealed partial class AvatarSceneGeometry
{
    private const float CribBase = .061f;

    private static float CribTime(ToddlerCrib bed, float alpha) =>
        bed.Moving || bed.Tending ? float.Lerp(bed.PreviousTransfer, bed.Transfer, alpha) : bed.Transfer;

    private static float RestTime(ToddlerCrib bed, float alpha) =>
        Math.Clamp(bed.Rest + (bed.Sleeping || bed.LyingDown ? alpha : -alpha), 0, 48);

    private static float Reclined(ToddlerCrib bed, float alpha) => Ease((RestTime(bed, alpha) - 12) / 32);

    private static Vector3 CribPath(CribKind kind, float t, Vector3 seat, Vector3 end)
    {
        var low = kind == CribKind.Bath;
        var rise = low ? 0 : Ease((t - 5) / 19);
        var over = Ease((t - (low ? 6 : 11)) / (low ? 24 : 31));
        var descend = Ease((t - (low ? 16 : 27)) / (low ? 34 : 25));
        var arc = Vector3.Lerp(new(-.036f, .81f, .424f), end, over);
        arc.Y = float.Lerp(.81f + .18f * rise, end.Y, descend);
        return Vector3.Lerp(seat, arc, Ease(t / 11));
    }

    private void ReachIntoCrib(ToddlerCarry pair, ToddlerCrib bed, Skeleton skeleton, BonePose[] bones, float alpha)
    {
        if (StateFor(pair.Actor).Cradle is not { } cradle) return;
        var t = CribTime(bed, alpha);
        var weight = 1 - Ease((t - 68) / 10);
        var gap = new Vector2(bed.Center.X - bed.Side.X, bed.Center.Y - bed.Side.Y).Length() / 16;
        var recline = Reclined(bed, alpha);
        var (tip, level) = MathF.SinCos(recline * MathF.PI / 2);
        var origin = CribPath(bed.Kind, t, cradle.Seat, new(0, SeatBase(bed), gap)) + new Vector3(0, .203f * (level - 1), .203f * tip);
        var open = Ease((t - 52) / 4.5f);
        var withdraw = Ease((t - 60) / 13);
        var teen = pair.Actor.Youth == YouthStage.Teen;
        var support = teen ? Ease((t - 17) / 11) * (1 - open) : 0;
        var tipping = Ease((RestTime(bed, alpha) - 8) / 10) * (1 - Ease((RestTime(bed, alpha) - 38) / 10));
        var spread = .113f - .016f * support + .19f * open - .05f * withdraw + .085f * tipping * (1 - open);
        var lift = (bed.Kind == CribKind.HighChair ? .5f : 1) * (.19f * Ease((t - 58) / 8) + .45f * withdraw);
        var scale = YouthSize(pair.Actor.Youth) * (pair.Actor.AnimatorBodyScale / 3);
        var ribs = origin + new Vector3(0, .54f + lift - .019f * support - .032f * Ease((t - 35) / 14) * (1 - open), (teen ? -.472f : -.34f) * withdraw);
        var scoop = 1 - Ease((t - 9) / 14);
        var left = ribs + new Vector3(-spread, 0, 0);
        var back = Vector3.Transform(new Vector3(.054f, .494f, .092f),
            Quaternion.CreateFromAxisAngle(Vector3.UnitY, cradle.Turn * (MathF.PI / 4)));
        var side = ribs + new Vector3(spread - .051f * scoop + .087f * scoop * (1 - scoop),
            .014f - .03f * scoop, .099f * scoop);
        var right = Vector3.Lerp(origin + back, side, Ease(t / 10));
        var elbow = -.3f + 2.45f * Ease((t - 36) / 14) * (1 - Ease((t - 65) / 9));
        var index = GetSkeletonInfo(skeleton).IndexByNameIgnoreCase;
        var arm = index["L_ARM1"];
        var hand = index["L_HAND"];
        var draw = Ease((t - 5) / 9);
        var rise = Ease((t - 13) / 10);
        var under = origin + new Vector3(-.083f - .129f * draw, .313f - .017f * draw, .012f);
        var across = Vector3.Normalize(new Vector3(1, .14f, -.15f));
        var axis = Vector3.Transform(Vector3.UnitX, bones[hand].WorldRotation);
        var roll = Quaternion.Slerp(Swing(axis, across), Quaternion.Identity, Ease((t - 10) / 10));
        var wrist = left / scale - .19f * axis;
        var targetHand = Vector3.Lerp(under / scale, wrist, rise);
        var pole = Vector3.Lerp(new(-2.2f, -.7f, .4f), new(-1, -.55f, elbow), rise);
        AimLimb(bones, index[bones[arm].Parent], arm, index["L_ARM2"], hand, targetHand, weight, pole, roll);
        ReachPalm(skeleton, bones, false, right / scale, weight, .195f, elbow);
        var stride = bed.Kind == CribKind.Crib ? Ease((t - 3) / 17) * (1 - Ease((t - 69) / 14)) : 0;
        if (stride > 0)
        {
            var thigh = index["R_LEG"];
            var foot = index["R_FOOT"];
            var target = bones[foot].WorldTranslation + new Vector3(.09f, 1.024f * (1 - stride), .826f) * stride;
            AimLimb(bones, index[bones[thigh].Parent], thigh, index["R_LEG1"], foot, target, 1, new(.08f, 0, 2 * stride));
        }
        Pose.ApplyHeadAdjustment(skeleton, bones, 0, bones);
    }

    private static IReadOnlyList<BonePose> CribRecovery(Skeleton skeleton, IReadOnlyList<BonePose> basis, float elapsed)
    {
        var bind = Pose.BindPose(skeleton);
        var result = PoseScratch(basis.Count);
        var weight = Ease(elapsed / 12);
        for (int i = 0; i < basis.Count; i++)
        {
            var bone = basis[i];
            var rotation = bind[i].LocalRotation;
            if (bone.Name == "HEAD")
                rotation = Quaternion.CreateFromAxisAngle(Vector3.UnitY, .38f * (1 - weight)) * rotation;
            if (bone.Name.Contains("ARM", StringComparison.Ordinal) || bone.Name.EndsWith("_HAND", StringComparison.Ordinal))
                rotation = bone.LocalRotation;
            result[i] = bone with
            {
                LocalRotation = Quaternion.Slerp(rotation, bone.LocalRotation, weight),
                LocalTranslation = Vector3.Lerp(bind[i].LocalTranslation, bone.LocalTranslation, weight)
            };
        }
        return result;
    }

    private static void Wriggle(Skeleton skeleton, BonePose[] bones, float weight, float time)
    {
        if (weight <= 0) return;
        Pose.ApplyHeadAdjustment(skeleton, bones, 0, bones);
        var index = GetSkeletonInfo(skeleton).IndexByNameIgnoreCase;
        var turn = bones[index["SPINE2"]].WorldRotation * Quaternion.Conjugate(Pose.BindPose(skeleton)[index["SPINE2"]].WorldRotation);
        var lively = .5f + .5f * MathF.Sin(time * .045f);
        lively = Ease((lively - .35f) / .3f) * (1 - Ease((time - 260) / 40));
        foreach (var left in new[] { true, false })
        {
            var side = left ? -1 : 1;
            var beat = MathF.Sin(time * .30f + (left ? 0 : MathF.PI));
            var shoulder = bones[index[left ? "L_ARM1" : "R_ARM1"]].WorldTranslation;
            var flopped = new Vector3(.62f * side, .42f, .08f);
            var grabbing = new Vector3((.10f + .05f * beat) * side, .16f + .14f * beat, .92f);
            ReachPalm(skeleton, bones, left, shoulder + Vector3.Transform(Vector3.Lerp(flopped, grabbing, lively), turn), weight, .16f, -.3f, .985f);
            var (thigh, shin, foot) = left ? ("L_LEG", "L_LEG1", "L_FOOT") : ("R_LEG", "R_LEG1", "R_FOOT");
            var kick = lively * weight * (.5f + .5f * beat);
            var ankle = bones[index[foot]].WorldTranslation;
            AimLimb(bones, index[bones[index[thigh]].Parent], index[thigh], index[shin], index[foot],
                ankle + Vector3.Transform(new Vector3(0, .42f, .50f), turn) * kick, 1, Vector3.Transform(new Vector3(.2f * side, .4f, 2), turn));
        }
        Shake(skeleton, bones, weight * .22f * MathF.Sin(time * .07f) * (1 - Ease((time - 260) / 40)));
        Pose.ApplyHeadAdjustment(skeleton, bones, 0, bones);
    }

    private static IReadOnlyList<BonePose> CribPose(ToddlerCrib bed, XPerson person, Skeleton skeleton,
        IReadOnlyList<BonePose> basis, IReadOnlyList<BonePose> free, float alpha)
    {
        var little = person == bed.Child;
        if (!YouthClothing.TryGetValue(bed.Child, out var outfit) || outfit.Shape.Lift is not { Length: >= 16 } lift ||
            outfit.Shape.Care is not { } care || !care.TryGetValue(little ? "CribT" : "CribA", out var keys) ||
            !care.TryGetValue("SleepT", out var sleep)) return basis;
        var t = CribTime(bed, alpha);
        var rest = RestTime(bed, alpha);
        var call = little && bed.CallFrame > 0 ? care.GetValueOrDefault("CallT") : null;
        var callWeight = bed.CallRelease == 0 ? 1f : 1 - Ease((bed.CallRelease + alpha) / ToddlerCrib.ReleaseLength);
        var time = bed.Age + alpha;
        var breathe = rest >= 48 ? time % 32 : 0;
        var recline = Reclined(bed, alpha);
        var reach = Ease((t - 24) / 24) * (1 - Ease((t - 58) / 21));
        var shift = .258f * Ease((t - 14) / 32) * (1 - Ease((t - 59) / 20));
        if (person.Youth == YouthStage.Teen)
            shift -= .058f * Ease((t - 29) / 11) * (1 - Ease((t - 40) / 6));
        var bow = bed.Kind switch { CribKind.HighChair => .12f, CribKind.Bath => .8f, _ => 1 };
        (reach, shift) = (reach * bow, shift * bow);
        var settled = bed.Kind == CribKind.Crib ? 0 : Ease((t - ToddlerCrib.Contact) / 15);
        var glance = little && settled > 0 && bed.Child.ToddlerCarry is { } helper ? FacesHelper(bed, helper.Actor, alpha) : 0;
        var pivot = Quaternion.CreateFromAxisAngle(Vector3.UnitX, shift);
        var index = GetSkeletonInfo(skeleton).IndexByNameIgnoreCase;
        var bind = Pose.BindPose(skeleton);
        var result = PoseScratch(basis.Count);
        for (int i = 0; i < basis.Count; i++)
        {
            var bone = basis[i];
            var rotation = bone.LocalRotation;
            var translation = bone.LocalTranslation;
            if (little)
            {
                var fixedPose = Ease(t / 17);
                var target = bind[i].LocalRotation;
                if (keys.TryGetValue(bone.Name, out var track))
                {
                    target = CareRotation(rotation, track, Math.Min(t, 80));
                    if (sleep.TryGetValue(bone.Name, out var lull))
                        target = Quaternion.Slerp(target, CareRotation(bind[i].LocalRotation, lull, 6 + rest + breathe),
                            MathF.Max(Ease((t - 70) / 14), Ease(rest / 14)));
                    if (call != null && call.TryGetValue(bone.Name, out var plea))
                        target = Quaternion.Slerp(target, CareRotation(target, plea, bed.CallFrame + alpha), callWeight);
                }
                else if (lift[12].ContainsKey(bone.Name))
                {
                    Quaternion Leg(int k)
                    {
                        var q = lift[k][bone.Name];
                        return Quaternion.Normalize(new(q[0], q[1], q[2], q[3]));
                    }
                    target = Quaternion.Slerp(Leg(12), Leg(13), Ease((t - 23) / 20));
                    target = Quaternion.Slerp(target, Leg(14), Ease((t - 44) / 15));
                    target = Quaternion.Slerp(target, Leg(15), recline);
                }
                if (settled > 0)
                {
                    target = Quaternion.Slerp(target, free[i].LocalRotation, settled);
                    if (bone.Name is "NECK" or "HEAD" && glance != 0)
                        target = Quaternion.CreateFromAxisAngle(Vector3.UnitX, .5f * glance) * target;
                    if (bone.Name == "PELVIS") translation = Vector3.Lerp(translation, bind[i].LocalTranslation, settled);
                }
                rotation = Quaternion.Slerp(rotation, target, fixedPose);
                if (bone.Name == "ROOT")
                {
                    var settle = Ease((t - ToddlerCrib.Contact) / 10) * (1 - recline);
                    translation = Vector3.Lerp(translation, new(0, 1.77f - .046f * settle, 0), fixedPose);
                    rotation *= Quaternion.CreateFromAxisAngle(Vector3.UnitX, 1.577f * recline);
                }
            }
            else
            {
                var support = Ease(t / 13) * (1 - Ease((t - 73) / 11));
                translation = Vector3.Lerp(translation, bind[i].LocalTranslation, support);
                var baseRotation = Quaternion.Slerp(rotation, bind[i].LocalRotation, support);
                rotation = keys.TryGetValue(bone.Name, out var track)
                    ? Quaternion.Slerp(CareRotation(rotation, track, t), rotation, Ease((t - 73) / 11)) : baseRotation;
                if (bone.Name == "HEAD" && bed.Kind == CribKind.Crib)
                    rotation = Quaternion.CreateFromAxisAngle(Vector3.UnitY, .38f * Ease((t - 74) / 10)) * rotation;
                if (bone.Name == "NECK")
                    rotation = Quaternion.CreateFromAxisAngle(Vector3.UnitY, -.34f * reach) * rotation;
                if (bone.Name == "SPINE")
                    rotation = Quaternion.CreateFromAxisAngle(Vector3.UnitY, (person.Youth == YouthStage.Teen ? .69f : .94f) * reach) * rotation;
                if (bone.Name == "ROOT")
                {
                    var ankle = (bind[index["L_FOOT"]].WorldTranslation + bind[index["R_FOOT"]].WorldTranslation) * .5f;
                    translation = ankle + Vector3.Transform(translation - ankle, pivot);
                    rotation *= Quaternion.Conjugate(pivot);
                }
                if (bone.Name is "L_FOOT" or "R_FOOT")
                {
                    var shin = bind[index[bone.Parent]].WorldRotation;
                    rotation *= Quaternion.Conjugate(shin) * pivot * shin;
                }
            }
            result[i] = bone with { LocalRotation = rotation, LocalTranslation = translation };
        }
        if (!little && bed.Kind == CribKind.Bath) Stoop(skeleton, result, new(0, -.80f * reach, 0));
        if (little && bed is { Kind: CribKind.Bath, Tending: true }) Bathe(bed, skeleton, result, alpha);
        if (little && bed.Kind == CribKind.Crib) Wriggle(skeleton, result, Ease((t - 74) / 10) * recline * (call != null ? 1 - callWeight : 1), time);
        if (little && bed.Kind == CribKind.Bath && settled > 0) TuckLegs(skeleton, result, settled);
        if (little && bed is { Kind: CribKind.HighChair, Tending: true }) EatAtTray(bed, skeleton, result, alpha);
        return result;
    }
}
