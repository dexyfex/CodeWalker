using System.Buffers.Binary;
using System.Numerics;
using System.Text;
using CodeWalker.GameFiles;

namespace CodeWalker.Core.Tests;

public class DataReaderTests
{
    // Strings around and past the 256 byte read-ahead chunk, so strings spanning several chunks get exercised.
    public static TheoryData<int> Lengths => new() { 0, 1, 255, 256, 257, 511, 512, 1000, 5000 };

    private static byte[] Strings(params string[] values)
    {
        var ms = new MemoryStream();
        foreach (var value in values)
        {
            ms.Write(Encoding.Latin1.GetBytes(value));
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
        var reader = new DataReader(new MemoryStream(Encoding.Latin1.GetBytes(Text(300))));
        Assert.Throws<EndOfStreamException>(() => reader.ReadString());
    }

    [Fact]
    public void ResourceReaderEndsStringAtStreamEnd()
    {
        var system = Strings("first", Text(300));
        var data = system.Concat(Encoding.Latin1.GetBytes("graphics")).ToArray();
        var reader = new ResourceDataReader(system.Length, data.Length - system.Length, data);

        Assert.Equal("first", reader.ReadString());
        Assert.Equal(0x50000000 + 6, reader.Position);
        Assert.Equal(Text(300), reader.ReadString());
        Assert.Equal("graphics", reader.ReadStringAt(0x60000000)); // unterminated, ends at the stream end
        Assert.Equal(0x50000000 + system.Length, reader.Position);
    }

    private static DataReader Floats(Endianess endianess, int count)
    {
        var data = new byte[count * 4];
        for (int i = 0; i < count; i++)
        {
            var bits = BitConverter.SingleToUInt32Bits(i + 1.5f);
            if (endianess == Endianess.BigEndian)
                BinaryPrimitives.WriteUInt32BigEndian(data.AsSpan(i * 4), bits);
            else
                BinaryPrimitives.WriteUInt32LittleEndian(data.AsSpan(i * 4), bits);
        }
        return new DataReader(new MemoryStream(data), endianess);
    }

    [Theory]
    [InlineData(Endianess.LittleEndian)]
    [InlineData(Endianess.BigEndian)]
    public void ReadsVectors(Endianess endianess)
    {
        var reader = Floats(endianess, 7);

        Assert.Equal(new Vector3(1.5f, 2.5f, 3.5f), reader.ReadVector3());
        Assert.Equal(new Vector4(4.5f, 5.5f, 6.5f, 7.5f), reader.ReadVector4());
        Assert.Equal(28, reader.Position);
    }

    [Theory]
    [InlineData(Endianess.LittleEndian)]
    [InlineData(Endianess.BigEndian)]
    public void ReadsMatrixColumnByColumn(Endianess endianess)
    {
        var expected = new Matrix4x4
        {
            M11 = 1.5f, M21 = 2.5f, M31 = 3.5f, M41 = 4.5f,
            M12 = 5.5f, M22 = 6.5f, M32 = 7.5f, M42 = 8.5f,
            M13 = 9.5f, M23 = 10.5f, M33 = 11.5f, M43 = 12.5f,
            M14 = 13.5f, M24 = 14.5f, M34 = 15.5f, M44 = 16.5f,
        };

        Assert.Equal(expected, Floats(endianess, 16).ReadMatrix());
    }

    private sealed class UnseekableStream(byte[] data) : MemoryStream(data)
    {
        public override bool CanSeek => false;
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
    }
}
