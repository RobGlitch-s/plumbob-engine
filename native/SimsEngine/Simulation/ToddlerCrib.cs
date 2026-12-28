using SimsEngine.Character;

namespace SimsEngine.Simulation;

public enum CribAction { PutIn, PickUp, LetOut, Sleep, Wake, Restore }

public sealed partial class ToddlerCrib
{
    private readonly XObject first, second;
    private readonly ObjectPosition a, b;
    public XPerson Child { get; }
    public short Id => first.Id;
    public ObjectPosition Center { get; }
    public ObjectPosition Side { get; private set; }
    public float Facing => AvatarDirection.Toward(along.X, along.Y);
    private readonly (int X, int Y) along;
    public (int X, int Y) Along => along;
    public ObjectPosition Place => first.Position;
    public bool Inside => Transfer >= Contact;
    public const int Contact = 52;
    public const int Release = 84;
    private const int StartTending = 74;
    public int Transfer { get; private set; }
    public int PreviousTransfer { get; private set; }
    private bool TakingOut { get; set; }
    public bool Moving { get; private set; }
    public int Rest { get; private set; }
    public bool LyingDown { get; private set; }
    public int Age { get; private set; }
    public bool Sleeping => Child.Motives[(int)Motive.SleepState] < 0;
    private bool Uncomfortable => Child[Motive.Hunger] < -45 || Child[Motive.Bladder] < -55 ||
        Child[Motive.Hygiene] < -50 || Child[Motive.Social] < -55;
    public bool Calling => !Sleeping && Age >= 300 && (Age >= 1500 || Uncomfortable || Child[Motive.Energy] > 80);
    public const int CallLength = 108;
    public const int ReleaseLength = 12;
    public int CallFrame { get; private set; }
    public int CallRelease { get; private set; }
    private int nextCall;
    public string SleepTitle { get; private init; } = "Sleep";
    public string Title { get; private set; } = "";
    public string Token { get; private set; } = "";
    public bool Cancelling { get; private set; }
    private bool routed;
    private ObjectPosition? failedSide;
    private bool autonomous;

    private ToddlerCrib(XPerson child, XObject first, XObject second)
    {
        Child = child;
        this.first = first;
        this.second = second;
        a = first.Position;
        b = second.Position;
        Kind = KindOf(first) ?? CribKind.Crib;
        along = Kind == CribKind.Crib ? (Math.Sign(b.X - a.X), Math.Sign(b.Y - a.Y)) : (first[ObjectData.Direction] & 6) switch
        {
            0 => (0, -1), 2 => (1, 0), 4 => (0, 1), _ => (-1, 0)
        };
        Center = new((a.X + b.X) / 2 - along.X * SetBack, (a.Y + b.Y) / 2 - along.Y * SetBack, a.Height);
        direction = first[ObjectData.Direction];
    }

    private IEnumerable<ObjectPosition> Sides(SimulationWorld world, XPerson? adult = null)
    {
        var h = Center.Height;
        var distance = Gap(adult);
        var room = world.RoomAtTile(a.X >> 4, a.Y >> 4, h);
        if (world.RoomAtTile(b.X >> 4, b.Y >> 4, h) != room) yield break;
        foreach (var sign in new[] { 1, -1 })
        {
            var dx = along.X == 0 ? sign : 0;
            var dy = along.Y == 0 ? sign : 0;
            var direction = AvatarDirection.ToObjectDirection(AvatarDirection.Toward(dx, dy));
            if (Open(a) && Open(b)) yield return new(Center.X + dx * distance, Center.Y + dy * distance, h);

            bool Open(ObjectPosition p)
            {
                int x = p.X >> 4, y = p.Y >> 4;
                return x + dx > 0 && y + dy > 0 && x + dx < world.ActiveLotDimension - 1 &&
                    y + dy < world.ActiveLotDimension - 1 && world.RoomAtTile(x + dx, y + dy, h) == room &&
                    (!world.LotRoomMaps.TryGetValue(h, out var map) ||
                     !world.BlocksRouteDirectionAt(map, x, y, direction) &&
                     !world.BlocksRouteDirectionAt(map, x + dx, y + dy, (direction + 4) & 7));
            }
        }
    }

    public static bool Use(SimulationWorld world, XObject item, XPerson child, XPerson? adult, string title,
        CribAction action, string sleepTitle = "Sleep")
    {
        if (child.Youth != YouthStage.Toddler || child.PendingYouth != null || child.NaturalDeathCaption != null ||
            child.Position.Height != item.Position.Height || child.Potty != null || child.Story != null || child.Huggle != null || child.Play != null) return false;
        if (child.Crib is { } occupied)
        {
            if (child.ToddlerCarry != null || occupied != item.Crib || !occupied.Inside) return false;
            if (adult == null)
            {
                if (action != (occupied.Sleeping ? CribAction.Wake : CribAction.Sleep)) return false;
                occupied.Sleep(action == CribAction.Sleep);
                return true;
            }
            return action is CribAction.PickUp or CribAction.LetOut &&
                occupied.Start(world, adult, title, true, action == CribAction.LetOut);
        }
        var members = KindOf(item) == null ? world.MultiTileMembers(item) : [item, item];
        if (members.Count != 2 || members.Any(m => m.NurseryOccupied(world) || m[ObjectData.UseCount] != 0)) return false;
        var crib = new ToddlerCrib(child, members[0], members[1]) { SleepTitle = sleepTitle };
        if (crib.Kind == CribKind.Crib && Math.Abs(crib.a.X - crib.b.X) + Math.Abs(crib.a.Y - crib.b.Y) != 16 ||
            crib.a.X != crib.b.X && crib.a.Y != crib.b.Y) return false;
        if (adult == null)
        {
            if (action != CribAction.Restore || child.Position != crib.Center || child.ToddlerCarry != null) return false;
            crib.Token = $"sleep-{child.Id}-{world.Clock.Ticks}";
            crib.Transfer = Release;
            crib.Rest = crib.Sleeping ? 48 : 0;
        }
        else if (action != CribAction.PutIn || !crib.Start(world, adult, title, false, false)) return false;
        child.Crib = members[0].Crib = members[1].Crib = crib;
        return true;
    }

    private bool Start(SimulationWorld world, XPerson adult, string title, bool takeOut, bool automatic)
    {
        if (adult.Position.Height != Center.Height || !Sides(world, adult).Any(p => Clearance(world, adult, p))) return false;
        var pair = adult.ToddlerCarry ?? new ToddlerCarry(adult, Child);
        if (pair.Child != Child || pair.Actor != adult) return false;
        failedSide = null;
        if (takeOut)
        {
            if (!pair.Fetch()) return false;
            if (!Route(world, adult))
            {
                pair.Detach();
                return false;
            }
            Sleep(false);
        }
        else if (adult.ToddlerCarry == null ? !pair.Begin(world, false, Kind != CribKind.Crib) : Kind != CribKind.Crib || !pair.CanPlay) return false;
        Title = title;
        Token = $"crib-{Child.Id}-{world.Clock.Ticks}";
        Cancelling = false;
        TakingOut = takeOut;
        autonomous = automatic;
        return true;
    }

    private bool Clearance(SimulationWorld world, XPerson adult, ObjectPosition p)
    {
        var dx = along.X == 0 ? 0 : 3;
        var dy = along.Y == 0 ? 0 : 3;
        return Free(new(p.X - dx, p.Y - dy, p.Height)) && Free(new(p.X + dx, p.Y + dy, p.Height));

        bool Free(ObjectPosition foot) => !world.IsPoolTile(foot) && world.CanPlaceObject(adult, foot);
    }

    private bool Route(SimulationWorld world, XPerson adult)
    {
        foreach (var p in Sides(world, adult).OrderBy(p => Math.Abs(p.X - adult.Position.X) + Math.Abs(p.Y - adult.Position.Y)))
        {
            if (p == failedSide || !Clearance(world, adult, p)) continue;
            if (p != adult.Position && (!world.CanPlaceObject(adult, p) || world.IsPoolTile(p) ||
                !world.StartDirectPositionRoute(adult, p))) continue;
            Side = p;
            routed = true;
            return true;
        }
        return false;
    }

    private void Sleep(bool sleep)
    {
        Child.Motives[(int)Motive.SleepState] = sleep ? -100 : 0;
        Age = nextCall = 0;
    }

    private void AdvanceCall(SimulationWorld world)
    {
        if (CallFrame == 0)
        {
            if (!Calling || Age < nextCall || Child.ToddlerCarry != null || Rest != 0) return;
            nextCall = Age + 480;
        }
        if (CallRelease > 0 || !Calling || Child.ToddlerCarry != null)
        {
            if (CallRelease == 0 && CallFrame >= 24) world.StopObjectSounds(Child.Id);
            CallRelease++;
        }
        if (++CallFrame >= CallLength || CallRelease >= ReleaseLength)
            CallFrame = CallRelease = 0;
        if (CallFrame == 24 && CallRelease == 0)
            world.AnimationSound?.Invoke(Child.Id, new(0, "", "sound", Uncomfortable ? "vox_cry_soft" : "vox_whinek", false, false));
    }

    internal bool Valid(SimulationWorld world) => world.ObjectById(first.Id) == first && first.Position == a &&
        world.ObjectById(second.Id) == second && second.Position == b &&
        (Kind == CribKind.Crib || first[ObjectData.Direction] == direction);

    public void Cancel()
    {
        if (Child.ToddlerCarry == null) Sleep(false);
        else if (!Cancelling)
        {
            Cancelling = true;
            if (Moving && (Kind == CribKind.Crib || !Tended)) TakingOut = !TakingOut;
            if (TakingOut) LyingDown = false;
        }
    }

    private IEnumerable<ObjectPosition> ExitPositions(SimulationWorld world)
    {
        foreach (var side in Sides(world)) yield return side;
        var h = Center.Height;
        var room = world.RoomAtTile(a.X >> 4, a.Y >> 4, h);
        for (var radius = 1; radius <= 4; radius++)
        for (var dx = -radius; dx <= radius; dx++)
        for (var dy = -radius; dy <= radius; dy++)
        {
            if (Math.Max(Math.Abs(dx), Math.Abs(dy)) != radius) continue;
            var x = (Center.X >> 4) + dx;
            var y = (Center.Y >> 4) + dy;
            if (x > 0 && y > 0 && x < world.ActiveLotDimension - 1 && y < world.ActiveLotDimension - 1 &&
                world.RoomAtTile(x, y, h) == room)
                yield return new(x * 16 + 8, y * 16 + 8, h);
        }
    }

    internal void RestTick(SimulationWorld world)
    {
        if (Kind != CribKind.Crib || !Valid(world) || Child.Youth != YouthStage.Toddler || Child.PendingYouth != null || Child.NaturalDeathCaption != null)
        {
            var safe = ExitPositions(world).FirstOrDefault(p => !world.IsPoolTile(p) && world.CanPlaceObject(Child, p));
            if (safe.Height != 0) world.SetObjectPosition(Child, safe);
            Clear();
            return;
        }
        Age++;
        if (Sleeping && (Child.Motives[(int)Motive.Energy] >= 98 || Child.Motives[(int)Motive.Hunger] < -85 ||
            Child.Motives[(int)Motive.Bladder] < -95)) Sleep(false);
        Rest = Math.Clamp(Rest + (Sleeping ? 1 : -1), 0, 48);
        AdvanceCall(world);
    }

    internal void Clear()
    {
        if (Sleeping) Sleep(false);
        PackUp();
        if (first.Crib == this) first.Crib = null;
        if (second.Crib == this) second.Crib = null;
        Child.Crib = null;
    }

    internal void Stop(SimulationWorld world, ToddlerCarry pair)
    {
        if (routed) world.CancelDirectPositionRoute(pair.Actor, Side);
        StopTending(world, pair);
        routed = Moving = Cancelling = false;
        if (Inside)
        {
            Transfer = Release;
            pair.Detach();
        }
        else Clear();
    }

    internal void Step(SimulationWorld world, ToddlerCarry pair)
    {
        var actor = pair.Actor;
        if (!LyingDown) Rest = Math.Max(0, Rest - 1);
        if (CallFrame > 0) AdvanceCall(world);
        if (Tending)
        {
            StepTending(world, pair);
            return;
        }
        if (!Inside && actor.Position != Child.Position) world.SetObjectPosition(Child, actor.Position);
        if (!Moving)
        {
            if (Cancelling || !routed && !Route(world, actor)) { Stop(world, pair); return; }
            if (actor.NativeRoute != null) return;
            if (actor.Position != Side || !Sides(world, actor).Contains(Side) || !Clearance(world, actor, Side))
            {
                if (failedSide == null)
                {
                    failedSide = Side;
                    if (Route(world, actor)) return;
                }
                Stop(world, pair);
                return;
            }
            if (!pair.Face(Center) || Rest > 0 || CallFrame > 0) return;
            Moving = true;
            world.AnimationSound?.Invoke(actor.Id, new(0, "", "sound", "vox_char_actor_uhuh", false, false));
        }
        PreviousTransfer = Transfer;
        if (Kind == CribKind.Crib && Transfer == Contact)
        {
            if (!TakingOut && !LyingDown && Child.Motives[(int)Motive.Energy] < 35) LyingDown = true;
            if (LyingDown && Rest < 48) { Rest++; return; }
            if (TakingOut && Rest > 0) return;
        }
        Transfer += TakingOut ? -1 : 1;
        if (Transfer == Contact && !TakingOut)
        {
            world.SetObjectPosition(Child, Center);
            var heading = AvatarDirection.Toward(Side.X - Center.X, Side.Y - Center.Y);
            Child.AnimatorRootDirection = heading;
            Child[ObjectData.Direction] = AvatarDirection.ToObjectDirection(heading);
        }
        if (Transfer == Contact - 1 && TakingOut) world.SetObjectPosition(Child, actor.Position);
        if (Kind != CribKind.Crib) StepSeat(world);
        if (Transfer == StartTending && !TakingOut && Kind != CribKind.Crib) BeginTending(world, pair);
        else if (Transfer == Release && Kind == CribKind.Crib)
        {
            Stop(world, pair);
            actor.CribReleaseTime = actor.AnimatorMilliseconds;
            Sleep(LyingDown || Child.Motives[(int)Motive.Energy] < 35);
            LyingDown = false;
        }
        else if (Transfer == 0)
        {
            Clear();
            if (autonomous || Kind != CribKind.Crib) pair.PutDown();
        }
    }
}

public sealed partial class ToddlerCarry
{
    internal bool Fetch()
    {
        if (Actor == Child || Actor.ToddlerCarry != null || Child.ToddlerCarry != null ||
            PersonAgeCategory.IsChild(Actor) && Actor.Youth != YouthStage.Teen || !Ready(Actor) ||
            !Available(Actor) || Actor.PendingYouth != null) return false;
        Frame = 76;
        Child.ToddlerCarry = Actor.ToddlerCarry = this;
        return true;
    }

    internal void Detach() => Actor.ToddlerCarry = Child.ToddlerCarry = null;
}
