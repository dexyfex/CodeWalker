using CodeWalker.GameFiles;
using Spectre.Console;
using Spectre.Console.Cli;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace CodeWalkerLinuxParser.Commands;

internal class PolyCountCommand : AsyncCommand<PolyCountCommand.Settings>
{
    public sealed class Settings : BaseSettings
    {

    }

    public override async Task<int> ExecuteAsync(CommandContext context, Settings settings, CancellationToken commandCancellationToken)
    {
        var results = new ConcurrentBag<GameFileResult>();
        //List<GameFile> gameFilesList = null;
        await AnsiConsole.Progress()
            .StartAsync(async (ctx) =>
            {
                var gameFiles = await Utils.GetAllModels(settings.Path, ctx, settings.SearchPattern);

                await Parallel.ForEachAsync(gameFiles, async (source, cancellationToken) =>
                {
                    var value = await source;

                    if (value is null)
                    {
                        return;
                    }

                    results.Add(new GameFileResult(value));
                });
            });

        var resultsOrdered = results.OrderBy(p => p.VertexCounts?.Total.PolyCount ?? 0 + p.VertexCounts?.Total.VertexCount ?? 0).ToList();
        var maxLength = resultsOrdered.Max((p) => p.Name.Length);

        foreach (var result in resultsOrdered)
        {
            AnsiConsole.WriteLine($"{result.Name.PadRight(maxLength)}: {result.VertexCounts}");
        }

        var vertexCounts = new VertexCounts(resultsOrdered.Where(p => p.VertexCounts != null).Select(p => p.VertexCounts ?? new VertexCounts()));

        AnsiConsole.WriteLine();
        AnsiConsole.WriteLine($"{"Totale vertices".PadRight(maxLength)}: {vertexCounts}");

        return 0;
    }
}