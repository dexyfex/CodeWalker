using CodeWalker.GameFiles;
using CodeWalker.Utils;
using Spectre.Console;
using Spectre.Console.Cli;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using static System.Net.Mime.MediaTypeNames;

namespace CodeWalkerLinuxParser.Commands;

internal class PackFilesCommand : AsyncCommand<PackFilesCommand.Settings>
{
    private int count = 0;
    public sealed class Settings : BaseSettings
    {

    }

    public async Task<bool> OverrideTextures(TextureDictionary textureDict, string folder, CancellationToken cancellationToken = default)
    {
        if (!Directory.Exists(folder))
        {
            return false;
        }
        var newTextureDict = new List<Texture>();
        var anyChanges = false;
        foreach (var texture in textureDict.Textures.DataItems.ToList())
        {
            var pixels = texture.Width * texture.Height;
            var path = Path.ChangeExtension(Path.Combine(folder, texture.Name), "dds");
            if (File.Exists(path))
            {
                var ddsFile = await File.ReadAllBytesAsync(path, cancellationToken).ConfigureAwait(false);
                var newTexture = DDSIO.GetTexture(ddsFile);

                texture.Width = newTexture.Width;
                texture.Height = newTexture.Height;
                texture.Depth = newTexture.Depth;
                texture.Levels = newTexture.Levels;
                texture.Format = newTexture.Format;
                texture.Stride = newTexture.Stride;
                texture.Data = new TextureData();
                texture.Data.FullData = newTexture.Data.FullData;

                anyChanges = true;
                Interlocked.Increment(ref count);
            }
        }

        return anyChanges;
    }

    private string GetTargetFolder(string path)
    {
        var containingFolder = Path.GetDirectoryName(path);
        var folder = Path.Combine(containingFolder, Path.GetFileNameWithoutExtension(path));

        return folder;
    }

    public override async Task<int> ExecuteAsync([NotNull] CommandContext context, [NotNull] Settings settings, CancellationToken commandCancellationToken)
    {
        var path = settings.Path ?? Directory.GetCurrentDirectory();

        var invalidFiles = new List<string>();

        count = 0;

        await AnsiConsole.Progress()
            .AutoRefresh(false)
            .StartAsync(async ctx =>
            {
                var ytdFilesEnumerable = await Utils.GetYtdFiles(path, ctx, settings.SearchPattern, (path) => Directory.Exists(GetTargetFolder(path.FullName)));

                await Parallel.ForEachAsync(ytdFilesEnumerable, async (task, cancellationToken) =>
                {
                    var ytdFile = await task.ConfigureAwait(false);
                    if (ytdFile is null)
                    {
                        return; // escrowed, or failed to load
                    }

                    var containingFolder = Path.GetDirectoryName(ytdFile.RpfFileEntry.Path);
                    var folder = Path.Combine(containingFolder, Path.GetFileNameWithoutExtension(ytdFile.Name!));

                    if (!Directory.Exists(folder))
                    {
                        return;
                    }

                    var anyChanges = await OverrideTextures(ytdFile.TextureDict, folder, cancellationToken);

                    if (anyChanges)
                    {
                        File.WriteAllBytes(ytdFile.RpfFileEntry.Path, ytdFile.Save());
                    }

                });

                var models = await Utils.GetAllModels(path, ctx, settings.SearchPattern, (fileInfo) => Directory.Exists(GetTargetFolder(fileInfo.FullName)));

                await Parallel.ForEachAsync(models, async (task, cancellationToken) =>
                {
                    var gameFile = await task.ConfigureAwait(false);
                    if (gameFile is null)
                    {
                        return; // escrowed, or failed to load
                    }

                    var containingFolder = Path.GetDirectoryName(gameFile.RpfFileEntry.Path);
                    var folder = Path.Combine(containingFolder, Path.GetFileNameWithoutExtension(gameFile.Name!));
                    if (!Directory.Exists(folder))
                    {
                        return;
                    }

                    if (gameFile is YddFile yddFile)
                    {
                        var anyChanges = false;
                        foreach(var drawable in yddFile.Drawables) {
                            if (drawable.ShaderGroup?.TextureDictionary is null)
                            {
                                continue;
                            }

                            if (await OverrideTextures(drawable.ShaderGroup.TextureDictionary, Path.Combine(folder, Path.GetFileNameWithoutExtension(drawable.Name)), cancellationToken))
                            {
                                anyChanges = true;
                            }
                        }

                        if (anyChanges)
                        {
                            await File.WriteAllBytesAsync(yddFile.RpfFileEntry.Path, yddFile.Save(), cancellationToken);
                        }
                    }
                    else if (gameFile is YftFile yftFile)
                    {
                        var drawable = yftFile.Fragment.Drawable;
                        if (drawable.ShaderGroup?.TextureDictionary != null)
                        {
                            if (await OverrideTextures(drawable.ShaderGroup.TextureDictionary, folder, cancellationToken))
                            {
                                await File.WriteAllBytesAsync(yftFile.RpfFileEntry.Path, yftFile.Save(), cancellationToken);
                            }
                        }
                    }


                });
            });

        foreach (var invalidFile in invalidFiles)
        {
            AnsiConsole.WriteLine(invalidFile);
        }

        AnsiConsole.WriteLine($"{count} bestanden uitgepakt. Veel plezier met de grind");

        return 0;
    }
}
