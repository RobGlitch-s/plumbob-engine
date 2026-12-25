using System.Runtime.CompilerServices;

namespace SimsEngine.Simulation;

public static class PairedAnimation
{
    private sealed record Binding(XPerson Actor, XPerson Partner, int Sequence, string LeadSource, AvatarAnimationClip Lead,
        string FollowSource, AvatarAnimationClip Follow, string? LeadVoice, string? FollowVoice,
        IReadOnlyDictionary<string, AvatarAnimationClip>? Scene = null);

    private static readonly ConditionalWeakTable<XObject, List<Binding>> Bindings = new();
    private static readonly ConditionalWeakTable<XObject, Func<XPerson, string, bool>> StandingGestures = new();

    public static void RegisterStandingGestures(XObject controller, Func<XPerson, string, bool> matches) =>
        StandingGestures.AddOrUpdate(controller, matches);

    public static bool Bind(XPerson actor, XPerson partner, int sequence, string leadSource, AvatarAnimationClip lead,
        string followSource, AvatarAnimationClip follow, string? leadVoice = null, string? followVoice = null) =>
        Add(new(actor, partner, sequence, leadSource, lead, followSource, follow, leadVoice, followVoice));

    public static bool BindScene(XPerson actor, XPerson partner, int sequence, IReadOnlyDictionary<string, AvatarAnimationClip> scene) =>
        scene.Values.FirstOrDefault() is { } any && Add(new(actor, partner, sequence, "", any, "", any, null, null, scene));

    private static bool Add(Binding binding)
    {
        var (actor, partner, sequence) = (binding.Actor, binding.Partner, binding.Sequence);
        var action = actor.CurrentActionRecord?.Sequence == sequence ? actor.CurrentActionRecord :
            actor.ActionQueue.FirstOrDefault(item => item.Sequence == sequence);
        if (actor == partner || action?.Owner is not { } controller || controller is XPerson) return false;
        var bindings = Bindings.GetOrCreateValue(controller);
        bindings.RemoveAll(item => item.Actor == actor && item.Sequence == sequence ||
            item.Actor.CurrentActionRecord?.Sequence != item.Sequence &&
            !item.Actor.ActionQueue.Any(queued => queued.Owner == controller && queued.Sequence == item.Sequence));
        bindings.Add(binding);
        return true;
    }

    private static Binding? Active(XPerson person)
    {
        if (person.CurrentActionRecord?.Owner is not { } controller || !Bindings.TryGetValue(controller, out var bindings))
            return null;
        foreach (var binding in bindings)
        {
            if (binding.Actor.CurrentActionRecord?.Sequence != binding.Sequence ||
                binding.Actor.CurrentActionRecord.Owner != controller || binding.Partner.CurrentActionRecord?.Owner != controller)
                continue;
            if (person == binding.Actor || person == binding.Partner) return binding;
        }
        return null;
    }

    internal static bool ReplacesVoice(XPerson person, string cue) =>
        Active(person) is { } pair && string.Equals(cue, person == pair.Actor ? pair.LeadVoice : pair.FollowVoice,
            StringComparison.OrdinalIgnoreCase);

    internal static AvatarAnimationClip Resolve(XPerson person, AvatarAnimationClip source)
    {
        if (Active(person) is { } pair)
        {
            if (pair.Scene is { } scene) return scene.GetValueOrDefault(source.Name) ?? source;
            if (person == pair.Actor && source.Name == pair.LeadSource) source = pair.Lead;
            else if (person == pair.Partner && source.Name == pair.FollowSource) source = pair.Follow;
        }
        return person.CurrentActionRecord?.Owner is { } owner &&
            StandingGestures.TryGetValue(owner, out var matches) && matches(person, source.Name)
            ? source with { UseStandingBase = true } : source;
    }
}
