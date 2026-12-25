using SimsEngine.Simulation;
using SimsNative.Plugins;

namespace SimsSimulation;

internal sealed partial class PluginWorld
{
    public bool BindSocialMotions(short actorId, short partnerId, int sequence, PluginSocialMotion actor, PluginSocialMotion partner)
    {
        if (registry() is not { GameRoot: { } root } catalog || AwayLot || SimlessBuildMode) return false;
        var lead = HouseholdSim(actorId);
        var follow = HouseholdSim(partnerId);
        var originalPair = actor.Source == actor.Replacement && partner.Source == partner.Replacement;
        if (PersonAgeCategory.IsPet(lead) || PersonAgeCategory.IsPet(follow) ||
            !originalPair && (PersonAgeCategory.IsChild(lead) || PersonAgeCategory.IsChild(follow))) return false;
        var clips = AvatarAnimations.GetCatalog(root, catalog);
        if (!clips.TryGetValue(actor.Replacement, out var first) || !clips.TryGetValue(partner.Replacement, out var second) ||
            first.DurationMilliseconds <= 0 || second.DurationMilliseconds <= 0) return false;
        var duration = !originalPair && actor.DurationMilliseconds is >= 1000 and <= 12000
            ? actor.DurationMilliseconds.Value : first.DurationMilliseconds;
        var bound = PairedAnimation.Bind(lead, follow, sequence, actor.Source,
            PrepareMotion(first, duration, actor), partner.Source,
            PrepareMotion(second, originalPair ? second.DurationMilliseconds : duration, partner), actor.ReplacedVoice, partner.ReplacedVoice);
        if (bound && actor.ActionTitle is { Length: > 0 and <= 64 } title && !title.Any(char.IsControl) &&
            !string.IsNullOrWhiteSpace(title))
        {
            var action = lead.CurrentActionRecord?.Sequence == sequence ? lead.CurrentActionRecord :
                lead.ActionQueue.First(slot => slot.Sequence == sequence);
            action.ActionText = title;
            action.Flags |= 0x80;
        }
        return bound;
    }

    public bool BindSocialScene(short actorId, short partnerId, int sequence, string scene)
    {
        if (registry() is not { GameRoot: { } root } catalog || AwayLot || SimlessBuildMode) return false;
        var lead = HouseholdSim(actorId);
        var follow = HouseholdSim(partnerId);
        return !PersonAgeCategory.IsPet(lead) && !PersonAgeCategory.IsPet(follow) &&
            PairedAnimation.BindScene(lead, follow, sequence, PerformanceScenes.Clips(AvatarAnimations.GetCatalog(root, catalog), scene));
    }

    internal static AvatarAnimationClip PrepareMotion(AvatarAnimationClip clip, float duration, PluginSocialMotion? motion = null)
    {
        var scale = duration / clip.DurationMilliseconds;
        bool original = motion != null && motion.Source == clip.Name && motion.Replacement == clip.Name && clip.DurationMilliseconds == duration;
        var props = (clip.SoundEvents ?? []).Where(prop => original ? prop.Cue != motion!.ReplacedVoice :
                prop.Resource is "lefthand" or "righthand")
            .Select(prop => prop with { TimeMilliseconds = (int)Math.Round(prop.TimeMilliseconds * scale) }).ToList();
        if (motion?.Voice is { Length: > 0 } cue && cue.StartsWith("vox_", StringComparison.OrdinalIgnoreCase) &&
            motion.VoiceAtMilliseconds >= 0 && motion.VoiceAtMilliseconds < duration)
            props.Add(new(motion.VoiceAtMilliseconds, "", "sound", cue, false, false));
        if (motion != null)
            foreach (var time in motion.ClapMilliseconds.Distinct().Where(t => t >= 0 && t < duration).Take(8))
                props.Add(new(time, "", "sound", "comeseeme_clap", false, false));
        return clip with
        {
            Events = original ? clip.Events : [],
            SoundEvents = props.OrderBy(prop => prop.TimeMilliseconds).ToArray(),
            DurationMilliseconds = duration
        };
    }
}
