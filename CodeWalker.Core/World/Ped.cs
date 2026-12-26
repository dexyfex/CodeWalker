using CodeWalker.GameFiles;
using CodeWalker.Mathematics;
using System.Numerics;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace CodeWalker.World;

[TypeConverter(typeof(ExpandableObjectConverter))] public sealed class Ped
{
    public string Name { get; set; } = string.Empty;
    public MetaHash NameHash { get; set; } = 0;//ped name hash
    public CPedModelInfo__InitData InitData { get; set; } = null; //ped init data
    public YddFile Ydd { get; set; } = null; //ped drawables
    public YtdFile Ytd { get; set; } = null; //ped textures
    public YldFile Yld { get; set; } = null; //ped clothes
    public YcdFile Ycd { get; set; } = null; //ped animations
    public YedFile Yed { get; set; } = null; //ped expressions
    public YftFile Yft { get; set; } = null; //ped skeleton YFT
    public PedFile Ymt { get; set; } = null; //ped variation info
    public PedVariationCollection[] Collections { get; set; } = []; //base variations first, then DLC ones
    public Dictionary<MetaHash, RpfFileEntry> DrawableFilesDict { get; set; } = null;
    public Dictionary<MetaHash, RpfFileEntry> TextureFilesDict { get; set; } = null;
    public Dictionary<MetaHash, RpfFileEntry> ClothFilesDict { get; set; } = null;
    public RpfFileEntry[] DrawableFiles { get; set; } = null;
    public RpfFileEntry[] TextureFiles { get; set; } = null;
    public RpfFileEntry[] ClothFiles { get; set; } = null;
    public ClipMapEntry AnimClip { get; set; } = null;
    public Expression Expression { get; set; } = null;
    public string[] DrawableNames { get; set; } = new string[12];
    public Drawable[] Drawables { get; set; } = new Drawable[12];
    public Texture[] Textures { get; set; } = new Texture[12];
    public Expression[] Expressions { get; set; } = new Expression[12];
    public ClothInstance[] Clothes { get; set; } = new ClothInstance[12];
    public bool EnableRootMotion { get; set; } = false; //used to toggle whether or not to include root motion when playing animations
    public Skeleton Skeleton { get; set; } = null;

    public Vector3 Position { get; set; } = Vector3.Zero;
    public Quaternion Rotation { get; set; } = Quaternion.Identity;

    public YmapEntityDef RenderEntity = new YmapEntityDef(); //placeholder entity object for rendering


    public void Init(string name, GameFileCache gfc)
    {
        var hash = JenkHash.GenHash(name.ToLowerInvariant());
        Init(hash, gfc);
        Name = name;
    }
    public void Init(MetaHash pedhash, GameFileCache gfc)
    {

        Name = string.Empty;
        NameHash = 0;
        InitData = null;
        Ydd = null;
        Ytd = null;
        Yld = null;
        Ycd = null;
        Yed = null;
        Yft = null;
        Ymt = null;
        Collections = [];
        AnimClip = null;
        for (int i = 0; i < 12; i++)
        {
            DrawableNames[i] = null;
            Drawables[i] = null;
            Textures[i] = null;
            Expressions[i] = null;
            Clothes[i] = null;
        }


        CPedModelInfo__InitData initdata = null;
        if (!gfc.PedsInitDict.TryGetValue(pedhash, out initdata)) return;

        var ycdhash = JenkHash.GenHash(initdata.ClipDictionaryName.ToLowerInvariant());
        var yedhash = JenkHash.GenHash(initdata.ExpressionDictionaryName.ToLowerInvariant());

        //bool pedchange = NameHash != pedhash;
        //Name = pedname;
        NameHash = pedhash;
        InitData = initdata;
        Ydd = gfc.GetYdd(pedhash);
        Ytd = gfc.GetYtd(pedhash);
        Ycd = gfc.GetYcd(ycdhash);
        Yed = gfc.GetYed(yedhash);
        Yft = gfc.GetYft(pedhash);

        PedFile pedFile = null;
        gfc.PedVariationsDict?.TryGetValue(pedhash, out pedFile);
        Ymt = pedFile;

        PedVariationCollection[] collections = null;
        gfc.PedVariationCollections?.TryGetValue(pedhash, out collections);
        Collections = collections ?? [];

        Dictionary<MetaHash, RpfFileEntry> peddict = null;
        gfc.PedDrawableDicts.TryGetValue(NameHash, out peddict);
        DrawableFilesDict = peddict;
        DrawableFiles = DrawableFilesDict?.Values.ToArray();
        gfc.PedTextureDicts.TryGetValue(NameHash, out peddict);
        TextureFilesDict = peddict;
        TextureFiles = TextureFilesDict?.Values.ToArray();
        gfc.PedClothDicts.TryGetValue(NameHash, out peddict);
        ClothFilesDict = peddict;
        ClothFiles = ClothFilesDict?.Values.ToArray();

        RpfFileEntry clothFile = null;
        if (ClothFilesDict?.TryGetValue(pedhash, out clothFile) ?? false)
        {
            Yld = gfc.GetFileUncached<YldFile>(clothFile);
            while ((Yld != null) && (!Yld.Loaded))
            {
                Thread.Sleep(1);//kinda hacky
                gfc.TryLoadEnqueue(Yld);
            }
        }



        while ((Ydd != null) && (!Ydd.Loaded))
        {
            Thread.Sleep(1);//kinda hacky
            Ydd = gfc.GetYdd(pedhash);
        }
        while ((Ytd != null) && (!Ytd.Loaded))
        {
            Thread.Sleep(1);//kinda hacky
            Ytd = gfc.GetYtd(pedhash);
        }
        while ((Ycd != null) && (!Ycd.Loaded))
        {
            Thread.Sleep(1);//kinda hacky
            Ycd = gfc.GetYcd(ycdhash);
        }
        while ((Yed != null) && (!Yed.Loaded))
        {
            Thread.Sleep(1);//kinda hacky
            Yed = gfc.GetYed(yedhash);
        }
        while ((Yft != null) && (!Yft.Loaded))
        {
            Thread.Sleep(1);//kinda hacky
            Yft = gfc.GetYft(pedhash);
        }


        Skeleton = Yft?.Fragment?.Drawable?.Skeleton?.Clone();

        MetaHash cliphash = JenkHash.GenHash("idle");
        ClipMapEntry cme = null;
        Ycd?.ClipMap?.TryGetValue(cliphash, out cme);
        AnimClip = cme;

        var exprhash = JenkHash.GenHash(initdata.ExpressionName.ToLowerInvariant());
        Expression expr = null;
        Yed?.ExprMap?.TryGetValue(exprhash, out expr);
        Expression = expr;


        UpdateEntity();
    }





    public void SetComponentDrawable(int index, string name, string tex, GameFileCache gfc)
    {
        var basecoll = ((Collections.Length > 0) && Collections[0].IsBase) ? Collections[0] : null;
        SetComponentDrawable(index, name, tex, basecoll, gfc);
    }

    /// <summary>
    /// Whether the drawable's model file exists, as some DLC ymts list drawables that were never shipped
    /// (e.g. mp_m_freemode_01_mp_m_heist_01, or gen9 only ones on legacy).
    /// </summary>
    public bool HasDrawableFile(MCPVDrawblData drawable, int alt, PedVariationCollection collection)
    {
        if (drawable == null) return false;
        MetaHash namehash = JenkHash.GenHash(drawable.GetDrawableName(alt).ToLowerInvariant());
        var isbase = collection?.IsBase ?? true;
        if (isbase && (Ydd?.Dict?.ContainsKey(namehash) ?? false)) return true;
        return collection?.DrawableFiles.ContainsKey(namehash) ?? false;
    }

    public void SetComponentDrawable(int index, MCPVDrawblData drawable, int alt, int tex, PedVariationCollection collection, GameFileCache gfc)
    {
        if (drawable == null)
        {
            SetComponentDrawable(index, null, null, collection, gfc);
            return;
        }
        var name = drawable.GetDrawableName(alt);
        var texname = (drawable.TexData?.Length > 0) ? drawable.GetTextureName(Math.Clamp(tex, 0, drawable.TexData.Length - 1)) : null;
        SetComponentDrawable(index, name, texname, collection, gfc);
    }

    /// <summary>
    /// Sets a component by its drawable index as the game numbers them: the base drawables first,
    /// then each DLC collection's in turn.
    /// </summary>
    public void SetComponentDrawable(int index, int drawbl, int alt, int tex, GameFileCache gfc)
    {
        foreach (var collection in Collections)
        {
            var drawables = collection.GetComponentData(index)?.DrawblData3;
            var count = drawables?.Length ?? 0;
            if (drawbl < count)
            {
                SetComponentDrawable(index, drawables[drawbl], alt, tex, collection, gfc);
                return;
            }
            drawbl -= count;
        }
    }

    private void SetComponentDrawable(int index, string name, string tex, PedVariationCollection collection, GameFileCache gfc)
    {
        if (string.IsNullOrEmpty(name))
        {
            DrawableNames[index] = null;
            Drawables[index] = null;
            Textures[index] = null;
            Expressions[index] = null;
            Clothes[index] = null;
            return;
        }

        //the ped's own ydd/ytd/yld only hold base drawables, DLC ones use the same names so must come from their collection's files
        var isbase = collection?.IsBase ?? true;

        MetaHash namehash = JenkHash.GenHash(name.ToLowerInvariant());
        Drawable d = null;
        if (isbase && (Ydd?.Dict != null))
        {
            Ydd.Dict.TryGetValue(namehash, out d);
        }
        if ((d == null) && (collection != null))
        {
            if (collection.DrawableFiles.TryGetValue(namehash, out var file))
            {
                var ydd = gfc.GetFileUncached<YddFile>(file);
                while ((ydd != null) && (!ydd.Loaded))
                {
                    Thread.Sleep(1);//kinda hacky
                    gfc.TryLoadEnqueue(ydd);
                }
                if (ydd?.Drawables?.Length > 0)
                {
                    d = ydd.Drawables[0];//should only be one in this dict
                }
            }
        }

        Texture t = null;
        if (!string.IsNullOrEmpty(tex))
        {
            MetaHash texhash = JenkHash.GenHash(tex.ToLowerInvariant());
            if (isbase && (Ytd?.TextureDict?.Dict != null))
            {
                Ytd.TextureDict.Dict.TryGetValue(texhash, out t);
            }
            if ((t == null) && (collection != null))
            {
                if (collection.TextureFiles.TryGetValue(texhash, out var file))
                {
                    var ytd = gfc.GetFileUncached<YtdFile>(file);
                    while ((ytd != null) && (!ytd.Loaded))
                    {
                        Thread.Sleep(1);//kinda hacky
                        gfc.TryLoadEnqueue(ytd);
                    }
                    if (ytd?.TextureDict?.Textures?.DataItems.Length > 0)
                    {
                        t = ytd.TextureDict.Textures.DataItems[0];//should only be one in this dict
                    }
                }
            }
        }

        CharacterCloth cc = null;
        if (isbase && (Yld?.Dict != null))
        {
            Yld.Dict.TryGetValue(namehash, out cc);
        }
        if ((cc == null) && (collection != null))
        {
            if (collection.ClothFiles.TryGetValue(namehash, out var file))
            {
                var yld = gfc.GetFileUncached<YldFile>(file);
                while ((yld != null) && (!yld.Loaded))
                {
                    Thread.Sleep(1);//kinda hacky
                    gfc.TryLoadEnqueue(yld);
                }
                if (yld?.ClothDictionary?.Clothes?.DataItems?.Length > 0)
                {
                    cc = yld.ClothDictionary.Clothes.DataItems[0];//should only be one in this dict
                }
            }
        }
        ClothInstance c = null;
        if (cc != null)
        {
            c = new ClothInstance();
            c.Init(cc, Skeleton);
        }

        Expression e = null;
        if (isbase && (Yed?.ExprMap != null))
        {
            Yed.ExprMap.TryGetValue(namehash, out e);
        }

        //clear anything the new drawable doesn't have, so parts of the previous one don't stay behind
        Drawables[index] = d?.ShallowCopy() as Drawable;
        Textures[index] = t;
        Clothes[index] = c;
        Expressions[index] = e;

        DrawableNames[index] = name;
    }

    public void LoadDefaultComponents(GameFileCache gfc)
    {
        for (int i = 0; i < 12; i++)
        {
            SetComponentDrawable(i, 0, 0, 0, gfc);
        }
    }




    public void UpdateEntity()
    {
        RenderEntity.SetPosition(Position);
        RenderEntity.SetOrientation(Rotation);
    }

}