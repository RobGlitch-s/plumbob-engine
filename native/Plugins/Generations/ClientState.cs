using System.Text.Json;
using SimsNative.Plugins;

namespace Local.Generations;

internal sealed record SimAge(short ObjectId, uint Guid, string Name, bool Child, bool Elder, int Days, int StageStart, int StageEnd, bool Aging)
{
    public bool Birthday => Aging && !Elder && Days == StageEnd - 1;
}

internal sealed record GrownUp(int Sequence, string Text);

internal sealed record ClientState(short SelectedSimId, SimAge[] Sims, GrownUp? GrownUp, string? Tooltip, int Neglect = 0);

public sealed partial class GenerationsPlugin
{
    private string? lastPublished;

    private void PublishClientState(IPluginSimulation lot, List<PluginSimProfile> sims, Dictionary<uint, Person> people)
    {
        var span = Span;
        var aging = Aging;
        var ages = sims.Select(sim =>
        {
            var person = people[sim.Guid];
            return sim.Child
                ? new SimAge(sim.ObjectId, sim.Guid, sim.Name, true, false, person.Days, StageStart(person, span), StageEnd(person, span), aging)
                : person.Elder
                    ? new SimAge(sim.ObjectId, sim.Guid, sim.Name, false, true, person.Days, span.ElderStart,
                        span.ChildDays + span.AdultDays + person.ExtraDays, aging)
                    : new SimAge(sim.ObjectId, sim.Guid, sim.Name, false, false, person.Days, span.ChildDays, span.ElderStart, aging);
        }).ToArray();
        var selected = sims.Count == 0 ? (short)0 : lot.SelectedSimId;
        var shown = ages.FirstOrDefault(age => age.ObjectId == selected);
        var state = new ClientState(selected, ages,
            grownUpText is null ? null : new GrownUp(grownUpSequence, grownUpText),
            shown is null
                ? null
                : $"{shown.Name}\n{AgeLabel(people[shown.Guid])}{(aging ? "\n" + NextBirthday(people[shown.Guid], shown.StageEnd - shown.Days) : "")}", neglectSequence);
        var json = JsonSerializer.Serialize(state);
        if (json == lastPublished) return;
        lastPublished = json;
        context.PublishClientState(System.Text.Encoding.UTF8.GetBytes(json));
    }
}
