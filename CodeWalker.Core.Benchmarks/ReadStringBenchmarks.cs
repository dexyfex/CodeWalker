using System.Buffers;
using System.Runtime.CompilerServices;
using System.Text;
using BenchmarkDotNet.Attributes;
using CodeWalker.GameFiles;

namespace CodeWalker.Core.Benchmarks;

/// <summary>
/// DataReader.ReadString over real names from game resources (textures, bones, drawables, fragments, clips),
/// read back to back through a ResourceDataReader the way resources read them. Each op reads the whole corpus.
/// </summary>
[MemoryDiagnoser]
public class ReadStringBenchmarks
{
    private const int FilesPerFormat = 150;

    private ResourceDataReader reader = null!;
    private int count;

    [GlobalSetup]
    public void Setup()
    {
        var names = new List<string>();
        Collect(names, "ytd", (YtdFile f) => Textures(f.TextureDict));
        Collect(names, "ydr", (YdrFile f) => Drawable(f.Drawable));
        Collect(names, "ydd", (YddFile f) => f.Drawables?.SelectMany(d => Drawable(d)) ?? []);
        Collect(names, "yft", (YftFile f) => f.Fragment is not { } frag ? [] :
            [frag.Name, .. Drawable(frag.Drawable), .. frag.DrawableArrayNames?.DataItems?.Select(n => n?.Value) ?? []]);
        Collect(names, "ycd", (YcdFile f) => f.ClipMapEntries?.Select(e => e.Clip?.Name) ?? []);
        count = names.Count;

        var lengths = names.Select(n => n.Length).Order().ToArray();
        Console.WriteLine($"// {count} strings, length median {lengths[count / 2]}, p99 {lengths[(int)(count * 0.99)]}, max {lengths[^1]}, " +
                          $"{lengths.Count(l => l < 256) * 100.0 / count:F3}% fit the 256 byte chunk with their terminator");

        var blob = new MemoryStream();
        foreach (var name in names)
        {
            blob.Write(Encoding.Latin1.GetBytes(name));
            blob.WriteByte(0);
        }
        var data = blob.ToArray();
        reader = new ResourceDataReader(data.Length, 0, data);
    }

    private static void Collect<T>(List<string> names, string ext, Func<T, IEnumerable<string?>> select) where T : class, PackedFile, new()
    {
        var all = FileLoadBenchmarks.Corpus.All(ext);
        var step = Math.Max(1, all.Count / FilesPerFormat);
        for (int i = 0; i < all.Count; i += step)
        {
            var entry = all[i];
            var data = entry.File?.ExtractFile(entry);
            if (data is null || RpfFile.GetFile<T>(entry, data) is not { } file)
                continue;
            names.AddRange(select(file).Where(n => !string.IsNullOrEmpty(n))!);
        }
    }

    private static IEnumerable<string?> Textures(TextureDictionary? dict) => dict?.Textures?.DataItems?.Select(t => t?.Name) ?? [];

    private static IEnumerable<string?> Drawable(DrawableBase? drawable) =>
    [
        (drawable as Drawable)?.Name ?? (drawable as FragDrawable)?.Name,
        .. drawable?.Skeleton?.Bones?.Items?.Select(b => b?.Name) ?? [],
        .. Textures(drawable?.ShaderGroup?.TextureDictionary),
    ];

    /// <summary>Latin-1, the first chunk decoded straight to a string, longer strings through a pooled StringBuilder.</summary>
    [Benchmark(Baseline = true)]
    public int Current()
    {
        reader.Position = 0x50000000;
        var total = 0;
        for (int i = 0; i < count; i++)
            total += reader.ReadString().Length;
        return total;
    }

    /// <summary>The previous version: UTF-8, 256 byte chunks into a stack buffer that grows into pooled arrays.</summary>
    [Benchmark]
    public int Previous()
    {
        reader.Position = 0x50000000;
        var total = 0;
        for (int i = 0; i < count; i++)
            total += PreviousReadString(reader).Length;
        return total;
    }

    /// <summary>The original CodeWalker version: a byte at a time into a List, then UTF-8.</summary>
    [Benchmark]
    public int Original()
    {
        reader.Position = 0x50000000;
        var total = 0;
        for (int i = 0; i < count; i++)
            total += OriginalReadString(reader).Length;
        return total;
    }

    // ResourceDataReader.ReadBytes(Span) is what its ReadAvailable calls: past the end reads as 0, and it is seekable.
    [SkipLocalsInit]
    private static string PreviousReadString(ResourceDataReader reader)
    {
        const int chunkSize = 256;
        var start = reader.Position;
        Span<byte> buffer = stackalloc byte[256];
        byte[]? rented = null;
        var length = 0;
        try
        {
            while (true)
            {
                if (buffer.Length - length < chunkSize)
                {
                    var grown = ArrayPool<byte>.Shared.Rent(buffer.Length * 2);
                    buffer[..length].CopyTo(grown);
                    if (rented != null)
                        ArrayPool<byte>.Shared.Return(rented);
                    buffer = rented = grown;
                }

                var chunk = buffer.Slice(length, chunkSize);
                reader.ReadBytes(chunk);
                var terminator = chunk.IndexOf((byte)0);
                if (terminator >= 0)
                {
                    length += terminator;
                    reader.Position = start + length + 1;
                    return Encoding.UTF8.GetString(buffer[..length]);
                }
                length += chunkSize;
            }
        }
        finally
        {
            if (rented != null)
                ArrayPool<byte>.Shared.Return(rented);
        }
    }

    private static string OriginalReadString(ResourceDataReader reader)
    {
        var bytes = new List<byte>();
        var temp = reader.ReadByte();
        while (temp != 0)
        {
            bytes.Add(temp);
            temp = reader.ReadByte();
        }
        return Encoding.UTF8.GetString(bytes.ToArray());
    }
}
