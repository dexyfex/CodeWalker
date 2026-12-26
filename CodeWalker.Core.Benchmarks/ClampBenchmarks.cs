using System.Numerics;
using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Configs;

namespace CodeWalker.Core.Benchmarks;

/// <summary>
/// Vector3.Clamp (IEEE 754:2019 NaN and signed-zero rules) vs Vector3.ClampNative (bare hardware min/max)
/// vs the per-component comparisons in CollisionMath.Clamp.
/// "Clamp points": clamp every point to one box and sum, so the work is pure throughput.
/// "Box vs sphere": CollisionMath.BoxIntersectsSphere over many spheres, the real caller.
/// Inside: every point lies in the box, so the comparisons always go one way and branches predict perfectly.
/// Mixed: about two thirds of the components fall outside the box at random, so branches predict badly.
/// </summary>
[GroupBenchmarksBy(BenchmarkLogicalGroupRule.ByCategory)]
[CategoriesColumn]
public class ClampBenchmarks
{
    private const int Count = 4096;

    [Params("Inside", "Mixed")]
    public string Data { get; set; } = "Mixed";

    private Vector3[] points = null!;
    private float[] radii = null!;
    private Vector3 boxMin, boxMax;

    [GlobalSetup]
    public void Setup()
    {
        var random = new Random(42);
        boxMin = new Vector3(-100, -100, -100);
        boxMax = new Vector3(100, 100, 100);
        var range = Data == "Inside" ? 100f : 300f;
        float Next() => (float)(random.NextDouble() * 2 - 1) * range;

        points = new Vector3[Count];
        radii = new float[Count];
        for (int i = 0; i < Count; i++)
        {
            points[i] = new Vector3(Next(), Next(), Next());
            radii[i] = (float)random.NextDouble() * 150f;
        }

        // All three must agree on ordinary inputs.
        foreach (var p in points)
        {
            var a = Vector3.Clamp(p, boxMin, boxMax);
            if (a != Vector3.ClampNative(p, boxMin, boxMax) || a != CollisionClamp(in p, in boxMin, in boxMax))
                throw new InvalidOperationException($"Clamp variants disagree for {p}.");
        }
    }

    [Benchmark(Baseline = true), BenchmarkCategory("Clamp points")]
    public Vector3 Points_Clamp()
    {
        var sum = Vector3.Zero;
        var min = boxMin;
        var max = boxMax;
        foreach (var p in points) sum += Vector3.Clamp(p, min, max);
        return sum;
    }

    [Benchmark, BenchmarkCategory("Clamp points")]
    public Vector3 Points_ClampNative()
    {
        var sum = Vector3.Zero;
        var min = boxMin;
        var max = boxMax;
        foreach (var p in points) sum += Vector3.ClampNative(p, min, max);
        return sum;
    }

    [Benchmark, BenchmarkCategory("Clamp points")]
    public Vector3 Points_CollisionMath()
    {
        var sum = Vector3.Zero;
        var min = boxMin;
        var max = boxMax;
        foreach (ref readonly var p in points.AsSpan()) sum += CollisionClamp(in p, in min, in max);
        return sum;
    }

    [Benchmark(Baseline = true), BenchmarkCategory("Box vs sphere")]
    public int Sphere_Clamp()
    {
        int hits = 0;
        for (int i = 0; i < points.Length; i++)
        {
            var c = points[i];
            var r = radii[i];
            if (Vector3.DistanceSquared(c, Vector3.Clamp(c, boxMin, boxMax)) <= r * r) hits++;
        }
        return hits;
    }

    [Benchmark, BenchmarkCategory("Box vs sphere")]
    public int Sphere_ClampNative()
    {
        int hits = 0;
        for (int i = 0; i < points.Length; i++)
        {
            var c = points[i];
            var r = radii[i];
            if (Vector3.DistanceSquared(c, Vector3.ClampNative(c, boxMin, boxMax)) <= r * r) hits++;
        }
        return hits;
    }

    [Benchmark, BenchmarkCategory("Box vs sphere")]
    public int Sphere_CollisionMath()
    {
        int hits = 0;
        for (int i = 0; i < points.Length; i++)
        {
            ref readonly var c = ref points[i];
            var r = radii[i];
            if (Vector3.DistanceSquared(c, CollisionClamp(in c, in boxMin, in boxMax)) <= r * r) hits++;
        }
        return hits;
    }

    // Copy of the private CollisionMath.Clamp, attributes and all (it has none).
    private static Vector3 CollisionClamp(in Vector3 value, in Vector3 min, in Vector3 max)
    {
        var x = value.X > max.X ? max.X : value.X;
        var y = value.Y > max.Y ? max.Y : value.Y;
        var z = value.Z > max.Z ? max.Z : value.Z;
        return new(x < min.X ? min.X : x, y < min.Y ? min.Y : y, z < min.Z ? min.Z : z);
    }
}
