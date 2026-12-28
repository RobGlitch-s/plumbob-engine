using System.Numerics;
using SimsEngine.Character;
using SimsEngine.Formats;
using SimsEngine.Simulation;

namespace SimsSimulation;

internal sealed partial class AvatarSceneGeometry
{
    private static IReadOnlyList<BonePose> StoryPose(ToddlerStory story, XPerson person, Skeleton skeleton,
        IReadOnlyList<BonePose> basis, float alpha)
    {
        if (!YouthClothing.TryGetValue(story.Listener, out var outfit) ||
            outfit.Shape.Care?.GetValueOrDefault("StoryT") is not { } keys ||
            outfit.Shape.Lift is not { Length: > 11 } lift) return basis;
        var reading = story.Reader == person;
        var kneeling = !reading && ToddlerCrawl.IsDown(person);
        var time = (story.Frame + alpha) % 216;
        var frame = story.Settle + (story.Leaving ? -alpha : alpha);
        var settle = Ease(frame / 24f);
        var turn = AvatarDirection.Toward(story.Listener.Position.X - story.Reader.Position.X,
            story.Listener.Position.Y - story.Reader.Position.Y);
        var glance = Ease((time - 57) / 17) * (1 - Ease((time - 89) / 16)) +
            Ease((time - 146) / 13) * (1 - Ease((time - 176) / 19));
        var bind = Pose.BindPose(skeleton);
        var result = PoseScratch(basis.Count);
        for (int i = 0; i < basis.Count; i++)
        {
            var bone = basis[i];
            var rotation = bone.LocalRotation;
            var translation = bone.LocalTranslation;
            if (reading)
            {
                if (bone.Name == "HEAD")
                {
                    var direction = AvatarDirection.ShortestDelta(person[ObjectData.Direction], turn);
                    var waiting = Between(story.Watched % 130, 52, 92, 14) * (1 - settle);
                    var look = -Math.Clamp(direction, -.8f, .8f) * .9f * (glance * settle + waiting);
                    var nod = (.042f * MathF.Sin(time * .2f) + .16f * glance) * settle + .16f * waiting;
                    rotation = Quaternion.CreateFromAxisAngle(Vector3.UnitX, look) *
                        Quaternion.CreateFromAxisAngle(Vector3.UnitY, nod) * rotation;
                }
            }
            else
            {
                var target = bind[i].LocalRotation;
                if (keys.TryGetValue(bone.Name, out var track))
                    target = CareRotation(target, track, Math.Clamp(time, 9, 208));
                else if (kneeling && lift[11].TryGetValue(bone.Name, out var q))
                    target = Quaternion.Normalize(new(q[0], q[1], q[2], q[3]));
                else if (!kneeling) target = rotation;
                var weight = bone.Name == "HEAD" ? Ease(frame / 15f) : settle;
                rotation = Quaternion.Slerp(rotation, target, weight);
                if (kneeling && bone.Name == "ROOT")
                    translation = Vector3.Lerp(translation, new Vector3(0, .91f, -.5f), settle);
            }
            result[i] = bone with { LocalTranslation = translation, LocalRotation = rotation };
        }
        if (reading) Narrate(skeleton, result, time, settle, AvatarDirection.ShortestDelta(person[ObjectData.Direction], turn) > 0);
        else if (kneeling && story.Leaving)
        {
            Pose.ApplyHeadAdjustment(skeleton, result, 0, result);
            var down = Between(frame, 1, 23, 9);
            Lean(skeleton, result, .16f * down);
            Hand(person, skeleton, result, true, new(-.17f, .02f, .06f), down);
        }
        else if (kneeling)
        {
            Pose.ApplyHeadAdjustment(skeleton, result, 0, result);
            var index = GetSkeletonInfo(skeleton).IndexByNameIgnoreCase;
            var (shoulder, elbow, wrist) = (result[index["R_ARM1"]].WorldTranslation, result[index["R_ARM2"]].WorldTranslation, result[index["R_HAND"]].WorldTranslation);
            var arm = Vector3.Distance(shoulder, elbow) + Vector3.Distance(elbow, wrist);
            var stretched = Vector3.Distance(shoulder, wrist) / arm;
            if (stretched > .8f && wrist.Y > shoulder.Y)
                AimLimb(result, index[result[index["R_ARM1"]].Parent], index["R_ARM1"], index["R_ARM2"], index["R_HAND"],
                    shoulder + (wrist - shoulder) * (.8f / stretched), Ease((stretched - .8f) / .1f), new(1, -.7f, -.2f));
            Pose.ApplyHeadAdjustment(skeleton, result, 0, result);
        }
        return result;
    }

    private static void Narrate(Skeleton skeleton, BonePose[] bones, float time, float settle, bool near)
    {
        Pose.ApplyHeadAdjustment(skeleton, bones, 0, bones);
        var telling = Between(time, 96, 144, 12) * settle;
        var page = (Between(time, 24, 50, 9) + Between(time, 186, 212, 9)) * settle;
        var sharing = (Between(time, 57, 105, 15) + Between(time, 146, 195, 15)) * settle;
        Lean(skeleton, bones, .10f * sharing - .10f * telling);
        var index = GetSkeletonInfo(skeleton).IndexByNameIgnoreCase;
        var shoulder = bones[index["R_ARM1"]].WorldTranslation;
        var high = .5f + .5f * MathF.Sin((time - 100) * .28f);
        Palm(skeleton, bones, false, shoulder + (near ? new Vector3(.62f + .16f * high, -.10f + .34f * high, .72f) : new(-.62f - .12f * high, -.42f + .24f * high, .86f)), telling);
        var book = bones[index["L_HAND"]].WorldTranslation;
        var across = Ease((time % 162 - 32) / 11);
        Palm(skeleton, bones, false, book + new Vector3(float.Lerp(.62f, .10f, across), .26f + .14f * MathF.Sin(MathF.PI * across), .10f), page);
    }
}
