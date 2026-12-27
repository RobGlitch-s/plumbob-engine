using SimsSDL.Core;

namespace SimsSDL;

// The lot's own street tiles on its unbuildable border are corrected to meet the town's streets (crosswalks,
// crossings and corners without lane dashes, a boulevard's strip): the simulation changes the live lot, which is
// drawn again and saved that way (the first save keeps a copy of the lot as it was). Options > Graphics.
internal sealed partial class LiveController
{
    private readonly HashSet<(int House, int X, int Y, ushort Pattern)> _streetFixesSent = [];
    private long _streetFixCheck;

    private void UpdateLotStreetFixes(LotScene scene)
    {
        if (!NeighborhoodLayout.FixLotStreets)
            return;
        long now = Environment.TickCount64;
        if (now - _streetFixCheck < 500)
            return;
        _streetFixCheck = now;
        if (NeighborhoodLayout.Current is not { } layout || layout.House != scene.House)
            return;

        var fixes = layout.StreetFixes()
            .Where(f => !_streetFixesSent.Contains((scene.House, f.X, f.Y, f.Pattern)))
            .ToList();
        if (fixes.Count == 0)
            return;
        foreach (var f in fixes)
            _streetFixesSent.Add((scene.House, f.X, f.Y, f.Pattern));

        var tiles = fixes.Select(f => new[] { f.X, f.Y, (int)f.Pattern }).ToArray();
        try
        {
            _ = Send("streetFloors", new Dictionary<string, object?>(StringComparer.Ordinal) { ["tiles"] = tiles });
            AppLog.Info($"Lot streets: {tiles.Length} street tiles of house {scene.House} set to meet the town's streets.");
        }
        catch (Exception ex)
        {
            AppLog.Warn($"Lot streets: could not send the street fixes: {ex.Message}");
        }
    }
}
