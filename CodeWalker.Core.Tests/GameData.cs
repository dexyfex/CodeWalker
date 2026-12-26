using CodeWalker.GameFiles;

namespace CodeWalker.Core.Tests;

/// <summary>
/// The GTA V install the game-data tests read from. Scanned once per test run.
/// </summary>
public sealed class GameData
{
    private static readonly Lazy<GameData> instance = new(() => new GameData(TestSettings.Current));

    public RpfManager Rpf { get; }

    private readonly List<RpfFileEntry> entries;

    private GameData(TestSettings settings)
    {
        var gtaPath = settings.GtaPath ?? throw new InvalidOperationException("GtaPath is not set.");
        var gen9 = settings.IsEnhanced;
        GTA5Keys.LoadFromPath(gtaPath, gen9, gen9 ? null : settings.GtaKey);

        Rpf = new RpfManager { ExcludePaths = ["mods"] };
        Rpf.Init(gtaPath, gen9, _ => { });

        entries = Rpf.AllRpfs
            .SelectMany(rpf => rpf.AllEntries ?? [])
            .OfType<RpfFileEntry>()
            .OrderBy(e => e.Path, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    /// <summary>Returns the scanned install, or skips the calling test when no install is configured.</summary>
    public static GameData Require()
    {
        var path = TestSettings.Current.GtaPath;
        if (string.IsNullOrEmpty(path))
        {
            Assert.Skip("Set CODEWALKER_GTA_PATH (or GtaPath in testsettings.local.json) to run game-data tests.");
        }
        if (!File.Exists(Path.Combine(path, "gta5.exe")) && !TestSettings.Current.IsEnhanced)
        {
            Assert.Skip($"No gta5.exe or GTA5_Enhanced.exe found in '{path}'.");
        }
        return instance.Value;
    }

    /// <summary>
    /// A deterministic, evenly spread sample of the format's files, so each run (and each
    /// CodeWalker version) tests the same files. Files over maxFileMB are dropped after sampling,
    /// so changing the limit doesn't shift which other files get picked.
    /// </summary>
    public IReadOnlyList<RpfFileEntry> Sample(GameFormat format, int size, int maxFileMB)
    {
        var matching = entries.Where(e => format.Matches(e.NameLower)).ToList();
        var sample = size <= 0 || matching.Count <= size
            ? matching
            : Enumerable.Range(0, size).Select(i => matching[(int)((long)i * matching.Count / size)]).ToList();
        return maxFileMB <= 0 ? sample : sample.Where(e => e.GetFileSize() <= maxFileMB * 1024L * 1024L).ToList();
    }
}
