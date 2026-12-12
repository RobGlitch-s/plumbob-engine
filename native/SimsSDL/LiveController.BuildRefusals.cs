using System.Text.Json;

namespace SimsSDL;

internal sealed partial class LiveController
{
    private const double BuildRefusalReach = 14.0;
    private const string OutsideLotRefusal = "Nothing can be built here.";
    private CGPoint? _buildRefusalPoint;

    private static string? FoundationRefusalText(string? reason) => reason switch
    {
        "outside-lot" or "unbuildable" => OutsideLotRefusal,
        "uneven" => "Foundations need level ground.",
        "occupied" => "Something is in the way.",
        "pool" => "Foundations can't be built over a pool.",
        "water" => "Foundations can't be built over water.",
        "straddles-edge" => "Something here would end up half on the foundation.",
        "insufficient-funds" => "You can't afford this.",
        "not-a-house" => "Click inside a room to raise the whole house.",
        "no-foundation-edge" => "Steps go against the side of a foundation.",
        "needs-door" => "Steps here would lead to a wall. Put a door in it first.",
        "blocked-by-wall" => "A wall is in the way.",
        _ => null,
    };

    private static string? BasementRefusalText(string? reason) => reason switch
    {
        "outside-lot" or "unbuildable" => OutsideLotRefusal,
        "uneven" => "Basements need level ground.",
        "pool" => "A basement can't go under a pool.",
        "water" => "A basement can't go under water.",
        "blocked" => "Something is in the way.",
        "occupied" => "Empty the basement before filling it in.",
        "too-tall" => "This house is too tall for a basement.",
        "insufficient-funds" => "You can't afford this.",
        _ => null,
    };

    private static string? BuildRefusalText(IReadOnlyDictionary<string, JsonElement>? result)
    {
        if (result?.JsonString("command") is not { } command)
        {
            return null;
        }

        if (command.StartsWith("BASEMENT_", StringComparison.Ordinal))
        {
            return BasementRefusalText(result.JsonString("refused"));
        }

        if (command.StartsWith("FOUNDATION_", StringComparison.Ordinal))
        {
            return FoundationRefusalText(result.JsonString("refused"));
        }

        return command.StartsWith("WALL_", StringComparison.Ordinal)
            && result.JsonInt("error") == SimsEngine.World.WallTool.CrossesFoundationEdge
            && (result.JsonInt("changed") ?? 0) == 0
            ? "Walls can't cross the edge of a foundation."
            : null;
    }

    private void ShowBuildRefusal(string? text)
    {
        CGPoint point = Pointer is { } pointer ? new CGPoint(pointer.X / Scale, pointer.Y / Scale) : default;
        _buildRefusalPoint = text is null ? null : point;
        try
        {
            Ui.CatalogPopup.ShowPlacementError(text, point);
        }
        catch
        {
        }
    }

    private void DismissBuildRefusal()
    {
        if (_buildRefusalPoint is { } shown
            && Pointer is { } pointer
            && Math.Abs(pointer.X / Scale - shown.X) + Math.Abs(pointer.Y / Scale - shown.Y) > BuildRefusalReach)
        {
            ShowBuildRefusal(null);
        }
    }
}
