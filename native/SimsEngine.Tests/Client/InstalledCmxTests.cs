using SimsSDL.Core;

namespace SimsEngine.Tests.Client;

public sealed class InstalledCmxTests
{
    private const string Appearance = "version 300\r\n0\r\n1\r\nCreatorSkin\r\n0\r\n0\r\n0\r\n0\r\n";

    [Fact]
    public void InstalledCreatorCreditsPreservePackConflictChecks()
    {
        var root = Directory.CreateTempSubdirectory();
        try
        {
            var skins = root.CreateSubdirectory("game/GameData/Skins");
            var pack = root.CreateSubdirectory("pack");
            var files = pack.CreateSubdirectory("files/GameData/Skins");
            File.WriteAllText(Path.Combine(pack.FullName, "pack.json"),
                """{"schemaVersion":1,"id":"test.skin","name":"Test Skin","version":"1.0.0","baseGameVersion":"1.90","dependencies":[],"overrides":[]}""");
            File.WriteAllText(Path.Combine(files.FullName, "new.cmx"), Appearance);
            var stack = new PackStack([new ContentPack(pack.FullName)]);
            var resources = new BaseGameResources(PackContentPaths.ResolveSymlinksInPath(Path.Combine(root.FullName, "game")));
            var original = Path.Combine(skins.FullName, "original.cmx");
            const string footer = "  // creator credit\r\n\u001a\0\r\n";
            File.WriteAllText(original, Appearance.Replace("CreatorSkin", "OtherSkin") + footer);
            stack.ValidateBaseAvatarResources(resources);

            File.WriteAllText(original, Appearance.Replace("CreatorSkin", "creatorskin") + footer);
            var conflict = Assert.Throws<ContentError>(() => stack.ValidateBaseAvatarResources(resources));
            Assert.Contains("appearance:creatorskin", conflict.Message);
            Assert.Contains("original.cmx", conflict.Message);
        }
        finally
        {
            root.Delete(recursive: true);
        }
    }

    [Fact]
    public void UnreadableInstalledSkinDoesNotRelaxPackValidation()
    {
        var bytes = System.Text.Encoding.ASCII.GetBytes(Appearance + "unexpected data");
        Assert.Empty(AvatarContainer.ReadInstalled(bytes, "downloads/skins.far::bad.cmx"));
        Assert.Throws<ContentError>(() => AvatarContainer.Read(bytes, "downloads/bad.cmx", "test.skin"));
    }
}
