using System.Text.Json;
using SimsEngine.Simulation;
using SimsEngine.World;

namespace SimsSimulation;

// Open World visits on foot. Clicking the ground of a neighbor lot that can be visited (a family at home to open
// the door, or a community lot) offers "Visit Lot"; the player picks who goes (the clicked Sim or the whole
// family), the Sims walk there over the open lot's enlarged ground, and once the first of them steps on the
// neighbor's ground the visit starts the way every other visit does, only without a loading screen: the
// neighbor becomes the open lot and home is drawn around it like any other neighbor. During the visit, the
// ground of home offers "Go Home" and the visitors walk back.
internal sealed partial class SimulationServer
{
    private const string OpenWorldVisitEntryPrefix = "owvisit:";
    private const string OpenWorldGoHomeEntry = "owhome";
    // How long the first walker may stand still away from the neighbor before the walk is given up (about 5 s).
    private const int OpenWorldWalkStuckTicks = 150;
    // Before the first step: a Sim may finish what it was doing first (about 30 s).
    private const int OpenWorldWalkStartTicks = 900;
    private const int OpenWorldWalkMaxTicks = 20_000;

    // Every neighbor the client last named: its ground in the open lot's tiles.
    private readonly Dictionary<short, (int MinX, int MinY, int MaxX, int MaxY)> neighborFootprints = [];

    private sealed class OpenWorldWalk
    {
        public required short House { get; init; }
        public required short LeaderId { get; init; }
        public required bool Whole { get; init; }
        public required bool GoingHome { get; init; }
        public required (int MinX, int MinY, int MaxX, int MaxY) Footprint { get; init; }
        // Where the first walker goes: on the neighbor's ground if a Sim can stand there, else the nearest spot.
        public required (int X, int Y) Target { get; init; }
        public int Ticks;
        public int StillTicks;
        public bool Moved;
        public (int X, int Y) LastPosition = (-1, -1);
    }

    private OpenWorldWalk? openWorldWalk;
    private bool seamlessTravel;

    private void RememberNeighborFootprints(IEnumerable<(short House, int MinX, int MinY, int MaxX, int MaxY)> lots)
    {
        neighborFootprints.Clear();
        foreach (var (lotHouse, minX, minY, maxX, maxY) in lots)
            neighborFootprints[lotHouse] = (minX, minY, maxX, maxY);
    }

    private static bool InFootprint((int MinX, int MinY, int MaxX, int MaxY) f, int x, int y, int margin = 0) =>
        x >= f.MinX - margin && x <= f.MaxX + margin && y >= f.MinY - margin && y <= f.MaxY + margin;

    private bool IsOpenWorldHomeHouse(short target) =>
        IsVisitingAnotherHome && suspendedHomeLot is { } suspended && suspended.HomeHouse == target;

    // The neighbor lot under this ground tile that the open lot's household can walk to now (or home, while visiting).
    private short? OpenWorldVisitHouseAt(int tileX, int tileY, out string lotName)
    {
        lotName = "";
        if (world is null || LotGrid.Origin <= 0 || editingView || openWorldWalk is not null) return null;
        var userData = Neighborhoods.UserData(profile);
        foreach (var (target, footprint) in neighborFootprints)
        {
            if (target == house || !InFootprint(footprint, tileX, tileY)) continue;
            if (IsOpenWorldHomeHouse(target))
            {
                if (!IsVisitingNeighborHome) return null;
                lotName = "Home";
                return target;
            }
            // From home, or on to another lot during a visit (home stays home).
            if (!CanStartVisitFromHome(out _) && !IsVisitingAnotherHome) return null;
            var home = VisitableHomes(userData).FirstOrDefault(h => h.House == target);
            if (home.House == target && !string.IsNullOrEmpty(home.Name))
            {
                lotName = home.Name;
                return target;
            }
            if (target is > 0 and <= 80 && Neighborhoods.IsCommunityLot(userData, target) &&
                File.Exists(Path.Combine(userData, "Houses", $"House{target:D2}.iff")))
            {
                lotName = $"Lot {target}";
                return target;
            }
            return null;
        }
        return null;
    }

    private IEnumerable<object> OpenWorldGroundMenuEntries(XPerson actor, ObjectPosition position)
    {
        if (!IsHouseholdPerson(actor) || !IsControllableHuman(actor) ||
            OpenWorldVisitHouseAt(position.X >> 4, position.Y >> 4, out _) is not short target)
            return [];
        return IsOpenWorldHomeHouse(target)
            ? [VisitMenuEntry("Go Home", OpenWorldGoHomeEntry)]
            : [VisitMenuEntry("Visit Lot", $"{OpenWorldVisitEntryPrefix}{target}")];
    }

    // The ground entry was picked: going home starts walking now; a visit asks who goes first.
    private object ChooseOpenWorldGroundEntry(XPerson actor, string entry, ObjectPosition position)
    {
        if (!IsHouseholdPerson(actor) || !IsControllableHuman(actor))
            throw new InvalidOperationException("Only household Sims can travel.");
        if (OpenWorldVisitHouseAt(position.X >> 4, position.Y >> 4, out var lotName) is not short target)
            throw new InvalidOperationException("That lot cannot be visited right now.");
        if (entry == OpenWorldGoHomeEntry && IsOpenWorldHomeHouse(target))
        {
            StartOpenWorldWalk(actor, target, whole: true, position);
            return State();
        }
        if (entry != $"{OpenWorldVisitEntryPrefix}{target}")
            throw new ArgumentException("That travel option is not available here.");
        Write(new
        {
            type = "openWorldVisitAsk",
            house = (int)target,
            x = position.X,
            y = position.Y,
            level = (int)position.Height,
            sim = world!.SimDisplayName(actor),
            lot = lotName,
        });
        return State();
    }

    // A click on a lot beyond the open lot's ground (its picture, far in the town): the same as picking
    // "Visit Lot" (or "Go Home") on its ground.
    private object OpenWorldVisitAtCommand(JsonElement request)
    {
        int tileX = request.GetProperty("x").GetInt32(), tileY = request.GetProperty("y").GetInt32();
        var actor = SelectedPerson();
        var position = new ObjectPosition(tileX * 16 + 8, tileY * 16 + 8, 1);
        if (OpenWorldVisitHouseAt(tileX, tileY, out _) is not short target)
            throw new InvalidOperationException("That lot cannot be visited right now.");
        string entry = IsOpenWorldHomeHouse(target) ? OpenWorldGoHomeEntry : $"{OpenWorldVisitEntryPrefix}{target}";
        return ChooseOpenWorldGroundEntry(actor, entry, position);
    }

    // Answer to "who goes": the selected Sim alone or the whole family walks to the clicked ground.
    private object OpenWorldVisitCommand(JsonElement request)
    {
        var target = request.GetProperty("house").GetInt16();
        int x = request.GetProperty("x").GetInt32(), y = request.GetProperty("y").GetInt32();
        int level = request.TryGetProperty("level", out var levelValue) && levelValue.TryGetInt32(out var parsed) ? parsed : 1;
        bool whole = request.TryGetProperty("whole", out var wholeValue) && wholeValue.ValueKind == JsonValueKind.True;
        var actor = SelectedPerson();
        if (!IsHouseholdPerson(actor) || !IsControllableHuman(actor))
            throw new InvalidOperationException("Only household Sims can travel.");
        var position = new ObjectPosition(x, y, level);
        if (OpenWorldVisitHouseAt(x >> 4, y >> 4, out _) != target || IsOpenWorldHomeHouse(target))
            throw new InvalidOperationException("That lot cannot be visited right now.");
        StartOpenWorldWalk(actor, target, whole, position);
        return State();
    }

    private void StartOpenWorldWalk(XPerson actor, short target, bool whole, ObjectPosition position)
    {
        var current = world ?? throw new InvalidOperationException("There is no lot open.");
        var footprint = neighborFootprints[target];
        bool goingHome = IsOpenWorldHomeHouse(target);
        var goal = WalkableSpotToward(current, footprint, (position.X >> 4, position.Y >> 4), (actor.Position.X >> 4, actor.Position.Y >> 4), position.Height);
        position = new ObjectPosition(goal.X * 16 + 8, goal.Y * 16 + 8, position.Height);
        var walkers = new List<XPerson> { actor };
        if (whole)
            walkers.AddRange(current.WalkOrder.OfType<XPerson>().Where(p => !ReferenceEquals(p, actor) &&
                IsHouseholdPerson(p) && IsControllableHuman(p) && p.Position.X >= 0 && p.Position.Y >= 0 && p[ObjectData.Hidden] == 0));
        int index = 0;
        bool leaderWalks = false;
        foreach (var walker in walkers)
        {
            // The others stand around the clicked spot, a tile apart, so they do not fight over one tile.
            int dx = (index % 3) - 1, dy = index / 3;
            var spot = new ObjectPosition(position.X + dx * 16, position.Y + dy * 16, position.Height);
            bool queued = QueueWalk(current, walker, spot) || (index > 0 && QueueWalk(current, walker, position));
            if (index == 0) leaderWalks = queued;
            index++;
        }
        openWorldWalk = new OpenWorldWalk
        {
            House = target,
            LeaderId = actor.Id,
            Whole = whole,
            GoingHome = goingHome,
            Footprint = footprint,
            Target = goal,
        };
        NeighborLog($"lot {target}: {(goingHome ? "going home" : "visit")} on foot, {walkers.Count} Sim(s), walking {leaderWalks}, " +
            $"from {actor.Position.X >> 4},{actor.Position.Y >> 4} to {position.X >> 4},{position.Y >> 4} " +
            $"(lot {footprint.MinX},{footprint.MinY}..{footprint.MaxX},{footprint.MaxY}, grid {current.ActiveLotDimension})");
        if (!leaderWalks)
            FinishOpenWorldWalk();
    }

    // The spot to walk to: the clicked tile when a Sim can stand there; else the walkable tile of the neighbor's
    // ground nearest to it; else (its ground cannot be walked on in the open lot) the walkable tile nearest to
    // the neighbor, closest to the Sim.
    private static (int X, int Y) WalkableSpotToward(SimulationWorld current, (int MinX, int MinY, int MaxX, int MaxY) footprint,
        (int X, int Y) clicked, (int X, int Y) from, int level)
    {
        if (!current.LotRoomMaps.TryGetValue(level, out var map)) return clicked;
        int dim = Math.Min(current.ActiveLotDimension, map.Width);
        bool Walkable(int x, int y) => x >= 1 && y >= 1 && x < dim - 1 && y < dim - 1 &&
            map.RoomAtPosition(x * 16 + 8, y * 16 + 8) != SimsEngine.World.RoomMap.NoRoom;
        if (Walkable(clicked.X, clicked.Y)) return clicked;
        // A lot beyond the open lot's ground: the Sims walk to its edge, on the way there.
        (int X, int Y) EdgeToward()
        {
            float cx = (footprint.MinX + footprint.MaxX) * 0.5f, cy = (footprint.MinY + footprint.MaxY) * 0.5f;
            float dx = cx - from.X, dy = cy - from.Y;
            float t = 1f;
            if (dx != 0f) t = Math.Min(t, dx > 0 ? (dim - 3 - from.X) / dx : (2 - from.X) / dx);
            if (dy != 0f) t = Math.Min(t, dy > 0 ? (dim - 3 - from.Y) / dy : (2 - from.Y) / dy);
            t = Math.Clamp(t, 0f, 1f);
            int ex = (int)MathF.Round(from.X + dx * t), ey = (int)MathF.Round(from.Y + dy * t);
            for (int r = 0; r <= 8; r++)
            for (int oy = -r; oy <= r; oy++)
            for (int ox = -r; ox <= r; ox++)
                if (Walkable(ex + ox, ey + oy)) return (ex + ox, ey + oy);
            return (Math.Clamp(ex, 2, dim - 3), Math.Clamp(ey, 2, dim - 3));
        }
        if (footprint.MinX >= dim - 1 || footprint.MinY >= dim - 1 || footprint.MaxX < 1 || footprint.MaxY < 1)
            return EdgeToward();
        (int X, int Y)? best = null;
        long bestScore = long.MaxValue;
        const int margin = 12;
        for (int y = footprint.MinY - margin; y <= footprint.MaxY + margin; y++)
        for (int x = footprint.MinX - margin; x <= footprint.MaxX + margin; x++)
        {
            if (!Walkable(x, y)) continue;
            int outX = Math.Max(0, Math.Max(footprint.MinX - x, x - footprint.MaxX));
            int outY = Math.Max(0, Math.Max(footprint.MinY - y, y - footprint.MaxY));
            long outside = outX + outY;
            long score = outside == 0
                ? (long)(x - clicked.X) * (x - clicked.X) + (long)(y - clicked.Y) * (y - clicked.Y)
                : 1_000_000 + outside * 10_000 + (long)(x - from.X) * (x - from.X) + (long)(y - from.Y) * (y - from.Y);
            if (score < bestScore)
            {
                bestScore = score;
                best = (x, y);
            }
        }
        return best ?? EdgeToward();
    }

    // A long walk goes as several short Go Heres in a row (a route across the town is found in short pieces);
    // each stop is a tile a Sim can stand on near the straight line to the spot.
    private static bool QueueWalk(SimulationWorld current, XPerson person, ObjectPosition spot)
    {
        const int Hop = 10;
        int fromX = person.Position.X >> 4, fromY = person.Position.Y >> 4;
        int toX = spot.X >> 4, toY = spot.Y >> 4;
        int steps = Math.Clamp((int)Math.Ceiling(Math.Max(Math.Abs(toX - fromX), Math.Abs(toY - fromY)) / (double)Hop), 1, 6);
        bool any = false;
        current.LotRoomMaps.TryGetValue(spot.Height, out var map);
        int dim = current.ActiveLotDimension;
        bool Walkable(int x, int y) => map is null || (x >= 1 && y >= 1 && x < dim - 1 && y < dim - 1 &&
            map.RoomAtPosition(x * 16 + 8, y * 16 + 8) != SimsEngine.World.RoomMap.NoRoom);
        for (int step = 1; step < steps; step++)
        {
            int x = fromX + (toX - fromX) * step / steps, y = fromY + (toY - fromY) * step / steps;
            (int X, int Y)? stop = null;
            for (int r = 0; r <= 3 && stop is null; r++)
            for (int dy = -r; dy <= r && stop is null; dy++)
            for (int dx = -r; dx <= r && stop is null; dx++)
                if (Walkable(x + dx, y + dy)) stop = (x + dx, y + dy);
            if (stop is { } at)
                any |= QueueGoHere(current, person, new ObjectPosition(at.X * 16 + 8, at.Y * 16 + 8, spot.Height));
        }
        return QueueGoHere(current, person, spot) || any;
    }

    private static bool QueueGoHere(SimulationWorld current, XPerson person, ObjectPosition spot)
    {
        int dim = current.ActiveLotDimension;
        if (spot.X < 16 || spot.Y < 16 || spot.X >= (dim - 1) * 16 || spot.Y >= (dim - 1) * 16) return false;
        if (current.ObjectFactory?.Invoke(0x7c4) is not { } target) return false;
        bool kept = false;
        try
        {
            current.Add(target);
            current.InitializeCreatedObject(target);
            current.SetObjectPosition(target, spot);
            var choices = InteractionMenus.Read(current, person, target);
            var choice = choices.FirstOrDefault(c => c.ActionText == "Go Here") ?? choices.FirstOrDefault();
            if (choice is null) return false;
            kept = current.EnqueueInteractionAction(person, choice);
            return kept;
        }
        catch (Exception)
        {
            return false;
        }
        finally
        {
            if (!kept) current.Remove(target.Id);
        }
    }

    // Once a simulation tick: the visit starts when the first walker reaches the neighbor's ground.
    private bool OpenWorldVisitTick()
    {
        if (openWorldWalk is not { } walk || world is not { } current) return false;
        if (current.ObjectById(walk.LeaderId) is not XPerson leader)
        {
            openWorldWalk = null;
            return false;
        }
        walk.Ticks++;
        var tile = (leader.Position.X >> 4, leader.Position.Y >> 4);
        if (tile == walk.LastPosition) walk.StillTicks++;
        else
        {
            if (walk.LastPosition.X >= 0) walk.Moved = true;
            walk.StillTicks = 0;
        }
        walk.LastPosition = tile;

        bool arrived = InFootprint(walk.Footprint, tile.Item1, tile.Item2) ||
            (Math.Abs(tile.Item1 - walk.Target.X) <= 1 && Math.Abs(tile.Item2 - walk.Target.Y) <= 1);
        // Stopped beside the lot (its edge, a fence): close enough.
        // Stopped beside the lot (its edge, a fence, a spot the route could not reach): close enough.
        bool stoppedNear = walk.StillTicks > OpenWorldWalkStuckTicks && InFootprint(walk.Footprint, tile.Item1, tile.Item2, margin: 12);
        if (arrived || stoppedNear)
            return FinishOpenWorldWalk();
        if ((walk.Moved ? walk.StillTicks > OpenWorldWalkStuckTicks : walk.StillTicks > OpenWorldWalkStartTicks) ||
            walk.Ticks > OpenWorldWalkMaxTicks)
        {
            NeighborLog($"lot {walk.House}: the walk there was given up at {tile.Item1},{tile.Item2} " +
                $"(moved {walk.Moved}, to {walk.Target.X},{walk.Target.Y}, lot {walk.Footprint.MinX},{walk.Footprint.MinY}..{walk.Footprint.MaxX},{walk.Footprint.MaxY}, " +
                $"route: {current.LastRouteCandidateFailureReason})");
            openWorldWalk = null;
            Write(new { type = "visitNotice", title = "Unable To Visit Lot", message = "Your Sim could not find a way there." });
        }
        return false;
    }

    private bool FinishOpenWorldWalk()
    {
        if (openWorldWalk is not { } walk || world is not { } current) return false;
        openWorldWalk = null;
        if (current.ObjectById(walk.LeaderId) is not XPerson leader) return false;
        seamlessTravel = true;
        try
        {
            // The neighbors stand around this lot; around the next one other lots will.
            UnloadAllNeighborLots();
            if (walk.GoingHome)
            {
                StartHouseholdTravel(leader, -1, wholeGroup: true);
            }
            else
            {
                int leaderKey = leader.TypeRecord?.Key ?? 0;
                StartHouseholdTravel(leader, walk.House, wholeGroup: walk.Whole);
                if (walk.Whole) PlaceArrivingHousehold();
                else PlaceArrivingVisitor(leaderKey);
            }
            NeighborLog($"lot {walk.House}: arrived on foot, the lot is open now");
            return true;
        }
        catch (Exception ex)
        {
            NeighborLog($"lot {walk.House}: the visit could not start: {ex.Message}");
            Write(new { type = "visitNotice", title = "Unable To Visit Lot", message = ex.Message });
            return false;
        }
        finally
        {
            seamlessTravel = false;
        }
    }

    // Home, drawn around the visited lot, lives on but is only looked at: the visitors are not in it, and what
    // happens there is not kept (home opens again as it was left when the visitors come back).
    private void PrepareHomeAsNeighbor(short target, SimulationWorld neighbor)
    {
        if (!IsOpenWorldHomeHouse(target) || world is not { } current) return;
        var away = current.WalkOrder.OfType<XPerson>().Where(IsHouseholdPerson)
            .Select(p => p.TypeRecord?.Key ?? 0).Where(key => key != 0).ToHashSet();
        foreach (var person in neighbor.WalkOrder.OfType<XPerson>().ToArray())
        {
            if (!away.Contains(person.TypeRecord?.Key ?? 0)) continue;
            try
            {
                if (!neighbor.Remove(person.Id))
                    person[ObjectData.Hidden] = 1;
            }
            catch (Exception)
            {
                person[ObjectData.Hidden] = 1;
            }
        }
    }
}
