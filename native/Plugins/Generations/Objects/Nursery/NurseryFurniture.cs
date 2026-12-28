using SimsNative.Plugins;

namespace Local.Generations;

public sealed partial class GenerationsPlugin
{
    private const uint Trainer = 0xec5a4001;

    private string PottyLabel(short adult) => CareLabels[adult == 0 ? 12 : 9].Split('/')[^1];

    private IEnumerable<PluginMenuEntry> TrainerMenu(short simId, PluginObject chair)
    {
        var lot = context.Simulation;
        if (chair.UseCount != 0 || lot.AwayLot || lot.SimlessBuildMode) yield break;
        var pairs = lot.CarriedToddlers;
        var family = lot.AllSims.Where(s => AtHome(s) && !s.Sitting && s.Level == chair.Level &&
            !dying.ContainsKey(s.Guid) && !pairs.Any(p => p.Holder == s.ObjectId || p.Toddler == s.ObjectId)).ToArray();
        var people = PeopleStore.Read(context.NeighborhoodValues);
        foreach (var child in family)
        {
            if (child.YouthStage != PluginYouthStage.Toddler || lot.Cribs.Any(b => b.Child == child.ObjectId) || !people.TryGetValue(child.Guid, out var saved)) continue;
            if (saved.PottyLessons >= 3)
            {
                if (child.ObjectId == simId) yield return new($"chair-{simId}-0", PottyLabel(0));
                continue;
            }
            foreach (var adult in family)
            {
                if (adult.Child && adult.YouthStage != PluginYouthStage.Teen || adult.YouthStage == PluginYouthStage.Toddler) continue;
                if (simId != adult.ObjectId && simId != child.ObjectId) continue;
                var asking = simId == child.ObjectId;
                var label = EnglishMenus ? asking ? "Ask for Help" : "Potty Train" : PottyLabel(adult.ObjectId);
                yield return new($"chair-{child.ObjectId}-{adult.ObjectId}", $"{label}.../{(asking ? adult : child).Name}");
            }
        }
    }

    private bool FindPotty(PluginSimProfile child, short adult)
    {
        var lot = context.Simulation;
        var label = PottyLabel(adult);
        var chairs = lot.Objects.Where(o => o.Guid == Trainer && o.Level == child.Level)
            .OrderBy(o => Math.Abs(child.X - o.X) + Math.Abs(child.Y - o.Y)).ToArray();
        if (chairs.Length > 0) return chairs.Any(o => o.UseCount == 0 &&
            lot.TryUsePottyChair(child.ObjectId, o.ObjectId, adult, label));
        return adult == 0 ? lot.TryUsePotty(child.ObjectId, label) :
            lot.TryTendToddler(adult, child.ObjectId, PluginToddlerAction.Potty, label);
    }
}
