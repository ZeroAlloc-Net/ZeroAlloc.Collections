using System.Buffers;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace ZeroAlloc.Collections;

/// <summary>
/// A stack-only dictionary using open addressing with linear probing.
/// Avoids per-node allocations unlike the BCL <see cref="Dictionary{TKey, TValue}"/>.
/// The backing entry array is rented from <see cref="ArrayPool{T}"/> and returned on <see cref="Dispose"/>.
/// </summary>
/// <typeparam name="TKey">The type of keys.</typeparam>
/// <typeparam name="TValue">The type of values.</typeparam>
public ref struct SpanDictionary<TKey, TValue>
{
    internal enum EntryState : byte
    {
        Empty,
        Occupied,
        Deleted
    }

    internal struct Entry
    {
        public TKey Key;
        public TValue Value;
        public int HashCode;
        public EntryState State;
    }

    private Entry[]? _entries;
    private int _count;
    // Occupied plus Deleted slots. Lookups stop at the first Empty slot, so this, not _count,
    // decides when the table is full.
    private int _used;
    // Only the largest power-of-two prefix of the rented array is addressed: _mask is its length
    // minus one and _shift turns a 32-bit hash product into an index.
    private int _mask;
    private int _shift;
    private readonly ArrayPool<Entry> _pool;

    private const int DefaultCapacity = 4;

    /// <summary>
    /// Initializes a new <see cref="SpanDictionary{TKey, TValue}"/> with the specified capacity.
    /// The backing entry array is rented from <see cref="ArrayPool{T}.Shared"/>.
    /// </summary>
    /// <param name="capacity">The initial capacity.</param>
    public SpanDictionary(int capacity)
    {
        _pool = ArrayPool<Entry>.Shared;
        _entries = _pool.Rent(OpenAddressing.ClampRequested(capacity));
        // ArrayPool may return a dirty buffer — always clear so all slots start as Empty
        Array.Clear(_entries, 0, _entries.Length);
        _count = 0;
        _used = 0;
        SetTableShape(_entries.Length);
    }

    /// <summary>
    /// Gets the number of key/value pairs in the dictionary.
    /// </summary>
    public readonly int Count => _count;

    /// <summary>
    /// Adds a key/value pair. Throws <see cref="ArgumentException"/> if the key already exists.
    /// </summary>
    public void Add(TKey key, TValue value)
    {
        if (TryInsert(key, value, insertOnly: true))
            return;

        throw new ArgumentException($"An item with the same key has already been added. Key: {key}", nameof(key));
    }

    /// <summary>
    /// Gets or sets the value associated with the specified key.
    /// </summary>
    public TValue this[TKey key]
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        readonly get
        {
            if (TryGetValue(key, out var value))
                return value;
            throw new KeyNotFoundException($"The given key '{key}' was not present in the dictionary.");
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        set
        {
            TryInsert(key, value, insertOnly: false);
        }
    }

    /// <summary>
    /// Attempts to get the value associated with the specified key.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public readonly bool TryGetValue(TKey key, out TValue value)
    {
        var entries = _entries;
        int hash = GetHash(key);
        int mask = _mask;
        int index = OpenAddressing.Start(hash, _shift);

        for (int i = 0; i <= mask; i++)
        {
            ref Entry entry = ref entries![index];

            if (entry.State == EntryState.Empty)
            {
                value = default!;
                return false;
            }

            if (entry.State == EntryState.Occupied &&
                entry.HashCode == hash &&
                EqualityComparer<TKey>.Default.Equals(entry.Key, key))
            {
                value = entry.Value;
                return true;
            }

            index = (index + 1) & mask;
        }

        value = default!;
        return false;
    }

    /// <summary>
    /// Determines whether the dictionary contains the specified key.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public readonly bool ContainsKey(TKey key) => TryGetValue(key, out _);

    /// <summary>
    /// Removes the value with the specified key, using tombstone deletion.
    /// Tombstones are reclaimed by the next rebuild of the table, which an insert triggers
    /// once live entries plus tombstones reach 3/4 of the table.
    /// </summary>
    public bool Remove(TKey key)
    {
        var entries = _entries;
        int hash = GetHash(key);
        int mask = _mask;
        int index = OpenAddressing.Start(hash, _shift);

        for (int i = 0; i <= mask; i++)
        {
            ref Entry entry = ref entries![index];

            if (entry.State == EntryState.Empty)
                return false;

            if (entry.State == EntryState.Occupied &&
                entry.HashCode == hash &&
                EqualityComparer<TKey>.Default.Equals(entry.Key, key))
            {
                entry.State = EntryState.Deleted;
                entry.Key = default!;
                entry.Value = default!;
                _count--;
                return true;
            }

            index = (index + 1) & mask;
        }

        return false;
    }

    /// <summary>
    /// Removes all keys and values from the dictionary.
    /// </summary>
    public void Clear()
    {
        if (_entries is not null)
            Array.Clear(_entries, 0, _entries.Length);
        _count = 0;
        _used = 0;
    }

    /// <summary>
    /// Returns an enumerator that iterates through the occupied entries.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public readonly Enumerator GetEnumerator() => new Enumerator(_entries!);

    /// <summary>
    /// Returns the rented entry array to the pool.
    /// </summary>
    public void Dispose()
    {
        var entries = _entries;
        if (entries is not null)
        {
            _entries = null;
            _count = 0;
            _used = 0;
            _pool.Return(entries, clearArray: RuntimeHelpers.IsReferenceOrContainsReferences<Entry>());
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static int GetHash(TKey key)
    {
        return key is null ? 0 : key.GetHashCode() & 0x7FFFFFFF;
    }

    private void SetTableShape(int rentedLength)
    {
        int usable = OpenAddressing.UsableLength(rentedLength);
        _mask = usable - 1;
        _shift = OpenAddressing.Shift(usable);
    }

    /// <returns>true if inserted or updated; false if key existed and insertOnly was true.</returns>
    /// <remarks>
    /// Overwriting an existing key never rebuilds the table. A new key rebuilds it first when
    /// the used slots, live entries plus tombstones, would reach 3/4 of the table.
    /// </remarks>
    private bool TryInsert(TKey key, TValue value, bool insertOnly)
    {
        var entries = _entries!;
        int hash = GetHash(key);
        int mask = _mask;
        int index = OpenAddressing.Start(hash, _shift);
        int targetIndex = -1;
        bool targetIsEmpty = false;

        for (int i = 0; i <= mask; i++)
        {
            ref Entry entry = ref entries[index];

            if (entry.State == EntryState.Empty)
            {
                // Prefer the first tombstone passed, which does not use up an Empty slot.
                if (targetIndex < 0)
                {
                    targetIndex = index;
                    targetIsEmpty = true;
                }
                break;
            }

            if (entry.State == EntryState.Deleted)
            {
                if (targetIndex < 0)
                    targetIndex = index;
                index = (index + 1) & mask;
                continue;
            }

            if (entry.HashCode == hash && EqualityComparer<TKey>.Default.Equals(entry.Key, key))
            {
                if (insertOnly)
                    return false;

                entry.Value = value;
                return true;
            }

            index = (index + 1) & mask;
        }

        // The key is new. Taking an Empty slot, or finding none, adds a used slot.
        if (targetIndex < 0 || (targetIsEmpty && OpenAddressing.IsFull(_used, mask + 1)))
        {
            targetIndex = RebuildAndFindEmpty(hash);
            entries = _entries!;
            targetIsEmpty = true;
        }

        ref Entry target = ref entries[targetIndex];
        target.Key = key;
        target.Value = value;
        target.HashCode = hash;
        target.State = EntryState.Occupied;
        _count++;
        if (targetIsEmpty)
            _used++;
        return true;
    }

    /// <summary>Rebuilds the table, then returns the Empty slot where <paramref name="hash"/> belongs.</summary>
    private int RebuildAndFindEmpty(int hash)
    {
        Rebuild();
        var entries = _entries!;
        // A rebuilt table holds no tombstones and is under 3/4 full, so the probe ends at an Empty slot.
        int index = OpenAddressing.Start(hash, _shift);
        while (entries[index].State != EntryState.Empty)
            index = (index + 1) & _mask;
        return index;
    }

    /// <summary>
    /// Moves the live entries into a freshly rented table, doubling it when it is at least 3/8 live
    /// and keeping its size otherwise. Either way the tombstones are dropped.
    /// </summary>
    private void Rebuild()
    {
        var oldEntries = _entries!;
        int newLength = OpenAddressing.RebuildLength(_count, _mask + 1);
        if (newLength < OpenAddressing.MinCapacity) newLength = OpenAddressing.MinCapacity;

        var newEntries = _pool.Rent(newLength);

        // Clear the rented array — ArrayPool may return a dirty buffer
        Array.Clear(newEntries, 0, newEntries.Length);

        int usable = OpenAddressing.UsableLength(newEntries.Length);
        int newMask = usable - 1;
        int newShift = OpenAddressing.Shift(usable);

        Reinsert(oldEntries, newEntries, newMask, newShift);

        _entries = newEntries;
        _mask = newMask;
        _shift = newShift;
        _used = _count;
        _pool.Return(oldEntries, clearArray: RuntimeHelpers.IsReferenceOrContainsReferences<Entry>());
    }

    private static void Reinsert(Entry[] from, Entry[] to, int mask, int shift)
    {
        for (int i = 0; i < from.Length; i++)
        {
            ref Entry old = ref from[i];
            if (old.State != EntryState.Occupied)
                continue;

            int index = OpenAddressing.Start(old.HashCode, shift);
            while (to[index].State != EntryState.Empty)
                index = (index + 1) & mask;
            to[index] = old;
        }
    }

    /// <summary>Number of table slots that are Empty, which is what ends a lookup.</summary>
    internal readonly int EmptySlotCount
    {
        get
        {
            int n = 0;
            for (int i = 0; i <= _mask; i++)
                if (_entries![i].State == EntryState.Empty) n++;
            return n;
        }
    }

    /// <summary>Number of slots in the addressed table.</summary>
    internal readonly int TableLength => _mask + 1;

    /// <summary>Probes a lookup of <paramref name="key"/> makes before it reaches an Empty slot.</summary>
    internal readonly int CountProbes(TKey key)
    {
        int index = OpenAddressing.Start(GetHash(key), _shift);
        for (int i = 0; i <= _mask; i++)
        {
            if (_entries![index].State == EntryState.Empty)
                return i + 1;
            index = (index + 1) & _mask;
        }
        return _mask + 1;
    }

    /// <summary>
    /// Enumerator for <see cref="SpanDictionary{TKey, TValue}"/>.
    /// </summary>
    public ref struct Enumerator
    {
        private readonly Entry[] _entries;
        private int _index;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        internal Enumerator(Entry[] entries)
        {
            _entries = entries;
            _index = -1;
        }

        /// <summary>
        /// Gets the current key/value pair.
        /// </summary>
        public readonly KeyValuePair<TKey, TValue> Current
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get
            {
                ref readonly Entry e = ref _entries[_index];
                return new KeyValuePair<TKey, TValue>(e.Key, e.Value);
            }
        }

        /// <summary>
        /// Advances the enumerator to the next occupied entry.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool MoveNext()
        {
            var entries = _entries;
            int i = _index + 1;
            while (i < entries.Length)
            {
                if (entries[i].State == EntryState.Occupied)
                {
                    _index = i;
                    return true;
                }
                i++;
            }
            _index = i;
            return false;
        }
    }
}
