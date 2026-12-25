using System.Buffers.Binary;
using System.Globalization;
using System.Runtime.CompilerServices;
using SimsEngine.Content;
using SimsEngine.Formats;

namespace SimsEngine.Simulation;

public static class WardrobeSuitService
{
    public sealed record SuitChoice(string Appearance, string BodyTexture, string HandTexture);

    private static readonly char[] CategoryCodes = ['b', 'f', 's', 'l', 'w', 'h'];
    private static readonly ConditionalWeakTable<ObjectRegistry, CatalogCache> Catalogs = new();
    private static readonly ConditionalWeakTable<ObjectRegistry, HashSet<uint>> PendingPortraitRefreshes = new();

    private sealed class CatalogCache
    {
        public CatalogCache(
            string[] appearances,
            HashSet<string> appearanceSet,
            string[] textures,
            HashSet<string> textureSet,
            Dictionary<string, string> primaryMeshByAppearance,
            CharacterSearchPath skinsPath,
            CharacterSearchPath animPath)
        {
            Appearances = appearances;
            AppearanceSet = appearanceSet;
            Textures = textures;
            TextureSet = textureSet;
            PrimaryMeshByAppearance = primaryMeshByAppearance;
            SkinsPath = skinsPath;
            AnimPath = animPath;
        }

        public string[] Appearances { get; }
        public HashSet<string> AppearanceSet { get; }
        public string[] Textures { get; }
        public HashSet<string> TextureSet { get; }
        public Dictionary<string, string> PrimaryMeshByAppearance { get; }
        public CharacterSearchPath SkinsPath { get; }
        public CharacterSearchPath AnimPath { get; }
        public HashSet<string> AccessorySuits { get; init; } = new(StringComparer.OrdinalIgnoreCase);
    }

    private sealed class FanCatalogView(CatalogCache cache) : FanRainwear.ICatalog
    {
        public bool HasSuit(string name) => cache.AppearanceSet.Contains(name) || cache.AccessorySuits.Contains(name);
        public bool HasTexture(string name) => cache.TextureSet.Contains(name);
    }

    public static FanRainwear.ICatalog? FanCatalog(ObjectRegistry? registry) =>
        GetCatalog(registry) is { } cache ? new FanCatalogView(cache) : null;

    public static bool HasCatalog(ObjectRegistry? registry) => GetCatalog(registry) is not null;

    public static IReadOnlyList<string> AppearanceNames(ObjectRegistry? registry) => GetCatalog(registry)?.Appearances ?? [];

    public static InteractionBehaviorRuntimeContext BeginPersonScope(
        SimulationWorld world,
        XPerson person,
        InteractionBehaviorScope scope)
    {
        var context = scope.RuntimeContext;
        var entry = ResolvePersonEntry(world.ObjectRegistry, person);
        PopulateContextFromEntry(world.ObjectRegistry, entry, world.Language, context, persistInitializedDefaults: true);
        if (entry is null && person.SavedCharacter is { } saved && saved.Parts.Count > 0 && !string.IsNullOrEmpty(saved.Parts[0].Item1))
        {
            var body = StripAprSuffix(saved.Parts[0].Item1);
            var tex = saved.Parts[0].Item2;
            context.SetString(0x02, string.IsNullOrEmpty(tex) ? body : $"{body},{tex}");
        }
        return context;
    }

    public static void PopulateContextFromEntry(
        ObjectRegistry? registry,
        ObjectEntry? entry,
        byte language,
        InteractionBehaviorRuntimeContext context,
        bool persistInitializedDefaults)
    {
        context.ClearStrings();
        if (entry is null) return;

        var stringsId = entry.Definition[ObjdField.BodyStringsId];
        var chunk = stringsId == 0 ? null : entry.File.Find(ResourceType.Str, stringsId);
        var values = chunk is null ? [] : StringTable.Read(entry.File, chunk).ForLanguage(entry.BodyStringLanguage(language));
        var count = Math.Max(35, values.Count);
        for (var i = 1; i <= count; i++)
            context.SetString(i, i <= values.Count ? values[i - 1] : string.Empty);

        var body2 = (context.StringAt(0x02) ?? string.Empty).Trim();
        var genderMode = ResolveGenderMode(context, null);
        if (body2.Length == 0 || genderMode is < 0 or > 1) return;

        var catalog = GetCatalog(registry);
        if (catalog is null) return;

        var isChild = ResolveIsChild(context, null);
        var skin = NormalizeSkin(context.StringAt(0x0f));
        var build = ExtractAdultBuild(body2);
        var dirty = false;

        if (isChild)
        {
            if (string.IsNullOrEmpty(context.StringAt(0x1f)))
            {
                context.SetString(0x1f, "ADDED");
                dirty = true;
            }
            if (string.IsNullOrEmpty(context.StringAt(0x23)))
            {
                context.SetString(0x23, "ADDED");
                dirty = true;
            }
        }
        else
        {
            if (string.IsNullOrEmpty(context.StringAt(0x1f)))
            {
                context.SetString(0x1f, FindFirstCategorySuit(catalog, 'f', genderMode, false, build, skin) ?? "ADDED");
                dirty = true;
            }
            if (string.IsNullOrEmpty(context.StringAt(0x23)))
            {
                context.SetString(0x23, FindFirstCategorySuit(catalog, 'h', genderMode, false, build, skin) ?? "ADDED");
                dirty = true;
            }
        }

        if (string.IsNullOrEmpty(context.StringAt(0x22)))
        {
            context.SetString(0x22, FindFirstCategorySuit(catalog, 'w', genderMode, isChild, build, skin) ?? "ADDED");
            dirty = true;
        }

        if (dirty && persistInitializedDefaults && registry is not null)
            PersistContextToEntry(registry, entry, language, context);
    }

    public static void EndPersonScope(
        SimulationWorld world,
        XPerson? person,
        InteractionBehaviorScope scope,
        bool commit)
    {
        if (!commit || scope.QueryContext is not { } context) return;
        var registry = world.ObjectRegistry;
        var entry = person is not null ? ResolvePersonEntry(registry, person) : null;
        CommitContext(registry, entry, world.Language, context, person);
    }

    internal static IffFile CommitContextToFile(
        ObjectRegistry? registry,
        IffFile file,
        ushort bodyStringsId,
        byte language,
        InteractionBehaviorRuntimeContext context)
    {
        if (GetCatalog(registry) is { } catalog)
            SyncDependentBodyStrings(catalog, context);

        var values = ExtractOneBasedStrings(context);
        if (bodyStringsId == 0) return file;
        var existingChunk = file.Find(ResourceType.Str, bodyStringsId);
        var encoded = existingChunk is not null
            ? StringTable.Read(file, existingChunk).WriteLanguageValues(values, language)
            : StringTable.CreateLanguageValues(values, language);
        return existingChunk is not null
            ? file.WithChunkDataResized(ResourceType.Str, bodyStringsId, encoded)
            : file.WithAddedChunk(ResourceType.Str, bodyStringsId, encoded);
    }

    public static void CommitContext(
        ObjectRegistry? registry,
        ObjectEntry? entry,
        byte language,
        InteractionBehaviorRuntimeContext context,
        XPerson? person)
    {
        if (GetCatalog(registry) is { } catalog)
            SyncDependentBodyStrings(catalog, context);

        if (registry is not null && entry is not null)
        {
            PersistContextToEntry(registry, entry, language, context);
            if (entry.Scan == ObjectScan.People)
                RecordPendingPortraitRefresh(registry, entry.Guid);
        }

        if (person is not null)
            RefreshPersonCharacterFromContext(person, context);
    }

    private static bool HasLook(string? spec, IReadOnlyList<string> looks)
    {
        if (spec is null) return false;
        var texture = spec[(spec.LastIndexOf('=') + 1)..];
        return looks.Any(look => look.Length > 0 && texture.Contains(look, StringComparison.OrdinalIgnoreCase));
    }

    private static List<InteractionBehaviorAction> WithLook(InteractionBehaviorActionList? list, IReadOnlyList<string> looks) =>
        list?.Entries.Where(entry => HasLook(InteractionBehaviorActionQueryBuilder.BuildSelectedActionUpdate(entry), looks)).ToList() ?? [];

    private static List<InteractionBehaviorAction> WithoutLook(InteractionBehaviorActionList list, IReadOnlyList<string>? looks)
    {
        if (looks is not { Count: > 0 }) return list.Entries.ToList();
        var kept = list.Entries.Where(entry => !HasLook(InteractionBehaviorActionQueryBuilder.BuildSelectedActionUpdate(entry), looks)).ToList();
        return kept.Count > 0 ? kept : list.Entries.ToList();
    }

    private static string ChosenHead(SimulationWorld world, string? current, List<InteractionBehaviorAction> heads,
        Func<string?, IReadOnlyList<string>, string>? chooseHead)
    {
        var specs = heads.Select(InteractionBehaviorActionQueryBuilder.BuildSelectedActionUpdate).ToList();
        if (chooseHead?.Invoke(current, specs) is { } chosen && specs.Contains(chosen)) return chosen;
        return specs[(int)(world.NextRandom() % (uint)specs.Count)];
    }

    private static void SetBody(InteractionBehaviorRuntimeContext context, int genderMode, string body)
    {
        foreach (var slot in GrownUpClearedSlots) context.SetString(slot, string.Empty);
        context.SetString(0x02, body);
        var build = ExtractAdultBuild(body);
        if (build.Length != 3) return;
        var genderChar = genderMode == 0 ? 'm' : 'f';
        var skin = NormalizeSkin(context.StringAt(0x0f));
        context.SetString(0x1c, $"f{genderChar}{build}_01,BODY=f{genderChar}{build}{skin}_01");
    }

    public static bool CanChangeLook(SimulationWorld world, XPerson person, IReadOnlyList<string> headLooks)
    {
        var registry = world.ObjectRegistry;
        if (registry is null || ResolvePersonEntry(registry, person) is not { } entry || GetCatalog(registry) is null) return false;
        var context = new InteractionBehaviorRuntimeContext();
        PopulateContextFromEntry(registry, entry, world.Language, context, persistInitializedDefaults: false);
        return ResolveGenderMode(context, person) is 0 or 1 && !HasLook(context.StringAt(0x03), headLooks) &&
               WithLook(GetActionList(world, null, context, 0, headsList: true), headLooks).Count > 0;
    }

    public static bool ChangeLook(SimulationWorld world, XPerson person, IReadOnlyList<string> headLooks, IReadOnlyList<string> bodyLooks,
        Func<string?, IReadOnlyList<string>, string>? chooseHead = null)
    {
        if (!PersonAgeCategory.IsAdult(person[PersonData.PersonAge]) || PersonAgeCategory.IsPet(person) || person[PersonData.IsGhost] != 0)
            return false;
        var registry = world.ObjectRegistry;
        var entry = ResolvePersonEntry(registry, person);
        if (registry is null || entry is null || GetCatalog(registry) is null) return false;

        var context = new InteractionBehaviorRuntimeContext();
        PopulateContextFromEntry(registry, entry, world.Language, context, persistInitializedDefaults: false);
        var genderMode = ResolveGenderMode(context, person);
        if (genderMode is < 0 or > 1) return false;
        if (HasLook(context.StringAt(0x03), headLooks)) return true;

        var heads = WithLook(GetActionList(world, null, context, 0, headsList: true), headLooks);
        if (heads.Count == 0) return false;
        var bodies = WithLook(GetActionList(world, null, context, 0), bodyLooks);
        context.SetString(0x03, ChosenHead(world, context.StringAt(0x03), heads, chooseHead));
        if (bodies.Count > 0)
            SetBody(context, genderMode, InteractionBehaviorActionQueryBuilder.BuildSelectedActionUpdate(
                bodies[(int)(world.NextRandom() % (uint)bodies.Count)]));

        person[PersonData.CurrentOutfit] = 0;
        person.ClearExtraParts();
        person.PresentationCharacter = null;
        CommitContext(registry, entry, world.Language, context, person);
        world.SavePersonRecord(person);
        return true;
    }

    public static bool Transform(SimulationWorld world, XPerson person, string form)
    {
        if (form is not ("adult" or "child" or "cat" or "dog") || world.ObjectRegistry is not { } registry ||
            ResolvePersonEntry(registry, person) is not { Scan: ObjectScan.People } original ||
            world.PlacementPreviewFactory == null)
            return false;
        uint templateId = form switch { "dog" => 0x4a70df92u, "cat" => 0x7bea0977u, _ => 0x7fd96b54u };
        if (registry.Find(templateId) is not { } template) return false;
        var source = new InteractionBehaviorRuntimeContext();
        PopulateContextFromEntry(registry, original, world.Language, source, false);
        var target = new InteractionBehaviorRuntimeContext();
        PopulateContextFromEntry(registry, template, world.Language, target, false);
        int sex = person[PersonData.Gender] & 1;
        int species = form switch { "dog" => 2, "cat" => 4, _ => 0 };
        short age = form == "child" ? (short)9 : (short)27;
        target.SetString(1, form);
        target.SetString(13, (species == 0 ? "" : form) + (sex == 0 ? "male" : "female"));
        target.SetString(14, age.ToString(CultureInfo.InvariantCulture));
        target.SetString(15, NormalizeSkin(source.StringAt(15)));
        foreach (var slot in GrownUpClearedSlots) target.SetString(slot, "");
        if (GetActionList(world, null, target, 0) is not { Entries.Count: > 0 } bodies) return false;
        var body = InteractionBehaviorActionQueryBuilder.BuildSelectedActionUpdate(bodies.Entries[(int)(world.NextRandom() % bodies.Entries.Count)]);
        if (species == 0)
        {
            if (GetActionList(world, null, target, 0, true) is not { Entries.Count: > 0 } heads) return false;
            target.SetString(3, InteractionBehaviorActionQueryBuilder.BuildSelectedActionUpdate(heads.Entries[(int)(world.NextRandom() % heads.Entries.Count)]));
            SetBody(target, sex, body);
        }
        else target.SetString(2, body);

        var description = original.File.Find(ResourceType.Ctss, original.Definition[ObjdField.CatalogStringsId]);
        if (description == null || template.Chunk.Id != original.Chunk.Id) return false;
        var definition = template.Chunk.Data.ToArray();
        if (definition.Length < 0x90) return false;
        BinaryPrimitives.WriteUInt32LittleEndian(definition.AsSpan(0x1c), original.Guid);
        BinaryPrimitives.WriteUInt32LittleEndian(definition.AsSpan(0x8c), templateId);
        var file = template.File.WithChunkData(ResourceType.Objd, template.Chunk.Id, definition)
            .WithAddedOrReplacedChunk(ResourceType.Ctss, template.Definition[ObjdField.CatalogStringsId], description.Data.ToArray());
        file = CommitContextToFile(registry, file, template.Definition[ObjdField.BodyStringsId], template.BodyStringLanguage(world.Language), target);
        if (!registry.ReplaceEntryFile(original.Guid, file, markDirty: false)) return false;
        XPerson? instance = null;
        try
        {
            instance = world.PlacementPreviewFactory(unchecked((int)original.Guid)) as XPerson;
        }
        finally
        {
            if (instance == null) registry.ReplaceEntryFile(original.Guid, original.File, markDirty: false);
        }
        if (instance == null) return false;
        registry.DirtyPeopleGuids.Add(original.Guid);
        RecordPendingPortraitRefresh(registry, original.Guid);
        world.ResetPersonState(person);
        person.TypeRecord = instance.TypeRecord;
        instance.Definition.CopyTo(person.Definition, 0);
        person.Attributes = instance.Attributes;
        person.TypeAttributes = instance.TypeAttributes;
        person.GenericSimsCallPersonTypeRecords.Clear();
        person.GenericSimsCallPersonTypeRecords.AddRange(instance.GenericSimsCallPersonTypeRecords);
        person.GenericSimsCallPersonTypeRecordIndex = 0;
        person[PersonData.Gender] = (short)(species + sex);
        person[PersonData.PersonAge] = age;
        person[PersonData.CurrentOutfit] = 0;
        foreach (var field in GrownUpJobFields) person[field] = 0;
        person.ClearExtraParts();
        person.PresentationCharacter = null;
        person.SavedCharacter = instance.SavedCharacter;
        RefreshPersonCharacterFromContext(person, target);
        world.SavePersonRecord(person);
        return true;
    }

    public static bool GrowUp(SimulationWorld world, XPerson person, bool keepSkills = false, IReadOnlyList<string>? withoutLooks = null,
        Func<string?, IReadOnlyList<string>, string>? chooseHead = null)
    {
        if (!PersonAgeCategory.IsChild(person) || person[PersonData.IsGhost] != 0) return false;
        var registry = world.ObjectRegistry;
        var entry = ResolvePersonEntry(registry, person);
        if (registry is null || entry is null || GetCatalog(registry) is null) return false;

        var context = new InteractionBehaviorRuntimeContext();
        PopulateContextFromEntry(registry, entry, world.Language, context, persistInitializedDefaults: false);
        var genderMode = ResolveGenderMode(context, person);
        if (genderMode is < 0 or > 1) return false;
        var childHead = context.StringAt(0x03);
        context.SetString(0x0d, genderMode == 0 ? "male" : "female");
        context.SetString(0x01, "adult");
        context.SetString(0x0e, "27");
        foreach (var slot in GrownUpClearedSlots) context.SetString(slot, string.Empty);

        if (GetActionList(world, null, context, 0, headsList: true) is not { Entries.Count: > 0 } allHeads ||
            GetActionList(world, null, context, 0) is not { Entries.Count: > 0 } allBodies)
            return false;
        var heads = WithoutLook(allHeads, withoutLooks);
        var bodies = WithoutLook(allBodies, withoutLooks);
        context.SetString(0x03, ChosenHead(world, childHead, heads, chooseHead));
        SetBody(context, genderMode, InteractionBehaviorActionQueryBuilder.BuildSelectedActionUpdate(
            bodies[(int)(world.NextRandom() % (uint)bodies.Count)]));

        person[PersonData.PersonAge] = 27;
        person[PersonData.CurrentOutfit] = 0;
        person.ClearExtraParts();
        person.PresentationCharacter = null;
        foreach (var field in keepSkills ? GrownUpJobFields : GrownUpJobAndSkillFields) person[field] = 0;
        CommitContext(registry, entry, world.Language, context, person);
        world.SavePersonRecord(person);
        return true;
    }

    private static readonly int[] GrownUpClearedSlots = [0x1c, 0x1f, 0x20, 0x21, 0x22, 0x23];

    private static readonly PersonData[] GrownUpJobFields =
    [
        PersonData.JobType, PersonData.JobPromotionLevel, PersonData.JobPerformance, PersonData.JobData,
        PersonData.IsPersonAtWorkSchool,
    ];

    private static readonly PersonData[] GrownUpJobAndSkillFields =
    [
        .. GrownUpJobFields, PersonData.CleaningSkill, PersonData.CookingHouseBrokenSkill, PersonData.CharismaObedienceSkill,
        PersonData.MechanicalTricksSkill, PersonData.CreativitySkill, PersonData.BodyFurnitureSkill, PersonData.LogicSkill,
    ];

    private static void RecordPendingPortraitRefresh(ObjectRegistry registry, uint guid)
    {
        var set = PendingPortraitRefreshes.GetOrCreateValue(registry);
        lock (set)
        {
            set.Add(guid);
        }
    }

    public static uint[] DrainPendingPortraitGuids(ObjectRegistry? registry)
    {
        if (registry is null || !PendingPortraitRefreshes.TryGetValue(registry, out var set))
            return [];
        lock (set)
        {
            if (set.Count == 0) return [];
            var guids = set.ToArray();
            set.Clear();
            return guids;
        }
    }

    public static InteractionBehaviorActionList? GetActionList(
        SimulationWorld world,
        XPerson? person,
        InteractionBehaviorRuntimeContext? context,
        int listIndex,
        bool headsList = false)
    {
        var registry = world.ObjectRegistry;
        var catalog = GetCatalog(registry);
        if (catalog is null)
        {
            if (!headsList && person?.SavedCharacter is { } character)
            {
                var fallbackSuits = character.ExtraParts
                    .Where(part => !string.IsNullOrEmpty(part.Item1))
                    .Select(part => new InteractionBehaviorAction(string.Empty, part.Item1))
                    .ToList();
                if (fallbackSuits.Count > 0) return new InteractionBehaviorActionList(fallbackSuits);
            }
            return null;
        }

        if (!headsList && (uint)listIndex >= CategoryCodes.Length)
            return null;

        InteractionBehaviorRuntimeContext effectiveContext;
        if (context is not null && context.StringCount() > 0)
        {
            effectiveContext = context;
        }
        else
        {
            effectiveContext = new InteractionBehaviorRuntimeContext();
            if (person is not null)
                PopulateContextFromEntry(registry, ResolvePersonEntry(registry, person), world.Language, effectiveContext, persistInitializedDefaults: false);
        }

        var genderMode = ResolveGenderMode(effectiveContext, person);
        var isChild = ResolveIsChild(effectiveContext, person);
        var skin = NormalizeSkin(effectiveContext.StringAt(0x0f));

        if (headsList)
        {
            var headActions = BuildHeadActions(catalog, genderMode, isChild, skin);
            return new InteractionBehaviorActionList(headActions);
        }

        var category = CategoryCodes[listIndex];
        var choices = BuildCategoryChoices(catalog, category, genderMode, isChild, skin);
        var actions = new List<InteractionBehaviorAction>(choices.Count);
        foreach (var choice in choices)
            actions.Add(new InteractionBehaviorAction(choice.Appearance, "BODY=" + choice.BodyTexture));
        return new InteractionBehaviorActionList(actions);
    }

    public static SuitChoice[] GetChoices(
        ObjectRegistry registry,
        byte language,
        XPerson subject,
        bool pet,
        int outfitType,
        string? gameRootFallback = null)
    {
        var catalog = GetCatalog(registry, gameRootFallback);
        if (catalog is null) return [];
        if (!pet && (uint)outfitType >= CategoryCodes.Length) return [];

        var context = new InteractionBehaviorRuntimeContext();
        PopulateContextFromEntry(registry, ResolvePersonEntry(registry, subject), language, context, persistInitializedDefaults: false);

        var genderMode = ResolveGenderMode(context, subject);
        if (pet && genderMode is < 2 or > 5)
        {
            var gender = subject[PersonData.Gender];
            genderMode = (gender & 2) != 0 ? 2 : (gender & 4) != 0 ? 4 : genderMode;
        }

        var isChild = !pet && ResolveIsChild(context, subject);
        var skin = pet ? string.Empty : NormalizeSkin(context.StringAt(0x0f));
        var category = pet ? 'b' : CategoryCodes[outfitType];
        return BuildCategoryChoices(catalog, category, genderMode, isChild, skin).ToArray();
    }

    public static int ResolvePersonGenderMode(ObjectRegistry registry, byte language, XPerson person)
    {
        var context = new InteractionBehaviorRuntimeContext();
        PopulateContextFromEntry(registry, ResolvePersonEntry(registry, person), language, context, persistInitializedDefaults: false);
        return ResolveGenderMode(context, person);
    }

    private static List<InteractionBehaviorAction> BuildHeadActions(
        CatalogCache catalog,
        int genderMode,
        bool isChild,
        string skin)
    {
        var result = new List<InteractionBehaviorAction>();
        if (genderMode is < 0 or > 1 || skin.Length == 0) return result;
        var expectedGender = genderMode == 0 ? 'm' : 'f';
        var expectedAge = isChild ? 'c' : 'a';

        foreach (var appearance in catalog.Appearances)
        {
            if (appearance.Length < 6) continue;
            if (FoldAscii(appearance[0]) != 'c') continue;
            if (FoldAscii(appearance[1]) == 't') continue;
            var g = FoldAscii(appearance[4]);
            if (g != expectedGender && g != 'u') continue;
            if (FoldAscii(appearance[5]) != expectedAge) continue;

            var prefix = ExtractBasePrefix(appearance, minChars: 6);
            var matched = false;
            foreach (var texture in catalog.Textures)
            {
                if (ContainsInOrder(texture, prefix, skin))
                {
                    matched = true;
                    result.Add(new InteractionBehaviorAction(appearance, "BODY=" + texture));
                }
            }
            if (!matched && ResolveToneNeutralTexture(catalog, appearance, prefix) is { } fallback)
            {
                result.Add(new InteractionBehaviorAction(appearance, "BODY=" + fallback));
            }
        }
        return result;
    }

    private static List<SuitChoice> BuildCategoryChoices(
        CatalogCache catalog,
        char category,
        int genderMode,
        bool isChild,
        string skin)
    {
        var result = new List<SuitChoice>();
        if (genderMode is >= 2 and <= 5)
        {
            if (category != 'b') return result;
            var species = genderMode < 4 ? "dog" : "cat";
            foreach (var appearance in catalog.Appearances)
            {
                if (appearance.Length < 7 || FoldAscii(appearance[0]) != 'b') continue;
                if (!appearance.AsSpan(4, 3).Equals(species, StringComparison.OrdinalIgnoreCase)) continue;
                var texPrefix = appearance[..7];
                foreach (var texture in catalog.Textures)
                {
                    if (texture.StartsWith(texPrefix, StringComparison.OrdinalIgnoreCase))
                        result.Add(new SuitChoice(appearance, texture, string.Empty));
                }
            }
            return result;
        }

        if (genderMode is < 0 or > 1 || skin.Length == 0) return result;
        var expectedGender = genderMode == 0 ? 'm' : 'f';
        var expectedAge = isChild ? 'c' : 'a';

        foreach (var appearance in catalog.Appearances)
        {
            if (appearance.Length < 9 || FoldAscii(appearance[0]) != category) continue;
            if (category == 'f' && !isChild && ExtractAdultBuild(appearance).Length == 0) continue;
            var g = FoldAscii(appearance[4]);
            if (g != expectedGender && g != 'u') continue;
            if (FoldAscii(appearance[5]) != expectedAge) continue;

            var prefix = ExtractBasePrefix(appearance, minChars: 9);
            var handGroup = ResolveHandSuffix(catalog, appearance, skin);
            var matched = false;
            foreach (var texture in catalog.Textures)
            {
                if (ContainsInOrder(texture, prefix, skin))
                {
                    matched = true;
                    result.Add(new SuitChoice(appearance, texture, handGroup));
                }
            }
            if (!matched && ResolveToneNeutralTexture(catalog, appearance, prefix) is { } fallback)
            {
                result.Add(new SuitChoice(appearance, fallback, handGroup));
            }
        }
        return result;
    }

    private static string ExtractBasePrefix(string appearance, int minChars)
    {
        var sep = appearance.IndexOfAny(['_', '-']);
        var head = sep >= 0 ? appearance[..sep] : appearance;
        if (head.EndsWith("lgt", StringComparison.OrdinalIgnoreCase) ||
            head.EndsWith("med", StringComparison.OrdinalIgnoreCase) ||
            head.EndsWith("drk", StringComparison.OrdinalIgnoreCase))
        {
            head = head[..^3];
        }
        return head.Length >= minChars ? head[..minChars] : head;
    }

    private static bool ContainsInOrder(string value, string first, string second)
    {
        var idx1 = value.IndexOf(first, StringComparison.OrdinalIgnoreCase);
        if (idx1 < 0) return false;
        return value.IndexOf(second, idx1 + first.Length, StringComparison.OrdinalIgnoreCase) >= 0;
    }

    private static string? ResolveToneNeutralTexture(CatalogCache catalog, string appearance, string prefix)
    {
        foreach (var texture in catalog.Textures)
        {
            if (ContainsInOrder(texture, prefix, "lgt") ||
                ContainsInOrder(texture, prefix, "med") ||
                ContainsInOrder(texture, prefix, "drk"))
            {
                return null;
            }
        }

        if (catalog.PrimaryMeshByAppearance.TryGetValue(appearance, out var meshName))
        {
            var stem = Path.GetFileName(meshName.Trim());
            static CharacterFile? FindMesh(CharacterSearchPath path, string s) =>
                (Path.HasExtension(s) ? path.Find(s) : null) ?? path.Find(s + ".skn") ?? path.Find(s + ".bmf");
            var meshFile = FindMesh(catalog.SkinsPath, stem) ?? FindMesh(catalog.AnimPath, stem);
            if (meshFile is not null)
            {
                try
                {
                    var bytes = meshFile.Read();
                    var mesh = meshFile.Extension.Equals(".bmf", StringComparison.OrdinalIgnoreCase)
                        ? Mesh.ReadBinary(bytes, meshFile.Source)
                        : Mesh.ReadText(bytes, meshFile.Source);
                    var candidate = Path.GetFileNameWithoutExtension(mesh.Texture.Trim());
                    if (!string.IsNullOrEmpty(candidate) &&
                        !candidate.Equals("x", StringComparison.OrdinalIgnoreCase) &&
                        !candidate.Equals("none", StringComparison.OrdinalIgnoreCase) &&
                        !candidate.Contains("lgt", StringComparison.OrdinalIgnoreCase) &&
                        !candidate.Contains("med", StringComparison.OrdinalIgnoreCase) &&
                        !candidate.Contains("drk", StringComparison.OrdinalIgnoreCase) &&
                        catalog.TextureSet.TryGetValue(candidate, out var resolved))
                    {
                        return resolved;
                    }
                }
                catch (Exception error) when (error is ResourceFormatException or InvalidDataException or ArgumentException)
                {
                }
            }
        }

        return catalog.TextureSet.TryGetValue(appearance, out var exact) ? exact : null;
    }

    private static void SyncDependentBodyStrings(CatalogCache catalog, InteractionBehaviorRuntimeContext context)
    {
        var genderMode = ResolveGenderMode(context, null);
        if (genderMode is >= 2 and <= 5)
        {
            context.SetString(0x03, "NONE");
            for (var idx = 0x10; idx <= 0x23; idx++)
                context.SetString(idx, "NONE");
            return;
        }

        if (genderMode is < 0 or > 1) return;
        var isChild = ResolveIsChild(context, null);
        var skin = NormalizeSkin(context.StringAt(0x0f));
        if (skin.Length == 0) return;

        var everyday = (context.StringAt(0x02) ?? string.Empty).Trim();
        var bodyAppearance = ExtractAppearanceName(everyday);
        if (bodyAppearance.Length == 0) return;

        var genderChar = genderMode == 0 ? 'm' : 'f';
        var handMeshGender = isChild ? 'u' : genderChar;
        var handTextureSuffix = ResolveHandSuffix(catalog, bodyAppearance, skin);

        var openTex = ResolveHandTextureName(catalog, "huao", handTextureSuffix, skin);
        var pointTex = ResolveHandTextureName(catalog, "huap", handTextureSuffix, skin);
        var fistTex = ResolveHandTextureName(catalog, "huac", handTextureSuffix, skin);
        context.SetString(0x12, $"H{handMeshGender}LO,HAND={openTex}");
        context.SetString(0x13, $"H{handMeshGender}RO,HAND={openTex}");
        context.SetString(0x14, $"H{handMeshGender}LP,HAND={pointTex}");
        context.SetString(0x15, $"H{handMeshGender}RP,HAND={pointTex}");
        context.SetString(0x16, $"H{handMeshGender}LC,HAND={fistTex}");
        context.SetString(0x17, $"H{handMeshGender}RC,HAND={fistTex}");

        if (isChild)
        {
            var nudeApp = catalog.AppearanceSet.Contains("nuchd_01") ? "nuchd_01" : null;
            var nudeTex = FindMatchingTexture(catalog, $"nuchd{skin}_") ?? FindMatchingTexture(catalog, $"nuchd{skin}");
            if (nudeApp is not null && nudeTex is not null)
                context.SetString(0x10, $"{nudeApp},BODY={nudeTex}");
            var undiesTex = FindMatchingTexture(catalog, $"u{genderChar}chd{skin}_") ?? FindMatchingTexture(catalog, $"uuchd{skin}_");
            if (nudeApp is not null && undiesTex is not null)
                context.SetString(0x11, $"{nudeApp},BODY={undiesTex}");
            if (string.IsNullOrEmpty(context.StringAt(0x1f))) context.SetString(0x1f, "ADDED");
            if (string.IsNullOrEmpty(context.StringAt(0x23))) context.SetString(0x23, "ADDED");
            if (string.IsNullOrEmpty(context.StringAt(0x22)))
                context.SetString(0x22, FindFirstCategorySuit(catalog, 'w', genderMode, true, string.Empty, skin) ?? "ADDED");
            return;
        }

        var build = ExtractAdultBuild(everyday);
        if (build.Length == 3)
        {
            var nudeCandidate = build.Equals("skn", StringComparison.OrdinalIgnoreCase) ? "nuskn_01" : $"n{genderChar}{build}_01";
            var nudeTex = FindMatchingTexture(catalog, $"n{genderChar}{build}{skin}_") ?? FindMatchingTexture(catalog, $"n{genderChar}{build}{skin}");
            if (catalog.AppearanceSet.Contains(nudeCandidate) && nudeTex is not null)
                context.SetString(0x10, $"{nudeCandidate},BODY={nudeTex}");

            var undiesTex = FindMatchingTexture(catalog, $"u{genderChar}{build}{skin}_");
            if (catalog.AppearanceSet.Contains(nudeCandidate) && undiesTex is not null)
                context.SetString(0x11, $"{nudeCandidate},BODY={undiesTex}");

            SyncAdultCategorySlot(catalog, context, 0x1f, 'f', genderMode, build, skin, fallbackAdded: true);
            SyncAdultCategorySlot(catalog, context, 0x20, 's', genderMode, build, skin, fallbackAdded: false);
            SyncAdultCategorySlot(catalog, context, 0x21, 'l', genderMode, build, skin, fallbackAdded: false);
            SyncAdultCategorySlot(catalog, context, 0x22, 'w', genderMode, build, skin, fallbackAdded: true);
            SyncAdultCategorySlot(catalog, context, 0x23, 'h', genderMode, build, skin, fallbackAdded: true);
        }
    }

    private static void SyncAdultCategorySlot(
        CatalogCache catalog,
        InteractionBehaviorRuntimeContext context,
        int oneBasedSlot,
        char category,
        int genderMode,
        string build,
        string skin,
        bool fallbackAdded)
    {
        var current = (context.StringAt(oneBasedSlot) ?? string.Empty).Trim();
        if (current.Length == 0)
        {
            var initial = FindFirstCategorySuit(catalog, category, genderMode, false, build, skin);
            if (initial is not null) context.SetString(oneBasedSlot, initial);
            else if (fallbackAdded) context.SetString(oneBasedSlot, "ADDED");
            return;
        }
        if (current.Equals("ADDED", StringComparison.OrdinalIgnoreCase) ||
            current.Equals("NONE", StringComparison.OrdinalIgnoreCase))
            return;

        // Outfits from another adult body build remain valid; only replace on gender, age, or skin mismatch.
        var app = ExtractAppearanceName(current);
        if (app.Length < 9) return;
        var expectedGender = genderMode == 0 ? 'm' : 'f';
        var g = FoldAscii(app[4]);
        var comma = current.IndexOf(',');
        var binding = comma >= 0 ? current[(comma + 1)..] : string.Empty;
        var skinMismatch = binding.Length > 0 && !binding.Contains(skin, StringComparison.OrdinalIgnoreCase);
        if ((g != expectedGender && g != 'u') || FoldAscii(app[5]) != 'a' || skinMismatch)
        {
            var replacement = FindFirstCategorySuit(catalog, category, genderMode, false, build, skin);
            context.SetString(oneBasedSlot, replacement ?? (fallbackAdded ? "ADDED" : string.Empty));
        }
    }

    private static string? FindFirstCategorySuit(
        CatalogCache catalog,
        char category,
        int genderMode,
        bool isChild,
        string build,
        string skin)
    {
        if (genderMode is < 0 or > 1 || skin.Length == 0) return null;
        var expectedGender = genderMode == 0 ? 'm' : 'f';
        var expectedAge = isChild ? 'c' : 'a';

        foreach (var appearance in catalog.Appearances)
        {
            if (appearance.Length < 9 || FoldAscii(appearance[0]) != category) continue;
            if (category == 'f' && !isChild && ExtractAdultBuild(appearance).Length == 0) continue;
            var g = FoldAscii(appearance[4]);
            if (g != expectedGender && g != 'u') continue;
            if (FoldAscii(appearance[5]) != expectedAge) continue;
            if (!isChild && build.Length == 3 && !appearance.AsSpan(6, 3).Equals(build, StringComparison.OrdinalIgnoreCase))
                continue;
            var texPrefix = appearance[..9] + skin;
            var tex = FindMatchingTexture(catalog, texPrefix);
            if (tex is not null) return $"{appearance},BODY={tex}";
        }

        if (!isChild && build.Length == 3)
            return FindFirstCategorySuit(catalog, category, genderMode, false, string.Empty, skin);
        return null;
    }

    private static string? FindMatchingTexture(CatalogCache catalog, string prefix)
    {
        foreach (var texture in catalog.Textures)
            if (texture.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                return texture;
        return null;
    }

    private static string ResolveHandSuffix(CatalogCache catalog, string appearance, string skin)
    {
        var underscore = appearance.IndexOf('_');
        if (underscore >= 0 && underscore + 1 < appearance.Length)
        {
            var rawWithUnderscore = appearance[underscore..];
            var rawWithoutUnderscore = appearance[(underscore + 1)..];
            if (catalog.TextureSet.Contains("huao" + rawWithUnderscore)) return rawWithUnderscore;
            if (catalog.TextureSet.Contains("huao" + rawWithoutUnderscore)) return rawWithoutUnderscore;
        }
        return skin;
    }

    private static string ResolveHandTextureName(CatalogCache catalog, string prefix4, string suffix, string skin)
    {
        if (suffix.Length > 0 && catalog.TextureSet.Contains(prefix4 + suffix))
            return (prefix4 + suffix).ToLowerInvariant();
        return (prefix4 + skin).ToLowerInvariant();
    }

    private static void PersistContextToEntry(
        ObjectRegistry registry,
        ObjectEntry entry,
        byte language,
        InteractionBehaviorRuntimeContext context)
    {
        var stringsId = entry.Definition[ObjdField.BodyStringsId];
        if (stringsId == 0) return;
        var values = ExtractOneBasedStrings(context);
        language = entry.BodyStringLanguage(language);
        var existingChunk = entry.File.Find(ResourceType.Str, stringsId);
        var encoded = existingChunk is not null
            ? StringTable.Read(entry.File, existingChunk).WriteLanguageValues(values, language)
            : StringTable.CreateLanguageValues(values, language);
        var updatedFile = existingChunk is not null
            ? entry.File.WithChunkDataResized(ResourceType.Str, stringsId, encoded)
            : entry.File.WithAddedChunk(ResourceType.Str, stringsId, encoded);
        registry.ReplaceEntryFile(entry.Guid, updatedFile);
    }

    private static List<string> ExtractOneBasedStrings(InteractionBehaviorRuntimeContext context)
    {
        var count = Math.Max(35, context.StringCount());
        var values = new List<string>(count);
        for (var i = 1; i <= count; i++)
            values.Add(context.StringAt(i) ?? string.Empty);
        return values;
    }

    private static void RefreshPersonCharacterFromContext(XPerson person, InteractionBehaviorRuntimeContext context)
    {
        var bodySpec = (context.StringAt(0x02) ?? string.Empty).Trim();
        if (bodySpec.Length == 0) return;

        var headSpec = (context.StringAt(0x03) ?? string.Empty).Trim();
        var leftHandSpec = (context.StringAt(0x12) ?? string.Empty).Trim();
        var rightHandSpec = (context.StringAt(0x13) ?? string.Empty).Trim();
        var genderMode = ResolveGenderMode(context, person);
        if (genderMode >= 0)
            person.AnimatorBodyStringMode = (short)genderMode;

        var character = person.SavedCharacter ?? new PersonCharacter(
            0, 0, Enumerable.Repeat((string.Empty, string.Empty), 5).ToArray(), [], [string.Empty, string.Empty, string.Empty], 3, new float[9]);
        var parts = character.Parts.Count >= 5
            ? character.Parts.ToArray()
            : Enumerable.Repeat((string.Empty, string.Empty), 5).ToArray();

        parts[0] = ParsePartPair(bodySpec);
        if (genderMode is >= 2 and <= 5)
        {
            parts[2] = (string.Empty, string.Empty);
            parts[3] = (string.Empty, string.Empty);
            parts[4] = (string.Empty, string.Empty);
        }
        else
        {
            if (leftHandSpec.Length > 0 && !leftHandSpec.Equals("NONE", StringComparison.OrdinalIgnoreCase))
                parts[2] = ParsePartPair(leftHandSpec);
            if (rightHandSpec.Length > 0 && !rightHandSpec.Equals("NONE", StringComparison.OrdinalIgnoreCase))
                parts[3] = ParsePartPair(rightHandSpec);
            if (headSpec.Length > 0 && !headSpec.Equals("NONE", StringComparison.OrdinalIgnoreCase))
                parts[4] = ParsePartPair(headSpec);
        }

        person.SavedCharacter = character with { Parts = parts };
        if (person.PresentationCharacter is { } presentation &&
            (person[PersonData.CurrentOutfit] == 0 || genderMode is >= 2 and <= 5))
        {
            var presParts = presentation.Parts.Count >= 5 ? presentation.Parts.ToArray() : parts.ToArray();
            presParts[0] = parts[0];
            presParts[2] = parts[2];
            presParts[3] = parts[3];
            if (parts[4].Item1.Length > 0 || genderMode is >= 2 and <= 5)
                presParts[4] = parts[4];
            person.PresentationCharacter = presentation with { Parts = presParts };
        }
    }

    private static (string, string) ParsePartPair(string specification)
    {
        var comma = specification.IndexOf(',');
        var appearance = (comma >= 0 ? specification[..comma] : specification).Trim();
        var binding = comma >= 0 ? specification[(comma + 1)..].Trim() : string.Empty;
        return (appearance, binding);
    }

    private static string StripAprSuffix(string value) =>
        value.EndsWith(".apr", StringComparison.OrdinalIgnoreCase) ? value[..^4] : value;

    private static string ExtractAppearanceName(string bodyString)
    {
        var comma = bodyString.IndexOf(',');
        var app = (comma >= 0 ? bodyString[..comma] : bodyString).Trim();
        return StripAprSuffix(app);
    }

    private static string ExtractAdultBuild(string bodyString)
    {
        var app = ExtractAppearanceName(bodyString);
        if (app.Length < 9 || FoldAscii(app[5]) != 'a') return string.Empty;
        var build = app.Substring(6, 3).ToLowerInvariant();
        return build is "skn" or "fit" or "fat" ? build : string.Empty;
    }

    private static int ResolveGenderMode(InteractionBehaviorRuntimeContext context, XPerson? person)
    {
        var raw = (context.StringAt(0x0d) ?? string.Empty).Trim().ToLowerInvariant();
        var mapped = raw switch
        {
            "male" => 0,
            "female" => 1,
            "dogmale" => 2,
            "dogfemale" => 3,
            "catmale" => 4,
            "catfemale" => 5,
            _ => -1,
        };
        if (mapped >= 0) return mapped;
        if (person is not null)
        {
            if (person.AnimatorBodyStringMode is >= 0 and <= 5 &&
                (person.AnimatorBodyStringMode > 0 || person[PersonData.Gender] == 0))
            {
                var g = person[PersonData.Gender];
                if ((g & 2) != 0) return (g & 1) != 0 ? 3 : 2;
                if ((g & 4) != 0) return (g & 1) != 0 ? 5 : 4;
                if (person.AnimatorBodyStringMode > 0) return person.AnimatorBodyStringMode;
                return g != 0 ? 1 : 0;
            }
            var gender = person[PersonData.Gender];
            if ((gender & 2) != 0) return (gender & 1) != 0 ? 3 : 2;
            if ((gender & 4) != 0) return (gender & 1) != 0 ? 5 : 4;
            return gender != 0 ? 1 : 0;
        }
        return -1;
    }

    private static bool ResolveIsChild(InteractionBehaviorRuntimeContext context, XPerson? person)
    {
        var rawAge = (context.StringAt(0x0e) ?? string.Empty).Trim();
        if (int.TryParse(rawAge, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsedAge) && parsedAge > 0)
            return parsedAge < 18;
        var typeToken = (context.StringAt(0x01) ?? string.Empty).Trim();
        if (typeToken.Equals("child", StringComparison.OrdinalIgnoreCase))
            return true;
        if (typeToken.Equals("adult", StringComparison.OrdinalIgnoreCase))
            return false;
        return person is not null && person[PersonData.PersonAge] is > 0 and < 18;
    }

    private static string NormalizeSkin(string? rawSkin)
    {
        var trimmed = (rawSkin ?? string.Empty).Trim().ToLowerInvariant();
        return trimmed is "lgt" or "med" or "drk" ? trimmed : trimmed;
    }

    private static ObjectEntry? ResolvePersonEntry(ObjectRegistry? registry, XPerson person) =>
        registry is not null && person.TypeRecord is { } type
            ? registry.Find(unchecked((uint)type.Key))
            : null;

    private static CatalogCache? GetCatalog(ObjectRegistry? registry, string? gameRootFallback = null)
    {
        if (registry is null) return null;
        var gameRoot = registry.GameRoot ?? gameRootFallback;
        if (gameRoot is not { Length: > 0 } || !Directory.Exists(gameRoot))
            return null;
        return Catalogs.GetValue(registry, reg => BuildCatalog(reg.GameRoot ?? gameRoot, reg));
    }

    private static CatalogCache BuildCatalog(string gameRoot, ObjectRegistry registry)
    {
        var skinsPath = CharacterSearchPath.Skins(gameRoot, registry);
        var animPath = CharacterSearchPath.Animation(gameRoot, registry);
        var appearances = new List<string>();
        var appearanceSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var primaryMesh = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var accessorySuits = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var file in skinsPath.Files.Concat(animPath.Files))
        {
            var isCmx = file.Extension.Equals(".cmx", StringComparison.OrdinalIgnoreCase);
            var isBcf = !isCmx && file.Extension.Equals(".bcf", StringComparison.OrdinalIgnoreCase);
            if (!isCmx && !isBcf) continue;

            CharacterData data;
            try
            {
                var bytes = file.Read();
                data = isCmx
                    ? CharacterData.ReadText(bytes, file.Source)
                    : CharacterData.ReadBinary(bytes, file.Source);
            }
            catch (Exception error) when (error is ResourceFormatException or InvalidDataException or ArgumentException or FormatException)
            {
                continue;
            }

            foreach (var appearance in data.Appearances)
            {
                var name = appearance.Name.Trim();
                if (name.StartsWith("suit-", StringComparison.OrdinalIgnoreCase))
                    accessorySuits.Add(name);
                if (name.Length == 0 || name.StartsWith("suit-", StringComparison.OrdinalIgnoreCase))
                    continue;
                if (appearanceSet.Add(name))
                {
                    appearances.Add(name);
                    var primary = FoldAscii(name[0]) == 'c'
                        ? appearance.Bindings.FirstOrDefault(static b => b.Mesh.Contains("HEAD-HEAD", StringComparison.OrdinalIgnoreCase))
                          ?? appearance.Bindings.FirstOrDefault(static b => b.Bone.Equals("HEAD", StringComparison.OrdinalIgnoreCase))
                        : appearance.Bindings.FirstOrDefault(static b => b.Mesh.Contains("BODY", StringComparison.OrdinalIgnoreCase))
                          ?? appearance.Bindings.FirstOrDefault(static b => b.Bone.Equals("PELVIS", StringComparison.OrdinalIgnoreCase));
                    if (primary is not null && !string.IsNullOrWhiteSpace(primary.Mesh))
                        primaryMesh[name] = primary.Mesh.Trim();
                }
            }
        }

        var texturesPath = CharacterSearchPath.Textures(gameRoot, registry);
        var textures = new List<string>();
        var textureSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var file in texturesPath.Files)
        {
            if (!file.Extension.Equals(".bmp", StringComparison.OrdinalIgnoreCase) &&
                !file.Extension.Equals(".tga", StringComparison.OrdinalIgnoreCase))
                continue;
            var baseName = Path.GetFileNameWithoutExtension(file.Name);
            if (baseName.Length > 0 && textureSet.Add(baseName))
                textures.Add(baseName);
        }

        return new CatalogCache(appearances.ToArray(), appearanceSet, textures.ToArray(), textureSet, primaryMesh, skinsPath, animPath)
        {
            AccessorySuits = accessorySuits,
        };
    }

    private static char FoldAscii(char c) => c is >= 'A' and <= 'Z' ? (char)(c + ('a' - 'A')) : c;
}
