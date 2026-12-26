using System;
using System.Numerics;

namespace CodeWalker.Mathematics;

/// <summary>Two half-precision floats, as stored in vertex data. Replaces SharpDX.Half2, with the same layout.</summary>
public struct Half2 : IEquatable<Half2>
{
    public Half X;
    public Half Y;

    public Half2(Half x, Half y)
    {
        X = x;
        Y = y;
    }

    public Half2(Half value) : this(value, value) { }

    public Half2(float x, float y) : this((Half)x, (Half)y) { }

    public Half2(float value) : this(value, value) { }

    /// <summary>From raw half bits, as read from a file.</summary>
    public Half2(ushort x, ushort y) : this(BitConverter.UInt16BitsToHalf(x), BitConverter.UInt16BitsToHalf(y)) { }

    public static implicit operator Vector2(Half2 value) => new((float)value.X, (float)value.Y);
    public static implicit operator Half2(Vector2 value) => new(value.X, value.Y);

    public readonly bool Equals(Half2 other) => X.Equals(other.X) && Y.Equals(other.Y);
    public override readonly bool Equals(object obj) => obj is Half2 other && Equals(other);
    public override readonly int GetHashCode() => HashCode.Combine(X, Y);
    public static bool operator ==(Half2 left, Half2 right) => left.Equals(right);
    public static bool operator !=(Half2 left, Half2 right) => !left.Equals(right);
}

/// <summary>Four half-precision floats, as stored in vertex data. Replaces SharpDX.Half4, with the same layout.</summary>
public struct Half4 : IEquatable<Half4>
{
    public Half X;
    public Half Y;
    public Half Z;
    public Half W;

    public Half4(Half x, Half y, Half z, Half w)
    {
        X = x;
        Y = y;
        Z = z;
        W = w;
    }

    public Half4(Half value) : this(value, value, value, value) { }

    public Half4(float x, float y, float z, float w) : this((Half)x, (Half)y, (Half)z, (Half)w) { }

    /// <summary>From raw half bits, as read from a file.</summary>
    public Half4(ushort x, ushort y, ushort z, ushort w)
        : this(BitConverter.UInt16BitsToHalf(x), BitConverter.UInt16BitsToHalf(y), BitConverter.UInt16BitsToHalf(z), BitConverter.UInt16BitsToHalf(w)) { }

    public static implicit operator Vector4(Half4 value) => new((float)value.X, (float)value.Y, (float)value.Z, (float)value.W);
    public static implicit operator Half4(Vector4 value) => new(value.X, value.Y, value.Z, value.W);
    public static explicit operator Vector3(Half4 value) => new((float)value.X, (float)value.Y, (float)value.Z);
    public static explicit operator Half4(Vector3 value) => new(value.X, value.Y, value.Z, 0f);
    public static explicit operator Vector2(Half4 value) => new((float)value.X, (float)value.Y);
    public static explicit operator Half4(Vector2 value) => new(value.X, value.Y, 0f, 0f);

    public readonly bool Equals(Half4 other) => X.Equals(other.X) && Y.Equals(other.Y) && Z.Equals(other.Z) && W.Equals(other.W);
    public override readonly bool Equals(object obj) => obj is Half4 other && Equals(other);
    public override readonly int GetHashCode() => HashCode.Combine(X, Y, Z, W);
    public static bool operator ==(Half4 left, Half4 right) => left.Equals(right);
    public static bool operator !=(Half4 left, Half4 right) => !left.Equals(right);
}
