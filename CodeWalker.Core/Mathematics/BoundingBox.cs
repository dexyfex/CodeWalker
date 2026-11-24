using System;
using System.Numerics;

namespace CodeWalker.Mathematics;

/// <summary>Whether one volume contains, intersects or misses another. Values match SharpDX.ContainmentType.</summary>
public enum ContainmentType
{
    Disjoint,
    Contains,
    Intersects,
}

/// <summary>An axis-aligned bounding box. Replaces SharpDX.BoundingBox, with the same layout and results.</summary>
public struct BoundingBox : IEquatable<BoundingBox>
{
    public Vector3 Minimum;
    public Vector3 Maximum;

    public BoundingBox(Vector3 minimum, Vector3 maximum)
    {
        Minimum = minimum;
        Maximum = maximum;
    }

    public readonly float Width => Maximum.X - Minimum.X;
    public readonly float Height => Maximum.Y - Minimum.Y;
    public readonly float Depth => Maximum.Z - Minimum.Z;
    public readonly Vector3 Size => Maximum - Minimum;
    public readonly Vector3 Center => (Minimum + Maximum) * 0.5f;

    public readonly Vector3[] GetCorners()
    {
        var corners = new Vector3[8];
        GetCorners(corners);
        return corners;
    }

    /// <summary>Writes the 8 corners in SharpDX's order: the max Z face, then the min Z face.</summary>
    public readonly void GetCorners(Span<Vector3> corners)
    {
        corners[0] = new(Minimum.X, Maximum.Y, Maximum.Z);
        corners[1] = new(Maximum.X, Maximum.Y, Maximum.Z);
        corners[2] = new(Maximum.X, Minimum.Y, Maximum.Z);
        corners[3] = new(Minimum.X, Minimum.Y, Maximum.Z);
        corners[4] = new(Minimum.X, Maximum.Y, Minimum.Z);
        corners[5] = new(Maximum.X, Maximum.Y, Minimum.Z);
        corners[6] = new(Maximum.X, Minimum.Y, Minimum.Z);
        corners[7] = new(Minimum.X, Minimum.Y, Minimum.Z);
    }

    public readonly ContainmentType Contains(in Vector3 point) => CollisionMath.BoxContainsPoint(in this, in point);
    public readonly ContainmentType Contains(in BoundingBox box) => CollisionMath.BoxContainsBox(in this, in box);

    public readonly bool Intersects(in BoundingBox box) => CollisionMath.BoxIntersectsBox(in this, in box);
    public readonly bool Intersects(in BoundingSphere sphere) => CollisionMath.BoxIntersectsSphere(in this, in sphere);
    public readonly bool Intersects(in Ray ray) => CollisionMath.RayIntersectsBox(in ray, in this, out _);
    public readonly bool Intersects(in Ray ray, out float distance) => CollisionMath.RayIntersectsBox(in ray, in this, out distance);

    public static BoundingBox FromPoints(ReadOnlySpan<Vector3> points)
    {
        var min = new Vector3(float.MaxValue);
        var max = new Vector3(float.MinValue);
        foreach (ref readonly var point in points)
        {
            min = CollisionMath.Min(in min, in point);
            max = CollisionMath.Max(in max, in point);
        }
        return new(min, max);
    }

    public static BoundingBox FromSphere(in BoundingSphere sphere)
    {
        var radius = new Vector3(sphere.Radius);
        return new(sphere.Center - radius, sphere.Center + radius);
    }

    public static BoundingBox Merge(in BoundingBox value1, in BoundingBox value2)
        => new(CollisionMath.Min(in value1.Minimum, in value2.Minimum), CollisionMath.Max(in value1.Maximum, in value2.Maximum));

    public readonly bool Equals(BoundingBox other) => Minimum.Equals(other.Minimum) && Maximum.Equals(other.Maximum);
    public override readonly bool Equals(object obj) => obj is BoundingBox other && Equals(other);
    public override readonly int GetHashCode() => HashCode.Combine(Minimum, Maximum);
    public static bool operator ==(BoundingBox left, BoundingBox right) => left.Equals(right);
    public static bool operator !=(BoundingBox left, BoundingBox right) => !left.Equals(right);
    public override readonly string ToString() => $"Minimum:{Minimum} Maximum:{Maximum}";
}
