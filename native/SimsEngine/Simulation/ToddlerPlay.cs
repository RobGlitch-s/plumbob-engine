using System.Globalization;
using SimsEngine.Character;

namespace SimsEngine.Simulation;

public enum ToddlerPlayKind { Ask, Cry, Gym, Sorter, Wagon, Blocks }

public sealed class ToddlerPlay
{
    private const string RisingClip = "c2o-campfire-stand";
    private const int Patience = 1600, Beside = 8, Behind = 9, Across = 12, Lane = 2;

    public const int Shapes = 4, ShapeTicks = 62, Grasp = 16, OverHole = 36, Drop = 42, SpillTicks = 72, SpillPour = 34;
    public const int BlockTicks = 66, BlockGrasp = 14, BlockLand = 48, BlockStep = 6, Tower = 12, ToppleTicks = 48, ToppleContact = 18;
    public const int LessonsToWalk = 3;
    private const int Fumble = 30;
    private static readonly (int At, int Length)[] Turns = [(0, 62), (62, 62 + Fumble), (154, 46), (200, 62)];
    private static readonly (int At, int Contact, int Length)[] Bats = [(8, 20, 40), (74, 12, 24), (98, 11, 26), (148, 15, 32), (206, 26, 48)];
    public const int LastBat = 4;

    public static (int Shape, float Step, float Fumbling)? ShapeAt(float time)
    {
        if (time < 0 || time >= Turns[^1].At + Turns[^1].Length) return null;
        var shape = Array.FindLastIndex(Turns, turn => time >= turn.At);
        var step = time - Turns[shape].At;
        if (shape == 1 && step > OverHole) return (shape, MathF.Max(OverHole, step - Fumble), Math.Clamp((step - OverHole) / Fumble, 0, 1) % 1);
        return (shape, step * (shape == 1 ? 1 : (float)ShapeTicks / Turns[shape].Length), 0);
    }

    public static (int Swing, float Beat, int Contact, int Length)? BatAt(float time)
    {
        var swing = Array.FindLastIndex(Bats, bat => time >= bat.At);
        return swing < 0 || time >= Bats[swing].At + Bats[swing].Length ? null : (swing, time - Bats[swing].At, Bats[swing].Contact, Bats[swing].Length);
    }
    public const float BehindTiles = Behind / 16f;

    public XPerson Child { get; }
    public XPerson? Partner { get; }
    public XObject? Item { get; }
    public ToddlerPlayKind Kind { get; }
    public string Title { get; }
    public string Token { get; }
    public ToddlerFacing Facing { get; }
    public bool Playing { get; private set; }
    public bool Cancelling { get; private set; }
    public bool Rewarded { get; private set; }
    public bool Rolling => Playing && Kind == ToddlerPlayKind.Wagon;
    public int Frame { get; private set; }
    public int Placed { get; private set; }
    public int Stage { get; private set; }
    public bool Toppling { get; private set; }
    public int? PlayFrom { get; private set; }
    public int? SpillFrom { get; private set; }
    private ObjectPosition place, seat;
    private readonly List<ObjectPosition> inTheWay = [];
    private readonly ObjectPosition focus, itemPosition;
    private readonly ToddlerFacing? watching;
    private readonly bool joining;
    private readonly Dictionary<string, int> cues = [];
    private readonly List<(int At, bool Holding)> holds = [];
    private readonly List<(float From, float To, float Distance)> rolls = [];
    private int waiting, length, reward;
    private bool pending, graduating;
    private float? stopped;
    private AvatarAnimationClip? staged;

    private ToddlerPlay(XPerson child, ToddlerPlayKind kind, string title, XPerson? partner, XObject? item, ObjectPosition focus, int tick)
    {
        (Child, Kind, Title, Partner, Item, this.focus) = (child, kind, title, partner, item, focus);
        itemPosition = item?.Position ?? default;
        Facing = new(child, child);
        joining = partner != null && item != null;
        if (joining) watching = new(partner!, partner!);
        Token = $"toddler-{kind}-{child.Id}-{tick}".ToLowerInvariant();
    }

    private static string SceneOf(ToddlerPlayKind kind) => "toddler-" + kind.ToString().ToLowerInvariant();

    private static AvatarAnimationClip? Clip(XPerson child, ToddlerPlayKind kind, bool graduating = false) => graduating
        ? child.ToddlerClips?.Invoke(RisingClip + AvatarAnimationClip.SceneMark + SceneOf(kind)) : ToddlerCrawl.SceneClip(child, SceneOf(kind));

    private AvatarAnimationClip? Watching() => Child.ToddlerClips?.Invoke(
        (Partner!.Youth == YouthStage.Teen ? "c2o-idle1" : "a2o-standing-loop") + AvatarAnimationClip.SceneMark + SceneOf(Kind));

    private static bool Eligible(XPerson sim) => sim.PendingYouth == null &&
        sim.ToddlerCarry == null && sim.Potty == null && sim.Crib == null && sim.Story == null && sim.Huggle == null &&
        sim.NaturalDeathCaption == null && !sim.NativeOutfitTransitionActive && sim.CarryAnimationPlayback == null &&
        sim[PersonData.IsGhost] == 0 && sim[PersonData.IsSwimming] == 0 && sim[PersonData.WalkingUpStairs] == 0 &&
        sim[PersonData.IsPersonAtWorkSchool] == 0 && sim[PersonData.Sitting] == 0 && sim.Motives[(int)Motive.SleepState] >= 0;

    private static bool Ready(XPerson sim) => sim.NativeRoute == null && sim.CurrentActionRecord?.Owner == null && sim.ActionQueueCurrent == sim.ActionQueueEnd;

    public static bool Available(XPerson child) => child.Youth == YouthStage.Toddler && Eligible(child) && child.Play == null && Ready(child);

    public static bool Possible(SimulationWorld world, XPerson child, ToddlerPlayKind kind, XPerson? partner, XObject? item)
    {
        var toy = kind is not (ToddlerPlayKind.Ask or ToddlerPlayKind.Cry);
        if (child.Youth != YouthStage.Toddler || !Eligible(child) || child.Play != null || !toy && !Ready(child) ||
            Clip(child, kind) == null || partner == child || item is XPerson || toy != (item != null) ||
            kind == ToddlerPlayKind.Ask && partner == null || partner != null && kind is not (ToddlerPlayKind.Ask or ToddlerPlayKind.Sorter)) return false;
        if ((item ?? partner) is { } target && (target.Position.Height != child.Position.Height || target.Position.X < 0)) return false;
        if (!toy) return true;
        if (partner != null && (!Eligible(partner) || partner.Play != null || PersonAgeCategory.IsPet(partner) ||
            PersonAgeCategory.IsChild(partner) && partner.Youth != YouthStage.Teen || partner.Position.Height != item!.Position.Height)) return false;
        return item![ObjectData.UseCount] == 0 && !item.NurseryOccupied(world) && ChildSpots(world, child, kind, item).Any() &&
            (partner == null || PartnerSpots(world, partner, item).Any());
    }

    public static bool Begin(SimulationWorld world, XPerson child, ToddlerPlayKind kind, string title, XPerson? partner = null, XObject? item = null)
    {
        if (!Possible(world, child, kind, partner, item)) return false;
        var play = new ToddlerPlay(child, kind, title, partner, item, (item ?? partner)?.Position ?? child.Position, world.Clock.Ticks);
        if (item == null && !play.Approach(world)) return false;
        child.Play = play;
        if (item == null) return true;
        play.pending = true;
        item.NurseryPlay = play;
        if (partner != null) partner.Play = play;
        return true;
    }

    private bool Approach(SimulationWorld world)
    {
        place = Child.Position;
        if (Item == null && Partner == null) return true;
        if (Kind == ToddlerPlayKind.Wagon && !ClearAhead(world, Item!, Child) && ClearAhead(world, Item!, Child, -1))
        {
            Item![ObjectData.Direction] = (short)((Item[ObjectData.Direction] + 4) & 7);
            world.DisplayRefreshRequested = true;
        }
        if (Walk(world, Child, Item != null ? ChildSpots(world, Child, Kind, Item) : ToddlerCarry.Neighbors(world, Partner!, Child)) is not { } spot) return false;
        place = spot;
        if (!joining) return true;
        if (Walk(world, Partner!, PartnerSpots(world, Partner!, Item!).Except(inTheWay)) is not { } side)
        {
            world.CancelDirectPositionRoute(Child, place);
            return false;
        }
        seat = side;
        return true;
    }

    private static ObjectPosition? Walk(SimulationWorld world, XPerson sim, IEnumerable<ObjectPosition> spots)
    {
        foreach (var spot in spots.OrderBy(p => RouteExecutor.WalkCost(world, sim, p)))
            if (sim.Position == spot || world.StartDirectPositionRoute(sim, spot)) return spot;
        return null;
    }

    private static (int X, int Y) Front(XObject item) => (item[ObjectData.Direction] & 6) switch { 0 => (0, -1), 2 => (1, 0), 4 => (0, 1), _ => (-1, 0) };

    private static IEnumerable<ObjectPosition> ChildSpots(SimulationWorld world, XPerson child, ToddlerPlayKind kind, XObject item)
    {
        var (x, y) = Front(item);
        return kind switch
        {
            ToddlerPlayKind.Sorter or ToddlerPlayKind.Blocks => Around(world, item, child, Beside, (x, y)),
            ToddlerPlayKind.Wagon => ClearAhead(world, item, child) ? Around(world, item, child, Behind, (-x, -y)) : ClearAhead(world, item, child, -1) ? Around(world, item, child, Behind, (x, y)) : [],
            _ => Around(world, item, child, Beside, (0, -1), (1, 0), (0, 1), (-1, 0))
        };
    }

    private static IEnumerable<ObjectPosition> PartnerSpots(SimulationWorld world, XPerson sim, XObject item)
    {
        var (x, y) = Front(item);
        return Around(world, item, sim, Across, (-x, -y), (y, x), (-y, -x));
    }

    private static bool ClearAhead(SimulationWorld world, XObject item, XPerson child, int way = 1)
    {
        var (dx, dy) = Front(item);
        (dx, dy) = (dx * way, dy * way);
        int x = item.Position.X >> 4, y = item.Position.Y >> 4, h = item.Position.Height;
        for (var step = 1; step <= Lane + 1; step++)
        {
            int tx = x + dx * step, ty = y + dy * step;
            var spot = new ObjectPosition(item.Position.X + dx * 16 * step, item.Position.Y + dy * 16 * step, h);
            if (!Open(world, tx, ty, h, tx - dx, ty - dy, dx, dy) || world.IsPoolTile(spot) ||
                !(child.Position.X >> 4 == tx && child.Position.Y >> 4 == ty) && !world.CanPlaceObject(item, spot)) return false;
        }
        return true;
    }

    private static bool Open(SimulationWorld world, int tx, int ty, int h, int x, int y, int dx, int dy) =>
        tx >= 1 && ty >= 1 && tx < world.ActiveLotDimension - 1 && ty < world.ActiveLotDimension - 1 &&
        world.RoomAtTile(tx, ty, h) == world.RoomAtTile(x, y, h) &&
        (!world.LotRoomMaps.TryGetValue(h, out var map) ||
            !world.BlocksRouteDirectionAt(map, x, y, AvatarDirection.ToObjectDirection(AvatarDirection.Toward(dx, dy))));

    private static IEnumerable<ObjectPosition> Around(SimulationWorld world, XObject item, XPerson sim, int reach, params (int X, int Y)[] sides)
    {
        int x = item.Position.X >> 4, y = item.Position.Y >> 4, h = item.Position.Height;
        foreach (var (dx, dy) in sides)
        {
            if (!Open(world, x + dx, y + dy, h, x, y, dx, dy)) continue;
            var spot = new ObjectPosition(item.Position.X + dx * reach, item.Position.Y + dy * reach, h);
            if (!world.IsPoolTile(spot) && (sim.Position == spot || world.CanPlaceObject(sim, spot))) yield return spot;
        }
    }

    internal bool Suspends(XPerson sim) => !pending || Ready(sim);

    public void Cancel() => Cancelling = true;

    public void Interrupt(SimulationWorld world) => End(world);

    internal bool InUse(SimulationWorld world) => world.ObjectById(Child.Id) == Child && Child.Play == this;

    private bool Valid(SimulationWorld world) => world.ObjectById(Child.Id) == Child && Child.Youth == YouthStage.Toddler && Eligible(Child) && Child.Play == this &&
        (Item == null || world.ObjectById(Item.Id) == Item && Item.Position == itemPosition) &&
        (!joining || world.ObjectById(Partner!.Id) == Partner && Eligible(Partner) && Partner.Play == this);

    internal void Tick(SimulationWorld world)
    {
        if (!Valid(world)) { End(world); return; }
        if (!Playing)
        {
            if (Cancelling || ++waiting > Patience) { End(world); return; }
            if (pending)
            {
                if (!Ready(Child) || joining && !Ready(Partner!)) return;
                pending = false;
                if (!Approach(world)) End(world);
                return;
            }
            if (Child.NativeRoute != null || joining && Partner!.NativeRoute != null) return;
            if (joining && Child.Position != place && Partner!.Position == seat && inTheWay.Count < 2)
            {
                inTheWay.Add(seat);
                if (!Approach(world)) End(world);
                return;
            }
            if (Child.Position != place || joining && Partner!.Position != seat ||
                Partner != null && !joining && Partner.Position != focus && !Near(Partner)) { End(world); return; }
            if (Child.Crawl is { OnFloor: true, Weight: > 0 } or { GettingUp: true }) return;
            if (Kind == ToddlerPlayKind.Wagon && Child.Crawl is { Settled: true } seated)
            {
                seated.GetUp(Child);
                return;
            }
            if (Kind == ToddlerPlayKind.Wagon && !ClearAhead(world, Item!, Child)) { End(world); return; }
            var facing = place == focus || Facing.Face(Partner is { } moved && !joining ? moved.Position : focus, true);
            if (joining && !watching!.Face(focus, true) || !facing) return;
            Start(world);
            return;
        }
        Frame++;
        if (Kind is ToddlerPlayKind.Ask or ToddlerPlayKind.Cry && Frame == 12) ShowNeed(world);
        if (Kind == ToddlerPlayKind.Sorter) Sort(world);
        if (Kind == ToddlerPlayKind.Gym) Bat(world);
        if (Kind == ToddlerPlayKind.Blocks) Build(world);
        if (Kind == ToddlerPlayKind.Wagon) Roll(world);
        if (Child.Play != this) return;
        if (Frame < length && (Child.AnimationPlayback is { Clip.IsScene: true } || joining && Partner!.AnimationPlayback is { Clip.IsScene: true })) return;
        End(world);
    }

    private void Start(SimulationWorld world)
    {
        graduating = Kind == ToddlerPlayKind.Wagon && Child.Crawls && Child.WagonLessons >= LessonsToWalk - 1;
        if (Clip(Child, Kind, graduating) is not { } clip || joining && Watching() is null) { End(world); return; }
        Playing = true;
        length = (int)MathF.Ceiling(clip.DurationMilliseconds / 42);
        reward = length * 3 / 5;
        foreach (var moment in clip.SoundEvents ?? [])
            if (moment.Resource == "cue")
                foreach (var cue in moment.Cue.Split(' '))
                    if (cue is "hold" or "free") holds.Add((moment.TimeMilliseconds / 42, cue == "hold"));
                    else cues.TryAdd(cue, moment.TimeMilliseconds / 42);
            else if (moment.Resource == "travel" && moment.Cue.Split(':') is [var time, var distance])
                rolls.Add((moment.TimeMilliseconds, moment.TimeMilliseconds + float.Parse(time, CultureInfo.InvariantCulture), float.Parse(distance, CultureInfo.InvariantCulture)));
        PlayFrom = cues.TryGetValue("play", out var from) ? from : null;
        if (Kind == ToddlerPlayKind.Sorter) Show(world, 0);
        if (Kind == ToddlerPlayKind.Blocks)
        {
            Stage = Item![ObjectData.Graphic] / BlockStep * BlockStep;
            Toppling = Stage >= Tower;
        }
        staged = clip;
        ToddlerCarry.Play(world, Child, clip);
        if (joining) ToddlerCarry.Play(world, Partner!, Watching()!);
    }

    private void Skip(SimulationWorld world, float milliseconds)
    {
        Frame = (int)(milliseconds / 42);
        if (staged is { } clip) ToddlerCarry.Play(world, Child, clip, milliseconds);
        if (joining && Watching() is { } watched) ToddlerCarry.Play(world, Partner!, watched, milliseconds);
    }

    private void Skip(SimulationWorld world, string cue) => Skip(world, cues[cue] * 42);

    private void Finish(SimulationWorld world)
    {
        PlayFrom = null;
        Skip(world, cues["close"] * 42 - 400);
    }

    private void Sort(SimulationWorld world)
    {
        if (PlayFrom is not { } play) return;
        if (Frame < play) return;
        if (Frame == play && Cancelling) { Finish(world); return; }
        if (SpillFrom is null && ShapeAt(Frame - play) is var (shape, step, _))
        {
            var before = ShapeAt(Frame - play - 1) is { } last && last.Shape == shape ? last.Step : -1;
            if (before < Grasp && step >= Grasp) Show(world, (short)(shape + 1));
            if (before < Drop && step >= Drop)
            {
                Placed = shape + 1;
                Reward(world, 6, Partner == null ? 2 : 3);
            }
            if (ShapeAt(Frame - play + 1)?.Shape != shape && Cancelling && Frame < cues["cheer"] - 1) Skip(world, "spill");
        }
        if (Frame == cues["spill"]) SpillFrom = Frame;
        if (SpillFrom is { } tipping && Frame == tipping + SpillPour)
        {
            Placed = 0;
            Show(world, 0);
        }
    }

    private void Reward(SimulationWorld world, int fun, int logic)
    {
        Rewarded = true;
        ToddlerCarry.Add(Child, Motive.Fun, fun);
        if (logic > 0) Child[PersonData.LogicSkill] = (short)Math.Min(1000, Child[PersonData.LogicSkill] + logic);
        if (!joining) return;
        ToddlerCarry.Add(Child, Motive.Social, 5);
        ToddlerCarry.Add(Partner!, Motive.Social, 4);
        ToddlerCarry.Add(Partner!, Motive.Fun, 3);
        ToddlerCarry.Bond(world, Child, Partner!, 2, 0);
        ToddlerCarry.Bond(world, Partner!, Child, 2, 0);
    }

    private void Bat(SimulationWorld world)
    {
        if (PlayFrom is not { } play) return;
        if (Frame < play) return;
        if (Frame == play && Cancelling) { Finish(world); return; }
        if (Array.FindLastIndex(Bats, bat => Frame - play >= bat.At) is not (>= 0 and var swing)) return;
        var step = Frame - play - Bats[swing].At;
        if (step == Bats[swing].Contact) Reward(world, 5, 0);
        if (Array.FindLastIndex(Bats, bat => Frame - play >= bat.At + bat.Contact) is >= 0 and var hit)
            Show(world, (short)(Frame - play - Bats[hit].At - Bats[hit].Contact is < 32 and var since ? since / 2 % 8 : 0));
        if (step == Bats[swing].Length - 1 && Cancelling && swing < LastBat)
        {
            Show(world, 0);
            Finish(world);
        }
    }

    private void Build(SimulationWorld world)
    {
        if (PlayFrom is not { } play || Frame < play) return;
        if (Frame == play && Cancelling) { Finish(world); return; }
        var step = Frame - play;
        if (Toppling)
        {
            if (step >= ToppleContact) Show(world, (short)Math.Max(0, Tower - (step - ToppleContact)));
            if (step == ToppleContact) (Stage, Placed) = (0, 1);
            if (step == ToppleContact + BlockStep) Reward(world, 10, 0);
            if (step == ToppleTicks) Cheer();
            return;
        }
        step %= BlockTicks;
        if (step > BlockGrasp && step <= BlockLand && Stage < Tower)
            Show(world, (short)(Stage + (int)MathF.Round((float)BlockStep * (step - BlockGrasp) / (BlockLand - BlockGrasp))));
        if (step == BlockLand && Stage < Tower)
        {
            Stage += BlockStep;
            Placed++;
            Reward(world, 12, 0);
        }
        if (step == BlockTicks - 1 && (Cancelling || Stage == Tower)) Cheer();

        void Cheer()
        {
            PlayFrom = null;
            if (Frame < cues["cheer"]) Skip(world, "cheer");
        }
    }

    private void Roll(SimulationWorld world)
    {
        if (Cancelling && Frame < cues["push"])
        {
            if (Holding(0) is 0) End(world);
            else if (Frame == cues["push"] - 1) { stopped = 0; Rewarded = true; Cancelling = false; Skip(world, "close"); }
            return;
        }
        var pull = cues["pull"];
        if (Cancelling && Frame < pull && rolls.Any(roll => Frame * 42 >= roll.To && Frame * 42 < roll.To + 42) && Offset(Frame * 42) is > 0 and var out_)
        {
            stopped = out_;
            Skip(world, "close");
            Rewarded = true;
            return;
        }
        if (Frame < pull || Rewarded) return;
        Reward(world, 22, 0);
        if (Child.Crawls) Child.WagonLessons = Math.Min(LessonsToWalk, Child.WagonLessons + 1);
    }

    public bool Moving => Playing && rolls.Any(roll => Frame * 42 >= roll.From - 42 && Frame * 42 < roll.To);

    private float Offset(float milliseconds)
    {
        if (stopped is { } rested) return rested;
        var moved = 0f;
        foreach (var roll in rolls) moved += roll.Distance * Math.Clamp((milliseconds - roll.From) / (roll.To - roll.From), 0, 1);
        return moved;
    }

    public (float X, float Y) TravelOffset(float alpha)
    {
        if (!Rolling || Child.AnimationPlayback is not { Clip: { IsScene: true, FrameCount: > 0 } clip } playback) return default;
        var moved = Offset(playback.Frame / clip.FrameCount * clip.DurationMilliseconds + (playback.EndReached ? 0 : alpha * 42));
        var (x, y) = Front(Item!);
        return (x * moved, y * moved);
    }

    public float Holding(float alpha)
    {
        const float ease = 10;
        var weight = 0f;
        foreach (var (at, holding) in holds)
        {
            var amount = Math.Clamp((Frame + alpha - at) / ease, 0, 1);
            weight += ((holding ? 1 : 0) - weight) * amount * amount * (3 - 2 * amount);
        }
        return weight;
    }

    private void Show(SimulationWorld world, short graphic)
    {
        if (Item![ObjectData.Graphic] == graphic) return;
        Item[ObjectData.Graphic] = graphic;
        world.DisplayRefreshRequested = true;
    }

    internal ToddlerFacing FacingOf(XPerson sim) => joining && sim == Partner ? watching! : Facing;

    private bool Near(XPerson partner) =>
        Math.Abs(partner.Position.X - Child.Position.X) <= 24 && Math.Abs(partner.Position.Y - Child.Position.Y) <= 24;

    private void ShowNeed(SimulationWorld world)
    {
        if (Child.RuntimeSlots.Count == 0 || !ToddlerThoughts.Show(world, Child, Child.RuntimeSlots[0], true)) return;
        Child.RuntimeSlots[0].WriteWord(0x34, 1);
        Child.RuntimeSlots[0].ActivateForTicks(90);
        world.DisplayRefreshRequested = true;
    }

    private void Leave(SimulationWorld world)
    {
        var (x, y) = Front(Item!);
        var moved = (int)MathF.Round(Offset(Frame * 42) * 16);
        if (moved == 0) return;
        ObjectPosition Along(ObjectPosition from) => new(from.X + x * moved, from.Y + y * moved, from.Height);
        world.SetObjectPosition(Item!, Along(itemPosition));
        world.SetObjectPosition(Child, Along(Child.Position));
        world.DisplayRefreshRequested = true;
    }

    private void End(SimulationWorld world)
    {
        if (Item?.NurseryPlay == this)
        {
            Item.NurseryPlay = null;
            if (Kind == ToddlerPlayKind.Blocks) { if (Playing) Show(world, (short)Stage); }
            else if (Kind != ToddlerPlayKind.Wagon) Show(world, 0);
        }
        if (joining && Partner!.Play == this)
        {
            Partner.Play = null;
            if (!Playing && !pending) world.CancelDirectPositionRoute(Partner, seat);
            if (Playing)
            {
                if (Partner.AnimationPlayback is { Clip.IsScene: true }) world.StopReachAnimation(Partner);
                world.RestartIdle(Partner);
            }
        }
        if (Child.Play != this) return;
        if (Playing && Kind == ToddlerPlayKind.Wagon && Item != null && world.ObjectById(Item.Id) == Item && Item.Position == itemPosition) Leave(world);
        if (!Playing && !pending) world.CancelDirectPositionRoute(Child, place);
        Child.Play = null;
        if (!Playing) return;
        if (Child.AnimationPlayback is { Clip.IsScene: true }) world.StopReachAnimation(Child);
        if (graduating)
        {
            if (Child.WagonLessons >= LessonsToWalk)
            {
                Child.ToddlerLessons.Add(ToddlerAction.Walk);
                if (Child.Crawl is { } crawl) crawl.Learned = true;
            }
        }
        Child.Crawl?.SitDown(Child, staged, Frame * 42);
    }
}
