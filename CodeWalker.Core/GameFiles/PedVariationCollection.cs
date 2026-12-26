using System.Collections.Generic;
using System.ComponentModel;

namespace CodeWalker.GameFiles;

/// <summary>
/// One set of component variations for a ped: the base game's (pedname.ymt) or a DLC's
/// (pedname_collection.ymt, e.g. mp_f_freemode_01_mp_f_heist4.ymt), with the streamed files
/// from the folder of the same name. Patch DLCs ship the same collection again with only the
/// changed files, so the files are merged with later packs taking priority.
/// </summary>
[TypeConverter(typeof(ExpandableObjectConverter))]
public sealed class PedVariationCollection
{
    /// <summary>The collection name, empty for the base game.</summary>
    public string Name { get; }
    public bool IsBase => Name.Length == 0;
    public PedFile? Ymt { get; set; }
    public Dictionary<MetaHash, RpfFileEntry> DrawableFiles { get; } = new();
    public Dictionary<MetaHash, RpfFileEntry> TextureFiles { get; } = new();
    public Dictionary<MetaHash, RpfFileEntry> ClothFiles { get; } = new();

    public PedVariationCollection(string name)
    {
        Name = name;
    }

    public MCPVComponentData? GetComponentData(int componentType) => Ymt?.VariationInfo?.GetComponentData(componentType);

    public int GetDrawableCount(int componentType) => GetComponentData(componentType)?.DrawblData3?.Length ?? 0;

    public override string ToString() => IsBase ? "base" : Name;
}
