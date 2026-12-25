using System.Numerics;
using SimsEngine.Character;

namespace SimsEngine.Simulation;

public sealed class OldAgeFarewell
{
    public sealed class Mourner(XPerson sim, int slot)
    {
        public XPerson Sim { get; } = sim;
        public int Slot { get; } = slot;
        public ObjectPosition? Place { get; internal set; }
        public bool Settled { get; internal set; }
        public float Facing { get; internal set; }
        public float Settling { get; internal set; }
    }

    public const uint ReaperGuid = 0xa23f4aea;
    public const float TickSeconds = .042f;
    public const float Length = 29.3f;
    public const float HalfGap = .56f, StartZ = .74f, DoorZ = -1.05f;
    public const float SkipFrom = 18.6f, Skip = 1.4f;
    public const float Lean = .36f;
    public const float WalkSpeed = .9f, WalkRamp = .29f;
    private const float Arrival = 2.36f, FirstPause = 7.82f, SecondPause = 19.46f, LastRitual = 5.4f;
    private const string Ritual = "a2o-reaper-ritual-";
    private const short CeremonyTree = 4099;

    public XPerson Elder { get; }
    private readonly short family;
    public XPerson? Reaper { get; private set; }
    public IReadOnlyList<Mourner> Mourners => mourners;
    public Vector2 Origin { get; private set; }
    public int Heading { get; private set; }
    public int Level { get; }
    public Vector2 ElderStart { get; private set; }
    public float ElderStartFacing { get; private set; }
    public Vector2 ReaperStart { get; private set; }
    public float ReaperStartFacing { get; private set; }
    public float Time { get; private set; } = float.NegativeInfinity;
    public float Clock { get; private set; }
    public float Closing { get; private set; }
    public bool Paused { get; private set; }
    public float Held { get; private set; }
    public bool Reprieved { get; private set; }
    public bool Alone { get; private set; }
    public bool Started => Reaper != null;
    public bool Over => Started && Time >= Length;
    public bool RefusesPleas => Started && Time >= SecondPause;

    private readonly List<Mourner> mourners = [];
    private readonly Dictionary<XPerson, int> seats = [];
    private bool gone;
    private XObject? urn;
    private bool laid;
    private HashSet<XObject>? graves;
    private int quiet;
    private (XPerson Sim, int Slot)? returning;

    private OldAgeFarewell(XPerson elder)
    {
        Elder = elder;
        Level = elder.Position.Height;
        family = elder[PersonData.FamilyNumber];
    }

    public static bool Dying(XPerson sim) => sim.NaturalDeathCaption != null &&
        (Collapsed(sim) || sim.NaturalDeathUnderway && sim.Farewell != null);

    private static bool Collapsed(XPerson sim) => sim.AnimationPlayback?.Clip.Name is { } clip &&
        (clip.StartsWith("a2o-die", StringComparison.Ordinal) || clip.StartsWith("a2o-dead", StringComparison.Ordinal));

    public bool Muffles(XPerson sim) => sim == Elder && Collapsed(sim);

    public Mourner? MournerFor(XPerson sim) => mourners.Find(mourner => mourner.Sim == sim);

    public bool Draws(XPerson sim) => sim == Elder ? !Reprieved || Collapsed(sim) :
        sim == Reaper && Started && !Paused && !Reprieved;

    public bool Conceals(XObject item) => item == urn && Time < Length - .4f;

    internal static void Begin(SimulationWorld world, XPerson elder)
    {
        if (elder.Farewell != null || !Collapsed(elder)) return;
        var scene = new OldAgeFarewell(elder);
        scene.ChooseGround(world);
        elder.Farewell = scene;
    }

    public static (float X, float Z) Seat(int slot) => slot switch
    {
        0 => (2.12f, .18f),
        1 => (1.99f, .76f),
        2 => (-2.15f, -.1f),
        3 => (-1.54f, -1.71f),
        4 => (-2.47f, -.84f),
        5 => (1.46f, -1.58f),
        _ => throw new ArgumentOutOfRangeException(nameof(slot))
    };

    public static Vector2 Turn(int heading, Vector2 v) => heading switch
    {
        0 => v,
        1 => new(-v.Y, v.X),
        2 => -v,
        _ => new(v.Y, -v.X)
    };

    public Vector2 ToLot(float x, float z) => Origin + Turn(Heading, new(z, x));

    private Vector2 ToScene(Vector2 lot)
    {
        var v = Turn((4 - Heading) & 3, lot - Origin);
        return new(v.Y, v.X);
    }

    private static Vector2 Tile(ObjectPosition at) => new(at.X / 16f, at.Y / 16f);

    private ObjectPosition Place(Vector2 lot) =>
        new((int)MathF.Round(lot.X * 16), (int)MathF.Round(lot.Y * 16), Level);

    private static Vector2 Middle(Vector2 lot) => new(MathF.Floor(lot.X) + .5f, MathF.Floor(lot.Y) + .5f);

    private void Lay(SimulationWorld world, XObject grave)
    {
        laid = true;
        var door = ToLot(0, DoorZ);
        var room = world.RoomAtTile(grave.Position.X >> 4, grave.Position.Y >> 4, Level);
        foreach (var spot in Enumerable.Range(0, 9).Select(i => Middle(door + new Vector2(i % 3 - 1, i / 3 - 1)))
                     .OrderBy(spot => Vector2.Distance(spot, door)))
        {
            var at = Place(spot);
            if (grave.Position == at) return;
            if (world.RoomAtTile((int)spot.X, (int)spot.Y, Level) != room || !world.CanPlaceObject(grave, at)) continue;
            world.SetObjectPosition(grave, at);
            return;
        }
    }

    private void ChooseGround(SimulationWorld world)
    {
        var start = Tile(Elder.Position);
        var room = world.RoomAtTile((int)start.X, (int)start.Y, Level);
        var checkedPlaces = new Dictionary<(int, int), bool>();
        bool Clear(Vector2 lot)
        {
            var at = Place(lot);
            var key = (at.X, at.Y);
            if (checkedPlaces.TryGetValue(key, out var clear)) return clear;
            int x = at.X >> 4, y = at.Y >> 4, edge = world.ActiveLotDimension - 2;
            clear = x > 1 && y > 1 && x < edge && y < edge && world.RoomAtTile(x, y, Level) == room &&
                !world.IsPoolTile(at) && world.CanPlaceObject(Elder, at);
            return checkedPlaces[key] = clear;
        }

        var headings = Enumerable.Range(0, 4).Where(heading =>
        {
            var normal = Turn((heading + world.ViewOrientation) & 3, Vector2.UnitX);
            return normal.X + normal.Y > 0;
        }).ToArray();
        var mark = new Vector2(StartZ, HalfGap);
        var choices = new List<(float Distance, Vector2 Origin, int Heading)>();
        for (var dx = -10; dx <= 10; dx++)
        for (var dy = -10; dy <= 10; dy++)
        {
            var step = new Vector2(dx, dy) / 2;
            if (step.LengthSquared() > 25) continue;
            foreach (var heading in headings)
            {
                var threshold = Turn(heading, new(DoorZ, 0));
                var door = start + step - Turn(heading, mark) + threshold;
                door = new(MathF.Round(door.X * 2) / 2, MathF.Round(door.Y * 2) / 2);
                var origin = door - threshold;
                choices.Add((Vector2.Distance(origin + Turn(heading, mark), start) + 1.5f * Vector2.Distance(door, Middle(door)) +
                    (((heading + world.ViewOrientation) & 3) == 1 ? 0 : 1.5f), origin, heading));
            }
        }
        choices.Sort((a, b) => a.Distance.CompareTo(b.Distance));
        var best = float.MaxValue;
        foreach (var (distance, origin, heading) in choices)
        {
            if (distance >= best) break;
            var cost = distance;
            var steps = (int)(Vector2.Distance(origin + Turn(heading, mark), start) * 2);
            for (var i = 2; i <= steps && cost < best; i++)
                if (!Clear(start + (origin + Turn(heading, mark) - start) * i / steps)) cost += 6;
            foreach (var z in new[] { StartZ, 1f, .3f, -.15f, -.6f, -1.05f, -1.4f })
            foreach (var x in new[] { -HalfGap, HalfGap, 0, -.85f, .85f })
            {
                if (cost >= best) break;
                if (!Clear(origin + Turn(heading, new(z, x)))) cost += z == StartZ && Math.Abs(x) == HalfGap ? 20 : 4;
            }
            if (cost >= best) continue;
            (best, Origin, Heading) = (cost, origin, heading);
        }
        ElderStart = ToScene(start);
        ElderStartFacing = Elder[ObjectData.Direction] - 2 * Heading;
    }

    internal bool Suspends(XPerson sim)
    {
        if (sim == Reaper)
            return !Over && !Reprieved && !Paused && (gone || Time < SecondPause && pleader != null &&
                sim.AnimationPlayback?.Clip.Name == Ritual + "stop");
        return MournerFor(sim) is { Settled: true } && !Over && !Reprieved && Free(sim);
    }

    private bool Pleads(SimulationWorld world, XPerson sim) =>
        sim != Reaper && sim.CurrentActionRecord is { Owner: { } owner } action &&
        (owner == Reaper || action.Secondary == Reaper || owner == Reaper!.CurrentActionRecord?.Owner ||
         world.SavedExecutionStacks.GetValueOrDefault(sim.Id)?.Frames.Any(frame => frame.StackObject == Reaper.Id) == true);

    private XPerson? pleader;

    internal static bool Free(XPerson sim) =>
        sim.CurrentActionRecord?.Owner == null && sim.ActionQueueCurrent == sim.ActionQueueEnd;

    internal void Tick(SimulationWorld world)
    {
        Clock += TickSeconds;
        Held = Math.Clamp(Held + (Paused ? TickSeconds : -TickSeconds) / .6f, 0, 1);
        gone = world.ObjectById(Elder.Id) != Elder;
        if (Started && world.ObjectById(Reaper!.Id) != Reaper || !Started && gone)
        {
            Finish();
            return;
        }
        if (Reprieved || !gone && Elder.NaturalDeathCaption == null)
        {
            Reprieved = true;
            Paused = false;
            Release();
            Closing += TickSeconds;
            if (Closing > 2.6f && !Collapsed(Elder)) Finish();
            return;
        }
        if (!Started)
        {
            if (Clock > WalkSeconds(Vector2.Distance(ElderStart, new(HalfGap, StartZ))) + .1f)
            {
                var at = Place(ToLot(HalfGap, StartZ));
                if (Elder.Position != at)
                {
                    Elder[ObjectData.Direction] = (short)((2 * Heading) & 7);
                    world.SetObjectPosition(Elder, at);
                }
            }
            Gather(world);
            Meet(world);
            return;
        }
        if (Over)
        {
            Release();
            return;
        }
        Gather(world);
        urn ??= world.WalkOrder.FirstOrDefault(item => Grave(item) && !graves!.Contains(item));
        if (!laid && gone && urn is { Position.X: > 0 }) Lay(world, urn);
        pleader = null;
        foreach (var item in world.WalkOrder)
            if (item is XPerson sim && Pleads(world, sim))
            {
                pleader = sim;
                if (returning?.Sim != sim) returning = (sim, seats.GetValueOrDefault(sim, -1));
                break;
            }
        SendBack(world);
        if (Paused)
        {
            quiet = pleader == null && Reaper!.CurrentActionRecord?.Owner == null ? quiet + 1 : 0;
            if (!gone && quiet < 24) return;
            Paused = false;
        }
        var previous = Time;
        Time += TickSeconds;
        var second = Alone ? SkipFrom - .05f : SecondPause;
        if (pleader != null && (previous < FirstPause && Time >= FirstPause || previous < second && Time >= second))
        {
            Paused = true;
            quiet = 0;
            return;
        }
        if (Alone && previous < SkipFrom && Time >= SkipFrom) Time += Skip;
        if (Time >= Length - LastRitual &&
            world.SavedExecutionStacks.GetValueOrDefault(Reaper!.Id)?.Frames.FirstOrDefault(frame => frame.TreeId == CeremonyTree) is
                { Locals.Length: > 1 } ceremony)
            ceremony.Locals[1] = 0;
        foreach (var mourner in mourners)
        {
            if (!mourner.Settled) continue;
            foreach (var (at, hard) in Sobs(mourner.Slot))
                if (previous < at && Time >= at)
                    world.AnimationSound?.Invoke(mourner.Sim.Id, new(0, "", "sound",
                        hard ? "vox_cry_soft" : "vox_cry_sniffle", false, false));
        }
    }

    private static (float At, bool Hard)[] Sobs(int slot)
    {
        var late = slot * .23f;
        return [(2.2f + late, false), (9.2f + late, slot % 2 == 0), (22.4f + late, true), (25.3f + late * 2, slot % 2 != 0)];
    }

    public static float WalkSeconds(float distance) => distance < .05f ? 0 : distance / WalkSpeed + WalkRamp;

    private void Meet(SimulationWorld world)
    {
        foreach (var item in world.WalkOrder)
        {
            if (item is not XPerson { Farewell: null } sim || unchecked((uint)(sim.TypeRecord?.Key ?? 0)) != ReaperGuid ||
                sim.AnimationPlayback?.Clip.Name.StartsWith(Ritual, StringComparison.Ordinal) != true ||
                world.SavedExecutionStacks.GetValueOrDefault(sim.Id) is not { } stack ||
                !stack.Frames.Any(frame => frame.StackObject == Elder.Id)) continue;
            Reaper = sim;
            graves = world.WalkOrder.Where(Grave).ToHashSet();
            sim.Farewell = this;
            ReaperStart = ToScene(Tile(sim.Position));
            ReaperStartFacing = sim[ObjectData.Direction] - 2 * Heading;
            Time = MathF.Min(0, Arrival - WalkSeconds(Vector2.Distance(ReaperStart, new(Lean - HalfGap, StartZ))));
            sim[ObjectData.Direction] = (short)((4 + 2 * Heading) & 7);
            world.SetObjectPosition(sim, Place(ToLot(-HalfGap, StartZ)));
            Alone = mourners.Count == 0;
            return;
        }
    }

    internal static bool Grave(XObject item) => item.TypeRecord?.Key is 0x5a6fa529 or 0x4b15d4b0;

    private bool CanMourn(XPerson sim) =>
        sim != Elder && sim.Farewell == null && !PersonAgeCategory.IsPet(sim) && sim[PersonData.PersonType] == 0 &&
        sim[PersonData.FamilyNumber] == family && sim[PersonData.IsGhost] == 0 &&
        sim[ObjectData.Hidden] == 0 && sim[PersonData.IsPersonAtWorkSchool] == 0 && sim[PersonData.IsSwimming] == 0 &&
        sim.NaturalDeathCaption == null &&
        !sim.NativeOutfitTransitionActive && sim.Motives[(int)Motive.SleepState] >= 0;

    private void Gather(SimulationWorld world)
    {
        if (!Started && mourners.Count < 6)
            foreach (var item in world.WalkOrder)
            {
                if (item is not XPerson sim || !CanMourn(sim) || !world.IsIdleInMainLoop(sim) || !Free(sim)) continue;
                var start = Tile(sim.Position);
                foreach (var slot in Enumerable.Range(0, 6).Where(slot => mourners.All(other => other.Slot != slot))
                             .OrderBy(slot => Vector2.Distance(start, SeatOnLot(slot)) + (Obscured(world, slot) ? 9 : 0)))
                {
                    var target = Place(SeatOnLot(slot));
                    if (sim.Position != target && (!world.CanPlaceObject(sim, target) ||
                        world.RoomAtTile(target.X >> 4, target.Y >> 4, Level) != world.RoomAtTile((int)ToLot(0, 0).X, (int)ToLot(0, 0).Y, Level) ||
                        !world.StartDirectPositionRoute(sim, target))) continue;
                    mourners.Add(new(sim, slot) { Place = target });
                    sim.Farewell = this;
                    break;
                }
                if (mourners.Count == 6) break;
            }
        for (var i = mourners.Count - 1; i >= 0; i--)
        {
            var mourner = mourners[i];
            var sim = mourner.Sim;
            if (world.ObjectById(sim.Id) != sim || !Free(sim))
            {
                Leave(mourner);
                continue;
            }
            if (mourner.Settled) mourner.Settling += TickSeconds;
            if (mourner.Settled || sim.NativeRoute != null) continue;
            if (Vector2.Distance(Tile(sim.Position), Tile(mourner.Place!.Value)) > .3f)
            {
                Leave(mourner);
                continue;
            }
            var (seatX, seatZ) = Seat(mourner.Slot);
            var toward = mourner.Slot < 2 ? ToLot(seatX - 1, seatZ) - ToLot(seatX, seatZ) : ToLot(HalfGap, StartZ) - Tile(sim.Position);
            mourner.Facing = AvatarDirection.Toward(toward.X, toward.Y);
            sim.AnimatorRootDirection = AvatarDirection.Approach(sim.AnimatorRootDirection ?? sim[ObjectData.Direction],
                mourner.Facing, .35f, out var turning);
            sim[ObjectData.Direction] = AvatarDirection.ToObjectDirection(mourner.Facing);
            mourner.Settled = !turning;
        }

        Vector2 SeatOnLot(int slot)
        {
            var (x, z) = Seat(slot);
            return ToLot(x, z);
        }
    }

    private void SendBack(SimulationWorld world)
    {
        if (returning is not { } back || back.Sim == pleader || !Free(back.Sim) || !world.IsIdling(back.Sim)) return;
        returning = null;
        if (world.ObjectById(back.Sim.Id) != back.Sim || !CanMourn(back.Sim)) return;
        foreach (var slot in Enumerable.Range(0, 6).Where(slot => mourners.All(other => other.Slot != slot))
                     .OrderBy(slot => slot == back.Slot ? -1 : slot))
        {
            var (x, z) = Seat(slot);
            var target = Place(ToLot(x, z));
            if (!world.CanPlaceObject(back.Sim, target) || !world.StartDirectPositionRoute(back.Sim, target)) continue;
            mourners.Add(new(back.Sim, slot) { Place = target });
            back.Sim.Farewell = this;
            return;
        }
    }

    private bool Obscured(SimulationWorld world, int slot) =>
        ((Heading + world.ViewOrientation) & 3) == 1 ? slot == 5 : slot is 0 or 1 or 3;

    private void Leave(Mourner mourner)
    {
        seats[mourner.Sim] = mourner.Slot;
        mourners.Remove(mourner);
        mourner.Sim.Farewell = null;
    }

    private void Release()
    {
        foreach (var mourner in mourners.ToArray()) Leave(mourner);
    }

    private void Finish()
    {
        Release();
        Elder.Farewell = null;
        if (Reaper != null) Reaper.Farewell = null;
    }
}
