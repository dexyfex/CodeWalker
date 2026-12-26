using System;
using System.Buffers.Binary;
using System.Numerics;

namespace CodeWalker.Utils;

/// <summary>
/// Decodes BC7 (BPTC) blocks to RGBA8, following the D3D11 BC7 format specification.
/// </summary>
public static class BC7Decoder
{
    private readonly record struct ModeInfo(
        int Subsets, int PartitionBits, int RotationBits, int IndexSelectionBits,
        int ColorBits, int AlphaBits, int EndpointPBits, int SharedPBits, int IndexBits, int Index2Bits);

    private static readonly ModeInfo[] Modes =
    [
        new(3, 4, 0, 0, 4, 0, 1, 0, 3, 0),
        new(2, 6, 0, 0, 6, 0, 0, 1, 3, 0),
        new(3, 6, 0, 0, 5, 0, 0, 0, 2, 0),
        new(2, 6, 0, 0, 7, 0, 1, 0, 2, 0),
        new(1, 0, 2, 1, 5, 6, 0, 0, 2, 3),
        new(1, 0, 2, 0, 7, 8, 0, 0, 2, 2),
        new(1, 0, 0, 0, 7, 7, 1, 0, 4, 0),
        new(2, 6, 0, 0, 5, 5, 1, 0, 2, 0),
    ];

    /// <summary>
    /// Decompresses a BC7 image to tightly packed RGBA8 pixels.
    /// </summary>
    public static byte[] Decompress(ReadOnlySpan<byte> data, int width, int height)
    {
        var output = new byte[width * height * 4];
        int blockCountX = (width + 3) / 4;
        int blockCountY = (height + 3) / 4;
        Span<byte> block = stackalloc byte[64];

        for (int by = 0; by < blockCountY; by++)
        {
            for (int bx = 0; bx < blockCountX; bx++)
            {
                int offset = (by * blockCountX + bx) * 16;
                if (offset + 16 > data.Length)
                    return output;

                DecompressBlock(data.Slice(offset, 16), block);

                int px = bx * 4;
                int py = by * 4;
                int cols = Math.Min(4, width - px);
                int rows = Math.Min(4, height - py);
                for (int y = 0; y < rows; y++)
                {
                    block.Slice(y * 16, cols * 4).CopyTo(output.AsSpan(((py + y) * width + px) * 4));
                }
            }
        }

        return output;
    }

    /// <summary>
    /// Decodes one 16-byte BC7 block into 4x4 RGBA8 pixels (64 bytes, row-major).
    /// </summary>
    public static void DecompressBlock(ReadOnlySpan<byte> src, Span<byte> dst)
    {
        if (src[0] == 0)
        {
            // Reserved mode: the spec says to decode as transparent black.
            dst[..64].Clear();
            return;
        }

        int mode = BitOperations.TrailingZeroCount(src[0]);
        var m = Modes[mode];
        var bits = new BitReader(src, mode + 1);

        int partition = bits.Read(m.PartitionBits);
        int rotation = bits.Read(m.RotationBits);
        int indexSelection = bits.Read(m.IndexSelectionBits);

        int numEndpoints = m.Subsets * 2;
        Span<int> endpoints = stackalloc int[6 * 4]; // [endpoint * 4 + channel]

        for (int c = 0; c < 3; c++)
        {
            for (int e = 0; e < numEndpoints; e++)
                endpoints[e * 4 + c] = bits.Read(m.ColorBits);
        }
        if (m.AlphaBits > 0)
        {
            for (int e = 0; e < numEndpoints; e++)
                endpoints[e * 4 + 3] = bits.Read(m.AlphaBits);
        }

        Span<int> pbits = stackalloc int[6];
        bool hasPBits = (m.EndpointPBits | m.SharedPBits) != 0;
        if (m.EndpointPBits != 0)
        {
            for (int e = 0; e < numEndpoints; e++)
                pbits[e] = bits.Read(1);
        }
        else if (m.SharedPBits != 0)
        {
            for (int s = 0; s < m.Subsets; s++)
                pbits[s * 2] = pbits[s * 2 + 1] = bits.Read(1);
        }

        int colorPrec = m.ColorBits + (hasPBits ? 1 : 0);
        int alphaPrec = m.AlphaBits + (hasPBits ? 1 : 0);
        for (int e = 0; e < numEndpoints; e++)
        {
            for (int c = 0; c < 4; c++)
            {
                ref int v = ref endpoints[e * 4 + c];
                if (c == 3 && m.AlphaBits == 0)
                {
                    v = 255;
                    continue;
                }
                if (hasPBits)
                    v = (v << 1) | pbits[e];
                int prec = c == 3 ? alphaPrec : colorPrec;
                v = (v << (8 - prec)) | (v >> (2 * prec - 8));
            }
        }

        Span<int> indices = stackalloc int[16];
        Span<int> indices2 = stackalloc int[16];
        for (int i = 0; i < 16; i++)
        {
            indices[i] = bits.Read(IsAnchor(m.Subsets, partition, i) ? m.IndexBits - 1 : m.IndexBits);
        }
        if (m.Index2Bits > 0)
        {
            for (int i = 0; i < 16; i++)
                indices2[i] = bits.Read(i == 0 ? m.Index2Bits - 1 : m.Index2Bits);
        }

        for (int i = 0; i < 16; i++)
        {
            int subset = m.Subsets switch
            {
                2 => Partitions2[partition * 16 + i],
                3 => Partitions3[partition * 16 + i],
                _ => 0,
            };
            int e0 = subset * 2 * 4;
            int e1 = e0 + 4;

            int colorIndex, colorBits, alphaIndex, alphaBits;
            if (m.Index2Bits == 0)
            {
                colorIndex = alphaIndex = indices[i];
                colorBits = alphaBits = m.IndexBits;
            }
            else if (indexSelection == 0)
            {
                colorIndex = indices[i];
                colorBits = m.IndexBits;
                alphaIndex = indices2[i];
                alphaBits = m.Index2Bits;
            }
            else
            {
                colorIndex = indices2[i];
                colorBits = m.Index2Bits;
                alphaIndex = indices[i];
                alphaBits = m.IndexBits;
            }

            int cw = Weight(colorBits, colorIndex);
            int aw = Weight(alphaBits, alphaIndex);
            int r = Interpolate(endpoints[e0], endpoints[e1], cw);
            int g = Interpolate(endpoints[e0 + 1], endpoints[e1 + 1], cw);
            int b = Interpolate(endpoints[e0 + 2], endpoints[e1 + 2], cw);
            int a = Interpolate(endpoints[e0 + 3], endpoints[e1 + 3], aw);

            switch (rotation)
            {
                case 1: (a, r) = (r, a); break;
                case 2: (a, g) = (g, a); break;
                case 3: (a, b) = (b, a); break;
            }

            int o = i * 4;
            dst[o] = (byte)r;
            dst[o + 1] = (byte)g;
            dst[o + 2] = (byte)b;
            dst[o + 3] = (byte)a;
        }
    }

    private static bool IsAnchor(int subsets, int partition, int i)
    {
        if (i == 0)
            return true;
        return subsets switch
        {
            2 => i == Anchors2[partition],
            3 => i == Anchors3a[partition] || i == Anchors3b[partition],
            _ => false,
        };
    }

    private static int Weight(int bits, int index) => bits switch
    {
        2 => Weights2[index],
        3 => Weights3[index],
        _ => Weights4[index],
    };

    private static int Interpolate(int e0, int e1, int w) => ((64 - w) * e0 + w * e1 + 32) >> 6;

    private ref struct BitReader(ReadOnlySpan<byte> block, int pos)
    {
        private readonly ulong lo = BinaryPrimitives.ReadUInt64LittleEndian(block);
        private readonly ulong hi = BinaryPrimitives.ReadUInt64LittleEndian(block[8..]);
        private int pos = pos;

        public int Read(int count)
        {
            if (count == 0)
                return 0;
            ulong v;
            if (pos >= 64)
                v = hi >> (pos - 64);
            else if (pos + count <= 64)
                v = lo >> pos;
            else
                v = (lo >> pos) | (hi << (64 - pos));
            pos += count;
            return (int)(v & ((1UL << count) - 1));
        }
    }

    private static ReadOnlySpan<byte> Weights2 => [0, 21, 43, 64];
    private static ReadOnlySpan<byte> Weights3 => [0, 9, 18, 27, 37, 46, 55, 64];
    private static ReadOnlySpan<byte> Weights4 => [0, 4, 9, 13, 17, 21, 26, 30, 34, 38, 43, 47, 51, 55, 60, 64];

    internal static ReadOnlySpan<byte> Partitions2 =>
    [
        0,0,1,1, 0,0,1,1, 0,0,1,1, 0,0,1,1,
        0,0,0,1, 0,0,0,1, 0,0,0,1, 0,0,0,1,
        0,1,1,1, 0,1,1,1, 0,1,1,1, 0,1,1,1,
        0,0,0,1, 0,0,1,1, 0,0,1,1, 0,1,1,1,
        0,0,0,0, 0,0,0,1, 0,0,0,1, 0,0,1,1,
        0,0,1,1, 0,1,1,1, 0,1,1,1, 1,1,1,1,
        0,0,0,1, 0,0,1,1, 0,1,1,1, 1,1,1,1,
        0,0,0,0, 0,0,0,1, 0,0,1,1, 0,1,1,1,
        0,0,0,0, 0,0,0,0, 0,0,0,1, 0,0,1,1,
        0,0,1,1, 0,1,1,1, 1,1,1,1, 1,1,1,1,
        0,0,0,0, 0,0,0,1, 0,1,1,1, 1,1,1,1,
        0,0,0,0, 0,0,0,0, 0,0,0,1, 0,1,1,1,
        0,0,0,1, 0,1,1,1, 1,1,1,1, 1,1,1,1,
        0,0,0,0, 0,0,0,0, 1,1,1,1, 1,1,1,1,
        0,0,0,0, 1,1,1,1, 1,1,1,1, 1,1,1,1,
        0,0,0,0, 0,0,0,0, 0,0,0,0, 1,1,1,1,
        0,0,0,0, 1,0,0,0, 1,1,1,0, 1,1,1,1,
        0,1,1,1, 0,0,0,1, 0,0,0,0, 0,0,0,0,
        0,0,0,0, 0,0,0,0, 1,0,0,0, 1,1,1,0,
        0,1,1,1, 0,0,1,1, 0,0,0,1, 0,0,0,0,
        0,0,1,1, 0,0,0,1, 0,0,0,0, 0,0,0,0,
        0,0,0,0, 1,0,0,0, 1,1,0,0, 1,1,1,0,
        0,0,0,0, 0,0,0,0, 1,0,0,0, 1,1,0,0,
        0,1,1,1, 0,0,1,1, 0,0,1,1, 0,0,0,1,
        0,0,1,1, 0,0,0,1, 0,0,0,1, 0,0,0,0,
        0,0,0,0, 1,0,0,0, 1,0,0,0, 1,1,0,0,
        0,1,1,0, 0,1,1,0, 0,1,1,0, 0,1,1,0,
        0,0,1,1, 0,1,1,0, 0,1,1,0, 1,1,0,0,
        0,0,0,1, 0,1,1,1, 1,1,1,0, 1,0,0,0,
        0,0,0,0, 1,1,1,1, 1,1,1,1, 0,0,0,0,
        0,1,1,1, 0,0,0,1, 1,0,0,0, 1,1,1,0,
        0,0,1,1, 1,0,0,1, 1,0,0,1, 1,1,0,0,
        0,1,0,1, 0,1,0,1, 0,1,0,1, 0,1,0,1,
        0,0,0,0, 1,1,1,1, 0,0,0,0, 1,1,1,1,
        0,1,0,1, 1,0,1,0, 0,1,0,1, 1,0,1,0,
        0,0,1,1, 0,0,1,1, 1,1,0,0, 1,1,0,0,
        0,0,1,1, 1,1,0,0, 0,0,1,1, 1,1,0,0,
        0,1,0,1, 0,1,0,1, 1,0,1,0, 1,0,1,0,
        0,1,1,0, 1,0,0,1, 0,1,1,0, 1,0,0,1,
        0,1,0,1, 1,0,1,0, 1,0,1,0, 0,1,0,1,
        0,1,1,1, 0,0,1,1, 1,1,0,0, 1,1,1,0,
        0,0,0,1, 0,0,1,1, 1,1,0,0, 1,0,0,0,
        0,0,1,1, 0,0,1,0, 0,1,0,0, 1,1,0,0,
        0,0,1,1, 1,0,1,1, 1,1,0,1, 1,1,0,0,
        0,1,1,0, 1,0,0,1, 1,0,0,1, 0,1,1,0,
        0,0,1,1, 1,1,0,0, 1,1,0,0, 0,0,1,1,
        0,1,1,0, 0,1,1,0, 1,0,0,1, 1,0,0,1,
        0,0,0,0, 0,1,1,0, 0,1,1,0, 0,0,0,0,
        0,1,0,0, 1,1,1,0, 0,1,0,0, 0,0,0,0,
        0,0,1,0, 0,1,1,1, 0,0,1,0, 0,0,0,0,
        0,0,0,0, 0,0,1,0, 0,1,1,1, 0,0,1,0,
        0,0,0,0, 0,1,0,0, 1,1,1,0, 0,1,0,0,
        0,1,1,0, 1,1,0,0, 1,0,0,1, 0,0,1,1,
        0,0,1,1, 0,1,1,0, 1,1,0,0, 1,0,0,1,
        0,1,1,0, 0,0,1,1, 1,0,0,1, 1,1,0,0,
        0,0,1,1, 1,0,0,1, 1,1,0,0, 0,1,1,0,
        0,1,1,0, 1,1,0,0, 1,1,0,0, 1,0,0,1,
        0,1,1,0, 0,0,1,1, 0,0,1,1, 1,0,0,1,
        0,1,1,1, 1,1,1,0, 1,0,0,0, 0,0,0,1,
        0,0,0,1, 1,0,0,0, 1,1,1,0, 0,1,1,1,
        0,0,0,0, 1,1,1,1, 0,0,1,1, 0,0,1,1,
        0,0,1,1, 0,0,1,1, 1,1,1,1, 0,0,0,0,
        0,0,1,0, 0,0,1,0, 1,1,1,0, 1,1,1,0,
        0,1,0,0, 0,1,0,0, 0,1,1,1, 0,1,1,1,
    ];

    internal static ReadOnlySpan<byte> Partitions3 =>
    [
        0,0,1,1, 0,0,1,1, 0,2,2,1, 2,2,2,2,
        0,0,0,1, 0,0,1,1, 2,2,1,1, 2,2,2,1,
        0,0,0,0, 2,0,0,1, 2,2,1,1, 2,2,1,1,
        0,2,2,2, 0,0,2,2, 0,0,1,1, 0,1,1,1,
        0,0,0,0, 0,0,0,0, 1,1,2,2, 1,1,2,2,
        0,0,1,1, 0,0,1,1, 0,0,2,2, 0,0,2,2,
        0,0,2,2, 0,0,2,2, 1,1,1,1, 1,1,1,1,
        0,0,1,1, 0,0,1,1, 2,2,1,1, 2,2,1,1,
        0,0,0,0, 0,0,0,0, 1,1,1,1, 2,2,2,2,
        0,0,0,0, 1,1,1,1, 1,1,1,1, 2,2,2,2,
        0,0,0,0, 1,1,1,1, 2,2,2,2, 2,2,2,2,
        0,0,1,2, 0,0,1,2, 0,0,1,2, 0,0,1,2,
        0,1,1,2, 0,1,1,2, 0,1,1,2, 0,1,1,2,
        0,1,2,2, 0,1,2,2, 0,1,2,2, 0,1,2,2,
        0,0,1,1, 0,1,1,2, 1,1,2,2, 1,2,2,2,
        0,0,1,1, 2,0,0,1, 2,2,0,0, 2,2,2,0,
        0,0,0,1, 0,0,1,1, 0,1,1,2, 1,1,2,2,
        0,1,1,1, 0,0,1,1, 2,0,0,1, 2,2,0,0,
        0,0,0,0, 1,1,2,2, 1,1,2,2, 1,1,2,2,
        0,0,2,2, 0,0,2,2, 0,0,2,2, 1,1,1,1,
        0,1,1,1, 0,1,1,1, 0,2,2,2, 0,2,2,2,
        0,0,0,1, 0,0,0,1, 2,2,2,1, 2,2,2,1,
        0,0,0,0, 0,0,1,1, 0,1,2,2, 0,1,2,2,
        0,0,0,0, 1,1,0,0, 2,2,1,0, 2,2,1,0,
        0,1,2,2, 0,1,2,2, 0,0,1,1, 0,0,0,0,
        0,0,1,2, 0,0,1,2, 1,1,2,2, 2,2,2,2,
        0,1,1,0, 1,2,2,1, 1,2,2,1, 0,1,1,0,
        0,0,0,0, 0,1,1,0, 1,2,2,1, 1,2,2,1,
        0,0,2,2, 1,1,0,2, 1,1,0,2, 0,0,2,2,
        0,1,1,0, 0,1,1,0, 2,0,0,2, 2,2,2,2,
        0,0,1,1, 0,1,2,2, 0,1,2,2, 0,0,1,1,
        0,0,0,0, 2,0,0,0, 2,2,1,1, 2,2,2,1,
        0,0,0,0, 0,0,0,2, 1,1,2,2, 1,2,2,2,
        0,2,2,2, 0,0,2,2, 0,0,1,2, 0,0,1,1,
        0,0,1,1, 0,0,1,2, 0,0,2,2, 0,2,2,2,
        0,1,2,0, 0,1,2,0, 0,1,2,0, 0,1,2,0,
        0,0,0,0, 1,1,1,1, 2,2,2,2, 0,0,0,0,
        0,1,2,0, 1,2,0,1, 2,0,1,2, 0,1,2,0,
        0,1,2,0, 2,0,1,2, 1,2,0,1, 0,1,2,0,
        0,0,1,1, 2,2,0,0, 1,1,2,2, 0,0,1,1,
        0,0,1,1, 1,1,2,2, 2,2,0,0, 0,0,1,1,
        0,1,0,1, 0,1,0,1, 2,2,2,2, 2,2,2,2,
        0,0,0,0, 0,0,0,0, 2,1,2,1, 2,1,2,1,
        0,0,2,2, 1,1,2,2, 0,0,2,2, 1,1,2,2,
        0,0,2,2, 0,0,1,1, 0,0,2,2, 0,0,1,1,
        0,2,2,0, 1,2,2,1, 0,2,2,0, 1,2,2,1,
        0,1,0,1, 2,2,2,2, 2,2,2,2, 0,1,0,1,
        0,0,0,0, 2,1,2,1, 2,1,2,1, 2,1,2,1,
        0,1,0,1, 0,1,0,1, 0,1,0,1, 2,2,2,2,
        0,2,2,2, 0,1,1,1, 0,2,2,2, 0,1,1,1,
        0,0,0,2, 1,1,1,2, 0,0,0,2, 1,1,1,2,
        0,0,0,0, 2,1,1,2, 2,1,1,2, 2,1,1,2,
        0,2,2,2, 0,1,1,1, 0,1,1,1, 0,2,2,2,
        0,0,0,2, 1,1,1,2, 1,1,1,2, 0,0,0,2,
        0,1,1,0, 0,1,1,0, 0,1,1,0, 2,2,2,2,
        0,0,0,0, 0,0,0,0, 2,1,1,2, 2,1,1,2,
        0,1,1,0, 0,1,1,0, 2,2,2,2, 2,2,2,2,
        0,0,2,2, 0,0,1,1, 0,0,1,1, 0,0,2,2,
        0,0,2,2, 1,1,2,2, 1,1,2,2, 0,0,2,2,
        0,0,0,0, 0,0,0,0, 0,0,0,0, 2,1,1,2,
        0,0,0,2, 0,0,0,1, 0,0,0,2, 0,0,0,1,
        0,2,2,2, 1,2,2,2, 0,2,2,2, 1,2,2,2,
        0,1,0,1, 2,2,2,2, 2,2,2,2, 2,2,2,2,
        0,1,1,1, 2,0,1,1, 2,2,0,1, 2,2,2,0,
    ];

    // Index of the anchor pixel of the second subset, for 2-subset partitions.
    internal static ReadOnlySpan<byte> Anchors2 =>
    [
        15,15,15,15,15,15,15,15, 15,15,15,15,15,15,15,15,
        15, 2, 8, 2, 2, 8, 8,15,  2, 8, 2, 2, 8, 8, 2, 2,
        15,15, 6, 8, 2, 8,15,15,  2, 8, 2, 2, 2,15,15, 6,
         6, 2, 6, 8,15,15, 2, 2, 15,15,15,15,15, 2, 2,15,
    ];

    // Index of the anchor pixel of the second subset, for 3-subset partitions.
    internal static ReadOnlySpan<byte> Anchors3a =>
    [
         3, 3,15,15, 8, 3,15,15,  8, 8, 6, 6, 6, 5, 3, 3,
         3, 3, 8,15, 3, 3, 6,10,  5, 8, 8, 6, 8, 5,15,15,
         8,15, 3, 5, 6,10, 8,15, 15, 3,15, 5,15,15,15,15,
         3,15, 5, 5, 5, 8, 5,10,  5,10, 8,13,15,12, 3, 3,
    ];

    // Index of the anchor pixel of the third subset, for 3-subset partitions.
    internal static ReadOnlySpan<byte> Anchors3b =>
    [
        15, 8, 8, 3,15,15, 3, 8, 15,15,15,15,15,15,15, 8,
        15, 8,15, 3,15, 8,15, 8,  3,15, 6,10,15,15,10, 8,
        15, 3,15,10,10, 8, 9,10,  6,15, 8,15, 3, 6, 6, 8,
        15, 3,15,15,15,15,15,15, 15,15,15,15, 3,15,15, 8,
    ];
}
