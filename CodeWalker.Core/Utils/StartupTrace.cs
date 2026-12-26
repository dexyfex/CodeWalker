using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text;
using System.Threading;

namespace CodeWalker;

/// <summary>
/// Times the phases of startup and logs each one through <see cref="Trace"/> as it finishes, with how far into the
/// process it ended and what the GC did during it. Wrap a phase in <c>using (StartupTrace.Phase("name"))</c>; phases
/// can nest and run on any thread. <see cref="LogSummary"/> logs every phase so far, slowest first.
/// </summary>
public static class StartupTrace
{
    public static bool Enabled = true;

    private static readonly long startTimestamp = Stopwatch.GetTimestamp();
    private static readonly double processStartOffsetMs = GetProcessStartOffsetMs();
    private static readonly List<Entry> entries = [];
    private static readonly HashSet<string> marked = [];

    [ThreadStatic] private static int depth;

    private readonly record struct Entry(string Name, int Depth, string Thread, double StartMs, double DurationMs, long Allocated, int Gen0, int Gen1, int Gen2);

    /// <summary>Milliseconds since the process started, including runtime startup before this class was first used.</summary>
    public static double NowMs => processStartOffsetMs + Stopwatch.GetElapsedTime(startTimestamp).TotalMilliseconds;

    public static Scope Phase(string name) => Enabled ? new Scope(name) : default;

    /// <summary>Logs a point in time, e.g. the first frame. Only the first mark with each name is logged.</summary>
    public static void Mark(string name)
    {
        if (!Enabled) return;
        lock (entries)
        {
            if (!marked.Add(name)) return;
        }
        Trace.TraceInformation($"[startup] -- {name} at {NowMs:F0} ms ({ThreadName()})");
    }

    /// <summary>Logs every phase recorded so far, slowest first. Nested phases are included, so times overlap.</summary>
    public static void LogSummary(string title, int maxPhases = 40)
    {
        if (!Enabled) return;
        Entry[] all;
        lock (entries)
        {
            all = entries.ToArray();
        }
        var sb = new StringBuilder();
        sb.Append($"[startup] {title} at {NowMs:F0} ms. Slowest phases (nested phases overlap their parents):");
        foreach (var e in all.OrderByDescending(e => e.DurationMs).Take(maxPhases))
        {
            sb.AppendLine();
            sb.Append($"    {e.DurationMs,9:F1} ms  {new string(' ', e.Depth * 2)}{e.Name}  [{e.StartMs:F0}-{e.StartMs + e.DurationMs:F0} ms, {e.Thread}, alloc {e.Allocated / (1024.0 * 1024.0):F1} MB, gc {e.Gen0}/{e.Gen1}/{e.Gen2}]");
        }
        Trace.TraceInformation(sb.ToString());
    }

    private static string ThreadName()
    {
        var t = Thread.CurrentThread;
        return t.Name ?? (t.IsThreadPoolThread ? $"pool #{t.ManagedThreadId}" : $"thread #{t.ManagedThreadId}");
    }

    private static double GetProcessStartOffsetMs()
    {
        try
        {
            using var p = Process.GetCurrentProcess();
            return Math.Max(0.0, (DateTime.Now - p.StartTime).TotalMilliseconds);
        }
        catch
        {
            return 0.0;
        }
    }

    public readonly struct Scope : IDisposable
    {
        private readonly string name;
        private readonly long start;
        private readonly double startMs;
        private readonly long allocated;
        private readonly int gen0, gen1, gen2;

        internal Scope(string name)
        {
            this.name = name;
            depth++;
            startMs = NowMs;
            allocated = GC.GetTotalAllocatedBytes();
            gen0 = GC.CollectionCount(0);
            gen1 = GC.CollectionCount(1);
            gen2 = GC.CollectionCount(2);
            start = Stopwatch.GetTimestamp();
        }

        public void Dispose()
        {
            if (name is null) return;
            var duration = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
            depth--;
            // allocations and collections are process-wide, so they include whatever other threads did meanwhile
            var e = new Entry(name, depth, ThreadName(), startMs, duration,
                GC.GetTotalAllocatedBytes() - allocated,
                GC.CollectionCount(0) - gen0, GC.CollectionCount(1) - gen1, GC.CollectionCount(2) - gen2);
            lock (entries)
            {
                entries.Add(e);
            }
            Trace.TraceInformation($"[startup] {new string(' ', depth * 2)}{name}: {duration:F1} ms (ended at {startMs + duration:F0} ms, {e.Thread}, alloc {e.Allocated / (1024.0 * 1024.0):F1} MB, gc {e.Gen0}/{e.Gen1}/{e.Gen2})");
        }
    }
}
