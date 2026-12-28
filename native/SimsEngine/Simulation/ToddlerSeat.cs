using SimsEngine.Character;

namespace SimsEngine.Simulation;

public sealed class ToddlerSeat
{
    private readonly XPerson child;
    private readonly XObject item;
    private readonly ObjectPosition origin;
    private readonly short direction;
    private readonly ObjectPosition helper;
    private bool sentHelper;
    public ObjectPosition Pivot { get; }
    public ObjectPosition Front { get; }

    internal ToddlerSeat(XObject item, XPerson child)
    {
        this.child = child;
        this.item = item;
        origin = item.Position;
        direction = item[ObjectData.Direction];
        var (dx, dy) = direction switch { 0 => (0,-1), 2 => (1,0), 4 => (0,1), _ => (-1,0) };
        ObjectPosition Forward(int units) => new(origin.X + dx * units, origin.Y + dy * units, origin.Height);
        Pivot = Forward(4);
        Front = Forward(ToddlerCrawl.IsDown(child) ? 15 : 12);
        helper = Forward(26);
    }

    internal bool InUse(SimulationWorld world) => world.ObjectById(child.Id) == child &&
        (child.Potty?.Seat == this || child.ToddlerCarry?.Seat == this);

    internal bool Valid(SimulationWorld world, XPerson? adult)
    {
        if (world.ObjectById(item.Id) != item || item.Position != origin || item[ObjectData.Direction] != direction ||
            item[ObjectData.UseCount] > 0 || item.NurserySeat != this && item.NurserySeat?.InUse(world) == true ||
            child.Position.Height != origin.Height || adult != null && adult.Position.Height != origin.Height) return false;
        int x = origin.X >> 4, y = origin.Y >> 4, h = origin.Height;
        var room = world.RoomAtTile(x, y, h);
        if (!Clear(Front) || adult != null && !Clear(helper)) return false;
        return !world.LotRoomMaps.TryGetValue(h, out var map) ||
            !world.BlocksRouteDirectionAt(map, x, y, direction) &&
            (adult == null || !world.BlocksRouteDirectionAt(map, Front.X >> 4, Front.Y >> 4, direction));

        bool Clear(ObjectPosition p) => (p.X >> 4) > 0 && (p.Y >> 4) > 0 &&
            (p.X >> 4) < world.ActiveLotDimension - 1 && (p.Y >> 4) < world.ActiveLotDimension - 1 &&
            world.RoomAtTile(p.X >> 4, p.Y >> 4, h) == room && !world.IsPoolTile(p);
    }

    internal void Reserve() => item.NurserySeat = this;

    internal void Release()
    {
        if (item.NurserySeat == this) item.NurserySeat = null;
    }

    internal bool Approach(SimulationWorld world, XPerson? adult)
    {
        if (!Valid(world, adult)) return false;
        if (Move(world, child, Front)) return true;
        if (adult == null || Math.Abs(adult.Position.X - Front.X) > 10 || Math.Abs(adult.Position.Y - Front.Y) > 10)
            return false;
        sentHelper = Move(world, adult, helper);
        return sentHelper;
    }

    private static bool Move(SimulationWorld world, XPerson person, ObjectPosition target) =>
        person.Position == target || world.CanPlaceObject(person, target) && world.StartDirectPositionRoute(person, target);

    internal bool FinishApproach(SimulationWorld world, XPerson adult)
    {
        if (sentHelper)
            return adult.Position == helper && Move(world, child, Front);
        return child.Position == Front && Move(world, adult, helper);
    }

    internal void Cancel(SimulationWorld world, XPerson? adult)
    {
        world.CancelDirectPositionRoute(child, Front);
        if (adult != null) world.CancelDirectPositionRoute(adult, helper);
    }

    internal bool Arrived(XPerson? adult) => child.Position == Front && (adult == null || adult.Position == helper);

    internal bool Turn()
    {
        child.AnimatorRootDirection = AvatarDirection.Approach(child.AnimatorRootDirection ?? child[ObjectData.Direction],
            direction, .45f, out var turning);
        child[ObjectData.Direction] = direction;
        return !turning;
    }
}
