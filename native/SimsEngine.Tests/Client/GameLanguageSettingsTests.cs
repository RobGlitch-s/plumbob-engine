using SimsEngine.Formats;
using SimsEngine.Simulation;
using SimsSDL;
using SimsSDL.Core;
using SimsSDL.UI;
using SimsSimulation;

namespace SimsEngine.Tests.Client;

[Collection("UI rendering")]
public sealed class GameLanguageSettingsTests
{
    [InstalledFact]
    public void PortugueseVisitMenuKeepsFamilyNamesAndFontInputLiteral()
    {
        var game = TestGameLocator.Locate();
        Assert.NotNull(game);
        var content = new GameContent(game, languageCode: 14);
        var font = new SimsBitmapFont(content.Read("UIGraphics/Fonts/variablesans_10.ffn"));
        Assert.Equal("Verão", UiText.T("Summer"));
        Assert.Equal("Summer", Assert.Single(font.WrappedLines("Summer", 200)));
        var action = new SimInteraction(0, 0, false, "Visit.../Summer", plugin: "plumbob.visit", entry: "visit:2");
        var root = Assert.Single(OriginalPieNode.Build([action]));
        Assert.Equal("Visitar...", root.Label);
        var family = Assert.Single(root.Children);
        Assert.Equal("Summer", family.Label);
        Assert.Same(action, family.Action);
    }

    [InstalledTheory]
    [InlineData(14)]
    [InlineData(17)]
    [InlineData(18)]
    public void PlayOptionsUseTheInstalledTranslation(int code)
    {
        var game = TestGameLocator.Locate();
        Assert.NotNull(game);
        var content = new GameContent(game, languageCode: code);
        var strings = new OriginalUIStrings(content);
        var file = IffFile.Open(Path.Combine(game, "GameData", "UIText.iff"));
        var chunk = file.Find(ResourceType.Str, 145);
        Assert.NotNull(chunk);
        var entries = StringTable.Read(file, chunk).Entries.Where(e => e.Language == code).ToArray();
        Assert.Equal(code, content.Language.Code);
        Assert.True(entries.Length > 11);
        Assert.False(string.IsNullOrWhiteSpace(entries[11].Value));
        Assert.Equal(entries[11].Value, strings.OptionString(11, ""));
    }

    [InstalledFact]
    public void PlayableLotUsesTheSelectedLanguageForDialogsAndScripts()
    {
        var game = E2E.E2EHarness.RequireGameDir(5);
        var content = new GameContent(game, languageCode: 14);
        var house = Path.Combine(game, "UserData", "Houses", "House05.iff");
        var world = WorldBootstrap.Load(game, house, (byte)content.Language.Code).World;
        Assert.Equal(14, world.Language);
        Assert.Equal(14, world[SimulationGlobal.CurrentLanguage]);
        Assert.Equal(new OriginalUIStrings(content).CancelButton(), world.UiTextString(152, 1));
    }

    [InstalledFact]
    public void PortuguesePlayLabelsLeaveAdjacentCheckboxesClickable()
    {
        var game = TestGameLocator.Locate();
        Assert.NotNull(game);
        var content = new GameContent(game, languageCode: 14);
        var font = new SimsBitmapFont(content.Read("UIGraphics/Fonts/variablesans_10.ffn"));
        var panel = new OriginalOptionsPanelOverlay(content, new UIDevice(), new OriginalUIStrings(content), font);
        panel.SelectSubpage(OriginalOptionsPanelOverlay.Page.Play, 0);
        var controls = panel.Controls(new CGSize(800, 600));
        foreach (var (label, a) in controls)
        foreach (var (other, b) in controls)
        {
            if (label == other) continue;
            Assert.False(a.MinX < b.MaxX && b.MinX < a.MaxX && a.MinY < b.MaxY && b.MinY < a.MaxY,
                $"{label} overlaps {other}");
        }
    }

    [Theory]
    [InlineData(17, "Chinese (Simplified)", "zh-CN")]
    [InlineData(18, "Chinese (Traditional)", "zh-TW")]
    public void WebPagesPreferTheSelectedTemplatesAndFallBackToEnglish(int code, string name, string tag)
    {
        var root = Directory.CreateTempSubdirectory();
        try
        {
            void Template(string folder, string language)
            {
                var dir = root.CreateSubdirectory(Path.Combine("UserData", folder, language));
                File.WriteAllText(Path.Combine(dir.FullName, "neighborhood.html"), language + " ^^^^sims_web_language_code^^^^");
            }

            var language = InstalledGameLanguage.ForCode(code);
            string Export() => File.ReadAllText(NeighborhoodWebExport.Export(root.FullName, [],
                Path.Combine(root.FullName, "export"), language));
            Template("Web_Templates", "English");
            Assert.Equal("English en", Export());
            Template("Web Templates", name);
            Assert.Equal($"{name} {tag}", Export());
        }
        finally
        {
            root.Delete(recursive: true);
        }
    }
}
