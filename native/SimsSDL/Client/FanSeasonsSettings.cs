using System.Globalization;
using System.Text.Json;
using SimsSDL.Core;

namespace SimsSDL;

internal sealed class FanSeasonsSettings
{
    public const string PanelId = "fan-seasons-options";
    private const string MarkerFile = "expansionpack8/seasonscareers.iff";
    private static readonly int[] Lengths = [3, 7, 14, 21, 28, 35, 42];

    private sealed record Stored(bool Seasons = true, bool Weather = true, int SeasonLength = 7, bool Holidays = true,
        bool AutumnLeaves = true, int WeatherVolume = 10);

    private readonly string _path;
    private Stored _values;
    private bool _canImport;

    private FanSeasonsSettings(string dataRoot)
    {
        _path = Path.Combine(dataRoot, "Settings", "fan-seasons.json");
        _canImport = !File.Exists(_path);
        _values = Read(_path);
    }

    public static bool Applies(ContentPack pack) =>
        pack.Manifest.IsGameFolderOverlay && pack.Assets.ContainsKey(MarkerFile);

    public static IReadOnlyList<PackOptionsPageDeclaration>? OptionsPages(ContentPack pack) =>
        pack.Manifest.OptionsPages ?? (Applies(pack) ? [Page] : null);

    public static FanSeasonsSettings? For(GameContent content, string dataRoot) =>
        content.Packs.Ordered.FirstOrDefault(Applies) is { } pack ? Load(dataRoot, pack.Manifest.Id) : null;

    public static FanSeasonsSettings Load(string dataRoot, string packId) => new(dataRoot) { PackId = packId };

    public string PackId { get; private init; } = "";

    public static PackOptionsPageDeclaration Page { get; } = new(
        "play",
        PanelId,
        [
            new("seasons", "Seasons", "toggle-seasons",
                PopupTitle: "About Seasons",
                PopupBody: "When off, it is always summer: no falling leaves, no snow and no weather."),
            new("weather", "Weather", "toggle-weather", EnabledWhen: "seasons",
                PopupTitle: "About Weather",
                PopupBody: "When off, the skies stay dry: no rain, snow or thunderstorms."),
            new("autumnLeaves", "Autumn Leaves", "toggle-leaves", EnabledWhen: "seasons",
                PopupTitle: "About Autumn Leaves",
                PopupBody: "Show fallen leaves on the lawn. Sims can still rake leaf piles either way."),
            new("seasonLength", "Season Length", EnabledWhen: "seasons", Kind: "stepper", DefaultValue: "7",
                Choices: Lengths.Select(static days => new PackOptionsChoiceDeclaration(
                    days.ToString(CultureInfo.InvariantCulture),
                    $"{days} Days",
                    "length-" + days.ToString(CultureInfo.InvariantCulture))).ToArray(),
                PopupTitle: "About Days per Season",
                PopupBody: "Choose three days for a short season or up to six weeks for a long one. Weekends still come every seven days."),
            new("weatherVolume", "Weather Volume", Kind: "stepper", DefaultValue: "10", EnabledWhen: "weatherSounds",
                Choices: Enumerable.Range(0, 11).Select(static level => new PackOptionsChoiceDeclaration(
                    level.ToString(CultureInfo.InvariantCulture), level == 0 ? "Mute" : level.ToString(CultureInfo.InvariantCulture),
                    "volume-" + level.ToString(CultureInfo.InvariantCulture))).ToArray(),
                PopupTitle: "About Weather Volume",
                PopupBody: "Adjust rain, snow and thunder without changing other sound effects."),
        ], Title: "Seasons");

    public IReadOnlyDictionary<string, string> Values => new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["seasons"] = _values.Seasons ? "on" : "off",
        ["weather"] = _values.Weather ? "on" : "off",
        ["autumnLeaves"] = _values.AutumnLeaves ? "on" : "off",
        ["weatherSounds"] = _values.Seasons && _values.Weather ? "on" : "off",
        ["weatherVolume"] = _values.WeatherVolume.ToString(CultureInfo.InvariantCulture),
        ["seasonLength"] = _values.SeasonLength.ToString(CultureInfo.InvariantCulture),
    };

    public bool LegacyHolidays => _values.Holidays;

    public Dictionary<string, object?> Request(bool weekendHolidays) => new()
    {
        ["seasons"] = _values.Seasons,
        ["weather"] = _values.Weather,
        ["seasonLength"] = _values.SeasonLength,
        ["holidays"] = weekendHolidays,
        ["autumnLeaves"] = _values.AutumnLeaves,
        ["weatherVolume"] = _values.WeatherVolume,
    };

    public bool ImportLocalOptions(IReadOnlyDictionary<string, string> values)
    {
        if (!_canImport || values.GetValueOrDefault("ownCalendar") != "off" ||
            !int.TryParse(values.GetValueOrDefault("daysPerSeason"), CultureInfo.InvariantCulture, out int days))
            return false;
        return Store(_values with
        {
            Seasons = values.GetValueOrDefault("seasons") != "off",
            Weather = values.GetValueOrDefault("weather") != "off",
            AutumnLeaves = values.GetValueOrDefault("autumnLeaves") != "off",
            SeasonLength = Lengths.Contains(days) ? days : 7
        });
    }

    public bool Apply(string action)
    {
        var next = action switch
        {
            "toggle-seasons" => _values with { Seasons = !_values.Seasons },
            "toggle-weather" => _values with { Weather = !_values.Weather },
            "toggle-leaves" => _values with { AutumnLeaves = !_values.AutumnLeaves },
            _ when action.StartsWith("volume-", StringComparison.Ordinal) &&
                   int.TryParse(action["volume-".Length..], NumberStyles.None, CultureInfo.InvariantCulture, out int level) &&
                   level is >= 0 and <= 10 => _values with { WeatherVolume = level },
            _ when action.StartsWith("length-", StringComparison.Ordinal) &&
                   int.TryParse(action["length-".Length..], NumberStyles.None, CultureInfo.InvariantCulture, out int days) &&
                   Lengths.Contains(days) => _values with { SeasonLength = days },
            _ => null,
        };
        return next is not null && next != _values && Store(next);
    }

    private bool Store(Stored next)
    {
        _canImport = false;
        _values = next;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
            File.WriteAllBytes(_path, JsonSerializer.SerializeToUtf8Bytes(_values));
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
        }
        return true;
    }

    private static Stored Read(string path)
    {
        try
        {
            var stored = JsonSerializer.Deserialize<Stored>(File.ReadAllBytes(path)) ?? new Stored();
            return stored with
            {
                SeasonLength = Lengths.Contains(stored.SeasonLength) ? stored.SeasonLength : 7,
                WeatherVolume = Math.Clamp(stored.WeatherVolume, 0, 10),
            };
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException)
        {
            return new Stored();
        }
    }
}
