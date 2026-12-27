using CodeWalker.GameFiles;

namespace CodeWalker.Core.Tests;

/// <summary>
/// Checks real game files, per format. When a baseline from a known-good version is configured,
/// failures that already happened in that version are reported but don't fail the test,
/// so only regressions do.
/// </summary>
public class GameFileTests
{
    [Theory, Trait("Category", "GameData")]
    [MemberData(nameof(GameFormats.Names), MemberType = typeof(GameFormats))]
    public void Export_succeeds(string format)
    {
        var run = FormatRun.Get(format);
        Report(run, r => r.ExportError, r => r.Baseline is { ExportOk: false });
    }

    [Theory, Trait("Category", "GameData")]
    [MemberData(nameof(GameFormats.Names), MemberType = typeof(GameFormats))]
    public void Xml_round_trip_is_stable(string format)
    {
        var run = FormatRun.Get(format);
        Report(run, r => r.XmlRoundTripError, r => r.Baseline is { XmlRoundTrip: not Outcome.Ok });
    }

    [Theory, Trait("Category", "GameData")]
    [MemberData(nameof(GameFormats.SaveableNames), MemberType = typeof(GameFormats))]
    public void Save_round_trip_is_stable(string format)
    {
        var run = FormatRun.Get(format);
        if (run.Files.Count > 0 && run.Files.All(f => f.ExportError != null || f.SaveRoundTrip == Outcome.NotRun))
        {
            Assert.Skip($"None of the sampled {run.Format.Name} files could be saved.");
        }
        Report(run, r => r.SaveRoundTripError, r => r.Baseline is { SaveRoundTrip: not Outcome.Ok });
    }

    [Theory, Trait("Category", "GameData")]
    [MemberData(nameof(GameFormats.Names), MemberType = typeof(GameFormats))]
    public void Export_matches_baseline(string format)
    {
        var run = FormatRun.Get(format);
        if (!run.HasBaseline)
        {
            Assert.Skip(run.BaselineSkipReason ?? "Set CODEWALKER_BASELINE_DIR to a snapshot from a known-good version to compare exports.");
        }
        Report(run, r => r.BaselineDiff, _ => false);
    }

    /// <summary>
    /// Exports print JenkIndex's string for a hash and imports hash that string, so a string
    /// stored under any other hash (e.g. "EXIT" under hash("exit")) silently changes data on import.
    /// </summary>
    [Fact, Trait("Category", "GameData")]
    public void JenkIndex_strings_hash_to_their_key()
    {
        GameData.Require();
        var wrong = JenkIndex.Index
            .Where(kv => JenkHash.GenHash(kv.Value) != kv.Key)
            .Select(kv => $"  {kv.Key:X8} -> \"{kv.Value}\" (hashes to {JenkHash.GenHash(kv.Value):X8})")
            .ToList();
        if (wrong.Count > 0)
        {
            Assert.Fail($"{wrong.Count} of {JenkIndex.Index.Count} index entries don't hash to their key:\n" + string.Join("\n", wrong.Take(20)));
        }
    }

    private static void Report(FormatRun run, Func<FileResult, string?> error, Func<FileResult, bool> failedInBaseline)
    {
        if (run.Files.Count == 0)
        {
            Assert.Skip($"No {run.Format.Name} files found.");
        }

        var failures = run.Files.Where(f => error(f) != null).ToList();
        var preExisting = failures.Where(failedInBaseline).ToList();
        var regressions = failures.Except(preExisting).ToList();

        var output = TestContext.Current.TestOutputHelper;
        output?.WriteLine($"{run.Files.Count} files, {failures.Count} failed ({preExisting.Count} also failed in the baseline).");
        foreach (var f in preExisting)
        {
            output?.WriteLine($"  already failing in baseline: {f.Path}: {error(f)}");
        }

        if (regressions.Count > 0)
        {
            Assert.Fail($"{regressions.Count} of {run.Files.Count} {run.Format.Name} files failed:\n"
                + string.Join("\n", regressions.Select(f => $"  {f.Path}: {error(f)}")));
        }
    }
}
