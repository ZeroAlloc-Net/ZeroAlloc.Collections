using System.Collections.Generic;
using Xunit;

namespace ZeroAlloc.Collections.Tests;

/// <summary>
/// Add/remove churn on the three open-addressing dictionaries. Removed keys leave tombstones; if they
/// were never reclaimed, no Empty slot would remain and every lookup of an absent key would scan the
/// whole table. The probe-length assertions pin that a miss ends within a few probes.
/// </summary>
public class DictionaryChurnTests
{
    private const int Window = 300;
    private const int Steps = 20_000;
    // Linear probing at a load of at most 3/4 averages about 8.5 probes for a miss; the golden-ratio
    // mix keeps sequential keys from clustering. A table scan would cost the whole table length.
    private const double MaxAverageMissProbes = 16;

    [Theory]
    [InlineData(1, 1)]
    [InlineData(3, 2)]
    [InlineData(4, 4)]
    [InlineData(5, 4)]
    [InlineData(1000, 512)]
    [InlineData(1024, 1024)]
    [InlineData(1025, 1024)]
    public void UsableLength_IsLargestPowerOfTwoAtMostRentedLength(int rented, int expected)
    {
        Assert.Equal(expected, OpenAddressing.UsableLength(rented));
    }

    [Theory]
    [InlineData(4)]
    [InlineData(64)]
    [InlineData(1024)]
    public void Start_StaysInsideTable_ForAnyHash(int length)
    {
        int shift = OpenAddressing.Shift(length);
        foreach (int hash in new[] { 0, 1, 2, 12345, int.MaxValue, int.MaxValue - 1 })
        {
            int start = OpenAddressing.Start(hash, shift);
            Assert.InRange(start, 0, length - 1);
        }
    }

    [Fact]
    public void SpanDictionary_SlidingWindow_EveryLiveKeyFoundEveryRemovedKeyMissing()
    {
        var d = new SpanDictionary<int, int>(Window);
        try
        {
            for (int i = 0; i < Window; i++) d.Add(i, i * 2);
            for (int step = 0; step < Steps; step++)
            {
                Assert.True(d.Remove(step));
                d.Add(step + Window, (step + Window) * 2);
            }
            Assert.Equal(Window, d.Count);
            for (int k = 0; k < Steps + Window; k++)
            {
                bool live = k >= Steps;
                Assert.Equal(live, d.TryGetValue(k, out var v));
                if (live) Assert.Equal(k * 2, v);
            }
            Assert.False(d.Remove(0));

            Assert.True(d.EmptySlotCount >= d.TableLength / 4);
            Assert.True(AverageMissProbes(d) < MaxAverageMissProbes);
        }
        finally { d.Dispose(); }
    }

    [Fact]
    public void HeapSpanDictionary_SlidingWindow_EveryLiveKeyFoundEveryRemovedKeyMissing()
    {
        using var d = new HeapSpanDictionary<int, int>(Window);
        for (int i = 0; i < Window; i++) d.Add(i, i * 2);
        for (int step = 0; step < Steps; step++)
        {
            Assert.True(d.Remove(step));
            d.Add(step + Window, (step + Window) * 2);
        }
        Assert.Equal(Window, d.Count);
        for (int k = 0; k < Steps + Window; k++)
        {
            bool live = k >= Steps;
            Assert.Equal(live, d.TryGetValue(k, out var v));
            if (live) Assert.Equal(k * 2, v);
        }
        Assert.False(d.Remove(0));

        Assert.True(d.EmptySlotCount >= d.TableLength / 4);
        double total = 0;
        for (int k = 1; k <= Steps; k++) total += d.CountProbes(-k);
        Assert.True(total / Steps < MaxAverageMissProbes);
    }

    [Fact]
    public void ConcurrentHeapSpanDictionary_SlidingWindow_EveryLiveKeyFoundEveryRemovedKeyMissing()
    {
        using var d = new ConcurrentHeapSpanDictionary<int, int>(Window);
        for (int i = 0; i < Window; i++) Assert.True(d.TryAdd(i, i * 2));
        for (int step = 0; step < Steps; step++)
        {
            Assert.True(d.TryRemove(step, out _));
            Assert.True(d.TryAdd(step + Window, (step + Window) * 2));
        }
        Assert.Equal(Window, d.Count);
        for (int k = 0; k < Steps + Window; k++)
        {
            bool live = k >= Steps;
            Assert.Equal(live, d.TryGetValue(k, out var v));
            if (live) Assert.Equal(k * 2, v);
        }
        Assert.False(d.TryRemove(0, out _));

        Assert.True(d.EmptySlotCount >= d.TableLength / 4);
        double total = 0;
        for (int k = 1; k <= Steps; k++) total += d.CountProbes(-k);
        Assert.True(total / Steps < MaxAverageMissProbes);
    }

    [Fact]
    public void HeapSpanDictionary_ChurnAtFixedKeySet_DoesNotGrowWithoutBound()
    {
        // Removing and re-adding the same keys must reclaim tombstones, not double the table each round.
        using var d = new HeapSpanDictionary<int, int>(Window);
        for (int i = 0; i < Window; i++) d.Add(i, i);
        for (int round = 0; round < 200; round++)
        {
            for (int i = 0; i < Window; i++)
            {
                Assert.True(d.Remove(i));
                d.Add(i, round);
            }
        }
        Assert.Equal(Window, d.Count);
        Assert.True(d.TableLength <= 4 * Window, $"table grew to {d.TableLength}");
    }

    [Fact]
    public void SequentialKeys_DoNotCluster_OnFreshTable()
    {
        // 1000 sequential keys: without hash mixing a miss for a key next to the run scans the run.
        using var d = new HeapSpanDictionary<int, int>(1000);
        for (int i = 0; i < 1000; i++) d.Add(i, i);
        double total = 0;
        for (int k = 0; k < 1000; k++) total += d.CountProbes(k + 1000);
        Assert.True(total / 1000 < MaxAverageMissProbes);
    }

    [Fact]
    public void SpanDictionary_OverwriteExistingKeys_DoesNotRebuild()
    {
        var d = new SpanDictionary<int, int>(4);
        try
        {
            for (int i = 0; i < 100; i++) d[i] = i;
            int length = d.TableLength;
            for (int i = 0; i < 100; i++) d[i] = i + 1;
            Assert.Equal(length, d.TableLength);
            Assert.Equal(100, d.Count);
        }
        finally { d.Dispose(); }
    }

    private static double AverageMissProbes(SpanDictionary<int, int> d)
    {
        double total = 0;
        for (int k = 1; k <= Steps; k++) total += d.CountProbes(-k);
        return total / Steps;
    }
}
