using System;
using System.Numerics;

namespace CodeWalker.Mathematics;

/// <summary>A ray with a start position and direction. Replaces SharpDX.Ray, with the same layout and results.</summary>
public struct Ray : IEquatable<Ray>
{
    public Vector3 Position;
    public Vector3 Direction;

    public Ray(Vector3 position, Vector3 direction)
    {
        Position = position;
        Direction = direction;
    }

    public readonly bool Intersects(in BoundingBox box) => CollisionMath.RayIntersectsBox(in this, in box, out _);
    public readonly bool Intersects(in BoundingBox box, out float distance) => CollisionMath.RayIntersectsBox(in this, in box, out distance);

    public readonly bool Intersects(in BoundingSphere sphere) => CollisionMath.RayIntersectsSphere(in this, in sphere, out _);
    public readonly bool Intersects(in BoundingSphere sphere, out float distance) => CollisionMath.RayIntersectsSphere(in this, in sphere, out distance);

    public readonly bool Intersects(in Plane plane) => CollisionMath.RayIntersectsPlane(in this, in plane, out float _);
    public readonly bool Intersects(in Plane plane, out float distance) => CollisionMath.RayIntersectsPlane(in this, in plane, out distance);
    public readonly bool Intersects(in Plane plane, out Vector3 point) => CollisionMath.RayIntersectsPlane(in this, in plane, out point);

    public readonly bool Intersects(in Vector3 vertex1, in Vector3 vertex2, in Vector3 vertex3)
        => CollisionMath.RayIntersectsTriangle(in this, in vertex1, in vertex2, in vertex3, out _);
    public readonly bool Intersects(in Vector3 vertex1, in Vector3 vertex2, in Vector3 vertex3, out float distance)
        => CollisionMath.RayIntersectsTriangle(in this, in vertex1, in vertex2, in vertex3, out distance);

    public readonly bool Equals(Ray other) => Position.Equals(other.Position) && Direction.Equals(other.Direction);
    public override readonly bool Equals(object obj) => obj is Ray other && Equals(other);
    public override readonly int GetHashCode() => HashCode.Combine(Position, Direction);
    public static bool operator ==(Ray left, Ray right) => left.Equals(right);
    public static bool operator !=(Ray left, Ray right) => !left.Equals(right);
    public override readonly string ToString() => $"Position:{Position} Direction:{Direction}";
}
