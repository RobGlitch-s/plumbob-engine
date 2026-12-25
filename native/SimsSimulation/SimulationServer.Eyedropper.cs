using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using SimsEngine.Content;
using SimsEngine.Formats;
using SimsEngine.Simulation;
using SimsEngine.World;

namespace SimsSimulation;

internal sealed class CatalogOrigins
{
    private readonly string _root;
    private readonly HashSet<string> _installed = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, bool> _archives = new(StringComparer.Ordinal);

    internal CatalogOrigins(string game, string installRoot)
    {
        _root = Path.GetFullPath(game);
        try
        {
            var support = ObjectRegistry.Resolve(installRoot, "Support");
            if (support == null) return;
            var manifest = Directory.EnumerateFiles(support).FirstOrDefault(path =>
                Path.GetFileName(path).Equals("mnfst.txt", StringComparison.OrdinalIgnoreCase));
            if (manifest == null) return;
            foreach (string line in File.ReadLines(manifest))
            {
                string path = line.Trim().Trim('"').Replace('\\', '/');
                if (Path.GetExtension(path).ToLowerInvariant() is ".far" or ".flr" or ".wll" or ".iff")
                    _installed.Add(path);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }

    internal bool IsMaxisDownload(string source)
    {
        string path = source.Replace('\\', '/');
        int archive = path.IndexOf(".far:", StringComparison.OrdinalIgnoreCase);
        if (archive < 0) archive = path.IndexOf(".far#", StringComparison.OrdinalIgnoreCase);
        if (archive >= 0) path = path[..(archive + 4)];
        string relative = Path.IsPathRooted(path) ? Path.GetRelativePath(_root, path).Replace('\\', '/') : path;
        if (_installed.Contains(relative)) return true;
        if (archive < 0) return false;
        if (_archives.TryGetValue(path, out bool known)) return known;
        try
        {
            return _archives[path] = FarArchive.Open(Path.GetFullPath(path, _root)).Entries.Any(e =>
                e.Name.EndsWith(".ndx", StringComparison.OrdinalIgnoreCase) || e.Name.EndsWith(".stx", StringComparison.OrdinalIgnoreCase));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ResourceFormatException)
        {
            return _archives[path] = false;
        }
    }

    internal string ObjectPack(ObjectEntry entry)
    {
        string pack = CatalogSample.PackName(entry.Scan);
        return pack == CatalogSample.CustomContent && IsMaxisDownload(entry.Source) ? CatalogSample.MaxisDownloads : pack;
    }

    internal string MaterialPack(string? source)
    {
        if (source == null) return "Base Game";
        string pack = CatalogSample.MaterialPack(source);
        return pack == CatalogSample.CustomContent && IsMaxisDownload(source) ? CatalogSample.MaxisDownloads : pack;
    }
}

internal sealed record CatalogSample(string Name, int Price, uint? Guid = null, int Category = 0, int Direction = 1,
    ushort? Pattern = null, string? Kind = null, string? Pack = null, short[]? Ratings = null, string? FileName = null,
    string Description = "", string[]? RatingLines = null)
{
    internal const string CustomContent = "Custom Content";
    internal const string MaxisDownloads = "Maxis Downloads";
    internal static string? CustomFileName(string pack, string source)
    {
        if (pack is not (CustomContent or MaxisDownloads)) return null;
        return source[(source.LastIndexOfAny(['/', '\\', ':', '#']) + 1)..];
    }

    internal static IReadOnlyList<string> Needs { get; } =
        ["Hunger", "Comfort", "Hygiene", "Bladder", "Energy", "Fun", "Room", "Social"];

    internal static IReadOnlyList<ObjectScan> SearchPacks { get; } =
        [ObjectScan.Objects, ObjectScan.LivinLarge, ObjectScan.HouseParty, ObjectScan.HotDate, ObjectScan.Vacation,
         ObjectScan.Unleashed, ObjectScan.Superstar, ObjectScan.Spellbound, ObjectScan.Deluxe, ObjectScan.ExpansionShared];

    internal static string PackName(ObjectScan scan) => scan switch
    {
        ObjectScan.Objects => "Base Game",
        ObjectScan.LivinLarge => "Livin' Large",
        ObjectScan.HouseParty => "House Party",
        ObjectScan.HotDate => "Hot Date",
        ObjectScan.Vacation => "Vacation",
        ObjectScan.Unleashed => "Unleashed",
        ObjectScan.Superstar => "Superstar",
        ObjectScan.Spellbound => "Makin' Magic",
        ObjectScan.Deluxe => "Deluxe",
        ObjectScan.Downloads or ObjectScan.UserObjects or ObjectScan.FanExpansion => CustomContent,
        _ => "Shared",
    };

    internal static string MaterialPack(string source)
    {
        int archive = source.IndexOf(".far:", StringComparison.OrdinalIgnoreCase);
        if (archive < 0) return CustomContent;
        string file = source[..archive].Replace('\\', '/');
        return PackName(Path.GetFileName(file).ToLowerInvariant() switch
        {
            "expansionpack" or "expansionpack1" => ObjectScan.LivinLarge,
            "expansionpack2" => ObjectScan.HouseParty,
            "expansionpack3" => ObjectScan.HotDate,
            "expansionpack4" => ObjectScan.Vacation,
            "expansionpack5" => ObjectScan.Unleashed,
            "expansionpack6" => ObjectScan.Superstar,
            "expansionpack7" => ObjectScan.Spellbound,
            "deluxe" or "expansionpackgold" => ObjectScan.Deluxe,
            "expansionshared" => ObjectScan.ExpansionShared,
            _ => ObjectScan.Downloads,
        });
    }
}

internal sealed record CatalogMaterial(int Id, string File, string Name, int Price)
{
    [JsonIgnore] public string? Source { get; init; }
    [JsonIgnore] public Func<string, object?>? Thumbnail { get; init; }
    [JsonIgnore] public Func<string, object?>? Preview { get; init; }
    [JsonIgnore] public string Description { get; init; } = "";
}

internal readonly record struct CatalogFocus(uint? Guid, int? Pattern)
{
    internal static CatalogFocus Read(JsonElement request) => new(
        request.TryGetProperty("focusGuid", out var guid) && guid.ValueKind == JsonValueKind.Number && guid.TryGetUInt32(out var g) ? g : null,
        request.TryGetProperty("focusPattern", out var pattern) && pattern.ValueKind == JsonValueKind.Number && pattern.TryGetUInt16(out var p) ? p : null);

    internal int Offset<T>(T[] items, int offset, int count, Func<T, uint?> guid, Func<T, int>? pattern = null)
    {
        if (Guid is null && Pattern is null) return offset;
        var target = this;
        var index = Array.FindIndex(items, item => guid(item) == target.Guid &&
            (target.Guid.HasValue || pattern?.Invoke(item) == target.Pattern));
        return index < 0 ? offset : index / count * count;
    }
}

internal sealed partial class SimulationServer
{
    private CatalogMaterial[]? sampleFloors;
    private CatalogMaterial[]? sampleWalls;
    private CatalogOrigins? _catalogOrigins;
    private CatalogOrigins Origins => _catalogOrigins ??= new(game, ResolveInstallRoot());

    private short[]? SearchRatings(ObjectEntry entry, GlobalLibrary library)
    {
        static bool AdvertisesSocial(Interaction action)
        {
            if ((action.Flags & 0x80) != 0 || action.Motives.Count <= (int)Motive.Social) return false;
            var social = action.Motives[(int)Motive.Social];
            return social.Minimum + social.Delta > 0;
        }

        var ratings = new short[CatalogSample.Needs.Count];
        for (int i = 0; i < ratings.Length - 1; i++)
            ratings[i] = ObjectCatalog.CatalogRating(entry, i);
        try
        {
            var table = entry.FindInteractionTable(library.ScopeOf(entry), language,
                entry.HasNoMasterInteractionTable ? registry?.FindAlternativeType(entry) : null);
            if (table?.Interactions.Any(AdvertisesSocial) == true) ratings[^1] = 1;
        }
        catch (Exception error) when (error is NotSupportedException or ResourceFormatException or InvalidDataException) { }
        return ratings.Any(value => value > 0) ? ratings : null;
    }

    private List<CatalogSample> CatalogSearchIndex()
    {
        var items = new List<CatalogSample>();
        if (registry is null) return items;
        var lotType = CurrentCatalogLotType();
        var library = WorldBootstrap.GetOrLoadGlobalLibrary(game);
        var ratingStrings = ObjectCatalog.LoadCatalogRatingStrings(game, language);
        foreach (var entry in registry.ByGuid.Values)
        {
            if (!ObjectCatalog.TryGetEntry(entry, language, lotType, out var item) || item is null) continue;
            string pack = Origins.ObjectPack(entry);
            items.Add(new(item.Name, item.Price, item.Guid, BitOperations.TrailingZeroCount((uint)item.Categories),
                Pack: pack, Ratings: SearchRatings(entry, library), FileName: CatalogSample.CustomFileName(pack, entry.Source),
                Description: item.Description, RatingLines: ObjectCatalog.CatalogRatings(entry, ratingStrings, language,
                    library.ScopeOf(entry), registry.FindAlternativeType(entry))));
        }
        foreach (var floor in sampleFloors ??= FloorCatalogPage.All(game, language))
        {
            string pack = Origins.MaterialPack(floor.Source);
            items.Add(new(floor.Name, floor.Price, Pattern: (ushort)floor.Id, Kind: floor.Id >= 65534 ? "water" : "floor",
                Pack: pack, FileName: CatalogSample.CustomFileName(pack, floor.File), Description: floor.Description));
        }
        foreach (var wall in sampleWalls ??= WallCatalogPage.All(game, language))
        {
            string pack = Origins.MaterialPack(wall.Source);
            items.Add(new(wall.Name, wall.Price, Pattern: (ushort)wall.Id, Kind: "wall",
                Pack: pack, FileName: CatalogSample.CustomFileName(pack, wall.File), Description: wall.Description));
        }
        foreach (var id in SpecialBuildCatalogPage.WallStyleIds)
            if (SpecialBuildCatalogPage.WallStyleInfo(game, language, id) is { } style)
                items.Add(new(style.Name, style.Price, Pattern: (ushort)id, Kind: "wallStyle", Pack: "Base Game", Description: style.Description));
        return items;
    }

    private object?[] SearchThumbnails(JsonElement keys, bool sharp)
    {
        if (keys.ValueKind != JsonValueKind.Array || keys.GetArrayLength() is < 1 or > 64)
            throw new ArgumentException("Invalid catalog thumbnail count");
        var lotType = CurrentCatalogLotType();
        object? Images(JsonElement key)
        {
            if (key.TryGetProperty("guid", out var guid) && guid.ValueKind == JsonValueKind.Number)
            {
                if (registry?.Find(guid.GetUInt32()) is not { } entry ||
                    !ObjectCatalog.TryGetEntry(entry, language, lotType, out _)) return null;
                var preview = ObjectCatalog.SafeCatalogImage(() => ObjectCatalog.CatalogPreview(entry, SceneDirectory));
                var icon = sharp && preview != null ? preview : ObjectCatalog.SafeCatalogImage(() => ObjectCatalog.CatalogIcon(entry, SceneDirectory));
                return new { icon, preview };
            }
            var id = key.GetProperty("pattern").GetUInt16();
            switch (key.GetProperty("kind").GetString())
            {
                case "floor":
                case "wall":
                    var material = (key.GetProperty("kind").GetString() == "floor" ? sampleFloors : sampleWalls)?.FirstOrDefault(m => m.Id == id);
                    return new
                    {
                        icon = ObjectCatalog.SafeCatalogImage(() => material?.Thumbnail?.Invoke(SceneDirectory)),
                        preview = ObjectCatalog.SafeCatalogImage(() => material?.Preview?.Invoke(SceneDirectory)),
                    };
                case "wallStyle" when SpecialBuildCatalogPage.WallStyleIds.Contains(id):
                    return SpecialBuildCatalogPage.WallStyleImages(game, id, SceneDirectory);
                default:
                    return null;
            }
        }
        return keys.EnumerateArray().Select(Images).ToArray();
    }

    private object? SampleCatalog(JsonElement request)
    {
        if (world is null || lot is null || registry is null) return null;
        if (request.TryGetProperty("objectID", out var objectId))
        {
            if (!objectId.TryGetInt16(out var id) || world.ObjectById(id) is not { } item || item is XPerson)
                return null;
            var lead = item.MultiTileMasterId == 0 ? item : world.ObjectById(item.MultiTileMasterId) ?? item;
            var guid = ResolveCatalogSpawnGuid(lead);
            if (registry.Find(guid) is not { } entry ||
                !ObjectCatalog.TryGetEntry(entry, language, CurrentCatalogLotType(), out var product) || product is null)
                return null;
            var category = BitOperations.TrailingZeroCount((uint)product.Categories);
            var direction = 1 << (lead[ObjectData.Direction] & 6);
            return new { guid, category, direction, product.Name, product.Price };
        }

        if (request.TryGetProperty("wallStyle", out var wallStyle))
        {
            var id = wallStyle.GetUInt16();
            var style = SpecialBuildCatalogPage.WallStyleInfo(game, language, id);
            return style is { } value ? new { pattern = id, kind = "wallStyle", value.Name, value.Price } : null;
        }

        bool floor = request.TryGetProperty("floor", out var floorId);
        ushort pattern = floor ? floorId.GetUInt16()
            : request.TryGetProperty("wall", out var wallId) ? wallId.GetUInt16()
            : LotFoundation.Read(lot).SidePattern(TileCoordinate(request, "x"), TileCoordinate(request, "y"), request.GetProperty("side").GetInt32());

        if (pattern == 0) return null;
        var catalog = floor
            ? sampleFloors ??= FloorCatalogPage.All(game, language)
            : sampleWalls ??= WallCatalogPage.All(game, language);
        var map = pattern is >= 256 and < 65534
            ? SceneExporter.ReadLotMaterialMap(lot, ResourceType.Parse(floor ? "FLRm" : "WALm"))
            : null;
        var material = map is not null && map.TryGetValue(pattern, out var file)
            ? catalog.FirstOrDefault(m => m.File.Equals(Path.GetFileName(file.Replace('\\', '/')), StringComparison.OrdinalIgnoreCase))
            : catalog.FirstOrDefault(m => m.Id == pattern);
        if (material is null) return null;
        return new { pattern = material.Id, kind = !floor ? "wall" : pattern >= 65534 ? "water" : "floor", material.Name, material.Price };
    }
}
