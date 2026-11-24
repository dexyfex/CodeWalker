using System.Numerics;
using System.Runtime.CompilerServices;

namespace CodeWalker.Mathematics;

/// <summary>
/// Zero-cost conversions between the SharpDX math types and their replacements, which have identical layouts.
/// For spans and arrays, use MemoryMarshal.Cast. Lets MathematicsTests compare against SharpDX; delete along with it.
/// </summary>
public static class SharpDXInterop
{
    extension(SharpDX.Vector2 value) { public Vector2 ToNumerics() => Unsafe.BitCast<SharpDX.Vector2, Vector2>(value); }
    extension(SharpDX.Vector3 value) { public Vector3 ToNumerics() => Unsafe.BitCast<SharpDX.Vector3, Vector3>(value); }
    extension(SharpDX.Vector4 value) { public Vector4 ToNumerics() => Unsafe.BitCast<SharpDX.Vector4, Vector4>(value); }
    extension(SharpDX.Quaternion value) { public Quaternion ToNumerics() => Unsafe.BitCast<SharpDX.Quaternion, Quaternion>(value); }
    extension(SharpDX.Matrix value) { public Matrix4x4 ToNumerics() => Unsafe.BitCast<SharpDX.Matrix, Matrix4x4>(value); }
    extension(SharpDX.Plane value) { public Plane ToNumerics() => Unsafe.BitCast<SharpDX.Plane, Plane>(value); }
    extension(SharpDX.BoundingBox value) { public BoundingBox ToNumerics() => Unsafe.BitCast<SharpDX.BoundingBox, BoundingBox>(value); }
    extension(SharpDX.BoundingSphere value) { public BoundingSphere ToNumerics() => Unsafe.BitCast<SharpDX.BoundingSphere, BoundingSphere>(value); }
    extension(SharpDX.Ray value) { public Ray ToNumerics() => Unsafe.BitCast<SharpDX.Ray, Ray>(value); }
    extension(SharpDX.Color value) { public Color ToNumerics() => Unsafe.BitCast<SharpDX.Color, Color>(value); }
    extension(SharpDX.Color4 value) { public Color4 ToNumerics() => Unsafe.BitCast<SharpDX.Color4, Color4>(value); }
    extension(SharpDX.Half2 value) { public Half2 ToNumerics() => Unsafe.BitCast<SharpDX.Half2, Half2>(value); }
    extension(SharpDX.Half4 value) { public Half4 ToNumerics() => Unsafe.BitCast<SharpDX.Half4, Half4>(value); }

    extension(Vector2 value) { public SharpDX.Vector2 ToSharpDX() => Unsafe.BitCast<Vector2, SharpDX.Vector2>(value); }
    extension(Vector3 value) { public SharpDX.Vector3 ToSharpDX() => Unsafe.BitCast<Vector3, SharpDX.Vector3>(value); }
    extension(Vector4 value) { public SharpDX.Vector4 ToSharpDX() => Unsafe.BitCast<Vector4, SharpDX.Vector4>(value); }
    extension(Quaternion value) { public SharpDX.Quaternion ToSharpDX() => Unsafe.BitCast<Quaternion, SharpDX.Quaternion>(value); }
    extension(Matrix4x4 value) { public SharpDX.Matrix ToSharpDX() => Unsafe.BitCast<Matrix4x4, SharpDX.Matrix>(value); }
    extension(Plane value) { public SharpDX.Plane ToSharpDX() => Unsafe.BitCast<Plane, SharpDX.Plane>(value); }
    extension(BoundingBox value) { public SharpDX.BoundingBox ToSharpDX() => Unsafe.BitCast<BoundingBox, SharpDX.BoundingBox>(value); }
    extension(BoundingSphere value) { public SharpDX.BoundingSphere ToSharpDX() => Unsafe.BitCast<BoundingSphere, SharpDX.BoundingSphere>(value); }
    extension(Ray value) { public SharpDX.Ray ToSharpDX() => Unsafe.BitCast<Ray, SharpDX.Ray>(value); }
    extension(Color value) { public SharpDX.Color ToSharpDX() => Unsafe.BitCast<Color, SharpDX.Color>(value); }
    extension(Color4 value) { public SharpDX.Color4 ToSharpDX() => Unsafe.BitCast<Color4, SharpDX.Color4>(value); }
    extension(Half2 value) { public SharpDX.Half2 ToSharpDX() => Unsafe.BitCast<Half2, SharpDX.Half2>(value); }
    extension(Half4 value) { public SharpDX.Half4 ToSharpDX() => Unsafe.BitCast<Half4, SharpDX.Half4>(value); }
}
