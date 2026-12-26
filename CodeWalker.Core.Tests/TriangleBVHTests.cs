using System.Numerics;
using CodeWalker.GameFiles;
using CodeWalker.Mathematics;

namespace CodeWalker.Core.Tests;

/// <summary>
/// TriangleBVH picks occlude model triangles in the world view. It only speeds up testing every triangle,
/// so the main check is that it hits exactly what a brute force search hits.
/// </summary>
public class TriangleBVHTests
{
    private sealed class Tri : TriangleBVHItem
    {
        public Tri(Vector3 a, Vector3 b, Vector3 c) => (Corner1, Corner2, Corner3) = (a, b, c);
    }

    private static Vector3 RandomVector(Random rnd, float extent)
        => new Vector3(rnd.NextSingle() - 0.5f, rnd.NextSingle() - 0.5f, rnd.NextSingle() - 0.5f) * 2 * extent;

    private static Tri[] RandomTriangles(int count, int seed, Vector3 scale, Vector3 offset)
    {
        var rnd = new Random(seed);
        return Enumerable.Range(0, count).Select(_ =>
        {
            var centre = RandomVector(rnd, 50);
            Vector3 Corner() => (centre + RandomVector(rnd, 8)) * scale + offset;
            return new Tri(Corner(), Corner(), Corner());
        }).ToArray();
    }

    private static (TriangleBVHItem? Hit, float Distance) BruteForce(TriangleBVHItem[] tris, Ray ray, float maxDistance = float.MaxValue)
    {
        TriangleBVHItem? hit = null;
        foreach (var tri in tris)
        {
            if (ray.Intersects(tri.Corner1, tri.Corner2, tri.Corner3, out float d) && (d > 0) && (d < maxDistance))
            {
                maxDistance = d;
                hit = tri;
            }
        }
        return (hit, maxDistance);
    }

    /// <summary>Fires rays at (and past) the triangles, and returns how many hit.</summary>
    private static int AssertMatchesBruteForce(TriangleBVHNode bvh, TriangleBVHItem[] tris, int rays, int seed)
    {
        var rnd = new Random(seed);
        var centre = bvh.Box.Center;
        var radius = bvh.Box.Size.Length();
        var hits = 0;
        for (int i = 0; i < rays; i++)
        {
            // Half aim at a triangle, which is what clicking on one does; the others go anywhere.
            var origin = centre + RandomVector(rnd, radius);
            var target = (i % 2 == 0) ? tris[rnd.Next(tris.Length)].Center : centre + RandomVector(rnd, radius);
            var ray = new Ray(origin, Vector3.Normalize(target - origin));

            var (expected, expectedDistance) = BruteForce(tris, ray);
            var distance = float.MaxValue;
            var actual = bvh.RayIntersect(ref ray, ref distance);

            // Two triangles can be hit at the same distance, on a shared edge. Either one is right.
            Assert.True((expected == null) == (actual == null), $"ray {i} ({ray}): expected {(expected == null ? "a miss" : "a hit")}");
            Assert.Equal(expectedDistance, distance);
            if (expected != null) hits++;
        }
        return hits;
    }

    private static IEnumerable<(TriangleBVHNode Node, int Depth)> Walk(TriangleBVHNode? node, int depth = 0)
        => node == null ? [] : Walk(node.Node1, depth + 1).Concat(Walk(node.Node2, depth + 1)).Prepend((node, depth));

    [Theory]
    [InlineData(1)]
    [InlineData(10)] // The most triangles that stay in a single leaf.
    [InlineData(11)] // The fewest that get split.
    [InlineData(100)]
    [InlineData(2000)]
    public void Hits_the_same_as_brute_force(int count)
    {
        var tris = RandomTriangles(count, count, Vector3.One, Vector3.Zero);
        Assert.True(AssertMatchesBruteForce(new TriangleBVH(tris), tris, 500, 1) > 200);
    }

    [Theory] // Each longest axis splits differently; the offset is a map position, where floats are coarser.
    [InlineData(10, 1, 1)]
    [InlineData(1, 10, 1)]
    [InlineData(1, 1, 10)]
    public void Hits_the_same_as_brute_force_whichever_axis_is_longest(float x, float y, float z)
    {
        var tris = RandomTriangles(500, 3, new Vector3(x, y, z), new Vector3(-1500, 6000, 100));
        var bvh = new TriangleBVH(tris);
        Assert.True(AssertMatchesBruteForce(bvh, tris, 500, 2) > 200);

        var size = bvh.Box.Size;
        var half = bvh.Node1!.Box.Size;
        Assert.Equal((x > 1, y > 1, z > 1), (half.X < size.X, half.Y < size.Y, half.Z < size.Z));
    }

    [Theory] // Occluders are often a flat wall, whose box has no thickness.
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void Hits_flat_axis_aligned_walls(int axis)
    {
        var u = axis == 0 ? Vector3.UnitY : Vector3.UnitX;
        var v = axis == 2 ? Vector3.UnitY : Vector3.UnitZ;
        var normal = axis switch { 0 => Vector3.UnitX, 1 => Vector3.UnitY, _ => Vector3.UnitZ };
        var tris = new List<Tri>();
        for (int i = 0; i < 8; i++)
        for (int j = 0; j < 8; j++)
        {
            var p = u * i + v * j;
            tris.Add(new Tri(p, p + u, p + v));
            tris.Add(new Tri(p + u, p + u + v, p + v));
        }
        var bvh = new TriangleBVH([.. tris]);
        foreach (var tri in tris)
        foreach (var side in new[] { 5f, -5f })
        {
            var ray = new Ray(tri.Center + normal * side, normal * -Math.Sign(side));
            var distance = float.MaxValue;
            Assert.Same(tri, bvh.RayIntersect(ref ray, ref distance));
            Assert.Equal(5f, distance, 1e-4f);
        }
    }

    [Fact]
    public void Returns_the_nearest_of_stacked_triangles()
    {
        var tris = Enumerable.Range(0, 50).Select(z => new Tri(new(-1, -1, z), new(1, -1, z), new(0, 1, z))).ToArray();
        var bvh = new TriangleBVH(tris);

        void AssertHit(float fromZ, float direction, int expected, float expectedDistance)
        {
            var ray = new Ray(new Vector3(0, 0, fromZ), new Vector3(0, 0, direction));
            var distance = float.MaxValue;
            Assert.Same(tris[expected], bvh.RayIntersect(ref ray, ref distance));
            Assert.Equal(expectedDistance, distance, 1e-4f);
        }
        AssertHit(100, -1, 49, 51);
        AssertHit(-10, 1, 0, 10);
        AssertHit(20.25f, 1, 21, 0.75f); // From inside the box; triangles behind the ray don't count.
        AssertHit(20.25f, -1, 20, 0.25f);
    }

    [Fact]
    public void Only_hits_closer_than_the_given_distance()
    {
        var tris = RandomTriangles(200, 5, Vector3.One, Vector3.Zero);
        var bvh = new TriangleBVH(tris);
        var ray = new Ray(new Vector3(0, 0, 200), Vector3.Normalize(tris[0].Center - new Vector3(0, 0, 200)));
        var nearest = BruteForce(tris, ray).Distance;

        var distance = nearest; // Already hit something just as close, such as another occlude model.
        Assert.Null(bvh.RayIntersect(ref ray, ref distance));
        Assert.Equal(nearest, distance);

        distance = nearest + 0.01f;
        Assert.NotNull(bvh.RayIntersect(ref ray, ref distance));
        Assert.Equal(nearest, distance);
    }

    [Fact]
    public void Leaves_hold_every_triangle_that_touches_them()
    {
        var tris = RandomTriangles(1000, 6, Vector3.One, Vector3.Zero);
        var nodes = Walk(new TriangleBVH(tris)).ToList();
        var leaves = nodes.Where(n => n.Node.Node1 == null && n.Node.Node2 == null).ToList();

        Assert.Equal(tris.ToHashSet<TriangleBVHItem>(), leaves.SelectMany(l => l.Node.Triangles!).ToHashSet());
        Assert.All(leaves, l =>
        {
            Assert.True((l.Node.Triangles!.Length <= 10) || (l.Depth == 8), $"leaf at depth {l.Depth} has {l.Node.Triangles.Length} triangles");
            Assert.All(l.Node.Triangles, t => Assert.NotEqual(ContainmentType.Disjoint, t.Box.Contains(l.Node.Box)));
        });
        Assert.All(nodes.Except(leaves), n => Assert.Null(n.Node.Triangles));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(3)]
    public void Depth_limits_the_tree(int depth)
    {
        var tris = RandomTriangles(1000, 7, Vector3.One, Vector3.Zero);
        var bvh = new TriangleBVH(tris, depth);
        Assert.Equal(depth, Walk(bvh).Max(n => n.Depth));
        AssertMatchesBruteForce(bvh, tris, 100, 8);
    }

    [Fact]
    public void Identical_triangles_stop_splitting()
    {
        var tris = Enumerable.Range(0, 100).Select(_ => new Tri(Vector3.Zero, Vector3.UnitX, Vector3.UnitY)).ToArray();
        AssertMatchesBruteForce(new TriangleBVH(tris), tris, 100, 9);
    }

    [Fact]
    public void Box_encloses_all_triangles()
    {
        var bvh = new TriangleBVH([new Tri(new(1, 2, 3), new(4, -5, 6), new(0, 0, 0)), new Tri(new(-7, 8, 9), new(0, 1, 0), new(1, 0, -2))]);
        Assert.Equal(new Vector3(-7, -5, -2), bvh.Box.Minimum);
        Assert.Equal(new Vector3(4, 8, 9), bvh.Box.Maximum);
    }

    [Fact]
    public void Without_triangles_nothing_is_hit()
    {
        foreach (var bvh in new[] { new TriangleBVH(null), new TriangleBVH([]) })
        {
            var ray = new Ray(new Vector3(0, 0, 10), -Vector3.UnitZ);
            var distance = float.MaxValue;
            Assert.Null(bvh.RayIntersect(ref ray, ref distance));
            Assert.Equal(float.MaxValue, distance);
        }
    }

    private static Tri NewTri() => new(new(1, 2, 3), new(4, 2, 3), new(1, 6, 5));

    private static void AssertCorners(Tri tri, Func<Vector3, Vector3> transform)
    {
        var original = NewTri();
        foreach (var (before, after) in new[] { (original.Corner1, tri.Corner1), (original.Corner2, tri.Corner2), (original.Corner3, tri.Corner3) })
        {
            var expected = transform(before);
            Assert.True((expected - after).Length() < 1e-4f, $"expected {expected}, got {after}");
        }
    }

    [Fact]
    public void Setting_center_moves_all_corners()
    {
        var tri = NewTri();
        var offset = new Vector3(10, -20, 30);
        tri.Center += offset;
        AssertCorners(tri, v => v + offset);
    }

    [Fact]
    public void Setting_orientation_replaces_the_previous_one()
    {
        var tri = NewTri();
        var cen = tri.Center;
        var final = Quaternion.CreateFromYawPitchRoll(0.3f, -1.1f, 2f);
        tri.Orientation = Quaternion.CreateFromYawPitchRoll(1f, 0.5f, -0.7f);
        tri.Orientation = final;
        AssertCorners(tri, v => cen + Vector3.Transform(v - cen, final));

        tri.Orientation = Quaternion.Identity;
        AssertCorners(tri, v => v);
    }

    [Fact]
    public void Setting_scale_scales_along_the_rotated_axes()
    {
        var tri = NewTri();
        var cen = tri.Center;
        var rotation = Quaternion.CreateFromYawPitchRoll(0.3f, -1.1f, 2f);
        var scale = new Vector3(2, 3, 0.5f);
        tri.Orientation = rotation;
        tri.Scale = new Vector3(5, 1, 4);
        tri.Scale = scale;
        Assert.Equal(scale, tri.Scale);
        AssertCorners(tri, v => cen + Vector3.Transform((v - cen) * scale, rotation));
    }

    [Fact]
    public void Occlude_model_builds_its_BVH_when_first_picked()
    {
        var model = new YmapOccludeModel(null!, default)
        {
            Vertices = [new(0, 0, 0), new(10, 0, 0), new(10, 10, 0), new(0, 10, 0)],
            Indices = [0, 1, 2, 0, 2, 3],
        };
        var ray = new Ray(new Vector3(2, 8, 5), -Vector3.UnitZ);
        var distance = float.MaxValue;
        var hit = model.RayIntersect(ref ray, ref distance);
        Assert.NotNull(hit);
        Assert.Equal(1, hit.Index);
        Assert.Same(model, hit.Model);
        Assert.Equal(5f, distance, 1e-4f);
    }

    [Fact, Trait("Category", "GameData")]
    public void Hits_the_same_as_brute_force_on_game_occluders()
    {
        var models = 0;
        var hits = 0;
        // Occluders are in a small share of the ymaps, so go through more than the usual sample.
        foreach (var entry in GameData.Require().Sample(GameFormats.Get("ymap"), 1000, 0))
        {
            foreach (var model in RpfFile.GetFile<YmapFile>(entry)?.OccludeModels ?? [])
            {
                if (model.Triangles is not { Length: > 0 }) continue;
                model.BuildBVH();
                hits += AssertMatchesBruteForce(model.BVH!, model.Triangles, 50, models++);
            }
        }
        TestContext.Current.TestOutputHelper?.WriteLine($"{models} occlude models, {hits} hits");
        Assert.True(models > 0, "No occlude models in the sampled ymaps.");
        Assert.True(hits >= models);
    }
}
