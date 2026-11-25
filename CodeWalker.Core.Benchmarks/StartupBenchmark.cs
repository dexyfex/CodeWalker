using System.Diagnostics;
using System.Text.Json;
using CodeWalker.Core.Tests;
using CodeWalker.GameFiles;
using CodeWalker.World;

namespace CodeWalker.Core.Benchmarks;

public sealed record StageResult(string Name, double Ms, double AllocatedMB, int Gen0, int Gen1, int Gen2);

public sealed record StartupRun(List<StageResult> Stages, double TotalMs, double PeakWorkingSetMB);

/// <summary>
/// Replays what the CodeWalker world view loads on startup (WorldForm.ContentThread: keys,
/// GameFileCache.Init, then LoadWorld) and times each stage.
/// </summary>
public static class StartupBenchmark
{
    /// <summary>
    /// GameFileCache.Init's own status messages that start a stage. Other messages (per-file progress,
    /// "Scan complete") are counted towards the stage they happen in.
    /// </summary>
    private static readonly Dictionary<string, string> CacheStages = new()
    {
        ["Building jenkindex..."] = "JenkIndex",
        ["Building global dictionaries..."] = "Global dictionaries",
        ["Building DLC List..."] = "DLC list",
        ["Building active RPF dictionary..."] = "Active RPF dictionary",
        ["Building map dictionaries..."] = "Map dictionaries",
        ["Loading manifests..."] = "Manifests",
        ["Loading global texture list..."] = "Global texture list",
        ["Loading cache..."] = "Map cache",
        ["Loading archetypes..."] = "Archetypes",
        ["Loading strings..."] = "Strings",
        ["Loading vehicles..."] = "Vehicles",
        ["Loading peds..."] = "Peds",
        ["Loading audio..."] = "Audio",
    };

    /// <summary>Runs startup once in this process and returns the per-stage timings.</summary>
    public static StartupRun RunOnce(TestSettings settings)
    {
        var timer = new StageTimer();
        var total = Stopwatch.StartNew();

        timer.Begin("Keys");
        GTA5Keys.LoadFromPath(settings.GtaPath, false, settings.GtaKey);

        // Same arguments as GameFileCacheFactory.Create() with CodeWalker's default settings.
        var cache = new GameFileCache(2147483648, 10, settings.GtaPath, false, "", false, "Installers;_CommonRedist", status =>
        {
            if (CacheStages.TryGetValue(status, out var stage))
            {
                timer.Begin(stage);
            }
        }, _ => { });
        timer.Begin("RPF scan");
        cache.Init();

        // WorldForm.LoadWorld()
        void NoStatus(string _) { }
        var timecycle = new Timecycle();
        var weather = new Weather();
        timer.Begin("Timecycles"); timecycle.Init(cache, NoStatus);
        timer.Begin("Materials"); BoundsMaterialTypes.Init(cache);
        timer.Begin("Weather"); weather.Init(cache, NoStatus, timecycle);
        timer.Begin("Clouds"); new Clouds().Init(cache, NoStatus, weather);
        timer.Begin("Water"); new Water().Init(cache, NoStatus);
        timer.Begin("Trains"); new Trains().Init(cache, NoStatus);
        timer.Begin("Scenarios"); new Scenarios().Init(cache, NoStatus, timecycle);
        timer.Begin("Popzones"); new PopZones().Init(cache, NoStatus);
        timer.Begin("Heightmaps"); new Heightmaps().Init(cache, NoStatus);
        timer.Begin("Watermaps"); new Watermaps().Init(cache, NoStatus);
        timer.Begin("Audio zones"); new AudioZones().Init(cache, NoStatus);
        timer.Begin("World (Space)"); new Space().Init(cache, NoStatus);
        timer.End();

        total.Stop();
        return new StartupRun(timer.Stages, total.Elapsed.TotalMilliseconds, Process.GetCurrentProcess().PeakWorkingSet64 / 1e6);
    }

    /// <summary>
    /// Runs startup in a fresh process per run (static state like JenkIndex would otherwise carry over)
    /// and aggregates the results.
    /// </summary>
    public static List<StartupRun> RunInFreshProcesses(int runs)
    {
        var results = new List<StartupRun>();
        var self = Environment.ProcessPath!;
        var assembly = typeof(StartupBenchmark).Assembly.Location;
        for (int i = 0; i < runs; i++)
        {
            Console.Error.WriteLine($"Startup run {i + 1}/{runs}...");
            // Under "dotnet <dll>" ProcessPath is dotnet itself, so pass the assembly along.
            var isHost = Path.GetFileNameWithoutExtension(self).Equals("dotnet", StringComparison.OrdinalIgnoreCase);
            var psi = new ProcessStartInfo(self) { RedirectStandardOutput = true, UseShellExecute = false };
            if (isHost) psi.ArgumentList.Add(assembly);
            psi.ArgumentList.Add("startup-once");
            using var p = Process.Start(psi)!;
            var output = p.StandardOutput.ReadToEnd();
            p.WaitForExit();
            var line = output.Split('\n').LastOrDefault(l => l.StartsWith("RESULT "))
                ?? throw new InvalidOperationException($"Startup run {i + 1} failed (exit code {p.ExitCode}):\n{output}");
            results.Add(JsonSerializer.Deserialize<StartupRun>(line["RESULT ".Length..])!);
        }
        return results;
    }

    private sealed class StageTimer
    {
        public List<StageResult> Stages { get; } = [];
        private string? name;
        private long start, alloc;
        private int gen0, gen1, gen2;

        public void Begin(string stage)
        {
            End();
            name = stage;
            start = Stopwatch.GetTimestamp();
            alloc = GC.GetTotalAllocatedBytes();
            (gen0, gen1, gen2) = (GC.CollectionCount(0), GC.CollectionCount(1), GC.CollectionCount(2));
        }

        public void End()
        {
            if (name == null) return;
            Stages.Add(new StageResult(name,
                Stopwatch.GetElapsedTime(start).TotalMilliseconds,
                (GC.GetTotalAllocatedBytes() - alloc) / 1e6,
                GC.CollectionCount(0) - gen0, GC.CollectionCount(1) - gen1, GC.CollectionCount(2) - gen2));
            name = null;
        }
    }
}
