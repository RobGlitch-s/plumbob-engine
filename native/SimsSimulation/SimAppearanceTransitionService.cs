using SimsEngine.Character;
using SimsEngine.Content;
using SimsEngine.Formats;
using SimsEngine.Simulation;
using SimsNative.Plugins;

namespace SimsSimulation;

internal sealed class SimAppearanceTransitionService(string gameRoot, ObjectRegistry registry)
{
    private sealed class Transition(
        string? targetSuitSpec,
        PersonCharacter? previousPresentation,
        PersonCharacter? targetPresentation,
        AvatarAnimationPlayback? previousPlayback,
        AvatarAnimationPlayback changePlayback)
    {
        internal string? TargetSuitSpec { get; } = targetSuitSpec;
        internal PersonCharacter? PreviousPresentation { get; } = previousPresentation;
        internal PersonCharacter? TargetPresentation { get; } = targetPresentation;
        internal AvatarAnimationPlayback? PreviousPlayback { get; } = previousPlayback;
        internal AvatarAnimationPlayback ChangePlayback { get; } = changePlayback;
        internal bool OutfitApplied { get; set; }
    }

    private sealed class GrowingUp(AvatarAnimationPlayback spin, int startedAtMils, Func<SimulationWorld, XPerson, bool> change)
    {
        internal AvatarAnimationPlayback Spin { get; set; } = spin;
        internal int StartedAtMils { get; } = startedAtMils;
        internal Func<SimulationWorld, XPerson, bool> Change { get; } = change;
        internal bool Grown { get; set; }
        internal bool Performing { get; init; }
        internal (string Adult, string Child)? Onlookers { get; init; }
        internal HashSet<short> Guests { get; } = [];
        internal XPerson? Watching { get; init; }
    }

    private const string ChildSpin = "c2o-clotheschange";
    private const string AdultSpin = "a2o-clotheschange";
    private const int PartyReach = 7 * 16;
    private const short OutfitSwapEvent = 101;
    private readonly Dictionary<short, GrowingUp> growingUp = [];
    private readonly Dictionary<short, (string? SuitSpec, bool Animate)> desiredSuits = [];
    private readonly Dictionary<short, string?> appliedSuits = [];
    private readonly Dictionary<short, Transition> transitions = [];
    private readonly Dictionary<short, bool> suitAges = [];
    private readonly AvatarSceneGeometry geometry = AvatarSceneGeometry.For(gameRoot, registry);
    private SimulationWorld? worldForTick;

    internal bool HasOverride(XPerson person) => person.PresentationCharacter is not null;

    internal string? ResolveCategorySuit(XPerson person, char categoryPrefix, int bodyStringIndex) =>
        geometry.ResolveSimCategorySuit(person, categoryPrefix, bodyStringIndex);

    internal void SetAppearanceOverride(short simId, string? bodySuitSpec, bool animateSpin = true)
    {
        string? normalized = string.IsNullOrWhiteSpace(bodySuitSpec) ? null : bodySuitSpec.Trim();
        if (normalized is null)
        {
            if (appliedSuits.TryGetValue(simId, out var cur) && cur is not null)
                desiredSuits[simId] = (null, animateSpin);
            else
                desiredSuits.Remove(simId);
        }
        else
        {
            desiredSuits[simId] = (normalized, animateSpin);
        }
    }

    internal bool IsGrowingUp(short simId) => growingUp.ContainsKey(simId);

    internal bool BeginGrowUp(SimulationWorld world, XPerson person, bool keepSkills, IReadOnlyList<string>? withoutLooks = null,
        bool afterAnimation = false)
    {
        if (!PersonAgeCategory.IsChild(person) || person[PersonData.IsGhost] != 0) return false;
        if (!growingUp.ContainsKey(person.Id))
            QueueLifeStage(world, person, new PendingStage(ChildSpin, true,
                (lot, sim) => WardrobeSuitService.GrowUp(lot, sim, keepSkills, withoutLooks, ChooseHead(sim, byHair: true)),
                CurrentAnimation(person, afterAnimation)));
        return true;
    }

    internal void BeginYouthBirthday(SimulationWorld world, XPerson person, Action<XPerson> dress)
    {
        QueueLifeStage(world, person, new PendingStage(ChildSpin, true, (_, sim) =>
        {
            dress(sim);
            return false;
        }, CurrentAnimation(person, true)));
    }

    internal bool BeginChangeLook(SimulationWorld world, XPerson person, PluginNewLook look, bool afterAnimation = false)
    {
        if (!PersonAgeCategory.IsAdult(person[PersonData.PersonAge]) || PersonAgeCategory.IsPet(person) ||
            person[PersonData.IsGhost] != 0 || growingUp.ContainsKey(person.Id) || pendingStages.ContainsKey(person.Id))
            return false;
        if (!WardrobeSuitService.CanChangeLook(world, person, look.Heads)) return true;
        QueueLifeStage(world, person, new PendingStage(AdultSpin, false,
            (lot, sim) => WardrobeSuitService.ChangeLook(lot, sim, look.Heads, look.Bodies, ChooseHead(sim, byHair: false)),
            CurrentAnimation(person, afterAnimation), look));
        return false;
    }

    private static AvatarAnimationPlayback? CurrentAnimation(XPerson person, bool afterAnimation) =>
        afterAnimation && person.AnimationPlayback is { Loop: false, RouteDriven: false } playback ? playback : null;

    private Func<string?, IReadOnlyList<string>, string> ChooseHead(XPerson person, bool byHair) =>
        (current, candidates) => HeadResemblance.Choose(geometry.TryReadBitmap, current, candidates,
            unchecked((uint)(person.TypeRecord?.Key ?? 0)), byHair);

    private sealed record PendingStage(string Spin, bool Child, Func<SimulationWorld, XPerson, bool> Change,
        AvatarAnimationPlayback? After = null, PluginNewLook? Look = null);

    private const string GrownUpSting = "sting_baby";

    private readonly Dictionary<short, PendingStage> pendingStages = [];

    private void QueueLifeStage(SimulationWorld world, XPerson person, PendingStage stage)
    {
        if (stage.After is null && pendingStages.TryGetValue(person.Id, out var waiting)) stage = stage with { After = waiting.After };
        person.LifeStageWaiting = !BeginLifeStage(world, person, stage);
        if (person.LifeStageWaiting) pendingStages[person.Id] = stage;
        else pendingStages.Remove(person.Id);
    }

    private void StartPendingLifeStages(SimulationWorld world, Dictionary<short, XPerson> people)
    {
        foreach (var (id, stage) in pendingStages.ToArray())
        {
            if (!people.TryGetValue(id, out var person) || person[PersonData.IsGhost] != 0 ||
                PersonAgeCategory.IsChild(person) != stage.Child)
            {
                pendingStages.Remove(id);
                if (person is not null) person.LifeStageWaiting = false;
                continue;
            }
            var waiting = stage;
            if (waiting.After is { } playback && !ReferenceEquals(person.AnimationPlayback, playback))
                pendingStages[id] = waiting = waiting with { After = null };
            if (!BeginLifeStage(world, person, waiting)) continue;
            pendingStages.Remove(id);
            person.LifeStageWaiting = false;
        }
    }

    private bool BeginLifeStage(SimulationWorld world, XPerson person, PendingStage stage)
    {
        var (spinName, child, change, after, look) = stage;
        var animationOver = after is { EndReached: true } && ReferenceEquals(person.AnimationPlayback, after) &&
                            person[PersonData.Sitting] == 0 && person.CarryAnimationPlayback is null &&
                            person.NativeRoute is null && person.NativeRouteParents.Count == 0;
        if (person[PersonData.IsGhost] != 0 || person[PersonData.IsPersonAtWorkSchool] != 0 || growingUp.ContainsKey(person.Id) ||
            !(animationOver || world.IsIdleInMainLoop(person) || person.LifeStageWaiting && world.IsBetweenActions(person)))
            return false;
        if (animationOver) change = KeepingAccessories(change);
        if (transitions.Remove(person.Id, out var active)) Cancel(person, active);
        desiredSuits.Remove(person.Id);
        appliedSuits.Remove(person.Id);
        person.PresentationCharacter = null;

        var performance = look?.Animation is { } name ? Find(name) : null;
        if ((performance ?? SpinClip(world, spinName)) is not { } clip)
            return change(world, person);
        var spin = new AvatarAnimationPlayback(clip, backwards: false, loop: false, startedAtMils: person.AnimatorMilliseconds)
        {
            Interruptible = false,
        };
        growingUp[person.Id] = new GrowingUp(spin, person.AnimatorMilliseconds, change)
        {
            Performing = performance is not null, Onlookers = performance is not null ? look!.Onlookers : null
        };
        person.AnimationPlayback = spin;
        person.NativeOutfitTransitionActive = true;
        if (child) world.PlaySoundEvent?.Invoke(GrownUpSting, person.Id, false, false);
        return true;
    }

    private AvatarAnimationClip? Find(string animation) =>
        AvatarAnimations.GetCatalog(gameRoot, registry).GetValueOrDefault(animation);

    private void Gather(SimulationWorld world, XPerson star, (string Adult, string Child) onlookers, HashSet<short> guests)
    {
        short Room(XPerson sim) => world.RoomAtTile(sim.Position.X >> 4, sim.Position.Y >> 4, sim.Position.Height);
        foreach (var guest in world.WalkOrder.OfType<XPerson>().ToArray())
        {
            if (guest == star || guests.Contains(guest.Id) || PersonAgeCategory.IsPet(guest) || guest.Position.Height != star.Position.Height ||
                guest[PersonData.FamilyNumber] != star[PersonData.FamilyNumber] || guest[PersonData.PersonType] != 0 ||
                guest[PersonData.IsGhost] != 0 || guest[ObjectData.Hidden] != 0 || guest[PersonData.IsPersonAtWorkSchool] != 0 ||
                guest[PersonData.Sitting] != 0 || guest[PersonData.IsSwimming] != 0 || guest.Motives[(int)Motive.SleepState] < 0 ||
                guest.NaturalDeathCaption is not null || guest.SceneMember is not null ||
                guest.CarryAnimationPlayback is not null ||
                Math.Abs(guest.Position.X - star.Position.X) > PartyReach || Math.Abs(guest.Position.Y - star.Position.Y) > PartyReach ||
                Room(guest) != Room(star) || growingUp.ContainsKey(guest.Id) || pendingStages.ContainsKey(guest.Id) ||
                transitions.ContainsKey(guest.Id) || !world.IsFreeToCelebrate(guest) ||
                Find(PersonAgeCategory.IsChild(guest) ? onlookers.Child : onlookers.Adult) is not { } clip)
                continue;
            guests.Add(guest.Id);
            var cheer = new AvatarAnimationPlayback(clip, backwards: false, loop: false, startedAtMils: guest.AnimatorMilliseconds)
            {
                Interruptible = false,
            };
            growingUp[guest.Id] = new GrowingUp(cheer, guest.AnimatorMilliseconds, (_, _) => false) { Watching = star };
            guest.AnimationPlayback = cheer;
            guest.NativeOutfitTransitionActive = true;
        }
    }

    private static Func<SimulationWorld, XPerson, bool> KeepingAccessories(Func<SimulationWorld, XPerson, bool> change) => (world, person) =>
    {
        var worn = person.SavedCharacter?.ExtraParts.ToList() ?? [];
        var transient = person.TransientExtraParts.ToArray();
        if (!change(world, person)) return false;
        if (person.SavedCharacter is { } character) person.SavedCharacter = character with { ExtraParts = worn };
        person.TransientExtraParts.AddRange(transient);
        return true;
    };

    private static AvatarAnimationClip? SpinClip(SimulationWorld world, string name) =>
        world.AvatarAnimationTable.Values.FirstOrDefault(item => item.Name.Equals(name, StringComparison.OrdinalIgnoreCase))
            is { } clip && clip.Events.Any(item => item.Value == OutfitSwapEvent) ? clip : null;

    private bool StepGrowUp(SimulationWorld world, XPerson person)
    {
        if (!growingUp.TryGetValue(person.Id, out var growing)) return false;
        if (growing.Watching is { } star)
        {
            person.AnimatorRootDirection = AvatarDirection.Approach(person.AnimatorRootDirection ?? person[ObjectData.Direction],
                AvatarDirection.Toward(star.Position.X - person.Position.X, star.Position.Y - person.Position.Y), .2f);
            person[ObjectData.Direction] = AvatarDirection.ToObjectDirection(person.AnimatorRootDirection.Value);
        }
        var swap = growing.Spin.EventQueue.Contains(OutfitSwapEvent) || person.PendingAnimationEvents.Remove(OutfitSwapEvent);
        if (!growing.Grown && (swap || growing.Spin.EndReached))
        {
            growing.Grown = true;
            var changed = growing.Change(world, person);
            if (changed && !growing.Spin.EndReached &&
                !growing.Performing && !growing.Spin.Clip.Name.Equals(AdultSpin, StringComparison.OrdinalIgnoreCase) &&
                SpinClip(world, AdultSpin) is { } adultClip)
            {
                var adultSpin = new AvatarAnimationPlayback(adultClip, backwards: false, loop: false, startedAtMils: growing.StartedAtMils)
                {
                    Interruptible = false,
                };
                adultSpin.Tick(deliverAnimationEvents: false, person.AnimatorMilliseconds);
                growing.Spin.EventQueue.Clear();
                growing.Spin = adultSpin;
                person.AnimationPlayback = adultSpin;
            }
        }
        if (growing is { Grown: true, Onlookers: { } onlookers } && !growing.Spin.EndReached) Gather(world, person, onlookers, growing.Guests);
        if (growing.Spin.EndReached)
        {
            growing.Spin.EventQueue.Clear();
            if (ReferenceEquals(person.AnimationPlayback, growing.Spin)) person.AnimationPlayback = null;
            person.NativeOutfitTransitionActive = false;
            growingUp.Remove(person.Id);
        }
        return true;
    }

    internal void Tick(SimulationWorld world)
    {
        worldForTick = world;
        var people = world.WalkOrder.OfType<XPerson>().ToDictionary(person => person.Id);
        foreach (var id in appliedSuits.Keys.Concat(desiredSuits.Keys).Distinct().Where(id => !people.ContainsKey(id)).ToArray())
        {
            if (transitions.Remove(id, out var removed))
                removed.ChangePlayback.EventQueue.Clear();
            appliedSuits.Remove(id);
            desiredSuits.Remove(id);
        }
        foreach (var id in suitAges.Keys.Where(id => !people.ContainsKey(id)).ToArray()) suitAges.Remove(id);
        foreach (var id in growingUp.Keys.Where(id => !people.ContainsKey(id)).ToArray()) growingUp.Remove(id);
        StartPendingLifeStages(world, people);

        foreach (var person in people.Values)
        {
            if (StepGrowUp(world, person))
            {
                suitAges[person.Id] = PersonAgeCategory.IsChild(person);
                continue;
            }
            bool child = PersonAgeCategory.IsChild(person);
            if (suitAges.TryGetValue(person.Id, out var suitedAsChild) && suitedAsChild != child)
            {
                if (transitions.Remove(person.Id, out var outgrown))
                {
                    outgrown.ChangePlayback.EventQueue.Clear();
                    person.NativeOutfitTransitionActive = false;
                }
                appliedSuits.Remove(person.Id);
                desiredSuits.Remove(person.Id);
                person.PresentationCharacter = null;
            }
            suitAges[person.Id] = child;

            bool eligible = person[PersonData.PersonType] < 2
                && person[PersonData.IsGhost] == 0
                && person[PersonData.CurrentOutfit] == 0
                && person.SavedCharacter is { Parts.Count: 5 };

            string? targetSpec = eligible && desiredSuits.TryGetValue(person.Id, out var req) ? req.SuitSpec : null;
            bool animate = !desiredSuits.TryGetValue(person.Id, out var animReq) || animReq.Animate;

            if (transitions.TryGetValue(person.Id, out var active))
            {
                if (!eligible || !string.Equals(targetSpec, active.TargetSuitSpec, StringComparison.Ordinal))
                {
                    Cancel(person, active);
                    transitions.Remove(person.Id);
                }
                else
                {
                    if (!active.OutfitApplied &&
                        (active.ChangePlayback.EventQueue.Contains((short)101) || person.PendingAnimationEvents.Remove((short)101)))
                    {
                        ApplyPresentation(person, active.TargetPresentation, active.TargetSuitSpec);
                        active.OutfitApplied = true;
                    }
                    if (active.ChangePlayback.EndReached)
                    {
                        if (!active.OutfitApplied)
                            ApplyPresentation(person, active.TargetPresentation, active.TargetSuitSpec);
                        RestorePreviousPlayback(person, active);
                        person.NativeOutfitTransitionActive = false;
                        transitions.Remove(person.Id);
                    }
                    continue;
                }
            }

            if (!eligible)
            {
                person.PresentationCharacter = null;
                appliedSuits.Remove(person.Id);
                continue;
            }

            string? currentSpec = person.PresentationCharacter is not null && appliedSuits.TryGetValue(person.Id, out var cur) ? cur : null;
            if (string.Equals(targetSpec, currentSpec, StringComparison.Ordinal))
            {
                if (targetSpec is null)
                    desiredSuits.Remove(person.Id);
                continue;
            }

            if (!animate)
            {
                ApplyPresentation(person, BuildPresentation(person.SavedCharacter!, targetSpec), targetSpec);
                if (targetSpec is null)
                    desiredSuits.Remove(person.Id);
                continue;
            }

            if (person.NativeRouteParents.Count > 0 ||
                person.NativeRoute is { PendingPortalId: not 0 } or { AnimatorFollowState: -1 })
            {
                continue;
            }

            Start(person, targetSpec);
        }
    }

    private static PersonCharacter? BuildPresentation(PersonCharacter baseline, string? suitSpec)
    {
        if (string.IsNullOrEmpty(suitSpec))
            return null;
        var parts = baseline.Parts.ToArray();
        int comma = suitSpec.IndexOf(',');
        parts[0] = comma >= 0 ? (suitSpec[..comma], suitSpec[(comma + 1)..]) : (suitSpec, "");
        return baseline with { Parts = parts };
    }

    private void Start(XPerson person, string? targetSuitSpec)
    {
        var baseline = person.SavedCharacter!;
        var target = BuildPresentation(baseline, targetSuitSpec);
        string animationName = PersonAgeCategory.IsChild(person) ? "c2o-clotheschange" : "a2o-clotheschange";
        var clip = worldForTick?.AvatarAnimationTable.Values.FirstOrDefault(item =>
            item.Name.Equals(animationName, StringComparison.OrdinalIgnoreCase));
        if (clip is null || !clip.Events.Any(item => item.Value == 101))
        {
            ApplyPresentation(person, target, targetSuitSpec);
            if (targetSuitSpec is null)
                desiredSuits.Remove(person.Id);
            return;
        }

        var playback = new AvatarAnimationPlayback(clip, backwards: false, loop: false, startedAtMils: person.AnimatorMilliseconds)
        {
            Interruptible = false,
        };
        var transition = new Transition(targetSuitSpec, person.PresentationCharacter, target, person.AnimationPlayback, playback);
        transitions[person.Id] = transition;
        person.AnimationPlayback = playback;
        person.NativeOutfitTransitionActive = true;
    }

    internal void Reset(SimulationWorld? world)
    {
        if (world is not null)
        {
            foreach (var person in world.WalkOrder.OfType<XPerson>())
                if (transitions.Remove(person.Id, out var active)) Cancel(person, active);
        }
        desiredSuits.Clear();
        appliedSuits.Clear();
        if (world is not null)
        {
            foreach (var person in world.WalkOrder.OfType<XPerson>())
            {
                person.LifeStageWaiting = false;
                if (!growingUp.TryGetValue(person.Id, out var growing)) continue;
                if (ReferenceEquals(person.AnimationPlayback, growing.Spin)) person.AnimationPlayback = null;
                person.NativeOutfitTransitionActive = false;
            }
        }
        growingUp.Clear();
        pendingStages.Clear();
        transitions.Clear();
        suitAges.Clear();
        worldForTick = null;
    }

    private void ApplyPresentation(XPerson person, PersonCharacter? presentation, string? suitSpec)
    {
        person.PresentationCharacter = presentation;
        if (suitSpec is null)
            appliedSuits.Remove(person.Id);
        else
            appliedSuits[person.Id] = suitSpec;
    }

    private static void RestorePreviousPlayback(XPerson person, Transition transition)
    {
        transition.PreviousPlayback?.Tick(deliverAnimationEvents: false, person.AnimatorMilliseconds);
        person.AnimationPlayback = transition.PreviousPlayback;
    }

    private void Cancel(XPerson person, Transition transition)
    {
        person.PresentationCharacter = transition.PreviousPresentation;
        if (transition.PreviousPresentation is null)
            appliedSuits.Remove(person.Id);
        if (ReferenceEquals(person.AnimationPlayback, transition.ChangePlayback))
            RestorePreviousPlayback(person, transition);
        person.NativeOutfitTransitionActive = false;
        transition.ChangePlayback.EventQueue.Clear();
    }
}
