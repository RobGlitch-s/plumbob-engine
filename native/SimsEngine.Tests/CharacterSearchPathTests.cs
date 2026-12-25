using System.Text;
using SimsEngine.Content;
using Xunit;

namespace SimsEngine.Tests;

public sealed class CharacterSearchPathTests
{
    private static byte[] Far(params (string Name, string Text)[] entries)
    {
        var data = new MemoryStream();
        var writer = new BinaryWriter(data);
        writer.Write("FAR!byAZ"u8);
        writer.Write(1u);
        writer.Write(0u);
        var offsets = new List<int>();
        foreach (var (_, text) in entries) { offsets.Add((int)data.Position); writer.Write(Encoding.Latin1.GetBytes(text)); }
        var manifest = (int)data.Position;
        writer.Write((uint)entries.Length);
        for (var index = 0; index < entries.Length; index++)
        {
            writer.Write((uint)entries[index].Text.Length);
            writer.Write((uint)entries[index].Text.Length);
            writer.Write((uint)offsets[index]);
            writer.Write((uint)entries[index].Name.Length);
            writer.Write(Encoding.Latin1.GetBytes(entries[index].Name));
        }
        data.Position = 12;
        writer.Write((uint)manifest);
        return data.ToArray();
    }

    private static void Write(string game, string path, string text)
    {
        var full = Path.Combine([game, .. path.Split('\\')]);
        Directory.CreateDirectory(Path.GetDirectoryName(full)!);
        File.WriteAllText(full, text);
    }

    private static void MarkHousePartyInstalled(string game)
    {
        Write(game, @"ExpansionShared\Sound\houseparty.hot", "");
        Write(game, @"GameData\Ranger2.iff", "");
    }

    private static string Text(CharacterFile file) => Encoding.Latin1.GetString(file.Read().Span);

    [Fact]
    public void SkinsPathFollowsTheOriginalFolderOrderAndTheFirstFileWins()
    {
        var game = Directory.CreateTempSubdirectory("skins").FullName;
        try
        {
            Write(game, @"GameData\Skins\B001.cmx", "base");
            Write(game, @"GameData\cmx2\B002.cmx", "cmx2");
            Write(game, @"GameData\cmxpreview\B003.cmx", "preview");
            MarkHousePartyInstalled(game);
            Directory.CreateDirectory(Path.Combine(game, "ExpansionPack2"));
            File.WriteAllBytes(Path.Combine(game, "ExpansionPack2", "ExpansionPack2.far"),
                Far(("Skins/B001.cmx", "pack"), ("Skins/B004.cmx", "pack far"), ("Animations/A1.cfp", "anim"), ("Other/X.cmx", "other")));
            Write(game, @"ExpansionPack2\Skins\ct-cost.cmx", "loose");

            var path = CharacterSearchPath.Skins(game);
            Assert.Equal([@"GameData\Skins", @"GameData\cmx2", @"GameData\cmxpreview", @"ExpansionPack2\Skins", @"ExpansionPack2\Animations"],
                path.Folders.Select(folder => folder.Folder));
            Assert.Equal("base", Text(path.Find("b001.CMX")!));
            Assert.Equal("pack", Text(Assert.Single(path.Shadowed)));
            Assert.Equal("pack far", Text(path.Find("B004.cmx")!));
            Assert.Equal("loose", Text(path.Find("ct-cost.cmx")!));
            Assert.Null(path.Find("X.cmx"));
            Assert.Equal(5, path.OfExtension(".cmx").Count());
            Write(game, @"ExpansionShared\Skins\S.cmx", "shared");
            Assert.Equal(@"ExpansionShared\Skins", CharacterSearchPath.Skins(game).Find("S.cmx")!.Folder);
        }
        finally { Directory.Delete(game, true); }
    }

    private static void Backdate(string game)
    {
        var past = DateTime.UtcNow.AddHours(-1);
        foreach (var directory in Directory.EnumerateDirectories(game, "*", SearchOption.AllDirectories).Append(game))
            Directory.SetLastWriteTimeUtc(directory, past);
    }

    [Fact]
    public void SkinsPathIsReusedUntilASearchedFolderChanges()
    {
        var game = Directory.CreateTempSubdirectory("skins-memo").FullName;
        try
        {
            Write(game, @"GameData\Skins\B001.cmx", "base");
            Backdate(game);
            var first = CharacterSearchPath.Skins(game);
            Assert.Same(first, CharacterSearchPath.Skins(game));

            Write(game, @"GameData\Skins\B002.cmx", "added");
            var updated = CharacterSearchPath.Skins(game);
            Assert.NotSame(first, updated);
            Assert.Equal("added", Text(updated.Find("B002.cmx")!));

            Backdate(game);
            var settled = CharacterSearchPath.Skins(game);
            Assert.Same(settled, CharacterSearchPath.Skins(game));
            Assert.Equal("added", Text(settled.Find("B002.cmx")!));

            Write(game, @"ExpansionShared\Skins\S.cmx", "shared");
            MarkHousePartyInstalled(game);
            Assert.Equal(@"ExpansionShared\Skins", CharacterSearchPath.Skins(game).Find("S.cmx")!.Folder);
        }
        finally { Directory.Delete(game, true); }
    }

    [Fact]
    public void TexturePathPutsPackAccessoriesBeforeSkinsAndTexturesLast()
    {
        var game = Directory.CreateTempSubdirectory("textures").FullName;
        try
        {
            Write(game, @"GameData\Skins\T.bmp", "skins");
            Write(game, @"GameData\Textures\T.bmp", "textures");
            Write(game, @"GameData\Textures\U.bmp", "textures");
            MarkHousePartyInstalled(game);
            Write(game, @"ExpansionPack2\Accessories\T.bmp", "accessories");
            Write(game, @"ExpansionPack2\Skins\T.bmp", "pack skins");

            var path = CharacterSearchPath.Textures(game);
            Assert.Equal([@"ExpansionPack2\Accessories", @"ExpansionPack2\Skins", @"GameData\Skins", @"GameData\Textures"],
                path.Folders.Select(folder => folder.Folder));
            Assert.Equal("accessories", Text(path.Find("T.bmp")!));
            Assert.Equal(@"GameData\Textures", path.Find("U.bmp")!.Folder);
            Assert.Equal(3, path.Shadowed.Count);
        }
        finally { Directory.Delete(game, true); }
    }

    [Fact]
    public void APackWithAnimationsAndNoObjectsIsSearched()
    {
        var game = Directory.CreateTempSubdirectory("character-folder").FullName;
        var pack = Directory.CreateTempSubdirectory("animation-pack").FullName;
        try
        {
            Write(game, @"GameData\Skins\B001.cmx", "base");
            Write(pack, "B001.cmx", "pack");
            Write(pack, "moves.bcf", "moves");
            var registry = ObjectRegistry.Scan(game);
            registry.RegisterCharacterFolders([pack, pack]);
            Assert.Equal([pack], registry.CharacterFolders);
            Assert.Equal("moves", Text(CharacterSearchPath.Animation(game, registry).Find("moves.bcf")!));
            Assert.Equal("base", Text(CharacterSearchPath.Skins(game, registry).Find("B001.cmx")!));
            Assert.Null(CharacterSearchPath.Animation(game).Find("moves.bcf"));

            var refreshed = registry.WithRefreshedPeople();
            Assert.Equal([pack], refreshed.CharacterFolders);
            Assert.Equal("moves", Text(CharacterSearchPath.Animation(game, refreshed).Find("moves.bcf")!));
        }
        finally
        {
            Directory.Delete(game, recursive: true);
            Directory.Delete(pack, recursive: true);
        }
    }

    [Fact]
    public void DownloadsFolderDiscoversLooseNestedAndFarSkinsWithoutIffAndRespectsDisabledDownloads()
    {
        var game = Directory.CreateTempSubdirectory("downloads-skins").FullName;
        try
        {
            Write(game, @"GameData\Skins\BaseShadow.cmx", "base");
            Write(game, @"Downloads\RootSkin.cmx", "root-skin");
            Write(game, @"Downloads\SkinOnlyPack\Nested\CustomBody.cmx", "nested-body");
            Write(game, @"Downloads\SkinOnlyPack\Nested\CustomBody.skn", "nested-skn");
            Write(game, @"Downloads\SkinOnlyPack\Nested\CustomTex.bmp", "nested-tex");
            Write(game, @"Downloads\SkinOnlyPack\Nested\BaseShadow.cmx", "dl-shadowed");
            Write(game, @"Downloads\DisabledPack\Hidden.cmx", "hidden");
            File.WriteAllText(Path.Combine(game, ".disabled-downloads.txt"), "DisabledPack\n");

            Directory.CreateDirectory(Path.Combine(game, "Downloads", "FarOnlyPack"));
            File.WriteAllBytes(
                Path.Combine(game, "Downloads", "FarOnlyPack", "SkinsPack.far"),
                Far(("Skins/FarSkin.cmx", "far-skin"), ("Textures/FarTex.bmp", "far-tex")));

            foreach (var reg in new ObjectRegistry?[] { null, ObjectRegistry.Scan(game, people: Path.Combine(game, "UserData", "Characters")) })
            {
                var skins = CharacterSearchPath.Skins(game, reg);
                Assert.Equal("base", Text(skins.Find("BaseShadow.cmx")!));
                Assert.Equal("root-skin", Text(skins.Find("RootSkin.cmx")!));
                Assert.Equal("nested-body", Text(skins.Find("CustomBody.cmx")!));
                Assert.Equal("nested-skn", Text(skins.Find("CustomBody.skn")!));
                Assert.Equal("far-skin", Text(skins.Find("FarSkin.cmx")!));
                Assert.Null(skins.Find("Hidden.cmx"));

                var textures = CharacterSearchPath.Textures(game, reg);
                Assert.Equal("nested-tex", Text(textures.Find("CustomTex.bmp")!));
                Assert.Equal("far-tex", Text(textures.Find("FarTex.bmp")!));
                Assert.Null(textures.Find("Hidden.cmx"));
            }
        }
        finally { Directory.Delete(game, true); }
    }

    [Fact]
    public void DownloadsFarFallbackAtGameRootIsDiscoveredWhenDownloadsFolderIsAbsent()
    {
        var game = Directory.CreateTempSubdirectory("downloads-far-fallback").FullName;
        try
        {
            File.WriteAllBytes(
                Path.Combine(game, "Downloads.far"),
                Far(("Custom/ArchiveSkin.cmx", "dl-far-skin"), ("Custom/ArchiveTex.bmp", "dl-far-tex")));

            var skins = CharacterSearchPath.Skins(game);
            Assert.Equal("dl-far-skin", Text(skins.Find("ArchiveSkin.cmx")!));
            var textures = CharacterSearchPath.Textures(game);
            Assert.Equal("dl-far-tex", Text(textures.Find("ArchiveTex.bmp")!));
        }
        finally { Directory.Delete(game, true); }
    }

    [Fact]
    public void UppercaseFarArchivesAndMissingHotMarkersStillMountSkinsAndTexturesOnUnix()
    {
        var game = Directory.CreateTempSubdirectory("uppercase-far").FullName;
        try
        {
            Directory.CreateDirectory(Path.Combine(game, "GameData", "Textures"));
            File.WriteAllBytes(
                Path.Combine(game, "GameData", "Textures", "TEXTURES.FAR"),
                Far(("C001FAlgt_01.bmp", "base-head-tex")));

            Directory.CreateDirectory(Path.Combine(game, "ExpansionPack2"));
            File.WriteAllBytes(
                Path.Combine(game, "ExpansionPack2", "EXPANSIONPACK2.FAR"),
                Far(("Skins/B700MAFit_ct.cmx", "ep2-skin"), ("Skins/B700MAFitlgt_ct.bmp", "ep2-tex")));

            Directory.CreateDirectory(Path.Combine(game, "Deluxe"));
            File.WriteAllBytes(
                Path.Combine(game, "Deluxe", "DELUXE.FAR"),
                Far(("Skins/C012FC_poofy.cmx", "deluxe-head"), ("Skins/C012FClgt_poofy.bmp", "deluxe-tex")));

            File.WriteAllBytes(
                Path.Combine(game, "DOWNLOADS.FAR"),
                Far(("Custom/CCSkin.cmx", "cc-skin"), ("Custom/CCTex.bmp", "cc-tex")));

            var skins = CharacterSearchPath.Skins(game);
            Assert.Equal("ep2-skin", Text(skins.Find("B700MAFit_ct.cmx")!));
            Assert.Equal("deluxe-head", Text(skins.Find("C012FC_poofy.cmx")!));
            Assert.Equal("cc-skin", Text(skins.Find("CCSkin.cmx")!));

            var textures = CharacterSearchPath.Textures(game);
            Assert.Equal("base-head-tex", Text(textures.Find("C001FAlgt_01.bmp")!));
            Assert.Equal("ep2-tex", Text(textures.Find("B700MAFitlgt_ct.bmp")!));
            Assert.Equal("deluxe-tex", Text(textures.Find("C012FClgt_poofy.bmp")!));
            Assert.Equal("cc-tex", Text(textures.Find("CCTex.bmp")!));
        }
        finally { Directory.Delete(game, true); }
    }
}
