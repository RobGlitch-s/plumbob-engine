namespace SimsNative.Plugins;

public sealed record PluginSocialMotion(string Source, string Replacement, string? Voice = null, int VoiceAtMilliseconds = 0)
{
    public IReadOnlyList<int> ClapMilliseconds { get; init; } = [];
    public int? DurationMilliseconds { get; init; }
    public string? ActionTitle { get; init; }
    public string? ReplacedVoice { get; init; }
}

public partial interface IPluginSimulation
{
    bool BindSocialMotions(short actorId, short partnerId, int sequence, PluginSocialMotion actor, PluginSocialMotion partner) => false;
    bool BindSocialScene(short actorId, short partnerId, int sequence, string scene) => false;
}
