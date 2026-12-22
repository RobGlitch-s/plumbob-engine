using System.Globalization;
using SimsEngine.Formats;
using SimsEngine.Simulation;

namespace SimsSimulation;

public static class Neighborhoods
{
    public const int Maximum = 99;
    private static readonly AsyncLocal<int?> CurrentAsyncLocal = new();
    private static volatile int _fallbackCurrent = 1;

    public static int Current
    {
        get => CurrentAsyncLocal.Value ?? _fallbackCurrent;
        set
        {
            CurrentAsyncLocal.Value = value;
            _fallbackCurrent = value;
        }
    }

    public static string DirectoryName(int number) =>
        number is < 1 or > Maximum ? throw new ArgumentOutOfRangeException(nameof(number), "Neighborhood numbers run from 1 through 99")
            : number == 1 ? "UserData" : "UserData" + number.ToString(CultureInfo.InvariantCulture);

    internal static string UserData(string profile)
    {
        var canonical = Path.Combine(profile, DirectoryName(Current));
        var numberedBase = Path.Combine(profile, "UserData1");
        return Current == 1 && !Directory.Exists(canonical) && Directory.Exists(numberedBase) ? numberedBase : canonical;
    }

    internal static string? ImportedLayout(string userPath)
    {
        var path = Path.Combine(userPath, "Town.json");
        if (!File.Exists(path)) return null;
        try
        {
            using var town = System.Text.Json.JsonDocument.Parse(File.ReadAllBytes(path));
            if (town.RootElement.ValueKind == System.Text.Json.JsonValueKind.Object &&
                town.RootElement.TryGetProperty("layout", out var layout) &&
                layout.ValueKind == System.Text.Json.JsonValueKind.String &&
                layout.GetString() is "classic" or "unleashed")
                return layout.GetString();
        }
        catch (System.Text.Json.JsonException) { }
        return null;
    }

    internal const string UnleashedMap = "neighborhoodul.bmp";

    internal static string? CustomMap(string userPath)
    {
        var options = new EnumerationOptions { MatchCasing = MatchCasing.CaseInsensitive };
        if (!Directory.Exists(userPath)) return null;
        var map = Directory.EnumerateDirectories(userPath, "Map", options).FirstOrDefault();
        return (map is null ? null : Directory.EnumerateFiles(map, "NScreen.bmp", options).FirstOrDefault())
            ?? Directory.EnumerateFiles(userPath, UnleashedMap, options).FirstOrDefault();
    }

    internal static void LoadScriptVariables(SimulationWorld world, string? neighborhoodPath) =>
        LoadScriptVariables(world, loadedNeighborhood: null, neighborhoodPath);

    internal static void LoadScriptVariables(SimulationWorld world, IffFile? loadedNeighborhood, string? neighborhoodPath)
    {
        var file = loadedNeighborhood;
        if (file is null)
        {
            if (neighborhoodPath is null || !File.Exists(neighborhoodPath)) return;
            file = IffFile.Open(neighborhoodPath);
        }
        var chunk = file.Find(ResourceType.Parse("NGBH"), 1)
            ?? throw new InvalidDataException($"{neighborhoodPath ?? "Neighborhood.iff"} has no NGBH #1 resource.");
        world.LoadNeighborhoodData(NeighborhoodData.Read(file, chunk));
    }

    public static string StorageSlot(string slot, int number)
    {
        if (IsReservedSlot(slot)) throw new ArgumentException("Save slot names starting with \"neighborhood<number>-\" are reserved");
        DirectoryName(number);
        return number == 1 ? slot : $"neighborhood{number.ToString(CultureInfo.InvariantCulture)}-{slot}";
    }

    public static bool IsReservedSlot(string slot)

    {
        if (!slot.StartsWith("neighborhood", StringComparison.OrdinalIgnoreCase)) return false;
        var rest = slot["neighborhood".Length..];
        var digits = rest.TakeWhile(char.IsAsciiDigit).Count();
        return digits > 0 && rest.Length > digits && rest[digits] == '-';
    }

    internal static int[] Installed(string profile)
    {
        if (!Directory.Exists(profile)) return [];
        return Directory.GetDirectories(profile)
            .Select(path => Number(Path.GetFileName(path)))
            .Where(number => number.HasValue)
            .Select(number => number!.Value)
            .Distinct()
            .Order()
            .ToArray();
    }

    internal static HashSet<int> ReadDeleted(string profile)
    {
        var result = new HashSet<int>();
        if (string.IsNullOrWhiteSpace(profile))
            return result;

        var path = Path.Combine(profile, "Settings", "deleted-neighborhoods.json");
        if (!File.Exists(path))
            return result;

        try
        {
            using var doc = System.Text.Json.JsonDocument.Parse(File.ReadAllBytes(path));
            if (doc.RootElement.ValueKind != System.Text.Json.JsonValueKind.Array)
                return result;
            foreach (var item in doc.RootElement.EnumerateArray())
            {
                if (item.ValueKind == System.Text.Json.JsonValueKind.Number &&
                    item.TryGetInt32(out int num) &&
                    num is >= 1 and <= Maximum)
                {
                    result.Add(num);
                }
            }
        }
        catch
        {
        }

        return result;
    }

    internal static void WriteDeleted(string profile, IReadOnlyCollection<int> deleted)
    {
        if (string.IsNullOrWhiteSpace(profile))
            return;

        var settingsDir = Path.Combine(profile, "Settings");
        var path = Path.Combine(settingsDir, "deleted-neighborhoods.json");
        var normalized = deleted
            .Where(static n => n is >= 1 and <= Maximum)
            .Distinct()
            .Order()
            .ToArray();

        if (normalized.Length == 0)
        {
            if (File.Exists(path))
            {
                try { File.Delete(path); } catch { }
            }
            return;
        }

        Directory.CreateDirectory(settingsDir);
        string temp = Path.Combine(settingsDir, $".deleted-neighborhoods.{Guid.NewGuid():N}.tmp");
        try
        {
            File.WriteAllBytes(temp, System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(normalized));
            File.Move(temp, path, overwrite: true);
        }
        finally
        {
            if (File.Exists(temp))
            {
                try { File.Delete(temp); } catch { }
            }
        }
    }

    internal static int[] Visible(string profile, string? gameRoot)
    {
        static bool HasNeighborhoodIff(string root, int number)
        {
            if (File.Exists(Path.Combine(root, DirectoryName(number), "Neighborhood.iff")))
                return true;
            return number == 1 && File.Exists(Path.Combine(root, "UserData1", "Neighborhood.iff"));
        }

        var visible = new HashSet<int>();
        if (!string.IsNullOrWhiteSpace(profile) && Directory.Exists(profile))
        {
            foreach (int n in Installed(profile))
            {
                if (HasNeighborhoodIff(profile, n))
                    visible.Add(n);
            }
        }

        if (!string.IsNullOrWhiteSpace(gameRoot) && Directory.Exists(gameRoot))
        {
            var deleted = ReadDeleted(profile);
            visible.UnionWith(ProfileBootstrap.LegacyNeighborhoods(ProfileBootstrap.LegacyRoot(gameRoot)).Keys.Except(deleted));
            foreach (int n in Installed(gameRoot))
            {
                if (!deleted.Contains(n) && HasNeighborhoodIff(gameRoot, n))
                    visible.Add(n);
            }
        }

        return visible.Order().ToArray();
    }

    internal static int? Number(string? name)
    {
        if (name == null || !name.StartsWith("UserData", StringComparison.OrdinalIgnoreCase)) return null;
        var suffix = name["UserData".Length..];
        if (suffix.Length == 0) return 1;
        return suffix.All(char.IsAsciiDigit) && int.TryParse(suffix, NumberStyles.None, CultureInfo.InvariantCulture, out var number) &&
               number is >= 1 and <= Maximum ? number : null;
    }

    private sealed record ZoningSnapshot(string Path, DateTime Stamp, long Length, StateClassEntry[] Entries);
    private static readonly Dictionary<string, ZoningSnapshot> ZoningCache = new(StringComparer.Ordinal);

    internal static void ForgetZoning()
    {
        lock (ZoningCache) ZoningCache.Clear();
    }

    internal static IReadOnlyList<StateClassEntry> StateClasses(string userData)
    {
        var info = new FileInfo(Path.Combine(userData, "LotZoning.iff"));
        if (!info.Exists)
        {
            info = new FileInfo(Path.Combine(userData, "UserData", "LotZoning.iff"));
            if (!info.Exists) return [];
        }
        var path = info.FullName;
        var stamp = info.LastWriteTimeUtc;
        var length = info.Length;
        lock (ZoningCache)
        {
            if (ZoningCache.TryGetValue(userData, out var cached) && cached.Path == path && cached.Stamp == stamp && cached.Length == length)
                return cached.Entries;
        }
        var entries = ReadStateClasses(path);
        lock (ZoningCache) ZoningCache[userData] = new ZoningSnapshot(path, stamp, length, entries);
        return entries;
    }

    private static StateClassEntry[] ReadStateClasses(string path)
    {
        var file = IffFile.Open(path);
        var zoningChunk = file.Find(ResourceType.Str, 1)
            ?? throw new InvalidDataException($"{path} has no STR# 1 zoning table.");
        var zoning = StringTable.Read(file, zoningChunk).ForLanguage(1);
        var result = new List<StateClassEntry>();
        for (var index = 0; index < zoning.Count; index++)
        {
            var fields = zoning[index].Split(',', 2);
            if (fields.Length != 2 || !int.TryParse(fields[0].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var state)) continue;
            var zoningType = fields[1].Trim();
            if (zoningType.Equals("community", StringComparison.OrdinalIgnoreCase))
                result.Add(new StateClassEntry(state, 2));
            else if (zoningType.Equals("residential", StringComparison.OrdinalIgnoreCase))
                result.Add(new StateClassEntry(state, 1));
        }
        return result.ToArray();
    }

    internal static bool IsCommunityLot(string userData, short house)
    {
        foreach (var entry in StateClasses(userData))
            if (entry.State == house && entry.Class == 2) return true;
        return false;
    }

    private static readonly float[][] ZodiacPersonalityProfiles =
    [
        [8, 3, 3, 5, 6], [5, 4, 8, 5, 3], [7, 3, 3, 4, 8], [3, 6, 4, 6, 6],
        [10, 3, 4, 4, 4], [2, 5, 3, 9, 6], [8, 7, 6, 2, 2], [5, 3, 3, 6, 8],
        [3, 4, 7, 2, 9], [4, 5, 8, 7, 1], [4, 6, 7, 4, 4], [3, 7, 3, 5, 7]
    ];

    internal static int? ComputeExportZodiac(IReadOnlyList<short>? data)
    {
        if (data is not { Count: > 7 }) return null;
        var traitIndices = new[] { 6, 2, 5, 7, 3 };
        var traits = traitIndices.Select(index => data[index] * 0.01f).ToArray();
        var bestSign = 1;
        var bestDistance = float.PositiveInfinity;
        for (var sign = 0; sign < ZodiacPersonalityProfiles.Length; sign++)
        {
            var distance = 0f;
            for (var trait = 0; trait < traits.Length; trait++)
            {
                var delta = traits[trait] - ZodiacPersonalityProfiles[sign][trait];
                distance += delta * delta;
            }
            if (distance < bestDistance) { bestDistance = distance; bestSign = sign + 1; }
        }
        return bestSign;
    }
}
