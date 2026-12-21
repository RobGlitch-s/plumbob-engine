using SimsSDL.Core;

namespace SimsEngine.Tests.Client;

public sealed class BaseGameResourcesTests
{
    [Fact]
    public void ScanSharesFilesAndArchiveManifestsOnlyWithinOneLoad()
    {
        var temp = Directory.CreateTempSubdirectory();
        try
        {
            string root = PackContentPaths.ResolveSymlinksInPath(temp.FullName);
            string downloads = Directory.CreateDirectory(Path.Combine(root, "Downloads", "Nested")).FullName;
            string[] extensions = ["IFF", "CmX", "BcF", "CFP", "skn", "bmf", "bmp", "TGA"];
            foreach (var ext in extensions)
                File.WriteAllBytes(Path.Combine(downloads, $"Test.{ext}"), []);
            File.WriteAllBytes(Path.Combine(downloads, "Photo.jpg"), []);
            File.WriteAllBytes(Path.Combine(downloads, ".hidden.iff"), []);
            string hidden = Directory.CreateDirectory(Path.Combine(root, ".hidden")).FullName;
            File.WriteAllBytes(Path.Combine(hidden, "hidden.far"), []);
            File.WriteAllBytes(Path.Combine(root, "Archive.FaR"),
                [.. "FAR!byAZ"u8, 1, 0, 0, 0, 16, 0, 0, 0, 0, 0, 0, 0]);

            var resources = new BaseGameResources(root);
            var expected = extensions.Select(ext => $"downloads/nested/test.{ext.ToLowerInvariant()}").Append("archive.far");
            Assert.Equal(expected.Order(StringComparer.Ordinal), resources.Files.Select(r => r.Key).Order(StringComparer.Ordinal));
            var far = Assert.Single(resources.Files, r => r.Key == "archive.far").Archive;
            Assert.Same(far, Assert.Single(resources.Files, r => r.Key == "archive.far").Archive);

            File.WriteAllBytes(Path.Combine(downloads, "new.iff"), []);
            Assert.DoesNotContain(resources.Files, r => r.Key.EndsWith("/new.iff", StringComparison.Ordinal));
            Assert.Contains(new BaseGameResources(root).Files, r => r.Key.EndsWith("/new.iff", StringComparison.Ordinal));
        }
        finally
        {
            temp.Delete(true);
        }
    }

    [Fact]
    public void ScanSkipsLinkedFilesAndDirectories()
    {
        if (OperatingSystem.IsWindows()) return;
        var temp = Directory.CreateTempSubdirectory();
        try
        {
            string root = Directory.CreateDirectory(Path.Combine(temp.FullName, "game")).FullName;
            string outside = Directory.CreateDirectory(Path.Combine(temp.FullName, "outside")).FullName;
            string archive = Path.Combine(outside, "unrelated.far");
            File.WriteAllBytes(archive, []);
            Directory.CreateSymbolicLink(Path.Combine(root, "Downloads"), outside);
            File.CreateSymbolicLink(Path.Combine(root, "archive.far"), archive);
            Assert.Empty(new BaseGameResources(PackContentPaths.ResolveSymlinksInPath(root)).Files);
        }
        finally
        {
            temp.Delete(true);
        }
    }
}
