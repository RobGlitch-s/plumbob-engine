using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using SimsEngine.Formats;

namespace SimsEngine.Content;

public enum ObjectScan
{
    Objects,
    UserObjects,
    People,
    Downloads,
    LivinLarge,
    HouseParty,
    HotDate,
    Vacation,
    Deluxe,
    Unleashed,
    Superstar,
    ExpansionShared,
    NpcDate,
    Spellbound,
    FanExpansion,
}

public sealed record ObjectEntry(int Index, ObjectScan Scan, string Source, IffFile File, IffChunk Chunk, Objd Definition,
    string? SemiGlobal)
{
    public uint Guid => Definition.Guid;

    // The translated body tables for the Traveling Salesman contain an unrelated Sim.
    internal const uint TravelingSalesman = 0x44a86a6c;
    public byte BodyStringLanguage(byte language) => Guid == TravelingSalesman ? (byte)1 : language;

    public bool HasNoMasterInteractionTable => Definition[ObjdField.TreeTableId] == ushort.MaxValue &&
                                               Definition[ObjdField.MasterId] == 0;

    public string? CatalogString(int index, byte language)
    {
        var chunk = File.Find(ResourceType.Ctss, Definition[ObjdField.CatalogStringsId]);
        if (chunk is null) return null;
        var strings = StringTable.CachedLanguage(File, chunk, language);
        return index >= 0 && index < strings.Count ? strings[index] : null;
    }

    public IReadOnlyList<ushort> ActionFunctions => Objf.ActionFunctions(File, Chunk, Definition);

    public IReadOnlyList<(ushort Guard, ushort Action)> FunctionEntries => Objf.FunctionEntries(File, Chunk, Definition);

    private sealed record InteractionTableCache(IffFile? SemiGlobal, byte Language, ObjectEntry? MasterFallback, int OverrideVersion,
        InteractionTable? Table);

    private static readonly ConditionalWeakTable<ObjectEntry, InteractionTableCache> InteractionTables = new();

    public InteractionTable? FindInteractionTable(BehaviorScope? scope = null, byte language = 1, ObjectEntry? masterFallback = null)
    {
        var overrideVersion = TuningOverrideImporter.Version;
        var semiGlobal = scope?.SemiGlobal;
        if (InteractionTables.TryGetValue(this, out var cached) && ReferenceEquals(cached.SemiGlobal, semiGlobal) &&
            cached.Language == language && ReferenceEquals(cached.MasterFallback, masterFallback) &&
            cached.OverrideVersion == overrideVersion)
            return cached.Table;
        var table = ReadInteractionTable(scope, language, masterFallback);
        InteractionTables.AddOrUpdate(this, new InteractionTableCache(semiGlobal, language, masterFallback, overrideVersion, table));
        return table;
    }

    private InteractionTable? ReadInteractionTable(BehaviorScope? scope, byte language, ObjectEntry? masterFallback)
    {
        var rawTreeTableId = Definition[ObjdField.TreeTableId];
        ushort treeTableId;
        if (rawTreeTableId == ushort.MaxValue)
        {
            if (masterFallback is null) return null;
            treeTableId = unchecked((ushort)masterFallback.Definition[ObjdField.TreeTableId]);
        }
        else treeTableId = (ushort)rawTreeTableId;
        if (treeTableId is 0 or ushort.MaxValue) return null;
        foreach (var file in new[] { File, scope?.SemiGlobal }.Where(file => file is not null).Distinct())
        {
            var chunk = file!.Find(ResourceType.Ttab, treeTableId);
            if (chunk is not null)
            {
                var namesChunk = file.Find(ResourceType.Parse("TTAs"), treeTableId);
                var names = namesChunk is null ? [] : StringTable.Read(file, namesChunk).ForLanguage(language);
                var table = InteractionTable.Read(file, chunk).WithNames(entry =>
                    entry.TtaIndex >= 0 && entry.TtaIndex < names.Count && names[entry.TtaIndex].Length > 0
                        ? names[entry.TtaIndex]
                        : file.Find(ResourceType.Bhav, entry.ActionTree)?.Label is { Length: > 0 } label ? label : entry.Name);
                if (rawTreeTableId == ushort.MaxValue && masterFallback is not null)
                    table = TuningOverrideImporter.ApplyGuidOverrides(masterFallback.Guid, table);
                return TuningOverrideImporter.ApplyGuidOverrides(Guid, table);
            }
        }
        return null;
    }
}

public sealed class ObjectRegistry
{
    private static readonly HashSet<string> FlatInstallNonPackageDirectories = new(StringComparer.OrdinalIgnoreCase)
    {
        "Animation", "Characters", "Downloads", "ExpansionShared", "Floors", "Global", "GFX", "Houses",
        "Lights", "Modes", "Objects", "Patch", "Readme", "Roofs", "Scripts", "Shared", "SimsResource",
        "Skins", "SkinsBuy", "Sound", "Stations", "TemplateNPCs", "TemplateUserData", "Textures", "TVStations",
        "UserObjects", "Walls", "Web Templates", "runtime",
    };

    private readonly Dictionary<uint, ObjectEntry> _byGuid;
    private readonly List<ObjectEntry> _entries;
    private readonly object? _archiveCachePin;

    public IReadOnlyList<ObjectEntry> Entries => _entries;
    public IReadOnlyDictionary<uint, ObjectEntry> ByGuid => _byGuid;
    public IReadOnlyList<(ObjectScan Scan, string Folder)> Folders { get; }
    public IReadOnlyList<(ObjectScan Scan, string Archive)> Archives { get; }
    private readonly List<(string Source, string Error)> _unreadable;
    public IReadOnlyList<(string Source, string Error)> Unreadable => _unreadable;
    public List<string> TuningIssues { get; } = new();
    public byte GameEditionMask { get; }
    public IffFile? UiText { get; }
    public string? GameRoot { get; }
    public HashSet<uint> DirtyPeopleGuids { get; } = [];

    public ObjectRegistry() : this([], new(), [], [], [], 0, null, null, null)
    {
    }

    private ObjectRegistry(List<ObjectEntry> entries, Dictionary<uint, ObjectEntry> byGuid,
        List<(ObjectScan, string)> folders, List<(ObjectScan, string)> archives, List<(string, string)> unreadable,
        byte gameEditionMask, IffFile? uiText, string? gameRoot, object? archiveCachePin = null)
    {
        _entries = entries;
        _byGuid = byGuid;
        Folders = folders;
        Archives = archives;
        _unreadable = unreadable;
        GameEditionMask = gameEditionMask;
        UiText = uiText;
        GameRoot = gameRoot;
        _archiveCachePin = archiveCachePin;
    }

    public ObjectEntry? Find(uint guid) => _byGuid.GetValueOrDefault(guid);

    public ObjectRegistry WithRefreshedPeople(string? peopleFolder = null)
    {
        if (string.IsNullOrEmpty(GameRoot))
            return ScanPeopleOnly(GameRoot ?? "", peopleFolder);

        var peopleEntries = ScanCore(GameRoot, peopleFolder, skipDisabled: false, peopleOnly: true)._entries
            .Where(entry => entry.Scan == ObjectScan.People)
            .ToArray();
        var merged = new List<ObjectEntry>(_entries.Count + peopleEntries.Length);
        var byGuid = new Dictionary<uint, ObjectEntry>(_byGuid.Count + peopleEntries.Length);
        var insertedPeople = false;

        void AddMerged(ObjectEntry item)
        {
            var reindexed = item.Index == merged.Count ? item : item with { Index = merged.Count };
            merged.Add(reindexed);
            byGuid[reindexed.Guid] = reindexed;
        }

        foreach (var existing in _entries)
        {
            if (existing.Scan == ObjectScan.People) continue;
            if (!insertedPeople && existing.Scan > ObjectScan.People)
            {
                insertedPeople = true;
                foreach (var person in peopleEntries) AddMerged(person);
            }
            AddMerged(existing);
        }
        if (!insertedPeople)
            foreach (var person in peopleEntries) AddMerged(person);

        var updatedFolders = Folders.Where(item => item.Item1 != ObjectScan.People).ToList();
        if (!string.IsNullOrEmpty(peopleFolder))
            updatedFolders.Add((ObjectScan.People, peopleFolder));
        var refreshed = new ObjectRegistry(merged, byGuid, updatedFolders, Archives.ToList(), Unreadable.ToList(),
            GameEditionMask, UiText, GameRoot, _archiveCachePin);
        refreshed.RegisterCharacterFolders(_characterFolders);
        return refreshed;
    }

    public string? UiTextString(ushort tableId, int index, byte language)
    {
        if (UiText?.Find(ResourceType.Str, tableId) is not { } chunk) return null;
        var strings = StringTable.Read(UiText, chunk).ForLanguage(language);
        return index >= 0 && index < strings.Count && strings[index].Length > 0 ? strings[index] : null;
    }

    public bool Remove(uint guid)
    {
        if (!_byGuid.Remove(guid, out var entry)) return false;
        _entries.Remove(entry);
        return true;
    }

    public void RegisterFile(IffFile file, string source, ObjectScan scan = ObjectScan.People)
    {
        var glob = file.OfType(ResourceType.Glob).FirstOrDefault();
        string? semiGlobal = null;
        if (glob is not null)
            try { semiGlobal = Glob.Read(file, glob).Name; }
            catch (ResourceFormatException) { }
        foreach (var chunk in file.OfType(ResourceType.Objd))
        {
            var definition = Objd.Read(file, chunk);
            var entry = new ObjectEntry(_entries.Count, scan, source, file, chunk, definition, semiGlobal);
            _entries.Add(entry);
            _byGuid[entry.Guid] = entry;
        }
    }

    public bool ReplaceEntryFile(uint guid, IffFile file, bool markDirty = true)
    {
        ArgumentNullException.ThrowIfNull(file);
        if (!_byGuid.TryGetValue(guid, out var existing)) return false;
        var chunk = file.Find(ResourceType.Objd, existing.Chunk.Id) ?? file.OfType(ResourceType.Objd).FirstOrDefault();
        if (chunk is null) return false;
        var definition = Objd.Read(file, chunk);
        var updated = existing with { File = file, Chunk = chunk, Definition = definition };
        _byGuid[guid] = updated;
        if (existing.Index >= 0 && existing.Index < _entries.Count && _entries[existing.Index].Guid == guid)
        {
            _entries[existing.Index] = updated;
        }
        else
        {
            var found = _entries.FindIndex(item => item.Guid == guid);
            if (found >= 0) _entries[found] = updated;
        }
        if (markDirty && existing.Scan == ObjectScan.People)
            DirtyPeopleGuids.Add(guid);
        return true;
    }

    public ObjectEntry? FindAlternativeType(ObjectEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        var masterId = entry.Definition[ObjdField.MasterId];
        if (masterId == 0) return null;
        var objectClass = LotObjects.ClassOf(entry.Definition);
        if (objectClass is null) return null;
        return Entries.FirstOrDefault(candidate =>
            ReferenceEquals(candidate.File, entry.File) &&
            LotObjects.ClassOf(candidate.Definition) == objectClass &&
            candidate.Definition[ObjdField.MasterId] == masterId &&
            candidate.Definition[ObjdField.SubIndex] == ushort.MaxValue);
    }

    private readonly List<string> _characterFolders = [];
    public IReadOnlyList<string> CharacterFolders => _characterFolders;

    public void RegisterCharacterFolders(IEnumerable<string> folders) =>
        _characterFolders.AddRange(folders.Except(_characterFolders, StringComparer.OrdinalIgnoreCase).ToArray());

    public void RegisterLinkedObjects(IEnumerable<string> paths)
    {
        foreach (var path in paths)
        {
            try
            {
                var file = IffFile.OpenLazyReadOnly(path);
                if (file.Find(ResourceType.Parse("PVAR"), 1) is { } link &&
                    ObjectVariant.Resolve(file, link, _byGuid) is { } variant)
                    RegisterFile(variant, file.Source, ObjectScan.Downloads);
            }
            catch (Exception error) when (error is ResourceFormatException or IOException or UnauthorizedAccessException)
            {
                _unreadable.Add((path, error.Message));
            }
        }
    }

    public static ObjectRegistry ScanPeopleOnly(string game, string? people = null) =>
        ScanCore(game, people, skipDisabled: false, peopleOnly: true);

    public static ObjectRegistry Scan(string game, string? people = null, bool skipDisabled = false) =>
        ScanCore(game, people, skipDisabled, peopleOnly: false);

    private sealed record CachedArchiveIff(
        string ItemName,
        IffFile File,
        string? SemiGlobal,
        (IffChunk Chunk, Objd Definition)[] Objds);

    private static readonly ConcurrentDictionary<string, (long Length, long LastWriteTicks, WeakReference<CachedArchiveIff[]> Files, (string ItemName, string Error)[] Unreadable)> ArchiveMetadataCache =
        new(StringComparer.Ordinal);

    private static (CachedArchiveIff[] Files, (string ItemName, string Error)[] Unreadable) GetOrParseArchiveIffs(
        string path, out string? openError)
    {
        var fullPath = Path.GetFullPath(path);
        var info = new FileInfo(fullPath);
        if (info.Exists && ArchiveMetadataCache.TryGetValue(fullPath, out var cached) &&
            cached.Length == info.Length && cached.LastWriteTicks == info.LastWriteTimeUtc.Ticks &&
            cached.Files.TryGetTarget(out var cachedFiles))
        {
            openError = null;
            return (cachedFiles, cached.Unreadable);
        }

        FarArchive archive;
        try { archive = FarArchive.Open(path); }
        catch (ResourceFormatException error)
        {
            openError = error.Message;
            return ([], []);
        }

        var filesList = new List<CachedArchiveIff>();
        var badList = new List<(string ItemName, string Error)>();
        foreach (var item in archive.Entries)
        {
            if (!item.Name.EndsWith(".iff", StringComparison.OrdinalIgnoreCase)) continue;
            var source = path + "::" + item.Name;
            IffFile file;
            try { file = archive.ReadIff(item, source); }
            catch (ResourceFormatException error)
            {
                badList.Add((item.Name, error.Message));
                continue;
            }
            var glob = file.OfType(ResourceType.Glob).FirstOrDefault();
            string? semiGlobal = null;
            if (glob is not null)
                try { semiGlobal = Glob.Read(file, glob).Name; }
                catch (ResourceFormatException) { }
            var objdChunks = file.OfType(ResourceType.Objd).ToArray();
            var objds = new (IffChunk Chunk, Objd Definition)[objdChunks.Length];
            for (var j = 0; j < objdChunks.Length; j++)
                objds[j] = (objdChunks[j], Objd.Read(file, objdChunks[j]));
            filesList.Add(new CachedArchiveIff(item.Name, file, semiGlobal, objds));
        }

        var filesArray = filesList.ToArray();
        var badArray = badList.ToArray();
        if (info.Exists)
            ArchiveMetadataCache[fullPath] = (info.Length, info.LastWriteTimeUtc.Ticks, new WeakReference<CachedArchiveIff[]>(filesArray), badArray);
        openError = null;
        return (filesArray, badArray);
    }

    private static ObjectRegistry ScanCore(string game, string? people, bool skipDisabled, bool peopleOnly)
    {
        var entries = new List<ObjectEntry>();
        var byGuid = new Dictionary<uint, ObjectEntry>();
        var folders = new List<(ObjectScan, string)>();
        var archives = new List<(ObjectScan, string)>();
        var unreadable = new List<(string, string)>();
        var seen = new HashSet<(string, ushort)>(EqualityComparer<(string, ushort)>.Default);
        var pins = new List<CachedArchiveIff[]>();
        var overrideGuids = new HashSet<uint>();
        var variants = new List<(IffFile File, IffChunk Link)>();

        void RegisterFile(ObjectScan scan, string source, IffFile file, bool overridesArchives = false)
        {
            // GLOB chunk IDs vary in IFFs (commonly 128 or 1).
            var glob = file.OfType(ResourceType.Glob).FirstOrDefault();
            string? semiGlobal = null;
            if (glob is not null)
                try { semiGlobal = Glob.Read(file, glob).Name; }
                catch (ResourceFormatException) { }
            foreach (var chunk in file.OfType(ResourceType.Objd))
            {
                if (!seen.Add((source.ToUpperInvariant(), chunk.Id))) continue;
                var definition = Objd.Read(file, chunk);
                if (skipDisabled && definition[ObjdField.Disabled] != 0) continue;
                var entry = new ObjectEntry(entries.Count, scan, source, file, chunk, definition, semiGlobal);
                entries.Add(entry);
                byGuid[entry.Guid] = entry;
                if (overridesArchives) overrideGuids.Add(entry.Guid);
            }
        }

        void Register(ObjectScan scan, string source, ReadOnlyMemory<byte> bytes)
        {
            IffFile file;
            try { file = new IffFile(bytes, source); }
            catch (ResourceFormatException error) { unreadable.Add((source, error.Message)); return; }
            RegisterFile(scan, source, file);
        }

        void RegisterDiskIff(ObjectScan scan, string path, bool overridesArchives)
        {
            if (scan == ObjectScan.People)
            {
                Register(scan, path, File.ReadAllBytes(path));
                return;
            }

            IffFile file;
            try { file = IffFile.OpenLazyReadOnly(path); }
            catch (ResourceFormatException error) { unreadable.Add((path, error.Message)); return; }
            if (scan == ObjectScan.Downloads && file.Find(ResourceType.Parse("PVAR"), 1) is { } link)
                variants.Add((file, link));
            else RegisterFile(scan, path, file, overridesArchives);
        }

        void ReplayCachedArchive(ObjectScan scan, string archivePath, CachedArchiveIff[] files, (string ItemName, string Error)[] bad)
        {
            pins.Add(files);
            foreach (var err in bad)
                unreadable.Add((archivePath + "::" + err.ItemName, err.Error));
            foreach (var cachedFile in files)
            {
                var source = archivePath + "::" + cachedFile.ItemName;
                var upperSource = source.ToUpperInvariant();
                foreach (var (chunk, definition) in cachedFile.Objds)
                {
                    if (!seen.Add((upperSource, chunk.Id))) continue;
                    if (skipDisabled && definition[ObjdField.Disabled] != 0) continue;
                    var entry = new ObjectEntry(entries.Count, scan, source, cachedFile.File, chunk, definition, cachedFile.SemiGlobal);
                    entries.Add(entry);
                    if (!overrideGuids.Contains(entry.Guid)) byGuid[entry.Guid] = entry;
                }
            }
        }

        HashSet<string>? disabledDownloads = null;
        string disabledMarkerPath = Path.Combine(game, ".disabled-downloads.txt");
        if (File.Exists(disabledMarkerPath))
        {
            try
            {
                disabledDownloads = new HashSet<string>(
                    File.ReadAllLines(disabledMarkerPath)
                        .Select(static s => s.Trim())
                        .Where(static s => s.Length > 0),
                    StringComparer.OrdinalIgnoreCase);
            }
            catch
            {
            }
        }
        if (Environment.GetEnvironmentVariable("SIMS_DISABLED_DOWNLOADS") is { Length: > 0 } envDisabled)
        {
            disabledDownloads ??= new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string token in envDisabled.Split([';', '\n', '\r'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                disabledDownloads.Add(token);
        }

        void Walk(ObjectScan scan, string folder, string? downloadsTopRoot = null)
        {
            var paths = Directory.EnumerateFileSystemEntries(folder).Order(StringComparer.OrdinalIgnoreCase).ToArray();
            var besideArchive = paths.Any(path => path.EndsWith(".far", StringComparison.OrdinalIgnoreCase) && File.Exists(path));
            foreach (var path in paths)
            {
                if (Directory.Exists(path))
                {
                    if (scan == ObjectScan.Downloads
                        && downloadsTopRoot is not null
                        && string.Equals(folder, downloadsTopRoot, StringComparison.OrdinalIgnoreCase)
                        && disabledDownloads is not null
                        && disabledDownloads.Contains(Path.GetFileName(path)))
                    {
                        continue;
                    }
                    Walk(scan, path, downloadsTopRoot);
                    continue;
                }
                if (path.EndsWith(".iff", StringComparison.OrdinalIgnoreCase)) RegisterDiskIff(scan, path, besideArchive);
                else if (path.EndsWith(".far", StringComparison.OrdinalIgnoreCase))
                {
                    var (files, bad) = GetOrParseArchiveIffs(path, out var openError);
                    if (openError is not null) { unreadable.Add((path, openError)); continue; }
                    ReplayCachedArchive(scan, path, files, bad);
                }
            }
        }

        void ScanArchive(ObjectScan scan, string path)
        {
            var (files, bad) = GetOrParseArchiveIffs(path, out var openError);
            if (openError is not null) { unreadable.Add((path, openError)); return; }
            archives.Add((scan, path));
            ReplayCachedArchive(scan, path, files, bad);
        }

        string? ResolveRootFile(string fileName) =>
            Directory.Exists(game)
                ? Directory.EnumerateFiles(game)
                    .Order(StringComparer.OrdinalIgnoreCase)
                    .FirstOrDefault(path => string.Equals(Path.GetFileName(path), fileName, StringComparison.OrdinalIgnoreCase))
                : null;

        void ScanPackage(ObjectScan scan, string[] directoryNames, string[] archiveNames)
        {
            foreach (var name in directoryNames)
                if (Resolve(game, name) is { } folder)
                {
                    folders.Add((scan, folder));
                    Walk(scan, folder);
                    return;
                }
            foreach (var name in archiveNames)
            {
                if (ResolveRootFile(name) is { } path)
                {
                    ScanArchive(scan, path);
                    return;
                }
            }
        }

        byte gameEditionMask = CharacterSearchPath.DetectEditionMask(game);
        const int livinLargeAndHousePartyMask = 0x01 | 0x02;

        if (peopleOnly)
        {
            if (people is not null && Directory.Exists(people)) { folders.Add((ObjectScan.People, people)); Walk(ObjectScan.People, people); }
            else ScanPackage(ObjectScan.People, [@"UserData\Characters", "Characters"], ["Characters.far"]);
            if (gameEditionMask > livinLargeAndHousePartyMask)
                ScanPackage(ObjectScan.NpcDate, ["TemplateNPCs"], ["TemplateNPCs.far"]);
        }
        else
        {
            ScanPackage(ObjectScan.Objects, [@"GameData\Objects", "Objects"], ["Objects.far"]);
            ScanPackage(ObjectScan.UserObjects, [@"GameData\UserObjects", "UserObjects"], ["UserObjects.far"]);
            if (people is not null && Directory.Exists(people)) { folders.Add((ObjectScan.People, people)); Walk(ObjectScan.People, people); }
            else ScanPackage(ObjectScan.People, [@"UserData\Characters", "Characters"], ["Characters.far"]);
            if (Resolve(game, "Downloads") is { } downloadFolder)
            {
                folders.Add((ObjectScan.Downloads, downloadFolder));
                Walk(ObjectScan.Downloads, downloadFolder, downloadFolder);
            }
            else if (ResolveRootFile("Downloads.far") is { } downloadsFar)
            {
                ScanArchive(ObjectScan.Downloads, downloadsFar);
            }
            else if (Directory.Exists(game) && Resolve(game, @"GameData\Objects") is null && Resolve(game, "Objects") is not null)
            {
                foreach (var folder in Directory.EnumerateDirectories(game).Order(StringComparer.OrdinalIgnoreCase))
                {
                    var name = Path.GetFileName(folder);
                    if (FlatInstallNonPackageDirectories.Contains(name) || IsExpansionFolder(name) ||
                        name.StartsWith("UserData", StringComparison.OrdinalIgnoreCase))
                        continue;
                    folders.Add((ObjectScan.Downloads, folder));
                    Walk(ObjectScan.Downloads, folder);
                }
            }
            if ((gameEditionMask & 0x01) != 0) ScanPackage(ObjectScan.LivinLarge, ["ExpansionPack", "ExpansionPack1"], ["ExpansionPack.far", "ExpansionPack1.far"]);
            if ((gameEditionMask & 0x02) != 0) ScanPackage(ObjectScan.HouseParty, ["ExpansionPack2"], ["ExpansionPack2.far"]);
            if ((gameEditionMask & 0x04) != 0) ScanPackage(ObjectScan.HotDate, ["ExpansionPack3"], ["ExpansionPack3.far"]);
            if ((gameEditionMask & 0x08) != 0) ScanPackage(ObjectScan.Vacation, ["ExpansionPack4"], ["ExpansionPack4.far"]);
            if ((gameEditionMask & 0x10) != 0) ScanPackage(ObjectScan.Deluxe, ["ExpansionPackGOLD", "Deluxe"], ["ExpansionPackGOLD.far", "Deluxe.far"]);
            if ((gameEditionMask & 0x20) != 0) ScanPackage(ObjectScan.Unleashed, ["ExpansionPack5"], ["ExpansionPack5.far"]);
            if ((gameEditionMask & 0x40) != 0) ScanPackage(ObjectScan.Superstar, ["ExpansionPack6"], ["ExpansionPack6.far"]);
            if (gameEditionMask > livinLargeAndHousePartyMask)
            {
                ScanPackage(ObjectScan.ExpansionShared, ["ExpansionShared"], ["ExpansionShared.far"]);
                ScanPackage(ObjectScan.NpcDate, ["TemplateNPCs"], ["TemplateNPCs.far"]);
            }
            ScanPackage(ObjectScan.Spellbound, ["ExpansionPack7"], ["ExpansionPack7.far"]);
            foreach (var fanExpansion in FanExpansionFolders(game))
                ScanPackage(ObjectScan.FanExpansion, [fanExpansion], []);
        }
        foreach (var (file, link) in variants)
        {
            if (ObjectVariant.Resolve(file, link, byGuid) is { } variant)
                RegisterFile(ObjectScan.Downloads, file.Source, variant);
            else unreadable.Add((file.Source, "Missing or incompatible object template"));
        }
        IffFile? uiText = null;
        foreach (var folder in new[] { Resolve(game, "GameData"), game })
        {
            if (folder is null || !Directory.Exists(folder)) continue;
            var uiTextPath = Directory.EnumerateFiles(folder)
                .FirstOrDefault(path => string.Equals(Path.GetFileName(path), "UIText.iff", StringComparison.OrdinalIgnoreCase));
            if (uiTextPath is null) continue;
            try { uiText = new IffFile(File.ReadAllBytes(uiTextPath), uiTextPath); }
            catch (ResourceFormatException error) { unreadable.Add((uiTextPath, error.Message)); }
            break;
        }
        var registry = new ObjectRegistry(entries, byGuid, folders, archives, unreadable, gameEditionMask, uiText, game,
            pins.Count > 0 ? pins.ToArray() : null);
        registry.TuningIssues.AddRange(TuningOverrideImporter.Apply(game, registry));
        return registry;
    }

    public static IReadOnlyList<string> FanExpansionFolders(string game)
    {
        if (!Directory.Exists(game)) return [];
        var folders = new List<(int Number, string Name)>();
        foreach (var folder in Directory.EnumerateDirectories(game))
        {
            var name = Path.GetFileName(folder);
            if (name.Length > "ExpansionPack".Length &&
                name.StartsWith("ExpansionPack", StringComparison.OrdinalIgnoreCase) &&
                int.TryParse(name.AsSpan("ExpansionPack".Length), System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var number) &&
                number >= 8)
                folders.Add((number, name));
        }
        return folders.OrderBy(static f => f.Number).Select(static f => f.Name).ToArray();
    }

    private static bool IsExpansionFolder(string name) =>
        name.Equals("Deluxe", StringComparison.OrdinalIgnoreCase) ||
        name.Equals("ExpansionPack", StringComparison.OrdinalIgnoreCase) ||
        name.StartsWith("ExpansionPack", StringComparison.OrdinalIgnoreCase);

    public static string? Resolve(string root, string windowsPath)
    {
        var folder = root;
        foreach (var part in windowsPath.Split('\\', StringSplitOptions.RemoveEmptyEntries))
        {
            var match = Directory.Exists(folder)
                ? Directory.EnumerateDirectories(folder).FirstOrDefault(path => string.Equals(Path.GetFileName(path), part, StringComparison.OrdinalIgnoreCase))
                : null;
            if (match is null) return null;
            folder = match;
        }
        return folder;
    }
}
