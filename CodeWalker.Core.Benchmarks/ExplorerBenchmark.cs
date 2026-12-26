using System.Diagnostics;
using System.Text.Json;

namespace CodeWalker.Core.Benchmarks;

/// <summary>
/// Times RPF Explorer startup and refresh by launching the real exe, which records its own stages
/// when CODEWALKER_EXPLORER_BENCHMARK is set (see CodeWalker.Utils.ExplorerBenchmark): startup until
/// the tree is shown, the background file cache, then one refresh. It uses the explorer's own settings
/// (GTA folder, extra folders, start folder) for that exe path.
/// </summary>
public static class ExplorerBenchmark
{
    public static List<StartupRun> Run(string exe, int runs)
    {
        var results = new List<StartupRun>();
        var output = Path.Combine(Path.GetTempPath(), $"cw-explorer-benchmark-{Environment.ProcessId}.json");
        for (int i = 0; i < runs; i++)
        {
            Console.Error.WriteLine($"Explorer run {i + 1}/{runs}...");
            File.Delete(output);
            var psi = new ProcessStartInfo(Path.GetFullPath(exe)) { UseShellExecute = false };
            psi.Environment["CODEWALKER_EXPLORER_BENCHMARK"] = output;
            using var p = Process.Start(psi)!;
            if (!p.WaitForExit(TimeSpan.FromMinutes(5)))
            {
                p.Kill();
                throw new TimeoutException($"Explorer run {i + 1} didn't finish within 5 minutes.");
            }
            if (!File.Exists(output))
            {
                throw new InvalidOperationException($"Explorer run {i + 1} wrote no results (exit code {p.ExitCode}).");
            }
            results.Add(JsonSerializer.Deserialize<StartupRun>(File.ReadAllText(output))!);
        }
        File.Delete(output);
        return results;
    }
}
