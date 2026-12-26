using System.ComponentModel;
using System.Threading;
using CodeWalker.GameFiles;
using CodeWalker.Mathematics;
using System.Numerics;

namespace CodeWalker.World;

[TypeConverter(typeof(ExpandableObjectConverter))]
public sealed class Vehicle
{
    public string Name { get; set; } = string.Empty;
    public MetaHash NameHash { get; set; } = 0;//base vehicle name hash
    public MetaHash ModelHash { get; set; } = 0;//vehicle model name hash, can be _hi

    public VehicleInitData? InitData { get; set; }
    public YftFile? Yft { get; set; }

    public YcdFile? ConvRoofDict { get; set; }
    public ClipMapEntry? ConvRoofClip { get; set; }

    public string DisplayMake { get; set; } = string.Empty;//make display name
    public string DisplayName { get; set; } = string.Empty;//model display name

    public YmapEntityDef RenderEntity = new (); //placeholder entity object for rendering

    public Vector3 Position { get; set; } = Vector3.Zero;
    public Quaternion Rotation { get; set; } = Quaternion.Identity;


    public void Init(string name, GameFileCache gfc, bool hidef = true)
    {
        Name = name;
        MetaHash modelhash = JenkHash.GenHashLower(name);
        MetaHash modelhashhi = JenkHash.GenHashLower(name + "_hi");
        var yfthash = hidef ? modelhashhi : modelhash;

        if (gfc.VehiclesInitDict.TryGetValue(modelhash, out var vid))
        {
            ConvRoofDict = null;
            ConvRoofClip = null;
            ModelHash = yfthash;
            NameHash = modelhash;
            InitData = vid;
            Yft = gfc.GetYft(ModelHash);
            while ((Yft != null) && (!Yft.Loaded))
            {
                Thread.Sleep(1);//kinda hacky
                Yft = gfc.GetYft(ModelHash);
            }

            DisplayMake = GlobalText.TryGetString(JenkHash.GenHash(vid.vehicleMakeName.ToLowerInvariant()));
            DisplayName = GlobalText.TryGetString(JenkHash.GenHash(vid.gameName.ToLowerInvariant()));

            if (!string.IsNullOrEmpty(vid.animConvRoofDictName) && (vid.animConvRoofDictName.ToLowerInvariant() != "null"))
            {
                var ycdhash = JenkHash.GenHash(vid.animConvRoofDictName.ToLowerInvariant());
                var cliphash = JenkHash.GenHash(vid.animConvRoofName?.ToLowerInvariant());
                ConvRoofDict = gfc.GetYcd(ycdhash);
                while ((ConvRoofDict != null) && (!ConvRoofDict.Loaded))
                {
                    Thread.Sleep(1);//kinda hacky
                    ConvRoofDict = gfc.GetYcd(ycdhash);
                }
                ClipMapEntry cme = null;
                ConvRoofDict?.ClipMap?.TryGetValue(cliphash, out cme);
                ConvRoofClip = cme;
            }
        }
        else
        {
            ModelHash = 0;
            NameHash = 0;
            InitData = null;
            Yft = null;
            DisplayMake = "-";
            DisplayName = "-";
            ConvRoofDict = null;
            ConvRoofClip = null;
        }
        
        UpdateEntity();
    }
    
    public void UpdateEntity()
    {
        RenderEntity.SetPosition(Position);
        RenderEntity.SetOrientation(Rotation);
    }
}
