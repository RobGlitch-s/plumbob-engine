namespace SimsSimulation;

/// <summary>
/// Finds the lots that sit next to a house on the neighborhood map, so the lot view can draw them
/// around the active lot. The Sims 1 has no real lot layout, so the map position stands in for one.
/// </summary>
internal static class NearbyLots
{
    internal sealed record Lot(int House, int CellX, int CellY, float MapDistance, string HousePath, bool Community);

    // LotLocations string tables to search, in order. 1 is the main town (4 when the Unleashed layout is in use).
    private static readonly ushort[] LocationTables = [1, 4, 2, 3, 5, 7];

    internal static IReadOnlyList<Lot> Find(string userPath, string gameRoot, int house, int maxCount = 4, float maxMapDistance = 170f)
    {
        if (house <= 0 || house == 99 || maxCount <= 0)
            return [];

        var tables = new List<ushort>(LocationTables.Length);
        if (NeighborhoodExport.UnleashedInstalled && Neighborhoods.ImportedLayout(userPath) != "classic")
            tables.Add(4);
        foreach (var id in LocationTables)
            if (!tables.Contains(id))
                tables.Add(id);

        foreach (var id in tables)
        {
            List<(int Index, int House, int X, int Y)> locations;
            try
            {
                locations = NeighborhoodExport.ReadLotLocations(userPath, gameRoot, id).ToList();
            }
            catch
            {
                continue;
            }

            int selfIndex = locations.FindIndex(l => l.House == house);
            if (selfIndex < 0)
                continue;

            var self = locations[selfIndex];
            var zoning = NeighborhoodExport.ReadZoningDictionary(userPath, gameRoot);
            var taken = new HashSet<(int, int)>();
            var result = new List<Lot>();
            foreach (var other in locations
                .Where(l => l.House != house && l.House != 99)
                .Select(l => (Location: l, Distance: MathF.Sqrt((l.X - self.X) * (float)(l.X - self.X) + (l.Y - self.Y) * (float)(l.Y - self.Y))))
                .OrderBy(l => l.Distance))
            {
                if (result.Count >= maxCount || other.Distance > maxMapDistance)
                    break;

                // The map is drawn from the default lot camera: screen right is +x -y, screen down is +x +y.
                float mapX = other.Location.X - self.X;
                float mapY = other.Location.Y - self.Y;
                float worldX = mapX + 2f * mapY;
                float worldY = 2f * mapY - mapX;
                if (MathF.Abs(worldX) < 1e-3f && MathF.Abs(worldY) < 1e-3f)
                    continue;
                // Snap the direction to one of the eight lots around this one.
                double angle = Math.Atan2(worldY, worldX);
                int sector = (int)Math.Round(angle / (Math.PI / 4.0));
                sector = ((sector % 8) + 8) % 8;
                (int cellX, int cellY) = sector switch
                {
                    0 => (1, 0),
                    1 => (1, 1),
                    2 => (0, 1),
                    3 => (-1, 1),
                    4 => (-1, 0),
                    5 => (-1, -1),
                    6 => (0, -1),
                    _ => (1, -1),
                };
                if (!taken.Add((cellX, cellY)))
                    continue;

                if (NeighborhoodEdits.IsBulldozed(userPath, other.Location.House, gameRoot))
                {
                    taken.Remove((cellX, cellY));
                    continue;
                }

                string? path = NeighborhoodExport.ResolveUserFile(userPath, gameRoot,
                    Path.Combine("Houses", $"House{other.Location.House:D2}.iff"));
                if (path is null || !File.Exists(path))
                {
                    taken.Remove((cellX, cellY));
                    continue;
                }

                bool residential = zoning.TryGetValue((short)other.Location.House, out var zone) && zone == 0;
                bool community = zone == 1 || (!residential && NeighborhoodExport.IsCommunityMap(id));
                result.Add(new Lot(other.Location.House, cellX, cellY, other.Distance, path, community));
            }

            return result;
        }

        return [];
    }

    internal sealed record MapLot(int House, int X, int Y, string HousePath, bool Community);

    // Every lot on the neighborhood map that holds a house, with its position on the map, plus the map's
    // LotLocations table and the active house's own position. CustomArt is set when the neighborhood uses its
    // own map picture (a custom town), whose streets are not known.
    internal sealed record TownMap(ushort Table, int SelfX, int SelfY, bool CustomArt, IReadOnlyList<MapLot> Lots);

    internal static TownMap? Town(string userPath, string gameRoot, int house)
    {
        if (house <= 0 || house == 99)
            return null;

        var tables = new List<ushort>(LocationTables.Length);
        if (NeighborhoodExport.UnleashedInstalled && Neighborhoods.ImportedLayout(userPath) != "classic")
            tables.Add(4);
        foreach (var id in LocationTables)
            if (!tables.Contains(id))
                tables.Add(id);

        foreach (var id in tables)
        {
            List<(int Index, int House, int X, int Y)> locations;
            try
            {
                locations = NeighborhoodExport.ReadLotLocations(userPath, gameRoot, id).ToList();
            }
            catch
            {
                continue;
            }

            int selfIndex = locations.FindIndex(l => l.House == house);
            if (selfIndex < 0)
                continue;

            var self = locations[selfIndex];
            var zoning = NeighborhoodExport.ReadZoningDictionary(userPath, gameRoot);
            var lots = new List<MapLot>();
            foreach (var other in locations)
            {
                if (other.House == house || other.House == 99)
                    continue;
                if (NeighborhoodEdits.IsBulldozed(userPath, other.House, gameRoot))
                    continue;
                string? path = NeighborhoodExport.ResolveUserFile(userPath, gameRoot,
                    Path.Combine("Houses", $"House{other.House:D2}.iff"));
                if (path is null || !File.Exists(path))
                    continue;
                bool residential = zoning.TryGetValue((short)other.House, out var zone) && zone == 0;
                bool community = zone == 1 || (!residential && NeighborhoodExport.IsCommunityMap(id));
                lots.Add(new MapLot(other.House, other.X, other.Y, path, community));
            }

            bool customArt = id is 1 or 4 && Neighborhoods.CustomMap(userPath) is not null;
            return new TownMap(id, self.X, self.Y, customArt, lots);
        }

        return null;
    }
}
