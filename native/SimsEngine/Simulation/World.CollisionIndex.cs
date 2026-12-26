namespace SimsEngine.Simulation;

public sealed partial class SimulationWorld
{
    private PersonCollisionIndex? _personCollisionIndex;

    // Bumped by anything that can move objects or reorder WalkOrder while a route search holds the index:
    // tree primitives, subroutine interceptors, allow-intersection checks, and WalkOrder edits.
    internal int PlacementMutationStamp { get; private set; }

    internal int PersonCollisionIndexScopes { get; private set; }

    internal void NotePlacementMutation() => PlacementMutationStamp++;

    internal void EnterPersonCollisionScope()
    {
        if (PersonCollisionIndexScopes++ == 0) PlacementMutationStamp++;
    }

    internal void ExitPersonCollisionScope() => PersonCollisionIndexScopes--;

    private sealed class PersonCollisionIndex
    {
        private static int GridSize => LotGeometry.LotDimension;
        private static int GridLimit => GridSize * 16;

        private int _stamp = -1;
        private int _level;
        private int _count;
        private int _personCount;
        private int _unbucketedCount;
        private int[] _persons = [];
        private int[] _unbucketed = [];
        private readonly int[] _cellStart = new int[GridSize * GridSize + 1];
        private readonly int[] _cellCursor = new int[GridSize * GridSize];
        private int[] _cellItems = [];
        private int[] _gather = [];
        private FootprintBounds[] _bounds = [];
        private byte[] _kind = [];

        public XObject[] Objects { get; private set; } = [];

        public bool IsCurrent(SimulationWorld world, int level) =>
            _stamp == world.PlacementMutationStamp && _level == level && _count == world.WalkOrder.Count;

        public void Build(SimulationWorld world, int level)
        {
            var order = world.WalkOrder;
            var count = order.Count;
            if (Objects.Length < count)
            {
                var capacity = Math.Max(count, Objects.Length * 2);
                Objects = new XObject[capacity];
                _persons = new int[capacity];
                _unbucketed = new int[capacity];
                _bounds = new FootprintBounds[capacity];
                _kind = new byte[capacity];
            }
            _stamp = world.PlacementMutationStamp;
            _level = level;
            _count = count;
            _personCount = 0;
            _unbucketedCount = 0;
            Array.Clear(_cellStart);
            var bucketed = 0;
            for (var i = 0; i < count; i++)
            {
                var item = order[i];
                Objects[i] = item;
                if (item is XPerson)
                {
                    _kind[i] = 1;
                    _persons[_personCount++] = i;
                    continue;
                }
                if (item.Position.Height != level)
                {
                    _kind[i] = 0;
                    continue;
                }
                var bounds = PlacementFootprintBounds(item, item.Position);
                _bounds[i] = bounds;
                if (bounds.MinX < 0 || bounds.MinY < 0 || bounds.MaxX > GridLimit || bounds.MaxY > GridLimit ||
                    bounds.MinX >= bounds.MaxX || bounds.MinY >= bounds.MaxY)
                {
                    _kind[i] = 2;
                    _unbucketed[_unbucketedCount++] = i;
                    continue;
                }
                _kind[i] = 3;
                for (var y = bounds.MinY >> 4; y <= (bounds.MaxY - 1) >> 4; y++)
                for (var x = bounds.MinX >> 4; x <= (bounds.MaxX - 1) >> 4; x++)
                {
                    _cellStart[y * GridSize + x + 1]++;
                    bucketed++;
                }
            }
            for (var cell = 0; cell < GridSize * GridSize; cell++) _cellStart[cell + 1] += _cellStart[cell];
            if (_cellItems.Length < bucketed) _cellItems = new int[Math.Max(bucketed, _cellItems.Length * 2)];
            var cursor = _cellCursor;
            Array.Copy(_cellStart, cursor, cursor.Length);
            for (var i = 0; i < count; i++)
            {
                if (_kind[i] != 3) continue;
                var bounds = _bounds[i];
                for (var y = bounds.MinY >> 4; y <= (bounds.MaxY - 1) >> 4; y++)
                for (var x = bounds.MinX >> 4; x <= (bounds.MaxX - 1) >> 4; x++)
                    _cellItems[cursor[y * GridSize + x]++] = i;
            }
        }

        public ReadOnlySpan<int> Query(FootprintBounds bounds)
        {
            var minX = Math.Max(0, bounds.MinX >> 4);
            var minY = Math.Max(0, bounds.MinY >> 4);
            var maxX = Math.Min(GridSize - 1, (bounds.MaxX - 1) >> 4);
            var maxY = Math.Min(GridSize - 1, (bounds.MaxY - 1) >> 4);
            var needed = _personCount + _unbucketedCount;
            for (var y = minY; y <= maxY; y++)
            for (var x = minX; x <= maxX; x++)
                needed += _cellStart[y * GridSize + x + 1] - _cellStart[y * GridSize + x];
            if (_gather.Length < needed) _gather = new int[Math.Max(needed, _gather.Length * 2)];
            var length = 0;
            for (var i = 0; i < _personCount; i++) _gather[length++] = _persons[i];
            for (var i = 0; i < _unbucketedCount; i++) _gather[length++] = _unbucketed[i];
            for (var y = minY; y <= maxY; y++)
            for (var x = minX; x <= maxX; x++)
            for (var at = _cellStart[y * GridSize + x]; at < _cellStart[y * GridSize + x + 1]; at++)
                _gather[length++] = _cellItems[at];
            var hits = _gather.AsSpan(0, length);
            hits.Sort();
            var unique = 0;
            for (var i = 0; i < hits.Length; i++)
                if (unique == 0 || hits[i] != hits[unique - 1]) hits[unique++] = hits[i];
            return hits[..unique];
        }
    }
}
