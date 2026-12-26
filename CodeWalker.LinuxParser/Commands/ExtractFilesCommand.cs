using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Linq;
using System.Runtime;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using CodeWalker.GameFiles;
using CodeWalker.Utils;
using Spectre.Console;
using Spectre.Console.Cli;
using static CodeWalkerLinuxParser.MemoryUsage;

namespace CodeWalkerLinuxParser.Commands;

internal class ExtractFilesCommand : AsyncCommand<ExtractFilesCommand.Settings>
{
    private int count = 0;
    private int scannedFiles = 0;
    private ConcurrentDictionary<TextureError, int> errorCounts = new();
    private ConcurrentDictionary<string, int> resolutionCounts = new();
    public sealed class Settings : BaseSettings
    {
        [CommandOption("--extract-all")]
        [DefaultValue(false)]
        [Description("If option is given all textures will be extracted")]
        public bool ExtractAll { get; set; }

        [CommandOption("--max-resolution")]
        [DefaultValue(ushort.MaxValue)]
        [Description("Maximum resolution to allow for textures")]
        public ushort MaxResolution { get; set; }

        [CommandOption("--output-path")]
        [Description("Where to output textures to, will default to current directory")]
        public string? OutputPath { get; set; }

        [CommandOption("--no-error-file")]
        [Description("Genereer geen error bestanden")]
        [DefaultValue(true)]
        public bool NoErrorFiles { get; set; }

        [CommandOption("--dry-run")]
        [Description("Extract files niet maar run statistics")]
        [DefaultValue(false)]
        public bool DryRun { get; set; }
    }

    private static readonly ConcurrentBag<string> InvalidFiles = [];

    private async ValueTask<string?> CheckTexture(Texture texture, Settings settings, string dirInfo, RpfFileEntry? fileEntry = null, CancellationToken cancellationToken = default)
    {
        var error = texture.Validate(settings.MaxResolution);
        if (settings.DryRun)
        {
            Interlocked.Increment(ref scannedFiles);
            if (error != TextureError.None || settings.ExtractAll)
            {
                Interlocked.Increment(ref count);
                if (error != TextureError.None)
                {
                    errorCounts.AddOrUpdate(error, 1, (_, n) => n + 1);
                }
                var resolutionKey = $"{texture.Width,4} x {texture.Height,4}";
                resolutionCounts.AddOrUpdate(resolutionKey, 1, (_, n) => n + 1);
            }

            return null;
        }
        Interlocked.Increment(ref scannedFiles);
        if (settings.ExtractAll || error != TextureError.None)
        {
            try
            {
                var ddsFile = DDSIO.GetDDSFile(texture);
                Interlocked.Increment(ref count);
                Directory.CreateDirectory(dirInfo);
                await File.WriteAllBytesAsync(Path.ChangeExtension(Path.Combine(dirInfo, texture.Name), "dds"), ddsFile, cancellationToken).ConfigureAwait(false);
                return $"{texture.Name}: {error.ToDescriptionString() ?? error.ToString()}";
            }
            catch (Exception ex)
            {
                if (ex.Message == "Invalid slice pitch.")
                {
                    InvalidFiles.Add($"{Path.GetRelativePath(Directory.GetCurrentDirectory(), fileEntry?.Path ?? dirInfo)} ({texture.Name}) is ongeldig (invalid slice pitch)");
                }
                else
                {
                    throw;
                }
            }
        }

        return null;
    }

    public async Task CheckTextureDict(TextureDictionary textureDict, Settings settings, string dirInfo, RpfFileEntry? fileEntry = null, CancellationToken cancellationToken = default)
    {
        textureDict = textureDict ?? throw new ArgumentNullException(nameof(textureDict));
        List<string>? errors = null;

        var tasks = textureDict.Textures.DataItems.Select(p => CheckTexture(p, settings, dirInfo, fileEntry, cancellationToken));

        foreach(var texture in textureDict.Textures.DataItems)
        {
            var error = await CheckTexture(texture, settings, dirInfo, fileEntry, cancellationToken).ConfigureAwait(false);
            if (error is not null)
            {
                errors ??= [];
                errors.Add(error);
            }
        }

        //foreach (var texture in textureDict.Textures.DataItems)
        //{
        //    var result = await CheckTexture(texture, settings, dirInfo, fileEntry, cancellationToken).ConfigureAwait(false);
        //    if (result is not null)
        //    {
        //        errors.Add(result);
        //    }
        //}

        if (errors is not null && errors.Count > 0 && !settings.NoErrorFiles && !settings.DryRun)
        {
            await File.WriteAllLinesAsync(Path.Combine(dirInfo, "errors.txt"), errors, cancellationToken).ConfigureAwait(false);
        }
    }

    public override async Task<int> ExecuteAsync([NotNull] CommandContext context, [NotNull] Settings settings, CancellationToken commandCancellationToken)
    {
        var path = settings.Path ?? Directory.GetCurrentDirectory();

        var invalidFiles = new List<string>();

        scannedFiles = 0;
        count = 0;
        errorCounts.Clear();

        await AnsiConsole.Progress()
            .AutoRefresh(false)
            .StartAsync(async ctx =>
            {
                var ytdFilesEnumerable = await Utils.GetYtdFiles(path, ctx, settings.SearchPattern);

                await Parallel.ForEachAsync(ytdFilesEnumerable, async (task, cancellationToken) =>
                {
                    try
                    {
                        var ytdFile = await task.ConfigureAwait(false);

                        if (ytdFile is null)
                        {
                            return;
                        }

                        var relativePath = Path.GetRelativePath(path, ytdFile.RpfFileEntry.Path);
                        var targetPath = Path.GetFullPath(relativePath, settings.OutputPath ?? path);
                        var dirInfo = Path.Combine(Path.GetDirectoryName(targetPath), Path.GetFileNameWithoutExtension(ytdFile.Name!));

                        await CheckTextureDict(ytdFile.TextureDict, settings, dirInfo, ytdFile.RpfFileEntry, cancellationToken);
                    }
                    catch (Exception ex) {
                        AnsiConsole.WriteException(ex);
                    }

                });

                var models = await Utils.GetAllModels(path, ctx, settings.SearchPattern);

                await Parallel.ForEachAsync(models, async (task, cancellationToken) =>
                {
                    var gameFile = await task.ConfigureAwait(false);

                    if (gameFile is null)
                    {
                        return;
                    }

                    var relativePath = Path.GetRelativePath(path, gameFile.RpfFileEntry.Path);
                    var targetPath = Path.GetFullPath(relativePath, settings.OutputPath ?? path);
                    var dirInfo = Path.Combine(Path.GetDirectoryName(targetPath), Path.GetFileNameWithoutExtension(gameFile.Name!));

                    if (gameFile is YddFile yddFile)
                    {
                        foreach (var drawable in yddFile.Drawables)
                        {
                            if (drawable.ShaderGroup?.TextureDictionary is not null)
                            {
                                await CheckTextureDict(drawable.ShaderGroup.TextureDictionary, settings, Path.Combine(dirInfo, Path.GetFileNameWithoutExtension(drawable.Name)), gameFile.RpfFileEntry, cancellationToken).ConfigureAwait(false);
                            }
                        }
                    }
                    else if (gameFile is YftFile yftFile)
                    {
                        var textureDictionary = yftFile.Fragment.Drawable.ShaderGroup?.TextureDictionary;
                        if (textureDictionary != null)
                        {
                            await CheckTextureDict(textureDictionary, settings, dirInfo, gameFile.RpfFileEntry, cancellationToken).ConfigureAwait(false);
                        }
                    }
                });

            });

        foreach (var invalidFile in InvalidFiles)
        {
            AnsiConsole.WriteLine(invalidFile);
        }

        InvalidFiles.Clear();

        foreach(var (error, errorCount) in errorCounts)
        {
            AnsiConsole.WriteLine($"{errorCount} x {error.ToDescriptionString() ?? error.ToString()}");
        }

        foreach (var (resolution, resolutionCount) in resolutionCounts.OrderBy(p => p.Value))
        {
            AnsiConsole.WriteLine($"{resolutionCount} x {resolution}");
        }

        AnsiConsole.WriteLine(System.Text.Json.JsonSerializer.Serialize(errorCounts));

        AnsiConsole.WriteLine();

        AnsiConsole.WriteLine($"{scannedFiles} bestanden gecontroleerd en {count} bestanden uitgepakt. Veel plezier met de grind");

        return 0;
    }
}