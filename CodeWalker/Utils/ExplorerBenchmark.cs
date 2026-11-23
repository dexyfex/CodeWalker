using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text.Json;

namespace CodeWalker.Utils
{
    /// <summary>
    /// Opt-in stage timings for RPF Explorer startup and refresh, used by the benchmark project's
    /// "explorer" mode. Set CODEWALKER_EXPLORER_BENCHMARK to a file path: the explorer then starts up,
    /// waits for the file cache, refreshes once, writes its timings there as JSON and closes.
    /// </summary>
    public static class ExplorerBenchmark
    {
        public static readonly string OutputPath = Environment.GetEnvironmentVariable("CODEWALKER_EXPLORER_BENCHMARK");
        public static bool Enabled => !string.IsNullOrEmpty(OutputPath);

        private static readonly object SyncRoot = new object();
        private static readonly List<Stage> Stages = new List<Stage>();
        private static double usableMs;

        private sealed record Stage(string Name, double Ms, double AllocatedMB, int Gen0, int Gen1, int Gen2);
        private sealed record Run(List<Stage> Stages, double TotalMs, double PeakWorkingSetMB);

        /// <summary>Starts timing a stage; dispose the result to end it. Does nothing unless enabled.</summary>
        public static Scope Time(string name) => Enabled ? new Scope(name) : default;

        /// <summary>Records a stage that started when the process did, e.g. runtime and form startup.</summary>
        public static void SinceProcessStart(string name)
        {
            if (!Enabled) return;
            var ms = (DateTime.Now - Process.GetCurrentProcess().StartTime).TotalMilliseconds;
            Add(new Stage(name, ms, GC.GetTotalAllocatedBytes() / 1e6, GC.CollectionCount(0), GC.CollectionCount(1), GC.CollectionCount(2)));
        }

        /// <summary>Marks the moment the explorer is usable (tree shown, start folder opened).</summary>
        public static void MarkUsable()
        {
            if (!Enabled || usableMs != 0) return;
            usableMs = (DateTime.Now - Process.GetCurrentProcess().StartTime).TotalMilliseconds;
        }

        public static void Write()
        {
            if (!Enabled) return;
            lock (SyncRoot)
            {
                var run = new Run(Stages, usableMs, Process.GetCurrentProcess().PeakWorkingSet64 / 1e6);
                File.WriteAllText(OutputPath, JsonSerializer.Serialize(run));
            }
        }

        private static void Add(Stage stage)
        {
            lock (SyncRoot) Stages.Add(stage);
        }

        public readonly struct Scope : IDisposable
        {
            private readonly string name;
            private readonly long start, alloc;
            private readonly int gen0, gen1, gen2;

            public Scope(string name)
            {
                this.name = name;
                start = Stopwatch.GetTimestamp();
                alloc = GC.GetTotalAllocatedBytes();
                (gen0, gen1, gen2) = (GC.CollectionCount(0), GC.CollectionCount(1), GC.CollectionCount(2));
            }

            public void Dispose()
            {
                if (name == null) return;
                Add(new Stage(name, Stopwatch.GetElapsedTime(start).TotalMilliseconds,
                    (GC.GetTotalAllocatedBytes() - alloc) / 1e6,
                    GC.CollectionCount(0) - gen0, GC.CollectionCount(1) - gen1, GC.CollectionCount(2) - gen2));
            }
        }
    }
}
