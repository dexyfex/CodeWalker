namespace CodeWalker.Core.Benchmarks;

public sealed record FileResult(string Name, double MedianMs, double AllocatedMB);

/// <summary>A results file: startup runs or file benchmark results.</summary>
public sealed record Results(string Kind, List<StartupRun>? Runs, List<FileResult>? Files);

public static class Report
{
    private static double Median(IEnumerable<double> values)
    {
        var v = values.Order().ToArray();
        return v.Length == 0 ? double.NaN : v.Length % 2 == 1 ? v[v.Length / 2] : (v[v.Length / 2 - 1] + v[v.Length / 2]) / 2;
    }

    /// <summary>Median per stage over the runs, in stage order.</summary>
    private static List<(string Name, double Ms, double MB)> StageMedians(Results r)
    {
        var runs = r.Runs ?? [];
        var names = runs.SelectMany(run => run.Stages.Select(s => s.Name)).Distinct().ToList();
        var rows = names.Select(n => (n,
            Median(runs.Select(run => run.Stages.Where(s => s.Name == n).Sum(s => s.Ms))),
            Median(runs.Select(run => run.Stages.Where(s => s.Name == n).Sum(s => s.AllocatedMB))))).ToList();
        rows.Add(("Total", Median(runs.Select(run => run.TotalMs)), Median(runs.Select(run => run.Stages.Sum(s => s.AllocatedMB)))));
        return rows;
    }

    public static void PrintStartup(Results r, string? note = null)
    {
        var runs = r.Runs ?? [];
        Console.WriteLine($"\nStartup, median of {runs.Count} runs (each in a fresh process):\n");
        if (note != null) Console.WriteLine(note + "\n");
        Console.WriteLine($"{"Stage",-28} {"Time",10} {"Allocated",12} {"Gen2 GCs",9}");
        foreach (var (name, ms, mb) in StageMedians(r))
        {
            var gen2 = name == "Total" ? runs.Select(x => (double)x.Stages.Sum(s => s.Gen2)) : runs.Select(x => (double)x.Stages.Where(s => s.Name == name).Sum(s => s.Gen2));
            Console.WriteLine($"{name,-28} {ms,7:F0} ms {mb,9:F0} MB {Median(gen2),9:F0}");
        }
        Console.WriteLine($"{"Peak working set",-28} {Median(runs.Select(x => x.PeakWorkingSetMB)),7:F0} MB");
    }

    public static void Compare(Results baseline, Results current)
    {
        static string Change(double b, double c) => double.IsNaN(b) || double.IsNaN(c) || b == 0 ? "" : $"{(c - b) / b * 100,+7:+0;-0;0}%";

        if (baseline.Kind == "startup")
        {
            var b = StageMedians(baseline).ToDictionary(x => x.Name);
            var c = StageMedians(current);
            Console.WriteLine($"{"Stage",-28} {"Baseline",10} {"Current",10} {"Change",8}   {"Alloc base",11} {"Alloc now",10} {"Change",8}");
            foreach (var row in c.Concat(b.Values.Where(x => c.All(y => y.Name != x.Name))))
            {
                var bs = b.TryGetValue(row.Name, out var v) ? v : (row.Name, double.NaN, double.NaN);
                var cs = c.Any(x => x.Name == row.Name) ? row : (row.Name, double.NaN, double.NaN);
                Console.WriteLine($"{row.Name,-28} {bs.Item2,7:F0} ms {cs.Item2,7:F0} ms {Change(bs.Item2, cs.Item2),8}   {bs.Item3,8:F0} MB {cs.Item3,7:F0} MB {Change(bs.Item3, cs.Item3),8}");
            }
            double peak(Results r) => Median((r.Runs ?? []).Select(x => x.PeakWorkingSetMB));
            Console.WriteLine($"{"Peak working set",-28} {peak(baseline),7:F0} MB {peak(current),7:F0} MB {Change(peak(baseline), peak(current)),8}");
        }
        else
        {
            var b = (baseline.Files ?? []).ToDictionary(f => f.Name);
            Console.WriteLine($"{"Benchmark",-28} {"Baseline",11} {"Current",11} {"Change",8}   {"Alloc base",11} {"Alloc now",10} {"Change",8}");
            foreach (var f in current.Files ?? [])
            {
                var bf = b.GetValueOrDefault(f.Name);
                Console.WriteLine($"{f.Name,-28} {bf?.MedianMs ?? double.NaN,8:F3} ms {f.MedianMs,8:F3} ms {Change(bf?.MedianMs ?? double.NaN, f.MedianMs),8}   {bf?.AllocatedMB ?? double.NaN,8:F2} MB {f.AllocatedMB,7:F2} MB {Change(bf?.AllocatedMB ?? double.NaN, f.AllocatedMB),8}");
            }
        }
    }
}
