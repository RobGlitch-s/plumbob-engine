using System.IO.Compression;

namespace SimsSDL;

internal sealed class DroppedContent : IDisposable
{
    internal sealed record Entry(string Path, Func<Stream> Open, long Length, bool IsLink = false);

    private readonly ZipArchive? _archive;
    internal IReadOnlyList<Entry> Entries { get; }

    private DroppedContent(string folder)
    {
        var options = new EnumerationOptions
        {
            RecurseSubdirectories = true,
            IgnoreInaccessible = false,
            AttributesToSkip = FileAttributes.ReparsePoint
        };
        Entries = Directory.EnumerateFiles(folder, "*", options)
            .Select(path => new Entry(Path.GetRelativePath(folder, path).Replace(Path.DirectorySeparatorChar, '/'),
                () => File.OpenRead(path), new FileInfo(path).Length))
            .ToList();
    }

    private DroppedContent(ZipArchive archive)
    {
        _archive = archive;
        Entries = archive.Entries
            .Where(e => e.Name.Length != 0)
            .Select(e => new Entry(e.FullName.Replace('\\', '/'), e.Open, e.Length,
                (e.ExternalAttributes >> 16 & 0xF000) == 0xA000 || (e.ExternalAttributes & (int)FileAttributes.ReparsePoint) != 0))
            .ToList();
    }

    internal static DroppedContent? Open(string path)
    {
        if (Directory.Exists(path)) return new DroppedContent(Path.GetFullPath(path));
        if (Path.GetExtension(path).ToLowerInvariant() is not (".zip" or ".nhood") || !File.Exists(path)) return null;
        var archive = ZipFile.OpenRead(path);
        try { return new DroppedContent(archive); }
        catch
        {
            archive.Dispose();
            throw;
        }
    }

    public void Dispose() => _archive?.Dispose();
}
