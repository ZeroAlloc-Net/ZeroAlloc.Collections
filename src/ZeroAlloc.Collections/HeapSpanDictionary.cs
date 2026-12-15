using System.Buffers;
using System.Collections;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace ZeroAlloc.Collections;

/// <summary>
/// A heap-storable dictionary using open addressing with linear probing.
/// Same hash map logic as <see cref="SpanDictionary{TKey, TValue}"/> but usable as a class field.
/// The backing entry array is rented from <see cref="ArrayPool{T}"/> and returned on <see cref="Dispose"/>.
/// </summary>
/// <typeparam name="TKey">The type of keys.</typeparam>
/// <typeparam name="TValue">The type of values.</typeparam>
public sealed class HeapSpanDictionary<TKey, TValue>
    : IDictionary<TKey, TValue>, IReadOnlyDictionary<TKey, TValue>, IDisposable
{
    private enum EntryState : byte
    {
        Empty,
        Occupied,
        Deleted
    }

    private struct Entry
    {
        public TKey Key;
        public TValue Value;
        public int HashCode;
        public EntryState State;
    }

    private Entry[]? _entries;
    private int _count;
    // Bumped when a key is added, the table grows, or the dictionary is cleared or disposed.
    // Removing a key or overwriting a value keeps it, matching Dictionary<TKey, TValue>.
    private int _version;
    private KeyCollection? _keys;
    private ValueCollection? _values;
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
    /// Initializes a new <see cref="HeapSpanDictionary{TKey, TValue}"/> with default capacity.
    /// The backing entry array is rented from <see cref="ArrayPool{T}.Shared"/>.
    /// </summary>
    public HeapSpanDictionary() : this(DefaultCapacity) { }

    /// <summary>
    /// Initializes a new <see cref="HeapSpanDictionary{TKey, TValue}"/> with the specified capacity.
    /// The backing entry array is rented from <see cref="ArrayPool{T}.Shared"/>.
    /// </summary>
    /// <param name="capacity">The initial capacity.</param>
    public HeapSpanDictionary(int capacity)
    {
        _pool = ArrayPool<Entry>.Shared;
        _entries = _pool.Rent(OpenAddressing.ClampRequested(capacity));
        // ArrayPool may return a dirty buffer — always clear so all slots start as Empty
        Array.Clear(_entries, 0, _entries.Length);
        _count = 0;
        _used = 0;
        SetTableShape(_entries.Length);
    }

    /// <inheritdoc/>
    public int Count => _count;

    /// <inheritdoc/>
    public bool IsReadOnly => false;

    /// <inheritdoc/>
    public TValue this[TKey key]
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get
        {
            if (TryGetValue(key, out var value))
                return value;
            ThrowKeyNotFound(key);
            return default!;
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        set
        {
            TryInsert(key, value, insertOnly: false);
        }
    }

    /// <summary>
    /// Gets a read-only, live view of the keys. The view is created once and cached, so reading
    /// this property does not allocate, and its struct enumerator makes a <c>foreach</c> over it
    /// allocation-free too. Adding a key or clearing the dictionary while the view is being
    /// enumerated throws <see cref="InvalidOperationException"/>; removing keys or overwriting
    /// values does not.
    /// </summary>
    public KeyCollection Keys => _keys ??= new KeyCollection(this);

    /// <summary>
    /// Gets a read-only, live view of the values. The view is created once and cached, so reading
    /// this property does not allocate, and its struct enumerator makes a <c>foreach</c> over it
    /// allocation-free too. Adding a key or clearing the dictionary while the view is being
    /// enumerated throws <see cref="InvalidOperationException"/>; removing keys or overwriting
    /// values does not.
    /// </summary>
    public ValueCollection Values => _values ??= new ValueCollection(this);

    ICollection<TKey> IDictionary<TKey, TValue>.Keys => Keys;
    ICollection<TValue> IDictionary<TKey, TValue>.Values => Values;
    IEnumerable<TKey> IReadOnlyDictionary<TKey, TValue>.Keys => Keys;
    IEnumerable<TValue> IReadOnlyDictionary<TKey, TValue>.Values => Values;

    /// <inheritdoc/>
    public void Add(TKey key, TValue value)
    {
        if (!TryInsert(key, value, insertOnly: true))
            throw new ArgumentException($"An item with the same key has already been added. Key: {key}", nameof(key));
    }

    /// <inheritdoc/>
    public void Add(KeyValuePair<TKey, TValue> item) => Add(item.Key, item.Value);

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool TryGetValue(TKey key, out TValue value)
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

    /// <inheritdoc/>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool ContainsKey(TKey key) => TryGetValue(key, out _);

    /// <inheritdoc/>
    public bool Contains(KeyValuePair<TKey, TValue> item)
    {
        return TryGetValue(item.Key, out var value) &&
               EqualityComparer<TValue>.Default.Equals(value, item.Value);
    }

    /// <inheritdoc/>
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

    /// <inheritdoc/>
    public bool Remove(KeyValuePair<TKey, TValue> item)
    {
        if (TryGetValue(item.Key, out var value) &&
            EqualityComparer<TValue>.Default.Equals(value, item.Value))
        {
            return Remove(item.Key);
        }
        return false;
    }

    /// <inheritdoc/>
    public void Clear()
    {
        if (_entries is not null)
            Array.Clear(_entries, 0, _entries.Length);
        _count = 0;
        _used = 0;
        _version++;
    }

    /// <inheritdoc/>
    public void CopyTo(KeyValuePair<TKey, TValue>[] array, int arrayIndex)
    {
        if (array is null) throw new ArgumentNullException(nameof(array));
        if (arrayIndex < 0 || arrayIndex + _count > array.Length)
            throw new ArgumentOutOfRangeException(nameof(arrayIndex));

        for (int i = 0; i < _entries!.Length; i++)
        {
            if (_entries[i].State == EntryState.Occupied)
            {
                array[arrayIndex++] = new KeyValuePair<TKey, TValue>(_entries[i].Key, _entries[i].Value);
            }
        }
    }

    /// <summary>
    /// Returns a struct enumerator over the key/value pairs, so a <c>foreach</c> does not allocate.
    /// Enumerating through <see cref="IEnumerable{T}"/> boxes it. Adding a key, clearing or disposing
    /// the dictionary during the enumeration throws <see cref="InvalidOperationException"/>;
    /// removing keys or overwriting values does not.
    /// </summary>
    public Enumerator GetEnumerator() => new(this);

    IEnumerator<KeyValuePair<TKey, TValue>> IEnumerable<KeyValuePair<TKey, TValue>>.GetEnumerator() => GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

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
            _version++;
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
    /// Overwriting an existing key never rebuilds the table, so it never invalidates an enumeration
    /// of <see cref="Keys"/> or <see cref="Values"/>. A new key rebuilds it first when the used
    /// slots, live entries plus tombstones, would reach 3/4 of the table.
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
        _used += targetIsEmpty ? 1 : 0;
        _version++;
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
        // The slots moved, so an enumeration in progress must not continue over the old array.
        _version++;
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
            int n = 0;
            for (int i = 0; i <= _mask; i++)
                if (_entries![i].State == EntryState.Empty) n++;
            return n;
        }
    }

    /// <summary>Number of slots in the addressed table.</summary>
    internal int TableLength => _mask + 1;

    /// <summary>Probes a lookup of <paramref name="key"/> makes before it reaches an Empty slot.</summary>
    internal int CountProbes(TKey key)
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
    private bool ContainsValue(TValue value)
    {
        var entries = _entries;
        if (entries is null) return false;
        var comparer = EqualityComparer<TValue>.Default;
        for (int i = 0; i < entries.Length; i++)
        {
            if (entries[i].State == EntryState.Occupied && comparer.Equals(entries[i].Value, value))
                return true;
        }
        return false;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void ThrowKeyNotFound(TKey key) =>
        throw new KeyNotFoundException($"The given key '{key}' was not present in the dictionary.");

    private static void ThrowReadOnlyView() =>
        throw new NotSupportedException("The key and value views of a dictionary are read-only.");

    private static void ThrowVersionChanged() =>
        throw new InvalidOperationException("Collection was modified; enumeration operation may not execute.");

    /// <summary>
    /// Enumerates the key/value pairs of a <see cref="HeapSpanDictionary{TKey, TValue}"/>.
    /// </summary>
    public struct Enumerator : IEnumerator<KeyValuePair<TKey, TValue>>
    {
        private readonly HeapSpanDictionary<TKey, TValue> _dictionary;
        private readonly int _version;
        private int _index;
        private KeyValuePair<TKey, TValue> _current;

        internal Enumerator(HeapSpanDictionary<TKey, TValue> dictionary)
        {
            _dictionary = dictionary;
            _version = dictionary._version;
            _index = -1;
            _current = default;
        }

        /// <summary>Gets the key/value pair at the current position of the enumerator.</summary>
        public readonly KeyValuePair<TKey, TValue> Current => _current;

        readonly object IEnumerator.Current => _current;

        /// <summary>Advances the enumerator to the next key/value pair.</summary>
        /// <returns><see langword="true"/> if there is a next pair; otherwise, <see langword="false"/>.</returns>
        /// <exception cref="InvalidOperationException">A key was added, or the dictionary was cleared or disposed, after the enumerator was created.</exception>
        public bool MoveNext()
        {
            var dictionary = _dictionary;
            if (_version != dictionary._version) ThrowVersionChanged();

            var entries = dictionary._entries;
            if (entries is not null)
            {
                while (++_index < entries.Length)
                {
                    ref Entry entry = ref entries[_index];
                    if (entry.State == EntryState.Occupied)
                    {
                        _current = new KeyValuePair<TKey, TValue>(entry.Key, entry.Value);
                        return true;
                    }
                }
            }
            _current = default;
            return false;
        }

        /// <summary>Sets the enumerator back to its initial position, before the first pair.</summary>
        /// <exception cref="InvalidOperationException">A key was added, or the dictionary was cleared or disposed, after the enumerator was created.</exception>
        public void Reset()
        {
            if (_version != _dictionary._version) ThrowVersionChanged();
            _index = -1;
            _current = default;
        }

        /// <summary>Does nothing: the enumerator holds no resources.</summary>
        public readonly void Dispose() { }
    }

    /// <summary>
    /// A read-only, live view of the keys of a <see cref="HeapSpanDictionary{TKey, TValue}"/>.
    /// </summary>
    public sealed class KeyCollection : ICollection<TKey>, IReadOnlyCollection<TKey>
    {
        private readonly HeapSpanDictionary<TKey, TValue> _dictionary;

        internal KeyCollection(HeapSpanDictionary<TKey, TValue> dictionary) => _dictionary = dictionary;

        /// <summary>Gets the number of keys in the dictionary.</summary>
        public int Count => _dictionary._count;

        bool ICollection<TKey>.IsReadOnly => true;

        /// <summary>Returns whether the dictionary contains <paramref name="item"/> as a key.</summary>
        /// <param name="item">The key to locate.</param>
        public bool Contains(TKey item) => _dictionary.ContainsKey(item);

        /// <summary>Copies the keys to <paramref name="array"/>, starting at <paramref name="arrayIndex"/>.</summary>
        /// <param name="array">The destination array.</param>
        /// <param name="arrayIndex">The index in <paramref name="array"/> at which copying begins.</param>
        public void CopyTo(TKey[] array, int arrayIndex)
        {
            if (array is null) throw new ArgumentNullException(nameof(array));
            if (arrayIndex < 0 || arrayIndex > array.Length - _dictionary._count)
                throw new ArgumentOutOfRangeException(nameof(arrayIndex));

            var entries = _dictionary._entries;
            if (entries is null) return;
            for (int i = 0; i < entries.Length; i++)
            {
                if (entries[i].State == EntryState.Occupied)
                    array[arrayIndex++] = entries[i].Key;
            }
        }

        /// <summary>
        /// Returns a struct enumerator over the keys, so a <c>foreach</c> does not allocate.
        /// Enumerating through <see cref="IEnumerable{T}"/> boxes it.
        /// </summary>
        public Enumerator GetEnumerator() => new(_dictionary);

        IEnumerator<TKey> IEnumerable<TKey>.GetEnumerator() => GetEnumerator();

        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

        void ICollection<TKey>.Add(TKey item) => ThrowReadOnlyView();

        void ICollection<TKey>.Clear() => ThrowReadOnlyView();

        bool ICollection<TKey>.Remove(TKey item)
        {
            ThrowReadOnlyView();
            return false;
        }

        /// <summary>Enumerates the keys of a <see cref="HeapSpanDictionary{TKey, TValue}"/>.</summary>
        public struct Enumerator : IEnumerator<TKey>
        {
            private readonly HeapSpanDictionary<TKey, TValue> _dictionary;
            private readonly int _version;
            private int _index;
            private TKey _current;

            internal Enumerator(HeapSpanDictionary<TKey, TValue> dictionary)
            {
                _dictionary = dictionary;
                _version = dictionary._version;
                _index = -1;
                _current = default!;
            }

            /// <summary>Gets the key at the current position of the enumerator.</summary>
            public readonly TKey Current => _current;

            readonly object? IEnumerator.Current => _current;

            /// <summary>Advances the enumerator to the next key.</summary>
            /// <returns><see langword="true"/> if there is a next key; otherwise, <see langword="false"/>.</returns>
            /// <exception cref="InvalidOperationException">A key was added, or the dictionary was cleared or disposed, after the enumerator was created.</exception>
            public bool MoveNext()
            {
                var dictionary = _dictionary;
                if (_version != dictionary._version) ThrowVersionChanged();

                var entries = dictionary._entries;
                if (entries is not null)
                {
                    while (++_index < entries.Length)
                    {
                        if (entries[_index].State == EntryState.Occupied)
                        {
                            _current = entries[_index].Key;
                            return true;
                        }
                    }
                }
                _current = default!;
                return false;
            }

            /// <summary>Sets the enumerator back to its initial position, before the first key.</summary>
            /// <exception cref="InvalidOperationException">A key was added, or the dictionary was cleared or disposed, after the enumerator was created.</exception>
            public void Reset()
            {
                if (_version != _dictionary._version) ThrowVersionChanged();
                _index = -1;
                _current = default!;
            }

            /// <summary>Does nothing: the enumerator holds no resources.</summary>
            public readonly void Dispose() { }
        }
    }

    /// <summary>
    /// A read-only, live view of the values of a <see cref="HeapSpanDictionary{TKey, TValue}"/>.
    /// </summary>
    public sealed class ValueCollection : ICollection<TValue>, IReadOnlyCollection<TValue>
    {
        private readonly HeapSpanDictionary<TKey, TValue> _dictionary;

        internal ValueCollection(HeapSpanDictionary<TKey, TValue> dictionary) => _dictionary = dictionary;

        /// <summary>Gets the number of values in the dictionary.</summary>
        public int Count => _dictionary._count;

        bool ICollection<TValue>.IsReadOnly => true;

        /// <summary>Returns whether the dictionary contains <paramref name="item"/> as a value.</summary>
        /// <param name="item">The value to locate.</param>
        public bool Contains(TValue item) => _dictionary.ContainsValue(item);

        /// <summary>Copies the values to <paramref name="array"/>, starting at <paramref name="arrayIndex"/>.</summary>
        /// <param name="array">The destination array.</param>
        /// <param name="arrayIndex">The index in <paramref name="array"/> at which copying begins.</param>
        public void CopyTo(TValue[] array, int arrayIndex)
        {
            if (array is null) throw new ArgumentNullException(nameof(array));
            if (arrayIndex < 0 || arrayIndex > array.Length - _dictionary._count)
                throw new ArgumentOutOfRangeException(nameof(arrayIndex));

            var entries = _dictionary._entries;
            if (entries is null) return;
            for (int i = 0; i < entries.Length; i++)
            {
                if (entries[i].State == EntryState.Occupied)
                    array[arrayIndex++] = entries[i].Value;
            }
        }

        /// <summary>
        /// Returns a struct enumerator over the values, so a <c>foreach</c> does not allocate.
        /// Enumerating through <see cref="IEnumerable{T}"/> boxes it.
        /// </summary>
        public Enumerator GetEnumerator() => new(_dictionary);

        IEnumerator<TValue> IEnumerable<TValue>.GetEnumerator() => GetEnumerator();

        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

        void ICollection<TValue>.Add(TValue item) => ThrowReadOnlyView();

        void ICollection<TValue>.Clear() => ThrowReadOnlyView();

        bool ICollection<TValue>.Remove(TValue item)
        {
            ThrowReadOnlyView();
            return false;
        }

        /// <summary>Enumerates the values of a <see cref="HeapSpanDictionary{TKey, TValue}"/>.</summary>
        public struct Enumerator : IEnumerator<TValue>
        {
            private readonly HeapSpanDictionary<TKey, TValue> _dictionary;
            private readonly int _version;
            private int _index;
            private TValue _current;

            internal Enumerator(HeapSpanDictionary<TKey, TValue> dictionary)
            {
                _dictionary = dictionary;
                _version = dictionary._version;
                _index = -1;
                _current = default!;
            }

            /// <summary>Gets the value at the current position of the enumerator.</summary>
            public readonly TValue Current => _current;

            readonly object? IEnumerator.Current => _current;

            /// <summary>Advances the enumerator to the next value.</summary>
            /// <returns><see langword="true"/> if there is a next value; otherwise, <see langword="false"/>.</returns>
            /// <exception cref="InvalidOperationException">A key was added, or the dictionary was cleared or disposed, after the enumerator was created.</exception>
            public bool MoveNext()
            {
                var dictionary = _dictionary;
                if (_version != dictionary._version) ThrowVersionChanged();

                var entries = dictionary._entries;
                if (entries is not null)
                {
                    while (++_index < entries.Length)
                    {
                        if (entries[_index].State == EntryState.Occupied)
                        {
                            _current = entries[_index].Value;
                            return true;
                        }
                    }
                }
                _current = default!;
                return false;
            }

            /// <summary>Sets the enumerator back to its initial position, before the first value.</summary>
            /// <exception cref="InvalidOperationException">A key was added, or the dictionary was cleared or disposed, after the enumerator was created.</exception>
            public void Reset()
            {
                if (_version != _dictionary._version) ThrowVersionChanged();
                _index = -1;
                _current = default!;
            }

            /// <summary>Does nothing: the enumerator holds no resources.</summary>
            public readonly void Dispose() { }
        }
    }
}
