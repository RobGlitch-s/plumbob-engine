using SimsEngine.Character;

namespace SimsEngine.Simulation;

public enum CribKind { Crib, HighChair, Bath }

public enum TendingStage { Waiting, ToFridge, Open, Take, Close, ToSide, Serve, Fill, Ready }

public sealed partial class ToddlerCrib
{
    private const int HighChairKey = unchecked((int)0xec5a4002), BathKey = unchecked((int)0xec5a4003);
    private const string Spoon = "suit-spoon", Sponge = "suit-tubc-sponge-right";
    private const string ChairClip = "c2o-sit-loop";
    private const int Breath = 8, DoorStates = 5, Patience = 2400, ClosingTicks = 92;
    private const short Closed = 0, TrayHalf = 1, TrayWide = 2, TrayOut = 3, Meal = 4, Mess = 5, MealHalf = 6, MealWide = 7, MealOut = 8;
    private const short Shallow = 1, HalfFull = 2, Full = 3, Washing = 4;

    public const int PutBowl = 24, ServeLength = 62;
    public const int TapOn = 52, TapOff = 172;
    public const int TrayTicks = 20, FirstBite = 34, WipeStart = FirstBite + 240,
        WipeEnd = WipeStart + 84, FeedLength = WipeEnd + TrayTicks + 8;
    public const int WashStart = 58, WashEnd = 300, ScrubTicks = 60;
    public static readonly int[] Splashes = [22, 36, 84, 148, 270, 279, 288];
    private static readonly (int At, int Length, int Mouth)[] Spoonfuls = [(0, 58, 32), (58, 46, 25), (104, 84, 62), (188, 52, 29)];

    public static (int Bite, float Through) SpoonfulAt(float time)
    {
        time = Math.Clamp(time - FirstBite, 0, WipeStart - FirstBite - .01f);
        var bite = Array.FindLastIndex(Spoonfuls, spoonful => time >= spoonful.At);
        return (bite, (time - Spoonfuls[bite].At) / Spoonfuls[bite].Length);
    }

    public CribKind Kind { get; }
    private readonly short direction;
    private int SetBack => Kind switch { CribKind.HighChair => 1, CribKind.Bath => 2, _ => 0 };
    private int Gap(XPerson? adult) => Kind switch
    {
        CribKind.HighChair => 9,
        CribKind.Bath => 10,
        _ => adult?.Youth == YouthStage.Teen ? 14 : 16
    };

    public TendingStage Stage { get; private set; }
    public int StageFrame { get; private set; }
    public bool Preparing => Kind != CribKind.Crib && Stage != TendingStage.Ready;
    public bool Fetching => Preparing && Stage != TendingStage.Waiting;
    public bool HoldingMeal { get; private set; }
    public bool Tending { get; private set; }
    public bool Easing => Tending && Transfer < Release;
    public bool Tended { get; private set; }
    public int TendFrame { get; private set; }
    public int LetGoFrame { get; private set; }
    public int LetGoTicks { get; private set; }
    public bool Soapy { get; private set; }
    private XObject? fridge;
    private Func<bool>? pay;
    private AvatarAnimationClip? clip;
    private int tendLength;
    private bool settled;
    private float? walkHeading;

    public static CribKind? KindOf(XObject item) => item.TypeRecord?.Key switch
    {
        HighChairKey => CribKind.HighChair,
        BathKey => CribKind.Bath,
        _ => null
    };

    public static bool Tend(SimulationWorld world, XObject item, XPerson child, XPerson adult, string title, XObject? fridge, Func<bool>? pay)
    {
        if (KindOf(item) is not { } kind || kind == CribKind.HighChair && (fridge == null || pay == null || FridgeSpot(world, adult, fridge) == null) ||
            !Use(world, item, child, adult, title, CribAction.PutIn) || child.Crib is not { } place) return false;
        (place.fridge, place.pay) = (fridge, pay);
        return true;
    }

    private static string Suffix(XPerson adult) => adult.Youth == YouthStage.Teen ? "c2o-" : "a2o-";

    private AvatarAnimationClip? Scene(XPerson adult, string name) =>
        Child.ToddlerClips?.Invoke((adult.Youth == YouthStage.Teen ? "c2o-idle1" : "a2o-standing-loop") + AvatarAnimationClip.SceneMark + name);

    private static ObjectPosition? FridgeSpot(SimulationWorld world, XPerson adult, XObject fridge)
    {
        if (fridge.Position.Height != adult.Position.Height) return null;
        var (dx, dy) = (fridge[ObjectData.Direction] & 6) switch { 0 => (0, -1), 2 => (1, 0), 4 => (0, 1), _ => (-1, 0) };
        var spot = new ObjectPosition(fridge.Position.X + dx * 16, fridge.Position.Y + dy * 16, fridge.Position.Height);
        return spot == adult.Position || world.CanPlaceObject(adult, spot) ? spot : null;
    }

    private void Enter(TendingStage next)
    {
        Stage = next;
        StageFrame = 0;
        settled = false;
    }

    private void Show(SimulationWorld world, XObject item, short graphic)
    {
        if (item[ObjectData.Graphic] == graphic) return;
        item[ObjectData.Graphic] = graphic;
        world.DisplayRefreshRequested = true;
    }

    private static void Sound(SimulationWorld world, XPerson sim, string cue) =>
        world.AnimationSound?.Invoke(sim.Id, new(0, "", "sound", cue, false, false));

    internal void Prepare(SimulationWorld world, ToddlerCarry pair)
    {
        var adult = pair.Actor;
        StageFrame++;
        switch (Stage)
        {
            case TendingStage.Waiting:
                if (Cancelling || StageFrame > Patience) { pair.Leave(world); return; }
                if (!pair.Rested(world)) return;
                if (Kind == CribKind.HighChair)
                {
                    if (FridgeSpot(world, adult, fridge!) is not { } spot || fridge![ObjectData.UseCount] != 0 ||
                        adult.Position != spot && !world.StartDirectPositionRoute(adult, spot)) { pair.Leave(world); return; }
                    walkHeading = adult.AnimatorRootDirection;
                    Enter(TendingStage.ToFridge);
                }
                else WalkToSide();
                return;
            case TendingStage.ToFridge:
                if (Cancelling) { world.CancelDirectPositionRoute(adult, FridgeSpot(world, adult, fridge!) ?? adult.Position); pair.Leave(world); return; }
                if (Walking()) return;
                if (FridgeSpot(world, adult, fridge!) != adult.Position) { pair.Leave(world); return; }
                if (!Arrived()) return;
                if (pair.Facing.Face(fridge!.Position, true)) Begin(TendingStage.Open, "fridge-open");
                return;
            case TendingStage.Open:
                if (StageFrame == 8) Sound(world, adult, DoorSound("open"));
                if (!Door()) return;
                if (Cancelling || !pay!()) Begin(TendingStage.Close, "fridge-close");
                else
                {
                    HoldingMeal = false;
                    Begin(TendingStage.Take, "fridge-getfood");
                    Sound(world, adult, "fridge_get_snack");
                }
                return;
            case TendingStage.Take:
                if (StageFrame * 42 >= clip!.DurationMilliseconds * .55f) HoldingMeal = true;
                if (Finished()) Begin(TendingStage.Close, "fridge-close");
                return;
            case TendingStage.Close:
                if (StageFrame == 26) Sound(world, adult, DoorSound("close"));
                if (StageFrame * 42 < clip!.DurationMilliseconds) Door();
                if (StageFrame * 42 < clip.DurationMilliseconds) return;
                Show(world, fridge!, Closed);
                world.StopReachAnimation(adult);
                adult.LastAnimationPlayback = null;
                adult.AnimatorRootDirection = AvatarDirection.Wrap((adult.AnimatorRootDirection ?? adult[ObjectData.Direction]) + 4);
                adult[ObjectData.Direction] = AvatarDirection.ToObjectDirection(adult.AnimatorRootDirection.Value);
                world.RestartIdle(adult, true);
                if (Cancelling || !HoldingMeal) { pair.Leave(world); return; }
                WalkToSide();
                return;
            case TendingStage.ToSide:
                if (Cancelling) { pair.Leave(world); return; }
                if (Walking()) return;
                if (adult.Position != Side || !Clearance(world, adult, Side)) { pair.Leave(world); return; }
                if (!Arrived()) return;
                if (!pair.Facing.Face(Center, true)) return;
                routed = false;
                if (Kind == CribKind.HighChair) Enter(TendingStage.Serve);
                else Begin(TendingStage.Fill, "toddler-fill", true);
                return;
            case TendingStage.Serve:
                if (StageFrame == PutBowl)
                {
                    HoldingMeal = false;
                    Show(world, first, Meal);
                }
                if (StageFrame == PutBowl + 14) Show(world, first, MealHalf);
                if (StageFrame == PutBowl + 20) Show(world, first, MealWide);
                if (StageFrame == PutBowl + 26) Show(world, first, MealOut);
                if (StageFrame < ServeLength) return;
                break;
            case TendingStage.Fill:
                if (StageFrame == TapOn - 6) Sound(world, adult, "tub1_sfaucetsqueak");
                if (StageFrame == TapOn) Sound(world, adult, "tub1_stubfill");
                if (StageFrame is > TapOn and < TapOff)
                    Show(world, first, (short)Math.Min(HalfFull, (StageFrame - TapOn + 20) / 40));
                if (StageFrame == TapOff)
                {
                    world.StopObjectSounds(adult.Id);
                    Show(world, first, Full);
                }
                if (!Finished()) return;
                break;
        }
        world.RestartIdle(adult, true);
        if (Cancelling) pair.Leave(world);
        else Enter(TendingStage.Ready);

        void WalkToSide()
        {
            walkHeading = adult.AnimatorRootDirection;
            if (Route(world, adult)) Enter(TendingStage.ToSide);
            else pair.Leave(world);
        }

        void Begin(TendingStage stage, string name, bool scene = false)
        {
            clip = scene ? Scene(adult, name) : Child.ToddlerClips?.Invoke(Suffix(adult) + name);
            if (clip == null) { pair.Leave(world); return; }
            Enter(stage);
            ToddlerCarry.Play(world, adult, clip);
        }

        bool Walking()
        {
            if (adult.NativeRoute == null) return false;
            walkHeading = adult.AnimatorRootDirection;
            return true;
        }

        bool Arrived()
        {
            if (!settled)
            {
                settled = true;
                StageFrame = 0;
                adult.AnimatorRootDirection = walkHeading;
                world.RestartIdle(adult, true);
            }
            return StageFrame >= Breath;
        }

        bool Finished() => StageFrame * 42 >= clip!.DurationMilliseconds || adult.AnimationPlayback?.Clip != clip;

        bool Door()
        {
            foreach (var moment in clip!.Events)
                if (moment.Value is >= 0 and <= DoorStates && moment.TimeMilliseconds <= StageFrame * 42 && moment.TimeMilliseconds > (StageFrame - 1) * 42)
                    Show(world, fridge!, moment.Value);
            return Finished();
        }

        string DoorSound(string moving) => $"fridge_{fridge!.TypeRecord?.Key switch
        {
            unchecked((int)0xaf185c67) => 'c', unchecked((int)0xdf5547b9) => 'x', _ => 'm'
        }}_{moving}";
    }

    private void StepSeat(SimulationWorld world)
    {
        if (TakingOut && Kind == CribKind.Bath && Tended && Transfer is 44 or 28 or 12)
        {
            if (Transfer == 44) Sound(world, Child, "tub1_sdrain");
            Show(world, first, (short)(Transfer / 16));
        }
        if (Transfer == Contact && !TakingOut)
        {
            if (SeatClip is { } seated)
            {
                var sitting = new AvatarAnimationPlayback(seated, false, true, startedAtMils: Child.AnimatorMilliseconds);
                if (Kind == CribKind.HighChair) sitting.StartAt(seated.DurationMilliseconds - (Release - Contact) * 42 % seated.DurationMilliseconds);
                world.BeginPrimaryAnimation(Child, sitting);
                Child.AnimatorControlState = 3;
            }
            if (Kind == CribKind.Bath) Sound(world, Child, "tub_splash");
        }
        if (Transfer == Contact - 1 && TakingOut)
        {
            Soapy = false;
            if (Child.AnimationPlayback != null) world.StopReachAnimation(Child);
        }
    }

    private AvatarAnimationClip? SeatClip => Child.ToddlerClips?.Invoke(Kind == CribKind.HighChair ? ChairClip : ToddlerCarry.SeatedClip);

    private void BeginTending(SimulationWorld world, ToddlerCarry pair)
    {
        var name = Kind == CribKind.HighChair ? "toddler-feed" : "toddler-bathe";
        var host = Kind == CribKind.HighChair ? ChairClip : ToddlerCarry.SeatedClip;
        Moving = false;
        Tending = true;
        TendFrame = LetGoFrame = LetGoTicks = 0;
        clip = Scene(pair.Actor, name);
        tendLength = Kind == CribKind.HighChair || clip == null ? FeedLength : (int)MathF.Ceiling(clip.DurationMilliseconds / 42);
        if (clip != null) ToddlerCarry.Play(world, pair.Actor, clip);
        if (Child.ToddlerClips?.Invoke(host + AvatarAnimationClip.SceneMark + name) is { } played) ToddlerCarry.Play(world, Child, played);
    }

    private void StepTending(SimulationWorld world, ToddlerCarry pair)
    {
        var adult = pair.Actor;
        TendFrame++;
        PreviousTransfer = Transfer;
        if (Transfer < Release) Transfer++;
        if (LetGoTicks > 0) LetGoTicks++;
        if (Child.AnimationPlayback is not { EndReached: false } && SeatClip is { } seated)
            world.BeginPrimaryAnimation(Child, new AvatarAnimationPlayback(seated, false, true, startedAtMils: Child.AnimatorMilliseconds));
        if (Kind == CribKind.HighChair) Feed();
        else Wash();
        if (TendFrame < tendLength) return;
        StopTending(world, pair);
        world.RestartIdle(adult, true);
        Tended = TakingOut = Moving = true;

        void Feed()
        {
            if (TendFrame == 5) Show(world, first, MealWide);
            if (TendFrame == 10) Show(world, first, MealHalf);
            if (TendFrame == 15) Show(world, first, Meal);
            var bite = TendFrame - FirstBite;
            if (Cancelling && TendFrame < WipeStart && Spoonfuls.Any(spoonful => spoonful.At == bite))
            {
                LetGoTicks = 1;
                TendFrame = WipeStart;
            }
            else if (Array.FindIndex(Spoonfuls, spoonful => spoonful.At + spoonful.Mouth == bite) is >= 0 and var eaten)
            {
                ToddlerCarry.Add(Child, Motive.Hunger, 40);
                ToddlerCarry.Add(Child, Motive.Bladder, -4);
                if (eaten == 2) Show(world, first, Mess);
                if (eaten == Spoonfuls.Length - 1) pair.Reward(world);
            }
            if (TendFrame == FirstBite - 10) adult.DressAccessory(Spoon);
            if (TendFrame == WipeStart + 1) adult.UndressAccessory(Spoon);
            if (TendFrame == WipeStart + 3) adult.DressAccessory(Sponge);
            if (TendFrame == WipeEnd - 6) adult.UndressAccessory(Sponge);
            if (TendFrame == WipeStart + 58) Show(world, first, Closed);
            if (TendFrame == WipeEnd + 5) Show(world, first, TrayHalf);
            if (TendFrame == WipeEnd + 10) Show(world, first, TrayWide);
            if (TendFrame == WipeEnd + 15) Show(world, first, TrayOut);
        }

        void Wash()
        {
            if (Cancelling && LetGoTicks == 0 && TendFrame < tendLength - ClosingTicks)
            {
                LetGoFrame = TendFrame;
                LetGoTicks = 1;
                TendFrame = tendLength - ClosingTicks;
                if (clip != null) ToddlerCarry.Play(world, adult, clip, clip.DurationMilliseconds - ClosingTicks * 42);
            }
            if (TendFrame == WashStart - 8 && LetGoTicks == 0)
            {
                Show(world, first, Washing);
                adult.DressAccessory(Sponge);
            }
            if (TendFrame == WashEnd + 2 || LetGoTicks == 8)
            {
                Show(world, first, Full);
                adult.UndressAccessory(Sponge);
            }
            if (LetGoTicks == 0 && Splashes.Contains(TendFrame)) Sound(world, Child, "tub_splash");
            if (LetGoTicks > 0 || TendFrame is < WashStart or >= WashEnd) return;
            if (TendFrame == WashStart + 10) Soapy = true;
            if ((TendFrame - WashStart) % ScrubTicks == 6 && TendFrame < WashStart + 3 * ScrubTicks) Sound(world, adult, "tub1_sscrubbing");
            if ((TendFrame - WashStart) % 8 == 7)
            {
                ToddlerCarry.Add(Child, Motive.Hygiene, 7);
                ToddlerCarry.Add(Child, Motive.Fun, 1);
            }
            if (TendFrame == WashEnd - 12) pair.Reward(world);
        }
    }

    private void StopTending(SimulationWorld world, ToddlerCarry pair)
    {
        if (Kind == CribKind.Crib) return;
        if (fridge != null && Stage is TendingStage.Open or TendingStage.Take or TendingStage.Close) Show(world, fridge!, Closed);
        if (Stage == TendingStage.Fill) world.StopObjectSounds(pair.Actor.Id);
        if (clip != null && pair.Actor.AnimationPlayback?.Clip == clip)
            world.StopReachAnimation(pair.Actor);
        pair.Actor.UndressAccessory(Spoon);
        pair.Actor.UndressAccessory(Sponge);
        HoldingMeal = Tending = false;
    }

    private void PackUp()
    {
        if (Kind != CribKind.Crib) first[ObjectData.Graphic] = Closed;
    }
}

public sealed partial class ToddlerCarry
{
    internal void Reward(SimulationWorld world)
    {
        Add(Child, Motive.Social, 14);
        Add(Actor, Motive.Social, 7);
        Bond(world, Actor, Child, 6, 0);
        Bond(world, Child, Actor, 13, 0);
    }
}
