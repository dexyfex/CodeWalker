using BenchmarkDotNet.Attributes;
using CodeWalker.Core.Tests;
using CodeWalker.GameFiles;

namespace CodeWalker.Core.Benchmarks;

/// <summary>
/// Extracting (RPF read, decrypt, decompress) and parsing single game files. Covers what startup
/// loads in bulk (ytyp, ymap, ymt, rel, cache_y.dat) and what the world view streams in (ydr, ytd, ...).
/// </summary>
[MemoryDiagnoser]
public class FileLoadBenchmarks
{
    private static readonly (string Ext, Func<RpfFileEntry, byte[], object?> Load)[] Formats =
    [
        ("ytyp", Loader<YtypFile>()),
        ("ymap", Loader<YmapFile>()),
        ("ymt", Loader<YmtFile>()),
        ("rel", Loader<RelFile>()),
        ("cache_y.dat", Loader<CacheDatFile>()),
        ("ydr", Loader<YdrFile>()),
        ("ydd", Loader<YddFile>()),
        ("yft", Loader<YftFile>()),
        ("ytd", Loader<YtdFile>()),
        ("ybn", Loader<YbnFile>()),
        ("ycd", Loader<YcdFile>()),
        ("ynd", Loader<YndFile>()),
        ("ynv", Loader<YnvFile>()),
    ];

    private static Func<RpfFileEntry, byte[], object?> Loader<T>() where T : class, PackedFile, new()
        => (entry, data) => RpfFile.GetFile<T>(entry, data);

    /// <summary>"format/typical" (median size) and "format/large" (95th percentile) for each format.</summary>
    public static IEnumerable<string> Files => Formats.SelectMany(f => new[] { $"{f.Ext}/typical", $"{f.Ext}/large" });

    [ParamsSource(nameof(Files))]
    public string File { get; set; } = "";

    private RpfFileEntry entry = null!;
    private RpfFile rpf = null!;
    private byte[] data = null!;
    private Func<RpfFileEntry, byte[], object?> load = null!;

    [GlobalSetup]
    public void Setup()
    {
        var ext = File[..File.IndexOf('/')];
        load = Formats.Single(f => f.Ext == ext).Load;
        entry = Corpus.Pick(ext, large: File.EndsWith("/large"));
        rpf = entry.File ?? throw new InvalidOperationException($"{entry.Path} has no RPF.");
        data = rpf.ExtractFile(entry) ?? throw new InvalidOperationException($"Could not extract {entry.Path}.");
        Console.WriteLine($"// {File}: {entry.Path} ({data.Length / 1024.0:F0} KB extracted)");
    }

    /// <summary>Read from the RPF, decrypt and decompress.</summary>
    [Benchmark]
    public byte[]? Extract() => rpf.ExtractFile(entry);

    /// <summary>Parse already extracted data. Includes copying the data, since some loaders decrypt in place.</summary>
    [Benchmark]
    public object? Load() => load(entry, (byte[])data.Clone());

    /// <summary>The game install, scanned once per process (benchmarks run in-process, see Program).</summary>
    internal static class Corpus
    {
        private static readonly Lazy<List<RpfFileEntry>> entries = new(() =>
        {
            var settings = TestSettings.Current;
            if (string.IsNullOrEmpty(settings.GtaPath))
            {
                throw new InvalidOperationException("Set CODEWALKER_GTA_PATH or GtaPath in CodeWalker.Core.Tests/testsettings.local.json.");
            }
            GTA5Keys.LoadFromPath(settings.GtaPath, false, settings.GtaKey);
            var rpf = new RpfManager { ExcludePaths = ["mods"] };
            rpf.Init(settings.GtaPath, false, _ => { });
            return rpf.AllRpfs.SelectMany(r => r.AllEntries ?? []).OfType<RpfFileEntry>().ToList();
        });

        /// <summary>All files with the extension, smallest first.</summary>
        public static List<RpfFileEntry> All(string ext) => entries.Value
            .Where(e => e.NameLower.EndsWith(ext.StartsWith("cache") ? ext : "." + ext))
            .OrderBy(e => e.GetFileSize()).ThenBy(e => e.Path, StringComparer.OrdinalIgnoreCase)
            .ToList();

        public static RpfFileEntry Pick(string ext, bool large)
        {
            var matching = All(ext);
            if (matching.Count == 0)
            {
                throw new InvalidOperationException($"No {ext} files found.");
            }
            return matching[(int)((matching.Count - 1) * (large ? 0.95 : 0.5))];
        }
    }
}
