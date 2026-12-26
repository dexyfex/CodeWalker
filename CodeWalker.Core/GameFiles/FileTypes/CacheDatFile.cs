using CodeWalker.Mathematics;
using System.Numerics;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text;
using System.Threading.Tasks;
using System.Xml;

namespace CodeWalker.GameFiles;

public sealed class CacheDatFile : PackedFile
{
    public RpfFileEntry FileEntry { get; set; }

    public string Version { get; set; }
    public CacheFileDate[] FileDates { get; set; }

    public Dictionary<uint, MapDataStoreNode> MapNodeDict { get; set; }
    public MapDataStoreNode[] RootMapNodes { get; set; }
    //public Dictionary<MetaHash, CInteriorProxy> InteriorProxyDict { get; set; }
    public Dictionary<MetaHash, BoundsStoreItem> BoundsStoreDict { get; set; }

    public MapDataStoreNode[] AllMapNodes { get; set; }
    public CInteriorProxy[] AllCInteriorProxies { get; set; }
    public BoundsStoreItem[] AllBoundsStoreItems { get; set; }

    public void Load(byte[] data, RpfFileEntry entry)
    {
        FileEntry = entry;

        MemoryStream ms = new MemoryStream(data);
        BinaryReader br = new BinaryReader(ms);

        StringBuilder sb = new StringBuilder();
        for (int i = 0; (i < 100) && (i < data.Length); i++)
        {
            //read version string.
            byte b = data[i];
            if (b == 0) break;
            sb.Append((char)b);
        }
        Version = sb.ToString().Replace("[VERSION]", "").Replace("\r", "").Replace("\n", "");
        sb.Clear();
        int lastn = 0;
        int lspos = 0;
        uint structcount = 0;
        uint modlen;
        bool indates = false;
        List<string> lines = new List<string>();
        var dates = new List<CacheFileDate>();
        var allMapNodes = new List<MapDataStoreNode>();
        var allCInteriorProxies = new List<CInteriorProxy>();
        var allBoundsStoreItems = new List<BoundsStoreItem>();
        for (int i = 100; i < data.Length; i++)
        {
            byte b = data[i];
            if (b == 0)
                break;
            if (b == 0xA)
            {
                lastn = i;
                string line = sb.ToString();
                lines.Add(line);
                switch (line)
                {
                    case "<fileDates>":
                        indates = true;
                        break;
                    case "</fileDates>":
                        indates = false;
                        break;
                    case "<module>":
                        break;
                    case "</module>":
                        break;
                    case "fwMapDataStore":
                        ms.Position = i + 1;
                        modlen = br.ReadUInt32();
                        structcount = modlen / 64;
                        lspos = i + (int)modlen + 5;
                        while (ms.Position<lspos)
                        {
                            allMapNodes.Add(new MapDataStoreNode(br));
                        }
                        //if (allMapNodes.Count != structcount)
                        //{ }//test fail due to variable length struct
                        i += (int)(modlen + 4);
                        break;
                    case "CInteriorProxy":
                        ms.Position = i + 1;
                        modlen = br.ReadUInt32();
                        structcount = modlen / 104;
                        lspos = i + (int)modlen + 5;
                        while (ms.Position < lspos)
                        {
                            allCInteriorProxies.Add(new CInteriorProxy(br));
                        }
                        if (allCInteriorProxies.Count != structcount)
                        { }//all pass here
                        i += (int)(modlen + 4);
                        break;
                    case "BoundsStore":
                        ms.Position = i + 1;
                        modlen = br.ReadUInt32();
                        structcount = modlen / 32;
                        lspos = i + (int)modlen + 5;
                        while (ms.Position < lspos)
                        {
                            allBoundsStoreItems.Add(new BoundsStoreItem(br));
                        }
                        if (allBoundsStoreItems.Count != structcount)
                        { }//all pass here
                        i += (int)(modlen + 4);
                        break;
                    default:
                        if (!indates)
                        { } //just testing
                        else
                        {
                            dates.Add(new CacheFileDate(line));//eg: 2740459947 (hash of: platform:/data/cdimages/scaleform_frontend.rpf) 130680580712018938 8944
                        }
                        break;
                }

                sb.Clear();
            }
            else
            {
                sb.Append((char)b);
            }
        }
        FileDates = dates.ToArray();
        AllMapNodes = allMapNodes.ToArray();
        AllCInteriorProxies = allCInteriorProxies.ToArray();
        AllBoundsStoreItems = allBoundsStoreItems.ToArray();

        MapNodeDict = new Dictionary<uint, MapDataStoreNode>();
        var rootMapNodes = new List<MapDataStoreNode>();
        foreach (var mapnode in AllMapNodes)
        {
            MapNodeDict[mapnode.Name] = mapnode;
            if (mapnode.ParentName == 0)
            {
                rootMapNodes.Add(mapnode);
            }
            if (mapnode.UnkExtra != null)
            { }//notsure what to do with this
        }
        foreach (var mapnode in AllMapNodes)
        {
            MapDataStoreNode pnode;
            if (MapNodeDict.TryGetValue(mapnode.ParentName, out pnode))
            {
                pnode.AddChildToList(mapnode);
            }
            else if ((mapnode.ParentName != 0))
            { }
        }
        foreach (var mapnode in AllMapNodes)
        {
            mapnode.ChildrenListToArray();
        }
        RootMapNodes = rootMapNodes.ToArray();



        BoundsStoreDict = new Dictionary<MetaHash, BoundsStoreItem>();
        foreach (BoundsStoreItem item in AllBoundsStoreItems)
        {
            BoundsStoreItem mbsi = null;
            if (BoundsStoreDict.TryGetValue(item.Name, out mbsi))
            { }
            BoundsStoreDict[item.Name] = item;
        }

        //InteriorProxyDict = new Dictionary<MetaHash, CInteriorProxy>();
        foreach (CInteriorProxy prx in AllCInteriorProxies)
        {
            //CInteriorProxy mprx = null;
            //if (InteriorProxyDict.TryGetValue(prx.Name, out mprx))
            //{ }
            //InteriorProxyDict[prx.Name] = prx;//can't do this! multiples with same name different pos


            MapDataStoreNode mnode = null;
            if (MapNodeDict.TryGetValue(prx.Parent, out mnode))
            {
                mnode.AddInteriorToList(prx);
            }
            else
            { }
        }
        foreach (var mapnode in AllMapNodes)
        {
            mapnode.InteriorProxyListToArray();
        }


        br.Dispose();
        ms.Dispose();

    }

    public byte[] Save()
    {
        MemoryStream s = new MemoryStream();
        DataWriter w = new DataWriter(s, Endianess.LittleEndian);

        w.Write("[VERSION]\n" + Version + "\n");
        while (w.Position < 100) w.Write((byte)0);

        WriteString(w, "<fileDates>\n");
        if (FileDates != null)
        {
            foreach (var d in FileDates)
            {
                WriteString(w, d.ToCacheFileString());
                WriteString(w, "\n");
            }
        }
        WriteString(w, "</fileDates>\n");
        WriteString(w, "<module>\nfwMapDataStore\n");
        var modlen = (AllMapNodes?.Length ?? 0) * 64;
        //if (AllMapNodes != null)
        //{
        //    foreach (var n in AllMapNodes)
        //    {
        //        if (n.Unk4 == 0xFE)
        //        {
        //            modlen += 96;
        //        }
        //    }
        //}
        w.Write(modlen);
        if (AllMapNodes != null)
        {
            foreach (var n in AllMapNodes)
            {
                n.Write(w);
            }
        }
        WriteString(w, "</module>\n");
        WriteString(w, "<module>\nCInteriorProxy\n");
        w.Write((AllCInteriorProxies?.Length ?? 0) * 104);
        if (AllCInteriorProxies != null)
        {
            foreach (var p in AllCInteriorProxies)
            {
                p.Write(w);
            }
        }
        WriteString(w, "</module>\n");
        WriteString(w, "<module>\nBoundsStore\n");
        w.Write((AllBoundsStoreItems?.Length ?? 0) * 32);
        if (AllBoundsStoreItems != null)
        {
            foreach (var b in AllBoundsStoreItems)
            {
                b.Write(w);
            }
        }
        WriteString(w, "</module>\n");


        var buf = new byte[s.Length];
        s.Position = 0;
        s.Read(buf, 0, buf.Length);
        return buf;
    }

    private void WriteString(DataWriter w, string s)
    {
        for (int i = 0; i < s.Length; i++)
        {
            w.Write((byte)s[i]);
        }
    }


    public void WriteXml(StringBuilder sb, int indent)
    {
        CacheDatXml.ValueTag(sb, indent, "Version", Version);
        CacheDatXml.WriteItemArray(sb, FileDates, indent, "FileDates");
        CacheDatXml.WriteItemArray(sb, AllMapNodes, indent, "MapDataStore");
        CacheDatXml.WriteItemArray(sb, AllCInteriorProxies, indent, "InteriorProxies");
        CacheDatXml.WriteItemArray(sb, AllBoundsStoreItems, indent, "BoundsStore");
    }
    public void ReadXml(XmlNode node)
    {
        Version = Xml.GetChildStringAttribute(node, "Version");
        FileDates = XmlMeta.ReadItemArray<CacheFileDate>(node, "FileDates");
        AllMapNodes = XmlMeta.ReadItemArray<MapDataStoreNode>(node, "MapDataStore");
        AllCInteriorProxies = XmlMeta.ReadItemArray<CInteriorProxy>(node, "InteriorProxies");
        AllBoundsStoreItems = XmlMeta.ReadItemArray<BoundsStoreItem>(node, "BoundsStore");
    }



    public string GetXmlOLD()
    {
        StringBuilder sb = new StringBuilder();
        sb.AppendLine(MetaXmlBase.XmlHeader);
        sb.AppendLine(string.Format("<CacheDatFile version=\"{0}\">", Version));
        sb.AppendLine(" <fileDates>");
        if (FileDates != null)
        {
            foreach (var date in FileDates)
            {
                sb.AppendLine(string.Format("  <fileDate>{0}</fileDate>", date.ToCacheFileString()));
            }
        }
        sb.AppendLine(" </fileDates>");
        sb.AppendLine(" <module type=\"fwMapDataStore\">");
        if (AllMapNodes != null)
        {
            foreach (var mapnode in AllMapNodes)
            {
                sb.AppendLine("  <Item>");
                sb.AppendLine(string.Format("   <name>{0}</name>", mapnode.Name.ToCleanString()));
                sb.AppendLine(string.Format("   <parent>{0}</parent>", mapnode.ParentName.ToCleanString()));
                sb.AppendLine(string.Format("   <contentFlags value=\"{0}\" />", mapnode.ContentFlags.ToString()));
                sb.AppendLine(string.Format("   <streamingExtentsMin {0} />", FloatUtil.GetVector3XmlString(mapnode.streamingExtentsMin)));
                sb.AppendLine(string.Format("   <streamingExtentsMax {0} />", FloatUtil.GetVector3XmlString(mapnode.streamingExtentsMax)));
                sb.AppendLine(string.Format("   <entitiesExtentsMin {0} />", FloatUtil.GetVector3XmlString(mapnode.entitiesExtentsMin)));
                sb.AppendLine(string.Format("   <entitiesExtentsMax {0} />", FloatUtil.GetVector3XmlString(mapnode.entitiesExtentsMax)));
                sb.AppendLine(string.Format("   <flags unk1=\"{0}\" unk2=\"{1}\" unk3=\"{2}\" />", mapnode.DynamicStreaming, mapnode.ContainsBlockInfo, mapnode.IsParent));
                sb.AppendLine("  </Item>");
            }
        }
        sb.AppendLine(" </module>");
        sb.AppendLine(" <module type=\"CInteriorProxy\">");
        if (AllCInteriorProxies != null)
        {
            foreach (var intprox in AllCInteriorProxies)
            {
                sb.AppendLine("  <Item>");
                sb.AppendLine(string.Format("   <name>{0}</name>", intprox.Name.ToCleanString()));
                sb.AppendLine(string.Format("   <parent>{0}</parent>", intprox.Parent.ToCleanString()));
                sb.AppendLine(string.Format("   <position {0} />", FloatUtil.GetVector3XmlString(intprox.Position)));
                sb.AppendLine(string.Format("   <rotation {0} />", FloatUtil.GetQuaternionXmlString(intprox.Orientation)));
                sb.AppendLine(string.Format("   <aabbMin {0} />", FloatUtil.GetVector3XmlString(intprox.BBMin)));
                sb.AppendLine(string.Format("   <aabbMax {0} />", FloatUtil.GetVector3XmlString(intprox.BBMax)));
                sb.AppendLine(string.Format("   <unknowns1 unk01=\"{0}\" unk03=\"{1}\" />", intprox.GroupId, intprox.NumExitPortals));
                sb.AppendLine(string.Format("   <unknowns2 unk11=\"{0}\" unk12=\"{1}\" unk13=\"{2}\" unk14=\"{3}\" />", intprox.ProxyNameOne, intprox.ProxyNameTwo, intprox.ProxyNameThree, intprox.ProxyNameFour));
                sb.AppendLine("  </Item>");
            }
        }
        sb.AppendLine(" </module>");
        sb.AppendLine(" <module type=\"BoundsStore\">");
        if (AllBoundsStoreItems != null)
        {
            foreach (var bndstore in AllBoundsStoreItems)
            {
                sb.AppendLine("  <Item>");
                sb.AppendLine(string.Format("   <name>{0}</name>", bndstore.Name.ToCleanString()));
                sb.AppendLine(string.Format("   <aabbMin {0} />", FloatUtil.GetVector3XmlString(bndstore.Min)));
                sb.AppendLine(string.Format("   <aabbMax {0} />", FloatUtil.GetVector3XmlString(bndstore.Max)));
                sb.AppendLine(string.Format("   <layer value=\"{0}\" />", bndstore.Layer));
                sb.AppendLine("  </Item>");
            }
        }
        sb.AppendLine(" </module>");
        sb.AppendLine("</CacheDatFile>");
        return sb.ToString();
    }


    public override string ToString()
    {
        if (FileEntry != null)
        {
            return FileEntry.ToString();
        }
        return base.ToString();
    }
}

[TypeConverter(typeof(ExpandableObjectConverter))]
public sealed class CacheFileDate : IMetaXmlItem
{
    public MetaHash FileName { get; set; } //"resource_surrogate:/%s.rpf"
    public long TimeStamp { get; set; }
    public uint FileID { get; set; }

    public DateTime TimeStampUTC => DateTime.FromFileTimeUtc(TimeStamp);

    public CacheFileDate()
    { }
    public CacheFileDate(ReadOnlySpan<char> line)
    {
        var p = line.Split(' ');
        if (p.MoveNext()) FileName = new MetaHash(uint.Parse(line[p.Current]));
        if (p.MoveNext()) TimeStamp = long.Parse(line[p.Current]);
        if (p.MoveNext()) FileID = uint.Parse(line[p.Current]);
    }

    public string ToCacheFileString()
    {
        if (FileID == 0) return $"{FileName.Hash} {TimeStamp}";
        else return $"{FileName.Hash} {TimeStamp} {FileID}";
    }

    public void WriteXml(StringBuilder sb, int indent)
    {
        CacheDatXml.StringTag(sb, indent, "fileName", CacheDatXml.HashString(FileName));
        CacheDatXml.ValueTag(sb, indent, "timeStamp", ((ulong)TimeStamp).ToString());
        CacheDatXml.ValueTag(sb, indent, "fileID", FileID.ToString());
    }
    public void ReadXml(XmlNode node)
    {
        FileName = XmlMeta.GetHash(Xml.GetChildInnerText(node, "fileName"));
        TimeStamp = (long)Xml.GetChildULongAttribute(node, "timeStamp");
        FileID = Xml.GetChildUIntAttribute(node, "fileID");
    }

    public override string ToString()
    {
        return $"{FileName}, {TimeStamp}, {FileID}";
    }
}

[TypeConverter(typeof(ExpandableObjectConverter))]
public sealed class BoundsStoreItem : IMetaXmlItem
{
    public MetaHash Name { get; set; }
    public Vector3 Min { get; set; }
    public Vector3 Max { get; set; }
    public uint Layer { get; set; }

    public BoundsStoreItem()
    { }
    public BoundsStoreItem(Bounds b)
    {
        Name = 0;
        Min = b.BoxMin;
        Max = b.BoxMax;
        Layer = 0;
    }
    public BoundsStoreItem(BinaryReader br)
    {
        Name = new MetaHash(br.ReadUInt32());
        Min = new Vector3(br.ReadSingle(), br.ReadSingle(), br.ReadSingle());
        Max = new Vector3(br.ReadSingle(), br.ReadSingle(), br.ReadSingle());
        Layer = br.ReadUInt32();
    }

    public void Write(DataWriter w)
    {
        w.Write(Name);
        w.Write(Min);
        w.Write(Max);
        w.Write(Layer);
    }

    public void WriteXml(StringBuilder sb, int indent)
    {
        CacheDatXml.StringTag(sb, indent, "name", CacheDatXml.HashString(Name));
        CacheDatXml.SelfClosingTag(sb, indent, "bbMin " + FloatUtil.GetVector3XmlString(Min));
        CacheDatXml.SelfClosingTag(sb, indent, "bbMax " + FloatUtil.GetVector3XmlString(Max));
        CacheDatXml.ValueTag(sb, indent, "layer", Layer.ToString());
    }
    public void ReadXml(XmlNode node)
    {
        Name = XmlMeta.GetHash(Xml.GetChildInnerText(node, "name"));
        Min = Xml.GetChildVector3Attributes(node, "bbMin");
        Max = Xml.GetChildVector3Attributes(node, "bbMax");
        Layer = Xml.GetChildUIntAttribute(node, "layer");
    }

    public override string ToString()
    {
        return $"{Name}, {Min}, {Max}, {Layer}";
    }
}

[InlineArray(32)]
public struct ProxyName
{
    private byte _value;
}

[TypeConverter(typeof(ExpandableObjectConverter))]
public sealed class CInteriorProxy : IMetaXmlItem
{
    public uint GroupId { get; set; }
    public uint FloorId { get; set; }
    public uint NumExitPortals { get; set; }
    public MetaHash Name { get; set; }
    public MetaHash Parent { get; set; }
    public Vector3 Position { get; set; }
    public Quaternion Orientation { get; set; }
    public Vector3 BBMin { get; set; }
    public Vector3 BBMax { get; set; }
    public ulong ProxyNameOne { get; set; }//possibly file offsets..?
    public ulong ProxyNameTwo { get; set; }//possibly file offsets..?
    public ulong ProxyNameThree { get; set; }//possibly file offsets..?
    public ulong ProxyNameFour { get; set; }//possibly file offsets..?

    public CInteriorProxy()
    { }
    public CInteriorProxy(BinaryReader br)
    {
        GroupId = br.ReadUInt32();
        FloorId = br.ReadUInt32();
        NumExitPortals = br.ReadUInt32();
        Name = new MetaHash(br.ReadUInt32());
        Parent = new MetaHash(br.ReadUInt32());
        Position = new Vector3(br.ReadSingle(), br.ReadSingle(), br.ReadSingle());
        Orientation = new Quaternion(br.ReadSingle(), br.ReadSingle(), br.ReadSingle(), br.ReadSingle());
        BBMin = new Vector3(br.ReadSingle(), br.ReadSingle(), br.ReadSingle());
        BBMax = new Vector3(br.ReadSingle(), br.ReadSingle(), br.ReadSingle());
        ProxyNameOne = br.ReadUInt64();
        ProxyNameTwo = br.ReadUInt64();
        ProxyNameThree = br.ReadUInt64();
        ProxyNameFour = br.ReadUInt64(); //(unk14-unk13)=~ 5500000
    }

    public void Write(DataWriter w)
    {
        w.Write(GroupId);
        w.Write(FloorId);
        w.Write(NumExitPortals);
        w.Write(Name);
        w.Write(Parent);
        w.Write(Position);
        w.Write(Orientation.ToVector4());
        w.Write(BBMin);
        w.Write(BBMax);
        w.Write(ProxyNameOne);
        w.Write(ProxyNameTwo);
        w.Write(ProxyNameThree);
        w.Write(ProxyNameFour);
    }

    public void WriteXml(StringBuilder sb, int indent)
    {
        MetaXmlBase.StringTag(sb, indent, "name", MetaXmlBase.HashString(Name));
        MetaXmlBase.StringTag(sb, indent, "parent", MetaXmlBase.HashString(Parent));
        MetaXmlBase.SelfClosingTag(sb, indent, $"position {FloatUtil.GetVector3XmlString(Position)}");
        MetaXmlBase.SelfClosingTag(sb, indent, $"rotation {FloatUtil.GetVector4XmlString(Orientation.ToVector4())}");
        MetaXmlBase.SelfClosingTag(sb, indent, $"bbMin {FloatUtil.GetVector3XmlString(BBMin)}");
        MetaXmlBase.SelfClosingTag(sb, indent, $"bbMax {FloatUtil.GetVector3XmlString(BBMax)}");
        MetaXmlBase.ValueTag(sb, indent, "unk01", GroupId.ToString());
        MetaXmlBase.ValueTag(sb, indent, "unk02", FloorId.ToString());
        MetaXmlBase.ValueTag(sb, indent, "unk03", NumExitPortals.ToString());
        MetaXmlBase.ValueTag(sb, indent, "unk11", ProxyNameOne.ToString());
        MetaXmlBase.ValueTag(sb, indent, "unk12", ProxyNameTwo.ToString());
        MetaXmlBase.ValueTag(sb, indent, "unk13", ProxyNameThree.ToString());
        MetaXmlBase.ValueTag(sb, indent, "unk14", ProxyNameFour.ToString());
    }

    public void ReadXml(XmlNode node)
    {
        Name = XmlMeta.GetHash(Xml.GetChildInnerText(node, "name"));
        Parent = XmlMeta.GetHash(Xml.GetChildInnerText(node, "parent"));
        Position = Xml.GetChildVector3Attributes(node, "position");
        Orientation = Xml.GetChildVector4Attributes(node, "rotation").ToQuaternion();
        BBMin = Xml.GetChildVector3Attributes(node, "bbMin");
        BBMax = Xml.GetChildVector3Attributes(node, "bbMax");
        GroupId = Xml.GetChildUIntAttribute(node, "unk01");
        FloorId = Xml.GetChildUIntAttribute(node, "unk02");
        NumExitPortals = Xml.GetChildUIntAttribute(node, "unk03");
        ProxyNameOne = Xml.GetChildULongAttribute(node, "unk11");
        ProxyNameTwo = Xml.GetChildULongAttribute(node, "unk12");
        ProxyNameThree = Xml.GetChildULongAttribute(node, "unk13");
        ProxyNameFour = Xml.GetChildULongAttribute(node, "unk14");
    }

    public override string ToString()
    {
        return
            $"{GroupId}, {FloorId}, {NumExitPortals}, {Name}, {Parent}, {Position}, {Orientation}, {BBMin}, {BBMax}, {ProxyNameOne}, {ProxyNameTwo}, {ProxyNameThree}, {ProxyNameFour}";
    }
}

[TypeConverter(typeof(ExpandableObjectConverter))]
public sealed class MapDataStoreNode : IMetaXmlItem
{
    public MetaHash Name { get; set; }
    public MetaHash ParentName { get; set; }
    public uint ContentFlags { get; set; }
    public Vector3 streamingExtentsMin { get; set; }
    public Vector3 streamingExtentsMax { get; set; }
    public Vector3 entitiesExtentsMin { get; set; }
    public Vector3 entitiesExtentsMax { get; set; }
    public byte DynamicStreaming { get; set; }
    public byte ContainsBlockInfo { get; set; }
    public byte IsParent { get; set; }
    public byte Padding { get; set; }

    public MapDataStoreNodeExtra UnkExtra { get; set; }

    public MapDataStoreNode[] Children { get; set; }
    private List<MapDataStoreNode>? ChildrenList; //used when building the array

    public CInteriorProxy[] InteriorProxies { get; set; }
    private List<CInteriorProxy>? InteriorProxyList;

    public MapDataStoreNode()
    { }
    public MapDataStoreNode(YmapFile ymap)
    {
        Name = ymap._CMapData.name;
        ParentName = ymap._CMapData.parent;
        ContentFlags = ymap._CMapData.contentFlags;
        streamingExtentsMin = ymap._CMapData.streamingExtentsMin;
        streamingExtentsMax = ymap._CMapData.streamingExtentsMax;
        entitiesExtentsMin = ymap._CMapData.entitiesExtentsMin;
        entitiesExtentsMax = ymap._CMapData.entitiesExtentsMax;
    }
    public MapDataStoreNode(BinaryReader br)
    {
        Name = new MetaHash(br.ReadUInt32());
        ParentName = new MetaHash(br.ReadUInt32());
        ContentFlags = br.ReadUInt32();
        streamingExtentsMin = new Vector3(br.ReadSingle(), br.ReadSingle(), br.ReadSingle());
        streamingExtentsMax = new Vector3(br.ReadSingle(), br.ReadSingle(), br.ReadSingle());
        entitiesExtentsMin = new Vector3(br.ReadSingle(), br.ReadSingle(), br.ReadSingle());
        entitiesExtentsMax = new Vector3(br.ReadSingle(), br.ReadSingle(), br.ReadSingle());
        DynamicStreaming = br.ReadByte(); //HD flag? (critical, long, strm)
        ContainsBlockInfo = br.ReadByte(); //lod flag? - primary map files
        IsParent = br.ReadByte(); //slod flag?
        Padding = br.ReadByte();
    }

    public void Write(DataWriter w)
    {
        w.Write(Name);
        w.Write(ParentName);
        w.Write(ContentFlags);
        w.Write(streamingExtentsMin);
        w.Write(streamingExtentsMax);
        w.Write(entitiesExtentsMin);
        w.Write(entitiesExtentsMax);
        w.Write(DynamicStreaming);
        w.Write(ContainsBlockInfo);
        w.Write(IsParent);
        w.Write(Padding);
    }


    public void WriteXml(StringBuilder sb, int indent)
    {
        MetaXmlBase.StringTag(sb, indent, "name", MetaXmlBase.HashString(Name));
        MetaXmlBase.StringTag(sb, indent, "parent", MetaXmlBase.HashString(ParentName));
        MetaXmlBase.ValueTag(sb, indent, "contentFlags", ContentFlags.ToString());
        MetaXmlBase.SelfClosingTag(sb, indent, "streamingExtentsMin " + FloatUtil.GetVector3XmlString(streamingExtentsMin));
        MetaXmlBase.SelfClosingTag(sb, indent, "streamingExtentsMax " + FloatUtil.GetVector3XmlString(streamingExtentsMax));
        MetaXmlBase.SelfClosingTag(sb, indent, "entitiesExtentsMin " + FloatUtil.GetVector3XmlString(entitiesExtentsMin));
        MetaXmlBase.SelfClosingTag(sb, indent, "entitiesExtentsMax " + FloatUtil.GetVector3XmlString(entitiesExtentsMax));
        MetaXmlBase.ValueTag(sb, indent, "unk1", DynamicStreaming.ToString());
        MetaXmlBase.ValueTag(sb, indent, "unk2", ContainsBlockInfo.ToString());
        MetaXmlBase.ValueTag(sb, indent, "unk3", IsParent.ToString());
        MetaXmlBase.ValueTag(sb, indent, "unk4", Padding.ToString());
    }
    public void ReadXml(XmlNode node)
    {
        Name = XmlMeta.GetHash(Xml.GetChildInnerText(node, "name"));
        ParentName = XmlMeta.GetHash(Xml.GetChildInnerText(node, "parent"));
        ContentFlags = Xml.GetChildUIntAttribute(node, "contentFlags");
        streamingExtentsMin = Xml.GetChildVector3Attributes(node, "streamingExtentsMin");
        streamingExtentsMax = Xml.GetChildVector3Attributes(node, "streamingExtentsMax");
        entitiesExtentsMin = Xml.GetChildVector3Attributes(node, "entitiesExtentsMin");
        entitiesExtentsMax = Xml.GetChildVector3Attributes(node, "entitiesExtentsMax");
        DynamicStreaming = (byte)Xml.GetChildUIntAttribute(node, "unk1");
        ContainsBlockInfo = (byte)Xml.GetChildUIntAttribute(node, "unk2");
        IsParent = (byte)Xml.GetChildUIntAttribute(node, "unk3");
        Padding = (byte)Xml.GetChildUIntAttribute(node, "unk4");
    }


    public void AddChildToList(MapDataStoreNode child)
    {
        ChildrenList ??= [];
        ChildrenList.Add(child);
    }
    public void ChildrenListToArray()
    {
        if (ChildrenList != null)
        {
            Children = [.. ChildrenList];
            ChildrenList = null;
        }
    }
    public void AddInteriorToList(CInteriorProxy iprx)
    {
        InteriorProxyList ??= new List<CInteriorProxy>();
        InteriorProxyList.Add(iprx);
    }
    public void InteriorProxyListToArray()
    {
        if (InteriorProxyList != null)
        {
            InteriorProxies = [.. InteriorProxyList];
            InteriorProxyList = null;
        }
    }

    public override string ToString()
    {
        return
            $"{Name}, {ParentName}, {ContentFlags}, {streamingExtentsMin}, {streamingExtentsMax}, {entitiesExtentsMin}, {entitiesExtentsMax}";// + ", " +
    }
}

[TypeConverter(typeof(ExpandableObjectConverter))] public sealed class MapDataStoreNodeExtra
{
    public uint Unk01; //0
    public byte[] Unk02; //1 - 16  (60 bytes)
    public uint Unk03;//16
    public uint Unk04;
    public uint Unk05;
    public uint Unk06;
    public uint Unk07;
    public uint Unk08;
    public uint Unk09;
    public uint Unk10;

    public string Unk02str
    {
        get
        {
            StringBuilder sb = new StringBuilder();
            if (Unk02 != null)
            {
                for (int i = 0; i < Unk02.Length; i++)
                {
                    if (Unk02[i] == 0) break;
                    sb.Append((char)Unk02[i]);
                }
            }
            return sb.ToString();
        }
    }

    public MapDataStoreNodeExtra() 
    { }
    public MapDataStoreNodeExtra(BinaryReader br)
    {
        Unk01 = br.ReadUInt32();

        Unk02 = new byte[60];
        for (int i = 0; i < 60; i++)
        {
            Unk02[i] = br.ReadByte();
        }
        Unk03 = br.ReadUInt32();
        Unk04 = br.ReadUInt32();
        Unk05 = br.ReadUInt32();
        Unk06 = br.ReadUInt32();
        Unk07 = br.ReadUInt32();
        Unk08 = br.ReadUInt32();
        Unk09 = br.ReadUInt32();
        Unk10 = br.ReadUInt32();

    }

    public void Write(DataWriter w)
    {
        w.Write(Unk01);
        var alen = Unk02?.Length ?? 0;
        for (int i = 0; i < 60; i++)
        {
            w.Write((i < alen) ? Unk02[i] : (byte)0);
        }
        w.Write(Unk03);
        w.Write(Unk04);
        w.Write(Unk05);
        w.Write(Unk06);
        w.Write(Unk07);
        w.Write(Unk08);
        w.Write(Unk09);
        w.Write(Unk10);
    }

    public override string ToString()
    {
        return $"{Unk01}, {Unk02str}";
    }
}



public sealed class CacheDatXml : MetaXmlBase
{

    public static string GetXml(CacheDatFile cdf)
    {
        StringBuilder sb = new StringBuilder();
        sb.AppendLine(XmlHeader);

        if (cdf != null)
        {
            var name = "CacheFile";

            OpenTag(sb, 0, name);

            cdf.WriteXml(sb, 1);

            CloseTag(sb, 0, name);
        }

        return sb.ToString();
    }


}


public sealed class XmlCacheDat
{

    public static CacheDatFile GetCacheDat(string xml)
    {
        XmlDocument doc = new XmlDocument();
        doc.LoadXml(xml);
        return GetCacheDat(doc);
    }

    public static CacheDatFile GetCacheDat(XmlDocument doc)
    {
        CacheDatFile cdf = new CacheDatFile();
        cdf.ReadXml(doc.DocumentElement);
        return cdf;
    }


}
