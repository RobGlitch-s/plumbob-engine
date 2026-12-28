namespace SimsEngine.Simulation;

public enum ToddlerThought { Bottle, Diaper, Potty, Crib, Bath, Toys, Caregiver }

public static class ToddlerThoughts
{
    private const float Low = -20;
    private const short Balloon = 100;

    private static readonly Motive[] Needs =
        [Motive.Hunger, Motive.Bladder, Motive.Hygiene, Motive.Energy, Motive.Fun, Motive.Social, Motive.Comfort];

    public static bool IsNeed(int spriteId) => spriteId is >= 200 and < 300;

    public static Motive MostUrgent(XPerson toddler) => Needs.MinBy(need => toddler.Motives[(int)need]);

    public static ToddlerThought For(XPerson toddler, Motive need) => need switch
    {
        Motive.Hunger => ToddlerThought.Bottle,
        Motive.Bladder => toddler.PottyLessons >= 3 ? ToddlerThought.Potty : ToddlerThought.Diaper,
        Motive.Hygiene => ToddlerThought.Bath,
        Motive.Energy => ToddlerThought.Crib,
        Motive.Fun => ToddlerThought.Toys,
        _ => ToddlerThought.Caregiver
    };

    public static XPerson? Favorite(SimulationWorld world, XPerson toddler) => world.WalkOrder.OfType<XPerson>()
        .Where(sim => sim != toddler && sim[PersonData.IsGhost] == 0 && !PersonAgeCategory.IsPet(sim) &&
            sim[PersonData.IsPersonAtWorkSchool] == 0 && sim.TypeRecord != null &&
            (!PersonAgeCategory.IsChild(sim) || sim.Youth == YouthStage.Teen) &&
            sim[PersonData.FamilyNumber] == toddler[PersonData.FamilyNumber])
        .MaxBy(sim => world.Neighbors.TryGetValue(toddler[PersonData.NeighborId], out var self) &&
            self.Relationships.Count(sim[PersonData.NeighborId]) > 0 ? self.Relationships.Get(sim[PersonData.NeighborId], 0) : 0);

    public static bool Show(SimulationWorld world, XPerson toddler, ObjectRuntimeSlot slot, bool asking = false)
    {
        var need = MostUrgent(toddler);
        if (toddler.Motives[(int)need] > Low) return false;
        var thought = For(toddler, need);
        if (thought == ToddlerThought.Caregiver)
        {
            if (Favorite(world, toddler)?.TypeRecord is not { } face) return false;
            slot.SetSelectorSprite(face.Key);
        }
        else if (world.ToddlerThoughts.TryGetValue(thought, out var picture))
            slot.SetRendererSprite(picture.Id, picture.Frames, false, 0, 0, false);
        else return false;
        slot.WriteWord(0x2c, asking ? Balloon + 2 : Balloon);
        slot.WriteWord(0x30, 0);
        slot.WriteWord(0x38, 1);
        return true;
    }
}
