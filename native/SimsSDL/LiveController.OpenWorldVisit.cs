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
}
