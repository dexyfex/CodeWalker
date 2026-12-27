using CodeWalker.GameFiles;

namespace CodeWalker.Core.Tests;

/// <summary>
/// Tests <see cref="GameFileCache.ContentThreadProc"/> on a small RPF made here, so no game install is needed.
/// </summary>
public sealed class ContentThreadProcTests : IDisposable
{
    private readonly bool originalIsGen9 = RpfManager.IsGen9; //statics that other tests rely on
    private readonly GameFileCache? originalInstance = GameFileCache.Instance;
    private readonly string dir = Directory.CreateTempSubdirectory("codewalker-tests").FullName;
    private readonly List<string> statuses = [];
    private readonly RpfFile rpf;
    private readonly GameFileCache cache;

    public ContentThreadProcTests()
    {
        rpf = RpfFile.CreateNew(dir, "test.rpf");
        cache = new GameFileCache(64 * 1024 * 1024, 60, dir, false, "", false, "", statuses.Add);
        cache.Init([]);
        statuses.Clear();
    }

    public void Dispose()
    {
        RpfManager.IsGen9 = originalIsGen9;
        GameFileCache.Instance = originalInstance;
        Directory.Delete(dir, true);
    }

    private RpfFileEntry AddEntry(string name, byte[] data) => RpfFile.CreateFile(rpf.Root!, name, data);

    private static byte[] YtdData() => XmlYtd.GetYtd("<TextureDictionary />").Save();

    private YtdFile Enqueue(RpfFileEntry entry)
    {
        var ytd = new YtdFile(entry);
        cache.TryLoadEnqueue(ytd);
        return ytd;
    }

    private static void AssertNotQueued(GameFile file) => Assert.False(file.LoadQueued);

    public static TheoryData<GameFileType> Types =>
    [
        GameFileType.Ydr, GameFileType.Ydd, GameFileType.Ytd, GameFileType.Yft, GameFileType.Ybn,
        GameFileType.Ycd, GameFileType.Yed, GameFileType.Ynv, GameFileType.Yld,
    ];

    [Theory]
    [MemberData(nameof(Types))]
    public void Loads_each_resource_type(GameFileType type)
    {
        (byte[] Data, Func<RpfFileEntry, GameFile> Create, Func<GameFile, object?> Content) format = type switch
        {
            GameFileType.Ydr => (XmlYdr.GetYdr("<Drawable />").Save(), e => new YdrFile(e), f => ((YdrFile)f).Drawable),
            GameFileType.Ydd => (XmlYdd.GetYdd("<DrawableDictionary />").Save(), e => new YddFile(e), f => ((YddFile)f).DrawableDict),
            GameFileType.Ytd => (YtdData(), e => new YtdFile(e), f => ((YtdFile)f).TextureDict),
            GameFileType.Yft => (XmlYft.GetYft("<Fragment />").Save(), e => new YftFile(e), f => ((YftFile)f).Fragment),
            GameFileType.Ybn => (XmlYbn.GetYbn("<BoundsFile><Bounds type=\"Sphere\" /></BoundsFile>").Save(), e => new YbnFile(e), f => ((YbnFile)f).Bounds),
            GameFileType.Ycd => (XmlYcd.GetYcd("<ClipDictionary />").Save(), e => new YcdFile(e), f => ((YcdFile)f).ClipDictionary),
            GameFileType.Yed => (XmlYed.GetYed("<ExpressionDictionary />").Save(), e => new YedFile(e), f => ((YedFile)f).ExpressionDictionary),
            GameFileType.Ynv => (XmlYnv.GetYnv("<NavMesh />").Save(), e => new YnvFile(e), f => ((YnvFile)f).Nav),
            GameFileType.Yld => (XmlYld.GetYld("<ClothDictionary />").Save(), e => new YldFile(e), f => ((YldFile)f).ClothDictionary),
            _ => throw new ArgumentOutOfRangeException(nameof(type)),
        };
        var name = "test." + type.ToString().ToLowerInvariant();
        var file = format.Create(AddEntry(name, format.Data));
        cache.TryLoadEnqueue(file);
        Assert.True(file.LoadQueued);

        Assert.False(cache.ContentThreadProc());

        Assert.True(file.Loaded);
        Assert.NotNull(format.Content(file));
        Assert.Equal(0, cache.QueueLength);
        Assert.Equal([$"Loaded {name}"], statuses);
        AssertNotQueued(file);
    }

    [Fact]
    public void Loading_a_ymap_links_its_entities_to_their_archetypes()
    {
        const string fixture = "cw_test_map.ymap.xml";
        var fixtureDir = Path.Combine(AppContext.BaseDirectory, "Fixtures");
        var data = RoundTrip.Import(File.ReadAllText(Path.Combine(fixtureDir, fixture)), fixture, fixtureDir);
        var archetype = new Archetype { Hash = JenkHash.GenHash("cw_test_crate_01") };
        cache.AddProjectArchetype(archetype);
        var ymap = new YmapFile(AddEntry("cw_test_map.ymap", data));
        cache.TryLoadEnqueue(ymap);

        Assert.False(cache.ContentThreadProc());

        Assert.True(ymap.Loaded);
        Assert.Equal(2, ymap.AllEntities!.Length);
        Assert.Same(archetype, ymap.AllEntities[0].Archetype);
        Assert.Null(ymap.AllEntities[1].Archetype); //cw_test_post_01 isn't known to the cache
    }

    [Fact]
    public void Does_nothing_when_the_queue_is_empty()
    {
        Assert.False(cache.ContentThreadProc());
        Assert.Empty(statuses);
    }

    [Theory]
    [InlineData(GameFileCache.MaxItemsPerLoop - 1, false)]
    [InlineData(GameFileCache.MaxItemsPerLoop, true)]
    [InlineData(GameFileCache.MaxItemsPerLoop + 2, true)]
    public void Loads_at_most_MaxItemsPerLoop_files_per_call_in_order(int count, bool pending)
    {
        var entry = AddEntry("test.ytd", YtdData());
        var files = Enumerable.Range(0, count).Select(_ => Enqueue(entry)).ToList();

        Assert.Equal(pending, cache.ContentThreadProc());

        Assert.All(files.Take(GameFileCache.MaxItemsPerLoop), f => Assert.True(f.Loaded));
        Assert.All(files.Skip(GameFileCache.MaxItemsPerLoop), f => Assert.False(f.Loaded));

        Assert.False(cache.ContentThreadProc());
        Assert.All(files, f => Assert.True(f.Loaded));
    }

    [Fact]
    public void A_file_is_queued_only_once_until_it_was_processed()
    {
        var file = Enqueue(AddEntry("test.ytd", YtdData()));
        cache.TryLoadEnqueue(file);

        Assert.Equal(1, cache.QueueLength);
    }

    [Fact]
    public void Already_loaded_files_are_dropped_without_counting_towards_the_limit()
    {
        var entry = AddEntry("test.ytd", YtdData());
        var loaded = Enumerable.Range(0, GameFileCache.MaxItemsPerLoop).Select(_ => Enqueue(entry)).ToList();
        loaded.ForEach(f => f.Loaded = true); //loaded some other way after being queued
        var last = Enqueue(entry);

        Assert.False(cache.ContentThreadProc());

        Assert.All(loaded, f => Assert.Null(f.TextureDict));
        Assert.True(last.Loaded);
        Assert.Single(statuses);
    }

    [Fact]
    public void A_file_that_could_not_be_read_loads_when_requested_again()
    {
        var file = Enqueue(AddEntry("test.ytd", YtdData()));
        var goodSize = file.RpfFileEntry!.FileSize;
        file.RpfFileEntry.FileSize = 0; //so there is nothing to extract

        Assert.False(cache.ContentThreadProc());

        Assert.False(file.Loaded);
        Assert.StartsWith("Error loading ", Assert.Single(statuses));
        AssertNotQueued(file);

        file.RpfFileEntry.FileSize = goodSize;
        cache.TryLoadEnqueue(file);
        Assert.False(cache.ContentThreadProc());
        Assert.True(file.Loaded);
    }

    [Fact]
    public void A_file_without_an_entry_is_not_loaded()
    {
        var resource = new YtdFile();
        var ymap = new YmapFile();
        cache.TryLoadEnqueue(resource);
        cache.TryLoadEnqueue(ymap);

        Assert.False(cache.ContentThreadProc());

        Assert.False(resource.Loaded);
        Assert.False(ymap.Loaded);
        Assert.Equal(2, statuses.Count);
        Assert.All(statuses, s => Assert.StartsWith("Error loading ", s));
    }

    [Fact]
    public void A_type_that_is_not_streamed_is_not_loaded()
    {
        var file = new YtypFile();
        cache.TryLoadEnqueue(file);

        Assert.False(cache.ContentThreadProc());

        Assert.False(file.Loaded);
        Assert.StartsWith("Error loading ", Assert.Single(statuses));
        AssertNotQueued(file);
    }

    [Fact]
    public void An_exception_while_loading_does_not_stop_the_queue()
    {
        var broken = Enqueue(AddEntry("broken.ytd", new byte[64])); //no RSC7 header, so it isn't a resource
        var good = Enqueue(AddEntry("good.ytd", YtdData()));

#if DEBUG
        Assert.ThrowsAny<Exception>(() => cache.ContentThreadProc()); //debug builds let it through to the debugger
#endif
        Assert.False(cache.ContentThreadProc());

        Assert.False(broken.Loaded);
        AssertNotQueued(broken);
        Assert.True(good.Loaded);
        Assert.Equal(["Loaded good.ytd"], statuses);
    }
}

public class ContentThreadProcGameDataTests
{
    [Fact, Trait("Category", "GameData")]
    public void Loads_real_game_files()
    {
        var data = GameData.Require(); //first, as it also sets RpfManager.IsGen9
        var settings = TestSettings.Current;
        var originalInstance = GameFileCache.Instance;
        try
        {
            var cache = new GameFileCache(64 * 1024 * 1024, 60, settings.GtaPath!, settings.IsEnhanced, "", false, "", _ => { });
            cache.Init([]); //the files are queued directly, so it doesn't have to index the game
            var ydr = new YdrFile(data.Sample(GameFormats.Get("ydr"), 1, 0).Single());
            var ytd = new YtdFile(data.Sample(GameFormats.Get("ytd"), 1, 0).Single());
            cache.TryLoadEnqueue(ydr);
            cache.TryLoadEnqueue(ytd);

            Assert.False(cache.ContentThreadProc());

            Assert.True(ydr.Loaded);
            Assert.NotNull(ydr.Drawable);
            Assert.True(ytd.Loaded);
            Assert.NotNull(ytd.TextureDict);
        }
        finally
        {
            GameFileCache.Instance = originalInstance;
        }
    }
}
