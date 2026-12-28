using System.Numerics;
using SimsEngine.Character;
using SimsEngine.Formats;
using SimsNative.Plugins;

namespace SimsSimulation;

internal sealed class PluginPose(AvatarSceneGeometry geometry, Skeleton skeleton, IReadOnlyList<BonePose> usual, float ahead) : IPluginPose
{
    private readonly IReadOnlyDictionary<string, int> index = Pose.BoneIndices(skeleton);
    private readonly BonePose[] bones = [.. usual];
    private bool empty;

    internal IReadOnlyList<BonePose> Bones => bones;
    public float Ahead => ahead;

    public void Clear() => empty = true;

    public void Play(string animation, float frame, float weight = 1, bool loop = false, bool inPlace = false)
    {
        var clip = geometry.ResolveAnimation(animation) ?? throw new InvalidDataException($"Missing installed animation {animation}");
        var previous = weight < 1 ? bones.ToArray() : null;
        var last = clip.Animation.PlaybackFrameCount;
        Pose.Sample(skeleton, clip.Animation, clip.Curves, loop ? frame % last : Math.Clamp(frame, 0, last - 1),
            empty ? null : bones, loop: loop, destination: bones);
        empty = false;
        if (inPlace)
        {
            var rest = Pose.Sample(skeleton, clip.Animation, clip.Curves, 0);
            foreach (var anchor in new[] { "ROOT", "PELVIS" })
                if (index.TryGetValue(anchor, out var bone))
                    bones[bone] = bones[bone] with
                    {
                        LocalTranslation = rest[bone].LocalTranslation with { Y = bones[bone].LocalTranslation.Y }
                    };
            Settle();
        }
        if (previous != null) Blend(previous, weight);
    }

    public void Restore(float share)
    {
        if (share > 0) Blend(usual, 1 - Math.Min(share, 1));
    }

    private void Blend(IReadOnlyList<BonePose> from, float weight)
    {
        for (var i = 0; i < bones.Length; i++)
            bones[i] = bones[i] with
            {
                LocalRotation = Quaternion.Slerp(from[i].LocalRotation, bones[i].LocalRotation, weight),
                LocalTranslation = Vector3.Lerp(from[i].LocalTranslation, bones[i].LocalTranslation, weight)
            };
        Settle();
    }

    private void Settle() => Pose.ApplyHeadAdjustment(skeleton, bones, 0, bones);

    private int Find(string bone) => index.TryGetValue(bone, out var found) ? found : throw new ArgumentException($"This Sim has no bone {bone}");

    public Vector3 Position(string bone) => bones[Find(bone)].WorldTranslation;
    public Quaternion Rotation(string bone) => bones[Find(bone)].WorldRotation;

    public void Turn(params (string Bone, Quaternion By)[] turns)
    {
        foreach (var (name, by) in turns)
        {
            var bone = bones[Find(name)];
            var parent = index.TryGetValue(bone.Parent, out var above) ? bones[above].WorldRotation : Quaternion.Identity;
            bones[Find(name)] = bone with { LocalRotation = Quaternion.Conjugate(by * bone.WorldRotation) * parent };
        }
        Settle();
    }

    public void Reach(PluginLimb limb, Vector3 position, float weight, Vector3 bend, Quaternion? turnEnd = null)
    {
        var (upper, lower, end) = limb switch
        {
            PluginLimb.LeftArm => ("L_ARM1", "L_ARM2", "L_HAND"),
            PluginLimb.RightArm => ("R_ARM1", "R_ARM2", "R_HAND"),
            PluginLimb.LeftLeg => ("L_LEG", "L_LEG1", "L_FOOT"),
            _ => ("R_LEG", "R_LEG1", "R_FOOT")
        };
        if (weight > 0 && AvatarSceneGeometry.AimLimb(bones, Find(bones[Find(upper)].Parent), Find(upper), Find(lower), Find(end), position,
            weight, bend, turnEnd))
            Settle();
    }

    public void StepAround(float progress, float eighths)
    {
        AvatarSceneGeometry.TurnStep(skeleton, bones, progress, eighths, false, false);
        Settle();
    }
}
