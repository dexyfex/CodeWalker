using System.Numerics;
using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Configs;
using CodeWalker.Mathematics;

namespace CodeWalker.Core.Benchmarks;

/// <summary>
/// The box tests in CollisionMath: the scalar SharpDX-style comparisons they started as ("Scalar", copied here)
/// vs whatever CollisionMath does now ("Current", called through the public BoundingBox methods).
/// Each case tests 4096 boxes, points or spheres against one query box, as culling does.
/// Mixed: about half hit, with misses on any axis, so branches predict badly.
/// MostlyMiss: items are spread far wider than the query box, so most tests fail on the first axis,
/// which is the case where the scalar code's early exits help most.
/// </summary>
[GroupBenchmarksBy(BenchmarkLogicalGroupRule.ByCategory)]
[CategoriesColumn]
public class BoxTestBenchmarks
{
    private const int Count = 4096;

    [Params("Mixed", "MostlyMiss")]
    public string Data { get; set; } = "Mixed";

    private BoundingBox query;
    private BoundingBox[] boxes = null!;
    private Vector3[] points = null!;
    private BoundingSphere[] spheres = null!;

    [GlobalSetup]
    public void Setup()
    {
        var random = new Random(42);
        query = new BoundingBox(new Vector3(-100), new Vector3(100));
        var range = Data == "Mixed" ? 180f : 1500f;
        float Next() => (float)(random.NextDouble() * 2 - 1) * range;
        float Size() => (float)random.NextDouble() * 60f;

        boxes = new BoundingBox[Count];
        points = new Vector3[Count];
        spheres = new BoundingSphere[Count];
        for (int i = 0; i < Count; i++)
        {
            var min = new Vector3(Next(), Next(), Next());
            boxes[i] = new BoundingBox(min, min + new Vector3(Size(), Size(), Size()));
            points[i] = new Vector3(Next(), Next(), Next());
            spheres[i] = new BoundingSphere(new Vector3(Next(), Next(), Next()), Size());
        }

        for (int i = 0; i < Count; i++)
        {
            if (ScalarContainsPoint(in query, in points[i]) != query.Contains(points[i])
                || ScalarContainsBox(in query, in boxes[i]) != query.Contains(boxes[i])
                || ScalarIntersectsBox(in query, in boxes[i]) != query.Intersects(boxes[i])
                || ScalarIntersectsSphere(in query, in spheres[i]) != query.Intersects(spheres[i]))
                throw new InvalidOperationException($"Scalar and current results differ at {i}.");
        }
    }

    [Benchmark(Baseline = true), BenchmarkCategory("ContainsPoint")]
    public int ContainsPoint_Scalar()
    {
        int n = 0;
        foreach (ref readonly var p in points.AsSpan()) n += (int)ScalarContainsPoint(in query, in p);
        return n;
    }

    [Benchmark, BenchmarkCategory("ContainsPoint")]
    public int ContainsPoint_Current()
    {
        int n = 0;
        foreach (ref readonly var p in points.AsSpan()) n += (int)query.Contains(in p);
        return n;
    }

    [Benchmark, BenchmarkCategory("ContainsPoint")]
    public int ContainsPoint_VectorNoShortCircuit()
    {
        int n = 0;
        var min = query.Minimum;
        var max = query.Maximum;
        foreach (ref readonly var p in points.AsSpan()) n += Vector3.LessThanOrEqualAll(min, p) & Vector3.LessThanOrEqualAll(p, max) ? 1 : 0;
        return n;
    }

    [Benchmark(Baseline = true), BenchmarkCategory("IntersectsBox")]
    public int IntersectsBox_Scalar()
    {
        int n = 0;
        foreach (ref readonly var b in boxes.AsSpan()) n += ScalarIntersectsBox(in query, in b) ? 1 : 0;
        return n;
    }

    [Benchmark, BenchmarkCategory("IntersectsBox")]
    public int IntersectsBox_Current()
    {
        int n = 0;
        foreach (ref readonly var b in boxes.AsSpan()) n += query.Intersects(in b) ? 1 : 0;
        return n;
    }

    [Benchmark, BenchmarkCategory("IntersectsBox")]
    public int IntersectsBox_VectorNoShortCircuit()
    {
        int n = 0;
        var min = query.Minimum;
        var max = query.Maximum;
        foreach (ref readonly var b in boxes.AsSpan()) n += !(Vector3.GreaterThanAny(min, b.Maximum) | Vector3.GreaterThanAny(b.Minimum, max)) ? 1 : 0;
        return n;
    }

    [Benchmark(Baseline = true), BenchmarkCategory("ContainsBox")]
    public int ContainsBox_Scalar()
    {
        int n = 0;
        foreach (ref readonly var b in boxes.AsSpan()) n += (int)ScalarContainsBox(in query, in b);
        return n;
    }

    [Benchmark, BenchmarkCategory("ContainsBox")]
    public int ContainsBox_Current()
    {
        int n = 0;
        foreach (ref readonly var b in boxes.AsSpan()) n += (int)query.Contains(in b);
        return n;
    }

    [Benchmark(Baseline = true), BenchmarkCategory("IntersectsSphere")]
    public int IntersectsSphere_Scalar()
    {
        int n = 0;
        foreach (ref readonly var s in spheres.AsSpan()) n += ScalarIntersectsSphere(in query, in s) ? 1 : 0;
        return n;
    }

    [Benchmark, BenchmarkCategory("IntersectsSphere")]
    public int IntersectsSphere_Current()
    {
        int n = 0;
        foreach (ref readonly var s in spheres.AsSpan()) n += query.Intersects(in s) ? 1 : 0;
        return n;
    }

    // The scalar versions, as CollisionMath had them.

    private static ContainmentType ScalarContainsPoint(in BoundingBox box, in Vector3 point)
    {
        if (box.Minimum.X <= point.X && box.Maximum.X >= point.X &&
            box.Minimum.Y <= point.Y && box.Maximum.Y >= point.Y &&
            box.Minimum.Z <= point.Z && box.Maximum.Z >= point.Z)
        {
            return ContainmentType.Contains;
        }
        return ContainmentType.Disjoint;
    }

    private static ContainmentType ScalarContainsBox(in BoundingBox box1, in BoundingBox box2)
    {
        if (box1.Maximum.X < box2.Minimum.X || box1.Minimum.X > box2.Maximum.X) return ContainmentType.Disjoint;
        if (box1.Maximum.Y < box2.Minimum.Y || box1.Minimum.Y > box2.Maximum.Y) return ContainmentType.Disjoint;
        if (box1.Maximum.Z < box2.Minimum.Z || box1.Minimum.Z > box2.Maximum.Z) return ContainmentType.Disjoint;

        if (box1.Minimum.X <= box2.Minimum.X && box2.Maximum.X <= box1.Maximum.X &&
            box1.Minimum.Y <= box2.Minimum.Y && box2.Maximum.Y <= box1.Maximum.Y &&
            box1.Minimum.Z <= box2.Minimum.Z && box2.Maximum.Z <= box1.Maximum.Z)
        {
            return ContainmentType.Contains;
        }
        return ContainmentType.Intersects;
    }

    private static bool ScalarIntersectsBox(in BoundingBox box1, in BoundingBox box2)
    {
        if (box1.Minimum.X > box2.Maximum.X || box2.Minimum.X > box1.Maximum.X) return false;
        if (box1.Minimum.Y > box2.Maximum.Y || box2.Minimum.Y > box1.Maximum.Y) return false;
        if (box1.Minimum.Z > box2.Maximum.Z || box2.Minimum.Z > box1.Maximum.Z) return false;
        return true;
    }

    private static bool ScalarIntersectsSphere(in BoundingBox box, in BoundingSphere sphere)
    {
        var closest = ScalarClamp(in sphere.Center, in box.Minimum, in box.Maximum);
        return Vector3.DistanceSquared(sphere.Center, closest) <= sphere.Radius * sphere.Radius;
    }

    private static Vector3 ScalarClamp(in Vector3 value, in Vector3 min, in Vector3 max)
    {
        var x = value.X > max.X ? max.X : value.X;
        var y = value.Y > max.Y ? max.Y : value.Y;
        var z = value.Z > max.Z ? max.Z : value.Z;
        return new(x < min.X ? min.X : x, y < min.Y ? min.Y : y, z < min.Z ? min.Z : z);
    }
}
