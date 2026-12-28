using SimsNative.Plugins;

namespace Local.Generations;

public sealed partial class GenerationsPlugin
{
    private sealed record StoryChoice(PluginMenuEntry Option, short Reader, short Listener, short Shelf, PluginInteraction Read);

    private (string Read, string Ask, string Listen) StoryWords => context.LanguageCode switch
    {
        3 => ("Lire une histoire", "Demander une histoire", "Écouter une histoire"),
        4 => ("Vorlesen", "Ums Vorlesen bitten", "Zuhören"),
        5 => ("Leggi una storia", "Chiedi di leggere una storia", "Ascolta una storia"),
        6 => ("Leer un cuento", "Pedir un cuento", "Escuchar un cuento"),
        7 => ("Voorlezen", "Vragen om voor te lezen", "Naar een verhaal luisteren"),
        8 => ("Læs højt", "Bed om en historie", "Lyt til en historie"),
        9 => ("Läs högt", "Be om en saga", "Lyssna på en saga"),
        10 => ("Les høyt", "Be om en historie", "Hør på en historie"),
        11 => ("Lue satu", "Pyydä satua", "Kuuntele satua"),
        14 => ("Ler uma história", "Pedir uma história", "Ouvir uma história"),
        _ => ("Read to", "Ask.../Read to Me", "Listen to Story")
    };

    private static PluginInteraction? Offered(IReadOnlyList<PluginInteraction> choices, string name) =>
        choices.FirstOrDefault(choice => !choice.Global && string.Equals(choice.EnglishName ?? choice.Name, name, StringComparison.OrdinalIgnoreCase));

    private static bool Bookcase(PluginObject item) => !item.IsPerson && item.X >= 0 &&
        (item.Name.StartsWith("Bookshelf", StringComparison.OrdinalIgnoreCase) ||
         item.Name.StartsWith("Bookcase", StringComparison.OrdinalIgnoreCase));

    private IEnumerable<StoryChoice> StoryChoices(short simId, PluginObject target)
    {
        var lot = context.Simulation;
        if (lot.AwayLot || lot.SimlessBuildMode || !target.IsPerson && !Bookcase(target)) yield break;
        var family = lot.AllSims;
        var selected = family.FirstOrDefault(s => s.ObjectId == simId);
        if (selected == null || !AtHome(selected) || dying.ContainsKey(selected.Guid)) yield break;
        var asking = selected.YouthStage == PluginYouthStage.Toddler;
        if (!asking && selected.Child && selected.YouthStage != PluginYouthStage.Teen) yield break;
        if (target.IsPerson && !asking) yield break;
        var words = StoryWords;
        foreach (var other in family)
        {
            if (other.ObjectId == simId || target.IsPerson && other.ObjectId != target.ObjectId ||
                !AtHome(other) || other.Level != selected.Level || dying.ContainsKey(other.Guid)) continue;
            var child = asking ? selected : other;
            var reader = asking ? other : selected;
            if (child.YouthStage != PluginYouthStage.Toddler || child.Sitting || lot.Cribs.Any(b => b.Child == child.ObjectId) ||
                reader.Child && reader.YouthStage != PluginYouthStage.Teen ||
                lot.CarriedToddlers.Any(pair => pair.Toddler == child.ObjectId || pair.Holder == reader.ObjectId)) continue;
            if (lot.GetRelationships(child.ObjectId).FirstOrDefault(link => link.TargetObjectId == reader.ObjectId)
                is { Daily: <= -50 } or { Lifetime: <= -50 }) continue;
            IEnumerable<PluginObject> shelves = target.IsPerson
                ? lot.Objects.Where(Bookcase).OrderBy(o => Math.Abs(reader.X - o.X) + Math.Abs(reader.Y - o.Y))
                : [target];
            foreach (var shelf in shelves)
            {
                if (shelf.Level != child.Level || Offered(lot.GetInteractions(reader.ObjectId, shelf.ObjectId), "Read a Book") is not { } read)
                    continue;
                var label = target.IsPerson ? words.Ask : $"{(asking ? words.Ask.Split('/')[^1] : words.Read)}.../{other.Name}";
                yield return new(new($"read-{other.ObjectId}", label[..Math.Min(64, label.Length)]), reader.ObjectId, child.ObjectId, shelf.ObjectId, read);
                break;
            }
        }
    }

    private void ReadStory(short simId, PluginObject target, string entry)
    {
        if (StoryChoices(simId, target).FirstOrDefault(choice => choice.Option.Id == entry) is not { } story) return;
        var child = context.Simulation.AllSims.First(sim => sim.ObjectId == story.Listener);
        var title = EnglishMenus ? $"Read to {child.Name}" : StoryWords.Read;
        context.Simulation.TryReadToToddler(story.Reader, story.Listener, story.Shelf, story.Read, title[..Math.Min(64, title.Length)], StoryWords.Listen);
    }
}
