using System.Buffers.Binary;
using SimsEngine.Content;
using SimsEngine.Formats;
using SimsEngine.Simulation;

namespace SimsSimulation;

internal static class NeighborhoodPopulation
{
    private static readonly ResourceType Fami = ResourceType.Parse("FAMI");
    private static readonly ResourceType Fams = ResourceType.Parse("FAMs");
    private static readonly ResourceType Nbrs = ResourceType.Parse("NBRS");

    internal static bool IsVisitorFamily(int number) =>
        number is 2000 or >= 3000 and <= 3009 or 4000 or 5000 or 5500 or 6000;

    internal static int NextFamilyNumber(IEnumerable<Family> families)
    {
        var used = families.Select(f => f.FamilyNumber).ToHashSet();
        int number = used.Where(n => n is > 0 and < 2000).DefaultIfEmpty().Max() + 1;
        while (IsVisitorFamily(number) || used.Contains(number)) number++;
        return number;
    }

    private sealed record Group(ushort Id, int Expansion, int Type, ushort Names, int Count, ushort Title, int TitleIndex);
    private static readonly Group[] Groups =
    [
        new(2000, 3, 0x200, 150, 30, 211, 0),
        .. Enumerable.Range(3000, 10).Select(n => new Group((ushort)n, 4, 0x200, 161, 0, 160, -1)),
        new(5000, 6, 0x800, 165, 12, 271, 0),
        new(5500, 6, 0x200, 167, 18, 271, 9),
        new(6000, 7, 0x1000, 181, 30, 272, 9)
    ];

    internal static void Ensure(string profile, string userPath, string game, byte language)
    {
        AtomicSaveCommitter.RecoverIfNeeded(profile);
        try
        {
            if (Directory.Exists(Path.Combine(game, "ExpansionPack5")))
            {
                ObjectRegistry? registry = null;
                SeedHouseholds(userPath, game, language, ref registry);
                NeighborhoodEdits.SeedStraysIfNeeded(userPath, game, ref registry, language);
            }
            int created = Populate(userPath, game, language);
            if (created > 0) Console.Error.WriteLine($"Plumbob Engine: added {created} expansion visitors.");
        }
        catch (Exception error) when (error is InvalidDataException or ResourceFormatException or IOException or
            InvalidOperationException or ArgumentException or UnauthorizedAccessException or OverflowException or FormatException)
        {
            Console.Error.WriteLine($"Plumbob Engine: could not add expansion visitors. {error.Message}");
        }
    }

    private static void SeedHouseholds(string userPath, string game, byte language, ref ObjectRegistry? registry)
    {
        var patch = Path.Combine(userPath, "Patch");
        var templates = Path.Combine(game, "TemplateFamilyUnleashed");
        if (!Directory.Exists(patch) || !Directory.Exists(templates) || Neighborhoods.CustomMap(userPath) != null) return;
        var path = Path.Combine(userPath, "Neighborhood.iff");
        var town = IffFile.Open(path);
        var occupied = town.OfType(Fami).Where(c => c.Id != 0).Select(c => Family.Read(town, c).HouseNumber).ToHashSet();
        var names = NeighborhoodExport.ReadFamilyStrings(town, 1).Values.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var zoning = NeighborhoodExport.ReadZoningDictionary(userPath, game);
        foreach (var template in Directory.EnumerateFiles(templates).Order(StringComparer.OrdinalIgnoreCase))
        {
            if (!Path.GetExtension(template).Equals(".fam", StringComparison.OrdinalIgnoreCase)) continue;
            var copy = Path.Combine(patch, Path.GetFileName(template));
            if (!MatchesOriginal(copy, template)) continue;
            var source = IffFile.Open(template);
            var chunk = source.OfType(Fami).FirstOrDefault();
            if (chunk is null || chunk.Id == 0) continue;
            int house = Family.Read(source, chunk).HouseNumber;
            if (house is <= 0 or >= 100 || occupied.Contains(house) || zoning.GetValueOrDefault((short)house, (short)-1) != 0 ||
                NeighborhoodExport.ReadFamilyStrings(source, 1).Values.Any(names.Contains)) continue;
            string file = $"House{house:D2}.iff";
            string lot = Path.Combine(userPath, "Houses", file);
            if (File.Exists(lot + ".runtime.json") || !MatchesOriginal(lot, Path.Combine(game, "TemplateCommunity", file))) continue;
            NeighborhoodEdits.ImportFile(copy, userPath, game, ref registry, language);
            occupied.Add(house);
        }
    }

    private static bool MatchesOriginal(string copy, string original) =>
        File.Exists(copy) && File.Exists(original) && (File.GetAttributes(copy) & FileAttributes.ReparsePoint) == 0 &&
        new FileInfo(copy).Length == new FileInfo(original).Length && File.ReadAllBytes(copy).AsSpan().SequenceEqual(File.ReadAllBytes(original));

    internal static int Populate(string userPath, string game, byte language)
    {
        if (Path.GetFullPath(userPath).StartsWith(Path.TrimEndingDirectorySeparator(Path.GetFullPath(game)) + Path.DirectorySeparatorChar,
            StringComparison.OrdinalIgnoreCase)) return 0;
        string path = Path.Combine(userPath, "Neighborhood.iff");
        string livePath = Path.Combine(game, "GameData", "Live.iff");
        if (!File.Exists(path) || !File.Exists(livePath) || !Directory.Exists(Path.Combine(game, "TemplateNPCs"))) return 0;
        var town = IffFile.Open(path);
        if (town.OfType(Nbrs).FirstOrDefault() is not { } roster) return 0;
        var missing = Groups.Where(g => town.Find(Fami, g.Id) == null &&
            Directory.Exists(Path.Combine(game, $"ExpansionPack{g.Expansion}"))).ToArray();
        if (missing.Length == 0) return 0;
        var saved = Neighbors.ReadRecoveringSupportedPrefix(town, roster);
        if (!saved.IsComplete) return 0;
        var families = town.OfType(Fami).Select(c => Family.Read(town, c)).ToArray();
        var characters = Path.Combine(userPath, "Characters");
        var registry = ObjectRegistry.ScanPeopleOnly(game, characters);
        var templates = registry.Entries.Where(e => e.Scan == ObjectScan.NpcDate)
            .ToLookup(e => (int)e.Definition[ObjdField.Type]);
        var specials = templates[0x400].OrderBy(_ => Random.Shared.Next()).ToList();
        var live = IffFile.Open(livePath);
        var ui = IffFile.Open(Path.Combine(game, "GameData", "UIText.iff"));
        var neighbors = saved.Entries.ToList();
        var guids = neighbors.Select(n => n.Guid).Concat(families.SelectMany(f => f.Members)).ToHashSet();
        var used = neighbors.SelectMany(n => new[] { n.Slot + 1, n.NeighborId }).ToHashSet();
        var writes = new List<AtomicSaveCommitter.StagedWrite>();
        int fileNumber = 1, id = 1;
        var names = new Dictionary<ushort, Queue<string>>();
        var catalogs = new Dictionary<(bool Female, bool Child, string Skin), AppearanceCatalog>();
        var fame = Path.Combine(game, "GameData", "fame.iff");
        var thresholds = missing.Any(g => g.Id == 5000) && File.Exists(fame)
            ? FameTuning.Read(fame).FameStarThresholds : FamePromotionChecks.DefaultFameStarThresholds;

        string NextName(ushort table)
        {
            if (!names.TryGetValue(table, out var queue) || queue.Count == 0)
            {
                var chunk = live.Find(ResourceType.Str, table) ?? throw new InvalidDataException($"Missing name list {table}.");
                queue = new(StringTable.CachedLanguage(live, chunk, language).Where(s => !string.IsNullOrWhiteSpace(s))
                    .Distinct().OrderBy(_ => Random.Shared.Next()));
                names[table] = queue;
            }
            return queue.Count > 0 ? queue.Dequeue() : throw new InvalidDataException($"Empty name list {table}.");
        }

        foreach (var group in missing)
        {
            if (families.Any(f => f.FamilyNumber == group.Id) || templates[group.Type].FirstOrDefault() is not { } generic)
                continue;
            bool tourist = group.Expansion == 4;
            string title = tourist ? NextName(group.Title) : ui.Find(ResourceType.Str, group.Title) is { } label
                ? StringTable.Read(ui, label).GetString(group.TitleIndex, language) : "";
            int parents = tourist && Random.Shared.Next(100) < 60 ? 2 : 1;
            int count = tourist ? parents + Random.Shared.Next(1, 3) : group.Count;
            var members = new List<uint>(count);
            for (int i = 0; i < count; i++)
            {
                bool child = tourist && i >= parents;
                bool female = group.Id switch
                {
                    5000 or 5500 => i < 7,
                    6000 => i < 16,
                    _ => tourist && parents == 2 && !child ? i == 1 : Random.Shared.Next(2) == 1
                };
                string skin = Random.Shared.Next(3) switch { 0 => "lgt", 1 => "med", _ => "drk" };
                bool special = group.Id == 2000 && specials.Count > 0 && (i < 10 || Random.Shared.Next(5) == 0);
                var template = special ? specials[^1] : generic;
                if (special) specials.RemoveAt(specials.Count - 1);
                var file = template.File;
                var body = file.Find(ResourceType.Str, 200) ?? throw new InvalidDataException("Missing visitor appearance.");
                var table = StringTable.Read(file, body);
                string name;
                if (special)
                {
                    female = table.GetString(12, 1).Equals("female", StringComparison.OrdinalIgnoreCase);
                    skin = table.GetString(14, 1).ToLowerInvariant();
                    name = template.CatalogString(0, language) ?? NextName((ushort)(group.Names + (female ? 1 : 0)));
                }
                else
                {
                    name = NextName((ushort)(group.Names + (female ? 1 : 0) + (child ? 2 : 0)));
                    if (!catalogs.TryGetValue((female, child, skin), out var catalog))
                        catalogs[(female, child, skin)] = catalog = HouseholdAppearance.Catalog(game, registry,
                            female ? "f" : "m", child ? "child" : "adult", skin);
                    var head = catalog.Heads[Random.Shared.Next(catalog.Heads.Length)];
                    var outfit = catalog.Bodies[Random.Shared.Next(catalog.Bodies.Length)];
                    var strings = HouseholdAppearance.BuildCharacterBodyStrings(table, game, registry, child, female, outfit.Id, head.Id, skin, catalog);
                    file = file.WithChunkDataResized(body.Type, body.Id, strings);
                    table = StringTable.Read(file, file.Find(body.Type, body.Id)!);
                    file = file.WithAddedOrReplacedChunk(ResourceType.Ctss, 2000, StringTable.CreateLanguageValues([name, ""], language));
                }
                uint guid;
                do guid = (uint)Random.Shared.NextInt64(1, 1L << 32);
                while (registry.Find(guid) != null || !guids.Add(guid));
                var objd = template.Chunk.Data.ToArray();
                BinaryPrimitives.WriteUInt16LittleEndian(objd.AsSpan(2 * (int)ObjdField.Type), 2);
                BinaryPrimitives.WriteUInt32LittleEndian(objd.AsSpan(0x1c), guid);
                BinaryPrimitives.WriteUInt32LittleEndian(objd.AsSpan(0x8c), template.Guid);
                file = file.WithChunkDataResized(ResourceType.Objd, template.Chunk.Id, objd);
                var person = NeighborhoodEdits.PreviewPerson(table, child, female, skin);
                var meshes = AvatarSceneGeometry.For(game, registry).BuildHeadMeshes(person, 1, 0, (_, _) => 0, new LotCamera(0, 128, 128));
                if (meshes.Count == 0) throw new InvalidDataException($"Missing head for {name}.");
                file = SimPortrait.WithPortraits(file, meshes);
                string target;
                do target = Path.Combine(characters, $"User{fileNumber++:D5}.iff");
                while (File.Exists(target));
                writes.Add(new(target, file.Bytes));
                members.Add(guid);
                while (used.Contains(id)) id++;
                short neighborId = checked((short)id++);
                var data = new short[88];
                data[(int)PersonData.PersonAge] = (short)(child ? 9 : 27);
                data[(int)PersonData.Gender] = (short)(female ? 1 : 0);
                data[(int)PersonData.SkinColor] = (short)(skin == "lgt" ? 1 : skin == "med" ? 2 : 3);
                data[(int)PersonData.FamilyNumber] = (short)group.Id;
                data[(int)PersonData.NeighborId] = neighborId;
                foreach (int field in new[] { 2, 3, 4, 5, 6, 7, 13, 14, 16, 20, 26, 46, 47, 48, 49, 50, 51, 52, 53, 54, 55 })
                    data[field] = (short)Random.Shared.Next(1001);
                data[(int)PersonData.Zodiac] = (short)(Neighborhoods.ComputeExportZodiac(data) ?? 1);
                if (group.Id == 5000)
                {
                    short[] stars = [10, 9, 9, 8, 8, 7, 7, 6, 5, 4];
                    short power = i < stars.Length ? stars[i] : (short)Random.Shared.Next(4, 11);
                    data[(int)PersonData.FameStarPower09] = data[(int)PersonData.FameStarHighWatermark] = power;
                    data[(int)PersonData.FameScore] = (short)thresholds[power - 1];
                }
                neighbors.Add(new(neighborId - 1, 10, $"User{fileNumber - 1:D5}", 0, data, neighborId, guid,
                    new Dictionary<int, IReadOnlyList<int>>(), 10));
            }
            var family = Family.CreateNew(group.Id, 0, members, flags: 0x18);
            town = town.WithAddedChunk(Fami, group.Id, family.Write(group.Id))
                .WithAddedOrReplacedChunk(Fams, group.Id, StringTable.CreateLanguageValues([title], language));
        }

        if (writes.Count == 0) return 0;
        var updated = new Neighbors(saved.Version, Math.Max(saved.SlotCount, id - 1), neighbors);
        town = town.WithChunkDataResized(roster.Type, roster.Id, updated.WriteChunkData(roster.Data.Span[0] != 0));
        writes.Add(new(path, town.Bytes));
        AtomicSaveCommitter.Commit(Directory.GetParent(userPath)!.FullName, writes);
        return writes.Count - 1;
    }
}
