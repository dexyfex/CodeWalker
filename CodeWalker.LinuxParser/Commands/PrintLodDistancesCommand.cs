using CodeWalker.GameFiles;
using Spectre.Console;
using Spectre.Console.Cli;
using Spectre.Console.Rendering;
using System.Collections.Concurrent;

namespace CodeWalkerLinuxParser.Commands;

internal class PrintLodDistancesCommand : AsyncCommand<PrintLodDistancesCommand.Settings>
{
    public sealed class Settings : BaseSettings;

    public IRenderable GetRenderable(BaseArchetype archetype, int? maxLength = null, Table? table = null)
    {
        if (table is null)
        {
            table = new Table();

            table.AddColumns(["Name", "LodDist"]);
            table.HideHeaders();
        }

        if (maxLength != null)
        {
            table.Columns[0].Width = maxLength.Value;
        }

        var name = Hashes.GetString(archetype.Name);
        table.AddRow([new Text($"{name}"), new Text($"{archetype.LodDist:0}")]);

        return table;
    }

    public override async Task<int> ExecuteAsync(CommandContext context, Settings settings, CancellationToken commandCancellationToken)
    {
        var path = settings.Path ?? Directory.GetCurrentDirectory();

        await Hashes.populateHashLookupAsync(settings.ResourcesPath);

        var results = new ConcurrentBag<YtypFile>();

        await AnsiConsole.Progress()
            .AutoRefresh(false)
            .StartAsync(async ctx =>
            {
                var gameFiles = await Utils.GetYtypFilesAsync(path, ctx, settings.SearchPattern);

                await Parallel.ForEachAsync(gameFiles, CancellationToken.None, async (source, cancellationToken) =>
                {
                    var value = await source;

                    if (value is null)
                    {
                        return;
                    }

                    results.Add(value);
                });
            });

        List<IRenderable> renderables = [];

        //foreach (var result in results.OrderBy(p => p.MemoryUsage))
        //{
        //    foreach (var renderable in result.Renderable)
        //    {
        //        table.AddRow(renderable);
        //    }
        //}

        foreach(var result in results)
        {
            AnsiConsole.WriteLine(result.ToString());
            var renderable = new Table();

            renderable.AddColumns(new string[] { "Name", "LodDist" });
            renderable.HideHeaders();

            foreach(var archetype in result.AllArchetypes)
            {
                GetRenderable(archetype, table: renderable);
            }

            renderables.Add(renderable);

            AnsiConsole.Write(renderable);
        }

        return 0;
    }
}
