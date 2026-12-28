namespace SimsEngine.Simulation;

public sealed partial class SimulationWorld
{

    private const string IdleTree = "idle";
    private const string MainLoopTree = "person main loop";
    private const string QueueTree = "check queue";

    public Func<uint, uint, bool>? AreRelatives { get; set; }
    public Action<string, XObject, IReadOnlyList<short>>? NamedTreeCalled { get; set; }

    private const float NaturalDeathHunger = -100f;
    private const float MotiveFailureHunger = -98f;
    private const string MotiveFailureTree = "check motive failure";
    private const int NaturalDeathGraceMinutes = 120;

    public bool TryBeginNaturalDeath(XPerson person, string caption, float? hungerBefore = null, string? notice = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(caption);
        if (PersonAgeCategory.IsPet(person) || person[PersonData.PersonType] != 0 || person[PersonData.IsGhost] != 0 ||
            person[PersonData.IsPersonAtWorkSchool] != 0 ||
            person.TypeRecord?.BehaviorScope is not Content.BehaviorScope scope || scope.FindNamedTree(MotiveFailureTree) == 0)
            return false;
        if (person.NaturalDeathCaption is null)
        {
            person.NaturalDeathUnderway = false;
            person.NaturalDeathPinned = false;
            person.NaturalDeathAskedMinute = -1;
            if (hungerBefore is { } restored && person[Motive.Hunger] < MotiveFailureHunger) person[Motive.Hunger] = restored;
        }
        person.NaturalDeathCaption = caption;
        person.NaturalDeathNotice = notice;
        return true;
    }

    public bool TryRetire(XPerson person)
    {
        if (PersonAgeCategory.IsPet(person) || !PersonAgeCategory.IsAdult(person[PersonData.PersonAge]) ||
            person[PersonData.IsGhost] != 0 || person[PersonData.IsPersonAtWorkSchool] != 0 || person[PersonData.JobType] == 0)
            return false;
        person[PersonData.JobType] = 0;
        person[PersonData.JobPromotionLevel] = 0;
        person[PersonData.JobPerformance] = 0;
        person[PersonData.JobData] = 0;
        SavePersonRecord(person);
        return true;
    }

    public int ViewOrientation { get; set; }
    public List<StagedScene> Scenes { get; } = [];
    public Action<XPerson>? NaturalDeathCollapsed { get; set; }

    public bool NaturalDeathPending(XPerson person) => person.NaturalDeathCaption is not null;

    public float ShownHunger(XPerson person) =>
        person.NaturalDeathCaption is not null && person.NaturalDeathPinned ? person.HungerBeforeNaturalDeath : person[Motive.Hunger];

    private void StepNaturalDeath(XPerson person)
    {
        if (person.SceneMember is null && HasCollapsed(person)) NaturalDeathCollapsed?.Invoke(person);
        if (!person.NaturalDeathUnderway)
        {
            if (!person.NaturalDeathPinned)
            {
                var minute = this[SimulationGlobal.Hour] * 60 + this[SimulationGlobal.Minute];
                if (person.NaturalDeathAskedMinute < 0) person.NaturalDeathAskedMinute = minute;
                if (!IsIdleInMainLoop(person) &&
                    (minute - person.NaturalDeathAskedMinute + 1440) % 1440 < NaturalDeathGraceMinutes)
                    return;
                person.NaturalDeathPinned = true;
                person.HungerBeforeNaturalDeath = person[Motive.Hunger];
            }
            person[Motive.Hunger] = NaturalDeathHunger;
            return;
        }
        if (person[Motive.Hunger] < MotiveFailureHunger) return;
        person.NaturalDeathCaption = null;
        person.NaturalDeathUnderway = false;
        naturalDeathNotices.Remove(person[PersonData.NeighborId]);
    }

    internal bool HidesMotiveFailureBalloon(XObject owner, StackFrame frame)
    {
        if (owner is not XPerson { NaturalDeathCaption: not null } person || frame.Table is not Content.BehaviorScope scope ||
            frame.TreeId != scope.FindNamedTree(MotiveFailureTree))
            return false;
        person.NaturalDeathUnderway = true;
        if (person.NaturalDeathNotice is { } notice) naturalDeathNotices[person[PersonData.NeighborId]] = notice;
        return true;
    }

    private readonly Dictionary<short, string> naturalDeathNotices = [];

    internal string? TakeNaturalDeathNotice(XObject grave, short neighborId) =>
        IsGrave(grave) && naturalDeathNotices.Remove(neighborId, out var notice) ? notice : null;

    private void ShowNotice(XPerson person)
    {
        if (person.NativeOutfitTransitionActive || HasVisibleBlockingDialog || DialogRecord(person) is not null) return;
        var (title, message) = person.Notices.Dequeue();
        CreateMessageDialog(person, person, title, message, UiTextString(142, 0) ?? "OK", null, null, awaitsResponse: false);
    }

    public bool IsIdleInMainLoop(XPerson person)
    {
        if (person.NativeOutfitTransitionActive || person.NativeRoute is not null || person.NativeRouteParents.Count != 0 ||
            !SavedExecutionStacks.TryGetValue(person.Id, out var stack) || stack.Frames.Count < 2 ||
            person.TypeRecord?.BehaviorScope is not Content.BehaviorScope scope)
            return false;
        var idle = stack.Frames[^1];
        var loop = stack.Frames[^2];
        return scope.Equals(idle.Table) && scope.Equals(loop.Table) &&
               idle.TreeId == scope.FindNamedTree(IdleTree) && loop.TreeId == scope.FindNamedTree(MainLoopTree);
    }

    public bool IsBetweenActions(XPerson person) =>
        !person.NativeOutfitTransitionActive && person.NativeRoute is null && person.NativeRouteParents.Count == 0 &&
        person[PersonData.Sitting] == 0 && person.CarryAnimationPlayback is null &&
        person[PersonData.IsPersonAtWorkSchool] == 0 && SavedExecutionStacks.TryGetValue(person.Id, out var stack) &&
        stack.Frames.Count > 2 && person.TypeRecord?.BehaviorScope is Content.BehaviorScope scope &&
        scope.Equals(stack.Frames[^2].Table) && scope.Equals(stack.Frames[^3].Table) &&
        stack.Frames[^2].TreeId == scope.FindNamedTree(QueueTree) && stack.Frames[^3].TreeId == scope.FindNamedTree(MainLoopTree);

    public bool IsFreeToCelebrate(XPerson person) => IsIdleInMainLoop(person) ||
        IsFree(person) && (IsBetweenActions(person) || IsIdling(person));

    public static bool IsFree(XPerson person) =>
        person.CurrentActionRecord?.Owner == null && person.ActionQueueCurrent == person.ActionQueueEnd;

    private static bool IsGrave(XObject item) => item.TypeRecord?.Key is 0x5a6fa529 or 0x4b15d4b0;

    private static bool HasCollapsed(XPerson person) => person.AnimationPlayback?.Clip.Name is { } clip &&
        (clip.StartsWith("a2o-die", StringComparison.Ordinal) || clip.StartsWith("a2o-dead", StringComparison.Ordinal));

    public bool IsInvolvedWith(XPerson person, XObject other) =>
        person.CurrentActionRecord is { Owner: { } owner } action && (owner == other || action.Secondary == other) ||
        SavedExecutionStacks.GetValueOrDefault(person.Id)?.Frames.Any(frame => frame.StackObject == other.Id) == true;

    private const short ReaperCeremonyTree = 4099;

    public void DismissReaper(XPerson reaper)
    {
        if (SavedExecutionStacks.GetValueOrDefault(reaper.Id)?.Frames.FirstOrDefault(frame => frame.TreeId == ReaperCeremonyTree) is
            { Locals.Length: > 1 } ceremony)
            ceremony.Locals[1] = 0;
    }

    private const int IdleStepAttribute = 4, IdleStanceAttribute = 5;

    internal void RestartIdle(XPerson person, bool interrupted = false)
    {
        if (PersonAgeCategory.IsChild(person) || person.Attributes.Length <= IdleStanceAttribute ||
            !interrupted && person.Attributes[IdleStanceAttribute] == 0 || person.TypeRecord?.BehaviorScope is not Content.BehaviorScope scope) return;
        person.Attributes[IdleStepAttribute] = person.Attributes[IdleStanceAttribute] = 0;
        if (!SavedExecutionStacks.TryGetValue(person.Id, out var stack)) return;
        var main = scope.FindNamedTree(MainLoopTree);
        var loop = stack.Frames.FindIndex(frame => scope.Equals(frame.Table) && frame.TreeId == main);
        if (loop < 0 || loop + 1 >= stack.Frames.Count) return;
        var idle = stack.Frames[loop + 1];
        stack.Frames.RemoveRange(loop + 2, stack.Frames.Count - loop - 2);
        idle.Instruction = idle.WaitState = 0;
        Array.Clear(idle.Locals);
    }

    public bool IsIdling(XPerson person)
    {
        if (person.NativeOutfitTransitionActive || person.NativeRoute is not null || person.NativeRouteParents.Count != 0 ||
            !SavedExecutionStacks.TryGetValue(person.Id, out var stack) ||
            person.TypeRecord?.BehaviorScope is not Content.BehaviorScope scope ||
            person.AnimationPlayback?.Clip.Name.Contains("2o-idle-neutral-", StringComparison.Ordinal) != true)
            return false;
        var loop = scope.FindNamedTree(MainLoopTree);
        return stack.Frames.Any(frame => scope.Equals(frame.Table) && frame.TreeId == loop);
    }
}
