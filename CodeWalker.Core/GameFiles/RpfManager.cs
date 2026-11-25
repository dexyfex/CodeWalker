using CodeWalker.Core.GameFiles.Utils;
using System;
using System.Buffers;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Xml;

namespace CodeWalker.GameFiles;

public sealed class RpfManager
{
    //for caching and management of RPF file data.

    public string Folder { get; private set; }
    public string[]? ExcludePaths { get; set; }
    public bool EnableMods { get; set; }
    public bool BuildExtendedJenkIndex { get; set; } = true;
    public Action<string> UpdateStatus { get; private set; }
    public Action<string> ErrorLog { get; private set; }

    public List<RpfFile> BaseRpfs { get; private set; }
    public List<RpfFile> ModRpfs { get; private set; }
    public List<RpfFile> DlcRpfs { get; private set; }
    public List<RpfFile> AllRpfs { get; private set; }
    public List<RpfFile> DlcNoModRpfs { get; private set; }
    public List<RpfFile> AllNoModRpfs { get; private set; }
    public Dictionary<string, RpfFile> RpfDict { get; private set; }
    public Dictionary<string, RpfEntry> EntryDict { get; private set; }
    public Dictionary<string, RpfFile> ModRpfDict { get; private set; }
    public Dictionary<string, RpfEntry> ModEntryDict { get; private set; }

    public volatile bool IsInited = false;

    public static bool IsGen9 { get; set; } //not ideal for this to be static, but it's most convenient for ResourceData

    public void Init(string folder, bool gen9, Action<string> updateStatus, Action<string> errorLog, bool rootOnly = false, bool buildIndex = true)
    {
        UpdateStatus = updateStatus;
        ErrorLog = errorLog;
        IsGen9 = gen9;

        string replpath = folder + "\\";
        var sopt = rootOnly ? SearchOption.TopDirectoryOnly : SearchOption.AllDirectories;
        string[] allfiles;
        using (StartupTrace.Phase("RpfManager: find .rpf files")) allfiles = Directory.GetFiles(folder, "*.rpf", sopt);

        BaseRpfs = new List<RpfFile>();
        ModRpfs = new List<RpfFile>();
        DlcRpfs = new List<RpfFile>();
        AllRpfs = new List<RpfFile>();
        DlcNoModRpfs = new List<RpfFile>();
        AllNoModRpfs = new List<RpfFile>();
        RpfDict = new Dictionary<string, RpfFile>();
        EntryDict = new Dictionary<string, RpfEntry>(StringComparer.OrdinalIgnoreCase);
        ModRpfDict = new Dictionary<string, RpfFile>();
        ModEntryDict = new Dictionary<string, RpfEntry>(StringComparer.OrdinalIgnoreCase);

        // Each archive is read on its own (with its own file stream), so they're scanned in parallel. They're added
        // afterwards in the order they were found, so the lists, dictionaries and JenkIndex come out as when scanned one
        // by one: where two archives have the same entry path or two names collide in the JenkIndex, the same one wins.
        var scanPhase = StartupTrace.Phase($"RpfManager: scan {allfiles.Length} .rpf files");
        var logLock = new object();
        void LockedErrorLog(string message)
        {
            lock (logLock) errorLog(message);
        }
        var scanned = new RpfFile?[allfiles.Length];
        Parallel.For(0, allfiles.Length, i =>
        {
            string rpfpath = allfiles[i];
            try
            {
                RpfFile rf = new RpfFile(rpfpath, rpfpath.Replace(replpath, ""));

                if (ExcludePaths is not null)
                {
                    for (int j = 0; j < ExcludePaths.Length; j++)
                    {
                        if (rf.Path.StartsWith(ExcludePaths[j]))
                        {
                            return; //skip files in exclude paths.
                        }
                    }
                }

                rf.ScanStructure(updateStatus, LockedErrorLog);

                if (rf.LastException != null) //incase of corrupted rpf (or renamed NG encrypted RPF)
                {
                    return;
                }

                scanned[i] = rf;
            }
            catch (Exception ex)
            {
                LockedErrorLog($"{rpfpath}: {ex}");
            }
        });
        scanPhase.Dispose();

        using (StartupTrace.Phase("RpfManager: add .rpf files"))
        {
            foreach (var rf in scanned)
            {
                if (rf is null) continue;
                try
                {
                    AddRpfFile(rf, false, false);
                }
                catch (Exception ex)
                {
                    errorLog($"{rf.FilePath}: {ex}");
                }
            }
        }

        if (buildIndex)
        {
            updateStatus("Building jenkindex...");
            using (StartupTrace.Phase("RpfManager.BuildBaseJenkIndex")) BuildBaseJenkIndex();
        }

        updateStatus("Scan complete");

        IsInited = true;
    }

    public void Init(List<RpfFile> allRpfs, bool gen9)
    {
        //fast init used by RPF explorer's File cache
        AllRpfs = allRpfs;
        IsGen9 = gen9;

        BaseRpfs = new List<RpfFile>();
        ModRpfs = new List<RpfFile>();
        DlcRpfs = new List<RpfFile>();
        DlcNoModRpfs = new List<RpfFile>();
        AllNoModRpfs = new List<RpfFile>();
        RpfDict = new Dictionary<string, RpfFile>();
        EntryDict = new Dictionary<string, RpfEntry>();
        ModRpfDict = new Dictionary<string, RpfFile>();
        ModEntryDict = new Dictionary<string, RpfEntry>();
        foreach (var rpf in allRpfs)
        {
            RpfDict[rpf.Path] = rpf;
            if (rpf.AllEntries == null) continue;
            foreach (var entry in rpf.AllEntries)
            {
                EntryDict[entry.Path] = entry;
            }
        }

        BuildBaseJenkIndex();

        IsInited = true;
    }


    private void AddRpfFile(RpfFile file, bool isdlc, bool ismod)
    {
        isdlc = isdlc || (file.NameEquals("update.rpf")) || (file.NameStartsWith("dlc") && file.NameEndsWith(".rpf"));
        ismod = ismod || (file.Path.StartsWith("mods\\"));

        if (file.AllEntries != null)
        {
            AllRpfs.Add(file);
            if (!ismod)
            {
                AllNoModRpfs.Add(file);
            }
            if (isdlc)
            {
                DlcRpfs.Add(file);
                if (!ismod)
                {
                    DlcNoModRpfs.Add(file);
                }
            }
            else
            {
                if (ismod)
                {
                    ModRpfs.Add(file);
                }
                else
                {
                    BaseRpfs.Add(file);
                }
            }
            if (ismod)
            {
                ModRpfDict[file.Path.Substring(5)] = file;
            }

            RpfDict[file.Path] = file;

            foreach (RpfEntry entry in file.AllEntries)
            {
                try
                {
                    if (!string.IsNullOrEmpty(entry.Name))
                    {
                        if (ismod)
                        {
                            ModEntryDict[entry.Path] = entry;
                            ModEntryDict[entry.Path.Substring(5)] = entry;
                        }
                        else
                        {
                            EntryDict[entry.Path] = entry;
                        }

                        if (entry is RpfFileEntry)
                        {
                            RpfFileEntry fentry = entry as RpfFileEntry;
                            entry.NameHash = JenkHash.GenHashLower(entry.Name);
                            JenkIndex.Ensure(entry.Name, entry.NameHash);
                            int ind = entry.Name.LastIndexOf('.');
                            if (ind > 0)
                            {
                                var shortName = entry.GetShortNameSpan();
                                entry.ShortNameHash = JenkHash.GenHashLower(shortName);
                                if (entry.ShortNameHash != 0)
                                {
                                    JenkIndex.Ensure(shortName, entry.ShortNameHash);
                                    //EntryHashDict[entry.ShortNameHash] = entry;
                                }
                            }
                            else
                            {
                                entry.ShortNameHash = entry.NameHash;
                            }
                        }

                    }
                }
                catch (Exception ex)
                {
                    file.LastError = ex.ToString();
                    file.LastException = ex;
                    ErrorLog(entry.Path + ": " + ex.ToString());
                }
            }
        }

        if (file.Children != null)
        {
            foreach (RpfFile cfile in file.Children)
            {
                AddRpfFile(cfile, isdlc, ismod);
            }
        }
    }


    public RpfFile FindRpfFile(string path) => FindRpfFile(path, false);


    public RpfFile FindRpfFile(string path, bool exactPathOnly)
    {
        RpfFile file = null; //check the dictionary

        if (EnableMods && ModRpfDict.TryGetValue(path, out file))
        {
            return file;
        }

        if (RpfDict.TryGetValue(path, out file))
        {
            return file;
        }

        string lpath = path.ToLowerInvariant(); //try look at names etc
        foreach (RpfFile tfile in AllRpfs)
        {
            if (!exactPathOnly && tfile.NameEquals(lpath))
            {
                return tfile;
            }
            if (tfile.Path.Equals(lpath))
            {
                return tfile;
            }
        }

        return file;
    }


    public RpfEntry GetEntry(string path)
    {
        RpfEntry entry;
        string pathl = path.ToLowerInvariant();
        if (EnableMods && ModEntryDict.TryGetValue(path, out entry))
        {
            return entry;
        }
        EntryDict.TryGetValue(path, out entry);
        if (entry == null)
        {
            path = path.Replace("/", "\\");
            path = path.Replace("common:", "common.rpf", StringComparison.OrdinalIgnoreCase);
            if (EnableMods && ModEntryDict.TryGetValue(path, out entry))
            {
                return entry;
            }
            EntryDict.TryGetValue(path, out entry);
        }
        return entry;
    }
    public byte[] GetFileData(string path)
    {
        byte[] data = null;
        RpfFileEntry entry = GetEntry(path) as RpfFileEntry;
        if (entry != null)
        {
            data = entry.File.ExtractFile(entry);
        }
        return data;
    }
    
    public string GetFileUTF8Text(string path)
    {
        byte[] bytes = GetFileData(path);
        return TextUtil.GetUTF8Text(bytes);
    }
    public XmlDocument GetFileXml(string path)
    {
        XmlDocument doc = new XmlDocument();
        string text = GetFileUTF8Text(path);
        if (!string.IsNullOrEmpty(text))
        {
            doc.LoadXml(text);
        }
        return doc;
    }

    public T GetFile<T>(string path) where T : class, PackedFile, new()
    {
        T file = null;
        byte[] data = null;
        RpfFileEntry entry = GetEntry(path) as RpfFileEntry;
        if (entry is not null)
        {
            data = entry.File.ExtractFile(entry);
        }
        if (data is not null)
        {
            file = new T();
            file.Load(data, entry);
        }
        return file;
    }
    public T GetFile<T>(RpfEntry e) where T : class, PackedFile, new()
    {
        T file = null;
        byte[] data = null;
        RpfFileEntry entry = e as RpfFileEntry;
        if (entry is not null)
        {
            data = entry.File.ExtractFile(entry);
        }
        if (data is not null)
        {
            file = new T();
            file.Load(data, entry);
        }
        return file;
    }
    public bool LoadFile<T>(T file, RpfEntry e) where T : class, PackedFile
    {
        byte[] data = null;
        RpfFileEntry entry = e as RpfFileEntry;
        if (entry != null)
        {
            data = entry.File.ExtractFile(entry);
        }
        if (data is not null)
        {
            file.Load(data, entry);
            return true;
        }
        return false;
    }



    /// <summary>
    /// Loads a resource file through a pooled buffer (see <see cref="RpfFile.ExtractFileResourcePooled"/>). Only for
    /// file types whose Load copies out everything it keeps, rather than holding on to the data.
    /// </summary>
    public bool LoadResourceFilePooled<T>(T file, RpfEntry e) where T : class, PackedFile
    {
        if (e is RpfResourceFileEntry entry)
        {
            var data = entry.File.ExtractFileResourcePooled(entry);
            if (data is not null)
            {
                try
                {
                    file.Load(data, entry);
                    return true;
                }
                finally
                {
                    ArrayPool<byte>.Shared.Return(data);
                }
            }
        }
        return LoadFile(file, e);
    }



    public void BuildBaseJenkIndex()
    {
        Span<char> buffer = stackalloc char[256];
        // Many .ydd names share the prefix the numbered names below are made from (e.g. all of a ped's components),
        // and indexing them again for a prefix that's been done only finds them all there already.
        var lodPrefixes = new HashSet<string>(StringComparer.Ordinal).GetAlternateLookup<ReadOnlySpan<char>>();
        foreach (RpfFile file in AllRpfs)
        {
            try
            {
                JenkIndex.Ensure(file.Name);
                JenkIndex.EnsureLower(file.Name);
                foreach (RpfEntry entry in file.AllEntries)
                {
                    var name = entry.Name.AsSpan();
                    if (name.IsEmpty) continue;
                    //JenkIndex.Ensure(entry.Name);
                    //JenkIndex.Ensure(nlow);
                    int ind = name.LastIndexOf('.');
                    if (ind > 0)
                    {
                        JenkIndex.Ensure(name[..ind]);
                        JenkIndex.EnsureLower(name[..ind]);
                    }
                    else
                    {
                        JenkIndex.Ensure(name);
                        JenkIndex.EnsureLower(name);
                    }
                    if (BuildExtendedJenkIndex)
                    {
                        if (name.EndsWith(".ydr", StringComparison.OrdinalIgnoreCase))// || nlow.EndsWith(".yft")) //do yft's get lods?
                        {
                            var sname = name[..(name.Length - 4)];
                            sname.CopyTo(buffer);
                            "_loda".CopyTo(buffer.Slice(sname.Length));
                            JenkIndex.EnsureLower(buffer.Slice(0, sname.Length + "_lod".Length));
                            JenkIndex.EnsureLower(buffer.Slice(0, sname.Length + "_loda".Length));
                            buffer[sname.Length + 4] = 'b';
                            JenkIndex.EnsureLower(buffer.Slice(0, sname.Length + "_lodb".Length));
                        }
                        if (name.EndsWith(".ydd", StringComparison.OrdinalIgnoreCase))
                        {
                            if (name.EndsWith("_children.ydd", StringComparison.OrdinalIgnoreCase))
                            {
                                var strn = name[..(name.Length - 13)];
                                JenkIndex.EnsureLower(strn);
                                strn.CopyTo(buffer);
                                "_loda".CopyTo(buffer.Slice(strn.Length));
                                JenkIndex.EnsureLower(buffer.Slice(0, strn.Length + "_lod".Length));
                                JenkIndex.EnsureLower(buffer.Slice(0, strn.Length + "_loda".Length));
                                buffer[strn.Length + 4] = 'b';
                                JenkIndex.EnsureLower(buffer.Slice(0, strn.Length + "_lodb".Length));
                            }
                            var idx = name.LastIndexOf('_');
                            if (idx > 0)
                            {
                                var str1 = name[..idx];
                                var idx2 = str1.LastIndexOf('_');
                                if (idx2 > 0 && lodPrefixes.Add(str1[..idx2]))
                                {
                                    var str2 = str1[..idx2];
                                    buffer.TryWrite($"{str2}_lod", out var charsWritten);
                                    JenkIndex.EnsureLower(buffer.Slice(0, charsWritten));
                                    var maxi = 100;
                                    for (int i = 1; i <= maxi; i++)
                                    {
                                        var str3 = buffer.TryWrite($"{str2}_{i:D2}", out charsWritten);
                                        //JenkIndex.Ensure(str3);
                                        JenkIndex.EnsureLower(buffer.Slice(0, charsWritten));
                                    }
                                }
                            }
                        }
                        if (name.EndsWith(".sps", StringComparison.OrdinalIgnoreCase))
                        {
                            JenkIndex.EnsureLower(name);//for shader preset filename hashes!
                        }
                        if (name.EndsWith(".awc", StringComparison.OrdinalIgnoreCase)) //create audio container path hashes...
                        {
                            string[] parts = entry.Path.Split('\\');
                            int pl = parts.Length;
                            if (pl > 2)
                            {
                                string fn = parts[pl - 1];
                                string fd = parts[pl - 2];
                                string hpath = fn[..^4];
                                if (fd.EndsWith(".rpf"))
                                {
                                    fd = fd[..^4];
                                }
                                hpath = fd + "/" + hpath;
                                if (parts[pl - 3] != "sfx")
                                { }//no hit

                                JenkIndex.Ensure(hpath);
                            }
                        }
                        if (name.EndsWith(".nametable", StringComparison.OrdinalIgnoreCase))
                        {
                            RpfBinaryFileEntry binfe = entry as RpfBinaryFileEntry;
                            if (binfe != null)
                            {
                                Span<byte> data = file.ExtractFile(binfe);
                                if (!data.IsEmpty)
                                {
                                    Span<byte> remaining = data;
                                    while (remaining.Length > 0)
                                    {
                                        var index = remaining.IndexOf<byte>(0);
                                        if (index < 0)
                                            break;
                                        var str = Encoding.ASCII.GetString(remaining[..index]);
                                        if (!string.IsNullOrEmpty(str))
                                        {
                                            JenkIndex.Ensure(str);
                                        }
                                        remaining = remaining[(index + 1)..];
                                    }
                                }
                            }
                            else
                            { }
                        }
                    }
                }

            }
            catch(Exception ex)
            {
                Trace.TraceError(ex.ToString());
                //failing silently!! not so good really
            }
        }

        for (int i = 0; i < 100; i++)
        {
            JenkIndex.Ensure(i.ToString("00"));
        }


        var path = System.Reflection.Assembly.GetExecutingAssembly().Location;
        var dir = Path.GetDirectoryName(path);
        var fpath = Path.Combine(dir, "strings.txt");
        if (File.Exists(fpath))
        {
            var lines = File.ReadAllLines(fpath);
            if (lines != null)
            {
                foreach (var line in lines)
                {
                    var str = line?.Trim();
                    if (string.IsNullOrEmpty(str)) continue;
                    if (str.StartsWith("//")) continue;
                    JenkIndex.Ensure(str);
                }
            }
        }

    }

}