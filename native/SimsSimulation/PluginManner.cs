using System.Numerics;
using SimsEngine.Character;
using SimsEngine.Simulation;
using SimsNative.Plugins;

namespace SimsSimulation;

internal sealed class PluginManner(IPluginManner source, string packId, Func<string, AvatarAnimationClip?> find,
    Action<string, Action> guard) : SimManner
{
    internal IPluginManner Source => source;

    private T Ask<T>(string member, T usual, Func<T> ask)
    {
        guard($"{nameof(IPluginManner)}.{member}", () => usual = ask());
        return usual;
    }

    public override float Pace => Ask(nameof(Pace), 1f, () => Within(source.Pace, .5f, 1));
    public override float Lean => Ask(nameof(Lean), 0f, () => Within(source.Lean, 0, 15)) * (MathF.PI / 180);
    private PluginVoice? Voice => Ask(nameof(Voice), null, () => source.Voice);
    public override string? VoiceEffect => Voice is { Effect.Length: > 0 } voice ? $"{packId}/{voice.Effect}" : null;
    public override bool GivesWay(string sound) =>
        Ask(nameof(Voice), false, () => source.Voice?.GivesWay.Contains(sound, StringComparer.OrdinalIgnoreCase) == true);

    private static float Within(float value, float least, float most) =>
        float.IsFinite(value) ? Math.Clamp(value, least, most) : throw new InvalidDataException("A manner must be a finite number");

    private static PluginPosture Finite(PluginPosture posture) =>
        float.IsFinite((posture.Head + posture.Spine).LengthSquared() + posture.LeftElbow + posture.RightElbow + posture.EasySwing)
            ? posture : throw new InvalidDataException("A posture must have finite angles");

    private static bool HandsBusy(XPerson person) => person.CarryAnimationPlayback is not null || person.ReachAnimationActive ||
        person.FootprintSlots.Count > 0 && person.FootprintSlots[0].OccupantObjectId != 0;

    private static PluginSimMoment Moment(XPerson person) => new(person.Id, person.AnimatorMilliseconds, HandsBusy(person));

    public override AvatarAnimationClip Perform(XPerson person, AvatarAnimationClip clip)
    {
        return Ask(nameof(Perform), clip, () => source.Perform(Moment(person), clip.Name) is var name && name != clip.Name ? find(name) ?? clip : clip);
    }

    public override UpperBodyMotion Move(XPerson person, float subTickAlpha)
    {
        if (person.AnimatorPoolTile || person.NativeOutfitTransitionActive || person[PersonData.IsSwimming] != 0 ||
            person[PersonData.WalkingUpStairs] != 0 || person[PersonData.IsGhost] != 0 || person[ObjectData.WalkStyle] != 0 ||
            person.NativeRouteParents.Count != 0)
            return default;
        var moment = Moment(person);
        var last = person.LastAnimationPlayback;
        var fade = last?.EvaluatePracticeWeight(person.AnimatorMilliseconds, subTickAlpha) ?? 0;
        var current = person.AnimationPlayback ?? person.BackgroundAnimationPlayback;
        var weight = current?.EvaluatePracticeWeight(person.AnimatorMilliseconds, subTickAlpha) ?? 0;
        var motion = Read(current, weight * (1 - fade));
        if (fade <= 0) return motion;
        var previous = Read(last, fade);
        return new(motion.Head + previous.Head, motion.Spine + previous.Spine,
            motion.LeftElbow + previous.LeftElbow, motion.RightElbow + previous.RightElbow, motion.SoftSwing + previous.SoftSwing);

        UpperBodyMotion Read(AvatarAnimationPlayback? playback, float share)
        {
            if (playback is null || playback.Clip.FrameCount < 2 || share <= 0) return default;
            var walking = playback.RouteDriven && person[PersonData.Sitting] == 0 &&
                person.NativeRoute is { MotionAnimationIndex: 19 or 20 };
            if (!walking && (playback.RouteDriven || person.NativeRoute != null && playback != last)) return default;
            var posture = Ask(nameof(Move), default, () => Finite(source.Move(new(moment, playback.Clip.Name,
                SocialGestures.SampleFrame(playback, subTickAlpha) / (playback.Clip.FrameCount - 1),
                person.AnimatorWalkingLean * (180 / MathF.PI), subTickAlpha * PluginScene.TickSeconds)
                { Walking = walking, Ending = playback == last })));
            var turn = share * (MathF.PI / 180);
            return new(posture.Head * turn, posture.Spine * turn, posture.LeftElbow * turn, posture.RightElbow * turn, posture.EasySwing * turn);
        }
    }
}
