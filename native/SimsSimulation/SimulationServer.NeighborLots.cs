using System.Text.Json;
using SimsEngine.Formats;
using SimsEngine.Simulation;
using SimsEngine.World;

namespace SimsSimulation;

// Open World, stage 3a: a neighbor lot that fits on the world grid next to the open lot is loaded for real
// instead of its picture: its floors and walls are copied onto the town ring where the picture stood and its
// objects are created there, so Sims can walk in and use them. The tiles it covered are kept so unloading puts
// the ring back as it was; the open lot's own file never takes the neighbor (it is unloaded before a save).
internal sealed partial class SimulationServer
{
    private sealed class LoadedNeighborLot
    {
        public required short House { get; init; }
        public required int OffsetX { get; init; }
        public required int OffsetY { get; init; }
        public required (int MinX, int MinY, int MaxX, int MaxY) Area { get; init; }
        public List<short> Objects { get; } = [];
        public List<(ushort Array, int X, int Y, byte[] Previous)> Tiles { get; } = [];
    }

    private readonly Dictionary<short, LoadedNeighborLot> loadedNeighborLots = [];

    private static void NeighborLog(string message) => Console.Error.WriteLine($"Neighbor lots (server): {message}");

    // Ground and second floor: floors (1, 101) and walls (2, 102).
    private static readonly ushort[] NeighborLotArrays = [1, 2, 101, 102];

    private object NeighborLotCommand(JsonElement request)
    {
        var action = request.TryGetProperty("action", out var actionValue) ? actionValue.GetString() : null;
        switch (action)
        {
            case "load":
            {
                short target = request.GetProperty("house").GetInt16();
                int offsetX = request.GetProperty("offsetX").GetInt32();
                int offsetY = request.GetProperty("offsetY").GetInt32();
                return LoadNeighborLot(target, offsetX, offsetY);
            }
            case "unload":
            {
                short target = request.GetProperty("house").GetInt16();
                return new { unloaded = UnloadNeighborLot(target) };
            }
            case "sync":
                return SyncNeighborLots(request);
            default:
                return new { loaded = loadedNeighborLots.Keys.Select(static h => (int)h).ToArray() };
        }
    }

    // The client names the lot the camera rests on (focus, or -1) and every neighbor that could load (its house,
    // its offset on the world grid and its ground). A lot stays loaded while the camera rests on it or one of the
    // player's Sims stands on it; the others go back to their picture.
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

        foreach (short loadedHouse in loadedNeighborLots.Keys.ToList())
            if (!wanted.Contains(loadedHouse)) UnloadNeighborLot(loadedHouse);
        var refused = new List<object>();
        foreach (short target in wanted)
        {
            if (loadedNeighborLots.ContainsKey(target) || !candidates.TryGetValue(target, out var c)) continue;
            try
            {
                var outcome = LoadNeighborLot(target, c.OffsetX, c.OffsetY);
                if (!loadedNeighborLots.ContainsKey(target)) refused.Add(outcome);
            }
            catch (Exception ex)
            {
                NeighborLog($"neighbor lot {target}: not loaded: {ex.Message}");
                refused.Add(new { house = (int)target, reason = ex.Message });
            }
        }
        return new { loaded = loadedNeighborLots.Keys.Select(static h => (int)h).ToArray(), refused };
    }

    private object LoadNeighborLot(short target, int offsetX, int offsetY)
    {
        var current = world ?? throw new InvalidOperationException("There is no loaded native lot.");
        var currentLot = lot ?? throw new InvalidOperationException("There is no loaded native lot.");
        if (LotGrid.Origin <= 0)
            throw new InvalidOperationException("Neighbor lots load only with Open World on.");
        if (target == house || target <= 0)
            throw new ArgumentException("Not a neighbor lot.");
        if (loadedNeighborLots.TryGetValue(target, out var already))
            return new { loaded = true, house = (int)target, objects = already.Objects.Count };

        var userData = Neighborhoods.UserData(profile);
        var path = Path.Combine(userData, "Houses", $"House{target:D2}.iff");
        if (!File.Exists(path))
            throw new FileNotFoundException($"House{target:D2}.iff not found");
        var neighborFile = IffFile.Open(path);
        var library = WorldBootstrap.GetOrLoadGlobalLibrary(game);
        SimulationWorld neighborWorld;
        using (LotGrid.UseFileGrid())
            neighborWorld = SavedLotObjectLoader.Load(neighborFile, registry ?? throw new InvalidOperationException("No catalog."), library, language);

        int file = LotGrid.FileSize, size = LotGrid.Size, origin = LotGrid.Origin;
        int used = neighborWorld.Globals.Length > 23 && neighborWorld.Globals[23] is > 0 and <= 64 ? neighborWorld.Globals[23] : file;
        int activeUsed = current.Globals.Length > 23 && current.Globals[23] is > 0 and <= 64 ? current.Globals[23] : file;
        var area = (MinX: 1 + offsetX, MinY: 1 + offsetY, MaxX: used - 2 + offsetX, MaxY: used - 2 + offsetY);
        if (area.MinX < 1 || area.MinY < 1 || area.MaxX > size - 2 || area.MaxY > size - 2)
            return new { loaded = false, house = (int)target, reason = "outside the world grid" };
        // Lots next to each other share the street between them, so their squares overlap there: tile by tile,
        // the neighbor never writes over the open lot or over another neighbor already loaded.
        bool Taken(int wx, int wy)
        {
            if (wx >= origin && wx < origin + activeUsed && wy >= origin && wy < origin + activeUsed) return true;
            foreach (var other in loadedNeighborLots.Values)
                if (wx >= other.Area.MinX && wx <= other.Area.MaxX && wy >= other.Area.MinY && wy <= other.Area.MaxY) return true;
            return false;
        }
        int skipped = 0;

        var loaded = new LoadedNeighborLot { House = target, OffsetX = offsetX, OffsetY = offsetY, Area = area };

        // Floors and walls, tile by tile. The lot's own street (floors 9-12) is left to the town's street.
        foreach (ushort id in NeighborLotArrays)
        {
            if (neighborFile.Find(ResourceType.Parse("Arry"), id) is not { } sourceChunk ||
                currentLot.Find(ResourceType.Parse("Arry"), id) is not { } targetChunk)
                continue;
            var source = LotArray.Read(neighborFile, sourceChunk);
            var destination = LotArray.Read(currentLot, targetChunk);
            if (source.OldLayout || destination.OldLayout || source.ElementSize != destination.ElementSize ||
                source.Rows < used || source.Width < used || destination.Rows != size || destination.Width != size)
                continue;
            int element = destination.ElementSize;
            var data = destination.Data.ToArray();
            bool floors = id % 100 == 1;
            bool changed = false;
            for (int x = 1; x <= used - 2; x++)
            for (int y = 1; y <= used - 2; y++)
            {
                var value = source.Element(x, y);
                if (floors && element >= 1)
                {
                    int pattern = element >= 2 ? value[0] | (value[1] << 8) : value[0];
                    if (pattern is >= 9 and <= 12) continue;
                }
                int wx = x + offsetX, wy = y + offsetY;
                if (Taken(wx, wy))
                {
                    skipped++;
                    continue;
                }
                var cell = data.AsSpan((wx * size + wy) * element, element);
                if (cell.SequenceEqual(value)) continue;
                loaded.Tiles.Add((id, wx, wy, cell.ToArray()));
                value.CopyTo(cell);
                changed = true;
            }
            if (changed)
                currentLot = currentLot.WithChunkDataResized(ResourceType.Parse("Arry"), id, destination.ToChunkData(data));
        }
        lot = currentLot;
        RefreshWorldRoomMaps(current, currentLot);

        // Objects: each one (or each multi-tile group, by its lead) is created again by its catalog GUID and set
        // down where it stands on the neighbor's lot. Sims and things held in slots are left for later stages.
        int failed = 0;
        foreach (var item in neighborWorld.Objects.Values.OrderBy(static o => o.Id).ToList())
        {
            if (item is XPerson || item[ObjectData.ContainerId] != 0) continue;
            if (item.MultiTileMasterId != 0 && item.MultiTileMasterId != item.Id) continue;
            var position = item.Position;
            if (position.X < 0 || position.Y < 0 || position.Height < 1) continue;
            int tileX = position.X >> 4, tileY = position.Y >> 4;
            if (tileX < 1 || tileY < 1 || tileX > used - 2 || tileY > used - 2) continue;
            if (Taken(tileX + offsetX, tileY + offsetY)) continue;
            uint guid = ResolveCatalogSpawnGuid(item);
            if (guid == 0 || registry?.Find(guid) is null) continue;
            try
            {
                if (CreateNeighborObject(current, guid, (short)(item[ObjectData.Direction] & 6),
                        new ObjectPosition(position.X + offsetX * 16, position.Y + offsetY * 16, position.Height)) is { } created)
                    loaded.Objects.Add(created);
                else failed++;
            }
            catch (Exception ex)
            {
                failed++;
                NeighborLog($"neighbor lot {target}: object 0x{guid:X8} not placed: {ex.Message}");
            }
        }

        loadedNeighborLots[target] = loaded;
        NeighborLog($"neighbor lot {target}: loaded at {offsetX},{offsetY} with {loaded.Tiles.Count} tiles and {loaded.Objects.Count} objects ({failed} not placed, {skipped} tile values left to the lots already there)");
        Export();
        return new { loaded = true, house = (int)target, objects = loaded.Objects.Count, failed };
    }

    private short? CreateNeighborObject(SimulationWorld current, uint guid, short direction, ObjectPosition destination)
    {
        using var savedTypes = current.BeginSavedObjectTypeRegistrationScope();
        var group = current.ObjectGroupFactory?.Invoke(unchecked((int)guid));
        if (group is { Count: 0 }) return null;
        XObject item;
        if (group is { Count: > 0 }) item = group[0];
        else
        {
            item = current.ObjectFactory?.Invoke(unchecked((int)guid)) ?? throw new InvalidOperationException("no definition");
            item.Position = new ObjectPosition(-16, -16, destination.Height);
            current.Add(item);
            current.InitializeCreatedObject(item);
        }
        var members = group ?? [item];
        current.FaceCreatedObject(item, members, direction);
        current.CanPlaceObjectFromEditor(item, destination, out var referenceObject, out var referenceSlot);
        try
        {
            current.PlaceCreatedObjectFromEditor(item, destination, referenceObject, referenceSlot);
        }
        catch
        {
            current.SellObject(item);
            throw;
        }
        return item.Id;
    }

    private bool UnloadNeighborLot(short target)
    {
        if (!loadedNeighborLots.Remove(target, out var loaded)) return false;
        if (world is { } current)
        {
            foreach (short id in loaded.Objects)
            {
                try
                {
                    if (current.ObjectById(id) is { } item && item is not XPerson)
                    {
                        current.SellObject(item);
                        audio?.RemoveOwner(id);
                    }
                }
                catch (Exception ex)
                {
                    NeighborLog($"neighbor lot {target}: object {id} not removed: {ex.Message}");
                }
            }
        }
        if (lot is { } currentLot && loaded.Tiles.Count > 0)
        {
            int size = LotGrid.Size;
            foreach (var group in loaded.Tiles.GroupBy(static t => t.Array))
            {
                if (currentLot.Find(ResourceType.Parse("Arry"), group.Key) is not { } chunk) continue;
                var array = LotArray.Read(currentLot, chunk);
                if (array.Rows != size || array.Width != size) continue;
                var data = array.Data.ToArray();
                int element = array.ElementSize;
                foreach (var (_, x, y, previous) in group)
                    previous.CopyTo(data.AsSpan((x * size + y) * element, element));
                currentLot = currentLot.WithChunkDataResized(ResourceType.Parse("Arry"), group.Key, array.ToChunkData(data));
            }
            lot = currentLot;
            if (world is { } refreshed) RefreshWorldRoomMaps(refreshed, currentLot);
        }
        NeighborLog($"neighbor lot {target}: unloaded");
        return true;
    }

    // Before the open lot is written (or another lot opens) every neighbor goes back to the town ring, so its
    // floors, walls and objects never end up in the open lot's file.
    private void UnloadAllNeighborLots()
    {
        foreach (short target in loadedNeighborLots.Keys.ToList())
            UnloadNeighborLot(target);
    }
}
