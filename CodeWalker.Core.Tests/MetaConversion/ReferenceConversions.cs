#nullable disable
using System.Numerics;
using CodeWalker.Mathematics;
using System.Runtime.InteropServices;
using System.Text;
using CodeWalker.GameFiles;

namespace CodeWalker.Core.Tests.MetaConversion;

/// <summary>
/// A frozen copy of the low-level MetaTypes and PsoTypes conversion helpers, taken at cb969ce.
/// The equivalence tests run the real helpers and these side by side on generated data, so an
/// optimization can't change what they return without a test failing.
///
/// Don't edit this to make a test pass. If a behavior change is intended, change the copy here
/// on purpose and say so in the commit. Only the Debug.Asserts were left out, so this behaves like a Release build.
///
/// The bodies call this copy's own ConvertData/SwapBytes, not the live ones, so a change to those
/// can't leak in here. The one live dependency is each PSO struct's SwapEnd(), which calls MetaTypes.SwapBytes;
/// SwapBytes is checked against this copy directly as well.
/// </summary>
internal static class ReferenceConversions
{
    // ---- MetaTypes ----

    public static byte[] ConvertToBytes<T>(T item) where T : unmanaged
    {
        byte[] arr = new byte[System.Runtime.CompilerServices.Unsafe.SizeOf<T>()];
        MemoryMarshal.Write(arr, in item);
        return arr;
    }
    public static byte[] ConvertArrayToBytes<T>(params T[] items) where T : unmanaged
    {
        if (items is null)
            return null;

        return [.. ConvertArrayToBytesSpan<T>(items)];
    }
    public static ReadOnlySpan<byte> ConvertArrayToBytesSpan<T>(ReadOnlySpan<T> items) where T : unmanaged
    {
        if (items.IsEmpty)
            return [];

        return MemoryMarshal.AsBytes(items);
    }

    public static T ConvertData<T>(byte[] data) where T : struct
    {
        return MemoryMarshal.Read<T>(data);
    }
    public static T ConvertData<T>(byte[] data, int offset) where T : struct
    {
        return MemoryMarshal.Read<T>(data.AsSpan(offset));
    }
    public static Span<T> ConvertDataArray<T>(byte[] data, int offset, int count) where T : struct
    {
        return MemoryMarshal.Cast<byte, T>(data.AsSpan(offset, count * Marshal.SizeOf<T>()));
    }
    public static T[] ConvertDataArray<T>(Meta meta, MetaName name, Array_StructurePointer array) where T : struct
    {
        uint count = array.Count1;
        if (count == 0) return null;
        MetaPOINTER[] ptrs = GetPointerArray(meta, array);
        if (ptrs == null) return null;
        if (ptrs.Length < count)
        { return null; }

        T[] items = new T[count];
        for (int i = 0; i < count; i++)
        {
            var ptr = ptrs[i];
            var offset = ptr.Offset;
            var block = meta.GetBlock(ptr.BlockID);
            if (block is null)
            {
                continue;
            }
            if (block.StructureNameHash != name)
            {
                return null;
            }
            if ((offset < 0) || (block.Data == null) || (offset >= block.Data.Length))
            {
                continue;
            }
            items[i] = ConvertData<T>(block.Data, offset);
        }

        return items;
    }
    public static T[] ConvertDataArray<T>(Meta meta, MetaName name, Array_Structure array) where T : struct
    {
        return ConvertDataArray<T>(meta, name, array.Pointer, array.Count1);
    }
    public static T[] ConvertDataArray<T>(Meta meta, MetaName name, ulong pointer, uint count) where T : struct
    {
        if (count == 0) return null;

        T[] items = new T[count];
        int itemsize = Marshal.SizeOf<T>();
        int itemsleft = (int)count;

        uint ptrindex = (uint)(pointer & 0xFFF) - 1;
        uint ptroffset = (uint)((pointer >> 12) & 0xFFFFF);
        var ptrblock = (ptrindex < meta.DataBlocks.Count) ? meta.DataBlocks[(int)ptrindex] : null;
        if ((ptrblock == null) || (ptrblock.Data == null) || (ptrblock.StructureNameHash != name))
        { return null; }

        int byteoffset = (int)ptroffset;
        int itemoffset = byteoffset / itemsize;

        int curi = 0;
        while (itemsleft > 0)
        {
            int blockcount = ptrblock.DataLength / itemsize;
            int itemcount = blockcount - itemoffset;
            if (itemcount > itemsleft)
            { itemcount = itemsleft; }
            for (int i = 0; i < itemcount; i++)
            {
                int offset = (itemoffset + i) * itemsize;
                int index = curi + i;
                items[index] = ConvertData<T>(ptrblock.Data, offset);
            }
            itemoffset = 0;
            curi += itemcount;
            itemsleft -= itemcount;
            if (itemsleft <= 0)
            { return items; }
            ptrindex++;
            ptrblock = (ptrindex < meta.DataBlocks.Count) ? meta.DataBlocks[(int)ptrindex] : null;
            if ((ptrblock == null) || (ptrblock.Data == null))
            { break; }
            if (ptrblock.StructureNameHash != name)
            { break; }
        }

        return null;
    }

    public static MetaPOINTER[] GetPointerArray(Meta meta, Array_StructurePointer array)
    {
        uint count = array.Count1;
        if (count == 0)
            return null;

        MetaPOINTER[] ptrs = new MetaPOINTER[count];
        int ptrsize = Marshal.SizeOf<MetaPOINTER>();
        int ptroffset = (int)array.PointerDataOffset;
        var ptrblock = meta.GetBlock((int)array.PointerDataId);
        if (ptrblock?.Data is null || ptrblock.StructureNameHash != (MetaName)MetaTypeName.POINTER)
        {
            return null;
        }

        for (int i = 0; i < count; i++)
        {
            int offset = ptroffset + (i * ptrsize);
            if (offset >= ptrblock.Data.Length)
            {
                break;
            }
            ptrs[i] = ConvertData<MetaPOINTER>(ptrblock.Data, offset);
        }

        return ptrs;
    }

    public static MetaHash[] GetHashArray(Meta meta, Array_uint array)
    {
        return ConvertDataArray<MetaHash>(meta, (MetaName)MetaTypeName.HASH, array.Pointer, array.Count1);
    }
    public static Vector4[] GetPaddedVector3Array(Meta meta, Array_Vector3 array)
    {
        return ConvertDataArray<Vector4>(meta, (MetaName)MetaTypeName.VECTOR4, array.Pointer, array.Count1);
    }
    public static uint[] GetUintArray(Meta meta, Array_uint array)
    {
        return ConvertDataArray<uint>(meta, (MetaName)MetaTypeName.UINT, array.Pointer, array.Count1);
    }
    public static ushort[] GetUshortArray(Meta meta, Array_ushort array)
    {
        return ConvertDataArray<ushort>(meta, (MetaName)MetaTypeName.USHORT, array.Pointer, array.Count1);
    }
    public static short[] GetShortArray(Meta meta, Array_ushort array)
    {
        return ConvertDataArray<short>(meta, (MetaName)MetaTypeName.USHORT, array.Pointer, array.Count1);
    }
    public static float[] GetFloatArray(Meta meta, Array_float array)
    {
        return ConvertDataArray<float>(meta, (MetaName)MetaTypeName.FLOAT, array.Pointer, array.Count1);
    }
    public static byte[] GetByteArray(Meta meta, Array_byte array)
    {
        uint ptrindex = array.PointerDataIndex;
        uint ptroffset = array.PointerDataOffset;
        var ptrblock = (ptrindex < meta.DataBlocks.Count) ? meta.DataBlocks[(int)ptrindex] : null;
        if ((ptrblock == null) || (ptrblock.Data == null))
        { return null; }
        var count = array.Count1;
        if ((ptroffset + count) > ptrblock.Data.Length)
        { return null; }
        byte[] data = new byte[count];
        Buffer.BlockCopy(ptrblock.Data, (int)ptroffset, data, 0, count);
        return data;
    }
    public static byte[] GetByteArray(Meta meta, DataBlockPointer ptr, uint count)
    {
        uint ptrindex = ptr.PointerDataIndex;
        uint ptroffset = ptr.PointerDataOffset;
        var ptrblock = (ptrindex < meta.DataBlocks.Count) ? meta.DataBlocks[(int)ptrindex] : null;
        if ((ptrblock == null) || (ptrblock.Data == null))
        { return null; }
        if ((ptroffset + count) > ptrblock.Data.Length)
        { return null; }
        byte[] data = new byte[count];
        Buffer.BlockCopy(ptrblock.Data, (int)ptroffset, data, 0, (int)count);
        return data;
    }

    public static T[] GetTypedPointerArray<T>(Meta meta, MetaName name, MetaPOINTER[] arr) where T : struct
    {
        if (arr == null) return null;
        var datablocks = meta.DataBlocks.Data;
        if (datablocks == null) return null;
        int tsize = Marshal.SizeOf<T>();
        var list = new List<T>();
        for (int i = 0; i < arr.Length; i++)
        {
            ref var ptr = ref arr[i];
            var blockind = ptr.BlockIndex;
            if (blockind < 0) continue;
            if (blockind >= datablocks.Count) continue;
            var block = datablocks[blockind];
            if (block == null) continue;
            if (block.Data == null) continue;
            if (block.StructureNameHash != name) continue;
            var offset = ptr.Offset;
            if (offset < 0) continue;
            if (offset + tsize > block.Data.Length) continue;
            var item = ConvertData<T>(block.Data, offset);
            list.Add(item);
        }
        if (list.Count == 0) return null;
        return list.ToArray();
    }
    public static T GetTypedData<T>(Meta meta, MetaName name) where T : struct
    {
        foreach (var block in meta.DataBlocks)
        {
            if (block.StructureNameHash == name)
            {
                return ConvertData<T>(block.Data);
            }
        }
        throw new Exception("Couldn't find " + name.ToString() + " block.");
    }
    public static string[] GetStrings(Meta meta)
    {
        if ((meta == null) || (meta.DataBlocks == null)) return null;

        var datablocks = meta.DataBlocks.Data;

        MetaDataBlock startblock = null;
        int startblockind = -1;
        for (int i = 0; i < datablocks.Count; i++)
        {
            var block = datablocks[i];
            if (block.StructureNameHash == (MetaName)MetaTypeName.STRING)
            {
                startblock = block;
                startblockind = i;
                break;
            }
        }
        if (startblock == null)
        {
            return null;
        }

        List<string> strings = new List<string>();
        var currentblock = startblock;
        int currentblockind = startblockind;
        while (currentblock != null)
        {
            int startindex = 0;
            int endindex = 0;
            var data = currentblock.Data;
            for (int b = 0; b < data.Length; b++)
            {
                if (data[b] == 0)
                {
                    startindex = endindex;
                    endindex = b;
                    if (endindex > startindex)
                    {
                        string str = Encoding.ASCII.GetString(data, startindex, endindex - startindex);
                        strings.Add(str);
                        endindex++;
                    }
                }
            }
            if (endindex != data.Length - 1)
            {
                startindex = endindex;
                endindex = data.Length - 1;
                if (endindex > startindex)
                {
                    string str = Encoding.ASCII.GetString(data, startindex, endindex - startindex);
                    strings.Add(str);
                }
            }

            currentblockind++;
            if (currentblockind >= datablocks.Count) break;
            currentblock = datablocks[currentblockind];
            if (currentblock.StructureNameHash != (MetaName)MetaTypeName.STRING) break;
        }

        if (strings.Count <= 0)
        {
            return null;
        }
        return strings.ToArray();
    }
    public static string GetString(Meta meta, CharPointer ptr)
    {
        var blocki = (int)ptr.PointerDataIndex;
        var offset = (int)ptr.PointerDataOffset;
        if ((blocki < 0) || (blocki >= meta.DataBlocks.BlockLength))
        { return null; }
        var block = meta.DataBlocks[blocki];
        if (block.StructureNameHash != (MetaName)MetaTypeName.STRING)
        { return null; }
        var length = ptr.Count1;
        var lastbyte = offset + length;
        if (lastbyte >= block.DataLength)
        { return null; }
        return Encoding.ASCII.GetString(block.Data, offset, length);
    }

    public static int GetDataOffset(MetaDataBlock block, MetaPOINTER ptr)
    {
        if (block == null) return -1;
        var offset = ptr.Offset;
        if ((offset < 0) || (block.Data == null) || (offset >= block.Data.Length))
        { return -1; }
        return offset;
    }
    public static T GetData<T>(Meta meta, MetaPOINTER ptr) where T : struct
    {
        var block = meta.GetBlock(ptr.BlockID);
        var offset = GetDataOffset(block, ptr);
        if (offset < 0) return new T();
        return ConvertData<T>(block.Data, offset);
    }

    public static ushort SwapBytes(ushort x)
    {
        return (ushort)(((x & 0xFF00) >> 8) | ((x & 0x00FF) << 8));
    }
    public static short SwapBytes(short x)
    {
        return (short)SwapBytes((ushort)x);
    }
    public static uint SwapBytes(uint x)
    {
        x = (x >> 16) | (x << 16);
        return ((x & 0xFF00FF00) >> 8) | ((x & 0x00FF00FF) << 8);
    }
    public static int SwapBytes(int x)
    {
        return (int)SwapBytes((uint)x);
    }
    public static ulong SwapBytes(ulong x)
    {
        // not a full 64-bit swap: the two 32-bit halves stay where they are
        x = ((x & 0xFFFF0000FFFF0000) >> 16) | ((x & 0x0000FFFF0000FFFF) << 16);
        return ((x & 0xFF00FF00FF00FF00) >> 8) | ((x & 0x00FF00FF00FF00FF) << 8);
    }
    public static float SwapBytes(float f)
    {
        var a = BitConverter.GetBytes(f);
        Array.Reverse(a);
        return BitConverter.ToSingle(a, 0);
    }
    public static Vector2 SwapBytes(Vector2 v) => new(SwapBytes(v.X), SwapBytes(v.Y));
    public static Vector3 SwapBytes(Vector3 v) => new(SwapBytes(v.X), SwapBytes(v.Y), SwapBytes(v.Z));
    public static Vector4 SwapBytes(Vector4 v) => new(SwapBytes(v.X), SwapBytes(v.Y), SwapBytes(v.Z), SwapBytes(v.W));


    // ---- PsoTypes ----

    public static bool PsoTryConvertDataRaw<T>(byte[] data, int offset, out T result) where T : struct
    {
        return MemoryMarshal.TryRead<T>(data.AsSpan(offset), out result);
    }
    public static T PsoConvertDataRaw<T>(byte[] data) where T : struct
    {
        return MemoryMarshal.Read<T>(data);
    }
    public static T PsoConvertDataRaw<T>(byte[] data, int offset) where T : struct
    {
        return MemoryMarshal.Read<T>(data.AsSpan(offset));
    }
    public static T PsoConvertData<T>(byte[] data, int offset) where T : struct, IPsoSwapEnd
    {
        var r = MemoryMarshal.Read<T>(data.AsSpan(offset));
        r.SwapEnd();
        return r;
    }
    public static T[] PsoConvertDataArrayRaw<T>(byte[] data, int offset, int count) where T : struct
    {
        T[] items = new T[count];
        int itemsize = Marshal.SizeOf<T>();
        MemoryMarshal.Cast<byte, T>(data.AsSpan(offset, itemsize * count)).CopyTo(items);
        return items;
    }

    public static T PsoGetItem<T>(PsoFile pso, int offset) where T : struct, IPsoSwapEnd
    {
        return PsoConvertData<T>(pso.DataSection.Data, offset);
    }
    public static T PsoGetRootItem<T>(PsoFile pso) where T : struct, IPsoSwapEnd
    {
        var i = pso.DataMapSection.RootId - 1;
        var e = pso.DataMapSection.Entries[i];
        return PsoGetItem<T>(pso, e.Offset);
    }

    public static T[] PsoGetItemArrayRaw<T>(PsoFile pso, Array_Structure arr) where T : struct
    {
        if ((arr.Count1 > 0) && (arr.Pointer > 0))
        {
            var entry = pso.DataMapSection.Entries[arr.PointerDataIndex];
            return PsoConvertDataArrayRaw<T>(pso.DataSection.Data, entry.Offset + (int)arr.PointerDataOffset, arr.Count1);
        }
        return null;
    }
    public static T[] PsoGetItemArray<T>(PsoFile pso, Array_Structure arr) where T : struct, IPsoSwapEnd
    {
        if ((arr.Count1 > 0) && (arr.Pointer > 0))
        {
            var entry = pso.DataMapSection.Entries[arr.PointerDataIndex];
            var res = PsoConvertDataArrayRaw<T>(pso.DataSection.Data, entry.Offset + (int)arr.PointerDataOffset, arr.Count1);
            if (res != null)
            {
                for (int i = 0; i < res.Length; i++)
                {
                    res[i].SwapEnd();
                }
            }
            return res;
        }
        return null;
    }

    private static T[] PsoGetArrayRaw<T>(PsoFile pso, uint entryid, uint entryoffset, ushort count) where T : struct
    {
        byte[] data = pso.DataSection.Data;
        if ((entryid == 0) || (entryid > pso.DataMapSection.EntriesCount))
        {
            return null;
        }
        var arrentry = pso.DataMapSection.Entries[(int)entryid - 1];
        int totoffset = arrentry.Offset + (int)entryoffset;
        return PsoConvertDataArrayRaw<T>(data, totoffset, count);
    }
    public static uint[] PsoGetUintArrayRaw(PsoFile pso, Array_uint arr) => PsoGetArrayRaw<uint>(pso, arr.PointerDataId, arr.PointerDataOffset, arr.Count1);
    public static uint[] PsoGetUintArray(PsoFile pso, Array_uint arr)
    {
        uint[] uints = PsoGetUintArrayRaw(pso, arr);
        if (uints == null) return null;
        for (int i = 0; i < uints.Length; i++)
        {
            uints[i] = SwapBytes(uints[i]);
        }
        return uints;
    }
    public static MetaHash[] PsoGetHashArray(PsoFile pso, Array_uint arr)
    {
        uint[] uints = PsoGetUintArrayRaw(pso, arr);
        if (uints == null) return null;
        MetaHash[] hashes = new MetaHash[uints.Length];
        for (int n = 0; n < uints.Length; n++)
        {
            hashes[n].Hash = SwapBytes(uints[n]);
        }
        return hashes;
    }
    public static float[] PsoGetFloatArrayRaw(PsoFile pso, Array_float arr) => PsoGetArrayRaw<float>(pso, arr.PointerDataId, arr.PointerDataOffset, arr.Count1);
    public static float[] PsoGetFloatArray(PsoFile pso, Array_float arr)
    {
        float[] floats = PsoGetFloatArrayRaw(pso, arr);
        if (floats == null) return null;
        for (int i = 0; i < floats.Length; i++)
        {
            floats[i] = SwapBytes(floats[i]);
        }
        return floats;
    }
    public static ushort[] PsoGetUShortArrayRaw(PsoFile pso, Array_Structure arr) => PsoGetArrayRaw<ushort>(pso, arr.PointerDataId, arr.PointerDataOffset, arr.Count1);
    public static ushort[] PsoGetUShortArray(PsoFile pso, Array_Structure arr)
    {
        ushort[] ushorts = PsoGetUShortArrayRaw(pso, arr);
        if (ushorts == null) return null;
        for (int i = 0; i < ushorts.Length; i++)
        {
            ushorts[i] = SwapBytes(ushorts[i]);
        }
        return ushorts;
    }

    public static PsoPOINTER[] PsoGetPointerArray(PsoFile pso, Array_StructurePointer array)
    {
        uint count = array.Count1;
        if (count == 0) return null;

        uint ptrindex = array.PointerDataIndex;
        uint ptroffset = array.PointerDataOffset;
        var ptrblock = (ptrindex < pso.DataMapSection.EntriesCount) ? pso.DataMapSection.Entries[ptrindex] : null;
        if ((ptrblock == null) || (ptrblock.NameHash != (MetaName)MetaTypeName.PsoPOINTER))
        { return null; }

        int boffset = (int)(ptrblock.Offset + ptroffset);
        var ptrs = PsoConvertDataArrayRaw<PsoPOINTER>(pso.DataSection.Data, boffset, (int)count);
        if (ptrs != null)
        {
            for (int i = 0; i < ptrs.Length; i++)
            {
                ptrs[i].Pointer = SwapBytes(ptrs[i].Pointer);
            }
        }
        return ptrs;
    }
    public static T[] PsoConvertDataArray<T>(PsoFile pso, Array_StructurePointer array) where T : struct, IPsoSwapEnd
    {
        uint count = array.Count1;
        if (count == 0) return null;
        PsoPOINTER[] ptrs = PsoGetPointerArray(pso, array);
        if (ptrs == null) return null;
        if (ptrs.Length < count)
        { return null; }

        T[] items = new T[count];
        for (int i = 0; i < count; i++)
        {
            var sptr = ptrs[i];
            int blocki = sptr.BlockID - 1;
            int offset = (int)sptr.ItemOffset;
            if (blocki >= pso.DataMapSection.EntriesCount)
            { continue; }
            var block = pso.DataMapSection.Entries[blocki];

            if ((offset < 0) || (offset >= block.Length))
            { continue; }

            int boffset = block.Offset + offset;
            items[i] = PsoConvertData<T>(pso.DataSection.Data, boffset);
        }
        return items;
    }

    public static string PsoGetString(PsoFile pso, CharPointer ptr)
    {
        if (ptr.Count1 == 0) return null;

        var blocki = (int)ptr.PointerDataId;
        var offset = (int)ptr.PointerDataOffset;
        var block = pso.GetBlock(blocki);
        if (block == null)
        { return null; }

        var length = ptr.Count1;
        if (ptr.Count2 != 0)
        {
            length = Math.Min(ptr.Count1, ptr.Count2);
        }
        var lastbyte = offset + length;
        if (lastbyte >= block.Length)
        { return null; }

        var data = pso.DataSection?.Data;
        if (data == null)
        { return null; }

        var doffset = block.Offset + offset;
        return Encoding.ASCII.GetString(data, doffset, length);
    }
    public static string PsoGetString(PsoFile pso, DataBlockPointer ptr)
    {
        var blocki = (int)ptr.PointerDataId;
        var offset = (int)ptr.PointerDataOffset;

        var block = pso.GetBlock(blocki);
        if (block == null)
        { return null; }

        var data = pso.DataSection?.Data;
        if (data == null)
        { return null; }

        StringBuilder sb = new StringBuilder();
        var o = block.Offset + offset;
        char c = (char)data[o];
        while (c != 0)
        {
            sb.Append(c);
            o++;
            c = (char)data[o];
        }
        return sb.ToString();
    }
}
