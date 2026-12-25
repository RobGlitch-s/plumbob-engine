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
            ElderMotion = true,
            AnimatorMilliseconds = 28081,
            AnimationPlayback = new(new AvatarAnimationClip(name, 101, [], DurationMilliseconds: 3333f), false, false)
        };
        person.AnimationPlayback.SetFrame(frame);
        return person;
    }

    [Fact]
    public void TiredEldersNapInChairsButNeverWithSomethingInHand()
    {
        var chair = new AvatarAnimationClip("a2o-idle-sit-3", 70, []);
        var asleep = chair with { Name = "a2o-idle-sit-3+elder-nap" };
        var perform = ElderMovement.Performances(new(StringComparer.OrdinalIgnoreCase) { [chair.Name] = chair, [asleep.Name] = asleep })!;
        var person = Performing(chair.Name, 0f);
        int Naps(float energy)
        {
            person[Motive.Energy] = energy;
            var naps = 0;
            for (var moment = 0; moment < 400; moment++)
            {
                person.AnimatorMilliseconds += 2333;
                if (perform(person, chair) == asleep) naps++;
            }
            return naps;
        }
        Assert.Equal(0, Naps(80f));
        Assert.InRange(Naps(0f), 60, 140);
        Assert.InRange(Naps(-60f), 150, 250);
        person.CarryAnimationPlayback = person.AnimationPlayback;
        Assert.Equal(0, Naps(-60f));
        Assert.Null(ElderMovement.Performances(new() { [chair.Name] = chair }));
    }

    [Fact]
    public void IdleShiftLeavesBusyHandsAloneAndFadesWithInterruptedPractice()
    {
        var person = Performing("a2o-idle-armsdown-breathe", 42f);
        var idle = ElderMovement.Sample(person, 0f);
        Assert.True(idle.RightElbow < idle.LeftElbow);
        Assert.NotEqual(idle, ElderMovement.Sample(person, 0.5f));
        Assert.Equal(idle, ElderMovement.Sample(person, 0f));
        person.CarryAnimationPlayback = person.AnimationPlayback;
        Assert.Equal(default, ElderMovement.Sample(person, 0f));
        person.CarryAnimationPlayback = null;
        person.LastAnimationPlayback = person.AnimationPlayback;
        person.LastAnimationPlayback!.PracticeWeight = 0.5f;
        person.AnimationPlayback = null;
        Assert.Equal(idle.RightElbow * 0.5f, ElderMovement.Sample(person, 0f).RightElbow);
        person.ElderMotion = false;
        Assert.Equal(default, ElderMovement.Sample(person, 0f));
    }

    [Fact]
    public void ArmSwingRequiresAnUnencumberedOrdinaryRoute()
    {
        var person = Performing("a2o-walking-loop", 8f);
        person.AnimationPlayback!.RouteDriven = true;
        person.AnimatorWalkingLean = MathF.PI / 18f;
        person.NativeRoute = new RouteState(0, default, new RoutingSlotRequest(), MotionAnimationIndex: 19);
        Assert.Equal(person.AnimatorWalkingLean, ElderMovement.Sample(person, 0f).SoftSwing);
        person[PersonData.WalkingUpStairs] = 1;
        Assert.Equal(default, ElderMovement.Sample(person, 0f));
        person[PersonData.WalkingUpStairs] = 0;
        person[ObjectData.WalkStyle] = 1;
        Assert.Equal(default, ElderMovement.Sample(person, 0f));
        person[ObjectData.WalkStyle] = 0;
        person.ReachAnimationActive = true;
        Assert.Equal(default, ElderMovement.Sample(person, 0f));
    }

    [Fact]
    public void OnlySprightlyEldersGetUpAtTheFirstTry()
    {
        var up = new AvatarAnimationClip("a2o-stand-front", 115, []);
        var stiff = up with { Name = "a2o-stand-front+elder-rise" };
        var perform = ElderMovement.Performances(new() { [up.Name] = up, [stiff.Name] = stiff })!;
        var person = Performing(up.Name, 0f);
        Assert.Same(stiff, perform(person, up));
        person[PersonData.ActivePlayfulPersonality] = 1000;
        Assert.Same(up, perform(person, up));
    }
}
