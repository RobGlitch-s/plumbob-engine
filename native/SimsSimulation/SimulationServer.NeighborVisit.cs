using SimsEngine.Formats;
using SimsEngine.Simulation;
using SimsEngine.World;

namespace SimsSimulation;

// The rules of a visit to another family's home, following the "visit_lots" mod of SimsModLoader
// (github.com/SimReMods/SimsModLoader, mods/visit_lots) for the original game:
//  - the owners stay the lot's family: they keep living there autonomously and are never selectable; the
//    travelling Sims are the guests and the only selectable Sims;
//  - the guests arrive next to the mailbox;
//  - Build/Buy and saving the lot are off and the lot file is never written (see IsVisitingNeighborHome);
//  - only the guests' neighborhood data persists: the hosts' records are put back as they were at arrival;
//  - the visit ends by itself (after a hint) when the hosts are all asleep or exhausted, all away at work or
//    school, after a whole day, or when a guest is starving or falling asleep; nothing ends it in the first hour;
//  - the guests can go home whenever they want: "Go Home" on any guest or on the hosts' phone.
internal sealed partial class SimulationServer
{
    private const uint MailboxGuid = 0xEF121974u;           // MAIL_BOX_PART_A
    private const int VisitGraceMinutes = 60;
    private const int VisitHintAfterMinutes = 15;
    private const int VisitHintLeadMinutes = 30;
    private const int VisitWarnDayMinutes = 22 * 60;
    private const int VisitDayMinutes = 24 * 60;
    private const int VisitTickInterval = 30;

    private enum VisitReason { None, Tired, Day, Work }

    private sealed class NeighborVisit
    {
        public required short House { get; init; }
        public required short OwnersFamily { get; init; }
        public required uint[] OwnerGuids { get; init; }
        public required HashSet<int> GuestKeys { get; init; }
        public Dictionary<short, (short[] Data, int Version)> HostRecords { get; } = [];
        public int ElapsedMinutes;
        public int LastMinute = -1;
        public int TickCounter;
        public int TiredChecks;
        public bool Leaving;
        public VisitReason Warned;
        public int WarnedAt;
        public bool HungryWarned;
        public int HungryWarnedAt;
        public bool SleepyWarned;
        public int SleepyWarnedAt;
    }

    private NeighborVisit? neighborVisit;

    private static bool IsHumanSim(XPerson person) => person[PersonData.Gender] <= 1;

    // The family living on a residential lot, when one with a living human (somebody has to open the door) does.
    private (short ChunkId, Family Family)? HostFamily(short targetHouse)
    {
        if (neighborhood is null) return null;
        var famiType = ResourceType.Parse("FAMI");
        foreach (var chunk in neighborhood.OfType(famiType))
        {
            if (chunk.Id == 0) continue;
            Family family;
            try { family = Family.Read(neighborhood, chunk); }
            catch (Exception) { continue; }
            if (family.HouseNumber != targetHouse || family.Members.Count == 0) continue;
            if (world is { } current && !family.Members.Any(guid => current.Neighbors.Values.Any(neighbor =>
                    neighbor.TypeRecordKey == unchecked((int)guid) &&
                    neighbor.PersonData.Length > (int)PersonData.FamilyNumber &&
                    neighbor.PersonData[(int)PersonData.Gender] <= 1 &&
                    neighbor.PersonData[(int)PersonData.FamilyNumber] == unchecked((short)chunk.Id))))
                continue;
            return (unchecked((short)chunk.Id), family);
        }
        return null;
    }

    // Called once the visited lot is loaded (and when a save made during a visit is loaded again).
    private void BeginNeighborVisit(bool arriving)
    {
        neighborVisit = null;
        if (world is not { } current || !IsVisitingNeighborHome || HostFamily(house) is not { } hosts) return;

        var guests = current.WalkOrder.OfType<XPerson>().Where(IsHouseholdPerson).ToArray();
        var visit = new NeighborVisit
        {
            House = house,
            OwnersFamily = hosts.ChunkId,
            OwnerGuids = hosts.Family.Members.ToArray(),
            GuestKeys = guests.Select(person => person.TypeRecord?.Key ?? 0).Where(key => key != 0).ToHashSet(),
        };

        // The owners stay the lot's family; the guests stay the player's household (the only selectable Sims).
        current[SimulationGlobal.CurrentFamily] = hosts.ChunkId;

        foreach (var guid in visit.OwnerGuids)
        {
            foreach (var neighbor in current.Neighbors.Values)
            {
                if (neighbor.TypeRecordKey != unchecked((int)guid)) continue;
                visit.HostRecords[neighbor.Id] = (neighbor.PersonData.ToArray(), neighbor.PersonRecordVersion);
            }
        }

        neighborVisit = visit;
        if (arriving) PlaceArrivingHousehold();
    }

    // Before the neighborhood is written during a visit: the hosts' records go back to how they were at arrival.
    private void RestoreVisitHostRecords(SimulationWorld target)
    {
        if (neighborVisit is not { } visit || visit.House != house) return;
        foreach (var (neighborId, saved) in visit.HostRecords)
        {
            if (!target.Neighbors.TryGetValue(neighborId, out var neighbor)) continue;
            Array.Copy(saved.Data, neighbor.PersonData, Math.Min(saved.Data.Length, neighbor.PersonData.Length));
            neighbor.PersonRecordVersion = saved.Version;
            target.DirtyPersistentPersonNeighborIds.Remove(neighborId);
        }
    }

    // Guests don't leave the lot on their own through the street portals.
    private bool VisitBlocksAutonomy(XPerson person, XObject target)
    {
        if (neighborVisit is null || !IsHouseholdPerson(person)) return false;
        var guid = unchecked((uint)(target.TypeRecord?.Key ?? 0));
        return guid is PedestrianPortalGuid or CarPortalGuid;
    }

    private void ShowVisitNotice(string title, string message) =>
        Write(new { type = "visitNotice", title, message });

    private bool SendGuestsHome(string? title = null, string? message = null)
    {
        if (neighborVisit is not { } visit || world is not { } current) return false;
        var leader = current.WalkOrder.OfType<XPerson>().FirstOrDefault(p => p.Id == selectedSim && IsHouseholdPerson(p))
                     ?? current.WalkOrder.OfType<XPerson>().FirstOrDefault(IsHouseholdPerson);
        if (leader is null) return false;
        visit.Leaving = true;
        if (title is not null && message is not null) ShowVisitNotice(title, message);
        StartHouseholdTravel(leader, -1, wholeGroup: true);
        return true;
    }

    // Every simulation tick while visiting; true when the guests were sent home (the lot changed).
    private bool NeighborVisitTick()
    {
        if (world is not { } current) return false;
        if (!IsVisitingNeighborHome)
        {
            neighborVisit = null;
            return false;
        }
        if (neighborVisit is null) BeginNeighborVisit(arriving: false);
        if (neighborVisit is not { } visit || visit.Leaving) return false;

        var minute = current.Clock.Minute;
        if (visit.LastMinute < 0) visit.LastMinute = minute;
        if (minute != visit.LastMinute)
        {
            visit.ElapsedMinutes += (minute - visit.LastMinute + 60) % 60;
            visit.LastMinute = minute;
        }
        if (++visit.TickCounter % VisitTickInterval != 0) return false;

        var people = current.WalkOrder.OfType<XPerson>().ToArray();
        var guests = people.Where(p => visit.GuestKeys.Contains(p.TypeRecord?.Key ?? 0) && IsHouseholdPerson(p)).ToArray();
        if (guests.Length == 0) return false;
        // A guest taken off the lot by a script (shown out): the visit is over for everyone.
        var missingGuest = visit.GuestKeys.Any(key =>
            !guests.Any(g => g.TypeRecord?.Key == key) &&
            current.Neighbors.Values.Any(n => n.TypeRecordKey == key && (n.PersonData[(int)PersonData.IsGhost] & 1) == 0));
        if (missingGuest)
            return SendGuestsHome("Time to Go", "Your Sims were shown the door, so they head home.");

        int owners = 0, away = 0, home = 0, tired = 0;
        foreach (var guid in visit.OwnerGuids)
        {
            var owner = people.FirstOrDefault(p => unchecked((uint)(p.TypeRecord?.Key ?? 0)) == guid);
            if (owner is not null && !IsHumanSim(owner)) continue;
            owners++;
            if (owner is null || owner.Position.X < 0 || owner.Position.Y < 0)
            {
                away++;
                continue;
            }
            home++;
            if (owner[Motive.SleepState] > 0 || owner[Motive.Energy] < -60f) tired++;
        }
        if (owners == 0)
            return SendGuestsHome("Nobody Home", "There is nobody left here to visit, so your Sims head home.");

        var grace = visit.ElapsedMinutes < VisitGraceMinutes;

        // Guests have no fridge: the hungriest decides, a hint first, home before anybody starves.
        var hungriest = guests.Where(g => g[Motive.Hunger] > -99.5f).Select(g => g[Motive.Hunger]).DefaultIfEmpty(100f).Min();
        if (hungriest < -50f && !visit.HungryWarned && visit.ElapsedMinutes >= VisitHintAfterMinutes)
        {
            visit.HungryWarned = true;
            visit.HungryWarnedAt = visit.ElapsedMinutes;
            ShowVisitNotice("Growling Stomachs", "Your Sims are getting hungry and there is nothing for guests to eat here. Better head home soon.");
            return false;
        }
        if (hungriest < -80f)
        {
            if (!grace && visit.HungryWarned && visit.ElapsedMinutes - visit.HungryWarnedAt >= VisitHintLeadMinutes)
                return SendGuestsHome("Too Hungry", "Your Sims are starving, so they say goodbye and go home to eat.");
        }
        else if (hungriest > -30f)
        {
            visit.HungryWarned = false;
        }

        // Guests can't claim a bed either: the sleepiest awake guest decides.
        var sleepiest = guests.Where(g => IsHumanSim(g) && g[Motive.SleepState] <= 0).Select(g => g[Motive.Energy])
            .DefaultIfEmpty(100f).Min();
        if (sleepiest < -50f && !visit.SleepyWarned && visit.ElapsedMinutes >= VisitHintAfterMinutes)
        {
            visit.SleepyWarned = true;
            visit.SleepyWarnedAt = visit.ElapsedMinutes;
            ShowVisitNotice("Yawning Guests", "Your Sims can hardly keep their eyes open. They should go home to bed soon.");
            return false;
        }
        if (sleepiest < -75f)
        {
            if (!grace && visit.SleepyWarned && visit.ElapsedMinutes - visit.SleepyWarnedAt >= VisitHintLeadMinutes)
                return SendGuestsHome("Too Tired", "Your Sims are falling asleep on their feet, so they go home to bed.");
        }
        else if (sleepiest > -30f)
        {
            visit.SleepyWarned = false;
        }

        visit.TiredChecks = home > 0 && tired == home ? visit.TiredChecks + 1 : 0;
        var reason = owners > 0 && away == owners ? VisitReason.Work
            : visit.TiredChecks >= 2 ? VisitReason.Tired
            : visit.ElapsedMinutes >= VisitWarnDayMinutes ? VisitReason.Day
            : VisitReason.None;
        if (grace && reason != VisitReason.None) return false;

        if (visit.Warned == VisitReason.None)
        {
            if (reason == VisitReason.None) return false;
            visit.Warned = reason;
            visit.WarnedAt = visit.ElapsedMinutes;
            switch (reason)
            {
                case VisitReason.Work:
                    ShowVisitNotice("Home Alone", "The hosts are all out. Your Sims shouldn't stay much longer.");
                    break;
                case VisitReason.Tired:
                    ShowVisitNotice("Getting Late", "The hosts are yawning. Your Sims should let them get some rest soon.");
                    break;
                default:
                    ShowVisitNotice("Long Visit", "Your Sims have been here almost a whole day. Time to think about going home.");
                    break;
            }
            return false;
        }
        if (visit.Warned == VisitReason.Day)
        {
            return visit.ElapsedMinutes >= VisitDayMinutes &&
                   SendGuestsHome("Party's Over", "Your Sims spent a whole day here. They thank the hosts and go home.");
        }
        if (reason != visit.Warned)
        {
            visit.Warned = VisitReason.None;
            return false;
        }
        if (visit.ElapsedMinutes - visit.WarnedAt < 60) return false;
        return reason == VisitReason.Work
            ? SendGuestsHome("Nobody Home", "With the hosts away, your Sims head back home.")
            : SendGuestsHome("Party's Over", "\"Sorry, we're exhausted - it's bedtime! Thanks for coming over!\" Your Sims take the hint and head home.");
    }
}
