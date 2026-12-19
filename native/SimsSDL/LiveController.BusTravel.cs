using SimsSDL.Core;

namespace SimsSDL;

// "Call Bus to Old Town" on the phone: the server pauses and sends "busTravelMap"; the client opens the
// neighborhood map in travel mode with a local (client-only) dialog token. Picking a house answers with
// the "busTravel" command instead of a game dialog response, and the whole household rides to that house.
internal sealed partial class LiveController
{
    private const string BusTravelTokenPrefix = "plumbob-bus-";
    private int _busTravelMapCounter;

    private static bool IsBusTravelDialog(GameDialog dialog) =>
        dialog.Token.StartsWith(BusTravelTokenPrefix, StringComparison.Ordinal);

    private void OpenBusTravelMap(int mode)
    {
        if (_activeNeighborhoodDialog is not null || _pendingNeighborhood is not null)
        {
            return;
        }

        _busTravelMapCounter++;
        var dialog = GameDialog.LocalPrompt(
            $"{BusTravelTokenPrefix}{_busTravelMapCounter}",
            title: "",
            message: "",
            kind: 0,
            yes: null,
            no: null,
            cancel: null) with { Blocking = false };
        LoadTravelNeighborhood(dialog, mode);
    }
}
