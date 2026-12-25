using SimsNative.Plugins;
using SimsEngine.Character;
using SimsEngine.Simulation;
using SimsSimulation;
using Xunit;

namespace SimsEngine.Tests;

public sealed class ElderMovementTests
{
    private static XPerson Performing(string name, float frame)
    {
        var person = new XPerson(1, PrimitiveTestWorld.Definition())
        {
            AnimatorMilliseconds = 28081,
            AnimationPlayback = new(new AvatarAnimationClip(name, 101, [], DurationMilliseconds: 3333f), false, false)
        };
        person.AnimationPlayback.SetFrame(frame);
        GenerationsPack.MakeElder(person);
        return person;
    }

    [Fact]
    public void TiredEldersNapInChairsButNeverWithSomethingInHand()
    {
        var chair = new AvatarAnimationClip("a2o-idle-sit-3", 70, []);
        var asleep = chair with { Name = "a2o-idle-sit-3+elder-nap" };
        var person = Performing(chair.Name, 0f);
        var elder = GenerationsPack.MakeElder(person, chair, asleep);
        int Naps(float energy)
        {
            person[Motive.Energy] = energy;
            var naps = 0;
            for (var moment = 0; moment < 400; moment++)
            {
                person.AnimatorMilliseconds += 2333;
                if (elder.Perform(person, chair) == asleep) naps++;
            }
            return naps;
        }
        Assert.Equal(0, Naps(80f));
        Assert.InRange(Naps(0f), 60, 140);
        Assert.InRange(Naps(-60f), 150, 250);
        person.CarryAnimationPlayback = person.AnimationPlayback;
        Assert.Equal(0, Naps(-60f));
        person.CarryAnimationPlayback = null;
        elder = GenerationsPack.MakeElder(person, chair);
        Assert.Equal(0, Naps(-60f));
    }

    [Fact]
    public void IdleShiftLeavesBusyHandsAloneAndFadesWithInterruptedPractice()
    {
        var person = Performing("a2o-idle-armsdown-breathe", 42f);
        var idle = person.Manner!.Move(person, 0f);
        Assert.True(idle.RightElbow < idle.LeftElbow);
        Assert.NotEqual(idle, person.Manner!.Move(person, 0.5f));
        Assert.Equal(idle, person.Manner!.Move(person, 0f));
        person.CarryAnimationPlayback = person.AnimationPlayback;
        Assert.Equal(default, person.Manner!.Move(person, 0f));
        person.CarryAnimationPlayback = null;
        person.LastAnimationPlayback = person.AnimationPlayback;
        person.LastAnimationPlayback!.PracticeWeight = 0.5f;
        person.AnimationPlayback = null;
        Assert.Equal(idle.RightElbow * 0.5f, person.Manner!.Move(person, 0f).RightElbow, 6);
    }

    [Fact]
    public void ArmSwingRequiresAnUnencumberedOrdinaryRoute()
    {
        var person = Performing("a2o-walking-loop", 8f);
        person.AnimationPlayback!.RouteDriven = true;
        person.AnimatorWalkingLean = MathF.PI / 18f;
        person.NativeRoute = new RouteState(0, default, new RoutingSlotRequest(), MotionAnimationIndex: 19);
        Assert.Equal(person.AnimatorWalkingLean, person.Manner!.Move(person, 0f).SoftSwing, 6);
        person[PersonData.WalkingUpStairs] = 1;
        Assert.Equal(default, person.Manner!.Move(person, 0f));
        person[PersonData.WalkingUpStairs] = 0;
        person[ObjectData.WalkStyle] = 1;
        Assert.Equal(default, person.Manner!.Move(person, 0f));
        person[ObjectData.WalkStyle] = 0;
        person.ReachAnimationActive = true;
        Assert.Equal(default, person.Manner!.Move(person, 0f));
    }

    [Fact]
    public void OnlySprightlyEldersGetUpAtTheFirstTry()
    {
        var up = new AvatarAnimationClip("a2o-stand-front", 115, []);
        var stiff = up with { Name = "a2o-stand-front+elder-rise" };
        var person = Performing(up.Name, 0f);
        Assert.Same(stiff, GenerationsPack.MakeElder(person, up, stiff).Perform(person, up));
        person[PersonData.ActivePlayfulPersonality] = 1000;
        Assert.Same(up, GenerationsPack.MakeElder(person, up, stiff).Perform(person, up));
    }

    private sealed class Careless : IPluginManner
    {
        public float Pace => float.NaN;
        public float Lean => float.PositiveInfinity;
        public PluginVoice Voice => throw new InvalidOperationException();
        public string Perform(PluginSimMoment sim, string animation) => null!;
        public PluginPosture Move(PluginSimMotion motion) => new(Head: new(float.NaN));
    }

    [Fact]
    public void ACarelessMannerIsReportedAndTheSimMovesNormally()
    {
        var person = Performing("a2o-idle-armsdown-breathe", 12f);
        var clip = person.AnimationPlayback!.Clip;
        var failed = new List<string>();
        var manner = new PluginManner(new Careless(), "test", _ => throw new ArgumentNullException(), (member, ask) =>
        {
            try { ask(); }
            catch (Exception) { failed.Add(member[(member.IndexOf('.') + 1)..]); }
        });
        Assert.Equal((1f, 0f), (manner.Pace, manner.Lean));
        Assert.Null(manner.VoiceEffect);
        Assert.False(manner.GivesWay("hungry_sated_vox"));
        Assert.Same(clip, manner.Perform(person, clip));
        Assert.Equal(default, manner.Move(person, 0f));
        Assert.Equal(["Pace", "Lean", "Voice", "Voice", "Perform", "Move"], failed);
    }
}
