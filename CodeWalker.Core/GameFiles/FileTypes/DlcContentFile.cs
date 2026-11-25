using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Xml;

namespace CodeWalker.GameFiles;

public sealed class DlcContentFile
{

    public List<DlcContentDataFile> DataFiles { get; set; } = new List<DlcContentDataFile>();
    public List<DlcContentChangeSet> ContentChangeSets { get; set; } = new List<DlcContentChangeSet>();

    public RpfFile DlcFile { get; set; } //used by GameFileCache
    public Dictionary<string, DlcExtraFolderMountFile> ExtraMounts { get; set; } = new (StringComparer.OrdinalIgnoreCase);
    public Dictionary<string, DlcContentDataFile> RpfDataFiles { get; set; } = new (StringComparer.OrdinalIgnoreCase);

    public DlcExtraTitleUpdateFile ExtraTitleUpdates { get; set; }

    public void Load(XmlDocument doc)
    {
        var root = doc.DocumentElement;

        DataFiles.Clear();
        ContentChangeSets.Clear();

        foreach (XmlNode node in root.ChildNodes)
        {
            switch (node.Name)
            {
                case "disabledFiles":
                    //foreach (XmlNode disabledFile in node.ChildNodes)
                    //{ } //nothing to see here..
                    break;
                case "includedXmlFiles":
                    //foreach (XmlNode includedXmlFile in node.ChildNodes)
                    //{ } //nothing to see here..
                    break;
                case "includedDataFiles":
                    //foreach (XmlNode includedDataFile in node.ChildNodes)
                    //{ } //nothing to see here..
                    break;
                case "dataFiles":
                    foreach (XmlNode dataFile in node.ChildNodes)
                    {
                        if (dataFile.NodeType == XmlNodeType.Element)
                        {
                            DataFiles.Add(new DlcContentDataFile(dataFile));
                        }
                    }
                    break;
                case "contentChangeSets":
                    foreach (XmlNode contentChangeSet in node.ChildNodes)
                    {
                        if (contentChangeSet.NodeType == XmlNodeType.Element)
                        {
                            ContentChangeSets.Add(new DlcContentChangeSet(contentChangeSet));
                        }
                    }
                    break;
                case "patchFiles":
                    //foreach (XmlNode patchFile in node.ChildNodes)
                    //{ } //nothing to see here..
                    break;
                default:
                    break;
            }


        }


    }

    public void LoadDicts(DlcSetupFile setupfile, RpfManager rpfman, GameFileCache gfc)
    {
        ExtraMounts.Clear();
        RpfDataFiles.Clear();

        foreach (var datafile in DataFiles)
        {
            string dfn = GameFileCache.GetDlcPlatformPath(datafile.Filename).ToLowerOrdinal();
            if (datafile.FileType == "EXTRA_FOLDER_MOUNT_DATA")
            {
                string efmdxmlpath = datafile.Filename.Replace($"{setupfile.deviceName}:", DlcFile.Path).Replace('/', '\\');
                efmdxmlpath = gfc.GetDlcPatchedPath(efmdxmlpath);
                XmlDocument efmdxml = rpfman.GetFileXml(efmdxmlpath);

                DlcExtraFolderMountFile efmf = new DlcExtraFolderMountFile();
                efmf.Load(efmdxml);

                ExtraMounts[dfn] = efmf;
            }
            else if (datafile.FileType == "EXTRA_TITLE_UPDATE_DATA")
            {
                string etudxmlpath = datafile.Filename.Replace($"{setupfile.deviceName}:", DlcFile.Path).Replace('/', '\\');
                etudxmlpath = gfc.GetDlcPatchedPath(etudxmlpath);
                XmlDocument etudxml = rpfman.GetFileXml(etudxmlpath);

                DlcExtraTitleUpdateFile etuf = new DlcExtraTitleUpdateFile();
                etuf.Load(etudxml);

                ExtraTitleUpdates = etuf;
            }
            else if (datafile.FileType == "RPF_FILE")
            {
                RpfDataFiles[dfn] = datafile;
            }
        }

    }

    public override string ToString()
    {
        return $"{DataFiles.Count} dataFiles, {ContentChangeSets.Count} contentChangeSets";
    }
}

public sealed class DlcContentDataFile
{
    public string? Filename { get; set; }
    public string? FileType { get; set; }
    public string? Contents { get; set; }
    public string? InstallPartition { get; set; }
    public bool Overlay { get; set; }
    public bool Disabled { get; set; }
    public bool Persistent { get; set; }
    public bool LoadCompletely { get; set; }
    public bool Locked { get; set; }

    public DlcContentDataFile(XmlNode node)
    {
        Load(node);
    }

    public void Load(XmlNode node)
    {
        foreach (XmlNode child in node.ChildNodes)
        {
            switch (child.Name)
            {
                case "filename":
                    Filename = child.InnerText;
                    break;
                case "fileType":
                    FileType = child.InnerText;
                    break;
                case "contents":
                    Contents = child.InnerText;
                    break;
                case "installPartition":
                    InstallPartition = child.InnerText;
                    break;
                case "overlay":
                    Overlay = Xml.GetBoolAttribute(child, "value");
                    break;
                case "disabled":
                    Disabled = Xml.GetBoolAttribute(child, "value");
                    break;
                case "persistent":
                    Persistent = Xml.GetBoolAttribute(child, "value");
                    break;
                case "loadCompletely":
                    LoadCompletely = Xml.GetBoolAttribute(child, "value");
                    break;
                case "locked":
                    Locked = Xml.GetBoolAttribute(child, "value");
                    break;
                default:
                    break;
            }
        }
    }

    public override string ToString()
    {
        return
            $"{Filename}: {FileType}: {Contents}: {InstallPartition}" +
            $"{(Overlay ? ", overlay" : "")}{(Disabled ? ", disabled" : "")}" +
            $"{(Persistent ? ", persistent" : "")}{(LoadCompletely ? ", loadCompletely" : "")}" +
            $"{(Locked ? ", locked" : "")}";
    }
}

public sealed class DlcContentChangeSet
{
    public string? ChangeSetName { get; set; }
    public List<string>? FilesToInvalidate { get; set; }
    public List<string>? FilesToDisable { get; set; }
    public List<string>? FilesToEnable { get; set; }
    public List<string>? TxdToLoad { get; set; }
    public List<string>? TxdToUnload { get; set; }
    public List<string>? ResidentResources { get; set; }
    public List<string>? UnregisterResources { get; set; }
    public List<DlcContentChangeSet>? MapChangeSetData { get; set; }
    public string? AssociatedMap { get; set; }
    public bool RequiresLoadingScreen { get; set; }
    public string? LoadingScreenContext { get; set; }
    public bool UseCacheLoader { get; set; }
    public DlcContentChangeSetExecutionConditions? ExecutionConditions { get; set; }

    public DlcContentChangeSet(XmlNode node)
    {
        Load(node);
    }
    
    public void Load(XmlNode node)
    {
        foreach (XmlNode child in node.ChildNodes)
        {
            switch (child.Name)
            {
                case "changeSetName":
                    ChangeSetName = child.InnerText;
                    break;
                case "filesToInvalidate":
                    FilesToInvalidate = GetChildStringArray(child);
                    break;
                case "filesToDisable":
                    FilesToDisable = GetChildStringArray(child);
                    break;
                case "filesToEnable":
                    FilesToEnable = GetChildStringArray(child);
                    break;
                case "txdToLoad":
                    TxdToLoad = GetChildStringArray(child);
                    break;
                case "txdToUnload":
                    TxdToUnload = GetChildStringArray(child);
                    break;
                case "residentResources":
                    ResidentResources = GetChildStringArray(child);
                    break;
                case "unregisterResources":
                    UnregisterResources = GetChildStringArray(child);
                    break;
                case "mapChangeSetData":
                    MapChangeSetData = new List<DlcContentChangeSet>();
                    foreach (XmlNode mapChangeSetDataItem in child.ChildNodes)
                    {
                        MapChangeSetData.Add(new DlcContentChangeSet(mapChangeSetDataItem));
                    }
                    break;
                case "associatedMap":
                    AssociatedMap = child.InnerText;
                    break;
                case "requiresLoadingScreen":
                    RequiresLoadingScreen = Xml.GetBoolAttribute(child, "value");
                    break;
                case "loadingScreenContext":
                    LoadingScreenContext = child.InnerText;
                    break;
                case "useCacheLoader":
                    UseCacheLoader = Xml.GetBoolAttribute(child, "value");
                    break;
                case "executionConditions":
                    ExecutionConditions = new DlcContentChangeSetExecutionConditions(child);
                    break;
                default:
                    break;
            }
        }
    }

    private static List<string>? GetChildStringArray(XmlNode node)
    {
        if (!node.HasChildNodes)
            return null;
        
        var result = new List<string>();
        foreach (XmlNode child in node.ChildNodes)
        {
            if (child.NodeType == XmlNodeType.Element)
            {
                result.Add(child.InnerText);
            }
        }
        return result;
    }

    public override string ToString()
    {
        return (ChangeSetName != null) ? ChangeSetName : (AssociatedMap != null) ? AssociatedMap : null;
    }

}

public sealed class DlcContentChangeSetExecutionConditions
{
    public string? ActiveChangesetConditions { get; set; }
    public string? GenericConditions { get; set; }

    public DlcContentChangeSetExecutionConditions(XmlNode node)
    {
        Load(node);
    }
    public void Load(XmlNode node)
    {
        foreach (XmlNode child in node.ChildNodes)
        {
            if (child.NodeType != XmlNodeType.Element) continue;
            switch (child.Name)
            {
                case "activeChangesetConditions":
                    ActiveChangesetConditions = child.InnerText;
                    break;
                case "genericConditions":
                    GenericConditions = child.InnerText;
                    break;
                default:
                    break;
            }
        }
    }

    public override string ToString()
    {
        return (string.IsNullOrEmpty(ActiveChangesetConditions) ? "" : ActiveChangesetConditions + ", ") + (string.IsNullOrEmpty(GenericConditions) ? "" : GenericConditions);
    }
}



public sealed class DlcExtraFolderMountFile
{
    public List<DlcExtraFolderMount> FolderMounts { get; set; } = new List<DlcExtraFolderMount>();

    public void Load(XmlDocument doc)
    {
        XmlNodeList? mountItems = doc.SelectNodesFast("SExtraFolderMountData/FolderMounts/Item");
        FolderMounts.Clear();
        foreach (XmlNode mountitem in mountItems!)
        {
            var mount = new DlcExtraFolderMount(mountitem);
            FolderMounts.Add(mount);
        }
    }

    public override string ToString()
    {
        return $"({FolderMounts.Count} FolderMounts)";
    }
}

public sealed class DlcExtraFolderMount(XmlNode node)
{
    public string? Type { get; set; } = Xml.GetStringAttribute(node, "type");
    public string? Platform { get; set; } = Xml.GetStringAttribute(node, "platform");
    public string? Path { get; set; } = Xml.GetChildInnerText(node, "path");
    public string? MountAs { get; set; } = Xml.GetChildInnerText(node, "mountAs");

    public override string ToString()
    {
        return $"{Type}: {Path} - {MountAs}{((Platform is not null) ? (" (" + Platform + ")") : "")}";
    }
}


public sealed class DlcExtraTitleUpdateFile
{
    public List<DlcExtraTitleUpdateMount> Mounts { get; set; } = new ();

    public void Load(XmlDocument doc)
    {
        XmlNodeList mountItems = doc.SelectNodesFast("SExtraTitleUpdateData/Mounts/Item");
        Mounts.Clear();
        foreach (XmlNode mountItem in mountItems!)
        {
            var mount = new DlcExtraTitleUpdateMount(mountItem);
            Mounts.Add(mount);
        }
    }

    public override string ToString()
    {
        return $"({Mounts.Count} Mounts)";
    }
}

public sealed class DlcExtraTitleUpdateMount(XmlNode node)
{
    public string? Type { get; set; } = Xml.GetStringAttribute(node, "type");
    public string? DeviceName { get; set; } = Xml.GetChildInnerText(node, "deviceName");
    public string? Path { get; set; } = Xml.GetChildInnerText(node, "path");

    public override string ToString()
    {
        return $"{Type}: {DeviceName} - {Path}";
    }
}