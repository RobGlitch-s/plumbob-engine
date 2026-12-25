using SimsEngine.Character;
using SimsEngine.Formats;
using SimsEngine.Simulation;
using SimsSimulation;
using Xunit;

namespace SimsEngine.Tests.E2E;

[Collection("Neighborhoods")]
[Trait("Suite", "E2E")]
public sealed class ElderMovementTests
{
    [Theory]
    [InlineData("a2o-bookshelf-read-sitting-loop1", true)]
    [InlineData("a2o-paperread-loop1", true)]
    [InlineData("a2o-paper-read-sit-loop1", true)]
    [InlineData("a2o-walking-loop", false)]
    [InlineData("a2o-walking-female-loop", false)]
    public void UpperBodyMotionPreservesFootAndPropContactsAcrossTheInstalledClip(string name, bool reading)
    {
        var index = AvatarAnimations.GetSharedIndex(E2EHarness.RequireGameDir(), null);
        var rig = index.ParsedFiles.SelectMany(f => f.Data.Skeletons)
            .First(s => s.Name.Equals("adult", StringComparison.OrdinalIgnoreCase));
        var clip = index.AnimationsByName[name][0];
        var file = index.CurveFiles[clip.CurveName + ".cfp"][0];
        var curves = AnimationCurveFile.Read(file.Read(), file.Name, clip.TranslationCount, clip.RotationCount);
        var person = new XPerson(1, PrimitiveTestWorld.Definition())
        {
            AnimatorWalkingLean = reading ? 0f : MathF.PI / 18f,
            AnimationPlayback = new(new AvatarAnimationClip(clip.Name, clip.PlaybackFrameCount, []), false, true)
        };
        GenerationsPack.MakeElder(person);
        if (!reading)
        {
            person.NativeRoute = new RouteState(0, default, new RoutingSlotRequest(), MotionAnimationIndex: 19);
            person.AnimationPlayback.RouteDriven = true;
        }
        var bones = Pose.BoneIndices(rig);
        var changed = false;
        for (var frame = 0; frame < clip.PlaybackFrameCount; frame++)
        {
            person.AnimationPlayback.SetFrame(frame);
            var baseline = Pose.Sample(rig, clip, curves, frame);
            var pose = Pose.ApplyHeadAdjustment(rig, baseline, 0f, walkingLean: person.AnimatorWalkingLean,
                movement: person.Manner!.Move(person, 0f));
            foreach (var nameToCheck in new[] { "ROOT", "PELVIS", "R_FOOT", "L_FOOT", "L_TOE01", "R_TOE01" })
                Assert.Equal(baseline[bones[nameToCheck]], pose[bones[nameToCheck]]);
            if (reading)
            {
                Assert.Equal(baseline[bones["R_HAND"]], pose[bones["R_HAND"]]);
                Assert.Equal(baseline[bones["L_HAND"]], pose[bones["L_HAND"]]);
            }
            var joint = bones[reading ? "HEAD" : "L_ARM2"];
            changed |= baseline[joint].LocalRotation != pose[joint].LocalRotation;
        }
        Assert.True(changed);
    }
}
