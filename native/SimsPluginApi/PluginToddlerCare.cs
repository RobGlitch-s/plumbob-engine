namespace SimsNative.Plugins;

public enum PluginToddlerThought { Bottle, Diaper, Potty, Crib, Bath, Toys }

public enum PluginToddlerAction { Snuggle, Kiss, Tickle, Toss, Bottle, Diaper, Talk, Rhyme, Sing, Potty, Peekaboo, Words, Walk }

public enum PluginToddlerPlay { Ask, Cry, Gym, Sorter, Wagon, Blocks }

public sealed record PluginToddlerPair(short Holder, short Toddler, bool Attached)
{
    public bool CanPlay { get; init; }
}

public enum PluginCribAction { PutIn, PickUp, LetOut, Sleep, Wake, Restore }

public sealed record PluginCrib(short Item, short Child, bool Moving, bool Asleep, bool Calling);

public sealed record PluginToddlerToy(short Item, short Child, PluginToddlerPlay Play, short Graphic, int Placed, bool Moving);

public partial interface IPluginSimulation
{
    bool TryShowToddlerNeed(short simId, int durationTicks = 90) => false;
    bool TryShowSimMemory(short simId, uint simGuid, int durationTicks = 90) => false;
    IReadOnlyList<PluginToddlerToy> ToddlerToys => [];
    bool CanToddlerPlay(short child, PluginToddlerPlay play, short target, short partner = 0) => false;
    IReadOnlyList<PluginCrib> Cribs => [];
    bool TryUseCrib(short child, short crib, short caregiver, string title, PluginCribAction action, string sleepTitle) => false;
    bool TryUseNursery(short child, short item, short caregiver, string title, short fridge = 0, int price = 0) => false;
    bool TryToddlerPlay(short child, PluginToddlerPlay play, string title, short target = 0, short partner = 0) => false;
    PluginToddlerPlay? ToddlerPlaying(short child) => null;
    bool TryTakeAwayToddler(short child, string title) => false;
    IReadOnlyList<PluginToddlerPair> CarriedToddlers => [];
    (int Lessons, bool Rhyme) ToddlerSkills(short child, int lessons, bool rhyme) => (lessons, rhyme);
    int ToddlerSteps(short child, int lessons) => lessons;
    bool TookLesson(short child, PluginToddlerAction lesson) => false;
    bool CanHuggle(short actor, short partner) => false;
    bool TryHuggle(short actor, short partner, string title) => false;
    bool TryReadToToddler(short reader, short child, short shelf, PluginInteraction read, string title, string listen) => false;
    bool TryUsePottyChair(short child, short chair, short caregiver, string title) => false;
    bool TryUsePotty(short child, string title) => false;
    bool TryTendToddler(short actor, short child, PluginToddlerAction action, string title) => false;
    bool TryCarryToddler(short actor, short child, bool putDown = false, bool restore = false) => false;
}
