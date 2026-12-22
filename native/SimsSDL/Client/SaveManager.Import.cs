using SimsEngine.Formats;
using SimsSimulation;

namespace SimsSDL.Client;

public static partial class SaveManager
{
    internal sealed record InstalledNeighborhood(int Number, string Name);

    private static readonly string[] TownFiles =
    [
        "Neighborhood.iff", "Town.json", "LotLocations.iff", "LotZoning.iff", "StreetNames.iff",
        "Downtown.iff", "Vacation.iff", "Options.iff", "Tutorial.FAM"
    ];

    private static readonly string[] TownFolders =
    [
        "Houses", "Characters", "BackupHouses", "PhotoAlbum", "PluginState", "Patch", "Import", "Export"
    ];

    private static bool IsMap(string name) =>
        name.Equals(Neighborhoods.UnleashedMap, StringComparison.OrdinalIgnoreCase) ||
        name.Equals("NScreen.bmp", StringComparison.OrdinalIgnoreCase) ||
        name.Equals("NScreen_unleashed.bmp", StringComparison.OrdinalIgnoreCase);

    internal static InstalledNeighborhood? TryImportNeighborhood(
        string gameRoot, string dataRoot, string profileId, string droppedPath)
    {
        string path = Path.TrimEndingDirectorySeparator(Path.GetFullPath(droppedPath));
        bool looseMap = File.Exists(path) && IsMap(Path.GetFileName(path));
        bool looseSave = File.Exists(path) && Path.GetFileName(path).Equals("Neighborhood.iff", StringComparison.OrdinalIgnoreCase);
        if (looseSave) path = Path.GetDirectoryName(path)!;
        using var source = DroppedContent.Open(path);
        if (source is null && !looseMap) return null;
        var entries = source?.Entries ?? [new DroppedContent.Entry("NScreen.bmp", () => File.OpenRead(path), new FileInfo(path).Length)];
        var paths = entries.Where(e => !e.Path.StartsWith("__MACOSX/", StringComparison.OrdinalIgnoreCase))
            .Select(e => e with { Path = StripCurrentDirectory(e.Path) }).ToArray();
        if (source != null && GameFolderModImport.Recognizes(source, path)) return null;
        var projects = paths.Where(e => Path.GetFileName(e.Path).ToLowerInvariant() is "neighbourhood.json" or "neighborhood.json").ToArray();
        if (projects.Length > 1) throw new InvalidDataException("Drop one neighborhood project at a time.");
        var project = projects.SingleOrDefault();
        var roots = paths.Where(e => Path.GetFileName(e.Path).Equals("Neighborhood.iff", StringComparison.OrdinalIgnoreCase))
            .Select(e => e.Path[..^"Neighborhood.iff".Length]).ToArray();
        bool mapOnly = roots.Length == 0;
        if (mapOnly && project is not null)
            roots = [project.Path[..(project.Path.LastIndexOf('/') + 1)]];
        else if (mapOnly)
        {
            roots = paths.Where(e => IsMap(Path.GetFileName(e.Path)))
                .Select(e => e.Path[..(e.Path.LastIndexOf('/') + 1)])
                .Select(p => p.EndsWith("Map/", StringComparison.OrdinalIgnoreCase) ? p[..^4] : p).ToArray();
        }
        if (roots.Length == 0)
        {
            if (looseSave || path.EndsWith(".nhood", StringComparison.OrdinalIgnoreCase) || paths.Any(e => e.Path.Equals("Town.json", StringComparison.OrdinalIgnoreCase) ||
                e.Path.EndsWith("/Town.json", StringComparison.OrdinalIgnoreCase) ||
                e.Path.EndsWith("LotLocations.iff", StringComparison.OrdinalIgnoreCase)) ||
                paths.Any(e => e.Path.StartsWith("Houses/House", StringComparison.OrdinalIgnoreCase)) &&
                paths.Any(e => e.Path.StartsWith("Characters/", StringComparison.OrdinalIgnoreCase)))
                throw new InvalidDataException("This folder needs Neighborhood.iff or a map named NScreen.bmp.");
            return null;
        }

        string root = roots.MinBy(p => p.Length)!;
        if (roots.Any(p => !p.StartsWith(root, StringComparison.OrdinalIgnoreCase)))
            throw new InvalidDataException("This download contains several neighborhoods. Drop each neighborhood folder separately.");
        if (paths.Any(e => e.IsLink || e.Path.Contains(':') || e.Path.Contains('\\') ||
            e.Path.Split('/').Any(part => part is "" or "." or ".." || part.EndsWith(' ') || part.EndsWith('.') || part.Any(char.IsControl))))
            throw new InvalidDataException("The neighborhood contains an unsafe file path or link.");

        string profile = ProfileDirectory(dataRoot, profileId);
        int number = AllocateNextNeighborhoodNumber(gameRoot, profile);
        string staging = Path.Combine(profile, $".installing-{Guid.NewGuid():N}");
        string destination = Path.Combine(profile, Neighborhoods.DirectoryName(number));
        Directory.CreateDirectory(staging);
        try
        {
            var files = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            long remaining = 512L * 1024 * 1024;
            byte[] buffer = new byte[81920];
            foreach (var entry in paths)
            {
                if (!entry.Path.StartsWith(root, StringComparison.OrdinalIgnoreCase)) continue;
                if (TownFilePath(entry.Path[root.Length..]) is not { } relative) continue;
                if (!files.Add(relative))
                    throw new InvalidDataException($"The neighborhood has two copies of {relative}.");
                long limit = relative switch
                {
                    "Town.json" or "Map/Lots.json" => 64 * 1024,
                    "Map/NScreen.bmp" => 8 * 1024 * 1024,
                    _ => 64 * 1024 * 1024
                };
                if (entry.Length < 0 || entry.Length > limit || entry.Length > remaining || files.Count > 16384)
                    throw new InvalidDataException("This neighborhood is too large to install.");
                remaining -= entry.Length;
                string output = Path.Combine(staging, relative);
                Directory.CreateDirectory(Path.GetDirectoryName(output)!);
                using var input = entry.Open();
                using var stream = new FileStream(output, FileMode.CreateNew, FileAccess.Write, FileShare.None);
                long left = entry.Length;
                int count;
                while ((count = input.Read(buffer)) > 0)
                {
                    if ((left -= count) < 0) throw new InvalidDataException($"Unexpected size for {relative}.");
                    stream.Write(buffer, 0, count);
                }
                if (left != 0) throw new InvalidDataException($"The file {relative} is incomplete.");
            }

            if (mapOnly && project is not null)
                NeighborhoodProject.Install(gameRoot, staging, project, paths, root);
            ValidateTownFiles(staging, mapOnly);
            string label = Directory.Exists(path) ? Path.GetFileName(path) : Path.GetFileNameWithoutExtension(path);
            if (looseMap) label = Path.GetFileName(Path.GetDirectoryName(path))!;
            string candidate = root.Split('/', StringSplitOptions.RemoveEmptyEntries).Reverse().Append(label)
                .FirstOrDefault(n => Neighborhoods.Number(n) is null && !n.Equals("Map", StringComparison.OrdinalIgnoreCase)) ?? "";
            string name = ReadTownName(staging) ?? SanitizeDisplayName(candidate, DefaultNeighborhoodName(number));
            var names = Neighborhoods.Visible(profile, gameRoot).Select(n =>
                ReadTownName(ResolveExistingUserDataDirectory(profile, n) ?? ResolveGameNeighborhood(gameRoot, n)!) ??
                DefaultNeighborhoodName(n)).ToArray();
            if (names.Contains(name, StringComparer.OrdinalIgnoreCase)) name = NextCopyDisplayName(names, name);
            string layout = Neighborhoods.ImportedLayout(staging) ?? "unleashed";
            string locations = Path.Combine(staging, "LotLocations.iff");
            if (project is null && Neighborhoods.CustomMap(staging) != null && File.Exists(locations) &&
                IffFile.Open(locations).Find(ResourceType.Str, 4) == null)
                layout = "classic";
            WriteTownName(staging, name, layout);
            if (!mapOnly || project is null) ProfileBootstrap.CompleteImportedNeighborhood(gameRoot, staging, mapOnly);
            ValidateTownLayout(gameRoot, staging);
            Directory.Move(staging, destination);
            try { UnmarkDeletedNeighborhood(profile, number); }
            catch
            {
                Directory.Move(destination, staging);
                throw;
            }
            NeighborhoodExport.InvalidateCache();
            return new(number, name);
        }
        finally
        {
            ProfileBootstrap.DeleteProfileDirectory(staging);
        }
    }

    private static string StripCurrentDirectory(string path)
    {
        while (path.StartsWith("./", StringComparison.Ordinal)) path = path[2..];
        return path;
    }

    private static string? TownFilePath(string relative)
    {
        var parts = relative.Split('/');
        string file = parts[^1];
        if (file.StartsWith('.')) return null;
        if (relative.Equals("Map/Lots.json", StringComparison.OrdinalIgnoreCase)) return "Map/Lots.json";
        if (IsMap(file) && (parts.Length == 1 || parts.Length == 2 && parts[0].Equals("Map", StringComparison.OrdinalIgnoreCase)))
            return "Map/NScreen.bmp";
        if (parts.Length == 1)
            return TownFiles.FirstOrDefault(n => n.Equals(file, StringComparison.OrdinalIgnoreCase));
        if (parts.Length != 2) return null;
        string? folder = TownFolders.FirstOrDefault(n => n.Equals(parts[0], StringComparison.OrdinalIgnoreCase));
        string ext = Path.GetExtension(file).ToLowerInvariant();
        switch (folder)
        {
            case "Houses" or "BackupHouses":
                string suffix = file.EndsWith(".iff.runtime.json", StringComparison.OrdinalIgnoreCase) ? ".iff.runtime.json" : ".iff";
                if (file.StartsWith("House", StringComparison.OrdinalIgnoreCase) && file.EndsWith(suffix, StringComparison.OrdinalIgnoreCase)
                    && int.TryParse(file.AsSpan(5, file.Length - suffix.Length - 5), NumberStyles.None, CultureInfo.InvariantCulture, out int house)
                    && house is >= 0 and <= 99)
                    return $"{folder}/House{house:D2}{suffix}";
                return new[] { "NeighborhoodDesc.iff", "Desc.iff", "DTDesc.iff", "STDesc.iff", "MTDesc.iff", "VIDesc.iff" }
                    .FirstOrDefault(n => n.Equals(file, StringComparison.OrdinalIgnoreCase)) is { } desc ? $"{folder}/{desc}" : null;
            case "Characters" when ext == ".iff":
                if (file.StartsWith("User", StringComparison.OrdinalIgnoreCase) &&
                    int.TryParse(file.AsSpan(4, file.Length - 8), NumberStyles.None, CultureInfo.InvariantCulture, out int id))
                    return $"Characters/User{id:D5}.iff";
                return $"Characters/{Path.GetFileNameWithoutExtension(file)}.iff";
            case "PluginState" when ext == ".json":
            case "PhotoAlbum" when ext is ".jpg" or ".jpeg" or ".bmp" or ".png" or ".txt" or ".json" or ".iff":
            case "Patch" or "Import" or "Export" when ext is ".fam" or ".iff":
                return $"{folder}/{file}";
            default:
                return null;
        }
    }

    private static void ValidateTownFiles(string staging, bool mapOnly)
    {
        if (Neighborhoods.CustomMap(staging) is { } map)
        {
            var bmp = new SimsBitmap(File.ReadAllBytes(map));
            if (bmp.Width != 800 || bmp.Height != 600)
                throw new InvalidDataException("The neighborhood map must be an 800 × 600 bitmap.");
        }
        if (mapOnly) return;
        var town = IffFile.Open(Path.Combine(staging, "Neighborhood.iff"));
        var data = town.Find(ResourceType.Parse("NGBH"), 1)
            ?? throw new InvalidDataException("Neighborhood.iff is missing its neighborhood data.");
        NeighborhoodData.Read(town, data);
        if (town.OfType(ResourceType.Parse("NBRS")).FirstOrDefault() is { } neighbors)
            Neighbors.ReadRecoveringSupportedPrefix(town, neighbors);
        var houses = Path.Combine(staging, "Houses");
        if (!Directory.Exists(houses) || !Directory.EnumerateFiles(houses, "House*.iff").Any())
            throw new InvalidDataException("Drop the complete neighborhood folder, including its Houses folder.");
        bool hasFamilies = town.OfType(ResourceType.Parse("FAMI")).Where(c => c.Id != 0)
            .Select(c => Family.Read(town, c)).ToArray().Any(f => f.Members.Count > 0);
        string characters = Path.Combine(staging, "Characters");
        if (hasFamilies && (!Directory.Exists(characters) || !Directory.EnumerateFiles(characters, "*.iff").Any()))
            throw new InvalidDataException("This neighborhood has families. Include its Characters folder and try again.");
        if (Directory.Exists(characters))
            foreach (string file in Directory.EnumerateFiles(characters, "*.iff"))
                if (!IffFile.Open(file).OfType(ResourceType.Objd).Any())
                    throw new InvalidDataException($"Could not read the Sim in {Path.GetFileName(file)}.");
    }

    private static void ValidateTownLayout(string game, string staging)
    {
        SimsSimulation.NeighborhoodExport.ReadZoningDictionary(staging, game);
        ushort main = Directory.Exists(Path.Combine(game, "ExpansionPack5")) &&
            Neighborhoods.ImportedLayout(staging) != "classic" ? (ushort)4 : (ushort)1;
        string streets = Path.Combine(staging, "StreetNames.iff");
        if (File.Exists(streets))
        {
            var names = IffFile.Open(streets);
            foreach (var chunk in names.OfType(ResourceType.Str).Where(c => c.Id is 2000 or 2001))
                StringTable.Read(names, chunk);
        }
        var lots = SimsSimulation.NeighborhoodExport.ReadLotLocations(staging, game, main).ToArray();
        if (lots.Length == 0 || lots.Select(l => l.House).Distinct().Count() != lots.Length)
            throw new InvalidDataException("Check the lot numbers in LotLocations.iff.");
        string footprints = Path.Combine(staging, "Map", "Lots.json");
        if (File.Exists(footprints))
        {
            var shapes = JsonSerializer.Deserialize<Dictionary<int, int[]>>(File.ReadAllBytes(footprints));
            if (shapes == null || shapes.Count != lots.Length || Neighborhoods.CustomMap(staging) == null ||
                lots.Any(l => shapes.GetValueOrDefault(l.House) is not [> 0 and <= 512, > 0 and <= 512]))
                throw new InvalidDataException("The lot outlines do not match the neighborhood map.");
        }
        foreach (var lot in lots)
            if (!File.Exists(Path.Combine(staging, "Houses", $"House{lot.House:D2}.iff")))
                throw new InvalidDataException($"The neighborhood is missing House{lot.House:D2}.iff.");
        foreach (var file in Directory.EnumerateFiles(Path.Combine(staging, "Houses"), "House*.iff"))
        {
            var house = IffFile.Open(file);
            if (house.Find(ResourceType.Parse("THMB"), 512) is not { Data.Length: >= 20 } ||
                !house.OfType(ResourceType.Parse("HOUS")).Any() ||
                house.Find(ResourceType.Bmp, 512) == null && house.Find(ResourceType.Parse("BMP "), 512) == null ||
                house.Find(ResourceType.Bmp, 513) == null && house.Find(ResourceType.Parse("BMP "), 513) == null)
                throw new InvalidDataException($"Could not read the lot in {Path.GetFileName(file)}.");
            if (house.Find(ResourceType.Parse("SIMI"), 1) is { } state) SimulationState.Read(house, state);
        }
    }
}
