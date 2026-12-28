using SimsSDL.Core;
using SimsSDL.UI;
using PlayOptions = SimsSDL.UI.OriginalOptionsPanelOverlay.PlayOptionsState;

namespace SimsEngine.Tests.Client;

public sealed class LanguageAndClockTests
{
    [Fact]
    public void NeedsDecaySettingsRoundTripAndDefaultToClassicSpeed()
    {
        var root = Directory.CreateTempSubdirectory();
        try
        {
            var path = Path.Combine(root.CreateSubdirectory("Settings").FullName, "options.json");
            File.WriteAllText(path, """{"schemaVersion":2,"freeWill":false}""");
            Assert.Equal(100, PlayOptions.Read(root.FullName).NeedsDecayPercent);
            var option = OriginalOptionsPanelOverlay.PlayOption.WeekendHolidays;
            Assert.False(option.Value(PlayOptions.Read(root.FullName)));
            var enabled = option.Toggled(PlayOptions.Read(root.FullName));
            File.WriteAllText(path, System.Text.Json.JsonSerializer.Serialize(enabled));
            Assert.True(option.Value(PlayOptions.Read(root.FullName)));
            foreach (int percent in new[] { 25, 50, 75, 100, -1, 0, 62, 200 })
            {
                var options = new PlayOptions { NeedsDecayPercent = percent, FreeWill = false };
                File.WriteAllText(path, System.Text.Json.JsonSerializer.Serialize(options));
                var loaded = PlayOptions.Read(root.FullName);
                Assert.False(loaded.FreeWill);
                Assert.Equal(percent is 25 or 50 or 75 or 100 ? percent : 100, loaded.NeedsDecayPercent);
            }
        }
        finally { root.Delete(true); }
    }

    [Fact]
    public void EverySlotCanBeSelectedIndependentlyOfTheClock()
    {
        Assert.Equal(Enumerable.Range(1, 20), InstalledGameLanguage.Choices.Select(l => l.Code));
        var root = Directory.CreateTempSubdirectory();
        try
        {
            var path = Path.Combine(root.CreateSubdirectory("Settings").FullName, "options.json");
            foreach (var code in Enumerable.Range(0, 21))
            foreach (bool clock in new[] { true, false })
            {
                var options = new PlayOptions { Language = code, Use24HourTime = clock };
                File.WriteAllText(path, System.Text.Json.JsonSerializer.Serialize(options));
                Assert.Equal(options, PlayOptions.Read(root.FullName));
            }
            File.WriteAllText(path, """{"language":99}""");
            Assert.Equal(0, PlayOptions.Read(root.FullName).Language);
            Assert.Null(PlayOptions.Read(root.FullName).Use24HourTime);
            File.WriteAllText(path, "null");
            Assert.Equal(new PlayOptions(), PlayOptions.Read(root.FullName));
        }
        finally { root.Delete(true); }
    }

    [InstalledFact]
    public void ClockSwitchesAtMidnightAndNoon()
    {
        var strings = new OriginalUIStrings(new GameContent(TestGameLocator.Locate()!, languageCode: 1));
        Assert.Equal("12:05 AM", strings.ClockText(0, 5));
        Assert.Equal("12:05 PM", strings.ClockText(12, 5));
        strings.Use24HourTime = true;
        Assert.Equal("00:05", strings.ClockText(0, 5));
        Assert.Equal("12:05", strings.ClockText(12, 5));
        Assert.Equal("23:59", strings.ClockText(23, 59));
    }
}
