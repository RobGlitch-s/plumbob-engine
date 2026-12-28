using SimsEngine.Character;

namespace SimsEngine.Simulation;

public sealed partial class ToddlerCarry
{
    private const string IdlePrefix = "a2o-idle-neutral-";
    private AvatarAnimationPlayback? settling;
    private bool settled;

    private static string? TurnedStance(XPerson sim)
    {
        if (sim.AnimationPlayback?.Clip.Name is not { } name ||
            !name.StartsWith(IdlePrefix, StringComparison.OrdinalIgnoreCase)) return null;
        var parts = name[IdlePrefix.Length..].ToLowerInvariant().Split('-');
        var pose = parts[0] == "trans" ? parts[^1] : parts[0];
        return pose[0] is 'r' or 'l' or 'm' ? $"{IdlePrefix}trans-stand-{pose[0]}stand" : null;
    }

    private bool Settle(SimulationWorld world)
    {
        if (settled) return true;
        if (settling == null)
        {
            if (TurnedStance(Actor) is not { } name || Child.ToddlerClips?.Invoke(name) is not { FrameCount: > 0 } clip) return settled = true;
            settling = new(clip, true, false, startedAtMils: Actor.AnimatorMilliseconds);
            world.BeginPrimaryAnimation(Actor, settling);
            Actor.AnimatorControlState = 3;
            return false;
        }
        if (Actor.AnimationPlayback == settling && !settling.EndReached) return false;
        if (Actor.AnimationPlayback == settling) world.StopReachAnimation(Actor);
        world.RestartIdle(Actor);
        return settled = true;
    }
}
