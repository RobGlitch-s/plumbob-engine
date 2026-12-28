namespace SimsEngine.Simulation;

public enum ToddlerAction { Snuggle, Kiss, Tickle, Toss, Bottle, Diaper, Talk, Rhyme, Sing, Potty, Peekaboo, Words, Walk }

public sealed class ToddlerPotty(string title, string token, ToddlerSeat? seat = null)
{
    public string Title { get; } = title;
    public string Token { get; } = token;
    public ToddlerSeat? Seat { get; } = seat;
    public int Frame { get; private set; } = seat == null ? 1 : 0;
    public bool Cancelling { get; set; }
    public const int SatDown = 58, SitTicks = 164, Praised = 107;
    public int Sitting { get; private set; }

    internal void Tick(SimulationWorld world, XPerson child)
    {
        if (child.PendingYouth != null || child.Youth != YouthStage.Toddler || child.NaturalDeathCaption != null ||
            Seat != null && (!Seat.Valid(world, null) || Frame == 0 && Cancelling ||
                child.NativeRoute == null && !Seat.Arrived(null)))
        {
            if (Frame == 0) Seat?.Cancel(world, null);
            Seat?.Release();
            child.Potty = null;
            return;
        }
        if (Frame == 0 && Seat != null && (child.NativeRoute != null || !Seat.Turn())) return;
        if (Frame == SatDown && !Cancelling && Sitting < SitTicks)
        {
            Sitting++;
            return;
        }
        Frame += Cancelling && Frame < 65 ? -1 : 1;
        if (Frame is <= 0 or >= 99)
        {
            Seat?.Release();
            child.Potty = null;
        }
        else if (Frame == 65 && !Cancelling) child.Motives[(int)Motive.Bladder] = 100;
    }
}

public sealed partial class ToddlerCarry
{
    public ToddlerAction? Action { get; private set; }
    public int ActionFrame { get; private set; }
    public int ActionLength { get; private set; }
    public int Sitting { get; private set; }
    public bool Refusing { get; private set; }
    public bool CanPlay => Child.Crib == null && Walking && Action == null && !release && Ready(Actor) && Ready(Child);
    public bool FloorCare { get; private set; }
    private bool returnToFloor;
    public string? Title { get; set; }
    public string Token { get; private set; } = "";
    public bool ShowingCare => Action != null || returnToFloor && !Playing && (Lowering || release);
    public bool Finishing => Action == null || Playing && ActionFrame >= contact;
    public bool Cancelling { get; private set; }
    public void Cancel() => Cancelling = release = true;

    public ToddlerSeat? Seat { get; private set; }

    public bool StartCare(SimulationWorld world, ToddlerAction action, XObject? chair = null)
    {
        if (Action != null || !Enum.IsDefined(action) ||
            action == ToddlerAction.Potty && Child.PottyLessons >= 3 ||
            action == ToddlerAction.Rhyme && Child.KnowsRhyme ||
            action == ToddlerAction.Sing && !Child.KnowsRhyme ||
            action == ToddlerAction.Walk && Child.Crawl is not { Learned: false }) return false;
        (AvatarAnimationClip, AvatarAnimationClip)? staged = null;
        if (SceneOf(action) is { } name && (staged = FindScene(name)) == null) return false;
        var pickup = Actor.ToddlerCarry == null;
        if (pickup)
        {
            Seat = null;
            if (chair != null)
            {
                if (action != ToddlerAction.Potty) return false;
                Seat = new(chair, Child);
                if (!Seat.Valid(world, Actor)) return false;
            }
            scene = staged;
            wantsSteps = action == ToddlerAction.Walk;
            if (!Begin(world, false)) return false;
            Seat?.Reserve();
        }
        else if (staged != null)
        {
            if (!CanPlay) return false;
            scene = staged;
            release = true;
        }
        else if (!CanPlay || action is ToddlerAction.Diaper or ToddlerAction.Potty) return false;
        returnToFloor = pickup;
        Cancelling = false;
        Refusing = false;
        Action = action;
        FloorCare = action == ToddlerAction.Potty;
        ActionFrame = Sitting = 0;
        Token = $"care-{Actor.Id}-{Child.Id}-{world.Clock.Ticks}";
        return true;
    }

    private bool Unwilling()
    {
        var nice = Child[PersonData.NiceLoyalPersonality] > 300;
        var playful = Child[PersonData.PlayfulSmartPersonality] > 300;
        var threshold = Action switch
        {
            ToddlerAction.Kiss or ToddlerAction.Tickle => nice ? -70 : -40,
            ToddlerAction.Snuggle => nice ? -70 : -60,
            ToddlerAction.Toss or ToddlerAction.Talk or ToddlerAction.Peekaboo => playful ? -70 : -60,
            _ => int.MinValue
        };
        return Child[Motive.Mood] <= threshold;
    }

    private bool StepCare(SimulationWorld world)
    {
        if (ActionFrame == 0) Refusing = Unwilling();
        var (length, reward, cue, reply) = Refusing ? (64, 24, "vox_char_actor_uhuh", "vox_huggee_refuse") : Action switch
        {
            ToddlerAction.Snuggle => (76, 35, "vox_hug_tent", "vox_char_actor_uhuh"),
            ToddlerAction.Kiss => (58, 26, "vox_facekisser_pos", "vox_laugh_giggle"),
            ToddlerAction.Toss => (104, 34, "vox_char_watch_guess", "vox_laugh_giggle"),
            ToddlerAction.Potty => (99, 65, "vox_char_watch_guess", "vox_char_actor_uhuh"),
            _ => throw new InvalidOperationException()
        };
        ActionLength = length;
        if (release && ActionFrame < reward && !(Action == ToddlerAction.Toss && ActionFrame >= 28))
        {
            if (--ActionFrame > 0) return true;
        }
        else
        {
            if (Action == ToddlerAction.Potty && ActionFrame == ToddlerPotty.SatDown && !release && Sitting < ToddlerPotty.SitTicks)
            {
                Sitting++;
                if (Sitting == 93) Voice(Child, "vox_baby_giggle");
                if (Sitting >= ToddlerPotty.Praised && (Sitting - ToddlerPotty.Praised) * .84f % MathF.Tau is >= MathF.PI and < MathF.PI + .84f) Voice(Actor, "giddy_handclaps");
                return true;
            }
            ActionFrame++;
            if (ActionFrame == 6) Voice(Action == ToddlerAction.Sing ? Child : Actor, cue);
            if (ActionFrame == reward && !release)
            {
                Voice(Action == ToddlerAction.Sing ? Actor : Child, reply);
                if (Refusing) Decline(world);
                else FinishCare(world);
            }
            if (ActionFrame == 54 && Action == ToddlerAction.Toss && !Refusing && !release) Voice(Actor, "vox_laugh_giggle");
            if (ActionFrame < length) return true;
        }
        if (Action == ToddlerAction.Toss && !Refusing && !Cancelling && Child.Crawl is { } floor) floor.Delighted = true;
        if (FloorCare) Lowering = true;
        else if (returnToFloor) release = true;
        Action = null;
        Refusing = false;
        ActionFrame = 0;
        return false;

        void Voice(XPerson sim, string sound) =>
            world.AnimationSound?.Invoke(sim.Id, new(0, "", "sound", sound, false, false));
    }

    private void Decline(SimulationWorld world)
    {
        var (adultDaily, adultLifetime, childDaily, childLifetime) = Action switch
        {
            ToddlerAction.Kiss => (-4, 0, -5, 0),
            ToddlerAction.Tickle => (-5, -1, -8, -2),
            ToddlerAction.Talk => (-4, 0, -4, 0),
            _ => (-10, -3, -10, -2)
        };
        Bond(world, Actor, Child, adultDaily, adultLifetime);
        Bond(world, Child, Actor, childDaily, childLifetime);
    }

    private void FinishCare(SimulationWorld world)
    {
        switch (Action)
        {
            case ToddlerAction.Bottle:
                Add(Child, Motive.Hunger, 95);
                Add(Child, Motive.Bladder, -12);
                break;
            case ToddlerAction.Diaper:
                Add(Child, Motive.Hygiene, 60);
                Add(Child, Motive.Bladder, 100);
                break;
            case ToddlerAction.Potty:
                Child.PottyLessons = Math.Min(3, Child.PottyLessons + 1);
                Child.Motives[(int)Motive.Bladder] = 100;
                break;
            case ToddlerAction.Snuggle:
            case ToddlerAction.Kiss:
                Add(Child, Motive.Comfort, Action == ToddlerAction.Snuggle ? 32 : 12);
                break;
            case ToddlerAction.Walk:
                if (Child.Crawl is { } crawl) crawl.Learned = true;
                goto case ToddlerAction.Words;
            case ToddlerAction.Words:
                Child.ToddlerLessons.Add(Action.Value);
                goto default;
            case ToddlerAction.Rhyme:
                Child.KnowsRhyme = true;
                goto case ToddlerAction.Sing;
            case ToddlerAction.Sing:
                Child[PersonData.CharismaObedienceSkill] = (short)Math.Min(1000, Child[PersonData.CharismaObedienceSkill] + 8);
                goto default;
            default:
                Add(Child, Motive.Fun, Action is ToddlerAction.Talk or ToddlerAction.Words ? 8 : 25);
                Add(Actor, Motive.Fun, 8);
                break;
        }
        Add(Child, Motive.Social, 14);
        Add(Actor, Motive.Social, 7);
        var (adult, toddler, lifetime) = Action switch
        {
            ToddlerAction.Kiss => (5, 6, 1),
            ToddlerAction.Snuggle => (6, 10, 2),
            ToddlerAction.Toss or ToddlerAction.Walk => (6, 13, 2),
            ToddlerAction.Tickle => (5, 5, 0),
            ToddlerAction.Diaper or ToddlerAction.Bottle or ToddlerAction.Potty => (6, 13, 0),
            _ => (6, 6, 2)
        };
        Bond(world, Actor, Child, adult, lifetime);
        Bond(world, Child, Actor, toddler, Action == ToddlerAction.Talk ? 3 : lifetime);
    }

    internal static void Bond(SimulationWorld world, XPerson sim, XPerson other, int daily, int lifetime)
    {
        if (!world.Neighbors.TryGetValue(sim[PersonData.NeighborId], out var source) ||
            !world.Neighbors.TryGetValue(other[PersonData.NeighborId], out var target)) return;
        var table = source.Relationships;
        if (table.Count(target.Id) < 3) table.Resize(target.Id, 3);
        Apply(0, daily);
        Apply(2, lifetime);
        world.MarkRelationshipsChanged(source, target);

        void Apply(int index, int delta)
        {
            var value = Math.Clamp(table.Get(target.Id, index) + delta, -100, 100);
            table.Set(target.Id, index, value);
            if (sim.Relationships.Count(other.Id) > index) sim.Relationships.Set(other.Id, index, value);
        }
    }

    internal static void Add(XPerson sim, Motive motive, int amount) =>
        sim.Motives[(int)motive] = Math.Clamp(sim.Motives[(int)motive] + amount, -100, 100);
}
