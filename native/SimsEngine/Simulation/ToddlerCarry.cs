using SimsEngine.Character;

namespace SimsEngine.Simulation;

public sealed partial class ToddlerCarry(XPerson actor, XPerson child)
{
    public XPerson Actor { get; } = actor;
    public XPerson Child { get; } = child;
    public int Frame { get; private set; }
    public int HoldTicks { get; private set; }
    public bool Lowering { get; private set; }
    public const int LiftOff = 39;
    public bool Attached => Frame >= LiftOff;
    public bool Kneeling { get; private set; } = ToddlerCrawl.IsDown(child);
    public bool Walking => Frame == 76 && !Lowering;
    public ObjectPosition Ground { get; private set; } = child.Position;
    public (float X, float Y) Spot { get; private set; } = Standing(child);
    internal static (float X, float Y) Standing(XPerson sim) => (sim.AnimatorRootX ?? sim.Position.X, sim.AnimatorRootY ?? sim.Position.Y);
    private bool pending;
    private bool approaching;
    private ObjectPosition? approachTarget;
    public bool FromRoute => approachTarget.HasValue;
    private bool secondRoute;
    private bool release;
    private int wait;
    private bool wantsSteps;

    private bool ReadyToLower => release && Actor.NativeRoute == null && Actor[PersonData.WalkingUpStairs] == 0;

    public bool Suspends(XPerson sim) => Child.Crib is { Fetching: true } || pending ? Ready(sim) :
        Child.Crib != null || sim == Child || !Walking || Action != null || Facing.Turning || ReadyToLower;

    private static bool Ready(XPerson sim) => sim.NativeRoute == null && !Busy(sim);

    public bool Begin(SimulationWorld world, bool restore, bool later = false)
    {
        if (Child.Crib != null || Actor == Child || Child.Youth != YouthStage.Toddler ||
            PersonAgeCategory.IsChild(Actor) && Actor.Youth != YouthStage.Teen ||
            Actor.ToddlerCarry != null || Child.ToddlerCarry != null ||
            Actor.Position.Height != Child.Position.Height || !Available(Actor) || !Available(Child)) return false;
        if (restore) Frame = 76;
        else if (later || !Ready(Actor) || !Ready(Child) || TurnedStance(Actor) != null) pending = true;
        else if (!Approach(world)) return false;
        Child.ToddlerCarry = Actor.ToddlerCarry = this;
        return true;
    }

    private bool Approach(SimulationWorld world)
    {
        if (Seat != null)
        {
            Ground = Seat.Front;
            approaching = Seat.Approach(world, Actor);
            return approaching;
        }
        Ground = Child.Position;
        if (wantsSteps && StandBack(world)) return true;
        gap = 16;
        if (Near(world)) return true;
        foreach (var target in Neighbors(world, Child, Actor).OrderBy(point => RouteExecutor.WalkCost(world, Actor, point)))
        {
            if (!world.StartDirectPositionRoute(Actor, target)) continue;
            approachTarget = target;
            approaching = true;
            return true;
        }
        return false;
    }

    private static bool Available(XPerson sim) => !PersonAgeCategory.IsPet(sim) &&
        sim.NaturalDeathCaption == null && sim[PersonData.IsGhost] == 0 &&
        sim[PersonData.Sitting] == 0 && sim[PersonData.IsPersonAtWorkSchool] == 0 &&
        sim[PersonData.IsSwimming] == 0 && sim.Motives[(int)Motive.SleepState] >= 0 &&
        sim.Potty == null && sim.Story == null && sim.Huggle == null && sim.Play == null && !sim.NativeOutfitTransitionActive && sim.CarryAnimationPlayback == null;

    public static bool UsePotty(SimulationWorld world, XPerson child, string title, XObject? chair = null)
    {
        if (child.Youth != YouthStage.Toddler || child.Crib != null || child.PottyLessons < 3 || child.ToddlerCarry != null ||
            !Available(child) || !Ready(child) || child.PendingYouth != null) return false;
        var seat = chair == null ? null : new ToddlerSeat(chair, child);
        if (seat != null && !seat.Approach(world, null)) return false;
        child.Potty = new(title, $"potty-{child.Id}-{world.Clock.Ticks}", seat);
        seat?.Reserve();
        return true;
    }

    private static bool Busy(XPerson sim) => sim.CurrentActionRecord?.Owner != null ||
        sim.ActionQueueCurrent != sim.ActionQueueEnd;

    private bool Near(SimulationWorld world)
    {
        if (!ReachableGap(Actor.Position, Child.Position)) return false;
        int x = Child.Position.X >> 4, y = Child.Position.Y >> 4, level = Child.Position.Height;
        int ax = Actor.Position.X >> 4, ay = Actor.Position.Y >> 4;
        if (world.RoomAtTile(ax, ay, level) != world.RoomAtTile(x, y, level)) return false;
        if (!world.LotRoomMaps.TryGetValue(level, out var map) || x == ax && y == ay) return true;
        var direction = AvatarDirection.ToObjectDirection(AvatarDirection.Toward(ax - x, ay - y));
        return !world.BlocksRouteDirectionAt(map, x, y, direction) &&
            !world.BlocksRouteDirectionAt(map, ax, ay, (direction + 4) & 7);
    }

    private static bool ReachableGap(ObjectPosition a, ObjectPosition b)
    {
        int dx = a.X - b.X, dy = a.Y - b.Y;
        return dx * dx + dy * dy is >= 169 and <= 289;
    }

    internal static IEnumerable<ObjectPosition> Neighbors(SimulationWorld world, XPerson center, XPerson moving)
    {
        int x = center.Position.X >> 4, y = center.Position.Y >> 4, h = center.Position.Height;
        var room = world.RoomAtTile(x, y, h);
        var facing = center[ObjectData.Direction] & 6;
        foreach (var delta in new[] { 0, 2, 6, 4 })
        {
            var (dx, dy) = ((facing + delta) & 7) switch { 0 => (0,-1), 2 => (1,0), 4 => (0,1), _ => (-1,0) };
            int tx = x + dx, ty = y + dy;
            if (tx < 1 || ty < 1 || tx >= world.ActiveLotDimension - 1 || ty >= world.ActiveLotDimension - 1 ||
                world.RoomAtTile(tx, ty, h) != room) continue;
            if (world.LotRoomMaps.TryGetValue(h, out var map) && world.BlocksRouteDirectionAt(map, x, y, (facing + delta) & 7)) continue;
            var target = new ObjectPosition(center.Position.X + dx * 16, center.Position.Y + dy * 16, h);
            if (!world.IsPoolTile(target) && world.CanPlaceObject(moving, target)) yield return target;
        }
    }

    public void PutDown() => release = true;

    internal bool Rested(SimulationWorld world) => Ready(Actor) && Ready(Child) && Settle(world);

    internal void Leave(SimulationWorld world) => End(world);

    public ToddlerFacing Facing { get; } = new(actor, child);
    internal bool Face(ObjectPosition point) => Facing.Face(point, Attached);

    private void End(SimulationWorld world)
    {
        StopScene(world);
        if (approaching && approachTarget is { } target) world.CancelDirectPositionRoute(Actor, target);
        if (approaching) Seat?.Cancel(world, Actor);
        Child.Crib?.Stop(world, this);
        if (Actor.ToddlerCarry == this && Attached && world.ObjectById(Child.Id) == Child)
        {
            var safe = Neighbors(world, Actor, Child).FirstOrDefault();
            world.SetObjectPosition(Child, safe.Height > 0 ? safe : Ground);
        }
        Seat?.Release();
        Actor.ToddlerCarry = Child.ToddlerCarry = null;
    }

    internal void Tick(SimulationWorld world)
    {
        if (world.ObjectById(Actor.Id) != Actor || world.ObjectById(Child.Id) != Child ||
            Child.Youth != YouthStage.Toddler || Child.Crib?.Valid(world) == false || !Available(Child) || !Available(Actor) ||
            Child.PendingYouth != null || Actor.PendingYouth != null ||
            Seat != null && (!Seat.Valid(world, Actor) || !pending && !approaching && !Seat.Arrived(Actor)))
        {
            End(world);
            return;
        }
        if (Child.Crib is { Cancelling: true, Moving: false } bed && !Walking)
        {
            bed.Stop(world, this);
            release = true;
        }
        if (Child.Crib is { Preparing: true } readying)
        {
            readying.Prepare(world, this);
            return;
        }
        if (pending)
        {
            if (release || ++wait > 2400) { End(world); return; }
            if (!Ready(Actor) || !Ready(Child) || !Settle(world)) return;
            pending = false;
            wait = 0;
            if (Actor.Position.Height != Child.Position.Height || !Approach(world)) { End(world); return; }
        }
        if (approaching)
        {
            if (release) { End(world); return; }
            if (Actor.NativeRoute != null || Child.NativeRoute != null) return;
            if (Seat != null && !secondRoute)
            {
                secondRoute = true;
                if (!Seat.FinishApproach(world, Actor)) { End(world); return; }
                if (Actor.NativeRoute != null || Child.NativeRoute != null) return;
            }
            approaching = false;
            if (Seat != null ? !Seat.Arrived(Actor) : release || (gap == StepsGap ? Actor.Position != approachTarget : !Near(world)))
            {
                End(world);
                return;
            }
        }
        if (Playing)
        {
            StepScene(world);
            return;
        }
        if (release && !Attached && !Lowering && ActionFrame == 0)
        {
            if (Frame == 0) { End(world); return; }
            Action = null;
            Lowering = true;
        }
        if (Action != null && scene == null && (Walking || Frame == 32 && FloorCare))
        {
            if (StepCare(world)) return;
        }
        if (Walking)
        {
            HoldTicks++;
            if (Child.Crib is { } crib)
            {
                crib.Step(world, this);
                return;
            }
            var next = Actor.ActionQueueCurrent == Actor.ActionQueueEnd ? null : Actor.ActionQueue[Actor.ActionQueueCurrent & 7].Owner;
            if (Busy(Child) || next != null && next.TypeRecord?.Key != 0x7c4) release = true;
            if (Actor.Position != Child.Position) world.SetObjectPosition(Child, Actor.Position);
            if (!ReadyToLower) return;
            var landing = Neighbors(world, Actor, Child).FirstOrDefault();
            if (landing.Height == 0)
            {
                if (++wait > 100) release = false;
                return;
            }
            if (!Face(landing)) return;
            Ground = landing;
            Spot = (landing.X, landing.Y);
            Lowering = true;
        }
        if (Frame == 0)
        {
            if (Child.Crawl is { GettingUp: true }) return;
            if (!Lowering) Kneeling = ToddlerCrawl.IsDown(Child);
        }
        if (Frame == 0 && (Child.Crawl is { OnFloor: true, Weight: > 0 } || !Face(Ground))) return;
        if (Frame == 0 && (scene != null || Action != null && !Lowering && Unwilling() && FindScene("toddler-refuse") != null))
        {
            BeginScene(world);
            return;
        }
        if (Frame == 0) Spot = Seat == null ? Standing(Child) : (Ground.X, Ground.Y);
        Frame += Lowering ? -1 : 1;
        if (!Lowering && Action == null && !release)
        {
            if (Frame == 13) world.AnimationSound?.Invoke(Actor.Id, new(0, "", "sound", "vox_char_actor_uhuh", false, false));
            if (Frame == 46) world.AnimationSound?.Invoke(Child.Id, new(0, "", "sound", "vox_laugh_giggle", false, false));
        }
        if (Frame == LiftOff && !Lowering && !FloorCare)
        {
            world.SetObjectPosition(Child, Actor.Position);
            Actor.Motives[(int)Motive.Social] = Math.Min(100, Actor.Motives[(int)Motive.Social] + 4);
            Child.Motives[(int)Motive.Social] = Math.Min(100, Child.Motives[(int)Motive.Social] + 8);
        }
        if (Frame == LiftOff - 1 && Lowering)
        {
            if (!world.CanPlaceObject(Child, Ground))
            {
                Frame = LiftOff;
                Lowering = false;
                return;
            }
            world.SetObjectPosition(Child, Ground);
            var direction = AvatarDirection.Toward(Actor.Position.X - Ground.X, Actor.Position.Y - Ground.Y);
            Child.AnimatorRootDirection = direction;
            Child[ObjectData.Direction] = AvatarDirection.ToObjectDirection(direction);
        }
        if (Frame > 0) return;
        if (scene == null || Cancelling)
        {
            End(world);
            return;
        }
        Lowering = release = false;
    }
}
