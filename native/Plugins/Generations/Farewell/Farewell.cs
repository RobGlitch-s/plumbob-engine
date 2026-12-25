using System.Numerics;
using SimsNative.Plugins;

namespace Local.Generations;

internal sealed class Farewell : IPluginSceneScript
{
    internal sealed class Mourner(IPluginSceneMember member, bool child, int slot, PluginPlace place)
    {
        public IPluginSceneMember Member { get; } = member;
        public short Id => Member.ObjectId;
        public bool Child { get; } = child;
        public int Slot { get; } = slot;
        public PluginPlace Place { get; } = place;
        public bool Settled { get; set; }
        public float Settling { get; set; }
    }

    internal const uint ReaperGuid = 0xa23f4aea;
    private static readonly uint[] GraveGuids = [0x5a6fa529, 0x4b15d4b0];
    internal const float TickSeconds = .042f;
    internal const float Length = 29.3f;
    private const float SkipFrom = 18.6f, Skip = 1.4f;
    private const float Arrival = 2.36f, FirstPause = 7.82f, SecondPause = 19.46f, LastRitual = 5.4f;
    private const string Ritual = "a2o-reaper-ritual-";

    private readonly IPluginSimulation lot;
    private readonly IPluginScene scene;
    private readonly IPluginSceneMember elder;
    private readonly PluginSimState elderBefore;
    private readonly FarewellPlan plan;
    private readonly FarewellStage stage;
    private readonly List<Mourner> mourners = [];
    private readonly Dictionary<short, int> seats = [];
    private IPluginSceneMember? reaper;
    private IPluginSceneMember? urn;
    private HashSet<short> graves = [];
    private bool gone, laid;
    private int quiet;
    private short? pleader;
    private (short Sim, int Slot)? returning;

    internal bool Open => scene.Open;
    internal float Time { get; private set; } = float.NegativeInfinity;
    internal float Clock { get; private set; }
    internal float Closing { get; private set; }
    internal bool Paused { get; private set; }
    internal float Held { get; private set; }
    internal bool Reprieved { get; private set; }
    internal bool Alone { get; private set; }
    internal bool Started => reaper != null;
    internal bool Over => Started && Time >= Length;
    internal bool ReaperOnStage => Started && !Paused && !Reprieved;
    internal short ElderId => elder.ObjectId;
    internal short ReaperId => reaper?.ObjectId ?? 0;

    private Farewell(IPluginContext context, PluginSimState sim, PluginPlace at)
    {
        lot = context.Simulation;
        elderBefore = sim;
        plan = new(lot, sim.ObjectId, at);
        stage = new(context, sim, plan.ToScene(FarewellPlan.Tile(at)), sim.Facing - 2 * plan.Heading);
        scene = context.OpenScene(this, new(plan.Origin.X, plan.Origin.Y, plan.Level), plan.Heading);
        elder = scene.Add(sim.ObjectId)!;
        elder.Hidden = true;
        elder.Mute("a2o-die", "a2o-dead");
    }

    internal static Farewell? Begin(IPluginContext context, short simId) =>
        context.Simulation.GetSimState(simId) is { InScene: false } sim && context.Simulation.GetPlace(simId) is { } at
            ? new(context, sim, at) : null;

    private static bool Collapsed(PluginSimState sim) => sim.Animation is { } clip &&
        (clip.StartsWith("a2o-die", StringComparison.Ordinal) || clip.StartsWith("a2o-dead", StringComparison.Ordinal));

    public void Update()
    {
        Clock += TickSeconds;
        Held = Math.Clamp(Held + (Paused ? TickSeconds : -TickSeconds) / .6f, 0, 1);
        var elderNow = lot.GetSimState(elder.ObjectId) is { } state && state.Guid == elderBefore.Guid ? state : null;
        gone = elderNow == null;
        if (Started && lot.GetSimState(ReaperId)?.Guid != ReaperGuid || !Started && gone)
        {
            scene.Close();
            return;
        }
        Advance(elderNow);
        if (scene.Open) Direct(elderNow);
    }

    private void Advance(PluginSimState? elderNow)
    {
        if (Reprieved || elderNow is { Dying: false })
        {
            Reprieved = true;
            Paused = false;
            Release();
            Closing += TickSeconds;
            if (Closing > 2.6f && (elderNow == null || !Collapsed(elderNow))) scene.Close();
            return;
        }
        if (!Started)
        {
            MoveElder(elderNow!);
            Gather();
            Meet();
            return;
        }
        if (Over)
        {
            Release();
            return;
        }
        Gather();
        LayUrn();
        FindPleader();
        SendBack();
        if (Paused)
        {
            quiet = pleader == null && lot.GetSimState(ReaperId)!.ActionTargetId == null ? quiet + 1 : 0;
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
        if (Time >= Length - LastRitual) lot.DismissReaper(ReaperId);
        foreach (var mourner in mourners)
        {
            if (!mourner.Settled) continue;
            foreach (var (at, hard) in Sobs(mourner.Slot))
                if (previous < at && Time >= at) lot.PlaySimSound(mourner.Id, hard ? "vox_cry_soft" : "vox_cry_sniffle");
        }
    }

    private void Direct(PluginSimState? elderNow)
    {
        elder.Hidden = !Reprieved || elderNow != null && Collapsed(elderNow);
        foreach (var mourner in mourners)
        {
            var staged = mourner.Settled && !Over && !Reprieved;
            mourner.Member.Hold = staged ? PluginHold.WhileFree : PluginHold.None;
            mourner.Member.Pose = staged && Started ? pose => stage.Mourn(this, mourner, pose) : null;
        }
        if (urn != null) urn.Hidden = Time < Length - .4f;
        if (reaper == null) return;
        reaper.Hidden = ReaperOnStage;
        reaper.Reserved = Time >= SecondPause;
        reaper.Hold = !Over && !Reprieved && !Paused && (gone || Time < SecondPause && pleader != null &&
            lot.GetSimState(ReaperId)?.Animation == Ritual + "stop") ? PluginHold.Always : PluginHold.None;
    }

    public void Draw(IPluginSceneView view)
    {
        if (!Over) stage.Draw(this, view);
    }

    private void MoveElder(PluginSimState sim)
    {
        if (Clock <= FarewellStage.WalkSeconds(Vector2.Distance(stage.ElderStart, new(FarewellPlan.HalfGap, FarewellPlan.StartZ))) + .1f) return;
        var at = plan.Place(plan.ToLot(FarewellPlan.HalfGap, FarewellPlan.StartZ));
        if (lot.GetPlace(sim.ObjectId) != at) lot.PutAt(sim.ObjectId, at, 2 * plan.Heading);
    }

    private void Meet()
    {
        foreach (var id in lot.FindObjects(ReaperGuid))
        {
            if (lot.GetSimState(id) is not { InScene: false } sim ||
                sim.Animation?.StartsWith(Ritual, StringComparison.Ordinal) != true || !lot.IsInvolvedWith(id, ElderId) ||
                lot.GetPlace(id) is not { } at || scene.Add(id) is not { } member) continue;
            reaper = member;
            graves = [.. Graves()];
            var start = plan.ToScene(FarewellPlan.Tile(at));
            stage.Meet(start, sim.Facing - 2 * plan.Heading);
            Time = MathF.Min(0, Arrival - FarewellStage.WalkSeconds(Vector2.Distance(start, FarewellStage.ReaperMark)));
            lot.PutAt(id, plan.Place(plan.ToLot(-FarewellPlan.HalfGap, FarewellPlan.StartZ)), 4 + 2 * plan.Heading);
            Alone = mourners.Count == 0;
            return;
        }
    }

    private IEnumerable<short> Graves() => GraveGuids.SelectMany(lot.FindObjects);

    private void LayUrn()
    {
        if (urn == null && Graves().Where(id => !graves.Contains(id)).Cast<short?>().FirstOrDefault() is { } laidOut) urn = scene.Add(laidOut);
        if (laid || !gone || urn == null || lot.GetPlace(urn.ObjectId) is not { X: > 0 } lying) return;
        laid = true;
        var door = plan.ToLot(0, FarewellPlan.DoorZ);
        var room = lot.GetRoom(lying with { Level = plan.Level });
        foreach (var spot in Enumerable.Range(0, 9).Select(i => FarewellPlan.Middle(door + new Vector2(i % 3 - 1, i / 3 - 1)))
                     .OrderBy(spot => Vector2.Distance(spot, door)))
        {
            var at = plan.Place(spot);
            if (lying == at) return;
            if (lot.GetRoom(at) != room || !lot.CanPlace(urn.ObjectId, at)) continue;
            lot.PutAt(urn.ObjectId, at);
            return;
        }
    }

    private void FindPleader()
    {
        pleader = null;
        var reaperTarget = lot.GetSimState(ReaperId)!.ActionTargetId;
        foreach (var id in lot.SimIds)
        {
            if (id == ReaperId || lot.GetSimState(id) is not { ActionTargetId: { } target } ||
                target != reaperTarget && !lot.IsInvolvedWith(id, ReaperId)) continue;
            pleader = id;
            if (returning?.Sim != id) returning = (id, seats.GetValueOrDefault(id, -1));
            return;
        }
    }

    private static (float At, bool Hard)[] Sobs(int slot)
    {
        var late = slot * .23f;
        return [(2.2f + late, false), (9.2f + late, slot % 2 == 0), (22.4f + late, true), (25.3f + late * 2, slot % 2 != 0)];
    }

    private bool CanMourn(PluginSimState sim) => sim is
        { InScene: false, Pet: false, Resident: true, Ghost: false, Hidden: false, Away: false, Swimming: false, Dying: false, ChangingClothes: false, Asleep: false } &&
        sim.ObjectId != ElderId && sim.FamilyId == elderBefore.FamilyId;

    private IEnumerable<int> FreeSeats => Enumerable.Range(0, FarewellPlan.Seats).Where(slot => mourners.All(other => other.Slot != slot));

    private void Gather()
    {
        if (!Started) Invite();
        for (var i = mourners.Count - 1; i >= 0; i--)
        {
            var mourner = mourners[i];
            if (lot.GetSimState(mourner.Id) is not { Free: true } sim || lot.GetPlace(mourner.Id) is not { } at)
            {
                Leave(mourner);
                continue;
            }
            if (mourner.Settled) mourner.Settling += TickSeconds;
            if (mourner.Settled || sim.Walking) continue;
            var here = FarewellPlan.Tile(at);
            if (Vector2.Distance(here, FarewellPlan.Tile(mourner.Place)) > .3f)
            {
                Leave(mourner);
                continue;
            }
            var (seatX, seatZ) = FarewellPlan.Seat(mourner.Slot);
            var toward = mourner.Slot < 2 ? plan.ToLot(seatX - 1, seatZ) - plan.ToLot(seatX, seatZ)
                : plan.ToLot(FarewellPlan.HalfGap, FarewellPlan.StartZ) - here;
            mourner.Settled = lot.TurnToward(mourner.Id, FarewellStage.Toward(toward.X, toward.Y));
        }
    }

    private void Invite()
    {
        if (mourners.Count >= FarewellPlan.Seats) return;
        var middle = plan.ToLot(0, 0);
        var room = lot.GetRoom(new(middle.X, middle.Y, plan.Level));
        foreach (var id in lot.SimIds)
        {
            if (lot.GetSimState(id) is not { Idle: true, Free: true } sim || !CanMourn(sim) || lot.GetPlace(id) is not { } here) continue;
            var start = FarewellPlan.Tile(here);
            foreach (var slot in FreeSeats.OrderBy(slot =>
                     {
                         var (x, z) = FarewellPlan.Seat(slot);
                         return Vector2.Distance(start, plan.ToLot(x, z)) + (plan.Obscured(lot.ViewRotation, slot) ? 9 : 0);
                     }).ToArray())
            {
                var target = plan.SeatPlace(slot);
                if (here != target && (!lot.CanPlace(id, target) || lot.GetRoom(target) != room || !lot.TryWalkTo(id, target))) continue;
                mourners.Add(new(scene.Add(id)!, sim.Child, slot, target));
                break;
            }
            if (mourners.Count == FarewellPlan.Seats) break;
        }
    }

    private void SendBack()
    {
        if (returning is not { } back || back.Sim == pleader) return;
        if (lot.GetSimState(back.Sim) is not { } sim)
        {
            returning = null;
            return;
        }
        if (sim is not { Free: true, StandingAbout: true }) return;
        returning = null;
        if (!CanMourn(sim)) return;
        foreach (var slot in FreeSeats.OrderBy(slot => slot == back.Slot ? -1 : slot).ToArray())
        {
            var target = plan.SeatPlace(slot);
            if (!lot.CanPlace(back.Sim, target) || !lot.TryWalkTo(back.Sim, target)) continue;
            mourners.Add(new(scene.Add(back.Sim)!, sim.Child, slot, target));
            return;
        }
    }

    private void Leave(Mourner mourner)
    {
        seats[mourner.Id] = mourner.Slot;
        mourners.Remove(mourner);
        mourner.Member.Leave();
    }

    private void Release()
    {
        foreach (var mourner in mourners.ToArray()) Leave(mourner);
    }
}
