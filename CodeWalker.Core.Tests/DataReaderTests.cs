using System.Text;
using CodeWalker.GameFiles;

namespace CodeWalker.Core.Tests;

public class DataReaderTests
{
    // Strings around and past the 256 byte read-ahead chunk, so the pooled buffer growth gets exercised.
    public static TheoryData<int> Lengths => new() { 0, 1, 255, 256, 257, 511, 512, 1000, 5000 };

    private static byte[] Strings(params string[] values)
    {
        var ms = new MemoryStream();
        foreach (var value in values)
        {
            ms.Write(Encoding.UTF8.GetBytes(value));
            ms.WriteByte(0);
        }
        return ms.ToArray();
    }

    private static string Text(int length) => string.Create(length, 0, (span, _) =>
    {
        for (int i = 0; i < span.Length; i++)
            span[i] = (char)('a' + i % 26);
    });

    [Theory]
    [MemberData(nameof(Lengths))]
    public void ReadsConsecutiveStrings(int length)
    {
        var first = Text(length);
        var data = Strings(first, "second", "ünïcødé");
        var reader = new DataReader(new MemoryStream(data), Endianess.BigEndian); // strings ignore endianess

        Assert.Equal(first, reader.ReadString());
        Assert.Equal(length + 1, reader.Position);
        Assert.Equal("second", reader.ReadString());
        Assert.Equal("ünïcødé", reader.ReadString());
        Assert.Equal(data.Length, reader.Position);
    }

    [Theory]
    [MemberData(nameof(Lengths))]
    public void ReadsFromUnseekableStream(int length)
    {
        var first = Text(length);
        var reader = new DataReader(new UnseekableStream(Strings(first, "second")));

        Assert.Equal(first, reader.ReadString());
        Assert.Equal("second", reader.ReadString());
    }

    [Fact]
    public void ThrowsWhenUnterminated()
    {
        var reader = new DataReader(new MemoryStream(Encoding.UTF8.GetBytes(Text(300))));
        Assert.Throws<EndOfStreamException>(() => reader.ReadString());
    }

    [Fact]
    public void ResourceReaderEndsStringAtStreamEnd()
    {
        var system = Strings("first", Text(300));
        var data = system.Concat(Encoding.UTF8.GetBytes("graphics")).ToArray();
        var reader = new ResourceDataReader(system.Length, data.Length - system.Length, data);

        Assert.Equal("first", reader.ReadString());
        Assert.Equal(0x50000000 + 6, reader.Position);
        Assert.Equal(Text(300), reader.ReadString());
        Assert.Equal("graphics", reader.ReadStringAt(0x60000000)); // unterminated, ends at the stream end
        Assert.Equal(0x50000000 + system.Length, reader.Position);
    }

    private sealed class UnseekableStream(byte[] data) : MemoryStream(data)
    {
        public override bool CanSeek => false;
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
    }
}
