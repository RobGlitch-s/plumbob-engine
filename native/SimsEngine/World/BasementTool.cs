using SimsEngine.Formats;
using SimsEngine.Simulation;

namespace SimsEngine.World;

public sealed record BasementToolResult(bool Applied, string Command, int Changed, int Charge, string? Refused,
    bool InsufficientFunds, int Budget, IffFile? Lot = null);

public sealed class BasementTool(SimulationWorld world, IffFile lot, FloorCatalog floorCatalog, WallCatalog wallCatalog, IFamilyBudget budget)
{
    public const int ExpenseCategory = 7;
    public const int TilePrice = 30;
    public const int WallStyle = 1;
    private const int Level = LotGeometry.BasementLevel;
    private const int CursorObjectType = 9;

    public BasementToolResult Dig(int fromX, int fromY, int toX, int toY, int floorPattern)
    {
        const string command = "BASEMENT_RECT";
        if (Bounds(fromX, fromY, toX, toY) is not { } rect) return Refused(command, "outside-lot");
        if (UpperStoryUsesBasementLevel()) return Refused(command, "too-tall");
        var tiles = LotTiles.Read(lot);
        var terrain = LotTerrain.Read(lot);
        var pools = LotPool.Read(lot);
        var water = LotWater.Read(lot);
        var reference = terrain.ReferenceHeight(fromX, fromY);
        var fresh = new List<(int X, int Y)>();
        for (var x = rect.Left; x <= rect.Right; x++)
        for (var y = rect.Top; y <= rect.Bottom; y++)
        {
            if (tiles.Dug(x, y)) continue;
            if (!tiles.InsideLot(x, y) || !tiles.Buildable(x, y, 1)) return Refused(command, "unbuildable");
            if (!terrain.IsFlatAt(x, y, reference)) return Refused(command, "uneven");
            if (pools.Occupies(x, y, 1)) return Refused(command, "pool");
            if (water.IsWater(x, y, 1)) return Refused(command, "water");
            fresh.Add((x, y));
        }
        if (fresh.Count == 0) return Refused(command, "already-basement");

        var dugLot = LotTiles.WithDug(lot, fresh, dug: true);
        var dugTiles = LotTiles.Read(dugLot);
        var floors = LotFloors.Read(dugLot, Level);
        var walls = LotWalls.Read(dugLot, Level);
        var floorTool = new FloorTool(world, floors, floorCatalog, budget, terrain, tiles: dugTiles, walls: walls);
        var wallTool = new WallTool(world, walls, terrain, wallCatalog, budget, tiles: dugTiles, floors: floors);
        var area = fresh.ToHashSet();
        foreach (var (x, y) in fresh)
        {
            if (floors[x, y] == 0 && (!floorTool.Tile(x, y, floorPattern, out var laid) || !laid))
                return Refused(command, floorTool.InsufficientFunds ? "insufficient-funds" : "blocked", floorTool.InsufficientFunds);
            foreach (var (fx, fy, tx, ty, nx, ny) in Edges(x, y))
            {
                if (area.Contains((nx, ny))) continue;
                if (!tiles.Dug(nx, ny)) wallTool.Line(fx, fy, tx, ty, WallStyle, 0, erase: false);
                else if (HasWall(walls, fx, fy, tx) && !OpensWall(world, fx, fy, tx)) wallTool.Line(fx, fy, tx, ty, WallStyle, 0, erase: true);
            }
        }
        if (wallTool.InsufficientFunds) return Refused(command, "insufficient-funds", insufficientFunds: true);
        if (wallTool.Error != 0) return Refused(command, "blocked");

        var digging = checked(TilePrice * fresh.Count);
        var charge = checked(digging + floorTool.Pending + wallTool.Pending);
        if (charge > budget.ReadFamilyBudget()) return Refused(command, "insufficient-funds", insufficientFunds: true);
        floorTool.Commit();
        wallTool.Commit();
        budget.AlterFamilyBudget(ExpenseCategory, digging);
        return new BasementToolResult(true, command, fresh.Count, charge, null, false, budget.ReadFamilyBudget(),
            walls.WriteTo(floors.WriteTo(dugLot)));
    }

    public BasementToolResult Fill(int fromX, int fromY, int toX, int toY)
    {
        const string command = "BASEMENT_ERASE";
        if (Bounds(fromX, fromY, toX, toY) is not { } rect) return Refused(command, "outside-lot");
        var tiles = LotTiles.Read(lot);
        var filled = new List<(int X, int Y)>();
        for (var x = rect.Left; x <= rect.Right; x++)
        for (var y = rect.Top; y <= rect.Bottom; y++)
        {
            if (!tiles.Dug(x, y)) continue;
            if (Occupied(x, y)) return Refused(command, "occupied");
            filled.Add((x, y));
        }
        if (filled.Count == 0) return Refused(command, "not-basement");

        var terrain = LotTerrain.Read(lot);
        var floors = LotFloors.Read(lot, Level);
        var walls = LotWalls.Read(lot, Level);
        var floorTool = new FloorTool(world, floors, floorCatalog, budget, terrain, tiles: tiles, walls: walls);
        var wallTool = new WallTool(world, walls, terrain, wallCatalog, budget, tiles: tiles, floors: floors);
        var area = filled.ToHashSet();
        bool Remains(int x, int y) => tiles.Dug(x, y) && !area.Contains((x, y));
        try
        {
        foreach (var (x, y) in filled)
        {
            if ((walls[x, y][0] & 0x30) != 0)
                wallTool.Line(x, y, x + 1, y + 1, WallStyle, 0, erase: true);
            if ((walls[x, y][0] & 0x30) != 0)
                wallTool.Line(x, y + 1, x + 1, y, WallStyle, 0, erase: true);
            if (floors[x, y] != 0 && (!floorTool.Tile(x, y, 0, out var lifted) || !lifted))
                return Refused(command, "occupied");
            foreach (var (fx, fy, tx, ty, nx, ny) in Edges(x, y))
            {
                if (Remains(nx, ny)) wallTool.Line(fx, fy, tx, ty, WallStyle, 0, erase: false);
                else if (HasWall(walls, fx, fy, tx)) wallTool.Line(fx, fy, tx, ty, WallStyle, 0, erase: true);
            }
        }
        }
        catch (ArgumentException)
        {
            return Refused(command, "occupied");
        }
        if (wallTool.Error != 0 || filled.Any(tile => (walls[tile.X, tile.Y][0] & 0x30) != 0)) return Refused(command, "occupied");

        var refund = -(int)(TilePrice * 0.800000011920929) * filled.Count;
        var charge = checked(refund + floorTool.Pending + wallTool.Pending);
        if (charge > budget.ReadFamilyBudget()) return Refused(command, "insufficient-funds", insufficientFunds: true);
        floorTool.Commit();
        wallTool.Commit();
        budget.AlterFamilyBudget(ExpenseCategory, refund);
        var updated = LotTiles.WithDug(walls.WriteTo(floors.WriteTo(lot)), filled, dug: false);
        return new BasementToolResult(true, command, filled.Count, charge, null, false, budget.ReadFamilyBudget(), updated);
    }

    private static bool HasWall(LotWalls walls, int fromX, int fromY, int toX) =>
        (walls[fromX, fromY][0] & (toX == fromX ? 1 : 2)) != 0;

    private static IEnumerable<(int FromX, int FromY, int ToX, int ToY, int NeighbourX, int NeighbourY)> Edges(int x, int y)
    {
        yield return (x, y, x, y + 1, x - 1, y);
        yield return (x, y, x + 1, y, x, y - 1);
        yield return (x + 1, y, x + 1, y + 1, x + 1, y);
        yield return (x, y + 1, x + 1, y + 1, x, y + 1);
    }

    private static bool OpensWall(SimulationWorld world, int fromX, int fromY, int toX)
    {
        var (otherX, otherY) = toX == fromX ? (fromX - 1, fromY) : (fromX, fromY - 1);
        return world.ObjectsAtTile(fromX, fromY, Level).Concat(world.ObjectsAtTile(otherX, otherY, Level))
            .Any(item => item[ObjectData.WallPlacementFlags] != 0);
    }

    private bool UpperStoryUsesBasementLevel() =>
        !LotTiles.HasBasement(lot) &&
        (LotFloors.HasNonEmptyFloor(lot, Level) || LotWalls.HasNonEmptyWalls(lot, Level) ||
         world.WalkOrder.Any(item => item.Position.Height == Level && (item.Position.X > 0 || item.Position.Y > 0)));

    private bool Occupied(int x, int y) =>
        world.ObjectsAtTile(x, y, Level).Any(item => item.Definition[(int)ObjdField.Type] != CursorObjectType);

    private static (int Left, int Top, int Right, int Bottom)? Bounds(int fromX, int fromY, int toX, int toY)
    {
        var left = Math.Min(fromX, toX);
        var right = Math.Max(fromX, toX);
        var top = Math.Min(fromY, toY);
        var bottom = Math.Max(fromY, toY);
        return left < 2 || top < 2 || right >= LotWalls.Size - 2 || bottom >= LotWalls.Size - 2 ? null : (left, top, right, bottom);
    }

    private BasementToolResult Refused(string command, string reason, bool insufficientFunds = false) =>
        new(false, command, 0, 0, reason, insufficientFunds, budget.ReadFamilyBudget());
}
