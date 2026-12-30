using System.Numerics;
using System.Runtime.CompilerServices;

namespace ZeroAlloc.Collections;

/// <summary>
/// Index and sizing arithmetic shared by <see cref="SpanDictionary{TKey, TValue}"/>,
/// <see cref="HeapSpanDictionary{TKey, TValue}"/> and <see cref="ConcurrentHeapSpanDictionary{TKey, TValue}"/>.
/// </summary>
/// <remarks>
/// The tables use only the largest power-of-two prefix of the rented array, so a probe step is a mask
/// instead of a division. Slots past that prefix stay Empty and are never probed. The start slot is
/// the high bits of the hash times the golden-ratio constant, so hash codes that differ only in their
/// low bits, such as sequential integers, or only in their high bits still spread over the table.
/// </remarks>
internal static class OpenAddressing
{
    /// <summary>The smallest table: keeps <see cref="Shift"/> at 30 or less.</summary>
    internal const int MinCapacity = 4;

    private const uint GoldenRatio = 0x9E3779B9u;

    /// <summary>Largest power of two that is at most <paramref name="rentedLength"/>.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static int UsableLength(int rentedLength) =>
        1 << (31 - BitOperations.LeadingZeroCount((uint)rentedLength));

    /// <summary>Right shift that turns a 32-bit product into an index below <paramref name="usableLength"/>.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static int Shift(int usableLength) => BitOperations.LeadingZeroCount((uint)usableLength - 1);

    /// <summary>First slot to probe for <paramref name="hash"/>.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static int Start(int hash, int shift) => (int)(((uint)hash * GoldenRatio) >> shift);

    /// <summary>
    /// True when one more occupied slot would put the used slots, live plus tombstones, at or above 3/4.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static bool IsFull(int used, int usableLength) => ((long)used + 1) * 4 >= (long)usableLength * 3;

    /// <summary>
    /// Length of the table to rebuild into when <see cref="IsFull"/> holds. It doubles when live entries
    /// fill at least 3/8 of the table, and stays the same size otherwise, which only drops tombstones.
    /// Either way the rebuilt table is under 3/4 full, and a same-size rebuild frees at least 3/8
    /// of the slots, so the cost is amortised O(1) per insert.
    /// </summary>
    internal static int RebuildLength(int count, int usableLength) =>
        ((long)count + 1) * 8 >= (long)usableLength * 3 ? usableLength * 2 : usableLength;

    internal static int ClampRequested(int capacity) => capacity < MinCapacity ? MinCapacity : capacity;
}
