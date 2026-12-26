using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;
using CodeWalker.GameFiles;

namespace CodeWalker.Core.Tests;

/// <summary>
/// Export/import helpers that go through the same MetaXml/XmlMeta calls RPF Explorer uses.
/// </summary>
public static partial class RoundTrip
{
    /// <summary>
    /// Exports a file to XML. For formats that write side files (textures, audio), the
    /// fingerprint also lists every written file with its hash, so a change in those is caught too.
    /// </summary>
    public static string Export(RpfFileEntry entry, byte[] data, string outDir, out string xmlName)
    {
        Directory.CreateDirectory(outDir);
        var xml = MetaXml.GetXml(entry, data, out xmlName, outDir);
        if (string.IsNullOrEmpty(xml))
        {
            throw new InvalidOperationException("Export produced no XML.");
        }

        var sb = new StringBuilder(xml);
        foreach (var file in Directory.EnumerateFiles(outDir, "*", SearchOption.AllDirectories).Order(StringComparer.OrdinalIgnoreCase))
        {
            using var stream = File.OpenRead(file);
            var hash = Convert.ToHexString(SHA256.HashData(stream));
            sb.Append($"\n<!-- side file: {Path.GetRelativePath(outDir, file)} {hash} -->");
        }
        return sb.ToString();
    }

    /// <summary>Imports exported XML back to file bytes, the way RPF Explorer's "Import XML" does.</summary>
    public static byte[] Import(string fingerprint, string xmlName, string outDir)
    {
        var format = XmlMeta.GetXMLFormat(xmlName.ToLowerInvariant(), out int trimLength);
        var fpathin = Path.Combine(outDir, Path.GetFileNameWithoutExtension(xmlName[..^trimLength]));

        var doc = new XmlDocument();
        doc.LoadXml(StripSideFiles(fingerprint));
        return XmlMeta.GetData(doc, format, fpathin)
            ?? throw new InvalidOperationException($"Import returned no data (format {format}).");
    }

    /// <summary>
    /// Builds an entry for bytes produced by an import or Save(), named like the original so
    /// the exporter picks the same format. Resource data is unpacked from its RSC7 container.
    /// </summary>
    public static RpfFileEntry EntryFor(RpfFileEntry original, ref byte[] data)
    {
        RpfFileEntry entry;
        if (data.Length >= 16 && BitConverter.ToUInt32(data, 0) == 0x37435352) // "RSC7"
        {
            entry = RpfFile.CreateResourceFileEntry(ref data, 0);
            data = ResourceBuilder.Decompress(data);
        }
        else
        {
            entry = new RpfBinaryFileEntry { FileUncompressedSize = (uint)data.Length };
        }
        entry.Name = original.Name;
        entry.NameHash = original.NameHash;
        entry.ShortNameHash = original.ShortNameHash;
        entry.Path = original.Path;
        entry.File = original.File;
        // Older versions store NameLower separately; newer ones derive it from Name.
        typeof(RpfEntry).GetProperty(nameof(RpfEntry.NameLower))?.SetMethod?.Invoke(entry, [original.NameLower]);
        return entry;
    }

    /// <summary>
    /// Loads the file as its typed class and calls its Save(). Returns null when the type has no
    /// Save(), or when Save() returns null (e.g. YmtFile only saves RSC metas).
    /// </summary>
    public static byte[]? Save(GameFormat format, RpfFileEntry entry, byte[] data)
    {
        var save = format.FileType.GetMethod("Save", BindingFlags.Public | BindingFlags.Instance, Type.EmptyTypes);
        if (save == null || save.ReturnType != typeof(byte[]))
        {
            return null;
        }
        var getFile = typeof(RpfFile).GetMethod(nameof(RpfFile.GetFile), [typeof(RpfEntry), typeof(byte[])])!
            .MakeGenericMethod(format.FileType);
        try
        {
            var file = getFile.Invoke(null, [entry, data]) ?? throw new InvalidOperationException("Load returned null.");
            return (byte[]?)save.Invoke(file, null);
        }
        catch (TargetInvocationException ex) when (ex.InnerException != null)
        {
            throw ex.InnerException;
        }
    }

    private static string StripSideFiles(string fingerprint)
    {
        var i = fingerprint.IndexOf("\n<!-- side file: ", StringComparison.Ordinal);
        return i < 0 ? fingerprint : fingerprint[..i];
    }

    /// <summary>
    /// Describes the first line where two exports really differ, or returns null when they match.
    /// Hashed names print as whatever string JenkIndex holds for the hash, which depends on what was
    /// loaded before (and on collisions, e.g. "ch2_12b_25_lod" and "hi@hei_cs1_02_1" share a hash),
    /// so values that resolve to the same hash count as equal.
    /// </summary>
    public static string? Diff(string expected, string actual)
    {
        if (expected == actual)
        {
            return null;
        }
        var a = expected.Split('\n');
        var b = actual.Split('\n');
        int line = 0;
        while (line < a.Length && line < b.Length && LinesEquivalent(a[line], b[line]))
        {
            line++;
        }
        if (line == a.Length && line == b.Length)
        {
            return null;
        }
        static string Show(string[] lines, int i) => i < lines.Length ? Truncate(lines[i].TrimEnd('\r').Trim()) : "<end of file>";
        return $"line {line + 1} ({a.Length} vs {b.Length} lines): expected `{Show(a, line)}` but got `{Show(b, line)}`";
    }

    /// <summary>
    /// Like Diff, but also accepts the same lines in a different order. For comparing against another
    /// version only: some exports sort by printed name (e.g. AWC streams), so a different name winning
    /// a hash collision reorders them. Round trips within one version stay order-sensitive.
    /// </summary>
    public static string? DiffIgnoringOrder(string expected, string actual)
    {
        var diff = Diff(expected, actual);
        if (diff == null)
        {
            return null;
        }
        var a = expected.Split('\n').Select(CanonicalLine).Order(StringComparer.Ordinal);
        var b = actual.Split('\n').Select(CanonicalLine).Order(StringComparer.Ordinal);
        return a.SequenceEqual(b) ? null : diff;
    }

    /// <summary>
    /// A line with every token replaced by the hash it stands for, so hash-equivalent lines compare equal.
    /// Uses the exact hash of names (JenkIndex strings hash exactly to their key, see
    /// JenkIndex_strings_hash_to_their_key), keeping only the low 29 bits: AWC stream ids are 29 bit,
    /// and their names print as any string whose hash matches in those bits.
    /// </summary>
    private static string CanonicalLine(string line)
    {
        static string Hash(string t) => ((t.StartsWith("hash_", StringComparison.OrdinalIgnoreCase) ? HashCandidates(t).Single() : JenkHash.GenHash(t)) & 0x1FFFFFFF).ToString("X8");

        var tokens = Tokens(line);
        return string.Join(' ', tokens.Select(t => SplitExtension(t) is var (stem, ext) ? Hash(stem) + "." + ext : Hash(t)));
    }

    /// <summary>
    /// Splits "name.ext" (e.g. a side file named after a hashed stream) into name and extension.
    /// Returns null for anything else, such as numbers ("0.5") or names without an extension.
    /// </summary>
    private static (string Stem, string Ext)? SplitExtension(string token)
    {
        var dot = token.LastIndexOf('.');
        if (dot <= 0 || dot == token.Length - 1)
        {
            return null;
        }
        var ext = token[(dot + 1)..];
        return ext.All(char.IsAsciiLetter) ? (token[..dot], ext) : null;
    }

    private static bool TokensEquivalent(string a, string b)
    {
        if (a == b || HashCandidates(a).Overlaps(HashCandidates(b)))
        {
            return true;
        }
        return SplitExtension(a) is var (stemA, extA) && SplitExtension(b) is var (stemB, extB)
            && extA == extB && HashCandidates(stemA).Overlaps(HashCandidates(stemB));
    }

    private static readonly char[] TokenSeparators = [' ', '\t', '\r', '<', '>', '"', '=', '/', '\\'];

    // The text of a simple <Tag>text</Tag> element is one name even when it contains separators
    // (e.g. "dlc_xm_facility_enter/exit_fake_heli_group_map"), so it can match the same name printed as hash_XXXXXXXX.
    private static string[] Tokens(string line)
    {
        var m = SimpleElement().Match(line);
        return m.Success ? [m.Groups[1].Value, m.Groups[2].Value] : line.Split(TokenSeparators, StringSplitOptions.RemoveEmptyEntries);
    }

    [GeneratedRegex(@"^\s*<([\w:]+)>([^<]*)</\1>\s*$")]
    private static partial Regex SimpleElement();

    private static bool LinesEquivalent(string a, string b)
    {
        if (a == b)
        {
            return true;
        }
        var ta = Tokens(a);
        var tb = Tokens(b);
        if (ta.Length != tb.Length)
        {
            return false;
        }
        for (int i = 0; i < ta.Length; i++)
        {
            if (!TokensEquivalent(ta[i], tb[i]))
            {
                return false;
            }
        }
        return true;
    }

    /// <summary>The hashes a printed name could stand for: "hash_XXXXXXXX", or the string hashed as-is or lowercased.</summary>
    private static HashSet<uint> HashCandidates(string token)
    {
        if (token.StartsWith("hash_", StringComparison.OrdinalIgnoreCase)
            && uint.TryParse(token.AsSpan(5), System.Globalization.NumberStyles.HexNumber, null, out var h))
        {
            return [h];
        }
        return [JenkHash.GenHash(token), JenkHash.GenHash(token.ToLowerInvariant())];
    }

    public static string Describe(Exception ex)
    {
        var frame = ex.StackTrace?.Split('\n').FirstOrDefault()?.Trim();
        return Truncate($"{ex.GetType().Name}: {ex.Message}") + (frame != null ? $" ({frame})" : "");
    }

    private static string Truncate(string s) => s.Length <= 200 ? s : s[..200] + "...";
}
