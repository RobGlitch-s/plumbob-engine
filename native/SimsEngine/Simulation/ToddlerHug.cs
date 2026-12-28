namespace SimsEngine.Simulation;

public sealed class ToddlerHug
{
    public XPerson Actor { get; }
    public XPerson Partner { get; }
    public ToddlerFacing Facing { get; }
    public string Title { get; }
    public string Token { get; }
    public int Frame { get; private set; }
    public int PreviousFrame { get; private set; }
    public bool Declined { get; private set; }
    public bool Cancelling { get; private set; }
    private readonly ObjectPosition destination, anchor;
    private int waiting;
    private const int Answer = 33;
    private const int Contact = 76;

    private ToddlerHug(XPerson actor, XPerson partner, ObjectPosition target, string title, int tick)
    {
        Actor = actor;
        Partner = partner;
        Facing = new(actor, partner);
        Title = title;
        Token = $"huggle-{actor.Id}-{partner.Id}-{tick}";
        destination = target;
        anchor = partner.Position;
    }

    private static bool Eligible(XPerson sim) => sim.Youth == YouthStage.Toddler && sim.PendingYouth == null &&
        sim.ToddlerCarry == null && sim.Potty == null && sim.Crib == null && sim.Story == null && sim.Play == null &&
        sim.NaturalDeathCaption == null && !sim.NativeOutfitTransitionActive && sim.CarryAnimationPlayback == null &&
        sim[PersonData.IsGhost] == 0 && sim[PersonData.IsSwimming] == 0 && sim[PersonData.WalkingUpStairs] == 0 &&
        sim[PersonData.IsPersonAtWorkSchool] == 0 && sim[PersonData.Sitting] == 0 && sim.Motives[(int)Motive.SleepState] >= 0;

    private static bool Idle(XPerson sim) => Eligible(sim) && sim.Huggle == null && sim.NativeRoute == null &&
        sim.CurrentActionRecord?.Owner == null && sim.ActionQueueCurrent == sim.ActionQueueEnd;

    private static int Score(SimulationWorld world, XPerson from, XPerson to, int index)
    {
        var id = to[PersonData.NeighborId];
        return world.Neighbors.TryGetValue(from[PersonData.NeighborId], out var owner) && owner.Relationships.Count(id) > index
            ? owner.Relationships.Get(id, index) : 0;
    }

    public static bool Available(SimulationWorld world, XPerson actor, XPerson partner) =>
        actor != partner && Idle(actor) && Idle(partner) && actor.Position.Height == partner.Position.Height &&
        (Score(world, actor, partner, 0) >= -20 || Score(world, actor, partner, 2) >= 0);

    public static bool Begin(SimulationWorld world, XPerson actor, XPerson partner, string title)
    {
        if (!Available(world, actor, partner)) return false;
        foreach (var target in ToddlerCarry.Neighbors(world, partner, actor).OrderBy(p => RouteExecutor.WalkCost(world, actor, p)))
        {
            if (actor.Position != target && !world.StartDirectPositionRoute(actor, target)) continue;
            actor.Huggle = partner.Huggle = new(actor, partner, target, title, world.Clock.Ticks);
            return true;
        }
        return false;
    }

    public void Cancel() => Cancelling = true;

    internal void Tick(SimulationWorld world)
    {
        if (world.ObjectById(Actor.Id) != Actor || world.ObjectById(Partner.Id) != Partner ||
            !Eligible(Actor) || !Eligible(Partner) || Partner.Position != anchor || Actor.Huggle != this || Partner.Huggle != this)
        {
            End(world);
            return;
        }
        if (Frame == 0)
        {
            if (Cancelling || ++waiting > 1600) { End(world); return; }
            if (Actor.NativeRoute != null) return;
            if (Actor.Position != destination) { End(world); return; }
            if (!Facing.Face(anchor, false)) return;
        }
        PreviousFrame = Frame;
        if (Cancelling && Frame < (Declined ? 40 : Contact))
        {
            if (--Frame == 0) End(world);
            return;
        }
        Frame++;
        if (Frame == 24) Voice(Actor, "vox_hug_tent");
        if (Frame == Answer)
            Declined = Partner[Motive.Mood] <= (Score(world, Partner, Actor, 2) > 5 ? 20 : 70);
        if (Frame == 40)
        {
            Voice(Partner, Declined ? "vox_huggee_refuse" : "vox_char_actor_uhuh");
            if (Declined)
            {
                ToddlerCarry.Bond(world, Actor, Partner, -3, 0);
                ToddlerCarry.Bond(world, Partner, Actor, -2, 0);
            }
        }
        if (!Declined && Frame == Contact)
        {
            foreach (var sim in new[] { Actor, Partner })
            {
                ToddlerCarry.Add(sim, Motive.Fun, 14);
                ToddlerCarry.Add(sim, Motive.Social, 10);
                ToddlerCarry.Bond(world, sim, sim == Actor ? Partner : Actor, 6, 2);
            }
        }
        if (!Declined && Frame == 84) Voice(Partner, "vox_laugh_giggle");
        if (Frame >= (Declined ? 88 : 164)) End(world);

        void Voice(XPerson sim, string cue) => world.AnimationSound?.Invoke(sim.Id, new(0, "", "sound", cue, false, false));
    }

    private void End(SimulationWorld world)
    {
        if (Frame == 0 && world.ObjectById(Actor.Id) == Actor) world.CancelDirectPositionRoute(Actor, destination);
        if (Actor.Huggle == this) Actor.Huggle = null;
        if (Partner.Huggle == this) Partner.Huggle = null;
    }
}
