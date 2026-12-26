using SimsEngine.Formats;
using SimsEngine.Simulation;

namespace SimsEngine.World;

public sealed record PoolToolResult(bool Applied, string Command, int Changed, int Charge, string? Refused,
    bool InsufficientFunds, int Budget);

public sealed class PoolTool(SimulationWorld world, LotFloors floors, LotPool pools, LotTiles tiles,
    LotTerrain terrain, LotWalls walls, FloorCatalog catalog, IFamilyBudget budget, Func<int, bool>? isPoolAccessory = null, LotWater? water = null)
{
    public const int ExpenseCategory = 7;
    private const ushort PoolPattern = 65535;
    private const int CursorObjectType = 9;
    private const int WindowBuildModeType = 2;
    private const int PoolAccessoryBuildModeType = 7;

    public PoolToolResult Rectangle(int fromX, int fromY, int toX, int toY, bool erase)
    {
        if (floors.Level != 1) throw new ArgumentException("Pools can only be edited on the ground floor");
        var left = Math.Min(fromX, toX);
        var right = Math.Max(fromX, toX);
        var top = Math.Min(fromY, toY);
        var bottom = Math.Max(fromY, toY);
        if (left < 1 || top < 1 || right >= LotWalls.Size - 1 || bottom >= LotWalls.Size - 1)
            return Refused("outside-lot");

        var reference = terrain.Corners(fromX, fromY).ToArray();
        HashSet<(int X, int Y)> checkedPool = [];
        var changed = new List<(int X, int Y)>();
        for (var x = left; x <= right; x++)
        for (var y = top; y <= bottom; y++)
        {
            if (pools.IsPool(x, y, 1) != erase) continue;
            if (!tiles.InsideLot(x, y) || (!erase && (!tiles.Buildable(x, y, 1) || !SameCorners(x, y, reference)))) return Refused("unbuildable");
            if (!erase && water?.IsWater(x, y, 1) == true) return Refused("water");
            if (!erase && world.LotFoundation?.Occupies(x, y) == true) return Refused("foundation");
            if (!erase && world.ObjectsAtTile(x, y, 1).Any(item =>
                    item[ObjectData.Hidden] == 0 && item.Definition[(int)ObjdField.Type] != CursorObjectType &&
                    !(item.Definition[(int)ObjdField.RoomSort] == 0 &&
                      (item.Definition[(int)ObjdField.BuildModeType] == WindowBuildModeType || item.TypeRecord?.AutonomyAlternativeTypeFlag == WindowBuildModeType))))
                return Refused("occupied");
            if (erase && DepoolRefusal(x, y, checkedPool) is { } refusal) return Refused(refusal);
            if (!erase && WallBlocks(x, y, left, top, right, bottom)) return Refused("blocked-by-wall");
            changed.Add((x, y));
        }

        if (changed.Count == 0) return Refused(erase ? "not-pool" : "already-pool");

        var price = catalog.Price(PoolPattern);
        var charge = erase ? 0 : checked(price * changed.Count);
        if (charge > budget.ReadFamilyBudget()) return Refused("insufficient-funds", insufficientFunds: true);

        foreach (var (x, y) in changed)
        {
            if (erase) pools.RemovePool(x, y);
            else pools.AddPool(x, y);
            floors[x, y] = erase ? (ushort)0 : PoolPattern;
        }
        pools.RebuildDeck(tiles, terrain, walls, (x, y) => world.ObjectsAtTile(x, y, 1)
            .Any(item => item[ObjectData.Hidden] == 0 && item.Definition[(int)ObjdField.Type] != CursorObjectType));
        if (charge != 0) budget.AlterFamilyBudget(ExpenseCategory, charge);
        return new PoolToolResult(true, erase ? "POOL_ERASE" : "POOL_RECT", changed.Count, charge, null, false,
            budget.ReadFamilyBudget());
    }

    private string? DepoolRefusal(int x, int y, HashSet<(int X, int Y)> checkedPool)
    {
        if (checkedPool.Add((x, y)))
        {
            Queue<(int X, int Y)> pending = new();
            pending.Enqueue((x, y));
            while (pending.TryDequeue(out var tile))
            {
                if (world.ObjectsAtTile(tile.X, tile.Y, 1).Any(item => item is XPerson))
                    return "pool-room-not-empty";
                Visit(tile.X - 1, tile.Y);
                Visit(tile.X + 1, tile.Y);
                Visit(tile.X, tile.Y - 1);
                Visit(tile.X, tile.Y + 1);
            }

            void Visit(int tx, int ty)
            {
                if (pools.IsPool(tx, ty, 1) && checkedPool.Add((tx, ty))) pending.Enqueue((tx, ty));
            }
        }
        return world.ObjectsAtTile(x, y, 1).Any(item =>
                item[ObjectData.Hidden] == 0 && item.Definition[(int)ObjdField.Type] != CursorObjectType &&
                ((item.Definition[(int)ObjdField.RoomSort] == 0 &&
                  (item.Definition[(int)ObjdField.BuildModeType] == PoolAccessoryBuildModeType || item.TypeRecord?.AutonomyAlternativeTypeFlag == PoolAccessoryBuildModeType)) ||
                 (isPoolAccessory?.Invoke(item.TypeRecord?.Key ?? 0) ?? false)))
            ? "pool-accessory"
            : null;
    }

    private bool WallBlocks(int x, int y, int left, int top, int right, int bottom)
    {
        if ((walls[x, y][0] & 0x30) != 0) return true;
        (int Dx, int Dy)[] directions = [(-1, 0), (0, -1), (1, 0), (0, 1)];
        foreach (var (dx, dy) in directions)
        {
            var nx = x + dx;
            var ny = y + dy;
            var inside = nx >= left && nx <= right && ny >= top && ny <= bottom;
            if (!inside && !pools.IsPool(nx, ny, 1)) continue;
            var edge = dx < 0 ? walls[x, y][0] & 1
                : dy < 0 ? walls[x, y][0] & 2
                : dx > 0 ? (walls[x, y][0] & 4) | (walls[nx, ny][0] & 1)
                : (walls[x, y][0] & 8) | (walls[nx, ny][0] & 2);
            if (edge != 0) return true;
        }
        return false;
    }

    private bool SameCorners(int x, int y, byte[] reference)
    {
        if (reference[0] != reference[1] || reference[0] != reference[2] || reference[0] != reference[3]) return false;
        var corners = terrain.Corners(x, y);
        return corners[0] == reference[0] && corners[1] == reference[1] && corners[2] == reference[2] && corners[3] == reference[3];
    }

    private PoolToolResult Refused(string reason, bool insufficientFunds = false) =>
        new(false, reason == "not-pool" ? "POOL_ERASE" : "POOL_RECT", 0, 0, reason, insufficientFunds,
            budget.ReadFamilyBudget());
}
