using System.Text.Json;
using SimsEngine.Formats;
using SimsEngine.Simulation;
using SimsEngine.World;

namespace SimsSimulation;

// Open World, stage 3: a neighbor lot the camera rests on (or that one of the player's Sims walks onto) is opened
// for real beside the open lot, as a world of its own: read from its own file on its own saved grid, with its
// objects as they were saved and its family living there, ticking on the same clock as the open lot. Each lot
// keeps its own grid, so the 128-tile limit of one grid never joins them and each one saves to its own file.
internal sealed partial class SimulationServer
{
    private sealed class NeighborWorld
    {
        public required short House { get; init; }
        public required int OffsetX { get; init; }
        public required int OffsetY { get; init; }
        public required SimulationWorld World { get; init; }
        public required IffFile Lot { get; set; }
        public required string LotPath { get; init; }
        public long Ticks;
        public string? LastScene;
    }

    private long neighborSceneRevision = 2_000_000;
    private const int NeighborSceneEveryTicks = 30;

    private readonly Dictionary<short, NeighborWorld> neighborWorlds = [];

    private static void NeighborLog(string message) => Console.Error.WriteLine($"Neighbor lots (server): {message}");

    private object NeighborLotCommand(JsonElement request)
    {
        var action = request.TryGetProperty("action", out var actionValue) ? actionValue.GetString() : null;
        switch (action)
        {
            case "sync":
                return SyncNeighborLots(request);
            case "unload":
                return new { unloaded = UnloadNeighborWorld(request.GetProperty("house").GetInt16()) };
            default:
                return new { loaded = neighborWorlds.Keys.Select(static h => (int)h).ToArray() };
        }
    }

    // The client names the lot the camera rests on (focus, or -1) and every neighbor that could open (its house,
    // its offset in the open lot's tiles and its ground). A lot stays open while the camera rests on it or one of
    // the player's Sims stands on its ground; the others go back to their picture.
    private object SyncNeighborLots(JsonElement request)
    {
        if (world is not { } current || LotGrid.Origin <= 0)
        {
            UnloadAllNeighborLots();
            return new { loaded = Array.Empty<int>() };
        }
        int focus = request.TryGetProperty("focus", out var focusValue) && focusValue.TryGetInt32(out var f) ? f : -1;
        var candidates = new Dictionary<short, (int OffsetX, int OffsetY, int MinX, int MinY, int MaxX, int MaxY)>();
        if (request.TryGetProperty("lots", out var lotsValue) && lotsValue.ValueKind == JsonValueKind.Array)
            foreach (var entry in lotsValue.EnumerateArray())
                candidates[entry.GetProperty("house").GetInt16()] = (entry.GetProperty("offsetX").GetInt32(), entry.GetProperty("offsetY").GetInt32(),
                    entry.GetProperty("minX").GetInt32(), entry.GetProperty("minY").GetInt32(), entry.GetProperty("maxX").GetInt32(), entry.GetProperty("maxY").GetInt32());

        var wanted = new HashSet<short>();
        if (focus > 0 && candidates.ContainsKey((short)focus)) wanted.Add((short)focus);
        foreach (var person in current.Objects.Values.OfType<XPerson>())
        {
            if (!IsControllableHuman(person)) continue;
            int tx = person.Position.X >> 4, ty = person.Position.Y >> 4;
            foreach (var (candidate, c) in candidates)
                if (tx >= c.MinX && tx <= c.MaxX && ty >= c.MinY && ty <= c.MaxY) wanted.Add(candidate);
        }

        foreach (short open in neighborWorlds.Keys.ToList())
            if (!wanted.Contains(open)) UnloadNeighborWorld(open);
        var refused = new List<object>();
        foreach (short target in wanted)
        {
            if (neighborWorlds.ContainsKey(target) || !candidates.TryGetValue(target, out var c)) continue;
            try
            {
                OpenNeighborWorld(target, c.OffsetX, c.OffsetY);
            }
            catch (Exception ex)
            {
                NeighborLog($"lot {target}: not opened: {ex.Message}");
                refused.Add(new { house = (int)target, reason = ex.Message });
            }
        }
        return new { loaded = neighborWorlds.Keys.Select(static h => (int)h).ToArray(), refused };
    }

    private void OpenNeighborWorld(short target, int offsetX, int offsetY)
    {
        var current = world ?? throw new InvalidOperationException("There is no loaded native lot.");
        if (target == house || target <= 0) throw new ArgumentException("Not a neighbor lot.");
        var userData = Neighborhoods.UserData(profile);
        var path = Path.Combine(userData, "Houses", $"House{target:D2}.iff");
        if (!File.Exists(path)) throw new FileNotFoundException($"House{target:D2}.iff not found");

        var started = System.Diagnostics.Stopwatch.StartNew();
        WorldBootstrap setup;
        using (LotGrid.UseFileGrid())
        {
            setup = WorldBootstrap.Load(game, path, language, () => speed == 0, target,
                autonomyForced: true, existingRegistry: registry, configureGrid: false);
        }
        var neighbor = setup.World;
        // One clock for the town: the neighbor's hour is the open lot's.
        neighbor.Clock.Restore(current.Clock.Hour, current.Clock.Minute, 0);
        neighborWorlds[target] = new NeighborWorld
        {
            House = target,
            OffsetX = offsetX,
            OffsetY = offsetY,
            World = neighbor,
            Lot = setup.Lot,
            LotPath = path,
        };
        ExportNeighborScene(neighborWorlds[target]);
        int residents = neighbor.Objects.Values.OfType<XPerson>().Count();
        NeighborLog($"lot {target}: opened beside the open lot at {offsetX},{offsetY} in {started.ElapsedMilliseconds} ms " +
            $"({neighbor.Objects.Count} objects, {residents} Sims)");
    }

    // Called once per simulation tick of the open lot: every open neighbor advances one tick too, on its own grid.
    private void TickNeighborWorlds()
    {
        if (neighborWorlds.Count == 0) return;
        foreach (var neighbor in neighborWorlds.Values.ToList())
        {
            try
            {
                using (LotGrid.UseFileGrid())
                {
                    var control = new SimulationClockControl(1, 1, 1);
                    neighbor.World.AdvanceSimulationTick(control, 0, neighbor.World.Clock.Ticks);
                }
                neighbor.Ticks++;
                // Live scenes of the neighbor are not sent until the renderer draws them in a layer of their own
                // (each export takes about 110 ms).
                if (NeighborSceneEveryTicks > 0 && neighbor.Ticks % NeighborSceneEveryTicks == 0)
                    ExportNeighborScene(neighbor);
                if (neighbor.Ticks % 1800 == 0)
                    NeighborLog($"lot {neighbor.House}: {neighbor.Ticks} ticks, clock {neighbor.World.Clock.Hour:D2}:{neighbor.World.Clock.Minute:D2}");
            }
            catch (Exception ex)
            {
                NeighborLog($"lot {neighbor.House}: stopped after an error: {ex.Message}");
                neighborWorlds.Remove(neighbor.House);
            }
        }
    }

    // The open neighbor is drawn as a picture of its live world (its family moving about), exported now and then
    // the way the lot pictures are and sent to the client, which redraws that lot's picture from it.
    private void ExportNeighborScene(NeighborWorld neighbor)
    {
        if (registry is null) return;
        try
        {
            var directory = Path.Combine(SceneDirectory, "neighbors");
            Directory.CreateDirectory(directory);
            string scenePath;
            var exportTimer = System.Diagnostics.Stopwatch.StartNew();
            using (LotGrid.UseFileGrid())
            try
            {
                SceneExporter.GroundFloorDepth = true;
                // Seen the way the open lot is: the same floor, walls (up, down or cut away) and roofs, with its Sims.
                int stories = Math.Clamp(SceneExporter.Stories(neighbor.Lot, neighbor.World), 1, LotGeometry.MaxSupportedStories);
                int level = Math.Clamp(viewLevel, 1, stories);
                scenePath = SceneExporter.Export(neighbor.Lot, neighbor.World, registry, game, directory, neighbor.House,
                    ++neighborSceneRevision, viewLevel: level, wallMode: wallMode, cameraOrientation: cameraOrientation,
                    roofsVisible: roofsVisible, allowPlumbbob: false, lotThumbnail: true, thumbnailPeople: true);
            }
            finally
            {
                SceneExporter.GroundFloorDepth = false;
            }
            if (neighbor.LastScene is { } previous && previous != scenePath)
            {
                try { File.Delete(previous); } catch { }
            }
            neighbor.LastScene = scenePath;
            if (neighborSceneRevision % 50 == 0)
                NeighborLog($"lot {neighbor.House}: live picture exported in {exportTimer.ElapsedMilliseconds} ms");
            Write(new { type = "neighborScene", house = (int)neighbor.House, scene = scenePath, offsetX = neighbor.OffsetX, offsetY = neighbor.OffsetY });
        }
        catch (Exception ex)
        {
            NeighborLog($"lot {neighbor.House}: picture not exported: {ex.Message}");
        }
    }

    private bool UnloadNeighborWorld(short target)
    {
        if (!neighborWorlds.Remove(target, out var neighbor)) return false;
        if (neighbor.LastScene is { } last)
        {
            try { File.Delete(last); } catch { }
        }
        NeighborLog($"lot {target}: closed after {neighbor.Ticks} ticks");
        return true;
    }

    // Before the open lot is written (or another lot opens) the neighbors beside it close.
    private void UnloadAllNeighborLots()
    {
        foreach (short target in neighborWorlds.Keys.ToList())
            UnloadNeighborWorld(target);
    }
}
