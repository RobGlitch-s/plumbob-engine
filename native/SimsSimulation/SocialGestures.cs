using System.Numerics;
using System.Runtime.InteropServices;
using System.Runtime.CompilerServices;
using SimsEngine.Content;
using SimsEngine.Character;
using SimsEngine.Formats;
using SimsEngine.Simulation;

namespace SimsSimulation;

internal sealed class SocialGestures
{
    internal sealed record Clip(Animation Animation, AnimationCurves Curves);

    private sealed class Track(Clip clip, bool additive)
    {
        public Clip Clip => clip;
        public bool Additive => additive;
        private readonly string? playback = clip.Animation.Motions[0].Properties.FirstOrDefault(p => p.Name == "playback").Value;
        public Clip? Accent;
        public Clip? Hold;
        public bool Closing => playback == "closing";
        public bool Continues => playback == "continue";
        public bool SeatFrame => playback == "seat-frame";
        public bool Continuous => playback == "continuous" || SeatFrame;
        private AnimationCurves? fitted;

        public AnimationCurves Curves(Skeleton skeleton, AvatarSceneGeometry.AnimationSource source, bool followActor)
        {
            if (additive) return clip.Curves;
            if (fitted is not null) return fitted;
            var first = Pose.Sample(skeleton, source.Animation, source.Curves, 0);
            followActor |= playback == "enter";
            var last = followActor ? null : Pose.Sample(skeleton, source.Animation, source.Curves, source.Animation.PlaybackFrameCount - 1);
            var indices = Pose.BoneIndices(skeleton);
            var values = (float[])clip.Curves.Rotations.Clone();
            var rotations = MemoryMarshal.Cast<float, Quaternion>(values);
            foreach (var motion in clip.Animation.Motions)
            {
                if (!indices.TryGetValue(motion.Name, out var bone)) continue;
                var frames = rotations.Slice(motion.Integers[3], motion.FrameCount);
                if (Continuous)
                {
                    if (motion.Name == "SPINE" && indices.TryGetValue("PELVIS", out var pelvis))
                    {
                        var basis = Quaternion.Inverse(first[pelvis].WorldRotation);
                        for (var i = 1; i < frames.Length; i++)
                        {
                            var time = i * (source.Animation.PlaybackFrameCount - 1f) / (frames.Length - 1);
                            var sample = Pose.Sample(skeleton, source.Animation, source.Curves, time);
                            frames[i] = Quaternion.Normalize(frames[i] * basis * sample[pelvis].WorldRotation);
                        }
                    }
                    continue;
                }
                for (var i = 0; i < frames.Length; i++)
                {
                    var phase = (float)i / (frames.Length - 1);
                    var fade = Continues ? i / 16f : followActor ? phase * 9f : Math.Min(phase * 9f, (1f - phase) * 5f);
                    if (fade >= 1f || Closing && phase < .5f) continue;
                    var boundary = phase < 0.5f ? first : last!;
                    frames[i] = Quaternion.Slerp(boundary[bone].LocalRotation, frames[i], fade * fade * (3f - 2f * fade));
                }
            }
            return fitted = new AnimationCurves([], values);
        }
    }

    private sealed record Binding(XPerson Actor, XPerson Partner, int Sequence)
    {
        public bool HasActorTrack;
        public bool HasClosingTrack;
        public readonly Dictionary<(short Sim, string Animation), Track> Tracks = [];
    }

    private static readonly ConditionalWeakTable<XObject, List<Binding>> Bindings = new();

    private static Binding? ActiveBinding(XObject owner, XPerson person)
    {
        if (Bindings.TryGetValue(owner, out var bindings))
            foreach (var item in bindings)
                if ((item.Actor == person || item.Partner == person) &&
                    item.Actor.CurrentActionRecord?.Sequence == item.Sequence && item.Actor.CurrentActionRecord.Owner == owner)
                    return item;
        return null;
    }

    private static bool StandingGesture(XPerson person, string name) =>
        name is ("a2a-soc-celeb-complimentee-listen-attentive" or "a2c-joker1-tell" or
            "a2c-joker1-counterresponse-positive" or "a2c-joker1-counterresponse-negative" or
            "c2a-jokee1-listen" or "c2a-jokee1-respond-positive" or "c2a-jokee1-respond-negative") &&
        person.CurrentActionRecord?.Owner is { } owner && ActiveBinding(owner, person) is { } binding &&
        binding.Tracks.TryGetValue((person.Id, name), out var track) && !track.Additive;
    private readonly Dictionary<(string, string, bool), Clip> clips = [];

    public Clip Load(string path, string name, Func<string, string> resource, bool seated = false)
    {
        if (clips.TryGetValue((path, name, seated), out var cached)) return cached;
        var data = CharacterData.ReadBinary(File.ReadAllBytes(resource(path)), path);
        var animation = data.Animations.Single(clip => clip.Name == name);
        if (animation.Motions.Count is < 1 or > 32 || animation.TranslationCount != (seated ? animation.PlaybackFrameCount : 0) ||
            seated && (animation.Motions.Count(m => m.Name == "ROOT") != 1 ||
                animation.Motions.Any(m => m.FrameCount != animation.PlaybackFrameCount)) ||
            animation.RotationCount is < 1 or > 100000 || animation.Motions.Any(motion =>
                motion.FrameCount is < 2 or > 3000 || motion.Integers[2] != (seated && motion.Name == "ROOT" ? 0 : -1) || motion.Integers[3] < 0 ||
                motion.Integers[3] > animation.RotationCount - motion.FrameCount ||
                !(seated && motion.Name is ("ROOT" or "PELVIS") || motion.Name is "HEAD" or "NECK" or "SPINE" or "SPINE1" or "SPINE2" ||
                  motion.Name is "R_ARM" or "R_ARM1" or "R_ARM2" or "L_ARM" or "L_ARM1" or "L_ARM2" or "R_HAND" or "L_HAND" ||
                  motion.Name is "R_LEG" or "R_LEG1" or "R_FOOT" or "L_LEG" or "L_LEG1" or "L_FOOT")))
            throw new InvalidDataException("Expected gesture rotation tracks");
        var curve = Path.Combine(Path.GetDirectoryName(path)!, animation.CurveName + ".cfp");
        var curves = AnimationCurveFile.Read(File.ReadAllBytes(resource(curve)), curve, animation.TranslationCount, animation.RotationCount);
        if (seated && curves.Translations.Any(v => !float.IsFinite(v) || Math.Abs(v) > 9))
            throw new InvalidDataException("Invalid seat motion translation");
        if (!curves.Rotations.All(float.IsFinite)) throw new InvalidDataException("Invalid gesture rotation");
        return clips[(path, name, seated)] = new Clip(animation, curves);
    }

    public static bool Bind(XPerson actor, XPerson partner, int sequence, bool onPartner, string source, Clip clip, bool additive)
    {
        var action = actor.CurrentActionRecord?.Sequence == sequence ? actor.CurrentActionRecord :
            actor.ActionQueue.FirstOrDefault(item => item.Sequence == sequence);
        if (action?.Owner is not { } controller || controller is XPerson) return false;
        var bindings = Bindings.GetOrCreateValue(controller);
        bindings.RemoveAll(item => item.Actor.CurrentActionRecord?.Sequence != item.Sequence &&
            !item.Actor.ActionQueue.Any(queued => queued.Sequence == item.Sequence));
        var binding = bindings.Find(item => item.Actor == actor && item.Sequence == sequence);
        if (binding == null)
        {
            binding = new Binding(actor, partner, sequence);
            bindings.Add(binding);
            PairedAnimation.RegisterStandingGestures(controller, StandingGesture);
        }
        if (!onPartner) binding.HasActorTrack = true;
        var key = ((onPartner ? partner : actor).Id, source);
        if (additive && binding.Tracks.TryGetValue(key, out var track) && !track.Additive)
        {
            if (clip.Animation.Motions[0].Properties.Contains(new PropertyPair("playback", "hold")))
                track.Hold = clip;
            else
                track.Accent = clip;
        }
        else
        {
            var next = new Track(clip, additive);
            binding.Tracks[key] = next;
            if (!onPartner && next.Closing) binding.HasClosingTrack = true;
        }
        return true;
    }

    internal static float SampleFrame(AvatarAnimationPlayback playback, float subTickAlpha)
    {
        var sampleFrame = playback.Frame;
        if (subTickAlpha > 0f && !playback.EndReached && playback.InterpolatePose &&
            playback.Clip.DurationMilliseconds > 0f && playback.Clip.FrameCount > 0)
        {
            var frameCount = (float)playback.Clip.FrameCount;
            sampleFrame += (subTickAlpha * 42f * playback.PracticeScale / playback.Clip.DurationMilliseconds) * frameCount;
            if (playback.Loop)
            {
                sampleFrame %= frameCount;
                if (sampleFrame < 0f) sampleFrame += frameCount;
            }
            else
            {
                sampleFrame = Math.Clamp(sampleFrame, 0f, Math.Max(0f, frameCount - 1f));
            }
        }
        return sampleFrame;
    }

    internal static IReadOnlyList<BonePose> Apply(XPerson person, AvatarAnimationPlayback playback,
        AvatarSceneGeometry.AnimationSource source, float frame, float weight,
        Skeleton skeleton, IReadOnlyList<BonePose> pose, BonePose[]? destination, float subTickAlpha = 0f)
    {
        if (person.CurrentActionRecord?.Owner is not { } owner || playback.Clip.FrameCount < 2) return pose;
        var primary = person.AnimationPlayback;
        var binding = ActiveBinding(owner, person);
        if (binding == null || !binding.Tracks.TryGetValue((person.Id, playback.Clip.Name), out var track)) return pose;
        var followActor = person != binding.Actor && binding.HasActorTrack;
        var outgoing = person.LastAnimationPlayback;
        if (followActor && primary != null && outgoing != null &&
            binding.Tracks.TryGetValue((person.Id, primary.Clip.Name), out var incoming) &&
            binding.Tracks.TryGetValue((person.Id, outgoing.Clip.Name), out var previous) && previous.Clip == incoming.Clip)
        {
            if (playback != outgoing) return pose;
            weight = primary.EvaluatePracticeWeight(person.AnimatorMilliseconds, subTickAlpha);
        }
        else if (playback != primary && (playback != outgoing || track.Hold == null && !binding.HasClosingTrack || !playback.EndReached)) return pose;
        var closing = false;
        if (followActor)
        {
            if (binding.Actor.AnimationPlayback is not { } lead || lead.Clip.FrameCount < 2 ||
                !binding.Tracks.TryGetValue((binding.Actor.Id, lead.Clip.Name), out var active)) return pose;
            closing = active.Closing;
            playback = lead;
            frame = SampleFrame(lead, subTickAlpha);
        }
        var phase = Math.Clamp(frame / (playback.Clip.FrameCount - 1f), 0f, 1f);
        if (closing)
        {
            if (primary is { Clip.FrameCount: > 1 })
            {
                var tail = Math.Clamp((1f - SampleFrame(primary, subTickAlpha) / (primary.Clip.FrameCount - 1f)) * 10f, 0f, 1f);
                weight *= tail * tail * (3f - 2f * tail);
            }
            phase = 1f;
        }
        else if (followActor && !track.Additive && !binding.HasClosingTrack)
        {
            var tail = Math.Min(1f, (1f - phase) * 5f);
            weight *= tail * tail * (3f - 2f * tail);
        }
        if (track.Additive)
        {
            var fade = Math.Min(1f, Math.Min(phase * 9f, (1f - phase) * 5f));
            weight *= fade * fade * (3f - 2f * fade);
        }
        var clip = track.Clip;
        var blendToSourceEnd = !followActor && (track.Hold != null || track.Closing || !binding.HasClosingTrack);
        var gestureFrame = phase * (clip.Animation.PlaybackFrameCount - 1);
        if (track.Continues)
        {
            if (closing && primary is not null)
                gestureFrame = clip.Animation.PlaybackFrameCount - primary.Clip.FrameCount + SampleFrame(primary, subTickAlpha);
            else
            {
                gestureFrame = Math.Min(frame, playback.Clip.FrameCount - 1);
                if (playback.EndReachedAtMils is { } end)
                {
                    var elapsed = unchecked(binding.Actor.AnimatorMilliseconds - end) + 42f * subTickAlpha;
                    gestureFrame += Math.Max(0f, elapsed) * clip.Animation.PlaybackFrameCount / clip.Animation.Floats[0];
                }
            }
        }
        var result = Pose.Sample(skeleton, clip.Animation, track.Curves(skeleton, source, !blendToSourceEnd), gestureFrame,
            pose, weight, destination: destination, additive: track.Additive);
        if (track.Accent is { } accent)
            result = Pose.Sample(skeleton, accent.Animation, accent.Curves, phase * (accent.Animation.Motions[0].FrameCount - 1),
                result, weight, destination: destination, additive: true);
        if (!followActor && track.Hold is { } hold && playback.EndReachedAtMils is { } ended)
        {
            var elapsed = unchecked(person.AnimatorMilliseconds - ended) + 42f * subTickAlpha;
            var count = hold.Animation.PlaybackFrameCount;
            var sample = elapsed * count / hold.Animation.Floats[0];
            if (sample > 0f && float.IsFinite(sample))
                result = Pose.Sample(skeleton, hold.Animation, hold.Curves, sample % (count - 1),
                    result, weight, destination: destination, additive: true);
        }
        return result;
    }
}
