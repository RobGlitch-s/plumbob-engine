using SimsEngine.Content;
using SimsEngine.Simulation;
using SimsSimulation;

namespace AnimationStudio;

internal sealed record Scene(string Id, string Title, string Group, bool Pair, bool ChildPartner = false, bool ChildLead = false);

internal sealed partial class Performance
{
    private const int TickMilliseconds = 42;
    private readonly Dictionary<string, AvatarAnimationClip> catalog;
    private readonly SimulationWorld world = new();
    private XPerson? actor;
    private int tick;

    public IReadOnlyList<Scene> Scenes { get; }
    public float SubTickAlpha { get; private set; }

    public Performance(string game, ObjectRegistry registry)
    {
        var scenes = new List<Scene>();
        catalog = AvatarAnimations.GetCatalog(game, registry);
        var index = AvatarAnimations.GetSharedIndex(game, registry);

        foreach (var (name, clip) in catalog.OrderBy(entry => entry.Key, StringComparer.OrdinalIgnoreCase))
        {
            var child = name.StartsWith("c2", StringComparison.OrdinalIgnoreCase);
            if ((!child && !name.StartsWith("a2", StringComparison.OrdinalIgnoreCase)) || clip.FrameCount < 1 ||
                !index.AnimationsByName.TryGetValue(name, out var variants) ||
                !variants.Any(animation => index.CurveFiles.ContainsKey(animation.CurveName + ".cfp")))
                continue;
            var scene = new Scene(name, name, child ? "Installed · Child" : "Installed · Adult", false, ChildLead: child);
            scenes.Add(scene);
        }
        Scenes = scenes;
    }

    public double Start(string sceneId, XPerson lead, XPerson? partner)
    {
        var clip = catalog[sceneId];
        actor = lead;
        tick = 0;
        SubTickAlpha = 0;
        world.BeginPrimaryAnimation(lead, new AvatarAnimationPlayback(clip, false, false, lead.AnimatorMilliseconds));
        return Math.Min(15d, clip.DurationMilliseconds > 0 ? clip.DurationMilliseconds / 1000d : clip.FrameCount / 30d);
    }

    public void Advance(double seconds)
    {
        if (actor?.AnimationPlayback is not { } playback) throw new InvalidOperationException("No scene is playing");
        var target = Math.Clamp(seconds, 0d, 15d) * 1000d / TickMilliseconds;
        while (tick < (int)target)
        {
            actor.AnimatorMilliseconds += TickMilliseconds;
            playback.Tick(deliverAnimationEvents: true, animatorMils: actor.AnimatorMilliseconds);
            playback.EventQueue.Clear();
            foreach (var property in playback.SoundEventQueue)
                if (property.Resource is "lefthand" or "righthand" or "discontinuity")
                    SimulationWorld.ApplyAnimationTimeProperty(actor, playback, property);
            playback.SoundEventQueue.Clear();
            tick++;
        }
        SubTickAlpha = (float)(target - tick);
    }
}
