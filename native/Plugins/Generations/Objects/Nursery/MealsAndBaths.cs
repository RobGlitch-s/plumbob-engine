using SimsNative.Plugins;

namespace Local.Generations;

public sealed partial class GenerationsPlugin
{
    private const uint HighChair = 0xec5a4002, ToddlerBath = 0xec5a4003;

    private (string Feed, string AskMeal, string Bathe, string AskBath) TendingWords => context.LanguageCode switch
    {
        3 => ("Donner à manger", "Demander à manger", "Donner le bain", "Demander un bain"),
        4 => ("Füttern", "Um Essen bitten", "Baden", "Um ein Bad bitten"),
        5 => ("Dai da mangiare", "Chiedi da mangiare", "Fai il bagnetto", "Chiedi il bagnetto"),
        6 => ("Dar de comer", "Pedir comida", "Bañar", "Pedir un baño"),
        7 => ("Eten geven", "Om eten vragen", "In bad doen", "Om een bad vragen"),
        8 => ("Giv mad", "Bed om mad", "Giv bad", "Bed om et bad"),
        9 => ("Mata", "Be om mat", "Bada", "Be om ett bad"),
        10 => ("Gi mat", "Be om mat", "Bade", "Be om et bad"),
        11 => ("Syötä", "Pyydä ruokaa", "Kylvetä", "Pyydä kylpyä"),
        14 => ("Dar de comer", "Pedir comida", "Dar banho", "Pedir um banho"),
        _ => ("Feed", "Ask for Food", "Give Bath", "Ask for a Bath")
    };

    private static bool IsNursery(uint guid) => guid is HighChair or ToddlerBath || IsToy(guid);

    private PluginObject? Larder(PluginSimProfile adult)
    {
        var lot = context.Simulation;
        return lot.HouseholdFunds < SnackCost ? null : lot.Objects.Where(o => !o.IsPerson && o.Level == adult.Level && o.UseCount == 0 &&
                o.RepairState == 0 && o.Name.StartsWith("Fridge - ", StringComparison.OrdinalIgnoreCase))
            .OrderBy(o => Math.Abs(adult.X - o.X) + Math.Abs(adult.Y - o.Y)).FirstOrDefault();
    }

    private IEnumerable<PluginMenuEntry> NurseryMenu(short simId, PluginObject item)
    {
        var lot = context.Simulation;
        if (IsToy(item.Guid))
        {
            foreach (var option in ToyMenu(simId, item)) yield return option;
            yield break;
        }
        if (item.UseCount != 0 || lot.AwayLot || lot.SimlessBuildMode || lot.Cribs.Any(b => b.Item == item.ObjectId)) yield break;
        var words = TendingWords;
        var pairs = lot.CarriedToddlers;
        var family = lot.AllSims.Where(s => AtHome(s) && !s.Sitting && !s.Asleep && s.Level == item.Level && !dying.ContainsKey(s.Guid) &&
            !pairs.Any(p => p.Holder == s.ObjectId || p.Toddler == s.ObjectId)).ToArray();
        foreach (var child in family)
        {
            if (child.YouthStage != PluginYouthStage.Toddler || lot.Cribs.Any(b => b.Child == child.ObjectId)) continue;
            foreach (var adult in family)
            {
                if (adult.Child && adult.YouthStage != PluginYouthStage.Teen || adult.YouthStage == PluginYouthStage.Toddler ||
                    simId != adult.ObjectId && simId != child.ObjectId || item.Guid == HighChair && Larder(adult) == null) continue;
                var asking = simId == child.ObjectId;
                var label = item.Guid == HighChair ? asking ? words.AskMeal : $"{words.Feed} (§{SnackCost})" : asking ? words.AskBath : words.Bathe;
                yield return new($"nurse-{child.ObjectId}-{adult.ObjectId}", $"{label}.../{(asking ? adult : child).Name}");
            }
        }
    }

    private bool UseNursery(short child, PluginSimProfile adult, PluginObject item)
    {
        var words = TendingWords;
        var larder = item.Guid == HighChair ? Larder(adult) : null;
        return (item.Guid != HighChair || larder != null) && context.Simulation.TryUseNursery(child, item.ObjectId, adult.ObjectId,
            item.Guid == HighChair ? words.Feed : words.Bathe, larder?.ObjectId ?? 0, larder == null ? 0 : SnackCost);
    }

    private bool FindNursery(uint guid, PluginSimProfile child, PluginSimProfile adult)
    {
        var lot = context.Simulation;
        return lot.Objects.Where(o => o.Guid == guid && o.Level == child.Level && o.UseCount == 0 && lot.Cribs.All(b => b.Item != o.ObjectId))
            .OrderBy(o => Math.Abs(child.X - o.X) + Math.Abs(child.Y - o.Y)).ToArray().Any(o => UseNursery(child.ObjectId, adult, o));
    }

    private void ChooseNursery(short simId, PluginObject item, string entry)
    {
        if (!NurseryMenu(simId, item).Any(option => option.Id == entry)) return;
        var ids = entry.Split('-');
        if (context.Simulation.AllSims.FirstOrDefault(s => s.ObjectId == short.Parse(ids[2])) is { } adult)
            UseNursery(short.Parse(ids[1]), adult, item);
    }
}
