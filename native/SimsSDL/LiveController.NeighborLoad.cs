using System.Text.Json;

namespace SimsSDL;

// Open World, stage 3a: the neighbor lot the camera rests on (or that one of the player's Sims walks onto) is
// loaded for real by the simulation, in place of its picture; it goes back to its picture when the camera and
// the Sims have left it. Only lots that face the town the way their file is laid out (not turned) load.
internal sealed partial class LiveController
{
    private readonly HashSet<int> _loadedNeighborHouses = [];
    private long _neighborLoadCheckAt;
    private int _neighborFocus = -1;
    private long _neighborFocusSince;
    private const long NeighborLoadCheckMs = 500;
    private const long NeighborFocusRestMs = 1500;
    private string? _neighborSyncRequest;
    private string? _neighborRefusedLogged;

    private void UpdateNeighborLoading()
    {
        long now = Environment.TickCount64;
        if (now - _neighborLoadCheckAt < NeighborLoadCheckMs || _neighborSyncRequest is not null)
            return;
        _neighborLoadCheckAt = now;

        if (Renderer.Scene is not { } scene || scene.LotOrigin <= 0 || _neighborLotsShown is not { } key ||
            !_neighborLotsCache.TryGetValue(key, out var images))
        {
            if (_loadedNeighborHouses.Count > 0)
            {
                _loadedNeighborHouses.Clear();
                Renderer.SetHiddenNeighborHouses([]);
            }
            _neighborFocus = -1;
            return;
        }

        var candidates = images
            .Where(i => i.Turns == 0 && i.Footprint is not null)
            .ToList();
        int focus = -1;
        if (Renderer.ViewCenterTile() is { } center)
        {
            foreach (var image in candidates)
            {
                var f = image.Footprint!.Value;
                if (center.X >= f.X && center.X <= f.Z && center.Y >= f.Y && center.Y <= f.W)
                {
                    focus = image.House;
                    break;
                }
            }
        }
        if (focus != _neighborFocus)
        {
            _neighborFocus = focus;
            _neighborFocusSince = now;
        }
        // The camera has to rest on a lot for a moment before it loads (passing over it does not).
        int restingFocus = focus > 0 && now - _neighborFocusSince >= NeighborFocusRestMs ? focus : -1;
        // While the camera is still moving the lot it rested on before stays loaded.
        if (restingFocus < 0 && focus > 0 && _loadedNeighborHouses.Contains(focus))
            restingFocus = focus;

        var lots = candidates.Select(i =>
        {
            var f = i.Footprint!.Value;
            return new Dictionary<string, object?>(StringComparer.Ordinal)
            {
                ["house"] = i.House,
                ["offsetX"] = (int)MathF.Round(i.Offset.X),
                ["offsetY"] = (int)MathF.Round(i.Offset.Y),
                ["minX"] = (int)MathF.Floor(f.X),
                ["minY"] = (int)MathF.Floor(f.Y),
                ["maxX"] = (int)MathF.Ceiling(f.Z),
                ["maxY"] = (int)MathF.Ceiling(f.W),
            };
        }).ToArray();

        _neighborSyncRequest = Send("neighborLot", new Dictionary<string, object?>(StringComparer.Ordinal)
        {
            ["action"] = "sync",
            ["focus"] = restingFocus,
            ["lots"] = lots,
        });
    }

    private void NeighborSyncAnswered(string id, bool ok, IReadOnlyDictionary<string, JsonElement> evt)
    {
        if (id != _neighborSyncRequest)
            return;
        _neighborSyncRequest = null;
        if (!ok || !evt.TryGetValue("result", out var root) || root.ValueKind != JsonValueKind.Object)
        {
            if (!ok) AppLog.Warn($"Open World: neighbor lot sync failed: {(evt.TryGetValue("error", out var error) ? error.ToString() : "?")}");
            return;
        }
        var loaded = new HashSet<int>();
        if (root.TryGetProperty("loaded", out var loadedValue) && loadedValue.ValueKind == JsonValueKind.Array)
            foreach (var entry in loadedValue.EnumerateArray())
                if (entry.TryGetInt32(out int h)) loaded.Add(h);
        string? refusedText = root.TryGetProperty("refused", out var refused) && refused.ValueKind == JsonValueKind.Array && refused.GetArrayLength() > 0
            ? refused.GetRawText() : null;
        if (refusedText is not null && refusedText != _neighborRefusedLogged)
            AppLog.Info($"Open World: neighbor lots not loaded: {refusedText}");
        _neighborRefusedLogged = refusedText;

        if (loaded.SetEquals(_loadedNeighborHouses) || Renderer.Scene is not { } scene || _neighborLotsShown is not { } key ||
            !_neighborLotsCache.TryGetValue(key, out var images))
            return;
        AppLog.Info($"Open World: neighbor lots loaded for real: [{string.Join(", ", loaded.OrderBy(h => h))}]");
        _loadedNeighborHouses.Clear();
        _loadedNeighborHouses.UnionWith(loaded);
        Renderer.SetHiddenNeighborHouses(_loadedNeighborHouses);
        // Sims walk round the pictures only: a lot loaded for real is walked into.
        SendOffLotBlocks(scene, images);
    }
}
