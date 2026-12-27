# CodeWalker.Core

Reads and writes GTA V game files, and converts them to and from XML. This is the library behind
[this fork](https://github.com/niekschoemaker/CodeWalker) of dexyfex's
[CodeWalker](https://github.com/dexyfex/CodeWalker). It needs .NET 11, and runs on Windows and Linux.

    dotnet add package Tedeapolis.CodeWalker.Core

Import a file from CodeWalker's XML, and load and export it again:

```csharp
using System.Xml;
using CodeWalker.GameFiles;

var doc = new XmlDocument();
doc.Load("props.ytyp.xml");
byte[] data = XmlMeta.GetData(doc, MetaFormat.RSC, "");
File.WriteAllBytes("props.ytyp", data);

var entry = RpfFile.CreateResourceFileEntry(ref data, 0);
entry.Name = "props.ytyp";
data = ResourceBuilder.Decompress(data);
var ytyp = RpfFile.GetFile<YtypFile>(entry, data);
Console.WriteLine(MetaXml.GetXml(ytyp.Meta));
```

The API follows CodeWalker's own needs, so it can change between versions.
