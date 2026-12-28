using System.Text.Json;
using SimsNative.Plugins;

namespace Local.Seasons;

public sealed partial class SeasonsPlugin
{
    private static readonly string[] ExternalWeatherNames = ["Clear", "Rain", "Snow", "Thunderstorm"];

    private float externalWetness;
    private int? externalWetnessMinute;

    private PluginExternalSeasons? External
    {
        get
        {
            try { return context.Simulation.ExternalSeasons; }
            catch { return null; }
        }
    }

    private bool FollowingExternal => External is not null;

    public bool PresentsExternalSeasons => true;

    private int ExternalDay(int season) => ((season + 3) % 4) * DaysPerSeason + DaysPerSeason / 2;

    private void SyncExternalState(PluginExternalSeasons external)
    {
        int house = 0;
        bool simless = false;
        int minutes = 720;
        bool paused = true;
        IReadOnlyList<PluginActor> actors = [];
        try
        {
            var sim = context.Simulation;
            house = sim.House;
            paused = sim.Paused;
            if (house > 0)
            {
                simless = IsSimlessBuildMode(sim);
                minutes = sim.Hours * 60 + sim.Minutes;
                if (!simless) actors = sim.Actors;
            }
        }
        catch
        {
        }

        bool activeLot = house > 0 && !simless;
        if (house != lastHouse)
        {
            publishedExternalCalendar = null;
            walkers.Clear();
            footprints.Clear();
            ResetAutumnFlora();
            lastPublishedPrintSequence = 0;
            externalWetness = 0f;
            externalWetnessMinute = null;
        }
        lastHouse = activeLot ? house : 0;
        lastDay = null;

        var vacationWinter = activeLot && house is >= 40 and <= 42;
        var seasonal = activeLot && external.FollowsSeasons && !vacationWinter;
        var season = seasonal ? external.Season : 1;
        var hour = Math.Clamp(minutes, 0, 1439) / 60f;
        var dayIndex = ExternalDay(season);
        var falling = seasonal ? external.Weather : 0;
        var intensity = seasonal && falling != 0 ? Math.Clamp(external.Intensity, 0f, 1f) : 0f;
        var raining = falling is 1 or 3 && intensity > 0f;
        var rain = falling == 3 ? QuantizePrecipitation(0.6f + 0.4f * intensity) : QuantizePrecipitation(intensity);
        var cover = falling == 0 ? (season == 3 ? 0.3f : 0.12f) : Math.Clamp(0.55f + 0.4f * intensity, 0f, 1f);

        if (!paused && seasonal)
        {
            var passed = externalWetnessMinute is int last ? (minutes - last + 1440) % 1440 : 0;
            if (passed is > 0 and <= 60)
            {
                externalWetness = raining
                    ? Math.Min(1f, externalWetness + passed * (0.2f + intensity) / 60f)
                    : Math.Max(0f, externalWetness - passed / 240f);
            }
            externalWetnessMinute = minutes;
        }
        else if (!seasonal)
        {
            externalWetness = 0f;
        }

        int mode;
        float amount;
        var snowCover = Math.Clamp(external.SnowCover, 0f, 1f);
        var leafCover = Math.Clamp(external.LeafCover, 0f, 1f);
        if (seasonal && snowCover > 0.02f) (mode, amount) = (2, QuantizeSnow(snowCover * SnowStageAmounts[^1]));
        else if (seasonal && leafCover > 0.02f) (mode, amount) = (1, MathF.Round(leafCover * 9f) / 9f);
        else (mode, amount) = (0, 0f);
        var wetness = mode == 2 ? 0f : QuantizeWetness(externalWetness);
        if (vacationWinter) { mode = 2; amount = 1.4f; rain = 0.35f; cover = 0.48f; wetness = 0; falling = 2; }
        if (!activeLot) { mode = 0; amount = 0; rain = 0; cover = 0; wetness = 0; falling = 0; }

        Track(actors, mode == 2 && activeLot);
        var (rise, set) = Daylight(dayIndex + hour / 24f, seasonal);
        var parameters = vacationWinter
            ? Lighting(hour, rise, set, 0.42f, 0.08f, 3)
            : Lighting(hour, rise, set, cover, rain, seasonal ? season : 1);
        float Param(string key, float fallback = 0f) => parameters.TryGetValue(key, out float v) ? v : fallback;

        var muffle = mode == 2 ? Math.Min(1f, 0.6f * Math.Min(1f, amount) + 0.25f * Math.Max(0f, amount - 1f) + 0.3f * rain) : 0f;
        var springBloom = seasonal && season == 0 && mode == 0 ? 0.6f : 0f;
        var snowfall = rain > 0.01f ? (falling == 2 ? 1f : -1f) : 0f;
        var thunder = seasonal && falling == 3 && rain > 0f ? 1f : 0f;
        var evening = hour >= 19.5f ? Math.Clamp((hour - 19.5f) / 2f, 0f, 1f) : hour < 4.5f ? Math.Clamp((4.5f - hour) / 2f, 0f, 1f) : 0f;
        var fireflies = seasonal && season == 1 && mode == 0 && rain <= 0.02f && falling == 0 ? evening * 0.85f : 0f;
        var frost = vacationWinter ? 0.55f : 0f;
        var autumnLeavesAirborne = seasonal && mode == 1 && amount > 0.25f && rain <= 0.02f;

        if (mode == 1 && seasonal)
        {
            if (lastAutumnEnvMode >= 0 && lastAutumnEnvMode != 1)
            {
                autumnFloraHouse = 0;
                autumnFloraHash = 0;
            }
            TryRefreshAutumnFlora(house);
        }
        lastAutumnEnvMode = mode;
        var useAutumnFlora = mode == 1 && seasonal && autumnFloraHouse == house;

        int effSeason = vacationWinter ? 3 : seasonal ? season : 1;
        float elevationScale = 0.8f * (effSeason switch { 0 => 0.95f, 1 => 1.05f, 2 => 0.86f, _ => 0.72f });
        float tintScale = effSeason switch { 0 => 1.05f, 1 => 1.00f, 2 => 1.12f, _ => 0.78f };
        var bb = context.SharedBlackboard;
        bb["sky.season"] = seasonal || vacationWinter ? effSeason : -1;
        bb["sky.sunrise"] = rise;
        bb["sky.sunset"] = set;
        bb["sky.cloudCover"] = cover;
        bb["sky.cloudShade"] = 0f;
        bb["sky.cloudHeight"] = Param("cloudHeight", 18f);
        bb["sky.windX"] = Param("windX");
        bb["sky.windY"] = Param("windY");
        bb["sky.precipitation"] = rain;
        bb["sky.wetness"] = wetness;
        bb["sky.snowPack"] = mode == 2 && amount > 0f ? 1f : 0f;
        bb["sky.snowfall"] = snowfall;
        bb["sky.thunder"] = thunder;
        bb["sky.elevationScale"] = elevationScale;
        bb["sky.tintScale"] = tintScale;

        SeasonTrailMark[] activePrints = useAutumnFlora
            ? autumnPrints.Where(p => p.Sequence > lastPublishedPrintSequence).ToArray()
            : footprints.Where(p => p.Sequence > lastPublishedPrintSequence).ToArray();
        if (activePrints.Length > 0)
            lastPublishedPrintSequence = activePrints[^1].Sequence;

        bool hudActive = seasonal;
        string cycleTip = hudActive ? SeasonNames[season] : string.Empty;
        string sky = hudActive ? ExternalWeatherNames[falling] : string.Empty;
        float audioGain = 1f - 0.30f * muffle;
        float audioCutoff = muffle <= 0.01f ? 0f : 20000f * MathF.Pow(3200f / 20000f, muffle);
        bool atmosphere = rain > 0f || (wetness > 0f && mode != 2) || fireflies > 0.05f || autumnLeavesAirborne;
        bool displaced = mode == 2 || useAutumnFlora;
        float trailRecovery = mode == 2 ? rain / 60f : 0f;

        string sig = FormattableString.Invariant(
            $"ext|{external.WeatherGain:F2}|{hudActive}|{house}|{effSeason}|{cycleTip}|{sky}|{seasonal}|{mode}|{amount:F3}|{cover:F3}|{rain:F3}|{wetness:F3}|{springBloom:F3}|{snowfall:F1}|{fireflies:F3}|{frost:F2}|{thunder:F1}|{Param("glow"):F3}|{Param("dayProgress", 0.5f):F3}|{audioGain:F3}|{audioCutoff:F1}|{atmosphere}|{displaced}|{activePrints.Length}");
        if (activeLot && !simless) PublishExternalCalendar(minutes, seasonal, falling);
        if (activePrints.Length == 0 && string.Equals(lastClientStateSignature, sig, StringComparison.Ordinal))
            return;
        lastClientStateSignature = sig;

        var wire = new SeasonsWireState(
            Active: hudActive,
            House: house,
            Season: effSeason,
            CycleTooltip: cycleTip,
            WeatherTooltip: sky,
            SeasonalTerrain: seasonal,
            SurfaceMode: mode,
            SurfaceAmount: amount,
            CloudCover: cover,
            CloudShade: 0f,
            CloudHeight: Param("cloudHeight", 18f),
            Precipitation: rain,
            Wetness: wetness,
            SpringBloom: springBloom,
            Snowfall: snowfall,
            Fireflies: fireflies,
            Hail: 0f,
            Frost: frost,
            Thunder: thunder,
            WindX: Param("windX"),
            WindY: Param("windY"),
            NightGlow: Param("glow"),
            DayProgress: Param("dayProgress", 0.5f),
            SunUp: Param("sunUp", 1f),
            SunToward: Param("sunToward"),
            SunRight: Param("sunRight"),
            SunReach: Param("reach", 14f),
            GroundOffset: Param("groundOffset"),
            AudioGain: audioGain,
            AudioCutoff: audioCutoff,
            Atmosphere: atmosphere,
            DisplacedSurface: displaced,
            TrailRecovery: trailRecovery,
            Prints: activePrints,
            ExternalSounds: seasonal,
            WeatherGain: external.WeatherGain);
        context.PublishClientState(JsonSerializer.SerializeToUtf8Bytes(wire));
    }

    private (int Minute, bool Seasonal, int Falling)? publishedExternalCalendar;

    private void PublishExternalCalendar(int minute, bool seasonal, int falling)
    {
        if (publishedExternalCalendar == (minute, seasonal, falling)) return;
        publishedExternalCalendar = (minute, seasonal, falling);
        context.SetPanelValue("season-settings", "ownCalendar", "off");
        PluginExternalCalendar? calendar;
        try { calendar = context.Simulation.ExternalCalendar; }
        catch { calendar = null; }
        foreach (var binding in ForecastBindings) context.SetPanelValue(Panel, binding, "");
        if (!seasonal || calendar is not { } c)
        {
            context.SetPanelValue(Panel, "today", "This town keeps its own weather.");
            return;
        }

        static string In(int days) => days == 0 ? "today" : days == 1 ? "tomorrow" : $"in {days} days";
        context.SetPanelValue(Panel, "season", c.SeasonsOff
            ? "It is always summer here."
            : $"{SeasonNames[c.Season]}, day {c.DayInSeason} of {c.SeasonLength}");
        context.SetPanelValue(Panel, "now", "Now: " + (falling switch
        {
            1 => "raining",
            2 => "snowing",
            3 => "thunderstorm",
            _ => "fair skies",
        }));
        if (!c.SeasonsOff && c.DaysToHalloween >= 0)
            context.SetPanelValue(Panel, "today", "Halloween " + In(c.DaysToHalloween));
        else if (!c.SeasonsOff && c.DaysToWinterLights >= 0)
            context.SetPanelValue(Panel, "today", "Winter Lights " + In(c.DaysToWinterLights));
        context.SetPanelValue(Panel, "tomorrow", c.HolidaysOff
            ? "No weekend holidays."
            : !c.Controller
                ? ""
                : c.DaysToHoliday < 0
                    ? "No more days off this season."
                    : (c.DaysToHoliday == 0 ? c.HolidayForced : c.NextHolidayForced)
                        ? "Holiday " + In(c.DaysToHoliday)
                        : "Weekend " + In(c.DaysToHoliday));
        if (!c.SeasonsOff && !c.Forced)
            context.SetPanelValue(Panel, "next", $"{SeasonNames[c.NextSeason]} begins {In(c.DaysToNextSeason)}");
    }
}
