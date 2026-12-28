using SimsNative.Plugins;

namespace Local.Generations;

public sealed partial class GenerationsPlugin
{
    internal const string NeglectPanel = "toddler-neglect";
    private const float RockBottom = -85;
    private const int WarnAfter = 12 * 60, TakeAfter = 24 * 60, LongestStep = 30;
    private int? hungerMinute;

    private sealed record NeglectText(string Title, string Warning, string Taken, string Action);

    private NeglectText NeglectWords => context.LanguageCode switch
    {
        3 => new("Services sociaux de SimCity", "Vous n’avez pas honte ? {name} n’a rien mangé depuis des heures. Donnez-lui à manger, sinon quelqu’un des services sociaux viendra le chercher.", "Personne n’a nourri {name} de toute la journée. Les Services sociaux de SimCity lui cherchent une famille plus attentive que la vôtre.", "Services sociaux"),
        4 => new("SimCity-Jugendamt", "Schäm dich! {name} hat seit Stunden nichts gegessen. Gib dem Kleinkind bald etwas, sonst kommt jemand vom Jugendamt vorbei.", "{name} hat den ganzen Tag nichts zu essen bekommen. Das SimCity-Jugendamt sucht jetzt eine Familie, die sich besser kümmert.", "Jugendamt"),
        5 => new("Servizi sociali di SimCity", "Vergogna! {name} non mangia da ore. Dagli subito qualcosa, o arriverà qualcuno dei servizi sociali.", "Nessuno ha dato da mangiare a {name} per un giorno intero. I Servizi sociali di SimCity cercheranno una famiglia più premurosa.", "Servizi sociali"),
        6 => new("Servicios Sociales de SimCity", "¡Qué vergüenza! {name} lleva horas sin comer. Dale algo pronto o vendrá alguien de los servicios sociales.", "Nadie ha dado de comer a {name} en todo el día. Los Servicios Sociales de SimCity buscarán una familia más atenta.", "Servicios Sociales"),
        7 => new("Sociale Dienst van SimCity", "Schaam je! {name} heeft al uren niets gegeten. Geef snel iets te eten, anders komt er iemand van de sociale dienst.", "{name} heeft de hele dag geen eten gekregen. De Sociale Dienst van SimCity zoekt een gezin dat beter oplet.", "Sociale dienst"),
        8 => new("SimCitys socialforvaltning", "Skam dig! {name} har ikke fået mad i timevis. Giv den lille noget at spise, ellers kommer der nogen fra socialforvaltningen.", "{name} har ikke fået mad hele dagen. SimCitys socialforvaltning finder en familie, der passer bedre på.", "Socialforvaltningen"),
        9 => new("SimCitys socialtjänst", "Skäms! {name} har inte fått mat på flera timmar. Ge den lilla något att äta, annars kommer någon från socialtjänsten.", "{name} har inte fått mat på hela dagen. SimCitys socialtjänst letar upp en familj som bryr sig mer.", "Socialtjänsten"),
        10 => new("SimCitys barnevern", "Skam deg! {name} har ikke fått mat på flere timer. Gi den lille noe å spise, ellers kommer det noen fra barnevernet.", "{name} har ikke fått mat på hele dagen. SimCitys barnevern finner en familie som passer bedre på.", "Barnevernet"),
        11 => new("SimCityn sosiaalitoimi", "Häpeä! {name} ei ole saanut ruokaa tuntikausiin. Anna taaperolle syötävää, tai joku tulee sosiaalitoimesta.", "{name} ei saanut ruokaa koko päivänä. SimCityn sosiaalitoimi etsii perheen, joka pitää parempaa huolta.", "Sosiaalitoimi"),
        14 => new("Serviço Social de SimCity", "Que vergonha! {name} não come há horas. Dê comida logo ou alguém do serviço social virá aqui.", "Ninguém alimentou {name} o dia inteiro. O Serviço Social de SimCity vai procurar uma família mais dedicada.", "Serviço Social"),
        _ => new("SimCity Social Services", "Shame on you! {name} hasn't eaten in hours. Feed your toddler soon, or someone from social services will be paying you a visit.", "Nobody fed {name} all day long. SimCity Social Services will find a Sim family that is more devoted than you have been.", "Social Services")
    };

    private void NeglectTick(IPluginSimulation lot, List<PluginSimProfile> sims, Dictionary<uint, Person> people)
    {
        var now = lot.Hours * 60 + lot.Minutes;
        var passed = hungerMinute is { } before ? Math.Min(LongestStep, (now - before + 1440) % 1440) : 0;
        hungerMinute = now;
        foreach (var sim in sims)
        {
            var person = people[sim.Guid];
            if (sim.YouthStage != PluginYouthStage.Toddler || sim.Motives.Length <= HungerMotive || sim.Motives[HungerMotive] > RockBottom)
            {
                if (person.HungryMinutes < TakeAfter || sim.YouthStage != PluginYouthStage.Toddler) person.HungryMinutes = 0;
                else lot.TryTakeAwayToddler(sim.ObjectId, NeglectWords.Action);
                continue;
            }
            var starving = person.HungryMinutes;
            person.HungryMinutes = Math.Min(TakeAfter, starving + passed);
            if (starving < WarnAfter && person.HungryMinutes >= WarnAfter) Tell(NeglectWords.Warning, sim.Name);
            if (person.HungryMinutes < TakeAfter || !lot.TryTakeAwayToddler(sim.ObjectId, NeglectWords.Action)) continue;
            if (collecting.Add(sim.Guid)) Tell(NeglectWords.Taken, sim.Name);
        }
        collecting.RemoveWhere(guid => sims.All(sim => sim.Guid != guid));

        void Tell(string text, string name)
        {
            neglectText = text.Replace("{name}", name);
            neglectSequence++;
        }
    }

    private readonly HashSet<uint> collecting = [];
    private string? neglectText;
    private int neglectSequence;

    private void ShowNeglect()
    {
        if (neglectText == null) return;
        context.SetPanelValue(NeglectPanel, "title", NeglectWords.Title);
        context.SetPanelValue(NeglectPanel, "text", neglectText);
        context.ShowPanel(NeglectPanel);
    }
}
