using System.Collections.Concurrent;
using System.ComponentModel;
using System.Globalization;
using CodeWalker.GameFiles;
using Spectre.Console;
using Spectre.Console.Cli;

namespace CodeWalkerLinuxParser.Commands;

[Description("Find collisions with a broken or slow BVH, without changing any files")]
internal class CheckBoundsCommand : AsyncCommand<CheckBoundsCommand.Settings>
{
    public sealed class Settings : BaseSettings
    {
        [CommandOption("--threshold")]
        [Description("Report BVHs that cost more than this many times as much to search as after resaving")]
        [DefaultValue(1.3)]
        public double Threshold { get; set; } = 1.3;
    }

    public override async Task<int> ExecuteAsync(CommandContext context, Settings settings, CancellationToken commandCancellationToken)
    {
        var results = new ConcurrentBag<(string Path, BoundsCheckResult Result)>();
        await AnsiConsole.Progress()
            .StartAsync(async ctx =>
            {
                var files = await Utils.GetGameFilesAsync<GameFile>(settings.Path, null, ctx, settings.SearchPattern, null, commandCancellationToken, "ybn", "ydr", "ydd", "yft");
                await Parallel.ForEachAsync(files, commandCancellationToken, async (source, _) =>
                {
                    if (await source is { } file)
                    {
                        results.Add((file.RpfFileEntry?.Path ?? file.Name ?? string.Empty, BoundsCheck.Check(file)));
                    }
                });
            });

        var broken = results.Where(r => r.Result.Broken > 0).OrderByDescending(r => r.Result.LargestGap).ThenBy(r => r.Path).ToList();
        var slow = results.Where(r => r.Result.Cost > settings.Threshold).OrderByDescending(r => r.Result.Cost).ThenBy(r => r.Path).ToList();
        var tooLarge = results.Where(r => r.Result.TooManyPolygons > 0).OrderBy(r => r.Path).ToList();

        Print("Broken: parts of these collisions can't be hit", broken, r => float.IsInfinity(r.LargestGap)
            ? $"{r.Broken} of {r.Bounds} bounds, polygons missing from the BVH"
            : string.Create(CultureInfo.InvariantCulture, $"{r.Broken} of {r.Bounds} bounds, up to {r.LargestGap:F2} m"));
        Print("Slow: estimated search cost compared to after resaving", slow, r => string.Create(CultureInfo.InvariantCulture, $"{r.Cost:F1}x"));
        Print($"Too large: more than {short.MaxValue} polygons in one bound. Split these, resaving them breaks their BVH", tooLarge, r => $"{r.TooManyPolygons} of {r.Bounds} bounds");

        Console.WriteLine($"Checked {results.Sum(r => r.Result.Bounds)} BVHs in {results.Count} files: {broken.Count} files broken, {slow.Count} slow, {tooLarge.Count} too large.");
        if (broken.Count + slow.Count > 0)
        {
            Console.WriteLine("Resaving rebuilds the BVHs. fix-invalid does that for every ybn and ydr in a folder, but not for ydd and yft.");
        }
        return broken.Count > 0 ? 1 : 0;
    }

    // Console, not AnsiConsole: that wraps long paths.
    private static void Print(string title, List<(string Path, BoundsCheckResult Result)> files, Func<BoundsCheckResult, string> describe)
    {
        if (files.Count == 0) return;
        Console.WriteLine(title);
        foreach (var (path, result) in files)
        {
            Console.WriteLine($"  {path}: {describe(result)}");
        }
        Console.WriteLine();
    }
}
