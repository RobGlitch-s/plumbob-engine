namespace SimsEngine.Simulation;

internal static class YouthInteractions
{
    internal const int CarPortal = unchecked((int)0x865a6812);
    internal const int SchoolBus = 0x50ae1b48;

    internal static bool ToddlerCanUse(XPerson toddler, XObject target, int interaction)
    {
        if (toddler.Crib != null || toddler.Huggle != null || toddler.Play != null) return false;
        if (target is XPerson other) return PersonAgeCategory.IsPet(other);
        var type = target.TypeRecord;
        if (type?.Key == SchoolBus || toddler.ToddlerCarry != null) return false;
        var name = type?.Name;
        if (name == null) return true;
        if (name.StartsWith("Toy Box", StringComparison.OrdinalIgnoreCase)) return toddler.Crawl is not { Learned: false };
        if (name.StartsWith("Sofa", StringComparison.OrdinalIgnoreCase)) return interaction == 1;
        return !name.StartsWith("Tub", StringComparison.OrdinalIgnoreCase) &&
               !name.StartsWith("Bathtub", StringComparison.OrdinalIgnoreCase) &&
               !name.StartsWith("Shower", StringComparison.OrdinalIgnoreCase) &&
               !name.StartsWith("Hot Tub", StringComparison.OrdinalIgnoreCase) &&
               !name.StartsWith("Pool Ladder", StringComparison.OrdinalIgnoreCase) &&
               !name.StartsWith("Stair", StringComparison.OrdinalIgnoreCase) &&
               !name.StartsWith("Chair", StringComparison.OrdinalIgnoreCase) &&
               !name.StartsWith("Bench", StringComparison.OrdinalIgnoreCase) &&
               !name.StartsWith("Fridge", StringComparison.OrdinalIgnoreCase) &&
               !name.StartsWith("Refrigerator", StringComparison.OrdinalIgnoreCase) &&
               !name.StartsWith("Sink", StringComparison.OrdinalIgnoreCase) &&
               !name.StartsWith("Toilet", StringComparison.OrdinalIgnoreCase) &&
               !name.StartsWith("Flowers", StringComparison.OrdinalIgnoreCase) &&
               !name.StartsWith("Tabloid", StringComparison.OrdinalIgnoreCase) &&
               !name.StartsWith("Bookshelf", StringComparison.OrdinalIgnoreCase) &&
               !name.StartsWith("Phone -", StringComparison.OrdinalIgnoreCase) &&
               !name.StartsWith("Piano -", StringComparison.OrdinalIgnoreCase) &&
               !name.StartsWith("Computer -", StringComparison.OrdinalIgnoreCase) &&
               !name.StartsWith("Pool Table", StringComparison.OrdinalIgnoreCase) &&
               !name.Equals("Easel", StringComparison.OrdinalIgnoreCase) &&
               !name.Equals("Newspaper", StringComparison.OrdinalIgnoreCase) &&
               !(name.Equals("Aquarium", StringComparison.OrdinalIgnoreCase) && interaction == 0);
    }
}
