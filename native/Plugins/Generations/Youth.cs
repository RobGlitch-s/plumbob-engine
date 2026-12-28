using SimsNative.Plugins;

namespace Local.Generations;

public sealed partial class GenerationsPlugin
{
    internal sealed record YouthWords(string Toddler, string Peek)
    {
        public static YouthWords For(int language) => language switch
        {
            3 => new("Bambin", "Jouer à coucou"),
            4 => new("Kleinkind", "Guckguck spielen"),
            5 => new("Bebè", "Gioca a cucù"),
            6 => new("Peque", "Jugar al cucú"),
            7 => new("Peuter", "Kiekeboe spelen"),
            8 => new("Tumling", "Lege tittebøh"),
            9 => new("Småbarn", "Leka tittut"),
            10 => new("Småbarn", "Leke titt-tei"),
            11 => new("Taapero", "Leiki kukkuuta"),
            14 => new("Criança pequena", "Brincar de cadê"),
            _ => new("Toddler", "Play Peekaboo")
        };
    }

    private YouthWords YouthText => YouthWords.For(context.LanguageCode);

    private static PluginYouthStage StageOf(Person person, Lifespan span) =>
        !person.Child ? PluginYouthStage.Child :
        person.FromCrib && person.Days < span.SchoolStart ? PluginYouthStage.Toddler : PluginYouthStage.Child;

    private static int StageEnd(Person person, Lifespan span) =>
        !person.Child ? span.ElderStart : StageOf(person, span) switch
        {
            PluginYouthStage.Toddler => span.SchoolStart,
            _ => span.ChildDays
        };

    private static int StageStart(Person person, Lifespan span) => StageOf(person, span) switch
    {
        PluginYouthStage.Child when person.FromCrib || person.Days >= span.SchoolStart => span.SchoolStart,
        _ => 0
    };

    private static int ResizeYouth(Person person, Lifespan previous, Lifespan next)
    {
        var start = StageStart(person, previous);
        var end = StageEnd(person, previous);
        var (first, last) = StageOf(person, previous) switch
        {
            PluginYouthStage.Toddler => (0, next.SchoolStart),
            _ => (next.SchoolStart, next.ChildDays)
        };
        return first + (person.Days - start) * (last - first) / (end - start);
    }

    private string NextBirthday(Person person, int left)
    {
        if (!person.Child || left <= 1 || StageOf(person, Span) != PluginYouthStage.Toddler)
            return Words.Next(person.Child, person.Elder, left);
        var next = Words.Child;
        var days = Words.Count(left);
        return context.LanguageCode switch
        {
            3 => $"{next} dans {days}",
            4 => $"{next} in {days}",
            5 => $"{next} tra {days}",
            6 => $"{next} en {days}",
            7 => $"{next} over {days}",
            8 or 9 or 10 => $"{next} om {days}",
            11 => $"{next} · {days}",
            14 => $"{next} em {days}",
            _ => $"{next} in {days}"
        };
    }

    private static string ToddlerOutfit(int clothes) =>
        "downloads/local.generations/gen-dungarees" + (clothes == 0 ? "" : "#" + clothes);

    private void ApplyYouth(PluginSimProfile sim, PluginYouthStage stage, bool celebrate, Person person)
    {
        var outfit = stage switch
        {
            PluginYouthStage.Toddler => ToddlerOutfit(person.Clothes),
            _ => null
        };
        context.SetYouthStage(sim.ObjectId, stage, outfit, celebrate);
        if (stage != PluginYouthStage.Toddler) return;
        var lot = context.Simulation;
        person.WagonLessons = lot.ToddlerSteps(sim.ObjectId, person.WagonLessons);
        if (!person.CanWalk && (lot.TookLesson(sim.ObjectId, PluginToddlerAction.Walk) ||
            person.WagonLessons == 3 && lot.ToddlerPlaying(sim.ObjectId) == null))
        {
            person.CanWalk = true;
            Learned("first-steps");
        }
        if (!person.CanTalk && lot.TookLesson(sim.ObjectId, PluginToddlerAction.Words))
        {
            person.CanTalk = true;
            Learned("first-words");
        }
        context.SetToddlerWalking(sim.ObjectId, person.CanWalk);
        var learning = person.PottyLessons < 3;
        (person.PottyLessons, person.KnowsRhyme) = lot.ToddlerSkills(sim.ObjectId, person.PottyLessons, person.KnowsRhyme);
        if (learning && person.PottyLessons == 3) Learned("potty");

        void Learned(string lesson)
        {
            if (lot.CarriedToddlers.FirstOrDefault(p => p.Toddler == sim.ObjectId) is { } pair &&
                lot.AllSims.FirstOrDefault(s => s.ObjectId == pair.Holder) is { } teacher)
            {
                SharedMemory(teacher.Guid, sim.Guid, lesson);
                lot.TryShowSimMemory(teacher.ObjectId, sim.Guid, 48);
            }
            lot.TryShowSimBalloon(sim.ObjectId, PluginBalloonStyle.Thought, spriteId: IdeaSprite, durationTicks: 48);
        }
    }

    private string AgeLabel(Person person)
    {
        var words = Words;
        var label = StageOf(person, Span) switch
        {
            PluginYouthStage.Toddler => YouthText.Toddler,
            _ => person.Child ? words.Child : person.Elder ? words.Elder : words.Adult
        };
        return !Aging ? label : words.Age.Replace("{stage}", label).Replace("{days}", words.Count(person.Days));
    }
}
