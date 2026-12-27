using System.Text.RegularExpressions;
using CodeWalker.GameFiles;

namespace CodeWalker.Core.Tests;

/// <summary>
/// A game file format that MetaXml can export to XML and XmlMeta can import back. MaskSaveStamps
/// blanks out what the format's Save() deliberately rewrites, before comparing a Save round trip.
/// Equivalent decides round trips whose exports differ: for formats that rebuild their data when written,
/// it compares the original and the rebuilt file by what they do, and returns null when they're equivalent.
/// </summary>
public sealed record GameFormat(string Name, Type FileType, Func<string, bool> Matches, Func<string, string>? MaskSaveStamps = null,
    Func<RpfFileEntry, byte[], RpfFileEntry, byte[], string?>? Equivalent = null)
{
    public override string ToString() => Name;
}

public static partial class GameFormats
{
    private static GameFormat Ext<T>(string ext, Func<string, string>? maskSaveStamps = null, Func<RpfFileEntry, byte[], RpfFileEntry, byte[], string?>? equivalent = null)
        => new(ext, typeof(T), n => n.EndsWith("." + ext), maskSaveStamps, equivalent);

    // Writing bounds rebuilds the BVH, materials and quantization, see BoundsEquivalence.
    private static string? YbnEquivalent(RpfFileEntry entry, byte[] data, RpfFileEntry rebuiltEntry, byte[] rebuilt)
    {
        var expected = RpfFile.GetFile<YbnFile>(entry, (byte[])data.Clone());
        var actual = RpfFile.GetFile<YbnFile>(rebuiltEntry, (byte[])rebuilt.Clone());
        return BoundsEquivalence.Compare(expected?.Bounds, actual?.Bounds);
    }

    // ADPCM audio is exported decoded to .wav and re-encoded on import. That's lossy: about one extra ADPCM
    // generation of noise (the block headers can't be recovered from PCM). Everything else must match exactly.
    private static string? AwcEquivalent(RpfFileEntry entry, byte[] data, RpfFileEntry rebuiltEntry, byte[] rebuilt)
    {
        var work = Path.Combine(Path.GetTempPath(), "codewalker-tests", Guid.NewGuid().ToString("N"));
        try
        {
            var expectedXml = RoundTrip.Export(entry, (byte[])data.Clone(), Path.Combine(work, "a"), out _);
            var actualXml = RoundTrip.Export(rebuiltEntry, (byte[])rebuilt.Clone(), Path.Combine(work, "b"), out _);
            var diff = RoundTrip.Diff(SideFileHash().Replace(expectedXml, "$1$2"), SideFileHash().Replace(actualXml, "$1$2"));
            if (diff != null) return diff;
        }
        finally
        {
            try { Directory.Delete(work, true); } catch (IOException) { }
        }

        var expected = RpfFile.GetFile<AwcFile>(entry, (byte[])data.Clone());
        var actual = RpfFile.GetFile<AwcFile>(rebuiltEntry, (byte[])rebuilt.Clone());
        var actualStreams = (actual.Streams ?? []).GroupBy(s => s.Hash).ToDictionary(g => g.Key, g => g.First());
        foreach (var e in expected.Streams ?? [])
        {
            if (e.StreamFormatChunk != null) continue; //multichannel container: its data is the channels', which are compared themselves
            if (!actualStreams.TryGetValue(e.Hash, out var a)) return $"stream {e.Name} is missing";
            var adpcm = (e.StreamFormat?.Codec ?? e.FormatChunk?.Codec) == AwcCodecType.ADPCM;
            var ep = e.GetPcmData();
            var ap = a.GetPcmData();
            if (!adpcm)
            {
                if (!ep.AsSpan().SequenceEqual(ap)) return $"stream {e.Name}: PCM audio changed";
                continue;
            }
            var n = Math.Min(e.SampleCount, Math.Min(ep.Length, ap.Length) / 2);
            var es = System.Runtime.InteropServices.MemoryMarshal.Cast<byte, short>(ep.AsSpan(0, n * 2));
            var acs = System.Runtime.InteropServices.MemoryMarshal.Cast<byte, short>(ap.AsSpan(0, n * 2));
            double signal = 0, noise = 0;
            for (int i = 0; i < n; i++)
            {
                signal += (double)es[i] * es[i];
                noise += (double)(es[i] - acs[i]) * (es[i] - acs[i]);
            }
            var rmsSignal = Math.Sqrt(signal / Math.Max(n, 1));
            var rmsNoise = Math.Sqrt(noise / Math.Max(n, 1));
            if (rmsNoise > Math.Max(rmsSignal * 0.03, 4)) //-30 dB (one ADPCM generation), or a few LSBs for near-silence
            {
                return $"stream {e.Name}: re-encoded ADPCM differs too much (rms error {rmsNoise:F1} vs signal {rmsSignal:F1})";
            }
        }
        return null;
    }

    [GeneratedRegex(@"(<!-- side file: .*) [0-9A-F]{64}( -->)")]
    private static partial Regex SideFileHash();

    // YmapFile.Save() writes a new CBlockDesc (exported by CodeWalker, now) and names the CMapData after the file.
    private static string MaskYmapSaveStamps(string xml) => YmapBlock().Replace(YmapName().Replace(xml, "$1$2", 1), "<block />");

    [GeneratedRegex(@"^( <name>)[^<\r\n]*(</name>)", RegexOptions.Multiline)]
    private static partial Regex YmapName();

    [GeneratedRegex(@"<block>.*?</block>", RegexOptions.Singleline)]
    private static partial Regex YmapBlock();

    /// <summary>Every format handled by MetaXml.GetXml(RpfFileEntry, ...).</summary>
    public static readonly GameFormat[] All =
    [
        Ext<YmtFile>("ymt"),
        Ext<YmfFile>("ymf"),
        Ext<YmapFile>("ymap", MaskYmapSaveStamps),
        Ext<YtypFile>("ytyp"),
        Ext<JPsoFile>("pso"),
        Ext<CutFile>("cut"),
        Ext<RelFile>("rel"),
        Ext<YndFile>("ynd"),
        Ext<YnvFile>("ynv"),
        Ext<YcdFile>("ycd"),
        Ext<YbnFile>("ybn", equivalent: YbnEquivalent),
        Ext<YtdFile>("ytd"),
        Ext<YdrFile>("ydr"),
        Ext<YddFile>("ydd"),
        Ext<YftFile>("yft"),
        Ext<YptFile>("ypt"),
        Ext<YldFile>("yld"),
        Ext<YedFile>("yed"),
        Ext<YwrFile>("ywr"),
        Ext<YvrFile>("yvr"),
        Ext<YpdbFile>("ypdb"),
        Ext<YfdFile>("yfd"),
        Ext<AwcFile>("awc", equivalent: AwcEquivalent),
        Ext<FxcFile>("fxc"),
        Ext<MrfFile>("mrf"),
        new("cache_y.dat", typeof(CacheDatFile), n => n.EndsWith("cache_y.dat")),
        new("heightmap.dat", typeof(HeightmapFile), n => n.StartsWith("heightmap") && n.EndsWith(".dat")),
    ];

    public static TheoryData<string> Names => new(All.Select(f => f.Name));

    /// <summary>The formats whose file type has the parameterless Save() that <see cref="RoundTrip.Save"/> calls.</summary>
    public static TheoryData<string> SaveableNames => new(All.Where(f => f.FileType.GetMethod("Save", Type.EmptyTypes) != null).Select(f => f.Name));

    public static GameFormat Get(string name) => All.Single(f => f.Name == name);
}
