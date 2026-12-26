using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using CodeWalker.Mathematics;
using System.Numerics;
using System.IO;
using System.Xml;

using TC = System.ComponentModel.TypeConverterAttribute;
using EXP = System.ComponentModel.ExpandableObjectConverter;
using CodeWalker.Core.GameFiles.Utils;

namespace CodeWalker.GameFiles;

[TC(typeof(EXP))]
public sealed class CarColsFile : GameFile, PackedFile
{
    public PsoFile Pso { get; set; }
    public string Xml { get; set; }

    public CVehicleModelInfoVarGlobal VehicleModelInfo { get; set; }

    public CarColsFile() : base(null, GameFileType.CarCols)
    { }
    public CarColsFile(RpfFileEntry entry) : base(entry, GameFileType.CarCols)
    {
    }

    public void Load(byte[] data, RpfFileEntry entry)
    {
        RpfFileEntry = entry;
        Name = entry.Name;
        FilePath = Name;



        //can be PSO .ymt or XML .meta
        MemoryStream ms = new MemoryStream(data);
        if (PsoFile.IsPSO(ms))
        {
            Pso = new PsoFile();
            Pso.Load(data);
            Xml = PsoXml.GetXml(Pso); //yep let's just convert that to XML :P
        }
        else
        {
            Xml = TextUtil.GetUTF8Text(data);
        }

        XmlDocument xdoc = new XmlDocument(XmlUtils.NameTable);
        if (!string.IsNullOrEmpty(Xml))
        {
            try
            {
                xdoc.LoadXml(Xml);
            }
            catch (Exception ex)
            {
                var msg = ex.Message;
            }
        }
        else
        { }


        if (xdoc.DocumentElement != null)
        {
            VehicleModelInfo = new CVehicleModelInfoVarGlobal(xdoc.DocumentElement);
        }




        Loaded = true;
    }

}


[TC(typeof(EXP))] public sealed class CVehicleModelInfoVarGlobal
{
    public CVehicleModelInfoVarGlobal_465922034 VehiclePlates { get; set; }
    public CVehicleModelColor[] Colors { get; set; }
    public CVehicleMetallicSetting[] MetallicSettings { get; set; }
    public CVehicleWindowColor[] WindowColors { get; set; }
    public vehicleLightSettings[] Lights { get; set; }
    public sirenSettings[] Sirens { get; set; }
    public CVehicleKit[] Kits { get; set; }
    public CVehicleWheel[][] Wheels { get; set; }
    public CVehicleModelInfoVarGlobal_3062246906 GlobalVariationData { get; set; }
    public CVehicleXenonLightColor[] XenonLightColors { get; set; }

    public CVehicleModelInfoVarGlobal(XmlNode node)
    {

        //for carcols wheels:
        //< Item /> < !--VWT_SPORT-- >
        //< Item /> < !--VWT_MUSCLE-- >
        //< Item /> < !--VWT_LOWRIDER-- >
        //< Item /> < !--VWT_SUV-- >
        //< Item /> < !--VWT_OFFROAD-- >
        //< Item /> < !--VWT_TUNER-- >
        //< Item /> < !--VWT_BIKE-- >
        //< Item /> < !--VWT_HIEND-- >
        //< Item /> < !--VWT_SUPERMOD1-- >
        //< Item >  < !--VWT_SUPERMOD2-- >

        XmlNode cnode;
        cnode = node.SelectSingleNodeFast("VehiclePlates");
        if (cnode != null)
        {
            VehiclePlates = new CVehicleModelInfoVarGlobal_465922034(cnode);
        }
        cnode = node.SelectSingleNodeFast("Colors");
        if (cnode != null)
        {
            var items = cnode.SelectNodesFast("Item");
            if (items.Count > 0)
            {
                Colors = new CVehicleModelColor[items.Count];
                for (int i = 0; i < items.Count; i++)
                {
                    Colors[i] = new CVehicleModelColor(items[i]);
                }
            }
        }
        cnode = node.SelectSingleNodeFast("MetallicSettings");
        if (cnode != null)
        {
            var items = cnode.SelectNodesFast("Item");
            if (items.Count > 0)
            {
                MetallicSettings = new CVehicleMetallicSetting[items.Count];
                for (int i = 0; i < items.Count; i++)
                {
                    MetallicSettings[i] = new CVehicleMetallicSetting(items[i]);
                }
            }
        }
        cnode = node.SelectSingleNodeFast("WindowColors");
        if (cnode != null)
        {
            var items = cnode.SelectNodesFast("Item");
            if (items.Count > 0)
            {
                WindowColors = new CVehicleWindowColor[items.Count];
                for (int i = 0; i < items.Count; i++)
                {
                    WindowColors[i] = new CVehicleWindowColor(items[i]);
                }
            }
        }
        cnode = node.SelectSingleNodeFast("Lights");
        if (cnode != null)
        {
            var items = cnode.SelectNodesFast("Item");
            if (items.Count > 0)
            {
                Lights = new vehicleLightSettings[items.Count];
                for (int i = 0; i < items.Count; i++)
                {
                    Lights[i] = new vehicleLightSettings(items[i]);
                }
            }
        }
        cnode = node.SelectSingleNodeFast("Sirens");
        if (cnode != null)
        {
            var items = cnode.SelectNodesFast("Item");
            if (items.Count > 0)
            {
                Sirens = new sirenSettings[items.Count];
                for (int i = 0; i < items.Count; i++)
                {
                    Sirens[i] = new sirenSettings(items[i]);
                }
            }
        }
        cnode = node.SelectSingleNodeFast("Kits");
        if (cnode != null)
        {
            var items = cnode.SelectNodesFast("Item");
            if (items.Count > 0)
            {
                Kits = new CVehicleKit[items.Count];
                for (int i = 0; i < items.Count; i++)
                {
                    Kits[i] = new CVehicleKit(items[i]);
                }
            }
        }
        cnode = node.SelectSingleNodeFast("Wheels");
        if (cnode != null)
        {
            var items = cnode.SelectNodesFast("Item");
            if (items.Count > 0)
            {
                Wheels = new CVehicleWheel[items.Count][];
                for (int i = 0; i < items.Count; i++)
                {
                    var item = items[i];
                    var items2 = item.SelectNodesFast("Item");
                    if (items2.Count > 0)
                    {
                        var wheelarr = new CVehicleWheel[items2.Count];
                        for (int j = 0; j < items2.Count; j++)
                        {
                            wheelarr[j] = new CVehicleWheel(items2[j]);
                        }
                        Wheels[i] = wheelarr;
                    }
                }
            }
        }
        cnode = node.SelectSingleNodeFast("GlobalVariationData");
        if (cnode != null)
        {
            GlobalVariationData = new CVehicleModelInfoVarGlobal_3062246906(cnode);
        }
        cnode = node.SelectSingleNodeFast("XenonLightColors");
        if (cnode != null)
        {
            var items = cnode.SelectNodesFast("Item");
            if (items.Count > 0)
            {
                XenonLightColors = new CVehicleXenonLightColor[items.Count];
                for (int i = 0; i < items.Count; i++)
                {
                    XenonLightColors[i] = new CVehicleXenonLightColor(items[i]);
                }
            }
        }

    }
}
[TC(typeof(EXP))] public sealed class CVehicleModelInfoVarGlobal_465922034 //VehiclePlates
{
    public CVehicleModelInfoVarGlobal_3027500557[] Textures { get; set; }
    public int DefaultTexureIndex { get; set; }
    public byte NumericOffset { get; set; }
    public byte AlphabeticOffset { get; set; }
    public byte SpaceOffset { get; set; }
    public byte RandomCharOffset { get; set; }
    public byte NumRandomChar { get; set; }

    public CVehicleModelInfoVarGlobal_465922034(XmlNode node)
    {
        XmlNode cnode = node.SelectSingleNodeFast("Textures");
        if (cnode != null)
        {
            var items = cnode.SelectNodesFast("Item");
            if (items.Count > 0)
            {
                Textures = new CVehicleModelInfoVarGlobal_3027500557[items.Count];
                for (int i = 0; i < items.Count; i++)
                {
                    Textures[i] = new CVehicleModelInfoVarGlobal_3027500557(items[i]);
                }
            }
        }
        DefaultTexureIndex = Xml.GetChildIntAttribute(node, "DefaultTextureIndex", "value");
        NumericOffset = (byte)Xml.GetChildIntAttribute(node, "NumericOffset", "value");
        AlphabeticOffset = (byte)Xml.GetChildIntAttribute(node, "AlphabeticOffset", "value");
        SpaceOffset = (byte)Xml.GetChildIntAttribute(node, "SpaceOffset", "value");
        RandomCharOffset = (byte)Xml.GetChildIntAttribute(node, "RandomCharOffset", "value");
        NumRandomChar = (byte)Xml.GetChildIntAttribute(node, "NumRandomChar", "value");
    }

    public override string ToString()
    {
        return (Textures?.Length ?? 0).ToString() + " Textures";
    }
}
[TC(typeof(EXP))] public sealed class CVehicleModelInfoVarGlobal_3027500557 //VehiclePlates Texture
{
    public MetaHash TextureSetName { get; set; }
    public MetaHash DiffuseMapName { get; set; }
    public MetaHash NormalMapName { get; set; }
    public Vector4 FontExtents { get; set; }
    public Vector2 MaxLettersOnPlate { get; set; }
    public uint FontColor { get; set; }
    public uint FontOutlineColor { get; set; }
    public bool IsFontOutlineEnabled { get; set; }
    public Vector2 FontOutlineMinMaxDepth { get; set; }

    public CVehicleModelInfoVarGlobal_3027500557(XmlNode node)
    {
        TextureSetName = XmlMeta.GetHash(Xml.GetChildInnerText(node, "TextureSetName"));
        DiffuseMapName = XmlMeta.GetHash(Xml.GetChildInnerText(node, "DiffuseMapName"));
        NormalMapName = XmlMeta.GetHash(Xml.GetChildInnerText(node, "NormalMapName"));
        FontExtents = Xml.GetChildVector4Attributes(node, "FontExtents");
        MaxLettersOnPlate = Xml.GetChildVector2Attributes(node, "MaxLettersOnPlate");
        FontColor = Xml.GetChildUIntAttribute(node, "FontColor", "value");
        FontOutlineColor = Xml.GetChildUIntAttribute(node, "FontOutlineColor", "value");
        IsFontOutlineEnabled = Xml.GetChildBoolAttribute(node, "IsFontOutlineEnabled", "value");
        FontOutlineMinMaxDepth = Xml.GetChildVector2Attributes(node, "FontOutlineMinMaxDepth");
    }

    public override string ToString()
    {
        return TextureSetName.ToString() + ", " + DiffuseMapName.ToString() + ", " + NormalMapName.ToString();
    }
}
[TC(typeof(EXP))] public sealed class CVehicleModelColor
{
    public uint color { get; set; }
    public CVehicleModelColor_360458334 metallicID { get; set; }
    public CVehicleModelColor_544262540 audioColor { get; set; }
    public CVehicleModelColor_2065815796 audioPrefix { get; set; }
    public MetaHash audioColorHash { get; set; }
    public MetaHash audioPrefixHash { get; set; }
    public string colorName { get; set; }

    public CVehicleModelColor(XmlNode node)
    {
        color = Xml.GetChildUIntAttribute(node, "color", "value");
        metallicID = Xml.GetChildEnumInnerText<CVehicleModelColor_360458334>(node, "metallicID");
        audioColor = Xml.GetChildEnumInnerText<CVehicleModelColor_544262540>(node, "audioColor");
        audioPrefix = Xml.GetChildEnumInnerText<CVehicleModelColor_2065815796>(node, "audioPrefix");
        audioColorHash = (uint)Xml.GetChildIntAttribute(node, "audioColorHash", "value");
        audioPrefixHash = (uint)Xml.GetChildIntAttribute(node, "audioPrefixHash", "value");
        colorName = Xml.GetChildInnerText(node, "colorName");
    }

    public override string ToString()
    {
        return colorName;
    }
}
[TC(typeof(EXP))] public sealed class CVehicleMetallicSetting
{
    public float specInt { get; set; }
    public float specFalloff { get; set; }
    public float specFresnel { get; set; }

    public CVehicleMetallicSetting(XmlNode node)
    {
        specInt = Xml.GetChildFloatAttribute(node, "specInt", "value");
        specFalloff = Xml.GetChildFloatAttribute(node, "specFalloff", "value");
        specFresnel = Xml.GetChildFloatAttribute(node, "specFresnel", "value");
    }
    public override string ToString()
    {
        return specInt.ToString() + ", " + specFalloff.ToString() + ", " + specFresnel.ToString();
    }
}
[TC(typeof(EXP))] public sealed class CVehicleWindowColor
{
    public uint color { get; set; }
    public MetaHash name { get; set; }

    public CVehicleWindowColor(XmlNode node)
    {
        color = Xml.GetChildUIntAttribute(node, "color", "value");
        name = XmlMeta.GetHash(Xml.GetChildInnerText(node, "name"));
    }
    public override string ToString()
    {
        return name.ToString();
    }
}
[TC(typeof(EXP))] public sealed class vehicleLightSettings
{
    public byte id { get; set; }
    public vehicleLight indicator { get; set; }
    public vehicleCorona rearIndicatorCorona { get; set; }
    public vehicleCorona frontIndicatorCorona { get; set; }
    public vehicleLight tailLight { get; set; }
    public vehicleCorona tailLightCorona { get; set; }
    public vehicleCorona tailLightMiddleCorona { get; set; }
    public vehicleLight headLight { get; set; }
    public vehicleCorona headLightCorona { get; set; }
    public vehicleLight reversingLight { get; set; }
    public vehicleCorona reversingLightCorona { get; set; }
    public string name { get; set; }

    public vehicleLightSettings(XmlNode node)
    {
        id = (byte)Xml.GetChildIntAttribute(node, "id", "value");
        XmlNode cnode;
        cnode = node.SelectSingleNodeFast("indicator");
        if (cnode != null)
        {
            indicator = new vehicleLight(cnode);
        }
        cnode = node.SelectSingleNodeFast("rearIndicatorCorona");
        if (cnode != null)
        {
            rearIndicatorCorona = new vehicleCorona(cnode);
        }
        cnode = node.SelectSingleNodeFast("frontIndicatorCorona");
        if (cnode != null)
        {
            frontIndicatorCorona = new vehicleCorona(cnode);
        }
        cnode = node.SelectSingleNodeFast("tailLight");
        if (cnode != null)
        {
            tailLight = new vehicleLight(cnode);
        }
        cnode = node.SelectSingleNodeFast("tailLightCorona");
        if (cnode != null)
        {
            tailLightCorona = new vehicleCorona(cnode);
        }
        cnode = node.SelectSingleNodeFast("tailLightMiddleCorona");
        if (cnode != null)
        {
            tailLightMiddleCorona = new vehicleCorona(cnode);
        }
        cnode = node.SelectSingleNodeFast("headLight");
        if (cnode != null)
        {
            headLight = new vehicleLight(cnode);
        }
        cnode = node.SelectSingleNodeFast("headLightCorona");
        if (cnode != null)
        {
            headLightCorona = new vehicleCorona(cnode);
        }
        cnode = node.SelectSingleNodeFast("reversingLight");
        if (cnode != null)
        {
            reversingLight = new vehicleLight(cnode);
        }
        cnode = node.SelectSingleNodeFast("reversingLightCorona");
        if (cnode != null)
        {
            reversingLightCorona = new vehicleCorona(cnode);
        }
        name = Xml.GetChildInnerText(node, "name");
    }
    public override string ToString()
    {
        return id.ToString() + ": " + name;
    }
}
[TC(typeof(EXP))] public sealed class vehicleLight
{
    public float intensity { get; set; }
    public float falloffMax { get; set; }
    public float falloffExponent { get; set; }
    public float innerConeAngle { get; set; }
    public float outerConeAngle { get; set; }
    public bool emmissiveBoost { get; set; }
    public uint color { get; set; }
    public MetaHash textureName { get; set; }
    public bool mirrorTexture { get; set; }

    public vehicleLight(XmlNode node)
    {
        intensity = Xml.GetChildFloatAttribute(node, "intensity", "value");
        falloffMax = Xml.GetChildFloatAttribute(node, "falloffMax", "value");
        falloffExponent = Xml.GetChildFloatAttribute(node, "falloffExponent", "value");
        innerConeAngle = Xml.GetChildFloatAttribute(node, "innerConeAngle", "value");
        outerConeAngle = Xml.GetChildFloatAttribute(node, "outerConeAngle", "value");
        emmissiveBoost = Xml.GetChildBoolAttribute(node, "emmissiveBoost", "value");
        color = Xml.GetChildUIntAttribute(node, "color", "value");
        textureName = XmlMeta.GetHash(Xml.GetChildInnerText(node, "textureName"));
        mirrorTexture = Xml.GetChildBoolAttribute(node, "mirrorTexture", "value");
    }
}
[TC(typeof(EXP))] public sealed class vehicleCorona
{
    public float size { get; set; }
    public float size_far { get; set; }
    public float intensity { get; set; }
    public float intensity_far { get; set; }
    public uint color { get; set; }
    public byte numCoronas { get; set; }
    public byte distBetweenCoronas { get; set; }
    public byte distBetweenCoronas_far { get; set; }
    public float xRotation { get; set; }
    public float yRotation { get; set; }
    public float zRotation { get; set; }
    public float zBias { get; set; }
    public bool pullCoronaIn { get; set; }

    public vehicleCorona(XmlNode node)
    {
        size = Xml.GetChildFloatAttribute(node, "size", "value");
        size_far = Xml.GetChildFloatAttribute(node, "size_far", "value");
        intensity = Xml.GetChildFloatAttribute(node, "intensity", "value");
        intensity_far = Xml.GetChildFloatAttribute(node, "intensity_far", "value");
        color = Xml.GetChildUIntAttribute(node, "color", "value");
        numCoronas = (byte)Xml.GetChildIntAttribute(node, "numCoronas", "value");
        distBetweenCoronas = (byte)Xml.GetChildIntAttribute(node, "distBetweenCoronas", "value");
        distBetweenCoronas_far = (byte)Xml.GetChildIntAttribute(node, "distBetweenCoronas_far", "value");
        xRotation = Xml.GetChildFloatAttribute(node, "xRotation", "value");
        yRotation = Xml.GetChildFloatAttribute(node, "yRotation", "value");
        zRotation = Xml.GetChildFloatAttribute(node, "zRotation", "value");
        zBias = Xml.GetChildFloatAttribute(node, "zBias", "value");
        pullCoronaIn = Xml.GetChildBoolAttribute(node, "pullCoronaIn", "value");
    }
}
[TC(typeof(EXP))] public sealed class sirenSettings
{
    public byte id { get; set; }
    public string name { get; set; }
    public float timeMultiplier { get; set; }
    public float lightFalloffMax { get; set; }
    public float lightFalloffExponent { get; set; }
    public float lightInnerConeAngle { get; set; }
    public float lightOuterConeAngle { get; set; }
    public float lightOffset { get; set; }
    public MetaHash textureName { get; set; }
    public uint sequencerBpm { get; set; }
    public sirenSettings_188820339 leftHeadLight { get; set; }
    public sirenSettings_188820339 rightHeadLight { get; set; }
    public sirenSettings_188820339 leftTailLight { get; set; }
    public sirenSettings_188820339 rightTailLight { get; set; }
    public byte leftHeadLightMultiples { get; set; }
    public byte rightHeadLightMultiples { get; set; }
    public byte leftTailLightMultiples { get; set; }
    public byte rightTailLightMultiples { get; set; }
    public bool useRealLights { get; set; }
    public sirenLight[] sirens { get; set; }

    public sirenSettings(XmlNode node)
    {
        id = (byte)Xml.GetChildIntAttribute(node, "id", "value");
        name = Xml.GetChildInnerText(node, "name");
        timeMultiplier = Xml.GetChildFloatAttribute(node, "timeMultiplier", "value");
        lightFalloffMax = Xml.GetChildFloatAttribute(node, "lightFalloffMax", "value");
        lightFalloffExponent = Xml.GetChildFloatAttribute(node, "lightFalloffExponent", "value");
        lightInnerConeAngle = Xml.GetChildFloatAttribute(node, "lightInnerConeAngle", "value");
        lightOuterConeAngle = Xml.GetChildFloatAttribute(node, "lightOuterConeAngle", "value");
        lightOffset = Xml.GetChildFloatAttribute(node, "lightOffset", "value");
        textureName = XmlMeta.GetHash(Xml.GetChildInnerText(node, "textureName"));
        sequencerBpm = Xml.GetChildUIntAttribute(node, "sequencerBpm", "value");
        XmlNode cnode;
        cnode = node.SelectSingleNodeFast("leftHeadLight");
        if (cnode != null)
        {
            leftHeadLight = new sirenSettings_188820339(cnode);
        }
        cnode = node.SelectSingleNodeFast("rightHeadLight");
        if (cnode != null)
        {
            rightHeadLight = new sirenSettings_188820339(cnode);
        }
        cnode = node.SelectSingleNodeFast("leftTailLight");
        if (cnode != null)
        {
            leftTailLight = new sirenSettings_188820339(cnode);
        }
        cnode = node.SelectSingleNodeFast("rightTailLight");
        if (cnode != null)
        {
            rightTailLight = new sirenSettings_188820339(cnode);
        }
        leftHeadLightMultiples = (byte)Xml.GetChildIntAttribute(node, "leftHeadLightMultiples", "value");
        rightHeadLightMultiples = (byte)Xml.GetChildIntAttribute(node, "rightHeadLightMultiples", "value");
        leftTailLightMultiples = (byte)Xml.GetChildIntAttribute(node, "leftTailLightMultiples", "value");
        rightTailLightMultiples = (byte)Xml.GetChildIntAttribute(node, "rightTailLightMultiples", "value");
        useRealLights = Xml.GetChildBoolAttribute(node, "useRealLights", "value");
        cnode = node.SelectSingleNodeFast("sirens");
        if (cnode != null)
        {
            var items = cnode.SelectNodesFast("Item");
            if (items.Count > 0)
            {
                sirens = new sirenLight[items.Count];
                for (int i = 0; i < items.Count; i++)
                {
                    sirens[i] = new sirenLight(items[i]);
                }
            }
        }
    }

    public override string ToString()
    {
        return id.ToString() + ": " + name;
    }
}
[TC(typeof(EXP))] public sealed class sirenSettings_188820339
{
    public uint sequencer { get; set; }

    public sirenSettings_188820339(XmlNode node)
    {
        sequencer = Xml.GetChildUIntAttribute(node, "sequencer", "value");
    }
}
[TC(typeof(EXP))] public sealed class sirenLight
{
    public sirenLight_1356743507 rotation { get; set; }
    public sirenLight_1356743507 flashiness { get; set; }
    public sirenCorona corona { get; set; }
    public uint color { get; set; }
    public float intensity { get; set; }
    public byte lightGroup { get; set; }
    public bool rotate { get; set; }
    public bool scale { get; set; }
    public byte scaleFactor { get; set; }
    public bool flash { get; set; }
    public bool light { get; set; }
    public bool spotLight { get; set; }
    public bool castShadows { get; set; }

    public sirenLight(XmlNode node)
    {
        XmlNode cnode;
        cnode = node.SelectSingleNodeFast("rotation");
        if (cnode != null)
        {
            rotation = new sirenLight_1356743507(cnode);
        }
        cnode = node.SelectSingleNodeFast("flashiness");
        if (cnode != null)
        {
            flashiness = new sirenLight_1356743507(cnode);
        }
        cnode = node.SelectSingleNodeFast("corona");
        if (cnode != null)
        {
            corona = new sirenCorona(cnode);
        }
        color = Xml.GetChildUIntAttribute(node, "color", "value");
        intensity = Xml.GetChildFloatAttribute(node, "intensity", "value");
        lightGroup = (byte)Xml.GetChildIntAttribute(node, "lightGroup", "value");
        rotate = Xml.GetChildBoolAttribute(node, "rotate", "value");
        scale = Xml.GetChildBoolAttribute(node, "scale", "value");
        scaleFactor = (byte)Xml.GetChildIntAttribute(node, "scaleFactor", "value");
        flash = Xml.GetChildBoolAttribute(node, "flash", "value");
        light = Xml.GetChildBoolAttribute(node, "light", "value");
        spotLight = Xml.GetChildBoolAttribute(node, "spotLight", "value");
        castShadows = Xml.GetChildBoolAttribute(node, "castShadows", "value");

    }
}
[TC(typeof(EXP))] public sealed class sirenLight_1356743507
{
    public float delta { get; set; }
    public float start { get; set; }
    public float speed { get; set; }
    public uint sequencer { get; set; }
    public byte multiples { get; set; }
    public bool direction { get; set; }
    public bool syncToBpm { get; set; }

    public sirenLight_1356743507(XmlNode node)
    {
        delta = Xml.GetChildFloatAttribute(node, "delta", "value");
        start = Xml.GetChildFloatAttribute(node, "start", "value");
        speed = Xml.GetChildFloatAttribute(node, "speed", "value");
        sequencer = Xml.GetChildUIntAttribute(node, "sequencer", "value");
        multiples = (byte)Xml.GetChildIntAttribute(node, "multiples", "value");
        direction = Xml.GetChildBoolAttribute(node, "direction", "value");
        syncToBpm = Xml.GetChildBoolAttribute(node, "syncToBpm", "value");
    }
}
[TC(typeof(EXP))] public sealed class sirenCorona
{
    public float intensity { get; set; }
    public float size { get; set; }
    public float pull { get; set; }
    public bool faceCamera { get; set; }

    public sirenCorona(XmlNode node)
    {
        intensity = Xml.GetChildFloatAttribute(node, "intensity", "value");
        size = Xml.GetChildFloatAttribute(node, "size", "value");
        pull = Xml.GetChildFloatAttribute(node, "pull", "value");
        faceCamera = Xml.GetChildBoolAttribute(node, "faceCamera", "value");
    }
}
[TC(typeof(EXP))] public sealed class CVehicleKit
{
    public MetaHash kitName { get; set; }
    public ushort id { get; set; }
    public eModKitType kitType { get; set; }
    public CVehicleModVisible[] visibleMods { get; set; }
    public CVehicleModLink[] linkMods { get; set; }
    public CVehicleModStat[] statMods { get; set; }
    public CVehicleKit_427606548[] slotNames { get; set; }
    public MetaHash[] liveryNames { get; set; }
    public MetaHash[] livery2Names { get; set; }

    public CVehicleKit(XmlNode node)
    {
        kitName = XmlMeta.GetHash(Xml.GetChildInnerText(node, "kitName"));
        id = (ushort)Xml.GetChildUIntAttribute(node, "id", "value");
        kitType = Xml.GetChildEnumInnerText<eModKitType>(node, "kitType");
        XmlNode cnode;
        cnode = node.SelectSingleNodeFast("visibleMods");
        if (cnode != null)
        {
            var items = cnode.SelectNodesFast("Item");
            if (items.Count > 0)
            {
                visibleMods = new CVehicleModVisible[items.Count];
                for (int i = 0; i < items.Count; i++)
                {
                    visibleMods[i] = new CVehicleModVisible(items[i]);
                }
            }
        }
        cnode = node.SelectSingleNodeFast("linkMods");
        if (cnode != null)
        {
            var items = cnode.SelectNodesFast("Item");
            if (items.Count > 0)
            {
                linkMods = new CVehicleModLink[items.Count];
                for (int i = 0; i < items.Count; i++)
                {
                    linkMods[i] = new CVehicleModLink(items[i]);
                }
            }
        }
        cnode = node.SelectSingleNodeFast("statMods");
        if (cnode != null)
        {
            var items = cnode.SelectNodesFast("Item");
            if (items.Count > 0)
            {
                statMods = new CVehicleModStat[items.Count];
                for (int i = 0; i < items.Count; i++)
                {
                    statMods[i] = new CVehicleModStat(items[i]);
                }
            }
        }
        cnode = node.SelectSingleNodeFast("slotNames");
        if (cnode != null)
        {
            var items = cnode.SelectNodesFast("Item");
            if (items.Count > 0)
            {
                slotNames = new CVehicleKit_427606548[items.Count];
                for (int i = 0; i < items.Count; i++)
                {
                    slotNames[i] = new CVehicleKit_427606548(items[i]);
                }
            }
        }
        cnode = node.SelectSingleNodeFast("liveryNames");
        if (cnode != null)
        {
            var items = cnode.SelectNodesFast("Item");
            if (items.Count > 0)
            {
                liveryNames = new MetaHash[items.Count];
                for (int i = 0; i < items.Count; i++)
                {
                    liveryNames[i] = XmlMeta.GetHash(items[i].InnerText);
                }
            }
        }
        cnode = node.SelectSingleNodeFast("livery2Names");
        if (cnode != null)
        {
            var items = cnode.SelectNodesFast("Item");
            if (items.Count > 0)
            {
                livery2Names = new MetaHash[items.Count];
                for (int i = 0; i < items.Count; i++)
                {
                    livery2Names[i] = XmlMeta.GetHash(items[i].InnerText);
                }
            }
        }

    }

    public override string ToString()
    {
        return id.ToString() + ": " + kitName.ToString();
    }
}
[TC(typeof(EXP))] public sealed class CVehicleModVisible
{
    public MetaHash modelName { get; set; }
    public string modShopLabel { get; set; }
    public MetaHash[] linkedModels { get; set; }
    public CVehicleMod_3635907608[] turnOffBones { get; set; }
    public eVehicleModType type { get; set; }
    public CVehicleMod_3635907608 bone { get; set; }
    public CVehicleMod_3635907608 collisionBone { get; set; }
    public eVehicleModCameraPos cameraPos { get; set; }
    public float audioApply { get; set; }
    public byte weight { get; set; }
    public bool turnOffExtra { get; set; }
    public bool disableBonnetCamera { get; set; }
    public bool allowBonnetSlide { get; set; }
    public sbyte weaponSlot { get; set; }
    public sbyte weaponSlotSecondary { get; set; }
    public bool disableProjectileDriveby { get; set; }
    public bool disableDriveby { get; set; }
    public int disableDrivebySeat { get; set; }
    public int disableDrivebySeatSecondary { get; set; }

    public CVehicleModVisible(XmlNode node)
    {
        modelName = XmlMeta.GetHash(Xml.GetChildInnerText(node, "modelName"));
        modShopLabel = Xml.GetChildInnerText(node, "modShopLabel");
        XmlNode cnode;
        cnode = node.SelectSingleNodeFast("linkedModels");
        if (cnode != null)
        {
            var items = cnode.SelectNodesFast("Item");
            if (items.Count > 0)
            {
                linkedModels = new MetaHash[items.Count];
                for (int i = 0; i < items.Count; i++)
                {
                    linkedModels[i] = XmlMeta.GetHash(items[i].InnerText);
                }
            }
        }
        cnode = node.SelectSingleNodeFast("turnOffBones");
        if (cnode != null)
        {
            var items = cnode.SelectNodesFast("Item");
            var itemsCount = items.Count;
            if (itemsCount > 0)
            {
                turnOffBones = new CVehicleMod_3635907608[itemsCount];
                for (int i = 0; i < itemsCount; i++)
                {
                    turnOffBones[i] = Xml.GetEnumValue<CVehicleMod_3635907608>(items[i].InnerText);
                }
            }
        }
        type = Xml.GetChildEnumInnerText<eVehicleModType>(node, "type");
        bone = Xml.GetChildEnumInnerText<CVehicleMod_3635907608>(node, "bone");
        collisionBone = Xml.GetChildEnumInnerText<CVehicleMod_3635907608>(node, "collisionBone");
        cameraPos = Xml.GetChildEnumInnerText<eVehicleModCameraPos>(node, "cameraPos");
        audioApply = Xml.GetChildFloatAttribute(node, "audioApply", "value");
        weight = (byte)Xml.GetChildIntAttribute(node, "weight", "value");
        turnOffExtra = Xml.GetChildBoolAttribute(node, "turnOffExtra", "value");
        disableBonnetCamera = Xml.GetChildBoolAttribute(node, "disableBonnetCamera", "value");
        allowBonnetSlide = Xml.GetChildBoolAttribute(node, "allowBonnetSlide", "value");
        weaponSlot = (sbyte)Xml.GetChildIntAttribute(node, "weaponSlot", "value");
        weaponSlotSecondary = (sbyte)Xml.GetChildIntAttribute(node, "weaponSlotSecondary", "value");
        disableProjectileDriveby = Xml.GetChildBoolAttribute(node, "disableProjectileDriveby", "value");
        disableDriveby = Xml.GetChildBoolAttribute(node, "disableDriveby", "value");
        disableDrivebySeat = Xml.GetChildIntAttribute(node, "disableDrivebySeat", "value");
        disableDrivebySeatSecondary = Xml.GetChildIntAttribute(node, "disableDrivebySeatSecondary", "value");
    }

    public override string ToString()
    {
        return modelName.ToString() + ": " + modShopLabel + ": " + type.ToString() + ": " + bone.ToString();
    }
}
[TC(typeof(EXP))] public sealed class CVehicleModLink
{
    public MetaHash modelName { get; set; }
    public CVehicleMod_3635907608 bone { get; set; }
    public bool turnOffExtra { get; set; }

    public CVehicleModLink(XmlNode node)
    {
        modelName = XmlMeta.GetHash(Xml.GetChildInnerText(node, "modelName"));
        bone = Xml.GetChildEnumInnerText<CVehicleMod_3635907608>(node, "bone");
        turnOffExtra = Xml.GetChildBoolAttribute(node, "turnOffExtra", "value");
    }

    public override string ToString()
    {
        return modelName.ToString() + ": " + bone.ToString();
    }
}
[TC(typeof(EXP))] public sealed class CVehicleModStat
{
    public MetaHash identifier { get; set; }
    public uint modifier { get; set; }
    public float audioApply { get; set; }
    public byte weight { get; set; }
    public eVehicleModType type { get; set; }

    public CVehicleModStat(XmlNode node)
    {
        identifier = XmlMeta.GetHash(Xml.GetChildInnerText(node, "identifier"));
        modifier = Xml.GetChildUIntAttribute(node, "modifier", "value");
        audioApply = Xml.GetChildFloatAttribute(node, "audioApply", "value");
        weight = (byte)Xml.GetChildIntAttribute(node, "weight", "value");
        type = Xml.GetChildEnumInnerText<eVehicleModType>(node, "type");
    }
    public override string ToString()
    {
        return identifier.ToString() + ": " + type.ToString();
    }
}
[TC(typeof(EXP))] public sealed class CVehicleKit_427606548
{
    public eVehicleModType slot { get; set; }
    public string name { get; set; }

    public CVehicleKit_427606548(XmlNode node)
    {
        slot = Xml.GetChildEnumInnerText<eVehicleModType>(node, "slot");
        name = Xml.GetChildInnerText(node, "name");
    }
    public override string ToString()
    {
        return name + ": " + slot.ToString();
    }
}
[TC(typeof(EXP))] public sealed class CVehicleWheel
{
    public MetaHash wheelName { get; set; }
    public MetaHash wheelVariation { get; set; }
    public string modShopLabel { get; set; }
    public float rimRadius { get; set; }
    public bool rear { get; set; }

    public CVehicleWheel(XmlNode node)
    {
        wheelName = XmlMeta.GetHash(Xml.GetChildInnerText(node, "wheelName"));
        wheelVariation = XmlMeta.GetHash(Xml.GetChildInnerText(node, "wheelVariation"));
        modShopLabel = Xml.GetChildInnerText(node, "modShopLabel");
        rimRadius = Xml.GetChildFloatAttribute(node, "rimRadius", "value");
        rear = Xml.GetChildBoolAttribute(node, "rear", "value");
    }
    public override string ToString()
    {
        return wheelName.ToString() + ": " + wheelVariation.ToString() + ": " + modShopLabel;
    }
}
[TC(typeof(EXP))] public sealed class CVehicleModelInfoVarGlobal_3062246906 //GlobalVariationData
{
    public uint xenonLightColor { get; set; }
    public uint xenonCoronaColor { get; set; }
    public float xenonLightIntensityModifier { get; set; }
    public float xenonCoronaIntensityModifier { get; set; }

    public CVehicleModelInfoVarGlobal_3062246906(XmlNode node)
    {
        xenonLightColor = Xml.GetChildUIntAttribute(node, "xenonLightColor", "value");
        xenonCoronaColor = Xml.GetChildUIntAttribute(node, "xenonCoronaColor", "value");
        xenonLightIntensityModifier = Xml.GetChildFloatAttribute(node, "xenonLightIntensityModifier", "value");
        xenonCoronaIntensityModifier = Xml.GetChildFloatAttribute(node, "xenonCoronaIntensityModifier", "value");
    }
}
[TC(typeof(EXP))] public sealed class CVehicleXenonLightColor
{
    public uint lightColor { get; set; }
    public uint coronaColor { get; set; }
    public float lightIntensityModifier { get; set; }
    public float coronaIntensityModifier { get; set; }

    public CVehicleXenonLightColor(XmlNode node)
    {
        lightColor = Xml.GetChildUIntAttribute(node, "lightColor", "value");
        coronaColor = Xml.GetChildUIntAttribute(node, "coronaColor", "value");
        lightIntensityModifier = Xml.GetChildFloatAttribute(node, "lightIntensityModifier", "value");
        coronaIntensityModifier = Xml.GetChildFloatAttribute(node, "coronaIntensityModifier", "value");
    }
}


public enum CVehicleModelColor_360458334 //vehicle mod color metallic id
{
    none = -1,
    EVehicleModelColorMetallic_normal = 0,
    EVehicleModelColorMetallic_1 = 1,
    EVehicleModelColorMetallic_2 = 2,
    EVehicleModelColorMetallic_3 = 3,
    EVehicleModelColorMetallic_4 = 4,
    EVehicleModelColorMetallic_5 = 5,
    EVehicleModelColorMetallic_6 = 6,
    EVehicleModelColorMetallic_7 = 7,
    EVehicleModelColorMetallic_8 = 8,
    EVehicleModelColorMetallic_9 = 9
}
public enum CVehicleModelColor_544262540 //vehicle mod color audio color
{
    POLICE_SCANNER_COLOUR_black = 0,
    POLICE_SCANNER_COLOUR_blue = 1,
    POLICE_SCANNER_COLOUR_brown = 2,
    POLICE_SCANNER_COLOUR_beige = 3,
    POLICE_SCANNER_COLOUR_graphite = 4,
    POLICE_SCANNER_COLOUR_green = 5,
    POLICE_SCANNER_COLOUR_grey = 6,
    POLICE_SCANNER_COLOUR_orange = 7,
    POLICE_SCANNER_COLOUR_pink = 8,
    POLICE_SCANNER_COLOUR_red = 9,
    POLICE_SCANNER_COLOUR_silver = 10,
    POLICE_SCANNER_COLOUR_white = 11,
    POLICE_SCANNER_COLOUR_yellow = 12
}
public enum CVehicleModelColor_2065815796 //vehicle mod color audio prefix
{
    none = 0,
    POLICE_SCANNER_PREFIX_bright = 1,
    POLICE_SCANNER_PREFIX_light = 2,
    POLICE_SCANNER_PREFIX_dark = 3
}

public enum eModKitType //vehicle mod kit type
{
    MKT_STANDARD = 0,
    MKT_SPORT = 1,
    MKT_SUV = 2,
    MKT_SPECIAL = 3
}
public enum CVehicleMod_3635907608 //vehicle mod bone (CVehicleModVisible::eVehicleModBone), values are eHierarchyId
{
    none = -1,
    chassis = 0,
    bodyshell = 48,
    bumper_f = 49,
    bumper_r = 50,
    wing_rf = 51,
    wing_lf = 52,
    bonnet = 53,
    boot = 54,
    exhaust = 56,
    exhaust_2 = 57,
    exhaust_3 = 58,
    exhaust_4 = 59,
    exhaust_5 = 60,
    exhaust_6 = 61,
    exhaust_7 = 62,
    exhaust_8 = 63,
    exhaust_9 = 64,
    exhaust_10 = 65,
    exhaust_11 = 66,
    exhaust_12 = 67,
    exhaust_13 = 68,
    exhaust_14 = 69,
    exhaust_15 = 70,
    exhaust_16 = 71,
    exhaust_17 = 72,
    exhaust_18 = 73,
    exhaust_19 = 74,
    exhaust_20 = 75,
    exhaust_21 = 76,
    exhaust_22 = 77,
    exhaust_23 = 78,
    exhaust_24 = 79,
    exhaust_25 = 80,
    exhaust_26 = 81,
    exhaust_27 = 82,
    exhaust_28 = 83,
    exhaust_29 = 84,
    exhaust_30 = 85,
    exhaust_31 = 86,
    exhaust_32 = 87,
    extra_1 = 420,
    extra_2 = 421,
    extra_3 = 422,
    extra_4 = 423,
    extra_5 = 424,
    extra_6 = 425,
    extra_7 = 426,
    extra_8 = 427,
    extra_9 = 428,
    extra_10 = 429,
    extra_11 = 430,
    extra_12 = 431,
    extra_13 = 432,
    extra_14 = 433,
    break_extra_1 = 436,
    break_extra_2 = 437,
    break_extra_3 = 438,
    break_extra_4 = 439,
    break_extra_5 = 440,
    break_extra_6 = 441,
    break_extra_7 = 442,
    break_extra_8 = 443,
    break_extra_9 = 444,
    break_extra_10 = 445,
    mod_col_1 = 446,
    mod_col_2 = 447,
    mod_col_3 = 448,
    mod_col_4 = 449,
    mod_col_5 = 450,
    mod_col_6 = 451,
    mod_col_7 = 452,
    mod_col_8 = 453,
    mod_col_9 = 454,
    mod_col_10 = 455,
    mod_col_11 = 456,
    mod_col_12 = 457,
    mod_col_13 = 458,
    mod_col_14 = 459,
    mod_col_15 = 460,
    mod_col_16 = 461,
    misc_a = 385,
    misc_b = 386,
    misc_c = 387,
    misc_d = 388,
    misc_e = 389,
    misc_f = 390,
    misc_g = 391,
    misc_h = 392,
    misc_i = 393,
    misc_j = 394,
    misc_k = 395,
    misc_l = 396,
    misc_m = 397,
    misc_n = 398,
    misc_o = 399,
    misc_p = 400,
    misc_q = 401,
    misc_r = 402,
    misc_s = 403,
    misc_t = 404,
    misc_u = 405,
    misc_v = 406,
    misc_w = 407,
    misc_x = 408,
    misc_y = 409,
    misc_z = 410,
    misc_1 = 411,
    misc_2 = 412,
    handlebars = 95,
    steeringwheel = 96,
    swingarm = 29,
    forks_u = 21,
    forks_l = 22,
    headlight_l = 107,
    headlight_r = 108,
    indicator_lr = 113,
    indicator_lf = 111,
    indicator_rr = 114,
    indicator_rf = 112,
    taillight_l = 109,
    taillight_r = 110,
    window_lf = 42,
    window_rf = 43,
    window_rr = 45,
    window_lr = 44,
    window_lm = 46,
    window_rm = 47,
    hub_lf = 30,
    hub_rf = 31,
    windscreen_r = 41,
    neon_l = 120,
    neon_r = 121,
    neon_f = 122,
    neon_b = 123,
    door_dside_f = 3,
    door_dside_r = 4,
    door_pside_f = 5,
    door_pside_r = 6,
    bobble_head = 377,
    bobble_base = 378,
    bobble_hand = 379,
    engineblock = 380,
    spoiler = 381,
    mod_a = 493,
    mod_b = 494,
    mod_c = 495,
    mod_d = 496,
    mod_e = 497,
    mod_f = 498,
    mod_g = 499,
    mod_h = 500,
    mod_i = 501,
    mod_j = 502,
    mod_k = 503,
    mod_l = 504,
    mod_m = 505,
    mod_n = 506,
    mod_o = 507,
    mod_p = 508,
    mod_q = 509,
    mod_r = 510,
    mod_s = 511,
    mod_t = 512,
    mod_u = 513,
    mod_v = 514,
    mod_w = 515,
    mod_x = 516,
    mod_y = 517,
    mod_z = 518,
    mod_aa = 519,
    mod_ab = 520,
    mod_ac = 521,
    mod_ad = 522,
    mod_ae = 523,
    mod_af = 524,
    mod_ag = 525,
    mod_ah = 526,
    mod_ai = 527,
    mod_aj = 528,
    mod_ak = 529,
    turret_a1 = 530,
    turret_a2 = 531,
    turret_a3 = 532,
    turret_a4 = 533,
    turret_b1 = 543,
    turret_b2 = 544,
    turret_b3 = 545,
    turret_b4 = 546,
    rblade_1mod = 579,
    rblade_1fast = 580,
    rblade_2mod = 581,
    rblade_2fast = 582,
    rblade_3mod = 583,
    rblade_3fast = 584,
    fblade_1mod = 585,
    fblade_1fast = 586,
    fblade_2mod = 587,
    fblade_2fast = 588,
    fblade_3mod = 589,
    fblade_3fast = 590,
    sblade_1mod = 591,
    sblade_1_lfast = 592,
    sblade_1_rfast = 593,
    sblade_2mod = 594,
    sblade_2_1fast = 595,
    sblade_2_1fast_again = 596, //the game names both VEH_BLADE_S_2_L_FAST and _R_FAST "sblade_2_1fast", so XML always parses to 595
    sblade_3mod = 597,
    sblade_3_lfast = 598,
    sblade_3_rfast = 599,
    spike_1mod = 600,
    spike_1ped_col = 601,
    spike_1car_col = 602, //name in the shipped game data
    spike1car_col = 602, //name in the source schema
    spike_2mod = 603,
    spike_2ped_col = 604,
    spike_2car_col = 605,
    spike_3mod = 606,
    spike_3ped_col = 607,
    spike_3car_col = 608,
    scoop_1mod = 609,
    scoop_2mod = 610,
    scoop_3mod = 611,
    ramp_1mod = 612,
    ramp_2mod = 613,
    ramp_3mod = 614,
    spike_1modf = 615,
    spike_2modf = 616,
    spike_3modf = 617,
    ram_1modf = 618,
    ram_2modf = 619,
    ram_3modf = 620,
    ram_4modf = 621,
    miscwobble_1 = 622,
    miscwobble_2 = 623,
    miscwobble_3 = 624,
    miscwobble_4 = 625,
    miscwobble_5 = 626,
    miscwobble_6 = 627,
    miscwobble_7 = 628,
    miscwobble_8 = 629,
    supercharger_1 = 630,
    supercharger_2 = 631,
    supercharger_3 = 632,
    reversinglight_l = 118,
    reversinglight_r = 119,
}
public enum eVehicleModType //vehicle mod type
{
    VMT_SPOILER = 0,
    VMT_BUMPER_F = 1,
    VMT_BUMPER_R = 2,
    VMT_SKIRT = 3,
    VMT_EXHAUST = 4,
    VMT_CHASSIS = 5,
    VMT_GRILL = 6,
    VMT_BONNET = 7,
    VMT_WING_L = 8,
    VMT_WING_R = 9,
    VMT_ROOF = 10,
    VMT_PLTHOLDER = 11,
    VMT_PLTVANITY = 12,
    VMT_INTERIOR1 = 13,
    VMT_INTERIOR2 = 14,
    VMT_INTERIOR3 = 15,
    VMT_INTERIOR4 = 16,
    VMT_INTERIOR5 = 17,
    VMT_SEATS = 18,
    VMT_STEERING = 19,
    VMT_KNOB = 20,
    VMT_PLAQUE = 21,
    VMT_ICE = 22,
    VMT_TRUNK = 23,
    VMT_HYDRO = 24,
    VMT_ENGINEBAY1 = 25,
    VMT_ENGINEBAY2 = 26,
    VMT_ENGINEBAY3 = 27,
    VMT_CHASSIS2 = 28,
    VMT_CHASSIS3 = 29,
    VMT_CHASSIS4 = 30,
    VMT_CHASSIS5 = 31,
    VMT_DOOR_L = 32,
    VMT_DOOR_R = 33,
    VMT_LIVERY_MOD = 34,
    Unk_3409280882 = 35,
    VMT_ENGINE = 36,
    VMT_BRAKES = 37,
    VMT_GEARBOX = 38,
    VMT_HORN = 39,
    VMT_SUSPENSION = 40,
    VMT_ARMOUR = 41,
    Unk_3278520444 = 42,
    VMT_TURBO = 43,
    Unk_1675686396 = 44,
    VMT_TYRE_SMOKE = 45,
    VMT_HYDRAULICS = 46,
    VMT_XENON_LIGHTS = 47,
    VMT_WHEELS = 48,
    VMT_WHEELS_REAR_OR_HYDRAULICS = 49
}
public enum eVehicleModCameraPos //vehicle mod camera position
{
    VMCP_DEFAULT = 0,
    VMCP_FRONT = 1,
    VMCP_FRONT_LEFT = 2,
    VMCP_FRONT_RIGHT = 3,
    VMCP_REAR = 4,
    VMCP_REAR_LEFT = 5,
    VMCP_REAR_RIGHT = 6,
    VMCP_LEFT = 7,
    VMCP_RIGHT = 8,
    VMCP_TOP = 9,
    VMCP_BOTTOM = 10
}