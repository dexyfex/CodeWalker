using CodeWalker.Core.GameFiles.Utils;
using CommunityToolkit.HighPerformance;
using CodeWalker.Mathematics;
using System.Numerics;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime;
using System.Runtime.CompilerServices;
using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Xml;


[module: SkipLocalsInit]
namespace CodeWalker.GameFiles;

public sealed partial class GameFileCache
{
    /// <summary>
    /// The RPF manager, which only exists once <see cref="Init()"/> has started. Throws when read before that.
    /// </summary>
    public RpfManager RpfMan
    {
        get => rpfMan ?? throw new InvalidOperationException($"{nameof(GameFileCache)} has no {nameof(RpfManager)} yet, call {nameof(Init)} first.");
        private set => rpfMan = value;
    }
    private RpfManager? rpfMan;

    /// <summary>
    /// Reports loading progress, for the code loading this cache (and the world data that uses it) to show.
    /// </summary>
    public Action<string> UpdateStatus { get; }
    public const int MaxItemsPerLoop = 10; //to keep things flowing...

    private ConcurrentQueue<GameFile> requestQueue = new ConcurrentQueue<GameFile>();

    public static GameFileCache? Instance { get; set; }

    ////dynamic cache
    private Cache<GameFileCacheKey, GameFile> mainCache;
    public volatile bool IsInited = false;

    private volatile bool archetypesLoaded = false;
    private Dictionary<uint, BaseArchetype> archetypeDict = new ();
    private Dictionary<uint, RpfFileEntry> textureLookup = new ();
    private Dictionary<MetaHash, MetaHash> textureParents;
    private Dictionary<MetaHash, MetaHash> hdtexturelookup;

    private readonly Lock updateSyncRoot = new ();
    private readonly Lock requestSyncRoot = new ();
    private readonly Lock textureSyncRoot = new (); //for the texture lookup.


    private Dictionary<GameFileCacheKey, GameFile> projectFiles = new (); //for cache files loaded in project window: ydr,ydd,ytd,yft
    private Dictionary<uint, BaseArchetype> projectArchetypes = new (); //used to override archetypes in world view with project ones




    //static indexes
    public Dictionary<uint, RpfFileEntry> YdrDict { get; private set; }
    public Dictionary<uint, RpfFileEntry> YddDict { get; private set; }
    public Dictionary<uint, RpfFileEntry> YtdDict { get; private set; }
    public Dictionary<uint, RpfFileEntry> YmapDict { get; private set; }
    public Dictionary<uint, RpfFileEntry> YftDict { get; private set; }
    public Dictionary<uint, RpfFileEntry> YbnDict { get; private set; }
    public Dictionary<uint, RpfFileEntry> YcdDict { get; private set; }
    public Dictionary<uint, RpfFileEntry> YedDict { get; private set; }
    public Dictionary<uint, RpfFileEntry> YnvDict { get; private set; }
    public Dictionary<uint, RpfFileEntry> Gxt2Dict { get; private set; }


    public Dictionary<uint, RpfFileEntry> AllYmapsDict { get; private set; }


    //static cached data loaded at init
    public Dictionary<uint, YtypFile> YtypDict { get; set; }

    public List<CacheDatFile> AllCacheFiles { get; set; }
    public Dictionary<uint, MapDataStoreNode> YmapHierarchyDict { get; set; }

    public List<YmfFile> AllManifests { get; set; }


    public bool EnableDlc { get; set; } = false;//true;//
    public bool EnableMods { get; set; } = false;

    public List<string> DlcPaths { get; set; } = new List<string>();
    public List<RpfFile> DlcActiveRpfs { get; set; } = new List<RpfFile>();
    public List<DlcSetupFile> DlcSetupFiles { get; set; } = new List<DlcSetupFile>();
    public List<DlcExtraFolderMountFile> DlcExtraFolderMounts { get; set; } = new List<DlcExtraFolderMountFile>();
    public Dictionary<string, string> DlcPatchedPaths { get; set; } = new Dictionary<string, string>();
    public List<string> DlcCacheFileList { get; set; } = new List<string>();
    public List<string> DlcNameList { get; set; } = new List<string>();
    public string SelectedDlc { get; set; } = string.Empty;

    public Dictionary<string, RpfFile> ActiveMapRpfFiles { get; set; } = new Dictionary<string, RpfFile>();

    public Dictionary<uint, World.TimecycleMod> TimeCycleModsDict = new Dictionary<uint, World.TimecycleMod>();

    public Dictionary<MetaHash, VehicleInitData> VehiclesInitDict { get; set; }
    public Dictionary<MetaHash, CPedModelInfo__InitData> PedsInitDict { get; set; }
    /// <summary>Each ped's variation collections: the base game's first, then the DLCs'.</summary>
    public Dictionary<MetaHash, PedVariationCollection[]> PedVariationCollections { get; set; }
    public Dictionary<MetaHash, PedFile> PedVariationsDict { get; set; }
    public Dictionary<MetaHash, Dictionary<MetaHash, RpfFileEntry>> PedDrawableDicts { get; set; }
    public Dictionary<MetaHash, Dictionary<MetaHash, RpfFileEntry>> PedTextureDicts { get; set; }
    public Dictionary<MetaHash, Dictionary<MetaHash, RpfFileEntry>> PedClothDicts { get; set; }


    public List<RelFile> AudioDatRelFiles = new List<RelFile>();
    public Dictionary<MetaHash, RelData> AudioConfigDict = new Dictionary<MetaHash, RelData>();
    public Dictionary<MetaHash, RelData> AudioSpeechDict = new Dictionary<MetaHash, RelData>();
    public Dictionary<MetaHash, RelData> AudioSynthsDict = new Dictionary<MetaHash, RelData>();
    public Dictionary<MetaHash, RelData> AudioMixersDict = new Dictionary<MetaHash, RelData>();
    public Dictionary<MetaHash, RelData> AudioCurvesDict = new Dictionary<MetaHash, RelData>();
    public Dictionary<MetaHash, RelData> AudioCategsDict = new Dictionary<MetaHash, RelData>();
    public Dictionary<MetaHash, RelData> AudioSoundsDict = new Dictionary<MetaHash, RelData>();
    public Dictionary<MetaHash, RelData> AudioGameDict = new Dictionary<MetaHash, RelData>();



    public List<RpfFile> BaseRpfs { get; private set; }
    public List<RpfFile> AllRpfs { get; private set; }
    public List<RpfFile> DlcRpfs { get; private set; }

    public bool DoFullStringIndex = false;
    public bool BuildExtendedJenkIndex = true;
    public bool LoadArchetypes = true;
    public bool LoadVehicles = true;
    public bool LoadPeds = true;
    public bool LoadAudio = true;
    private bool PreloadedMode = false;

    private bool GTAGen9;
    private string GTAFolder;
    private string ExcludeFolders;



    public int QueueLength => requestQueue.Count;
    public int ItemCount => mainCache.Count;
    public long MemoryUsage => mainCache.CurrentMemoryUsage;



    public GameFileCache(long size, double cacheTime, string folder, bool gen9, string dlc, bool mods, string excludeFolders, Action<string> updateStatus)
    {
        Instance = this;
        UpdateStatus = updateStatus;
        mainCache = new Cache<GameFileCacheKey, GameFile>(size, cacheTime);//2GB is good as default
        SelectedDlc = dlc;
        EnableDlc = !string.IsNullOrEmpty(SelectedDlc);
        EnableMods = mods;
        GTAGen9 = gen9;
        GTAFolder = folder;
        ExcludeFolders = excludeFolders;
    }


    public void Clear()
    {
        IsInited = false;

        lock (requestSyncRoot)
        {
            mainCache.Clear();
        }

        textureLookup.Clear();

        GameFile queueclear;
        while (requestQueue.TryDequeue(out queueclear))
        {
            queueclear.LoadQueued = false;
        } //empty the old queue out...
    }

    public void Init()
    {
        Clear();


        if (rpfMan is null)
        {
            //EnableDlc = !string.IsNullOrEmpty(SelectedDlc);



            RpfMan = new RpfManager();
            RpfMan.ExcludePaths = GetExcludePaths();
            RpfMan.EnableMods = EnableMods;
            RpfMan.BuildExtendedJenkIndex = BuildExtendedJenkIndex;
            using (StartupTrace.Phase("RpfManager.Init")) RpfMan.Init(GTAFolder, GTAGen9, UpdateStatus);//, true);


            using (StartupTrace.Phase("GameFileCache.InitGlobal")) InitGlobal();

            using (StartupTrace.Phase("GameFileCache.InitDlc")) InitDlc();



            //RE test area!
            //TestAudioRels();
            //TestAudioYmts();
            //TestAudioAwcs();
            //TestMetas();
            //TestPsos();
            //TestRbfs();
            //TestCuts();
            //TestYlds();
            //TestYeds();
            //TestYcds();
            //TestYtds();
            //TestYbns();
            //TestYdrs();
            //TestYdds();
            //TestYfts();
            //TestYpts();
            //TestYnvs();
            //TestYvrs();
            //TestYwrs();
            //TestYmaps();
            //TestYpdbs();
            //TestYfds();
            //TestMrfs();
            //TestFxcs();
            //TestPlacements();
            //TestDrawables();
            //TestCacheFiles();
            //TestHeightmaps();
            //TestWatermaps();
            //GetShadersXml();
            //GetShadersLegacyConversionXml();
            //GetShadersGen9ConversionXml();
            //GetArchetypeTimesList();
            //string typestr = PsoTypes.GetTypesString();
        }
        else
        {
            GC.Collect(); //try free up some of the previously used memory..
        }

        UpdateStatus("Scan complete");


        IsInited = true;
    }
    public void Init(List<RpfFile> allRpfs)
    {
        Clear();

        PreloadedMode = true;
        EnableDlc = true;//just so everything (mainly archetypes) will load..
        EnableMods = false;
        RpfMan = new RpfManager(); //try not to use this in this mode...
        RpfMan.Init(allRpfs, GTAGen9);

        AllRpfs = allRpfs;
        BaseRpfs = allRpfs;
        DlcRpfs = new List<RpfFile>();

        UpdateStatus("Building global dictionaries...");
        try
        {
            InitGlobalDicts();
        }
        catch(Exception ex)
        {
            Trace.TraceError(ex.ToString());
        }
            

        UpdateStatus("Loading manifests...");
        InitManifestDicts();

        UpdateStatus("Loading global texture list...");
        InitGtxds();

        UpdateStatus("Loading archetypes...");
        InitArchetypeDicts();

        UpdateStatus("Loading strings...");
        InitStringDicts();

        UpdateStatus("Loading audio...");
        InitAudio();

        GCSettings.LargeObjectHeapCompactionMode = GCLargeObjectHeapCompactionMode.CompactOnce;
        GC.Collect(2, GCCollectionMode.Forced, true, true);
        IsInited = true;
    }

    private void InitGlobal()
    {
        BaseRpfs = GetModdedRpfList(RpfMan.BaseRpfs);
        AllRpfs = GetModdedRpfList(RpfMan.AllRpfs);
        DlcRpfs = GetModdedRpfList(RpfMan.DlcRpfs);

        UpdateStatus("Building global dictionaries...");
        using (StartupTrace.Phase("GameFileCache.InitGlobalDicts")) InitGlobalDicts();
    }

    private void InitDlc()
    {

        UpdateStatus("Building DLC List...");
        using (StartupTrace.Phase("GameFileCache.InitDlcList")) InitDlcList();

        UpdateStatus("Building active RPF dictionary...");
        using (StartupTrace.Phase("GameFileCache.InitActiveMapRpfFiles")) InitActiveMapRpfFiles();

        // Everything below only reads the RPF lists and ActiveMapRpfFiles/DlcActiveRpfs and writes its own fields, so
        // it runs in parallel. The only dependency is InitMapCaches on YmapDict from InitMapDicts. Slowest first.
        UpdateStatus("Loading game data...");
        RunInParallel(
            () => { using (StartupTrace.Phase("GameFileCache.InitVehicles")) InitVehicles(); },
            () => { using (StartupTrace.Phase("GameFileCache.InitPeds")) InitPeds(); },
            () => { using (StartupTrace.Phase("GameFileCache.InitAudio")) InitAudio(); },
            () => { using (StartupTrace.Phase("GameFileCache.InitArchetypeDicts")) InitArchetypeDicts(); },
            () => { using (StartupTrace.Phase("GameFileCache.InitGtxds")) InitGtxds(); },
            () => { using (StartupTrace.Phase("GameFileCache.InitManifestDicts")) InitManifestDicts(); },
            () =>
            {
                using (StartupTrace.Phase("GameFileCache.InitMapDicts")) InitMapDicts();
                using (StartupTrace.Phase("GameFileCache.InitMapCaches")) InitMapCaches();
            },
            () => { using (StartupTrace.Phase("GameFileCache.InitStringDicts")) InitStringDicts(); });

    }

    /// <summary>Runs the actions in parallel and rethrows the first failure as itself rather than as an AggregateException.</summary>
    private static void RunInParallel(params Action[] actions)
    {
        try
        {
            Parallel.Invoke(actions);
        }
        catch (AggregateException ex)
        {
            ExceptionDispatchInfo.Throw(ex.InnerExceptions[0]);
        }
    }

    private void InitDlcList()
    {
        //if (!EnableDlc) return;

        string dlclistpath = "update\\update.rpf\\common\\data\\dlclist.xml";
        //if (!EnableDlc)
        //{
        //    dlclistpath = "common.rpf\\data\\dlclist.xml";
        //}
        var dlclistxml = RpfMan.GetFileXml(dlclistpath);

        DlcPaths.Clear();
        if ((dlclistxml == null) || (dlclistxml.DocumentElement == null))
        {
            Trace.TraceError("InitDlcList: Couldn't load " + dlclistpath + ".");
        }
        else
        {
            foreach (XmlNode pathsnode in dlclistxml.DocumentElement)
            {
                foreach (XmlNode itemnode in pathsnode.ChildNodes)
                {
                    if (itemnode.NodeType != XmlNodeType.Element) continue;
                    DlcPaths.Add(itemnode.InnerText.ToLowerInvariant().Replace('\\', '/').Replace("platform:", "x64"));
                }
            }
        }


        //get dlc path names in the appropriate format for reference by the dlclist paths
        Dictionary<string, RpfFile> dlcDict = new Dictionary<string, RpfFile>();
        Dictionary<string, RpfFile> dlcDict2 = new Dictionary<string, RpfFile>();
        foreach (RpfFile dlcrpf in DlcRpfs)
        {
            if (dlcrpf == null) continue;
            if (dlcrpf.NameLower == "dlc.rpf")
            {
                string path = GetDlcRpfVirtualPath(dlcrpf.Path);
                string name = GetDlcNameFromPath(dlcrpf.Path);
                dlcDict[path] = dlcrpf;
                dlcDict2[name] = dlcrpf;
            }
        }




        //find all the paths for patched files in update.rpf and build the dict
        DlcPatchedPaths.Clear();
        string updrpfpath = "update\\update.rpf";
        var updrpffile = RpfMan.FindRpfFile(updrpfpath);

        if (updrpffile != null)
        {
            XmlDocument updsetupdoc = RpfMan.GetFileXml(updrpfpath + "\\setup2.xml");
            DlcSetupFile updsetupfile = new DlcSetupFile();
            updsetupfile.Load(updsetupdoc);

            XmlDocument updcontentdoc = RpfMan.GetFileXml(updrpfpath + "\\" + updsetupfile.datFile);
            DlcContentFile updcontentfile = new DlcContentFile();
            updcontentfile.Load(updcontentdoc);

            updsetupfile.DlcFile = updrpffile;
            updsetupfile.ContentFile = updcontentfile;
            updcontentfile.DlcFile = updrpffile;

            updsetupfile.deviceName = "update";
            updcontentfile.LoadDicts(updsetupfile, RpfMan, this);

            if (updcontentfile.ExtraTitleUpdates != null)
            {
                foreach (var tumount in updcontentfile.ExtraTitleUpdates.Mounts)
                {
                    var lpath = tumount.Path.ToLowerInvariant();
                    var relpath = lpath.Replace('/', '\\').Replace("update:\\", "");
                    var dlcname = GetDlcNameFromPath(relpath);
                    RpfFile dlcfile;
                    dlcDict2.TryGetValue(dlcname, out dlcfile);
                    if (dlcfile == null)
                    { continue; }
                    var dlcpath = dlcfile.Path + "\\";
                    var files = updrpffile.GetFiles(relpath, true);
                    foreach (var file in files)
                    {
                        var fpath = file.Path;
                        var frelpath = fpath.Replace(updrpfpath, "update:").Replace('\\', '/').Replace(lpath, dlcpath).Replace('/', '\\');
                        if (frelpath.StartsWith("mods\\"))
                        {
                            frelpath = frelpath[5..];
                        }
                        DlcPatchedPaths[frelpath] = fpath;
                    }
                }
            }
        }
        else
        {
            Trace.TraceError("InitDlcList: update.rpf not found!");
        }




        DlcSetupFiles.Clear();
        DlcExtraFolderMounts.Clear();

        foreach (string path in DlcPaths)
        {
            RpfFile dlcfile;
            if (dlcDict.TryGetValue(path, out dlcfile))
            {
                try
                {
                    string setuppath = GetDlcPatchedPath(dlcfile.Path + "\\setup2.xml");
                    XmlDocument setupdoc = RpfMan.GetFileXml(setuppath);
                    DlcSetupFile setupfile = new DlcSetupFile();
                    setupfile.Load(setupdoc);

                    string contentpath = GetDlcPatchedPath(dlcfile.Path + "\\" + setupfile.datFile);
                    XmlDocument contentdoc = RpfMan.GetFileXml(contentpath);
                    DlcContentFile contentfile = new DlcContentFile();
                    contentfile.Load(contentdoc);

                    setupfile.DlcFile = dlcfile;
                    setupfile.ContentFile = contentfile;
                    contentfile.DlcFile = dlcfile;

                    contentfile.LoadDicts(setupfile, RpfMan, this);
                    foreach (var extramount in contentfile.ExtraMounts.Values)
                    {
                        DlcExtraFolderMounts.Add(extramount);
                    }

                    DlcSetupFiles.Add(setupfile);

                }
                catch (Exception ex)
                {
                    Trace.TraceError("InitDlcList: Error processing DLC " + path + "\n" + ex.ToString());
                }
            }
        }

        //load the DLC in the correct order.... 
        DlcSetupFiles = DlcSetupFiles.OrderBy(o => o.order).ToList();


        DlcNameList.Clear();
        foreach (var sfile in DlcSetupFiles)
        {
            if ((sfile == null) || (sfile.DlcFile == null)) continue;
            DlcNameList.Add(GetDlcNameFromPath(sfile.DlcFile.Path));
        }

        if (DlcNameList.Count > 0)
        {
            if (string.IsNullOrEmpty(SelectedDlc))
            {
                SelectedDlc = DlcNameList[DlcNameList.Count - 1];
            }
        }
    }

    private void InitImagesMetas()
    {
        //currently not used..

        ////parse images.meta
        //string imagesmetapath = "common.rpf\\data\\levels\\gta5\\images.meta";
        //if (EnableDlc)
        //{
        //    imagesmetapath = "update\\update.rpf\\common\\data\\levels\\gta5\\images.meta";
        //}
        //var imagesmetaxml = RpfMan.GetFileXml(imagesmetapath);
        //var imagesnodes = imagesmetaxml.DocumentElement.ChildNodes;
        //List<DlcContentDataFile> imagedatafilelist = new List<DlcContentDataFile>();
        //Dictionary<string, DlcContentDataFile> imagedatafiles = new Dictionary<string, DlcContentDataFile>();
        //foreach (XmlNode node in imagesnodes)
        //{
        //    DlcContentDataFile datafile = new DlcContentDataFile(node);
        //    string fname = datafile.filename.ToLower();
        //    fname = fname.Replace('\\', '/');
        //    imagedatafiles[fname] = datafile;
        //    imagedatafilelist.Add(datafile);
        //}


        //filter ActiveMapFiles based on images.meta?

        //DlcContentDataFile imagesdata;
        //if (imagedatafiles.TryGetValue(path, out imagesdata))
        //{
        //    ActiveMapRpfFiles[path] = baserpf;
        //}
    }

    private void InitActiveMapRpfFiles()
    {
        ActiveMapRpfFiles.Clear();

        foreach (RpfFile baserpf in BaseRpfs) //start with all the base rpf's (eg x64a.rpf)
        {
            string path = baserpf.Path.Replace('\\', '/');
            if (path == "common.rpf")
            {
                ActiveMapRpfFiles["common"] = baserpf;
            }
            else
            {
                int bsind = path.IndexOf('/');
                if ((bsind > 0) && (bsind < path.Length))
                {
                    path = "x64" + path.Substring(bsind);

                    //if (ActiveMapRpfFiles.ContainsKey(path))
                    //{ } //x64d.rpf\levels\gta5\generic\cutsobjects.rpf // x64g.rpf\levels\gta5\generic\cutsobjects.rpf - identical?

                    ActiveMapRpfFiles[path] = baserpf;
                }
                else
                {
                    //do we need to include root rpf files? generally don't seem to contain map data?
                    ActiveMapRpfFiles[path] = baserpf;
                }
            }
        }

        if (!EnableDlc) return; //don't continue for base title only

        foreach (var rpf in DlcRpfs)
        {
            if (rpf.NameLower == "update.rpf")//include this so that files not in child rpf's can be used..
            {
                string path = rpf.Path.Replace('\\', '/');
                ActiveMapRpfFiles[path] = rpf;
                break;
            }
        }


        DlcActiveRpfs.Clear();
        DlcCacheFileList.Clear();

        //int maxdlcorder = 10000000;

        Dictionary<string, List<string>> overlays = new Dictionary<string, List<string>>();

        foreach (var setupfile in DlcSetupFiles)
        {
            if (setupfile.DlcFile != null)
            {
                //if (setupfile.order > maxdlcorder)
                //    break;

                var contentfile = setupfile.ContentFile;
                var dlcfile = setupfile.DlcFile;

                DlcActiveRpfs.Add(dlcfile);

                for (int i = 1; i <= setupfile.subPackCount; i++)
                {
                    var subpackPath = dlcfile.Path.Replace("\\dlc.rpf", "\\dlc" + i.ToString() + ".rpf");
                    var subpack = RpfMan.FindRpfFile(subpackPath);
                    if (subpack != null)
                    {
                        DlcActiveRpfs.Add(subpack);

                        if (setupfile.DlcSubpacks == null) setupfile.DlcSubpacks = new List<RpfFile>();
                        setupfile.DlcSubpacks.Add(subpack);
                    }
                }



                string dlcname = GetDlcNameFromPath(dlcfile.Path);
                if ((dlcname == "patchday27ng") && (SelectedDlc != dlcname))
                {
                    continue; //hack to fix map getting completely broken by this DLC.. but why? need to investigate further!
                }



                foreach (var rpfkvp in contentfile.RpfDataFiles)
                {
                    string umpath = GetDlcUnmountedPath(rpfkvp.Value.Filename);
                    string phpath = GetDlcRpfPhysicalPath(umpath, setupfile);

                    //if (rpfkvp.Value.overlay)
                    AddDlcOverlayRpf(rpfkvp.Key, umpath, setupfile, overlays);

                    AddDlcActiveMapRpfFile(rpfkvp.Key, phpath, setupfile);
                }




                DlcExtraFolderMountFile extramount;
                DlcContentDataFile rpfdatafile;


                foreach (var changeset in contentfile.ContentChangeSets)
                {
                    if (changeset.UseCacheLoader)
                    {
                        uint cachehash = JenkHash.GenHash(changeset.ChangeSetName.ToLowerInvariant());
                        string cachefilename = dlcname + "_" + cachehash.ToString() + "_cache_y.dat";
                        string cachefilepath = dlcfile.Path + "\\x64\\data\\cacheloaderdata_dlc\\" + cachefilename;
                        string cachefilepathpatched = GetDlcPatchedPath(cachefilepath);
                        DlcCacheFileList.Add(cachefilepathpatched);

                        //if ((changeset.mapChangeSetData != null) && (changeset.mapChangeSetData.Count > 0))
                        //{ }
                        //else
                        //{ }
                    }
                    else
                    {
                        //if ((changeset.mapChangeSetData != null) && (changeset.mapChangeSetData.Count > 0))
                        //{ }
                        //if (changeset.executionConditions != null)
                        //{ }
                    }
                    //if (changeset.filesToInvalidate != null)
                    //{ }//not used
                    //if (changeset.filesToDisable != null)
                    //{ }//not used
                    if (changeset.FilesToEnable != null)
                    {
                        foreach (string file in changeset.FilesToEnable)
                        {
                            string dfn = GetDlcPlatformPath(file);
                            if (contentfile.ExtraMounts.TryGetValue(dfn, out extramount))
                            {
                                //foreach (var rpfkvp in contentfile.RpfDataFiles)
                                //{
                                //    string umpath = GetDlcUnmountedPath(rpfkvp.Value.filename);
                                //    string phpath = GetDlcRpfPhysicalPath(umpath, setupfile);
                                //    //if (rpfkvp.Value.overlay)
                                //    AddDlcOverlayRpf(rpfkvp.Key, umpath, setupfile, overlays);
                                //    AddDlcActiveMapRpfFile(rpfkvp.Key, phpath);
                                //}
                            }
                            else if (contentfile.RpfDataFiles.TryGetValue(dfn, out rpfdatafile))
                            {
                                string phpath = GetDlcRpfPhysicalPath(rpfdatafile.Filename, setupfile);
                                
                                AddDlcOverlayRpf(dfn, rpfdatafile.Filename, setupfile, overlays);

                                AddDlcActiveMapRpfFile(dfn, phpath, setupfile);
                            }
                        }
                    }

                    if (changeset.MapChangeSetData != null)
                    {
                        foreach (var mapcs in changeset.MapChangeSetData)
                        {
                            //if (mapcs.mapChangeSetData != null)
                            //{ }//not used
                            if (mapcs.FilesToInvalidate != null)
                            {
                                foreach (string file in mapcs.FilesToInvalidate)
                                {
                                    string upath = GetDlcMountedPath(file);
                                    string fpath = GetDlcPlatformPath(upath);
                                    if (fpath.EndsWith(".rpf"))
                                    {
                                        RemoveDlcActiveMapRpfFile(fpath, overlays);
                                    }
                                    else
                                    { } //how to deal with individual files? milo_.interior
                                }
                            }
                            if (mapcs.FilesToDisable != null)
                            { }
                            if (mapcs.FilesToEnable != null)
                            {
                                foreach (string file in mapcs.FilesToEnable)
                                {
                                    string fpath = GetDlcPlatformPath(file);
                                    string umpath = GetDlcUnmountedPath(fpath);
                                    string phpath = GetDlcRpfPhysicalPath(umpath, setupfile);

                                    if (fpath != umpath)
                                    { }

                                    AddDlcOverlayRpf(fpath, umpath, setupfile, overlays);

                                    AddDlcActiveMapRpfFile(fpath, phpath, setupfile);
                                }
                            }
                        }
                    }
                }




                if (dlcname == SelectedDlc)
                {
                    break; //everything's loaded up to the selected DLC.
                }

            }
        }
    }

    private void AddDlcActiveMapRpfFile(string vpath, string phpath, DlcSetupFile setupfile)
    {
        vpath = vpath.ToLowerInvariant();
        phpath = phpath.ToLowerInvariant();
        if (phpath.EndsWith(".rpf"))
        {
            RpfFile rpffile = RpfMan.FindRpfFile(phpath);
            if (rpffile != null)
            {
                ActiveMapRpfFiles[vpath] = rpffile;
            }
            else
            { }
        }
        else
        { } //how to handle individual files? eg interiorProxies.meta
    }
    
    private void AddDlcOverlayRpf(string path, string umpath, DlcSetupFile setupfile, Dictionary<string, List<string>> overlays)
    {
        string opath = GetDlcOverlayPath(umpath, setupfile);
        if (opath == path)
            return;
        
        List<string> overlayList;
        if (!overlays.TryGetValue(opath, out overlayList))
        {
            overlayList = new List<string>();
            overlays[opath] = overlayList;
        }
        overlayList.Add(path);
    }
    
    private void RemoveDlcActiveMapRpfFile(string vpath, Dictionary<string, List<string>> overlays)
    {
        List<string> overlayList;
        if (overlays.TryGetValue(vpath, out overlayList))
        {
            foreach (string overlayPath in overlayList)
            {
                if (ActiveMapRpfFiles.ContainsKey(overlayPath))
                {
                    ActiveMapRpfFiles.Remove(overlayPath);
                }
                else
                { }
            }
            overlays.Remove(vpath);
        }

        if (ActiveMapRpfFiles.ContainsKey(vpath))
        {
            ActiveMapRpfFiles.Remove(vpath);
        }
        else
        { } //nothing to remove?
    }
    private string GetDlcRpfPhysicalPath(string path, DlcSetupFile setupfile)
    {
        string devname = setupfile.deviceName.ToLowerInvariant();
        string fpath = GetDlcPlatformPath(path).ToLowerInvariant();
        string kpath = fpath;//.Replace(devname + ":\\", "");
        string dlcpath = setupfile.DlcFile.Path;
        fpath = fpath.Replace(devname + ":", dlcpath);
        fpath = fpath.Replace("x64:", dlcpath + "\\x64").Replace('/', '\\');
        if (setupfile.DlcSubpacks != null)
        {
            if (RpfMan.FindRpfFile(fpath) == null)
            {
                foreach (var subpack in setupfile.DlcSubpacks)
                {
                    dlcpath = subpack.Path;
                    var tpath = kpath.Replace(devname + ":", dlcpath);
                    tpath = tpath.Replace("x64:", dlcpath + "\\x64").Replace('/', '\\');
                    if (RpfMan.FindRpfFile(tpath) != null)
                    {
                        return GetDlcPatchedPath(tpath);
                    }
                }
            }
        }
        return GetDlcPatchedPath(fpath);
    }
    private string GetDlcOverlayPath(string path, DlcSetupFile setupfile)
    {
        string devname = setupfile.deviceName.ToLowerInvariant();
        string fpath = path.Replace("%PLATFORM%", "x64").Replace('\\', '/').ToLowerInvariant();
        string opath = fpath.Replace(devname + ":/", "");
        return opath;
    }
    private string GetDlcRpfVirtualPath(string path)
    {
        path = path.Replace('\\', '/');
        if (path.StartsWith("mods/"))
        {
            path = path.Substring(5);
        }
        if (path.Length > 7)
        {
            path = path.Substring(0, path.Length - 7);//trim off "dlc.rpf"
        }
        if (path.StartsWith("x64"))
        {
            int bsind = path.IndexOf('/'); //replace x64*.rpf
            if ((bsind > 0) && (bsind < path.Length))
            {
                path = "x64" + path.Substring(bsind);
            }
            else
            { } //no hits here
        }
        else if (path.StartsWith("update/x64/dlcpacks"))
        {
            path = path.Replace("update/x64/dlcpacks", "dlcpacks:");
        }
        else
        { } //no hits here

        return path;
    }
    private string GetDlcNameFromPath(string path)
    {
        string[] parts = path.ToLowerInvariant().Split('\\');
        if (parts.Length > 1)
        {
            return parts[^2].ToLowerInvariant();
        }
        return path;
    }
    public static string GetDlcPlatformPath(string path)
    {
        return path.Replace("%PLATFORM%", "x64").Replace('\\', '/').Replace("platform:", "x64").ToLowerInvariant();
    }
    private string GetDlcMountedPath(string path)
    {
        foreach (var efm in DlcExtraFolderMounts)
        {
            foreach (var fm in efm.FolderMounts)
            {
                if ((fm.Platform == null) || (fm.Platform == "x64"))
                {
                    if (path.StartsWith(fm.Path))
                    {
                        path = path.Replace(fm.Path, fm.MountAs);
                    }
                }
            }
        }
        return path;
    }
    private string GetDlcUnmountedPath(string path)
    {
        foreach (var efm in DlcExtraFolderMounts)
        {
            foreach (var fm in efm.FolderMounts)
            {
                if ((fm.Platform == null) || (fm.Platform == "x64"))
                {
                    if (path.StartsWith(fm.MountAs))
                    {
                        path = path.Replace(fm.MountAs, fm.Path);
                    }
                }
            }
        }
        return path;
    }
    public string GetDlcPatchedPath(string path)
    {
        string p;
        if (DlcPatchedPaths.TryGetValue(path, out p))
        {
            return p;
        }
        return path;
    }

    private List<RpfFile> GetModdedRpfList(List<RpfFile> list)
    {
        //if (!EnableMods) return new List<RpfFile>(list);
        List<RpfFile> rlist = new List<RpfFile>();
        RpfFile f;
        if (!EnableMods)
        {
            foreach (var file in list)
            {
                if (!file.Path.StartsWith("mods"))
                {
                    rlist.Add(file);
                }
            }
        }
        else
        {
            foreach (var file in list)
            {
                if (RpfMan.ModRpfDict.TryGetValue(file.Path, out f))
                {
                    rlist.Add(f);
                }
                else
                {
                    if (file.Path.StartsWith("mods"))
                    {
                        var basepath = file.Path.Substring(5);
                        if (!RpfMan.RpfDict.ContainsKey(basepath)) //this file isn't overriding anything
                        {
                            rlist.Add(file);
                        }
                    }
                    else
                    {
                        rlist.Add(file);
                    }
                }
            }
        }
        return rlist;
    }


    private void InitGlobalDicts()
    {
        YdrDict = new Dictionary<uint, RpfFileEntry>();
        YddDict = new Dictionary<uint, RpfFileEntry>();
        YtdDict = new Dictionary<uint, RpfFileEntry>();
        YftDict = new Dictionary<uint, RpfFileEntry>();
        YcdDict = new Dictionary<uint, RpfFileEntry>();
        YedDict = new Dictionary<uint, RpfFileEntry>();
        foreach (var rpffile in AllRpfs)
        {
            if (rpffile.AllEntries == null) continue;
            foreach (var entry in rpffile.AllEntries)
            {
                if (entry is RpfFileEntry)
                {
                    RpfFileEntry fentry = entry as RpfFileEntry;
                    if (entry.NameEndsWith(".ydr"))
                    {
                        YdrDict[entry.ShortNameHash] = fentry;
                    }
                    else if (entry.NameEndsWith(".ydd"))
                    {
                        YddDict[entry.ShortNameHash] = fentry;
                    }
                    else if (entry.NameEndsWith(".ytd"))
                    {
                        YtdDict[entry.ShortNameHash] = fentry;
                    }
                    else if (entry.NameEndsWith(".yft"))
                    {
                        YftDict[entry.ShortNameHash] = fentry;
                    }
                    else if (entry.NameEndsWith(".ycd"))
                    {
                        YcdDict[entry.ShortNameHash] = fentry;
                    }
                    else if (entry.NameEndsWith(".yed"))
                    {
                        YedDict[entry.ShortNameHash] = fentry;
                    }
                }
            }
        }

    }

    private void InitMapDicts()
    {
        YmapDict = new Dictionary<uint, RpfFileEntry>();
        YbnDict = new Dictionary<uint, RpfFileEntry>();
        YnvDict = new Dictionary<uint, RpfFileEntry>();
        foreach (var rpffile in ActiveMapRpfFiles.Values) //RpfMan.BaseRpfs)
        {
            if (rpffile.AllEntries == null) continue;
            foreach (var entry in rpffile.AllEntries)
            {
                if (entry is RpfFileEntry)
                {
                    RpfFileEntry fentry = entry as RpfFileEntry;
                    if (entry.NameLower.EndsWith(".ymap"))
                    {
                        //YmapDict[entry.NameHash] = fentry;
                        YmapDict[entry.ShortNameHash] = fentry;
                    }
                    else if (entry.NameLower.EndsWith(".ybn"))
                    {
                        //YbnDict[entry.NameHash] = fentry;
                        YbnDict[entry.ShortNameHash] = fentry;
                    }
                    else if (entry.NameLower.EndsWith(".ynv"))
                    {
                        YnvDict[entry.ShortNameHash] = fentry;
                    }
                }
            }
        }

        AllYmapsDict = new Dictionary<uint, RpfFileEntry>();
        foreach (var rpffile in AllRpfs)
        {
            if (rpffile.AllEntries == null) continue;
            foreach (var entry in rpffile.AllEntries)
            {
                if (entry is RpfFileEntry)
                {
                    RpfFileEntry fentry = entry as RpfFileEntry;
                    if (entry.Name.EndsWith(".ymap", StringComparison.InvariantCultureIgnoreCase))
                    {
                        AllYmapsDict[entry.ShortNameHash] = fentry;
                    }
                }
            }
        }

    }

    private void InitManifestDicts()
    {
        AllManifests = new List<YmfFile>();
        hdtexturelookup = new Dictionary<MetaHash, MetaHash>();
        IEnumerable<RpfFile> rpfs = PreloadedMode ? AllRpfs : (IEnumerable<RpfFile>)ActiveMapRpfFiles.Values;
        foreach (RpfFile file in rpfs)
        {
            if (file.AllEntries == null) continue;
            //manifest and meta parsing..
            foreach (RpfEntry entry in file.AllEntries)
            {
                //sp_manifest.ymt
                //if (entry.NameLower.EndsWith("zonebind.ymt")/* || entry.Name.EndsWith("vinewood.ymt")*/)
                //{
                //    YmtFile ymt = GetFile<YmtFile>(entry);
                //}
                if (entry.Name.EndsWith(".ymf"))// || entry.Name.EndsWith(".ymt"))
                {
                    try
                    {
                        UpdateStatus(entry.Path);
                        YmfFile ymffile = RpfMan.GetFile<YmfFile>(entry);
                        if (ymffile != null)
                        {
                            AllManifests.Add(ymffile);

                            if (ymffile.Pso != null)
                            { }
                            else if (ymffile.Rbf != null)
                            { }
                            else if (ymffile.Meta != null)
                            { }
                            else
                            { }


                            if (ymffile.HDTxdAssetBindings != null)
                            {
                                for (int i = 0; i < ymffile.HDTxdAssetBindings.Length; i++)
                                {
                                    var b = ymffile.HDTxdAssetBindings[i];
                                    var targetasset = JenkHash.GenHash(b.targetAsset.ToString().ToLowerInvariant());
                                    var hdtxd = JenkHash.GenHash(b.HDTxd.ToString().ToLowerInvariant());
                                    hdtexturelookup[targetasset] = hdtxd;
                                }
                            }

                        }
                    }
                    catch (Exception ex)
                    {
                        string errstr = entry.Path + "\n" + ex.ToString();
                        Trace.TraceError(errstr);
                    }
                }

            }

        }
    }

    private void InitGtxds()
    {

        var parentTxds = new Dictionary<MetaHash, MetaHash>();

        IEnumerable<RpfFile> rpfs = PreloadedMode ? AllRpfs : (IEnumerable<RpfFile>)ActiveMapRpfFiles.Values;

        var addTxdRelationships = new Action<Dictionary<string, string>>((from) =>
        {
            foreach (var kvp in from)
            {
                uint chash = JenkHash.GenHash(kvp.Key.ToLowerInvariant());
                uint phash = JenkHash.GenHash(kvp.Value.ToLowerInvariant());
                if (!parentTxds.ContainsKey(chash))
                {
                    parentTxds.Add(chash, phash);
                }
                else
                {
                }
            }
        });

        var addRpfTxdRelationships = new Action<IEnumerable<RpfFile>>((from) =>
        {
            foreach (RpfFile file in from)
            {
                if (file.AllEntries == null) continue;
                foreach (RpfEntry entry in file.AllEntries)
                {
                    try
                    {
                        if ((entry.NameLower == "gtxd.ymt") || (entry.NameLower == "gtxd.meta") || (entry.NameLower == "mph4_gtxd.ymt"))
                        {
                            GtxdFile ymt = RpfMan.GetFile<GtxdFile>(entry);
                            if (ymt.TxdRelationships != null)
                            {
                                addTxdRelationships(ymt.TxdRelationships);
                            }
                        }
                        else if (entry.NameLower == "vehicles.meta")
                        {
                            VehiclesFile vf = RpfMan.GetFile<VehiclesFile>(entry);//could also get loaded in InitVehicles...
                            if (vf.TxdRelationships != null)
                            {
                                addTxdRelationships(vf.TxdRelationships);
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        string errstr = entry.Path + "\n" + ex.ToString();
                        Trace.TraceError(errstr);
                    }
                }
            }

        });


        addRpfTxdRelationships(rpfs);


        if (EnableDlc)
        {
            addRpfTxdRelationships(DlcActiveRpfs);
        }


        textureParents = parentTxds;




        //ensure resident global texture dicts:
        YtdFile ytd1 = new YtdFile(GetYtdEntry(JenkHash.GenHash("mapdetail")));
        LoadFile(ytd1);
        AddTextureLookups(ytd1);

        YtdFile ytd2 = new YtdFile(GetYtdEntry(JenkHash.GenHash("vehshare")));
        LoadFile(ytd2);
        AddTextureLookups(ytd2);



    }

    private void InitMapCaches()
    {
        AllCacheFiles = new List<CacheDatFile>();
        YmapHierarchyDict = new Dictionary<uint, MapDataStoreNode>();


        CacheDatFile loadCacheFile(string path, bool finalAttempt)
        {
            try
            {
                var cache = RpfMan.GetFile<CacheDatFile>(path);
                if (cache != null)
                {
                    AllCacheFiles.Add(cache);
                    foreach (var node in cache.AllMapNodes)
                    {
                        if (YmapDict.ContainsKey(node.Name))
                        {
                            YmapHierarchyDict[node.Name] = node;
                        }
                        else
                        { } //ymap not found...
                    }
                }
                else if (finalAttempt)
                {
                    Trace.TraceError(path + ": main cachefile not loaded! Possibly an unsupported GTAV installation version.");
                }
                else //update\x64\dlcpacks\mpspecialraces\dlc.rpf\x64\data\cacheloaderdata_dlc\mpspecialraces_3336915258_cache_y.dat (hash of: mpspecialraces_interior_additions)
                { }
                return cache;
            }
            catch (Exception ex)
            {
                Trace.TraceError(path + ": " + ex.ToString());
            }
            return null;
        }


        CacheDatFile maincache = null;
        if (EnableDlc)
        {
            maincache = loadCacheFile("update\\update.rpf\\common\\data\\gta5_cache_y.dat", false);
            if (maincache == null)
            {
                maincache = loadCacheFile("update\\update2.rpf\\common\\data\\gta5_cache_y.dat", true);
            }
        }
        else
        {
            maincache = loadCacheFile("common.rpf\\data\\gta5_cache_y.dat", true);
        }





        if (EnableDlc)
        {
            foreach (string dlccachefile in DlcCacheFileList)
            {
                loadCacheFile(dlccachefile, false);
            }
        }


    }

    private void InitArchetypeDicts()
    {

        YtypDict = new Dictionary<uint, YtypFile>();

        archetypesLoaded = false;
        archetypeDict.Clear();

        if (!LoadArchetypes) return;


        var rpfs = EnableDlc ? AllRpfs : BaseRpfs;

        foreach (RpfFile file in rpfs) //RpfMan.BaseRpfs)RpfMan.AllRpfs)//ActiveMapRpfFiles.Values) // 
        {
            if (file.AllEntries == null) continue;
            if (!EnableDlc && file.Path.StartsWith("update")) continue;

            //parse ytyps
            foreach (RpfEntry entry in file.AllEntries)
            {
                try
                {
                    if (entry.Name.EndsWith(".ytyp", StringComparison.OrdinalIgnoreCase))
                    {
                        AddYtypToDictionary(entry);
                    }
                }
                catch (Exception ex)
                {
                    Trace.TraceError(entry.Path + ": " + ex.Message);
                }
            }
        }

        archetypesLoaded = true;

    }

    private void AddYtypToDictionary(RpfEntry entry)
    {
        UpdateStatus(entry.Path);
        YtypFile ytypfile = RpfMan.GetFile<YtypFile>(entry);
        if (ytypfile == null)
        {
            throw new Exception("Couldn't load ytyp file."); //couldn't load the file for some reason... shouldn't happen..
        }
        if (ytypfile.Meta == null)
        {
            Trace.TraceError("File was not in meta format");
            return;
        }
        YtypDict[ytypfile.NameHash] = ytypfile;
        //if (!YtypDict.TryAdd(ytypfile.NameHash, ytypfile))
        //{
        //    //throw new Exception("ytyp " + JenkIndex.GetString(ytypfile.NameHash) + " already loaded.");
        //    //errorAction(entry.Path + ": ytyp " + JenkIndex.GetString(ytypfile.NameHash) + " already loaded.");
        //    YtypDict[ytypfile.NameHash] = ytypfile; //override ytyp and continue anyway, could be unique archetypes in here still...
        //}

        if ((ytypfile.AllArchetypes == null) || (ytypfile.AllArchetypes.Length == 0))
        {
            Trace.TraceError(entry.Path + ": no archetypes found");
        }
        else
        {
            foreach (var arch in ytypfile.AllArchetypes)
            {
                uint hash = arch.Hash;
                if (hash == 0) continue;
                //if (archetypeDict.TryGetValue(hash, out BaseArchetype value))
                //{
                //    var oldval = value; //replace old archetype?
                //}
                archetypeDict[hash] = arch;
            }
        }


        ////if (ytypfile.AudioEmitters != null)
        ////{
        ////    foreach (CExtensionDefAudioEmitter emitter in ytypfile.AudioEmitters)
        ////    {
        ////        //audioind++;
        ////        //uint hash = emitter.name;
        ////        //if (hash == 0) hash = archetype.name;
        ////        //if (hash == 0)
        ////        //    continue;
        ////        //if (AudioArchetypes.ContainsKey(hash))
        ////        //{
        ////        //    var oldval = AudioArchetypes[hash];
        ////        //    //errorAction(entry.Path + ": " + emitter.ToString() + ": (CTimeArchetypeDef) Already in archetype dict. Was in: " + oldval.ToString());
        ////        //    //overwrite with new definition? how to tell?
        ////        //    AudioArchetypes[hash] = new Tuple<YtypFile, int>(ytypfile, audioind);
        ////        //}
        ////        //else
        ////        //{
        ////        //    AudioArchetypes.Add(hash, new Tuple<YtypFile, int>(ytypfile, audioind));
        ////        //}
        ////    }
        ////}

    }

    public void InitStringDicts()
    {
        string langstr = "american_rel"; //todo: make this variable?
        string langstr2 = "americandlc.rpf";
        string langstr3 = "american.rpf";

        Gxt2Dict = new Dictionary<uint, RpfFileEntry>();
        var gxt2files = new List<Gxt2File>();
        foreach (var rpf in AllRpfs)
        {
            foreach (var entry in rpf.AllEntries)
            {
                if (entry is RpfFileEntry fentry)
                {
                    var p = entry.Path;
                    if (entry.NameLower.EndsWith(".gxt2", StringComparison.InvariantCultureIgnoreCase) && (p.Contains(langstr) || p.Contains(langstr2) || p.Contains(langstr3)))
                    {
                        Gxt2Dict[entry.ShortNameHash] = fentry;

                        if (DoFullStringIndex)
                        {
                            var gxt2 = RpfMan.GetFile<Gxt2File>(entry);
                            if (gxt2 != null)
                            {
                                var textEntries = gxt2.TextEntries;
                                for (int i = 0; i < textEntries.Length; i++)
                                {
                                    var e = textEntries[i];
                                    GlobalText.Ensure(e.Text, e.Hash);
                                }
                                gxt2files.Add(gxt2);
                            }
                        }
                    }
                }
            }
        }

        if (!DoFullStringIndex)
        {
            string globalgxt2path = $"x64b.rpf\\data\\lang\\{langstr}.rpf\\global.gxt2";
            var globalgxt2 = RpfMan.GetFile<Gxt2File>(globalgxt2path);
            if (globalgxt2 != null)
            {
                var textEntries = globalgxt2.TextEntries;
                for (int i = 0; i < textEntries.Length; i++)
                {
                    var e = textEntries[i];
                    GlobalText.Ensure(e.Text, e.Hash);
                }
            }
            return;
        }


        GlobalText.FullIndexBuilt = true;





        foreach (var rpf in AllRpfs)
        {
            foreach (var entry in rpf.AllEntries)
            {
                if (entry.NameLower.EndsWith("statssetup.xml"))
                {
                    var xml = RpfMan.GetFileXml(entry.Path);
                    if (xml == null)
                    { continue; }

                    var statnodes = xml.SelectNodesFast("StatsSetup/stats/stat");

                    foreach (XmlNode statnode in statnodes)
                    {
                        if (statnode == null)
                        { continue; }
                        var statname = Xml.GetStringAttribute(statnode, "Name");
                        if (string.IsNullOrEmpty(statname))
                        { continue; }

                        var statnamel = statname.ToLowerInvariant();
                        StatsNames.Ensure(statname);
                        StatsNames.Ensure(statnamel);

                        StatsNames.Ensure("sp_" + statnamel);
                        StatsNames.Ensure("mp0_" + statnamel);
                        StatsNames.Ensure("mp1_" + statnamel);

                    }
                }
            }
        }

        StatsNames.FullIndexBuilt = true;
    }

    public void InitVehicles()
    {
        if (!LoadVehicles) return;


        //Neos7
        //Involved files(at least for rendering purpose )
        //Vehicles.meta
        //Carcols.meta
        //Carvariations.meta
        //Vehiclelayouts.meta
        //The other metas shouldn't be important for rendering
        //Then the global carcols.ymt is required too
        //As it contains the general shared tuning options
        //Carcols for modkits and lights kits definitions
        //Carvariations links such modkits and lights kits to each vehicle plus defines colours combinations of spawned vehicles
        //Vehiclelayouts mostly to handle ped interactions with the vehicle





        IEnumerable<RpfFile> rpfs = PreloadedMode ? AllRpfs : (IEnumerable<RpfFile>)ActiveMapRpfFiles.Values;


        var allVehicles = new Dictionary<MetaHash, VehicleInitData>();
        var allCarCols = new List<CarColsFile>();
        var allCarModCols = new List<CarModColsFile>();
        var allCarVariations = new List<CarVariationsFile>();
        var allCarVariationsDict = new Dictionary<MetaHash, CVehicleModelInfoVariation_418053801>();
        var allVehicleLayouts = new List<VehicleLayoutsFile>();

        // The files are loaded in parallel (with DLC there are a few hundred, mostly PSO converted to XML), then
        // merged in their original order so later files still override earlier ones.
        var entries = new List<(RpfEntry Entry, VehicleFileKind Kind)>();
        void addVehicleEntries(IEnumerable<RpfFile> from)
        {
            foreach (RpfFile file in from)
            {
                if (file.AllEntries == null) continue;
                foreach (RpfEntry entry in file.AllEntries)
                {
                    var kind = GetVehicleFileKind(entry.Name);
                    if (kind != VehicleFileKind.None)
                    {
                        entries.Add((entry, kind));
                    }
                }
            }
        }

        addVehicleEntries(rpfs);

        if (EnableDlc)
        {
            addVehicleEntries(DlcActiveRpfs);
        }

        var files = new GameFile?[entries.Count];
        var failed = new bool[entries.Count];
        Parallel.For(0, entries.Count, i =>
        {
            var (entry, kind) = entries[i];
#if !DEBUG
            try
#endif
            {
                files[i] = kind switch
                {
                    VehicleFileKind.Vehicles => RpfMan.GetFile<VehiclesFile>(entry),
                    VehicleFileKind.CarCols => RpfMan.GetFile<CarColsFile>(entry),
                    VehicleFileKind.CarModCols => RpfMan.GetFile<CarModColsFile>(entry),
                    VehicleFileKind.CarVariations => RpfMan.GetFile<CarVariationsFile>(entry),
                    VehicleFileKind.VehicleLayouts => RpfMan.GetFile<VehicleLayoutsFile>(entry),
                    _ => null,
                };
            }
#if !DEBUG
            catch (Exception ex)
            {
                failed[i] = true;
                string errstr = entry.Path + "\n" + ex.ToString();
                Trace.TraceError(errstr);
            }
#endif
        });

        for (int i = 0; i < entries.Count; i++)
        {
            if (failed[i]) continue;
            var (entry, kind) = entries[i];
#if !DEBUG
            try
#endif
            {
                switch (kind)
                {
                    case VehicleFileKind.Vehicles:
                    {
                        var vf = (VehiclesFile)files[i];
                        if (vf.InitDatas != null)
                        {
                            foreach (var initData in vf.InitDatas)
                            {
                                var name = initData.modelName.ToLowerInvariant();
                                var hash = JenkHash.GenHash(name);
                                allVehicles[hash] = initData;
                            }
                        }
                        break;
                    }
                    case VehicleFileKind.CarCols:
                    {
                        var cf = (CarColsFile)files[i];
                        if (cf.VehicleModelInfo != null)
                        { }
                        allCarCols.Add(cf);
                        break;
                    }
                    case VehicleFileKind.CarModCols:
                    {
                        var cf = (CarModColsFile)files[i];
                        if (cf.VehicleModColours != null)
                        { }
                        allCarModCols.Add(cf);
                        break;
                    }
                    case VehicleFileKind.CarVariations:
                    {
                        var cf = (CarVariationsFile)files[i];
                        if (cf.VehicleModelInfo?.variationData != null)
                        {
                            foreach (var variation in cf.VehicleModelInfo.variationData)
                            {
                                var name = variation.modelName.ToLowerInvariant();
                                var hash = JenkHash.GenHash(name);
                                allCarVariationsDict[hash] = variation;
                            }
                        }
                        allCarVariations.Add(cf);
                        break;
                    }
                    case VehicleFileKind.VehicleLayouts:
                    {
                        var lf = (VehicleLayoutsFile)files[i];
                        if (lf.Xml != null)
                        { }
                        allVehicleLayouts.Add(lf);
                        break;
                    }
                }
            }
#if !DEBUG
            catch (Exception ex)
            {
                string errstr = entry.Path + "\n" + ex.ToString();
                Trace.TraceError(errstr);
            }
#endif
        }


        VehiclesInitDict = allVehicles;

    }

    private enum VehicleFileKind { None, Vehicles, CarCols, CarModCols, CarVariations, VehicleLayouts }

    private static VehicleFileKind GetVehicleFileKind(string name)
    {
        if (name.Equals("vehicles.meta", StringComparison.InvariantCultureIgnoreCase))
            return VehicleFileKind.Vehicles;
        if (name.Equals("carcols.ymt", StringComparison.InvariantCultureIgnoreCase) || name.Equals("carcols.meta", StringComparison.InvariantCultureIgnoreCase))
            return VehicleFileKind.CarCols;
        if (name.Equals("carmodcols.ymt", StringComparison.InvariantCultureIgnoreCase))
            return VehicleFileKind.CarModCols;
        if (name.Equals("carvariations.ymt", StringComparison.InvariantCultureIgnoreCase) || name.Equals("carvariations.meta", StringComparison.InvariantCultureIgnoreCase))
            return VehicleFileKind.CarVariations;
        if (name.StartsWith("vehiclelayouts", StringComparison.InvariantCultureIgnoreCase) && name.EndsWith(".meta", StringComparison.InvariantCultureIgnoreCase))
            return VehicleFileKind.VehicleLayouts;
        return VehicleFileKind.None;
    }

    public void InitPeds()
    {
        if (!LoadPeds)
            return;

        var rpfs = PreloadedMode ? AllRpfs : (IEnumerable<RpfFile>)ActiveMapRpfFiles.Values;
        List<RpfFile> dlcrpfs = [];
        if (EnableDlc)
        {
            foreach (var rpf in DlcActiveRpfs)
            {
                dlcrpfs.Add(rpf);
                if (rpf.Children is null)
                    continue;
                
                foreach (var crpf in rpf.Children)
                {
                    dlcrpfs.Add(crpf);
                }
            }
        }

        var allPeds = new Dictionary<MetaHash, CPedModelInfo__InitData>();
        var allCollections = new Dictionary<MetaHash, List<PedVariationCollection>>();


        //the base collection is always first, then the DLC collections in the order they're found.
        //patch DLCs ship a collection again with only the changed files, so they're merged into the existing one.
        PedVariationCollection ensureCollection(MetaHash pedhash, string name)
        {
            ref var list = ref CollectionsMarshal.GetValueRefOrAddDefault(allCollections, pedhash, out var exists);
            if (!exists)
            {
                list = [new PedVariationCollection(string.Empty)];
            }
            foreach (var c in list!)
            {
                if (c.Name == name)
                    return c;
            }
            var coll = new PedVariationCollection(name);
            list.Add(coll);
            return coll;
        }

        //DLC variation files are named pedname_collection.ymt, eg. mp_f_freemode_01_mp_f_heist4.ymt
        bool tryGetDlcPed(ReadOnlySpan<char> name, out MetaHash pedhash, out string collection)
        {
            //try the longest ped name first, in case a ped's name starts with another ped's name
            for (int i = name.LastIndexOf('_'); i > 0; i = name[..i].LastIndexOf('_'))
            {
                var hash = JenkHash.GenHashLower(name[..i]);
                if (allPeds.ContainsKey(hash))
                {
                    pedhash = hash;
                    collection = name[(i + 1)..].ToString().ToLowerInvariant();
                    return true;
                }
            }
            pedhash = 0;
            collection = string.Empty;
            return false;
        }

        void addPedDicts(ReadOnlySpan<char> namel, PedVariationCollection coll, RpfDirectoryEntry? dir)
        {
            var files = dir?.Files;
            if (files != null)
            {
                foreach (var file in files)
                {
                    if (file.NameEndsWith(".yld") && file.NameEquals([.. namel, .. ".yld"]))
                    {
                        coll.ClothFiles[file.ShortNameHash] = file;
                    }
                }
            }

            if (dir?.Directories is null)
                return;

            RpfDirectoryEntry? cdir = null;
            foreach (var d in dir.Directories)
            {
                if (d.NameEquals(namel))
                {
                    cdir = d;
                    break;
                }
            }
            if (cdir?.Files is null)
                return;

            foreach (var file in cdir.Files)
            {
                if (file?.Name is null)
                    continue;
                if (file.NameEndsWith(".ydd"))
                {
                    coll.DrawableFiles[file.ShortNameHash] = file;
                }
                else if (file.NameEndsWith(".ytd"))
                {
                    coll.TextureFiles[file.ShortNameHash] = file;
                }
                else if (file.NameEndsWith(".yld"))
                {
                    coll.ClothFiles[file.ShortNameHash] = file;
                }
            }
        }

        var addPedsFiles = new Action<IEnumerable<RpfFile>>((from) =>
        {
            foreach (RpfFile file in from)
            {
                if (file.AllEntries is null)
                    continue;
                foreach (RpfEntry entry in CollectionsMarshal.AsSpan(file.AllEntries))
                {
#if !DEBUG
                    try
#endif
                    {
                        if (entry.NameEquals("peds.ymt") ||
                            entry.NameEquals("peds.meta"))
                        {
                            var pf = RpfMan.GetFile<PedsFile>(entry);
                            if (pf.InitDataList?.InitDatas != null)
                            {
                                foreach (var initData in pf.InitDataList.InitDatas)
                                {
                                    var hash = JenkHash.GenHashLower(initData.Name);
                                    allPeds[hash] = initData;
                                }
                            }
                        }
                    }
#if !DEBUG
                    catch (Exception ex)
                    {
                        string errstr = entry.Path + "\n" + ex.ToString();
                        Trace.TraceError(errstr);
                    }
#endif
                }
            }
        });

        var addPedFiles = new Action<IEnumerable<RpfFile>>((from) =>
        {
            foreach (RpfFile file in from)
            {
                if (file.AllEntries == null) continue;
                foreach (RpfEntry entry in file.AllEntries)
                {
#if !DEBUG
                    try
#endif
                    {
                        if (!entry.NameEndsWith(".ymt"))
                            continue;

                        var testname = entry.GetShortNameSpan();
                        MetaHash pedhash = JenkHash.GenHashLower(testname);
                        var collname = string.Empty;
                        var isbase = allPeds.ContainsKey(pedhash);
                        if (!isbase && !tryGetDlcPed(testname, out pedhash, out collname))
                            continue;

                        var pf = RpfMan.GetFile<PedFile>(entry);
                        if (pf is null)
                            continue;
                        if (!isbase && (pf.VariationInfo is null))
                            continue; //some other file that happens to start with a ped's name

                        var coll = ensureCollection(pedhash, collname);
                        coll.Ymt = pf;
                        addPedDicts(testname, coll, entry.Parent);
                    }
#if !DEBUG
                    catch (Exception ex)
                    {
                        string errstr = entry.Path + "\n" + ex.ToString();
                        Trace.TraceError(errstr);
                    }
#endif
                }
            }
        });



        addPedsFiles(rpfs);
        addPedsFiles(dlcrpfs);

        addPedFiles(rpfs);
        addPedFiles(dlcrpfs);


        var allPedYmts = new Dictionary<MetaHash, PedFile>();
        var allPedDrwDicts = new Dictionary<MetaHash, Dictionary<MetaHash, RpfFileEntry>>();
        var allPedTexDicts = new Dictionary<MetaHash, Dictionary<MetaHash, RpfFileEntry>>();
        var allPedClothDicts = new Dictionary<MetaHash, Dictionary<MetaHash, RpfFileEntry>>();
        var pedCollections = new Dictionary<MetaHash, PedVariationCollection[]>(allCollections.Count);
        foreach (var (pedhash, list) in allCollections)
        {
            pedCollections[pedhash] = list.ToArray();

            var basecoll = list[0];
            if (basecoll.Ymt is not null) allPedYmts[pedhash] = basecoll.Ymt;
            if (basecoll.DrawableFiles.Count > 0) allPedDrwDicts[pedhash] = basecoll.DrawableFiles;
            if (basecoll.TextureFiles.Count > 0) allPedTexDicts[pedhash] = basecoll.TextureFiles;
            if (basecoll.ClothFiles.Count > 0) allPedClothDicts[pedhash] = basecoll.ClothFiles;
        }

        PedsInitDict = allPeds;
        PedVariationCollections = pedCollections;
        PedVariationsDict = allPedYmts;
        PedDrawableDicts = allPedDrwDicts;
        PedTextureDicts = allPedTexDicts;
        PedClothDicts = allPedClothDicts;
    }

    public void InitAudio()
    {
        if (!LoadAudio) return;

        Dictionary<uint, RpfFileEntry> datrelentries = new Dictionary<uint, RpfFileEntry>();
        void addRpfDatRelEntries(RpfFile rpffile)
        {
            if (rpffile.AllEntries == null) return;
            foreach (var entry in rpffile.AllEntries)
            {
                if (entry is RpfFileEntry)
                {
                    RpfFileEntry fentry = entry as RpfFileEntry;
                    if (entry.NameLower.EndsWith(".rel"))
                    {
                        datrelentries[entry.NameHash] = fentry;
                    }
                }
            }
        }

        var audrpf = RpfMan.FindRpfFile("x64\\audio\\audio_rel.rpf");
        if (audrpf != null)
        {
            addRpfDatRelEntries(audrpf);
        }

        if (EnableDlc)
        {
            var updrpf = RpfMan.FindRpfFile("update\\update.rpf");
            if (updrpf != null)
            {
                addRpfDatRelEntries(updrpf);
            }
            foreach (var dlcrpf in DlcActiveRpfs) //load from current dlc rpfs
            {
                addRpfDatRelEntries(dlcrpf);
            }
            if (DlcActiveRpfs.Count == 0) //when activated from RPF explorer... DLCs aren't initialised fully
            {
                foreach (var rpf in AllRpfs) //this is a bit of a hack - DLC orders won't be correct so likely will select wrong versions of things
                {
                    if (rpf.NameLower.StartsWith("dlc"))
                    {
                        addRpfDatRelEntries(rpf);
                    }
                }
            }
        }


        var audioDatRelFiles = new List<RelFile>();
        var audioConfigDict = new Dictionary<MetaHash, RelData>();
        var audioSpeechDict = new Dictionary<MetaHash, RelData>();
        var audioSynthsDict = new Dictionary<MetaHash, RelData>();
        var audioMixersDict = new Dictionary<MetaHash, RelData>();
        var audioCurvesDict = new Dictionary<MetaHash, RelData>();
        var audioCategsDict = new Dictionary<MetaHash, RelData>();
        var audioSoundsDict = new Dictionary<MetaHash, RelData>();
        var audioGameDict = new Dictionary<MetaHash, RelData>();



        foreach (var datrelentry in datrelentries.Values)
        {
            var relfile = RpfMan.GetFile<RelFile>(datrelentry);
            if (relfile == null) continue;

            audioDatRelFiles.Add(relfile);

            var d = audioGameDict;
            var t = relfile.RelType;
            switch (t)
            {
                case RelDatFileType.Dat4:
                    d = relfile.IsAudioConfig ? audioConfigDict : audioSpeechDict;
                    break;
                case RelDatFileType.Dat10ModularSynth:
                    d = audioSynthsDict;
                    break;
                case RelDatFileType.Dat15DynamicMixer:
                    d = audioMixersDict;
                    break;
                case RelDatFileType.Dat16Curves:
                    d = audioCurvesDict;
                    break;
                case RelDatFileType.Dat22Categories:
                    d = audioCategsDict;
                    break;
                case RelDatFileType.Dat54DataEntries:
                    d = audioSoundsDict;
                    break;
                case RelDatFileType.Dat149:
                case RelDatFileType.Dat150:
                case RelDatFileType.Dat151:
                default:
                    d = audioGameDict;
                    break;
            }

            foreach (var reldata in relfile.RelDatas)
            {
                if (reldata.NameHash == 0) continue;
                //if (d.TryGetValue(reldata.NameHash, out var exdata) && (exdata.TypeID != reldata.TypeID))
                //{ }//sanity check
                d[reldata.NameHash] = reldata;
            }

        }




        AudioDatRelFiles = audioDatRelFiles;
        AudioConfigDict = audioConfigDict;
        AudioSpeechDict = audioSpeechDict;
        AudioSynthsDict = audioSynthsDict;
        AudioMixersDict = audioMixersDict;
        AudioCurvesDict = audioCurvesDict;
        AudioCategsDict = audioCategsDict;
        AudioSoundsDict = audioSoundsDict;
        AudioGameDict = audioGameDict;

    }





    public bool SetDlcLevel(string dlc, bool enable)
    {
        bool dlcchange = (dlc != SelectedDlc);
        bool enablechange = (enable != EnableDlc);
        bool change = (dlcchange && enable) || enablechange;

        if (change)
        {
            lock (updateSyncRoot)
            {
                //lock (textureSyncRoot)
                {
                    SelectedDlc = dlc;
                    EnableDlc = enable;

                    //mainCache.Clear();
                    ClearCachedMaps();

                    InitDlc();
                }
            }
        }

        return change;
    }

    public bool SetModsEnabled(bool enable)
    {
        bool change = (enable != EnableMods);

        if (change)
        {
            lock (updateSyncRoot)
            {
                //lock (textureSyncRoot)
                {
                    EnableMods = enable;
                    RpfMan.EnableMods = enable;

                    lock (requestSyncRoot)
                    {
                        mainCache.Clear();
                    }

                    InitGlobal();
                    InitDlc();
                }
            }
        }

        return change;
    }


    private void ClearCachedMaps()
    {
        if (AllYmapsDict != null)
        {
            lock (requestSyncRoot)
            {
                foreach (var ymap in AllYmapsDict.Values)
                {
                    GameFileCacheKey k = new GameFileCacheKey(ymap.ShortNameHash, GameFileType.Ymap);
                    mainCache.Remove(k);
                }
            }
        }
    }




    public void AddProjectFile(GameFile f)
    {
        if (f?.RpfFileEntry == null) return;
        if (f.RpfFileEntry.ShortNameHash == 0)
        {
            f.RpfFileEntry.ShortNameHash = JenkHash.GenHashLower(f.RpfFileEntry.GetShortNameSpan());
        }
        var key = new GameFileCacheKey(f.RpfFileEntry.ShortNameHash, f.Type);
        lock (requestSyncRoot)
        {
            projectFiles[key] = f;
        }
    }
    public void RemoveProjectFile(GameFile f)
    {
        if (f?.RpfFileEntry == null) return;
        if (f.RpfFileEntry.ShortNameHash == 0) return;
        var key = new GameFileCacheKey(f.RpfFileEntry.ShortNameHash, f.Type);
        lock (requestSyncRoot)
        {
            projectFiles.Remove(key);
        }
    }
    public void ClearProjectFiles()
    {
        lock (requestSyncRoot)
        {
            projectFiles.Clear();
        }
    }

    public void AddProjectArchetype(BaseArchetype a)
    {
        if ((a?.Hash ?? 0) == 0)
            return;
        lock (requestSyncRoot)
        {
            projectArchetypes[a.Hash] = a;
        }
    }
    public void RemoveProjectArchetype(BaseArchetype a)
    {
        if ((a?.Hash ?? 0) == 0) return;
        BaseArchetype tarch = null;
        lock (requestSyncRoot)
        {
            projectArchetypes.TryGetValue(a.Hash, out tarch);
            if (tarch == a)
            {
                projectArchetypes.Remove(a.Hash);
            }
        }
    }
    public void ClearProjectArchetypes()
    {
        lock (requestSyncRoot)
        {
            projectArchetypes.Clear();
        }
    }

    public EventWaitHandle waitHandle = new EventWaitHandle(false, EventResetMode.AutoReset);

    public void TryLoadEnqueue(GameFile gf)
    {
        if (!gf.Loaded && !gf.LoadQueued && requestQueue.Count < 20)
        {
            gf.LoadQueued = true; //before queueing it, as the content thread resets this when it's done
            requestQueue.Enqueue(gf);
            waitHandle.Set();
        }
    }


    public BaseArchetype? GetArchetype(uint hash)
    {
        if (!archetypesLoaded)
            return null;
        if (projectArchetypes.TryGetValue(hash, out var arch) && arch != null)
            return arch;
        archetypeDict.TryGetValue(hash, out arch);
        return arch;
    }
    public MapDataStoreNode? GetMapNode(uint hash)
    {
        if (!IsInited)
            return null;
        YmapHierarchyDict.TryGetValue(hash, out var node);
        return node;
    }

    public YdrFile? GetYdr(uint hash)
    {
        if (!IsInited)
            return null;
        lock (requestSyncRoot)
        {
            var key = new GameFileCacheKey(hash, GameFileType.Ydr);
            if (projectFiles.TryGetValue(key, out GameFile pgf))
            {
                return pgf as YdrFile;
            }
            var ydr = mainCache.TryGet(key) as YdrFile;
            if (ydr is null)
            {
                var e = GetYdrEntry(hash);
                if (e is not null)
                {
                    ydr = new YdrFile(e);
                    if (mainCache.TryAdd(key, ydr))
                    {
                        TryLoadEnqueue(ydr);
                    }
                    else
                    {
                        ydr.LoadQueued = false;
                        //ErrorLog("Out of cache space - couldn't load drawable: " + JenkIndex.GetString(hash)); //too spammy...
                    }
                }
                else
                {
                    //ErrorLog("Drawable not found: " + JenkIndex.GetString(hash)); //too spammy...
                }
            }
            else if (!ydr.Loaded)
            {
                TryLoadEnqueue(ydr);
            }
            return ydr;
        }
    }
    public YddFile GetYdd(uint hash)
    {
        if (!IsInited) return null;
        lock (requestSyncRoot)
        {
            var key = new GameFileCacheKey(hash, GameFileType.Ydd);
            if (projectFiles.TryGetValue(key, out GameFile pgf))
            {
                return pgf as YddFile;
            }
            YddFile ydd = mainCache.TryGet(key) as YddFile;
            if (ydd == null)
            {
                var e = GetYddEntry(hash);
                if (e != null)
                {
                    ydd = new YddFile(e);
                    if (mainCache.TryAdd(key, ydd))
                    {
                        TryLoadEnqueue(ydd);
                    }
                    else
                    {
                        ydd.LoadQueued = false;
                        //ErrorLog("Out of cache space - couldn't load drawable dictionary: " + JenkIndex.GetString(hash)); //too spammy...
                    }
                }
                else
                {
                    //ErrorLog("Drawable dictionary not found: " + JenkIndex.GetString(hash)); //too spammy...
                }
            }
            else if (!ydd.Loaded)
            {
                TryLoadEnqueue(ydd);
            }
            return ydd;
        }
    }
    public YtdFile GetYtd(uint hash)
    {
        if (!IsInited) return null;
        lock (requestSyncRoot)
        {
            var key = new GameFileCacheKey(hash, GameFileType.Ytd);
            if (projectFiles.TryGetValue(key, out GameFile pgf))
            {
                return pgf as YtdFile;
            }
            YtdFile ytd = mainCache.TryGet(key) as YtdFile;
            if (ytd == null)
            {
                var e = GetYtdEntry(hash);
                if (e != null)
                {
                    ytd = new YtdFile(e);
                    if (mainCache.TryAdd(key, ytd))
                    {
                        TryLoadEnqueue(ytd);
                    }
                    else
                    {
                        ytd.LoadQueued = false;
                        //ErrorLog("Out of cache space - couldn't load texture dictionary: " + JenkIndex.GetString(hash)); //too spammy...
                    }
                }
                else
                {
                    //ErrorLog("Texture dictionary not found: " + JenkIndex.GetString(hash)); //too spammy...
                }
            }
            else if (!ytd.Loaded)
            {
                TryLoadEnqueue(ytd);
            }
            return ytd;
        }
    }
    public YmapFile? GetYmap(uint hash)
    {
        if (!IsInited)
            return null;
        
        lock (requestSyncRoot)
        {
            var key = new GameFileCacheKey(hash, GameFileType.Ymap);
            YmapFile ymap = mainCache.TryGet(key) as YmapFile;
            if (ymap == null)
            {
                var e = GetYmapEntry(hash);
                if (e != null)
                {
                    ymap = new YmapFile(e);
                    if (mainCache.TryAdd(key, ymap))
                    {
                        TryLoadEnqueue(ymap);
                    }
                    else
                    {
                        ymap.LoadQueued = false;
                        //ErrorLog("Out of cache space - couldn't load ymap: " + JenkIndex.GetString(hash));
                    }
                }
                else
                {
                    //ErrorLog("Ymap not found: " + JenkIndex.GetString(hash)); //too spammy...
                }
            }
            else if (!ymap.Loaded)
            {
                TryLoadEnqueue(ymap);
            }
            return ymap;
        }
    }
    public YftFile? GetYft(uint hash)
    {
        if (!IsInited)
            return null;
        lock (requestSyncRoot)
        {
            var key = new GameFileCacheKey(hash, GameFileType.Yft);
            YftFile yft = mainCache.TryGet(key) as YftFile;
            if (projectFiles.TryGetValue(key, out GameFile pgf))
            {
                return pgf as YftFile;
            }
            if (yft == null)
            {
                var e = GetYftEntry(hash);
                if (e != null)
                {
                    yft = new YftFile(e);
                    if (mainCache.TryAdd(key, yft))
                    {
                        TryLoadEnqueue(yft);
                    }
                    else
                    {
                        yft.LoadQueued = false;
                        //ErrorLog("Out of cache space - couldn't load yft: " + JenkIndex.GetString(hash)); //too spammy...
                    }
                }
                else
                {
                    //ErrorLog("Yft not found: " + JenkIndex.GetString(hash)); //too spammy...
                }
            }
            else if (!yft.Loaded)
            {
                TryLoadEnqueue(yft);
            }
            return yft;
        }
    }
    public YbnFile? GetYbn(uint hash)
    {
        if (!IsInited)
            return null;
        
        lock (requestSyncRoot)
        {
            var key = new GameFileCacheKey(hash, GameFileType.Ybn);
            YbnFile ybn = mainCache.TryGet(key) as YbnFile;
            if (ybn == null)
            {
                var e = GetYbnEntry(hash);
                if (e != null)
                {
                    ybn = new YbnFile(e);
                    if (mainCache.TryAdd(key, ybn))
                    {
                        TryLoadEnqueue(ybn);
                    }
                    else
                    {
                        ybn.LoadQueued = false;
                        //ErrorLog("Out of cache space - couldn't load ybn: " + JenkIndex.GetString(hash)); //too spammy...
                    }
                }
                else
                {
                    //ErrorLog("Ybn not found: " + JenkIndex.GetString(hash)); //too spammy...
                }
            }
            else if (!ybn.Loaded)
            {
                TryLoadEnqueue(ybn);
            }
            return ybn;
        }
    }
    public YcdFile? GetYcd(uint hash)
    {
        if (!IsInited)
            return null;
        
        lock (requestSyncRoot)
        {
            var key = new GameFileCacheKey(hash, GameFileType.Ycd);
            YcdFile ycd = mainCache.TryGet(key) as YcdFile;
            if (ycd == null)
            {
                var e = GetYcdEntry(hash);
                if (e != null)
                {
                    ycd = new YcdFile(e);
                    if (mainCache.TryAdd(key, ycd))
                    {
                        TryLoadEnqueue(ycd);
                    }
                    else
                    {
                        ycd.LoadQueued = false;
                        //ErrorLog("Out of cache space - couldn't load ycd: " + JenkIndex.GetString(hash)); //too spammy...
                    }
                }
                else
                {
                    //ErrorLog("Ycd not found: " + JenkIndex.GetString(hash)); //too spammy...
                }
            }
            else if (!ycd.Loaded)
            {
                TryLoadEnqueue(ycd);
            }
            return ycd;
        }
    }
    public YedFile? GetYed(uint hash)
    {
        if (!IsInited)
            return null;
        
        lock (requestSyncRoot)
        {
            var key = new GameFileCacheKey(hash, GameFileType.Yed);
            YedFile yed = mainCache.TryGet(key) as YedFile;
            if (yed == null)
            {
                var e = GetYedEntry(hash);
                if (e is null)
                {
                    return null;
                }
                
                yed = new YedFile(e);
                if (mainCache.TryAdd(key, yed))
                {
                    TryLoadEnqueue(yed);
                }
                else
                {
                    yed.LoadQueued = false;
                    //ErrorLog("Out of cache space - couldn't load yed: " + JenkIndex.GetString(hash)); //too spammy...
                }
            }
            else if (!yed.Loaded)
            {
                TryLoadEnqueue(yed);
            }
            return yed;
        }
    }
    public YnvFile? GetYnv(uint hash)
    {
        if (!IsInited)
            return null;
        
        lock (requestSyncRoot)
        {
            var key = new GameFileCacheKey(hash, GameFileType.Ynv);
            YnvFile ynv = mainCache.TryGet(key) as YnvFile;
            if (ynv == null)
            {
                var e = GetYnvEntry(hash);
                if (e == null)
                {
                    return null;
                }
                ynv = new YnvFile(e);
                if (mainCache.TryAdd(key, ynv))
                {
                    TryLoadEnqueue(ynv);
                }
                else
                {
                    ynv.LoadQueued = false;
                    //ErrorLog("Out of cache space - couldn't load ycd: " + JenkIndex.GetString(hash)); //too spammy...
                }
            }
            else if (!ynv.Loaded)
            {
                TryLoadEnqueue(ynv);
            }
            return ynv;
        }
    }


    public RpfFileEntry? GetYdrEntry(uint hash)
    {
        _ = YdrDict.TryGetValue(hash, out var entry);
        return entry;
    }
    
    public RpfFileEntry? GetYddEntry(uint hash)
    {
        _ = YddDict.TryGetValue(hash, out var entry);
        return entry;
    }
    
    public RpfFileEntry? GetYtdEntry(uint hash)
    {
        _ = YtdDict.TryGetValue(hash, out var entry);
        return entry;
    }
    
    public RpfFileEntry? GetYmapEntry(uint hash)
    {
        if (!YmapDict.TryGetValue(hash, out var entry))
        {
            AllYmapsDict.TryGetValue(hash, out entry);
        }
        return entry;
    }
    
    public RpfFileEntry? GetYftEntry(uint hash)
    {
        _ = YftDict.TryGetValue(hash, out var entry);
        return entry;
    }
    
    public RpfFileEntry? GetYbnEntry(uint hash)
    {
        _ = YbnDict.TryGetValue(hash, out var entry);
        return entry;
    }
    
    public RpfFileEntry? GetYcdEntry(uint hash)
    {
        _ = YcdDict.TryGetValue(hash, out var entry);
        return entry;
    }
    
    public RpfFileEntry? GetYedEntry(uint hash)
    {
        _ = YedDict.TryGetValue(hash, out var entry);
        return entry;
    }
    
    public RpfFileEntry? GetYnvEntry(uint hash)
    {
        _ = YnvDict.TryGetValue(hash, out var entry);
        return entry;
    }



    public bool LoadFile<T>(T? file) where T : GameFile, PackedFile
    {
        RpfFileEntry entry = file?.RpfFileEntry;
        if (entry is not null)
        {
            return RpfMan.LoadFile(file, entry);
        }
        return false;
    }


    /// <summary>Like <see cref="LoadFile{T}"/>, through a pooled buffer; see <see cref="RpfManager.LoadResourceFilePooled{T}"/>.</summary>
    private bool LoadResourceFilePooled<T>(T? file) where T : GameFile, PackedFile
    {
        RpfFileEntry entry = file?.RpfFileEntry;
        return (entry is not null) && RpfMan.LoadResourceFilePooled(file, entry);
    }


    public T GetFileUncached<T>(RpfFileEntry e) where T : GameFile, new()
    {
        var f = new T
        {
            RpfFileEntry = e
        };
        TryLoadEnqueue(f);
        return f;
    }


    public void BeginFrame()
    {
        lock (requestSyncRoot)
        {
            mainCache.BeginFrame();
        }
    }

    /// <summary>Keeps a file cached that is used this frame without requesting it again, see <see cref="Cache{TKey, TVal}.Touch"/>.</summary>
    public void Touch(GameFile file)
    {
        if (file.LastUseTime == mainCache.CurrentTime) return; //already marked this frame, no need to wait for the lock
        lock (requestSyncRoot)
        {
            mainCache.Touch(file);
        }
    }


    public bool ContentThreadProc()
    {
        using var lockScope = updateSyncRoot.EnterScope();

        //bool loadedsomething = false;

        int itemcount = 0;

        while (itemcount < MaxItemsPerLoop && requestQueue.TryDequeue(out var req))
        {
            //process content requests.
            if (req.Loaded)
            {
                req.LoadQueued = false;
                continue; //it's already loaded... (somehow)
            }

            itemcount++;

            try
            {
                switch (req.Type)
                {
                    case GameFileType.Ydr:
                        req.Loaded = LoadResourceFilePooled(req as YdrFile);
                        break;
                    case GameFileType.Ydd:
                        req.Loaded = LoadResourceFilePooled(req as YddFile);
                        break;
                    case GameFileType.Ytd:
                        req.Loaded = LoadResourceFilePooled(req as YtdFile);
                        //if (req.Loaded) AddTextureLookups(req as YtdFile);
                        break;
                    case GameFileType.Ymap:
                        YmapFile y = req as YmapFile;
                        req.Loaded = LoadFile(y);
                        if (req.Loaded) y.InitYmapEntityArchetypes(this);
                        break;
                    case GameFileType.Yft:
                        req.Loaded = LoadResourceFilePooled(req as YftFile);
                        break;
                    case GameFileType.Ybn:
                        req.Loaded = LoadResourceFilePooled(req as YbnFile);
                        break;
                    case GameFileType.Ycd:
                        req.Loaded = LoadResourceFilePooled(req as YcdFile);
                        break;
                    case GameFileType.Yed:
                        req.Loaded = LoadResourceFilePooled(req as YedFile);
                        break;
                    case GameFileType.Ynv:
                        req.Loaded = LoadFile(req as YnvFile);
                        break;
                    case GameFileType.Yld:
                        req.Loaded = LoadResourceFilePooled(req as YldFile);
                        break;
                    default:
                        break;
                }

                UpdateStatus($"{(req.Loaded ? "Loaded " : "Error loading ")}{req}");

                if (!req.Loaded)
                {
                    Trace.TraceError($"Error loading {req}");
                }
            }
#if !DEBUG //debug builds let it through to the debugger
            catch (Exception ex)
            {
                Trace.TraceError($"Failed to load file {req.Name}: {ex.Message}");
                //TODO: try to stop subsequent attempts to load this!
            }
#endif
            finally
            {
                req.LoadQueued = false; //so it can be queued again if it didn't load
            }

            //loadedsomething = true;
        }

        //whether or not we need another content thread loop
        bool itemsStillPending = (itemcount >= MaxItemsPerLoop);


        return itemsStillPending;
    }






    private void AddTextureLookups(YtdFile ytd)
    {
        if (ytd?.TextureDict?.TextureNameHashes?.data_items == null)
            return;

        lock (textureSyncRoot)
        {
            foreach (var hash in ytd.TextureDict.TextureNameHashes.data_items)
            {
                textureLookup[hash] = ytd.RpfFileEntry;
            }

        }
    }
    public YtdFile TryGetTextureDictForTexture(uint hash)
    {
        lock (textureSyncRoot)
        {
            RpfFileEntry e;
            if (textureLookup.TryGetValue(hash, out e))
            {
                return GetYtd(e.ShortNameHash);
            }

        }
        return null;
    }
    public YtdFile TryGetParentYtd(uint hash)
    {
        MetaHash phash;
        if (textureParents.TryGetValue(hash, out phash))
        {
            return GetYtd(phash);
        }
        return null;
    }
    public uint TryGetParentYtdHash(uint hash)
    {
        MetaHash phash = 0;
        textureParents.TryGetValue(hash, out phash);
        return phash;
    }
    public uint TryGetHDTextureHash(uint txdhash)
    {
        MetaHash hdhash = 0;
        if (hdtexturelookup?.TryGetValue(txdhash, out hdhash) ?? false)
        {
            return hdhash;
        }
        return txdhash;
    }

    public Texture TryFindTextureInParent(uint texhash, uint txdhash)
    {
        Texture tex = null;

        var ytd = TryGetParentYtd(txdhash);
        while ((ytd != null) && (tex == null))
        {
            if (ytd.Loaded && (ytd.TextureDict != null))
            {
                tex = ytd.TextureDict.Lookup(texhash);
            }
            if (tex == null)
            {
                ytd = TryGetParentYtd(ytd.Key.Hash);
            }
        }

        return tex;
    }








    public DrawableBase TryGetDrawable(BaseArchetype arche)
    {
        if (arche == null) return null;
        uint drawhash = arche.Hash;
        DrawableBase drawable = null;
        if ((arche.DrawableDict != 0))// && (arche.DrawableDict != arche.Hash))
        {
            //try get drawable from ydd...
            YddFile ydd = GetYdd(arche.DrawableDict);
            if (ydd != null)
            {
                if (ydd.Loaded && (ydd.Dict != null))
                {
                    Drawable d;
                    ydd.Dict.TryGetValue(drawhash, out d); //can't out to base class?
                    drawable = d;
                    if (drawable == null)
                    {
                        return null; //drawable wasn't in dict!!
                    }
                }
                else
                {
                    return null; //ydd not loaded yet, or has no dict
                }
            }
            else
            {
                //return null; //couldn't find drawable dict... quit now?
            }
        }
        if (drawable == null)
        {
            //try get drawable from ydr.
            YdrFile ydr = GetYdr(drawhash);
            if (ydr != null)
            {
                if (ydr.Loaded)
                {
                    drawable = ydr.Drawable;
                }
            }
            else
            {
                YftFile yft = GetYft(drawhash);
                if (yft != null)
                {
                    if (yft.Loaded)
                    {
                        if (yft.Fragment != null)
                        {
                            drawable = yft.Fragment.Drawable;
                        }
                    }
                }
            }
        }

        return drawable;
    }

    public async Task<(DrawableBase drawable, bool waitingForLoad)> TryGetDrawableAsync(BaseArchetype arche)
    {
        bool waitingForLoad = false;
        if (arche == null) return (null, false);

        uint drawhash = arche.Hash;
        DrawableBase drawable = null;

        // Run Ydd, Ydr, and Yft parts in parallel
        var yddTask = Task.Run(() => TryGetDrawableFromYdd(arche, drawhash, ref drawable));
        var ydrTask = Task.Run(() => TryGetDrawableFromYdr(drawhash, ref drawable));
        var yftTask = Task.Run(() => TryGetDrawableFromYft(drawhash, ref drawable));

        // Wait for any of them to complete
        await Task.WhenAny(yddTask, ydrTask, yftTask);

        // After any task completes, check if drawable is loaded or if we are still waiting
        if (drawable != null) return (drawable, waitingForLoad);

        // If all tasks are still running, check their load status
        if (yddTask.Status != TaskStatus.RanToCompletion || ydrTask.Status != TaskStatus.RanToCompletion || yftTask.Status != TaskStatus.RanToCompletion)
        {
            waitingForLoad = true;
            return (null, true); // Not ready yet, return early
        }

        return (drawable, waitingForLoad);
    }

    // Helper functions for Ydd, Ydr, and Yft

    private void TryGetDrawableFromYdd(BaseArchetype arche, uint drawhash, ref DrawableBase drawable)
    {
        if (arche.DrawableDict != 0)
        {
            YddFile ydd = GetYdd(arche.DrawableDict);
            if (ydd != null && ydd.Loaded && ydd.Dict != null && ydd.Dict.TryGetValue(drawhash, out Drawable d))
            {
                drawable = d;
            }
        }
    }

    private void TryGetDrawableFromYdr(uint drawhash, ref DrawableBase drawable)
    {
        if (drawable == null)
        {
            YdrFile ydr = GetYdr(drawhash);
            if (ydr != null && ydr.Loaded)
            {
                drawable = ydr.Drawable;
            }
        }
    }

    private void TryGetDrawableFromYft(uint drawhash, ref DrawableBase drawable)
    {
        if (drawable == null)
        {
            YftFile yft = GetYft(drawhash);
            if (yft != null && yft.Loaded)
            {
                drawable = yft.Fragment?.Drawable;
            }
        }
    }










    private string[] GetExcludePaths()
    {
        string[] exclpaths = ExcludeFolders.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries);
        if (exclpaths.Length > 0)
        {
            for (int i = 0; i < exclpaths.Length; i++)
            {
                exclpaths[i] = exclpaths[i].ToLowerInvariant();
            }
        }
        else
        {
            exclpaths = null;
        }
        return exclpaths;
    }



    public static Dictionary<MetaHash, ShaderGen9XmlDataCollection> ShadersGen9ConversionData;
    public static void EnsureShadersGen9ConversionData()
    {
        if (ShadersGen9ConversionData != null) return;

        var path = System.Reflection.Assembly.GetExecutingAssembly().Location;
        var dir = Path.GetDirectoryName(path);
        var fpath = Path.Combine(dir, "ShadersGen9Conversion.xml");
        if (File.Exists(fpath) == false) throw new Exception("Unable to load ShadersGen9Conversion.xml");//where's the XML file huh?
        var gen9xml = File.ReadAllText(fpath);
        var xdoc = new XmlDocument();
        xdoc.LoadXml(gen9xml);
        var shaders = xdoc.SelectNodesFast("ShadersGen9Conversion/Item");
        var dict = new Dictionary<MetaHash, ShaderGen9XmlDataCollection>();
        var infos = new List<ShaderParamInfoG9>();
        var svdict = new Dictionary<byte, byte>();
        foreach (XmlNode shader in shaders)
        {
            infos.Clear();
            svdict.Clear();

            var name = Xml.GetChildInnerText(shader, "Name")?.ToLowerInvariant();
            var hash = new MetaHash(JenkHash.GenHash(name));
            var dc = new ShaderGen9XmlDataCollection();
            dc.Name = hash;
            dc.BufferSizes = Xml.GetChildRawIntArray(shader, "BufferSizes");
            dc.ParamsMapLegacyToGen9 = new Dictionary<MetaHash, MetaHash>();
            dc.ParamsMapGen9ToLegacy = new Dictionary<MetaHash, MetaHash>();

            var pnodes = shader.SelectNodesFast("Parameters/Item");
            foreach (XmlNode p in pnodes)
            {
                var ptype = Xml.GetStringAttribute(p, "type");
                var pname = Xml.GetStringAttribute(p, "name")?.ToLowerInvariant();
                var pnameold = Xml.GetStringAttribute(p, "old")?.ToLowerInvariant();
                var phash = JenkHash.GenHash(pname);
                var phashold = JenkHash.GenHash(pnameold);
                if (phash != 0)
                {
                    if (pname.StartsWith("hash_"))
                    {
                        phash = (MetaHash)Convert.ToUInt32(pname.Substring(5), 16);
                    }
                    else
                    {
                        JenkIndex.Ensure(pname);
                    }
                }
                Enum.TryParse<ShaderParamTypeG9>(ptype, out var pt);
                var ps = new ShaderParamInfoG9();
                ps.Name = phash;
                ps.Type = pt;
                switch (pt)
                {
                    case ShaderParamTypeG9.Texture: 
                        ps.TextureIndex = (byte)Xml.GetIntAttribute(p, "index"); 
                        break;
                    case ShaderParamTypeG9.Unknown: 
                        ps.SamplerIndex = (byte)Xml.GetIntAttribute(p, "index"); 
                        break;
                    case ShaderParamTypeG9.Sampler: 
                        ps.SamplerIndex = (byte)Xml.GetIntAttribute(p, "index"); 
                        svdict[ps.SamplerIndex] = (byte)Xml.GetIntAttribute(p, "sampler"); 
                        break;
                    case ShaderParamTypeG9.CBuffer: 
                        ps.CBufferIndex = (byte)Xml.GetIntAttribute(p, "buffer"); 
                        ps.ParamLength = (ushort)Xml.GetUIntAttribute(p, "length"); 
                        ps.ParamOffset = (ushort)Xml.GetUIntAttribute(p, "offset");
                        break;
                }
                infos.Add(ps);

                if ((phash != 0) && (phashold != 0))
                {
                    dc.ParamsMapLegacyToGen9[phashold] = phash;
                    dc.ParamsMapGen9ToLegacy[phash] = phashold;
                }

            }
            dc.ParamInfos = infos.ToArray();

            var scnt = 0;
            foreach (var kvp in svdict) if (kvp.Key >= scnt) scnt = kvp.Key + 1;
            var svals = new byte[scnt];
            foreach (var kvp in svdict) svals[kvp.Key] = kvp.Value;
            dc.SamplerValues = svals;

            dict[hash] = dc;
        }

        ShadersGen9ConversionData = dict;

    }
    public class ShaderGen9XmlDataCollection
    {
        public MetaHash Name;
        public int[] BufferSizes;
        public byte[] SamplerValues;
        public ShaderParamInfoG9[] ParamInfos;
        public Dictionary<MetaHash, MetaHash> ParamsMapGen9ToLegacy;
        public Dictionary<MetaHash, MetaHash> ParamsMapLegacyToGen9;
    }
}
