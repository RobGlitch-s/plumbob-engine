using System.Numerics;
using SimsEngine.Character;
using SimsEngine.Formats;
using SimsEngine.Simulation;

namespace SimsSimulation;

internal sealed partial class AvatarSceneGeometry
{
    private const uint Newspaper = 0xe6b26801;
    private static readonly Vector3 FoldedCenter = new(.264f, .101f, .229f);
    private static readonly Vector3 FoldedNormal = Vector3.Normalize(new Vector3(-.143f, .099f, .985f));

    private static Vector3 PaperGripCenter(float grip) => FoldedCenter - FoldedNormal * (.032f * grip);

    private static void ReachFloorObject(XPerson person, Skeleton skeleton, BonePose[] pose,
        (ObjectPosition Position, uint Guid, short Direction) pickup, float alpha, Func<float, float, float> elevation)
    {
        var item = pickup.Position;
        if (person.Position.Height != item.Height || person[PersonData.Sitting] != 0 ||
            !GetSkeletonInfo(skeleton).IndexByNameIgnoreCase.TryGetValue("R_HAND", out var wrist)) return;
        var scale = YouthSize(person.Youth) * (person.AnimatorBodyScale / 3);
        var hand = Pose.RegistrationTranslation(pose[wrist], "Palm") * scale;
        var weight = Ease((.40f - hand.Y) / .28f);
        var folded = pickup.Guid == Newspaper && !PersonAgeCategory.IsChild(person);
        var roll = folded ? PaperGrip(person.AnimationPlayback!, alpha) : 0;
        if (weight <= 0 && roll <= 0 || scale.X <= 0) return;
        var x = (person.AnimatorRootX ?? person.Position.X) + person.AnimatorDisplacementX;
        var y = (person.AnimatorRootY ?? person.Position.Y) + person.AnimatorDisplacementY;
        var direction = AvatarDirection.RootDirection(person.AnimatorRootDirection, person[ObjectData.Direction],
            person.AnimatorDisplacementDirection, null);
        var inverse = Quaternion.CreateFromAxisAngle(Vector3.UnitY, -AvatarDirection.LotFacingAngle(direction));
        var target = Vector3.Transform(new Vector3((item.Y - y) / 16, hand.Y, (item.X - x) / 16), inverse);
        if (target.Z <= 0 || target.Z > 1.5f || Math.Abs(target.X) > .6f) return;
        var rise = (elevation(item.X / 16f, item.Y / 16f) - elevation(x / 16f, y / 16f)) / 40;
        target.Y += rise;
        if (folded)
        {
            var index = GetSkeletonInfo(skeleton).IndexByNameIgnoreCase;
            if (!index.TryGetValue("R_ARM1", out var upper) || !index.TryGetValue("R_ARM2", out var lower) ||
                !index.TryGetValue(pose[upper].Parent, out var parent)) return;
            var handTurn = Quaternion.CreateFromAxisAngle(Vector3.UnitX, 2.92f * roll);
            var grip = pose[wrist].WorldRotation * handTurn;
            var flatten = Swing(Vector3.Transform(FoldedNormal, grip), -Vector3.UnitY);
            var turn = Quaternion.Slerp(Quaternion.Identity, flatten, weight) * grip;
            target.Y = rise + .047f + Math.Max(0, hand.Y - .08f);
            var goal = target / scale - Vector3.Transform(PaperGripCenter(roll), turn);
            var point = Vector3.Lerp(pose[wrist].WorldTranslation, goal, weight);
            if (weight > 0) LeanIntoReach(skeleton, pose, upper, lower, wrist, point);
            var delta = turn * Quaternion.Conjugate(pose[wrist].WorldRotation);
            if (AimLimb(pose, parent, upper, lower, wrist, point, 1, new Vector3(1, -.55f, -.3f) * weight, delta, 2.12f * roll))
                Pose.ApplyHeadAdjustment(skeleton, pose, 0, pose);
            return;
        }
        if (Vector3.DistanceSquared(target, hand) > .36f) return;
        if (ReachPalm(skeleton, pose, false, target / scale, weight, .5f))
            Pose.ApplyHeadAdjustment(skeleton, pose, 0, pose);
    }

    private static float PaperGrip(AvatarAnimationPlayback playback, float alpha)
    {
        var time = SocialGestures.SampleFrame(playback, alpha);
        return Ease((time - 13) / 15) * (1 - Ease((time - 32) / 15));
    }

    private static Matrix4x4 PaperAlignment(XPerson person, float direction, float alpha)
    {
        if (person.AnimationPlayback is not { FloorPickup: { Guid: Newspaper } pickup } playback ||
            !person.ReachAnimationActive || PersonAgeCategory.IsChild(person)) return Matrix4x4.Identity;
        var turn = MathF.IEEERemainder((direction - pickup.Direction) * MathF.PI / 4 - .145f, MathF.PI);
        var grip = PaperGrip(playback, alpha);
        var rotation = Quaternion.CreateFromAxisAngle(FoldedNormal, turn * grip);
        return Matrix4x4.CreateTranslation(-FoldedCenter) * Matrix4x4.CreateFromQuaternion(rotation) *
            Matrix4x4.CreateTranslation(PaperGripCenter(grip));
    }

    private static void LeanIntoReach(Skeleton skeleton, BonePose[] pose, int upper, int lower, int wrist, Vector3 goal)
    {
        var index = GetSkeletonInfo(skeleton).IndexByNameIgnoreCase;
        if (!index.TryGetValue("SPINE", out var spine) || !index.TryGetValue(pose[spine].Parent, out var parent)) return;
        var shoulder = pose[upper].WorldTranslation;
        var elbow = pose[lower].WorldTranslation;
        var length = Vector3.Distance(shoulder, elbow) + Vector3.Distance(elbow, pose[wrist].WorldTranslation);
        var reach = goal - shoulder;
        var gap = reach.Length() - length + .018f;
        if (gap <= 0) return;
        var pivot = shoulder - pose[spine].WorldTranslation;
        var axis = Vector3.Cross(pivot, Vector3.Normalize(reach));
        var radius = axis.Length();
        if (radius < .01f) return;
        var bend = Quaternion.CreateFromAxisAngle(axis / radius, MathF.Min(.21f, gap / radius));
        var world = bend * pose[spine].WorldRotation;
        pose[spine] = pose[spine] with { LocalRotation = Quaternion.Conjugate(world) * pose[parent].WorldRotation };
        Pose.ApplyHeadAdjustment(skeleton, pose, 0, pose);
    }

    internal static Quaternion Swing(Vector3 from, Vector3 to)
    {
        var cross = Vector3.Cross(from, to);
        var w = MathF.Sqrt(from.LengthSquared() * to.LengthSquared()) + Vector3.Dot(from, to);
        return w < 1e-7f ? Quaternion.Identity : Quaternion.Normalize(new Quaternion(cross, w));
    }

    private static bool ReachPalm(Skeleton skeleton, BonePose[] pose, bool left, Vector3 palm,
        float weight, float handOffset, float elbowForward = -.3f, float extension = 1)
    {
        var index = GetSkeletonInfo(skeleton).IndexByNameIgnoreCase;
        if (!index.TryGetValue(left ? "L_ARM1" : "R_ARM1", out var upper) ||
            !index.TryGetValue(left ? "L_ARM2" : "R_ARM2", out var lower) ||
            !index.TryGetValue(left ? "L_HAND" : "R_HAND", out var wrist) ||
            !index.TryGetValue(pose[upper].Parent, out var parent)) return false;
        var outward = new Vector3(left ? -1 : 1, -.55f, elbowForward);
        var target = palm - Vector3.Transform(new Vector3(handOffset, 0, 0), pose[wrist].WorldRotation);
        if (extension < 1)
        {
            var shoulder = pose[upper].WorldTranslation;
            var elbow = pose[lower].WorldTranslation;
            var limit = extension * (Vector3.Distance(shoulder, elbow) + Vector3.Distance(elbow, pose[wrist].WorldTranslation));
            if (Vector3.DistanceSquared(target, shoulder) > limit * limit)
                target = shoulder + Vector3.Normalize(target - shoulder) * limit;
        }
        return AimLimb(pose, parent, upper, lower, wrist, target, weight, outward);
    }

    internal static bool TurnStep(Skeleton skeleton, BonePose[] pose, float phase, float delta, bool crawling, bool seated = false)
    {
        var index = GetSkeletonInfo(skeleton).IndexByNameIgnoreCase;
        bool Step(bool left, bool arm)
        {
            var (start, middle, tip) = (arm, left) switch
            {
                (true, true) => ("L_ARM1", "L_ARM2", "L_HAND"),
                (true, false) => ("R_ARM1", "R_ARM2", "R_HAND"),
                (false, true) => ("L_LEG", "L_LEG1", "L_FOOT"),
                _ => ("R_LEG", "R_LEG1", "R_FOOT")
            };
            if (!index.TryGetValue(start, out var upper) || !index.TryGetValue(middle, out var lower) ||
                !index.TryGetValue(tip, out var end) ||
                !index.TryGetValue(pose[upper].Parent, out var parent)) return false;
            var first = (left == (delta < 0)) != arm;
            float swing = Math.Clamp((phase - (first ? 0 : .46f)) / .54f, 0, 1);
            var grounded = arm && seated ? 1 - Ease((pose[end].WorldTranslation.Y - .2f) / .3f) : 1;
            if (grounded == 0) return false;
            var angle = delta * (MathF.PI / 4) * (Ease(swing) - Ease(phase)) * grounded;
            var yaw = Quaternion.CreateFromAxisAngle(Vector3.UnitY, angle);
            var lift = MathF.Sin(swing * MathF.PI) * grounded;
            var target = Vector3.Transform(pose[end].WorldTranslation, yaw);
            var tucked = seated && !arm;
            if (tucked)
            {
                var hip = pose[upper].WorldTranslation;
                target = Vector3.Lerp(target, hip with { Y = target.Y }, .32f * lift * lift);
            }
            if (!crawling)
                target.Y = float.Lerp(target.Y, Pose.BindPose(skeleton)[end].WorldTranslation.Y,
                    Ease(phase * 8) * Ease((1 - phase) * 8));
            target.Y += (tucked ? .16f : crawling ? .12f : .19f) * lift * lift;
            var pole = arm ? new Vector3(left ? -1 : 1, 0, 0) : tucked ? new Vector3(left ? -1.1f : 1.1f, .9f, .7f) : Vector3.UnitZ;
            return AimLimb(pose, parent, upper, lower, end, target, 1, pole * lift, yaw);
        }
        var moved = Step(true, false) | Step(false, false);
        if (crawling) moved |= Step(true, true) | Step(false, true);
        return moved;
    }

    private static bool StepIntoStance(Skeleton skeleton, BonePose[] pose, float frame)
    {
        if (frame is <= 2 or >= 75 or >= 11 and <= 63) return false;
        var index = GetSkeletonInfo(skeleton).IndexByNameIgnoreCase;
        if (!index.TryGetValue("R_LEG", out var thigh) || !index.TryGetValue("R_LEG1", out var shin) ||
            !index.TryGetValue("R_FOOT", out var foot) || !index.TryGetValue(pose[thigh].Parent, out var pelvis))
            return false;
        var step = frame < 11 ? (frame - 2) / 9 : (75 - frame) / 12;
        var amount = MathF.Sin(step * MathF.PI);
        var target = pose[foot].WorldTranslation + Vector3.UnitY * (.19f * amount * amount);
        return AimLimb(pose, pelvis, thigh, shin, foot, target, 1, new Vector3(.1f, 0, 1) * amount);
    }

    internal static bool AimLimb(BonePose[] pose, int parent, int upper, int lower, int wrist,
        Vector3 target, float weight, Vector3 outward, Quaternion? endTurn = null, float twist = 0)
    {
        var shoulder = pose[upper].WorldTranslation;
        var arm = pose[lower].WorldTranslation - shoulder;
        var forearm = pose[wrist].WorldTranslation - pose[lower].WorldTranslation;
        var hand = (endTurn ?? Quaternion.Identity) * pose[wrist].WorldRotation;
        var reach = Vector3.Lerp(pose[wrist].WorldTranslation, target, weight) - shoulder;
        var a = arm.Length();
        var b = forearm.Length();
        if (a < .001f || b < .001f || reach.LengthSquared() < .0001f) return false;
        var axis = Vector3.Normalize(reach);
        var distance = Math.Clamp(reach.Length(), Math.Abs(a - b) + .001f, a + b - .001f);
        var along = (a * a + distance * distance - b * b) / (2 * distance);
        var pole = arm - axis * Vector3.Dot(axis, arm);
        pole += (outward - axis * Vector3.Dot(axis, outward)) * (.34f * weight);
        if (pole.LengthSquared() < .00001f) return false;
        var elbow = axis * along + Vector3.Normalize(pole) * MathF.Sqrt(Math.Max(0, a * a - along * along));
        var end = axis * distance - elbow;
        var upperWorld = Swing(arm, elbow) * pose[upper].WorldRotation;
        var lowerWorld = Swing(forearm, end) * pose[lower].WorldRotation;
        if (twist != 0) lowerWorld = Quaternion.CreateFromAxisAngle(Vector3.Normalize(end), twist) * lowerWorld;
        pose[upper] = pose[upper] with { LocalRotation = Quaternion.Conjugate(upperWorld) * pose[parent].WorldRotation };
        pose[lower] = pose[lower] with { LocalRotation = Quaternion.Conjugate(lowerWorld) * upperWorld };
        pose[wrist] = pose[wrist] with { LocalRotation = Quaternion.Conjugate(hand) * lowerWorld };
        return true;
    }
}
