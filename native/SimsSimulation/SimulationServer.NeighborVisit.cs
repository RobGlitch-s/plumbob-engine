using SimsEngine.Formats;
using SimsEngine.Simulation;
using SimsEngine.World;

namespace SimsSimulation;

// The rules of a visit to another family's home, following the "visit_lots" mod of SimsModLoader
// (github.com/SimReMods/SimsModLoader, mods/visit_lots) for the original game:
//  - the owners stay the lot's family: they keep living there autonomously and are never selectable; the
//    travelling Sims are the guests and the only selectable Sims;
//  - the guests arrive next to the mailbox and wait in the yard until a host answers the door ("Greet.../Wave");
//    after 90 minutes of waiting with a host awake the door is opened anyway;
//  - the hosts arrive rested and fed (so they have time for the guests), pay the pizza guy and serve the pizza;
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
    private const int VisitDoorWaitMinutes = 90;
    private const uint SocialGreetGuid = 0x9F4B8924u;       // SOCIAL_GREET_1_4 (the "Greet..." socials)
    private const uint SocialInteractionsGuid = 0x3317A9CFu; // SOCIAL_INTERACTIONS (the classic "Greet")
    private const uint PizzaDudeGuid = 0xFC72C0C0u;          // NPC_PIZZA_DUDE
    private const uint PizzaBoxGuid = 0x543BE3FEu;           // FOOD_PIZZA_BOX
    private const short FoodStateServed = 6;
    private const ushort TreeGreetWave = 8455;               // PersonGlobals "Interaction - Greet Wave"
    private const ushort TreePizzaDudeGreet = 4101;          // PizzaDude "do npc greeting" (pays the pizza)
    private const ushort TreeServePizza = 4222;              // Food "Serve Pizza"
    private const int VisitActionPriority = 50;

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
        public int WaitingSince = -1;
        public int LastGreetPush = -1000;
        public int LastPizzaPush = -1000;
        public int LastServePush = -1000;
        public short MailboxRoom;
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

        RemoveTutorial(current);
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
        if (!arriving) return;

        PlaceArrivingHousehold();
        if (current.WalkOrder.FirstOrDefault(o => unchecked((uint)(o.TypeRecord?.Key ?? 0)) == MailboxGuid) is { } mailbox)
            visit.MailboxRoom = mailbox[ObjectData.Room];
        // The house is open to the guests at once (no waiting at the door to be greeted); greeting is still there
        // as a social.
        foreach (var guest in current.WalkOrder.OfType<XPerson>().Where(p => visit.GuestKeys.Contains(p.TypeRecord?.Key ?? 0)))
            guest[PersonData.GreetStatus] = 1;
        // Rested and fed, fun and social low: with full motives the hosts want nothing and would never greet.
        foreach (var host in current.WalkOrder.OfType<XPerson>().Where(p => p[PersonData.FamilyNumber] == visit.OwnersFamily && IsHumanSim(p)))
            PresetHostMotives(host);
    }

    private static void RemoveTutorial(SimulationWorld current)
    {
        current[SimulationGlobal.IsTutorialHouseNoYes] = 0;
        foreach (var controller in current.WalkOrder.Where(o => o.TypeRecord?.Key is TutorialEvents.ControllerGuid or ExpansionBootstrap.HelpSystemGuid).ToArray())
            current.Remove(controller.Id);
        current.TutorialOwner = null;
    }

    private static void PresetHostMotives(XPerson host)
    {
        foreach (var motive in new[] { Motive.Energy, Motive.Comfort, Motive.Hunger, Motive.Hygiene, Motive.Bladder })
            host[motive] = 100f;
        host[Motive.Fun] = 10f;
        host[Motive.Social] = -30f;
    }

    private bool IsWaitingGuest(XPerson person) =>
        neighborVisit is { } visit && visit.GuestKeys.Contains(person.TypeRecord?.Key ?? 0) &&
        IsHumanSim(person) && person[PersonData.GreetStatus] == 0;

    // An ungreeted guest stays in the yard: nothing in another room than the mailbox's (people are fine).
    private bool VisitBlocksTarget(XPerson person, XObject target) =>
        IsWaitingGuest(person) && target is not XPerson && neighborVisit is { } visit &&
        target[ObjectData.Room] != visit.MailboxRoom;

    // Queues an interaction for a host Sim, skipping its availability check (as the game does for pushed actions).
    private static bool PushVisitAction(SimulationWorld current, XPerson actor, XObject owner, ushort actionTree)
    {
        if (current.EffectiveInteractions(owner)?.Interactions.FirstOrDefault(i => i.ActionTree == actionTree) is not { } interaction)
            return false;
        return current.EnqueueInteractionAction(actor, owner, interaction, unchecked((byte)interaction.TtaIndex),
            VisitActionPriority, null, false, 0);
    }

    private static bool IsTargetingGreet(XPerson person) =>
        person.ActionQueue.Any(slot => slot.Owner?.TypeRecord?.Key is { } key &&
                                       unchecked((uint)key) is SocialGreetGuid or SocialInteractionsGuid);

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
        if (VisitBlocksTarget(person, target)) return true;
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

    private void VisitDoorAndPizza(SimulationWorld current, NeighborVisit visit, XPerson[] people, XPerson[] guests, XPerson? doorman)
    {
        // The pizza guy is waiting: nobody controls the hosts, so one goes to pay ("Greet" on him is the payment).
        if (doorman is not null && visit.ElapsedMinutes - visit.LastPizzaPush >= 20 &&
            people.FirstOrDefault(p => unchecked((uint)(p.TypeRecord?.Key ?? 0)) == PizzaDudeGuid && p.Position.X >= 0) is { } pizzaGuy)
        {
            PushVisitAction(current, doorman, pizzaGuy, TreePizzaDudeGreet);
            visit.LastPizzaPush = visit.ElapsedMinutes;
        }

        // A guest can only grab a slice once a resident has served the pizza, which a well-fed host never does.
        if (doorman is not null && visit.ElapsedMinutes - visit.LastServePush >= 10)
        {
            var box = current.WalkOrder.FirstOrDefault(o =>
                unchecked((uint)(o.TypeRecord?.Key ?? 0)) == PizzaBoxGuid && o.Attributes.Length > 1 &&
                o.Attributes[1] != FoodStateServed && o[ObjectData.ContainerId] == 0);
            if (box is not null)
            {
                PushVisitAction(current, doorman, box, TreeServePizza);
                visit.LastServePush = visit.ElapsedMinutes;
            }
        }

        // Guests waiting at the door: a host answers ("Greet.../Wave"); after 90 minutes the door is opened anyway.
        var waiting = guests.Where(g => g.Position.X >= 0 && IsWaitingGuest(g)).ToArray();
        if (waiting.Length == 0)
        {
            visit.WaitingSince = -1;
            return;
        }
        if (visit.WaitingSince < 0) visit.WaitingSince = visit.ElapsedMinutes;
        var greetInProgress = people.Any(p => p[PersonData.FamilyNumber] == visit.OwnersFamily && IsTargetingGreet(p));
        if (doorman is not null && !greetInProgress && visit.ElapsedMinutes - visit.WaitingSince >= VisitDoorWaitMinutes)
        {
            ShowVisitNotice("Come On In", "Nobody came to the door, but it was open. Your Sims let themselves in.");
            foreach (var guest in waiting) guest[PersonData.GreetStatus] = 1;
            visit.WaitingSince = -1;
            return;
        }
        if (doorman is null || visit.ElapsedMinutes < 10 || visit.ElapsedMinutes - visit.LastGreetPush < 15) return;
        foreach (var guest in waiting)
            PushVisitAction(current, doorman, guest, TreeGreetWave);
        visit.LastGreetPush = visit.ElapsedMinutes;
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

        // The host who answers the door, pays the pizza guy and serves it: an awake adult at home.
        var doorman = visit.OwnerGuids
            .Select(guid => people.FirstOrDefault(p => unchecked((uint)(p.TypeRecord?.Key ?? 0)) == guid))
            .FirstOrDefault(p => p is not null && IsHumanSim(p) && p.Position.X >= 0 &&
                                 p[Motive.SleepState] <= 0 && p[Motive.Energy] >= -60f &&
                                 p[PersonData.PersonAge] is 0 or >= 18);
        VisitDoorAndPizza(current, visit, people, guests, doorman);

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
