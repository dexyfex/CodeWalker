using System;
using System.Numerics;

namespace CodeWalker.Mathematics;

/// <summary>A colour with float components. Replaces SharpDX.Color4, with the same layout, packing and conversions.</summary>
public struct Color4 : IEquatable<Color4>
{
    public static readonly Color4 Black = new(0f, 0f, 0f, 1f);
    public static readonly Color4 White = new(1f, 1f, 1f, 1f);

    public float Red;
    public float Green;
    public float Blue;
    public float Alpha;

    public Color4(float red, float green, float blue, float alpha)
    {
        Red = red;
        Green = green;
        Blue = blue;
        Alpha = alpha;
    }

    public Color4(float value) : this(value, value, value, value) { }

    public Color4(Vector4 value) : this(value.X, value.Y, value.Z, value.W) { }

    public Color4(Vector3 value, float alpha) : this(value.X, value.Y, value.Z, alpha) { }

    /// <summary>R in the low byte, A in the high byte.</summary>
    public Color4(uint rgba)
        : this((rgba & 255) / 255f, ((rgba >> 8) & 255) / 255f, ((rgba >> 16) & 255) / 255f, ((rgba >> 24) & 255) / 255f) { }

    /// <inheritdoc cref="Color4(uint)"/>
    public Color4(int rgba) : this((uint)rgba) { }

    /// <summary>Each component is scaled by 255 and truncated, then wrapped to a byte rather than clamped, as SharpDX does.</summary>
    public readonly int ToRgba() => (int)(ToByte(Red) | (ToByte(Green) << 8) | (ToByte(Blue) << 16) | (ToByte(Alpha) << 24));

    /// <inheritdoc cref="ToRgba"/>
    public readonly int ToBgra() => (int)(ToByte(Blue) | (ToByte(Green) << 8) | (ToByte(Red) << 16) | (ToByte(Alpha) << 24));

    private static uint ToByte(float component) => (uint)(component * 255f) & 255;

    public readonly Vector3 ToVector3() => new(Red, Green, Blue);
    public readonly Vector4 ToVector4() => new(Red, Green, Blue, Alpha);

    public static implicit operator Vector4(Color4 value) => value.ToVector4();
    public static explicit operator Color4(Vector4 value) => new(value);

    public static Color4 Min(in Color4 left, in Color4 right) => new(
        left.Red < right.Red ? left.Red : right.Red,
        left.Green < right.Green ? left.Green : right.Green,
        left.Blue < right.Blue ? left.Blue : right.Blue,
        left.Alpha < right.Alpha ? left.Alpha : right.Alpha);

    public static Color4 Max(in Color4 left, in Color4 right) => new(
        left.Red > right.Red ? left.Red : right.Red,
        left.Green > right.Green ? left.Green : right.Green,
        left.Blue > right.Blue ? left.Blue : right.Blue,
        left.Alpha > right.Alpha ? left.Alpha : right.Alpha);

    public static Color4 operator +(Color4 left, Color4 right)
        => new(left.Red + right.Red, left.Green + right.Green, left.Blue + right.Blue, left.Alpha + right.Alpha);
    public static Color4 operator -(Color4 left, Color4 right)
        => new(left.Red - right.Red, left.Green - right.Green, left.Blue - right.Blue, left.Alpha - right.Alpha);
    public static Color4 operator *(Color4 left, Color4 right)
        => new(left.Red * right.Red, left.Green * right.Green, left.Blue * right.Blue, left.Alpha * right.Alpha);
    public static Color4 operator *(Color4 value, float scale)
        => new(value.Red * scale, value.Green * scale, value.Blue * scale, value.Alpha * scale);
    public static Color4 operator *(float scale, Color4 value) => value * scale;

    public readonly bool Equals(Color4 other)
        => Red.Equals(other.Red) && Green.Equals(other.Green) && Blue.Equals(other.Blue) && Alpha.Equals(other.Alpha);
    public override readonly bool Equals(object obj) => obj is Color4 other && Equals(other);
    public override readonly int GetHashCode() => HashCode.Combine(Red, Green, Blue, Alpha);
    public static bool operator ==(Color4 left, Color4 right) => left.Equals(right);
    public static bool operator !=(Color4 left, Color4 right) => !left.Equals(right);
    public override readonly string ToString() => $"Alpha:{Alpha} Red:{Red} Green:{Green} Blue:{Blue}";
}
