using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
using CodeWalker.GameFiles;

namespace CodeWalker.Core.Tests;

public class ArrayOfChars64Tests
{
    private static ArrayOfChars64 FromBytes(byte[] bytes)
    {
        var data = new byte[64];
        bytes.CopyTo(data, 0);
        return MetaTypes.ConvertData<ArrayOfChars64>(data);
    }

    [Fact]
    public void Is_64_bytes()
    {
        Assert.Equal(64, Marshal.SizeOf<ArrayOfChars64>());
        Assert.Equal(64, Unsafe.SizeOf<ArrayOfChars64>());
    }

    [Theory]
    [InlineData("")]
    [InlineData("a")]
    [InlineData("prop_bench_01a")]
    [InlineData("anim@amb@world_human_seat_wall@male@hands_by_sides@base")]
    public void ToString_returns_text_up_to_null_terminator(string text)
    {
        Assert.Equal(text, FromBytes(Encoding.ASCII.GetBytes(text)).ToString());
    }

    [Fact]
    public void ToString_ignores_bytes_after_null_terminator()
    {
        var bytes = Encoding.ASCII.GetBytes("first\0second");
        Assert.Equal("first", FromBytes(bytes).ToString());
    }

    [Fact]
    public void ToString_uses_all_64_bytes_when_unterminated()
    {
        var text = new string('x', 63) + "y";
        Assert.Equal(text, FromBytes(Encoding.ASCII.GetBytes(text)).ToString());
    }

    [Fact]
    public void ToString_maps_each_byte_to_one_char()
    {
        byte[] bytes = [0x41, 0x7F, 0x80, 0xE9, 0xFF];
        Assert.Equal("A\u007F\u0080éÿ", FromBytes(bytes).ToString());
    }

    [Fact]
    public void ToString_of_default_is_empty()
    {
        Assert.Equal("", default(ArrayOfChars64).ToString());
    }
}
