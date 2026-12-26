using BCnEncoder.Decoder;
using BCnEncoder.Shared;
using CodeWalker.GameFiles;
using CodeWalker.Utils;

namespace CodeWalker.Core.Tests;

public class BC7DecoderTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    [InlineData(7)]
    public void Random_blocks_match_reference_decoder(int mode)
    {
        const int blockCount = 4096;
        var rng = new Random(1234 + mode);
        var data = new byte[blockCount * 16];
        rng.NextBytes(data);
        for (int i = 0; i < blockCount; i++)
        {
            // Force the mode: bit `mode` set, the bits below it clear.
            ref byte b = ref data[i * 16];
            b = (byte)((b & (0xFE << mode)) | (1 << mode));
        }

        // 64 x 256 pixels: one block per 16 bytes.
        const int width = 64, height = 256;
        var expected = new BcDecoder().DecodeRaw(data, width, height, CompressionFormat.Bc7);
        var actual = BC7Decoder.Decompress(data, width, height);

        for (int i = 0; i < expected.Length; i++)
        {
            var e = expected[i];
            var a = (actual[i * 4], actual[i * 4 + 1], actual[i * 4 + 2], actual[i * 4 + 3]);
            Assert.True(a == (e.r, e.g, e.b, e.a), $"pixel {i}: expected {(e.r, e.g, e.b, e.a)}, got {a}");
        }
    }

    [Theory]
    [InlineData(TextureFormat.D3DFMT_ATI1, CompressionFormat.Bc4, 8)]
    [InlineData(TextureFormat.D3DFMT_ATI2, CompressionFormat.Bc5, 16)]
    [InlineData(TextureFormat.D3DFMT_BC7, CompressionFormat.Bc7, 16)]
    public void GetPixels_matches_reference_decoder_channels(TextureFormat format, CompressionFormat bcFormat, int blockSize)
    {
        const int width = 64, height = 64;
        var rng = new Random(99);
        var data = new byte[(width / 4) * (height / 4) * blockSize];
        rng.NextBytes(data);
        if (bcFormat == CompressionFormat.Bc7)
        {
            // BCnEncoder decodes the reserved mode as magenta rather than the spec's transparent black.
            for (int i = 0; i < data.Length; i += 16)
                data[i] |= 1;
        }

        var tex = new Texture { Format = format, Width = width, Height = height, Levels = 1, Data = new TextureData { FullData = data } };
        var bgra = DDSIO.GetPixels(tex, 0);
        var expected = new BcDecoder().DecodeRaw(data, width, height, bcFormat);

        // The BC4/BC5 decoders truncate when interpolating where BCnEncoder rounds, so allow them to be 1 off.
        int tolerance = bcFormat == CompressionFormat.Bc7 ? 0 : 1;
        for (int i = 0; i < expected.Length; i++)
        {
            var e = expected[i];
            Assert.InRange(bgra[i * 4 + 2], e.r - tolerance, e.r + tolerance);
            if (bcFormat != CompressionFormat.Bc4)
                Assert.InRange(bgra[i * 4 + 1], e.g - tolerance, e.g + tolerance);
            if (bcFormat == CompressionFormat.Bc7)
            {
                Assert.Equal(e.b, bgra[i * 4]);
                Assert.Equal(e.a, bgra[i * 4 + 3]);
            }
        }
    }

    [Fact]
    public void Reserved_mode_decodes_to_transparent_black()
    {
        var block = new byte[16];
        block[1] = 0xFF;
        var px = BC7Decoder.Decompress(block, 4, 4);
        Assert.All(px, b => Assert.Equal(0, b));
    }

    [Fact]
    public void Edge_blocks_are_clipped_to_image_size()
    {
        var rng = new Random(42);
        var data = new byte[4 * 16];
        rng.NextBytes(data);

        var full = BC7Decoder.Decompress(data, 8, 8);
        var clipped = BC7Decoder.Decompress(data, 6, 5);

        for (int y = 0; y < 5; y++)
        {
            for (int x = 0; x < 6; x++)
            {
                Assert.Equal(full.AsSpan((y * 8 + x) * 4, 4).ToArray(), clipped.AsSpan((y * 6 + x) * 4, 4).ToArray());
            }
        }
    }
}
