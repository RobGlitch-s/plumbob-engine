using SimsNative.Plugins;

namespace Local.Generations;

public sealed partial class GenerationsPlugin
{
    private sealed record Nursery(string Change, string Original, string Duck, string Stripe, string Flowers,
        string Up, string Down, string Ask, string Teach, string Chat, string Attention);

    private Nursery NurseryWords => context.LanguageCode switch
    {
        3 => new("Changer de tenue", "T-shirt blanc", "Salopette canard", "Marinière", "Fleurs", "Porter", "Poser", "Demander les bras", "Apprendre à parler", "Bavarder", "Réclamer de l’attention"),
        4 => new("Umziehen", "Weißes Shirt", "Entchen-Latzhose", "Streifenshirt", "Blümchen", "Hochnehmen", "Absetzen", "Auf den Arm", "Sprechen beibringen", "Plaudern", "Um Aufmerksamkeit bitten"),
        5 => new("Cambiati", "Maglietta bianca", "Salopette con papera", "Maglietta a righe", "Tutina a fiori", "Prendi in braccio", "Metti giù", "Chiedi di essere preso in braccio", "Insegna a parlare", "Chiacchiera", "Richiedi attenzioni"),
        6 => new("Cambiarse", "Camiseta blanca", "Peto de patito", "Camiseta de rayas", "Flores", "Coger en brazos", "Dejar en el suelo", "Pedir brazos", "Enseñar a hablar", "Charlar", "Pedir atención"),
        7 => new("Omkleden", "Wit shirt", "Eendjespak", "Streepjesshirt", "Bloemenpak", "Optillen", "Neerzetten", "Opgetild worden", "Leren praten", "Kletsen", "Aandacht vragen"),
        8 => new("Skift tøj", "Hvid trøje", "Andebukser", "Striber", "Blomster", "Løft op", "Sæt ned", "Bed om at komme op", "Lær at tale", "Snak", "Bed om opmærksomhed"),
        9 => new("Byt kläder", "Vit tröja", "Ankbyxor", "Ränder", "Blommor", "Lyft upp", "Sätt ner", "Be om att bli buren", "Lär prata", "Prata", "Be om uppmärksamhet"),
        10 => new("Skift klær", "Hvit trøye", "Andebukse", "Striper", "Blomster", "Løft opp", "Sett ned", "Be om å bli båret", "Lær å snakke", "Snakk", "Be om oppmerksomhet"),
        11 => new("Vaihda vaatteet", "Valkoinen paita", "Ankkahaalari", "Raitapaita", "Kukkahaalari", "Nosta syliin", "Laske alas", "Pyydä syliin", "Opeta puhumaan", "Juttele", "Pyydä huomiota"),
        14 => new("Trocar de roupa", "Camiseta branca", "Jardineira de pato", "Camiseta listrada", "Macacão floral", "Pegar no colo", "Pôr no chão", "Pedir colo", "Ensinar a falar", "Conversar", "Pedir atenção"),
        _ => new("Change Clothes", "White Tee", "Duck Overalls", "Striped Tee", "Flower Romper", "Pick Up", "Put Down", "Ask to Be Picked Up", "Teach to Talk", "Chat", "Ask for Attention")
    };

    private string Huggle => context.LanguageCode switch
    {
        3 => "Faire un câlin", 4 => "Knuddeln", 5 => "Abbraccia", 6 => "Dar un abracito",
        7 => "Knuffelen", 8 => "Kram", 9 => "Kramas", 10 => "Gi en klem", 11 => "Halaa",
        14 => "Dar um abracinho", _ => "Huggle"
    };

    private IEnumerable<PluginMenuEntry> ToddlerMenu(short simId, PluginObject target)
    {
        var lot = context.Simulation;
        if (!target.IsPerson || lot.AwayLot || lot.SimlessBuildMode) yield break;
        var sims = lot.AllSims;
        var selected = sims.FirstOrDefault(x => x.ObjectId == simId);
        var other = sims.FirstOrDefault(x => x.ObjectId == target.ObjectId);
        if (selected is not { Household: true, Asleep: false, AtWorkOrSchool: false } ||
            other is not { Household: true, Asleep: false, AtWorkOrSchool: false }) yield break;
        var text = NurseryWords;
        var pairs = lot.CarriedToddlers;
        foreach (var pair in pairs)
        {
            if (pair.Holder != simId && pair.Toddler != simId) continue;
            if (target.ObjectId != pair.Holder && target.ObjectId != pair.Toddler) yield break;
            if (lot.Cribs.Any(b => b.Child == pair.Toddler)) yield break;
            yield return new("down", text.Down);
            if (pair.CanPlay && target.ObjectId != simId)
                foreach (var choice in CareChoices(pair.Holder, simId == pair.Toddler ? selected : other, simId == pair.Toddler, true))
                    yield return choice;
            yield break;
        }
        var child = selected.YouthStage == PluginYouthStage.Toddler ? selected : other;
        if (child.YouthStage != PluginYouthStage.Toddler || child.Sitting || dying.ContainsKey(child.Guid)) yield break;
        if (simId != target.ObjectId && selected.YouthStage == PluginYouthStage.Toddler && other.YouthStage == PluginYouthStage.Toddler)
        {
            if (lot.CanHuggle(simId, target.ObjectId)) yield return new("huggle", Huggle);
            yield break;
        }
        if (simId == target.ObjectId)
        {
            if (!PeopleStore.Read(context.NeighborhoodValues).TryGetValue(child.Guid, out var saved)) yield break;
            if (saved.PottyLessons >= 3) yield return new("use-potty", CareLabels[12]);
            if (!child.EverydayClothes) yield break;
            var clothes = new[] { text.Original, text.Duck, text.Stripe, text.Flowers };
            for (int i = 0; i < clothes.Length; i++)
                if (i != saved.Clothes) yield return new("playwear-" + i, $"{text.Change}.../{clothes[i]}");
            yield break;
        }
        var adult = child.ObjectId == simId ? other : selected;
        if (adult.Dog || adult.Cat || adult.Sitting || adult.Child && adult.YouthStage != PluginYouthStage.Teen ||
            adult.Level != child.Level || dying.ContainsKey(adult.Guid) ||
            pairs.Any(pair => pair.Toddler == child.ObjectId || pair.Holder == adult.ObjectId)) yield break;
        yield return new("up", adult.ObjectId == simId ? text.Up : text.Ask);
        foreach (var choice in CareChoices(adult.ObjectId, child, child.ObjectId == simId, false)) yield return choice;
    }

    private string[] CareLabels => (context.LanguageCode switch
    {
        3 => "Faire un câlin|Bisou familial|Chatouiller|Lancer en l’air|Donner le biberon|Changer la couche|Parler|Comptine|Chanter ensemble|Aller sur le pot|Demander à manger|Demander une couche propre|Utiliser le pot",
        4 => "Kuscheln|Familienkuss|Kitzeln|Hochwerfen|Fläschchen geben|Windel wechseln|Reden|Kinderlied|Zusammen singen|Töpfchentraining|Um Essen bitten|Um frische Windel bitten|Aufs Töpfchen gehen",
        5 => "Coccola|Bacio in famiglia|Fai il solletico|Lancia in aria|Dai il biberon|Cambia il pannolino|Parla|Filastrocca|Canta insieme|Insegna a usare il vasino|Chiedi da mangiare|Chiedi il cambio del pannolino|Usa il vasino",
        6 => "Acurrucar|Beso familiar|Hacer cosquillas|Lanzar al aire|Dar el biberón|Cambiar el pañal|Hablar|Canción infantil|Cantar juntos|Enseñar a usar el orinal|Pedir comida|Pedir cambio de pañal|Usar el orinal",
        7 => "Knuffelen|Familiekus|Kietelen|In de lucht gooien|Flesje geven|Luier verschonen|Praten|Kinderliedje|Samen zingen|Zindelijk maken|Om eten vragen|Om schone luier vragen|Op het potje gaan",
        8 => "Kram|Familiekys|Kild|Kast op i luften|Giv flaske|Skift ble|Tal|Børnesang|Syng sammen|Pottetræning|Bed om mad|Bed om ren ble|Brug potten",
        9 => "Gosa|Familjepuss|Kittla|Kasta upp i luften|Ge flaska|Byt blöja|Prata|Barnvisa|Sjung tillsammans|Potträna|Be om mat|Be om ny blöja|Använd pottan",
        10 => "Kos|Familiekyss|Kile|Kast opp i lufta|Gi flaske|Skift bleie|Snakk|Barnesang|Syng sammen|Pottetrening|Be om mat|Be om ny bleie|Bruk potta",
        11 => "Helli|Perhepusu|Kutita|Heitä ilmaan|Anna tuttipullo|Vaihda vaippa|Juttele|Lastenlaulu|Laula yhdessä|Opeta potalle|Pyydä ruokaa|Pyydä vaipanvaihtoa|Käytä pottaa",
        14 => "Aconchegar|Beijo de família|Fazer cócegas|Jogar para o alto|Dar mamadeira|Trocar fralda|Conversar|Cantiga de roda|Cantar juntos|Ensinar a usar o penico|Pedir comida|Pedir troca de fralda|Usar o penico",
        _ => "Snuggle|Family Kiss|Play.../Tickle|Play.../Toss in Air|Give Bottle|Change Diaper|Talk to Toddler|Teach.../Nursery Rhyme|Play.../Sing Nursery Rhyme|Teach.../Potty Training|Ask.../For Food|Ask.../For Diaper Change|Use Potty"
    }).Split('|');

    private PluginSimRelationship? CareRelationship(short caregiver, short child) =>
        context.Simulation.GetRelationships(caregiver).FirstOrDefault(link => link.TargetObjectId == child);

    private static bool OffersCare(PluginToddlerAction action, PluginSimRelationship? link)
    {
        int daily = link?.Daily ?? 0, lifetime = link?.Lifetime ?? 0;
        return action switch
        {
            PluginToddlerAction.Snuggle => daily > -50 && lifetime > 0,
            PluginToddlerAction.Kiss => daily > 50 && lifetime > 0,
            PluginToddlerAction.Tickle => daily > 10 && lifetime > 0,
            PluginToddlerAction.Toss or PluginToddlerAction.Talk or PluginToddlerAction.Peekaboo => daily > -50 && lifetime > -50,
            _ => true
        };
    }

    private string WalkLesson => context.LanguageCode switch
    {
        3 => "Apprendre à marcher", 4 => "Laufen beibringen", 5 => "Insegna a camminare",
        6 => "Enseñar a caminar", 7 => "Leren lopen", 8 => "Lær at gå", 9 => "Lär gå",
        10 => "Lær å gå", 11 => "Opeta kävelemään", 14 => "Ensinar a andar", _ => "Teach to Walk"
    };

    private string CareLabel(PluginToddlerAction action, bool talks) => action switch
    {
        PluginToddlerAction.Peekaboo => EnglishMenus ? "Play.../Peekaboo" : YouthText.Peek,
        PluginToddlerAction.Words => EnglishMenus ? "Teach.../Talking" : NurseryWords.Teach,
        PluginToddlerAction.Walk => EnglishMenus ? "Teach.../Walking" : WalkLesson,
        PluginToddlerAction.Talk when talks => NurseryWords.Chat,
        _ => CareLabels[(int)action]
    };

    private string RequestLabel(PluginToddlerAction action, bool talks) => action switch
    {
        PluginToddlerAction.Bottle => CareLabels[10],
        PluginToddlerAction.Diaper => CareLabels[11],
        PluginToddlerAction.Peekaboo => EnglishMenus ? "Ask.../For Attention" : NurseryWords.Attention,
        PluginToddlerAction.Words when EnglishMenus => "Ask.../Help Talking",
        PluginToddlerAction.Walk when EnglishMenus => "Ask.../Help Walking",
        _ => CareLabel(action, talks)
    };

    private string CareTitle(PluginToddlerAction action, uint child) => action switch
    {
        PluginToddlerAction.Words => NurseryWords.Teach,
        PluginToddlerAction.Walk => WalkLesson,
        PluginToddlerAction.Peekaboo => YouthText.Peek,
        _ => CareLabel(action, PeopleStore.Read(context.NeighborhoodValues).TryGetValue(child, out var saved) && saved.CanTalk).Split('/')[^1]
    };

    private IEnumerable<PluginMenuEntry> CareChoices(short caregiver, PluginSimProfile child, bool request, bool held)
    {
        if (!PeopleStore.Read(context.NeighborhoodValues).TryGetValue(child.Guid, out var saved)) yield break;
        var link = request ? null : CareRelationship(caregiver, child.ObjectId);
        foreach (var action in Enum.GetValues<PluginToddlerAction>())
        {
            if (!OffersCare(action, link)) continue;
            if (held && action is not (PluginToddlerAction.Snuggle or PluginToddlerAction.Kiss or PluginToddlerAction.Toss or
                PluginToddlerAction.Bottle or PluginToddlerAction.Diaper)) continue;
            if (request && action is not (PluginToddlerAction.Bottle or PluginToddlerAction.Diaper or PluginToddlerAction.Sing or
                PluginToddlerAction.Peekaboo or PluginToddlerAction.Words or PluginToddlerAction.Walk) &&
                (action != PluginToddlerAction.Talk || !saved.CanTalk)) continue;
            if (action == PluginToddlerAction.Potty && saved.PottyLessons >= 3 ||
                action == PluginToddlerAction.Rhyme && saved.KnowsRhyme ||
                action == PluginToddlerAction.Sing && !saved.KnowsRhyme ||
                action == PluginToddlerAction.Words && saved.CanTalk ||
                action == PluginToddlerAction.Walk && saved.CanWalk) continue;
            var label = request ? RequestLabel(action, saved.CanTalk) : CareLabel(action, saved.CanTalk);
            if (!EnglishMenus) label = $"{Words.Family}.../{label}";
            yield return new("tend-" + action.ToString().ToLowerInvariant(), label);
        }
    }

    private readonly Dictionary<uint, long> lastToddlerRequest = [];
    private static readonly PluginToddlerAction[] PlayIdeas = [PluginToddlerAction.Peekaboo, PluginToddlerAction.Tickle, PluginToddlerAction.Toss];

    private void ToddlerRequests(IPluginSimulation lot, List<PluginSimProfile> family, long update, Dictionary<uint, Person> people)
    {
        if (update % 120 != 0 || lot.Paused) return;
        static bool Idle(PluginSimProfile sim) => AtHome(sim) && !sim.Sitting && !sim.NonInterruptible &&
            sim.CurrentAction == null && sim.ActionQueue.Count == 0;
        bool Cares(PluginSimProfile sim, PluginSimProfile child) => (!sim.Child || sim.YouthStage == PluginYouthStage.Teen) &&
            AtHome(sim) && !sim.Asleep && sim.Level == child.Level && !dying.ContainsKey(sim.Guid) &&
            !lot.CarriedToddlers.Any(pair => pair.Holder == sim.ObjectId);
        static bool Coping(PluginSimProfile sim) => sim.Motives.Length > HungerMotive && sim.Motives[HungerMotive] > -60 &&
            sim.Motives[5] > -60 && sim.Motives[9] > -60;
        if (!lot.FreeWill)
        {
            foreach (var child in family)
                if (child.YouthStage == PluginYouthStage.Toddler && Idle(child) && Desperate(child) &&
                    lot.Cribs.All(bed => bed.Child != child.ObjectId)) Plead(lot, child, null, update);
            return;
        }
        foreach (var child in family)
        {
            if (child.YouthStage != PluginYouthStage.Toddler || !Idle(child) ||
                lastToddlerRequest.TryGetValue(child.Guid, out var time) && update - time < 720 ||
                lot.CarriedToddlers.Any(pair => pair.Toddler == child.ObjectId)) continue;
            var needs = child.Motives;
            if (needs.Length <= Social) continue;
            if (needs[9] < -45 && people[child.Guid].PottyLessons >= 3 && FindPotty(child, 0))
            {
                lastToddlerRequest[child.Guid] = update;
                continue;
            }
            var action = needs[7] < -45 ? PluginToddlerAction.Bottle :
                needs[8] < -50 || needs[9] < -65 ? PluginToddlerAction.Diaper :
                needs[Social] < -55 ? PluginToddlerAction.Snuggle :
                needs.Length > Fun && needs[Fun] < -30 ? PlayIdeas[update / 120 % PlayIdeas.Length] : (PluginToddlerAction?)null;
            var bed = lot.Cribs.FirstOrDefault(b => b.Child == child.ObjectId);
            if (bed == null && action is null or not (PluginToddlerAction.Bottle or PluginToddlerAction.Diaper or PluginToddlerAction.Snuggle) &&
                needs[5] > -45 && needs.Length > Fun && needs[Fun] < 20 && FindToy(child, update))
            {
                lastToddlerRequest[child.Guid] = update;
                continue;
            }
            if (bed == null && action == null && needs[5] > -45 && needs.Length > Fun &&
                child.Outgoing >= 500 && (needs[Fun] < 0 || needs[Social] < -20))
            {
                foreach (var friend in family.Where(s => s.YouthStage == PluginYouthStage.Toddler &&
                    s.ObjectId != child.ObjectId && s.RoomId == child.RoomId && Idle(s)))
                {
                    if (lastToddlerRequest.TryGetValue(friend.Guid, out var last) && update - last < 720 ||
                        !lot.TryHuggle(child.ObjectId, friend.ObjectId, Huggle)) continue;
                    lastToddlerRequest[child.Guid] = lastToddlerRequest[friend.Guid] = update;
                    break;
                }
            }
            if (bed != null ? !bed.Calling : action == null && needs[5] > -45) continue;
            var caregiver = family.Where(sim => Cares(sim, child) && Idle(sim) && Coping(sim))
                .OrderByDescending(sim => sim.RoomId == child.RoomId)
                .ThenBy(sim => Math.Abs(sim.X - child.X) + Math.Abs(sim.Y - child.Y)).FirstOrDefault();
            if (caregiver == null)
            {
                if (bed != null)
                {
                    lot.TryShowToddlerNeed(child.ObjectId, 108);
                    continue;
                }
                Plead(lot, child, family.Where(sim => Cares(sim, child) && Coping(sim))
                    .OrderBy(sim => Math.Abs(sim.X - child.X) + Math.Abs(sim.Y - child.Y)).FirstOrDefault(), update);
                continue;
            }
            pleas.Remove(child.Guid);
            if (bed != null)
            {
                lot.TryUseCrib(child.ObjectId, bed.Item, caregiver.ObjectId, CribWords.Get, PluginCribAction.LetOut, CribWords.Sleep);
                continue;
            }
            if (action == null)
            {
                foreach (var crib in lot.Objects.Where(o => IsCrib(o.Guid) && o.ObjectId == o.LeadObjectId &&
                    o.UseCount == 0 && o.Level == child.Level).OrderBy(o => Math.Abs(child.X - o.X) + Math.Abs(child.Y - o.Y)))
                    if (lot.TryUseCrib(child.ObjectId, crib.ObjectId, caregiver.ObjectId, CribWords.Put, PluginCribAction.PutIn, CribWords.Sleep))
                    {
                        lastToddlerRequest[child.Guid] = update;
                        break;
                    }
                continue;
            }
            if (action is not (PluginToddlerAction.Bottle or PluginToddlerAction.Diaper))
            {
                var link = CareRelationship(caregiver.ObjectId, child.ObjectId);
                if (!OffersCare(action.Value, link)) action = PluginToddlerAction.Talk;
                if (!OffersCare(action.Value, link)) continue;
            }
            if (action == PluginToddlerAction.Bottle && FindNursery(HighChair, child, caregiver) ||
                action == PluginToddlerAction.Diaper && needs[8] < -50 && needs[9] > -40 && FindNursery(ToddlerBath, child, caregiver) ||
                lot.TryTendToddler(caregiver.ObjectId, child.ObjectId, action.Value, CareTitle(action.Value, child.Guid)))
                lastToddlerRequest[child.Guid] = update;
        }
    }

    private readonly Dictionary<uint, (long At, int Count, short Asked)> pleas = [];

    private static bool Desperate(PluginSimProfile child) => child.Motives.Length > Social &&
        (child.Motives[HungerMotive] < -60 || child.Motives[9] < -70 || child.Motives[8] < -70 || child.Motives[5] < -75);

    private void Plead(IPluginSimulation lot, PluginSimProfile child, PluginSimProfile? grownUp, long update)
    {
        var plea = pleas.GetValueOrDefault(child.Guid);
        if (plea.Asked != 0 && lot.FreeWill) lot.TryCancelAutonomousAction(plea.Asked);
        if (plea.At != 0 && update - plea.At < (plea.Asked != 0 || plea.Count < 3 ? 480 : 1200))
        {
            pleas[child.Guid] = plea with { Asked = 0 };
            return;
        }
        var asks = grownUp != null && plea.Count % 3 != 2 &&
            lot.TryToddlerPlay(child.ObjectId, PluginToddlerPlay.Ask, NurseryWords.Attention, grownUp.ObjectId);
        if (!asks && (!Desperate(child) && plea.Count == 0 || !lot.TryToddlerPlay(child.ObjectId, PluginToddlerPlay.Cry, CryWord))) return;
        pleas[child.Guid] = (update, plea.Count + 1, asks ? grownUp!.ObjectId : (short)0);
    }

    private string CryWord => context.LanguageCode switch
    {
        3 => "Pleurer", 4 => "Weinen", 5 => "Piangi", 6 => "Llorar", 7 => "Huilen", 8 => "Græd",
        9 => "Gråt", 10 => "Gråt", 11 => "Itke", 14 => "Chorar", _ => "Cry"
    };

    private bool ChooseToddler(short simId, PluginObject target, string entry)
    {
        if (entry.StartsWith("crib-", StringComparison.Ordinal)) return ChooseCrib(simId, target, entry);
        if (IsNursery(target.Guid) && entry.StartsWith("nurse-", StringComparison.Ordinal))
        {
            ChooseNursery(simId, target, entry);
            return true;
        }
        if (entry.StartsWith("toy-", StringComparison.Ordinal))
        {
            ChooseToy(simId, target, entry);
            return true;
        }
        if (target.Guid == Trainer)
        {
            if (TrainerMenu(simId, target).Any(option => option.Id == entry))
            {
                var ids = entry.Split('-');
                var adult = short.Parse(ids[2]);
                context.Simulation.TryUsePottyChair(short.Parse(ids[1]), target.ObjectId, adult, PottyLabel(adult));
            }
            return true;
        }
        var care = entry.StartsWith("tend-", StringComparison.Ordinal);
        if (!care && entry is not ("up" or "down" or "use-potty" or "huggle") && !entry.StartsWith("playwear-", StringComparison.Ordinal)) return false;
        if (!ToddlerMenu(simId, target).Any(item => item.Id == entry)) return true;
        var lot = context.Simulation;
        if (entry == "huggle") return lot.TryHuggle(simId, target.ObjectId, Huggle);
        if (entry == "down")
        {
            var pair = lot.CarriedToddlers.FirstOrDefault(p => p.Toddler == simId || p.Holder == simId);
            if (pair != null) lot.TryCarryToddler(pair.Holder, pair.Toddler, putDown: true);
            return true;
        }
        var sim = lot.AllSims.First(s => s.ObjectId == simId);
        if (entry == "use-potty") return FindPotty(sim, 0);
        if (care)
        {
            var action = Enum.Parse<PluginToddlerAction>(entry[5..], true);
            var title = CareTitle(action, sim.YouthStage == PluginYouthStage.Toddler ? sim.Guid : target.Guid);
            if (action == PluginToddlerAction.Potty)
                return FindPotty(lot.AllSims.First(child => child.ObjectId == target.ObjectId), simId);
            if (sim.YouthStage == PluginYouthStage.Toddler) lot.TryTendToddler(target.ObjectId, simId, action, title);
            else lot.TryTendToddler(simId, target.ObjectId, action, title);
            return true;
        }
        if (entry == "up")
        {
            if (sim.YouthStage == PluginYouthStage.Toddler) lot.TryCarryToddler(target.ObjectId, simId);
            else lot.TryCarryToddler(simId, target.ObjectId);
            return true;
        }
        var people = PeopleStore.Read(context.NeighborhoodValues);
        var child = people[sim.Guid];
        child.Clothes = entry[^1] - '0';
        ApplyYouth(sim, PluginYouthStage.Toddler, true, child);
        PeopleStore.Write(context.NeighborhoodValues, people);
        return true;
    }
}
