using System.Numerics;
using System.Xml;
using CodeWalker.Cli;
using CodeWalker.Cli.Commands;
using CodeWalker.GameFiles;

namespace CodeWalker.Core.Tests;

/// <summary>cwparser to-xml and from-xml, and the bone matrices that aren't in the XML.</summary>
public sealed class XmlConversionTests : IDisposable
{
    private static readonly Vector3 Offset = new(0.25f, 0, 0);

    private readonly string folder = Directory.CreateTempSubdirectory("XmlConversionTests").FullName;

    public void Dispose() => Directory.Delete(folder, true);

    /// <summary>A model with the bones root > arm > hand, and root > leg.</summary>
    private static YdrFile CreateModel()
    {
        static string Bone(string name, int tag, int index, int parent, int sibling, float x) => $"""
            <Item>
              <Name>{name}</Name><Tag value="{tag}" /><Index value="{index}" /><ParentIndex value="{parent}" /><SiblingIndex value="{sibling}" />
              <Flags>RotX, RotY, RotZ</Flags>
              <Translation x="{x}" y="0" z="0" /><Rotation x="0" y="0" z="0" w="1" /><Scale x="1" y="1" z="1" />
              <TransformUnk x="0" y="4" z="-3" w="0" />
            </Item>
            """;
        var doc = new XmlDocument();
        doc.LoadXml($"""
            <Drawable>
              <Name>test</Name>
              <Skeleton>
                <Bones>{Bone("root", 0, 0, -1, -1, 0)}{Bone("arm", 1, 1, 0, 3, 1)}{Bone("hand", 2, 2, 1, -1, 2)}{Bone("leg", 3, 3, 0, -1, -1)}</Bones>
              </Skeleton>
            </Drawable>
            """);
        return XmlYdr.GetYdr(doc, "");
    }

    /// <summary>The same, with an offset in the inverted matrix of every bone.</summary>
    private static YdrFile CreateModelWithOffsets()
    {
        var ydr = CreateModel();
        var inverted = ydr.Drawable.Skeleton!.TransformationsInverted!;
        for (int i = 0; i < inverted.Length; i++) inverted[i].Translation += Offset;
        return ydr;
    }

    private static YdrFile Load(byte[] data)
    {
        var ydr = new YdrFile();
        ydr.Load(data);
        return ydr;
    }

    private static float[] InvertedX(YdrFile ydr) => ydr.Drawable.Skeleton!.TransformationsInverted!.Select(m => m.Translation.X).ToArray();

    [Fact]
    public void Matrices_are_built_from_the_bones_when_there_are_no_others()
        => Assert.Equal([0, -1, -3, 1], InvertedX(Load(CreateModel().Save())));

    [Fact]
    public void Saving_keeps_offsets_in_the_bone_matrices()
    {
        var first = Load(CreateModelWithOffsets().Save());
        var expected = first.Drawable.Skeleton!.TransformationsInverted;
        Assert.Equal([0.25f, -0.75f, -2.75f, 1.25f], InvertedX(first));

        var second = Load(first.Save());
        Assert.Equal(expected, second.Drawable.Skeleton!.TransformationsInverted);
        Assert.Equal(first.Drawable.Skeleton.Transformations, second.Drawable.Skeleton.Transformations);
    }

    [Fact]
    public void Saving_rebuilds_the_matrices_of_moved_bones_and_those_below_them()
    {
        var ydr = Load(CreateModelWithOffsets().Save());
        ydr.Drawable.Skeleton!.Bones!.Items[1].Translation = new Vector3(5, 0, 0);

        var saved = Load(ydr.Save());
        Assert.Equal([0.25f, -5, -7, 1.25f], InvertedX(saved));
        Assert.Equal([0, 5, 2, -1], saved.Drawable.Skeleton!.Transformations!.Select(m => m.Translation.X));
    }

    [Fact]
    public void A_clone_keeps_the_offsets_too()
    {
        var ydr = Load(CreateModelWithOffsets().Save());
        ydr.Drawable.Skeleton = ydr.Drawable.Skeleton!.Clone();
        Assert.Equal([0.25f, -0.75f, -2.75f, 1.25f], InvertedX(Load(ydr.Save())));
    }

    [Fact]
    public void Copying_matrices_skips_bones_that_moved_or_are_new()
    {
        var original = Load(CreateModelWithOffsets().Save());
        var model = CreateModel();
        var bones = model.Drawable.Skeleton!.Bones!.Items;
        bones[2].Translation = new Vector3(4, 0, 0);
        bones[3].Name = "tail";

        Assert.Equal(2, model.Drawable.Skeleton.CopyTransformations(original.Drawable.Skeleton!));
        Assert.Equal([0.25f, -0.75f, -5, 1], InvertedX(Load(model.Save())));
    }

    private string Write(string name, byte[] data)
    {
        var path = Path.Combine(folder, name);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllBytes(path, data);
        return path;
    }

    private static Task<int> ToXml(string path, string? output = null, bool overwrite = false)
        => new ToXmlCommand().ExecuteAsync(null!, new() { Paths = [path], Output = output, Overwrite = overwrite }, TestContext.Current.CancellationToken);

    private static Task<int> FromXml(string path, string? output = null, string? original = null, bool overwrite = false)
        => new FromXmlCommand().ExecuteAsync(null!, new() { Paths = [path], Output = output, Original = original, Overwrite = overwrite }, TestContext.Current.CancellationToken);

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task From_xml_takes_the_matrices_of_the_original(bool named)
    {
        var model = Write("in/test.ydr", CreateModelWithOffsets().Save());
        var xmlFolder = named ? Path.Combine(folder, "xml") : Path.GetDirectoryName(model)!;
        Assert.Equal(0, await ToXml(model, xmlFolder));

        var output = Path.Combine(folder, "out");
        Assert.Equal(0, await FromXml(Path.Combine(xmlFolder, "test.ydr.xml"), output, named ? model : null));
        Assert.Equal([0.25f, -0.75f, -2.75f, 1.25f], InvertedX(Load(File.ReadAllBytes(Path.Combine(output, "test.ydr")))));
    }

    [Fact]
    public async Task Folders_keep_their_structure_and_skip_other_files()
    {
        Write("in/a/test.ydr", CreateModel().Save());
        Write("in/b/c/test.ydr", CreateModel().Save());
        Write("in/b/escrowed.ydr", "FXAP and then encrypted data"u8.ToArray());
        Write("in/readme.txt", [1]);

        var xml = Path.Combine(folder, "xml");
        Assert.Equal(0, await ToXml(Path.Combine(folder, "in"), xml));
        Write("xml/handling.xml", "<x />"u8.ToArray());
        string[] Files(string path) => Directory.GetFiles(path, "*", SearchOption.AllDirectories).Select(f => Path.GetRelativePath(path, f).Replace('\\', '/')).Order(StringComparer.Ordinal).ToArray();
        Assert.Equal(["a/test.ydr.xml", "b/c/test.ydr.xml", "handling.xml"], Files(xml));

        var output = Path.Combine(folder, "out");
        Assert.Equal(0, await FromXml(xml, output));
        Assert.Equal(["a/test.ydr", "b/c/test.ydr"], Files(output));
    }

    [Fact]
    public async Task Textures_go_to_a_folder_and_back()
    {
        var pixels = new byte[32];
        new Random(1).NextBytes(pixels);
        var dict = new TextureDictionary();
        dict.BuildFromTextureList([new Texture
        {
            Name = "test", NameHash = JenkHash.GenHash("test"), Width = 8, Height = 8, Depth = 1, Levels = 1, Stride = 4,
            Format = TextureFormat.D3DFMT_DXT1, Data = new TextureData { FullData = pixels },
        }]);
        var ytd = Write("textures.ytd", ResourceBuilder.Build(dict, 13, true, false));

        Assert.Equal(0, await ToXml(ytd));
        Assert.True(File.Exists(Path.Combine(folder, "textures", "test.dds")));
        File.Delete(ytd);
        Assert.Equal(0, await FromXml(ytd + ".xml"));

        var result = new YtdFile();
        result.Load(File.ReadAllBytes(ytd));
        Assert.Equal(pixels, Assert.Single(result.TextureDict.Textures.DataItems!).Data.FullData);

        File.Delete(Path.Combine(folder, "textures", "test.dds"));
        Assert.Equal(1, await FromXml(ytd + ".xml", overwrite: true));
    }

    [Fact]
    public async Task Existing_files_are_only_replaced_with_overwrite()
    {
        var model = Write("test.ydr", CreateModel().Save());
        var xml = Write("test.ydr.xml", [1]);
        Assert.Equal(1, await ToXml(model));
        Assert.Equal([1], File.ReadAllBytes(xml));
        Assert.Equal(0, await ToXml(model, overwrite: true));

        File.WriteAllBytes(model, CreateModelWithOffsets().Save());
        var before = File.ReadAllBytes(model);
        Assert.Equal(1, await FromXml(xml));
        Assert.Equal(before, File.ReadAllBytes(model));
        Assert.Equal(0, await FromXml(xml, overwrite: true));
        Assert.Equal([0.25f, -0.75f, -2.75f, 1.25f], InvertedX(Load(File.ReadAllBytes(model))));
    }

    [Fact]
    public async Task Named_files_that_cant_be_converted_fail()
    {
        Assert.Equal(1, await ToXml(Write("escrowed.ydr", "FXAP and then encrypted data"u8.ToArray())));
        Assert.Equal(1, await ToXml(Write("readme.txt", [1])));
        Assert.Equal(1, await ToXml(Path.Combine(folder, "missing.ydr")));
        Assert.Equal(1, await FromXml(Write("handling.xml", "<x />"u8.ToArray())));
        Assert.Equal(1, await FromXml(folder));
    }

    [Theory]
    [InlineData("cw_test_props.ytyp.xml")]
    [InlineData("cw_test_arrays_pso.ymap.pso.xml")]
    public async Task Metadata_comes_back_the_same(string name)
    {
        var xml = Path.Combine(AppContext.BaseDirectory, "Fixtures", name);
        Assert.Equal(0, await FromXml(xml, folder));
        Assert.Equal(0, await ToXml(Path.Combine(folder, XmlConversion.GetGameFileName(name))));
        Assert.Null(RoundTrip.Diff(File.ReadAllText(xml).ReplaceLineEndings("\n").TrimEnd(), File.ReadAllText(Path.Combine(folder, name)).ReplaceLineEndings("\n").TrimEnd()));
    }
}
