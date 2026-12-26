using System.Buffers;
using System.Text;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Intrinsics;
using BenchmarkDotNet.Attributes;

namespace CodeWalker.Core.Benchmarks;

/// <summary>
/// The lowercasing step of JenkIndex.EnsureLower (hashing and the index lookup are left out, since
/// after the first call the lookup short-circuits) against the .NET 11 ToLowerOrdinal APIs.
/// </summary>
[MemoryDiagnoser]
public class LowercaseBenchmarks
{
    [Params("prop_bench_01a", "Prop_Bench_01A", "A_SYNC_1", @"x64\levels\gta5\_citye\downtown_01\dt1_03_build_lod_slod2_Children")]
    public string Input { get; set; } = "";

    /// <summary>What EnsureLower does now: ASCII loop into a stack buffer, then a new string.</summary>
    [Benchmark(Baseline = true)]
    public string EnsureLowerLoop()
    {
        ReadOnlySpan<char> str = Input;
        Span<char> lower = str.Length <= 256 ? stackalloc char[str.Length] : new char[str.Length];
        for (int i = 0; i < str.Length; i++)
        {
            var c = str[i];
            lower[i] = c is >= 'A' and <= 'Z' ? (char)(c | 0x20) : c;
        }
        return new string(lower);
    }

    /// <summary>Span overload into the same stack buffer, then a new string.</summary>
    [Benchmark]
    public string SpanToLowerOrdinal()
    {
        ReadOnlySpan<char> str = Input;
        Span<char> lower = str.Length <= 256 ? stackalloc char[str.Length] : new char[str.Length];
        str.ToLowerOrdinal(lower);
        return new string(lower);
    }

    /// <summary>String overload; can return the input instance when it is already lowercase.</summary>
    [Benchmark]
    public string StringToLowerOrdinal() => Input.ToLowerOrdinal();

    /// <summary>
    /// Vectorized ASCII-only lowercasing, which matches GenHashLower exactly, including finishing by hand
    /// after the first non-ASCII char, where Ascii.ToLower stops.
    /// </summary>
    [Benchmark]
    public string AsciiToLower()
    {
        ReadOnlySpan<char> str = Input;
        Span<char> lower = str.Length <= 256 ? stackalloc char[str.Length] : new char[str.Length];
        if (Ascii.ToLower(str, lower, out var written) != OperationStatus.Done)
        {
            for (int i = written; i < str.Length; i++)
            {
                var c = str[i];
                lower[i] = c is >= 'A' and <= 'Z' ? (char)(c | 0x20) : c;
            }
        }
        return new string(lower);
    }

    /// <summary>Our own vectorized ASCII-only lowercasing (tried for EnsureLower, not worth the code there).</summary>
    [Benchmark]
    public string VectorizedToLower()
    {
        ReadOnlySpan<char> str = Input;
        Span<char> lower = str.Length <= 256 ? stackalloc char[str.Length] : new char[str.Length];
        VectorToLower(str, lower);
        return new string(lower);
    }

    /// <summary>
    /// Lowercases A-Z the same way GenHashLower does, and copies every other char (non-ASCII included)
    /// unchanged. <paramref name="destination"/> may be the same buffer as <paramref name="source"/>.
    /// </summary>
    private static void VectorToLower(ReadOnlySpan<char> source, Span<char> destination)
    {
        if (destination.Length < source.Length)
            throw new ArgumentException("Destination is shorter than source.", nameof(destination));

        ref var src = ref Unsafe.As<char, ushort>(ref MemoryMarshal.GetReference(source));
        ref var dst = ref Unsafe.As<char, ushort>(ref MemoryMarshal.GetReference(destination));
        var length = (nuint)source.Length;

        // The final vector overlaps the one before it rather than falling back to a scalar tail.
        // Lowercasing twice gives the same result, so that also works in place.
        if (Vector256.IsHardwareAccelerated && length >= (nuint)Vector256<ushort>.Count)
        {
            var last = length - (nuint)Vector256<ushort>.Count;
            for (nuint i = 0; i < last; i += (nuint)Vector256<ushort>.Count)
                ToLower(Vector256.LoadUnsafe(ref src, i)).StoreUnsafe(ref dst, i);
            ToLower(Vector256.LoadUnsafe(ref src, last)).StoreUnsafe(ref dst, last);
        }
        else if (Vector128.IsHardwareAccelerated && length >= (nuint)Vector128<ushort>.Count)
        {
            var last = length - (nuint)Vector128<ushort>.Count;
            for (nuint i = 0; i < last; i += (nuint)Vector128<ushort>.Count)
                ToLower(Vector128.LoadUnsafe(ref src, i)).StoreUnsafe(ref dst, i);
            ToLower(Vector128.LoadUnsafe(ref src, last)).StoreUnsafe(ref dst, last);
        }
        else
        {
            for (nuint i = 0; i < length; i++)
            {
                var c = Unsafe.Add(ref src, i);
                Unsafe.Add(ref dst, i) = c is >= 'A' and <= 'Z' ? (ushort)(c | 0x20) : c;
            }
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static Vector256<ushort> ToLower(Vector256<ushort> chars)
    {
        // c - 'A' wraps around for chars below 'A', so one unsigned compare checks both bounds.
        var upper = Vector256.LessThanOrEqual(chars - Vector256.Create((ushort)'A'), Vector256.Create((ushort)('Z' - 'A')));
        return chars | (upper & Vector256.Create((ushort)0x20));
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static Vector128<ushort> ToLower(Vector128<ushort> chars)
    {
        var upper = Vector128.LessThanOrEqual(chars - Vector128.Create((ushort)'A'), Vector128.Create((ushort)('Z' - 'A')));
        return chars | (upper & Vector128.Create((ushort)0x20));
    }
}
