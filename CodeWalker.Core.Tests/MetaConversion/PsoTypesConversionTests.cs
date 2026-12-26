using CodeWalker.GameFiles;
using static CodeWalker.Core.Tests.MetaConversion.TestData;

namespace CodeWalker.Core.Tests.MetaConversion;

/// <summary>
/// Pins down the PsoTypes conversion helpers. PSO data is big-endian: the Raw variants return it
/// as stored, the others swap it to native order.
/// </summary>
public class PsoTypesConversionTests
{
    private static readonly MetaName Item = MetaName.CImapDependency;

    [Fact]
    public void ConvertDataRaw_does_not_swap()
    {
        byte[] data = [0xFF, 0x11, 0x22, 0x33, 0x44];
        Assert.Equal(0x44332211u, PsoTypes.ConvertDataRaw<uint>(data, 1));
        Assert.Equal(0x332211FFu, PsoTypes.ConvertDataRaw<uint>(data));
    }

    [Fact]
    public void TryConvertDataRaw_fails_instead_of_throwing_when_too_short()
    {
        Assert.True(PsoTypes.TryConvertDataRaw<uint>([1, 0, 0, 0], 0, out var value));
        Assert.Equal(1u, value);
        Assert.False(PsoTypes.TryConvertDataRaw<uint>([1, 0, 0, 0], 1, out _));
    }

    [Fact]
    public void ConvertData_swaps_every_field()
    {
        var item = PsoTypes.ConvertData<CImapDependency>(BigEndian(0, 1, 2, 3), 4);
        Assert.Equal((1u, 2u, 3u), (item.imapName.Hash, item.itypName.Hash, item.packFileName.Hash));
    }

    [Fact]
    public void ConvertDataArrayRaw_copies()
    {
        byte[] data = [9, 1, 0, 2, 0];
        var items = PsoTypes.ConvertDataArrayRaw<ushort>(data, 1, 2);

        Assert.Equal(new ushort[] { 1, 2 }, items);
        items[0] = 5;
        Assert.Equal(1, data[1]);
    }

    [Fact]
    public void ConvertDataArrayRaw_throws_when_out_of_range()
    {
        Assert.ThrowsAny<ArgumentException>(() => PsoTypes.ConvertDataArrayRaw<ushort>([1, 0, 2], 0, 2));
    }

    [Fact]
    public void GetRootItem_reads_the_root_entry()
    {
        var pso = Pso(BigEndian(0, 0, 7, 8, 9), Entry(Uint, 0, 8), Entry(Item, 8, 12));
        pso.DataMapSection.RootId = 2;

        Assert.Equal(7u, PsoTypes.GetRootItem<CImapDependency>(pso).imapName.Hash);
        Assert.Same(pso.DataMapSection.Entries[1], PsoTypes.GetRootEntry(pso));
        Assert.Equal(8u, PsoTypes.GetItem<CImapDependency>(pso, 4).packFileName.Hash);
    }

    [Fact]
    public void GetItemArray_reads_from_the_entry_offset_plus_the_pointer_offset()
    {
        var pso = Pso(BigEndian(0, 1, 2, 3, 4, 5, 6), Entry(Item, 4, 24));
        var arr = new Array_Structure(Ptr(1, 0), 2);

        var items = PsoTypes.GetItemArray<CImapDependency>(pso, arr);
        Assert.Equal([1u, 4u], items.Select(i => i.imapName.Hash));
        Assert.Equal([0x01000000u, 0x04000000u], PsoTypes.GetItemArrayRaw<CImapDependency>(pso, arr).Select(i => i.imapName.Hash));

        Assert.Equal(2u, PsoTypes.GetItemArray<CImapDependency>(pso, new Array_Structure(Ptr(1, 4), 1)).Single().imapName.Hash);
    }

    [Fact]
    public void GetItemArray_returns_null_for_empty_arrays()
    {
        var pso = Pso(BigEndian(1, 2, 3), Entry(Item, 0, 12));
        Assert.Null(PsoTypes.GetItemArray<CImapDependency>(pso, new Array_Structure(Ptr(1, 0), 0)));
        Assert.Null(PsoTypes.GetItemArray<CImapDependency>(pso, new Array_Structure(0, 1)));
        Assert.Null(PsoTypes.GetItemArrayRaw<CImapDependency>(pso, new Array_Structure(0, 1)));
    }

    [Fact]
    public void Primitive_array_helpers_swap_unless_raw()
    {
        var pso = Pso([.. BigEndian(0, 0x11223344, BitConverter.SingleToUInt32Bits(2.5f)), 0x12, 0x34, 0x56, 0x78],
            Entry(Uint, 4, 4), Entry(Float, 8, 4), Entry(Ushort, 12, 4));

        Assert.Equal(0x11223344u, Assert.Single(PsoTypes.GetUintArray(pso, new Array_uint(Ptr(1, 0), 1))));
        Assert.Equal(0x44332211u, Assert.Single(PsoTypes.GetUintArrayRaw(pso, new Array_uint(Ptr(1, 0), 1))));
        Assert.Equal(0x11223344u, Assert.Single(PsoTypes.GetHashArray(pso, new Array_uint(Ptr(1, 0), 1))).Hash);
        Assert.Equal(2.5f, Assert.Single(PsoTypes.GetFloatArray(pso, new Array_float(Ptr(2, 0), 1))));
        Assert.Equal(new ushort[] { 0x1234, 0x5678 }, PsoTypes.GetUShortArray(pso, new Array_Structure(Ptr(3, 0), 2)));
        Assert.Equal(new ushort[] { 0x3412, 0x7856 }, PsoTypes.GetUShortArrayRaw(pso, new Array_Structure(Ptr(3, 0), 2)));
    }

    [Fact]
    public void Primitive_array_helpers_do_not_check_the_entry_type()
    {
        var pso = Pso(BigEndian(5), Entry(Float, 0, 4));
        Assert.Equal(5u, Assert.Single(PsoTypes.GetUintArray(pso, new Array_uint(Ptr(1, 0), 1))));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    public void Primitive_array_helpers_return_null_for_a_missing_entry(int blockId)
    {
        var pso = Pso(BigEndian(5), Entry(Uint, 0, 4));
        Assert.Null(PsoTypes.GetUintArray(pso, new Array_uint(Ptr(blockId, 0), 1)));
        Assert.Null(PsoTypes.GetHashArray(pso, new Array_uint(Ptr(blockId, 0), 1)));
        Assert.Null(PsoTypes.GetFloatArray(pso, new Array_float(Ptr(blockId, 0), 1)));
        Assert.Null(PsoTypes.GetUShortArray(pso, new Array_Structure(Ptr(blockId, 0), 1)));
    }

    [Fact]
    public void Quirk_primitive_array_helpers_return_an_empty_array_for_zero_count()
    {
        var pso = Pso(BigEndian(5), Entry(Uint, 0, 4));
        Assert.Empty(PsoTypes.GetUintArray(pso, new Array_uint(Ptr(1, 0), 0)));
    }

    private static Array_StructurePointer PointerArray(int blockId, int offset, int count)
        => new() { Pointer = Ptr(blockId, offset), Count1 = (ushort)count, Count2 = (ushort)count };

    // PSO pointers are stored big-endian per 32-bit half, which is exactly what SwapBytes(ulong) undoes
    private static byte[] PsoPointers(params PsoPOINTER[] ptrs) => [.. ptrs.SelectMany(p => BitConverter.GetBytes(MetaTypes.SwapBytes(p.Pointer)))];

    [Fact]
    public void GetPointerArray_reads_and_swaps_pointers()
    {
        var pso = Pso([0, 0, 0, 0, .. PsoPointers(new PsoPOINTER(2, 16), new PsoPOINTER(3, 4))], Entry(PsoPointer, 4, 16));
        var ptrs = PsoTypes.GetPointerArray(pso, PointerArray(1, 0, 2));
        Assert.Equal([(2, 16u), (3, 4u)], ptrs.Select(p => ((int)p.BlockID, p.ItemOffset)));
    }

    [Fact]
    public void GetPointerArray_returns_null_unless_it_points_at_a_pointer_entry()
    {
        var pso = Pso(PsoPointers(new PsoPOINTER(1, 0)), Entry(Uint, 0, 8));
        Assert.Null(PsoTypes.GetPointerArray(pso, PointerArray(1, 0, 1)));
        Assert.Null(PsoTypes.GetPointerArray(pso, PointerArray(2, 0, 1)));
        Assert.Null(PsoTypes.GetPointerArray(pso, PointerArray(1, 0, 0)));
    }

    [Fact]
    public void ConvertDataArray_reads_each_pointed_to_item()
    {
        var pso = Pso([.. PsoPointers(new PsoPOINTER(2, 12), new PsoPOINTER(2, 0), new PsoPOINTER(2, 24), new PsoPOINTER(9, 0)), .. BigEndian(1, 2, 3, 4, 5, 6)],
            Entry(PsoPointer, 0, 32), Entry(Item, 32, 24));
        var items = PsoTypes.ConvertDataArray<CImapDependency>(pso, PointerArray(1, 0, 4));

        // the third pointer is past the entry and the fourth names no entry, so both stay default
        Assert.Equal([4u, 1u, 0u, 0u], items.Select(i => i.imapName.Hash));
    }

    [Fact]
    public void GetString_from_CharPointer_reads_the_shorter_count()
    {
        var pso = Pso([0, 0, .. "hello world\0"u8], Entry(Str, 2, 12));
        Assert.Equal("world", PsoTypes.GetString(pso, new CharPointer(Ptr(1, 6), 5)));
        Assert.Equal("wo", PsoTypes.GetString(pso, new CharPointer(Ptr(1, 6), 5) { Count2 = 2 }));
    }

    [Fact]
    public void GetString_from_CharPointer_returns_null_for_bad_pointers()
    {
        var pso = Pso([.. "hello\0"u8], Entry(Str, 0, 6));
        Assert.Null(PsoTypes.GetString(pso, new CharPointer(Ptr(1, 0), 0)));
        Assert.Null(PsoTypes.GetString(pso, new CharPointer(Ptr(2, 0), 1)));
        Assert.Null(PsoTypes.GetString(pso, new CharPointer(Ptr(1, 2), 4))); // ends at the entry end
    }

    [Fact]
    public void GetString_from_DataBlockPointer_reads_up_to_the_null()
    {
        var pso = Pso([0, .. "ab\0cd\0"u8], Entry(Str, 1, 6));
        Assert.Equal("cd", PsoTypes.GetString(pso, new DataBlockPointer(1, 3)));
        Assert.Equal("", PsoTypes.GetString(pso, new DataBlockPointer(1, 2)));
        Assert.Null(PsoTypes.GetString(pso, new DataBlockPointer(2, 0)));
    }
}
