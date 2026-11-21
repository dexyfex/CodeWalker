using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;

namespace CodeWalker.GameFiles
{
    [TypeConverter(typeof(ExpandableObjectConverter))]
    public class YtypFile : GameFile, PackedFile
    {


        public Meta? Meta { get; set; }
        public PsoFile? Pso { get; set; }
        public RbfFile? Rbf { get; set; }


        public uint NameHash { get; set; }
        public string[]? Strings { get; set; }

        public CMapTypes _CMapTypes;
        public CMapTypes CMapTypes { get => _CMapTypes; set => _CMapTypes = value; }

        public BaseArchetype[] AllArchetypes { get; set; } = [];

        public MetaWrapper[]? Extensions { get; set; }

        public CCompositeEntityType[]? CompositeEntityTypes { get; set; }
        public CCompEntityAnims[]?[]? CompositeEntityAnims { get; set; } //per CompositeEntityTypes item
        public CCompEntityEffectsData[]?[]?[]? CompositeEntityEffects { get; set; } //per CompositeEntityAnims item


        //fields used by the editor:
        public bool HasChanged { get; set; } = false;
        public List<string> SaveWarnings = null;



        public YtypFile() : base(null, GameFileType.Ytyp)
        {
        }
        public YtypFile(RpfFileEntry? entry) : base(entry, GameFileType.Ytyp)
        {
        }


        public override string ToString()
        {
            return (RpfFileEntry != null) ? RpfFileEntry.Name : string.Empty;
        }

        public byte[] Save()
        {
            MetaBuilder mb = new MetaBuilder();

            var mdb = mb.EnsureBlock(MetaName.CMapTypes);

            CMapTypes mapTypes = CMapTypes;

            if (Extensions is not { Length: > 0 })
                mapTypes.extensions = new Array_StructurePointer();
            else
                mapTypes.extensions = mb.AddWrapperArrayPtr(Extensions);

            if (AllArchetypes.Length > 0)
            {
                for (int i = 0; i < AllArchetypes.Length; i++)
                {
                    var arch = AllArchetypes[i]; //save the extensions first..
                    if (arch.BaseArchetypeDef.extensions.Count1 > 0)
                    {
                        arch.BaseArchetypeDef.extensions = mb.AddWrapperArrayPtr(arch.Extensions);
                    }
                }

                MetaPOINTER[] ptrs = new MetaPOINTER[AllArchetypes.Length];
                for (int i = 0; i < AllArchetypes.Length; i++)
                {
                    var arch = AllArchetypes[i];
                    switch (arch)
                    {
                        case TimeArchetype t:
                            ptrs[i] = mb.AddItemPtr(MetaName.CTimeArchetypeDef, t._TimeArchetypeDef);
                            break;
                        case MloArchetype m:
                            try
                            {
                                m._MloArchetypeDef._MloArchetypeDef.entities = mb.AddWrapperArrayPtr(m.entities);
                                m._MloArchetypeDef._MloArchetypeDef.rooms = mb.AddWrapperArray(m.rooms);
                                m._MloArchetypeDef._MloArchetypeDef.portals = mb.AddWrapperArray(m.portals);
                                m._MloArchetypeDef._MloArchetypeDef.entitySets = mb.AddWrapperArray(m.entitySets);
                                m._MloArchetypeDef._MloArchetypeDef.timeCycleModifiers = mb.AddItemArrayPtr(MetaName.CMloTimeCycleModifier, m.timeCycleModifiers);
                            }
                            catch/* (Exception e)*/
                            {
                                //todo: log save error.
                            }
                            ptrs[i] = mb.AddItemPtr(MetaName.CMloArchetypeDef, m._MloArchetypeDef);
                            break;
                        case BaseArchetype a:
                            ptrs[i] = mb.AddItemPtr(MetaName.CBaseArchetypeDef, a.BaseArchetypeDef);
                            break;
                    }
                }
                mapTypes.archetypes = mb.AddPointerArray(ptrs);
            }
            else
            {
                mapTypes.archetypes = new Array_StructurePointer();
            }

            if (CompositeEntityTypes != null && CompositeEntityTypes.Length > 0)
            {
                //compositeEntityTypes is an inline array of structs (not pointers), and each one holds its own arrays
                var cets = new CCompositeEntityType[CompositeEntityTypes.Length];
                for (int i = 0; i < cets.Length; i++)
                {
                    var cet = CompositeEntityTypes[i];
                    var anims = (CCompEntityAnims[]?)CompositeEntityAnims?[i]?.Clone();
                    if (anims != null)
                    {
                        for (int j = 0; j < anims.Length; j++)
                        {
                            anims[j].effectsData = mb.AddItemArrayPtr(MetaName.CCompEntityEffectsData, CompositeEntityEffects?[i]?[j]);
                        }
                    }
                    cet.Animations = mb.AddItemArrayPtr(MetaName.CCompEntityAnims, anims);
                    cets[i] = cet;
                }
                mapTypes.compositeEntityTypes = mb.AddItemArrayPtr(MetaName.CCompositeEntityType, cets);
            }
            else
            {
                mapTypes.compositeEntityTypes = new Array_Structure();
            }

            mapTypes.name = NameHash;
            mapTypes.dependencies = new Array_uint(); // is this never used? possibly a todo?

            mb.AddStructureInfo(MetaName.CMapTypes);

            if ((AllArchetypes != null && AllArchetypes.Length > 0))
            {
                mb.AddStructureInfo(MetaName.CBaseArchetypeDef);
                mb.AddEnumInfo(MetaName.rage__fwArchetypeDef__eAssetType); // ASSET_TYPE_
            }

            if ((AllArchetypes != null) && (AllArchetypes.Any(x => x is MloArchetype)))
            {
                mb.AddStructureInfo(MetaName.CMloArchetypeDef);
                mb.AddStructureInfo(MetaName.CMloRoomDef);
                mb.AddStructureInfo(MetaName.CMloPortalDef);
                mb.AddStructureInfo(MetaName.CMloEntitySet);
                mb.AddStructureInfo(MetaName.CMloTimeCycleModifier);
            }

            if ((AllArchetypes != null) && (AllArchetypes.Any(x => x is MloArchetype m && m.entities.Length > 0)))
            {
                mb.AddStructureInfo(MetaName.CEntityDef);
                mb.AddEnumInfo(MetaName.rage__eLodType); //LODTYPES_
                mb.AddEnumInfo(MetaName.rage__ePriorityLevel);  //PRI_
            }

            if ((AllArchetypes != null) && (AllArchetypes.Any(x => x is TimeArchetype)))
            {
                mb.AddStructureInfo(MetaName.CTimeArchetypeDef);
            }

            if (CompositeEntityTypes?.Length > 0)
            {
                mb.AddStructureInfo(MetaName.CCompositeEntityType);
                if (CompositeEntityAnims?.Any(a => a?.Length > 0) == true)
                {
                    mb.AddStructureInfo(MetaName.CCompEntityAnims);
                }
                if (CompositeEntityEffects?.Any(c => c?.Any(e => e?.Length > 0) == true) == true)
                {
                    mb.AddStructureInfo(MetaName.CCompEntityEffectsData);
                }
            }


            mb.AddItem(MetaName.CMapTypes, mapTypes);

            Meta meta = mb.GetMeta();
            byte[] data = ResourceBuilder.Build(meta, 2);

            HasChanged = false;

            return data;
        }

        public void Load(byte[] data)
        {
            //direct load from a raw, compressed ytyp file (openIV-compatible format)

            RpfFile.LoadResourceFile(this, data, 2);

            Loaded = true;
        }

        public void Load(byte[] data, RpfFileEntry entry)
        {
            Name = entry.Name;
            RpfFileEntry = entry;
            if (entry is not RpfResourceFileEntry resentry)
            {
                MemoryStream ms = new MemoryStream(data);
                if (RbfFile.IsRBF(ms))
                {
                    Rbf = new RbfFile();
                    Rbf.Load(ms);
                }
                else if (PsoFile.IsPSO(ms))
                {
                    Pso = new PsoFile();
                    Pso.Load(ms);
                    //PsoTypes.EnsurePsoTypes(Pso);
                }
                return;
            }





            ResourceDataReader rd = new ResourceDataReader(resentry, data);

            Meta = rd.ReadBlock<Meta>();


            CMapTypes = MetaTypes.GetTypedData<CMapTypes>(Meta, MetaName.CMapTypes);


            List<BaseArchetype> allarchs = new List<BaseArchetype>();

            var ptrs = MetaTypes.GetPointerArray(Meta, CMapTypes.archetypes);
            if (ptrs is not null)
            {
                for (int i = 0; i < ptrs.Length; i++)
                {
                    ref readonly var ptr = ref ptrs[i];
                    var offset = ptr.Offset;
                    var block = Meta.GetBlock(ptr.BlockID);
                    if (block is null)
                    {
                        continue;
                    }

                    if (offset < 0 || block.Data is null || offset >= block.Data.Length)
                    {
                        continue;
                    }

                    BaseArchetype a;
                    switch (block.StructureNameHash)
                    {
                        case MetaName.CBaseArchetypeDef:
                            a = new Archetype();
                            PsoTypes.TryConvertDataRaw<CBaseArchetypeDef>(block.Data, offset, out a.BaseArchetypeDef);

                            a.Init(this);
                            a.Extensions = MetaTypes.GetExtensions(Meta, a.BaseArchetypeDef.extensions);
                            break;
                        case MetaName.CTimeArchetypeDef:
                            var ta = new TimeArchetype();
                            PsoTypes.TryConvertDataRaw<CTimeArchetypeDef>(block.Data, offset, out ta.TimeArchetypeDef);
                            ta.Init(this);
                            ta.Extensions = MetaTypes.GetExtensions(Meta, ta.BaseArchetypeDef.extensions);
                            a = ta;
                            break;
                        case MetaName.CMloArchetypeDef:
                            var ma = new MloArchetype();
                            PsoTypes.TryConvertDataRaw<CMloArchetypeDef>(block.Data, offset, out ma._MloArchetypeDef);
                            
                            ma.Init(this);
                            ma.Extensions = MetaTypes.GetExtensions(Meta, ma._MloArchetypeDef._BaseArchetypeDef.extensions);

                            ma.LoadChildren(Meta);

                            a = ma;
                            break;
                        default:
                            continue;
                    }

                    if (a != null)
                    {
                        allarchs.Add(a);
                    }
                }
            }
            AllArchetypes = allarchs.ToArray();


            Extensions = MetaTypes.GetExtensions(Meta, CMapTypes.extensions);

            if (Extensions != null)
            { }


            //AudioEmitters = MetaTypes.GetTypedDataArray<CExtensionDefAudioEmitter>(Meta, MetaName.CExtensionDefAudioEmitter);
            //if (AudioEmitters != null)
            //{ }

            //CEntityDefs = MetaTypes.GetTypedDataArray<CEntityDef>(Meta, MetaName.CEntityDef);


            CompositeEntityTypes = MetaTypes.ConvertDataArray<CCompositeEntityType>(Meta, MetaName.CCompositeEntityType, CMapTypes.compositeEntityTypes);
            if (CompositeEntityTypes != null)
            {
                CompositeEntityAnims = new CCompEntityAnims[]?[CompositeEntityTypes.Length];
                CompositeEntityEffects = new CCompEntityEffectsData[]?[]?[CompositeEntityTypes.Length];
                for (int i = 0; i < CompositeEntityTypes.Length; i++)
                {
                    var anims = MetaTypes.ConvertDataArray<CCompEntityAnims>(Meta, MetaName.CCompEntityAnims, CompositeEntityTypes[i].Animations);
                    CompositeEntityAnims[i] = anims;
                    CompositeEntityEffects[i] = anims?.Select(a => MetaTypes.ConvertDataArray<CCompEntityEffectsData>(Meta, MetaName.CCompEntityEffectsData, a.effectsData)).ToArray();
                }
            }

            NameHash = CMapTypes.name;
            if (NameHash == 0 && entry.Name is not null)
            {
                var ind = entry.Name.LastIndexOf('.');
                if (ind > 0)
                {
                    NameHash = JenkHash.GenHashLower(entry.Name.AsSpan()[..ind]);
                }
                else
                {
                    NameHash = JenkHash.GenHashLower(entry.Name);
                }
            }

            Strings = MetaTypes.GetStrings(Meta);
            if (Strings is not null)
            {
                foreach (string str in Strings)
                {
                    JenkIndex.Ensure(str); //just shove them in there
                }
            }
        }


        public void AddArchetype(BaseArchetype archetype)
        {
            if (AllArchetypes is null)
                AllArchetypes = [];
            
            AllArchetypes = [..AllArchetypes, archetype];
        }

        public BaseArchetype AddArchetype()
        {
            var a = new Archetype();
            a.BaseArchetypeDef.assetType = rage__fwArchetypeDef__eAssetType.ASSET_TYPE_DRAWABLE;
            a.BaseArchetypeDef.lodDist = 60;
            a.BaseArchetypeDef.hdTextureDist = 15;
            a.Ytyp = this;
            AddArchetype(a);
            return a;
        }

        public bool RemoveArchetype(BaseArchetype archetype)
        {
            List<BaseArchetype> archetypes = AllArchetypes.ToList();
            if (archetypes.Remove(archetype))
            {
                AllArchetypes = [.. archetypes];
                return true;
            }
            return false;
        }
    }






}
