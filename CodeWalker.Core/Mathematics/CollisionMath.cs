using System;
using System.Numerics;
using System.Runtime.CompilerServices;

namespace CodeWalker.Mathematics;

/// <summary>
/// The intersection tests behind BoundingBox, BoundingSphere and Ray, following SharpDX.Collision so that
/// results (including its 1e-6 tolerances) don't change when code moves off SharpDX.
/// </summary>
internal static class CollisionMath
{
    private const float ZeroTolerance = 1e-6f;

    private static bool IsZero(float value) => Math.Abs(value) < ZeroTolerance;

    // SharpDX's Min/Max: a plain comparison that returns the right value on ties, NaN, and +0/-0.
    // System.Numerics' Vector3.Min/Max order -0 below +0 and propagate NaN.
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Vector3 Min(in Vector3 left, in Vector3 right) => Vector3.MinNative(left, right);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Vector3 Max(in Vector3 left, in Vector3 right) => Vector3.MaxNative(left, right);

    // Hardware min/max. Unlike the scalar comparisons it replaced, an inverted box (min > max) clamps to max,
    // and a NaN bound gives NaN rather than being skipped; neither comes from valid data.
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static Vector3 Clamp(in Vector3 value, in Vector3 min, in Vector3 max)
        => Vector3.ClampNative(value, min, max);

    // The box tests stay scalar: whole-vector compares (Vector3.LessThanOrEqualAll and friends) benchmarked
    // no faster, and slower when most tests miss, because each Vector3 load takes three instructions and the
    // scalar code usually exits after the first axis.
    public static ContainmentType BoxContainsPoint(in BoundingBox box, in Vector3 point)
    {
        if (box.Minimum.X <= point.X && box.Maximum.X >= point.X &&
            box.Minimum.Y <= point.Y && box.Maximum.Y >= point.Y &&
            box.Minimum.Z <= point.Z && box.Maximum.Z >= point.Z)
        {
            return ContainmentType.Contains;
        }
        return ContainmentType.Disjoint;
    }

    public static ContainmentType BoxContainsBox(in BoundingBox box1, in BoundingBox box2)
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

    public static bool BoxIntersectsBox(in BoundingBox box1, in BoundingBox box2)
    {
        if (box1.Minimum.X > box2.Maximum.X || box2.Minimum.X > box1.Maximum.X) return false;
        if (box1.Minimum.Y > box2.Maximum.Y || box2.Minimum.Y > box1.Maximum.Y) return false;
        if (box1.Minimum.Z > box2.Maximum.Z || box2.Minimum.Z > box1.Maximum.Z) return false;
        return true;
    }

    public static bool BoxIntersectsSphere(in BoundingBox box, in BoundingSphere sphere)
    {
        var closest = Clamp(in sphere.Center, in box.Minimum, in box.Maximum);
        return Vector3.DistanceSquared(sphere.Center, closest) <= sphere.Radius * sphere.Radius;
    }

    public static bool SphereIntersectsSphere(in BoundingSphere sphere1, in BoundingSphere sphere2)
    {
        var radiusSum = sphere1.Radius + sphere2.Radius;
        return Vector3.DistanceSquared(sphere1.Center, sphere2.Center) <= radiusSum * radiusSum;
    }

    public static ContainmentType SphereContainsPoint(in BoundingSphere sphere, in Vector3 point)
    {
        return Vector3.DistanceSquared(point, sphere.Center) <= sphere.Radius * sphere.Radius
            ? ContainmentType.Contains
            : ContainmentType.Disjoint;
    }

    public static ContainmentType SphereContainsBox(in BoundingSphere sphere, in BoundingBox box)
    {
        if (!BoxIntersectsSphere(in box, in sphere)) return ContainmentType.Disjoint;

        var radiusSquared = sphere.Radius * sphere.Radius;
        Span<Vector3> corners = stackalloc Vector3[8];
        box.GetCorners(corners);
        foreach (ref readonly var corner in corners)
        {
            if ((sphere.Center - corner).LengthSquared() > radiusSquared) return ContainmentType.Intersects;
        }
        return ContainmentType.Contains;
    }

    public static bool SphereIntersectsTriangle(in BoundingSphere sphere, in Vector3 vertex1, in Vector3 vertex2, in Vector3 vertex3)
    {
        var point = ClosestPointPointTriangle(in sphere.Center, in vertex1, in vertex2, in vertex3);
        var v = point - sphere.Center;
        return Vector3.Dot(v, v) <= sphere.Radius * sphere.Radius;
    }

    /// <summary>Real-Time Collision Detection (Ericson), 5.1.5.</summary>
    private static Vector3 ClosestPointPointTriangle(in Vector3 point, in Vector3 vertex1, in Vector3 vertex2, in Vector3 vertex3)
    {
        var ab = vertex2 - vertex1;
        var ac = vertex3 - vertex1;
        var ap = point - vertex1;
        var d1 = Vector3.Dot(ab, ap);
        var d2 = Vector3.Dot(ac, ap);
        if (d1 <= 0f && d2 <= 0f) return vertex1;

        var bp = point - vertex2;
        var d3 = Vector3.Dot(ab, bp);
        var d4 = Vector3.Dot(ac, bp);
        if (d3 >= 0f && d4 <= d3) return vertex2;

        var vc = (d1 * d4) - (d3 * d2);
        if (vc <= 0f && d1 >= 0f && d3 <= 0f)
        {
            var v = d1 / (d1 - d3);
            return vertex1 + (v * ab);
        }

        var cp = point - vertex3;
        var d5 = Vector3.Dot(ab, cp);
        var d6 = Vector3.Dot(ac, cp);
        if (d6 >= 0f && d5 <= d6) return vertex3;

        var vb = (d5 * d2) - (d1 * d6);
        if (vb <= 0f && d2 >= 0f && d6 <= 0f)
        {
            var w = d2 / (d2 - d6);
            return vertex1 + (w * ac);
        }

        var va = (d3 * d6) - (d5 * d4);
        if (va <= 0f && (d4 - d3) >= 0f && (d5 - d6) >= 0f)
        {
            var w = (d4 - d3) / ((d4 - d3) + (d5 - d6));
            return vertex2 + (w * (vertex3 - vertex2));
        }

        var denom = 1f / (va + vb + vc);
        var v2 = vb * denom;
        var w2 = vc * denom;
        return vertex1 + (ab * v2) + (ac * w2);
    }

    /// <summary>Slab test. The distance is to the entry point, or 0 when the ray starts inside the box.</summary>
    public static bool RayIntersectsBox(in Ray ray, in BoundingBox box, out float distance)
    {
        distance = 0f;
        var tmax = float.MaxValue;
        return Slab(ray.Position.X, ray.Direction.X, box.Minimum.X, box.Maximum.X, ref distance, ref tmax)
            && Slab(ray.Position.Y, ray.Direction.Y, box.Minimum.Y, box.Maximum.Y, ref distance, ref tmax)
            && Slab(ray.Position.Z, ray.Direction.Z, box.Minimum.Z, box.Maximum.Z, ref distance, ref tmax);

        static bool Slab(float position, float direction, float min, float max, ref float tmin, ref float tmax)
        {
            if (IsZero(direction))
            {
                if (position < min || position > max)
                {
                    tmin = 0f;
                    return false;
                }
                return true;
            }

            var inverse = 1f / direction;
            var t1 = (min - position) * inverse;
            var t2 = (max - position) * inverse;
            if (t1 > t2) (t1, t2) = (t2, t1);

            tmin = Math.Max(t1, tmin);
            tmax = Math.Min(t2, tmax);
            if (tmin > tmax)
            {
                tmin = 0f;
                return false;
            }
            return true;
        }
    }

    public static bool RayIntersectsSphere(in Ray ray, in BoundingSphere sphere, out float distance)
    {
        var m = ray.Position - sphere.Center;
        var b = Vector3.Dot(m, ray.Direction);
        var c = Vector3.Dot(m, m) - (sphere.Radius * sphere.Radius);
        if (c > 0f && b > 0f)
        {
            distance = 0f;
            return false;
        }

        var discriminant = (b * b) - c;
        if (discriminant < 0f)
        {
            distance = 0f;
            return false;
        }

        distance = -b - (float)Math.Sqrt(discriminant);
        if (distance < 0f) distance = 0f;
        return true;
    }

    public static bool RayIntersectsPlane(in Ray ray, in Plane plane, out float distance)
    {
        var direction = Vector3.Dot(plane.Normal, ray.Direction);
        if (IsZero(direction))
        {
            distance = 0f;
            return false;
        }

        var position = Vector3.Dot(plane.Normal, ray.Position);
        distance = (-plane.D - position) / direction;
        if (distance < 0f)
        {
            distance = 0f;
            return false;
        }
        return true;
    }

    public static bool RayIntersectsPlane(in Ray ray, in Plane plane, out Vector3 point)
    {
        if (!RayIntersectsPlane(in ray, in plane, out float distance))
        {
            point = Vector3.Zero;
            return false;
        }
        point = ray.Position + (ray.Direction * distance);
        return true;
    }

    /// <summary>Möller–Trumbore. Misses report a distance of 0, as SharpDX does.</summary>
    public static bool RayIntersectsTriangle(in Ray ray, in Vector3 vertex1, in Vector3 vertex2, in Vector3 vertex3, out float distance)
    {
        distance = 0f;
        var edge1 = vertex2 - vertex1;
        var edge2 = vertex3 - vertex1;

        var directionCrossEdge2 = Vector3.Cross(ray.Direction, edge2);
        var determinant = Vector3.Dot(edge1, directionCrossEdge2);
        if (IsZero(determinant)) return false;

        var inverseDeterminant = 1f / determinant;
        var distanceVector = ray.Position - vertex1;
        var triangleU = Vector3.Dot(distanceVector, directionCrossEdge2) * inverseDeterminant;
        if (triangleU < 0f || triangleU > 1f) return false;

        var distanceCrossEdge1 = Vector3.Cross(distanceVector, edge1);
        var triangleV = Vector3.Dot(ray.Direction, distanceCrossEdge1) * inverseDeterminant;
        if (triangleV < 0f || triangleU + triangleV > 1f) return false;

        var rayDistance = Vector3.Dot(edge2, distanceCrossEdge1) * inverseDeterminant;
        if (rayDistance < 0f) return false;

        distance = rayDistance;
        return true;
    }
}
