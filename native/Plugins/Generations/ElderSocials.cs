using SimsNative.Plugins;

namespace Local.Generations;

public sealed partial class GenerationsPlugin
{
    private bool EnglishMenus => Words == configuration.Text["1"];
    private const int TellJoke = 104;
    private const int NiceHug = 57;
    private const int PerformTrick = 101;
    private const int Comfort = 6;
    private const int Social = 14;
    private const int Fun = 15;
    private const int IdeaSprite = 503;
    private const int FishbowlSprite = 432;
    private sealed record Visit(uint Elder, uint Child, int Sequence, string Activity, bool Told = false, bool Fishing = false, bool Rewarded = false, int StoryTicks = 0);
    private bool restoreGestures;
    private bool nextFishing = true;
    private readonly List<Visit> visits = [];

    private IEnumerable<(PluginMenuEntry Menu, PluginInteraction Interaction, string Label, uint Actor)> Activities(short simId, PluginObject target)
    {
        if (!target.IsPerson || simId == target.ObjectId) yield break;
        var lot = context.Simulation;
        if (lot.AwayLot || lot.SimlessBuildMode || lot.House <= 0) yield break;
        var sims = lot.AllSims;
        var actor = sims.FirstOrDefault(sim => sim.ObjectId == simId);
        var child = sims.FirstOrDefault(sim => sim.ObjectId == target.ObjectId);
        if (actor is not { Household: true, Child: false, AtWorkOrSchool: false, Asleep: false } ||
            child is not { Household: true, Child: true, Dog: false, Cat: false, AtWorkOrSchool: false, Asleep: false } ||
            dying.ContainsKey(actor.Guid) || PeopleStore.Read(context.NeighborhoodValues).GetValueOrDefault(actor.Guid) is not { Elder: true, Dead: false })
            yield break;

        var offered = lot.GetInteractions(simId, target.ObjectId);
        var words = Words;
        foreach (var (index, id, label) in new[] { (TellJoke, "tale", words.Tale), (NiceHug, "hug", words.Hug), (PerformTrick, "juggle", words.Juggle) })
        {
            if (offered.FirstOrDefault(item => item.Id == index && !item.Global) is not { } choice) continue;
            var path = EnglishMenus ? id switch
            {
                "tale" => "Entertain.../Tall Tale",
                "hug" => "Hug.../Bear Hug",
                _ => "Teach.../Juggling"
            } : $"{words.Family}.../{label}";
            yield return (new PluginMenuEntry(id, path), choice, label, actor.Guid);
        }
    }

    public IEnumerable<PluginMenuEntry> GetMenuEntries(short simId, PluginObject target)
    {
        if (IsCrib(target.Guid)) return CribMenu(simId, target);
        if (context.Simulation.Cribs.FirstOrDefault(b => b.Child == simId || b.Child == target.ObjectId) is { } bed)
            return target.IsPerson && context.Simulation.Objects.FirstOrDefault(o => o.ObjectId == bed.Item) is { } item
                ? CribMenu(simId, item, target.ObjectId) : [];
        if (target.Guid == Trainer) return TrainerMenu(simId, target);
        if (IsNursery(target.Guid)) return NurseryMenu(simId, target);
        if (target.Guid is PlayMat or BlockWagon && ToyMenu(simId, target).ToArray() is { Length: > 0 } bats) return bats;
        if (target.IsPerson && target.ObjectId == simId && context.Simulation.CarriedToddlers.Any(pair => pair.Holder == simId))
            return ToddlerMenu(simId, target);
        if (target.IsPerson && context.Simulation.AllSims.Any(s => (s.ObjectId == simId || s.ObjectId == target.ObjectId) &&
            s.YouthStage == PluginYouthStage.Toddler))
            return ToddlerMenu(simId, target).Concat(StoryChoices(simId, target).Select(choice => choice.Option))
                .Take(16);
        if (Bookcase(target)) return StoryChoices(simId, target).Select(choice => choice.Option);
        return Activities(simId, target).Select(item => item.Menu)
            .Concat(TraditionMenu(simId, target).Select(item => item.Menu))
            .Concat(FamilyMenu(simId, target))
            .Take(target.IsPerson ? 16 : 8);
    }

    public void OnMenuEntry(short simId, PluginObject target, string entryId)
    {
        var lot = context.Simulation;
        if (entryId.StartsWith("f-", StringComparison.Ordinal)) { FamilyChoose(simId, target, entryId); return; }
        if (entryId.StartsWith("read-", StringComparison.Ordinal)) { ReadStory(simId, target, entryId); return; }
        if (ChooseToddler(simId, target, entryId)) return;
        foreach (var (menu, interaction, label, actor) in Activities(simId, target).Concat(TraditionMenu(simId, target)))
        {
            if (menu.Id != entryId) continue;
            if (lot.QueueNamedInteraction(simId, target.ObjectId, interaction, label) is { } sequence)
            {
                var visit = new Visit(actor, target.Guid, sequence, entryId, Fishing: nextFishing);
                if (entryId == "tale") nextFishing = !nextFishing;
                visits.Add(visit);
                BindGestures(simId, target.ObjectId, visit);
            }
            return;
        }
    }

    private static string? SceneOf(Visit visit) => visit.Activity switch
    {
        "tale" => visit.Fishing ? "big-catch" : "ghost-story",
        "dance" => "dance-lesson",
        "duet" => "family-dance",
        _ => null
    };

    private static string SourceClip(string name) => name.IndexOf('+') is > 0 and var mark ? name[..mark] : name;

    private void BindGestures(short actor, short child, Visit visit)
    {
        const string resource = "downloads/local.generations/local.generations.bcf";
        void Bind(string source, string clip, bool partner = false, bool additive = false) =>
            context.BindSocialGesture(actor, child, visit.Sequence, partner, source, resource, clip, additive);
        if (SceneOf(visit) is { } scene && context.Simulation.BindSocialScene(actor, child, visit.Sequence, scene)) return;
        switch (visit.Activity)
        {
            case "vows" or "serenade":
                var vows = visit.Activity == "vows";
                context.Simulation.BindSocialMotions(actor, child, visit.Sequence,
                    new("a2o-soc-kisser-handsface-accept", vows ? "a2a-marryer" : "a2o-serenade-kneel",
                        vows ? "vox_marry_I_do" : "vox_sing_serenade", vows ? 2333 : 1333),
                    new("a2o-soc-kissee-handsface-accept", vows ? "a2a-marryee" : "a2c-showoff-dancespazzy-reaction-good",
                        vows ? "vox_marry_I_do" : null, 4700));
                break;
            case "solo":
                foreach (var style in new[] { "swim", "handsup", "twist" })
                    Bind("a2o-dance-inplace-" + style + "loop", "gen-still-got-it", additive: true);
                break;
            case "dance" or "duet":
                void Dance(string source, string clip, bool partner)
                {
                    Bind(source, clip, partner);
                    Bind(source, clip + "-steps", partner, additive: true);
                }
                Dance("a2c-joker1-tell", "gen-dance-lead", false);
                var follow = visit.Activity == "dance" ? "gen-dance-first" : "gen-dance-together";
                foreach (var response in new[] { "listen", "respond-positive", "respond-negative" })
                    Dance("c2a-jokee1-" + response, follow, true);
                break;
            case "hug":
                Bind("a2c-hugger-good", "gen-two-pats", additive: true);
                Bind("a2c-hugger-tent", "gen-two-pats", additive: true);
                break;
            case "tale":
                if (!visit.Fishing) break;
                Bind("a2c-joker1-tell", "gen-gone-fishing");
                Bind("a2c-joker1-tell", "gen-story-settle", additive: true);
                Bind("c2a-jokee1-listen", "gen-wide-eyed", partner: true);
                Bind("c2a-jokee1-respond-positive", "gen-wide-eyed", partner: true);
                Bind("c2a-jokee1-respond-negative", "gen-wide-eyed-doubt", partner: true);
                break;
            case "juggle":
                Bind("c2o-enthralled2", "gen-little-copycat", partner: true);
                break;
        }
    }

    private void UpdateVisits(IPluginSimulation lot, List<PluginSimProfile> sims, Dictionary<uint, Person> people)
    {
        ObserveDances(lot, sims, people);
        if (visits.Count == 0) return;
        var actors = lot.HouseholdSims;
        for (var index = visits.Count - 1; index >= 0; index--)
        {
            var visit = visits[index];
            var elder = sims.FirstOrDefault(sim => sim.Guid == visit.Elder);
            var child = sims.FirstOrDefault(sim => sim.Guid == visit.Child);
            if (elder is null || child is null || dying.ContainsKey(visit.Elder) || dying.ContainsKey(visit.Child) ||
                child.Child != (visit.Activity is not ("solo" or "couple" or "recall" or "vows" or "serenade")))
            {
                visits.RemoveAt(index);
                continue;
            }
            if (restoreGestures) BindGestures(elder.ObjectId, child.ObjectId, visit);
            if (elder.CurrentAction?.Sequence != visit.Sequence)
            {
                if (!elder.ActionQueue.Any(action => action.Sequence == visit.Sequence)) visits.RemoveAt(index);
                continue;
            }

            if (visit.Rewarded) continue;
            var performer = actors.FirstOrDefault(sim => sim.ObjectId == elder.ObjectId);
            var reacting = actors.FirstOrDefault(sim => sim.ObjectId == child.ObjectId)?.Animation;
            if (performer?.Animation is not { } acting || reacting is null) continue;
            var staged = acting.Contains('+');
            (acting, reacting) = (SourceClip(acting), SourceClip(reacting));
            if (visit.Activity == "tale" && !visit.Told && acting == "a2c-joker1-tell" &&
                (reacting == "c2a-jokee1-listen" || visit.StoryTicks > 0))
            {
                var reveal = staged ? visit.Fishing ? 200 : 120 : 60;
                if (visit.StoryTicks == 0)
                    lot.TryShowSimBalloon(elder.ObjectId, PluginBalloonStyle.Speech,
                        spriteId: visit.Fishing ? FishbowlSprite : ghost, durationTicks: reveal);
                var finish = performer.AnimationPhase >= 0
                    ? performer.AnimationPhase >= (visit.Fishing ? staged ? .66f : .60f : staged ? .48f : .54f)
                    : visit.StoryTicks >= reveal || !staged && reacting != "c2a-jokee1-listen";
                if (finish && visit.Fishing)
                    lot.TryShowSimBalloon(elder.ObjectId, PluginBalloonStyle.Speech, spriteId: bigFish, durationTicks: 54);
                visits[index] = visit = visit with { StoryTicks = visit.StoryTicks + EvaluationInterval, Told = finish };
            }
            switch (visit.Activity)
            {
                case "hug" when acting is "a2c-hugger-good" or "a2c-hugger-tent" &&
                                 reacting is "c2a-huggee-good" or "c2a-huggee-tent":
                    if (performer.AnimationPhase is >= 0 and < .41f) continue;
                    lot.ChangeMotive(child.ObjectId, Comfort, 18);
                    lot.ChangeMotive(elder.ObjectId, Comfort, 10);
                    break;
                case "tale" when reacting == "c2a-jokee1-respond-positive" && acting.StartsWith("a2c-joker", StringComparison.Ordinal):
                    lot.ChangeMotive(child.ObjectId, Fun, 20);
                    lot.ChangeMotive(elder.ObjectId, Social, 12);
                    break;
                case "juggle" when acting.Contains("-juggler-", StringComparison.Ordinal) && reacting.StartsWith("c2o-enthralled", StringComparison.Ordinal):
                    lot.PracticeCreativity(child.ObjectId, 25);
                    lot.TryShowSimBalloon(child.ObjectId, PluginBalloonStyle.Thought, spriteId: IdeaSprite);
                    break;
                default:
                    var next = TraditionBeat(lot, visit, elder, child, acting, reacting, people);
                    if (next == null) continue;
                    visits[index] = visit = next;
                    if (!next.Rewarded) continue;
                    break;
            }
            if (visit.Activity is not ("solo" or "recall"))
                SharedMemory(visit.Elder, visit.Child, visit.Activity == "tale" ? (visit.Fishing ? "fish" : "ghost") : visit.Activity);
            visits[index] = visit with { Rewarded = true };
        }
        restoreGestures = false;
    }
}
