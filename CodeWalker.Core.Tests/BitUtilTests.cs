namespace CodeWalker.Core.Tests;

/// <summary>
/// The bit helpers behind the flag editors and hashing. Expected values are written out rather than computed
/// with the same shifts as the implementation.
/// </summary>
public class BitUtilTests
{
    /// <summary>Every bit index, with the value that has only that bit set.</summary>
    public static TheoryData<int, uint> Bits
    {
        get
        {
            var data = new TheoryData<int, uint>();
            uint value = 1;
            for (int bit = 0; bit < 32; bit++)
            {
                data.Add(bit, value);
                unchecked { value *= 2; }
            }
            return data;
        }
    }

    [Theory]
    [MemberData(nameof(Bits))]
    public void IsBitSet_looks_at_only_that_bit(int bit, uint mask)
    {
        Assert.True(BitUtil.IsBitSet(mask, bit));
        Assert.True(BitUtil.IsBitSet(uint.MaxValue, bit));
        Assert.False(BitUtil.IsBitSet(uint.MaxValue - mask, bit));
        Assert.False(BitUtil.IsBitSet(0, bit));
    }

    [Theory]
    [MemberData(nameof(Bits))]
    public void SetBit_changes_only_that_bit(int bit, uint mask)
    {
        Assert.Equal(mask, BitUtil.SetBit(0, bit));
        Assert.Equal(uint.MaxValue, BitUtil.SetBit(uint.MaxValue - mask, bit));
        Assert.Equal(mask, BitUtil.SetBit(mask, bit)); // already set
    }

    [Theory]
    [MemberData(nameof(Bits))]
    public void ClearBit_changes_only_that_bit(int bit, uint mask)
    {
        Assert.Equal(0u, BitUtil.ClearBit(mask, bit));
        Assert.Equal(uint.MaxValue - mask, BitUtil.ClearBit(uint.MaxValue, bit));
        Assert.Equal(0u, BitUtil.ClearBit(0, bit)); // already clear
    }

    [Theory]
    [MemberData(nameof(Bits))]
    public void UpdateBit_sets_or_clears_only_that_bit(int bit, uint mask)
    {
        Assert.Equal(mask, BitUtil.UpdateBit(0, bit, true));
        Assert.Equal(mask, BitUtil.UpdateBit(mask, bit, true));
        Assert.Equal(uint.MaxValue - mask, BitUtil.UpdateBit(uint.MaxValue, bit, false));
        Assert.Equal(0u, BitUtil.UpdateBit(0, bit, false));
    }

    [Theory]
    [InlineData(0x12345678u, 0, 0x12345678u)]
    [InlineData(0x12345678u, 4, 0x23456781u)]
    [InlineData(0x12345678u, 8, 0x34567812u)]
    [InlineData(0x12345678u, 16, 0x56781234u)]
    [InlineData(0x12345678u, 28, 0x81234567u)]
    [InlineData(0x12345678u, 32, 0x12345678u)]
    [InlineData(0x80000000u, 1, 0x00000001u)] // the top bit wraps around
    [InlineData(0x00000001u, 31, 0x80000000u)]
    [InlineData(0xFFFFFFFFu, 13, 0xFFFFFFFFu)]
    public void Rotate_wraps_bits_around(uint value, int count, uint rotatedLeft)
    {
        Assert.Equal(rotatedLeft, BitUtil.RotateLeft(value, count));
        Assert.Equal(value, BitUtil.RotateRight(rotatedLeft, count));
    }
}
