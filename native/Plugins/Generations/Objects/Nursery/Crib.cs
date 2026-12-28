using SimsNative.Plugins;

namespace Local.Generations;

public sealed partial class GenerationsPlugin
{
    private sealed record BedWords(string Put, string Get, string Bedtime, string LetOut, string Sleep, string Wake);

    private BedWords CribWords => context.LanguageCode switch
    {
        3 => new("Mettre au lit", "Sortir du lit", "Demander à aller au lit", "Demander à sortir", "Dormir", "Se réveiller"),
        4 => new("Ins Bett bringen", "Aus dem Bett holen", "Ins Bett bringen lassen", "Aus dem Bett holen lassen", "Schlafen", "Aufwachen"),
        5 => new("Metti nel lettino", "Prendi dal lettino", "Chiedi di andare a letto", "Chiedi di uscire", "Dormi", "Svegliati"),
        6 => new("Poner en la cuna", "Sacar de la cuna", "Pedir ir a la cama", "Pedir salir", "Dormir", "Despertarse"),
        7 => new("In bed leggen", "Uit bed halen", "Naar bed vragen", "Uit bed vragen", "Slapen", "Wakker worden"),
        8 => new("Læg i seng", "Tag op af sengen", "Bed om at komme i seng", "Bed om at komme op", "Sov", "Vågn op"),
        9 => new("Lägg i sängen", "Lyft ur sängen", "Be om att bli nattad", "Be om att få gå upp", "Sov", "Vakna"),
        10 => new("Legg i sengen", "Ta opp av sengen", "Be om å bli lagt", "Be om å få stå opp", "Sov", "Våkn opp"),
        11 => new("Laita sänkyyn", "Nosta sängystä", "Pyydä nukkumaan", "Pyydä pois sängystä", "Nuku", "Herää"),
        14 => new("Pôr no berço", "Tirar do berço", "Pedir para dormir", "Pedir para sair", "Dormir", "Acordar"),
        _ => new("Put in Crib", "Get Out of Crib", "Put Me to Bed", "Let Me Out", "Sleep", "Wake Up")
    };

    private static bool IsCrib(uint guid) => guid is 0xec5a2020 or 0xec5a3200 or 0xec5a3201;

    private IEnumerable<PluginMenuEntry> CribMenu(short simId, PluginObject item, short person = 0)
    {
        var lot = context.Simulation;
        if (lot.AwayLot || lot.SimlessBuildMode) yield break;
        var words = CribWords;
        var beds = lot.Cribs;
        var bed = beds.FirstOrDefault(b => b.Item == item.LeadObjectId);
        if (bed is { Moving: true } || bed == null && item.UseCount > 0) yield break;
        var family = lot.AllSims.Where(s => s.Household && s.Level == item.Level && !s.AtWorkOrSchool &&
            !s.Sitting && !s.Dog && !s.Cat && !dying.ContainsKey(s.Guid)).ToArray();
        var pairs = lot.CarriedToddlers;
        foreach (var child in family)
        {
            if (child.YouthStage != PluginYouthStage.Toddler ||
                (bed == null ? child.Asleep || beds.Any(b => b.Child == child.ObjectId) : bed.Child != child.ObjectId)) continue;
            var asking = child.ObjectId == simId;
            if (asking && bed != null && (person == 0 || person == simId))
                yield return new($"crib-{child.ObjectId}-0-{(bed.Asleep ? 1 : 0)}", bed.Asleep ? words.Wake : words.Sleep);
            foreach (var adult in family)
            {
                if (adult.Asleep || adult.YouthStage == PluginYouthStage.Toddler || adult.Child && adult.YouthStage != PluginYouthStage.Teen ||
                    !asking && simId != adult.ObjectId || person != 0 && person != (asking ? adult : child).ObjectId ||
                    pairs.Any(p => (p.Holder == adult.ObjectId || p.Toddler == child.ObjectId) &&
                        (!p.CanPlay || p.Holder != adult.ObjectId || p.Toddler != child.ObjectId))) continue;
                var label = bed == null ? asking ? words.Bedtime : words.Put : asking ? words.LetOut : words.Get;
                var path = person == 0 ? $"{label}.../{(asking ? adult : child).Name}" : asking && EnglishMenus ? $"Ask.../{label}" : label;
                yield return new($"crib-{child.ObjectId}-{adult.ObjectId}-{(bed == null ? 0 : 1)}", path);
            }
        }
    }

    private bool ChooseCrib(short simId, PluginObject target, string entry)
    {
        var lot = context.Simulation;
        var item = target;
        if (target.IsPerson)
        {
            var bed = lot.Cribs.FirstOrDefault(b => b.Child == simId || b.Child == target.ObjectId);
            if (bed == null) return true;
            item = lot.Objects.FirstOrDefault(o => o.ObjectId == bed.Item);
        }
        if (item == null || !IsCrib(item.Guid) || !CribMenu(simId, item, target.IsPerson ? target.ObjectId : (short)0)
            .Any(option => option.Id == entry)) return true;
        var ids = entry.Split('-');
        var adult = short.Parse(ids[2]);
        var takeOut = ids[3] == "1";
        var action = adult == 0 ? takeOut ? PluginCribAction.Wake : PluginCribAction.Sleep :
            takeOut ? PluginCribAction.PickUp : PluginCribAction.PutIn;
        lot.TryUseCrib(short.Parse(ids[1]), item.ObjectId, adult, takeOut ? CribWords.Get : CribWords.Put, action, CribWords.Sleep);
        return true;
    }
}
