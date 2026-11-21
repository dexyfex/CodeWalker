using CodeWalker.GameFiles;

namespace CodeWalker.Core.Tests;

/// <summary>
/// Tests that need no game install. Fixtures are hand-written files in canonical export form,
/// so importing one and exporting it again must reproduce it exactly.
/// </summary>
public class FixtureTests
{
    private static readonly string FixtureDir = Path.Combine(AppContext.BaseDirectory, "Fixtures");

    public static TheoryData<string> Fixtures => new(Directory.GetFiles(FixtureDir, "*.xml").Select(f => Path.GetFileName(f)));

    [Theory]
    [MemberData(nameof(Fixtures))]
    public void Import_then_export_reproduces_fixture(string fixture)
    {
        var xml = File.ReadAllText(Path.Combine(FixtureDir, fixture)).ReplaceLineEndings("\n");
        XmlMeta.GetXMLFormat(fixture.ToLowerInvariant(), out int trimLength);
        var original = new RpfBinaryFileEntry { Name = fixture[..^trimLength] };
        typeof(RpfEntry).GetProperty(nameof(RpfEntry.NameLower))?.SetMethod?.Invoke(original, [original.Name.ToLowerInvariant()]);

        var data = RoundTrip.Import(xml, fixture, FixtureDir);
        var entry = RoundTrip.EntryFor(original, ref data);
        var outDir = Path.Combine(Path.GetTempPath(), "codewalker-tests", Guid.NewGuid().ToString("N"));
        try
        {
            var exported = RoundTrip.Export(entry, data, outDir, out _).ReplaceLineEndings("\n");
            Assert.Null(RoundTrip.Diff(xml.TrimEnd(), exported.TrimEnd()));
        }
        finally
        {
            try { Directory.Delete(outDir, true); } catch (IOException) { }
        }
    }

    [Theory]
    [InlineData("adder", 0xB779A091)]
    [InlineData("zentorno", 0xAC5DF515)]
    public void JenkHash_matches_game_hashes(string text, uint expected)
    {
        Assert.Equal(expected, JenkHash.GenHash(text));
    }
}
