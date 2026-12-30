using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Configs;
using ZeroAlloc.Collections;

namespace ZeroAlloc.Collections.Benchmarks;

/// <summary>
/// TryGetValue on 1,000 int keys against <see cref="Dictionary{TKey, TValue}"/>, for a hit, a miss and a
/// miss after 100,000 remove/add pairs at a fixed count. The churn row is the one a tombstone-ridden
/// table used to lose by three orders of magnitude.
/// </summary>
[MemoryDiagnoser]
[ShortRunJob]
[GroupBenchmarksBy(BenchmarkLogicalGroupRule.ByCategory)]
[CategoriesColumn]
public class DictionaryLookupBenchmarks
{
    private const int Live = 1000;
    private const int Churn = 100_000;
    private const int Lookups = 1024;

    private Dictionary<int, int> _bcl = null!;
    private HeapSpanDictionary<int, int> _heap = null!;
    private HeapSpanDictionary<int, int> _heapChurned = null!;
    private Dictionary<int, int> _bclChurned = null!;

    [GlobalSetup]
    public void Setup()
    {
        _bcl = new Dictionary<int, int>(Live);
        _heap = new HeapSpanDictionary<int, int>(Live);
        _bclChurned = new Dictionary<int, int>(Live);
        _heapChurned = new HeapSpanDictionary<int, int>(Live);
        for (int i = 0; i < Live; i++)
        {
            _bcl.Add(i, i);
            _heap.Add(i, i);
            _bclChurned.Add(i, i);
            _heapChurned.Add(i, i);
        }
        for (int i = 0; i < Churn; i++)
        {
            _bclChurned.Remove(i);
            _bclChurned.Add(i + Live, i);
            _heapChurned.Remove(i);
            _heapChurned.Add(i + Live, i);
        }
    }

    [GlobalCleanup]
    public void Cleanup()
    {
        _heap.Dispose();
        _heapChurned.Dispose();
    }

    [Benchmark(Baseline = true)]
    [BenchmarkCategory("Hit")]
    public int Dictionary_Hit()
    {
        int sum = 0;
        for (int i = 0; i < Lookups; i++) if (_bcl.TryGetValue(i % Live, out var v)) sum += v;
        return sum;
    }

    [Benchmark]
    [BenchmarkCategory("Hit")]
    public int HeapSpanDictionary_Hit()
    {
        int sum = 0;
        for (int i = 0; i < Lookups; i++) if (_heap.TryGetValue(i % Live, out var v)) sum += v;
        return sum;
    }

    // SpanDictionary is a ref struct and cannot be a field, so its row builds the table inside the
    // measured call; the baseline in the same category builds a Dictionary the same way.
    [Benchmark(Baseline = true)]
    [BenchmarkCategory("BuildAndHit")]
    public int Dictionary_BuildAndHit()
    {
        var d = new Dictionary<int, int>(Live);
        for (int i = 0; i < Live; i++) d.Add(i, i);
        int sum = 0;
        for (int i = 0; i < Lookups; i++) if (d.TryGetValue(i % Live, out var v)) sum += v;
        return sum;
    }

    [Benchmark]
    [BenchmarkCategory("BuildAndHit")]
    public int SpanDictionary_BuildAndHit()
    {
        var d = new SpanDictionary<int, int>(Live);
        for (int i = 0; i < Live; i++) d.Add(i, i);
        int sum = 0;
        for (int i = 0; i < Lookups; i++) if (d.TryGetValue(i % Live, out var v)) sum += v;
        d.Dispose();
        return sum;
    }

    [Benchmark(Baseline = true)]
    [BenchmarkCategory("Miss")]
    public int Dictionary_Miss()
    {
        int hits = 0;
        for (int i = 0; i < Lookups; i++) if (_bcl.TryGetValue(-1 - i, out _)) hits++;
        return hits;
    }

    [Benchmark]
    [BenchmarkCategory("Miss")]
    public int HeapSpanDictionary_Miss()
    {
        int hits = 0;
        for (int i = 0; i < Lookups; i++) if (_heap.TryGetValue(-1 - i, out _)) hits++;
        return hits;
    }

    [Benchmark(Baseline = true)]
    [BenchmarkCategory("MissAfterChurn")]
    public int Dictionary_MissAfterChurn()
    {
        int hits = 0;
        for (int i = 0; i < Lookups; i++) if (_bclChurned.TryGetValue(-1 - i, out _)) hits++;
        return hits;
    }

    [Benchmark]
    [BenchmarkCategory("MissAfterChurn")]
    public int HeapSpanDictionary_MissAfterChurn()
    {
        int hits = 0;
        for (int i = 0; i < Lookups; i++) if (_heapChurned.TryGetValue(-1 - i, out _)) hits++;
        return hits;
    }
}
