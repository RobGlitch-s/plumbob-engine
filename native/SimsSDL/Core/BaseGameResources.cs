using System.IO.Enumeration;

namespace SimsSDL.Core;

internal sealed class BaseGameResources(string canonicalRoot)
{
    internal sealed class Resource(string file, string key)
    {
        private FARArchive? _archive;
        public string FilePath { get; } = file;
        public string Key { get; } = key;
        public FARArchive Archive => _archive ??= new FARArchive(FilePath);
    }

    private Resource[]? _files;
    public IReadOnlyList<Resource> Files => _files ??= Scan();

    private Resource[] Scan()
    {
        var prefix = PackContentPaths.TrimTrailingSeparator(canonicalRoot);
        int start = prefix.EndsWith('/') ? prefix.Length : prefix.Length + 1;
        var options = new EnumerationOptions
        {
            RecurseSubdirectories = true,
            IgnoreInaccessible = false,
            AttributesToSkip = FileAttributes.ReparsePoint | (OperatingSystem.IsWindows() ? FileAttributes.Hidden : 0)
        };
        var files = new FileSystemEnumerable<string>(canonicalRoot,
            static (ref FileSystemEntry entry) => entry.ToFullPath(), options)
        {
            ShouldRecursePredicate = static (ref FileSystemEntry entry) => !entry.FileName.StartsWith("."),
            ShouldIncludePredicate = static (ref FileSystemEntry entry) =>
                !entry.IsDirectory && !entry.FileName.StartsWith(".") && IsResource(entry.FileName)
        };

        var result = new List<Resource>();
        foreach (var file in files.Order(StringComparer.Ordinal))
        {
            var resolved = PackContentPaths.ResolveSymlinksInPath(file);
            if (!PackContentPaths.IsUnderCanonicalRoot(resolved, canonicalRoot))
                throw new ContentError("Base resource escapes game directory");
            var key = PackContentPaths.ResourceKey(PackContentPaths.NormalizeSeparators(resolved)[start..]);
            result.Add(new Resource(resolved, key));
        }
        return result.ToArray();
    }

    private static bool IsResource(ReadOnlySpan<char> name)
    {
        var extension = Path.GetExtension(name);
        return extension.Equals(".far", StringComparison.OrdinalIgnoreCase)
            || extension.Equals(".iff", StringComparison.OrdinalIgnoreCase)
            || extension.Equals(".cmx", StringComparison.OrdinalIgnoreCase)
            || extension.Equals(".bcf", StringComparison.OrdinalIgnoreCase)
            || extension.Equals(".cfp", StringComparison.OrdinalIgnoreCase)
            || extension.Equals(".skn", StringComparison.OrdinalIgnoreCase)
            || extension.Equals(".bmf", StringComparison.OrdinalIgnoreCase)
            || extension.Equals(".bmp", StringComparison.OrdinalIgnoreCase)
            || extension.Equals(".tga", StringComparison.OrdinalIgnoreCase);
    }
}
