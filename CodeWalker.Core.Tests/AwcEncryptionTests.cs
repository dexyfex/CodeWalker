using CodeWalker.GameFiles;

namespace CodeWalker.Core.Tests;

public class AwcEncryptionTests
{
    // Not the game's key (that's loaded from the exe); any key exercises the cipher the same way.
    private static readonly uint[] Key = [0x01234567, 0x89ABCDEF, 0xFEDCBA98, 0x76543210];

    // 1 and 2 blocks are the edges of the round count (6 + 52 / n); 13+ blocks drop to the minimum of 6 rounds.
    private static readonly int[] AllLengths = [4, 8, 12, 52, 56, 2048, 4096, 1_000_000];
    public static TheoryData<int> Lengths => new(AllLengths);

    private static byte[] Data(int length)
    {
        var data = new byte[length];
        new Random(length).NextBytes(data);
        return data;
    }

    [Theory]
    [MemberData(nameof(Lengths))]
    public void EncryptMatchesReference(int length)
    {
        var data = Data(length);
        var expected = (byte[])data.Clone();
        Reference.Encrypt(expected, Key);

        AwcFile.Encrypt_RSXXTEA(data, Key);

        Assert.Equal(expected, data);
    }

    [Theory]
    [MemberData(nameof(Lengths))]
    public void DecryptMatchesReference(int length)
    {
        var data = Data(length);
        var expected = (byte[])data.Clone();
        Reference.Decrypt(expected, Key);

        AwcFile.Decrypt_RSXXTEA(data, Key);

        Assert.Equal(expected, data);
    }

    // XXTEA needs at least 2 blocks to be reversible; a single block encrypts and decrypts (as the reference
    // does), but doesn't round trip. Whole AWC files are at least 8 bytes and stream data far longer.
    public static TheoryData<int> ReversibleLengths => new(AllLengths.Where(l => l >= 8));

    [Theory]
    [MemberData(nameof(ReversibleLengths))]
    public void DecryptUndoesEncrypt(int length)
    {
        var original = Data(length);
        var data = (byte[])original.Clone();

        AwcFile.Encrypt_RSXXTEA(data, Key);
        Assert.NotEqual(original, data);
        AwcFile.Decrypt_RSXXTEA(data, Key);

        Assert.Equal(original, data);
    }

    [Fact]
    public void OnlyTouchesTheGivenSlice()
    {
        // multichannel blocks are decrypted in place inside the stream's data
        var original = Data(64);
        var data = (byte[])original.Clone();
        var expected = original[16..48];
        Reference.Decrypt(expected, Key);

        AwcFile.Decrypt_RSXXTEA(data.AsSpan(16, 32), Key);

        Assert.Equal(original[..16], data[..16]);
        Assert.Equal(expected, data[16..48]);
        Assert.Equal(original[48..], data[48..]);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(3)]
    [InlineData(10)]
    public void RejectsLengthsThatArentWholeBlocks(int length)
    {
        Assert.Throws<ArgumentException>(() => AwcFile.Encrypt_RSXXTEA(new byte[length], Key));
        Assert.Throws<ArgumentException>(() => AwcFile.Decrypt_RSXXTEA(new byte[length], Key));
    }

    /// <summary>
    /// Frozen copy of the original implementation, with the key passed in. Don't edit it to get a test passing.
    /// </summary>
    private static class Reference
    {
        public static void Decrypt(byte[] data, uint[] key)
        {
            var blocks = new uint[data.Length / 4];
            Buffer.BlockCopy(data, 0, blocks, 0, data.Length);

            var blockCount = blocks.Length;
            uint a, b = blocks[0], i;

            i = (uint)(0x9E3779B9 * (6 + 52 / blockCount));
            do
            {
                for (int blockIndex = blockCount - 1; blockIndex >= 0; --blockIndex)
                {
                    a = blocks[(blockIndex > 0 ? blockIndex : blockCount) - 1];
                    b = blocks[blockIndex] -= (a >> 5 ^ b << 2) + (b >> 3 ^ a << 4) ^ (i ^ b) + (key[blockIndex & 3 ^ (i >> 2 & 3)] ^ a ^ 0x7B3A207F);
                }
                i -= 0x9E3779B9;
            } while (i != 0);

            Buffer.BlockCopy(blocks, 0, data, 0, data.Length);
        }

        public static void Encrypt(byte[] data, uint[] key)
        {
            uint[] blocks = new uint[data.Length / 4];
            Buffer.BlockCopy(data, 0, blocks, 0, data.Length);

            int n = blocks.Length;
            int rounds = 6 + (52 / n);
            uint sum = 0;
            uint y, z = blocks[n - 1];
            do
            {
                sum += 0x9E3779B9;
                uint e = (sum >> 2) & 3;
                for (int p = 0; p < n; p++)
                {
                    y = blocks[(p + 1) % n];
                    z = blocks[p] += (z >> 5 ^ y << 2) + (y >> 3 ^ z << 4) ^ (sum ^ y) + (key[p & 3 ^ e] ^ z ^ 0x7B3A207F);
                }
            } while ((--rounds) != 0);

            Buffer.BlockCopy(blocks, 0, data, 0, data.Length);
        }
    }
}
