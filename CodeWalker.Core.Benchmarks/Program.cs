using System.Text.Json;
using BenchmarkDotNet.Configs;
using Perfolizer.Horology;
using BenchmarkDotNet.Jobs;
using BenchmarkDotNet.Running;
using BenchmarkDotNet.Toolchains.InProcess.Emit;
using CodeWalker.Core.Benchmarks;
using CodeWalker.Core.Tests;

// Usage:
//   startup [--runs N] [--out results.json] [--append]   time CodeWalker's startup, one fresh process per run
//   explorer --exe <RPF Explorer exe> [--runs N] [--out results.json] [--append]   time RPF Explorer startup and refresh
//   files [--out results.json] [BenchmarkDotNet args, e.g. --filter *ytyp*]
//   compare <baseline.json> <current.json>    print a comparison of two result files
//   lowercase [BenchmarkDotNet args]           EnsureLower lowercasing vs ToLowerOrdinal
//   blocktype [BenchmarkDotNet args]           ReadBlock typed-block resolution, old throwaway new T() vs static GetType
//   readstring [BenchmarkDotNet args]          DataReader.ReadString over names from game resources, current vs previous vs original
//   clamp [BenchmarkDotNet args]               Vector3.Clamp vs ClampNative vs CollisionMath's per-component comparisons
//   boxtest [BenchmarkDotNet args]             CollisionMath box tests, scalar comparisons vs the current code
//   readvector [BenchmarkDotNet args]          DataReader.ReadVector3/ReadVector4/ReadMatrix, one read vs float by float, both endianesses
//   xmlexport [BenchmarkDotNet args]           exporting loaded ydr/yft files to XML, whole and vertex/index buffers only
var mode = args.FirstOrDefault() ?? "";
var rest = args.Skip(1).ToList();
string? Option(string name)
{
    var i = rest.IndexOf(name);
    if (i < 0 || i + 1 >= rest.Count) return null;
    var value = rest[i + 1];
    rest.RemoveRange(i, 2);
    return value;
}
var json = new JsonSerializerOptions { WriteIndented = true };

switch (mode)
{
    case "startup-once":
        Console.WriteLine("RESULT " + JsonSerializer.Serialize(StartupBenchmark.RunOnce(TestSettings.Current)));
        return 0;

    case "startup":
    {
        var runs = int.Parse(Option("--runs") ?? "3");
        var output = Option("--out");
        var append = rest.Remove("--append");
        var results = new Results("startup", StartupBenchmark.RunInFreshProcesses(runs), null);
        if (append && output != null && File.Exists(output))
        {
            // Lets a script interleave runs of two versions, so disk cache and CPU boost affect both alike.
            var earlier = JsonSerializer.Deserialize<Results>(File.ReadAllText(output))!;
            results = results with { Runs = [.. earlier.Runs ?? [], .. results.Runs!] };
        }
        Report.PrintStartup(results);
        if (output != null) File.WriteAllText(output, JsonSerializer.Serialize(results, json));
        return 0;
    }

    case "explorer":
    {
        var exe = Option("--exe") ?? throw new ArgumentException("explorer needs --exe <path to CodeWalker RPF Explorer.exe>");
        var runs = int.Parse(Option("--runs") ?? "3");
        var output = Option("--out");
        var append = rest.Remove("--append");
        var results = new Results("startup", ExplorerBenchmark.Run(exe, runs), null);
        if (append && output != null && File.Exists(output))
        {
            var earlier = JsonSerializer.Deserialize<Results>(File.ReadAllText(output))!;
            results = results with { Runs = [.. earlier.Runs ?? [], .. results.Runs!] };
        }
        Report.PrintStartup(results, "Total = until the tree is shown and the start folder is open");
        if (output != null) File.WriteAllText(output, JsonSerializer.Serialize(results, json));
        return 0;
    }

    case "files":
    {
        var output = Option("--out");
        // In-process, so the game install is scanned once rather than once per benchmark case.
        // Short iterations keep a full run to a few minutes; medians of these loads are stable enough.
        var config = DefaultConfig.Instance
            .AddJob(Job.Default.WithToolchain(InProcessEmitToolchain.Instance)
                .WithWarmupCount(2).WithIterationCount(6).WithIterationTime(TimeInterval.FromMilliseconds(250)))
            .WithOptions(ConfigOptions.DisableOptimizationsValidator);
        var summaries = BenchmarkSwitcher.FromTypes([typeof(FileLoadBenchmarks)]).Run([.. rest], config);
        var files = summaries.SelectMany(s => s.Reports)
            .Where(r => r.ResultStatistics != null)
            .Select(r => new FileResult(
                $"{r.BenchmarkCase.Parameters["File"]} {r.BenchmarkCase.Descriptor.WorkloadMethod.Name}",
                r.ResultStatistics!.Median / 1e6,
                (r.GcStats.GetBytesAllocatedPerOperation(r.BenchmarkCase) ?? 0) / 1e6))
            .ToList();
        if (output != null) File.WriteAllText(output, JsonSerializer.Serialize(new Results("files", null, files), json));
        return 0;
    }

    case "lowercase":
        BenchmarkSwitcher.FromTypes([typeof(LowercaseBenchmarks)]).Run([.. rest, "--filter", "*"],
            DefaultConfig.Instance.AddJob(Job.ShortRun.WithToolchain(InProcessEmitToolchain.Instance)));
        return 0;

    case "blocktype":
        BenchmarkSwitcher.FromTypes([typeof(BlockTypeBenchmarks)]).Run([.. rest, "--filter", "*"],
            DefaultConfig.Instance.AddJob(Job.ShortRun.WithToolchain(InProcessEmitToolchain.Instance)));
        return 0;

    case "readstring":
        // In-process, so the game install is scanned and the names collected once.
        BenchmarkSwitcher.FromTypes([typeof(ReadStringBenchmarks)]).Run([.. rest, "--filter", "*"],
            DefaultConfig.Instance.AddJob(Job.ShortRun.WithToolchain(InProcessEmitToolchain.Instance)));
        return 0;

    case "clamp":
        BenchmarkSwitcher.FromTypes([typeof(ClampBenchmarks)]).Run([.. rest, "--filter", "*"],
            DefaultConfig.Instance.AddJob(Job.ShortRun.WithToolchain(InProcessEmitToolchain.Instance)));
        return 0;

    case "boxtest":
        BenchmarkSwitcher.FromTypes([typeof(BoxTestBenchmarks)]).Run([.. rest, "--filter", "*"],
            DefaultConfig.Instance.AddJob(Job.ShortRun.WithToolchain(InProcessEmitToolchain.Instance)));
        return 0;

    case "readvector":
        BenchmarkSwitcher.FromTypes([typeof(ReadVectorBenchmarks)]).Run([.. rest, "--filter", "*"],
            DefaultConfig.Instance.AddJob(Job.ShortRun.WithToolchain(InProcessEmitToolchain.Instance)));
        return 0;

    case "xmlexport":
        // In-process, so the game install is scanned once.
        BenchmarkSwitcher.FromTypes([typeof(XmlExportBenchmarks)]).Run(rest.Contains("--filter") ? [.. rest] : [.. rest, "--filter", "*"],
            DefaultConfig.Instance
                .AddJob(Job.Default.WithToolchain(InProcessEmitToolchain.Instance)
                    .WithWarmupCount(3).WithIterationCount(8).WithIterationTime(TimeInterval.FromMilliseconds(300)))
                .WithOptions(ConfigOptions.DisableOptimizationsValidator));
        return 0;

    case "compare" when rest.Count == 2:
    {
        var baseline = JsonSerializer.Deserialize<Results>(File.ReadAllText(rest[0]))!;
        var current = JsonSerializer.Deserialize<Results>(File.ReadAllText(rest[1]))!;
        Report.Compare(baseline, current);
        return 0;
    }

    default:
        Console.Error.WriteLine("Usage: startup [--runs N] [--out file] | files [--out file] [BenchmarkDotNet args] | compare <baseline.json> <current.json>");
        return 1;
}
