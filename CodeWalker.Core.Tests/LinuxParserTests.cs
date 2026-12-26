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
