using System.Numerics;
using System.Text;
using System.Xml;
using CodeWalker.GameFiles;
using CodeWalkerLinuxParser;

namespace CodeWalker.Core.Tests;

/// <summary>
/// What the file types and XML helpers do when a part of their data is missing.
/// </summary>
public class NullHandlingTests
{
    private static XmlDocument Xml(string xml)
    {
        var doc = new XmlDocument();
        doc.LoadXml(xml);
        return doc;
    }

    // Text and comments have no Attributes collection at all, unlike an element without attributes.
    public static TheoryData<XmlNode?> NodesWithoutAttributes()
    {
        var doc = Xml("<a><!-- comment -->text<b /></a>");
        return new(null, doc.DocumentElement!.ChildNodes[0], doc.DocumentElement.ChildNodes[1], doc.DocumentElement.ChildNodes[2]);
    }

    [Theory]
    [MemberData(nameof(NodesWithoutAttributes), DisableDiscoveryEnumeration = true)]
    public void Attributes_of_nodes_without_any_are_default(XmlNode? node)
    {
        Assert.Null(CodeWalker.Xml.GetStringAttribute(node, "x"));
        Assert.False(CodeWalker.Xml.GetBoolAttribute(node, "x"));
        Assert.Equal(0, CodeWalker.Xml.GetIntAttribute(node, "x"));
        Assert.Equal(0u, CodeWalker.Xml.GetUIntAttribute(node, "x"));
        Assert.Equal(0ul, CodeWalker.Xml.GetULongAttribute(node, "x"));
        Assert.Equal(0f, CodeWalker.Xml.GetFloatAttribute(node, "x"));
    }

    [Theory]
    [MemberData(nameof(NodesWithoutAttributes), DisableDiscoveryEnumeration = true)]
    public void Missing_children_are_default(XmlNode? node)
    {
        Assert.Null(CodeWalker.Xml.GetChildInnerText(node, "x"));
        Assert.False(CodeWalker.Xml.GetChildBoolInnerText(node, "x"));
        Assert.Equal(0, CodeWalker.Xml.GetChildIntInnerText(node, "x"));
        Assert.Equal(0f, CodeWalker.Xml.GetChildFloatInnerText(node, "x"));
        Assert.Equal(default, CodeWalker.Xml.GetChildEnumInnerText<DayOfWeek>(node, "x"));
        Assert.False(CodeWalker.Xml.GetChildBoolAttribute(node, "x"));
        Assert.Equal(0, CodeWalker.Xml.GetChildIntAttribute(node, "x"));
        Assert.Equal(0u, CodeWalker.Xml.GetChildUIntAttribute(node, "x"));
        Assert.Equal(0ul, CodeWalker.Xml.GetChildULongAttribute(node, "x"));
        Assert.Equal(0f, CodeWalker.Xml.GetChildFloatAttribute(node, "x"));
        Assert.Equal(node == null ? "" : null, CodeWalker.Xml.GetChildStringAttribute(node, "x"));
    }

    [Fact]
    public void Missing_arrays_are_empty_or_null()
    {
        var node = Xml("<a><empty /><full>1 2</full></a>").DocumentElement!;

        Assert.Empty(CodeWalker.Xml.GetRawByteArray(null));
        Assert.Empty(CodeWalker.Xml.GetRawUshortArray(null));
        Assert.Empty(CodeWalker.Xml.GetRawUintArray(null));
        Assert.Empty(CodeWalker.Xml.GetRawIntArray(null));
        Assert.Empty(CodeWalker.Xml.GetRawFloatArray(null));
        Assert.Empty(CodeWalker.Xml.GetRawVector2Array(null));
        Assert.Empty(CodeWalker.Xml.GetRawVector3Array(null));
        Assert.Empty(CodeWalker.Xml.GetRawVector4Array(null));
        Assert.Equal(Matrix4x4.Identity, CodeWalker.Xml.GetMatrix(null));
        foreach (var name in new[] { "missing", "empty" })
        {
            Assert.Null(CodeWalker.Xml.GetChildRawByteArrayNullable(node, name));
            Assert.Null(CodeWalker.Xml.GetChildRawUshortArrayNullable(node, name));
            Assert.Null(CodeWalker.Xml.GetChildRawUintArrayNullable(node, name));
            Assert.Null(CodeWalker.Xml.GetChildRawIntArrayNullable(node, name));
            Assert.Null(CodeWalker.Xml.GetChildRawFloatArrayNullable(node, name));
            Assert.Null(CodeWalker.Xml.GetChildRawVector3ArrayNullable(node, name));
            Assert.Null(CodeWalker.Xml.GetChildRawVector4ArrayNullable(node, name));
        }
        Assert.Equal([1, 2], CodeWalker.Xml.GetChildRawIntArrayNullable(node, "full")!);
        Assert.Null(CodeWalker.Xml.GetChild(node, "missing"));
    }

    [Fact]
    public void Dlc_setup_reads_its_changesets()
    {
        var setup = new DlcSetupFile();
        Assert.Empty(setup.contentChangeSetGroups);

        setup.Load(Xml("""
            <SSetupData>
              <deviceName>dlc_test</deviceName>
              <order value="5" />
              <contentChangeSetGroups>
                <Item><NameHash>GROUP_STARTUP</NameHash><ContentChangeSets><Item>TEST_AUTOGEN</Item></ContentChangeSets></Item>
              </contentChangeSetGroups>
            </SSetupData>
            """));

        Assert.Equal("dlc_test", setup.deviceName);
        Assert.Null(setup.datFile);
        Assert.Equal(5, setup.order);
        var group = Assert.Single(setup.contentChangeSetGroups);
        Assert.Equal("GROUP_STARTUP (1 changesets)", group.ToString());
        Assert.Equal(["TEST_AUTOGEN"], group.ContentChangeSets);
        Assert.Contains("1 groups", setup.ToString());
    }

    [Fact]
    public void Dlc_setup_reports_an_empty_document()
    {
        Assert.Throws<InvalidDataException>(() => new DlcSetupFile().Load(new XmlDocument()));
    }

    [Fact]
    public void Gtxd_meta_reads_complete_relationships()
    {
        var gtxd = new GtxdFile();
        Assert.Null(gtxd.TxdRelationships);
        var entry = new RpfBinaryFileEntry { Name = "gtxd.meta" };
        typeof(RpfEntry).GetProperty(nameof(RpfEntry.NameLower))?.SetMethod?.Invoke(entry, ["gtxd.meta"]);

        gtxd.Load(Encoding.UTF8.GetBytes("""
            <CMapParentTxds><txdRelationships>
              <Item><parent>p1</parent><child>c1</child></Item>
              <item><parent>p2</parent><child>c2</child></item>
              <Item><parent>p3</parent></Item>
              <Item><parent>other</parent><child>c1</child></Item>
            </txdRelationships></CMapParentTxds>
            """), entry);

        Assert.True(gtxd.Loaded);
        Assert.Null(gtxd.Rbf);
        Assert.Equal(new Dictionary<string, string> { ["c1"] = "p1", ["c2"] = "p2" }, gtxd.TxdRelationships);
    }

    [Fact]
    public void Saving_a_file_without_content_is_reported()
    {
        Assert.Throws<InvalidOperationException>(() => new YwrFile().Save());
        Assert.Throws<InvalidOperationException>(() => new YvrFile().Save());
        Assert.Throws<InvalidOperationException>(() => new YldFile().Save());
        Assert.Throws<InvalidOperationException>(() => new YedFile().Save());
        Assert.Throws<InvalidOperationException>(() => new YfdFile().Save());
        Assert.Throws<InvalidOperationException>(() => new YtdFile().Save());
    }

    [Fact]
    public void Exporting_a_missing_file_gives_only_the_header()
    {
        string[] exports = [YwrXml.GetXml(null), YvrXml.GetXml(null), YldXml.GetXml(null), YedXml.GetXml(null), YfdXml.GetXml(null), YtdXml.GetXml(null)];

        Assert.All(exports, xml => Assert.Equal(MetaXmlBase.XmlHeader, xml.Trim()));
    }

    [Fact]
    public void Importing_an_empty_yfd_document_is_reported()
    {
        Assert.Throws<ArgumentException>(() => XmlYfd.GetYfd(new XmlDocument()));
    }

    [Fact]
    public void Empty_dictionaries_survive_a_save()
    {
        var yld = RpfFile.GetResourceFile<YldFile>(XmlYld.GetYld("<ClothDictionary />").Save());
        Assert.NotNull(yld.ClothDictionary);
        Assert.Empty(yld.Dict!);

        Assert.Empty(new YedFile().ExprMap);
        var yed = RpfFile.GetResourceFile<YedFile>(XmlYed.GetYed("<ExpressionDictionary />").Save());
        Assert.NotNull(yed.ExpressionDictionary);
        Assert.Empty(yed.ExprMap);
    }

    [Fact]
    public void Unnamed_game_file_prints_its_hash()
    {
        var file = new YldFile { Key = new GameFileCacheKey(0x12345678, GameFileType.Yld) };
        Assert.Null(file.Name);
        Assert.Equal(JenkIndex.GetString(0x12345678), file.ToString());

        file.Name = "test.yld";
        Assert.Equal("test.yld", file.ToString());
    }

    [Fact]
    public void Stats_names_fall_back_for_unknown_hashes()
    {
        const string name = "CW_TEST_STAT";
        var hash = JenkHash.GenHash(name);
        Assert.Equal(hash.ToString(), StatsNames.GetString(hash));
        Assert.Equal("", StatsNames.TryGetString(hash));

        StatsNames.Ensure(name);

        Assert.Equal(name, StatsNames.GetString(hash));
        Assert.Equal(name, StatsNames.TryGetString(hash));
        StatsNames.Index.Remove(hash);
    }

    [Fact]
    public void Linux_parser_results_of_an_unnamed_file_have_empty_names()
    {
        Assert.Equal("", new LODDistances(new YldFile()).Path);

        var textures = new TextureDictionary();
        textures.BuildFromTextureList([]);
        Assert.Equal("", new GameFileResult(new YtdFile { TextureDict = textures }).Name);
    }
}
