namespace SimsNative.Plugins;

/// <summary>
/// API version 8: an age offered in Create a Sim beside Child and Adult. Its Sims are adults to the game. They choose
/// among the installed heads whose names contain one of <paramref name="Heads"/>, and among all adult clothes with
/// those matching <paramref name="Bodies"/> first. <paramref name="Key"/> is 1 to 32 lowercase letters, digits or
/// hyphens, and matches the pack's <see cref="PluginCreationAgeButton"/>.
/// </summary>
public sealed record PluginCreationAge(string Key, IReadOnlyList<string> Heads, IReadOnlyList<string> Bodies)
{
    public string[] ToddlerOutfits { get; init; } = [];

    public static bool IsKey(string? key) => key is { Length: > 0 and <= 32 } and not ("adult" or "child") &&
        key.All(c => char.IsAsciiLetterLower(c) || char.IsAsciiDigit(c) || c == '-');
}

/// <summary>A Sim the player just made with a pack's own <see cref="PluginCreationAge"/>.</summary>
public sealed record PluginCreatedSim(uint Guid, string Name, bool Female)
{
    public int? ToddlerOutfit { get; init; }
}

/// <summary>The button for a <see cref="PluginCreationAge"/>, with its hover text in the player's language.</summary>
public sealed record PluginCreationAgeButton(string Key, string Label, PluginGlyph Glyph)
{
    public string? ToddlerLabel { get; init; }
}

/// <summary>
/// A flat drawing the host shades like the game's own buttons, in every size and state. The shapes are outlines in a box
/// of <paramref name="Width"/> by <paramref name="Height"/>, written as SVG path data with absolute M, L and C only.
/// <paramref name="Behind"/> lies behind the figure and darkens where they meet.
/// </summary>
public sealed record PluginGlyph(float Width, float Height, string Figure, string? Behind = null);
