using System;
using System.Numerics;

namespace CodeWalker.Mathematics;

/// <summary>
/// A 32-bit colour, stored R, G, B, A. Replaces SharpDX.Color, with the same layout, packing and conversions,
/// so colours read from and written to files keep their bytes.
/// </summary>
public struct Color : IEquatable<Color>
{
    public byte R;
    public byte G;
    public byte B;
    public byte A;

    public Color(byte red, byte green, byte blue, byte alpha)
    {
        R = red;
        G = green;
        B = blue;
        A = alpha;
    }

    public Color(byte red, byte green, byte blue) : this(red, green, blue, (byte)255) { }

    /// <summary>Components outside 0-255 are clamped.</summary>
    public Color(int red, int green, int blue, int alpha) : this(ToByte(red), ToByte(green), ToByte(blue), ToByte(alpha)) { }

    public Color(int red, int green, int blue) : this(red, green, blue, 255) { }

    /// <summary>Components are scaled by 255, truncated and clamped.</summary>
    public Color(float red, float green, float blue, float alpha) : this(ToByte(red), ToByte(green), ToByte(blue), ToByte(alpha)) { }

    public Color(float red, float green, float blue) : this(red, green, blue, 1f) { }

    public Color(Vector4 value) : this(value.X, value.Y, value.Z, value.W) { }

    public Color(Vector3 value, float alpha) : this(value.X, value.Y, value.Z, alpha) { }

    public Color(Vector3 value) : this(value.X, value.Y, value.Z, 1f) { }

    /// <summary>R in the low byte, A in the high byte.</summary>
    public Color(uint rgba) : this((byte)rgba, (byte)(rgba >> 8), (byte)(rgba >> 16), (byte)(rgba >> 24)) { }

    /// <inheritdoc cref="Color(uint)"/>
    public Color(int rgba) : this((uint)rgba) { }

    public readonly int ToRgba() => R | (G << 8) | (B << 16) | (A << 24);
    public readonly int ToBgra() => B | (G << 8) | (R << 16) | (A << 24);
    public readonly int ToAbgr() => A | (B << 8) | (G << 16) | (R << 24);

    public static Color FromRgba(uint color) => new(color);
    public static Color FromRgba(int color) => new(color);
    public static Color FromBgra(uint color) => new((byte)(color >> 16), (byte)(color >> 8), (byte)color, (byte)(color >> 24));
    public static Color FromBgra(int color) => FromBgra((uint)color);
    public static Color FromAbgr(uint color) => new((byte)(color >> 24), (byte)(color >> 16), (byte)(color >> 8), (byte)color);
    public static Color FromAbgr(int color) => FromAbgr((uint)color);

    public readonly Vector3 ToVector3() => new(R / 255f, G / 255f, B / 255f);
    public readonly Vector4 ToVector4() => new(R / 255f, G / 255f, B / 255f, A / 255f);
    public readonly Color4 ToColor4() => new(R / 255f, G / 255f, B / 255f, A / 255f);

    public static implicit operator Color4(Color value) => value.ToColor4();

    private static byte ToByte(int value) => (byte)(value < 0 ? 0 : value > 255 ? 255 : value);
    private static byte ToByte(float component) => ToByte((int)(component * 255f));

    public readonly bool Equals(Color other) => R == other.R && G == other.G && B == other.B && A == other.A;
    public override readonly bool Equals(object obj) => obj is Color other && Equals(other);
    public override readonly int GetHashCode() => ToRgba();
    public static bool operator ==(Color left, Color right) => left.Equals(right);
    public static bool operator !=(Color left, Color right) => !left.Equals(right);
    public override readonly string ToString() => $"A:{A} R:{R} G:{G} B:{B}";

    // SharpDX's named colours, generated from its values.
    public static readonly Color Zero = FromBgra(0x00000000);
    public static readonly Color Transparent = FromBgra(0x00000000);
    public static readonly Color AliceBlue = FromBgra(0xFFF0F8FF);
    public static readonly Color AntiqueWhite = FromBgra(0xFFFAEBD7);
    public static readonly Color Aqua = FromBgra(0xFF00FFFF);
    public static readonly Color Aquamarine = FromBgra(0xFF7FFFD4);
    public static readonly Color Azure = FromBgra(0xFFF0FFFF);
    public static readonly Color Beige = FromBgra(0xFFF5F5DC);
    public static readonly Color Bisque = FromBgra(0xFFFFE4C4);
    public static readonly Color Black = FromBgra(0xFF000000);
    public static readonly Color BlanchedAlmond = FromBgra(0xFFFFEBCD);
    public static readonly Color Blue = FromBgra(0xFF0000FF);
    public static readonly Color BlueViolet = FromBgra(0xFF8A2BE2);
    public static readonly Color Brown = FromBgra(0xFFA52A2A);
    public static readonly Color BurlyWood = FromBgra(0xFFDEB887);
    public static readonly Color CadetBlue = FromBgra(0xFF5F9EA0);
    public static readonly Color Chartreuse = FromBgra(0xFF7FFF00);
    public static readonly Color Chocolate = FromBgra(0xFFD2691E);
    public static readonly Color Coral = FromBgra(0xFFFF7F50);
    public static readonly Color CornflowerBlue = FromBgra(0xFF6495ED);
    public static readonly Color Cornsilk = FromBgra(0xFFFFF8DC);
    public static readonly Color Crimson = FromBgra(0xFFDC143C);
    public static readonly Color Cyan = FromBgra(0xFF00FFFF);
    public static readonly Color DarkBlue = FromBgra(0xFF00008B);
    public static readonly Color DarkCyan = FromBgra(0xFF008B8B);
    public static readonly Color DarkGoldenrod = FromBgra(0xFFB8860B);
    public static readonly Color DarkGray = FromBgra(0xFFA9A9A9);
    public static readonly Color DarkGreen = FromBgra(0xFF006400);
    public static readonly Color DarkKhaki = FromBgra(0xFFBDB76B);
    public static readonly Color DarkMagenta = FromBgra(0xFF8B008B);
    public static readonly Color DarkOliveGreen = FromBgra(0xFF556B2F);
    public static readonly Color DarkOrange = FromBgra(0xFFFF8C00);
    public static readonly Color DarkOrchid = FromBgra(0xFF9932CC);
    public static readonly Color DarkRed = FromBgra(0xFF8B0000);
    public static readonly Color DarkSalmon = FromBgra(0xFFE9967A);
    public static readonly Color DarkSeaGreen = FromBgra(0xFF8FBC8B);
    public static readonly Color DarkSlateBlue = FromBgra(0xFF483D8B);
    public static readonly Color DarkSlateGray = FromBgra(0xFF2F4F4F);
    public static readonly Color DarkTurquoise = FromBgra(0xFF00CED1);
    public static readonly Color DarkViolet = FromBgra(0xFF9400D3);
    public static readonly Color DeepPink = FromBgra(0xFFFF1493);
    public static readonly Color DeepSkyBlue = FromBgra(0xFF00BFFF);
    public static readonly Color DimGray = FromBgra(0xFF696969);
    public static readonly Color DodgerBlue = FromBgra(0xFF1E90FF);
    public static readonly Color Firebrick = FromBgra(0xFFB22222);
    public static readonly Color FloralWhite = FromBgra(0xFFFFFAF0);
    public static readonly Color ForestGreen = FromBgra(0xFF228B22);
    public static readonly Color Fuchsia = FromBgra(0xFFFF00FF);
    public static readonly Color Gainsboro = FromBgra(0xFFDCDCDC);
    public static readonly Color GhostWhite = FromBgra(0xFFF8F8FF);
    public static readonly Color Gold = FromBgra(0xFFFFD700);
    public static readonly Color Goldenrod = FromBgra(0xFFDAA520);
    public static readonly Color Gray = FromBgra(0xFF808080);
    public static readonly Color Green = FromBgra(0xFF008000);
    public static readonly Color GreenYellow = FromBgra(0xFFADFF2F);
    public static readonly Color Honeydew = FromBgra(0xFFF0FFF0);
    public static readonly Color HotPink = FromBgra(0xFFFF69B4);
    public static readonly Color IndianRed = FromBgra(0xFFCD5C5C);
    public static readonly Color Indigo = FromBgra(0xFF4B0082);
    public static readonly Color Ivory = FromBgra(0xFFFFFFF0);
    public static readonly Color Khaki = FromBgra(0xFFF0E68C);
    public static readonly Color Lavender = FromBgra(0xFFE6E6FA);
    public static readonly Color LavenderBlush = FromBgra(0xFFFFF0F5);
    public static readonly Color LawnGreen = FromBgra(0xFF7CFC00);
    public static readonly Color LemonChiffon = FromBgra(0xFFFFFACD);
    public static readonly Color LightBlue = FromBgra(0xFFADD8E6);
    public static readonly Color LightCoral = FromBgra(0xFFF08080);
    public static readonly Color LightCyan = FromBgra(0xFFE0FFFF);
    public static readonly Color LightGoldenrodYellow = FromBgra(0xFFFAFAD2);
    public static readonly Color LightGray = FromBgra(0xFFD3D3D3);
    public static readonly Color LightGreen = FromBgra(0xFF90EE90);
    public static readonly Color LightPink = FromBgra(0xFFFFB6C1);
    public static readonly Color LightSalmon = FromBgra(0xFFFFA07A);
    public static readonly Color LightSeaGreen = FromBgra(0xFF20B2AA);
    public static readonly Color LightSkyBlue = FromBgra(0xFF87CEFA);
    public static readonly Color LightSlateGray = FromBgra(0xFF778899);
    public static readonly Color LightSteelBlue = FromBgra(0xFFB0C4DE);
    public static readonly Color LightYellow = FromBgra(0xFFFFFFE0);
    public static readonly Color Lime = FromBgra(0xFF00FF00);
    public static readonly Color LimeGreen = FromBgra(0xFF32CD32);
    public static readonly Color Linen = FromBgra(0xFFFAF0E6);
    public static readonly Color Magenta = FromBgra(0xFFFF00FF);
    public static readonly Color Maroon = FromBgra(0xFF800000);
    public static readonly Color MediumAquamarine = FromBgra(0xFF66CDAA);
    public static readonly Color MediumBlue = FromBgra(0xFF0000CD);
    public static readonly Color MediumOrchid = FromBgra(0xFFBA55D3);
    public static readonly Color MediumPurple = FromBgra(0xFF9370DB);
    public static readonly Color MediumSeaGreen = FromBgra(0xFF3CB371);
    public static readonly Color MediumSlateBlue = FromBgra(0xFF7B68EE);
    public static readonly Color MediumSpringGreen = FromBgra(0xFF00FA9A);
    public static readonly Color MediumTurquoise = FromBgra(0xFF48D1CC);
    public static readonly Color MediumVioletRed = FromBgra(0xFFC71585);
    public static readonly Color MidnightBlue = FromBgra(0xFF191970);
    public static readonly Color MintCream = FromBgra(0xFFF5FFFA);
    public static readonly Color MistyRose = FromBgra(0xFFFFE4E1);
    public static readonly Color Moccasin = FromBgra(0xFFFFE4B5);
    public static readonly Color NavajoWhite = FromBgra(0xFFFFDEAD);
    public static readonly Color Navy = FromBgra(0xFF000080);
    public static readonly Color OldLace = FromBgra(0xFFFDF5E6);
    public static readonly Color Olive = FromBgra(0xFF808000);
    public static readonly Color OliveDrab = FromBgra(0xFF6B8E23);
    public static readonly Color Orange = FromBgra(0xFFFFA500);
    public static readonly Color OrangeRed = FromBgra(0xFFFF4500);
    public static readonly Color Orchid = FromBgra(0xFFDA70D6);
    public static readonly Color PaleGoldenrod = FromBgra(0xFFEEE8AA);
    public static readonly Color PaleGreen = FromBgra(0xFF98FB98);
    public static readonly Color PaleTurquoise = FromBgra(0xFFAFEEEE);
    public static readonly Color PaleVioletRed = FromBgra(0xFFDB7093);
    public static readonly Color PapayaWhip = FromBgra(0xFFFFEFD5);
    public static readonly Color PeachPuff = FromBgra(0xFFFFDAB9);
    public static readonly Color Peru = FromBgra(0xFFCD853F);
    public static readonly Color Pink = FromBgra(0xFFFFC0CB);
    public static readonly Color Plum = FromBgra(0xFFDDA0DD);
    public static readonly Color PowderBlue = FromBgra(0xFFB0E0E6);
    public static readonly Color Purple = FromBgra(0xFF800080);
    public static readonly Color Red = FromBgra(0xFFFF0000);
    public static readonly Color RosyBrown = FromBgra(0xFFBC8F8F);
    public static readonly Color RoyalBlue = FromBgra(0xFF4169E1);
    public static readonly Color SaddleBrown = FromBgra(0xFF8B4513);
    public static readonly Color Salmon = FromBgra(0xFFFA8072);
    public static readonly Color SandyBrown = FromBgra(0xFFF4A460);
    public static readonly Color SeaGreen = FromBgra(0xFF2E8B57);
    public static readonly Color SeaShell = FromBgra(0xFFFFF5EE);
    public static readonly Color Sienna = FromBgra(0xFFA0522D);
    public static readonly Color Silver = FromBgra(0xFFC0C0C0);
    public static readonly Color SkyBlue = FromBgra(0xFF87CEEB);
    public static readonly Color SlateBlue = FromBgra(0xFF6A5ACD);
    public static readonly Color SlateGray = FromBgra(0xFF708090);
    public static readonly Color Snow = FromBgra(0xFFFFFAFA);
    public static readonly Color SpringGreen = FromBgra(0xFF00FF7F);
    public static readonly Color SteelBlue = FromBgra(0xFF4682B4);
    public static readonly Color Tan = FromBgra(0xFFD2B48C);
    public static readonly Color Teal = FromBgra(0xFF008080);
    public static readonly Color Thistle = FromBgra(0xFFD8BFD8);
    public static readonly Color Tomato = FromBgra(0xFFFF6347);
    public static readonly Color Turquoise = FromBgra(0xFF40E0D0);
    public static readonly Color Violet = FromBgra(0xFFEE82EE);
    public static readonly Color Wheat = FromBgra(0xFFF5DEB3);
    public static readonly Color White = FromBgra(0xFFFFFFFF);
    public static readonly Color WhiteSmoke = FromBgra(0xFFF5F5F5);
    public static readonly Color Yellow = FromBgra(0xFFFFFF00);
    public static readonly Color YellowGreen = FromBgra(0xFF9ACD32);
}
