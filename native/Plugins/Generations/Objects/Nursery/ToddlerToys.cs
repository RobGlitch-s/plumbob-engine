using SimsNative.Plugins;

namespace Local.Generations;

public sealed partial class GenerationsPlugin
{
    private const uint PlayMat = 0xec5a2012, BlockWagon = 0xec5a2013;
    private const string ChildhoodAssets = "downloads/local.generations/";
    private static bool AtHome(PluginSimProfile sim) => !sim.Asleep && !sim.AtWorkOrSchool && !sim.Dog && !sim.Cat && sim.Household;

    public bool AllowInteraction(short simId, PluginObject target, PluginInteraction interaction) =>
        !interaction.FromPlayerMenu || interaction.Global ||
        !UsesNurseryMenu(target.Guid);

    private static bool UsesNurseryMenu(uint guid) =>
        IsCrib(guid) || IsNursery(guid) || guid is Trainer or PlayMat or BlockWagon;

    public float ScoreAutonomy(PluginAutonomyChoice choice, float score) =>
        !choice.Global && UsesNurseryMenu(choice.ObjectGuid) ? 0 : score;

    private uint HeirloomValue(short id, int index) =>
        (ushort)context.GetObjectAttribute(id, index) | (uint)(ushort)context.GetObjectAttribute(id, index + 1) << 16;

    private void WriteHeirloom(short id, uint owner, uint other)
    {
        context.SetObjectAttribute(id, 4, unchecked((short)owner));
        context.SetObjectAttribute(id, 5, unchecked((short)(owner >> 16)));
        context.SetObjectAttribute(id, 6, unchecked((short)other));
        context.SetObjectAttribute(id, 7, unchecked((short)(other >> 16)));
    }

    private const uint PushWagon = 0xec5a4004, ShapeSorter = 0xec5a4005;
    private readonly Dictionary<short, PluginToddlerToy> toysInUse = [];

    private (string Sort, string Join, string Help, string Practice, string Push, string Bat, string Stack, string Topple) ToyWords => context.LanguageCode switch
    {
        3 => ("Trier les formes", "Jouer ensemble", "Aider à trier", "S'entraîner à marcher", "Pousser le chariot", "Jouer sur le tapis", "Empiler les cubes", "Renverser la tour"),
        4 => ("Formen sortieren", "Zusammen spielen", "Beim Sortieren helfen", "Laufen üben", "Wagen schieben", "Auf der Matte spielen", "Klötze stapeln", "Turm umwerfen"),
        5 => ("Infila le forme", "Gioca insieme", "Aiuta con le forme", "Prova a camminare", "Spingi il carretto", "Gioca sul tappetino", "Impila i cubi", "Butta giù la torre"),
        6 => ("Encajar formas", "Jugar juntos", "Ayudar con las formas", "Practicar a andar", "Empujar el carrito", "Jugar en la alfombra", "Apilar bloques", "Tirar la torre"),
        7 => ("Vormen sorteren", "Samen spelen", "Helpen sorteren", "Lopen oefenen", "Kar duwen", "Op de mat spelen", "Blokken stapelen", "Toren omgooien"),
        8 => ("Sortér former", "Leg sammen", "Hjælp med formerne", "Øv dig i at gå", "Skub vognen", "Leg på tæppet", "Stabl klodser", "Vælt tårnet"),
        9 => ("Sortera former", "Lek tillsammans", "Hjälp till att sortera", "Öva på att gå", "Skjut vagnen", "Lek på mattan", "Stapla klossar", "Välta tornet"),
        10 => ("Sorter former", "Lek sammen", "Hjelp til å sortere", "Øv på å gå", "Dytt vognen", "Lek på matta", "Stable klosser", "Velt tårnet"),
        11 => ("Lajittele palikoita", "Leiki yhdessä", "Auta lajittelussa", "Harjoittele kävelyä", "Työnnä kärryä", "Leiki matolla", "Pinoa palikoita", "Kaada torni"),
        14 => ("Encaixar formas", "Brincar juntos", "Ajudar com as formas", "Treinar os passos", "Empurrar o carrinho", "Brincar no tapete", "Empilhar blocos", "Derrubar a torre"),
        _ => ("Sort Shapes", "Play Together", "Help Sort Shapes", "Practice Walking", "Push Wagon", "Bat Toys", "Stack Blocks", "Knock Down Tower")
    };

    private static bool IsToy(uint guid) => guid is PushWagon or ShapeSorter;

    private static PluginToddlerPlay PlayWith(uint toy) =>
        toy switch { PushWagon => PluginToddlerPlay.Wagon, ShapeSorter => PluginToddlerPlay.Sorter, BlockWagon => PluginToddlerPlay.Blocks, _ => PluginToddlerPlay.Gym };

    private string ToyLabel(PluginObject item, bool walks) => item.Guid switch
    {
        PushWagon => walks ? ToyWords.Push : ToyWords.Practice,
        ShapeSorter => ToyWords.Sort,
        BlockWagon => context.GetObjectAttribute(item.ObjectId, 8) < 12 ? ToyWords.Stack : ToyWords.Topple,
        _ => ToyWords.Bat
    };

    private IEnumerable<PluginMenuEntry> ToyMenu(short simId, PluginObject item)
    {
        var lot = context.Simulation;
        if (item.UseCount != 0 || lot.AwayLot || lot.SimlessBuildMode) yield break;
        var play = PlayWith(item.Guid);
        var family = lot.AllSims.Where(AtHome).ToArray();
        if (family.FirstOrDefault(s => s.ObjectId == simId) is not { } self) yield break;
        var walks = PeopleStore.Read(context.NeighborhoodValues).TryGetValue(self.Guid, out var saved) && saved.CanWalk;
        if (self.YouthStage == PluginYouthStage.Toddler)
        {
            if (lot.CanToddlerPlay(simId, play, item.ObjectId)) yield return new($"toy-{simId}-0", ToyLabel(item, walks));
            if (item.Guid != ShapeSorter) yield break;
            foreach (var adult in family.Where(s => Grown(s) && lot.CanToddlerPlay(simId, play, item.ObjectId, s.ObjectId)))
                yield return new($"toy-{simId}-{adult.ObjectId}", $"{ToyWords.Join}.../{adult.Name}");
        }
        else if (item.Guid == ShapeSorter && Grown(self))
            foreach (var child in family.Where(s => s.YouthStage == PluginYouthStage.Toddler && lot.CanToddlerPlay(s.ObjectId, play, item.ObjectId, simId)))
                yield return new($"toy-{child.ObjectId}-{simId}", $"{ToyWords.Help}.../{child.Name}");

        static bool Grown(PluginSimProfile sim) => !sim.Child || sim.YouthStage == PluginYouthStage.Teen;
    }

    private void ChooseToy(short simId, PluginObject item, string entry)
    {
        if (!ToyMenu(simId, item).Any(option => option.Id == entry)) return;
        var ids = entry.Split('-');
        PlayWithToy(short.Parse(ids[1]), item, short.Parse(ids[2]));
    }

    private bool PlayWithToy(short child, PluginObject item, short partner = 0)
    {
        var guid = context.Simulation.AllSims.First(s => s.ObjectId == child).Guid;
        var walks = PeopleStore.Read(context.NeighborhoodValues).TryGetValue(guid, out var saved) && saved.CanWalk;
        return context.Simulation.TryToddlerPlay(child, PlayWith(item.Guid), ToyLabel(item, walks), item.ObjectId, partner);
    }

    private bool FindToy(PluginSimProfile child, long update)
    {
        var toys = context.Simulation.Objects.Where(o => (IsToy(o.Guid) || o.Guid == BlockWagon || o.Guid == PlayMat) &&
            o.Level == child.Level && o.UseCount == 0 && Math.Abs(child.X - o.X) + Math.Abs(child.Y - o.Y) < 20 * 16).ToArray();
        for (var i = 0; i < toys.Length; i++)
            if (PlayWithToy(child.ObjectId, toys[(i + (int)(update / 120 % toys.Length)) % toys.Length])) return true;
        return false;
    }

    private void ToySounds()
    {
        var toys = context.Simulation.ToddlerToys;
        foreach (var toy in toys)
        {
            var last = toysInUse.GetValueOrDefault(toy.Item);
            toysInUse[toy.Item] = toy;
            if (toy.Play == PluginToddlerPlay.Blocks && toy.Placed > (last?.Placed ?? 0)) KeepTower(toy);
            var (sound, cue) = toy.Play switch
            {
                PluginToddlerPlay.Sorter when last?.Placed > 0 && toy.Placed == 0 => ("heirloom-slide.wav", "blocks-out"),
                PluginToddlerPlay.Sorter when toy.Placed > (last?.Placed ?? 0) => ("heirloom-click.wav", "wooden-block"),
                PluginToddlerPlay.Blocks when toy.Placed > (last?.Placed ?? 0) =>
                    context.GetObjectAttribute(toy.Item, 8) == 0 ? ("heirloom-slide.wav", "blocks-out") : ("heirloom-click.wav", "wooden-block"),
                PluginToddlerPlay.Gym when toy.Graphic != 0 && last is not { Graphic: not 0 } => ("heirloom-chimes.wav", "mat-rattle"),
                PluginToddlerPlay.Wagon when toy.Moving && last?.Moving != true => ("heirloom-pulley.wav", "push-wagon"),
                _ => ("", "")
            };
            if (sound != "") context.PlaySoundResource(ChildhoodAssets + sound, toy.Item, cue);
        }
        foreach (var id in toysInUse.Keys.Where(id => toys.All(toy => toy.Item != id)).ToArray()) toysInUse.Remove(id);
    }

    private void KeepTower(PluginToddlerToy toy)
    {
        var stage = context.GetObjectAttribute(toy.Item, 8);
        var next = (short)(stage >= 12 ? 0 : stage + 6);
        var builder = context.Simulation.AllSims.First(s => s.ObjectId == toy.Child).Guid;
        var first = HeirloomValue(toy.Item, 4);
        context.SetObjectAttribute(toy.Item, 8, next);
        WriteHeirloom(toy.Item, next == 0 ? 0 : first == 0 ? builder : first, next == 12 ? builder : 0);
    }
}
