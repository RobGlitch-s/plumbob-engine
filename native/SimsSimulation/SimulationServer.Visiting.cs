using System.Text.Json;
using SimsEngine.Formats;
using SimsEngine.Simulation;
using SimsEngine.World;

namespace SimsSimulation;

// Visiting other households' residential lots (like the fan "Visit Lots" mod for the original game).
//  - Clicking your own Sim on your home lot shows "Visit.../<family>": the Sim leaves, the home lot is
//    saved exactly as it is now, and the neighbor's lot is loaded with the Sim arriving there.
//  - The visited lot is never written back to disk: when the Sim goes home it stays as it was before.
//  - While visiting, clicking your own Sim shows "Go Home".
// Both entries travel through the same lot-switch path the game's own travel uses.
internal sealed partial class SimulationServer
{
    internal const string VisitMenuPack = "plumbob.visit";
    private const string VisitGoHomeEntry = "goHome";
    private const string VisitEntryPrefix = "visit:";
    private const int MaxVisitMenuEntries = 24;

    private const uint CarPortalGuid = 0x865A6812u;
    private const uint PedestrianPortalGuid = 0x81E6BEF9u;

    private static bool IsResidentialHouseNumber(int houseNumber) => houseNumber is (> 0 and < 20) or (>= 90 and <= 92);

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

        // Visits only start from the household's own residential home lot.
        if (suspendedHomeLot is not null || ActiveFamily() is not { } family || family.HouseNumber != house ||
            !IsResidentialHouseNumber(house))
            return entries;
        var userData = Neighborhoods.UserData(profile);
        if (Neighborhoods.IsCommunityLot(userData, house))
            return entries;

        foreach (var (targetHouse, name) in VisitableHomes(userData).Take(MaxVisitMenuEntries))
            entries.Add(VisitMenuEntry($"Visit.../{name}", $"{VisitEntryPrefix}{targetHouse}"));
        return entries;
    }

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
            StartHouseholdTravel(actor, -1);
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

    private void StartHouseholdTravel(XPerson traveller, short targetHouse)
    {
        var source = world ?? throw new InvalidOperationException("There is no lot open.");
        // Same native call the game's travel objects use: it stores the Sim's motives for the trip and
        // queues the lot switch. We apply the switch right away instead of waiting for the next tick.
        source.RunGenericSimsCall11Native(traveller, targetHouse, 0, 0, 0);
        if (source.PendingLotSwitch is not { } request)
            throw new InvalidOperationException("The trip could not be started.");
        source.PendingLotSwitch = null;
        if (!TryApplyPendingLotSwitch(source, request))
            throw new InvalidOperationException("The trip could not be started.");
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
            var rank = name.Contains("mailbox", StringComparison.OrdinalIgnoreCase) ? 0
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
            1 => (p.Y, 0x3ff - p.X),
            2 => (0x3ff - p.X, 0x3ff - p.Y),
            _ => (0x3ff - p.Y, p.X),
        };
        var max = Math.Max(1, LotWidth - 1);
        return (Math.Clamp(x >> 4, 1, max), Math.Clamp(y >> 4, 1, max));
    }
}
