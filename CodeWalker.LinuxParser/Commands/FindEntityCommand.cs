using CodeWalker.GameFiles;
using Spectre.Console.Cli;
using Spectre.Console.Rendering;
using Spectre.Console;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.ComponentModel;

namespace CodeWalkerLinuxParser.Commands;

internal class FindEntityCommand : AsyncCommand<FindEntityCommand.Settings>
{
    public sealed class Settings : BaseSettings
    {
        [CommandArgument(0, "<entity-name>")]
        [Description("Search pattern to use for file name (ie. feet would extract all files with feet in the name)")]
        public string EntityName { get; set; }
    }

    public IRenderable GetRenderable(Archetype archetype, int? maxLength = null, Table table = null)
    {
        if (table == null)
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

    // Entity data can contain NaN and infinity, which are not valid JSON numbers.
    private static readonly System.Text.Json.JsonSerializerOptions jsonOptions = new()
    {
        NumberHandling = System.Text.Json.Serialization.JsonNumberHandling.AllowNamedFloatingPointLiterals,
    };

    public override async Task<int> ExecuteAsync(CommandContext context, Settings settings, CancellationToken commandCancellationToken)
    {
        var path = settings.Path ?? Directory.GetCurrentDirectory();

        await Hashes.populateHashLookupAsync(settings.ResourcesPath);

        var ytypFiles = new ConcurrentBag<YtypFile>();
        var ymapFiles = new ConcurrentBag<YmapFile>();

        var findEntities = new HashSet<MetaHash>();

        if (uint.TryParse(settings.EntityName, out var entityHash))
        {
            findEntities.Add(entityHash);
        }
        if (int.TryParse(settings.EntityName, out var entityHashInt))
        {
            findEntities.Add((uint)entityHashInt);
        }

        findEntities.Add(JenkHash.GenHash(settings.EntityName));
        findEntities.Add(JenkHash.GenHashLower(settings.EntityName));

        await AnsiConsole.Progress()
            .AutoRefresh(false)
            .StartAsync(async ctx =>
            {
                var ytypFilesEnumerable = await Utils.GetYtypFilesAsync(path, ctx, settings.SearchPattern);
                var ymapFilesEnumerable = await Utils.GetYmapFilesAsync(path, ctx, settings.SearchPattern);

                await Parallel.ForEachAsync(ytypFilesEnumerable, CancellationToken.None, async (source, cancellationToken) =>
                {
                    var value = await source;

                    if (value is null)
                    {
                        return;
                    }

                    ytypFiles.Add(value);
                });

                await Parallel.ForEachAsync(ymapFilesEnumerable, CancellationToken.None, async (source, cancellationToken) =>
                {
                    var value = await source;

                    if (value is null)
                    {
                        return;
                    }

                    ymapFiles.Add(value);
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

        var searchedEntities = 0;
        List<YmapEntityDef> ymapEntities = [];
        List<MCEntityDef> ytypEntities = [];
        List<CEntityDef> entities = [];

        foreach (var result in ymapFiles)
        {
            if (result.AllEntities is null)
                continue;
            foreach(var entity in result.AllEntities)
            {
                searchedEntities++;
                if (findEntities.Contains(entity.CEntityDef.archetypeName))
                {
                    entities.Add(entity.CEntityDef);
                    ymapEntities.Add(entity);
                }
            }
        }

        foreach(var result in ytypFiles)
        {
            if (result.AllArchetypes is null)
                continue;

            foreach(var mloInstance in result.AllArchetypes.Where(p => p is MloArchetype).Select(p => (MloArchetype)p).Where(p => p.entities is not null))
            {
                foreach(var entity in mloInstance.entities)
                {
                    searchedEntities++;
                    if (findEntities.Contains(entity.Data.archetypeName))
                    {
                        entities.Add(entity.Data);
                        ytypEntities.Add(entity);
                    }
                }
            }
        }

        //foreach (var result in ytypFiles)
        //{
        //    AnsiConsole.WriteLine(result.ToString());
        //    var renderable = new Table();

        //    renderable.AddColumns(new string[] { "Name", "LodDist" });
        //    renderable.HideHeaders();

        //    foreach (var archetype in result.AllArchetypes)
        //    {
        //        GetRenderable(archetype, table: renderable);
        //    }

        //    renderables.Add(renderable);

        //    AnsiConsole.Write(renderable);
        //}

        AnsiConsole.WriteLine($"Searched {searchedEntities} and found {entities.Count} occurences");

        AnsiConsole.WriteLine(System.Text.Json.JsonSerializer.Serialize(findEntities.Select(p => new { p.Hash, p.Hex }).ToList()));

        AnsiConsole.WriteLine(System.Text.Json.JsonSerializer.Serialize(entities, jsonOptions));
        AnsiConsole.WriteLine(System.Text.Json.JsonSerializer.Serialize(ymapEntities.Select(p => p.Ymap.RpfFileEntry.Path)));
        AnsiConsole.WriteLine(System.Text.Json.JsonSerializer.Serialize(ytypEntities.Select(p => p.OwnerMlo.Ytyp.RpfFileEntry.Path)));

        return 0;
    }

}

