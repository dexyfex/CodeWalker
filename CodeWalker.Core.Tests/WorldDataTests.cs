using System.Numerics;
using System.Text;
using CodeWalker.GameFiles;
using CodeWalker.World;

namespace CodeWalker.Core.Tests;

/// <summary>
/// Tests the world data read from single game files (timecycles, heightmaps, trains...), both from small files in
/// an RPF made here and with those files missing, so no game install is needed.
/// </summary>
public sealed class WorldDataTests : IDisposable
{
    private readonly bool originalIsGen9 = RpfManager.IsGen9; //statics that other tests rely on
    private readonly GameFileCache? originalInstance = GameFileCache.Instance;
    private readonly string dir = Directory.CreateTempSubdirectory("codewalker-tests").FullName;

    public void Dispose()
    {
        RpfManager.IsGen9 = originalIsGen9;
        GameFileCache.Instance = originalInstance;
        Directory.Delete(dir, true);
    }

    private GameFileCache NewCache() => new(64 * 1024 * 1024, 60, dir, false, "", false, "", _ => { });

    /// <summary>A cache of a common.rpf with only the given files, by their path in it.</summary>
    private GameFileCache CacheWith(params (string Path, byte[] Data)[] files)
    {
        var rpf = RpfFile.CreateNew(dir, "common.rpf");
        foreach (var (path, data) in files)
        {
            var parts = path.Split('\\');
            var folder = rpf.Root!;
            foreach (var name in parts[..^1])
            {
                folder = folder.Directories.FirstOrDefault(d => d.Name == name) ?? RpfFile.CreateDirectory(folder, name);
            }
            RpfFile.CreateFile(folder, parts[^1], data);
        }
        var cache = NewCache();
        cache.Init([rpf]);
        cache.EnableDlc = false; //Init turns it on, but these read the base game's files
        return cache;
    }

    private GameFileCache CacheWith(string path, string text) => CacheWith((path, Encoding.UTF8.GetBytes(text)));

    [Fact]
    public void RpfMan_throws_until_the_cache_is_initialised()
    {
        var cache = NewCache();
        Assert.Throws<InvalidOperationException>(() => cache.RpfMan);

        cache.Init([]);

        Assert.NotNull(cache.RpfMan);
    }

    [Fact]
    public void Timecycle_reads_samples_and_regions()
    {
        var timecycle = new Timecycle();
        timecycle.Init(CacheWith(@"data\levels\gta5\time.xml", """
            <time>
              <suninfo sun_roll="1.5" sun_yaw="2" />
              <sample name="midnight" hour="0" duration="1" uw_tc_mod="underwater" />
              <sample hour="12" duration="2" />
              <region name="urban" />
              <region />
            </time>
            """));

        Assert.True(timecycle.Inited);
        Assert.Equal(1.5f, timecycle.sun_roll);
        Assert.Equal(0f, timecycle.moon_roll); //there is no mooninfo
        Assert.Equal(["midnight", null], timecycle.Samples.Select(s => s.name));
        Assert.Equal(["underwater", null], timecycle.Samples.Select(s => s.uw_tc_mod));
        Assert.Equal(["urban", ""], timecycle.Regions);
    }

    [Fact]
    public void Timecycle_reports_a_missing_file()
    {
        var timecycle = new Timecycle();

        var ex = Assert.Throws<InvalidDataException>(() => timecycle.Init(CacheWith()));

        Assert.Contains("time.xml", ex.Message);
        Assert.False(timecycle.Inited);
    }

    [Fact]
    public void Timecycle_mods_load_from_the_files_that_exist()
    {
        var cache = CacheWith(@"data\timecycle\timecycle_mods_1.xml", """
            <timecycle_modifier_data version="1">
              <!-- not a modifier -->
              <modifier name="Test_Mod" numMods="1" userFlags="2"><!-- not a value --><light_dir_mult>0.5 1</light_dir_mult></modifier>
            </timecycle_modifier_data>
            """);
        var mods = new TimecycleMods();
        mods.Init(cache);

        var mod = Assert.Single(mods.Dict).Value;
        Assert.Equal(JenkHash.GenHash("test_mod"), mod.nameHash);
        Assert.Equal(2, mod.userFlags);
        var value = Assert.Single(mod.Values);
        Assert.Same(value, mod.Dict["light_dir_mult"]);
        Assert.Equal((0.5f, 1f), (value.value1, value.value2));
        Assert.Same(mods.Dict, cache.TimeCycleModsDict);
    }

    [Fact]
    public void Timecycle_mod_without_a_name_is_reported()
    {
        var cache = CacheWith(@"data\timecycle\timecycle_mods_1.xml", "<data><modifier numMods=\"0\" /></data>");

        Assert.Throws<InvalidDataException>(() => new TimecycleMods().Init(cache));
    }

    [Fact]
    public void Timecycle_mods_skip_dlc_rpfs_without_entries()
    {
        var cache = CacheWith();
        cache.EnableDlc = true;
        var dlcPath = Path.Combine(dir, "dlc.rpf");
        File.WriteAllBytes(dlcPath, []);
        cache.DlcActiveRpfs = [new RpfFile(dlcPath, "dlc.rpf")]; //not scanned
        Assert.Null(cache.DlcActiveRpfs[0].AllEntries);

        var mods = new TimecycleMods();
        mods.Init(cache);

        Assert.Empty(mods.Dict);
    }

    [Fact]
    public void Heightmaps_build_vertices()
    {
        var file = new HeightmapFile
        {
            Width = 2, Height = 2, BBMin = Vector3.Zero, BBMax = new Vector3(10, 10, 255),
            MaxHeights = [10, 20, 30, 40], MinHeights = [1, 2, 3, 4],
        };
        var heightmaps = new Heightmaps();
        heightmaps.Init(CacheWith((@"data\levels\gta5\heightmap.dat", file.Save())));

        Assert.True(heightmaps.Inited);
        Assert.Single(heightmaps.HeightmapFiles);
        Assert.Equal(12, heightmaps.GetTriangleVertices()!.Length); //one min and one max quad
        Assert.Equal([1f, 10f, 2f, 20f, 3f, 30f, 4f, 40f], heightmaps.GetNodePositions()!.Select(p => p.Z));
        Assert.Null(heightmaps.GetPathVertices());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Heightmaps_skip_missing_files(bool dlc)
    {
        var cache = CacheWith();
        cache.EnableDlc = dlc;
        var heightmaps = new Heightmaps();
        heightmaps.Init(cache);

        Assert.True(heightmaps.Inited);
        Assert.Empty(heightmaps.HeightmapFiles);
        Assert.Null(heightmaps.GetTriangleVertices());
        Assert.Null(heightmaps.GetNodePositions());
    }

    [Fact]
    public void Watermaps_skip_a_missing_file()
    {
        var watermaps = new Watermaps();
        watermaps.Init(CacheWith());

        Assert.True(watermaps.Inited);
        Assert.Empty(watermaps.WatermapFiles);
        Assert.Null(watermaps.GetTriangleVertices());
        Assert.Null(watermaps.GetNodePositions());
        Assert.Null(watermaps.GetPathVertices());
    }

    [Fact]
    public void Watermaps_build_a_quad_per_pool()
    {
        var watermaps = new Watermaps();
        watermaps.WatermapFiles.Add(new WatermapFile
        {
            Pools = [new WatermapFile.WaterPool { Position = new Vector3(1, 2, 3), Size = new Vector3(1, 1, 0) }],
        });
        watermaps.BuildVertices();

        Assert.Equal(6, watermaps.GetTriangleVertices()!.Length);
        Assert.All(watermaps.GetTriangleVertices()!, v => Assert.Equal(3f, v.Position.Z));
    }

    [Fact]
    public void Pop_zones_group_boxes_and_skip_malformed_lines()
    {
        var zones = new PopZones();
        zones.Init(CacheWith(@"data\levels\gta5\popzone.ipl", """
            zone
            A1, 0, 0, 0, 1, 1, 1, CWTESTA, 0

            A2, 2, 2, 0, 3, 3, 1, CWTESTA, 0
            too, short
            B1, 4, 4, 0, 5, 5, 1, CWTESTB, 7
            end
            C1, 4, 4, 0, 5, 5, 1, CWTESTC, 0
            """));

        Assert.True(zones.Inited);
        Assert.Equal(["CWTESTA", "CWTESTB"], zones.Groups.Keys.Order());
        Assert.Equal("CWTESTA", zones.Groups["CWTESTA"].NameLabel);
        Assert.Equal(["A1", "A2"], zones.Groups["CWTESTA"].Boxes.Select(b => b.ID));
        Assert.Equal(7f, Assert.Single(zones.Groups["CWTESTB"].Boxes).UnkVal);
        Assert.Equal(3 * 6, zones.GetTriangleVertices()!.Length);
    }

    [Fact]
    public void Pop_zones_are_empty_without_the_file()
    {
        var zones = new PopZones();
        zones.Init(CacheWith());

        Assert.True(zones.Inited);
        Assert.Empty(zones.Groups);
        Assert.Null(zones.GetTriangleVertices());
    }

    private const string TracksXml = @"data\levels\gta5\traintracks.xml";

    [Fact]
    public void Trains_load_tracks_and_link_their_nodes()
    {
        var trains = new Trains();
        trains.Init(CacheWith(
            (TracksXml, Encoding.UTF8.GetBytes("""<train_tracks><train_track filename="common.rpf\data\levels\gta5\track1.dat" speed="8" /></train_tracks>""")),
            (@"data\levels\gta5\track1.dat", "3\r\n0 0 0 0\r\n10 0 0 1\r\n20 0 0 2\r\n"u8.ToArray())));

        var track = Assert.Single(trains.TrainTracks);
        Assert.Equal("track1.dat", track.Name);
        Assert.Null(track.trainConfigName);
        Assert.Equal(8f, track.speed);
        Assert.Equal((3, 2), (track.NodeCount, track.StationCount));
        AssertLinked(track, 3);
        Assert.Equal(3, track.GetNodePositions()!.Length);
        Assert.Equal(4, track.GetPathVertices()!.Length);
    }

    [Fact]
    public void Trains_report_a_missing_tracks_file()
    {
        var trains = new Trains();

        var ex = Assert.Throws<InvalidDataException>(() => trains.Init(CacheWith()));

        Assert.Contains("traintracks.xml", ex.Message);
        Assert.False(trains.Inited);
    }

    [Fact]
    public void Train_track_without_a_filename_is_reported()
    {
        Assert.Throws<InvalidDataException>(() => new Trains().Init(CacheWith(TracksXml, "<train_tracks><train_track /></train_tracks>")));
    }

    [Fact]
    public void New_train_track_can_be_edited_and_saved()
    {
        var track = new TrainTrack();
        Assert.Equal(0, track.StationCount);
        Assert.Equal("0", Encoding.UTF8.GetString(track.Save()).Trim());

        var first = track.AddNode();
        var last = track.AddNode();
        last.Position = new Vector3(20, 0, 0);
        var middle = track.AddNode(first);
        middle.Position = new Vector3(10, 0, 0);
        AssertLinked(track, 3);
        Assert.Equal([first, middle, last], track.Nodes);

        track.UpdateBvhForNode(middle); //before BuildVertices has made any node positions
        Assert.Null(track.NodePositions);

        track.BuildVertices();
        middle.Position = new Vector3(12, 0, 0);
        track.UpdateBvhForNode(middle);
        Assert.Equal(12f, track.NodePositions![1].X);

        Assert.True(track.RemoveNode(middle));
        AssertLinked(track, 2);
        Assert.False(track.RemoveNode(middle));

        var reloaded = new TrainTrack();
        reloaded.Load(Encoding.UTF8.GetBytes(Encoding.UTF8.GetString(track.Save()).ReplaceLineEndings("\r\n")));
        Assert.Equal(track.Nodes.Select(n => n.Position), reloaded.Nodes.Select(n => n.Position));
    }

    [Fact]
    public void Empty_train_track_file_has_no_nodes()
    {
        var track = new TrainTrack();
        track.Load([]);

        Assert.True(track.Loaded);
        Assert.Empty(track.Nodes);
        Assert.Null(track.GetNodePositions());
    }

    private static void AssertLinked(TrainTrack track, int count)
    {
        Assert.Equal(count, track.Nodes.Count);
        for (int i = 0; i < count; i++)
        {
            var node = track.Nodes[i];
            Assert.Equal(i, node.Index);
            Assert.Same(track, node.Track);
            Assert.Same(i > 0 ? track.Nodes[i - 1] : null, node.Links[0]);
            Assert.Same(i < count - 1 ? track.Nodes[i + 1] : null, node.Links[1]);
        }
    }
}
