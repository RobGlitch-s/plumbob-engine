using System.Numerics;
using SimsEngine.Character;
using SimsEngine.Formats;

namespace SimsSimulation;

internal sealed partial class AvatarSceneGeometry
{
    private static void SitFromCrawl(Skeleton skeleton, BonePose[] sitting, BonePose[] crawling, float up, Quaternion turn, int side)
    {
        Pose.ApplyHeadAdjustment(skeleton, sitting, 0, sitting);
        Pose.ApplyHeadAdjustment(skeleton, crawling, 0, crawling);
        var index = GetSkeletonInfo(skeleton).IndexByNameIgnoreCase;
        var seat = sitting.ToArray();
        var facing = Quaternion.Conjugate(turn);
        var twist = Window(.02f, .36f) * (1 - Window(.52f, .94f));
        var yaw = Quaternion.CreateFromAxisAngle(Vector3.UnitY, .95f * side * twist);
        var pitch = Window(.06f, .62f);
        var hips = Window(.26f, .70f);
        var result = sitting;
        for (var i = 0; i < result.Length; i++)
        {
            var name = result[i].Name;
            var share = name.StartsWith("R_", StringComparison.Ordinal) || name.StartsWith("L_", StringComparison.Ordinal) ? Window(.1f, .8f) : pitch;
            var rotation = Quaternion.Slerp(seat[i].LocalRotation, crawling[i].LocalRotation, share);
            var translation = Vector3.Lerp(seat[i].LocalTranslation, crawling[i].LocalTranslation, name == "ROOT" ? hips : share);
            if (name == "ROOT")
            {
                rotation *= Quaternion.Conjugate(yaw);
                translation += At(.16f * twist, .10f * twist * (1 - hips), .10f * twist);
            }
            result[i] = result[i] with { LocalRotation = rotation, LocalTranslation = translation };
        }
        Pose.ApplyHeadAdjustment(skeleton, result, 0, result);
        YawBone(skeleton, result, "HEAD", .5f * side * Window(0, .16f) * (1 - Window(.34f, .7f)));
        var near = side > 0 ? "R" : "L";
        var far = side > 0 ? "L" : "R";
        Leg(far, Window(.30f, .70f), At(-1.05f, .34f, -.30f), At(-.30f, .42f, .52f), .10f);
        Leg(near, Window(.52f, .90f), At(.10f, .22f, -.30f), At(.62f, .46f, -.02f), .08f);
        Arm(near, At(.74f, .09f, .06f), Window(.03f, .26f), Window(.70f, .90f));
        Arm(far, At(.50f, .09f, .74f), Window(.12f, .36f), Window(.80f, 1));

        float Window(float from, float to) => Ease((up - from) / (to - from));
        Vector3 At(float across, float y, float z) => Vector3.Transform(new(across * side, y, z), facing);

        void Arm(string arm, Vector3 planted, float first, float second)
        {
            int upper = index[arm + "_ARM1"], lower = index[arm + "_ARM2"], wrist = index[arm + "_HAND"];
            var target = Vector3.Lerp(Vector3.Lerp(seat[wrist].WorldTranslation, planted, first), crawling[wrist].WorldTranslation, second);
            target.Y += .9f * first * (1 - first) + .7f * second * (1 - second);
            var flat = Quaternion.Slerp(yaw * crawling[wrist].WorldRotation, crawling[wrist].WorldRotation, second);
            var palm = Quaternion.Slerp(seat[wrist].WorldRotation, flat, first);
            AimLimb(result, index[result[upper].Parent], upper, lower, wrist, target, 1,
                Vector3.Transform(new(arm == "L" ? -1 : 1, -.2f, -.7f), facing), palm * Quaternion.Conjugate(result[wrist].WorldRotation));
            Pose.ApplyHeadAdjustment(skeleton, result, 0, result);
        }

        void Leg(string leg, float step, Vector3 footBy, Vector3 kneeBy, float lift)
        {
            int thigh = index[leg + "_LEG"], shin = index[leg + "_LEG1"], foot = index[leg + "_FOOT"];
            var target = Arc(seat[foot].WorldTranslation, footBy, crawling[foot].WorldTranslation);
            target.Y += lift * 4 * step * (1 - step);
            var knee = Arc(seat[shin].WorldTranslation, kneeBy, crawling[shin].WorldTranslation);
            BendLimb(skeleton, result, thigh, shin, foot, target, knee,
                Quaternion.Slerp(seat[foot].WorldRotation, crawling[foot].WorldRotation, step));

            Vector3 Arc(Vector3 a, Vector3 by, Vector3 b) => a * ((1 - step) * (1 - step)) + by * (2 * step * (1 - step)) + b * (step * step);
        }
    }

    private static void CrawlAround(Skeleton skeleton, BonePose[] pose, float phase, float delta)
    {
        Pose.ApplyHeadAdjustment(skeleton, pose, 0, pose);
        var index = GetSkeletonInfo(skeleton).IndexByNameIgnoreCase;
        var steps = Math.Max(1, (int)MathF.Round(Math.Abs(delta)));
        var rest = pose.ToArray();
        var ahead = Math.Sign(delta) * Math.Min(1, Math.Abs(delta));
        var busy = Ease(phase / .12f) * (1 - Ease((phase - .84f) / .16f));
        var root = index["ROOT"];
        var sway = MathF.Sin(phase * steps * MathF.Tau);
        pose[root] = pose[root] with { LocalTranslation = pose[root].LocalTranslation + new Vector3(0, -.03f * busy * (1 - MathF.Abs(sway)), 0) };
        Pose.ApplyHeadAdjustment(skeleton, pose, 0, pose);
        YawBone(skeleton, pose, "SPINE", .26f * ahead * busy);
        YawBone(skeleton, pose, "HEAD", .42f * ahead * Ease(phase / .08f) * (1 - Ease((phase - .72f) / .24f)));
        foreach (var left in new[] { true, false })
        {
            var side = left ? "L_" : "R_";
            Limb(side, false, left == delta > 0);
            Limb(side, true, left != delta > 0);
        }

        void Limb(string side, bool arm, bool first)
        {
            int upper = index[side + (arm ? "ARM1" : "LEG")], lower = index[side + (arm ? "ARM2" : "LEG1")], end = index[side + (arm ? "HAND" : "FOOT")];
            var time = phase * steps - (first ? 0 : .5f);
            var stride = Math.Clamp((int)MathF.Floor(time), 0, steps - 1);
            var swing = Math.Clamp((time - stride) / .5f, 0, 1);
            var placed = float.Lerp(Placed(stride - 1), Placed(stride), Ease(swing));
            var yaw = Quaternion.CreateFromAxisAngle(Vector3.UnitY, delta * (MathF.PI / 4) * (placed - Ease(phase)));
            var lift = MathF.Sin(swing * MathF.PI);
            lift *= lift;
            var target = Vector3.Transform(rest[end].WorldTranslation, yaw);
            var turned = yaw * rest[end].WorldRotation;
            if (arm)
            {
                target.Y += .26f * lift;
                AimLimb(pose, index[pose[upper].Parent], upper, lower, end, target, 1, new Vector3(side[0] == 'L' ? -1 : 1, 0, 0) * lift,
                    turned * Quaternion.Conjugate(pose[end].WorldRotation));
                Pose.ApplyHeadAdjustment(skeleton, pose, 0, pose);
                return;
            }
            target.Y += .05f * lift;
            var knee = Vector3.Transform(rest[lower].WorldTranslation, yaw) + new Vector3(0, .16f * lift, 0);
            BendLimb(skeleton, pose, upper, lower, end, target, knee, turned);

            float Placed(int stance) => stance < 0 ? 0 : stance >= steps - 1 ? 1 : Ease((stance + (first ? .75f : 1.25f)) / steps);
        }
    }

    private static void YawBone(Skeleton skeleton, BonePose[] pose, string name, float angle)
    {
        var index = GetSkeletonInfo(skeleton).IndexByNameIgnoreCase;
        if (angle == 0 || !index.TryGetValue(name, out var bone)) return;
        var world = Quaternion.CreateFromAxisAngle(Vector3.UnitY, angle) * pose[bone].WorldRotation;
        pose[bone] = pose[bone] with { LocalRotation = Quaternion.Conjugate(world) * pose[index[pose[bone].Parent]].WorldRotation };
        Pose.ApplyHeadAdjustment(skeleton, pose, 0, pose);
    }

    private static void BendLimb(Skeleton skeleton, BonePose[] pose, int upper, int lower, int end, Vector3 target, Vector3 joint, Quaternion endRotation)
    {
        var hip = pose[upper].WorldTranslation;
        var thigh = pose[lower].WorldTranslation - hip;
        var shin = pose[end].WorldTranslation - pose[lower].WorldTranslation;
        var line = pose[end].WorldTranslation - hip;
        float a = thigh.Length(), b = shin.Length();
        var reach = target - hip;
        var distance = Math.Clamp(reach.Length(), Math.Abs(a - b) + .001f, a + b - .001f);
        var axis = Vector3.Normalize(reach);
        var along = (a * a + distance * distance - b * b) / (2 * distance);
        var pole = joint - hip;
        pole = Vector3.Normalize(pole - axis * Vector3.Dot(axis, pole));
        var knee = axis * along + pole * MathF.Sqrt(Math.Max(0, a * a - along * along));
        var upperWorld = Frame(knee, axis) * Quaternion.Conjugate(Frame(thigh, line)) * pose[upper].WorldRotation;
        var lowerWorld = Frame(axis * distance - knee, axis) * Quaternion.Conjugate(Frame(shin, line)) * pose[lower].WorldRotation;
        var parent = GetSkeletonInfo(skeleton).IndexByNameIgnoreCase[pose[upper].Parent];
        pose[upper] = pose[upper] with { LocalRotation = Quaternion.Conjugate(upperWorld) * pose[parent].WorldRotation };
        pose[lower] = pose[lower] with { LocalRotation = Quaternion.Conjugate(lowerWorld) * upperWorld };
        pose[end] = pose[end] with { LocalRotation = Quaternion.Conjugate(endRotation) * lowerWorld };
        Pose.ApplyHeadAdjustment(skeleton, pose, 0, pose);

        static Quaternion Frame(Vector3 along, Vector3 line)
        {
            var x = Vector3.Normalize(along);
            var z = Vector3.Normalize(Vector3.Cross(x, line));
            var y = Vector3.Cross(z, x);
            return Quaternion.CreateFromRotationMatrix(new Matrix4x4(x.X, x.Y, x.Z, 0, y.X, y.Y, y.Z, 0, z.X, z.Y, z.Z, 0, 0, 0, 0, 1));
        }
    }
}
