using System.Numerics;
using CodeWalker.Mathematics;
using System.Runtime.InteropServices;
using System.Text;
using CodeWalker.GameFiles;
using static CodeWalker.Core.Tests.MetaConversion.TestData;
using Ref = CodeWalker.Core.Tests.MetaConversion.ReferenceConversions;

namespace CodeWalker.Core.Tests.MetaConversion;

/// <summary>
/// Runs the live MetaTypes/PsoTypes conversion helpers and the frozen copy in <see cref="ReferenceConversions"/>
/// on the same generated data, and fails on any difference in what they return: every byte of every
/// item, null versus empty, and which inputs fail. Most generated data is malformed on purpose
/// (pointers past the end, wrong block types, short blocks), because that's where an optimized
/// version most easily diverges.
///
/// When both versions throw, the exception types may differ, so swapping an IndexOutOfRangeException
/// for an ArgumentOutOfRangeException is fine. Returning a value where the original threw, or the
/// reverse, isn't.
///
/// Every case is generated from its seed, so a failure names the seed and dumps the data it ran on.
/// </summary>
public class ConversionEquivalenceTests
{
    private const int Cases = 2000;

    private static readonly MetaName Entity = MetaName.CEntityDef;
    private static readonly MetaName PsoItem = MetaName.CImapDependency;
    private static readonly MetaName[] MetaNames = [Uint, Ushort, Float, Hash, Vec4, Pointer, Str, Entity, (MetaName)0x12345678];
    private static readonly MetaName[] PsoNames = [PsoItem, Uint, Float, Ushort, PsoPointer, Str];

    [Fact]
    public void Byte_and_swap_helpers_match_reference() => RunCases(ByteCase);

    [Fact]
    public void Meta_helpers_match_reference() => RunCases(MetaCase);

    [Fact]
    public void Pso_helpers_match_reference() => RunCases(PsoCase);

    private static void ByteCase(Random r, Checker c)
    {
        var bytes = RandomBytes(r, r.Next(0, 300));
        c.Data = $"bytes={Convert.ToHexString(bytes)}";
        int offset = r.Next(0, bytes.Length + 8);

        var u16 = (ushort)r.Next();
        var u32 = (uint)r.NextInt64();
        var u64 = (ulong)r.NextInt64() ^ ((ulong)r.Next() << 63);
        var f = BitConverter.UInt32BitsToSingle((uint)r.NextInt64()); // includes NaNs and denormals
        var v4 = new Vector4(f, BitConverter.UInt32BitsToSingle(u32), -f, 1f / (f + 1));
        c.Same($"SwapBytes(ushort {u16:X4})", () => H(Ref.SwapBytes(u16)), () => H(MetaTypes.SwapBytes(u16)));
        c.Same($"SwapBytes(short {u16:X4})", () => H(Ref.SwapBytes((short)u16)), () => H(MetaTypes.SwapBytes((short)u16)));
        c.Same($"SwapBytes(uint {u32:X8})", () => H(Ref.SwapBytes(u32)), () => H(MetaTypes.SwapBytes(u32)));
        c.Same($"SwapBytes(int {u32:X8})", () => H(Ref.SwapBytes((int)u32)), () => H(MetaTypes.SwapBytes((int)u32)));
        c.Same($"SwapBytes(ulong {u64:X16})", () => H(Ref.SwapBytes(u64)), () => H(MetaTypes.SwapBytes(u64)));
        c.Same($"SwapBytes(float {H(f)})", () => H(Ref.SwapBytes(f)), () => H(MetaTypes.SwapBytes(f)));
        c.Same($"SwapBytes(Vector2 {H(v4)})", () => H(Ref.SwapBytes(new Vector2(v4.X, v4.Y))), () => H(MetaTypes.SwapBytes(new Vector2(v4.X, v4.Y))));
        c.Same($"SwapBytes(Vector3 {H(v4)})", () => H(Ref.SwapBytes(new Vector3(v4.X, v4.Y, v4.Z))), () => H(MetaTypes.SwapBytes(new Vector3(v4.X, v4.Y, v4.Z))));
        c.Same($"SwapBytes(Vector4 {H(v4)})", () => H(Ref.SwapBytes(v4)), () => H(MetaTypes.SwapBytes(v4)));

        c.Same("ConvertData<uint>(bytes)", () => H(Ref.ConvertData<uint>(bytes)), () => H(MetaTypes.ConvertData<uint>(bytes)));
        c.Same($"ConvertData<uint>(bytes, {offset})", () => H(Ref.ConvertData<uint>(bytes, offset)), () => H(MetaTypes.ConvertData<uint>(bytes, offset)));
        c.Same($"ConvertData<CEntityDef>(bytes, {offset})", () => H(Ref.ConvertData<CEntityDef>(bytes, offset)), () => H(MetaTypes.ConvertData<CEntityDef>(bytes, offset)));
        c.Same($"ConvertData<ArrayOfBytes3>(bytes, {offset})", () => H(Ref.ConvertData<ArrayOfBytes3>(bytes, offset)), () => H(MetaTypes.ConvertData<ArrayOfBytes3>(bytes, offset)));

        // ConvertDataArray(byte[]) Debug.Asserts its range, so only give it ranges that fit
        int count = bytes.Length >= 4 ? r.Next(0, bytes.Length / 4 + 1) : 0;
        int arrOffset = r.Next(0, bytes.Length - count * 4 + 1);
        c.Same($"ConvertDataArray<uint>(bytes, {arrOffset}, {count})", () => H(Ref.ConvertDataArray<uint>(bytes, arrOffset, count)), () => H(MetaTypes.ConvertDataArray<uint>(bytes, arrOffset, count)));

        var entity = bytes.Length >= 128 ? MemoryMarshal.Read<CEntityDef>(bytes) : default;
        c.Same("ConvertToBytes(CEntityDef)", () => H(Ref.ConvertToBytes(entity)), () => H(MetaTypes.ConvertToBytes(entity)));
        c.Same("ConvertToBytes(uint)", () => H(Ref.ConvertToBytes(u32)), () => H(MetaTypes.ConvertToBytes(u32)));
        var ushorts = r.Next(8) == 0 ? null : MemoryMarshal.Cast<byte, ushort>(bytes).ToArray();
        c.Same("ConvertArrayToBytes(ushort[])", () => H(Ref.ConvertArrayToBytes(ushorts!)), () => H(MetaTypes.ConvertArrayToBytes(ushorts!)));
        c.Same("ConvertArrayToBytesSpan(ushort[])", () => H(Ref.ConvertArrayToBytesSpan<ushort>(ushorts).ToArray()), () => H(MetaTypes.ConvertArrayToBytesSpan<ushort>(ushorts).ToArray()));

        c.Same($"Pso.TryConvertDataRaw<uint>(bytes, {offset})",
            () => Ref.PsoTryConvertDataRaw<uint>(bytes, offset, out var a) + H(a),
            () => PsoTypes.TryConvertDataRaw<uint>(bytes, offset, out var b) + H(b));
        c.Same("Pso.ConvertDataRaw<uint>(bytes)", () => H(Ref.PsoConvertDataRaw<uint>(bytes)), () => H(PsoTypes.ConvertDataRaw<uint>(bytes)));
        c.Same($"Pso.ConvertDataRaw<CEntityDef>(bytes, {offset})", () => H(Ref.PsoConvertDataRaw<CEntityDef>(bytes, offset)), () => H(PsoTypes.ConvertDataRaw<CEntityDef>(bytes, offset)));
        c.Same($"Pso.ConvertData<CImapDependency>(bytes, {offset})", () => H(Ref.PsoConvertData<CImapDependency>(bytes, offset)), () => H(PsoTypes.ConvertData<CImapDependency>(bytes, offset)));
        c.Same($"Pso.ConvertDataArrayRaw<ushort>(bytes, {offset}, {count})", () => H(Ref.PsoConvertDataArrayRaw<ushort>(bytes, offset, count)), () => H(PsoTypes.ConvertDataArrayRaw<ushort>(bytes, offset, count)));
    }

    private static void MetaCase(Random r, Checker c)
    {
        var meta = RandomMeta(r);
        c.Data = Dump(meta);
        int blocks = meta.DataBlocks!.Count;
        var lengths = meta.DataBlocks.Data.Select(b => r.Next(4) == 0 ? b.Data?.Length ?? 0 : b.DataLength).ToArray();

        c.Same("GetStrings", () => S(Ref.GetStrings(meta)), () => S(MetaTypes.GetStrings(meta)));

        for (int q = 0; q < 10; q++)
        {
            var (ptr, count) = RandomQuery(r, lengths);
            var name = MetaNames[r.Next(MetaNames.Length)];
            string at = $"(ptr {ptr:X16} = block {ptr & 0xFFF} + {(ptr >> 12) & 0xFFFFF}, count {count}, name {(uint)name:X})";

            c.Same($"ConvertDataArray<uint>{at}", () => H(Ref.ConvertDataArray<uint>(meta, name, ptr, count)), () => H(MetaTypes.ConvertDataArray<uint>(meta, name, ptr, count)));
            c.Same($"ConvertDataArray<ushort>{at}", () => H(Ref.ConvertDataArray<ushort>(meta, name, ptr, count)), () => H(MetaTypes.ConvertDataArray<ushort>(meta, name, ptr, count)));
            c.Same($"ConvertDataArray<Vector4>{at}", () => H(Ref.ConvertDataArray<Vector4>(meta, name, ptr, count)), () => H(MetaTypes.ConvertDataArray<Vector4>(meta, name, ptr, count)));
            c.Same($"ConvertDataArray<CEntityDef>{at}", () => H(Ref.ConvertDataArray<CEntityDef>(meta, name, ptr, count)), () => H(MetaTypes.ConvertDataArray<CEntityDef>(meta, name, ptr, count)));
            c.Same($"ConvertDataArray<ArrayOfBytes3>{at}", () => H(Ref.ConvertDataArray<ArrayOfBytes3>(meta, name, ptr, count)), () => H(MetaTypes.ConvertDataArray<ArrayOfBytes3>(meta, name, ptr, count)));
            var structs = new Array_Structure(ptr, (int)count);
            c.Same($"ConvertDataArray<uint>(Array_Structure){at}", () => H(Ref.ConvertDataArray<uint>(meta, name, structs)), () => H(MetaTypes.ConvertDataArray<uint>(meta, name, structs)));

            var uints = new Array_uint(ptr, (int)count);
            c.Same($"GetHashArray{at}", () => H(Ref.GetHashArray(meta, uints)), () => H(MetaTypes.GetHashArray(meta, uints)));
            c.Same($"GetUintArray{at}", () => H(Ref.GetUintArray(meta, uints)), () => H(MetaTypes.GetUintArray(meta, uints)));
            c.Same($"GetPaddedVector3Array{at}", () => H(Ref.GetPaddedVector3Array(meta, new Array_Vector3(ptr, (int)count))), () => H(MetaTypes.GetPaddedVector3Array(meta, new Array_Vector3(ptr, (int)count))));
            c.Same($"GetUshortArray{at}", () => H(Ref.GetUshortArray(meta, new Array_ushort(ptr, (int)count))), () => H(MetaTypes.GetUshortArray(meta, new Array_ushort(ptr, (int)count))));
            c.Same($"GetShortArray{at}", () => H(Ref.GetShortArray(meta, new Array_ushort(ptr, (int)count))), () => H(MetaTypes.GetShortArray(meta, new Array_ushort(ptr, (int)count))));
            c.Same($"GetFloatArray{at}", () => H(Ref.GetFloatArray(meta, new Array_float(ptr, (int)count))), () => H(MetaTypes.GetFloatArray(meta, new Array_float(ptr, (int)count))));
            c.Same($"GetByteArray(Array_byte){at}", () => H(Ref.GetByteArray(meta, new Array_byte(ptr, (int)count))), () => H(MetaTypes.GetByteArray(meta, new Array_byte(ptr, (int)count))));
            var dbp = new DataBlockPointer { Pointer = ptr };
            c.Same($"GetByteArray(DataBlockPointer){at}", () => H(Ref.GetByteArray(meta, dbp, count)), () => H(MetaTypes.GetByteArray(meta, dbp, count)));
            c.Same($"GetString{at}", () => S(Ref.GetString(meta, new CharPointer(ptr, (int)count))), () => S(MetaTypes.GetString(meta, new CharPointer(ptr, (int)count))));

            var spa = new Array_StructurePointer { Pointer = ptr, Count1 = (ushort)count, Count2 = (ushort)r.Next(0, 20) };
            c.Same($"GetPointerArray{at}", () => H(Ref.GetPointerArray(meta, spa)), () => H(MetaTypes.GetPointerArray(meta, spa)));
            c.Same($"ConvertDataArray<uint>(Array_StructurePointer){at}", () => H(Ref.ConvertDataArray<uint>(meta, name, spa)), () => H(MetaTypes.ConvertDataArray<uint>(meta, name, spa)));
            c.Same($"ConvertDataArray<CEntityDef>(Array_StructurePointer){at}", () => H(Ref.ConvertDataArray<CEntityDef>(meta, name, spa)), () => H(MetaTypes.ConvertDataArray<CEntityDef>(meta, name, spa)));

            var mp = new MetaPointer { Pointer = ptr };
            c.Same($"GetData<uint>{at}", () => H(Ref.GetData<uint>(meta, mp)), () => H(MetaTypes.GetData<uint>(meta, mp)));
            c.Same($"GetData<CEntityDef>{at}", () => H(Ref.GetData<CEntityDef>(meta, mp)), () => H(MetaTypes.GetData<CEntityDef>(meta, mp)));
            var block = blocks > 0 && r.Next(6) != 0 ? meta.DataBlocks[r.Next(blocks)] : null;
            c.Same($"GetDataOffset{at}", () => H(Ref.GetDataOffset(block!, mp)), () => H(MetaTypes.GetDataOffset(block!, mp)));

            var ptrs = r.Next(8) == 0 ? null : Enumerable.Range(0, r.Next(0, 8)).Select(_ => new MetaPointer { Pointer = RandomPointer(r, blocks) }).ToArray();
            string ptrsAt = ptrs is null ? "(null)" : $"({string.Join(", ", ptrs.Select(p => $"{p.BlockId}+{p.Offset}"))}, name {(uint)name:X})";
            // the reference returns null where the live version now returns an empty array
            c.Same($"GetTypedPointerArray<uint>{ptrsAt}", () => H(Ref.GetTypedPointerArray<uint>(meta, name, ptrs!) ?? []), () => H(MetaTypes.GetTypedPointerArray<uint>(meta, name, ptrs)));
            c.Same($"GetTypedPointerArray<CEntityDef>{ptrsAt}", () => H(Ref.GetTypedPointerArray<CEntityDef>(meta, name, ptrs!) ?? []), () => H(MetaTypes.GetTypedPointerArray<CEntityDef>(meta, name, ptrs)));

            c.Same($"GetTypedData<uint>(name {(uint)name:X})", () => H(Ref.GetTypedData<uint>(meta, name)), () => H(MetaTypes.GetTypedData<uint>(meta, name)));
        }
    }

    private static void PsoCase(Random r, Checker c)
    {
        var pso = RandomPso(r);
        c.Data = Dump(pso);
        var data = pso.DataSection.Data;
        int entries = pso.DataMapSection.Entries.Length;
        var lengths = pso.DataMapSection.Entries.Select(e => e.Length).ToArray();

        c.Same($"GetRootItem<CImapDependency>(root {pso.DataMapSection.RootId})", () => H(Ref.PsoGetRootItem<CImapDependency>(pso)), () => H(PsoTypes.GetRootItem<CImapDependency>(pso)));

        for (int q = 0; q < 10; q++)
        {
            var (ptr, fullCount) = RandomQuery(r, lengths);
            var count = (ushort)fullCount;
            int offset = r.Next(0, data.Length + 8);
            string at = $"(ptr {ptr:X16} = entry {ptr & 0xFFF} + {(ptr >> 12) & 0xFFFFF}, count {count})";

            c.Same($"GetItem<CImapDependency>({offset})", () => H(Ref.PsoGetItem<CImapDependency>(pso, offset)), () => H(PsoTypes.GetItem<CImapDependency>(pso, offset)));

            var structs = new Array_Structure(ptr, count);
            c.Same($"GetItemArrayRaw<CImapDependency>{at}", () => H(Ref.PsoGetItemArrayRaw<CImapDependency>(pso, structs)), () => H(PsoTypes.GetItemArrayRaw<CImapDependency>(pso, structs)));
            c.Same($"GetItemArray<CImapDependency>{at}", () => H(Ref.PsoGetItemArray<CImapDependency>(pso, structs)), () => H(PsoTypes.GetItemArray<CImapDependency>(pso, structs)));
            c.Same($"GetUShortArrayRaw{at}", () => H(Ref.PsoGetUShortArrayRaw(pso, structs)), () => H(PsoTypes.GetUShortArrayRaw(pso, structs)));
            c.Same($"GetUShortArray{at}", () => H(Ref.PsoGetUShortArray(pso, structs)), () => H(PsoTypes.GetUShortArray(pso, structs)));

            var uints = new Array_uint(ptr, count);
            c.Same($"GetUintArrayRaw{at}", () => H(Ref.PsoGetUintArrayRaw(pso, uints)), () => H(PsoTypes.GetUintArrayRaw(pso, uints)));
            c.Same($"GetUintArray{at}", () => H(Ref.PsoGetUintArray(pso, uints)), () => H(PsoTypes.GetUintArray(pso, uints)));
            c.Same($"GetHashArray{at}", () => H(Ref.PsoGetHashArray(pso, uints)), () => H(PsoTypes.GetHashArray(pso, uints)));
            var floats = new Array_float(ptr, count);
            c.Same($"GetFloatArrayRaw{at}", () => H(Ref.PsoGetFloatArrayRaw(pso, floats)), () => H(PsoTypes.GetFloatArrayRaw(pso, floats)));
            c.Same($"GetFloatArray{at}", () => H(Ref.PsoGetFloatArray(pso, floats)), () => H(PsoTypes.GetFloatArray(pso, floats)));

            var spa = new Array_StructurePointer { Pointer = ptr, Count1 = count, Count2 = count };
            c.Same($"GetPointerArray{at}", () => H(Ref.PsoGetPointerArray(pso, spa)), () => H(PsoTypes.GetPointerArray(pso, spa)));
            c.Same($"ConvertDataArray<CImapDependency>{at}", () => H(Ref.PsoConvertDataArray<CImapDependency>(pso, spa)), () => H(PsoTypes.ConvertDataArray<CImapDependency>(pso, spa)));

            var chars = new CharPointer(ptr, count) { Count2 = (ushort)(r.Next(3) == 0 ? 0 : r.Next(0, 20)) };
            c.Same($"GetString(CharPointer){at} count2 {chars.Count2}", () => S(Ref.PsoGetString(pso, chars)), () => S(PsoTypes.GetString(pso, chars)));
            var dbp = new DataBlockPointer { Pointer = ptr };
            c.Same($"GetString(DataBlockPointer){at}", () => S(Ref.PsoGetString(pso, dbp)), () => S(PsoTypes.GetString(pso, dbp)));
        }
    }


    // ---- generators ----

    private static byte[] RandomBytes(Random r, int length)
    {
        var bytes = new byte[length];
        r.NextBytes(bytes);
        // real data has lots of zeros and small values, and zeros matter to strings
        for (int i = 0; i < length; i++)
        {
            if (r.Next(3) == 0) bytes[i] = 0;
        }
        return bytes;
    }

    // Mostly points into or just past real blocks, sometimes far out, sometimes with junk in the unused upper bits.
    private static ulong RandomPointer(Random r, int blockCount)
    {
        int id = r.Next(0, blockCount + 2);
        int offset = r.Next(6) == 0 ? r.Next(0, 1 << 20) : r.Next(0, 180);
        ulong ptr = Ptr(id, offset);
        if (r.Next(8) == 0) ptr |= (ulong)(uint)r.Next() << 32;
        return ptr;
    }

    private static readonly int[] ItemSizes = [1, 2, 3, 4, 8, 12, 16, 128];

    // Half the time a random pointer and count; otherwise aimed at a real block so the read ends
    // right at, just before or just past its end, where off-by-one changes show up.
    private static (ulong Ptr, uint Count) RandomQuery(Random r, int[] blockLengths)
    {
        if (blockLengths.Length == 0 || r.Next(2) == 0)
        {
            return (RandomPointer(r, blockLengths.Length), (uint)(r.Next(5) == 0 ? r.Next(0, 300) : r.Next(0, 12)));
        }
        int block = r.Next(blockLengths.Length);
        int length = Math.Max(0, blockLengths[block]);
        int size = ItemSizes[r.Next(ItemSizes.Length)];
        int offset = r.Next(4) == 0 ? r.Next(0, length + 1) : size * r.Next(0, length / size + 1);
        int count = Math.Max(0, (length - offset) / size + r.Next(-1, 2));
        return (Ptr(block + 1, offset), (uint)count);
    }

    private static Meta RandomMeta(Random r)
    {
        int count = r.Next(0, 7);
        var blocks = new MetaDataBlock[count];
        for (int i = 0; i < count; i++)
        {
            // runs of the same type, like large arrays split over several blocks
            var name = i > 0 && r.Next(3) == 0 ? blocks[i - 1].StructureNameHash : MetaNames[r.Next(MetaNames.Length)];
            int length = name == Entity && r.Next(2) == 0 ? 128 * r.Next(0, 3) : r.Next(4) == 0 ? r.Next(0, 9) : r.Next(0, 170);

            byte[] data;
            if (name == Pointer)
            {
                data = RandomBytes(r, length);
                for (int o = 0; o + 8 <= length; o += 8)
                {
                    BitConverter.TryWriteBytes(data.AsSpan(o), RandomPointer(r, count));
                }
            }
            else if (name == Str)
            {
                data = [.. Enumerable.Range(0, length).Select(_ => r.Next(4) == 0 ? (byte)0 : (byte)"abcXYZ_09"[r.Next(9)])];
            }
            else
            {
                data = RandomBytes(r, length);
            }

            var block = Block(name, r.Next(20) == 0 ? null : data);
            if (r.Next(10) == 0) block.DataLength = r.Next(0, length + 9);
            blocks[i] = block;
        }
        return Meta(blocks);
    }

    private static PsoFile RandomPso(Random r)
    {
        var data = RandomBytes(r, r.Next(0, 400));
        var entries = new PsoDataMappingEntry[r.Next(0, 6)];
        for (int i = 0; i < entries.Length; i++)
        {
            var name = PsoNames[r.Next(PsoNames.Length)];
            int offset = r.Next(0, data.Length + 9);
            int length = r.Next(0, Math.Max(0, data.Length - offset) + 9);
            entries[i] = Entry(name, offset, length);

            if (name == PsoPointer)
            {
                for (int o = offset; o + 8 <= Math.Min(offset + length, data.Length); o += 8)
                {
                    BitConverter.TryWriteBytes(data.AsSpan(o), MetaTypes.SwapBytes(RandomPointer(r, entries.Length)));
                }
            }
        }
        var pso = Pso(data, entries);
        pso.DataMapSection.RootId = r.Next(0, entries.Length + 2);
        return pso;
    }


    // ---- comparing ----

    private static void RunCases(Action<Random, Checker> runCase)
    {
        var failures = new List<string>();
        for (int seed = 0; seed < Cases && failures.Count < 10; seed++)
        {
            var checker = new Checker();
            runCase(new Random(seed), checker);
            if (checker.Failures.Count > 0)
            {
                failures.Add($"seed {seed}:\n  {string.Join("\n  ", checker.Failures.Take(5))}\n  data: {checker.Data}");
            }
        }
        Assert.True(failures.Count == 0, "Output differs from ReferenceConversions:\n\n" + string.Join("\n\n", failures));
    }

    private sealed class Checker
    {
        public List<string> Failures { get; } = [];
        public string Data { get; set; } = "";

        public void Same(string call, Func<string> expected, Func<string> actual)
        {
            var (e, eError) = Run(expected);
            var (a, aError) = Run(actual);
            if (eError != null && aError != null) return;
            if (eError == null && aError == null && e == a) return;
            Failures.Add($"{call}\n    expected: {e ?? "throws " + eError!.GetType().Name}\n    actual:   {a ?? "throws " + aError!.GetType().Name}");
        }

        private static (string? Value, Exception? Error) Run(Func<string> f)
        {
            try { return (f(), null); }
            catch (Exception ex) { return (null, ex); }
        }
    }

    // Every output is compared as its raw bytes, so a float that comes back as a different NaN still counts as a difference.
    private static string H<T>(T[]? items) where T : unmanaged
        => items is null ? "null" : $"{typeof(T).Name}[{items.Length}] {Convert.ToHexString(MemoryMarshal.AsBytes(items.AsSpan()))}";

    private static string H<T>(Span<T> items) where T : unmanaged
        => $"{typeof(T).Name}[{items.Length}] {Convert.ToHexString(MemoryMarshal.AsBytes(items))}";

    private static string H<T>(T item) where T : unmanaged
        => $"{typeof(T).Name} {Convert.ToHexString(MemoryMarshal.AsBytes(new ReadOnlySpan<T>(in item)))}";

    private static string S(string? s) => s is null ? "null" : $"\"{Escape(s)}\"";

    private static string S(string[]? s) => s is null ? "null" : $"[{string.Join(", ", s.Select(S))}]";

    private static string Escape(string s)
    {
        var sb = new StringBuilder();
        foreach (var ch in s)
        {
            if (ch is >= ' ' and < '\x7F' and not '"' and not '\\') sb.Append(ch);
            else sb.Append($"\\x{(int)ch:X2}");
        }
        return sb.ToString();
    }

    private static string Dump(Meta meta) => string.Concat(meta.DataBlocks!.Data.Select((b, i) =>
        $"\n    block {i + 1}: type {(uint)b.StructureNameHash:X}, DataLength {b.DataLength}, data {(b.Data is null ? "null" : Convert.ToHexString(b.Data))}"));

    private static string Dump(PsoFile pso) => $"\n    data {Convert.ToHexString(pso.DataSection.Data)}" + string.Concat(pso.DataMapSection.Entries.Select((e, i) =>
        $"\n    entry {i + 1}: type {(uint)e.NameHash:X}, offset {e.Offset}, length {e.Length}"));
}
