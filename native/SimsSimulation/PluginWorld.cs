using SimsEngine.Character;
using SimsEngine.Content;
using SimsEngine.Formats;
using SimsEngine.Simulation;
using SimsNative.Plugins;

namespace SimsSimulation;

internal sealed partial class PluginWorld(
    Func<SimulationWorld?> world,
    Func<short> house,
    Func<ushort?> family,
    Func<ObjectRegistry?> registry,
    Func<bool> paused,
    Func<IffFile?>? lot = null,
    Func<int>? lotSize = null,
    Func<XPerson, bool>? wearingOutdoorSuit = null,
    Func<XPerson, char, int, string?>? resolveSimSuit = null,
    Action<short, string?, bool>? setSimAppearanceOverride = null,
    Func<bool>? awayLot = null,
    Func<int>? familyFriends = null,
    Func<short>? selectedSim = null,
    Func<byte>? language = null,
    Func<XPerson, bool, IReadOnlyList<string>?, bool, bool>? growUp = null,
    Func<XPerson, PluginNewLook, bool, bool>? changeLook = null,
    Func<uint, (string File, int Columns, int Rows)?>? portraitFile = null,
    Action<XPerson, Action<XPerson>>? youthBirthday = null) : IPluginSimulation, PluginHost.IPluginWorld
{
    public (string File, int Columns, int Rows)? PortraitFile(uint simGuid) => portraitFile?.Invoke(simGuid);

    public short SelectedSimId => world() is null ? (short)0 : selectedSim?.Invoke() ?? 0;
    public int LanguageCode => language?.Invoke() ?? 1;

    private readonly Dictionary<uint, short> youthIds = [];

    internal YouthStage LiveYouth(uint guid) =>
        youthIds.TryGetValue(guid, out var id) && world()?.ObjectById(id) is XPerson person &&
        unchecked((uint)(person.TypeRecord?.Key ?? 0)) == guid && PersonAgeCategory.IsChild(person)
            ? person.Youth : YouthStage.Child;

    public IReadOnlyList<PluginToddlerPair> CarriedToddlers => world()?.WalkOrder.OfType<XPerson>()
        .Where(sim => sim.ToddlerCarry?.Actor == sim)
        .Select(sim => new PluginToddlerPair(sim.Id, sim.ToddlerCarry!.Child.Id, sim.ToddlerCarry.Attached && sim.ToddlerCarry.Child.Crib?.Inside != true) { CanPlay = sim.ToddlerCarry.CanPlay }).ToArray() ?? [];

    public (int Lessons, bool Rhyme) ToddlerSkills(short child, int lessons, bool rhyme)
    {
        var sim = HouseholdSim(child);
        if (sim.Youth != YouthStage.Toddler) return (lessons, rhyme);
        sim.PottyLessons = Math.Max(sim.PottyLessons, Math.Clamp(lessons, 0, 3));
        sim.KnowsRhyme |= rhyme;
        return (sim.PottyLessons, sim.KnowsRhyme);
    }

    public bool TookLesson(short child, PluginToddlerAction lesson) =>
        HouseholdSim(child).ToddlerLessons.Contains(Enum.Parse<ToddlerAction>(lesson.ToString()));

    public bool CanHuggle(short actor, short partner) => !AwayLot && !SimlessBuildMode &&
        ToddlerHug.Available(World, HouseholdSim(actor), HouseholdSim(partner));

    public bool TryHuggle(short actor, short partner, string title) =>
        !string.IsNullOrWhiteSpace(title) && title.Length <= 64 && !title.Any(char.IsControl) && CanHuggle(actor, partner) &&
        ToddlerHug.Begin(World, HouseholdSim(actor), HouseholdSim(partner), title);

    public bool TryReadToToddler(short reader, short child, short shelf, PluginInteraction read, string title, string listen)
    {
        if (AwayLot || SimlessBuildMode || string.IsNullOrWhiteSpace(listen) || listen.Length > 64 || listen.Any(char.IsControl))
            return false;
        var adult = HouseholdSim(reader);
        var toddler = HouseholdSim(child);
        if (!ToddlerStory.CanRead(adult, toddler) || QueueNamedInteraction(reader, shelf, read, title) is not { } sequence) return false;
        toddler.Story = adult.Story = new ToddlerStory(adult, toddler, sequence, listen);
        return true;
    }

    public int ToddlerSteps(short child, int lessons)
    {
        var sim = HouseholdSim(child);
        return sim.Youth != YouthStage.Toddler ? lessons : sim.WagonLessons = Math.Max(sim.WagonLessons, Math.Clamp(lessons, 0, ToddlerPlay.LessonsToWalk));
    }

    public bool TryToddlerPlay(short child, PluginToddlerPlay play, string title, short target, short partner)
    {
        if (AwayLot || SimlessBuildMode || !Enum.IsDefined(play) || string.IsNullOrWhiteSpace(title) || title.Length > 64 || title.Any(char.IsControl)) return false;
        var item = target == 0 ? null : World.ObjectById(target);
        return (target == 0 || item != null) && ToddlerPlay.Begin(World, HouseholdSim(child), Enum.Parse<ToddlerPlayKind>(play.ToString()), title,
            item as XPerson ?? (partner == 0 ? null : HouseholdSim(partner)), item is XPerson ? null : item);
    }

    public bool CanToddlerPlay(short child, PluginToddlerPlay play, short target, short partner) =>
        !AwayLot && !SimlessBuildMode && Enum.IsDefined(play) && World.ObjectById(target) is { } item && item is not XPerson &&
        ToddlerPlay.Possible(World, HouseholdSim(child), Enum.Parse<ToddlerPlayKind>(play.ToString()), partner == 0 ? null : HouseholdSim(partner), item);

    public IReadOnlyList<PluginToddlerToy> ToddlerToys => world()?.WalkOrder.OfType<XPerson>()
        .Where(sim => sim.Play is { Playing: true, Item: not null } play && play.Child == sim)
        .Select(sim => new PluginToddlerToy(sim.Play!.Item!.Id, sim.Id, Enum.Parse<PluginToddlerPlay>(sim.Play.Kind.ToString()),
            sim.Play.Item[ObjectData.Graphic], sim.Play.Placed, sim.Play.Moving)).ToArray() ?? [];

    public PluginToddlerPlay? ToddlerPlaying(short child) =>
        HouseholdSim(child).Play is { } play ? Enum.Parse<PluginToddlerPlay>(play.Kind.ToString()) : null;

    public bool TryTakeAwayToddler(short child, string title) => !AwayLot && !SimlessBuildMode &&
        !string.IsNullOrWhiteSpace(title) && title.Length <= 64 && ToddlerRemoval.Begin(World, HouseholdSim(child), title);

    public IReadOnlyList<PluginCrib> Cribs => world()?.WalkOrder.OfType<XPerson>()
        .Where(sim => sim.Crib != null)
        .Select(sim => new PluginCrib(sim.Crib!.Id, sim.Id, sim.ToddlerCarry != null, sim.Crib.Sleeping, sim.Crib.Calling)).ToArray() ?? [];

    public bool TryUseCrib(short child, short crib, short caregiver, string title, PluginCribAction action, string sleepTitle) =>
        !AwayLot && !SimlessBuildMode && !string.IsNullOrWhiteSpace(title) && title.Length <= 64 && !title.Any(char.IsControl) &&
        Enum.IsDefined(action) && !string.IsNullOrWhiteSpace(sleepTitle) && sleepTitle.Length <= 64 && !sleepTitle.Any(char.IsControl) &&
        World.ObjectById(crib) is { } bed && bed is not XPerson &&
        ToddlerCrib.Use(World, bed, action == PluginCribAction.Restore ? HouseholdSim(child) : Settle(HouseholdSim(child)), caregiver == 0 ? null : HouseholdSim(caregiver), title,
            Enum.Parse<CribAction>(action.ToString()), sleepTitle);

    public bool TryUseNursery(short child, short item, short caregiver, string title, short fridge, int price)
    {
        if (AwayLot || SimlessBuildMode || string.IsNullOrWhiteSpace(title) || title.Length > 64 || title.Any(char.IsControl) || price < 0 ||
            World.ObjectById(item) is not { } place || place is XPerson) return false;
        var larder = fridge == 0 ? null : World.ObjectById(fridge);
        return ToddlerCrib.Tend(World, place, Settle(HouseholdSim(child)), HouseholdSim(caregiver), title,
            larder is XPerson ? null : larder, () => price == 0 || TryCharge(price));
    }

    private XPerson Settle(XPerson toddler)
    {
        toddler.Play?.Interrupt(World);
        return toddler;
    }

    public bool TryUsePottyChair(short child, short chair, short caregiver, string title)
    {
        if (AwayLot || SimlessBuildMode || string.IsNullOrWhiteSpace(title) || title.Length > 64 ||
            World.ObjectById(chair) is not { } item || item is XPerson || item.NurseryOccupied(World)) return false;
        var toddler = Settle(HouseholdSim(child));
        if (caregiver == 0) return ToddlerCarry.UsePotty(World, toddler, title, item);
        var pair = new ToddlerCarry(HouseholdSim(caregiver), toddler) { Title = title };
        return pair.StartCare(World, ToddlerAction.Potty, item);
    }

    public bool TryUsePotty(short child, string title) => !AwayLot && !SimlessBuildMode &&
        !string.IsNullOrWhiteSpace(title) && title.Length <= 64 && ToddlerCarry.UsePotty(World, HouseholdSim(child), title);

    public bool TryTendToddler(short actor, short child, PluginToddlerAction action, string title)
    {
        if (AwayLot || SimlessBuildMode || !Enum.IsDefined(action)) return false;
        var adult = HouseholdSim(actor);
        var toddler = Settle(HouseholdSim(child));
        var pair = adult.ToddlerCarry ?? new ToddlerCarry(adult, toddler);
        if (pair.Actor != adult || pair.Child != toddler || string.IsNullOrWhiteSpace(title) || title.Length > 64 ||
            !pair.StartCare(World, Enum.Parse<ToddlerAction>(action.ToString()))) return false;
        pair.Title = title;
        return true;
    }

    public bool TryCarryToddler(short actor, short child, bool putDown = false, bool restore = false)
    {
        if (AwayLot || SimlessBuildMode) return false;
        var adult = HouseholdSim(actor);
        var toddler = Settle(HouseholdSim(child));
        if (!putDown) return new ToddlerCarry(adult, toddler).Begin(World, restore);
        if (adult.ToddlerCarry is not { } pair || pair.Child != toddler || toddler.Crib != null) return false;
        pair.PutDown();
        return true;
    }

    public void SetToddlerWalking(short simId, bool learned)
    {
        var person = HouseholdSim(simId);
        if (person.Youth != YouthStage.Toddler) return;
        var movement = person.Crawl ??= new ToddlerCrawl();
        movement.Learned = learned;
        person.WalkingPace = learned ? 1.05f : .45f;
    }

    public void SetYouthStage(short simId, PluginYouthStage stage, AvatarSceneGeometry.YouthOutfit? outfit, bool celebrate)
    {
        var person = HouseholdSim(simId);
        if (!PersonAgeCategory.IsChild(person)) return;
        if (stage == PluginYouthStage.Toddler && person.ToddlerClips == null && registry() is { GameRoot: { } root } catalog)
        {
            var clips = AvatarAnimations.GetCatalog(root, catalog);
            person.ToddlerClips = clips.GetValueOrDefault;
        }
        else if (stage != PluginYouthStage.Toddler) person.ToddlerClips = null;
        var youth = stage switch
        {
            PluginYouthStage.Toddler => YouthStage.Toddler,
            PluginYouthStage.Teen => YouthStage.Teen,
            PluginYouthStage.Child => YouthStage.Child,
            _ => throw new ArgumentOutOfRangeException(nameof(stage))
        };
        if (person.PendingYouth == youth) return;
        if (person.Youth == youth && person.PendingYouth == null && AvatarSceneGeometry.WearingYouth(person, outfit)) return;
        var guid = unchecked((uint)(person.TypeRecord?.Key ?? 0));
        if (youth != YouthStage.Child) youthIds[guid] = simId;
        person.PendingYouth = null;
        if (!celebrate || youthBirthday is null)
        {
            AvatarSceneGeometry.DressYouth(person, youth, outfit);
            return;
        }
        person.PendingYouth = youth;
        youthBirthday(person, sim =>
        {
            if (sim.PendingYouth != youth) return;
            sim.PendingYouth = null;
            AvatarSceneGeometry.DressYouth(sim, youth, outfit);
        });
    }

    public bool TryGrowUp(short simId, bool keepSkills, IReadOnlyList<string>? withoutLooks, bool afterAnimation)
    {
        var person = HouseholdSim(simId);
        return !AwayLot && growUp is not null && growUp(person, keepSkills, withoutLooks, afterAnimation);
    }

    public bool TryChangeLook(short simId, PluginNewLook look, bool afterAnimation)
    {
        var person = HouseholdSim(simId);
        return !AwayLot && changeLook is not null && changeLook(person, look, afterAnimation);
    }

    public void SetManner(short simId, IPluginManner? manner, string packId, Action<string, Action> guard)
    {
        var sim = HouseholdSim(simId);
        if ((sim.Manner as PluginManner)?.Source == manner) return;
        sim.Manner = manner is null ? null : new PluginManner(manner, packId, FindAnimation, guard);
    }

    private AvatarAnimationClip? FindAnimation(string name) => registry() is { GameRoot: { } root } catalog
        ? AvatarAnimations.GetCatalog(root, catalog).GetValueOrDefault(name) : null;

    internal ObjectRegistry? ObjectRegistry => registry();

    internal bool BindSocialGesture(short actorId, short partnerId, int sequence, bool onPartner, string source,
        SocialGestures.Clip gesture, bool additive) =>
        SocialGestures.Bind(HouseholdSim(actorId), HouseholdSim(partnerId), sequence, onPartner, source, gesture, additive);

    public bool TryRetire(short simId) => !AwayLot && World.TryRetire(HouseholdSim(simId));

    public void ShowNotice(short simId, string title, string message) => HouseholdSim(simId).Notices.Enqueue((title, message));

    public bool TryBeginNaturalDeath(short simId, string caption, short? hungerBefore = null, string? notice = null)
    {
        var person = HouseholdSim(simId);
        return !AwayLot && PersonAgeCategory.IsAdult(person[PersonData.PersonAge]) && World.TryBeginNaturalDeath(person, caption, hungerBefore, notice);
    }

    private const int AutonomousPriority = 2;
    private static readonly HashSet<int> ChangeableMotives = [5, 6, 7, 8, 9, 14, 15];
    private Func<short, PluginObject, PluginInteraction, bool> interactionAllowed = (_, _, _) => true;
    private readonly Dictionary<uint, Dictionary<int, string>> englishInteractionCache = [];
    private ObjectRegistry? cachedEnglishRegistry;

    private SimulationWorld World => world() ?? throw new InvalidOperationException("No native lot is loaded");

    public short House => house();
    // Nos modos Comprar/Construir, a hora de visualização escolhida pelo jogador (só afeta a luz; o jogo fica pausado).
    public int Hours => SceneLighting.EffectiveMinutes(World) / 60;
    public int Minutes => SceneLighting.EffectiveMinutes(World) % 60;
    public int Month => World.CurrentDate?.Month ?? 0;
    public int DayOfMonth => World.CurrentDate?.Day ?? 0;
    public bool Paused => paused();
    public int HouseholdFunds => world()?.FamilyBudget?.ReadFamilyBudget() ?? 0;
    public bool FreeWill => World.AutonomyForced ?? (World[SimulationGlobal.FreeWill] != 0);
    public bool AwayLot => awayLot?.Invoke() ?? (House is >= 21 and <= 99);
    public PluginExternalSeasons? ExternalSeasons => world() is { FanSeasons: { } seasons } current
        && seasons.State(current) is var state
            ? new PluginExternalSeasons(Ours(state.Season), (int)state.Weather, state.Intensity, state.SnowCover,
                state.LeafCover, state.FollowsSeasons) { WeatherGain = seasons.Options.WeatherVolume / 10f }
            : null;
    public PluginExternalCalendar? ExternalCalendar => world() is { FanSeasons: { } seasons } current
        && FanSeasonsCalendar.Read(current, seasons.Options) is var c
            ? new PluginExternalCalendar(Ours(c.Season), c.DayInSeason, c.SeasonLength, c.Forced, c.Controller, c.SeasonsOff,
                c.HolidaysOff, c.HolidayForced, c.DaysToHoliday, c.NextHolidayForced, c.DaysToHalloween, c.DaysToWinterLights,
                Ours(c.NextSeason), c.DaysToNextSeason)
            : null;

    private static int Ours(FanSeason season) => ((int)season + 1) % 4;
    public bool SimlessBuildMode => world() is { } currentWorld && currentWorld[SimulationGlobal.SimlessBuildMode] != 0;

    private IEnumerable<XPerson> Persons() => World.Objects.Values.OfType<XPerson>();

    private IEnumerable<XPerson> Household() => family() is { } chunk
        ? Persons().Where(person => person[PersonData.IsGhost] == 0 && (ushort)person[PersonData.FamilyNumber] == chunk)
        : [];

    private XPerson HouseholdSim(short objectId) => Household().FirstOrDefault(person => person.Id == objectId)
        ?? throw new ArgumentException("Only household Sims on this lot can be read or changed");

    internal void SetInteractionFilter(Func<short, PluginObject, PluginInteraction, bool> filter) => interactionAllowed = filter;

    private string Name(XPerson person) => World.SimDisplayName(person);

    public IReadOnlyList<PluginSim> HouseholdSims => Household()
        .Select(person => new PluginSim(person.Id, person[PersonData.NeighborId], Name(person), PersonAgeCategory.IsChild(person))
        {
            Animation = person.AnimationPlayback?.Clip.Name,
            AnimationPhase = person.AnimationPlayback is { Clip.FrameCount: > 1 } playback
                ? Math.Clamp(playback.Frame / (playback.Clip.FrameCount - 1f), 0f, 1f) : -1f,
            WearingOutdoorSuit = wearingOutdoorSuit?.Invoke(person) ?? false,
        })
        .ToArray();

    public IReadOnlyList<string> GetQueuedActions(short simId)
    {
        var person = HouseholdSim(simId);
        var actions = new List<ActionQueueSlot>();
        if (person.CurrentActionRecord is { } current) actions.Add(current);
        actions.AddRange(person.ActionQueue.Where(action => action.Owner is not null));
        return actions.Select(action => action.ActionText ?? action.Owner?.TypeRecord?.Interactions?.Interactions
                .FirstOrDefault(entry => entry.TtaIndex == action.RawDword10)?.Name ?? "")
            .Where(name => !string.IsNullOrWhiteSpace(name)).ToArray();
    }

    public short GetMotive(short objectId, int motive)
    {
        if (motive is < 0 or > 15) throw new ArgumentOutOfRangeException(nameof(motive));
        return (short)HouseholdSim(objectId).Motives[motive];
    }

    public short ChangeMotive(short simId, int motive, int delta)
    {
        if (!ChangeableMotives.Contains(motive)) throw new ArgumentOutOfRangeException(nameof(motive), "Only the needs can be changed");
        if (delta is < -100 or > 100) throw new ArgumentOutOfRangeException(nameof(delta));
        var sim = HouseholdSim(simId);
        var value = (short)Math.Clamp((short)sim.Motives[motive] + delta, -100, 100);
        sim.Motives[motive] = value;
        return value;
    }

    private bool Outside(XObject item) => World.RoomIsOutside(World.RoomAtTile(item.Position.X >> 4, item.Position.Y >> 4, item.Position.Height));

    private bool Sheltered(XObject item) =>
        lot?.Invoke() is { } currentLot && world() is { } currentWorld &&
        SceneExporter.IsShelteredAt(currentLot, currentWorld, lotSize?.Invoke() ?? 64, item.Position);

    internal string? ResolveEnglishInteractionName(XObject target, int ttaIndex)
    {
        var guid = unchecked((uint)(target.TypeRecord?.Key ?? 0));
        if (guid == 0) return null;
        var activeRegistry = registry();
        if (!ReferenceEquals(activeRegistry, cachedEnglishRegistry))
        {
            englishInteractionCache.Clear();
            cachedEnglishRegistry = activeRegistry;
        }
        if (activeRegistry is null) return null;
        if (!englishInteractionCache.TryGetValue(guid, out var map))
        {
            map = [];
            try
            {
                if (activeRegistry.Find(guid) is { } entry &&
                    entry.FindInteractionTable(
                        target.TypeRecord?.BehaviorScope as BehaviorScope,
                        language: 1,
                        activeRegistry.FindAlternativeType(entry)) is { } table)
                {
                    foreach (var item in table.Interactions)
                        if (!string.IsNullOrWhiteSpace(item.Name))
                            map[item.TtaIndex] = item.Name!;
                }
            }
            catch (Exception ex) when (ex is ResourceFormatException or NotSupportedException or InvalidDataException) { }
            englishInteractionCache[guid] = map;
        }
        return map.GetValueOrDefault(ttaIndex);
    }

    private static short DefWord(XObject item, int index) =>
        index >= 0 && index < item.Definition.Length ? item.Definition[index] : (short)0;

    private const int FoliageBuildMode = 4;

    private bool IsPlant(XObject item)
    {
        if (DefWord(item, (int)ObjdField.BuildModeType) == FoliageBuildMode ||
            item.TypeRecord?.AutonomyAlternativeTypeFlag == FoliageBuildMode ||
            Objd.IsDecorativePlant(DefWord(item, (int)ObjdField.FunctionFlags), DefWord(item, (int)ObjdField.FunctionSubsort)))
            return true;
        return item.TypeRecord?.AlternativeTypeKey is { } parent &&
            registry()?.Find(unchecked((uint)parent))?.Definition.DecorativePlant == true;
    }

    internal PluginObject Describe(XObject item) => Describe(item, null);

    private PluginObject Describe(XObject item, SceneExporter.ShelterQuery? shelter)
    {
        var currentWorld = World;
        var root = item.MultiTileMasterId != 0 ? (currentWorld.ObjectById(item.MultiTileMasterId) ?? item) : item;
        var useCount = Math.Max(item[ObjectData.UseCount], root[ObjectData.UseCount]);
        var dirtyLevel = Math.Max(item[ObjectData.DirtyLevel], root[ObjectData.DirtyLevel]);
        var repairState = item[ObjectData.RepairState] != 0 ? item[ObjectData.RepairState] : root[ObjectData.RepairState];
        if (ReferenceEquals(item, root) && item.MultiTileNextId != 0)
        {
            var seen = new HashSet<short> { item.Id };
            for (var nextId = item.MultiTileNextId; nextId != 0 && seen.Add(nextId); )
            {
                if (currentWorld.ObjectById(nextId) is not { } part) break;
                useCount = Math.Max(useCount, part[ObjectData.UseCount]);
                dirtyLevel = Math.Max(dirtyLevel, part[ObjectData.DirtyLevel]);
                if (repairState == 0 && part[ObjectData.RepairState] != 0)
                    repairState = part[ObjectData.RepairState];
                nextId = part.MultiTileNextId;
            }
        }
        var roomId = item.Position.X >= 0 && item.Position.Y >= 0
            ? currentWorld.RoomAtTile(item.Position.X >> 4, item.Position.Y >> 4, item.Position.Height)
            : item[ObjectData.Room];

        return new(item.Id,
            unchecked((uint)(item.TypeRecord?.Key ?? 0)), item is XPerson person ? Name(person) : item.TypeRecord?.Name ?? "",
            item.Position.X >> 4, item.Position.Y >> 4, item.Position.Height, root.Id)
        {
            Outside = currentWorld.RoomIsOutside(roomId),
            Sheltered = shelter is { } s ? s.IsSheltered(item.Position) : Sheltered(item),
            RoomId = roomId,
            UseCount = item.NurseryOccupied(currentWorld) ? (short)1 : useCount,
            DirtyLevel = dirtyLevel,
            RepairState = repairState,
            Category = item[ObjectData.Category] != 0 ? item[ObjectData.Category] : root[ObjectData.Category],
            Price = unchecked((ushort)DefWord(root, (int)ObjdField.Price)),
            FunctionFlags = DefWord(root, (int)ObjdField.FunctionFlags) & 0xff,
            FunctionSubsort = unchecked((ushort)DefWord(root, (int)ObjdField.FunctionSubsort)),
            RoomSort = unchecked((ushort)DefWord(root, (int)ObjdField.RoomSort)),
            SkillFlags = DefWord(root, 0x59) & 0xff,
            RatingHunger = DefWord(root, 0x52),
            RatingComfort = DefWord(root, 0x53),
            RatingHygiene = DefWord(root, 0x54),
            RatingBladder = DefWord(root, 0x55),
            RatingEnergy = DefWord(root, 0x56),
            RatingFun = DefWord(root, 0x57),
            RatingRoom = DefWord(root, 0x58),
            PrepValue = Math.Max(item[ObjectData.PrepValue], root[ObjectData.PrepValue]),
            CookValue = Math.Max(item[ObjectData.CookValue], root[ObjectData.CookValue]),
            SurfaceValue = Math.Max(item[ObjectData.SurfaceValue], root[ObjectData.SurfaceValue]),
            DisposeValue = Math.Max(item[ObjectData.DisposeValue], root[ObjectData.DisposeValue]),
            WashDishValue = Math.Max(item[ObjectData.WashDishValue], root[ObjectData.WashDishValue]),
            EatingSurfaceValue = Math.Max(item[ObjectData.EatingSurfaceValue], root[ObjectData.EatingSurfaceValue]),
            ServingSurfaceValue = Math.Max(item[ObjectData.ServingSurfaceValue], root[ObjectData.ServingSurfaceValue]),
            GardeningValue = Math.Max(item[ObjectData.GardeningValue], root[ObjectData.GardeningValue]),
            WashHandsValue = Math.Max(item[ObjectData.WashHandsValue], root[ObjectData.WashHandsValue]),
            PrimaryAttribute = root.Attributes.Length > 0 ? root.Attributes[0] : (item.Attributes.Length > 0 ? item.Attributes[0] : (short)0),
            AttributeCount = item.Attributes.Length,
            Direction = item[ObjectData.Direction],
            ContainerId = item[ObjectData.ContainerId],
            IsPerson = item is XPerson,
            IsPlant = IsPlant(item),
        };
    }

    public IReadOnlyList<PluginObject> Objects
    {
        get
        {
            var currentWorld = World;
            var shelter = SceneExporter.CaptureShelterQuery(lot?.Invoke(), currentWorld, lotSize?.Invoke() ?? 64);
            var values = currentWorld.Objects.Values;
            var result = new PluginObject[values.Count];
            var index = 0;
            foreach (var item in values)
                result[index++] = Describe(item, shelter);
            return result;
        }
    }

    private PluginInteraction DescribeInteraction(XPerson sim, XObject target, ActionQueueSlot action)
    {
        var tableEntry = World.EffectiveInteractions(target)?.Interactions
            .FirstOrDefault(entry => entry.TtaIndex == action.RawDword10);
        float[] deltas;
        if (action.EvaluatedAdvertisements is { } evaluated)
        {
            deltas = FindBestInteractionPrimitive.EvaluateMotiveDeltas(sim, evaluated);
        }
        else if (tableEntry is not null)
        {
            var record = InteractionRecord.FromTtab(tableEntry, passed: true);
            deltas = FindBestInteractionPrimitive.EvaluateMotiveDeltas(sim, record.Advertisement);
        }
        else
        {
            deltas = new float[16];
        }
        return new PluginInteraction(action.RawDword10, action.ActionText ?? tableEntry?.Name ?? "", action.Parameters[0], false)
        {
            EnglishName = ResolveEnglishInteractionName(target, action.RawDword10) ?? tableEntry?.Name ?? action.ActionText,
            AutonomyThreshold = tableEntry is null ? 100 : (int)tableEntry.AutonomyThreshold,
            AutoFirst = tableEntry is not null && (tableEntry.Flags & 0x100) != 0,
            Joinable = tableEntry is not null && (tableEntry.Flags & 2) != 0,
            MotiveDeltas = deltas,
        };
    }

    public IReadOnlyList<PluginInteraction> GetInteractions(short simId, short objectId)
    {
        var sim = HouseholdSim(simId);
        var clicked = World.ObjectById(objectId) ?? throw new ArgumentException($"No object {objectId} on this lot");
        var target = InteractionMenus.Target(World, clicked);
        if (target.Position.X < 0 || target.Position.Y < 0) return [];
        var described = Describe(target);
        return InteractionMenus.Read(World, sim, target)
            .Select(action => DescribeInteraction(sim, target, action))
            .Where(entry => interactionAllowed(simId, described, entry)).ToArray();
    }

    public IReadOnlyList<string> GetDefinedInteractions(short objectId)
    {
        var item = World.ObjectById(objectId) ?? throw new ArgumentException($"No object {objectId} on this lot");
        var interactions = item.TypeRecord?.Interactions?.Interactions;
        if (interactions is null || interactions.Count == 0)
            return [];
        return interactions
            .Select(static entry => entry.Name)
            .Where(static name => !string.IsNullOrWhiteSpace(name))
            .Select(static name => name!)
            .ToArray();
    }

    public bool TryQueueInteraction(short simId, short objectId, int interactionId, short param0 = 0, bool global = false)
        => QueueInteraction(simId, objectId, interactionId, param0, global, null) is not null;

    public int? QueueNamedInteraction(short simId, short objectId, PluginInteraction interaction, string name)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Length > 64 || name.Any(char.IsControl))
            throw new ArgumentException("Invalid action name", nameof(name));
        return QueueInteraction(simId, objectId, interaction.Id, interaction.Param0, interaction.Global, name);
    }

    private int? QueueInteraction(short simId, short objectId, int interactionId, short param0, bool global, string? name)
    {
        if (global || interactionId is < 0 or > byte.MaxValue || World.HasVisibleBlockingDialog) return null;
        var sim = HouseholdSim(simId);
        var clicked = World.ObjectById(objectId);
        if (clicked is null) return null;
        var target = InteractionMenus.Target(World, clicked);
        var choice = InteractionMenus.Read(World, sim, target).FirstOrDefault(action =>
            action.RawDword10 == interactionId && action.Parameters[0] == param0);
        if (choice is null || !interactionAllowed(simId, Describe(target), DescribeInteraction(sim, target, choice))) return null;
        ActionQueueSlot? queued;
        if (name is not null && World.IsImmediateMenuInteraction(choice))
        {
            var previous = sim.ActionQueue.Select(slot => slot.Sequence).ToHashSet();
            if (!World.RunImmediateMenuInteraction(sim, choice)) return null;
            queued = sim.ActionQueue.FirstOrDefault(slot => slot.Owner is not null && !previous.Contains(slot.Sequence));
            if (queued is null) return null;
        }
        else
        {
            if (!World.EnqueueInteractionAction(sim, choice)) return null;
            queued = sim.ActionQueue[(sim.ActionQueueEnd - 1) & 7];
        }
        if (name is not null)
        {
            queued.ActionText = name;
            queued.Flags |= 0x80;
        }
        return queued.Sequence;
    }

    public void PracticeCreativity(short simId, int points)
    {
        if (points is < 1 or > 100) throw new ArgumentOutOfRangeException(nameof(points));
        var sim = HouseholdSim(simId);
        sim[PersonData.CreativitySkill] = (short)Math.Min(1000, sim[PersonData.CreativitySkill] + points);
    }

    private static bool HasPlayerOrderedWork(XPerson sim)
    {
        if (sim.CurrentActionRecord is { Owner: not null } active &&
            (active.Threshold > AutonomousPriority || sim.ActivePriority > AutonomousPriority))
            return true;
        var current = sim.ActionQueueCurrent;
        var end = sim.ActionQueueEnd;
        for (var idx = current; unchecked((uint)(idx - current)) < unchecked((uint)(end - current)) && idx - current < 8; idx++)
        {
            var slot = sim.ActionQueue[idx & 7];
            if (slot.Owner is not null && slot.Threshold > AutonomousPriority)
                return true;
        }
        return false;
    }

    public bool TryQueueAutonomousInteraction(short simId, short objectId, int interactionId, short param0 = 0)
    {
        if (!FreeWill || interactionId is < 0 or > byte.MaxValue || World.HasVisibleBlockingDialog) return false;
        var sim = HouseholdSim(simId);
        if (sim[PersonData.IsPersonAtWorkSchool] != 0 || sim[PersonData.JobData] != 0) return false;
        if (HasPlayerOrderedWork(sim)) return false;
        var clicked = World.ObjectById(objectId);
        if (clicked is null) return false;
        var target = InteractionMenus.Target(World, clicked);
        if (target.Position.X < 0 || target.Position.Y < 0 || target[ObjectData.LockoutCount] >= 1) return false;
        var described = Describe(target);
        var choice = InteractionMenus.Read(World, sim, target).FirstOrDefault(action =>
            action.RawDword10 == interactionId && action.Parameters[0] == param0);
        if (choice is null) return false;
        var offered = DescribeInteraction(sim, target, choice);
        if (!interactionAllowed(simId, described, offered)) return false;
        choice.Threshold = AutonomousPriority;
        return World.EnqueueInteractionAction(sim, choice);
    }

    public bool TryCancelAutonomousAction(short simId)
    {
        if (!FreeWill || World.HasVisibleBlockingDialog) return false;
        var sim = HouseholdSim(simId);
        if (sim[PersonData.NonInterruptible] != 0 || HasPlayerOrderedWork(sim)) return false;
        if (sim.CurrentActionRecord is not { Owner: not null } current) return false;
        if (current.Threshold > AutonomousPriority || sim.ActivePriority > AutonomousPriority) return false;
        return World.CancelInteractionAction(sim, current.Sequence);
    }

    internal bool TryRegisterBalloonIcon(int spriteId, byte[] coverage, bool flashes = false)
    {
        if (world() is not { GlobalSprites: { } sprites } current || spriteId is < 1000 or > short.MaxValue ||
            coverage is not { Length: 48 * 32 } || sprites.Find(ResourceType.Palt, 9) is not { } palette) return false;
        var id = (ushort)spriteId;
        var data = BalloonIcon.Encode(coverage, Palette.Read(sprites, palette).Colors, flashes);
        if (sprites.Find(ResourceType.Spr1, id) is { } existing) return existing.Data.Span.SequenceEqual(data);
        current.GlobalSprites = sprites.WithAddedChunk(ResourceType.Spr1, id, data);
        return true;
    }

    internal bool TryRegisterToddlerThought(PluginToddlerThought thought, int spriteId, byte[] coverage)
    {
        if (!Enum.IsDefined(thought) || world() is not { } current || !TryRegisterBalloonIcon(spriteId, coverage, true)) return false;
        current.ToddlerThoughts[(ToddlerThought)thought] = ((short)spriteId, 2);
        return true;
    }

    public bool TryShowToddlerNeed(short simId, int durationTicks = 90)
    {
        if (world() is not { } current || Persons().FirstOrDefault(p => p.Id == simId) is not { Youth: YouthStage.Toddler, RuntimeSlots.Count: > 0 } toddler ||
            toddler.RuntimeSlots[0] is var slot && slot.ReadWord(0x10) != 0 && slot.ReadWord(0x34) >= 2 ||
            !ToddlerThoughts.Show(current, toddler, slot, true)) return false;
        slot.WriteWord(0x34, 1);
        slot.ActivateForTicks(Math.Clamp(durationTicks, 15, 240));
        current.DisplayRefreshRequested = true;
        return true;
    }

    public bool TryShowSimBalloon(
        short simId,
        PluginBalloonStyle style,
        short? targetObjectId = null,
        int? spriteId = null,
        bool crossedOut = false,
        int durationTicks = 90) =>
        ShowBalloon(simId, style, targetObjectId, spriteId, crossedOut, durationTicks, null);

    public bool TryShowSimMemory(short simId, uint simGuid, int durationTicks = 90) =>
        simGuid != 0 && registry()?.Find(simGuid)?.Definition[ObjdField.Type] == XPerson.PersonType &&
        ShowBalloon(simId, PluginBalloonStyle.Thought, null, null, false, durationTicks, unchecked((int)simGuid));

    private bool ShowBalloon(short simId, PluginBalloonStyle style, short? targetObjectId,
        int? spriteId, bool crossedOut, int durationTicks, int? selector)
    {
        if (world() is not { } currentWorld) return false;
        var person = Persons().FirstOrDefault(p => p.Id == simId && p[PersonData.IsGhost] == 0);
        if (person is null || person.RuntimeSlots.Count == 0) return false;
        if (person[PersonData.IsPersonAtWorkSchool] != 0 || person[PersonData.JobData] != 0) return false;

        var slot = person.RuntimeSlots[0];
        if (slot.ReadWord(0x10) != 0 && (slot.ReadWord(0x34) >= 2 || slot.ReadWord(0x14) is >= 800 and <= 829))
            return false;

        short balloonSpriteId = style switch
        {
            PluginBalloonStyle.Thought => 100,
            PluginBalloonStyle.Scream => 101,
            PluginBalloonStyle.Speech => 102,
            _ => 0,
        };
        short labelSpriteId = crossedOut ? (short)103 : (short)0;
        var ticks = Math.Clamp(durationTicks, 15, 240);

        if (targetObjectId is { } objId)
        {
            var clicked = currentWorld.ObjectById(objId);
            if (clicked is null) return false;
            var root = clicked.MultiTileMasterId != 0
                ? (currentWorld.ObjectById(clicked.MultiTileMasterId) ?? clicked)
                : clicked;
            if (root.TypeRecord is not { } type) return false;
            selector = type.AlternativeTypeKey ?? ResolveBalloonMasterTypeKey(currentWorld, type.Key);
        }

        if (selector is { } typeKey && typeKey != 0)
        {
            slot.WriteWord(0x34, 1);
            slot.SetSelectorSprite(typeKey);
            slot.WriteWord(0x2c, balloonSpriteId);
            slot.WriteWord(0x30, labelSpriteId);
            slot.WriteWord(0x38, 1);
            slot.ActivateForTicks(ticks);
            currentWorld.DisplayRefreshRequested = true;
            return true;
        }

        if (spriteId is { } sprId and > 0 and <= ushort.MaxValue)
        {
            if (person.Youth == YouthStage.Toddler && ToddlerThoughts.IsNeed(sprId)) return TryShowToddlerNeed(simId, durationTicks);
            var spritesFile = currentWorld.GlobalSprites;
            var chunk = spritesFile?.Find(ResourceType.Spr1, (ushort)sprId);
            if (chunk is null) return false;
            var frameCount = Sprite.Read(spritesFile!, chunk).Frames.Count / 3;
            if (frameCount <= 0) return false;

            slot.WriteWord(0x34, 1);
            slot.SetRendererSprite((short)sprId, frameCount, backwards: false, balloonSpriteId, labelSpriteId, flag: true);
            slot.ActivateForTicks(ticks);
            currentWorld.DisplayRefreshRequested = true;
            return true;
        }

        return false;
    }

    private int ResolveBalloonMasterTypeKey(SimulationWorld currentWorld, int typeKey)
    {
        var loadedType = currentWorld.WalkOrder.Select(item => item.TypeRecord).FirstOrDefault(type => type?.Key == typeKey);
        if (loadedType?.AlternativeTypeKey is { } loadedAlternative) return loadedAlternative;
        var objectReg = registry();
        var entry = objectReg?.Find(unchecked((uint)typeKey));
        var alternative = entry is null ? null : objectReg?.FindAlternativeType(entry);
        return alternative is null ? typeKey : unchecked((int)alternative.Guid);
    }

    private PluginQueuedAction DescribeQueuedAction(ActionQueueSlot slot, short fallbackPriority)
    {
        var target = slot.Owner is null ? null : InteractionMenus.Target(World, slot.Owner);
        var tableEntry = target is null
            ? null
            : World.EffectiveInteractions(target)?.Interactions.FirstOrDefault(entry => entry.TtaIndex == slot.RawDword10);
        var name = slot.ActionText ?? tableEntry?.Name ?? "";
        var english = target is null ? name : (ResolveEnglishInteractionName(target, slot.RawDword10) ?? tableEntry?.Name ?? name);
        var priority = (short)Math.Max(slot.Threshold, fallbackPriority);
        return new PluginQueuedAction(
            slot.Sequence,
            target?.Id ?? slot.Owner?.Id ?? 0,
            unchecked((uint)(target?.TypeRecord?.Key ?? slot.Owner?.TypeRecord?.Key ?? 0)),
            slot.RawDword10,
            slot.Parameters.Length > 0 ? slot.Parameters[0] : (short)0,
            name,
            english,
            priority,
            priority <= AutonomousPriority);
    }

    private PluginSimCareer? DescribeCareer(XPerson person, int cachedFamilyFriends)
    {
        if (person[PersonData.PersonType] is < 0 or > 1 || person[PersonData.Gender] >= 2) return null;
        if (person.Youth == YouthStage.Toddler && PersonAgeCategory.IsChild(person)) return null;
        var isSchool = PersonAgeCategory.IsChild(person);
        var jobType = person[PersonData.JobType];
        var level = person[PersonData.JobPromotionLevel];
        var performance = person[PersonData.JobPerformance];
        var career = World.CareerHost;
        if (isSchool)
        {
            return new PluginSimCareer(
                JobType: jobType,
                JobLevel: level,
                JobPerformance: performance,
                IsSchool: true,
                StartHour: 8,
                EndHour: 15,
                Salary: 0,
                FriendsRequired: 0,
                FamilyFriends: cachedFamilyFriends,
                SkillRequirements: new short[6]);
        }
        if (jobType == 0 || career?.CareerExists(jobType) != true)
        {
            return new PluginSimCareer(
                JobType: 0,
                JobLevel: 0,
                JobPerformance: performance,
                IsSchool: false,
                StartHour: null,
                EndHour: null,
                Salary: 0,
                FriendsRequired: 0,
                FamilyFriends: cachedFamilyFriends,
                SkillRequirements: new short[6]);
        }
        var salary = (int?)(career.JobData(jobType, level, 1));
        var startHour = (int?)(career.JobData(jobType, level, 12));
        var endHour = (int?)(career.JobData(jobType, level, 13));
        var nextLevel = (short)(level + 1);
        var hasNext = career.JobData(jobType, nextLevel, 0) is not null &&
                      career.JobData(jobType, nextLevel, 2) is not null;
        var friendsReq = hasNext ? (int)(career.JobData(jobType, nextLevel, 2) ?? 0) : 0;
        var skillReq = new short[6];
        if (hasNext)
        {
            for (var i = 0; i < 6; i++)
                skillReq[i] = career.JobData(jobType, nextLevel, (short)(i + 3)) ?? 0;
        }
        return new PluginSimCareer(
            JobType: jobType,
            JobLevel: level,
            JobPerformance: performance,
            IsSchool: false,
            StartHour: startHour,
            EndHour: endHour,
            Salary: salary,
            FriendsRequired: friendsReq,
            FamilyFriends: cachedFamilyFriends,
            SkillRequirements: skillReq);
    }

    public IReadOnlyList<PluginSimProfile> AllSims
    {
        get
        {
            var currentWorld = World;
            var familyChunk = family();
            var friendsCount = familyFriends?.Invoke() ?? 0;
            var shelter = SceneExporter.CaptureShelterQuery(lot?.Invoke(), currentWorld, lotSize?.Invoke() ?? 64);
            var result = new List<PluginSimProfile>();
            foreach (var person in Persons())
            {
                if (person[PersonData.IsGhost] != 0) continue;
                var gender = person[PersonData.Gender];
                var isDog = (gender & 2) != 0;
                var isCat = (gender & 4) != 0;
                var isChild = !isDog && !isCat && PersonAgeCategory.IsChild(person);
                var personType = person[PersonData.PersonType];
                var isHousehold = familyChunk is { } chunk && (ushort)person[PersonData.FamilyNumber] == chunk;
                var isNpc = !isHousehold && personType >= 2;
                var isVisitor = !isHousehold && !isNpc;
                var motives = new short[16];
                for (var m = 0; m < 16; m++)
                    motives[m] = (short)Math.Clamp((int)MathF.Round(person.Motives[m]), -100, 100);
                var active = person.CurrentActionRecord is { Owner: not null } cur
                    ? DescribeQueuedAction(cur, person.ActivePriority)
                    : null;
                var queue = new List<PluginQueuedAction>();
                var qCur = person.ActionQueueCurrent;
                var qEnd = person.ActionQueueEnd;
                for (var idx = qCur; unchecked((uint)(idx - qCur)) < unchecked((uint)(qEnd - qCur)) && idx - qCur < 8; idx++)
                {
                    var slot = person.ActionQueue[idx & 7];
                    if (slot.Owner is not null)
                        queue.Add(DescribeQueuedAction(slot, 0));
                }
                var roomId = person.Position.X >= 0 && person.Position.Y >= 0
                    ? currentWorld.RoomAtTile(person.Position.X >> 4, person.Position.Y >> 4, person.Position.Height)
                    : person[ObjectData.Room];

                result.Add(new PluginSimProfile(
                    ObjectId: person.Id,
                    NeighborId: person[PersonData.NeighborId],
                    Guid: unchecked((uint)(person.TypeRecord?.Key ?? 0)),
                    Name: Name(person),
                    Household: isHousehold,
                    Visitor: isVisitor,
                    Npc: isNpc,
                    Child: isChild,
                    Dog: isDog,
                    Cat: isCat,
                    Greeted: isHousehold || person[PersonData.GreetStatus] != 0,
                    X: person.Position.X >> 4,
                    Y: person.Position.Y >> 4,
                    Level: person.Position.Height,
                    RoomId: roomId,
                    Outside: Outside(person),
                    Sheltered: shelter.IsSheltered(person.Position),
                    Sitting: person[PersonData.Sitting] != 0,
                    Asleep: person.Motives[(int)Motive.SleepState] < 0,
                    AtWorkOrSchool: person[PersonData.IsPersonAtWorkSchool] != 0 || person[PersonData.JobData] != 0,
                    Priority: Math.Max(person[PersonData.Priority], person.ActivePriority),
                    NonInterruptible: person.Huggle != null || person.Play != null || person[PersonData.NonInterruptible] != 0,
                    RouteResult: person[PersonData.RouteResult],
                    Neat: person[PersonData.NeatQuietPersonality],
                    Outgoing: person[PersonData.OutgoingFriendlyPersonality],
                    Active: person[PersonData.ActivePlayfulPersonality],
                    Playful: person[PersonData.PlayfulSmartPersonality],
                    Nice: person[PersonData.NiceLoyalPersonality],
                    Cooking: person[PersonData.CookingHouseBrokenSkill],
                    Mechanical: person[PersonData.MechanicalTricksSkill],
                    Charisma: person[PersonData.CharismaObedienceSkill],
                    Body: person[PersonData.BodyFurnitureSkill],
                    Logic: person[PersonData.LogicSkill],
                    Creativity: person[PersonData.CreativitySkill],
                    Cleaning: person[PersonData.CleaningSkill],
                    Motives: motives,
                    Career: isHousehold ? DescribeCareer(person, friendsCount) : null,
                    CurrentAction: active,
                    ActionQueue: queue)
                {
                    EverydayClothes = person[PersonData.CurrentOutfit] == 0 && person.PresentationCharacter == null,
                    YouthStage = isChild ? (PluginYouthStage)person.Youth : PluginYouthStage.Child,
                    Gender = (short)(gender & 1),
                    FemalePreference = person[PersonData.FemalePreferenceHotDate],
                    MalePreference = person[PersonData.MalePreferenceHotDate],
                    RomanceInterest = person[PersonData.IRomanceHotDate],
                    PartyInterest = person[PersonData.IPartiesHotDate],
                    MusicInterest = person[PersonData.IMusic],
                    TechInterest = person[PersonData.ITechnologyHotDate],
                });
            }
            return result;
        }
    }

    public IReadOnlyList<PluginSimRelationship> GetRelationships(short simId)
    {
        var currentWorld = World;
        var person = Persons().FirstOrDefault(candidate => candidate.Id == simId && candidate[PersonData.IsGhost] == 0)
            ?? throw new ArgumentException($"Sim {simId} is not on this lot");
        if (!currentWorld.Neighbors.TryGetValue(person[PersonData.NeighborId], out var owner))
            return [];
        var familyChunk = family();
        var liveByNeighbor = Persons()
            .Where(p => p[PersonData.IsGhost] == 0 && p[PersonData.NeighborId] > 0)
            .GroupBy(p => p[PersonData.NeighborId])
            .ToDictionary(g => g.Key, g => g.First());
        var list = new List<PluginSimRelationship>();
        foreach (var pair in owner.Relationships.Snapshot())
        {
            if (pair.Key is <= 0 or > short.MaxValue) continue;
            var targetId = (short)pair.Key;
            if (targetId == owner.Id || !currentWorld.Neighbors.TryGetValue(targetId, out var target)) continue;
            var daily = pair.Value.Count > 0 ? pair.Value[0] : 0;
            var crush = pair.Value.Count > 1 && pair.Value[1] != 0;
            var lifetime = pair.Value.Count > 2 ? pair.Value[2] : 0;
            var love = pair.Value.Count > 3 && pair.Value[3] != 0;
            var reverseDaily = target.Relationships.Count(owner.Id) > 0 ? target.Relationships.Get(owner.Id, 0) : 0;
            var live = liveByNeighbor.GetValueOrDefault(targetId);
            var isHousehold = live is not null
                ? familyChunk is { } chunk && (ushort)live[PersonData.FamilyNumber] == chunk
                : familyChunk is { } fChunk && (ushort)target.PersonData.ElementAtOrDefault((int)PersonData.FamilyNumber) == fChunk;
            var targetName = live is not null ? Name(live) : SimulationWorld.CharacterName(target.Name,
                registry()?.Find(unchecked((uint)target.TypeRecordKey))?.CatalogString(0, (byte)LanguageCode));
            var mutual = daily >= currentWorld.FriendshipThreshold && reverseDaily >= currentWorld.FriendshipThreshold;
            list.Add(new PluginSimRelationship(
                TargetNeighborId: targetId,
                TargetObjectId: live?.Id,
                TargetName: targetName,
                Household: isHousehold,
                Daily: daily,
                ReverseDaily: reverseDaily,
                Lifetime: lifetime,
                MutualFriend: mutual,
                Crush: crush,
                Love: love));
        }
        return list;
    }

    public bool TryCharge(int amount)
    {
        if (world()?.FamilyBudget is not { } budget || amount <= 0 || amount > budget.ReadFamilyBudget()) return false;
        budget.AlterFamilyBudget(0, amount);
        return true;
    }

    public bool TryPay(int amount)
    {
        if (world()?.FamilyBudget is not { } budget || amount <= 0 || amount > 100_000 || budget.ReadFamilyBudget() > int.MaxValue - amount) return false;
        budget.AlterFamilyBudget(0, -amount);
        return true;
    }

    public IReadOnlyList<PluginActor> Actors
    {
        get
        {
            if (world() is not { } currentWorld)
                return [];
            var currentLot = lot?.Invoke();
            var size = lotSize?.Invoke() ?? 64;
            var shelter = SceneExporter.CaptureShelterQuery(currentLot, currentWorld, size);
            return Persons().Select(person => new PluginActor(
                person.Id,
                person.Position.X / 16f,
                person.Position.Y / 16f,
                person.Position.Height,
                false,
                PersonAgeCategory.IsChild(person),
                false)
            {
                Outside = Outside(person),
                Sheltered = shelter.IsSheltered(person.Position),
                WearingOutdoorSuit = wearingOutdoorSuit?.Invoke(person) ?? false,
            }).ToArray();
        }
    }

    private XObject LotObject(short objectId, int? index)
    {
        var item = World.ObjectById(objectId) ?? throw new ArgumentException("Object no longer exists");
        if (index is { } attribute && (attribute < 0 || attribute >= item.Attributes.Length))
            throw new ArgumentOutOfRangeException(nameof(index));
        return item;
    }

    private readonly Dictionary<short, string> placedObjectOwners = new();

    private static bool IsPackOrBaseGameObject(string? source, string packId)
    {
        if (source is null) return false;
        var normalized = source.Replace('\\', '/');
        if (normalized.Contains("/Downloads/" + packId + "/", StringComparison.OrdinalIgnoreCase))
            return true;
        return !normalized.Contains("/Downloads/", StringComparison.OrdinalIgnoreCase);
    }

    public short? TryPlaceOwnedObject(string packId, uint guid, int tileX, int tileY, int level, short direction, short? clearForSimId)
    {
        if (world() is not { } currentWorld || level < 1) return null;
        var source = registry()?.Find(guid)?.Source;
        if (!IsPackOrBaseGameObject(source, packId))
            throw new ArgumentException("Only this pack's own or base game objects may be placed");
        using var savedTypes = currentWorld.BeginSavedObjectTypeRegistrationScope();
        var group = currentWorld.ObjectGroupFactory?.Invoke(unchecked((int)guid));
        if (group is { Count: 0 }) return null;
        XObject root;
        if (group is { Count: > 0 })
        {
            root = group[0];
        }
        else
        {
            if (currentWorld.ObjectFactory?.Invoke(unchecked((int)guid)) is not { } single) return null;
            currentWorld.Add(single);
            currentWorld.InitializeCreatedObject(single);
            group = [single];
            root = single;
        }
        var actor = clearForSimId is { } simId ? currentWorld.ObjectById(simId) as XPerson : null;
        var maxCoord = (lotSize?.Invoke() ?? 64) - 2;
        var placed = false;
        try
        {
            var baseFacing = (short)(direction & 6);
            var facings = actor is not null
                ? new short[] { 0, 2, 4, 6 }.OrderBy(d =>
                {
                    var spotPxX = tileX * 16 + 8;
                    var spotPxY = tileY * 16 + 8;
                    var (fx, fy) = d switch { 0 => (0, -1), 2 => (1, 0), 4 => (0, 1), _ => (-1, 0) };
                    return -((fx * (actor.Position.X - spotPxX)) + (fy * (actor.Position.Y - spotPxY)));
                }).ToArray()
                : [baseFacing, (short)((baseFacing + 2) & 6), (short)((baseFacing + 4) & 6), (short)((baseFacing + 6) & 6)];

            for (var radius = 0; radius <= 3 && !placed; radius++)
            for (var dy = -radius; dy <= radius && !placed; dy++)
            for (var dx = -radius; dx <= radius && !placed; dx++)
            {
                if (Math.Max(Math.Abs(dx), Math.Abs(dy)) != radius) continue;
                var cx = tileX + dx;
                var cy = tileY + dy;
                if (cx < 1 || cy < 1 || cx > maxCoord || cy > maxCoord) continue;
                var spot = new ObjectPosition((short)(cx * 16 + 8), (short)(cy * 16 + 8), (sbyte)level);
                if (!currentWorld.RoomIsOutside(currentWorld.RoomAtTile(cx, cy, level)) && level == 1)
                {
                }
                foreach (var facing in facings)
                {
                    currentWorld.FaceCreatedObject(root, group, facing);
                    if (!currentWorld.CanPlaceCreatedObject(root, spot, actor)) continue;
                    currentWorld.PlaceCreatedObject(root, spot);
                    placed = true;
                    break;
                }
            }
            if (placed) placedObjectOwners[root.Id] = packId;
            return placed ? root.Id : null;
        }
        finally
        {
            if (!placed) currentWorld.RemoveCreatedObjectGroup(root);
        }
    }

    public bool TryRemoveOwnedObject(string packId, short objectId)
    {
        if (world() is not { } currentWorld) return false;
        if (currentWorld.ObjectById(objectId) is not { } existing) return false;
        var source = existing.TypeRecord is { } type ? registry()?.Find(unchecked((uint)type.Key))?.Source : null;
        var root = existing.MultiTileMasterId != 0 ? (currentWorld.ObjectById(existing.MultiTileMasterId) ?? existing) : existing;
        var ownsPlaced = placedObjectOwners.TryGetValue(root.Id, out var ownerPack) && string.Equals(ownerPack, packId, StringComparison.Ordinal);
        if (!ownsPlaced && (source is null || !source.Replace('\\', '/').Contains("/Downloads/" + packId + "/", StringComparison.OrdinalIgnoreCase)))
            throw new ArgumentException("Only this pack's own objects may be removed");
        if (existing[ObjectData.UseCount] > 0) return false;
        if (root[ObjectData.UseCount] > 0) return false;
        var seen = new HashSet<short> { root.Id };
        for (var nextId = root.MultiTileNextId; nextId != 0 && seen.Add(nextId); )
        {
            if (currentWorld.ObjectById(nextId) is not { } part) break;
            if (part[ObjectData.UseCount] > 0) return false;
            nextId = part.MultiTileNextId;
        }
        placedObjectOwners.Remove(root.Id);
        currentWorld.RemoveCreatedObjectGroup(root);
        return true;
    }

    public string? ResolveSimSuit(short simId, char categoryPrefix, int bodyStringIndex)
    {
        if (world()?.ObjectById(simId) is not XPerson person)
            return null;
        return resolveSimSuit?.Invoke(person, categoryPrefix, bodyStringIndex);
    }

    public void SetSimAppearanceOverride(short simId, string? bodySuitSpec, bool animateSpin = true) =>
        setSimAppearanceOverride?.Invoke(simId, bodySuitSpec, animateSpin);

    public short GetObjectAttribute(short objectId, int index) => LotObject(objectId, index).Attributes[index];
    public void SetObjectAttribute(short objectId, int index, short value)
    {
        var item = LotObject(objectId, index);
        item.Attributes[index] = value;
        if (item.MultiTileMasterId == 0 && item.MultiTileNextId != 0 &&
            unchecked((ushort)item.Definition[(int)SimsEngine.Formats.ObjdField.SubIndex]) == ushort.MaxValue)
        {
            var seen = new HashSet<short> { item.Id };
            for (var nextId = item.MultiTileNextId; nextId != 0 && seen.Add(nextId); )
            {
                if (World.ObjectById(nextId) is not { } part) break;
                if (index >= 0 && index < part.Attributes.Length)
                    part.Attributes[index] = value;
                nextId = part.MultiTileNextId;
            }
        }
    }

    public void SetObjectGraphic(short objectId, short graphic)
    {
        var item = LotObject(objectId, null);
        var leadNumGraphics = item.Definition[(int)SimsEngine.Formats.ObjdField.NumGraphics];
        var isCatalogLead = item.MultiTileMasterId == 0 && item.MultiTileNextId != 0 &&
            unchecked((ushort)item.Definition[(int)SimsEngine.Formats.ObjdField.SubIndex]) == ushort.MaxValue;
        if (graphic < 0 || (!isCatalogLead && graphic >= leadNumGraphics))
            throw new ArgumentOutOfRangeException(nameof(graphic));
        if (graphic < leadNumGraphics || leadNumGraphics == 0)
            item[ObjectData.Graphic] = graphic;
        if (isCatalogLead)
        {
            var seen = new HashSet<short> { item.Id };
            for (var nextId = item.MultiTileNextId; nextId != 0 && seen.Add(nextId); )
            {
                if (World.ObjectById(nextId) is not { } part) break;
                if (graphic < part.Definition[(int)SimsEngine.Formats.ObjdField.NumGraphics])
                    part[ObjectData.Graphic] = graphic;
                nextId = part.MultiTileNextId;
            }
        }
    }
}
