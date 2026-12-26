/*
    Copyright(c) 2015 Neodymium

    Permission is hereby granted, free of charge, to any person obtaining a copy
    of this software and associated documentation files (the "Software"), to deal
    in the Software without restriction, including without limitation the rights
    to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
    copies of the Software, and to permit persons to whom the Software is
    furnished to do so, subject to the following conditions:

    The above copyright notice and this permission notice shall be included in
    all copies or substantial portions of the Software.

    THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
    IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
    FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
    AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
    LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
    OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN
    THE SOFTWARE.
*/

//shamelessly stolen

using CommunityToolkit.HighPerformance;
using CommunityToolkit.HighPerformance.Helpers;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Intrinsics;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;

namespace CodeWalker.GameFiles;

public sealed class GTACrypto
{


    public static byte[] DecryptAES(byte[] data)
    {
        return DecryptAESData(data, GTA5Keys.PC_AES_KEY);
    }
    
    public static byte[] EncryptAES(byte[] data)
    {
        return EncryptAESData(data, GTA5Keys.PC_AES_KEY);
    }

    public static byte[] DecryptAESData(byte[] data, byte[] key, int rounds = 1)
    {
        return TransformAESData(data, key, rounds, encrypt: false);
    }
    
    public static byte[] EncryptAESData(byte[] data, byte[] key, int rounds = 1)
    {
        return TransformAESData(data, key, rounds, encrypt: true);
    }

    // AES-256 ECB without padding, applied in place to the whole 16-byte blocks of a copy of data.
    // Trailing bytes that don't fill a block are left untouched.
    // Decrypts the whole 16-byte blocks of data in place.
    public static void DecryptAESInPlace(Span<byte> data)
    {
        var blocks = data[..(data.Length & ~15)];
        if (blocks.IsEmpty)
            return;
        using var aes = Aes.Create();
        aes.SetKey(GTA5Keys.PC_AES_KEY);
        aes.DecryptEcb(blocks, blocks, PaddingMode.None);
    }

    private static byte[] TransformAESData(byte[] data, byte[] key, int rounds, bool encrypt)
    {
        var buffer = (byte[])data.Clone();
        var blocks = buffer.AsSpan(0, buffer.Length & ~15);
        if (blocks.IsEmpty || rounds <= 0)
            return buffer;

        using var aes = Aes.Create();
        aes.SetKey(key);

        for (var roundIndex = 0; roundIndex < rounds; roundIndex++)
        {
            if (encrypt)
                aes.EncryptEcb(blocks, blocks, PaddingMode.None);
            else
                aes.DecryptEcb(blocks, blocks, PaddingMode.None);
        }

        return buffer;
    }

    public static byte[] GetNGKey(string name, uint length)
    {
        uint hash = GTA5Hash.CalculateHash(name);
        uint keyidx = (hash + length + (101 - 40)) % 0x65;
        return GTA5Keys.PC_NG_KEYS[keyidx];
    }


    public static byte[] DecryptNG(byte[] data, string name, uint length)
    {
        byte[] key = GetNGKey(name, length);
        return DecryptNG(data, key);
    }

    public static byte[] EncryptNG(byte[] data, string name, uint length)
    {
        byte[] key = GetNGKey(name, length);
        return EncryptNG(data, key);
    }

    // Decrypts the whole 16-byte blocks of data in place. Trailing bytes that don't fill a block are left as-is.
    public static byte[] DecryptNG(byte[] data, byte[] key)
    {
        DecryptNG(data, data.Length, key);
        return data;
    }

    // Decrypts the whole 16-byte blocks of the first length bytes of data in place, e.g. of a pooled buffer.
    public static void DecryptNG(byte[] data, int length, byte[] key)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(key.Length, NGKeyLength);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(length, data.Length);
        var tables = GetFlatTables(ref ngDecryptTables, GTA5Keys.PC_NG_DECRYPT_TABLES);

        // A block takes ~50ns, so small buffers (most RPF TOCs and files) are faster without the thread pool.
        int blocks = length / 16;
        if (blocks < NGParallelMinBlocks)
            DecryptNGBlocks(tables, key, data, 0, blocks);
        else
            ParallelHelper.For(0, (blocks + NGParallelChunkBlocks - 1) / NGParallelChunkBlocks, new DecryptNGAction(data, blocks, key, tables));
    }

    // Returns an encrypted copy of data. Trailing bytes that don't fill a block are left as-is.
    public static byte[] EncryptNG(byte[] data, byte[] key)
    {
        if ((GTA5Keys.PC_NG_ENCRYPT_TABLES == null) || (GTA5Keys.PC_NG_ENCRYPT_LUTs == null))
        {
            throw new Exception("Unable to encrypt - tables not loaded.");
        }
        ArgumentOutOfRangeException.ThrowIfLessThan(key.Length, NGKeyLength);
        var tables = GetFlatTables(ref ngEncryptTables, GTA5Keys.PC_NG_ENCRYPT_TABLES);

        var encryptedData = (byte[])data.Clone();

        // Encryption is bound by cache misses into the ~44MB of LUTs (~2us per block), so even small buffers gain from running per block in parallel.
        ParallelHelper.For(0, encryptedData.Length / 16, new EncryptNGAction(encryptedData, key, tables));

        return encryptedData;
    }


    private const int NGKeyLength = 17 * 16; // 17 round keys of 4 uints
    private const int NGParallelMinBlocks = 256; // 4KB
    private const int NGParallelChunkBlocks = 64; // 1KB per work item

    // The 17 rounds x 16 tables x 256 entries flattened into one contiguous array, rebuilt if the source tables are replaced.
    private sealed class FlatNGTables(uint[][][] source)
    {
        public readonly uint[][][] Source = source;
        public readonly uint[] Data = Flatten(source);

        private static uint[] Flatten(uint[][][] source)
        {
            var flat = new uint[17 * 16 * 256];
            for (int r = 0; r < 17; r++)
                for (int t = 0; t < 16; t++)
                    source[r]?[t]?.AsSpan(0, 256).CopyTo(flat.AsSpan((r * 16 + t) * 256, 256));
            return flat;
        }
    }

    private static FlatNGTables ngDecryptTables;
    private static FlatNGTables ngEncryptTables;

    private static uint[] GetFlatTables(ref FlatNGTables cache, uint[][][] source)
    {
        var tables = cache;
        if (tables?.Source != source)
        {
            tables = new FlatNGTables(source);
            cache = tables;
        }
        return tables.Data;
    }

    private readonly struct DecryptNGAction(byte[] data, int blocks, byte[] key, uint[] tables) : IAction
    {
        public void Invoke(int chunkIndex)
        {
            int start = chunkIndex * NGParallelChunkBlocks;
            DecryptNGBlocks(tables, key, data, start, Math.Min(NGParallelChunkBlocks, blocks - start));
        }
    }

    private readonly struct EncryptNGAction(byte[] data, byte[] key, uint[] tables) : IAction
    {
        public void Invoke(int blockIndex) => EncryptNGBlocks(tables, key, data, blockIndex, 1);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static uint T(ref uint round, int table, uint index) => Unsafe.Add(ref round, (nint)(table * 256) + (nint)index);

    // Bounds checks are elided: tables is 17*16*256 uints, key is at least NGKeyLength bytes,
    // indices are single bytes, and callers keep [startBlock, startBlock + blockCount) inside data.
    private static void DecryptNGBlocks(uint[] tables, byte[] key, byte[] data, int startBlock, int blockCount)
    {
        ref uint tab = ref MemoryMarshal.GetArrayDataReference(tables);
        ref uint keys = ref Unsafe.As<byte, uint>(ref MemoryMarshal.GetArrayDataReference(key));
        ref byte p = ref Unsafe.Add(ref MemoryMarshal.GetArrayDataReference(data), (nint)startBlock * 16);
        ref byte end = ref Unsafe.Add(ref p, (nint)blockCount * 16);

        // two blocks at a time, so the table lookups of one overlap with the other
        for (; Unsafe.ByteOffset(ref p, ref end) >= 32; p = ref Unsafe.Add(ref p, 32))
        {
            uint a0 = Unsafe.ReadUnaligned<uint>(ref p);
            uint a1 = Unsafe.ReadUnaligned<uint>(ref Unsafe.Add(ref p, 4));
            uint a2 = Unsafe.ReadUnaligned<uint>(ref Unsafe.Add(ref p, 8));
            uint a3 = Unsafe.ReadUnaligned<uint>(ref Unsafe.Add(ref p, 12));
            uint b0 = Unsafe.ReadUnaligned<uint>(ref Unsafe.Add(ref p, 16));
            uint b1 = Unsafe.ReadUnaligned<uint>(ref Unsafe.Add(ref p, 20));
            uint b2 = Unsafe.ReadUnaligned<uint>(ref Unsafe.Add(ref p, 24));
            uint b3 = Unsafe.ReadUnaligned<uint>(ref Unsafe.Add(ref p, 28));

            for (int r = 0; r < 17; r++)
            {
                ref uint t = ref Unsafe.Add(ref tab, r * 16 * 256);
                ref uint k = ref Unsafe.Add(ref keys, r * 4);
                uint k0 = k, k1 = Unsafe.Add(ref k, 1), k2 = Unsafe.Add(ref k, 2), k3 = Unsafe.Add(ref k, 3);
                uint na0, na1, na2, na3, nb0, nb1, nb2, nb3;
                if (r < 2 || r == 16)
                {
                    // round 1,2,17
                    na0 = T(ref t, 0, a0 & 0xFF) ^ T(ref t, 1, (a0 >> 8) & 0xFF) ^ T(ref t, 2, (a0 >> 16) & 0xFF) ^ T(ref t, 3, a0 >> 24) ^ k0;
                    nb0 = T(ref t, 0, b0 & 0xFF) ^ T(ref t, 1, (b0 >> 8) & 0xFF) ^ T(ref t, 2, (b0 >> 16) & 0xFF) ^ T(ref t, 3, b0 >> 24) ^ k0;
                    na1 = T(ref t, 4, a1 & 0xFF) ^ T(ref t, 5, (a1 >> 8) & 0xFF) ^ T(ref t, 6, (a1 >> 16) & 0xFF) ^ T(ref t, 7, a1 >> 24) ^ k1;
                    nb1 = T(ref t, 4, b1 & 0xFF) ^ T(ref t, 5, (b1 >> 8) & 0xFF) ^ T(ref t, 6, (b1 >> 16) & 0xFF) ^ T(ref t, 7, b1 >> 24) ^ k1;
                    na2 = T(ref t, 8, a2 & 0xFF) ^ T(ref t, 9, (a2 >> 8) & 0xFF) ^ T(ref t, 10, (a2 >> 16) & 0xFF) ^ T(ref t, 11, a2 >> 24) ^ k2;
                    nb2 = T(ref t, 8, b2 & 0xFF) ^ T(ref t, 9, (b2 >> 8) & 0xFF) ^ T(ref t, 10, (b2 >> 16) & 0xFF) ^ T(ref t, 11, b2 >> 24) ^ k2;
                    na3 = T(ref t, 12, a3 & 0xFF) ^ T(ref t, 13, (a3 >> 8) & 0xFF) ^ T(ref t, 14, (a3 >> 16) & 0xFF) ^ T(ref t, 15, a3 >> 24) ^ k3;
                    nb3 = T(ref t, 12, b3 & 0xFF) ^ T(ref t, 13, (b3 >> 8) & 0xFF) ^ T(ref t, 14, (b3 >> 16) & 0xFF) ^ T(ref t, 15, b3 >> 24) ^ k3;
                }
                else
                {
                    // round 3-16
                    na0 = T(ref t, 0, a0 & 0xFF) ^ T(ref t, 7, a1 >> 24) ^ T(ref t, 10, (a2 >> 16) & 0xFF) ^ T(ref t, 13, (a3 >> 8) & 0xFF) ^ k0;
                    nb0 = T(ref t, 0, b0 & 0xFF) ^ T(ref t, 7, b1 >> 24) ^ T(ref t, 10, (b2 >> 16) & 0xFF) ^ T(ref t, 13, (b3 >> 8) & 0xFF) ^ k0;
                    na1 = T(ref t, 1, (a0 >> 8) & 0xFF) ^ T(ref t, 4, a1 & 0xFF) ^ T(ref t, 11, a2 >> 24) ^ T(ref t, 14, (a3 >> 16) & 0xFF) ^ k1;
                    nb1 = T(ref t, 1, (b0 >> 8) & 0xFF) ^ T(ref t, 4, b1 & 0xFF) ^ T(ref t, 11, b2 >> 24) ^ T(ref t, 14, (b3 >> 16) & 0xFF) ^ k1;
                    na2 = T(ref t, 2, (a0 >> 16) & 0xFF) ^ T(ref t, 5, (a1 >> 8) & 0xFF) ^ T(ref t, 8, a2 & 0xFF) ^ T(ref t, 15, a3 >> 24) ^ k2;
                    nb2 = T(ref t, 2, (b0 >> 16) & 0xFF) ^ T(ref t, 5, (b1 >> 8) & 0xFF) ^ T(ref t, 8, b2 & 0xFF) ^ T(ref t, 15, b3 >> 24) ^ k2;
                    na3 = T(ref t, 3, a0 >> 24) ^ T(ref t, 6, (a1 >> 16) & 0xFF) ^ T(ref t, 9, (a2 >> 8) & 0xFF) ^ T(ref t, 12, a3 & 0xFF) ^ k3;
                    nb3 = T(ref t, 3, b0 >> 24) ^ T(ref t, 6, (b1 >> 16) & 0xFF) ^ T(ref t, 9, (b2 >> 8) & 0xFF) ^ T(ref t, 12, b3 & 0xFF) ^ k3;
                }
                a0 = na0; a1 = na1; a2 = na2; a3 = na3;
                b0 = nb0; b1 = nb1; b2 = nb2; b3 = nb3;
            }

            Unsafe.WriteUnaligned(ref p, a0);
            Unsafe.WriteUnaligned(ref Unsafe.Add(ref p, 4), a1);
            Unsafe.WriteUnaligned(ref Unsafe.Add(ref p, 8), a2);
            Unsafe.WriteUnaligned(ref Unsafe.Add(ref p, 12), a3);
            Unsafe.WriteUnaligned(ref Unsafe.Add(ref p, 16), b0);
            Unsafe.WriteUnaligned(ref Unsafe.Add(ref p, 20), b1);
            Unsafe.WriteUnaligned(ref Unsafe.Add(ref p, 24), b2);
            Unsafe.WriteUnaligned(ref Unsafe.Add(ref p, 28), b3);
        }

        // odd block left over
        if (Unsafe.AreSame(ref p, ref end))
            return;

        uint w0 = Unsafe.ReadUnaligned<uint>(ref p);
        uint w1 = Unsafe.ReadUnaligned<uint>(ref Unsafe.Add(ref p, 4));
        uint w2 = Unsafe.ReadUnaligned<uint>(ref Unsafe.Add(ref p, 8));
        uint w3 = Unsafe.ReadUnaligned<uint>(ref Unsafe.Add(ref p, 12));

        for (int r = 0; r < 17; r++)
        {
            ref uint t = ref Unsafe.Add(ref tab, r * 16 * 256);
            ref uint k = ref Unsafe.Add(ref keys, r * 4);
            uint n0, n1, n2, n3;
            if (r < 2 || r == 16)
            {
                n0 = T(ref t, 0, w0 & 0xFF) ^ T(ref t, 1, (w0 >> 8) & 0xFF) ^ T(ref t, 2, (w0 >> 16) & 0xFF) ^ T(ref t, 3, w0 >> 24) ^ k;
                n1 = T(ref t, 4, w1 & 0xFF) ^ T(ref t, 5, (w1 >> 8) & 0xFF) ^ T(ref t, 6, (w1 >> 16) & 0xFF) ^ T(ref t, 7, w1 >> 24) ^ Unsafe.Add(ref k, 1);
                n2 = T(ref t, 8, w2 & 0xFF) ^ T(ref t, 9, (w2 >> 8) & 0xFF) ^ T(ref t, 10, (w2 >> 16) & 0xFF) ^ T(ref t, 11, w2 >> 24) ^ Unsafe.Add(ref k, 2);
                n3 = T(ref t, 12, w3 & 0xFF) ^ T(ref t, 13, (w3 >> 8) & 0xFF) ^ T(ref t, 14, (w3 >> 16) & 0xFF) ^ T(ref t, 15, w3 >> 24) ^ Unsafe.Add(ref k, 3);
            }
            else
            {
                n0 = T(ref t, 0, w0 & 0xFF) ^ T(ref t, 7, w1 >> 24) ^ T(ref t, 10, (w2 >> 16) & 0xFF) ^ T(ref t, 13, (w3 >> 8) & 0xFF) ^ k;
                n1 = T(ref t, 1, (w0 >> 8) & 0xFF) ^ T(ref t, 4, w1 & 0xFF) ^ T(ref t, 11, w2 >> 24) ^ T(ref t, 14, (w3 >> 16) & 0xFF) ^ Unsafe.Add(ref k, 1);
                n2 = T(ref t, 2, (w0 >> 16) & 0xFF) ^ T(ref t, 5, (w1 >> 8) & 0xFF) ^ T(ref t, 8, w2 & 0xFF) ^ T(ref t, 15, w3 >> 24) ^ Unsafe.Add(ref k, 2);
                n3 = T(ref t, 3, w0 >> 24) ^ T(ref t, 6, (w1 >> 16) & 0xFF) ^ T(ref t, 9, (w2 >> 8) & 0xFF) ^ T(ref t, 12, w3 & 0xFF) ^ Unsafe.Add(ref k, 3);
            }
            w0 = n0; w1 = n1; w2 = n2; w3 = n3;
        }

        Unsafe.WriteUnaligned(ref p, w0);
        Unsafe.WriteUnaligned(ref Unsafe.Add(ref p, 4), w1);
        Unsafe.WriteUnaligned(ref Unsafe.Add(ref p, 8), w2);
        Unsafe.WriteUnaligned(ref Unsafe.Add(ref p, 12), w3);
    }

    // Single round 1,2,17 on one block, used by RandomGauss to derive the encryption tables.
    public static void DecryptNGRoundA(Span<byte> data, ReadOnlySpan<uint> key, uint[][] table)
    {
        var vec = Vector128.Create(
            table[0][data[0]] ^
            table[1][data[1]] ^
            table[2][data[2]] ^
            table[3][data[3]] ^
            key[0],
            table[4][data[4]] ^
            table[5][data[5]] ^
            table[6][data[6]] ^
            table[7][data[7]] ^
            key[1],
            table[8][data[8]] ^
            table[9][data[9]] ^
            table[10][data[10]] ^
            table[11][data[11]] ^
            key[2],
            table[12][data[12]] ^
            table[13][data[13]] ^
            table[14][data[14]] ^
            table[15][data[15]] ^
            key[3]);

        Unsafe.WriteUnaligned(ref data[0], vec);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static byte LookUp(GTA5NGLUT lut, uint value)
    {
        byte i1 = Unsafe.Add(ref MemoryMarshal.GetArrayDataReference(lut.Indices), (nint)(value >> 16));
        byte[] lut1 = Unsafe.Add(ref MemoryMarshal.GetArrayDataReference(lut.LUT1), (nint)i1);
        byte i0 = Unsafe.Add(ref MemoryMarshal.GetArrayDataReference(lut1), (nint)((value >> 8) & 0xFF));
        byte[] lut0 = Unsafe.Add(ref MemoryMarshal.GetArrayDataReference(lut.LUT0), (nint)i0);
        return Unsafe.Add(ref MemoryMarshal.GetArrayDataReference(lut0), (nint)(value & 0xFF));
    }

    // Same contract as DecryptNGBlocks; LookUp is GTA5NGLUT.LookUp without bounds checks.
    private static void EncryptNGBlocks(uint[] tables, byte[] key, byte[] data, int startBlock, int blockCount)
    {
        var luts = GTA5Keys.PC_NG_ENCRYPT_LUTs;
        ref uint tab = ref MemoryMarshal.GetArrayDataReference(tables);
        ref uint keys = ref Unsafe.As<byte, uint>(ref MemoryMarshal.GetArrayDataReference(key));

        for (int b = 0; b < blockCount; b++)
        {
            ref byte p = ref Unsafe.Add(ref MemoryMarshal.GetArrayDataReference(data), (nint)(startBlock + b) * 16);
            uint w0 = Unsafe.ReadUnaligned<uint>(ref p);
            uint w1 = Unsafe.ReadUnaligned<uint>(ref Unsafe.Add(ref p, 4));
            uint w2 = Unsafe.ReadUnaligned<uint>(ref Unsafe.Add(ref p, 8));
            uint w3 = Unsafe.ReadUnaligned<uint>(ref Unsafe.Add(ref p, 12));

            for (int r = 16; r >= 0; r--)
            {
                ref uint k = ref Unsafe.Add(ref keys, r * 4);
                uint x0 = w0 ^ k, x1 = w1 ^ Unsafe.Add(ref k, 1), x2 = w2 ^ Unsafe.Add(ref k, 2), x3 = w3 ^ Unsafe.Add(ref k, 3);
                if (r < 2 || r == 16)
                {
                    // round 17,2,1
                    ref uint t = ref Unsafe.Add(ref tab, r * 16 * 256);
                    w0 = T(ref t, 0, x0 & 0xFF) ^ T(ref t, 1, (x0 >> 8) & 0xFF) ^ T(ref t, 2, (x0 >> 16) & 0xFF) ^ T(ref t, 3, x0 >> 24);
                    w1 = T(ref t, 4, x1 & 0xFF) ^ T(ref t, 5, (x1 >> 8) & 0xFF) ^ T(ref t, 6, (x1 >> 16) & 0xFF) ^ T(ref t, 7, x1 >> 24);
                    w2 = T(ref t, 8, x2 & 0xFF) ^ T(ref t, 9, (x2 >> 8) & 0xFF) ^ T(ref t, 10, (x2 >> 16) & 0xFF) ^ T(ref t, 11, x2 >> 24);
                    w3 = T(ref t, 12, x3 & 0xFF) ^ T(ref t, 13, (x3 >> 8) & 0xFF) ^ T(ref t, 14, (x3 >> 16) & 0xFF) ^ T(ref t, 15, x3 >> 24);
                }
                else
                {
                    // round 16-3
                    var lut = luts[r];
                    w0 = LookUp(lut[0], x0) | (uint)LookUp(lut[1], x1) << 8 | (uint)LookUp(lut[2], x2) << 16 | (uint)LookUp(lut[3], x3) << 24;
                    w1 = LookUp(lut[4], x1) | (uint)LookUp(lut[5], x2) << 8 | (uint)LookUp(lut[6], x3) << 16 | (uint)LookUp(lut[7], x0) << 24;
                    w2 = LookUp(lut[8], x2) | (uint)LookUp(lut[9], x3) << 8 | (uint)LookUp(lut[10], x0) << 16 | (uint)LookUp(lut[11], x1) << 24;
                    w3 = LookUp(lut[12], x3) | (uint)LookUp(lut[13], x0) << 8 | (uint)LookUp(lut[14], x1) << 16 | (uint)LookUp(lut[15], x2) << 24;
                }
            }

            Unsafe.WriteUnaligned(ref p, w0);
            Unsafe.WriteUnaligned(ref Unsafe.Add(ref p, 4), w1);
            Unsafe.WriteUnaligned(ref Unsafe.Add(ref p, 8), w2);
            Unsafe.WriteUnaligned(ref Unsafe.Add(ref p, 12), w3);
        }
    }
}
