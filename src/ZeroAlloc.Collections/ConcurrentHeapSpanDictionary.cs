using System.Buffers;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;

namespace ZeroAlloc.Collections;

/// <summary>
/// A thread-safe, <see cref="ArrayPool{T}"/>-backed hash map. Drop-in replacement for
/// <see cref="System.Collections.Concurrent.ConcurrentDictionary{TKey, TValue}"/> when pooled
/// bucket storage is wanted. Coarse-locked: every public method acquires a single
/// <see cref="System.Threading.Lock"/> — no lock striping, no lock-free CAS.
/// </summary>
/// <typeparam name="TKey">The type of keys.</typeparam>
/// <typeparam name="TValue">The type of values.</typeparam>
/// <remarks>
/// Disposal contract: the caller must ensure no concurrent operations are in flight
/// before calling <see cref="Dispose"/>. Concurrent <c>Dispose</c> vs. operations is
/// undefined behaviour.
///
/// Factory atomicity: <c>GetOrAdd(key, valueFactory)</c> and
/// <c>AddOrUpdate(key, addValue, updateFactory)</c> invoke their factory delegate
/// <i>exactly once</i> per successful add/update. This is a stronger guarantee than
/// <see cref="System.Collections.Concurrent.ConcurrentDictionary{TKey, TValue}"/>,
/// whose factories may be invoked more than once under contention.
/// </remarks>
public sealed class ConcurrentHeapSpanDictionary<TKey, TValue>
    : IEnumerable<KeyValuePair<TKey, TValue>>, IDisposable
    where TKey : notnull
{
    private enum EntryState : byte
    {
        Empty,
        Occupied,
        Deleted,
    }

    private struct Entry
    {
        public TKey Key;
        public TValue Value;
        public int HashCode;
        public EntryState State;
    }

    private readonly Lock _syncRoot = new();
    private Entry[]? _entries;
    private int _count;
    // Occupied plus Deleted slots. Lookups stop at the first Empty slot, so this, not _count,
    // decides when the table is full.
    private int _used;
    // Only the largest power-of-two prefix of the rented array is addressed: _mask is its length
    // minus one and _shift turns a 32-bit hash product into an index.
    private int _mask;
    private int _shift;
    // Null means EqualityComparer<TKey>.Default, called directly so the JIT can devirtualize it
    // for value-type keys.
    private readonly IEqualityComparer<TKey>? _comparer;
    private readonly ArrayPool<Entry> _pool;

    private const int DefaultCapacity = 4;

    /// <summary>
    /// Initializes a new <see cref="ConcurrentHeapSpanDictionary{TKey, TValue}"/> with default capacity.
    /// The backing entry array is rented from <see cref="ArrayPool{T}.Shared"/>.
    /// </summary>
    public ConcurrentHeapSpanDictionary() : this(DefaultCapacity, comparer: null) { }

    /// <summary>
    /// Initializes a new <see cref="ConcurrentHeapSpanDictionary{TKey, TValue}"/> with the specified capacity.
    /// The backing entry array is rented from <see cref="ArrayPool{T}.Shared"/>.
    /// </summary>
    /// <param name="capacity">The initial capacity.</param>
    public ConcurrentHeapSpanDictionary(int capacity) : this(capacity, comparer: null) { }

    /// <summary>
    /// Initializes a new <see cref="ConcurrentHeapSpanDictionary{TKey, TValue}"/> with the specified capacity
    /// and key comparer. The backing entry array is rented from <see cref="ArrayPool{T}.Shared"/>.
    /// </summary>
    /// <param name="capacity">The initial capacity.</param>
    /// <param name="comparer">The key comparer, or <c>null</c> to use <see cref="EqualityComparer{T}.Default"/>.</param>
    public ConcurrentHeapSpanDictionary(int capacity, IEqualityComparer<TKey>? comparer)
    {
        _pool = ArrayPool<Entry>.Shared;
        _entries = _pool.Rent(OpenAddressing.ClampRequested(capacity));
        // ArrayPool may return a dirty buffer — always clear so all slots start as Empty.
        Array.Clear(_entries, 0, _entries.Length);
        _count = 0;
        _used = 0;
        SetTableShape(_entries.Length);
        _comparer = comparer is null || ReferenceEquals(comparer, EqualityComparer<TKey>.Default) ? null : comparer;
    }

    /// <summary>Gets the number of key/value pairs currently in the dictionary.</summary>
    public int Count { get { lock (_syncRoot) return _count; } }

    /// <summary>Returns <c>true</c> when the dictionary contains no entries.</summary>
    public bool IsEmpty { get { lock (_syncRoot) return _count == 0; } }

    /// <summary>
    /// Gets or sets the value associated with the specified key. Getter throws
    /// <see cref="KeyNotFoundException"/> when the key is not present; setter performs an upsert.
    /// </summary>
    public TValue this[TKey key]
    {
        get
        {
            lock (_syncRoot)
            {
                if (TryGetValueLocked(key, out var value)) return value;
                throw new KeyNotFoundException($"The given key '{key}' was not present in the dictionary.");
            }
        }
        set { lock (_syncRoot) TryInsertLocked(key, value, insertOnly: false); }
    }

    /// <summary>Attempts to add the specified key and value. Returns <c>false</c> if the key already exists.</summary>
    public bool TryAdd(TKey key, TValue value)
    {
        lock (_syncRoot) return TryInsertLocked(key, value, insertOnly: true);
    }

    /// <summary>
    /// Updates the value for the specified key if its current value equals <paramref name="comparisonValue"/>.
    /// </summary>
    public bool TryUpdate(TKey key, TValue newValue, TValue comparisonValue)
    {
        lock (_syncRoot)
        {
            if (TryGetValueLocked(key, out var current) &&
                EqualityComparer<TValue>.Default.Equals(current, comparisonValue))
            {
                TryInsertLocked(key, newValue, insertOnly: false);
                return true;
            }
            return false;
        }
    }

    /// <summary>Attempts to get the value associated with the specified key.</summary>
    public bool TryGetValue(TKey key, [MaybeNullWhen(false)] out TValue value)
    {
        lock (_syncRoot) return TryGetValueLocked(key, out value);
    }

    /// <summary>Returns the existing value for the key, or adds and returns <paramref name="value"/>.</summary>
    public TValue GetOrAdd(TKey key, TValue value)
    {
        lock (_syncRoot)
        {
            if (TryGetValueLocked(key, out var existing)) return existing;
            TryInsertLocked(key, value, insertOnly: true);
            return value;
        }
    }

    /// <summary>
    /// Returns the existing value for the key, or invokes <paramref name="valueFactory"/> to produce one and adds it.
    /// The factory is invoked at most once per call; under contention, the coarse lock guarantees
    /// <i>exactly once</i> per successful add.
    /// </summary>
    public TValue GetOrAdd(TKey key, Func<TKey, TValue> valueFactory)
    {
        if (valueFactory is null) throw new ArgumentNullException(nameof(valueFactory));
        lock (_syncRoot)
        {
            if (TryGetValueLocked(key, out var existing)) return existing;
            var value = valueFactory(key);
            TryInsertLocked(key, value, insertOnly: true);
            return value;
        }
    }

    /// <summary>
    /// Adds <paramref name="addValue"/> for a new key, or updates an existing key using
    /// <paramref name="updateFactory"/>. The update factory is invoked exactly once per successful update.
    /// </summary>
    public TValue AddOrUpdate(TKey key, TValue addValue, Func<TKey, TValue, TValue> updateFactory)
    {
        if (updateFactory is null) throw new ArgumentNullException(nameof(updateFactory));
        lock (_syncRoot)
        {
            if (TryGetValueLocked(key, out var existing))
            {
                var updated = updateFactory(key, existing);
                TryInsertLocked(key, updated, insertOnly: false);
                return updated;
            }
            TryInsertLocked(key, addValue, insertOnly: true);
            return addValue;
        }
    }

    /// <summary>Attempts to remove the specified key and return its value.</summary>
    public bool TryRemove(TKey key, [MaybeNullWhen(false)] out TValue value)
    {
        lock (_syncRoot)
        {
            if (TryGetValueLocked(key, out value))
            {
                RemoveLocked(key);
                return true;
            }
            return false;
        }
    }

    /// <summary>Returns <c>true</c> if the dictionary contains the specified key.</summary>
    public bool ContainsKey(TKey key)
    {
        lock (_syncRoot) return TryGetValueLocked(key, out _);
    }

    /// <summary>Returns a snapshot array of the current keys.</summary>
    public TKey[] ToKeysArray()
    {
        lock (_syncRoot)
        {
            if (_entries is null) return Array.Empty<TKey>();
            var result = new TKey[_count];
            int i = 0;
            for (int j = 0; j < _entries.Length; j++)
            {
                if (_entries[j].State == EntryState.Occupied)
                    result[i++] = _entries[j].Key;
            }
            return result;
        }
    }

    /// <summary>Returns a snapshot array of the current values.</summary>
    public TValue[] ToValuesArray()
    {
        lock (_syncRoot)
        {
            if (_entries is null) return Array.Empty<TValue>();
            var result = new TValue[_count];
            int i = 0;
            for (int j = 0; j < _entries.Length; j++)
            {
                if (_entries[j].State == EntryState.Occupied)
                    result[i++] = _entries[j].Value;
            }
            return result;
        }
    }

    /// <summary>Returns a snapshot array of the current key/value pairs.</summary>
    public KeyValuePair<TKey, TValue>[] ToArray()
    {
        lock (_syncRoot)
        {
            if (_entries is null) return Array.Empty<KeyValuePair<TKey, TValue>>();
            var result = new KeyValuePair<TKey, TValue>[_count];
            int i = 0;
            for (int j = 0; j < _entries.Length; j++)
            {
                if (_entries[j].State == EntryState.Occupied)
                    result[i++] = new KeyValuePair<TKey, TValue>(_entries[j].Key, _entries[j].Value);
            }
            return result;
        }
    }

    /// <summary>
    /// Returns a struct enumerator over a snapshot of the current entries. The snapshot is taken
    /// under the lock; iteration does not hold the lock and is safe during concurrent writes.
    /// The snapshot is copied into a buffer rented from <see cref="ArrayPool{T}.Shared"/> and
    /// returned when the enumerator is disposed, so a <c>foreach</c> does not allocate.
    /// Enumerating through <see cref="IEnumerable{T}"/> boxes the enumerator.
    /// </summary>
    /// <remarks>
    /// The enumerator owns the rented buffer. Dispose it exactly once, which <c>foreach</c> does,
    /// and do not copy it: two copies share the buffer, and disposing both returns it to the pool
    /// twice.
    /// </remarks>
    public Enumerator GetEnumerator()
    {
        lock (_syncRoot)
        {
            if (_entries is null || _count == 0) return new Enumerator(null, 0);
            var buffer = ArrayPool<KeyValuePair<TKey, TValue>>.Shared.Rent(_count);
            int i = 0;
            for (int j = 0; j < _entries.Length; j++)
            {
                if (_entries[j].State == EntryState.Occupied)
                    buffer[i++] = new KeyValuePair<TKey, TValue>(_entries[j].Key, _entries[j].Value);
            }
            return new Enumerator(buffer, i);
        }
    }

    IEnumerator<KeyValuePair<TKey, TValue>> IEnumerable<KeyValuePair<TKey, TValue>>.GetEnumerator() => GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    /// <summary>Removes all entries. Does not return the bucket array to the pool.</summary>
    public void Clear()
    {
        lock (_syncRoot)
        {
            if (_entries is not null) Array.Clear(_entries, 0, _entries.Length);
            _count = 0;
            _used = 0;
        }
    }

    /// <summary>Returns the rented entry array to the pool. Idempotent.</summary>
    public void Dispose()
    {
        lock (_syncRoot)
        {
            var entries = _entries;
            if (entries is null) return;
            _entries = null;
            _count = 0;
            _used = 0;
            _pool.Return(entries, clearArray: RuntimeHelpers.IsReferenceOrContainsReferences<Entry>());
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private int GetHash(TKey key) =>
        (_comparer is null ? EqualityComparer<TKey>.Default.GetHashCode(key) : _comparer.GetHashCode(key)) & 0x7FFFFFFF;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private bool KeyEquals(TKey a, TKey b) =>
        _comparer is null ? EqualityComparer<TKey>.Default.Equals(a, b) : _comparer.Equals(a, b);

    private void SetTableShape(int rentedLength)
    {
        int usable = OpenAddressing.UsableLength(rentedLength);
        _mask = usable - 1;
        _shift = OpenAddressing.Shift(usable);
    }

    private bool TryGetValueLocked(TKey key, [MaybeNullWhen(false)] out TValue value)
    {
        var entries = _entries;
        if (entries is null)
        {
            value = default!;
            return false;
        }
        int hash = GetHash(key);
        int mask = _mask;
        int index = OpenAddressing.Start(hash, _shift);

        for (int i = 0; i <= mask; i++)
        {
            ref Entry entry = ref entries[index];

            if (entry.State == EntryState.Empty)
            {
                value = default!;
                return false;
            }

            if (entry.State == EntryState.Occupied &&
                entry.HashCode == hash &&
                KeyEquals(entry.Key, key))
            {
                value = entry.Value;
                return true;
            }

            index = (index + 1) & mask;
        }

        value = default!;
        return false;
    }

    /// <returns>true if inserted or updated; false if key existed and insertOnly was true.</returns>
    /// <remarks>
    /// Overwriting an existing key never rebuilds the table. A new key rebuilds it first when
    /// the used slots, live entries plus tombstones, would reach 3/4 of the table.
    /// </remarks>
    private bool TryInsertLocked(TKey key, TValue value, bool insertOnly)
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

            if (entry.HashCode == hash && KeyEquals(entry.Key, key))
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
            targetIndex = RebuildLockedAndFindEmpty(hash);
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

    private bool RemoveLocked(TKey key)
    {
        var entries = _entries;
        if (entries is null) return false;
        int hash = GetHash(key);
        int mask = _mask;
        int index = OpenAddressing.Start(hash, _shift);

        for (int i = 0; i <= mask; i++)
        {
            ref Entry entry = ref entries[index];

            if (entry.State == EntryState.Empty)
                return false;

            if (entry.State == EntryState.Occupied &&
                entry.HashCode == hash &&
                KeyEquals(entry.Key, key))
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

    /// <summary>Rebuilds the table, then returns the Empty slot where <paramref name="hash"/> belongs.</summary>
    private int RebuildLockedAndFindEmpty(int hash)
    {
        RebuildLocked();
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
    private void RebuildLocked()
    {
        var oldEntries = _entries!;
        int newLength = OpenAddressing.RebuildLength(_count, _mask + 1);

        var newEntries = _pool.Rent(newLength);

        // Clear the rented array — ArrayPool may return a dirty buffer.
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
    internal int EmptySlotCount
    {
        get
        {
            lock (_syncRoot)
            {
                int n = 0;
                for (int i = 0; i <= _mask; i++)
                    if (_entries![i].State == EntryState.Empty) n++;
                return n;
            }
        }
    }

    /// <summary>Number of slots in the addressed table.</summary>
    internal int TableLength { get { lock (_syncRoot) return _mask + 1; } }

    /// <summary>Probes a lookup of <paramref name="key"/> makes before it reaches an Empty slot.</summary>
    internal int CountProbes(TKey key)
    {
        lock (_syncRoot)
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
    }

    /// <summary>
    /// Enumerates a snapshot of the key/value pairs of a
    /// <see cref="ConcurrentHeapSpanDictionary{TKey, TValue}"/>, taken when the enumerator was
    /// created. The snapshot lives in a buffer rented from <see cref="ArrayPool{T}.Shared"/>, which
    /// <see cref="Dispose"/> returns.
    /// </summary>
    /// <remarks>
    /// Dispose the enumerator exactly once and do not copy it: copies share the rented buffer.
    /// </remarks>
    public struct Enumerator : IEnumerator<KeyValuePair<TKey, TValue>>
    {
        private KeyValuePair<TKey, TValue>[]? _buffer;
        private readonly int _count;
        private int _index;

        internal Enumerator(KeyValuePair<TKey, TValue>[]? buffer, int count)
        {
            _buffer = buffer;
            _count = count;
            _index = -1;
        }

        /// <summary>Gets the key/value pair at the current position of the enumerator.</summary>
        public readonly KeyValuePair<TKey, TValue> Current =>
            _buffer is not null && (uint)_index < (uint)_count ? _buffer[_index] : default;

        readonly object IEnumerator.Current => Current;

        /// <summary>Advances the enumerator to the next pair of the snapshot.</summary>
        /// <returns><see langword="true"/> if there is a next pair; otherwise, <see langword="false"/>.</returns>
        public bool MoveNext()
        {
            if (_buffer is null) return false;
            if (_index + 1 < _count)
            {
                _index++;
                return true;
            }
            _index = _count;
            return false;
        }

        /// <summary>Sets the enumerator back to the start of the same snapshot.</summary>
        public void Reset() => _index = -1;

        /// <summary>Returns the snapshot buffer to the pool. Later calls do nothing.</summary>
        public void Dispose()
        {
            var buffer = _buffer;
            if (buffer is null) return;
            _buffer = null;
            ArrayPool<KeyValuePair<TKey, TValue>>.Shared.Return(
                buffer,
                clearArray: RuntimeHelpers.IsReferenceOrContainsReferences<KeyValuePair<TKey, TValue>>());
        }
    }
}
