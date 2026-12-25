using System.Numerics;
using SimsEngine.Character;
using SimsEngine.Simulation;

namespace SimsSimulation;

internal static class ElderMovement
{
    private const float DrowsyEnergy = 30f;
    private const short Sprightly = 800;

    internal static Func<XPerson, AvatarAnimationClip, AvatarAnimationClip>? Performances(Dictionary<string, AvatarAnimationClip> catalog)
    {
        var rise = PerformanceScenes.Clips(catalog, "elder-rise");
        var nap = PerformanceScenes.Clips(catalog, "elder-nap");
        var ache = PerformanceScenes.Clips(catalog, "elder-ache");
        if (rise.Count + nap.Count + ache.Count == 0) return null;
        return (person, source) =>
        {
            if (rise.TryGetValue(source.Name, out var stiff))
                return person[PersonData.ActivePlayfulPersonality] < Sprightly ? stiff : source;
            if (nap.TryGetValue(source.Name, out var asleep) && !BusyHands(person) && person[Motive.Energy] < DrowsyEnergy &&
                Chance(person, person[Motive.Energy] < -DrowsyEnergy ? 2u : 4u)) return asleep;
            return ache.TryGetValue(source.Name, out var sore) && !BusyHands(person) && Chance(person, 4) ? sore : source;
        };
    }

    private static bool Chance(XPerson person, uint oneIn) =>
        (unchecked((uint)(person.AnimatorMilliseconds / 33 + 7919 * person.Id)) * 2654435761u >> 16) % oneIn == 0;

    private static bool BusyHands(XPerson person) => person.CarryAnimationPlayback is not null || person.ReachAnimationActive ||
        person.FootprintSlots.Count > 0 && person.FootprintSlots[0].OccupantObjectId != 0;

    internal static UpperBodyMotion Sample(XPerson person, float subTickAlpha)
    {
        if (!person.ElderMotion || person.AnimatorPoolTile || person.NativeOutfitTransitionActive ||
            person[PersonData.IsSwimming] != 0 || person[PersonData.WalkingUpStairs] != 0 ||
            person[PersonData.IsGhost] != 0 || person[ObjectData.WalkStyle] != 0)
            return default;

        var busyHands = BusyHands(person);
        var current = person.AnimationPlayback ?? person.BackgroundAnimationPlayback;
        if (person.NativeRouteParents.Count != 0) return default;
        var last = person.LastAnimationPlayback;
        var fade = last?.EvaluatePracticeWeight(person.AnimatorMilliseconds, subTickAlpha) ?? 0f;
        var weight = current?.EvaluatePracticeWeight(person.AnimatorMilliseconds, subTickAlpha) ?? 0f;
        var motion = Evaluate(current, weight * (1f - fade));
        if (fade <= 0f) return motion;
        var previous = Evaluate(last, fade);
        return new(motion.Head + previous.Head, motion.Spine + previous.Spine,
            motion.LeftElbow + previous.LeftElbow, motion.RightElbow + previous.RightElbow, motion.SoftSwing + previous.SoftSwing);

        UpperBodyMotion Evaluate(AvatarAnimationPlayback? playback, float weight)
        {
            if (playback is null || playback.Clip.FrameCount < 2 || weight <= 0f) return default;
            if (playback.RouteDriven)
                return !busyHands && person[PersonData.Sitting] == 0 && person.NativeRoute is { MotionAnimationIndex: 19 or 20 }
                    ? new(SoftSwing: weight * person.AnimatorWalkingLean) : default;
            if (person.NativeRoute != null && playback != last) return default;
            var phase = SocialGestures.SampleFrame(playback, subTickAlpha) / (playback.Clip.FrameCount - 1);
            var rad = weight * (MathF.PI / 180f);
            switch (playback.Clip.Name)
            {
                case "a2o-bookshelf-read-sitting-loop1":
                case "a2o-paperread-loop1":
                case "a2o-paper-read-sit-loop1":
                    var scan = Arc(0.02f, 0.25f, 0.5f) - Arc(0.5f, 0.71f, 0.98f);
                    return new(Head: new Vector3(4f * scan, 5f * Arc(0.06f, 0.68f, 0.96f), 0f) * rad);

                case "a2o-idle-armsdown-breathe" when !busyHands:
                case "a2o-idle-neutral-trans-stand-lstand" when !busyHands:
                case "a2o-idle-neutral-trans-stand-rstand" when !busyHands:
                    var shift = rad * Occasional();
                    var right = playback.Clip.Name == "a2o-idle-neutral-trans-stand-rstand";
                    var settle = shift * Arc(0f, 0.39f, 0.98f);
                    var curl = -18f * shift * Arc(0.05f, 0.46f, 0.95f);
                    return new(Head: new(0f, -4f * settle, 0f), Spine: new(0f, 4f * settle, (right ? -3.3f : 3.3f) * settle),
                        LeftElbow: right ? curl : -7f * settle, RightElbow: right ? -7f * settle : curl);

                case "a2o-walking-loop" or "a2o-walking-female-loop" when !busyHands && playback == last:
                    return new(SoftSwing: weight * person.AnimatorWalkingLean);

                default:
                    return default;
            }

            float Arc(float start, float peak, float end) =>
                Smooth((phase - start) / (peak - start)) - Smooth((phase - peak) / (end - peak));
        }

        float Occasional()
        {
            var clock = unchecked((uint)(person.AnimatorMilliseconds + 7919 * person.Id)) % 32000u + subTickAlpha * 42f;
            return Smooth((4000f - MathF.Abs(clock - 4000f)) / 2500f);
        }
    }

    private static float Smooth(float value)
    {
        var t = Math.Clamp(value, 0f, 1f);
        return t * t * (3f - 2f * t);
    }
}
