using System.Numerics;
using CodeWalker.Core.Utils;
using CodeWalker.Mathematics;

namespace CodeWalker.Core.Tests;

/// <summary>
/// The box, sphere, ray, capsule and cylinder math used for culling, picking and collisions. Expected values
/// are worked out by hand. The random tests check properties that hold for any input.
/// </summary>
public class BoundingMathTests
{
    // Different on each axis, so mixed-up axes give wrong results.
    private static readonly BoundingBox Box = new(new Vector3(-1, -2, -3), new Vector3(1, 2, 3));
    private static readonly BoundingSphere Sphere = new(new Vector3(1, 2, 3), 2f);

    private static Vector3 V(float x, float y, float z) => new(x, y, z);

    private static Vector3 Axis(int axis) => axis switch { 0 => Vector3.UnitX, 1 => Vector3.UnitY, _ => Vector3.UnitZ };

    private static Vector3 Next(Random rnd, float range)
        => new Vector3(rnd.NextSingle() - 0.5f, rnd.NextSingle() - 0.5f, rnd.NextSingle() - 0.5f) * (2f * range);

    private static void AssertClose(Vector3 expected, Vector3 actual, float tolerance = 1e-4f)
        => Assert.True(Vector3.Distance(expected, actual) <= tolerance, $"expected {expected}, got {actual}");

    /// <summary>Each axis, in both directions.</summary>
    public static TheoryData<int, float> Sides => new() { { 0, 1f }, { 0, -1f }, { 1, 1f }, { 1, -1f }, { 2, 1f }, { 2, -1f } };

    // BoundingBox

    [Fact]
    public void Box_dimensions()
    {
        var box = new BoundingBox(V(1, 2, 3), V(2, 5, 9));
        Assert.Equal(1f, box.Width);
        Assert.Equal(3f, box.Height);
        Assert.Equal(6f, box.Depth);
        Assert.Equal(V(1, 3, 6), box.Size);
        Assert.Equal(V(1.5f, 3.5f, 6f), box.Center);
    }

    [Fact]
    public void Box_corners_are_in_SharpDX_order()
    {
        Vector3[] expected =
        [
            V(-1, 2, 3), V(1, 2, 3), V(1, -2, 3), V(-1, -2, 3),
            V(-1, 2, -3), V(1, 2, -3), V(1, -2, -3), V(-1, -2, -3),
        ];
        Assert.Equal(expected, Box.GetCorners());
    }

    [Fact]
    public void Box_from_points_is_the_tightest_box()
    {
        Assert.Equal(new BoundingBox(V(-4, -5, 0), V(1, 2, 6)), BoundingBox.FromPoints([V(1, -5, 3), V(-4, 2, 0), V(0, 0, 6)]));
        Assert.Equal(new BoundingBox(V(-4, -5, -6), V(-4, -5, -6)), BoundingBox.FromPoints([V(-4, -5, -6)]));
        Assert.Equal(Box, BoundingBox.FromPoints(Box.GetCorners()));
    }

    [Fact]
    public void Box_from_no_points_is_inverted_and_merges_as_nothing()
    {
        var empty = BoundingBox.FromPoints([]);
        Assert.Equal(new BoundingBox(new Vector3(float.MaxValue), new Vector3(float.MinValue)), empty);
        Assert.Equal(Box, BoundingBox.Merge(empty, Box));
    }

    [Fact]
    public void Box_from_sphere()
        => Assert.Equal(new BoundingBox(V(-1, 0, 1), V(3, 4, 5)), BoundingBox.FromSphere(Sphere));

    [Fact]
    public void Merge_and_Encapsulate_cover_both_boxes()
    {
        var other = new BoundingBox(V(0, -5, 1), V(4, 0, 2));
        var expected = new BoundingBox(V(-1, -5, -3), V(4, 2, 3));
        Assert.Equal(expected, BoundingBox.Merge(Box, other));
        Assert.Equal(expected, BoundingBox.Merge(other, Box));
        Assert.Equal(expected, Box.Encapsulate(other));
    }

    [Fact]
    public void Expand_and_Radius()
    {
        Assert.Equal(new BoundingBox(V(-1.5f, -2.5f, -3.5f), V(1.5f, 2.5f, 3.5f)), Box.Expand(0.5f));
        Assert.Equal(MathF.Sqrt(14f), Box.Radius(), 5);
    }

    [Fact]
    public void Box_and_sphere_equality()
    {
        var sameBox = new BoundingBox(Box.Minimum, Box.Maximum);
        Assert.True(Box == sameBox);
        Assert.Equal(Box.GetHashCode(), sameBox.GetHashCode());
        Assert.True(Box != new BoundingBox(Box.Minimum, V(1, 2, 4)));
        Assert.True(Box != new BoundingBox(V(-1, -2, -4), Box.Maximum));

        var sameSphere = new BoundingSphere(Sphere.Center, Sphere.Radius);
        Assert.True(Sphere == sameSphere);
        Assert.Equal(Sphere.GetHashCode(), sameSphere.GetHashCode());
        Assert.True(Sphere != new BoundingSphere(Sphere.Center, 3f));
        Assert.True(Sphere != new BoundingSphere(Vector3.Zero, Sphere.Radius));
    }

    [Theory]
    [MemberData(nameof(Sides))]
    public void Box_contains_points_up_to_and_including_its_faces(int axis, float sign)
    {
        var face = Axis(axis) * sign * Box.Maximum[axis];
        Assert.Equal(ContainmentType.Contains, Box.Contains(face * 0.99f));
        Assert.Equal(ContainmentType.Contains, Box.Contains(face));
        Assert.Equal(ContainmentType.Disjoint, Box.Contains(face * 1.01f));
    }

    [Theory]
    [MemberData(nameof(Sides))]
    public void Box_against_box_moved_along_each_axis(int axis, float sign)
    {
        // A cube with half size 0.5, so it's inside until 0.5 before the face and touches until 0.5 past it.
        void Check(float offset, ContainmentType expected)
        {
            var center = Axis(axis) * sign * (Box.Maximum[axis] + offset);
            var cube = new BoundingBox(center - new Vector3(0.5f), center + new Vector3(0.5f));
            Assert.Equal(expected, Box.Contains(cube));
            Assert.Equal(expected, Box.ContainsBox(cube));
            Assert.Equal(expected != ContainmentType.Disjoint, Box.Intersects(cube));
            Assert.Equal(expected != ContainmentType.Disjoint, cube.Intersects(Box));
        }
        Check(-0.75f, ContainmentType.Contains);
        Check(-0.5f, ContainmentType.Contains);
        Check(0f, ContainmentType.Intersects);
        Check(0.5f, ContainmentType.Intersects);
        Check(0.75f, ContainmentType.Disjoint);
    }

    [Fact]
    public void Box_contains_itself_but_not_a_box_around_it()
    {
        Assert.Equal(ContainmentType.Contains, Box.Contains(Box));
        Assert.Equal(ContainmentType.Intersects, Box.Contains(Box.Expand(1f)));
    }

    [Theory]
    [InlineData(0, 0, 0, 0.1f, true)]     // Centre inside, touching no face
    [InlineData(3, 0, 0, 2f, true)]       // Touches a face
    [InlineData(3, 0, 0, 1.99f, false)]
    [InlineData(4, 6, 0, 5f, true)]       // Touches an edge (3-4-5)
    [InlineData(4, 6, 0, 4.99f, false)]
    [InlineData(-2, -4, -5, 3f, true)]    // Touches a corner (1-2-2-3)
    [InlineData(-2, -4, -5, 2.99f, false)]
    public void Box_against_sphere(float x, float y, float z, float radius, bool expected)
    {
        var sphere = new BoundingSphere(V(x, y, z), radius);
        Assert.Equal(expected, Box.Intersects(sphere));
        Assert.Equal(expected, sphere.Intersects(Box));
    }

    [Fact]
    public void Transform_moves_and_scales()
    {
        var box = new BoundingBox(V(0, 0, 0), V(1, 2, 3)).Transform(V(10, 20, 30), Quaternion.Identity, V(2, 3, 4));
        AssertClose(V(10, 20, 30), box.Minimum);
        AssertClose(V(12, 26, 42), box.Maximum);
    }

    [Fact]
    public void Transform_scales_before_rotating()
    {
        // A quarter turn about Z takes +X to +Y and +Y to -X.
        var turn = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathF.PI / 2f);
        var box = new BoundingBox(V(0, 0, 0), V(1, 2, 3)).Transform(Vector3.Zero, turn, V(5, 1, 1));
        AssertClose(V(-2, 0, 0), box.Minimum);
        AssertClose(V(0, 5, 3), box.Maximum);
    }

    [Fact]
    public void Transform_with_a_negative_scale_keeps_min_below_max()
    {
        var box = new BoundingBox(V(1, 0, 0), V(2, 1, 1)).Transform(Matrix4x4.CreateScale(-1f, 1f, 1f));
        AssertClose(V(-2, 0, 0), box.Minimum);
        AssertClose(V(-1, 1, 1), box.Maximum);
    }

    [Fact]
    public void Transform_gives_the_box_around_the_transformed_corners()
    {
        var rnd = new Random(1);
        for (int i = 0; i < 500; i++)
        {
            var min = Next(rnd, 10f);
            var box = new BoundingBox(min, min + Vector3.Abs(Next(rnd, 10f)));
            var matrix = Matrix4x4.CreateScale(Next(rnd, 2f))
                * Matrix4x4.CreateFromYawPitchRoll(rnd.NextSingle() * 6f, rnd.NextSingle() * 6f, rnd.NextSingle() * 6f)
                * Matrix4x4.CreateTranslation(Next(rnd, 50f));

            var expected = BoundingBox.FromPoints([.. box.GetCorners().Select(c => Vector3.Transform(c, matrix))]);
            var actual = box.Transform(matrix);
            AssertClose(expected.Minimum, actual.Minimum, 1e-3f);
            AssertClose(expected.Maximum, actual.Maximum, 1e-3f);
        }
    }

    // BoundingSphere

    [Fact]
    public void Sphere_from_box_goes_through_the_corners()
    {
        var sphere = BoundingSphere.FromBox(new BoundingBox(V(1, 1, 1), V(3, 5, 5)));
        AssertClose(V(2, 3, 3), sphere.Center);
        Assert.Equal(3f, sphere.Radius, 5);
    }

    [Fact]
    public void Sphere_contains_points_up_to_and_including_its_surface()
    {
        Assert.Equal(ContainmentType.Contains, Sphere.Contains(Sphere.Center));
        Assert.Equal(ContainmentType.Contains, Sphere.Contains(V(3, 2, 3)));
        Assert.Equal(ContainmentType.Disjoint, Sphere.Contains(V(3.01f, 2, 3)));
        Assert.Equal(ContainmentType.Disjoint, Sphere.Contains(V(2.5f, 3.5f, 3))); // Inside its box only
    }

    [Theory]
    [InlineData(3.8f, ContainmentType.Contains)]   // Corners are at sqrt(14) = 3.742
    [InlineData(3.7f, ContainmentType.Intersects)]
    [InlineData(0.1f, ContainmentType.Intersects)] // Sphere inside the box
    public void Sphere_contains_box(float radius, ContainmentType expected)
        => Assert.Equal(expected, new BoundingSphere(Vector3.Zero, radius).Contains(Box));

    [Fact]
    public void Sphere_misses_far_box()
        => Assert.Equal(ContainmentType.Disjoint, new BoundingSphere(V(5, 0, 0), 3.9f).Contains(Box));

    [Theory]
    [InlineData(3f, true)] // Touching
    [InlineData(3.01f, false)]
    [InlineData(0f, true)] // One inside the other
    public void Sphere_against_sphere(float distance, bool expected)
    {
        var other = new BoundingSphere(Sphere.Center + Vector3.UnitY * distance, 1f);
        Assert.Equal(expected, Sphere.Intersects(other));
        Assert.Equal(expected, other.Intersects(Sphere));
    }

    /// <summary>One case for each part of the triangle (0,0,0) (4,0,0) (0,4,0) that can be nearest.</summary>
    [Theory]
    [InlineData(-3, -4, 0, 5f)]               // First vertex
    [InlineData(7, -4, 0, 5f)]                // Second vertex
    [InlineData(-4, 7, 0, 5f)]                // Third vertex
    [InlineData(2, -3, 4, 5f)]                // First edge
    [InlineData(-3, 2, 4, 5f)]                // Edge from the first to the third vertex
    [InlineData(4, 4, 0, 2.828427f)]          // Edge from the second to the third vertex
    [InlineData(1, 1, 2, 2f)]                 // Face, from the front
    [InlineData(1, 1, -2, 2f)]                // Face, from the back
    public void Sphere_against_triangle(float x, float y, float z, float distance)
    {
        Vector3 a = V(0, 0, 0), b = V(4, 0, 0), c = V(0, 4, 0);
        var near = new BoundingSphere(V(x, y, z), distance + 0.01f);
        var far = new BoundingSphere(V(x, y, z), distance - 0.01f);
        Assert.True(near.Intersects(a, b, c));
        Assert.True(near.Intersects(a, c, b));
        Assert.False(far.Intersects(a, b, c));
        Assert.False(far.Intersects(a, c, b));
    }

    // Ray

    private static void AssertHit(float expected, bool hit, float distance)
    {
        Assert.True(hit);
        Assert.Equal(expected, distance, 4);
    }

    private static void AssertMiss(bool hit, float distance, float missDistance = 0f)
    {
        Assert.False(hit);
        Assert.Equal(missDistance, distance);
    }

    [Theory]
    [MemberData(nameof(Sides))]
    public void Ray_against_box_from_each_side(int axis, float sign)
    {
        var direction = Axis(axis) * sign;
        var ray = new Ray(direction * -10f, direction);
        var hit = ray.Intersects(Box, out var distance);
        AssertHit(10f - Box.Maximum[axis], hit, distance);
        AssertHit(distance, Box.Intersects(ray, out var boxDistance), boxDistance);

        // Pointing away
        AssertMiss(new Ray(direction * -10f, -direction).Intersects(Box, out distance), distance);

        // Parallel, on the face and just past it
        var side = (axis + 1) % 3;
        Assert.True(new Ray(ray.Position + Axis(side) * Box.Maximum[side], direction).Intersects(Box));
        AssertMiss(new Ray(ray.Position + Axis(side) * (Box.Maximum[side] + 0.01f), direction).Intersects(Box, out distance), distance);
    }

    [Fact]
    public void Ray_from_inside_box_or_sphere_hits_at_zero()
    {
        AssertHit(0f, new Ray(V(0.5f, 1, 2), Vector3.UnitX).Intersects(Box, out var distance), distance);
        AssertHit(0f, new Ray(V(1.5f, 2, 3), Vector3.UnitX).Intersects(Sphere, out distance), distance);
    }

    [Fact]
    public void Ray_passing_diagonally_beside_a_box_misses()
        => AssertMiss(new Ray(V(-5, 0, 0), Vector3.Normalize(V(1, 1, 0))).Intersects(Box, out var distance), distance);

    [Fact]
    public void Ray_aimed_into_a_box_hits_its_surface()
    {
        var rnd = new Random(2);
        for (int i = 0; i < 1000; i++)
        {
            var target = Next(rnd, 1f) * Box.Maximum;
            var start = target + Vector3.Normalize(Next(rnd, 1f)) * 20f;
            var ray = new Ray(start, Vector3.Normalize(target - start));
            Assert.True(ray.Intersects(Box, out var distance));

            // On the surface, one coordinate is at its limit and the rest are within theirs.
            var scaled = Vector3.Abs(ray.Position + ray.Direction * distance) / Box.Maximum;
            Assert.Equal(1f, Math.Max(scaled.X, Math.Max(scaled.Y, scaled.Z)), 1e-4f);
            Assert.InRange(distance, 0f, 20.001f);
        }
    }

    [Fact]
    public void Ray_against_sphere()
    {
        AssertHit(8f, new Ray(V(-9, 2, 3), Vector3.UnitX).Intersects(Sphere, out var distance), distance);
        AssertHit(8f, Sphere.Intersects(new Ray(V(-9, 2, 3), Vector3.UnitX), out distance), distance);
        // 1.2 off centre, so it enters 1.6 before the middle.
        AssertHit(8.4f, new Ray(V(-9, 3.2f, 3), Vector3.UnitX).Intersects(Sphere, out distance), distance);
        AssertMiss(new Ray(V(-9, 4.01f, 3), Vector3.UnitX).Intersects(Sphere, out distance), distance);
        AssertMiss(new Ray(V(-9, 2, 3), -Vector3.UnitX).Intersects(Sphere, out distance), distance);
    }

    [Fact]
    public void Ray_against_plane()
    {
        var plane = new Plane(Vector3.UnitZ, -5f); // z = 5
        var ray = new Ray(V(1, 2, 1), Vector3.Normalize(V(3, 0, 4)));
        AssertHit(5f, ray.Intersects(plane, out float distance), distance);
        Assert.True(ray.Intersects(plane, out Vector3 point));
        AssertClose(V(4, 2, 5), point);

        AssertMiss(new Ray(V(1, 2, 1), Vector3.UnitX).Intersects(plane, out distance), distance);  // Parallel
        AssertMiss(new Ray(V(1, 2, 1), -Vector3.UnitZ).Intersects(plane, out distance), distance); // Behind
        Assert.False(new Ray(V(1, 2, 1), -Vector3.UnitZ).Intersects(plane, out point));
        Assert.Equal(Vector3.Zero, point);
    }

    [Theory]
    [InlineData(1, 1, true)]
    [InlineData(-0.01f, 1, false)]   // Past each edge
    [InlineData(1, -0.01f, false)]
    [InlineData(2.01f, 2, false)]
    public void Ray_against_triangle(float x, float y, bool expected)
    {
        Vector3 a = V(0, 0, 0), b = V(4, 0, 0), c = V(0, 4, 0);
        foreach (var side in new[] { 1f, -1f }) // Both faces count
        {
            var hit = new Ray(V(x, y, 3 * side), V(0, 0, -side)).Intersects(a, b, c, out var distance);
            if (expected) AssertHit(3f, hit, distance);
            else AssertMiss(hit, distance);

            AssertMiss(new Ray(V(x, y, 3 * side), V(0, 0, side)).Intersects(a, b, c, out distance), distance); // Behind
        }
        AssertMiss(new Ray(V(-1, 1, 0), Vector3.UnitX).Intersects(a, b, c, out var parallel), parallel);
    }

    // Capsule and cylinder: from (0,-2,0) to (0,2,0) with radius 1, so the capsule reaches y = ±3.

    private static BoundingCapsule Capsule => new() { PointA = V(0, -2, 0), PointB = V(0, 2, 0), Radius = 1f };
    private static BoundingCylinder Cylinder => new() { PointA = V(0, -2, 0), PointB = V(0, 2, 0), Radius = 1f };

    [Theory]
    [InlineData(0f, 0f, 9f)]
    [InlineData(1.9f, 0.6f, 9.2f)] // Body, off centre
    [InlineData(2.6f, 0f, 9.2f)]   // Cap at B
    [InlineData(-2.6f, 0f, 9.2f)]  // Cap at A
    public void Ray_against_capsule(float y, float z, float expected)
    {
        var capsule = Capsule;
        AssertHit(expected, new Ray(V(-10, y, z), Vector3.UnitX).Intersects(ref capsule, out var distance), distance);
    }

    [Theory]
    [InlineData(0f, 1.01f)]
    [InlineData(3.01f, 0f)]
    [InlineData(-3.01f, 0f)]
    [InlineData(2.8f, 0.8f)] // Past the rounded corner
    public void Ray_misses_capsule(float y, float z)
    {
        var capsule = Capsule;
        AssertMiss(new Ray(V(-10, y, z), Vector3.UnitX).Intersects(ref capsule, out var distance), distance, -1f);
    }

    [Fact]
    public void Capsule_normal_points_away_from_its_segment()
    {
        var capsule = Capsule;
        Vector3 body = V(0, 1, -1), capA = V(0.6f, -2.8f, 0), capB = V(0, 3, 0);
        AssertClose(V(0, 0, -1), capsule.Normal(ref body));
        AssertClose(V(0.6f, -0.8f, 0), capsule.Normal(ref capA));
        AssertClose(V(0, 1, 0), capsule.Normal(ref capB));
    }

    [Theory]
    [InlineData(1.5f, 1, 0, 1, 0, 0)]    // Body
    [InlineData(0, 3.5f, 0, 0, 1, 0)]    // Cap at B
    [InlineData(0, -3.5f, 0, 0, -1, 0)]  // Cap at A
    public void Sphere_against_capsule(float x, float y, float z, float nx, float ny, float nz)
    {
        // The capsule's segment is 1.5 away each time, so the radii have to add up to at least that.
        var capsule = Capsule;
        Assert.True(new BoundingSphere(V(x, y, z), 0.5f).Intersects(ref capsule, out var normal));
        AssertClose(V(nx, ny, nz), normal);
        Assert.False(new BoundingSphere(V(x, y, z), 0.49f).Intersects(ref capsule, out _));
    }

    [Fact]
    public void Ray_against_cylinder_body()
    {
        var cylinder = Cylinder;
        AssertHit(9f, new Ray(V(-10, 1.9f, 0), Vector3.UnitX).Intersects(ref cylinder, out var distance, out var normal), distance);
        AssertClose(V(-1, 0, 0), normal);
        AssertHit(9.2f, new Ray(V(-10, 0, 0.6f), Vector3.UnitX).Intersects(ref cylinder, out distance, out normal), distance);
        AssertClose(V(-0.8f, 0, 0.6f), normal);
    }

    [Theory]
    [InlineData(1f)]
    [InlineData(-1f)]
    public void Ray_against_cylinder_cap(float side)
    {
        // Goes 3 across and 4 along, to reach the middle of the cap after 5.
        var cylinder = Cylinder;
        var ray = new Ray(V(-3, 6 * side, 0), V(0.6f, -0.8f * side, 0));
        AssertHit(5f, ray.Intersects(ref cylinder, out var distance, out var normal), distance);
        AssertClose(V(0, side, 0), normal);
    }

    [Theory]
    [InlineData(0f, 1.01f)]
    [InlineData(2.01f, 0f)]
    [InlineData(-2.01f, 0f)]
    public void Ray_misses_cylinder(float y, float z)
    {
        var cylinder = Cylinder;
        AssertMiss(new Ray(V(-10, y, z), Vector3.UnitX).Intersects(ref cylinder, out var distance, out _), distance, -1f);
    }

    [Theory]
    [InlineData(1f)]
    [InlineData(-1f)]
    public void Ray_along_the_axis_hits_the_near_end_of_a_capsule(float side)
    {
        var capsule = Capsule;
        AssertHit(7f, new Ray(V(0, 10 * side, 0), V(0, -side, 0)).Intersects(ref capsule, out var distance), distance);
    }

    [Theory]
    [InlineData(1f, 0f)]
    [InlineData(-1f, 0f)]
    [InlineData(1f, 0.5f)]
    [InlineData(-1f, 0.5f)]
    public void Ray_along_the_axis_hits_the_near_end_of_a_cylinder(float side, float x)
    {
        var cylinder = Cylinder;
        AssertHit(8f, new Ray(V(x, 10 * side, 0), V(0, -side, 0)).Intersects(ref cylinder, out var distance, out var normal), distance);
        AssertClose(V(0, side, 0), normal);
    }

    [Fact]
    public void Ray_pointing_away_misses_capsule_and_cylinder()
    {
        var capsule = Capsule;
        var cylinder = Cylinder;
        var ray = new Ray(V(-10, 0, 0), -Vector3.UnitX);
        Assert.Multiple(
            () => Assert.False(ray.Intersects(ref capsule, out _), "capsule"),
            () => Assert.False(ray.Intersects(ref cylinder, out _, out _), "cylinder"));
    }

    [Fact]
    public void Ray_from_inside_capsule_or_cylinder_hits_at_zero()
    {
        var capsule = Capsule;
        var cylinder = Cylinder;
        foreach (var direction in new[] { Vector3.UnitX, Vector3.UnitY, -Vector3.UnitY, Vector3.Normalize(V(1, 2, 3)) })
        {
            var ray = new Ray(V(0.5f, 1, 0), direction);
            AssertHit(0f, ray.Intersects(ref capsule, out var distance), distance);
            AssertHit(0f, ray.Intersects(ref cylinder, out distance, out _), distance);
        }
    }

    [Fact]
    public void Ray_parallel_to_the_axis_but_outside_the_radius_misses()
    {
        var capsule = Capsule;
        var cylinder = Cylinder;
        foreach (var y in new[] { -10f, 0f, 10f })
        foreach (var direction in new[] { Vector3.UnitY, -Vector3.UnitY })
        {
            var ray = new Ray(V(1.01f, y, 0), direction);
            AssertMiss(ray.Intersects(ref capsule, out var distance), distance, -1f);
            AssertMiss(ray.Intersects(ref cylinder, out distance, out _), distance, -1f);
        }
    }

    [Fact]
    public void Ray_against_a_capsule_without_length_is_a_sphere_test()
    {
        var capsule = new BoundingCapsule { PointA = Sphere.Center, PointB = Sphere.Center, Radius = Sphere.Radius };
        AssertHit(8f, new Ray(V(-9, 2, 3), Vector3.UnitX).Intersects(ref capsule, out var distance), distance);
        AssertMiss(new Ray(V(-9, 2, 3), -Vector3.UnitX).Intersects(ref capsule, out distance), distance, -1f);
    }

    /// <summary>Compares against stepping along the ray by the distance to the shape, for rays in all directions.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Random_rays_against_capsule_and_cylinder_match_ray_marching(bool isCylinder)
    {
        var rnd = new Random(3);
        int hits = 0, misses = 0;
        for (int i = 0; i < 5000; i++)
        {
            Vector3 a = Next(rnd, 5f), b = a + Next(rnd, 5f);
            var radius = 0.5f + rnd.NextSingle() * 2f;
            var capsule = new BoundingCapsule { PointA = a, PointB = b, Radius = radius };
            var cylinder = new BoundingCylinder { PointA = a, PointB = b, Radius = radius };
            var axis = Vector3.Normalize(b - a);
            var direction = (i % 4) switch { 0 => axis, 1 => -axis, _ => Vector3.Normalize(Next(rnd, 1f)) };
            var ray = new Ray(a + Next(rnd, 2.5f) - direction * rnd.NextSingle() * 10f, direction);

            float DistanceTo(Vector3 p)
            {
                if (!isCylinder) return LineMath.PointSegmentDistance(ref p, ref a, ref b) - radius;
                var along = Vector3.Dot(p - a, axis);
                var outward = Vector3.Distance(p, a + axis * along) - radius;
                var past = Math.Max(-along, along - Vector3.Distance(a, b));
                return Math.Min(Math.Max(outward, past), 0f)
                    + new Vector2(Math.Max(outward, 0f), Math.Max(past, 0f)).Length();
            }

            float marched = 0f, nearest = float.MaxValue;
            var expected = false;
            while (marched < 60f)
            {
                var d = DistanceTo(ray.Position + direction * marched);
                nearest = Math.Min(nearest, d);
                if (d < 1e-4f) { expected = true; break; }
                marched += Math.Max(d, 1e-4f);
            }
            if (!expected && nearest < 0.01f) continue; // Too close to call

            var hit = isCylinder ? ray.Intersects(ref cylinder, out var distance, out _) : ray.Intersects(ref capsule, out distance);
            if (hit != expected)
            {
                // Marching also stops at rays that graze the surface without entering.
                var grazes = expected && Enumerable.Range(0, 200).All(s => DistanceTo(ray.Position + direction * (marched + s * 0.01f)) > -1e-3f);
                Assert.True(grazes, $"case {i}: expected {expected} at {marched}, got {hit} at {distance}");
                continue;
            }
            if (hit)
            {
                hits++;
                Assert.True(distance >= 0f, $"case {i}: distance {distance}");
                Assert.True(Math.Abs(DistanceTo(ray.Position + direction * distance)) < 2e-3f || distance == 0f, $"case {i}: not on the surface");
                Assert.True(distance >= marched - 2e-3f && distance <= marched + 0.05f, $"case {i}: expected {marched}, got {distance}");
            }
            else misses++;
        }
        Assert.True(hits > 1000 && misses > 1000, $"{hits} hits, {misses} misses");
    }
}
