using SimsEngine.Character;
using System.Numerics;

namespace SimsEngine.Simulation;

public sealed class ToddlerCrawl
{
    private Vector2? previous;
    private AvatarAnimationPlayback? releasePose;
    private int releaseTicks;
    public int? RecoveryStart { get; private set; }
    public bool Learned { get; set; }
    public float Weight { get; private set; }
    public float Phase { get; private set; }
    public float Stride { get; private set; }
    public float LastWeight { get; private set; }
    public float LastPhase { get; private set; }
    public float LastStride { get; private set; }
    public float Sit { get; private set; }
    public float LastSit { get; private set; }
    public AvatarAnimationPlayback? Rest { get; private set; }
    public AvatarAnimationPlayback? PreviousRest { get; private set; }
    private int restStep = -1;
    private int? lastBabble;
    private int? lastPivot;
    private const int RestingBabbleGap = 45_000, FussGap = 20_000, PlayCooGap = 14_000, PlayGiggleGap = 5_000;
    private const float Shift = 1 / 36f;
    public int Side { get; private set; } = 1;
    public bool Rising { get; private set; }
    public bool Settled { get; private set; }
    public bool GettingUp { get; private set; }
    public bool OnFloor => !Learned || Settled;
    private ActionQueueSlot? upright;
    private const string SittingClip = "c2o-campfire-sit", StandingClip = "c2o-standing-loop";
    private static readonly string RiseClip = "c2o-campfire-stand" + AvatarAnimationClip.SceneMark + "toddler-rise";
    private const float SittingMilliseconds = 2200;
    private const int RiseFade = 12;

    private static readonly string[] Contented =
    [
        "c2o-campfire-sit-breathe", "c2o-campfire-sit-enjoy-music", "c2o-campfire-sit-enjoy-music", "c2o-campfire-sit-breathe",
        "c2o-campfire-sit-applaud", "c2o-campfire-sit-breathe", "c2o-campfire-sit-enjoy-music", "c2o-campfire-sit-laugh-1"
    ];
    private static readonly string[] Cross = [Seated("fuss"), Seated("mope"), "c2o-campfire-sit-breathe"];
    private static readonly (Motive Need, string Scene, string Again)[] Needs =
    [
        (Motive.Hunger, "hungry", "peckish"), (Motive.Hygiene, "smelly", "mope"), (Motive.Energy, "sleepy", "drowsy"),
        (Motive.Bladder, "fuss", "mope"), (Motive.Comfort, "fuss", "mope"), (Motive.Social, "fuss", "mope"), (Motive.Fun, "fuss", "mope")
    ];
    private readonly Dictionary<string, int> complaints = [];
    public bool Complaining { get; private set; }
    internal bool Delighted { get; set; }

    private static string Seated(string scene) => ToddlerCarry.SeatedClip + AvatarAnimationClip.SceneMark + "toddler-" + scene;

    private static string? ComplaintOf(string? clip) => clip switch
    {
        "c2o-heyyou1" or "c2o-heyyou2" => Seated("ask"),
        "c2o-hungry1" or "c2o-hungry1start" or "c2o-hungry2" => Seated("hungry"),
        "c2o-sleepy1" or "c2o-sleepy2" => Seated("sleepy"),
        "c2o-smelly" => Seated("smelly"),
        "c2o-tantrum" or "c2o-haveaccident" or "c2o-fullbladder1" or "c2o-fullbladder1start" => Seated("cry"),
        "c2o-uncomfortable1" or "c2o-uncomfortable1start" or "c2o-uncomfortable2" or "c2o-bored1" or "c2o-lonely2" => Seated("fuss"),
        _ => null
    };

    private bool Turned(XPerson person) => lastPivot is { } last && unchecked(person.AnimatorMilliseconds - last) < 1200;

    private string Fresher(string first, string second) =>
        complaints.TryGetValue(first, out var shown) && (!complaints.TryGetValue(second, out var other) || unchecked(shown - other) > 0) ? second : first;

    private bool Complains(XPerson person, string scene) =>
        !complaints.TryGetValue(scene, out var last) || unchecked(person.AnimatorMilliseconds - last) >= FussGap;

    private void TickRest(XPerson person, Action<string>? voice)
    {
        if (person.ToddlerClips is not { } find) return;
        var worst = Needs.MinBy(entry => person.Motives[(int)entry.Need]);
        var aching = person.Motives[(int)worst.Need] < -60;
        var upset = aching || person.Motives[(int)Motive.Mood] < -15 || complaints.Values.Any(last => unchecked(person.AnimatorMilliseconds - last) < FussGap);
        var complaint = !Complaining && Sit == 1 && Weight == 0 && person.NativeRoute == null &&
            ComplaintOf(person.AnimationPlayback?.Clip.Name) is { } wanted && Complains(person, wanted) ? wanted : null;
        var delighted = Delighted && Sit == 1 && Weight == 0 && person.ToddlerCarry == null && !upset;
        if (Rest == null || Rest.EndReached || complaint != null || delighted)
        {
            var beats = upset ? Cross : Contented;
            if (restStep < 0) restStep = person.Id;
            var name = complaint ?? beats[++restStep % beats.Length];
            if (complaint == null && aching && (name != ToddlerCarry.SeatedClip || Rest?.Clip.Name is ToddlerCarry.SeatedClip || Rest?.Clip.Name == Seated("ask"))) name = Fresher(Seated(worst.Scene), Seated(worst.Again));
            if (complaint == null && upset && name != ToddlerCarry.SeatedClip && (Sit < 1 || person.NativeRoute != null || Turned(person) || !Complains(person, name)))
                name = ToddlerCarry.SeatedClip;
            if (delighted) (name, Delighted, restStep) = ("c2o-campfire-sit-applaud", false, 4);
            else if (VoiceOf(name) is { Length: > 0 } && !Babbles(person, RestingBabbleGap))
                name = "c2o-campfire-sit-enjoy-music";
            if ((find(name) ?? find(ToddlerCarry.SeatedClip)) is not { } clip) return;
            Complaining = clip.IsScene;
            if (Complaining) complaints[name] = person.AnimatorMilliseconds;
            PreviousRest = Rest;
            Rest = new AvatarAnimationPlayback(clip, false, false, person.AnimatorMilliseconds);
            voice?.Invoke(VoiceOf(name));
            if (PreviousRest != null)
                Rest.FadePracticeWeight(person.AnimatorMilliseconds, unchecked(person.AnimatorMilliseconds + 630), 0, 1);
        }
        var heard = Elapsed(Rest);
        Rest.Tick(false, person.AnimatorMilliseconds);
        if (Complaining)
            foreach (var cry in Rest.Clip.SoundEvents ?? [])
                if (cry.Resource == "sound" && cry.TimeMilliseconds > heard && cry.TimeMilliseconds <= Elapsed(Rest)) voice?.Invoke(cry.Cue);
        if (Rest.EndReached) Complaining = false;
        if (!Rest.IsPracticeWeightFadeActive) PreviousRest = null;

        static float Elapsed(AvatarAnimationPlayback rest) => rest.Frame / Math.Max(1, rest.Clip.FrameCount) * rest.Clip.DurationMilliseconds;
    }

    private static string VoiceOf(string clip) => clip switch
    {
        "c2o-campfire-sit-laugh-1" => "vox_baby_giggle",
        "c2o-campfire-sit-applaud" => "vox_baby_coo",
        _ => ""
    };

    internal bool Voices(XPerson person, string cue) =>
        !(Rest != null && Sit > .5f && person.Play is not { Playing: true } && person.ToddlerCarry == null && person.AnimationPlayback is { Clip.IsScene: false }) &&
        (cue is not ("vox_baby_coo" or "vox_baby_giggle") ||
        Babbles(person, person.Play is not { Playing: true } ? 0 : cue == "vox_baby_coo" ? PlayCooGap : PlayGiggleGap));

    private bool Babbles(XPerson person, int gap)
    {
        if (lastBabble is { } last && unchecked(person.AnimatorMilliseconds - last) < gap) return false;
        lastBabble = person.AnimatorMilliseconds;
        return true;
    }

    public static bool IsDown(XPerson person) => person.Crawl is { OnFloor: true };

    internal static AvatarAnimationClip? SceneClip(XPerson child, string scene)
    {
        if (child.ToddlerClips is not { } find) return null;
        AvatarAnimationClip? Hosted(string host) => find(host + AvatarAnimationClip.SceneMark + scene);
        return IsDown(child) ? Hosted(ToddlerCarry.SeatedClip) : Hosted(SittingClip) ?? Hosted(StandingClip);
    }

    internal void SitDown(XPerson person, AvatarAnimationClip? scene, float milliseconds)
    {
        if (Learned && !Settled)
            Settled = scene?.Name.StartsWith(SittingClip + AvatarAnimationClip.SceneMark, StringComparison.Ordinal) == true && milliseconds >= SittingMilliseconds;
        if (!OnFloor || person.ToddlerClips?.Invoke(ToddlerCarry.SeatedClip) is not { } seat) return;
        LastWeight = Weight = 0;
        LastSit = Sit = 1;
        Complaining = false;
        PreviousRest = null;
        Rest = new AvatarAnimationPlayback(seat, false, false, person.AnimatorMilliseconds);
    }

    internal void GetUp(XPerson person)
    {
        if (!Settled || GettingUp) return;
        if (person.ToddlerClips?.Invoke(RiseClip) is not { } clip)
        {
            Settled = false;
            return;
        }
        GettingUp = Rising = true;
        Complaining = false;
        PreviousRest = Rest;
        Rest = new AvatarAnimationPlayback(clip, false, false, person.AnimatorMilliseconds);
        Rest.FadePracticeWeight(person.AnimatorMilliseconds, unchecked(person.AnimatorMilliseconds + 294), 0, 1);
    }

    private void TickRise(XPerson person)
    {
        Rest!.Tick(false, person.AnimatorMilliseconds);
        if (!Rest.IsPracticeWeightFadeActive) PreviousRest = null;
        var left = Rest.Clip.DurationMilliseconds * (1 - Rest.Frame / Math.Max(1, Rest.Clip.FrameCount)) / 42;
        Sit = Math.Min(Sit, Math.Clamp(left / RiseFade, 0, 1));
        if (!Rest.EndReached) return;
        Sit = 0;
        Rest = PreviousRest = null;
        Settled = GettingUp = Rising = false;
    }

    internal void Tick(XPerson person, Action<string>? voice = null)
    {
        if (person.ToddlerCarry is { Lowering: true, Frame: 1, HoldTicks: > 0, FloorCare: false, Seat: null })
        {
            releasePose = person.AnimationPlayback;
            releaseTicks = 2;
        }
        else if (releaseTicks > 0)
        {
            releaseTicks--;
            if (person.AnimationPlayback is { RouteDriven: false, IsPracticeWeightFadeActive: false } next &&
                next != releasePose && person.ToddlerCarry == null && person.NativeRoute == null)
            {
                var now = person.AnimatorMilliseconds;
                RecoveryStart = now;
                next.FadePracticeWeight(now, unchecked(now + 6 * 42), 0, next.PracticeWeight);
                releaseTicks = 0;
            }
            if (releaseTicks == 0) releasePose = null;
        }
        LastWeight = Weight;
        LastPhase = Phase;
        LastStride = Stride;
        LastSit = Sit;
        if (GettingUp)
        {
            TickRise(person);
            return;
        }
        var route = person.NativeRoute != null || person.AnimationPlayback is { RouteDriven: true };
        var clip = person.AnimationPlayback?.Clip.Name;
        var resting = clip == null || person.CurrentActionRecord?.Owner == null ||
            clip.StartsWith("c2o-idle", StringComparison.Ordinal) ||
            clip.StartsWith("c2c-soc-deviant-", StringComparison.Ordinal) ||
            clip.StartsWith("c2o-standing-turn", StringComparison.Ordinal) ||
            clip is "c2o-sated" or "c2o-satedstart" or "c2o-bored1" or "c2o-lonely2" or "c2o-smelly" or
                "c2o-fullbladder1" or "c2o-fullbladder1start" or "c2o-haveaccident" or "c2o-sleepy1" or "c2o-sleepy2" or
                "c2o-uncomfortable1" or "c2o-uncomfortable1start" or "c2o-uncomfortable2" or "c2o-comfortable2" or
                "c2o-hungry1" or "c2o-hungry1start" or "c2o-hungry2" or "c2o-tantrum";
        if (route || person.CurrentActionRecord?.Owner == null || upright != person.CurrentActionRecord) upright = null;
        if (!route && !resting) upright = person.CurrentActionRecord;
        var pivoting = Sit == 1 && Weight == 0 && (person.NativeRoute is { } turn
            ? turn.Destination == person.Position : clip?.StartsWith("c2o-standing-turn", StringComparison.Ordinal) == true);
        if (pivoting) lastPivot = person.AnimatorMilliseconds;
        var able = !person.AnimatorPoolTile && person[PersonData.Sitting] == 0 &&
            person[PersonData.WalkingUpStairs] == 0 && person[PersonData.IsSwimming] == 0 &&
            person.CarryAnimationPlayback == null && !person.ReachAnimationActive &&
            person.ToddlerCarry is not { Playing: true } && person.Play is not { Playing: true } &&
            (route || resting && upright == null && clip is not ("c2o-faint" or "c2o-floorsleep" or "c2o-floorgetup"));
        var ground = OnFloor && able;
        var position = new Vector2(person.AnimatorRootX ?? person.Position.X, person.AnimatorRootY ?? person.Position.Y);
        var distance = route && previous.HasValue ? Vector2.Distance(position, previous.Value) / 16f : 0f;
        previous = position;
        var turning = clip?.StartsWith("c2o-standing-turn", StringComparison.Ordinal) == true;
        var finishing = Complaining && able && person.NativeRoute != null;
        if (Learned && Settled && !pivoting && !finishing && (route || turning || !able) && Weight == 0 && person.ToddlerCarry == null && person.Play is not { Playing: true } &&
            person.Huggle == null && person.Story == null && person.Crib == null)
        {
            GetUp(person);
            return;
        }
        var settled = person.ToddlerClips != null && (!route && !turning || pivoting || finishing) && person.Story?.Turning != true;
        if (person.ToddlerCarry is { Playing: true } || person.Play is { Playing: true })
        {
            Weight = 0;
            Sit = Math.Max(0, Sit - .125f);
        }
        else if (settled && person.ToddlerCarry is { Kneeling: true, Frame: > 0, Seat: null, FloorCare: false } lifted)
        {
            Weight = 0;
            Sit = Math.Clamp((72 - lifted.Frame) / 33f, 0, 1);
        }
        else if (person.ToddlerCarry is { Kneeling: true, Frame: > 0 } pair)
        {
            var low = Math.Clamp((33 - pair.Frame) / 20f, 0, 1);
            Weight = settled ? 0 : low;
            Sit = settled ? low : 0;
        }
        else
        {
            if (Weight == 0 && ground && !settled && person.NativeRoute is { } ahead)
            {
                var around = AvatarDirection.ShortestDelta(person.AnimatorRootDirection ?? person[ObjectData.Direction],
                    AvatarDirection.Toward(ahead.Destination.X - person.Position.X, ahead.Destination.Y - person.Position.Y));
                if (Math.Abs(around) > .3f) Side = Math.Sign(around);
            }
            Weight = Math.Clamp(Weight + (ground && !settled ? Shift : -Shift), 0, 1);
            Sit = Math.Clamp(Sit + (ground ? .125f : -.125f), 0, 1);
        }
        Rising = person.NativeRoute != null && person.ToddlerClips != null && ground && Weight < 1 && (!pivoting || finishing);
        if ((Sit > 0 || ground) && Weight < 1) TickRest(person, person.Story == null ? voice : null);
        Stride = Math.Clamp(Stride + (distance is > .0001f and < .3f ? .25f : -.20f), 0, 1);
        if (distance < .3f) Phase += Math.Min(.25f, distance / .32f);
        if (Phase > 1) { Phase--; LastPhase--; }
    }
}
