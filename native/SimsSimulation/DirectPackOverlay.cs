using SimsEngine.Content;

namespace SimsSimulation;

public sealed class DirectPackOverlay
{
    internal void RegisterObjects(ObjectRegistry registry)
    {
        registry.RegisterLinkedObjects(ResourcePaths.Where(item =>
            item.Key.StartsWith("downloads/", StringComparison.OrdinalIgnoreCase) &&
            item.Key.EndsWith(".iff", StringComparison.OrdinalIgnoreCase) && File.Exists(item.Value))
            .OrderBy(item => item.Key, StringComparer.OrdinalIgnoreCase).Select(item => item.Value));
    }

    public required string PackStackJson { get; init; }
    public required IReadOnlyDictionary<string, string> PluginFolders { get; init; }
    public required IReadOnlyDictionary<string, string> ResourcePaths { get; init; }
    public IReadOnlyList<string> DisabledDownloadFolders { get; init; } = [];
}
