#nullable enable

using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Xml;

namespace CodeWalker.GameFiles;

[TypeConverter(typeof(ExpandableObjectConverter))]
public sealed class YldFile : GameFile, PackedFile
{
    public ClothDictionary? ClothDictionary { get; set; }

    public Dictionary<uint, CharacterCloth>? Dict { get; set; }


    public string? LoadException { get; set; }


    public YldFile() : base(null, GameFileType.Yld)
    {
    }
    public YldFile(RpfFileEntry entry) : base(entry, GameFileType.Yld)
    {
    }

    public void Load(byte[] data, RpfFileEntry entry)
    {
        Name = entry.Name;
        RpfFileEntry = entry;
        //Hash = entry.ShortNameHash;


        RpfResourceFileEntry? resentry = entry as RpfResourceFileEntry;
        if (resentry == null)
        {
            throw new Exception("File entry wasn't a resource! (is it binary data?)");
        }

        ResourceDataReader? rd = null;
        try
        {
            rd = new ResourceDataReader(resentry, data);
        }
        catch (Exception ex)
        {
            //data = entry.File.DecompressBytes(data); //??
            LoadException = ex.ToString();
        }

        ClothDictionary = rd?.ReadBlock<ClothDictionary>();


        if (ClothDictionary != null)
        {
            Dict = new Dictionary<uint, CharacterCloth>();
            var hashes = ClothDictionary.ClothNameHashes?.DataItems ?? [];
            var clothes = ClothDictionary.Clothes?.DataItems ?? [];
            int n = Math.Min(hashes.Length, clothes.Length);
            for (int i = 0; i < n; i++)
            {
                Dict[hashes[i]] = clothes[i];
            }
        }

        Loaded = true;
    }

    public byte[] Save()
    {
        if (ClothDictionary == null)
        {
            throw new InvalidOperationException("Can't save a yld without a cloth dictionary.");
        }

        byte[] data = ResourceBuilder.Build(ClothDictionary, 8); //yld is type/version 8...

        return data;
    }

}



public sealed class YldXml : MetaXmlBase
{

    public static string GetXml(YldFile? yld, string outputFolder = "")
    {
        StringBuilder sb = new StringBuilder();
        sb.AppendLine(XmlHeader);

        if (yld?.ClothDictionary != null)
        {
            ClothDictionary.WriteXmlNode(yld.ClothDictionary, sb, 0);
        }

        return sb.ToString();
    }

}

public sealed class XmlYld
{

    public static YldFile GetYld(string xml, string inputFolder = "")
    {
        XmlDocument doc = new XmlDocument();
        doc.LoadXml(xml);
        return GetYld(doc, inputFolder);
    }

    public static YldFile GetYld(XmlDocument doc, string inputFolder = "")
    {
        YldFile r = new YldFile();

        var ddsfolder = inputFolder;

        var node = doc.DocumentElement;
        if (node != null)
        {
            r.ClothDictionary = ClothDictionary.ReadXmlNode(node);
        }

        r.Name = Path.GetFileName(inputFolder);

        return r;
    }

}