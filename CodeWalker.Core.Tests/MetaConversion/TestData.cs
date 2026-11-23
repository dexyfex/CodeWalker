using System.Runtime.InteropServices;
using System.Text;
using CodeWalker.GameFiles;

namespace CodeWalker.Core.Tests.MetaConversion;

/// <summary>Builds in-memory Meta and PsoFile objects, so conversions can be tested without game files.</summary>
internal static class TestData
{
    public static readonly MetaName Uint = (MetaName)MetaTypeName.UINT;
    public static readonly MetaName Ushort = (MetaName)MetaTypeName.USHORT;
    public static readonly MetaName Float = (MetaName)MetaTypeName.FLOAT;
    public static readonly MetaName Hash = (MetaName)MetaTypeName.HASH;
    public static readonly MetaName Vec4 = (MetaName)MetaTypeName.VECTOR4;
    public static readonly MetaName Pointer = (MetaName)MetaTypeName.POINTER;
    public static readonly MetaName Str = (MetaName)MetaTypeName.STRING;
    public static readonly MetaName PsoPointer = (MetaName)MetaTypeName.PsoPOINTER;

    public static MetaDataBlock Block(MetaName name, byte[]? data) => new()
    {
        StructureNameHash = name,
        Data = data,
        DataLength = data?.Length ?? 0,
    };

    public static MetaDataBlock Block<T>(MetaName name, params T[] items) where T : unmanaged
        => Block(name, MemoryMarshal.AsBytes(items.AsSpan()).ToArray());

    public static MetaDataBlock StringBlock(string text) => Block(Str, Encoding.ASCII.GetBytes(text));

    public static Meta Meta(params MetaDataBlock[] blocks) => new()
    {
        DataBlocks = new ResourceSimpleArray<MetaDataBlock> { Data = [.. blocks] },
    };

    // A meta pointer packs a 1-based block ID into the low 12 bits and a byte offset into the next 20.
    public static ulong Ptr(int blockId, int offset) => new MetaPOINTER(blockId, offset).Pointer;

    public static PsoFile Pso(byte[] data, params PsoDataMappingEntry[] entries)
    {
        var map = new PsoDataMapSection { Entries = entries, RootId = 1 };
        // EntriesCount is only set when the section is read or written, and some lookups check it instead of Entries.Length.
        typeof(PsoDataMapSection).GetProperty(nameof(PsoDataMapSection.EntriesCount))!.SetMethod!.Invoke(map, [(short)entries.Length]);
        return new PsoFile { DataSection = new PsoDataSection { Data = data }, DataMapSection = map };
    }

    public static PsoDataMappingEntry Entry(MetaName name, int offset, int length) => new() { NameHash = name, Offset = offset, Length = length };

    public static byte[] BigEndian(params uint[] values) => [.. values.SelectMany(v => BitConverter.GetBytes(v).Reverse())];
}
