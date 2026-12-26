using System.Text.Json;

namespace CodeWalker.Core.Tests;

/// <summary>
/// Settings for the game-data tests. Each value comes from an environment variable,
/// falling back to testsettings.local.json (gitignored) next to the test assembly.
/// </summary>
public sealed class TestSettings
{
    /// <summary>GTA V install folder (CODEWALKER_GTA_PATH), Legacy or Enhanced. Game-data tests are skipped when unset.</summary>
    public string? GtaPath { get; init; }

    /// <summary>
    /// Base64 AES key of the Legacy install, as stored in CodeWalker's settings (CODEWALKER_GTA_KEY). Optional; found
    /// from the exe when unset. Not used for Enhanced, so GtaPath can be switched to an Enhanced install on its own.
    /// </summary>
    public string? GtaKey { get; init; }

    /// <summary>Whether GtaPath is an Enhanced (gen9) install, as CodeWalker decides it: by GTA5_Enhanced.exe.</summary>
    public bool IsEnhanced => (GtaPath != null) && File.Exists(Path.Combine(GtaPath, "GTA5_Enhanced.exe"));

    /// <summary>"legacy" or "enhanced", recorded in snapshots so a baseline is only compared with the same edition.</summary>
    public string Edition => IsEnhanced ? "enhanced" : "legacy";

    /// <summary>Files tested per format (CODEWALKER_SAMPLE). 0 tests every file.</summary>
    public int SampleSize { get; init; } = 20;

    /// <summary>
    /// Sampled files larger than this (in MB, as stored in the RPF) are skipped (CODEWALKER_MAX_FILE_MB).
    /// Useful to keep a full run (SampleSize 0) quick. 0 disables the limit.
    /// </summary>
    public int MaxFileMB { get; init; }

    /// <summary>Folder to write export snapshots to (CODEWALKER_SNAPSHOT_DIR).</summary>
    public string? SnapshotDir { get; init; }

    /// <summary>Snapshot folder from a known-good version to compare against (CODEWALKER_BASELINE_DIR).</summary>
    public string? BaselineDir { get; init; }

    public static TestSettings Current { get; } = Load();

    private static TestSettings Load()
    {
        var file = new TestSettings();
        var path = Path.Combine(AppContext.BaseDirectory, "testsettings.local.json");
        if (File.Exists(path))
        {
            file = JsonSerializer.Deserialize<TestSettings>(File.ReadAllText(path),
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true, ReadCommentHandling = JsonCommentHandling.Skip }) ?? file;
        }

        static string? Env(string name) => Environment.GetEnvironmentVariable(name) is { Length: > 0 } v ? v : null;

        // RpfManager builds relative RPF paths by stripping "<folder>\", so normalise slashes.
        var gtaPath = Env("CODEWALKER_GTA_PATH") ?? file.GtaPath;
        return new TestSettings
        {
            GtaPath = gtaPath == null ? null : Path.TrimEndingDirectorySeparator(Path.GetFullPath(gtaPath)),
            GtaKey = Env("CODEWALKER_GTA_KEY") ?? file.GtaKey,
            SampleSize = int.TryParse(Env("CODEWALKER_SAMPLE"), out var n) ? n : file.SampleSize,
            MaxFileMB = int.TryParse(Env("CODEWALKER_MAX_FILE_MB"), out var mb) ? mb : file.MaxFileMB,            SnapshotDir = Env("CODEWALKER_SNAPSHOT_DIR") ?? file.SnapshotDir,
            BaselineDir = Env("CODEWALKER_BASELINE_DIR") ?? file.BaselineDir,
        };
    }
}
