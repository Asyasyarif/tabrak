using System;

namespace RoadCombat.Combat
{
    /// <summary>
    /// Preallocated fixed-capacity pool (plan §13.3: prewarm during loading, size from stress
    /// scenario, bounded fallback that recycles instead of growing). <see cref="Next"/> returns
    /// pooled entries round-robin and never allocates after construction.
    /// </summary>
    public sealed class FixedPool<T> where T : class
    {
        private readonly T[] _items;
        private int _next;

        public FixedPool(int capacity, Func<T> create)
        {
            if (capacity <= 0) throw new ArgumentOutOfRangeException(nameof(capacity));
            if (create == null) throw new ArgumentNullException(nameof(create));
            _items = new T[capacity];
            for (int i = 0; i < capacity; i++) _items[i] = create();
        }

        public int Capacity => _items.Length;
        public T this[int index] => _items[index];
        public int Cursor => _next;

        public T Next()
        {
            T item = _items[_next];
            _next++;
            if (_next >= _items.Length) _next = 0;
            return item;
        }

        public int IndexOf(T item)
        {
            for (int i = 0; i < _items.Length; i++)
            {
                if (ReferenceEquals(_items[i], item)) return i;
            }
            return -1;
        }
    }
}
