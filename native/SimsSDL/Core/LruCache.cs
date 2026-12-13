namespace SimsSDL.Core;

internal sealed class LruCache<TKey, TValue>
    where TKey : notnull
{
    private readonly Dictionary<TKey, LinkedListNode<(TKey Key, TValue Value, long Weight)>> _entries;
    private readonly LinkedList<(TKey Key, TValue Value, long Weight)> _order = new();
    private readonly Func<TValue, long>? _weigh;
    private readonly int _maxEntries;
    private readonly long _maxWeight;
    private readonly Lock _lock = new();
    private long _weight;

    public LruCache(int maxEntries, long maxWeight = long.MaxValue, Func<TValue, long>? weigh = null, IEqualityComparer<TKey>? comparer = null)
    {
        _maxEntries = Math.Max(1, maxEntries);
        _maxWeight = maxWeight;
        _weigh = weigh;
        _entries = new Dictionary<TKey, LinkedListNode<(TKey Key, TValue Value, long Weight)>>(comparer);
    }

    public int Count
    {
        get
        {
            lock (_lock)
                return _entries.Count;
        }
    }

    public bool TryGetValue(TKey key, out TValue value)
    {
        lock (_lock)
        {
            if (_entries.TryGetValue(key, out var node))
            {
                if (node != _order.First)
                {
                    _order.Remove(node);
                    _order.AddFirst(node);
                }
                value = node.Value.Value;
                return true;
            }
        }
        value = default!;
        return false;
    }

    public TValue this[TKey key]
    {
        set
        {
            long weight = _weigh?.Invoke(value) ?? 0;
            lock (_lock)
            {
                if (_entries.Remove(key, out var existing))
                {
                    _order.Remove(existing);
                    _weight -= existing.Value.Weight;
                }

                _entries[key] = _order.AddFirst((key, value, weight));
                _weight += weight;
                while (_order.Count > 1 && (_order.Count > _maxEntries || _weight > _maxWeight))
                {
                    var last = _order.Last!;
                    _order.RemoveLast();
                    _entries.Remove(last.Value.Key);
                    _weight -= last.Value.Weight;
                }
            }
        }
    }

    public void Clear()
    {
        lock (_lock)
        {
            _entries.Clear();
            _order.Clear();
            _weight = 0;
        }
    }
}
