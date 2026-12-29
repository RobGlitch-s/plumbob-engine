using System.Text.Json;
using SimsSDL.Client;
using SimsSDL.Core;

namespace SimsSDL;

// Open World visits on foot: "Visit Lot" on a neighbor's ground asks who goes (the selected Sim or the whole
// family); the answer sends the walkers there ("openWorldVisit"), and the lot opens when they arrive.
internal sealed partial class LiveController
{
    private void AskOpenWorldVisit(IReadOnlyDictionary<string, JsonElement> evt)
    {
        if (evt.JsonInt("house") is not int house || evt.JsonInt("x") is not int x || evt.JsonInt("y") is not int y)
            return;
        int level = evt.JsonInt("level") ?? 1;
        string sim = evt.JsonString("sim") is { Length: > 0 } name ? name : "Sim";
        string lot = evt.JsonString("lot") is { Length: > 0 } lotName ? UiText.T(lotName) : UiText.T($"House {house}");
        PresentLocalConfirmation(
            "Visit Lot",
            $"Who is going to visit {lot}?",
            $"Only {sim}",
            "Whole Family",
            Strings.CancelButton(),
            code =>
            {
                if (code > 1)
                    return;
                _ = Send("openWorldVisit", new Dictionary<string, object?>(StringComparer.Ordinal)
                {
                    ["house"] = house,
                    ["x"] = x,
                    ["y"] = y,
                    ["level"] = level,
                    ["whole"] = code == 1,
                });
            });
    }

    // A click on a lot beyond the open lot's ground (far in the town): asks the simulation to visit it.
    private bool AskVisitBeyondGround(System.Numerics.Vector2 point)
    {
        if (Renderer.Scene is not { LotOrigin: > 0 } || Renderer.TownTileAt(point, SimdCanvas) is not { } tile ||
            _neighborLotsShown is not { } key || !_neighborLotsCache.TryGetValue(key, out var images))
            return false;
        foreach (var image in images)
        {
            if (image.Footprint is not { } f || tile.X < f.X || tile.X > f.Z || tile.Y < f.Y || tile.Y > f.W)
                continue;
            return Send("openWorldVisitAt", new Dictionary<string, object?>(StringComparer.Ordinal)
            {
                ["x"] = (int)MathF.Floor(tile.X),
                ["y"] = (int)MathF.Floor(tile.Y),
            }) is not null;
        }
        return false;
    }
}
