using SimsEngine.Content;
using SimsEngine.Formats;
using SimsEngine.Simulation;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Runtime.CompilerServices;

namespace SimsSimulation;

internal sealed record RemovedObject(string Guid, short ObjectId, string Name, int Refund);
internal sealed record MigratedObject(string From, string To, short ObjectId);

internal sealed record LotMigrationSummary(
    IReadOnlyList<RemovedObject> RemovedObjects,
    IReadOnlyList<MigratedObject> MigratedObjects,
    int Refund,
    IReadOnlySet<short> ResetEntityIds);

internal sealed record WorldBootstrap(
    IffFile Lot,
    SimulationWorld World,
    ObjectRegistry Registry,
    GlobalLibrary Library,
    IffFile? Global,
    string? NeighborhoodPath,
    IffFile? Neighborhood,
    ushort? ActiveFamilyChunkId,
    Family? ActiveFamily,
    LotMigrationSummary? LotMigration = null)
{
    private static readonly ConcurrentDictionary<string, Lazy<GlobalLibrary>> GlobalLibraryCache = new(StringComparer.OrdinalIgnoreCase);
    private static readonly ConcurrentDictionary<string, IffFile> GlobalSpritesCache = new(StringComparer.OrdinalIgnoreCase);
    private static readonly ConcurrentDictionary<string, CareerCatalog> CareerCache = new(StringComparer.OrdinalIgnoreCase);

    internal static GlobalLibrary GetOrLoadGlobalLibrary(string gameRoot)
    {
        var key = Path.GetFullPath(gameRoot);
        return GlobalLibraryCache.GetOrAdd(key, static root => new Lazy<GlobalLibrary>(() =>
        {
            var library = GlobalLibrary.Open(root);
            WarmSemiGlobals(library);
            return library;
        })).Value;
    }

    internal static CareerCatalog? GetOrLoadCareers(string gameRoot)
    {
        var key = Path.GetFullPath(gameRoot);
        if (CareerCache.TryGetValue(key, out var cached)) return cached;

        var loaded = SimCareerCatalog.Load(gameRoot);
        if (loaded is not null) CareerCache.TryAdd(key, loaded);
        return loaded;
    }

    private const short LastMaxisCareer = 21;

    private static void RetireMissingCareers(SimulationWorld world)
    {
        if (world.CareerHost is not { } careers) return;
        foreach (var person in world.WalkOrder.OfType<XPerson>())
        {
            if (person[PersonData.JobType] <= LastMaxisCareer || careers.CareerExists(person[PersonData.JobType])) continue;
            short[] fields = [(short)PersonData.JobType, (short)PersonData.JobPromotionLevel, (short)PersonData.JobPerformance];
            foreach (var field in fields) person.PersonData[field] = 0;
            if (world.Neighbors.TryGetValue(person[PersonData.NeighborId], out var neighbor))
                foreach (var field in fields) neighbor.PersonData[field] = 0;
        }
    }

    private static void WarmSemiGlobals(GlobalLibrary library)
    {
        if (library.Folder is null || !Directory.Exists(library.Folder)) return;
        foreach (var path in Directory.EnumerateFiles(library.Folder).Order(StringComparer.OrdinalIgnoreCase))
        {
            if (path.EndsWith(".far", StringComparison.OrdinalIgnoreCase))
            {
                var archive = FarArchive.Open(path);
                foreach (var entry in archive.Entries)
                {
                    var name = Path.GetFileName(entry.Name.Replace('\\', '/'));
                    if (name.EndsWith(".iff", StringComparison.OrdinalIgnoreCase))
                        _ = library.Load(name);
                }
            }
            else if (path.EndsWith(".iff", StringComparison.OrdinalIgnoreCase))
            {
                _ = library.Load(Path.GetFileName(path));
            }
        }
    }

    public static WorldBootstrap Load(string gameRoot, string lotPath, byte language = 1,
        Func<bool>? isPaused = null, int? lotKey = null, string? peopleFolder = null, bool autonomyForced = false,
        ushort? activeFamilyChunkId = null, string? userDataPath = null, IffFile? preloadedLot = null,
        Func<XPerson, XObject, short, string, float, float>? scoreAutonomy = null,
        IReadOnlyDictionary<uint, uint>? objectMigrations = null, bool stripMissingObjects = false,
        ObjectRegistry? existingRegistry = null,
        IffFile? preloadedNeighborhood = null,
        Func<XPerson, bool>? directsAutonomy = null,
        Func<AutonomySelectionContext, IReadOnlyList<AutonomyCandidateSnapshot>, int?>? selectAutonomy = null,
        bool configureGrid = true)
    {
        var profile = Environment.GetEnvironmentVariable("SIMS_PROFILE") is not null;
        var stageStarted = Stopwatch.GetTimestamp();
        void Mark(string stage)
        {
            if (!profile) return;
            Console.Error.WriteLine($"Native load: {stage} {Stopwatch.GetElapsedTime(stageStarted).TotalMilliseconds:F0} ms");
            stageStarted = Stopwatch.GetTimestamp();
        }

        var fullLotPath = Path.GetFullPath(lotPath);
        var userData = userDataPath is null
            ? Path.GetDirectoryName(Path.GetDirectoryName(fullLotPath))
                ?? throw new InvalidDataException($"Cannot locate profile UserData for {lotPath}.")
            : Path.GetFullPath(userDataPath);
        var registry = existingRegistry ?? ObjectRegistry.Scan(gameRoot, peopleFolder ?? Path.Combine(userData, "Characters"));
        Mark($"object registry scan ({registry.Entries.Count} entries)");
        var library = GetOrLoadGlobalLibrary(gameRoot);
        Mark("global library open");
        var lot = preloadedLot ?? IffFile.Open(fullLotPath);
        var remappedByTypeIndex = new Dictionary<short, (uint From, uint To)>();
        if (objectMigrations is { Count: > 0 } && lot.OfType(ResourceType.Parse("objt")).FirstOrDefault() is { } objtChunk)
        {
            var table = ObjectTypeTable.Read(lot, objtChunk);
            var updatedEntries = new List<ObjectTypeEntry>(table.Entries.Count);
            foreach (var entry in table.Entries)
            {
                if (objectMigrations.TryGetValue(entry.Guid, out var toGuid) && registry.Find(toGuid) is not null)
                {
                    remappedByTypeIndex[entry.TypeIndex] = (entry.Guid, toGuid);
                    updatedEntries.Add(entry with { Guid = toGuid, TreeValue0 = uint.MaxValue, TreeValue1 = uint.MaxValue });
                }
                else
                {
                    updatedEntries.Add(entry);
                }
            }
            if (remappedByTypeIndex.Count > 0)
            {
                var body = objtChunk.Data.Span;
                var swap = body.Length > 0 && body[0] != 0;
                var tag = body.Length >= 12 ? System.Text.Encoding.ASCII.GetString(body[8..12]) : "tjbo";
                lot = lot.WithChunkDataResized(objtChunk.Type, objtChunk.Id, table.Write(swap, tag, updatedEntries));
            }
        }
        Mark("lot file read");
        var neighborhoodPath = Path.Combine(userData, "Neighborhood.iff");
        if (!File.Exists(neighborhoodPath)) neighborhoodPath = Path.Combine(userData, "UserData", "Neighborhood.iff");
        var neighborhood = preloadedNeighborhood ?? (File.Exists(neighborhoodPath) ? IffFile.Open(neighborhoodPath) : null);
        Mark("neighborhood read");
        // Open World: the lot is loaded into the middle of a larger grid (LotGrid); saving takes it back out.
        var gridHouse = lotKey ?? ParseHouseNumber(fullLotPath);
        // A neighbor lot opened beside the open one (Open World) keeps its own saved grid: the shared grid is left alone.
        if (configureGrid)
        {
            if (gridHouse > 0 && gridHouse != 99) global::SimsEngine.World.LotGrid.ConfigureForLot();
            else global::SimsEngine.World.LotGrid.Reset();
        }
        lot = global::SimsEngine.World.LotGridAdapter.Expand(lot);
        var world = SavedLotObjectLoader.Load(lot, registry, library, language, neighborhood,
            global::SimsEngine.World.LotGrid.Origin);
        world[SimulationGlobal.CurrentLanguage] = world.Language;
        world.GlobalSprites = LoadGlobalSprites(gameRoot);
        if (registry.Find(0xB6C90029) is { } magicMaster)
        {
            var spellRows = magicMaster.File.Find(ResourceType.Str, 15);
            if (spellRows is not null)
            {
                world.MagicMasterSpellItemIds = StringTable.Read(magicMaster.File, spellRows).ForLanguage(language)
                    .Skip(1)
                    .Select(value => short.TryParse(value, System.Globalization.NumberStyles.Integer,
                        System.Globalization.CultureInfo.InvariantCulture, out var itemId) ? (short?)itemId : null)
                    .Where(itemId => itemId is not null)
                    .Select(itemId => itemId!.Value)
                    .ToArray();
            }
        }
        Mark("world restore");
        world.CareerHost = GetOrLoadCareers(gameRoot);
        RetireMissingCareers(world);
        SavedLotObjectLoader.RepairLegacyMissingMotiveChanges(world);
        Mark("career catalog load");
        Neighborhoods.LoadScriptVariables(world, neighborhood, neighborhoodPath);
        var house = lotKey ?? ParseHouseNumber(fullLotPath);
        world.ActiveLotNumber = house;
        var isNonResidentialLot =
            (house > 0 && Neighborhoods.IsCommunityLot(userData, checked((short)house))) ||
            house is (>= 21 and <= 31) or (>= 40 and <= 49) or (>= 81 and <= 89) or (>= 93 and <= 99);
        if (house > 0 && !isNonResidentialLot) world.ResidentialStrayFamily = NeighborhoodEdits.StrayFamilyId;
        var savedCurrentFamily = unchecked((ushort)world[SimulationGlobal.CurrentFamily]);
        var familyId = world.WalkOrder.OfType<XPerson>()
            .Select(person => unchecked((ushort)person[PersonData.FamilyNumber]))
            .FirstOrDefault(id => id != 0 && id != NeighborhoodEdits.StrayFamilyId);
        (ushort ChunkId, Family Family)? active = null;
        if (neighborhood is not null)
        {
            var records = neighborhood.OfType(ResourceType.Parse("FAMI"))
                .Where(chunk => chunk.Id != 0)
                .Select(chunk => (chunk.Id, Family: Family.Read(neighborhood, chunk))).ToArray();
            // FAMI chunk 0 is a neighborhood sentinel. On residential lots, resident FAMI takes precedence
            // over WalkOrder so visiting neighbors do not hijack the active household.
            active = activeFamilyChunkId is { } requestedFamilyId && requestedFamilyId != 0 &&
                records.FirstOrDefault(record => record.Id == requestedFamilyId) is var requested && requested.Family is not null
                ? requested
                : house != 0 && !isNonResidentialLot &&
                  records.FirstOrDefault(record => record.Family.HouseNumber == house && (record.Family.Flags & 1) != 0) is var byHouse &&
                  byHouse.Family is not null
                ? byHouse
                : house != 0 && !isNonResidentialLot &&
                  records.FirstOrDefault(record => record.Family.HouseNumber == house) is var byAnyHouse &&
                  byAnyHouse.Family is not null
                ? byAnyHouse
                : (house == 0 || isNonResidentialLot) &&
                  savedCurrentFamily != 0 &&
                  savedCurrentFamily != NeighborhoodEdits.StrayFamilyId &&
                  world.WalkOrder.OfType<XPerson>().Any(p => unchecked((ushort)p[PersonData.FamilyNumber]) == savedCurrentFamily) &&
                  records.FirstOrDefault(record => record.Id == savedCurrentFamily) is var bySaved &&
                  bySaved.Family is not null
                ? bySaved
                : familyId != 0 &&
                  records.FirstOrDefault(record => record.Id == familyId) is var byFamily &&
                  byFamily.Family is not null &&
                  (house == 0 || isNonResidentialLot || byFamily.Family.HouseNumber == 0)
                ? byFamily
                : null;
        }
        var activeFamily = active?.Family;
        var homeFamily = unchecked((short)(active?.ChunkId ?? (neighborhood is null ? familyId : (ushort)0)));
        // NGBH slot 2 stores active house number so visitor generators reject current household members.
        if (activeFamily is not null) world.NeighborhoodData[2] = checked((short)house);
        world.FamilyBudget = new FamilyBudget(world, activeFamily, active?.ChunkId);
        world.NeighborhoodFamilies = new NeighborhoodFamilies(world, neighborhood, active?.ChunkId);
        SyncFamilyBridgeState(world, activeFamily, active?.ChunkId);
        WireNeighborhoodDelegates(world, () => neighborhood);
        world.LiveLotValuationProvider ??= () => world.SavedSimulationState is { } s ? (s.Field0xA0, s.Field0xA4) : (0, 0);
        if (activeFamily is not null)
            world.NeighborInteractionManagerTypeKeys.AddRange(activeFamily.Members.Select(guid => unchecked((int)guid)));
        world.MenuTextSources = MenuTextSources.Load(world, gameRoot, language, neighborhood);
        world.StateClasses.AddRange(Neighborhoods.StateClasses(userData));
        world[SimulationGlobal.CurrentFamily] = homeFamily;
        world[SimulationGlobal.CurrentHouse] = checked((short)house);
        world.NeighborInteractionGlobalStateValue = checked((short)house);
        var savedSelectedId = world[SimulationGlobal.SelectedPersonID];
        if (savedSelectedId == 0 || world.ObjectById(savedSelectedId) is not XPerson)
        {
            var defaultPerson = world.WalkOrder.OfType<XPerson>()
                .FirstOrDefault(p => p[PersonData.PersonType] == 0 && (homeFamily == 0 || p[PersonData.FamilyNumber] == homeFamily));
            world[SimulationGlobal.SelectedPersonID] = defaultPerson?.Id ?? 0;
        }
        if (activeFamily is null && (isNonResidentialLot || !HasResidentHouseholdSim(world)))
            world[SimulationGlobal.SimlessBuildMode] = 1;
        world.RefreshNeighborInteractionManager();
        AvatarAnimations.Populate(world, library.Global, gameRoot, userData, registry);
        world.LocomotionStrideResolver = (person, animationName) =>
            AvatarSceneGeometry.For(gameRoot, registry).LocomotionStrides(person, animationName);
        world.AnchorBoneWorldResolver = (person, boneName) =>
            AvatarSceneGeometry.For(gameRoot, registry).ResolveAnchorBoneAvatarPosition(person, boneName);
        Mark("avatar animation catalog");
        world.AutonomyForced = autonomyForced;
        if (library.Global is { } global)
            world.AutonomyHost = new AutonomyHost(world, global, house, isPaused ?? (() => false),
                scoreAutonomy, directsAutonomy, selectAutonomy);
        LotMigrationSummary? lotMigration = null;
        if (remappedByTypeIndex.Count > 0 || stripMissingObjects)
        {
            var (removed, migrated, refund, resetIds) = world.ApplyPackObjectMigration(registry, remappedByTypeIndex, stripMissingObjects);
            lotMigration = new LotMigrationSummary(
                removed.Select(r => new RemovedObject(r.Guid, r.ObjectId, r.Name, r.Refund)).ToArray(),
                migrated.Select(m => new MigratedObject(m.From, m.To, m.ObjectId)).ToArray(),
                refund,
                resetIds);
        }
        // Ordering invariant: ResetObjectsWithChangedCode trees read CareerHost, neighborhood, and AutonomyHost.
        world.ResetObjectsWithChangedCode();
        TutorialEvents.EnsureController(world);
        world.RunWithDeferredSounds(ExpansionBootstrap.RunSavedObjectLoadEntries);
        ExpansionBootstrap.EnsureGlobalSimObjects(world, registry);
        ExpansionBootstrap.EnsureSpellboundController(world, userData, house, activeFamily);
        ExpansionBootstrap.EnsurePhonePlugins(world);
        Mark("host setup");
        return new WorldBootstrap(lot, world, registry, library, library.Global, neighborhoodPath, neighborhood,
            active?.ChunkId, activeFamily, lotMigration);
    }

    internal static bool HasResidentHouseholdSim(SimulationWorld world) =>
        world.WalkOrder.OfType<XPerson>().Any(p => p[PersonData.FamilyNumber] > 0 && p[PersonData.FamilyNumber] != NeighborhoodEdits.StrayFamilyId);

    internal static void SyncFamilyBridgeState(SimulationWorld world, Family? activeFamily, ushort? activeChunkId)
    {
        var familyNumber = activeFamily is not null
            ? unchecked((short)(activeChunkId is { } chunkId && chunkId != 0 ? chunkId : activeFamily.FamilyNumber))
            : (short?)null;
        var soloRestricted = world.FamilyBudget is FamilyBudget { RestrictedActivePersonKeys.Count: > 0 };
        world.StoredSlotPersonId = soloRestricted ? null : familyNumber;
        world.LotUpkeepManagerPresent = activeFamily is not null;
        world.GlobalPerson.LotUpkeepMatchWord22 = familyNumber ?? 0;
    }

    internal static void WireNeighborhoodDelegates(SimulationWorld world, Func<IffFile?> getNeighborhood)
    {
        world.TryLookupFamilyValuation = (short familyNumber, out int houseNumber, out int budget, out int value) =>
        {
            houseNumber = 0;
            budget = 0;
            value = 0;
            if (familyNumber == 0) return false;
            var fb = world.FamilyBudget as FamilyBudget;
            if (fb?.ActiveFamily is { } active && active.FamilyNumber == familyNumber)
            {
                houseNumber = active.HouseNumber;
                budget = active.Budget;
                value = active.Value;
                return true;
            }
            var nf = world.NeighborhoodFamilies as NeighborhoodFamilies;
            if (nf is not null)
            {
                foreach (var (chunkId, changed) in nf.Changed)
                {
                    if (fb?.FamilyChunkId == chunkId) continue;
                    if (changed.FamilyNumber == familyNumber)
                    {
                        houseNumber = changed.HouseNumber;
                        budget = changed.Budget;
                        value = changed.Value;
                        return true;
                    }
                }
            }
            var ngh = getNeighborhood();
            if (ngh is null) return false;
            var famiType = ResourceType.Parse("FAMI");
            foreach (var chunk in ngh.OfType(famiType))
            {
                if (chunk.Id == 0) continue;
                if (fb?.FamilyChunkId == chunk.Id) continue;
                if (nf?.Changed.ContainsKey(chunk.Id) == true) continue;
                var fam = Family.Read(ngh, chunk);
                if (fam.FamilyNumber == familyNumber)
                {
                    houseNumber = fam.HouseNumber;
                    budget = fam.Budget;
                    value = fam.Value;
                    return true;
                }
            }
            return false;
        };

        world.OccupiedVacationHousesProvider = () =>
        {
            var occupied = new HashSet<int>();
            var fb = world.FamilyBudget as FamilyBudget;
            var nf = world.NeighborhoodFamilies as NeighborhoodFamilies;
            if (fb?.ActiveFamily is { } active && active.Field0x13C is >= 40 and <= 48)
                occupied.Add(active.Field0x13C);
            if (nf is not null)
            {
                foreach (var (chunkId, changed) in nf.Changed)
                {
                    if (fb?.FamilyChunkId == chunkId) continue;
                    if (changed.Field0x13C is >= 40 and <= 48) occupied.Add(changed.Field0x13C);
                }
            }
            var ngh = getNeighborhood();
            if (ngh is not null)
            {
                foreach (var chunk in ngh.OfType(ResourceType.Parse("FAMI")))
                {
                    if (chunk.Id == 0) continue;
                    if (fb?.FamilyChunkId == chunk.Id) continue;
                    if (nf?.Changed.ContainsKey(chunk.Id) == true) continue;
                    var fam = Family.Read(ngh, chunk);
                    if (fam.Field0x13C is >= 40 and <= 48) occupied.Add(fam.Field0x13C);
                }
            }
            return occupied.ToArray();
        };

        world.TryLookupActiveFamilyUpkeep = (out short familyNumber, out bool hasMembers, out IReadOnlyList<short> minResources) =>
        {
            familyNumber = 0;
            hasMembers = false;
            minResources = Array.Empty<short>();
            if (world.FamilyBudget is not FamilyBudget { ActiveFamily: { } active } fb)
                return false;
            if (active.Version <= 8 || active.Field0x14E.Count != 6)
                return false;
            familyNumber = unchecked((short)(active.FamilyNumber != 0 ? active.FamilyNumber : (fb.FamilyChunkId ?? 0)));
            hasMembers = active.Members.Count > 0;
            minResources = active.Field0x14E;
            return true;
        };
    }

    private static int ParseHouseNumber(string path)
    {
        var name = Path.GetFileNameWithoutExtension(path);
        return name.StartsWith("House", StringComparison.OrdinalIgnoreCase) &&
               int.TryParse(name.AsSpan(5), out var house) ? house : 0;
    }

    private static IffFile? LoadGlobalSprites(string gameRoot)
    {
        var key = Path.GetFullPath(gameRoot);
        if (GlobalSpritesCache.TryGetValue(key, out var cached)) return cached;

        var loaded = ReadGlobalSprites(gameRoot);
        if (loaded is not null) GlobalSpritesCache.TryAdd(key, loaded);
        return loaded;
    }

    private static IffFile? ReadGlobalSprites(string gameRoot)
    {
        var dataFolder = Directory.Exists(gameRoot)
            ? Directory.EnumerateDirectories(gameRoot).FirstOrDefault(path =>
                string.Equals(Path.GetFileName(path), "GameData", StringComparison.OrdinalIgnoreCase))
            : null;
        foreach (var folder in new[] { dataFolder, gameRoot }.Where(path => path is not null))
        {
            var path = Directory.EnumerateFiles(folder!).FirstOrDefault(file =>
                string.Equals(Path.GetFileName(file), "Sprites.iff", StringComparison.OrdinalIgnoreCase));
            if (path is not null) return IffFile.Open(path);
        }
        return null;
    }
}

public static class ExpansionBootstrap
{
    public const int SpellboundControllerGuid = unchecked((int)0x994F1DEC);
    public const int MagicStarterKitGuid = 0x197CDB3C;
    private const int VillageControllerGuid = unchecked((int)0xDDEBF1B8);
    private const int VillageNpcControllerGuid = unchecked((int)0xC2F1EBCE);
    private const int NeighborhoodPedMarkerGuid = unchecked((int)0x3F79F92C);
    private const int VisitorTrolleyGuid = 0x5DA82330;
    internal const int HelpSystemGuid = unchecked((int)0x8963D7C1);
    private const int DowntownHelpSystemGuid = unchecked((int)0xF9EDB066);
    private const int MagicHelpSystemGuid = unchecked((int)0xD557147B);
    private const int StudioTownHelpSystemGuid = unchecked((int)0x96149594);
    private const int NeighborhoodHelpSystemGuid = 0x69347D77;
    private const int VacationHelpSystemGuid = 0x48EEAD1C;
    private const int HelpSystemLotLoadedAttribute = 26;

    private static bool IsExpansionHelpSystemController(int guid) =>
        guid is DowntownHelpSystemGuid
            or MagicHelpSystemGuid
            or StudioTownHelpSystemGuid
            or NeighborhoodHelpSystemGuid
            or VacationHelpSystemGuid;

    public static readonly int[] ExpansionPhonePluginGuids =
    [
        unchecked((int)0xA6F31853),
        unchecked((int)0xABA9DF4A),
        unchecked((int)0xEAA79D86),
        unchecked((int)0xC61F8102),
        unchecked((int)0x99197314),
    ];

    private sealed record GlobalSimObjectsCache(int EntryCount, ObjectEntry[] Entries);
    private static readonly ConditionalWeakTable<ObjectRegistry, GlobalSimObjectsCache> GlobalSimObjectsByRegistry = new();

    private static ObjectEntry[] GetGlobalSimObjects(ObjectRegistry registry)
    {
        if (GlobalSimObjectsByRegistry.TryGetValue(registry, out var cached) &&
            cached.EntryCount == registry.Entries.Count)
        {
            return cached.Entries;
        }

        var filtered = registry.Entries
            .Where(entry =>
                entry.Definition[ObjdField.Disabled] == 0 &&
                entry.Definition[ObjdField.Type] is 7 or 12 &&
                entry.Definition[ObjdField.IsGlobalSimObject] != 0 &&
                (entry.Definition[ObjdField.MasterId] == 0 || entry.Definition[ObjdField.SubIndex] == ushort.MaxValue))
            .ToArray();
        GlobalSimObjectsByRegistry.AddOrUpdate(registry, new GlobalSimObjectsCache(registry.Entries.Count, filtered));
        return filtered;
    }

    public static void RunSavedObjectLoadEntries(SimulationWorld world)
    {
        foreach (var item in world.WalkOrder.ToArray())
        {
            if (!world.WalkOrder.Contains(item)) continue;
            try
            {
                RunLoadEntry(world, item);
            }
            catch (SimulationException error)
            {
                Console.Error.WriteLine($"Native load: load entry failed for 0x{unchecked((uint)(item.TypeRecord?.Key ?? 0)):X8} (object {item.Id}): {error.Message}");
            }
        }
    }

    private static void RunLoadEntry(SimulationWorld world, XObject item)
    {
        var guid = item.TypeRecord?.Key ?? 0;
        if (guid == HelpSystemGuid || !SimulationWorld.HasFunction(item, 2)) return;
        world.RunFunctionToCompletion(item, 2);
        // BHAV 4157 wakes Idle(30/100) for lot entry, but also sets MyAttribute[26]=1 so pre-EP6 controllers re-fire after Idle(20000).
        if (IsExpansionHelpSystemController(guid) && item.Attributes.Length > HelpSystemLotLoadedAttribute)
            item.Attributes[HelpSystemLotLoadedAttribute] = 0;
    }

    public static void EnsureGlobalSimObjects(SimulationWorld world, ObjectRegistry registry)
    {
        PruneCommunityOnlyObjectsOnNonCommunityLot(world);

        if (world.ObjectFactory is null ||
            world[SimulationGlobal.IsTutorialHouseNoYes] != 0 ||
            world.ActiveLotNumber == 7) return;

        foreach (var entry in GetGlobalSimObjects(registry))
        {
            var masterId = entry.Definition[ObjdField.MasterId];

            var guid = unchecked((int)entry.Guid);
            var existing = world.WalkOrder.Where(item => item.TypeRecord?.Key == guid).ToArray();
            if (existing.Length > 1)
            {
                for (var i = 1; i < existing.Length; i++)
                    world.Remove(existing[i].Id);
            }
            if (existing.Length > 0) continue;

            XObject? instance = null;
            try
            {
                if (masterId != 0 && world.ObjectGroupFactory is not null)
                {
                    _ = world.ObjectGroupFactory(guid);
                    continue;
                }

                instance = world.ObjectFactory(guid);
                if (instance is null) continue;
                if (!world.WalkOrder.Contains(instance)) world.Add(instance);
                world.InitializeCreatedObject(instance);
                RunLoadEntry(world, instance);
            }
            catch (Exception error) when (error is ResourceFormatException or InvalidDataException or NotSupportedException or ArgumentException)
            {
                if (instance is not null)
                    world.Remove(instance.Id);
                Console.Error.WriteLine($"Native load: skipping incompatible global object {entry.Chunk.Label} (0x{entry.Guid:X8}) in {entry.File.Source}: {error.Message}");
            }
        }
        if (world.PendingRemovals.Count > 0)
        {
            foreach (var id in world.PendingRemovals.Distinct().ToArray())
                world.KillObject(id);
            world.PendingRemovals.Clear();
        }
    }

    private static void PruneCommunityOnlyObjectsOnNonCommunityLot(SimulationWorld world)
    {
        var lotNumber = checked((short)world.ActiveLotNumber);
        if (lotNumber <= 0 || world.StateClass(lotNumber) == 2 || lotNumber is >= 93 and <= 98)
            return;

        var staleIds = new List<short>();
        foreach (var item in world.WalkOrder)
        {
            var key = item.TypeRecord?.Key ?? 0;
            if (key is VillageControllerGuid or VillageNpcControllerGuid or NeighborhoodPedMarkerGuid or VisitorTrolleyGuid)
                staleIds.Add(item.Id);
        }
        foreach (var id in staleIds)
            world.KillObject(id);
    }

    public static XObject? EnsureSpellboundController(SimulationWorld world, string userData, int house, Family? activeFamily)
    {
        if (activeFamily is null || house <= 0) return null;
        if (Neighborhoods.IsCommunityLot(userData, checked((short)house))) return null;

        if (world.WalkOrder.Any(item => item.TypeRecord?.Key == SpellboundControllerGuid ||
                                        item.TypeRecord?.Key == MagicStarterKitGuid))
        {
            return null;
        }

        var controller = world.ObjectFactory?.Invoke(SpellboundControllerGuid);
        if (controller is null) return null;

        world.Add(controller);
        world.InitializeCreatedObject(controller);
        return controller;
    }

    // Expansion phone BHAVs discover phone plugins via SetToNext mode 6 (Category == 1).
    public static void EnsurePhonePlugins(SimulationWorld world)
    {
        if (world.ObjectFactory is null) return;

        foreach (var guid in ExpansionPhonePluginGuids)
        {
            if (world.WalkOrder.Any(item => item.TypeRecord?.Key == guid)) continue;

            var plugin = world.ObjectFactory.Invoke(guid);
            if (plugin is null) continue;

            world.Add(plugin);
            world.InitializeCreatedObject(plugin);
            plugin[ObjectData.Category] = 1;
        }
    }
}
