using System.IO.Compression;
using CodeWalker.GameFiles;

namespace CodeWalker.Core.Tests;

public class RpfCompressionTests
{
    // Empty and tiny inputs compress to just a few bytes; the larger ones run over several deflate blocks.
    public static TheoryData<string, int> Inputs => new()
    {
        { "zeros", 0 }, { "zeros", 1 }, { "zeros", 9 }, { "zeros", 10 }, { "zeros", 11 },
        { "text", 100 }, { "text", 64 * 1024 }, { "text", 3_000_000 },
        { "random", 1 }, { "random", 9 }, { "random", 100 }, { "random", 1_000_000 },
    };

    private static byte[] Data(string kind, int length)
    {
        var data = new byte[length];
        switch (kind)
        {
            case "text":
                for (int i = 0; i < length; i++)
                    data[i] = (byte)("<Item type=\"CEntityDef\">"[i % 24] + i / 997 % 3);
                break;
            case "random":
                new Random(length).NextBytes(data); // incompressible, so the output ends up larger than the input
                break;
        }
        return data;
    }

    private static byte[] Inflate(byte[] compressed)
    {
        using var ds = new DeflateStream(new MemoryStream(compressed), CompressionMode.Decompress);
        using var output = new MemoryStream();
        ds.CopyTo(output);
        return output.ToArray();
    }

    [Theory]
    [MemberData(nameof(Inputs))]
    public void CompressBytesIsRawDeflate(string kind, int length)
    {
        var data = Data(kind, length);
        var compressed = RpfFile.CompressBytes(data);

        Assert.Equal(data, Inflate(compressed));
    }

    [Theory]
    [MemberData(nameof(Inputs))]
    public void CompressBytesMatchesSmallestSizeDeflateStream(string kind, int length)
    {
        // what RPF archives were written with before, so rebuilt archives come out byte identical
        var data = Data(kind, length);
        var expected = new MemoryStream();
        using (var ds = new DeflateStream(expected, CompressionLevel.SmallestSize, leaveOpen: true))
            ds.Write(data);

        Assert.Equal(expected.ToArray(), RpfFile.CompressBytes(data));
    }

    [Theory]
    [MemberData(nameof(Inputs))]
    public void DecompressBytesRoundTrips(string kind, int length)
    {
        var data = Data(kind, length);
        var rpf = new RpfFile("test.rpf", "test.rpf", 0);

        Assert.Equal(data, rpf.DecompressBytes(RpfFile.CompressBytes(data)));
        Assert.Null(rpf.LastException);
    }

    [Theory]
    [MemberData(nameof(Inputs))]
    public void ResourceBuilderCompressMatchesCompressBytes(string kind, int length)
    {
        var data = Data(kind, length);

        Assert.Equal(RpfFile.CompressBytes(data), ResourceBuilder.Compress(data));
    }

    // The hint only sizes the first buffer: exact (decoded in place), too big, too small (grows), or none.
    [Theory]
    [MemberData(nameof(Inputs))]
    public void ResourceBuilderDecompressRoundTripsWithAnySizeHint(string kind, int length)
    {
        var data = Data(kind, length);
        var compressed = ResourceBuilder.Compress(data);

        foreach (var hint in new[] { 0, length, length + 1, length * 2 + 100, length / 2, 1, -1, int.MaxValue })
        {
            Assert.Equal(data, ResourceBuilder.Decompress(compressed, hint));
        }
    }

    [Fact]
    public void ResourceBuilderDecompressReturnsWhatTruncatedDataHolds()
    {
        // as DeflateStream did: no exception, just the part that could be decoded
        var data = Data("random", 100_000);
        var compressed = ResourceBuilder.Compress(data);

        var partial = ResourceBuilder.Decompress(compressed.AsSpan(0, compressed.Length / 2), data.Length);

        Assert.InRange(partial.Length, 1, data.Length - 1);
        Assert.Equal(data[..partial.Length], partial);
    }

    [Fact]
    public void ResourceBuilderDecompressThrowsForInvalidData()
    {
        Assert.Throws<InvalidDataException>(() => ResourceBuilder.Decompress([0xFF, 0xFF, 0xFF, 0xFF]));
    }

    [Fact]
    public void DecompressBytesReturnsNullForInvalidData()
    {
        var rpf = new RpfFile("test.rpf", "test.rpf", 0);

        Assert.Null(rpf.DecompressBytes([0xFF, 0xFF, 0xFF, 0xFF]));
        Assert.Equal("Could not decompress.", rpf.LastError);
    }
}
