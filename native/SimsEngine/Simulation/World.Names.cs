namespace SimsEngine.Simulation;

public sealed partial class SimulationWorld
{
    public static bool IsInternalUserLabel(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return true;
        var label = value.AsSpan().Trim();
        if (!label.StartsWith("user", StringComparison.OrdinalIgnoreCase)) return false;
        var suffix = label[4..];
        if (suffix.StartsWith("_")) suffix = suffix[1..];
        return !suffix.IsEmpty && !suffix.ContainsAnyExceptInRange('0', '9');
    }

    public static string CharacterName(string? preferred, string? fallback, string? label = null)
    {
        if (!IsInternalUserLabel(preferred)) return preferred!;
        if (!IsInternalUserLabel(fallback)) return fallback!;
        if (label is null) return "";
        var split = label.IndexOf(" - ", StringComparison.Ordinal);
        if (split > 0 && IsInternalUserLabel(label[..split])) label = label[(split + 3)..].Trim();
        return IsInternalUserLabel(label) ? "" : label;
    }

    public string SimDisplayName(XPerson person)
    {
        if (!IsInternalUserLabel(person.Name)) return person.Name!;
        Neighbors.TryGetValue(person[PersonData.NeighborId], out var neighbor);
        var name = CharacterName(neighbor?.Name, person.TypeRecord?.CatalogName);
        if (name.Length != 0) return name;
        var key = person.TypeRecord?.Key ?? neighbor?.TypeRecordKey ?? 0;
        var entry = ObjectRegistry?.Find(unchecked((uint)key));
        try
        {
            name = CharacterName(entry?.CatalogString(0, Language), Language == 1 ? null : entry?.CatalogString(0, 1));
        }
        catch (InvalidDataException) { }
        return CharacterName(name, null, person.TypeRecord?.Name);
    }
}
