using CodeWalker.GameFiles;
using CodeWalker.World;
using Microsoft.IO;
using Spectre.Console;
using System;
using System.Buffers;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text;
using System.Threading.Tasks;

namespace CodeWalkerLinuxParser;

internal static class Utils
{
    private static readonly RecyclableMemoryStreamManager recyclableMemoryStreamManager = new RecyclableMemoryStreamManager();
    public static byte[] Decompress(byte[] data)
    {
        using (MemoryStream ms = new MemoryStream(data))
        {
            DeflateStream ds = new DeflateStream(ms, CompressionMode.Decompress);
            using MemoryStream outstr = new RecyclableMemoryStream(recyclableMemoryStreamManager);
            ds.CopyTo(outstr);
            return outstr.ToArray();
        }
    }

    public static DeflateStream Decompress(Stream stream)
    {
        DeflateStream ds = new DeflateStream(stream, CompressionMode.Decompress);

        return ds;
    }

    public static RpfResourceFileEntry CreateResourceFileEntry(ref byte[] data, uint ver)
    {
        var resentry = new RpfResourceFileEntry();

        //hopefully this data has an RSC7 header...
        uint rsc7 = BitConverter.ToUInt32(data, 0);
        if (rsc7 == 0x37435352) //RSC7 header present!
        {
            int version = BitConverter.ToInt32(data, 4);//use this instead of what was given...
            resentry.SystemFlags = BitConverter.ToUInt32(data, 8);
            resentry.GraphicsFlags = BitConverter.ToUInt32(data, 12);
            if (data.Length > 16)
            {
                int newlen = data.Length - 16; //trim the header from the data passed to the next step.
                byte[] newdata = new byte[newlen];
                Buffer.BlockCopy(data, 16, newdata, 0, newlen);
                data = newdata;
            }
        }
        else
        {
            //direct load from file without the rpf header..
            //assume it's in resource meta format
            resentry.SystemFlags = RpfResourceFileEntry.GetFlagsFromSize(data.Length, 0);
            resentry.GraphicsFlags = RpfResourceFileEntry.GetFlagsFromSize(0, ver);
        }

        resentry.Name = "";

        return resentry;
    }

    public static (RpfFileEntry, Stream) CreateFileEntry(string name, string path, Stream data)
    {
        //this should only really be used when loading a file from the filesystem.
        RpfFileEntry e;
        using var reader = new BinaryReader(data, Encoding.UTF8, true);

        uint rsc7 = (reader.BaseStream.Length > 4) ? reader.ReadUInt32() : 0;
        if (rsc7 == 0x37435352) //RSC7 header present! create RpfResourceFileEntry and decompress data...
        {
            reader.ReadInt32(); //version
            e = new RpfResourceFileEntry
            {
                SystemFlags = reader.ReadUInt32(),
                GraphicsFlags = reader.ReadUInt32(),
            };
            data = Decompress(data);
        }
        else
        {
            var be = new RpfBinaryFileEntry
            {
                FileSize = (uint)(data?.Length ?? 0),
                FileUncompressedSize = (uint)(data?.Length ?? 0),
            };
            e = be;
        }
        e.Name = name;
        e.NameHash = JenkHash.GenHashLower(e.Name);
        e.ShortNameHash = JenkHash.GenHashLower(Path.GetFileNameWithoutExtension(e.Name));
        e.Path = path;
        return (e, data);
    }

    public static RpfFileEntry CreateFileEntry(string name, string path, ref byte[] data)
    {
        //this should only really be used when loading a file from the filesystem.
        RpfFileEntry e;
        uint rsc7 = (data?.Length > 4) ? BitConverter.ToUInt32(data, 0) : 0;
        if (rsc7 == 0x37435352) //RSC7 header present! create RpfResourceFileEntry and decompress data...
        {
            e = RpfFile.CreateResourceFileEntry(ref data, 0);//"version" should be loadable from the header in the data..
            data = Decompress(data);
        }
        else
        {
            var be = new RpfBinaryFileEntry
            {
                FileSize = (uint)(data?.Length ?? 0),
                FileUncompressedSize = (uint)(data?.Length ?? 0),
            };
            e = be;
        }
        e.Name = name;
        e.NameHash = JenkHash.GenHashLower(e.Name);
        e.ShortNameHash = JenkHash.GenHashLower(Path.GetFileNameWithoutExtension(e.Name));
        e.Path = path;
        return e;
    }

    private static ConcurrentDictionary<string, bool> loadedPaths = new ConcurrentDictionary<string, bool>();

    public static async Task<GameFile?> GetGameFileAsync(FileInfo fileInfo, CancellationToken cancellationToken = default)
    {
        if (loadedPaths.ContainsKey(fileInfo.FullName))
        {
            throw new Exception("File already loaded before");
        }
        loadedPaths.TryAdd(fileInfo.FullName, true);
        try
        {
            var path = fileInfo.FullName;
            var nl = fileInfo.Name;
            var fe = fileInfo.Extension;

            using var fileStream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, bufferSize: 4096, FileOptions.Asynchronous);
            var buffer = ArrayPool<byte>.Shared.Rent(4);
            fileStream.Read(buffer.AsSpan(0, 4));

            var header = Encoding.GetEncoding("utf-8").GetString(buffer.AsSpan(0, 4));

            ArrayPool<byte>.Shared.Return(buffer);

            if (header.Equals("fxap", StringComparison.InvariantCultureIgnoreCase))
            {
                Console.WriteLine($"Skipping {fileInfo.FullName} file is escrowed");
                return null;
            }

            fileStream.Position = 0;

            var (e, stream) = CreateFileEntry(nl, path, fileStream);

            using var memoryBuffer = recyclableMemoryStreamManager.GetStream("asdf", (int)fileStream.Length);

            await stream.CopyToAsync(memoryBuffer);

            var data = memoryBuffer.ToArray();

            switch (fe)
            {
                case ".ydr":
                    return RpfFile.GetFile<YdrFile>(e, data);
                case ".ydd":
                    return RpfFile.GetFile<YddFile>(e, data);
                case ".yft":
                    return RpfFile.GetFile<YftFile>(e, data);
                case ".ybn":
                    return RpfFile.GetFile<YbnFile>(e, data);
                case ".ypt":
                    return RpfFile.GetFile<YptFile>(e, data);
                case ".ytd":
                    return RpfFile.GetFile<YtdFile>(e, data);
                case ".ytyp":
                    return RpfFile.GetFile<YtypFile>(e, data);
                case ".ymap":
                    return RpfFile.GetFile<YmapFile>(e, data);
                default:
                    throw new NotImplementedException();
            }
        }
        catch(Exception ex)
        {
            Console.WriteLine($"Failed loading file {fileInfo.FullName}; {ex}");
            throw;
        }
    }

    public static List<FileInfo> GetFilesByExtensions(this DirectoryInfo dir, Func<FileInfo, bool>? filter = null, params string[] extensions)
    {
        if (extensions == null)
            throw new ArgumentNullException(nameof(extensions));
        IEnumerable<FileInfo> files = [];
        foreach (string ext in extensions)
        {
            IEnumerable<FileInfo> thisFiles = dir.GetFiles(ext, SearchOption.AllDirectories);
            if (filter is not null)
            {
                thisFiles = thisFiles.Where(filter);
            }
            files = files.Concat(thisFiles);
        }
        return [.. files];
    }

    public static List<string> GetFilesByExtensions(string dir, params string[] extensions)
    {
        if (extensions == null) throw new ArgumentNullException(nameof(extensions));

        IEnumerable<string> files = [];
        foreach (string ext in extensions)
        {
            files = files.Concat(Directory.GetFiles(dir, ext, SearchOption.AllDirectories));
        }

        return [.. files];
    }

    public static async ValueTask<IEnumerable<Task<T?>>> GetGameFilesAsync<T>(
        string path,
        ProgressTask? task = null,
        ProgressContext? ctx = null,
        string? searchPattern = null,
        Func<FileInfo, bool>? filter = null,
        CancellationToken cancellationToken = default,
        params string[] extensions
    ) where T: GameFile {
        if (searchPattern is not null)
        {
            searchPattern = "*" + searchPattern;
        }

        var dir = new DirectoryInfo(path);

        var entries = dir.GetFilesByExtensions(filter, [.. extensions.Select(p => $"{searchPattern ?? ""}*.{p}")]);

        var extensionEntries = entries
            .GroupBy(p => p.Extension)
            .Select(p => new {
                Key = p.Key,
                Count = p.Count(),
                Add = 101f / p.Count(),
                Task = task is null ? ctx?.AddTask($"[green]Loading {p.Key}'s[/]") : null,
                TotalSize = p.Sum(p => p.Length)
            })
            .ToDictionary(p => p.Key);

        task ??= ctx?.AddTask($"[green] Total[/]");
        var total = extensionEntries.Sum(p => p.Value.TotalSize);
        var add = 101f / total;

        var enumerable = entries.Select(async (p) =>
        {
            try
            {
                var gameFile = (T?)await GetGameFileAsync(p, cancellationToken).ConfigureAwait(false);

                if (ctx != null && extensionEntries.TryGetValue(p.Extension, out var extension))
                {
                    extension.Task?.Increment((double)p.Length / (double)extension.TotalSize * 101d);
                    ctx.Refresh();
                }

                task?.Increment((double)(p.Length / (double)total) * 101d);

                return gameFile;
            }
            catch(Exception ex)
            {
                AnsiConsole.WriteLine($"Error in file {p}");
                AnsiConsole.WriteException(ex);
            }
            return null;
        });

        return enumerable;
    }

    public static async ValueTask<IEnumerable<Task<YtypFile?>>> GetYtypFilesAsync(string path, ProgressContext? ctx = null, string? searchPattern = null, Func<FileInfo, bool>? filter = null, CancellationToken cancellationToken = default)
    {
        ProgressTask? task1 = null;
        if (ctx != null)
        {
            task1 = ctx.AddTask("[green]Loading ytyp's[/]");
        }

        return await GetGameFilesAsync<YtypFile>(path, task1, ctx, searchPattern, filter, cancellationToken, "ytyp");
    }

    public static async ValueTask<IEnumerable<Task<YmapFile?>>> GetYmapFilesAsync(string path, ProgressContext? ctx = null, string? searchPattern = null, Func<FileInfo, bool>? filter = null, CancellationToken cancellationToken = default)
    {
        ProgressTask? task1 = null;
        if (ctx != null)
        {
            task1 = ctx.AddTask("[green]Loading ymap's[/]");
        }

        return await GetGameFilesAsync<YmapFile>(path, task1, ctx, searchPattern, filter, cancellationToken, "ymap");
    }

    public static async ValueTask<IEnumerable<Task<GameFile?>>> GetAllModels(string path, ProgressContext? ctx = null, string? searchPattern = null, Func<FileInfo, bool>? filter = null, CancellationToken cancellationToken = default)
    {
        ProgressTask? task1 = null;
        if (ctx != null)
        {
            task1 = ctx.AddTask("[green]Loading models's[/]");
        }

        return await GetGameFilesAsync<GameFile>(path, task1, ctx, searchPattern, filter, cancellationToken, "ydr", "yft", "ydd");
    }

    public static async ValueTask<IEnumerable<Task<YtdFile?>>> GetYtdFiles(string path, ProgressContext? ctx = null, string? searchPattern = null, Func<FileInfo, bool>? filter = null, CancellationToken cancellationToken = default)
    {
        ProgressTask? task1 = null;

        if (ctx is not null)
        {
            task1 = ctx.AddTask("Loading ytd's");
        }

        return await GetGameFilesAsync<YtdFile>(path, task1, ctx, searchPattern, filter, cancellationToken, "ytd");
    }

    public static async Task<List<GameFileResult>> GetGameFileResults(string path, ProgressContext? ctx = null, string? searchPattern = null, Func<FileInfo, bool>? filter = null, CancellationToken cancellationToken = default)
    {
        return await GetGameFileResults(path, ctx, searchPattern, filter, cancellationToken, "ydr", "yft", "ydd", "ytd").ConfigureAwait(false);
    }

    public static async Task<List<GameFileResult>> GetGameFileResults(string path, params string[] extensions)
    {
        return await GetGameFileResults(path, extensions: extensions, cancellationToken: default).ConfigureAwait(false);
    }

    public static async Task<List<GameFileResult>> GetGameFileResults(string path, ProgressContext? ctx = null, string? searchPattern = null, Func<FileInfo, bool>? filter = null, CancellationToken cancellationToken = default, params string[] extensions)
    {
        var gameFiles = await GetGameFilesAsync<GameFile>(path, null, ctx, searchPattern, filter, cancellationToken, extensions);

        var results = new ConcurrentBag<GameFileResult>();

        await Parallel.ForEachAsync(gameFiles, async (source, cancellationToken) =>
        {
            var value = await source.ConfigureAwait(false);

            if (value is null)
            {
                return;
            }

            results.Add(new GameFileResult(value));
        });

        return [.. results];
    }
}