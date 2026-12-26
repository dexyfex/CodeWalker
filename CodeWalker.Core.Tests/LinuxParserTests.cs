using System.Numerics;
using CodeWalker.GameFiles;
using CodeWalkerLinuxParser;
using CodeWalkerLinuxParser.Commands;
using CodeWalker.Utils;

namespace CodeWalker.Core.Tests;

public sealed class LinuxParserTests : IDisposable
{
    private readonly string folder = Directory.CreateTempSubdirectory("LinuxParserTests").FullName;

    public void Dispose() => Directory.Delete(folder, true);

    [Theory]
    [InlineData("n")]
    [InlineData("")]
    [InlineData(null)] // no input, such as when run from a script
    public async Task Fix_invalid_leaves_files_alone_unless_confirmed(string? answer)
    {
        File.WriteAllText(Path.Combine(folder, ".fxap"), "");
        // Not a valid ybn: going on to fix it would throw.
        var ybn = Path.Combine(folder, "test.ybn");
        var content = "not a ybn"u8.ToArray();
        File.WriteAllBytes(ybn, content);

        var stdin = Console.In;
        Console.SetIn(new StringReader(answer is null ? "" : answer + "\n"));
        try
        {
            await FixInvalid.FixInvalidAssets(folder, ybnOnly: true);
        }
        finally
        {
            Console.SetIn(stdin);
        }

        Assert.Equal(content, File.ReadAllBytes(ybn));
    }

    [Fact]
    public async Task Pack_files_skips_escrowed_files_and_packs_the_rest()
    {
        // Files are only looked at when there is a folder with their name.
        var escrowed = "FXAP and then encrypted data"u8.ToArray();
        foreach (var name in new[] { "escrowed.ytd", "escrowed.yft" })
        {
            File.WriteAllBytes(Path.Combine(folder, name), escrowed);
        }
        Directory.CreateDirectory(Path.Combine(folder, "escrowed"));

        var ytdPath = Path.Combine(folder, "textures.ytd");
        var dict = new TextureDictionary();
        dict.BuildFromTextureList([CreateTexture(1)]);
        File.WriteAllBytes(ytdPath, ResourceBuilder.Build(dict, 13, true, false));
        var replacement = CreateTexture(2);
        Directory.CreateDirectory(Path.Combine(folder, "textures"));
        File.WriteAllBytes(Path.Combine(folder, "textures", "test.dds"), DDSIO.GetDDSFile(replacement));

        var result = await new PackFilesCommand().ExecuteAsync(null!, new PackFilesCommand.Settings { Path = folder }, CancellationToken.None);

        Assert.Equal(0, result);
        var ytd = new YtdFile();
        RpfFile.LoadResourceFile(ytd, File.ReadAllBytes(ytdPath), 13);
        Assert.Equal(replacement.Data.FullData, Assert.Single(ytd.TextureDict.Textures.DataItems!).Data.FullData);
        Assert.Equal(escrowed, File.ReadAllBytes(Path.Combine(folder, "escrowed.ytd")));
        Assert.Equal(escrowed, File.ReadAllBytes(Path.Combine(folder, "escrowed.yft")));
    }

    /// <summary>A flat 20x20 grid of triangles, with a valid BVH.</summary>
    private static BoundBVH CreateBounds()
    {
        const int size = 20;
        var bounds = new BoundBVH
        {
            Margin = 0.005f,
            Vertices = Enumerable.Range(0, (size + 1) * (size + 1)).Select(i => new Vector3(i % (size + 1), i / (size + 1), 0)).ToArray(),
            PolygonMaterialIndices = new byte[size * size * 2],
        };
        var polygons = new List<BoundPolygon>();
        for (int i = 0; i < size * size; i++)
        {
            var corner = i / size * (size + 1) + i % size;
            polygons.Add(new BoundPolygonTriangle { vertIndex1 = corner, vertIndex2 = corner + 1, vertIndex3 = corner + size + 1 });
            polygons.Add(new BoundPolygonTriangle { vertIndex1 = corner + 1, vertIndex2 = corner + size + 2, vertIndex3 = corner + size + 1 });
        }
        for (int i = 0; i < polygons.Count; i++)
        {
            polygons[i].Owner = bounds;
            polygons[i].Index = i;
        }
        bounds.Polygons = [.. polygons];
        bounds.BuildBVH();
        return bounds;
    }

    private static BoundsCheckResult Check(BoundBVH bounds) => BoundsCheck.Check(new YbnFile { Bounds = bounds });

    [Fact]
    public void Check_bounds_accepts_a_rebuilt_BVH()
    {
        var bounds = CreateBounds();
        var expected = new BoundsCheckResult(Bounds: 1, Broken: 0, LargestGap: 0, TooManyPolygons: 0, Cost: 1);
        Assert.Equal(expected, Check(bounds) with { Cost = 1 });
        Assert.InRange(Check(bounds).Cost, 1, 1.05);

        bounds.Transform = Matrix4x4.CreateTranslation(100, 0, 0); // Isn't part of the BVH.
        Assert.Equal(expected, Check(bounds) with { Cost = 1 });
    }

    [Fact]
    public void Check_bounds_finds_polygons_outside_the_BVH()
    {
        var bounds = CreateBounds();
        bounds.Vertices[^1] += new Vector3(0, 0, 1.5f);
        var result = Check(bounds);
        Assert.Equal(1, result.Broken);
        Assert.Equal(1.5f, result.LargestGap, 0.01f);

        bounds = CreateBounds();
        var nodes = bounds.BVH!.Nodes!.data_items;
        nodes[Array.FindIndex(nodes, n => n.ItemCount > 1)].ItemCount--;
        Assert.Equal(float.PositiveInfinity, Check(bounds).LargestGap);

        bounds.BVH = null;
        result = Check(bounds);
        Assert.Equal((1, float.PositiveInfinity), (result.Broken, result.LargestGap));
    }

    [Fact]
    public void Check_bounds_finds_slow_BVHs()
    {
        // Every leaf as large as the whole BVH: valid, but nothing gets skipped.
        var bounds = CreateBounds();
        var nodes = bounds.BVH!.Nodes!.data_items;
        for (int i = 0; i < nodes.Length; i++)
        {
            nodes[i].Min = nodes[0].Min;
            nodes[i].Max = nodes[0].Max;
        }
        var result = Check(bounds);
        Assert.Equal(0, result.Broken);
        Assert.True(result.Cost > 10, $"cost is {result.Cost}");
    }

    [Fact]
    public void Check_bounds_reports_too_many_polygons()
    {
        var bounds = CreateBounds();
        bounds.Polygons = [.. Enumerable.Repeat(bounds.Polygons[0], 32768)];
        Assert.Equal((0, 1), (Check(bounds).Broken, Check(bounds).TooManyPolygons));
    }

    private static Texture CreateTexture(int seed)
    {
        var data = new byte[32]; // DXT1: 2x2 blocks
        new Random(seed).NextBytes(data);
        return new Texture
        {
            Name = "test",
            NameHash = JenkHash.GenHash("test"),
            Width = 8,
            Height = 8,
            Depth = 1,
            Levels = 1,
            Stride = 4,
            Format = TextureFormat.D3DFMT_DXT1,
            Data = new TextureData { FullData = data },
        };
    }
}
