using SimsEngine.Character;

namespace SimsEngine.Simulation;

public sealed class ToddlerStory(XPerson reader, XPerson listener, int sequence, string title)
{
    public XPerson Reader { get; } = reader;
    public XPerson Listener { get; } = listener;
    public string Title { get; } = title;
    public string Token { get; } = $"story-{listener.Id}-{sequence}";
    public int Frame { get; private set; }
    public int Watched { get; private set; }
    public bool Turning => turnTicks > 0;
    public float TurnDelta { get; private set; }
    private float turnFrom;
    private int turnTicks, turnLength;
    public float TurnPhase(float alpha) => Math.Min(1, (turnTicks + alpha) / turnLength);
    public int Settle { get; private set; }
    public bool Cancelling { get; private set; }
    public bool Leaving { get; private set; }
    private ObjectPosition? place;
    private ObjectPosition readerPosition;
    private const int FullPass = 216;
    private int wait;
    private bool ready;
    private AvatarAnimationClip? page;

    public static bool CanRead(XPerson adult, XPerson child) =>
        adult != child && child.Youth == YouthStage.Toddler && child.Position.Height == adult.Position.Height &&
        !PersonAgeCategory.IsPet(adult) && (!PersonAgeCategory.IsChild(adult) || adult.Youth == YouthStage.Teen) &&
        adult.Story == null && child.Story == null && Eligible(child) && Eligible(adult) && child[PersonData.Sitting] == 0;

    private static bool Eligible(XPerson sim) => sim[PersonData.IsGhost] == 0 && sim[PersonData.IsSwimming] == 0 &&
        sim[PersonData.IsPersonAtWorkSchool] == 0 && sim.PendingYouth == null && sim.NaturalDeathCaption == null &&
        sim.Motives[(int)Motive.SleepState] >= 0 && sim.Huggle == null && sim.Play == null && sim.ToddlerCarry == null && sim.Crib == null && sim.Potty == null && !sim.NativeOutfitTransitionActive;

    public bool Suspends(XPerson sim) => sim == Listener && ready;

    private static bool IsReading(string clip) =>
        clip.StartsWith("a2o-bookshelf-read-", StringComparison.Ordinal) || clip.StartsWith("c2o-bookshelf-read-", StringComparison.Ordinal);

    internal bool KeepsReading(SimulationWorld world, XPerson person, AvatarAnimationClip next)
    {
        if (person != Reader || !IsReading(next.Name) || !next.Name.EndsWith("-stop", StringComparison.Ordinal) ||
            page == null || !page.Name.Contains("-loop", StringComparison.Ordinal)) return false;
        if (person.AnimationPlayback is { Released: false } turning && turning.Clip == page) return true;
        if (Cancelling || Leaving || Frame >= FullPass) return false;
        person.PendingAnimationEvents.Clear();
        world.BeginPrimaryAnimation(person, new AvatarAnimationPlayback(page, false, false, person.AnimatorMilliseconds));
        person.AnimatorControlState = 0;
        return true;
    }

    public void Cancel(SimulationWorld world)
    {
        if (Cancelling) return;
        Cancelling = true;
        if (world.ObjectById(Reader.Id) == Reader) world.CancelInteractionAction(Reader, sequence);
    }

    private bool ReaderQueued()
    {
        for (int i = Reader.ActionQueueCurrent; i < Reader.ActionQueueEnd; i++)
            if (Reader.ActionQueue[i & 7].Sequence == sequence) return true;
        return false;
    }

    private bool Approach(SimulationWorld world)
    {
        readerPosition = Reader.Position;
        var facing = Reader[ObjectData.Direction] & 6;
        var (dx, dy) = facing switch { 0 => (0,-1), 2 => (1,0), 4 => (0,1), _ => (-1,0) };
        var h = readerPosition.Height;
        int room = world.RoomAtTile(readerPosition.X >> 4, readerPosition.Y >> 4, h);
        foreach (var (forward, side) in new (int, int)[] { (18, 12), (18, -12), (22, 8), (22, -8), (26, 0) })
        {
            var target = new ObjectPosition(readerPosition.X + dx * forward - dy * side,
                readerPosition.Y + dy * forward + dx * side, h);
            int x = target.X >> 4, y = target.Y >> 4;
            if (x < 1 || y < 1 || x >= world.ActiveLotDimension - 1 || y >= world.ActiveLotDimension - 1 ||
                world.RoomAtTile(x, y, h) != room || world.IsPoolTile(target) || !world.CanPlaceObject(Listener, target)) continue;
            if (Listener.Position != target && !world.StartDirectPositionRoute(Listener, target)) continue;
            place = target;
            return true;
        }
        return false;
    }

    internal void Tick(SimulationWorld world)
    {
        var current = Reader.CurrentActionRecord?.Sequence == sequence;
        if (world.ObjectById(Reader.Id) != Reader || world.ObjectById(Listener.Id) != Listener ||
            Listener.Youth != YouthStage.Toddler || !Eligible(Listener) || !Eligible(Reader))
        {
            Cancel(world);
            Finish(world);
            return;
        }
        if (current && Reader.ActiveActionCancelRequested) Cancelling = true;
        if (Reader.AnimationPlayback?.Clip is { } clip)
            page = IsReading(clip.Name) && !clip.Name.EndsWith("-stop", StringComparison.Ordinal) ? clip : null;
        var reading = current && page != null;
        if (!ready && Listener.NativeRoute == null && Listener.CurrentActionRecord?.Owner == null &&
            Listener.ActionQueueCurrent == Listener.ActionQueueEnd) ready = true;
        if (Cancelling || !current && !ReaderQueued() || place != null && (!reading || Reader.Position != readerPosition))
            Leaving = true;
        if (Leaving)
        {
            turnTicks = 0;
            if (Settle > 0) Settle--;
            else Finish(world);
            return;
        }
        if (Frame == 0 && ++wait > 2400) { Cancel(world); return; }
        if (!ready || !reading) return;
        if (Frame == 0) Watched++;
        if (place == null && !Approach(world)) { Cancel(world); return; }
        if (Listener.NativeRoute != null) return;
        if (Listener.Position != place) { Cancel(world); return; }
        var facing = AvatarDirection.Toward(Reader.Position.X - Listener.Position.X, Reader.Position.Y - Listener.Position.Y);
        if (Frame == 0 && !Turning && Settle == 0)
        {
            turnFrom = Listener.AnimatorRootDirection ?? Listener[ObjectData.Direction];
            TurnDelta = AvatarDirection.ShortestDelta(turnFrom, facing);
            turnLength = Math.Max(12, (int)(Math.Abs(TurnDelta) * 13));
        }
        if (Settle == 0 && Math.Abs(TurnDelta) > .1f && turnTicks < turnLength)
        {
            turnTicks++;
            var phase = TurnPhase(0);
            Listener.AnimatorRootDirection = AvatarDirection.Wrap(turnFrom + TurnDelta * phase * phase * (3 - 2 * phase));
            if (turnTicks < turnLength) return;
        }
        turnTicks = 0;
        Listener.AnimatorRootDirection = facing;
        Listener[ObjectData.Direction] = AvatarDirection.ToObjectDirection(facing);
        Settle = Math.Min(24, Settle + 1);
        Frame++;
        switch (Frame % FullPass)
        {
            case 19: Voice(Reader, "vox_char_watch_guess"); break;
            case 78: Voice(Listener, "vox_char_actor_uhuh"); break;
            case 114: Voice(Reader, "vox_joker"); break;
            case 166: Voice(Listener, "vox_laugh_giggle"); break;
        }
        if (Frame == 90)
        {
            ToddlerCarry.Bond(world, Reader, Listener, 13, 0);
            ToddlerCarry.Bond(world, Listener, Reader, 6, 0);
        }
        if (Frame % 60 == 0)
        {
            ToddlerCarry.Add(Listener, Motive.Fun, 4);
            ToddlerCarry.Add(Listener, Motive.Social, 3);
            ToddlerCarry.Add(Reader, Motive.Social, 2);
        }

        void Voice(XPerson sim, string sound) =>
            world.AnimationSound?.Invoke(sim.Id, new(0, "", "sound", sound, false, false));
    }

    private void Finish(SimulationWorld world)
    {
        if (place is { } destination && Frame == 0 && Listener.AnimatorRootDirection is var heading)
        {
            world.CancelDirectPositionRoute(Listener, destination);
            Listener.AnimatorRootDirection = heading;
        }
        Listener.Story = Reader.Story = null;
    }
}
