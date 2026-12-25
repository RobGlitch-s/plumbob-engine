using System.Text.Json;
using SimsNative.Plugins;

namespace Local.Generations;

public sealed partial class GenerationsPlugin
{
    private const int SnackCost = 5;
    private const int FriendlyHug = 102;
    private const int TalkAboutInterests = 106;
    private sealed record FamilyOption(string Id, string Label, PluginSimProfile Actor, PluginSimProfile Child,
        PluginInteraction Interaction, PluginObject? Request = null);
    private sealed record FamilyAction(uint Actor, uint Child, int Sequence, string Id, int Ticks = 0);
    private readonly List<FamilyAction> familyActions = [];
    private bool familyLoaded;

    private static string Allowance(uint child) => $"allowance-{child:X8}";
    private static string FamilyQueue(uint actor) => $"family-actions-{actor:X8}";

    private IEnumerable<PluginMenuEntry> FamilyMenu(short simId, PluginObject target) =>
        FamilyOptions(simId, target).Select(option => new PluginMenuEntry(option.Id, option.Id switch
        {
            "f-snack" => option.Label,
            "f-day" when EnglishMenus => "Ask.../About Day",
            "f-tale" when EnglishMenus => "Ask.../For Story",
            "f-hug" when EnglishMenus => "Ask.../For Hug",
            "f-juggle" when EnglishMenus => "Ask.../For Juggling Lesson",
            _ => $"{Words.Family}.../{option.Label}"
        }));

    private IEnumerable<FamilyOption> FamilyOptions(short simId, PluginObject target)
    {
        if (simId == target.ObjectId || !target.IsPerson && !target.Name.StartsWith("Fridge - ", StringComparison.OrdinalIgnoreCase))
            yield break;
        var lot = context.Simulation;
        if (lot.House <= 0 || lot.SimlessBuildMode || lot.AwayLot) yield break;
        var sims = lot.AllSims;
        var actor = sims.FirstOrDefault(sim => sim.ObjectId == simId);
        if (actor is not { Household: true, Child: var asking, Dog: false, Cat: false, Asleep: false, AtWorkOrSchool: false })
            yield break;
        if (context.Values.Count >= 256 && !context.Values.ContainsKey(FamilyQueue(actor.Guid))) yield break;
        var words = FamilyWords.For(context.LanguageCode);
        if (!target.IsPerson)
        {
            if (asking && context.Values.ContainsKey(Allowance(actor.Guid)) &&
                !familyActions.Any(action => action.Child == actor.Guid && action.Id == "f-snack" && action.Ticks >= 0) &&
                lot.GetInteractions(simId, target.ObjectId).FirstOrDefault(item => !item.Global && item.Id == 1 &&
                    (item.EnglishName ?? item.Name).Equals("Have A Snack", StringComparison.OrdinalIgnoreCase)) is { } snack)
                yield return new("f-snack", words.Snack, actor, actor, snack);
            yield break;
        }
        var partner = sims.FirstOrDefault(sim => sim.ObjectId == target.ObjectId);
        if (partner is not { Household: true, Dog: false, Cat: false, Asleep: false, AtWorkOrSchool: false } ||
            partner.Child == asking) yield break;
        var child = asking ? actor : partner;
        var elder = asking ? partner : actor;
        if (dying.ContainsKey(elder.Guid) ||
            PeopleStore.Read(context.NeighborhoodValues).GetValueOrDefault(elder.Guid) is not { Elder: true, Dead: false })
            yield break;
        if (asking)
        {
            var kid = lot.Objects.FirstOrDefault(item => item.ObjectId == simId);
            if (kid is null) yield break;
            foreach (var (menu, choice, _, _) in Activities(elder.ObjectId, kid))
            {
                var label = menu.Id switch { "tale" => words.Story, "hug" => words.Hug, _ => words.Juggle };
                yield return new("f-" + menu.Id, label, elder, child, choice, kid);
            }
            yield break;
        }

        var choices = lot.GetInteractions(simId, target.ObjectId);
        PluginInteraction? Choice(int id) => choices.FirstOrDefault(item => !item.Global && item.Id == id);
        if (Choice(NiceHug) is { } measure)
            yield return new("f-height", words.Height, elder, child, measure);
        if (Choice(FriendlyHug) is { } tidy && (child.Career?.StartHour is not int school ||
            lot.Hours != (school + 23) % 24 && lot.Hours != school))
            yield return new("f-collar", words.Collar, elder, child, tidy);
        if (Choice(TalkAboutInterests) is { } talk)
            yield return new("f-day", words.Day, elder, child, talk);
        if (Choice(NiceHug) is { } give && lot.HouseholdFunds >= 2 * SnackCost && context.Values.Count < 255 &&
            !context.Values.ContainsKey(Allowance(child.Guid)) &&
            !familyActions.Any(action => action.Child == child.Guid && action.Id == "f-allowance" && action.Ticks >= 0))
            yield return new("f-allowance", words.Money + " (§5)", elder, child, give);
    }

    private void FamilyChoose(short simId, PluginObject target, string entryId)
    {
        var option = FamilyOptions(simId, target).FirstOrDefault(item => item.Id == entryId);
        if (option is null) return;
        if (option.Request is { } child)
        {
            OnMenuEntry(option.Actor.ObjectId, child, entryId[2..]);
            return;
        }
        var lot = context.Simulation;
        if (lot.QueueNamedInteraction(simId, target.ObjectId, option.Interaction, option.Label) is not { } sequence) return;
        RestoreFamily(lot.AllSims);
        var action = new FamilyAction(option.Actor.Guid, option.Child.Guid, sequence, entryId);
        familyActions.Add(action);
        SaveFamily(option.Actor.Guid);
        BindFamily(simId, option.Child.ObjectId, action);
    }

    private void BindFamily(short actor, short child, FamilyAction action)
    {
        if (action.Id is "f-snack" or "f-day") return;
        var scene = action.Id switch
        {
            "f-height" => "measure-up",
            "f-collar" => "neat-collar",
            "f-allowance" => "pocket-money",
            _ => null
        };
        if (scene is not null && context.Simulation.BindSocialScene(actor, child, action.Sequence, scene)) return;
        const string resource = "downloads/local.generations/local.generations.bcf";
        var (lead, follow) = action.Id switch
        {
            "f-collar" => ("gen-neaten-collar", "gen-collar-squirm"),
            "f-allowance" => ("gen-pocket-money", "gen-save-for-later"),
            _ => ("gen-measure-up", "gen-sneak-higher")
        };
        foreach (var (source, suffix) in new[] { ("tent", ""), ("good", "-low") })
        {
            context.BindSocialGesture(actor, child, action.Sequence, false, "a2c-hugger-" + source, resource, lead + suffix);
            context.BindSocialGesture(actor, child, action.Sequence, true, "c2a-huggee-" + source, resource, follow + suffix);
        }
    }

    private void FamilyReset()
    {
        familyLoaded = false;
        familyActions.Clear();
    }

    private void SaveFamily(uint actor)
    {
        var key = FamilyQueue(actor);
        var records = familyActions.Where(action => action.Actor == actor).ToArray();
        if (records.Length > 0) context.Values[key] = JsonSerializer.Serialize(records);
        else context.Values.Remove(key);
    }

    private void RestoreFamily(IReadOnlyList<PluginSimProfile> sims)
    {
        if (familyLoaded) return;
        familyLoaded = true;
        foreach (var actor in sims)
        {
            if (!actor.Household || !context.Values.TryGetValue(FamilyQueue(actor.Guid), out var json)) continue;
            FamilyAction[] pending;
            try { pending = JsonSerializer.Deserialize<FamilyAction[]>(json) ?? []; }
            catch (JsonException) { context.Values.Remove(FamilyQueue(actor.Guid)); continue; }
            foreach (var action in pending)
            {
                if (action.Actor != actor.Guid || sims.FirstOrDefault(sim => sim.Guid == action.Child) is not { Child: true } child) continue;
                familyActions.Add(action);
                BindFamily(actor.ObjectId, child.ObjectId, action);
            }
        }
    }

    private void FamilyTick(IPluginSimulation lot, List<PluginSimProfile> sims)
    {
        RestoreFamily(sims);
        foreach (var sim in sims)
        {
            if (sim.Child && lot.HouseholdFunds >= SnackCost) continue;
            var key = Allowance(sim.Guid);
            if (context.Values.ContainsKey(key) && lot.TryPay(SnackCost)) context.Values.Remove(key);
        }
        if (familyActions.Count == 0) return;
        var actors = lot.HouseholdSims;
        for (var index = familyActions.Count - 1; index >= 0; index--)
        {
            var action = familyActions[index];
            var actor = sims.FirstOrDefault(sim => sim.Guid == action.Actor);
            var child = sims.FirstOrDefault(sim => sim.Guid == action.Child);
            if (actor is null || child is not { Child: true } || dying.ContainsKey(action.Actor) ||
                actor.CurrentAction?.Sequence != action.Sequence && !actor.ActionQueue.Any(item => item.Sequence == action.Sequence))
            {
                familyActions.RemoveAt(index);
                SaveFamily(action.Actor);
                continue;
            }
            if (action.Ticks < 0 || actor.CurrentAction?.Sequence != action.Sequence) continue;
            var performer = actors.FirstOrDefault(sim => sim.ObjectId == actor.ObjectId);
            var follow = actors.FirstOrDefault(sim => sim.ObjectId == child.ObjectId)?.Animation;
            if (performer?.Animation is not { } lead || follow is null) continue;
            var ticks = FamilyBeat(lot, actor, child, action, lead, follow, performer.AnimationPhase);
            if (ticks == action.Ticks) continue;
            familyActions[index] = action with { Ticks = ticks };
            SaveFamily(action.Actor);
        }
    }

    private int FamilyBeat(IPluginSimulation lot, PluginSimProfile actor, PluginSimProfile child, FamilyAction action,
        string lead, string follow, float phase)
    {
        (lead, follow) = (SourceClip(lead), SourceClip(follow));
        var elderId = actor.ObjectId;
        var childId = child.ObjectId;
        var money = Allowance(child.Guid);
        if (action.Id == "f-snack")
        {
            if (lead != "c2o-fridge-close") return action.Ticks;
            if (context.Values.ContainsKey(money) && lot.TryPay(SnackCost))
            {
                context.Values.Remove(money);
                lot.ChangeMotive(childId, Fun, 10);
                lot.TryShowSimBalloon(childId, PluginBalloonStyle.Thought, spriteId: cookieIcon, durationTicks: 54);
            }
            return -1;
        }
        if (action.Id == "f-day")
        {
            if (action.Ticks == 0)
            {
                if (!lead.StartsWith("a2c-talk-", StringComparison.Ordinal) || !follow.StartsWith("c2a-listen-", StringComparison.Ordinal)) return 0;
                lot.TryShowSimBalloon(elderId, PluginBalloonStyle.Speech, spriteId: schoolBus, durationTicks: 72);
                return EvaluationInterval;
            }
            if (!lead.StartsWith("a2c-listen-", StringComparison.Ordinal) || !follow.StartsWith("c2a-talk-", StringComparison.Ordinal))
                return action.Ticks;
            var rough = child.Career?.JobPerformance < 0 || lot.GetMotive(childId, Fun) < 0;
            lot.TryShowSimBalloon(childId, PluginBalloonStyle.Speech, spriteId: rough ? schoolBus : IdeaSprite,
                crossedOut: rough, durationTicks: 75);
            lot.ChangeMotive(childId, rough ? Comfort : Fun, rough ? 16 : 12);
            lot.ChangeMotive(elderId, Social, 12);
            return -1;
        }

        var kneeling = lead == "a2c-hugger-good" && follow == "c2a-huggee-good";
        if (!kneeling && !(lead == "a2c-hugger-tent" && follow == "c2a-huggee-tent")) return action.Ticks;
        if (action.Ticks == 0)
        {
            var icon = action.Id switch { "f-allowance" => pocketMoneyIcon, "f-collar" => shirtIcon, _ => rulerIcon };
            lot.TryShowSimBalloon(elderId, PluginBalloonStyle.Speech, spriteId: icon, durationTicks: kneeling ? 78 : 48);
        }
        var contact = action.Id switch { "f-allowance" => .50f, "f-collar" => .56f, _ => .65f };
        if (phase >= 0 ? phase < contact : action.Ticks < (kneeling ? 90 : 60))
            return action.Ticks + EvaluationInterval;
        switch (action.Id)
        {
            case "f-allowance":
                if (context.Values.Count >= 256 || context.Values.ContainsKey(money) ||
                    lot.HouseholdFunds < 2 * SnackCost || !lot.TryCharge(SnackCost)) return -1;
                context.Values[money] = "5";
                lot.TryShowSimBalloon(childId, PluginBalloonStyle.Thought, spriteId: cookieIcon, durationTicks: 60);
                break;
            case "f-height":
                lot.ChangeMotive(childId, Fun, 14);
                lot.ChangeMotive(elderId, Fun, 10);
                break;
            case "f-collar":
                lot.ChangeMotive(childId, Comfort, 12);
                lot.ChangeMotive(elderId, Social, 8);
                break;
        }
        return -1;
    }
}
