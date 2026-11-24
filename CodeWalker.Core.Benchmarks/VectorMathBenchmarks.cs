using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Configs;
using DxMatrix = SharpDX.Matrix;
using DxVector3 = SharpDX.Vector3;
using NMatrix = System.Numerics.Matrix4x4;
using NVector3 = System.Numerics.Vector3;

namespace CodeWalker.Core.Benchmarks;

/// <summary>
/// SharpDX math vs System.Numerics, and by-value vs ref/in argument passing.
/// Vector3: a min/max pass over vertices, as Bounds.CalculateMinMax does.
/// Matrix: multiplying local transforms by a parent. The NoInlining helpers show the cost of passing
/// a 64-byte struct across a real call, which is where in/ref should matter.
/// Both libraries lay out their types identically, so the System.Numerics cases reinterpret the same arrays.
/// </summary>
[GroupBenchmarksBy(BenchmarkLogicalGroupRule.ByCategory)]
[CategoriesColumn]
public class VectorMathBenchmarks
{
    private const int Count = 4096;

    private DxVector3[] vertices = null!;
    private DxMatrix[] locals = null!;
    private DxMatrix[] results = null!;
    private DxMatrix parent;

    [GlobalSetup]
    public void Setup()
    {
        var random = new Random(42);
        float Next() => (float)(random.NextDouble() * 2000.0 - 1000.0);

        vertices = new DxVector3[Count];
        for (int i = 0; i < Count; i++) vertices[i] = new DxVector3(Next(), Next(), Next());

        DxMatrix RandomTransform() => DxMatrix.Transformation(DxVector3.Zero, SharpDX.Quaternion.Identity, new DxVector3(1.5f),
            DxVector3.Zero, SharpDX.Quaternion.RotationYawPitchRoll(Next(), Next(), Next()), new DxVector3(Next(), Next(), Next()));
        locals = new DxMatrix[Count];
        for (int i = 0; i < Count; i++) locals[i] = RandomTransform();
        results = new DxMatrix[Count];
        parent = RandomTransform();

        // Guard the reinterpretation: both libraries must produce the same product from the same memory.
        var dx = locals[0] * parent;
        var n = Unsafe.BitCast<NMatrix, DxMatrix>(Unsafe.BitCast<DxMatrix, NMatrix>(locals[0]) * Unsafe.BitCast<DxMatrix, NMatrix>(parent));
        if (!dx.Equals(ref n)) throw new InvalidOperationException("SharpDX and System.Numerics matrix products differ.");
    }

    [Benchmark(Baseline = true), BenchmarkCategory("Vector3 min/max")]
    public DxVector3 Vector3_SharpDX_ByValue()
    {
        var min = new DxVector3(float.MaxValue);
        var max = new DxVector3(float.MinValue);
        foreach (var v in vertices)
        {
            min = DxVector3.Min(min, v);
            max = DxVector3.Max(max, v);
        }
        return min + max;
    }

    [Benchmark, BenchmarkCategory("Vector3 min/max")]
    public DxVector3 Vector3_SharpDX_RefOut()
    {
        var min = new DxVector3(float.MaxValue);
        var max = new DxVector3(float.MinValue);
        foreach (ref var v in vertices.AsSpan())
        {
            DxVector3.Min(ref min, ref v, out min);
            DxVector3.Max(ref max, ref v, out max);
        }
        return min + max;
    }

    [Benchmark, BenchmarkCategory("Vector3 min/max")]
    public DxVector3 Vector3_SharpDX_InExtension()
    {
        var min = new DxVector3(float.MaxValue);
        var max = new DxVector3(float.MinValue);
        foreach (ref readonly var v in vertices.AsSpan())
        {
            min = InMin(in min, in v);
            max = InMax(in max, in v);
        }
        return min + max;
    }

    [Benchmark, BenchmarkCategory("Vector3 min/max")]
    public NVector3 Vector3_Numerics()
    {
        var min = new NVector3(float.MaxValue);
        var max = new NVector3(float.MinValue);
        foreach (var v in MemoryMarshal.Cast<DxVector3, NVector3>(vertices))
        {
            min = NVector3.Min(min, v);
            max = NVector3.Max(max, v);
        }
        return min + max;
    }

    [Benchmark(Baseline = true), BenchmarkCategory("Matrix multiply")]
    public void Matrix_SharpDX_ByValue()
    {
        for (int i = 0; i < locals.Length; i++) results[i] = locals[i] * parent;
    }

    [Benchmark, BenchmarkCategory("Matrix multiply")]
    public void Matrix_SharpDX_RefOut()
    {
        for (int i = 0; i < locals.Length; i++) DxMatrix.Multiply(ref locals[i], ref parent, out results[i]);
    }

    [Benchmark, BenchmarkCategory("Matrix multiply")]
    public void Matrix_NoInlineHelper_ByValue()
    {
        for (int i = 0; i < locals.Length; i++) results[i] = MultiplyByValue(locals[i], parent);
    }

    [Benchmark, BenchmarkCategory("Matrix multiply")]
    public void Matrix_NoInlineHelper_In()
    {
        for (int i = 0; i < locals.Length; i++) results[i] = MultiplyIn(in locals[i], in parent);
    }

    [Benchmark, BenchmarkCategory("Matrix multiply")]
    public void Matrix_Numerics()
    {
        var l = MemoryMarshal.Cast<DxMatrix, NMatrix>(locals);
        var r = MemoryMarshal.Cast<DxMatrix, NMatrix>(results);
        var p = Unsafe.BitCast<DxMatrix, NMatrix>(parent);
        for (int i = 0; i < l.Length; i++) r[i] = l[i] * p;
    }

    // The in-parameter Min/Max that CodeWalker.Core had as SharpDX extensions before moving to System.Numerics.
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static DxVector3 InMin(in DxVector3 left, in DxVector3 right) => new(
        left.X < right.X ? left.X : right.X, left.Y < right.Y ? left.Y : right.Y, left.Z < right.Z ? left.Z : right.Z);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static DxVector3 InMax(in DxVector3 left, in DxVector3 right) => new(
        left.X > right.X ? left.X : right.X, left.Y > right.Y ? left.Y : right.Y, left.Z > right.Z ? left.Z : right.Z);

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static DxMatrix MultiplyByValue(DxMatrix a, DxMatrix b)
    {
        DxMatrix.Multiply(ref a, ref b, out var result);
        return result;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static DxMatrix MultiplyIn(in DxMatrix a, in DxMatrix b)
    {
        DxMatrix.Multiply(ref Unsafe.AsRef(in a), ref Unsafe.AsRef(in b), out var result);
        return result;
    }
}
