using SimsEngine.Character;
using SimsEngine.Formats;
using SimsEngine.Simulation;
using SimsSimulation;
using Xunit;

namespace SimsEngine.Tests.E2E;

[Collection("Neighborhoods")]
[Trait("Suite", "E2E")]
public sealed class StandingGestureTests
{
    [Theory]
    [InlineData("a2a-soc-celeb-complimentee-listen-attentive")]
    [InlineData("a2c-joker1-tell")]
    [InlineData("a2c-joker1-counterresponse-positive")]
    [InlineData("a2c-joker1-counterresponse-negative")]
    [InlineData("c2a-jokee1-listen")]
    [InlineData("c2a-jokee1-respond-positive")]
    [InlineData("c2a-jokee1-respond-negative")]
    public void StandingGestureKeepsBothFeetThroughFadeAndReload(string name)
    {
        var index = AvatarAnimations.GetSharedIndex(E2EHarness.RequireGameDir(), null);
        var rig = index.ParsedFiles.SelectMany(f => f.Data.Skeletons)
            .First(s => s.Name.Equals(name[0] == 'a' ? "adult" : "child", StringComparison.OrdinalIgnoreCase));
        AvatarSceneGeometry.AnimationSource Source(string key)
        {
            var anim = index.AnimationsByName[key][0];
            var file = index.CurveFiles[anim.CurveName + ".cfp"][0];
            return new(anim, AnimationCurveFile.Read(file.Read(), file.Name, anim.TranslationCount, anim.RotationCount));
        }
        var source = Source(name);
        var standing = Source(name[0] + "2o-standing-loop");
        var basis = Pose.Sample(rig, standing.Animation, standing.Curves, 0);
        var clip = new AvatarAnimationClip(name, source.Animation.PlaybackFrameCount, []);
        var playback = new AvatarAnimationPlayback(clip with { UseStandingBase = true }, false, false);
        var restored = AvatarAnimationPlayback.RestoreState(playback.SaveState());
        var original = new AvatarAnimationPlayback(clip, false, false);
        Assert.NotSame(basis, source.SampleBase(rig, original, 0, basis, 1));
        var bones = Pose.BoneIndices(rig);
        int[] anchors = [bones["ROOT"], bones["PELVIS"], bones["L_FOOT"], bones["R_FOOT"], bones["L_TOE0"], bones["R_TOE0"]];
        for (int i = 0; i < clip.FrameCount + 4; i++)
        {
            var frame = Math.Min(clip.FrameCount - 1, i + .5f);
            var weight = 1f - .21f * Math.Max(0, i - clip.FrameCount + 1);
            var pose = source.SampleBase(rig, restored, frame, basis, weight);
            Assert.Equal(basis[bones["SPINE"]], pose[bones["SPINE"]]);
            foreach (var bone in anchors)
                Assert.True(System.Numerics.Vector3.Distance(basis[bone].WorldTranslation, pose[bone].WorldTranslation) < .0001f);
        }
    }
}
