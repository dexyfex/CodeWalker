using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using CodeWalker.GameFiles;

namespace CodeWalker.Core.Tests;

public enum Outcome { Ok, Failed, NotRun }

/// <summary>What happened to one game file across export, XML round trip and Save round trip.</summary>
public sealed class FileResult
{
    public required string Path { get; init; }
    public string? ExportError { get; set; }
    public Outcome XmlRoundTrip { get; set; } = Outcome.NotRun;
    public string? XmlRoundTripError { get; set; }
    public Outcome SaveRoundTrip { get; set; } = Outcome.NotRun;
    public string? SaveRoundTripError { get; set; }
    public string? BaselineDiff { get; set; }
    /// <summary>The re-export from a failed XML round trip, kept only until it's written next to the snapshot.</summary>
    public string? FailedReexport { get; set; }
    public BaselineRecord? Baseline { get; set; }
}

/// <summary>A file's line in a snapshot's results.tsv.</summary>
public sealed record BaselineRecord(string Path, string SnapshotFile, bool ExportOk, Outcome XmlRoundTrip, Outcome SaveRoundTrip);

/// <summary>
/// Runs every check for a format's sampled files once and shares the results between the
/// test classes. Writes a snapshot when SnapshotDir is set and compares against BaselineDir when set.
/// </summary>
public sealed class FormatRun
{
    private static readonly ConcurrentDictionary<string, Lazy<FormatRun>> runs = new();

    public GameFormat Format { get; }
    public IReadOnlyList<FileResult> Files { get; }
    public bool HasBaseline { get; }
    /// <summary>Why there's no baseline to compare with, when one is configured but can't be used.</summary>
    public string? BaselineSkipReason { get; }

    public static FormatRun Get(string formatName)
    {
        var data = GameData.Require();
        return runs.GetOrAdd(formatName, name => new Lazy<FormatRun>(() => new FormatRun(data, GameFormats.Get(name), TestSettings.Current))).Value;
    }

    private FormatRun(GameData data, GameFormat format, TestSettings settings)
    {
        Format = format;
        var baselineEdition = BaselineEdition(settings.BaselineDir);
        var baseline = (baselineEdition == settings.Edition) ? LoadBaseline(settings.BaselineDir, format) : null;
        HasBaseline = baseline != null;
        if ((baselineEdition != null) && (baselineEdition != settings.Edition))
        {
            BaselineSkipReason = $"The baseline is a snapshot of the {baselineEdition} edition, but the tests run on {settings.Edition}; record one with compare-versions.ps1.";
        }

        string? snapshotDir = settings.SnapshotDir == null ? null : System.IO.Path.Combine(settings.SnapshotDir, format.Name);
        if (snapshotDir != null)
        {
            Directory.CreateDirectory(snapshotDir);
            File.WriteAllText(System.IO.Path.Combine(settings.SnapshotDir!, "edition.txt"), settings.Edition);
        }
        var tsv = new StringBuilder("path\tsnapshot\texport\txml_round_trip\tsave_round_trip\n");

        var files = new List<FileResult>();
        foreach (var entry in data.Sample(format, settings.SampleSize, settings.MaxFileMB))
        {
            var snapshotFile = SnapshotFileName(entry);
            var result = new FileResult { Path = entry.Path };
            if (baseline != null)
            {
                result.Baseline = baseline.GetValueOrDefault(entry.Path);
            }
            var fingerprint = Run(format, entry, result);

            if (snapshotDir != null)
            {
                File.WriteAllText(System.IO.Path.Combine(snapshotDir, snapshotFile), fingerprint ?? "EXPORT ERROR: " + result.ExportError);
                if (result.FailedReexport != null)
                {
                    File.WriteAllText(System.IO.Path.Combine(snapshotDir, snapshotFile[..^4] + ".roundtrip.txt"), result.FailedReexport);
                }
                tsv.Append($"{entry.Path}\t{snapshotFile}\t{(result.ExportError == null ? "Ok" : "Failed")}\t{result.XmlRoundTrip}\t{result.SaveRoundTrip}\n");
            }
            result.FailedReexport = null;
            if (baseline != null)
            {
                result.BaselineDiff = CompareToBaseline(settings.BaselineDir!, format, result, fingerprint);
            }
            files.Add(result);
        }
        if (snapshotDir != null)
        {
            File.WriteAllText(System.IO.Path.Combine(snapshotDir, "results.tsv"), tsv.ToString());
        }
        Files = files;
    }

    /// <summary>Runs export, XML round trip and Save round trip. Returns the export fingerprint, or null when export failed.</summary>
    private static string? Run(GameFormat format, RpfFileEntry entry, FileResult result)
    {
        var work = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "codewalker-tests", Guid.NewGuid().ToString("N"));
        try
        {
            byte[] data;
            string exported, xmlName;
            try
            {
                data = entry.File?.ExtractFile(entry) ?? throw new InvalidOperationException("Could not extract file from RPF.");
                exported = RoundTrip.Export(entry, (byte[])data.Clone(), System.IO.Path.Combine(work, "export"), out xmlName);
            }
            catch (Exception ex)
            {
                result.ExportError = RoundTrip.Describe(ex);
                return null;
            }

            try
            {
                var imported = RoundTrip.Import(exported, xmlName, System.IO.Path.Combine(work, "export"));
                var importedEntry = RoundTrip.EntryFor(entry, ref imported);
                var importedCopy = (byte[])imported.Clone();
                var reexported = RoundTrip.Export(importedEntry, imported, System.IO.Path.Combine(work, "reimport"), out _);
                result.XmlRoundTripError = RoundTrip.Diff(exported, reexported);
                if ((result.XmlRoundTripError != null) && (format.Equivalent != null))
                {
                    result.XmlRoundTripError = format.Equivalent(entry, data, importedEntry, importedCopy);
                }
                if (result.XmlRoundTripError != null)
                {
                    result.FailedReexport = reexported;
                }
            }
            catch (Exception ex)
            {
                result.XmlRoundTripError = RoundTrip.Describe(ex);
            }
            result.XmlRoundTrip = result.XmlRoundTripError == null ? Outcome.Ok : Outcome.Failed;

            try
            {
                var saved = RoundTrip.Save(format, entry, (byte[])data.Clone());
                if (saved != null)
                {
                    var savedEntry = RoundTrip.EntryFor(entry, ref saved);
                    var savedCopy = (byte[])saved.Clone();
                    var reexported = RoundTrip.Export(savedEntry, saved, System.IO.Path.Combine(work, "resave"), out _);
                    var mask = format.MaskSaveStamps ?? (xml => xml);
                    result.SaveRoundTripError = RoundTrip.Diff(mask(exported), mask(reexported));
                    if ((result.SaveRoundTripError != null) && (format.Equivalent != null))
                    {
                        result.SaveRoundTripError = format.Equivalent(entry, data, savedEntry, savedCopy);
                    }
                    result.SaveRoundTrip = result.SaveRoundTripError == null ? Outcome.Ok : Outcome.Failed;
                }
            }
            catch (Exception ex)
            {
                result.SaveRoundTripError = RoundTrip.Describe(ex);
                result.SaveRoundTrip = Outcome.Failed;
            }
            return exported;
        }
        finally
        {
            try { Directory.Delete(work, true); } catch (IOException) { }
            // Exports of big files leave GBs of large-object garbage; collect it before the next file.
            if (entry.GetFileSize() > 1024 * 1024)
            {
                GC.Collect();
            }
        }
    }

    private static string? CompareToBaseline(string baselineDir, GameFormat format, FileResult result, string? fingerprint)
    {
        var record = result.Baseline;
        if (record == null)
        {
            return "file is not in the baseline (was the baseline made with the same sample size?)";
        }
        if (!record.ExportOk)
        {
            return null; // Baseline couldn't export it either, so there's nothing to compare.
        }
        if (fingerprint == null)
        {
            return "export failed but worked in the baseline: " + result.ExportError;
        }
        var expected = File.ReadAllText(System.IO.Path.Combine(baselineDir, format.Name, record.SnapshotFile));
        return RoundTrip.DiffIgnoringOrder(expected, fingerprint);
    }

    // Snapshots from before Enhanced support have no edition.txt, and are all Legacy.
    private static string? BaselineEdition(string? baselineDir)
    {
        if (baselineDir == null) return null;
        var path = System.IO.Path.Combine(baselineDir, "edition.txt");
        return File.Exists(path) ? File.ReadAllText(path).Trim() : "legacy";
    }

    private static Dictionary<string, BaselineRecord>? LoadBaseline(string? baselineDir, GameFormat format)
    {
        if (baselineDir == null)
        {
            return null;
        }
        var path = System.IO.Path.Combine(baselineDir, format.Name, "results.tsv");
        if (!File.Exists(path))
        {
            return null;
        }
        return File.ReadLines(path).Skip(1)
            .Select(line => line.Split('\t'))
            .Where(c => c.Length == 5)
            .Select(c => new BaselineRecord(c[0], c[1], c[2] == "Ok", Enum.Parse<Outcome>(c[3]), Enum.Parse<Outcome>(c[4])))
            .ToDictionary(r => r.Path, StringComparer.OrdinalIgnoreCase);
    }

    private static string SnapshotFileName(RpfFileEntry entry)
    {
        var hash = Convert.ToHexString(SHA1.HashData(Encoding.UTF8.GetBytes(entry.Path.ToLowerInvariant())))[..12];
        return $"{hash}_{entry.Name}.txt";
    }
}
