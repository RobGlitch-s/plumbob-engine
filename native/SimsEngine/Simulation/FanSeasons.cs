using SimsEngine.Content;

namespace SimsEngine.Simulation;

public sealed record FanSeasonsOptions(bool Seasons = true, bool Weather = true, int SeasonLength = 7, bool Holidays = true,
    bool AutumnLeaves = true, int WeatherVolume = 10)
{
    public static FanSeasonsOptions Default { get; } = new();

    public static FanSeasonsOptions Current { get; set; } = Default;

    public int Flags => (Weather ? 0 : 1) | (Seasons ? 0 : 4) | (Holidays ? 0 : 8);

    public static int SnapSeasonLength(int days) => days == 3 ? 3 : (Math.Clamp(days, 7, 42) + 3) / 7 * 7;
}

public enum FanSeason : short { Summer, Autumn, Winter, Spring }

public enum FanWeather : short { Clear, Rain, Snow, Storm }

public readonly record struct FanSeasonsState(
    FanSeason Season,
    FanWeather Weather,
    float Intensity,
    float SnowCover,
    float LeafCover,
    bool FollowsSeasons);

public sealed class FanSeasons
{
    public const uint ControllerGuid = 0x80AD9D75;
    public const short EditionBit = 0x100;
    public const int FirstGlobal = 38;
    public const int LastTreeWritableGlobal = 47;

    private const int SeasonGlobal = 38;
    private const int WeatherGlobal = 39;
    private const int WeatherIntensityGlobal = 40;
    private const int SnowCoverGlobal = 41;
    private const int LeafCoverGlobal = 42;
    private const int HeartbeatGlobal = 43;
    private const int WinterwearGlobal = 44;
    private const int LotLoadedGlobal = 45;
    private const int SnowSeedGlobal = 46;
    private const int LeafSeedGlobal = 47;
    private const int RainwearGlobal = 48;
    private const int RainwearArtGlobal = 49;
    private const int SeasonLengthGlobal = 50;
    private const int OptionsGlobal = 51;
    private const int HeartbeatMinutes = 10;
    private const float WinterwearOnCover = 0.25f;
    private const float WinterwearOffCover = 0.05f;

    private const short EverydayOutfit = 0;
    private const short WinterOutfit = 17;
    private const short OutsideRoom = -5;

    private readonly int _rainwearArt;
    private readonly bool _vacation;
    private readonly Func<XPerson, bool> _hasRaincoat;
    private readonly Dictionary<short, short> _outfitBefore = [];
    private readonly Dictionary<short, short> _doorOutfit = [];
    private float _snow;
    private float _leaf;
    private int _lastMinute = -1;
    private int _stateHouse = -1;

    public FanSeasons(FanSeasonsOptions options, int rainwearArt, bool vacation, Func<XPerson, bool> hasRaincoat)
    {
        Options = options;
        _rainwearArt = rainwearArt;
        _vacation = vacation;
        _hasRaincoat = hasRaincoat;
    }

    public FanSeasonsOptions Options { get; set; }
    public bool Winterwear { get; private set; }
    public bool Rainwear { get; private set; }

    internal bool TryShortSeasonCall(XObject controller, StackFrame caller, short treeId, short[]? parameters)
    {
        if (Options.SeasonLength != 3 || controller.TypeRecord?.Key != unchecked((int)ControllerGuid) ||
            caller.Table is not BehaviorScope scope) return false;
        switch (scope.Private.Find(Formats.ResourceType.Bhav, (ushort)treeId)?.Label)
        {
            case "option_season_len":
                controller.Temporaries[0] = 3;
                return true;
            case "is_weekend":
                var args = parameters ?? controller.Temporaries;
                if (args.Length < 2 || args[1] != 3) return false;
                controller.Temporaries[0] = (short)(FanSeasonsCalendar.IsWeekend(args[0], 3) ? 1 : 0);
                return true;
            default:
                return false;
        }
    }

    public static bool IsInstalled(ObjectRegistry? registry) =>
        registry is not null && registry.Entries.Any(entry => entry.Guid == ControllerGuid);

    public static bool IsSnowDrift(uint guid) => guid == 0xADAD9DF9;

    public static ActionQueueSlot? JoinChoice(SimulationWorld world, XPerson host, XPerson guest)
    {
        if (world.FanSeasons is null || host == guest || PersonAgeCategory.IsPet(guest) ||
            guest[PersonData.IsGhost] != 0 || guest[PersonData.IsPersonAtWorkSchool] != 0 ||
            guest[ObjectData.Hidden] != 0 || guest[PersonData.NonInterruptible] != 0 ||
            host.CurrentActionRecord is not { Owner: { } owner } active || owner is XPerson ||
            world.InteractionLifecycle.InterruptRequested(host, active.Sequence) ||
            world.ObjectById(owner.Id) != owner || guest.CurrentActionRecord?.Owner == owner) return null;

        var interaction = world.EffectiveInteractions(owner)?.Interactions.FirstOrDefault(e => e.TtaIndex == active.RawDword10);
        if (interaction is not { JoiningIndex: >= 0 } || (interaction.Flags & 2) == 0) return null;
        for (int i = guest.ActionQueueCurrent; i < guest.ActionQueueEnd; i++)
            if (guest.ActionQueue[i & 7].Owner == owner) return null;

        return InteractionMenus.Read(world, guest, owner).FirstOrDefault(choice =>
            choice.RawDword10 == interaction.JoiningIndex && choice.Owner == owner && !world.IsImmediateMenuInteraction(choice));
    }

    public static byte[] LevelSnowDrift(byte[] depth, byte[] alpha, int width, int height, float zoom)
    {
        const float DepthPerRow = 97.97959f / 32f;
        if (depth.Length != width * height || alpha.Length != depth.Length) return depth;
        var perRow = DepthPerRow / zoom;
        var crest = float.MaxValue;
        for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
                if (alpha[y * width + x] >= 128) crest = MathF.Min(crest, depth[y * width + x] + y * perRow);
        if (crest == float.MaxValue) return depth;
        var level = (byte[])depth.Clone();
        for (int y = 0; y < height; y++)
        {
            var row = (byte)Math.Clamp(MathF.Round(crest - y * perRow), 0f, 254f);
            for (int x = 0; x < width; x++)
                if (alpha[y * width + x] >= 8) level[y * width + x] = row;
        }
        return level;
    }

    public static bool IsSeasonalHouse(int house) => house is not (>= 28 and <= 29) and not (>= 40 and <= 48) and < 90;

    public static bool IsSnowIsland(int house) => house is >= 40 and <= 42;

    public static int RainwearArtFor(IEnumerable<string> suitNames)
    {
        var art = 0;
        foreach (var name in suitNames)
        {
            if (name.Length < 16 || !name.StartsWith("seasons-rain", StringComparison.OrdinalIgnoreCase)) continue;
            if (name[12] is < '1' or > '4' || name[13] != '-') continue;
            var gender = char.ToLowerInvariant(name[14]);
            var age = char.ToLowerInvariant(name[15]) switch { 'a' => 0, 'c' => 2, _ => -1 };
            if (age < 0) continue;
            if (gender is 'm' or 'u') art |= 1 << age;
            if (gender is 'f' or 'u') art |= 2 << age;
        }
        return art;
    }

    public FanSeasonsState State(SimulationWorld world)
    {
        var house = world[SimulationGlobal.CurrentHouse];
        var follows = house > 0 && IsSeasonalHouse(house);
        var weather = PublishedWeather(world, out var intensity);
        return new FanSeasonsState(follows ? Season(world) : FanSeason.Summer, weather, intensity,
            IsSnowIsland(house) ? 1f : _snow, Options.AutumnLeaves ? _leaf : 0f, follows);
    }

    public bool ControllerActive(SimulationWorld world)
    {
        int beat = world.Globals[HeartbeatGlobal];
        if (beat is <= 0 or > 1440) return false;
        var now = world[SimulationGlobal.Hour] * 60 + world[SimulationGlobal.Minute] + 1;
        return (now - beat + 1440) % 1440 <= HeartbeatMinutes;
    }

    public FanSeason Season(SimulationWorld world)
    {
        if (!Options.Seasons) return FanSeason.Summer;
        if (ControllerActive(world))
        {
            int season = world.Globals[SeasonGlobal];
            return season is >= 0 and < 4 ? (FanSeason)season : FanSeason.Summer;
        }
        var day = Math.Max(1, (int)world[SimulationGlobal.DaysRunning]);
        return (FanSeason)((day - 1) / Options.SeasonLength % 4);
    }

    public void Update(SimulationWorld world)
    {
        var weather = CurrentWeather(world, out var intensity);
        UpdateGround(world, weather == FanWeather.Snow ? intensity : 0f);
        Publish(world, weather, intensity);
    }

    private FanWeather CurrentWeather(SimulationWorld world, out float intensity)
    {
        intensity = 0f;
        if (!Options.Seasons || !Options.Weather || !ControllerActive(world)) return FanWeather.Clear;
        int kind = world.Globals[WeatherGlobal];
        if (kind is < 0 or > 3) return FanWeather.Clear;
        if (kind == 0) return FanWeather.Clear;
        intensity = Math.Clamp((int)world.Globals[WeatherIntensityGlobal], 0, 100) / 100f;
        return (FanWeather)kind;
    }

    private FanWeather PublishedWeather(SimulationWorld world, out float intensity)
    {
        int kind = world.Globals[WeatherGlobal];
        intensity = Math.Clamp((int)world.Globals[WeatherIntensityGlobal], 0, 100) / 100f;
        if (!Options.Seasons || !Options.Weather || kind is <= 0 or > 3 || intensity <= 0f)
        {
            intensity = 0f;
            return FanWeather.Clear;
        }
        return (FanWeather)kind;
    }

    private void UpdateGround(SimulationWorld world, float snowfall)
    {
        int house = world[SimulationGlobal.CurrentHouse];
        var seasonal = IsSeasonalHouse(house);
        var season = seasonal ? Season(world) : FanSeason.Summer;
        var now = world[SimulationGlobal.DaysRunning] * 1440 + world[SimulationGlobal.Hour] * 60 + world[SimulationGlobal.Minute];
        var delta = now - _lastMinute;
        if (_lastMinute < 0 || house != _stateHouse || delta < 0 || delta > 6 * 60)
        {
            _snow = seasonal ? Clamp01(world.Globals[SnowCoverGlobal] / 100f) : 0f;
            _leaf = seasonal ? Clamp01(world.Globals[LeafCoverGlobal] / 100f) : 0f;
            Winterwear = seasonal && world.Globals[WinterwearGlobal] == 1;
            if (!Options.Seasons)
            {
                _snow = _leaf = 0f;
                Winterwear = false;
            }
            world.Globals[LotLoadedGlobal] = 1;
            if (house != _stateHouse)
            {
                _outfitBefore.Clear();
                _doorOutfit.Clear();
            }
            _stateHouse = house;
            _lastMinute = now;
            return;
        }
        if (!seasonal)
        {
            _snow = _leaf = 0f;
            Winterwear = false;
            _lastMinute = now;
            return;
        }
        if (!Options.Seasons)
        {
            _snow = _leaf = 0f;
            Winterwear = false;
            world.Globals[SnowSeedGlobal] = 0;
            world.Globals[LeafSeedGlobal] = 0;
            _lastMinute = now;
            return;
        }
        int snowSeed = world.Globals[SnowSeedGlobal];
        int leafSeed = world.Globals[LeafSeedGlobal];
        if (snowSeed > 0)
        {
            _snow = Clamp01((snowSeed - 1) / 100f);
            Winterwear = _snow >= WinterwearOnCover;
            world.Globals[SnowSeedGlobal] = 0;
        }
        if (leafSeed > 0)
        {
            _leaf = Clamp01((leafSeed - 1) / 100f);
            world.Globals[LeafSeedGlobal] = 0;
        }
        if (delta <= 0) return;
        _lastMinute = now;
        float minutes = delta;
        if (season == FanSeason.Autumn)
            _leaf = Approach(_leaf, 1f, minutes / 300f);
        else if (season != FanSeason.Winter && _snow < 0.05f)
            _leaf = Approach(_leaf, 0f, minutes / 480f);
        if (snowfall > 0f)
            _snow = Approach(_snow, 1f, minutes / 180f * snowfall);
        else if (!Options.Weather && season == FanSeason.Winter)
            _snow = Approach(_snow, 1f, minutes / 360f);
        else if (season != FanSeason.Winter)
            _snow = Approach(_snow, 0f, minutes / (season == FanSeason.Summer ? 720f : 1440f));
        if (_snow >= WinterwearOnCover) Winterwear = true;
        else if (_snow <= WinterwearOffCover) Winterwear = false;
    }

    private void Publish(SimulationWorld world, FanWeather weather, float intensity)
    {
        int house = world[SimulationGlobal.CurrentHouse];
        world.Globals[SnowCoverGlobal] = IsSnowIsland(house) ? (short)100 : (short)(_snow * 100f + 0.5f);
        world.Globals[LeafCoverGlobal] = (short)(_leaf * 100f + 0.5f);
        world.Globals[WinterwearGlobal] = (short)(Winterwear ? 1 : 0);
        Rainwear = !Winterwear && IsSeasonalHouse(house) && weather is FanWeather.Rain or FanWeather.Storm && intensity > 0f;
        world.Globals[RainwearGlobal] = (short)(Rainwear ? 1 : 0);
        world.Globals[RainwearArtGlobal] = (short)_rainwearArt;
        world.Globals[SeasonLengthGlobal] = (short)Options.SeasonLength;
        world.Globals[OptionsGlobal] = (short)Options.Flags;
        if (ControllerActive(world)) return;
        world.Globals[SeasonGlobal] = (short)Season(world);
        world.Globals[WeatherGlobal] = (short)weather;
        world.Globals[WeatherIntensityGlobal] = (short)(intensity * 100f + 0.5f);
    }

    public void PersonRoomChanged(SimulationWorld world, XPerson person, short oldRoom, short newRoom)
    {
        if (!IsSeasonalHouse(world[SimulationGlobal.CurrentHouse])) return;
        if (person[PersonData.Gender] >= 2 || (person[PersonData.IsGhost] & 1) != 0 || person[PersonData.PersonType] > 1) return;
        if (InWater(person) || IsPoolRoom(world, oldRoom) || IsPoolRoom(world, newRoom)) return;
        var wasOut = IsOutsideRoom(world, oldRoom);
        var isOut = IsOutsideRoom(world, newRoom);
        if (wasOut == isOut) return;
        var outfit = person[PersonData.CurrentOutfit];
        var id = person.Id;
        _doorOutfit.Remove(id);
        if (isOut)
        {
            if (Winterwear && _vacation)
            {
                if (outfit is 0 or 2 or 4 or 5)
                {
                    _outfitBefore[id] = outfit;
                    _doorOutfit[id] = WinterOutfit;
                }
            }
            else if (Rainwear && outfit is 0 or 4 or 5 && _hasRaincoat(person))
            {
                _outfitBefore[id] = outfit;
                _doorOutfit[id] = FanRainwear.Outfit;
            }
            return;
        }
        if (outfit != WinterOutfit && outfit != FanRainwear.Outfit)
        {
            _outfitBefore.Remove(id);
            return;
        }
        _doorOutfit[id] = _outfitBefore.Remove(id, out var before) ? before : EverydayOutfit;
    }

    public bool HasRaincoat(XPerson person) => _hasRaincoat(person);

    public bool TakeDoorOutfit(XPerson person, out short outfit)
    {
        if (!_doorOutfit.Remove(person.Id, out outfit)) return false;
        return !InWater(person);
    }

    private static bool InWater(XPerson person) =>
        person[PersonData.IsSwimming] != 0 || person[PersonData.ObjectSocialObjectID] != 0;

    private static bool IsOutsideRoom(SimulationWorld world, short room)
    {
        if (room == OutsideRoom) return true;
        return world.LotRoomMaps.Values.Any(map => map.IsOutside(unchecked((ushort)room)));
    }

    private static bool IsPoolRoom(SimulationWorld world, short room)
    {
        if (room == OutsideRoom || !world.LotRoomMaps.TryGetValue(1, out var map)) return false;
        var key = unchecked((ushort)room);
        for (var y = 0; y < map.Height; y++)
        for (var x = 0; x < map.Width; x++)
        {
            if (map.RoomAt(x, y) != key) continue;
            return map.TryGetWaterGridByte(x, y, out var water) && water < 0x10;
        }
        return false;
    }

    private static float Clamp01(float value) => Math.Clamp(value, 0f, 1f);

    private static float Approach(float value, float target, float step) =>
        value < target ? Math.Min(value + step, target) : Math.Max(value - step, target);
}
