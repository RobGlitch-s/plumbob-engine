using System.Numerics;
using SimsEngine.Character;
using SimsEngine.Formats;
using SimsEngine.Simulation;

namespace SimsSimulation;

internal sealed partial class AvatarSceneGeometry
{
    private static IReadOnlyList<BonePose> HugglePose(ToddlerHug hug, XPerson person, Skeleton skeleton,
        IReadOnlyList<BonePose> basis, float alpha)
    {
        var lead = person == hug.Actor;
        var name = hug.Declined ? (lead ? "NoHugA" : "NoHugT") : (lead ? "HuggleA" : "HuggleT");
        if (!YouthClothing.TryGetValue(person, out var outfit) ||
            outfit.Shape.Care?.GetValueOrDefault(name) is not { } keys) return basis;
        var t = float.Lerp(hug.PreviousFrame, hug.Frame, alpha);
        var phase = Math.Min(t, (hug.Declined ? 88 : 164) - t);
        var ground = ToddlerCrawl.IsDown(person);
        var settle = Ease(phase / 21);
        var forward = hug.Declined ? 0 : Math.Min(t, 176 - t) - (lead ? 37 : 41);
        var wrap = hug.Declined ? 0 : Ease((t - 57) / 19) * (1 - Ease((t - 98) / 17));
        var stepL = Ease(forward / 7) + Ease((forward - 14) / 7);
        var stepR = Ease((forward - 7) / 7) + Ease((forward - 21) / 7);
        var home = ground ? KneelSpot : 1.073f;
        var step = (1.291f - home) * .5f;
        var travel = home + (stepL + stepR) * step * .5f;
        var span = (stepL - stepR) * step * .5f;
        var sway = MathF.Sin(MathF.PI * Math.Clamp(forward / 7, 0, 4));
        var side = .115f * sway;
        var roll = -.25f * sway * MathF.Abs(sway);
        var tilt = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, roll);
        var depth = .12f * wrap;
        var planted = depth + (sway > 0 ? span : -span);
        var height = (ground ? .126f : .111f) + .19f * MathF.Abs(MathF.Sin(roll)) +
            MathF.Sqrt(.827f * .827f - planted * planted - side * side);
        var stand = !ground && phase < 21;
        var toe = 1.1f * Ease((phase - 4) / 13);
        var thigh = -.91f * MathF.Sin(MathF.PI * settle);
        var shin = 1.97f * Ease(phase / 17);
        var root = new Vector3(side, height, travel + depth);
        if (stand)
        {
            var drop = .197f * MathF.Cos(toe) + .418f * MathF.Sin(toe) + .827f * MathF.Cos(thigh) +
                .752f * MathF.Cos(shin) - .081f * Ease((phase - 1) / 8);
            var advance = .752f * MathF.Sin(shin) + .827f * MathF.Sin(thigh) +
                .394f * (1 - MathF.Cos(toe)) + .158f * MathF.Sin(toe) + .008f + .021f * MathF.Sin(MathF.PI * toe / 1.1f);
            root = Vector3.Lerp(new(0, drop, advance), root, Ease((phase - 18) / 3));
        }
        var shift = phase / (t < phase + .001f ? 33 : 25);
        var rising = ground && shift < 1;
        var up = Ease((shift - .66f) / .34f);
        var index = GetSkeletonInfo(skeleton).IndexByNameIgnoreCase;
        var bind = Pose.BindPose(skeleton);
        var result = PoseScratch(basis.Count);
        for (int i = 0; i < basis.Count; i++)
        {
            var bone = basis[i];
            if (rising && RisingBones.Contains(bone.Name)) { result[i] = bone; continue; }
            var rotation = bind[i].LocalRotation;
            var translation = bone.LocalTranslation;
            var weight = ground ? settle : Ease(phase / 5);
            if (bone.Name == "ROOT") translation = root;
            else if (bone.Name == "PELVIS")
            {
                translation = Vector3.Zero;
                rotation = Quaternion.Conjugate(bind[i].WorldRotation) * Quaternion.Conjugate(tilt) * bind[index[bone.Parent]].WorldRotation;
            }
            else if (bone.Name == "SPINE")
            {
                var lean = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, -.48f * wrap) *
                    Quaternion.CreateFromAxisAngle(Vector3.UnitX, .364f * wrap);
                rotation = Quaternion.Conjugate(bind[i].WorldRotation) * Quaternion.Conjugate(lean) * tilt * bind[index[bone.Parent]].WorldRotation;
            }
            else if (bone.Name is "L_LEG" or "R_LEG" or "L_LEG1" or "R_LEG1" or "L_FOOT" or "R_FOOT")
            {
                var left = bone.Name[0] == 'L';
                var stride = left ? stepL : stepR;
                var swing = MathF.Pow(MathF.Sin(stride * MathF.PI), 2);
                var hip = stand ? thigh : MathF.Asin((depth + (left ? -span : span)) / .827f);
                var knee = ground ? 1.65f + .21f * swing : shin + .13f * swing;
                var upper = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, -MathF.Asin(side / (.827f * MathF.Cos(hip)))) *
                    Quaternion.CreateFromAxisAngle(Vector3.UnitX, hip);
                var delta = bone.Name switch
                {
                    "L_LEG" or "R_LEG" => Quaternion.Conjugate(upper) * tilt,
                    "L_LEG1" or "R_LEG1" => Quaternion.CreateFromAxisAngle(Vector3.UnitX, -knee) *
                        Quaternion.CreateFromAxisAngle(Vector3.UnitY, ground ? (left ? -Splay : Splay) * (1 - Ease(stride)) : 0) * upper,
                    _ => Quaternion.CreateFromAxisAngle(Vector3.UnitX, knee - (ground ? 2.26f : toe))
                };
                rotation = Quaternion.Conjugate(bind[i].WorldRotation) * delta * bind[index[bone.Parent]].WorldRotation;
            }
            else if (keys.TryGetValue(bone.Name, out var track))
            {
                rotation = CareRotation(rotation, track, Math.Clamp(t, 16, hug.Declined ? 69 : 145));
                if (bone.Name == "HEAD") weight = Ease(phase / 14);
            }
            result[i] = bone with { LocalTranslation = Vector3.Lerp(bone.LocalTranslation, translation, weight), LocalRotation = Quaternion.Slerp(bone.LocalRotation, rotation, weight) };
        }
        if (rising) Rise();
        return result;

        void Rise()
        {
            Pose.ApplyHeadAdjustment(skeleton, result, 0, result);
            int body = index["ROOT"], pelvis = index["PELVIS"];
            var hip = (result[index["L_LEG"]].WorldTranslation + result[index["R_LEG"]].WorldTranslation) * .5f;
            var tuck = MathF.Acos(Math.Clamp((hip.Y - .156f) / .827f, 0, 1));
            var knees = Vector3.Lerp(new(hip.X, .156f, hip.Z + .827f * MathF.Sin(tuck)), new(0, .126f, KneelSpot), up);
            result[body] = result[body] with { LocalRotation = Quaternion.Slerp(result[body].LocalRotation, bind[body].LocalRotation, up) };
            var hips = Quaternion.Slerp(result[pelvis].WorldRotation, bind[pelvis].WorldRotation, up);
            result[pelvis] = result[pelvis] with { LocalTranslation = result[pelvis].LocalTranslation * (1 - up) };
            Pose.ApplyHeadAdjustment(skeleton, result, 0, result);
            Set(pelvis, hips, result[index[result[pelvis].Parent]].WorldRotation);
            Pose.ApplyHeadAdjustment(skeleton, result, 0, result);
            foreach (var side in new[] { "R", "L" })
            {
                var fold = Ease((shift - (side == "R" ? 0 : .22f)) / .48f);
                int thigh = index[side + "_LEG"], shin = index[side + "_LEG1"], foot = index[side + "_FOOT"];
                var from = (Thigh: result[thigh].WorldRotation, Shin: result[shin].WorldRotation, Foot: result[foot].WorldRotation);
                var upper = Swing(from.Thigh, thigh, (.25f, -1.78f), (.1f, -1.6f), (0, -tuck * (1 - up)));
                var lower = Swing(from.Shin, shin, (.35f, .15f), (1.5f, 1.5f), (Splay, 1.65f));
                var end = Swing(from.Foot, foot, (.35f, 0), (1.5f, 1.9f), (Splay, 2.26f));
                var floor = MathF.Min(0, Low()) * (1 - fold) + .02f * MathF.Min(1, fold * 8) + .07f * MathF.Sin(MathF.PI * fold);
                Place();
                for (var pass = 0; pass < 4 && fold < 1 && Low() is var low && low < floor; pass++)
                {
                    var reach = result[foot].WorldTranslation - result[thigh].WorldTranslation;
                    var lift = Quaternion.CreateFromAxisAngle(Vector3.Normalize(new(-reach.Z, 0, reach.X)), (floor - low) / new Vector2(reach.X, reach.Z).Length());
                    (upper, lower, end) = (lift * upper, lift * lower, lift * end);
                    Place();
                }

                float Low() => MathF.Min(result[foot].WorldTranslation.Y - .2f,
                    MathF.Min(result[index[side + "_TOE02"]].WorldTranslation.Y, result[index[side + "_TOE0"]].WorldTranslation.Y));
                void Place()
                {
                    Set(thigh, upper, result[index[result[thigh].Parent]].WorldRotation);
                    Set(shin, lower, upper);
                    Set(foot, end, lower);
                    Pose.ApplyHeadAdjustment(skeleton, result, 0, result);
                }
                Quaternion Swing(Quaternion start, int bone, (float Out, float Bend) lifted, (float Out, float Bend) aside, (float Out, float Bend) under)
                {
                    var (a, b, c) = (Turned(lifted), Turned(aside), Turned(under));
                    var middle = Quaternion.Slerp(a, b, fold);
                    return Quaternion.Slerp(Quaternion.Slerp(Quaternion.Slerp(start, a, fold), middle, fold),
                        Quaternion.Slerp(middle, Quaternion.Slerp(b, c, fold), fold), fold);
                    Quaternion Turned((float Out, float Bend) to) =>
                        Quaternion.CreateFromAxisAngle(Vector3.UnitY, side == "L" ? to.Out : -to.Out) *
                        Quaternion.CreateFromAxisAngle(Vector3.UnitX, to.Bend) * bind[bone].WorldRotation;
                }
            }
            Pose.ApplyHeadAdjustment(skeleton, result, 0, result);
            if (up == 0) return;
            var at = (result[index["L_LEG1"]].WorldTranslation + result[index["R_LEG1"]].WorldTranslation) * .5f;
            result[body] = result[body] with { LocalTranslation = result[body].LocalTranslation + knees - at };

            void Set(int bone, Quaternion world, Quaternion parent) =>
                result[bone] = result[bone] with { LocalRotation = Quaternion.Conjugate(world) * parent };
        }
    }

    private const float KneelSpot = .866f, Splay = .5f;
    private static readonly string[] RisingBones = ["ROOT", "PELVIS", "L_LEG", "R_LEG", "L_LEG1", "R_LEG1", "L_FOOT", "R_FOOT"];

    private static void CloseHuggle(ToddlerHug hug, XPerson person, Skeleton skeleton, BonePose[] bones, float alpha)
    {
        if (hug.Declined) return;
        var t = float.Lerp(hug.PreviousFrame, hug.Frame, alpha) - (person == hug.Actor ? 0 : 2);
        var reach = Ease((t - 61) / 8) * (1 - Ease((t - 106) / 7));
        if (reach == 0) return;
        var index = GetSkeletonInfo(skeleton).IndexByNameIgnoreCase;
        var scale = YouthSize(person.Youth) * (person.AnimatorBodyScale / 3);
        var pat = Ease((t - 78) / 6) * (1 - Ease((t - 84) / 5));
        var open = 1 - Ease((t - 70) / 7) * (1 - Ease((t - 97) / 7));
        Place(true, new(-.142f - .127f * open, .391f + .025f * open, .617f - .107f * open), new(.73f - .72f * open, -.21f, .65f));
        Place(false, new(.044f, .295f + .034f * pat, .699f + .024f * pat), new(-1f, .12f, .32f));
        Pose.ApplyHeadAdjustment(skeleton, bones, 0, bones);

        void Place(bool left, Vector3 target, Vector3 along)
        {
            var hold = left ? reach : Ease((t - 65) / 11) * (1 - Ease((t - 97) / 11));
            var upper = index[left ? "L_ARM1" : "R_ARM1"];
            var lower = index[left ? "L_ARM2" : "R_ARM2"];
            var hand = index[left ? "L_HAND" : "R_HAND"];
            var axis = Vector3.Transform(Vector3.UnitX, bones[hand].WorldRotation);
            var grip = Swing(axis, Vector3.Normalize(along));
            var wrist = target / scale - .146f * Vector3.Normalize(along);
            AimLimb(bones, index[bones[upper].Parent], upper, lower, hand, wrist, hold,
                new(left ? -4f : 1.6f, left ? -3.74f : -.4f, left ? -2.35f : .3f), Quaternion.Slerp(Quaternion.Identity, grip, hold));
        }
    }
}
