using System.Text;
using CodeWalker.GameFiles;

namespace CodeWalker.Core.Tests;

public class JenkIndexTests
{
    /// <summary>
    /// Port of FiveM's HashString (code/client/shared/Utils.h in citizenfx/fivem), which its GET_HASH_KEY
    /// native uses on both the server and the client's Lua fast path. It lowercases A-Z only and hashes
    /// the UTF-8 bytes as (signed) chars, so it only agrees with CodeWalker on ASCII text.
    /// </summary>
    private static uint FiveMHashString(string text)
    {
        uint hash = 0;
        foreach (var b in Encoding.UTF8.GetBytes(text))
        {
            var ch = (sbyte)b;
            hash += (uint)(ch >= 'A' && ch <= 'Z' ? ch - 'A' + 'a' : ch);
            hash += hash << 10;
            hash ^= hash >> 6;
        }
        hash += hash << 3;
        hash ^= hash >> 11;
        hash += hash << 15;
        return hash;
    }

    /// <summary>The JenkIndex is global, so tests that add to it use text nothing else will index.</summary>
    private static string Unique(string text) => $"{text}_{Guid.NewGuid():N}";

    public static TheoryData<string> AsciiTexts =>
    [
        "",
        "a",
        "adder",
        "ADDER",
        "WEAPON_PISTOL",
        "prop_bench_01a",
        "Prop_Bench_01A",
        "A_SYNC_1",
        @"x64\levels\gta5\_citye\downtown_01\dt1_03_build_lod_slod2_Children",
        "anim@amb@world_human_seat_wall@male@hands_by_sides@base",
        "[]{}^`~!#$%&*()-+=|;:'\",.<>/? \t",
        new string('X', 300),
    ];

    [Theory]
    [InlineData("adder", 0xB779A091u)]
    [InlineData("WEAPON_PISTOL", 0x1B06D571u)]
    [InlineData("mp_m_freemode_01", 0x705E61F2u)]
    public void FiveM_reference_gives_known_game_hashes(string text, uint expected)
    {
        Assert.Equal(expected, FiveMHashString(text));
    }

    [Theory]
    [MemberData(nameof(AsciiTexts))]
    public void GenHashLower_matches_FiveM_GET_HASH_KEY(string text)
    {
        Assert.Equal(FiveMHashString(text), JenkHash.GenHashLower(text));
    }

    [Theory]
    [MemberData(nameof(AsciiTexts))]
    public void EnsureLower_stores_lowercase_text_under_FiveM_hash(string text)
    {
        text = Unique(text);
        var hash = FiveMHashString(text);

        Assert.False(JenkIndex.EnsureLower(text));

        var stored = JenkIndex.TryGetString(hash);
        Assert.Equal(text.ToLowerInvariant(), stored);
        // XML export prints the stored text and import hashes it as-is, so it must hash back the same.
        Assert.Equal(hash, JenkHash.GenHash(stored));
    }

    [Theory]
    [MemberData(nameof(AsciiTexts))]
    public void EnsureLower_span_overload_stores_the_same(string text)
    {
        text = Unique(text);
        var hash = FiveMHashString(text);

        Assert.False(JenkIndex.EnsureLower(text.AsSpan()));

        Assert.Equal(text.ToLowerInvariant(), JenkIndex.TryGetString(hash));
    }

    [Theory]
    [InlineData("already_lower")]
    [InlineData("Mixed_Case")]
    public void EnsureLower_returns_whether_text_was_already_indexed(string text)
    {
        text = Unique(text);

        Assert.False(JenkIndex.EnsureLower(text));
        Assert.True(JenkIndex.EnsureLower(text));
        Assert.True(JenkIndex.EnsureLower(text.ToUpperInvariant().AsSpan()));
    }

    [Fact]
    public void EnsureLower_ignores_empty_text()
    {
        Assert.True(JenkIndex.EnsureLower(""));
        Assert.True(JenkIndex.EnsureLower(ReadOnlySpan<char>.Empty));
    }

    [Theory]
    [InlineData("CW_Test_ÉCOLE_End", "cw_test_École_end")]
    [InlineData("ÄBC", "Äbc")]
    [InlineData("ABC_ñ_DEF_Ω_GHI", "abc_ñ_def_Ω_ghi")]
    public void EnsureLower_lowercases_only_ascii_around_non_ascii_chars(string text, string expected)
    {
        // Chars after a non-ASCII char must still be copied and lowercased.
        var suffix = $"_{Guid.NewGuid():N}";
        text += suffix;
        expected += suffix;

        Assert.False(JenkIndex.EnsureLower(text));

        var hash = JenkHash.GenHashLower(text);
        Assert.Equal(expected, JenkIndex.TryGetString(hash));
        Assert.Equal(hash, JenkHash.GenHash(expected));
    }

    [Fact]
    public void EnsureLower_handles_non_ascii_text_longer_than_the_stack_buffer()
    {
        var text = Unique(new string('A', 200) + "É" + new string('B', 200));

        Assert.False(JenkIndex.EnsureLower(text));

        Assert.Equal(new string('a', 200) + "É" + text[201..].ToLowerInvariant(),
            JenkIndex.TryGetString(JenkHash.GenHashLower(text)));
    }
}
