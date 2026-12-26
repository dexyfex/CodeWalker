using BCnEncoder.Decoder;
using BCnEncoder.Encoder;
using BCnEncoder.Shared;
using CodeWalker.GameFiles;
using CodeWalker.Utils;

namespace CodeWalker.Core.Tests;

/// <summary>
/// End to end: encode an image to a DDS with BCnEncoder.Net, import it with DDSIO.GetTexture, decode it with
/// DDSIO.GetPixels (what the texture viewers show), and check the result lines up with the source image.
/// </summary>
public class TextureCodecTests
{
    private const int Size = 128;

    public enum Channels { Rgb, Rgba, Rg }

    [Theory]
    [InlineData(CompressionFormat.Bc1, TextureFormat.D3DFMT_DXT1, Channels.Rgb, false)]
    [InlineData(CompressionFormat.Bc1, TextureFormat.D3DFMT_DXT1, Channels.Rgb, true)]
    [InlineData(CompressionFormat.Bc3, TextureFormat.D3DFMT_DXT5, Channels.Rgba, false)]
    [InlineData(CompressionFormat.Bc3, TextureFormat.D3DFMT_DXT5, Channels.Rgba, true)]
    [InlineData(CompressionFormat.Bc5, TextureFormat.D3DFMT_ATI2, Channels.Rg, false)]
    [InlineData(CompressionFormat.Bc5, TextureFormat.D3DFMT_ATI2, Channels.Rg, true)]
    [InlineData(CompressionFormat.Bc7, TextureFormat.D3DFMT_BC7, Channels.Rgba, true)]
    public void Encode_import_decode_lines_up_with_source(CompressionFormat bcFormat, TextureFormat expectedFormat, Channels channels, bool preferDx10Header)
    {
        var source = CreateSourceImage();

        var encoder = new BcEncoder();
        encoder.OutputOptions.Format = bcFormat;
        encoder.OutputOptions.Quality = CompressionQuality.Balanced;
        encoder.OutputOptions.GenerateMipMaps = true;
        encoder.OutputOptions.DdsPreferDxt10Header = preferDx10Header;
        var dds = encoder.EncodeToDds(source, Size, Size, PixelFormat.Rgba32);
        byte[] ddsBytes;
        using (var ms = new MemoryStream())
        {
            dds.Write(ms);
            ddsBytes = ms.ToArray();
        }

        var tex = DDSIO.GetTexture(ddsBytes);
        Assert.NotNull(tex);
        Assert.Equal(expectedFormat, tex.Format);
        Assert.Equal(Size, tex.Width);
        Assert.Equal(Size, tex.Height);
        Assert.True(tex.Levels > 1, "expected mipmaps");

        // Mip 0 against the source image: lossy, so compare by error. The limits sit a little above what each
        // format measures; a swapped or missing channel gives errors of 60+.
        var (meanLimit, maxLimit) = bcFormat switch
        {
            CompressionFormat.Bc5 => (0.5, 2),  // 8-bit endpoints per channel
            CompressionFormat.Bc7 => (3.0, 20),
            _ => (5.0, 32),                     // BC1/BC3 color is RGB565
        };
        var bgra = DDSIO.GetPixels(tex, 0);
        Assert.Equal(Size * Size * 4, bgra.Length);
        var output = TestContext.Current.TestOutputHelper;
        foreach (int c in ChannelIndices(channels))
        {
            ChannelError(source, bgra, c, out double mean, out int max);
            output?.WriteLine($"{"RGBA"[c]}: mean abs error {mean:F2}, max {max}");
            Assert.True(mean < meanLimit, $"channel {"RGBA"[c]}: mean abs error {mean:F2}");
            Assert.True(max <= maxLimit, $"channel {"RGBA"[c]}: max abs error {max}");
        }

        // Every mip against BCnEncoder's own decode of the same data: checks CodeWalker finds each mip in the file.
        var reference = new BcDecoder().DecodeAllMipMaps(dds);
        // CodeWalker's DXT/BC4/BC5 decoders truncate when interpolating where BCnEncoder rounds, so allow 1 off there.
        int tolerance = bcFormat == CompressionFormat.Bc7 ? 0 : 1;
        int levels = Math.Min(tex.Levels, reference.Length);
        for (int mip = 0; mip < levels; mip++)
        {
            var mipPx = DDSIO.GetPixels(tex, mip);
            var refPx = reference[mip];
            Assert.Equal(refPx.Length * 4, mipPx.Length);
            for (int i = 0; i < refPx.Length; i++)
            {
                var e = refPx[i];
                var expected = new[] { e.r, e.g, e.b, e.a };
                foreach (int c in ChannelIndices(channels))
                {
                    int actual = mipPx[i * 4 + BgraOffset(c)];
                    Assert.True(Math.Abs(actual - expected[c]) <= tolerance, $"mip {mip} pixel {i} channel {"RGBA"[c]}: expected {expected[c]}, got {actual}");
                }
            }
        }

        // Exporting the texture again should give back DDS data CodeWalker reads the same way.
        var reimported = DDSIO.GetTexture(DDSIO.GetDDSFile(tex));
        Assert.Equal(tex.Format, reimported.Format);
        Assert.Equal(tex.Levels, reimported.Levels);
        Assert.Equal(bgra, DDSIO.GetPixels(reimported, 0));
    }

    private static IEnumerable<int> ChannelIndices(Channels channels) => channels switch
    {
        Channels.Rg => [0, 1],
        Channels.Rgb => [0, 1, 2],
        _ => [0, 1, 2, 3],
    };

    // GetPixels returns BGRA.
    private static int BgraOffset(int rgbaChannel) => rgbaChannel switch { 0 => 2, 2 => 0, _ => rgbaChannel };

    private static void ChannelError(byte[] rgba, byte[] bgra, int channel, out double mean, out int max)
    {
        long sum = 0;
        max = 0;
        int count = rgba.Length / 4;
        for (int i = 0; i < count; i++)
        {
            int d = Math.Abs(rgba[i * 4 + channel] - bgra[i * 4 + BgraOffset(channel)]);
            sum += d;
            max = Math.Max(max, d);
        }
        mean = (double)sum / count;
    }

    /// <summary>
    /// Smooth, different content per channel, so swapped or missing channels show up as large errors.
    /// </summary>
    private static byte[] CreateSourceImage()
    {
        var px = new byte[Size * Size * 4];
        for (int y = 0; y < Size; y++)
        {
            for (int x = 0; x < Size; x++)
            {
                int i = (y * Size + x) * 4;
                double dx = x - Size / 2.0, dy = y - Size / 2.0;
                px[i] = (byte)(x * 255 / (Size - 1));
                px[i + 1] = (byte)(y * 255 / (Size - 1));
                px[i + 2] = (byte)(128 + 100 * Math.Sin(x * 0.1) * Math.Cos(y * 0.07));
                px[i + 3] = (byte)Math.Clamp(255 - Math.Sqrt(dx * dx + dy * dy) * 3, 0, 255);
            }
        }
        return px;
    }
}
