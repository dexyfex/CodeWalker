using CodeWalker.GameFiles;
using CodeWalker.Utils;

namespace CodeWalker.Core.Tests;

/// <summary>
/// Texture data has to be read up to and including the smallest mips. Those never go below 1 pixel, or one block for
/// block compressed formats, so quartering the size per level comes up short on full mip chains.
/// </summary>
public class TextureMipSizeTests
{
    // format, width, height, levels, bytes in the mip chain (written out, so they don't depend on the code under test)
    public static TheoryData<TextureFormat, int, int, int, int> Chains => new()
    {
        { TextureFormat.D3DFMT_DXT1, 512, 512, 10, 174776 },
        { TextureFormat.D3DFMT_DXT5, 512, 512, 10, 349552 },
        { TextureFormat.D3DFMT_DXT5, 512, 512, 8, 349520 },    // stops at 4x4, where quartering is exact
        { TextureFormat.D3DFMT_DXT5, 512, 512, 1, 262144 },
        { TextureFormat.D3DFMT_DXT3, 8, 8, 4, 112 },
        { TextureFormat.D3DFMT_ATI1, 8, 8, 4, 56 },
        { TextureFormat.D3DFMT_ATI2, 8, 8, 4, 112 },
        { TextureFormat.D3DFMT_BC7, 16, 4, 5, 144 },           // 4 + 2 + 1 + 1 + 1 blocks
        { TextureFormat.D3DFMT_DXT1, 4, 64, 7, 264 },          // 16 + 8 + 4 + 2 + 1 + 1 + 1 blocks
        { TextureFormat.D3DFMT_A8R8G8B8, 8, 8, 4, 340 },
        { TextureFormat.D3DFMT_A8R8G8B8, 8, 2, 4, 92 },        // 16 + 4 + 2 + 1 pixels
        { TextureFormat.D3DFMT_L8, 2, 16, 5, 47 },             // 32 + 8 + 4 + 2 + 1 pixels
    };

    [Theory]
    [MemberData(nameof(Chains))]
    public void Saved_texture_loads_with_every_mip(TextureFormat format, int width, int height, int levels, int size)
    {
        var texture = CreateTexture(format, width, height, levels, size);

        var loaded = SaveAndLoad(texture);

        Assert.Equal(texture.Data.FullData, loaded.Data.FullData);
    }

    [Theory]
    [MemberData(nameof(Chains))]
    public void Exported_dds_of_a_loaded_texture_has_every_mip(TextureFormat format, int width, int height, int levels, int size)
    {
        var texture = CreateTexture(format, width, height, levels, size);

        var dds = DDSIO.GetDDSFile(SaveAndLoad(texture));

        Assert.True(dds.Length > size);
        Assert.Equal(texture.Data.FullData, dds[^size..]);
        var imported = DDSIO.GetTexture(dds);
        Assert.Equal(levels, imported.Levels);
        Assert.Equal(texture.Data.FullData, imported.Data.FullData);
    }

    [Theory]
    [MemberData(nameof(Chains))]
    public void Enhanced_data_size_counts_every_mip(TextureFormat format, int width, int height, int levels, int size)
    {
        Assert.Equal(size, CreateTexture(format, width, height, levels, size).CalcDataSize());
    }

    /// <summary>As script_rt_dials_race in vehicles_sup1_interior.ytd: DXT1 with the stride of a 32 bit format.</summary>
    [Fact]
    public void Texture_with_a_bigger_stride_than_its_format_needs_keeps_all_its_data()
    {
        var texture = CreateTexture(TextureFormat.D3DFMT_DXT1, 64, 32, 1, 256 * 32);
        texture.Stride = 256;

        var loaded = SaveAndLoad(texture);

        Assert.Equal(texture.Data.FullData, loaded.Data.FullData);
    }

    /// <summary>Files saved while the size was calculated too small can end before the last mip does.</summary>
    [Fact]
    public void Texture_data_cut_off_by_the_end_of_the_resource_loads_padded_with_zeros()
    {
        var stored = new byte[100];
        new Random(1).NextBytes(stored);
        var reader = new ResourceDataReader(new MemoryStream(), new MemoryStream(stored)) { Position = 0x60000000 };

        var data = new TextureData();
        data.Read(reader, 112);

        Assert.Equal([.. stored, .. new byte[12]], data.FullData);
    }

    private static Texture CreateTexture(TextureFormat format, int width, int height, int levels, int size)
    {
        var data = new byte[size];
        new Random(size).NextBytes(data);
        var texture = new Texture
        {
            Name = "test",
            NameHash = JenkHash.GenHash("test"),
            Width = (ushort)width,
            Height = (ushort)height,
            Depth = 1,
            Levels = (byte)levels,
            Format = format,
            Data = new TextureData { FullData = data },
        };
        DDSIO.DXTex.ComputePitch(DDSIO.GetDXGIFormat(format), width, height, out _, out var slicePitch, 0);
        texture.Stride = (ushort)(slicePitch / height); // as DDSIO.GetTexture sets it
        return texture;
    }

    private static Texture SaveAndLoad(Texture texture)
    {
        var dict = new TextureDictionary();
        dict.BuildFromTextureList([texture]);
        var ytd = new YtdFile();
        RpfFile.LoadResourceFile(ytd, ResourceBuilder.Build(dict, 13, true, false), 13);
        return Assert.Single(ytd.TextureDict.Textures.DataItems!);
    }
}
