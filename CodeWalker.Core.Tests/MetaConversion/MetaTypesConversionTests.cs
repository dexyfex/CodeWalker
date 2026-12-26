using System.Numerics;
using CodeWalker.Mathematics;
using CodeWalker.GameFiles;
using static CodeWalker.Core.Tests.MetaConversion.TestData;

namespace CodeWalker.Core.Tests.MetaConversion;

/// <summary>
/// Pins down what the MetaTypes conversion helpers return, including the odd cases, so they can be
/// optimized safely. Tests named "quirk" describe behavior that looks wrong but that existing
/// files and exports depend on; change those on purpose, not as a side effect.
/// </summary>
public class MetaTypesConversionTests
{
    // ---- raw struct <-> bytes ----

    [Fact]
    public void ConvertToBytes_writes_little_endian_memory_layout()
    {
        Assert.Equal(new byte[] { 0x44, 0x33, 0x22, 0x11 }, MetaTypes.ConvertToBytes(0x11223344u));
        Assert.Equal(new byte[] { 0x01, 0x20, 0x00, 0x00, 0, 0, 0, 0 }, MetaTypes.ConvertToBytes(new MetaPointer(1, 2)));
    }

    [Fact]
    public void ConvertToBytes_and_ConvertData_round_trip_a_struct()
    {
        var entity = new CEntityDef { archetypeName = new MetaHash(0x1234), position = new Vector3(1, 2, 3), rotation = new Vector4(4, 5, 6, 7), lodDist = 99, flags = 0xFFFFFFFF };
        var bytes = MetaTypes.ConvertToBytes(entity);

        Assert.Equal(128, bytes.Length);
        Assert.Equal(entity, MetaTypes.ConvertData<CEntityDef>(bytes));
    }

    [Fact]
    public void ConvertData_reads_at_offset()
    {
        byte[] data = [0xFF, 0x01, 0x00, 0x00, 0x00, 0xFF];
        Assert.Equal(1u, MetaTypes.ConvertData<uint>(data, 1));
        Assert.Equal(0xFF000000u, MetaTypes.ConvertData<uint>(data, 2));
    }

    [Fact]
    public void ConvertData_throws_when_data_is_too_short()
    {
        Assert.ThrowsAny<ArgumentException>(() => MetaTypes.ConvertData<uint>([1, 2, 3]));
        Assert.ThrowsAny<ArgumentException>(() => MetaTypes.ConvertData<uint>([1, 2, 3, 4], 1));
    }

    [Fact]
    public void ConvertArrayToBytes_concatenates_items()
    {
        Assert.Equal(new byte[] { 1, 0, 2, 0, 3, 0 }, MetaTypes.ConvertArrayToBytes<ushort>(1, 2, 3));
    }

    [Fact]
    public void ConvertArrayToBytes_keeps_null_and_empty_apart()
    {
        Assert.Null(MetaTypes.ConvertArrayToBytes<uint>(null!));
        Assert.Empty(MetaTypes.ConvertArrayToBytes<uint>());
    }

    [Fact]
    public void ConvertDataArray_over_bytes_is_a_view_not_a_copy()
    {
        byte[] data = [0, 1, 0, 2, 0, 3, 0];
        var view = MetaTypes.ConvertDataArray<ushort>(data, 1, 3);

        Assert.Equal(new ushort[] { 1, 2, 3 }, view.ToArray());
        view[0] = 0xABCD;
        Assert.Equal(0xCD, data[1]); // callers may write through it
    }

    // ---- ConvertDataArray from a (pointer, count) ----

    [Fact]
    public void ConvertDataArray_reads_count_items_from_offset()
    {
        var meta = Meta(Block(Uint, 10u, 11u, 12u, 13u));
        Assert.Equal(new uint[] { 11, 12 }, MetaTypes.ConvertDataArray<uint>(meta, Uint, Ptr(1, 4), 2));
    }

    [Fact]
    public void ConvertDataArray_returns_null_for_zero_count()
    {
        Assert.Null(MetaTypes.ConvertDataArray<uint>(Meta(Block(Uint, 1u)), Uint, Ptr(1, 0), 0));
    }

    [Fact]
    public void ConvertDataArray_continues_into_following_blocks_of_the_same_type()
    {
        // large arrays get split over consecutive blocks
        var meta = Meta(Block(Uint, 1u, 2u), Block(Uint, 3u, 4u), Block(Uint, 5u));
        Assert.Equal(new uint[] { 2, 3, 4, 5 }, MetaTypes.ConvertDataArray<uint>(meta, Uint, Ptr(1, 4), 4));
    }

    [Fact]
    public void ConvertDataArray_returns_null_when_a_split_array_runs_into_another_type()
    {
        var meta = Meta(Block(Uint, 1u, 2u), Block(Float, 3f), Block(Uint, 4u));
        Assert.Null(MetaTypes.ConvertDataArray<uint>(meta, Uint, Ptr(1, 0), 3));
    }

    [Fact]
    public void ConvertDataArray_returns_null_when_there_are_too_few_items()
    {
        var meta = Meta(Block(Uint, 1u, 2u));
        Assert.Null(MetaTypes.ConvertDataArray<uint>(meta, Uint, Ptr(1, 0), 3));
    }

    [Theory]
    [InlineData(0)] // block IDs are 1-based
    [InlineData(2)]
    public void ConvertDataArray_returns_null_for_a_missing_block(int blockId)
    {
        Assert.Null(MetaTypes.ConvertDataArray<uint>(Meta(Block(Uint, 1u)), Uint, Ptr(blockId, 0), 1));
    }

    [Fact]
    public void ConvertDataArray_returns_null_when_the_block_is_another_type()
    {
        Assert.Null(MetaTypes.ConvertDataArray<uint>(Meta(Block(Float, 1f)), Uint, Ptr(1, 0), 1));
    }

    [Fact]
    public void ConvertDataArray_ignores_the_upper_32_bits_of_the_pointer()
    {
        var meta = Meta(Block(Uint, 1u, 2u));
        Assert.Equal(new uint[] { 2 }, MetaTypes.ConvertDataArray<uint>(meta, Uint, Ptr(1, 4) | 0xDEADBEEF00000000, 1));
    }

    [Fact]
    public void Quirk_ConvertDataArray_rounds_the_offset_down_to_a_whole_item()
    {
        var meta = Meta(Block(Uint, 1u, 2u, 3u));
        Assert.Equal(new uint[] { 2, 3 }, MetaTypes.ConvertDataArray<uint>(meta, Uint, Ptr(1, 6), 2));
    }

    [Fact]
    public void Quirk_ConvertDataArray_counts_items_by_DataLength_not_Data_Length()
    {
        var block = Block(Uint, 1u, 2u, 3u);
        block.DataLength = 4;
        var meta = Meta(block, Block(Uint, 9u));
        Assert.Equal(new uint[] { 1, 9 }, MetaTypes.ConvertDataArray<uint>(meta, Uint, Ptr(1, 0), 2));
    }

    [Fact]
    public void ConvertDataArray_from_Array_Structure_uses_Count1()
    {
        var meta = Meta(Block(Uint, 1u, 2u, 3u));
        var array = new Array_Structure(Ptr(1, 0), 2) { Count2 = 3 };
        Assert.Equal(new uint[] { 1, 2 }, MetaTypes.ConvertDataArray<uint>(meta, Uint, array));
    }

    [Fact]
    public void Typed_array_helpers_read_their_own_block_type()
    {
        var meta = Meta(
            Block(Hash, 0xAAu),
            Block(Vec4, new Vector4(1, 2, 3, 4)),
            Block(Uint, 7u),
            Block(Ushort, (ushort)0xFFFF),
            Block(Float, 1.5f));

        Assert.Equal(0xAAu, Assert.Single(MetaTypes.GetHashArray(meta, new Array_uint(Ptr(1, 0), 1))!).Hash);
        Assert.Equal(new Vector4(1, 2, 3, 4), Assert.Single(MetaTypes.GetPaddedVector3Array(meta, new Array_Vector3(Ptr(2, 0), 1))!));
        Assert.Equal(7u, Assert.Single(MetaTypes.GetUintArray(meta, new Array_uint(Ptr(3, 0), 1))!));
        Assert.Equal((ushort)0xFFFF, Assert.Single(MetaTypes.GetUshortArray(meta, new Array_ushort(Ptr(4, 0), 1))!));
        Assert.Equal((short)-1, Assert.Single(MetaTypes.GetShortArray(meta, new Array_ushort(Ptr(4, 0), 1))!));
        Assert.Equal(1.5f, Assert.Single(MetaTypes.GetFloatArray(meta, new Array_float(Ptr(5, 0), 1))!));

        // each helper checks the block type, so a uint block isn't read as hashes
        Assert.Null(MetaTypes.GetHashArray(meta, new Array_uint(Ptr(3, 0), 1)));
    }

    // ---- pointer arrays ----

    private static Array_StructurePointer PointerArray(int blockId, int offset, int count)
        => new() { Pointer = Ptr(blockId, offset), Count1 = (ushort)count, Count2 = (ushort)count };

    [Fact]
    public void GetPointerArray_reads_pointers_from_a_pointer_block()
    {
        var meta = Meta(Block(Pointer, new MetaPointer(2, 16), new MetaPointer(3, 32)));
        var ptrs = MetaTypes.GetPointerArray(meta, PointerArray(1, 0, 2));

        Assert.Equal([(2, 16), (3, 32)], ptrs!.Select(p => (BlockID: p.BlockId, p.Offset)));
    }

    [Fact]
    public void GetPointerArray_returns_null_unless_it_points_at_a_pointer_block()
    {
        var meta = Meta(Block(Uint, 0ul), Block(Pointer, (byte[]?)null));
        Assert.Null(MetaTypes.GetPointerArray(meta, PointerArray(1, 0, 1)));
        Assert.Null(MetaTypes.GetPointerArray(meta, PointerArray(2, 0, 1)));
        Assert.Null(MetaTypes.GetPointerArray(meta, PointerArray(3, 0, 1)));
        Assert.Null(MetaTypes.GetPointerArray(meta, PointerArray(1, 0, 0)));
    }

    [Fact]
    public void GetPointerArray_leaves_pointers_past_the_block_end_empty()
    {
        var meta = Meta(Block(Pointer, new MetaPointer(2, 16)));
        var ptrs = MetaTypes.GetPointerArray(meta, PointerArray(1, 0, 3));

        Assert.Equal(3, ptrs!.Length);
        Assert.Equal([new MetaPointer(2, 16).Pointer, 0ul, 0ul], ptrs.Select(p => p.Pointer));
    }

    [Fact]
    public void GetPointerArray_leaves_every_pointer_empty_when_the_offset_is_past_the_block_end()
    {
        var meta = Meta(Block(Pointer, new MetaPointer(2, 16)));
        var ptrs = MetaTypes.GetPointerArray(meta, PointerArray(1, 8, 2));

        Assert.Equal([0ul, 0ul], ptrs!.Select(p => p.Pointer));
    }

    [Fact]
    public void Quirk_GetPointerArray_throws_when_the_block_ends_inside_a_pointer()
    {
        var meta = Meta(Block(Pointer, new byte[12]));
        Assert.ThrowsAny<ArgumentException>(() => MetaTypes.GetPointerArray(meta, PointerArray(1, 0, 2)));
    }

    [Fact]
    public void ConvertDataArray_from_pointers_reads_each_pointed_to_item()
    {
        var meta = Meta(
            Block(Pointer, new MetaPointer(2, 4), new MetaPointer(3, 0)),
            Block(Uint, 1u, 2u),
            Block(Uint, 3u));
        Assert.Equal(new uint[] { 2, 3 }, MetaTypes.ConvertDataArray<uint>(meta, Uint, PointerArray(1, 0, 2)));
    }

    [Fact]
    public void ConvertDataArray_from_pointers_returns_null_if_any_item_is_another_type()
    {
        var meta = Meta(Block(Pointer, new MetaPointer(2, 0), new MetaPointer(3, 0)), Block(Uint, 1u), Block(Float, 2f));
        Assert.Null(MetaTypes.ConvertDataArray<uint>(meta, Uint, PointerArray(1, 0, 2)));
    }

    [Fact]
    public void ConvertDataArray_from_pointers_leaves_unreadable_items_default()
    {
        var meta = Meta(
            Block(Pointer, new MetaPointer(9, 0), new MetaPointer(2, 8), new MetaPointer(3, 0), new MetaPointer(2, 4)),
            Block(Uint, 1u, 2u),
            Block(Uint, (byte[]?)null));
        // missing block, offset past the end, null data, then a good one
        Assert.Equal(new uint[] { 0, 0, 0, 2 }, MetaTypes.ConvertDataArray<uint>(meta, Uint, PointerArray(1, 0, 4)));
    }

    [Fact]
    public void ConvertDataArray_from_pointers_reads_pointers_past_the_block_end_as_default_items()
    {
        // GetPointerArray pads with empty pointers, which point at no block
        var meta = Meta(Block(Pointer, new MetaPointer(2, 0)), Block(Uint, 1u));
        Assert.Equal(new uint[] { 1, 0 }, MetaTypes.ConvertDataArray<uint>(meta, Uint, PointerArray(1, 0, 2)));
    }

    [Fact]
    public void ConvertDataArray_from_pointers_returns_null_without_a_pointer_block()
    {
        var meta = Meta(Block(Uint, 1u));
        Assert.Null(MetaTypes.ConvertDataArray<uint>(meta, Uint, PointerArray(1, 0, 1)));
        Assert.Null(MetaTypes.ConvertDataArray<uint>(meta, Uint, PointerArray(1, 0, 0)));
    }

    [Fact]
    public void GetTypedPointerArray_keeps_only_items_of_the_requested_type()
    {
        var meta = Meta(Block(Uint, 1u, 2u), Block(Float, 3f), Block(Uint, 4u));
        MetaPointer[] ptrs = [new(1, 4), new(2, 0), new(3, 0), new(1, 0)];
        Assert.Equal(new uint[] { 2, 4, 1 }, MetaTypes.GetTypedPointerArray<uint>(meta, Uint, ptrs));
    }

    [Fact]
    public void GetTypedPointerArray_skips_items_that_do_not_fit_in_their_block()
    {
        var meta = Meta(Block(Uint, 1u, 2u));
        MetaPointer[] ptrs = [new(1, 5), new(0, 0), new(5, 0), new(1, 4)];
        Assert.Equal(new uint[] { 2 }, MetaTypes.GetTypedPointerArray<uint>(meta, Uint, ptrs));
    }

    [Fact]
    public void GetTypedPointerArray_returns_empty_rather_than_null()
    {
        var meta = Meta(Block(Uint, 1u));
        Assert.Empty(MetaTypes.GetTypedPointerArray<uint>(meta, Uint, null));
        Assert.Empty(MetaTypes.GetTypedPointerArray<uint>(meta, Uint, []));
        Assert.Empty(MetaTypes.GetTypedPointerArray<uint>(meta, Float, [new(1, 0)]));
    }

    // ---- single items ----

    [Fact]
    public void GetData_reads_the_item_a_pointer_points_at()
    {
        var meta = Meta(Block(Uint, 1u, 2u));
        Assert.Equal(2u, MetaTypes.GetData<uint>(meta, new MetaPointer(1, 4)));
    }

    [Fact]
    public void GetData_returns_default_for_a_bad_pointer()
    {
        var meta = Meta(Block(Uint, 1u), Block(Uint, (byte[]?)null));
        Assert.Equal(0u, MetaTypes.GetData<uint>(meta, new MetaPointer(0, 0)));
        Assert.Equal(0u, MetaTypes.GetData<uint>(meta, new MetaPointer(1, 4)));
        Assert.Equal(0u, MetaTypes.GetData<uint>(meta, new MetaPointer(2, 0)));
    }

    [Fact]
    public void GetDataOffset_returns_minus_one_when_out_of_range()
    {
        var block = Block(Uint, 1u, 2u);
        Assert.Equal(4, MetaTypes.GetDataOffset(block, new MetaPointer(1, 4)));
        Assert.Equal(-1, MetaTypes.GetDataOffset(block, new MetaPointer(1, 8)));
        Assert.Equal(-1, MetaTypes.GetDataOffset(null!, new MetaPointer(1, 0)));
    }

    [Fact]
    public void GetTypedData_reads_the_first_block_of_the_type()
    {
        var meta = Meta(Block(Float, 1f), Block(Uint, 2u), Block(Uint, 3u));
        Assert.Equal(2u, MetaTypes.GetTypedData<uint>(meta, Uint));
        Assert.ThrowsAny<Exception>(() => MetaTypes.GetTypedData<uint>(meta, Hash));
    }

    // ---- bytes ----

    [Fact]
    public void GetByteArray_copies_the_bytes()
    {
        var block = Block(Uint, new byte[] { 1, 2, 3, 4 });
        var meta = Meta(block);
        var bytes = MetaTypes.GetByteArray(meta, new Array_byte(Ptr(1, 1), 3));

        Assert.Equal(new byte[] { 2, 3, 4 }, bytes);
        bytes![0] = 99;
        Assert.Equal(2, block.Data![1]);
    }

    [Fact]
    public void GetByteArray_returns_null_when_out_of_range()
    {
        var meta = Meta(Block(Uint, new byte[] { 1, 2, 3, 4 }));
        Assert.Null(MetaTypes.GetByteArray(meta, new Array_byte(Ptr(1, 2), 3)));
        Assert.Null(MetaTypes.GetByteArray(meta, new Array_byte(Ptr(2, 0), 1)));
        Assert.Null(MetaTypes.GetByteArray(meta, new DataBlockPointer(1, 4), 1));
        Assert.Empty(MetaTypes.GetByteArray(meta, new DataBlockPointer(1, 4), 0)!);
    }

    [Fact]
    public void GetByteArray_ignores_the_block_type()
    {
        var meta = Meta(Block(Float, new byte[] { 1, 2 }));
        Assert.Equal(new byte[] { 1, 2 }, MetaTypes.GetByteArray(meta, new DataBlockPointer(1, 0), 2));
    }

    // ---- strings ----

    [Fact]
    public void GetStrings_splits_null_terminated_strings()
    {
        var meta = Meta(Block(Uint, 1u), StringBlock("abc\0de\0"), StringBlock("f\0"), Block(Uint, 2u), StringBlock("ignored\0"));
        Assert.Equal(["abc", "de", "f"], MetaTypes.GetStrings(meta)!);
    }

    [Fact]
    public void GetStrings_returns_null_without_strings()
    {
        Assert.Null(MetaTypes.GetStrings(null!));
        Assert.Null(MetaTypes.GetStrings(Meta(Block(Uint, 1u))));
        Assert.Null(MetaTypes.GetStrings(Meta(StringBlock("\0"))));
    }

    [Fact]
    public void Quirk_GetStrings_drops_the_last_char_of_an_unterminated_string()
    {
        Assert.Equal(["abc", "d"], MetaTypes.GetStrings(Meta(StringBlock("abc\0de")))!);
    }

    [Fact]
    public void Quirk_GetStrings_keeps_the_extra_nulls_of_a_null_run()
    {
        Assert.Equal(["abc", "\0"], MetaTypes.GetStrings(Meta(StringBlock("abc\0\0\0\0")))!);
        Assert.Equal(["ab", "\0cd"], MetaTypes.GetStrings(Meta(StringBlock("ab\0\0cd\0")))!);
    }

    [Fact]
    public void GetString_reads_Count1_chars()
    {
        var meta = Meta(Block(Uint, 1u), StringBlock("hello\0world\0"));
        Assert.Equal("world", MetaTypes.GetString(meta, new CharPointer(Ptr(2, 6), 5)));
    }

    [Fact]
    public void GetString_returns_null_for_bad_pointers()
    {
        var meta = Meta(Block(Uint, 1u), StringBlock("hello\0"));
        Assert.Null(MetaTypes.GetString(meta, new CharPointer(Ptr(1, 0), 1))); // not a string block
        Assert.Null(MetaTypes.GetString(meta, new CharPointer(Ptr(0, 0), 1)));
        Assert.Null(MetaTypes.GetString(meta, new CharPointer(Ptr(2, 2), 4)));
    }

    [Fact]
    public void Quirk_GetString_returns_null_for_a_string_that_ends_at_the_block_end()
    {
        var meta = Meta(StringBlock("hello"));
        Assert.Equal("hell", MetaTypes.GetString(meta, new CharPointer(Ptr(1, 0), 4)));
        Assert.Null(MetaTypes.GetString(meta, new CharPointer(Ptr(1, 0), 5)));
    }

    // ---- byte swapping ----

    [Fact]
    public void SwapBytes_reverses_16_and_32_bit_values()
    {
        Assert.Equal((ushort)0x2211, MetaTypes.SwapBytes((ushort)0x1122));
        Assert.Equal((short)0x2211, MetaTypes.SwapBytes((short)0x1122));
        Assert.Equal((short)-2, MetaTypes.SwapBytes(unchecked((short)0xFEFF)));
        Assert.Equal(0x44332211u, MetaTypes.SwapBytes(0x11223344u));
        Assert.Equal(-2, MetaTypes.SwapBytes(unchecked((int)0xFEFFFFFF)));
    }

    [Fact]
    public void Quirk_SwapBytes_of_ulong_swaps_each_32_bit_half_in_place()
    {
        // PSO and meta pointers rely on this: it is not BinaryPrimitives.ReverseEndianness
        Assert.Equal(0x4433221188776655ul, MetaTypes.SwapBytes(0x1122334455667788ul));
    }

    [Fact]
    public void SwapBytes_of_float_reverses_its_bits()
    {
        var swapped = MetaTypes.SwapBytes(1.0f); // 0x3F800000
        Assert.Equal(0x0000803Fu, BitConverter.SingleToUInt32Bits(swapped));
        Assert.Equal(1.0f, MetaTypes.SwapBytes(swapped));
    }

    [Fact]
    public void SwapBytes_of_float_keeps_nan_payloads()
    {
        // 0x0100807F swaps to 0x7F800001, a signalling NaN; the bits have to survive
        var nan = BitConverter.UInt32BitsToSingle(0x0100807F);
        Assert.Equal(0x7F800001u, BitConverter.SingleToUInt32Bits(MetaTypes.SwapBytes(nan)));
    }

    [Fact]
    public void SwapBytes_of_vectors_swaps_each_component()
    {
        var x = MetaTypes.SwapBytes(1f);
        var y = MetaTypes.SwapBytes(2f);
        var z = MetaTypes.SwapBytes(3f);
        var w = MetaTypes.SwapBytes(4f);
        Assert.Equal(new Vector2(x, y), MetaTypes.SwapBytes(new Vector2(1, 2)));
        Assert.Equal(new Vector3(x, y, z), MetaTypes.SwapBytes(new Vector3(1, 2, 3)));
        Assert.Equal(new Vector4(x, y, z, w), MetaTypes.SwapBytes(new Vector4(1, 2, 3, 4)));
    }
}
