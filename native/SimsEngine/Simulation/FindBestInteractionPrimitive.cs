using SimsEngine.Formats;

namespace SimsEngine.Simulation;

public readonly record struct MotiveAdvertisement(short Kind, short Base, short Scale);

public static class AutonomyMotiveCatalog
{
    private static readonly short[] MotiveIds = [5, 6, 7, 8, 9, 3, 13, 14, 15];

    public static IReadOnlyList<short> All => MotiveIds;

    public static float EvaluateCurve(short motiveId, float value) => EvaluateCurve(null, null, motiveId, value);

    public static float EvaluateCurve(PersonMotiveDecayTuning? tuning, XPerson? person, short motiveId, float value)
    {
        var index = motiveId switch
        {
            5 => 0,
            6 => 1,
            7 => 2,
            8 => 3,
            9 => 4,
            3 => 5,
            13 => 6,
            14 => 7,
            15 => 8,
            _ => throw new ArgumentOutOfRangeException(nameof(motiveId), motiveId,
                "The Sims 1 autonomy score averages the nine source-selected motive IDs in DAT_006c23f4."),
        };
        if (tuning is not null && person is not null && tuning.ScoreCurve(person, index) is { } curve)
            return curve.Evaluate(value);
        return Math.Clamp(value, -100f, 100f);
    }
}

public sealed record InteractionRecord(bool AutoFirst, bool Passed, short AttenuationCode, float CustomAttenuation, MotiveAdvertisement[] Advertisement, short Action)
{
    public static InteractionRecord FromTtab(Interaction interaction, bool passed, MotiveAdvertisement[] advertisement)
    {
        ArgumentNullException.ThrowIfNull(interaction);
        ArgumentNullException.ThrowIfNull(advertisement);
        return new InteractionRecord((interaction.Flags & 0x100) != 0, passed,
            unchecked((short)interaction.AttenuationCode), interaction.AttenuationValue, advertisement,
            unchecked((short)interaction.TtaIndex));
    }

    public static InteractionRecord FromTtab(Interaction interaction, bool passed)
    {
        ArgumentNullException.ThrowIfNull(interaction);
        var advertisement = new MotiveAdvertisement[16];
        for (var index = 0; index < Math.Min(interaction.Motives.Count, advertisement.Length); index++)
        {
            var motive = interaction.Motives[index];
            advertisement[index] = new MotiveAdvertisement(motive.Personality, motive.Minimum, motive.Delta);
        }
        return FromTtab(interaction, passed, advertisement);
    }
}

public readonly record struct AutonomyLot(bool Forced, bool Paused, bool FlagB, int LotKey, short LotId, int Rotation, XObject? ActivePerson);

public sealed record FindBestInteractionTuning
{
    public float FamilyMinimum { get; init; } = 0.2f;
    public float VisitorMinimum { get; init; } = 0.05f;
    public float SittingMinimum { get; init; } = 0.2f;
    public int RandomSelectionCount { get; init; } = 10;
    public int FriendshipThreshold { get; init; } = 25;
    public float FamilyLowAttenuation { get; init; } = 0.002f;
    public float FamilyModerateAttenuation { get; init; } = 0.02f;
    public float FamilyHighAttenuation { get; init; } = 0.1f;
    public float VisitorLowAttenuation { get; init; } = 0.002f;
    public float VisitorModerateAttenuation { get; init; } = 0.02f;
    public float VisitorHighAttenuation { get; init; } = 0.1f;
    public float FallbackAttenuation { get; init; } = 0.02f;
    public float FacingDistanceLimit { get; init; } = 7f;

    public static FindBestInteractionTuning FromSimulatorConstants(SimulatorConstants constants)
    {
        ArgumentNullException.ThrowIfNull(constants);
        return new FindBestInteractionTuning
        {
            FamilyMinimum = constants.Get("min autonomy score for family", 0.2f),
            VisitorMinimum = constants.Get("min autonomy score for visitors", 0.05f),
            SittingMinimum = constants.Get("min autonomy score for sitting", 0.2f),
            RandomSelectionCount = unchecked((int)constants.Get("random selection count", 10f)),
            FriendshipThreshold = unchecked((int)constants.Get("friendship threshold", 25f)),
            FamilyLowAttenuation = constants.Get("low attenuation", 0.002f),
            FamilyModerateAttenuation = constants.Get("moderate attenuation", 0.02f),
            FamilyHighAttenuation = constants.Get("high attenuation", 0.1f),
            VisitorLowAttenuation = constants.Get("visitor low attenuation", 0.002f),
            VisitorModerateAttenuation = constants.Get("visitor moderate attenuation", 0.02f),
            VisitorHighAttenuation = constants.Get("visitor high attenuation", 0.1f),
        };
    }
}

public static class FindBestInteractionPrimitive
{
    private const float AdvertisementScale = 0.001f;
    private const float PersonalityScale = 0.001f;
    private const float One = 1f;
    private const int InvertedPersonality = 1000;
    private const int InteractionsField = 7;
    private const int EligibleBit = 19;
    private const short ClassWithUsesRoom = 0x2e;
    private const ObjectData RoomKeyField = ObjectData.Room;

    public static PrimitiveResult Execute(in TreeContext context, ReadOnlySpan<byte> operand)
    {
        var person = Person(context);
        var world = context.World;
        var captureDiagnostics = world.CaptureExecutionTrace;
        var candidatesVisited = 0;
        var interactionRecords = 0;
        var passedRecords = 0;
        var zeroAdvertisementRecords = 0;
        var belowThresholdRecords = 0;
        var scoredRecords = 0;
        float? maximumScore = null;
        float? maximumScoreBaseline = null;
        float? maximumScoreAdvertisement = null;
        short? maximumScoreObjectId = null;
        short? maximumScoreAction = null;
        MotiveAdvertisement[]? maximumScoreMotives = null;
        float? maximumAbsoluteMotiveDelta = null;
        short? maximumDeltaObjectId = null;
        short? maximumDeltaAction = null;
        MotiveAdvertisement[]? maximumDeltaMotives = null;
        int? maximumRawAdvertisement = null;
        short? maximumRawAdvertisementObjectId = null;
        short? maximumRawAdvertisementAction = null;
        bool forced = context.World.AutonomyForced ?? false;
        bool gatePassed = false;
        PrimitiveResult Finish(PrimitiveResult result, short? chosenObject = null, short? action = null)
        {
            if (captureDiagnostics)
                world.AutonomyAttemptTrace.Add(new AutonomyAttemptDiagnostic(person.Id, forced, gatePassed,
                    candidatesVisited, interactionRecords, passedRecords, zeroAdvertisementRecords, belowThresholdRecords,
                    scoredRecords, maximumScore, maximumScoreBaseline, maximumScoreAdvertisement, maximumScoreObjectId,
                    maximumScoreAction, maximumScoreMotives, maximumAbsoluteMotiveDelta, maximumDeltaObjectId,
                    maximumDeltaAction, maximumDeltaMotives, maximumRawAdvertisement, maximumRawAdvertisementObjectId,
                    maximumRawAdvertisementAction, chosenObject, action));
            return result;
        }
        // Disabling free will suppresses autonomy for household humans, not pets or visitors.
        if (context.World.AutonomyForced == false && person.SelectionWord5CC == 0 &&
            (person[PersonData.Gender] & 6) == 0)
            return Finish(PrimitiveResult.False);
        var host = context.World.RequireAutonomyHost();
        var tuning = context.World.SimulatorTuning;
        var lot = host.AutonomyLotState();
        if (context.World.AutonomyForced is { } autonomyForced) lot = lot with { Forced = autonomyForced };

        forced = lot.Forced;
        if (!lot.Forced && !PassesGate(person, lot)) return Finish(PrimitiveResult.False);
        gatePassed = true;
        if (lot.Paused || (lot.LotKey == 0 && ReferenceEquals(lot.ActivePerson, person))) return Finish(PrimitiveResult.False);

        var visitor = person.SelectionWord5CC != 0;
        var householdPet = !visitor && PersonAgeCategory.IsPet(person);
        var hungryPet = householdPet && person[Motive.Hunger] < -40;
        bool LeaveLastServing(XObject bowl) => world.WalkOrder.Any(item =>
            item is XPerson other && other != person && other[PersonData.IsGhost] == 0 && PersonAgeCategory.IsPet(other) &&
            (other.CurrentActionRecord?.Owner == bowl ||
             other[PersonData.FamilyNumber] == person[PersonData.FamilyNumber] &&
             person[Motive.Hunger] > -70 && other[Motive.Hunger] <= -70));
        var needsLitter = householdPet && (person[PersonData.Gender] & 4) != 0 && person[Motive.Bladder] < -40;
        var needsRefill = !visitor && !householdPet && PersonAgeCategory.IsAdult(person[PersonData.PersonAge]) &&
            person[Motive.Hunger] > -70 && person[Motive.Energy] > -70 && person[Motive.Bladder] > -70 &&
            world.WalkOrder.Any(item => item is XPerson pet && pet.SelectionWord5CC == 0 &&
                PersonAgeCategory.IsPet(pet) && pet[PersonData.IsGhost] == 0 && pet[Motive.Hunger] < 0) &&
            !world.WalkOrder.Any(item => InteractionMenus.IsPetFoodBowl(item) && item.Attributes[3] > 0);
        bool UrgentPetTarget(XObject item) =>
            (hungryPet || needsRefill) && InteractionMenus.IsPetFoodBowl(item) ||
            needsLitter && item.TypeRecord?.Key == unchecked((int)0xbedd7b26);
        var state = context.World.EffectiveStateValue(person);
        var motives = AutonomyMotiveCatalog.All;
        var baseline = Baseline(world, person, motives);
        var threshold = visitor ? tuning.VisitorMinimum : tuning.FamilyMinimum;
        var count = context.World.ObjectTableEntries.Count;
        var inTransit = context.World.StateClass(state) == 2 || InTransitRange(state);
        var classFlag = count > 0 && InTransitRange(state) && person[PersonData.FamilyNumber] != lot.LotId && HasClassWithUses(person, count);
        var directsAutonomy = world.AutonomyHost?.DirectsAutonomy(person) == true;
        var facing = (lot.Rotation + (ushort)person.Id) & 3;
        if (context.World.StateClass(state) != 0 || directsAutonomy) facing = 0;

        var candidateRecords = new List<(XObject Candidate, float Distance, List<InteractionRecord> Records, List<short> TargetIds, List<bool> JoinFlags)>();
        var pendingGuards = new List<(ActionQueueSlot Action, List<InteractionRecord> Records, int Index)>();
        var pendingActions = new List<ActionQueueSlot>();
        var evaluatedCandidates = new HashSet<short>();
        for (var position = 1; position <= count; position++)
        {
            if (captureDiagnostics) candidatesVisited++;
            var rawCandidate = person.ObjectTableEntry((short)position);
            if (rawCandidate is null || rawCandidate.Definition[InteractionsField] == 0) continue;
            if (((context.World.ClockManager.FlagsAt(position) >> EligibleBit) & 1) == 0) continue;
            if (inTransit && rawCandidate.TypeRecord?.AutonomyAlternativeTypeFlag is 4 or 5) continue;
            if (ReferenceEquals(rawCandidate, person) && person[PersonData.Gender] < 2) continue;
            if (!ConsideredForScore(context.World, rawCandidate, classFlag)) continue;
            if (householdPet && InteractionMenus.IsPetFoodBowl(rawCandidate) &&
                rawCandidate.Attributes[3] == 1 && LeaveLastServing(rawCandidate)) continue;

            var distance = (float)GetDistanceToPrimitive.DistanceBetween(person, rawCandidate);
            if (!FacingAllows(facing, rawCandidate, distance, tuning) &&
                !UrgentPetTarget(rawCandidate)) continue;

            var candidate = ResolveInteractionLead(context.World, rawCandidate);
            if (!evaluatedCandidates.Add(candidate.Id)) continue;
            distance = (float)GetDistanceToPrimitive.DistanceBetween(person, candidate);

            var candidateType = candidate.TypeRecord is { ObjectType: > 0 } typeRec
                ? typeRec.ObjectType
                : candidate.Definition[(int)ObjdField.Type];
            if (candidateType == 7 && (person[PersonData.Gender] & 6) == 0) continue;

            List<InteractionRecord>? records = null;
            List<short>? targetIds = null;
            List<bool>? joinFlags = null;
            if (candidate.TypeRecord?.Interactions is { } interactionTable)
            {
                var personGender = person[PersonData.Gender];
                var isChild = person[PersonData.PersonAge] is > 0 and <= 17 && (personGender & 6) == 0;
                var isDog = (personGender & 2) != 0;
                var isCat = (personGender & 4) != 0;
                var isVisitor = person.SelectionWord5CC != 0;
                var isGreeted = person[PersonData.GreetStatus] != 0;
                var stateClass = context.World.StateClass(state);
                var inTransitState = InTransitRange(state);

                foreach (var interaction in interactionTable.Interactions)
                {
                    var autonomyThreshold = unchecked((short)interaction.AutonomyThreshold);
                    if (autonomyThreshold <= 0) continue;

                    if (inTransitState && candidate[ObjectData.Category] is 4 or 7)
                    {
                        if (!context.World.HasVisitorInventoryEntry(person)) continue;
                        if (isDog && (interaction.Flags & 0x400) == 0) continue;
                        if (isCat && (interaction.Flags & 0x200) == 0) continue;
                    }
                    else
                    {
                        if (isDog && (interaction.Flags & 0x400) == 0) continue;
                        if (isCat && (interaction.Flags & 0x200) == 0) continue;
                        if (isChild)
                        {
                            if ((interaction.Flags & 0x10) != 0) continue;
                        }
                        else if (!isDog && !isCat && (interaction.Flags & 0x40) != 0)
                        {
                            continue;
                        }
                        if (person[PersonData.AutonomyLevel] < autonomyThreshold) continue;
                        if ((interaction.Flags & 0x80) != 0) continue;
                        if ((stateClass == 1 || (interaction.Flags & 0x20) == 0) &&
                            isVisitor && (interaction.Flags & 1) == 0)
                            continue;
                        if (stateClass == 1 && isVisitor && (isDog || isCat) && !isGreeted &&
                            candidate[RoomKeyField] != 0)
                            continue;
                    }

                    records ??= [];
                    targetIds ??= [];
                    joinFlags ??= [];
                    var action = new ActionQueueSlot
                    {
                        Person = person,
                        Owner = candidate,
                        Secondary = candidate,
                        RawDword10 = interaction.TtaIndex,
                    };
                    var recordIndex = records.Count;
                    var record = InteractionRecord.FromTtab(interaction, passed: false);
                    if (candidate[RoomKeyField] != person[RoomKeyField])
                        record.Advertisement[13] = record.Advertisement[13] with { Scale = unchecked((short)-record.Advertisement[13].Base) };
                    records.Add(record);
                    targetIds.Add(candidate.Id);
                    joinFlags.Add(false);
                    pendingGuards.Add((action, records, recordIndex));
                    pendingActions.Add(action);
                }
            }

            if (candidate is XPerson targetPerson && !ReferenceEquals(targetPerson, person) &&
                targetPerson.CurrentActionRecord is { Owner: { } activeOwner } currentAction)
            {
                var joinOwner = ResolveInteractionLead(context.World, activeOwner);
                var joinInteractions = context.World.EffectiveInteractions(joinOwner)?.Interactions;
                var activeInteraction = joinInteractions?.FirstOrDefault(entry => entry.TtaIndex == currentAction.RawDword10);
                if (activeInteraction is not null && (activeInteraction.Flags & 2) != 0)
                {
                    var joinInteraction = activeInteraction.JoiningIndex != -1
                        ? joinInteractions!.FirstOrDefault(entry => entry.TtaIndex == activeInteraction.JoiningIndex)
                        : null;
                    if (joinInteraction is not null)
                    {
                        records ??= [];
                        targetIds ??= [];
                        joinFlags ??= [];
                        var joinAction = new ActionQueueSlot
                        {
                            RecordKind = 1,
                            Person = person,
                            Owner = joinOwner,
                            Secondary = currentAction.Secondary ?? joinOwner,
                            RawDword10 = joinInteraction.TtaIndex,
                            Threshold = 50,
                            ActionTree = joinInteraction.ActionTree,
                            Attenuation = context.World.InteractionAttenuation(person, joinInteraction),
                            Flags = (joinInteraction.Flags & 0x100) != 0 ? 1 : 0,
                        };
                        var recordIndex = records.Count;
                        var record = InteractionRecord.FromTtab(joinInteraction, passed: false);
                        if (joinOwner[RoomKeyField] != person[RoomKeyField])
                            record.Advertisement[13] = record.Advertisement[13] with { Scale = unchecked((short)-record.Advertisement[13].Base) };
                        records.Add(record);
                        targetIds.Add(joinOwner.Id);
                        joinFlags.Add(true);
                        pendingGuards.Add((joinAction, records, recordIndex));
                        pendingActions.Add(joinAction);
                    }
                }
            }

            if (records is not null)
                candidateRecords.Add((candidate, distance, records, targetIds!, joinFlags!));
        }

        if (pendingGuards.Count != 0)
        {
            InteractionTestEvaluator.Evaluate(world, person, pendingActions, autonomy: true);
            foreach (var (action, records, index) in pendingGuards)
                records[index] = records[index] with
                {
                    Passed = (action.Flags & InteractionTestEvaluator.Passed) != 0,
                    Advertisement = action.EvaluatedAdvertisements ?? records[index].Advertisement,
                };
        }

        var scored = new List<ScoredInteraction>();
        ScoredInteraction? urgent = null;
        var nearest = float.PositiveInfinity;
        List<AutonomyCandidateSnapshot>? directorCandidates = directsAutonomy ? [] : null;
        foreach (var (candidate, distance, records, targetIds, joinFlags) in candidateRecords)
        {
            for (var recordIndex = 0; recordIndex < records.Count; recordIndex++)
            {
                var record = records[recordIndex];
                var targetObjectId = targetIds[recordIndex];
                var isJoin = joinFlags[recordIndex];
                if (captureDiagnostics) interactionRecords++;
                if (!record.Passed) continue;
                if (captureDiagnostics) passedRecords++;
                var weight = One / (Attenuation(record, tuning, visitor) * distance + One);
                if (captureDiagnostics)
                {
                    var rawAdvertisement = 0;
                    foreach (var motive in motives)
                    {
                        var entry = record.Advertisement[motive];
                        rawAdvertisement = Math.Max(rawAdvertisement,
                            Math.Max(Math.Abs((int)entry.Base), Math.Abs((int)entry.Scale)));
                    }
                    if (maximumRawAdvertisement is null || rawAdvertisement > maximumRawAdvertisement.Value)
                    {
                        maximumRawAdvertisement = rawAdvertisement;
                        maximumRawAdvertisementObjectId = targetObjectId;
                        maximumRawAdvertisementAction = record.Action;
                    }
                }
                if (!HasAnyAdvertisement(record.Advertisement))
                {
                    if (captureDiagnostics) zeroAdvertisementRecords++;
                    continue;
                }
                if (hungryPet && InteractionMenus.IsPetFoodBowl(candidate))
                {
                    // The cheap and premium bowls scale relief by inverse loyalty and playfulness respectively.
                    ref var food = ref record.Advertisement[(int)Motive.Hunger];
                    if (food is { Kind: 2 or 7, Scale: > 0 })
                        food = food with { Kind = 0 };
                }
                var advertised = AdvertisementMean(world, person, motives, record.Advertisement);
                if (advertised == 0 && !directsAutonomy)
                {
                    if (captureDiagnostics) zeroAdvertisementRecords++;
                    continue;
                }
                if (advertised == 0 && captureDiagnostics)
                    zeroAdvertisementRecords++;

                var vanillaScore = advertised == 0 ? 0f : (advertised - baseline) * weight;
                var score = vanillaScore;
                var targetObject = world.ObjectById(targetObjectId) ?? candidate;
                var interactionName = "";
                var blockedByHost = false;
                if (world.AutonomyHost is { } autonomyHost)
                {
                    interactionName = world.EffectiveInteractions(targetObject)?.Interactions
                        .FirstOrDefault(entry => entry.TtaIndex == record.Action)?.Name ?? "";
                    if (!directsAutonomy)
                    {
                        score = autonomyHost.ScoreAutonomy(person, targetObject, record.Action, interactionName, score);
                        if (score <= 0f) continue;
                    }
                    else
                    {
                        var probeInput = score > 0f ? score : 1f;
                        var probed = autonomyHost.ScoreAutonomy(person, targetObject, record.Action, interactionName, probeInput);
                        if (probed <= 0f)
                        {
                            blockedByHost = true;
                            score = 0f;
                        }
                        else if (score > 0f)
                        {
                            score = probed;
                        }
                        else
                        {
                            score = (probed / probeInput) * Math.Max(0.01f, vanillaScore + 1f) - 1f;
                        }
                    }
                }

                directorCandidates?.Add(new AutonomyCandidateSnapshot(
                    targetObject,
                    record.Action,
                    interactionName,
                    distance,
                    vanillaScore,
                    score,
                    record.AutoFirst,
                    isJoin,
                    blockedByHost,
                    EvaluateMotiveDeltas(person, record.Advertisement)));

                if (needsRefill && record.Action == 0 && InteractionMenus.IsPetFoodBowl(candidate) && !blockedByHost)
                    score = Math.Max(score, 1f);
                if (advertised == 0 || score <= 0f)
                    continue;

                if (captureDiagnostics)
                {
                    var absoluteMotiveDelta = Math.Abs(advertised - baseline);
                    if (maximumAbsoluteMotiveDelta is null || absoluteMotiveDelta > maximumAbsoluteMotiveDelta.Value)
                    {
                        maximumAbsoluteMotiveDelta = absoluteMotiveDelta;
                        maximumDeltaObjectId = targetObjectId;
                        maximumDeltaAction = record.Action;
                        maximumDeltaMotives = record.Advertisement;
                    }
                    if (maximumScore is null || score > maximumScore.Value)
                    {
                        maximumScore = score;
                        maximumScoreBaseline = baseline;
                        maximumScoreAdvertisement = advertised;
                        maximumScoreObjectId = targetObjectId;
                        maximumScoreAction = record.Action;
                        maximumScoreMotives = record.Advertisement;
                    }
                }
                if (UrgentPetTarget(candidate) && (!needsRefill || record.Action == 0) && distance < nearest)
                {
                    urgent = new ScoredInteraction(targetObjectId, record.Action, score, true, scored.Count);
                    nearest = distance;
                }
                if (threshold <= score)
                {
                    if (captureDiagnostics) scoredRecords++;
                    scored.Add(new ScoredInteraction(targetObjectId, record.Action, score, record.AutoFirst, scored.Count));
                }
                else if (captureDiagnostics) belowThresholdRecords++;
            }
        }

        if (urgent is { } care)
        {
            person.InteractionActionWord72 = care.Action;
            context.Frame.StackObject = care.Candidate;
            return Finish(PrimitiveResult.True, care.Candidate, care.Action);
        }

        if (directorCandidates is { Count: > 0 } && world.AutonomyHost is { } directorHost)
        {
            var seed = context.World.NextRandom();
            var directorChoice = directorHost.SelectAutonomyCandidate(
                new AutonomySelectionContext(person, baseline, threshold, seed),
                directorCandidates);
            if (directorChoice is { } selectedIdx)
            {
                if (selectedIdx < 0 || selectedIdx >= directorCandidates.Count)
                    return Finish(PrimitiveResult.False);
                var picked = directorCandidates[selectedIdx];
                if (picked.BlockedByHost)
                    return Finish(PrimitiveResult.False);
                person.InteractionActionWord72 = picked.ActionIndex;
                context.Frame.StackObject = picked.Target.Id;
                return Finish(PrimitiveResult.True, picked.Target.Id, picked.ActionIndex);
            }
        }

        if (scored.Count == 0) return Finish(PrimitiveResult.False);
        scored.Sort(static (a, b) =>
        {
            var cmp = b.Score.CompareTo(a.Score);
            return cmp != 0 ? cmp : a.Order.CompareTo(b.Order);
        });
        var top = scored[0];

        var pool = Math.Max(1, tuning.RandomSelectionCount - person[PersonData.LogicSkill] / 2000);
        var random = (person.SelectionWord5CC == 0 && !top.AutoFirst) || context.World.StateClass(state) != 1;
        var chosenIndex = random ? (int)(context.World.NextRandom() % (uint)Math.Min(scored.Count, pool)) : 0;
        if (chosenIndex >= scored.Count) return Finish(PrimitiveResult.False);
        var chosen = scored[chosenIndex];
        if (person[PersonData.Sitting] != 0 && chosen.Score < tuning.SittingMinimum) return Finish(PrimitiveResult.False);

        person.InteractionActionWord72 = chosen.Action;
        context.Frame.StackObject = chosen.Candidate;
        return Finish(PrimitiveResult.True, chosen.Candidate, chosen.Action);
    }

    internal static XObject ResolveInteractionLead(SimulationWorld world, XObject candidate) =>
        InteractionMenus.Target(world, candidate);

    private static bool PassesGate(XPerson person, AutonomyLot lot) =>
        person.SelectionWord5CC == 0
            ? (person[PersonData.Gender] & 6) != 0 && !lot.FlagB
            : lot.LotKey != person[PersonData.FamilyNumber] || person[PersonData.Gender] > 1;

    private static bool ConsideredForScore(SimulationWorld world, XObject candidate, bool classFlag)
    {
        if (candidate[ObjectData.LockoutCount] >= 1) return false;
        if (!classFlag) return true;
        var key = candidate[RoomKeyField];
        if (key == -5 || !world.HasRoomRecord(key) || world.RoomIsOutside(key)) return true;
        return candidate[ObjectData.Category] is not (5 or 6 or 7);
    }

    private static bool HasClassWithUses(XPerson person, int count)
    {
        for (var position = 1; position <= count; position++)
        {
            var item = person.ObjectTableEntry((short)position);
            if (item is not null && item[ObjectData.Category] == ClassWithUsesRoom) return true;
        }
        return false;
    }

    private static bool FacingAllows(int facing, XObject candidate, float distance, FindBestInteractionTuning tuning) => facing switch
    {
        0 => true,
        1 => distance <= tuning.FacingDistanceLimit,
        2 => (candidate.RequestKey & 1) == 0,
        _ => (candidate.RequestKey & 1) != 0,
    };

    private static float Attenuation(InteractionRecord record, FindBestInteractionTuning tuning, bool visitor) => record.AttenuationCode switch
    {
        0 => record.CustomAttenuation,
        1 => 0f,
        2 => visitor ? tuning.VisitorLowAttenuation : tuning.FamilyLowAttenuation,
        3 => visitor ? tuning.VisitorModerateAttenuation : tuning.FamilyModerateAttenuation,
        4 => visitor ? tuning.VisitorHighAttenuation : tuning.FamilyHighAttenuation,
        _ => tuning.FallbackAttenuation,
    };

    private static float Baseline(SimulationWorld world, XPerson person, IReadOnlyList<short> motives)
    {
        var sum = 0f;
        foreach (var motive in motives) sum += AutonomyMotiveCatalog.EvaluateCurve(world.PersonMotiveDecayTuning, person, motive, person.Motives[motive]);
        return motives.Count == 0 ? 0 : sum / motives.Count;
    }

    public static float EvaluateMotiveDelta(XPerson person, MotiveAdvertisement entry)
    {
        ArgumentNullException.ThrowIfNull(person);
        if (entry.Kind == 0)
            return entry.Scale + entry.Base;
        if (entry.Kind is < 1 or > 22)
            return entry.Base;
        var (field, invert) = Personality(entry.Kind);
        var value = field >= 0 && field < person.PersonData.Length ? (int)person.PersonData[field] : 0;
        if (invert) value = InvertedPersonality - value;
        return entry.Scale * value * PersonalityScale + entry.Base;
    }

    public static float[] EvaluateMotiveDeltas(XPerson person, IReadOnlyList<MotiveAdvertisement> advertisement)
    {
        ArgumentNullException.ThrowIfNull(person);
        ArgumentNullException.ThrowIfNull(advertisement);
        var deltas = new float[16];
        var count = Math.Min(16, advertisement.Count);
        for (var i = 0; i < count; i++)
            deltas[i] = EvaluateMotiveDelta(person, advertisement[i]);
        return deltas;
    }

    private static bool HasAnyAdvertisement(MotiveAdvertisement[] advertisement)
    {
        for (var i = 0; i < advertisement.Length; i++)
        {
            if (advertisement[i].Base != 0 || advertisement[i].Scale != 0)
                return true;
        }
        return false;
    }

    private static float AdvertisementMean(SimulationWorld world, XPerson person, IReadOnlyList<short> motives, MotiveAdvertisement[] advertisement)
    {
        var sum = 0f;
        foreach (var motive in motives)
        {
            var entry = advertisement[motive];
            float change;
            if (entry.Kind == 0)
            {
                change = entry.Scale + entry.Base;
            }
            else
            {
                var (field, invert) = Personality(entry.Kind);
                var value = (int)person.PersonData[field];
                if (invert) value = InvertedPersonality - value;
                change = entry.Scale * value * PersonalityScale + entry.Base;
            }
            sum += AutonomyMotiveCatalog.EvaluateCurve(world.PersonMotiveDecayTuning, person, motive, change * AdvertisementScale + person.Motives[motive]);
        }
        return motives.Count == 0 ? 0 : sum / motives.Count;
    }

    private static (int Field, bool Invert) Personality(short kind) => kind switch
    {
        1 => (2, false),
        2 => (2, true),
        3 => (3, false),
        4 => (3, true),
        5 => (4, false),
        6 => (4, true),
        7 => (5, false),
        8 => (5, true),
        9 => (6, false),
        10 => (6, true),
        11 => (7, false),
        12 => (7, true),
        13 => (9, false),
        14 => (10, false),
        15 => (11, false),
        16 => (12, false),
        17 => (55, false),
        18 => (55, false),
        19 => (15, false),
        20 => (55, false),
        21 => (17, false),
        22 => (18, false),
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "FUN_004214d4 only has personality table rows for kinds 1 through 22."),
    };

    private static bool InTransitRange(short state) => state > 0x27 && state < 0x32;

    private static XPerson Person(in TreeContext context) =>
        context.Me as XPerson ?? throw new InvalidOperationException($"Object {context.Me.Id} is not a person; FUN_0045cd1f runs for persons only.");

    private readonly record struct ScoredInteraction(short Candidate, short Action, float Score, bool AutoFirst, int Order);
}
