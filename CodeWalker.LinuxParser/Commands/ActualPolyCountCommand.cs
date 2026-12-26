using CodeWalker.GameFiles;
using Spectre.Console;
using Spectre.Console.Cli;
using Spectre.Console.Rendering;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace CodeWalkerLinuxParser.Commands;

internal class ActualPolyCountCommand : AsyncCommand<ActualPolyCountCommand.Settings>
{
    public sealed class Settings : BaseSettings
    {

    }

    private ConcurrentDictionary<string, string> hashLookup = new ConcurrentDictionary<string, string>();

    private void populateHashLookup(string path)
    {
        var dir = new DirectoryInfo(path);
        var files = dir.GetFiles("*.ydr", SearchOption.AllDirectories);

        var hashFile = new FileStream("./nametable.json", FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.ReadWrite);

        foreach (var file in files)
        {
            var fileName = Path.GetFileNameWithoutExtension(file.FullName);
            hashLookup.TryAdd(JenkHash.GenHash(fileName.ToLowerInvariant()).ToString(), fileName);
        }
    }

    public override async Task<int> ExecuteAsync(CommandContext context, Settings settings, CancellationToken commandCancellationToken)
    {
        var results = new ConcurrentBag<GameFileResult>();
        var models = new ConcurrentDictionary<uint, VertexCounts>();
        var entityCounts = new ConcurrentDictionary<uint, uint>();

        await Hashes.populateHashLookupAsync(settings.ResourcesPath);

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
                    foreach(var (hash, drawable) in value.GetDrawables())
                    {
                        models.TryAdd(hash, drawable.GetVertexCounts());
                    }
                });

                var path = settings.Path ?? Directory.GetCurrentDirectory();

                var ytypFiles = new ConcurrentBag<YtypFile>();

                var ytypFilesSource = await Utils.GetYtypFilesAsync(path, ctx, settings.SearchPattern);

                await Parallel.ForEachAsync(ytypFilesSource, CancellationToken.None, async (source, cancellationToken) =>
                {
                    var value = await source;

                    if (value is null)
                    {
                        return;
                    }

                    foreach(var arch in value.AllArchetypes)
                    {
                        if (arch is MloArchetype mlo)
                        {
                            foreach(var room in mlo.rooms)
                            {
                                foreach(var entityIndex in room.AttachedObjects)
                                {
                                    var entity = mlo.entities[entityIndex];
                                    var archetypeHash = entity._Data.archetypeName;

                                    entityCounts.AddOrUpdate(archetypeHash.Hash, 1, (_, n) => n + 1);
                                }
                            }
                        }
                    }

                    ytypFiles.Add(value);
                });

                var ymapFilesSource = await Utils.GetYmapFilesAsync(path, ctx, settings.SearchPattern);

                await Parallel.ForEachAsync(ymapFilesSource, CancellationToken.None, async (source, CancellationToken) =>
                {
                    var value = await source;
                    if (value is null || value.AllEntities is null)
                        return;

                    foreach (var entity in value.AllEntities) {
                        var archetypeHash = entity._CEntityDef.archetypeName;
                        entityCounts.AddOrUpdate(archetypeHash.Hash, 1, (_, n) => n + 1);
                    }
                });

                //gameFilesList.Sort((a, b) =>
                //{
                //    return a.GetVertexCount().CompareTo(b.GetVertexCount());
                //});

                //var maxLength = gameFilesList.Max((p) => p.Name.Length);

                //foreach (var gameFile in gameFilesList)
                //{
                //    AnsiConsole.WriteLine($"{gameFile.Name.PadRight(maxLength)}: {gameFile.GetVertexCounts()}");
                //}
            });

        foreach (var model in models)
        {
            AnsiConsole.WriteLine($"{model.Key}: {model.Value}");
        }

        foreach (var entityCount in entityCounts)
        {
            if (models.TryGetValue(entityCount.Key, out var model))
            {
                AnsiConsole.WriteLine($"{Hashes.GetString(entityCount.Key)}: {model * entityCount.Value} ({entityCount.Value})");
            } else
            {
                AnsiConsole.WriteLine($"{Hashes.GetString(entityCount.Key)}: Unknown ({entityCount.Value})");
            }
        }

        //var resultsOrdered = results.OrderBy(p => p.VertexCounts?.Total?.VertexCount ?? 0).ToList();
        //var maxLength = resultsOrdered.Max((p) => p.Name.Length);

        //foreach (var result in resultsOrdered)
        //{
        //    AnsiConsole.WriteLine($"{result.Name.PadRight(maxLength)}: {result.VertexCounts}");
        //}

        //var vertexCounts = new VertexCounts(resultsOrdered.Where(p => p.VertexCounts != null).Select(p => p.VertexCounts ?? new VertexCounts()));

        //AnsiConsole.WriteLine();
        //AnsiConsole.WriteLine($"{"Totale vertices".PadRight(maxLength)}: {vertexCounts}");

        //var maxLength = gameFilesList.Max((p) => p.Name.Length);

        //foreach (var gameFile in gameFilesList)
        //{
        //    AnsiConsole.WriteLine($"{gameFile.Name.PadRight(maxLength)}: {gameFile.GetVertexCounts()}");
        //}

        return 0;
    }
}