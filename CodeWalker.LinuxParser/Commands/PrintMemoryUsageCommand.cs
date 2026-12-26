using CodeWalker.GameFiles;
using Spectre.Console;
using Spectre.Console.Cli;
using Spectre.Console.Rendering;
using System.Collections.Concurrent;

namespace CodeWalkerLinuxParser.Commands;

internal class PrintMemoryUsageCommand : AsyncCommand<PrintMemoryUsageCommand.Settings>
{
    public sealed class Settings : BaseSettings;

    public override async Task<int> ExecuteAsync(CommandContext context, Settings settings, CancellationToken commandCancellationToken)
    {
        var path = settings.Path ?? Directory.GetCurrentDirectory();

        var results = new List<GameFileResult>();

        await AnsiConsole.Progress()
            .AutoRefresh(false)
            .StartAsync(async ctx =>
            {
                results = await Utils.GetGameFileResults(path, ctx, settings.SearchPattern);
            });

        var renderables = results.OrderBy(p => p.MemoryUsage).SelectMany(p => p.Renderable).ToList();

        var partioner = Partitioner.Create(renderables);
        var partitions = partioner.GetPartitions(Math.Max(results.Count / 100, 1));
        var currentRenderables = new List<IRenderable>(10);
        for (int i = 0; i < renderables.Count; i++)
        {
            currentRenderables.Add(renderables[i]);
            if (currentRenderables.Count >= 10)
            {
                AnsiConsole.Write(new Rows(currentRenderables));
                currentRenderables.Clear();
            }
        }

        if (currentRenderables.Count > 0)
        {
            AnsiConsole.Write(new Rows(currentRenderables));
            currentRenderables.Clear();
        }



        var totalMemory = results.Sum(p => p.MemoryUsage);
        var totalPhysical = results.Sum(p => p.PhysicalMemoryUsage);
        var totalVirtual = results.Sum(p => p.VirtualMemoryUsage);
        var possibleImprovement = results.Sum(p => p.PossibleImprovement);
        AnsiConsole.WriteLine(
            $"Totaal geheugen gebruik: {totalMemory / 1024f / 1024f:0.00}MB; Virtual: {totalVirtual / 1024f / 1024f:0.00}MB; Physical: {totalPhysical / 1024f / 1024f:0.00}MB;\n\n" +
            $"mogelijke verbetering: {possibleImprovement / 1024f / 1024f:0.00}MB");

        return 0;
    }
}
