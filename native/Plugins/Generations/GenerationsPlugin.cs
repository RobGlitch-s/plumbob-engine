using System.Globalization;
using System.Text.Json;
using SimsNative.Plugins;

namespace Local.Generations;

public sealed partial class GenerationsPlugin : ISimsPlugin
{
    private sealed record Lifespan(int ChildDays, int AdultDays, int ElderDays)
    {
        public int SchoolStart => Math.Max(2, ChildDays * 3 / 14);
        public int ElderStart => ChildDays + AdultDays - ElderDays;
    }

    private sealed record Looks(string[] Heads, string[] Bodies);
    private sealed record Configuration(Dictionary<string, Lifespan> Lifespans, int ReprieveDays, Dictionary<string, string> Captions,
        Dictionary<string, Words> Text, Looks ElderLooks, double ElderPace, string Candles);
    private sealed record PendingBaby(short ObjectId, uint FirstParent, uint SecondParent);
    private sealed record LotState(PendingBaby[] Babies, uint[] Dying, Dictionary<uint, short>? Hunger = null, Visit[]? Visits = null);

    internal const string SettingsPanel = "generations-settings";
    private const string LifespanKey = "lifespan";
    private const string DefaultLifespan = "normal";
    private const string AgingKey = "aging";
    private const string AgingOff = "off";
    private const string AgingOn = "on";
    private static readonly HashSet<uint> BabyGuids = [0x76f256c5, 0xc5f45aa3, 0x39e377cf];
    private const int HungerMotive = 7;
    private const int SurvivedHunger = -90;
    private const int EvaluationInterval = 15;
    private const double SeededAdultSpan = 0.6;
    private static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true };

    private IPluginContext context = null!;
    private Configuration configuration = null!;
    private PluginNewLook birthdayLook = null!;
    private readonly List<PendingBaby> babies = [];
    private readonly Dictionary<uint, long> dying = [];
    private readonly Dictionary<uint, short> hungerBefore = [];
    private readonly HashSet<uint> collapsed = [];
    private readonly HashSet<uint> household = [];
    private bool householdKnown;
    private readonly HashSet<short> legacyCribs = [];
    private bool reassertDying;
    private (int Month, int DayOfMonth)? lastDay;
    private int lastHouse;
    private long lastUpdate;
    private string? grownUpText;
    private int grownUpSequence;

    public void Initialize(IPluginContext context)
    {
        this.context = context;
        configuration = JsonSerializer.Deserialize<Configuration>(context.ReadPluginData("generations.json"), Json)
            ?? throw new InvalidDataException("Invalid Generations configuration");
        if (configuration.ReprieveDays < 1 || configuration.Captions is not { Count: > 0 } ||
            configuration.Text is null || !configuration.Text.ContainsKey("1") ||
            configuration.Text.Values.Any(words => words is not { Complete: true }) ||
            configuration.Lifespans is null || !configuration.Lifespans.ContainsKey(DefaultLifespan) ||
            configuration.ElderLooks is not { Heads.Length: > 0, Bodies: not null } || configuration.ElderPace is < 0.5 or > 1 ||
            string.IsNullOrWhiteSpace(configuration.Candles) ||
            configuration.Lifespans.Values.Any(span => span.ChildDays < 1 || span.ElderDays < 1 || span.AdultDays <= span.ElderDays))
            throw new InvalidDataException("Invalid Generations configuration");
        birthdayLook = new(configuration.ElderLooks.Heads, configuration.ElderLooks.Bodies)
        {
            Animation = "a2o-clotheschange+elder-birthday", Onlookers = ("a2o-happy-clap+elder-party", "c2o-happy-clap+elder-party")
        };
        PublishSettings();
    }

    internal const string ElderAge = "elder";

    public PluginCreationAge CreationAge => new(ElderAge, configuration.ElderLooks.Heads, configuration.ElderLooks.Bodies)
    {
        ToddlerOutfits = [.. Enumerable.Range(0, 4).Select(ToddlerOutfit)]
    };

    public void OnSimsCreated(IReadOnlyList<PluginCreatedSim> sims)
    {
        var people = PeopleStore.Read(context.NeighborhoodValues);
        foreach (var sim in sims)
            people.Add(sim.Guid, sim.ToddlerOutfit is { } clothes
                ? new Person(sim.Guid) { Name = sim.Name, Female = sim.Female, Child = true, FromCrib = true, Clothes = clothes }
                : new Person(sim.Guid) { Name = sim.Name, Female = sim.Female, Elder = true, Days = Span.ElderStart });
        PeopleStore.Write(context.NeighborhoodValues, people);
        familyTree = null;
        related.Clear();
    }

    public void OnToddlerDressed(uint guid, int outfit)
    {
        var people = PeopleStore.Read(context.NeighborhoodValues);
        people[guid].Clothes = outfit;
        PeopleStore.Write(context.NeighborhoodValues, people);
    }

    private string LifespanName =>
        context.NeighborhoodValues.TryGetValue(LifespanKey, out var name) && configuration.Lifespans.ContainsKey(name)
            ? name
            : DefaultLifespan;

    private bool Aging => context.NeighborhoodValues.TryGetValue(AgingKey, out var aging) && aging == AgingOn;

    private Lifespan Span => configuration.Lifespans[LifespanName];

    private string Caption =>
        configuration.Captions.TryGetValue(context.LanguageCode.ToString(CultureInfo.InvariantCulture), out var caption)
            ? caption
            : configuration.Captions.TryGetValue("1", out var english) ? english : configuration.Captions.Values.First();

    private Words Words =>
        configuration.Text.TryGetValue(context.LanguageCode.ToString(CultureInfo.InvariantCulture), out var words)
            ? words
            : configuration.Text["1"];

    private Dictionary<uint, Person>? familyTree;
    private readonly Dictionary<(uint, uint), bool> related = [];

    public bool AreRelatives(uint firstGuid, uint secondGuid)
    {
        var key = firstGuid < secondGuid ? (firstGuid, secondGuid) : (secondGuid, firstGuid);
        if (!related.TryGetValue(key, out var result))
        {
            familyTree ??= PeopleStore.Read(context.NeighborhoodValues);
            related[key] = result = Kin(firstGuid, secondGuid, familyTree);
        }
        return result;
    }

    public void OnWorldLoaded()
    {
        ResetLot();
        if (context.Simulation.House <= 0) return;
        RegisterStoryIcons();
        RegisterNurseryIcons();
        RegisterFamilyIcons();
    }

    private void ResetLot()
    {
        if (lastHouse != 0)
        {
            visits.Clear();
            FamilyReset();
        }
        household.Clear();
        manners.Clear();
        toysInUse.Clear();
        lastToddlerRequest.Clear();
        pleas.Clear();
        collecting.Clear();
        hungerMinute = null;
        legacyCribs.Clear();
        familyTree = null;
        related.Clear();
        householdKnown = false;
        lastDay = null;
        lastHouse = 0;
        grownUpText = null;
        lastPublished = null;
    }

    public byte[]? SaveState() =>
        JsonSerializer.SerializeToUtf8Bytes(new LotState(babies.ToArray(), dying.Keys.ToArray(),
            hungerBefore.Where(pair => dying.ContainsKey(pair.Key)).ToDictionary(pair => pair.Key, pair => pair.Value), visits.ToArray()));

    public void LoadState(int savedStateVersion, byte[] data)
    {
        babies.Clear();
        visits.Clear();
        dying.Clear();
        hungerBefore.Clear();
        collapsed.Clear();
        ResetLot();
        var state = JsonSerializer.Deserialize<LotState>(data, Json);
        if (state?.Visits is { } savedVisits) visits.AddRange(savedVisits);
        restoreGestures = visits.Count != 0;
        if (state?.Babies is { } savedBabies) babies.AddRange(savedBabies);
        if (state?.Dying is { } savedDying)
            foreach (var guid in savedDying) dying[guid] = 0;
        if (state?.Hunger is { } savedHunger)
            foreach (var (guid, hunger) in savedHunger) hungerBefore[guid] = hunger;
        reassertDying = dying.Count > 0;
        PublishSettings();
    }

    public void OnBabyParents(short babyObjectId, short firstParentSimId, short secondParentSimId)
    {
        var sims = context.Simulation.AllSims;
        var first = sims.FirstOrDefault(sim => sim.ObjectId == firstParentSimId)?.Guid ?? 0;
        var second = sims.FirstOrDefault(sim => sim.ObjectId == secondParentSimId)?.Guid ?? 0;
        if (first == 0 && second == 0) return;
        babies.RemoveAll(baby => baby.ObjectId == babyObjectId);
        babies.Add(new PendingBaby(babyObjectId, first, second));
    }

    private readonly List<Farewell> farewells = [];
    private readonly Dictionary<short, ElderManner> manners = [];

    public void OnNaturalDeath(short simId)
    {
        farewells.RemoveAll(farewell => !farewell.Open);
        if (Farewell.Begin(context, simId) is { } farewell) farewells.Add(farewell);
    }

    public void OnTick(long update)
    {
        lastUpdate = update;
        if (context.Simulation.House > 0) ToySounds();
        if (update % EvaluationInterval != 0) return;
        var lot = context.Simulation;
        if (lot.House <= 0 || lot.SimlessBuildMode || lot.AwayLot)
        {
            if (lot.AwayLot && !lot.SimlessBuildMode)
            {
                var travelers = PeopleStore.Read(context.NeighborhoodValues);
                foreach (var sim in lot.AllSims)
                    if (sim.Household && sim.Child && !sim.Dog && !sim.Cat && travelers.TryGetValue(sim.Guid, out var saved))
                        ApplyYouth(sim, StageOf(saved, Span), false, saved);
            }
            if (lastHouse != 0) ResetLot();
            PublishClientState(lot, [], []);
            return;
        }
        var entering = lot.House != lastHouse;
        if (entering)
        {
            ResetLot();
            lastHouse = lot.House;
        }

        var sims = lot.AllSims.Where(sim => sim.Household && !sim.Dog && !sim.Cat && sim.Guid != 0).ToList();
        var people = PeopleStore.Read(context.NeighborhoodValues);
        var span = Span;
        UpdateVisits(lot, sims, people);
        FamilyTick(lot, sims);
        var aging = Aging;
        var elapsed = DaysPassed(lot);
        var passed = aging ? elapsed : 0;
        var previousCount = people.Count;
        Enroll(lot, sims, people, span);
        if (previousCount != people.Count) related.Clear();
        familyTree = people;
        var present = sims.Select(sim => sim.Guid).ToHashSet();
        bool Birthday(Person person) => aging && !person.Partied && !person.Elder &&
            person.Days == StageEnd(person, span) - 1;
        HashSet<short> blowingCandles = passed > 0 || sims.Any(sim => Birthday(people[sim.Guid])) ? lot.HouseholdSims
            .Where(sim => sim.Animation?.Contains(configuration.Candles, StringComparison.OrdinalIgnoreCase) == true)
            .Select(sim => sim.ObjectId)
            .ToHashSet() : [];
        foreach (var guid in household)
        {
            if (!present.Contains(guid) && people.TryGetValue(guid, out var gone) && !gone.Child) gone.Dead = true;
        }
        household.IntersectWith(present);
        foreach (var sim in sims)
        {
            var person = people[sim.Guid];
            person.Dead = false;
            person.Name = sim.Name;
            person.Female = sim.Gender != 0;
            var before = StageOf(person, span);
            person.Days += passed;
            if (passed > 0 && person.Partied)
            {
                person.Days--;
                person.Partied = false;
            }
            if (person.Elder)
            {
                if (!manners.TryGetValue(sim.ObjectId, out var manner))
                    manners[sim.ObjectId] = manner = new(lot, (float)configuration.ElderPace);
                manner.Active = sim.Active;
                context.SetManner(sim.ObjectId, manner);
            }
            if (elapsed > 0 && person.Elder && person.Pension > 0 && sim.Career is not { JobType: not 0 })
                lot.TryPay(person.Pension * elapsed);
            if (person.Child && !sim.Child)
            {
                person.Child = false;
                person.FromCrib = false;
                person.Days = Math.Max(person.Days, span.ChildDays);
                context.ShowNotice(sim.ObjectId, Words.GrownUpTitle, Words.GrownUpMessage(sim.Name));
            }
            else if (!person.Child && sim.Child)
            {
                person.Child = true;
                person.Elder = false;
                person.Pension = 0;
                if (manners.Remove(sim.ObjectId)) context.SetManner(sim.ObjectId, null);
            }
            if (Birthday(person) && blowingCandles.Contains(sim.ObjectId))
            {
                person.Days++;
                person.Partied = true;
            }
            if (sim.Child)
            {
                var stage = StageOf(person, span);
                ApplyYouth(sim, stage, before != stage, person);
                if (before != stage)
                {
                    grownUpText = Words.GrownUpMessage(sim.Name);
                    grownUpSequence++;
                }
            }
        }
        if (passed > 0)
        {
            var names = sims.Where(sim => Birthday(people[sim.Guid])).Select(sim => sim.Name).ToArray();
            if (names.Length > 0)
            {
                grownUpText = $"{Words.Birthday} - {string.Join(", ", names)}";
                grownUpSequence++;
            }
        }
        if (aging)
        {
            GrowUp(sims, people, span, blowingCandles);
            GrowElder(sims, people, span, blowingCandles);
        }
        FollowDying(sims, people, span);
        if (aging) GrowOld(sims, people, span);
        NeglectTick(lot, sims, people);
        if (entering)
            foreach (var item in lot.Objects)
                if (item.Guid == BlockWagon) context.SetObjectGraphic(item.ObjectId, context.GetObjectAttribute(item.ObjectId, 8));
        if (entering)
            foreach (var item in lot.Objects)
                if (IsNursery(item.Guid)) context.SetObjectGraphic(item.ObjectId, 0);
        if (!entering) ToddlerRequests(lot, sims, update, people);
        var pairs = lot.CarriedToddlers;
        foreach (var sim in sims)
        {
            var person = people[sim.Guid];
            if (entering && StageOf(person, span) == PluginYouthStage.Toddler)
                foreach (var item in lot.Objects.Where(o => (IsCrib(o.Guid) || IsNursery(o.Guid)) && o.ObjectId == o.LeadObjectId && o.Level == sim.Level))
                    if (lot.TryUseCrib(sim.ObjectId, item.ObjectId, 0, CribWords.Sleep, PluginCribAction.Restore, CribWords.Sleep)) break;
            if (entering && person.Carrier != 0 && sims.FirstOrDefault(x => x.Guid == person.Carrier) is { } holder &&
                holder.X == sim.X && holder.Y == sim.Y && lot.TryCarryToddler(holder.ObjectId, sim.ObjectId, restore: true))
                continue;
            var pair = pairs.FirstOrDefault(item => item.Toddler == sim.ObjectId && item.Attached);
            person.Carrier = pair == null ? 0 : sims.FirstOrDefault(x => x.ObjectId == pair.Holder)?.Guid ?? 0;
        }
        reassertDying = false;
        PeopleStore.Write(context.NeighborhoodValues, people);
        PublishClientState(lot, sims, people);
    }

    private int DaysPassed(IPluginSimulation lot)
    {
        if (lot.Month <= 0 || lot.DayOfMonth <= 0) return 0;
        var day = (lot.Month, lot.DayOfMonth);
        var previous = lastDay;
        lastDay = day;
        if (previous is not { } last || last == day) return 0;
        return last.Month == day.Month && day.DayOfMonth - last.DayOfMonth == 2 ? 2 : 1;
    }

    private void Enroll(IPluginSimulation lot, List<PluginSimProfile> sims, Dictionary<uint, Person> people, Lifespan span)
    {
        if (!householdKnown && babies.Count == 0)
            foreach (var item in lot.Objects)
                if (BabyGuids.Contains(item.Guid)) legacyCribs.Add(item.ObjectId);
        var leftLegacyCrib = legacyCribs.Count > 0 && legacyCribs.RemoveWhere(id =>
            !lot.Objects.Any(item => item.ObjectId == id && BabyGuids.Contains(item.Guid))) > 0;
        if (babies.Count > 0)
        {
            var cribs = lot.Objects.Where(item => BabyGuids.Contains(item.Guid)).Select(item => item.ObjectId).ToHashSet();
            var arrivals = householdKnown && sims.Any(sim => sim.Child && !household.Contains(sim.Guid) && !people.ContainsKey(sim.Guid));
            if (!arrivals) babies.RemoveAll(baby => !cribs.Contains(baby.ObjectId));
        }

        var firstVisit = !householdKnown;
        foreach (var sim in sims.OrderBy(sim => sim.Child))
        {
            var arrived = householdKnown && !household.Contains(sim.Guid);
            household.Add(sim.Guid);
            if (people.TryGetValue(sim.Guid, out var known))
            {
                if (firstVisit && known is { FromCrib: true, Days: 0, FirstParent: 0, SecondParent: 0 })
                    (known.FirstParent, known.SecondParent) = ParentsOfNewborn(sims, people);
                continue;
            }
            var person = new Person(sim.Guid) { Child = sim.Child, Name = sim.Name, Female = sim.Gender != 0 };
            if (arrived && sim.Child)
            {
                person.FromCrib = babies.Count > 0 || leftLegacyCrib;
                person.Clothes = sim.Guid % 2 == 0 ? 1 : person.Female ? 3 : 2;
                leftLegacyCrib = false;
                var (first, second) = ParentsOfNewborn(sims, people);
                person.FirstParent = first;
                person.SecondParent = second;
            }
            else
            {
                var spread = (sim.Guid * 2654435761u >> 8) / (double)(1 << 24);
                person.Days = sim.Child
                    ? span.SchoolStart + (int)(spread * (span.ChildDays - span.SchoolStart))
                    : span.ChildDays + (int)(spread * span.AdultDays * SeededAdultSpan);
                if (firstVisit && sim.Child)
                {
                    var (first, second) = ParentsOfNewborn(sims, people);
                    person.FirstParent = first;
                    person.SecondParent = second;
                }
            }
            people[sim.Guid] = person;
        }
        householdKnown = true;
    }

    private (uint First, uint Second) ParentsOfNewborn(List<PluginSimProfile> sims, Dictionary<uint, Person> people)
    {
        if (householdKnown && babies.Count > 0)
        {
            var baby = babies[0];
            babies.RemoveAt(0);
            return (baby.FirstParent, baby.SecondParent);
        }
        var eldest = sims.Where(sim => !sim.Child && people.ContainsKey(sim.Guid))
            .OrderByDescending(sim => people[sim.Guid].Days)
            .Select(sim => sim.Guid)
            .Take(2)
            .ToArray();
        return (eldest.ElementAtOrDefault(0), eldest.ElementAtOrDefault(1));
    }

    private void GrowUp(List<PluginSimProfile> sims, Dictionary<uint, Person> people, Lifespan span, HashSet<short> blowingCandles)
    {
        foreach (var sim in sims)
        {
            if (!sim.Child || sim.AtWorkOrSchool || people[sim.Guid].Days < span.ChildDays) continue;
            context.TryGrowUp(sim.ObjectId, withoutLooks: [.. configuration.ElderLooks.Heads, .. configuration.ElderLooks.Bodies],
                afterAnimation: blowingCandles.Contains(sim.ObjectId));
        }
    }

    private void GrowElder(List<PluginSimProfile> sims, Dictionary<uint, Person> people, Lifespan span, HashSet<short> blowingCandles)
    {
        foreach (var sim in sims)
        {
            var person = people[sim.Guid];
            if (sim.Child || person.Elder || sim.AtWorkOrSchool || dying.ContainsKey(sim.Guid) || person.Days < span.ElderStart ||
                !context.TryChangeLook(sim.ObjectId, birthdayLook, blowingCandles.Contains(sim.ObjectId)))
                continue;
            person.Elder = true;
            if (sim.Career is { IsSchool: false, Salary: > 0 } career && context.TryRetire(sim.ObjectId))
                person.Pension = career.Salary.Value / 2;
            context.ShowNotice(sim.ObjectId, Words.ElderTitle, Words.ElderMessage(sim.Name, person.Pension));
        }
    }

    private void FollowDying(List<PluginSimProfile> sims, Dictionary<uint, Person> people, Lifespan span)
    {
        var present = sims.ToDictionary(sim => sim.Guid);
        foreach (var guid in dying.Keys.ToArray())
        {
            if (!present.TryGetValue(guid, out var sim))
            {
                dying.Remove(guid);
                collapsed.Remove(guid);
                if (people.TryGetValue(guid, out var gone)) gone.Dead = true;
                continue;
            }
            if (reassertDying)
            {
                context.TryBeginNaturalDeath(sim.ObjectId, Caption, hungerBefore.TryGetValue(guid, out var shown) ? shown : null,
                    Words.DiedMessage(sim.Name));
                dying[guid] = lastUpdate;
                continue;
            }
            if (sim.Motives[HungerMotive] <= SurvivedHunger)
            {
                collapsed.Add(guid);
                continue;
            }
            if (!collapsed.Remove(guid)) continue;
            dying.Remove(guid);
            var spared = people[guid];
            spared.ExtraDays = Math.Max(spared.ExtraDays, spared.Days - span.ChildDays - span.AdultDays) + configuration.ReprieveDays;
        }
    }

    private void GrowOld(List<PluginSimProfile> sims, Dictionary<uint, Person> people, Lifespan span)
    {
        var adults = sims.Count(sim => !sim.Child);
        var children = sims.Count - adults;
        foreach (var sim in sims)
        {
            if (sim.Child || dying.ContainsKey(sim.Guid)) continue;
            var person = people[sim.Guid];
            if (!person.Elder || person.Days < span.ChildDays + span.AdultDays + person.ExtraDays) continue;
            if (children > 0 && adults - dying.Count <= 1) continue;
            if (!context.TryBeginNaturalDeath(sim.ObjectId, Caption, notice: Words.DiedMessage(sim.Name))) continue;
            dying[sim.Guid] = lastUpdate;
            hungerBefore[sim.Guid] = sim.Motives[HungerMotive];
        }
    }

    public IReadOnlyList<string> CheatCommands => ["age"];

    public string? OnCheat(string command, string[] args)
    {
        if (command != "age") return null;
        const string usage = "Cheat Error: Usage: age [days]";
        if (args.Length > 1) throw new ArgumentException(usage);
        var lot = context.Simulation;
        if (lot.House <= 0 || lot.AwayLot) return "Sims only age at home.";
        var sim = lot.AllSims.FirstOrDefault(candidate => candidate.ObjectId == lot.SelectedSimId && candidate.Household &&
                                                          !candidate.Dog && !candidate.Cat);
        if (sim is null) return "Select a Sim first.";
        var people = PeopleStore.Read(context.NeighborhoodValues);
        if (!people.TryGetValue(sim.Guid, out var person)) return "This Sim has no age yet.";
        if (args.Length == 1)
        {
            if (!Aging) return "Turn on Aging in the settings first.";
            if (!int.TryParse(args[0], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var days) ||
                days is < -10000 or > 10000)
                throw new ArgumentException(usage);
            person.Days = Math.Max(0, person.Days + days);
            if (person.Child && person.Days < Span.SchoolStart) person.FromCrib = true;
            PeopleStore.Write(context.NeighborhoodValues, people);
            lastPublished = null;
        }
        return $"{sim.Name} is {person.Days} days old.";
    }

    public void OnPanelAction(string panelId, string action)
    {
        if (panelId == TreePanel)
        {
            RefocusTree(action);
            return;
        }
        if (panelId != SettingsPanel) return;
        if (action == AgingOff) context.NeighborhoodValues[AgingKey] = AgingOff;
        else if (configuration.Lifespans.ContainsKey(action))
        {
            if (action != LifespanName) ChangeLifespan(action);
            context.NeighborhoodValues[AgingKey] = AgingOn;
        }
        else return;
        lastPublished = null;
        PublishSettings();
    }

    private void ChangeLifespan(string name)
    {
        var previous = Span;
        var next = configuration.Lifespans[name];
        var people = PeopleStore.Read(context.NeighborhoodValues);
        foreach (var person in people.Values.Where(person => !person.Dead))
        {
            person.ExtraDays = person.ExtraDays * next.AdultDays / previous.AdultDays;
            person.Days = person.Days < previous.ChildDays ? ResizeYouth(person, previous, next)
                : next.ChildDays + (person.Days - previous.ChildDays) * next.AdultDays / previous.AdultDays;
        }
        PeopleStore.Write(context.NeighborhoodValues, people);
        context.NeighborhoodValues[LifespanKey] = name;
    }

    private void PublishSettings()
    {
        var span = Span;
        context.SetPanelValue(SettingsPanel, AgingKey, Aging ? LifespanName : AgingOff);
        context.SetPanelValue(SettingsPanel, "summary", !Aging ? "Sims stay the age they are."
            : $"Children grow up after {span.ChildDays} days. Adults live {span.AdultDays} days more.");
    }
}
