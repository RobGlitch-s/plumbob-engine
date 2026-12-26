using System.Text.Json;
using SimsEngine.Formats;
using SimsEngine.Simulation;
using SimsEngine.World;

namespace SimsSimulation;

// Visiting other households' residential lots (like the fan "Visit Lots" mod for the original game).
//  - Clicking your own Sim on your home lot shows "Visit.../<family>": the Sim leaves, the home lot is
//    saved exactly as it is now, and the neighbor's lot is loaded with the Sim arriving there.
//  - The visited lot is never written back to disk: when the Sim goes home it stays as it was before.
//  - The phone on the home lot offers "Call Bus to Old Town": the whole household rides along and the
//    player picks a shop or a home to visit on the Old Town map ("busTravelMap" event, "busTravel" command).
//  - While visiting, clicking your own Sim shows "Go Home" and the whole visiting group goes back.
// Both entries travel through the same lot-switch path the game's own travel uses.
internal sealed partial class SimulationServer
{
    internal const string VisitMenuPack = "plumbob.visit";
    private const string VisitGoHomeEntry = "goHome";
    private const string VisitBusEntry = "bus";
    private const int NeighborhoodMapMode = 1;
    private const int OldTownMapMode = 4;
    private int? busResumeSpeed;
    private const string VisitEntryPrefix = "visit:";
    private const int MaxVisitMenuEntries = 24;

    private const uint CarPortalGuid = 0x865A6812u;
    private const uint PedestrianPortalGuid = 0x81E6BEF9u;

    private static bool IsResidentialHouseNumber(int houseNumber) => houseNumber is (> 0 and < 20) or (>= 50 and <= 80) or (>= 90 and <= 92);

    // The current lot is someone else's home that the active household is only visiting.
    private bool IsVisitingAnotherHome =>
        world is not null && suspendedHomeLot is { } suspended && suspended.HomeHouse != house;

    // Visiting another household's residential lot (not downtown or a vacation lot).
    private bool IsVisitingNeighborHome =>
        IsVisitingAnotherHome && IsResidentialHouseNumber(house) &&
        !Neighborhoods.IsCommunityLot(Neighborhoods.UserData(profile), house);

    private IEnumerable<object> VisitMenuEntries(XPerson actor, XObject clicked)
    {
        if (world is null || lot is null || editingView || !ReferenceEquals(actor, clicked) || !IsHouseholdPerson(actor))
            return [];

        var entries = new List<object>();
        if (IsVisitingAnotherHome)
        {
            // Downtown and vacation lots keep their own way home (the taxi); "Go Home" is for visits.
            if (IsVisitingNeighborHome)
                entries.Add(VisitMenuEntry("Go Home", VisitGoHomeEntry));
            return entries;
        }

        if (!CanStartVisitFromHome(out var userData))
            return entries;

        foreach (var (targetHouse, name) in VisitableHomes(userData).Take(MaxVisitMenuEntries))
            entries.Add(VisitMenuEntry($"Visit.../{name}", $"{VisitEntryPrefix}{targetHouse}"));
        return entries;
    }

    // Visits only start from the household's own residential home lot.
    private bool CanStartVisitFromHome(out string userData)
    {
        userData = Neighborhoods.UserData(profile);
        return world is not null && lot is not null && !editingView && suspendedHomeLot is null &&
               ActiveFamily() is { } family && family.HouseNumber == house &&
               IsResidentialHouseNumber(house) && !Neighborhoods.IsCommunityLot(userData, house);
    }

    private static bool IsPhoneObject(XObject target) =>
        target is not XPerson &&
        (target.TypeRecord?.Name ?? "").Contains("Phone", StringComparison.OrdinalIgnoreCase);

    // "Call Bus to Old Town" on any phone of the home lot; "Go Home" on the hosts' phone during a visit.
    private IEnumerable<object> PhoneMenuEntries(XPerson actor, XObject target)
    {
        if (IsPhoneObject(target) && IsHouseholdPerson(actor) && IsVisitingNeighborHome && !editingView)
            return [VisitMenuEntry("Go Home", VisitGoHomeEntry)];
        if (!IsPhoneObject(target) || !IsHouseholdPerson(actor) || !CanStartVisitFromHome(out var userData) ||
            (VisitableHomes(userData).Count == 0 && !HasOldTownShops(userData)))
            return [];
        return [VisitMenuEntry("Call Bus to Old Town", VisitBusEntry)];
    }

    private int BusTravelMapMode =>
        Directory.Exists(Path.Combine(game, "ExpansionPack5")) ? OldTownMapMode : NeighborhoodMapMode;

    private static bool IsOldTownShop(string userData, short houseNumber) =>
        houseNumber is (> 0 and < 20) or (>= 50 and <= 80) &&
        Neighborhoods.IsCommunityLot(userData, houseNumber) &&
        File.Exists(Path.Combine(userData, "Houses", $"House{houseNumber:D2}.iff"));

    private bool HasOldTownShops(string userData) =>
        BusTravelMapMode == OldTownMapMode &&
        Enumerable.Range(1, 80).Any(number => IsOldTownShop(userData, (short)number));

    private static object VisitMenuEntry(string name, string entry) => new
    {
        name,
        interaction = (byte)0,
        param0 = (short)0,
        global = false,
        plugin = VisitMenuPack,
        entry,
    };

    private List<(short House, string Name)> VisitableHomes(string userData)
    {
        var result = new List<(short House, string Name)>();
        if (neighborhood is null) return result;
        var famiType = ResourceType.Parse("FAMI");
        var famsType = ResourceType.Parse("FAMs");
        var seenHouses = new HashSet<int>();
        foreach (var chunk in neighborhood.OfType(famiType))
        {
            if (chunk.Id == 0) continue;
            Family family;
            try { family = Family.Read(neighborhood, chunk); }
            catch (Exception) { continue; }
            var targetHouse = family.HouseNumber;
            if (!IsResidentialHouseNumber(targetHouse) || targetHouse == house || family.Members.Count == 0) continue;
            if (activeFamilyChunkId is { } activeChunk && chunk.Id == activeChunk) continue;
            if (!seenHouses.Add(targetHouse)) continue;
            var shortHouse = checked((short)targetHouse);
            if (Neighborhoods.IsCommunityLot(userData, shortHouse)) continue;
            if (!File.Exists(Path.Combine(userData, "Houses", $"House{targetHouse:D2}.iff"))) continue;
            if (HostFamily(shortHouse) is null) continue;   // somebody has to open the door

            var name = family.Name;
            if (string.IsNullOrWhiteSpace(name) && neighborhood.Find(famsType, chunk.Id) is { } namesChunk)
            {
                try { name = StringTable.Read(neighborhood, namesChunk).ForLanguage(language).FirstOrDefault(); }
                catch (Exception) { name = null; }
            }
            if (string.IsNullOrWhiteSpace(name)) name = $"House {targetHouse}";
            result.Add((shortHouse, name.Replace('/', '-').Trim()));
        }
        result.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.CurrentCultureIgnoreCase));
        return result;
    }

    private object ChooseVisitMenuEntry(XPerson actor, string entry)
    {
        if (world is null || lot is null) throw new InvalidOperationException("There is no lot open.");
        if (!IsHouseholdPerson(actor)) throw new InvalidOperationException("Only household Sims can travel.");

        if (entry == VisitGoHomeEntry)
        {
            if (!IsVisitingNeighborHome) throw new InvalidOperationException("This Sim is not visiting a neighbor.");
            // Everyone who came on the visit goes home together.
            StartHouseholdTravel(actor, -1, wholeGroup: true);
            return State();
        }

        if (entry == VisitBusEntry)
        {
            if (!CanStartVisitFromHome(out _)) throw new InvalidOperationException("The bus only leaves from home.");
            // Pause while the player chooses a house on the map; the client opens it on this event.
            if (busResumeSpeed.HasValue) throw new InvalidOperationException("The bus map is already open.");
            busResumeSpeed = speed;
            SetSimulationSpeed(0);
            Write(new { type = "busTravelMap", mode = BusTravelMapMode });
            return State();
        }

        if (!entry.StartsWith(VisitEntryPrefix, StringComparison.Ordinal) ||
            !short.TryParse(entry.AsSpan(VisitEntryPrefix.Length), System.Globalization.NumberStyles.Integer,
                System.Globalization.CultureInfo.InvariantCulture, out var targetHouse))
            throw new ArgumentException("Unknown visit menu entry.");

        var userData = Neighborhoods.UserData(profile);
        if (!VisitableHomes(userData).Any(home => home.House == targetHouse))
            throw new InvalidOperationException("That lot cannot be visited right now.");
        StartHouseholdTravel(actor, targetHouse);
        PlaceArrivingVisitor(actor.TypeRecord?.Key ?? 0);
        return State();
    }

    // Answer to the bus map: -1 cancels, a house number sends the whole household there.
    private object BusTravel(JsonElement request)
    {
        var targetHouse = request.TryGetProperty("house", out var houseValue) && houseValue.TryGetInt16(out var parsedHouse)
            ? parsedHouse : throw new ArgumentException("house must be a lot number or -1.");
        if (busResumeSpeed is not int previousSpeed) throw new InvalidOperationException("The bus map is closed.");
        if (targetHouse == -1)
        {
            SetSimulationSpeed(previousSpeed);
            busResumeSpeed = null;
            return State();
        }

        if (!CanStartVisitFromHome(out var userData)) throw new InvalidOperationException("The bus only leaves from home.");
        if (!IsOldTownShop(userData, targetHouse) && !VisitableHomes(userData).Any(home => home.House == targetHouse))
            throw new InvalidOperationException("That lot cannot be visited right now.");
        var traveller = SelectedPerson();
        if (!IsHouseholdPerson(traveller)) throw new InvalidOperationException("Only household Sims can travel.");
        if (previousSpeed > 0) lastRunningSpeed = previousSpeed;
        busResumeSpeed = null;
        StartHouseholdTravel(traveller, targetHouse, wholeGroup: true);
        if (IsVisitingNeighborHome) PlaceArrivingHousehold();
        return State();
    }

    private void StartHouseholdTravel(XPerson traveller, short targetHouse, bool wholeGroup = false)
    {
        var source = world ?? throw new InvalidOperationException("There is no lot open.");
        // Same native call the game's travel objects use: it stores the Sims' motives for the trip and
        // queues the lot switch (mode 1 = every active Sim of the household, mode 0 = this Sim and a companion).
        // We apply the switch right away instead of waiting for the next tick.
        source.RunGenericSimsCall11Native(traveller, targetHouse, 0, 0, wholeGroup ? (short)1 : (short)0);
        if (source.PendingLotSwitch is not { } request)
            throw new InvalidOperationException("The trip could not be started.");
        source.PendingLotSwitch = null;
        if (!TryApplyPendingLotSwitch(source, request))
            throw new InvalidOperationException("The trip could not be started.");
    }

    private void PlaceArrivingHousehold()
    {
        if (world is not { } current) return;
        foreach (var person in current.WalkOrder.OfType<XPerson>().ToArray())
        {
            if (person.Position.X < 0 && person.Position.Y < 0 && IsHouseholdPerson(person))
                PlaceArrivingVisitor(person.TypeRecord?.Key ?? 0);
        }
    }

    // On a residential lot nothing walks the arriving Sim in, so put them near the street side of the lot.
    private void PlaceArrivingVisitor(int personKey)
    {
        if (world is not { } current || personKey == 0) return;
        XPerson? FindTraveller() => current.WalkOrder.OfType<XPerson>().FirstOrDefault(p => p.TypeRecord?.Key == personKey);
        var person = FindTraveller();
        if (person is null)
        {
            current.ScopedNeighborPersonRecordId(personKey);
            person = FindTraveller();
        }
        if (person is null || person.Position.X >= 0 || person.Position.Y >= 0) return;

        var (centerX, centerY) = VisitorArrivalTile(current);
        if (current.FindGoodLocation(person, centerX, centerY, out var position) ||
            current.FindGoodLocation(person, LotWidth / 2, LotHeight / 2, out position))
        {
            current.PlaceCreatedObject(person, position);
            current.RefreshNeighborInteractionManager();
            if (IsValidSelectedSim(current, person.Id))
            {
                selectedSim = person.Id;
                SyncSelectedSimFlags(current, selectedSim);
            }
            Export();
            Write(new { type = "state", state = State() });
        }
    }

    private (int X, int Y) VisitorArrivalTile(SimulationWorld current)
    {
        XObject? best = null;
        var bestRank = int.MaxValue;
        foreach (var item in current.WalkOrder)
        {
            if (item is XPerson || item.Position.X < 0 || item.Position.Y < 0) continue;
            var guid = unchecked((uint)(item.TypeRecord?.Key ?? 0));
            var name = item.TypeRecord?.Name ?? "";
            var rank = guid == MailboxGuid || name.Contains("mailbox", StringComparison.OrdinalIgnoreCase) ? 0
                : guid == CarPortalGuid ? 1
                : guid == PedestrianPortalGuid ? 2
                : int.MaxValue;
            if (rank < bestRank)
            {
                bestRank = rank;
                best = item;
            }
        }
        if (best is null) return (LotWidth / 2, LotHeight / 2);

        // FindGoodLocation rotates its search center by the lot orientation, so undo that here.
        var p = best.Position;
        var (x, y) = LotGeometry.NormalizeOrientation(current.LotTransformParameter) switch
        {
            0 => (p.X, p.Y),
            1 => (p.Y, global::SimsEngine.World.LotGrid.MaxFixedCoordinate - p.X),
            2 => (global::SimsEngine.World.LotGrid.MaxFixedCoordinate - p.X, global::SimsEngine.World.LotGrid.MaxFixedCoordinate - p.Y),
            _ => (global::SimsEngine.World.LotGrid.MaxFixedCoordinate - p.Y, p.X),
        };
        var max = Math.Max(1, LotWidth - 1);
        return (Math.Clamp(x >> 4, 1, max), Math.Clamp(y >> 4, 1, max));
    }
}
