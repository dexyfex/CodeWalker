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

    public void Init(string folder, bool gen9, Action<string> updateStatus, bool rootOnly = false, bool buildIndex = true)
    {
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

                rf.ScanStructure();

                if (rf.LastException != null) //incase of corrupted rpf (or renamed NG encrypted RPF)
                {
                    return;
                }

                scanned[i] = rf;
            }
            catch (Exception ex)
            {
                Trace.TraceError($"{rpfpath}: {ex}");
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
                    Trace.TraceError($"{rf.FilePath}: {ex}");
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
                    Trace.TraceError(entry.Path + ": " + ex);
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
        // First each file's strings are listed, in parallel, as their hashes and how to make them.
        var files = new JenkIndexStrings[AllRpfs.Count];
        Parallel.For(0, AllRpfs.Count, i => files[i] = JenkIndexStrings.ForFile(AllRpfs[i], BuildExtendedJenkIndex));
        var extra = JenkIndexStrings.ForExtraStrings();

        // Then they're added, which is most of the work, split between threads by hash: each one goes through all the
        // lists in order but only adds the strings whose hash is in its shard. The strings for any one hash are still
        // tried in the same order, so where two collide the same one wins, and the index comes out the same as when it
        // was built on one thread.
        int shardCount = Environment.ProcessorCount;
        Parallel.For(0, shardCount, shard =>
        {
            var buffer = new char[256];
            foreach (var file in files)
            {
                file.AddTo(shard, shardCount, buffer);
            }
            extra.AddTo(shard, shardCount, buffer);
        });
    }

    /// <summary>
    /// The strings <see cref="BuildBaseJenkIndex"/> indexes for an RPF file (or the extra strings), in order. Each is
    /// kept as its hash and a way to make it, so only the ones that get added are made.
    /// </summary>
    private sealed class JenkIndexStrings
    {
        private enum Kind : byte
        {
            FileName,
            FileNameLower,
            Name, // entry name without the extension
            NameLower,
            YdrLod, // .ydr name without the extension, with the suffix in Arg
            YddChildren, // _children.ydd name without "_children.ydd"
            YddChildrenLod, // that with the suffix in Arg
            YddPrefixLod, // .ydd name up to its second last '_', with "_lod"
            YddPrefixNumber, // that with "_{Arg:D2}"
            Sps,
            AwcPath, // strings[Arg]
            Nametable, // the string at offset Arg in the entry's nametable
            String, // strings[Arg]
        }

        /// <summary>A string by its hash, and how to make it from the file: of the Kind, from entry Entry, and Arg.</summary>
        private readonly record struct Recipe(uint Hash, Kind Kind, int Entry, int Arg);

        private static readonly string[] LodSuffixes = ["_lod", "_loda", "_lodb"];

        private readonly RpfFile? file;
        private readonly List<Recipe> recipes;
        private readonly List<string> strings = new();
        private readonly Dictionary<int, byte[]> nametables = new();
        /// <summary>What stopped the file's strings being listed: the ones after it weren't indexed.</summary>
        private Exception? error;

        private JenkIndexStrings(RpfFile? file)
        {
            this.file = file;
            // two names per entry, and more for some in the extended index
            recipes = new List<Recipe>(2 + 2 * (file?.AllEntries?.Count ?? 0));
        }

        private void Add(uint hash, Kind kind, int entry = 0, int arg = 0)
        {
            if (hash == 0) return; // never indexed
            recipes.Add(new Recipe(hash, kind, entry, arg));
        }

        public static JenkIndexStrings ForFile(RpfFile file, bool extended)
        {
            var list = new JenkIndexStrings(file);
            try
            {
                list.ListFileStrings(extended);
            }
            catch (Exception ex)
            {
                list.error = ex;
            }
            return list;
        }

        /// <summary>The numbers 00 to 99, and the strings from strings.txt next to the assembly, if it's there.</summary>
        public static JenkIndexStrings ForExtraStrings()
        {
            var list = new JenkIndexStrings(null);
            for (int i = 0; i < 100; i++)
            {
                list.AddString(i.ToString("00"));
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
                        list.AddString(str);
                    }
                }
            }
            return list;
        }

        private void AddString(string str)
        {
            Add(JenkHash.GenHash(str), Kind.String, arg: strings.Count);
            strings.Add(str);
        }

        private void ListFileStrings(bool extended)
        {
            Span<char> buffer = stackalloc char[256];
            Span<char> digits = stackalloc char[3];
            // Many .ydd names share the prefix the numbered names below are made from (e.g. all of a ped's components),
            // and listing them again for a prefix that's been done would only find them all indexed already.
            var lodPrefixes = new HashSet<string>(StringComparer.Ordinal).GetAlternateLookup<ReadOnlySpan<char>>();

            Add(JenkHash.GenHash(file!.Name), Kind.FileName);
            Add(JenkHash.GenHashLower(file.Name), Kind.FileNameLower);
            var entries = file.AllEntries;
            for (int e = 0; e < entries.Count; e++)
            {
                var entry = entries[e];
                var name = entry.Name.AsSpan();
                if (name.IsEmpty) continue;
                //JenkIndex.Ensure(entry.Name);
                //JenkIndex.Ensure(nlow);
                var indexedName = GetIndexedName(name);
                Add(JenkHash.GenHash(indexedName), Kind.Name, e);
                Add(JenkHash.GenHashLower(indexedName), Kind.NameLower, e);
                if (!extended)
                {
                    continue;
                }
                if (name.EndsWith(".ydr", StringComparison.OrdinalIgnoreCase))// || nlow.EndsWith(".yft")) //do yft's get lods?
                {
                    var sname = name[..(name.Length - 4)];
                    sname.CopyTo(buffer);
                    "_loda".CopyTo(buffer.Slice(sname.Length)); // throws for names too long for the buffer, as it did
                    var hash = JenkHash.AppendLower(JenkHash.AppendLower(0, sname), "_lod");
                    Add(JenkHash.FinishHash(hash), Kind.YdrLod, e, 0);
                    Add(JenkHash.FinishHash(JenkHash.AppendLower(hash, "a")), Kind.YdrLod, e, 1);
                    Add(JenkHash.FinishHash(JenkHash.AppendLower(hash, "b")), Kind.YdrLod, e, 2);
                }
                if (name.EndsWith(".ydd", StringComparison.OrdinalIgnoreCase))
                {
                    if (name.EndsWith("_children.ydd", StringComparison.OrdinalIgnoreCase))
                    {
                        var strn = name[..(name.Length - 13)];
                        Add(JenkHash.GenHashLower(strn), Kind.YddChildren, e);
                        strn.CopyTo(buffer);
                        "_loda".CopyTo(buffer.Slice(strn.Length));
                        var hash = JenkHash.AppendLower(JenkHash.AppendLower(0, strn), "_lod");
                        Add(JenkHash.FinishHash(hash), Kind.YddChildrenLod, e, 0);
                        Add(JenkHash.FinishHash(JenkHash.AppendLower(hash, "a")), Kind.YddChildrenLod, e, 1);
                        Add(JenkHash.FinishHash(JenkHash.AppendLower(hash, "b")), Kind.YddChildrenLod, e, 2);
                    }
                    var str2 = GetYddPrefix(name);
                    if (!str2.IsEmpty && lodPrefixes.Add(str2))
                    {
                        // "{str2}_lod" and "{str2}_01" to "{str2}_100", where they fit the 256 char buffer they were
                        // written to
                        var prefixHash = JenkHash.AppendLower(JenkHash.AppendLower(0, str2), "_");
                        if (str2.Length + "_lod".Length <= buffer.Length)
                        {
                            Add(JenkHash.FinishHash(JenkHash.AppendLower(prefixHash, "lod")), Kind.YddPrefixLod, e);
                        }
                        var maxi = 100;
                        for (int i = 1; i <= maxi; i++)
                        {
                            i.TryFormat(digits, out var digitCount, "D2");
                            if (str2.Length + 1 + digitCount > buffer.Length) continue;
                            Add(JenkHash.FinishHash(JenkHash.AppendLower(prefixHash, digits[..digitCount])), Kind.YddPrefixNumber, e, i);
                        }
                    }
                }
                if (name.EndsWith(".sps", StringComparison.OrdinalIgnoreCase))
                {
                    Add(JenkHash.GenHashLower(name), Kind.Sps, e);//for shader preset filename hashes!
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

                        Add(JenkHash.GenHash(hpath), Kind.AwcPath, e, strings.Count);
                        strings.Add(hpath);
                    }
                }
                if (name.EndsWith(".nametable", StringComparison.OrdinalIgnoreCase))
                {
                    RpfBinaryFileEntry binfe = entry as RpfBinaryFileEntry;
                    if (binfe != null)
                    {
                        byte[] data = file.ExtractFile(binfe);
                        if (data is not null)
                        {
                            nametables[e] = data;
                            int offset = 0;
                            while (offset < data.Length)
                            {
                                var length = data.AsSpan(offset).IndexOf<byte>(0);
                                if (length < 0)
                                    break;
                                if (length > 0)
                                {
                                    Add(HashAscii(data.AsSpan(offset, length)), Kind.Nametable, e, offset);
                                }
                                offset += length + 1;
                            }
                        }
                    }
                    else
                    { }
                }
            }
        }

        /// <summary>A .ydd name up to its second last '_', which numbered names are made from, or empty if it hasn't got one.</summary>
        private static ReadOnlySpan<char> GetYddPrefix(ReadOnlySpan<char> name)
        {
            var idx = name.LastIndexOf('_');
            if (idx <= 0) return default;
            var str1 = name[..idx];
            var idx2 = str1.LastIndexOf('_');
            return idx2 > 0 ? str1[..idx2] : default;
        }

        /// <summary>The hash of <c>Encoding.ASCII.GetString(bytes)</c>, without making the string.</summary>
        private static uint HashAscii(ReadOnlySpan<byte> bytes)
        {
            uint h = 0;
            foreach (var b in bytes)
            {
                h += b < 0x80 ? b : (byte)'?'; // what Encoding.ASCII decodes non-ASCII bytes to
                h += h << 10;
                h ^= h >> 6;
            }
            return JenkHash.FinishHash(h);
        }

        /// <summary>Adds the strings whose hash is in shard <paramref name="shard"/> of <paramref name="shardCount"/> to the JenkIndex, unless their hash is there already.</summary>
        public void AddTo(int shard, int shardCount, char[] buffer)
        {
            foreach (var recipe in recipes)
            {
                var hash = recipe.Hash;
                if (hash % (uint)shardCount != (uint)shard || JenkIndex.Index.ContainsKey(hash))
                {
                    continue;
                }
                var lower = recipe.Kind is not (Kind.FileName or Kind.Name or Kind.AwcPath or Kind.Nametable or Kind.String);
                if (recipe.Kind is Kind.AwcPath or Kind.String)
                {
                    JenkIndex.Ensure(strings[recipe.Arg], hash);
                }
                else if (recipe.Kind is Kind.Nametable)
                {
                    var data = nametables[recipe.Entry].AsSpan(recipe.Arg);
                    JenkIndex.Ensure(Encoding.ASCII.GetString(data[..data.IndexOf<byte>(0)]), hash);
                }
                else if (lower)
                {
                    JenkIndex.EnsureLower(MakeString(recipe, buffer), hash);
                }
                else
                {
                    JenkIndex.Ensure(MakeString(recipe, buffer), hash);
                }
            }
            if (error is not null && shard == 0)
            {
                Trace.TraceError(error.ToString());
                //failing silently!! not so good really
            }
        }

        /// <summary>The string of a recipe of the file and entry kinds, before it's lowercased where that kind is.</summary>
        private ReadOnlySpan<char> MakeString(Recipe recipe, Span<char> buffer)
        {
            if (recipe.Kind is Kind.FileName or Kind.FileNameLower)
            {
                return file!.Name;
            }
            var name = file!.AllEntries![recipe.Entry].Name.AsSpan();
            switch (recipe.Kind)
            {
                case Kind.Name:
                case Kind.NameLower:
                    return GetIndexedName(name);
                case Kind.YdrLod:
                    return Concat(name[..(name.Length - 4)], LodSuffixes[recipe.Arg], buffer);
                case Kind.YddChildren:
                    return name[..(name.Length - 13)];
                case Kind.YddChildrenLod:
                    return Concat(name[..(name.Length - 13)], LodSuffixes[recipe.Arg], buffer);
                case Kind.YddPrefixLod:
                    return Concat(GetYddPrefix(name), "_lod", buffer);
                case Kind.YddPrefixNumber:
                    buffer.TryWrite($"{GetYddPrefix(name)}_{recipe.Arg:D2}", out var charsWritten);
                    return buffer[..charsWritten];
                case Kind.Sps:
                    return name;
                default:
                    throw new InvalidOperationException($"{recipe.Kind} isn't made from the name");
            }
        }

        private static ReadOnlySpan<char> Concat(ReadOnlySpan<char> a, ReadOnlySpan<char> b, Span<char> buffer)
        {
            a.CopyTo(buffer);
            b.CopyTo(buffer[a.Length..]);
            return buffer[..(a.Length + b.Length)];
        }
    }

    /// <summary>An entry's name as it's indexed, without its extension.</summary>
    private static ReadOnlySpan<char> GetIndexedName(ReadOnlySpan<char> name)
    {
        int ind = name.LastIndexOf('.');
        return ind > 0 ? name[..ind] : name;
    }

}