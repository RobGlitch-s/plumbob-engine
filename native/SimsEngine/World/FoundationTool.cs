using SimsEngine.Formats;
using SimsEngine.Simulation;

namespace SimsEngine.World;

public sealed record FoundationToolResult(bool Applied, string Command, int Changed, int Charge, string? Refused,
    bool InsufficientFunds, int Budget, bool Lowers = false);

public sealed class FoundationTool(SimulationWorld world, LotFoundation foundation, LotTiles tiles, LotTerrain terrain,
    LotWalls walls, LotPool pools, LotWater water, IFamilyBudget budget, TerrainTool? leveller = null)
{
    public const int ExpenseCategory = 7;
    public const int TilePrice = 20;
    private const int DiagonalSteps = 4;
    public const int StepsPrice = 60;
    private const double RefundFactor = 0.800000011920929;
    public static readonly int TileRefund = (int)(TilePrice * RefundFactor);
    public static readonly int StepsRefund = (int)(StepsPrice * RefundFactor);
    private const int CursorObjectType = 9;

    public FoundationToolResult Rectangle(int fromX, int fromY, int toX, int toY, bool erase,
        int height = LotFoundation.DefaultUnits, ushort pattern = LotFoundation.DefaultPattern)
    {
        var command = erase ? "FOUNDATION_ERASE" : "FOUNDATION_RECT";
        if (Bounds(fromX, fromY, toX, toY) is not { } rect) return Refused(command, "outside-lot");
        var area = new List<(int X, int Y)>();
        for (var x = rect.Left; x <= rect.Right; x++)
        for (var y = rect.Top; y <= rect.Bottom; y++)
            area.Add((x, y));
        return Raise(command, area, terrain.ReferenceHeight(fromX, fromY), erase, doorSteps: false, height, pattern);
    }

    public FoundationToolResult House(int x, int y, bool erase,
        int height = LotFoundation.DefaultUnits, ushort pattern = LotFoundation.DefaultPattern)
    {
        var command = erase ? "FOUNDATION_HOUSE_ERASE" : "FOUNDATION_HOUSE";
        if (!InLot(x, y)) return Refused(command, "outside-lot");
        if (!world.LotRoomMaps.TryGetValue(1, out var rooms) || !Indoor(rooms, x, y)) return Refused(command, "not-a-house");
        var house = new List<(int X, int Y)>();
        var seen = new HashSet<(int X, int Y)> { (x, y) };
        var queue = new Queue<(int X, int Y)>([(x, y)]);
        while (queue.TryDequeue(out var tile))
        {
            house.Add(tile);
            foreach (var (dx, dy) in LotFoundation.Directions)
            {
                var next = (tile.X + dx, tile.Y + dy);
                if (Indoor(rooms, next.Item1, next.Item2) && seen.Add(next)) queue.Enqueue(next);
            }
        }
        var halves = new Dictionary<(int X, int Y), int>();
        foreach (var (hx, hy) in house)
        {
            var diagonal = walls[hx, hy][0] & 0x30;
            if (diagonal == 0) continue;
            var (first, second) = diagonal == 0x20 ? (1, 2) : (3, 4);
            var firstIndoor = IndoorAt(rooms, hx, hy, HalfCentre(first));
            var secondIndoor = IndoorAt(rooms, hx, hy, HalfCentre(second));
            if (firstIndoor != secondIndoor) halves[(hx, hy)] = firstIndoor ? first : second;
        }
        return Raise(command, house, terrain.ReferenceHeight(x, y), erase, doorSteps: !erase, height, pattern, halves);
    }

    private FoundationToolResult Raise(string command, List<(int X, int Y)> area, byte reference, bool erase, bool doorSteps,
        int height, ushort pattern, Dictionary<(int X, int Y), int>? halves = null)
    {
        var changed = new List<(int X, int Y)>();
        foreach (var (x, y) in area)
        {
            if (erase ? !foundation.IsFoundation(x, y)
                : foundation.Matches(x, y, height, pattern) && foundation.RaisedHalf(x, y) == (halves?.GetValueOrDefault((x, y)) ?? 0)) continue;
            if (!tiles.InsideLot(x, y)) return Refused(command, "unbuildable");
            if (!erase)
            {
                if (!tiles.Buildable(x, y, 1)) return Refused(command, "unbuildable");
                if (leveller is null && !terrain.IsFlatAt(x, y, reference)) return Refused(command, "uneven");
                if (foundation.StepsDirection(x, y) >= 0) return Refused(command, "occupied");
                if (pools.Occupies(x, y, 1)) return Refused(command, "pool");
                if (water.IsWater(x, y, 1)) return Refused(command, "water");
            }
            changed.Add((x, y));
        }
        if (changed.Count == 0) return Refused(command, erase ? "not-foundation" : "already-foundation");

        void Apply(LotFoundation target, int x, int y)
        {
            if (erase) target.SetFoundation(x, y, false);
            else if (halves?.TryGetValue((x, y), out var half) == true)
            {
                var keepSteps = target.HasDiagonalSteps(x, y) && target.RaisedHalf(x, y) == half;
                target.SetHalfFoundation(x, y, half, height, pattern);
                if (keepSteps) target.SetDiagonalSteps(x, y, true);
            }
            else target.SetFoundation(x, y, true, height, pattern);
        }
        var after = foundation.Clone();
        var rebuilt = changed.Count(tile => foundation.IsFoundation(tile.X, tile.Y));
        foreach (var (x, y) in changed) Apply(after, x, y);
        if (StraddlesEdge(changed, after)) return Refused(command, "straddles-edge");

        var ground = terrain.Snapshot();
        if (!erase && leveller is not null)
        {
            leveller.LevelUnder(changed, reference);
            if (leveller.Refused) return Refused(command, "uneven");
            if (leveller.InsufficientFunds) return Refused(command, "insufficient-funds", insufficientFunds: true);
        }
        var levelling = erase ? 0 : leveller?.Pending ?? 0;

        var steps = new List<(int X, int Y, int Direction)>();
        if (doorSteps)
        {
            foreach (var (x, y) in changed)
                if (after.RaisedHalf(x, y) != 0 && !after.HasDiagonalSteps(x, y) && HasDiagonalDoor(x, y) &&
                    DiagonalStepsClear(after, x, y))
                    steps.Add((x, y, DiagonalSteps));
            foreach (var (x, y, direction) in DoorEdges())
            {
                var (dx, dy) = LotFoundation.Directions[direction];
                int insideX = x + dx, insideY = y + dy;
                if (!after.RaisedAtEdge(insideX, insideY, (direction + 2) & 3) || after.Occupies(x, y)) continue;
                if (steps.Any(step => step.X == x && step.Y == y)) continue;
                if (!InLot(x, y) || !tiles.InsideLot(x, y) || !tiles.Buildable(x, y, 1) || !terrain.IsFlatAt(x, y, reference)) continue;
                if (Occupied(x, y) || pools.Occupies(x, y, 1) || water.IsWater(x, y, 1) || (walls[x, y][0] & 0x30) != 0) continue;
                steps.Add((x, y, direction));
            }
        }

        var orphans = erase ? OrphanedSteps(after) : [];
        var removed = changed.Count(t => foundation.HasDiagonalSteps(t.X, t.Y) && !after.HasDiagonalSteps(t.X, t.Y));
        var charge = erase
            ? -checked(TileRefund * changed.Count + StepsRefund * (orphans.Count + removed))
            : checked(TilePrice * (changed.Count - rebuilt) + (TilePrice - TileRefund) * rebuilt + StepsPrice * steps.Count - StepsRefund * removed);
        if (charge > 0 && charge + levelling > budget.ReadFamilyBudget())
        {
            terrain.Restore(ground);
            return Refused(command, "insufficient-funds", insufficientFunds: true);
        }

        foreach (var (x, y) in changed) Apply(foundation, x, y);
        foreach (var (x, y, direction) in steps)
            if (direction == DiagonalSteps) foundation.SetDiagonalSteps(x, y, true);
            else foundation.SetSteps(x, y, direction);
        foreach (var (x, y) in orphans) foundation.SetSteps(x, y, -1);
        if (charge != 0) budget.AlterFamilyBudget(ExpenseCategory, charge);
        if (levelling != 0) leveller!.Commit();
        return new FoundationToolResult(true, command, changed.Count + steps.Count + orphans.Count, charge + levelling, null, false, budget.ReadFamilyBudget(),
            Lowers: erase && changed.Any(tile => walls[tile.X, tile.Y][0] != 0 || Occupied(tile.X, tile.Y)));
    }

    private static (int X, int Y) HalfCentre(int half) => half switch
    {
        1 => (12, 4),
        2 => (4, 12),
        3 => (4, 4),
        _ => (12, 12),
    };

    private static bool IndoorAt(RoomMap rooms, int x, int y, (int X, int Y) sub) =>
        rooms.RoomAtPosition(x * 16 + sub.X, y * 16 + sub.Y) is var room && room != RoomMap.NoRoom && !rooms.IsOutside(room);

    private static readonly (int X, int Y)[] Quadrants = [(8, 8), (4, 4), (12, 12), (12, 4), (4, 12)];

    internal static bool Indoor(RoomMap rooms, int x, int y)
    {
        if (x < 0 || y < 0 || x >= rooms.Width || y >= rooms.Height) return false;
        foreach (var (sx, sy) in Quadrants)
            if (rooms.RoomAtPosition(x * 16 + sx, y * 16 + sy) is var room && room != RoomMap.NoRoom && !rooms.IsOutside(room))
                return true;
        return false;
    }

    private bool StraddlesEdge(List<(int X, int Y)> changed, LotFoundation after)
    {
        var touched = changed.ToHashSet();
        var groups = new HashSet<short>();
        foreach (var item in world.WalkOrder)
        {
            if (item is XPerson || item.MultiTileMasterId == 0 || (unchecked((ushort)item[ObjectData.FlagField2]) & 0xc000) != 0) continue;
            if (touched.Contains((item.Position.X >> 4, item.Position.Y >> 4))) groups.Add(item.MultiTileMasterId);
        }
        foreach (var group in groups)
        {
            bool? raised = null;
            foreach (var member in world.WalkOrder)
            {
                if (member.MultiTileMasterId != group && member.Id != group) continue;
                if ((unchecked((ushort)member[ObjectData.FlagField2]) & 0xc000) != 0) continue;
                var memberRaised = after.IsFoundation(member.Position.X >> 4, member.Position.Y >> 4);
                if (raised is { } expected && expected != memberRaised) return true;
                raised = memberRaised;
            }
        }
        return false;
    }

    private HashSet<(int X, int Y, int Direction)> DoorEdges()
    {
        var edges = new HashSet<(int X, int Y, int Direction)>();
        foreach (var item in world.WalkOrder)
        {
            if (item is XPerson || item.Position.Height != 1) continue;
            if ((unchecked((ushort)item[ObjectData.FlagField2]) & 0x8000) == 0 || item.Definition[(int)ObjdField.WallStyle] == 0) continue;
            var x = item.Position.X >> 4;
            var y = item.Position.Y >> 4;
            if (world.DiagonalMount(item, item.Position) != 0) continue;
            var facing = (item[ObjectData.Direction] & 7) >> 1;
            var placement = item[ObjectData.WallPlacementFlags];
            for (var bit = 0; bit < 4; bit++)
            {
                if ((placement & (1 << bit)) == 0) continue;
                var direction = (facing + bit + 1) & 3;
                var (dx, dy) = LotFoundation.Directions[direction];
                edges.Add((x, y, direction));
                edges.Add((x + dx, y + dy, (direction + 2) & 3));
            }
        }
        return edges;
    }

    private bool HasDiagonalDoor(int x, int y) => world.ObjectsAtTile(x, y, 1).Any(item =>
        SimulationWorld.IsDoorPart(item) && world.DiagonalMount(item, item.Position) != 0);

    private bool DiagonalStepsClear(LotFoundation layout, int x, int y)
    {
        var (dx, dy) = LotFoundation.Outward(layout.RaisedHalf(x, y));
        var height = terrain.ReferenceHeight(x, y);
        foreach (var (tx, ty) in new[] { (x + dx, y), (x, y + dy) })
        {
            if (!tiles.InsideLot(tx, ty) || !tiles.Buildable(tx, ty, 1) || layout.Occupies(tx, ty) ||
                Occupied(tx, ty) || pools.Occupies(tx, ty, 1) || water.IsWater(tx, ty, 1) ||
                !terrain.IsFlatAt(tx, ty, height)) return false;
        }
        return true;
    }

    public FoundationToolResult Steps(int fromX, int fromY, int toX, int toY, bool erase)
    {
        var command = erase ? "FOUNDATION_STEPS_ERASE" : "FOUNDATION_STEPS";
        if (Bounds(fromX, fromY, toX, toY) is not { } rect) return Refused(command, "outside-lot");
        var changed = new List<(int X, int Y, int Direction)>();
        var needsDoor = false;
        for (var x = rect.Left; x <= rect.Right; x++)
        for (var y = rect.Top; y <= rect.Bottom; y++)
        {
            if (erase)
            {
                if (foundation.IsSteps(x, y)) changed.Add((x, y, -1));
                continue;
            }
            if (foundation.RaisedHalf(x, y) != 0)
            {
                if (foundation.HasDiagonalSteps(x, y)) continue;
                if ((walls[x, y][0] & 0x30) != 0 && !HasDiagonalDoor(x, y))
                {
                    needsDoor = true;
                    continue;
                }
                if (!DiagonalStepsClear(foundation, x, y)) return Refused(command, "occupied");
                changed.Add((x, y, DiagonalSteps));
                continue;
            }
            if (foundation.IsFoundation(x, y)) continue;
            var current = foundation.StepsDirection(x, y);
            var next = NextStepsDirection(x, y, current, out var walledOff);
            if (next < 0)
            {
                if (rect.Left == rect.Right && rect.Top == rect.Bottom) return Refused(command, walledOff ? "needs-door" : "no-foundation-edge");
                needsDoor |= walledOff;
                continue;
            }
            if (next == current) continue;
            if (!tiles.InsideLot(x, y) || !tiles.Buildable(x, y, 1) || !terrain.IsFlatAt(x, y, terrain.ReferenceHeight(x, y)))
                return Refused(command, "unbuildable");
            if (current < 0 && Occupied(x, y)) return Refused(command, "occupied");
            if (pools.Occupies(x, y, 1)) return Refused(command, "pool");
            if (water.IsWater(x, y, 1)) return Refused(command, "water");
            if ((walls[x, y][0] & 0x30) != 0) return Refused(command, "blocked-by-wall");
            changed.Add((x, y, next));
        }
        if (changed.Count == 0) return Refused(command, erase ? "not-steps" : needsDoor ? "needs-door" : "no-foundation-edge");

        var charge = erase ? -checked(StepsRefund * changed.Count) : checked(StepsPrice * changed.Count(step => !foundation.IsSteps(step.X, step.Y)));
        if (charge > budget.ReadFamilyBudget()) return Refused(command, "insufficient-funds", insufficientFunds: true);

        foreach (var (x, y, direction) in changed)
            if (foundation.RaisedHalf(x, y) != 0) foundation.SetDiagonalSteps(x, y, !erase);
            else foundation.SetSteps(x, y, direction);
        if (charge != 0) budget.AlterFamilyBudget(ExpenseCategory, charge);
        return new FoundationToolResult(true, command, changed.Count, charge, null, false, budget.ReadFamilyBudget());
    }

    private int NextStepsDirection(int x, int y, int current, out bool walledOff)
    {
        walledOff = false;
        HashSet<(int X, int Y, int Direction)>? doors = null;
        for (var turn = 1; turn <= 4; turn++)
        {
            var direction = ((current < 0 ? -1 : current) + turn + 4) % 4;
            var (dx, dy) = LotFoundation.Directions[direction];
            if (!foundation.RaisedAtEdge(x + dx, y + dy, (direction + 2) & 3)) continue;
            if (EdgeHasWall(x, y, direction) && !(doors ??= DoorEdges()).Contains((x, y, direction)))
            {
                walledOff = true;
                continue;
            }
            if (terrain.ReferenceHeight(x, y) != terrain.ReferenceHeight(x + dx, y + dy)) continue;
            return direction;
        }
        return current;
    }

    private static List<(int X, int Y)> OrphanedSteps(LotFoundation layout)
    {
        var orphans = new List<(int X, int Y)>();
        for (var x = 0; x < LotWalls.Size; x++)
        for (var y = 0; y < LotWalls.Size; y++)
        {
            var direction = layout.StepsDirection(x, y);
            if (direction < 0) continue;
            var (dx, dy) = LotFoundation.Directions[direction];
            if (!layout.RaisedAtEdge(x + dx, y + dy, (direction + 2) & 3)) orphans.Add((x, y));
        }
        return orphans;
    }

    public FoundationToolResult PaintSide(int x, int y, int side, ushort pattern, bool wholeFoundation, int sidePrice)
    {
        const string command = "FOUNDATION_PAINT";
        if (!InLot(x, y) || side is < 0 or >= LotFoundation.StepsSide + 4) return Refused(command, "not-foundation");
        var steps = side >= LotFoundation.StepsSide ? foundation.IsSteps(x, y) : foundation.StepsDirection(x, y) >= 0;
        if (!steps && (!foundation.IsFoundation(x, y) || side >= LotFoundation.StepsSide)) return Refused(command, "not-foundation");
        var targets = new List<(int X, int Y)> { (x, y) };
        if (wholeFoundation)
        {
            var seen = new HashSet<(int X, int Y)> { (x, y) };
            for (var index = 0; index < targets.Count; index++)
                foreach (var (dx, dy) in LotFoundation.Directions)
                {
                    var next = (targets[index].X + dx, targets[index].Y + dy);
                    var joins = steps
                        ? foundation.IsSteps(next.Item1, next.Item2) &&
                          foundation.RaisedHalf(next.Item1, next.Item2) == foundation.RaisedHalf(x, y) &&
                          foundation.StepsDirection(next.Item1, next.Item2) == foundation.StepsDirection(x, y)
                        : foundation.IsFoundation(next.Item1, next.Item2);
                    if (joins && seen.Add(next)) targets.Add(next);
                }
        }
        var sides = new List<(int X, int Y, int Side)>();
        foreach (var (tx, ty) in targets)
            for (var s = 0; s < 4; s++)
            {
                if (steps ? s != LotFoundation.StepPatternSide(foundation.RaisedHalf(tx, ty)) : wholeFoundation ? !Exposed(tx, ty, s) : s != side) continue;
                if (foundation.SidePattern(tx, ty, s) != pattern) sides.Add((tx, ty, s));
            }
        if (sides.Count == 0) return Refused(command, "already-painted");
        var charge = checked(Math.Max(0, sidePrice) * sides.Count);
        if (charge > budget.ReadFamilyBudget()) return Refused(command, "insufficient-funds", insufficientFunds: true);
        foreach (var (tx, ty, s) in sides) foundation.SetSidePattern(tx, ty, s, pattern);
        if (charge != 0) budget.AlterFamilyBudget(ExpenseCategory, charge);
        return new FoundationToolResult(true, command, sides.Count, charge, null, false, budget.ReadFamilyBudget());
    }

    private bool Exposed(int x, int y, int side)
    {
        var half = foundation.RaisedHalf(x, y);
        if (half != 0 && side == LotFoundation.DiagonalSide(half)) return true;
        if (!LotFoundation.HalfTouches(half, side)) return false;
        var (dx, dy) = LotFoundation.Directions[side];
        return !foundation.RaisedAtEdge(x + dx, y + dy, (side + 2) & 3) || foundation.TileHeight(x + dx, y + dy) < foundation.TileHeight(x, y);
    }

    private bool Occupied(int x, int y) =>
        world.ObjectsAtTile(x, y, 1).Any(item => item[ObjectData.Hidden] == 0 && item.Definition[(int)ObjdField.Type] != CursorObjectType &&
            (unchecked((ushort)item[ObjectData.FlagField2]) & 0xc000) == 0);

    private bool EdgeHasWall(int x, int y, int direction)
    {
        var (dx, dy) = LotFoundation.Directions[direction];
        var nx = x + dx;
        var ny = y + dy;
        return direction switch
        {
            0 => (walls[x, y][0] & 1) != 0,
            1 => (walls[x, y][0] & 2) != 0,
            2 => (walls[x, y][0] & 4) != 0 || (InLot(nx, ny) && (walls[nx, ny][0] & 1) != 0),
            _ => (walls[x, y][0] & 8) != 0 || (InLot(nx, ny) && (walls[nx, ny][0] & 2) != 0),
        };
    }

    private static bool InLot(int x, int y) => x is >= 0 and < LotWalls.Size && y is >= 0 and < LotWalls.Size;

    private static (int Left, int Top, int Right, int Bottom)? Bounds(int fromX, int fromY, int toX, int toY)
    {
        var left = Math.Min(fromX, toX);
        var right = Math.Max(fromX, toX);
        var top = Math.Min(fromY, toY);
        var bottom = Math.Max(fromY, toY);
        return left < 1 || top < 1 || right >= LotWalls.Size - 1 || bottom >= LotWalls.Size - 1 ? null : (left, top, right, bottom);
    }

    private FoundationToolResult Refused(string command, string reason, bool insufficientFunds = false) =>
        new(false, command, 0, 0, reason, insufficientFunds, budget.ReadFamilyBudget());
}
