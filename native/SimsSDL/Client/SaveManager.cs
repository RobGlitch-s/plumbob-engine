using System.Buffers.Binary;
using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using SimsEngine.Formats;
using SimsEngine.Simulation;

namespace SimsSDL.Client;

public static partial class SaveManager
{
    public const int MaxAutomaticBackups = 5;
    public const int MaxDisplayNameLength = 36;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };

    private sealed record SafetySnapshotMeta(
        [property: JsonPropertyName("schemaVersion")] int SchemaVersion,
        [property: JsonPropertyName("snapshotId")] string SnapshotId,
        [property: JsonPropertyName("neighborhood")] int Neighborhood,
        [property: JsonPropertyName("name")] string Name,
        [property: JsonPropertyName("reason")] string Reason,
        [property: JsonPropertyName("createdAtUtc")] DateTime CreatedAtUtc);

    public sealed record NeighborhoodSummary(
        int Number,
        string Name,
        bool IsActive,
        bool HasSavedLots,
        int FamilyCount,
        int HousedFamilyCount,
        int SimCount,
        IReadOnlyList<string> FamilyNames,
        DateTime LastModifiedUtc,
        string UserDataDirectory);

    public static string ProfilesRoot(string dataRoot) =>
        Path.Combine(dataRoot, "runtime", "profiles");

    public static string ProfileDirectory(string dataRoot, string profileId)
    {
        SimsSimulation.ProfileBootstrap.ValidateProfileId(profileId);
        return Path.Combine(ProfilesRoot(dataRoot), profileId);
    }

    public static string BackupsRoot(string dataRoot, string profileId)
    {
        SimsSimulation.ProfileBootstrap.ValidateProfileId(profileId);
        return Path.Combine(dataRoot, "runtime", "save-backups", profileId);
    }

    public static int ResolveStoredNeighborhood(
        string dataRoot,
        string profileId,
        int fallbackNeighborhood = 1,
        string? gameRoot = null)
    {
        try
        {
            var profileDir = ProfileDirectory(dataRoot, profileId);
            var visible = !string.IsNullOrWhiteSpace(gameRoot)
                ? SimsSimulation.Neighborhoods.Visible(profileDir, gameRoot)
                : SimsSimulation.Neighborhoods.Installed(profileDir);
            var path = Path.Combine(profileDir, "Settings", "current-neighborhood.txt");
            if (File.Exists(path))
            {
                var text = File.ReadAllText(path, Encoding.UTF8).Trim();
                if (int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int number)
                    && number is >= 1 and <= SimsSimulation.Neighborhoods.Maximum)
                {
                    var userDataDir = Path.Combine(profileDir, SimsSimulation.Neighborhoods.DirectoryName(number));
                    if (visible.Contains(number) || Directory.Exists(userDataDir) || visible.Length == 0)
                        return number;
                }
            }

            if (visible.Length > 0 && !visible.Contains(fallbackNeighborhood))
                return visible[0];
        }
        catch
        {
        }

        return fallbackNeighborhood;
    }

    public static void StoreActiveNeighborhood(string dataRoot, string profileId, int neighborhood)
    {
        if (neighborhood is < 1 or > SimsSimulation.Neighborhoods.Maximum)
            return;
        try
        {
            var profileDir = ProfileDirectory(dataRoot, profileId);
            WriteStoredNeighborhood(profileDir, neighborhood);
        }
        catch
        {
        }
    }

    public static IReadOnlyList<NeighborhoodSummary> DiscoverNeighborhoods(
        string gameRoot,
        string dataRoot,
        string profileId,
        int activeNeighborhood,
        byte language = 1)
    {
        var profileDir = ProfileDirectory(dataRoot, profileId);
        int seedNumber = Math.Clamp(activeNeighborhood, 1, SimsSimulation.Neighborhoods.Maximum);
        var deleted = SimsSimulation.Neighborhoods.ReadDeleted(profileDir);
        string seedFolder = SimsSimulation.Neighborhoods.DirectoryName(seedNumber);
        if (!Directory.Exists(Path.Combine(profileDir, seedFolder)) &&
            !(seedNumber == 1 && Directory.Exists(Path.Combine(profileDir, "UserData1"))) &&
            !deleted.Contains(seedNumber) &&
            !string.IsNullOrWhiteSpace(gameRoot) &&
            Directory.Exists(Path.Combine(SimsSimulation.OriginalSaves.Root(gameRoot), seedFolder)))
        {
            SimsSimulation.ProfileBootstrap.EnsureNeighborhoodImported(gameRoot, profileDir, seedNumber);
        }

        var visible = SimsSimulation.Neighborhoods.Visible(profileDir, gameRoot);
        if (visible.Length == 0)
        {
            UnmarkDeletedNeighborhood(profileDir, seedNumber);
            SimsSimulation.ProfileBootstrap.EnsureNeighborhoodImported(gameRoot, profileDir, seedNumber);
            visible = SimsSimulation.Neighborhoods.Visible(profileDir, gameRoot);
        }

        var list = new List<NeighborhoodSummary>(visible.Length);
        foreach (int number in visible)
        {
            string? profileUserDir = ResolveExistingUserDataDirectory(profileDir, number);
            bool isImported = profileUserDir is not null;
            string? userDir = profileUserDir ?? ResolveGameNeighborhood(gameRoot, number);
            if (userDir is null)
                continue;

            string defaultName = DefaultNeighborhoodName(number);
            string name = ReadTownName(userDir) ?? defaultName;
            var (familyCount, housedCount, simCount, hasSavedLots, familyNames, lastWriteUtc) = InspectNeighborhoodStats(userDir, language);
            list.Add(new NeighborhoodSummary(
                Number: number,
                Name: name,
                IsActive: number == activeNeighborhood,
                HasSavedLots: isImported && hasSavedLots,
                FamilyCount: familyCount,
                HousedFamilyCount: housedCount,
                SimCount: simCount,
                FamilyNames: familyNames,
                LastModifiedUtc: isImported ? lastWriteUtc : DateTime.MinValue,
                UserDataDirectory: userDir));
        }

        list.Sort(static (a, b) => a.Number.CompareTo(b.Number));
        return list;
    }

    public static NeighborhoodSummary CreateNeighborhood(
        string gameRoot,
        string dataRoot,
        string profileId,
        int activeNeighborhood,
        bool includeStartingFamilies,
        string? requestedName = null,
        byte language = 1)
    {
        var profileDir = ProfileDirectory(dataRoot, profileId);
        Directory.CreateDirectory(profileDir);
        int targetNumber = AllocateNextNeighborhoodNumber(gameRoot, profileDir);
        UnmarkDeletedNeighborhood(profileDir, targetNumber);

        SimsSimulation.ProfileBootstrap.ResetNeighborhoodToFactory(
            gameRoot,
            profileDir,
            targetNumber,
            includeStartingFamilies: includeStartingFamilies);

        var userDir = Path.Combine(profileDir, SimsSimulation.Neighborhoods.DirectoryName(targetNumber));
        if (!string.IsNullOrWhiteSpace(requestedName))
        {
            WriteTownName(userDir, SanitizeDisplayName(requestedName, DefaultNeighborhoodName(targetNumber)));
        }

        TouchNeighborhoodFilesUtcNow(userDir);
        NeighborhoodExport.InvalidateCache();

        return DiscoverNeighborhoods(gameRoot, dataRoot, profileId, activeNeighborhood, language)
            .First(n => n.Number == targetNumber);
    }

    public static NeighborhoodSummary DuplicateNeighborhood(
        string gameRoot,
        string dataRoot,
        string profileId,
        int sourceNeighborhood,
        int activeNeighborhood,
        byte language = 1)
    {
        if (sourceNeighborhood is < 1 or > SimsSimulation.Neighborhoods.Maximum)
            throw new ArgumentOutOfRangeException(nameof(sourceNeighborhood));

        var profileDir = ProfileDirectory(dataRoot, profileId);
        string? sourceDir = ResolveExistingUserDataDirectory(profileDir, sourceNeighborhood);
        if (sourceDir is null && !string.IsNullOrWhiteSpace(gameRoot) && ResolveGameNeighborhood(gameRoot, sourceNeighborhood) is not null)
        {
            SimsSimulation.ProfileBootstrap.EnsureNeighborhoodImported(gameRoot, profileDir, sourceNeighborhood);
            sourceDir = ResolveExistingUserDataDirectory(profileDir, sourceNeighborhood);
        }

        if (sourceDir is null)
            throw new DirectoryNotFoundException($"Neighborhood {sourceNeighborhood} does not exist.");

        var existing = DiscoverNeighborhoods(gameRoot, dataRoot, profileId, activeNeighborhood, language);
        string sourceName = existing.FirstOrDefault(n => n.Number == sourceNeighborhood)?.Name
                            ?? DefaultNeighborhoodName(sourceNeighborhood);
        string copyName = NextCopyDisplayName(existing.Select(static n => n.Name), sourceName);

        int targetNumber = AllocateNextNeighborhoodNumber(gameRoot, profileDir);
        UnmarkDeletedNeighborhood(profileDir, targetNumber);
        string targetFolder = SimsSimulation.Neighborhoods.DirectoryName(targetNumber);
        string targetDir = Path.Combine(profileDir, targetFolder);
        string staging = Path.Combine(profileDir, targetFolder + ".creating-" + Guid.NewGuid().ToString("N"));

        try
        {
            SimsSimulation.ProfileBootstrap.CloneDirectoryContents(sourceDir, staging);
            WriteTownName(staging, copyName);
            Directory.Move(staging, targetDir);
        }
        finally
        {
            SimsSimulation.ProfileBootstrap.DeleteProfileDirectory(staging);
        }

        TouchNeighborhoodFilesUtcNow(targetDir);
        NeighborhoodExport.InvalidateCache();

        return DiscoverNeighborhoods(gameRoot, dataRoot, profileId, activeNeighborhood, language)
            .First(n => n.Number == targetNumber);
    }

    public static string RenameNeighborhood(string dataRoot, string profileId, int neighborhood, string newName) =>
        RenameNeighborhood(string.Empty, dataRoot, profileId, neighborhood, newName);

    public static string RenameNeighborhood(string gameRoot, string dataRoot, string profileId, int neighborhood, string newName)
    {
        if (neighborhood is < 1 or > SimsSimulation.Neighborhoods.Maximum)
            throw new ArgumentOutOfRangeException(nameof(neighborhood));

        var profileDir = ProfileDirectory(dataRoot, profileId);
        string? userDir = ResolveExistingUserDataDirectory(profileDir, neighborhood);
        if (userDir is null && !string.IsNullOrWhiteSpace(gameRoot) && ResolveGameNeighborhood(gameRoot, neighborhood) is not null)
        {
            SimsSimulation.ProfileBootstrap.EnsureNeighborhoodImported(gameRoot, profileDir, neighborhood);
            userDir = ResolveExistingUserDataDirectory(profileDir, neighborhood);
        }

        if (userDir is null)
            throw new DirectoryNotFoundException($"Neighborhood {neighborhood} does not exist.");

        string fallback = ReadTownName(userDir) ?? DefaultNeighborhoodName(neighborhood);
        string cleaned = SanitizeDisplayName(newName, fallback);
        WriteTownName(userDir, cleaned);
        NeighborhoodExport.InvalidateCache();
        return cleaned;
    }

    public static void ResetNeighborhood(
        string gameRoot,
        string dataRoot,
        string profileId,
        int neighborhood,
        bool includeStartingFamilies,
        byte language = 1)
    {
        if (neighborhood is < 1 or > SimsSimulation.Neighborhoods.Maximum)
            throw new ArgumentOutOfRangeException(nameof(neighborhood));

        var profileDir = ProfileDirectory(dataRoot, profileId);
        UnmarkDeletedNeighborhood(profileDir, neighborhood);
        var userDir = Path.Combine(profileDir, SimsSimulation.Neighborhoods.DirectoryName(neighborhood));
        if (Directory.Exists(userDir) && File.Exists(Path.Combine(userDir, "Neighborhood.iff")))
        {
            CreateSafetySnapshot(dataRoot, profileId, neighborhood, userDir, "before-reset");
        }

        SimsSimulation.ProfileBootstrap.ResetNeighborhoodToFactory(
            gameRoot,
            profileDir,
            neighborhood,
            includeStartingFamilies: includeStartingFamilies);
        TouchNeighborhoodFilesUtcNow(userDir);
        NeighborhoodExport.InvalidateCache();
    }

    public static int DeleteNeighborhood(
        string gameRoot,
        string dataRoot,
        string profileId,
        int neighborhood,
        int activeNeighborhood)
    {
        if (neighborhood is < 1 or > SimsSimulation.Neighborhoods.Maximum)
            throw new ArgumentOutOfRangeException(nameof(neighborhood));

        var profileDir = ProfileDirectory(dataRoot, profileId);
        var visible = SimsSimulation.Neighborhoods.Visible(profileDir, gameRoot);
        if (visible.Length <= 1 && visible.Contains(neighborhood))
            throw new InvalidOperationException("Cannot delete the last remaining neighborhood. Use Reset instead.");

        var userDir = Path.Combine(profileDir, SimsSimulation.Neighborhoods.DirectoryName(neighborhood));
        if (Directory.Exists(userDir))
        {
            CreateSafetySnapshot(dataRoot, profileId, neighborhood, userDir, "before-delete");
            bool legacyBloated = Directory.Exists(Path.Combine(userDir, "Web Templates")) ||
                                 Directory.Exists(Path.Combine(userDir, "Other Web Templates"));
            string deleting = Path.Combine(profileDir, $".deleting-userdata-{neighborhood}-{Guid.NewGuid():N}");
            Directory.Move(userDir, deleting);
            if (legacyBloated)
                _ = Task.Run(() => SimsSimulation.ProfileBootstrap.DeleteProfileDirectory(deleting));
            else
                SimsSimulation.ProfileBootstrap.DeleteProfileDirectory(deleting);
        }

        if (neighborhood == 1)
        {
            var alt = Path.Combine(profileDir, "UserData1");
            if (Directory.Exists(alt))
                SimsSimulation.ProfileBootstrap.DeleteProfileDirectory(alt);
        }

        if (!string.IsNullOrWhiteSpace(gameRoot) && SimsSimulation.Neighborhoods.Installed(SimsSimulation.OriginalSaves.Root(gameRoot)).Contains(neighborhood))
        {
            MarkDeletedNeighborhood(profileDir, neighborhood);
        }

        SimsSimulation.ProfileBootstrap.ClearNeighborhoodSaveEnvelopes(profileDir, neighborhood);
        NeighborhoodExport.InvalidateCache();

        var remaining = SimsSimulation.Neighborhoods.Visible(profileDir, gameRoot);
        if (remaining.Length == 0)
        {
            UnmarkDeletedNeighborhood(profileDir, 1);
            SimsSimulation.ProfileBootstrap.ResetNeighborhoodToFactory(gameRoot, profileDir, 1, includeStartingFamilies: true);
            WriteStoredNeighborhood(profileDir, 1);
            return 1;
        }

        if (neighborhood != activeNeighborhood && remaining.Contains(activeNeighborhood))
            return activeNeighborhood;

        int nextActive = remaining.LastOrDefault(n => n < neighborhood);
        if (nextActive <= 0)
            nextActive = remaining[0];
        WriteStoredNeighborhood(profileDir, nextActive);
        return nextActive;
    }

    public static (int Width, int Height, byte[] Rgba)? RenderNeighborhoodPreview(
        GameContent content,
        string gameRoot,
        string userDataDir,
        int targetWidth = 392,
        int targetHeight = 272)
    {
        if (!Directory.Exists(userDataDir) || targetWidth <= 0 || targetHeight <= 0)
            return null;

        try
        {
            bool unleashed = Directory.Exists(Path.Combine(gameRoot, "ExpansionPack5")) &&
                SimsSimulation.Neighborhoods.ImportedLayout(userDataDir) != "classic";
            float houseScale = unleashed ? 2f : 1f;
            ushort locationsId = unleashed ? (ushort)4 : (ushort)1;

            SimsBitmap? mapBmp = null;
            string? customMap = SimsSimulation.Neighborhoods.CustomMap(userDataDir);
            if (customMap is not null)
            {
                try { mapBmp = new SimsBitmap(File.ReadAllBytes(customMap)); } catch { }
            }

            if (mapBmp is null)
            {
                string bgRes = unleashed ? "UIGraphics/Community/NScreen_unleashed.bmp" : "UIGraphics/Nbhd/NScreen.BMP";
                mapBmp = new SimsBitmap(content.Read(bgRes));
            }

            int canvasW = mapBmp.Width;
            int canvasH = mapBmp.Height;
            if (canvasW < 64 || canvasH < 64)
                return null;

            byte[] canvas = (byte[])mapBmp.Rgba.Clone();
            for (int i = 3; i < canvas.Length; i += 4)
                canvas[i] = 255;

            var occupiedHouses = new HashSet<int>();
            var nghFilePath = Path.Combine(userDataDir, "Neighborhood.iff");
            if (File.Exists(nghFilePath))
            {
                try
                {
                    var famiType = ResourceType.Parse("FAMI");
                    var nghIff = IffFile.Open(nghFilePath);
                    foreach (var famChunk in nghIff.OfType(famiType))
                    {
                        if (famChunk.Id == 0)
                            continue;
                        try
                        {
                            var fam = Family.Read(nghIff, famChunk);
                            if (fam.Members.Count > 0 && (fam.Flags & 0x18) != 0x18 && fam.HouseNumber > 0)
                                occupiedHouses.Add(fam.HouseNumber);
                        }
                        catch
                        {
                        }
                    }
                }
                catch
                {
                }
            }

            var focusPoints = new List<(int X, int Y)>();
            string? locationsPath = ResolveNeighborhoodFile(userDataDir, gameRoot, "LotLocations.iff");
            if (locationsPath is not null && File.Exists(locationsPath))
            {
                var locFile = IffFile.Open(locationsPath);
                var locChunk = locFile.Find(ResourceType.Str, locationsId);
                if (locChunk is null && unleashed)
                {
                    string communityLocations = Path.Combine(gameRoot, "TemplateCommunity", "LotLocations.iff");
                    if (File.Exists(communityLocations))
                    {
                        locFile = IffFile.Open(communityLocations);
                        locChunk = locFile.Find(ResourceType.Str, locationsId);
                    }
                }
                locChunk ??= locFile.Find(ResourceType.Str, 1);
                if (locChunk is not null)
                {
                    var rows = StringTable.Read(locFile, locChunk).ForLanguage(1);
                    var lotCoords = new List<(int House, int X, int Y)>(rows.Count);
                    for (int i = 0; i < rows.Count; i++)
                    {
                        var fields = rows[i].Split(',');
                        if (fields.Length < 3 ||
                            !int.TryParse(fields[0].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int house) ||
                            !int.TryParse(fields[1].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int lx) ||
                            !int.TryParse(fields[2].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int ly))
                        {
                            if (i > 0) break;
                            continue;
                        }

                        if (house is (>= 21 and <= 31) or (>= 40 and <= 49) or (>= 81 and <= 99))
                            continue;

                        lotCoords.Add((house, lx, ly));
                        if (occupiedHouses.Contains(house))
                            focusPoints.Add((lx, ly));
                    }

                    lotCoords.Sort(static (a, b) =>
                    {
                        int cmp = a.Y.CompareTo(b.Y);
                        return cmp != 0 ? cmp : a.X.CompareTo(b.X);
                    });

                    var bmpUnderscore = ResourceType.Parse("BMP_");
                    var bmpSpace = ResourceType.Parse("BMP ");
                    var thmbType = ResourceType.Parse("THMB");
                    double invScale = 1.0 / houseScale;

                    foreach (var (house, lx, ly) in lotCoords)
                    {
                        string? housePath = ResolveNeighborhoodFile(userDataDir, gameRoot, Path.Combine("Houses", $"House{house:D2}.iff"));
                        if (housePath is null || !File.Exists(housePath))
                            continue;

                        try
                        {
                            var houseIff = IffFile.Open(housePath);
                            var closedChunk = houseIff.Find(bmpUnderscore, 513) ?? houseIff.Find(bmpSpace, 513);
                            var thmbChunk = houseIff.Find(thmbType, 512);
                            if (closedChunk is null || thmbChunk is null || thmbChunk.Data.Length < 20)
                                continue;

                            var thmbSpan = thmbChunk.Data.Span;
                            int baseYOff = BinaryPrimitives.ReadInt32LittleEndian(thmbSpan[8..12]);
                            int xOff = BinaryPrimitives.ReadInt32LittleEndian(thmbSpan[12..16]);

                            var sprite = new SimsBitmap(closedChunk.Data.ToArray());
                            if (sprite.Width <= 0 || sprite.Height <= 0)
                                continue;

                            double drawW = sprite.Width * invScale;
                            double drawH = sprite.Height * invScale;
                            double drawX = lx + (xOff * 0.5 - sprite.Width * 0.5) * invScale;
                            double drawY = ly + (baseYOff * 0.5 - sprite.Height * 0.5) * invScale;

                            BlitMagentaKeyedScaled(canvas, canvasW, canvasH, sprite.Rgba, sprite.Width, sprite.Height, drawX, drawY, drawW, drawH);
                        }
                        catch
                        {
                        }
                    }
                }
            }

            int cropX;
            int cropY;
            int cropW;
            int cropH;
            double aspect = targetWidth / (double)Math.Max(1, targetHeight);
            if (customMap is null && unleashed && canvasW >= 800 && canvasH >= 600)
            {
                double minW = 396.0;
                double minH = minW / aspect;
                double cx;
                double cy;
                double reqW = minW;
                double reqH = minH;
                bool allInSimLane = focusPoints.Count > 0 && focusPoints.All(static p => p.X >= 440 && p.Y <= 320);
                if (focusPoints.Count == 0 || allInSimLane)
                {
                    cx = 594.0;
                    cy = 196.0;
                }
                else
                {
                    int minX = focusPoints.Min(static p => p.X);
                    int maxX = focusPoints.Max(static p => p.X);
                    int minY = focusPoints.Min(static p => p.Y);
                    int maxY = focusPoints.Max(static p => p.Y);
                    cx = (minX + maxX) * 0.5;
                    cy = (minY + maxY) * 0.5 - 6.0;
                    reqW = Math.Max(minW, (maxX - minX) + 160.0);
                    reqH = Math.Max(minH, (maxY - minY) + 140.0);
                }

                if (reqW / reqH < aspect)
                    reqW = reqH * aspect;
                else
                    reqH = reqW / aspect;

                if (reqW > canvasW)
                {
                    reqW = canvasW;
                    reqH = reqW / aspect;
                }
                if (reqH > canvasH - 44)
                {
                    reqH = canvasH - 44;
                    reqW = reqH * aspect;
                }

                cropW = Math.Clamp((int)Math.Round(reqW), 64, canvasW);
                cropH = Math.Clamp((int)Math.Round(reqH), 64, canvasH);
                cropX = Math.Clamp((int)Math.Round(cx - cropW * 0.5), 0, canvasW - cropW);
                cropY = Math.Clamp((int)Math.Round(cy - cropH * 0.5), 36, Math.Max(36, canvasH - cropH));
            }
            else
            {
                cropX = Math.Clamp((int)Math.Round(canvasW * 0.03), 0, canvasW - 1);
                cropY = Math.Clamp((int)Math.Round(canvasH * 0.07), 0, canvasH - 1);
                cropW = Math.Max(1, canvasW - cropX * 2);
                cropH = Math.Max(1, canvasH - cropY - (int)Math.Round(canvasH * 0.04));
            }

            byte[] downsampled = DownsampleBoxFilter(canvas, canvasW, canvasH, cropX, cropY, cropW, cropH, targetWidth, targetHeight);
            return (targetWidth, targetHeight, downsampled);
        }
        catch
        {
            return null;
        }
    }

    public static IReadOnlyList<byte[]> ReadNeighborhoodPortraits(string userDataDir, int maxPortraits = 8)
    {
        if (!Directory.Exists(userDataDir) || maxPortraits <= 0)
            return [];

        var nghPath = Path.Combine(userDataDir, "Neighborhood.iff");
        var charsDir = Path.Combine(userDataDir, "Characters");
        if (!File.Exists(nghPath) || !Directory.Exists(charsDir))
            return [];

        try
        {
            var famiType = ResourceType.Parse("FAMI");
            var ngh = IffFile.Open(nghPath);
            var orderedGuids = new List<uint>();
            var housed = new List<Family>();
            var unhoused = new List<Family>();

            foreach (var famChunk in ngh.OfType(famiType))
            {
                if (famChunk.Id == 0)
                    continue;
                try
                {
                    var fam = Family.Read(ngh, famChunk);
                    if (fam.Members.Count == 0 || SimsSimulation.NeighborhoodPopulation.IsVisitorFamily(famChunk.Id) || (fam.Flags & 0x18) == 0x18)
                        continue;
                    if (fam.HouseNumber > 0)
                        housed.Add(fam);
                    else
                        unhoused.Add(fam);
                }
                catch
                {
                }
            }

            foreach (var fam in housed.OrderBy(static f => f.HouseNumber).Concat(unhoused))
            {
                foreach (uint guid in fam.Members)
                {
                    if (!orderedGuids.Contains(guid))
                        orderedGuids.Add(guid);
                }
            }

            if (orderedGuids.Count == 0)
                return [];

            var wanted = orderedGuids.ToHashSet();
            var portraitsByGuid = new Dictionary<uint, byte[]>();
            var objdType = ResourceType.Parse("OBJD");
            var bmpUnderscore = ResourceType.Parse("BMP_");
            var bmpSpace = ResourceType.Parse("BMP ");

            foreach (var charFile in Directory.EnumerateFiles(charsDir, "*.iff"))
            {
                if (portraitsByGuid.Count >= wanted.Count)
                    break;
                try
                {
                    var iff = IffFile.Open(charFile);
                    var objdChunk = iff.OfType(objdType).FirstOrDefault();
                    if (objdChunk is null)
                        continue;
                    uint guid = Objd.Read(iff, objdChunk).Guid;
                    if (!wanted.Contains(guid))
                        continue;

                    var thumb = iff.Find(bmpUnderscore, 2004) ?? iff.Find(bmpSpace, 2004);
                    if (thumb is null || thumb.Data.Length < 26)
                        continue;
                    byte[] raw = thumb.Data.ToArray();
                    if (raw[0] == (byte)'B' && raw[1] == (byte)'M')
                        portraitsByGuid[guid] = raw;
                }
                catch
                {
                }
            }

            var result = new List<byte[]>(maxPortraits);
            foreach (uint guid in orderedGuids)
            {
                if (portraitsByGuid.TryGetValue(guid, out var bmp))
                {
                    result.Add(bmp);
                    if (result.Count >= maxPortraits)
                        break;
                }
            }

            return result;
        }
        catch
        {
            return [];
        }
    }

    public static string DefaultNeighborhoodName(int number) =>
        $"Neighborhood {number.ToString(CultureInfo.InvariantCulture)}";

    public static string SanitizeDisplayName(string? input, string fallback)
    {
        if (string.IsNullOrWhiteSpace(input))
            return fallback;
        var sb = new StringBuilder(input.Length);
        foreach (char c in input.Trim())
        {
            if (!char.IsControl(c))
                sb.Append(c);
            if (sb.Length >= MaxDisplayNameLength)
                break;
        }
        string cleaned = sb.ToString().Trim();
        return cleaned.Length == 0 ? fallback : cleaned;
    }

    private static int AllocateNextNeighborhoodNumber(string gameRoot, string profileDir)
    {
        var used = SimsSimulation.Neighborhoods.Visible(profileDir, gameRoot).ToHashSet();
        used.UnionWith(SimsSimulation.Neighborhoods.Installed(profileDir));
        for (int n = 1; n <= SimsSimulation.Neighborhoods.Maximum; n++)
        {
            if (!used.Contains(n) && !File.Exists(Path.Combine(profileDir, SimsSimulation.Neighborhoods.DirectoryName(n))))
                return n;
        }

        throw new InvalidOperationException($"Maximum of {SimsSimulation.Neighborhoods.Maximum} neighborhoods reached.");
    }

    private static string? ResolveGameNeighborhood(string? gameRoot, int neighborhood) =>
        string.IsNullOrWhiteSpace(gameRoot) ? null :
        SimsSimulation.ProfileBootstrap.LegacyNeighborhoods(SimsSimulation.ProfileBootstrap.LegacyRoot(gameRoot))
            .GetValueOrDefault(neighborhood) ?? ResolveExistingUserDataDirectory(gameRoot, neighborhood);

    private static string? ResolveExistingUserDataDirectory(string? root, int neighborhood)
    {
        if (string.IsNullOrWhiteSpace(root) || !Directory.Exists(root))
            return null;

        var canonical = Path.Combine(root, SimsSimulation.Neighborhoods.DirectoryName(neighborhood));
        if (File.Exists(Path.Combine(canonical, "Neighborhood.iff")))
            return canonical;

        if (neighborhood == 1)
        {
            var numberedBase = Path.Combine(root, "UserData1");
            if (File.Exists(Path.Combine(numberedBase, "Neighborhood.iff")))
                return numberedBase;
        }

        return null;
    }

    private static void MarkDeletedNeighborhood(string profileDir, int neighborhood)
    {
        var deleted = SimsSimulation.Neighborhoods.ReadDeleted(profileDir);
        if (deleted.Add(neighborhood))
            SimsSimulation.Neighborhoods.WriteDeleted(profileDir, deleted);
    }

    private static void UnmarkDeletedNeighborhood(string profileDir, int neighborhood)
    {
        var deleted = SimsSimulation.Neighborhoods.ReadDeleted(profileDir);
        if (deleted.Remove(neighborhood))
            SimsSimulation.Neighborhoods.WriteDeleted(profileDir, deleted);
    }

    private static string? ReadTownName(string userDir)
    {
        if (!Directory.Exists(userDir))
            return null;

        var file = Directory.EnumerateFiles(userDir, "*.json", SearchOption.TopDirectoryOnly)
            .FirstOrDefault(f => string.Equals(Path.GetFileName(f), "Town.json", StringComparison.OrdinalIgnoreCase));
        if (file is null)
            return null;

        try
        {
            using var doc = JsonDocument.Parse(File.ReadAllBytes(file));
            if (doc.RootElement.TryGetProperty("name", out var prop) &&
                prop.ValueKind == JsonValueKind.String &&
                prop.GetString() is { Length: > 0 } text)
            {
                return SanitizeDisplayName(text, string.Empty) is { Length: > 0 } clean ? clean : null;
            }
        }
        catch
        {
        }

        return null;
    }

    private static void WriteTownName(string userDir, string name, string? layout = null)
    {
        Directory.CreateDirectory(userDir);
        var existingFile = Directory.EnumerateFiles(userDir, "*.json", SearchOption.TopDirectoryOnly)
            .FirstOrDefault(f => string.Equals(Path.GetFileName(f), "Town.json", StringComparison.OrdinalIgnoreCase));
        string targetPath = existingFile ?? Path.Combine(userDir, "Town.json");

        JsonObject rootObj = new();
        if (existingFile is not null && File.Exists(existingFile))
        {
            try
            {
                if (JsonNode.Parse(File.ReadAllBytes(existingFile)) is JsonObject parsed)
                    rootObj = parsed;
            }
            catch
            {
            }
        }

        rootObj["name"] = name;
        if (layout != null) rootObj["layout"] = layout;
        WriteBytesAtomically(targetPath, Encoding.UTF8.GetBytes(rootObj.ToJsonString(JsonOptions)));
    }

    private static (int FamilyCount, int HousedCount, int SimCount, bool HasSavedLots, IReadOnlyList<string> FamilyNames, DateTime LastWriteUtc)
        InspectNeighborhoodStats(string userPath, byte language)
    {
        var nghPath = Path.Combine(userPath, "Neighborhood.iff");
        if (!File.Exists(nghPath))
            return (0, 0, 0, false, [], DateTime.UtcNow);

        int householdCount = 0;
        int housedCount = 0;
        bool hasSavedLots = false;
        var uniqueMembers = new HashSet<uint>();
        var housedNames = new List<string>();
        var binNames = new List<string>();
        DateTime latestWrite = File.GetLastWriteTimeUtc(nghPath);
        try
        {
            var housesDir = Path.Combine(userPath, "Houses");
            if (Directory.Exists(housesDir))
            {
                hasSavedLots = Directory.EnumerateFiles(housesDir, "*.runtime.json").Any();
                foreach (var houseFile in Directory.EnumerateFiles(housesDir, "House*.iff"))
                {
                    DateTime hw = File.GetLastWriteTimeUtc(houseFile);
                    if (hw > latestWrite)
                        latestWrite = hw;
                }
            }
        }
        catch
        {
        }

        try
        {
            var famiType = ResourceType.Parse("FAMI");
            var famsType = ResourceType.Parse("FAMs");
            var ngh = IffFile.Open(nghPath);
            var namesById = new Dictionary<ushort, string>();

            foreach (var strChunk in ngh.OfType(famsType))
            {
                try
                {
                    string s = StringTable.Read(ngh, strChunk).GetString(0, language);
                    if (string.IsNullOrWhiteSpace(s) && language != 1)
                        s = StringTable.Read(ngh, strChunk).GetString(0, 1);
                    if (!string.IsNullOrWhiteSpace(s))
                        namesById[strChunk.Id] = s.Trim();
                }
                catch
                {
                }
            }

            foreach (var famChunk in ngh.OfType(famiType))
            {
                if (famChunk.Id == 0)
                    continue;
                try
                {
                    var fam = Family.Read(ngh, famChunk);
                    if (fam.Members.Count == 0 || SimsSimulation.NeighborhoodPopulation.IsVisitorFamily(famChunk.Id) || (fam.Flags & 0x18) == 0x18)
                        continue;

                    householdCount++;
                    foreach (uint memberGuid in fam.Members)
                        uniqueMembers.Add(memberGuid);
                    bool housed = fam.HouseNumber > 0;
                    if (housed)
                        housedCount++;

                    if (namesById.TryGetValue(famChunk.Id, out string? famName) && !string.IsNullOrWhiteSpace(famName))
                    {
                        if (housed)
                            housedNames.Add(famName);
                        else
                            binNames.Add(famName);
                    }
                }
                catch
                {
                }
            }
        }
        catch
        {
        }

        var distinctNames = housedNames
            .Concat(binNames)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
        return (householdCount, housedCount, uniqueMembers.Count, hasSavedLots, distinctNames, latestWrite);
    }

    private static void CreateSafetySnapshot(string dataRoot, string profileId, int neighborhood, string userDir, string reason)
    {
        try
        {
            var root = BackupsRoot(dataRoot, profileId);
            Directory.CreateDirectory(root);

            var now = DateTime.UtcNow;
            string id = $"{now:yyyyMMdd-HHmmss}-n{neighborhood}-{Guid.NewGuid().ToString("N")[..6]}";
            string targetDir = Path.Combine(root, id);
            string staging = targetDir + ".staging-" + Guid.NewGuid().ToString("N");
            try
            {
                Directory.CreateDirectory(staging);
                string folderName = SimsSimulation.Neighborhoods.DirectoryName(neighborhood);
                SimsSimulation.ProfileBootstrap.CloneDirectoryContents(userDir, Path.Combine(staging, folderName));
                string name = ReadTownName(userDir) ?? DefaultNeighborhoodName(neighborhood);
                WriteBytesAtomically(
                    Path.Combine(staging, "snapshot-meta.json"),
                    JsonSerializer.SerializeToUtf8Bytes(new SafetySnapshotMeta(1, id, neighborhood, name, reason, now), JsonOptions));
                Directory.Move(staging, targetDir);
            }
            finally
            {
                SimsSimulation.ProfileBootstrap.DeleteProfileDirectory(staging);
            }

            PruneSafetySnapshots(root);
        }
        catch
        {
        }
    }

    private static void PruneSafetySnapshots(string backupsRoot)
    {
        if (!Directory.Exists(backupsRoot))
            return;

        var dirs = Directory.EnumerateDirectories(backupsRoot)
            .Select(d => new DirectoryInfo(d))
            .Where(static d => !d.Name.StartsWith('.') && !d.Name.Contains(".staging-", StringComparison.Ordinal))
            .OrderByDescending(static d => d.CreationTimeUtc)
            .ThenByDescending(static d => d.Name, StringComparer.Ordinal)
            .ToArray();

        for (int i = MaxAutomaticBackups; i < dirs.Length; i++)
        {
            string oldSnapshot = dirs[i].FullName;
            bool legacyBloated = Directory.EnumerateDirectories(oldSnapshot)
                .Any(sub => Directory.Exists(Path.Combine(sub, "Web Templates")) ||
                            Directory.Exists(Path.Combine(sub, "Other Web Templates")));
            if (legacyBloated)
            {
                string trash = Path.Combine(backupsRoot, $".deleting-{Guid.NewGuid():N}");
                try
                {
                    Directory.Move(oldSnapshot, trash);
                    _ = Task.Run(() => SimsSimulation.ProfileBootstrap.DeleteProfileDirectory(trash));
                    continue;
                }
                catch
                {
                }
            }

            SimsSimulation.ProfileBootstrap.DeleteProfileDirectory(oldSnapshot);
        }
    }

    private static string? ResolveNeighborhoodFile(string userDataDir, string gameRoot, string relativePath)
    {
        string direct = Path.Combine(userDataDir, relativePath);
        if (File.Exists(direct))
            return direct;

        if (relativePath.StartsWith("Houses", StringComparison.OrdinalIgnoreCase))
        {
            string communityHouse = Path.Combine(gameRoot, "TemplateCommunity", Path.GetFileName(relativePath));
            if (File.Exists(communityHouse))
                return communityHouse;
        }

        string savedFallback = Path.Combine(SimsSimulation.OriginalSaves.Root(gameRoot), "UserData", relativePath);
        if (File.Exists(savedFallback))
            return savedFallback;

        string fallback = Path.Combine(gameRoot, "UserData", relativePath);
        return File.Exists(fallback) ? fallback : null;
    }

    private static void BlitMagentaKeyedScaled(
        byte[] dst,
        int dstW,
        int dstH,
        byte[] src,
        int srcW,
        int srcH,
        double dstX,
        double dstY,
        double drawW,
        double drawH)
    {
        int x0 = Math.Max(0, (int)Math.Floor(dstX));
        int y0 = Math.Max(0, (int)Math.Floor(dstY));
        int x1 = Math.Min(dstW, (int)Math.Ceiling(dstX + drawW));
        int y1 = Math.Min(dstH, (int)Math.Ceiling(dstY + drawH));
        if (x1 <= x0 || y1 <= y0 || drawW <= 0.001 || drawH <= 0.001)
            return;

        for (int py = y0; py < y1; py++)
        {
            int sy = Math.Clamp((int)((py + 0.5 - dstY) / drawH * srcH), 0, srcH - 1);
            for (int px = x0; px < x1; px++)
            {
                int sx = Math.Clamp((int)((px + 0.5 - dstX) / drawW * srcW), 0, srcW - 1);
                int sIdx = (sy * srcW + sx) * 4;
                byte sr = src[sIdx];
                byte sg = src[sIdx + 1];
                byte sb = src[sIdx + 2];
                if (sr >= 180 && sg <= 70 && sb >= 180)
                    continue;

                int dIdx = (py * dstW + px) * 4;
                dst[dIdx] = sr;
                dst[dIdx + 1] = sg;
                dst[dIdx + 2] = sb;
                dst[dIdx + 3] = 255;
            }
        }
    }

    private static byte[] DownsampleBoxFilter(
        byte[] src,
        int srcW,
        int srcH,
        int cropX,
        int cropY,
        int cropW,
        int cropH,
        int outW,
        int outH)
    {
        byte[] dst = new byte[outW * outH * 4];
        double scaleX = (double)cropW / outW;
        double scaleY = (double)cropH / outH;

        for (int oy = 0; oy < outH; oy++)
        {
            double sy0 = cropY + oy * scaleY;
            double sy1 = sy0 + scaleY;
            int iy0 = Math.Clamp((int)Math.Floor(sy0), 0, srcH - 1);
            int iy1 = Math.Clamp((int)Math.Ceiling(sy1), iy0 + 1, srcH);

            for (int ox = 0; ox < outW; ox++)
            {
                double sx0 = cropX + ox * scaleX;
                double sx1 = sx0 + scaleX;
                int ix0 = Math.Clamp((int)Math.Floor(sx0), 0, srcW - 1);
                int ix1 = Math.Clamp((int)Math.Ceiling(sx1), ix0 + 1, srcW);

                int sumR = 0, sumG = 0, sumB = 0, count = 0;
                for (int iy = iy0; iy < iy1; iy++)
                {
                    int rowBase = iy * srcW * 4;
                    for (int ix = ix0; ix < ix1; ix++)
                    {
                        int idx = rowBase + ix * 4;
                        sumR += src[idx];
                        sumG += src[idx + 1];
                        sumB += src[idx + 2];
                        count++;
                    }
                }

                int dIdx = (oy * outW + ox) * 4;
                if (count > 0)
                {
                    dst[dIdx] = (byte)((sumR + count / 2) / count);
                    dst[dIdx + 1] = (byte)((sumG + count / 2) / count);
                    dst[dIdx + 2] = (byte)((sumB + count / 2) / count);
                }
                dst[dIdx + 3] = 255;
            }
        }

        return dst;
    }

    private static string NextCopyDisplayName(IEnumerable<string> existing, string sourceName)
    {
        var existingSet = existing.ToHashSet(StringComparer.OrdinalIgnoreCase);
        string baseName = sourceName.Length > 26 ? sourceName[..26].TrimEnd() : sourceName;
        string first = $"{baseName} Copy";
        if (!existingSet.Contains(first))
            return SanitizeDisplayName(first, "Neighborhood Copy");

        for (int n = 2; n <= 99; n++)
        {
            string candidate = $"{baseName} Copy {n.ToString(CultureInfo.InvariantCulture)}";
            if (!existingSet.Contains(candidate))
                return SanitizeDisplayName(candidate, "Neighborhood Copy");
        }

        return SanitizeDisplayName(first, "Neighborhood Copy");
    }

    private static void WriteStoredNeighborhood(string profileDir, int neighborhood)
    {
        var path = Path.Combine(profileDir, "Settings", "current-neighborhood.txt");
        WriteBytesAtomically(path, Encoding.UTF8.GetBytes(neighborhood.ToString(CultureInfo.InvariantCulture)));
    }

    private static void TouchNeighborhoodFilesUtcNow(string directory)
    {
        if (!Directory.Exists(directory))
            return;
        var now = DateTime.UtcNow;
        try
        {
            var nghFile = Path.Combine(directory, "Neighborhood.iff");
            if (File.Exists(nghFile))
                File.SetLastWriteTimeUtc(nghFile, now);
        }
        catch
        {
        }
    }

    private static void WriteBytesAtomically(string path, byte[] bytes)
    {
        string dir = Path.GetDirectoryName(path)!;
        Directory.CreateDirectory(dir);
        string temp = Path.Combine(dir, $".{Path.GetFileName(path)}.{Guid.NewGuid():N}.tmp");
        try
        {
            File.WriteAllBytes(temp, bytes);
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
}
