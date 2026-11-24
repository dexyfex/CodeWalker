using System;
using System.Numerics;

namespace CodeWalker.Mathematics;

/// <summary>A bounding sphere. Replaces SharpDX.BoundingSphere, with the same layout and results.</summary>
public struct BoundingSphere : IEquatable<BoundingSphere>
{
    public Vector3 Center;
    public float Radius;

    public BoundingSphere(Vector3 center, float radius)
    {
        Center = center;
        Radius = radius;
    }

    public readonly ContainmentType Contains(in Vector3 point) => CollisionMath.SphereContainsPoint(in this, in point);
    public readonly ContainmentType Contains(in BoundingBox box) => CollisionMath.SphereContainsBox(in this, in box);

    public readonly bool Intersects(in BoundingBox box) => CollisionMath.BoxIntersectsSphere(in box, in this);
    public readonly bool Intersects(in BoundingSphere sphere) => CollisionMath.SphereIntersectsSphere(in this, in sphere);
    public readonly bool Intersects(in Ray ray) => CollisionMath.RayIntersectsSphere(in ray, in this, out _);
    public readonly bool Intersects(in Ray ray, out float distance) => CollisionMath.RayIntersectsSphere(in ray, in this, out distance);
    public readonly bool Intersects(in Vector3 vertex1, in Vector3 vertex2, in Vector3 vertex3)
        => CollisionMath.SphereIntersectsTriangle(in this, in vertex1, in vertex2, in vertex3);

    public static BoundingSphere FromBox(in BoundingBox box)
    {
        var x = box.Minimum.X - box.Maximum.X;
        var y = box.Minimum.Y - box.Maximum.Y;
        var z = box.Minimum.Z - box.Maximum.Z;
        return new(Vector3.Lerp(box.Minimum, box.Maximum, 0.5f), (float)Math.Sqrt((x * x) + (y * y) + (z * z)) * 0.5f);
    }

    public readonly bool Equals(BoundingSphere other) => Center.Equals(other.Center) && Radius.Equals(other.Radius);
    public override readonly bool Equals(object obj) => obj is BoundingSphere other && Equals(other);
    public override readonly int GetHashCode() => HashCode.Combine(Center, Radius);
    public static bool operator ==(BoundingSphere left, BoundingSphere right) => left.Equals(right);
    public static bool operator !=(BoundingSphere left, BoundingSphere right) => !left.Equals(right);
    public override readonly string ToString() => $"Center:{Center} Radius:{Radius}";
}
