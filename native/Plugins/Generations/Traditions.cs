using SimsNative.Plugins;

namespace Local.Generations;

public sealed partial class GenerationsPlugin
{
    private sealed record DanceWords(string Teach, string Together, string Recall)
    {
        public static DanceWords For(int language) => language switch
        {
            3 => new("Enseigner la danse familiale", "Danser en famille", "Tu te souviens ?"),
            4 => new("Familientanz beibringen", "Familientanz tanzen", "Weißt du noch?"),
            5 => new("Insegna il ballo di famiglia", "Balla il ballo di famiglia", "Ti ricordi?"),
            6 => new("Enseñar el baile familiar", "Bailar en familia", "¿Te acuerdas?"),
            7 => new("Familiedans aanleren", "De familiedans doen", "Weet je nog?"),
            8 => new("Lær familiedansen fra dig", "Dans familiedansen", "Kan du huske?"),
            9 => new("Lär ut familjedansen", "Dansa familjedansen", "Minns du?"),
            10 => new("Lær bort familiedansen", "Dans familiedansen", "Husker du?"),
            11 => new("Opeta perhetanssi", "Tanssi perhetanssi", "Muistatko?"),
            14 => new("Ensinar a dança da família", "Dançar em família", "Você se lembra?"),
            _ => new("Teach Dance", "Dance Together", "Reminisce")
        };
    }

    private IEnumerable<(PluginMenuEntry Menu, PluginInteraction Interaction, string Label, uint Actor)> TraditionMenu(short simId, PluginObject target)
    {
        var lot = context.Simulation;
        if (simId == target.ObjectId || lot.AwayLot || lot.SimlessBuildMode || lot.House <= 0 ||
            !target.IsPerson)
            yield break;
        var sims = lot.AllSims;
        var actor = sims.FirstOrDefault(sim => sim.ObjectId == simId);
        if (actor is not { Household: true, Child: false, Dog: false, Cat: false, AtWorkOrSchool: false, Asleep: false } ||
            dying.ContainsKey(actor.Guid)) yield break;
        var people = PeopleStore.Read(context.NeighborhoodValues);
        if (people.GetValueOrDefault(actor.Guid) is not { Dead: false } person)
            yield break;
        var text = DanceWords.For(context.LanguageCode);
        var other = sims.FirstOrDefault(sim => sim.ObjectId == target.ObjectId);
        if (other is not { Household: true, Dog: false, Cat: false, AtWorkOrSchool: false, Asleep: false } ||
            dying.ContainsKey(other.Guid)) yield break;
        var choices = lot.GetInteractions(simId, target.ObjectId);
        PluginInteraction? Choice(int id) => choices.FirstOrDefault(choice => !choice.Global && choice.Id == id);
        var family = Words.Family + ".../";
        if (other.Child)
        {
            if ((person.Elder || person.KnowsDance) && Choice(TellJoke) is { } lesson)
            {
                var learned = people.GetValueOrDefault(other.Guid)?.KnowsDance == true;
                var label = learned ? text.Together : text.Teach;
                var path = EnglishMenus ? (learned ? label : "Teach.../Dance") : family + label;
                yield return (new(learned ? "duet" : "dance", path), lesson, label, actor.Guid);
            }
            yield break;
        }
        if (!person.Elder && people.GetValueOrDefault(other.Guid) is not { Elder: true, Dead: false }) yield break;
        if (!Kin(actor.Guid, other.Guid, people) &&
            lot.GetRelationships(simId).FirstOrDefault(link => link.TargetObjectId == other.ObjectId) is { } bond &&
            (bond.Crush || bond.Love))
        {
            if (Choice(94) is { } kiss)
            {
                var (vows, song) = RomanceLabels(context.LanguageCode);
                if (bond.Love && lot.GetRelationships(other.ObjectId).Any(link => link.TargetObjectId == simId && link.Love))
                    yield return (new("vows", family + vows), kiss, vows, actor.Guid);
                yield return (new("serenade", EnglishMenus ? "Entertain.../" + song : family + song), kiss, song, actor.Guid);
            }
        }
        if (!person.Elder) yield break;
        if (Choice(87) is { } talk && SharedMemory(actor.Guid, other.Guid) != null)
            yield return (new("recall", EnglishMenus ? "Talk.../" + text.Recall : family + text.Recall), talk, text.Recall, actor.Guid);
    }

    private static bool IsStereo(PluginObject item) =>
        item.Guid == 0xd49346ff || item.Name.Contains("Stereo", StringComparison.OrdinalIgnoreCase) ||
        item.Name.Contains("Boombox", StringComparison.OrdinalIgnoreCase) ||
        item.Name.Contains("Jukebox", StringComparison.OrdinalIgnoreCase);

    private void ObserveDances(IPluginSimulation lot, List<PluginSimProfile> sims, Dictionary<uint, Person> people)
    {
        foreach (var actor in sims)
        {
            if (actor.Child || actor.CurrentAction is not { EnglishName: "Dance" } action ||
                people.GetValueOrDefault(actor.Guid) is not { Elder: true, Dead: false } ||
                dying.ContainsKey(actor.Guid) || visits.Any(v => v.Elder == actor.Guid && v.Sequence == action.Sequence))
                continue;
            if (action.TargetGuid == 0x96ae88a5 && action.InteractionId == 110)
            {
                var partner = sims.FirstOrDefault(sim => !sim.Child && sim.CurrentAction is { InteractionId: 111 } reply &&
                    reply.TargetObjectId == action.TargetObjectId);
                if (partner == null || Kin(actor.Guid, partner.Guid, people) ||
                    !lot.GetRelationships(actor.ObjectId).Any(b => b.TargetObjectId == partner.ObjectId && (b.Crush || b.Love)))
                    continue;
                visits.Add(new Visit(actor.Guid, partner.Guid, action.Sequence, "couple"));
            }
            else if (lot.Objects.Any(o => o.ObjectId == action.TargetObjectId && IsStereo(o)))
            {
                var visit = new Visit(actor.Guid, actor.Guid, action.Sequence, "solo");
                visits.Add(visit);
                if (!restoreGestures) BindGestures(actor.ObjectId, actor.ObjectId, visit);
            }
        }
    }

    private static bool Kin(uint first, uint second, Dictionary<uint, Person> people)
    {
        HashSet<uint> Line(uint guid)
        {
            var line = new HashSet<uint>();
            var pending = new Stack<uint>();
            pending.Push(guid);
            while (pending.TryPop(out var id))
            {
                if (id == 0 || !line.Add(id) || !people.TryGetValue(id, out var person)) continue;
                pending.Push(person.FirstParent);
                pending.Push(person.SecondParent);
            }
            return line;
        }
        return Line(first).Overlaps(Line(second));
    }

    private static (string Vows, string Song) RomanceLabels(int language) => language switch
    {
        3 => ("Renouveler ses vœux", "Chanter une sérénade"),
        4 => ("Eheversprechen erneuern", "Ein Ständchen bringen"),
        5 => ("Rinnova le promesse", "Fai una serenata"),
        6 => ("Renovar los votos", "Cantar una serenata"),
        7 => ("Trouwbelofte hernieuwen", "Een serenade brengen"),
        8 => ("Forny ægteskabsløfter", "Syng en serenade"),
        9 => ("Förnya äktenskapslöftena", "Sjung en serenad"),
        10 => ("Forny ekteskapsløftene", "Syng en serenade"),
        11 => ("Uusi vihkivalat", "Laula serenadi"),
        14 => ("Renovar os votos", "Cantar uma serenata"),
        _ => ("Renew Vows", "Serenade")
    };

    private static string Pair(uint first, uint second) => $"{Math.Min(first, second):x8}{Math.Max(first, second):x8}";

    private string? SharedMemory(uint first, uint second, string? add = null)
    {
        const string key = "shared-memories";
        var pair = Pair(first, second) + "=";
        var records = context.NeighborhoodValues.TryGetValue(key, out var saved) ? saved.Split('|') : [];
        if (add == null)
            return records.FirstOrDefault(item => item.StartsWith(pair, StringComparison.Ordinal))?[pair.Length..];
        context.NeighborhoodValues[key] = string.Join('|', records.Where(item => !item.StartsWith(pair, StringComparison.Ordinal))
            .Prepend(pair + add).Take(128));
        return add;
    }

    private Visit? TraditionBeat(IPluginSimulation lot, Visit visit, PluginSimProfile actor, PluginSimProfile other,
        string acting, string reacting, Dictionary<uint, Person> people)
    {
        bool Speech(short id, int sprite, int ticks) =>
            lot.TryShowSimBalloon(id, PluginBalloonStyle.Speech, spriteId: sprite, durationTicks: ticks);
        var elapsed = visit.StoryTicks;
        var next = visit with { StoryTicks = elapsed + EvaluationInterval };
        switch (visit.Activity)
        {
            case "dance" or "duet" when acting == "a2c-joker1-tell" && reacting.StartsWith("c2a-jokee1-", StringComparison.Ordinal):
                if (elapsed == 0) Speech(actor.ObjectId, 419, 58);
                if (elapsed == 45) Speech(other.ObjectId, 420, 53);
                if (elapsed < 90 || reacting != "c2a-jokee1-respond-positive") return next;
                if (people.TryGetValue(other.Guid, out var student) && !student.KnowsDance)
                {
                    student.KnowsDance = true;
                    lot.PracticeCreativity(other.ObjectId, 25);
                }
                lot.ChangeMotive(other.ObjectId, Fun, 16);
                lot.ChangeMotive(actor.ObjectId, Fun, 12);
                break;
            case "solo" when acting.StartsWith("a2o-dance-inplace-", StringComparison.Ordinal) && acting.EndsWith("loop", StringComparison.Ordinal):
                if (elapsed < 45) return next;
                lot.TryShowSimBalloon(actor.ObjectId, PluginBalloonStyle.Thought, spriteId: 420);
                lot.ChangeMotive(actor.ObjectId, Fun, 18);
                break;
            case "vows" when acting == "a2a-marryer" && reacting == "a2a-marryee":
                if (elapsed < 135) return next;
                lot.TryShowSimBalloon(actor.ObjectId, PluginBalloonStyle.Thought, spriteId: 504, durationTicks: 54);
                lot.TryShowSimBalloon(other.ObjectId, PluginBalloonStyle.Thought, spriteId: 504, durationTicks: 54);
                lot.ChangeMotive(actor.ObjectId, Social, 20);
                lot.ChangeMotive(other.ObjectId, Social, 20);
                break;
            case "serenade" when acting == "a2o-serenade-kneel" && reacting == "a2c-showoff-dancespazzy-reaction-good":
                if (elapsed == 30) Speech(actor.ObjectId, 419, 75);
                if (elapsed < 165) return next;
                lot.TryShowSimBalloon(other.ObjectId, PluginBalloonStyle.Thought, spriteId: 504, durationTicks: 65);
                lot.ChangeMotive(other.ObjectId, Fun, 18);
                lot.ChangeMotive(actor.ObjectId, Social, 12);
                break;
            case "couple" when acting.StartsWith("a2o-soc-slodancer-loop", StringComparison.Ordinal) &&
                               reacting.StartsWith("a2o-soc-slodancee-loop", StringComparison.Ordinal):
                if (elapsed == 0) lot.TryShowSimBalloon(actor.ObjectId, PluginBalloonStyle.Thought, spriteId: 420);
                if (elapsed < 90) return next;
                lot.TryShowSimBalloon(other.ObjectId, PluginBalloonStyle.Thought, targetObjectId: actor.ObjectId);
                lot.ChangeMotive(other.ObjectId, Comfort, 16);
                lot.ChangeMotive(actor.ObjectId, Comfort, 16);
                break;
            case "recall" when acting == "a2o-soc-stand-gossip-talk" && reacting == "a2o-soc-stand-gossip-listen":
                var memory = SharedMemory(actor.Guid, other.Guid);
                if (elapsed == 0)
                    Speech(actor.ObjectId, memory switch
                    {
                        "fish" => FishbowlSprite, "race" => schoolBus, "ghost" => ghost, "juggle" => IdeaSprite,
                        "hug" or "vows" => 504, _ => 419
                    }, 72);
                if (elapsed < 75) return next;
                if (memory is "fish" or "race" or "ghost" or "dance" or "duet" or "couple")
                    Speech(other.ObjectId, memory == "fish" ? bigFish : memory == "race" ? runningShoe : memory == "ghost" ? ghost : 420, 60);
                else lot.TryShowSimBalloon(other.ObjectId, PluginBalloonStyle.Thought, targetObjectId: actor.ObjectId);
                lot.ChangeMotive(actor.ObjectId, Social, 12);
                lot.ChangeMotive(other.ObjectId, Social, 12);
                break;
            default:
                return null;
        }
        return next with { Rewarded = true };
    }
}
