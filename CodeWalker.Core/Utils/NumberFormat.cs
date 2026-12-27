using System;
using System.Diagnostics;
using System.Globalization;
using System.Numerics;

namespace CodeWalker;

/// <summary>
/// Writes numbers into a char span, for exports that write millions of them. The text is identical to
/// ToString(CultureInfo.InvariantCulture).
/// </summary>
public static class NumberFormat
{
    /// <summary>Longest text of a float, e.g. -1.17549435E-38, with some room to spare.</summary>
    public const int MaxFloatLength = 24;

    /// <summary>Longest text of a uint.</summary>
    public const int MaxUIntLength = 10;

    // Powers of ten 10^k for k = MinPower..MaxPower, as 64 bit significands with the top bit set, rounded up.
    private const int MinPower = -31;
    private const int MaxPower = 45;
    private static readonly ulong[] Pow10 = CreatePow10();

    private static ulong[] CreatePow10()
    {
        var table = new ulong[MaxPower - MinPower + 1];
        for (int k = MinPower; k <= MaxPower; k++)
        {
            var pow = BigInteger.Pow(10, Math.Abs(k));
            // Scale to a 64 bit integer: 10^k * 2^(63 - floor(log2(10^k)))
            var shift = 63 - FloorLog2Pow10(k);
            var numerator = (k >= 0) ? pow : BigInteger.One;
            var denominator = (k >= 0) ? BigInteger.One : pow;
            if (shift >= 0) numerator <<= shift;
            else denominator <<= -shift;
            table[k - MinPower] = (ulong)((numerator + denominator - 1) / denominator);
        }
        return table;
    }

    private static int FloorLog2Pow10(int e) => (e * 1741647) >> 19;

    /// <summary>
    /// Writes the shortest text that parses back to the same float, and returns its length.
    /// <paramref name="dest"/> needs room for <see cref="MaxFloatLength"/> chars.
    /// </summary>
    public static int Write(Span<char> dest, float value)
    {
        var bits = BitConverter.SingleToUInt32Bits(value);
        var abs = bits & 0x7FFFFFFF;

        // Only plain decimal notation is written here: 0.0001 up to 10 million. That's nearly all model data.
        if (abs - 0x38D1B717u >= 0x4B189680u - 0x38D1B717u)
        {
            if (abs == 0)
            {
                if (bits == 0)
                {
                    dest[0] = '0';
                    return 1;
                }
                dest[1] = '0';
                dest[0] = '-';
                return 2;
            }
            var ok = value.TryFormat(dest, out var written, default, CultureInfo.InvariantCulture);
            Debug.Assert(ok, "Buffer is too small for a float");
            return written;
        }

        var pos = 0;
        if (bits != abs) dest[pos++] = '-';

        var exponent = (int)(abs >> 23) - 150;
        var significand = (abs & 0x7FFFFF) | 0x800000;

        // Whole numbers.
        if (exponent <= 0 && exponent > -24 && (significand & ((1u << -exponent) - 1)) == 0)
        {
            return pos + Write(dest[pos..], significand >> -exponent);
        }

        ToShortestDecimal(significand, exponent, out var digits, out var power);
        while (true)
        {
            var q = digits / 10;
            if (q * 10 != digits) break;
            digits = q;
            power++;
        }

        // value = digits * 10^power
        var count = CountDigits(digits);
        if (power >= 0)
        {
            WriteDigits(dest.Slice(pos, count), digits);
            dest.Slice(pos + count, power).Fill('0');
            return pos + count + power;
        }

        var whole = count + power; // digits before the decimal point
        if (whole > 0)
        {
            // Write all digits one place to the right, then move the whole part back over the point.
            var all = dest.Slice(pos, count + 1);
            WriteDigits(all[1..], digits);
            for (int i = 0; i < whole; i++) all[i] = all[i + 1];
            all[whole] = '.';
            return pos + count + 1;
        }

        dest[pos++] = '0';
        dest[pos++] = '.';
        for (; whole < 0; whole++) dest[pos++] = '0';
        WriteDigits(dest.Slice(pos, count), digits);
        return pos + count;
    }

    /// <summary>Writes a number and returns its length. Needs room for its digits only, at most <see cref="MaxUIntLength"/>.</summary>
    public static int Write(Span<char> dest, uint value)
    {
        if (value < 10)
        {
            dest[0] = (char)('0' + value);
            return 1;
        }
        var count = CountDigits(value);
        WriteDigits(dest[..count], value);
        return count;
    }

    private static void WriteDigits(Span<char> dest, uint value)
    {
        for (int i = dest.Length - 1; i >= 0; i--)
        {
            var q = value / 10;
            dest[i] = (char)('0' + (value - q * 10));
            value = q;
        }
    }

    private static int CountDigits(uint value)
    {
        if (value < 10) return 1;
        if (value < 100) return 2;
        if (value < 1000) return 3;
        if (value < 10000) return 4;
        if (value < 100000) return 5;
        if (value < 1000000) return 6;
        if (value < 10000000) return 7;
        if (value < 100000000) return 8;
        if (value < 1000000000) return 9;
        return 10;
    }

    /// <summary>
    /// The shortest decimal digits * 10^power that rounds to significand * 2^exponent, and the closest one of those.
    /// Schubfach, by Raffaello Giulietti ("The Schubfach way to render doubles"). Normal floats only.
    /// </summary>
    private static void ToShortestDecimal(uint significand, int exponent, out uint digits, out int power)
    {
        var odd = significand & 1; // an odd significand excludes the interval's boundaries
        var closerBelow = significand == 0x800000; // the float below a power of two is only half as far away
        var k = closerBelow
            ? (exponent * 1262611 - 524031) >> 22  // floor(log10(3/4 * 2^exponent))
            : (exponent * 1262611) >> 22;          // floor(log10(2^exponent))
        var h = exponent + FloorLog2Pow10(-k) + 1;
        var pow10 = Pow10[-k - MinPower];

        // The value and the ends of its rounding interval, times 4 and scaled by 10^-k.
        var lower = RoundToOdd(pow10, (4 * significand - (closerBelow ? 1u : 2u)) << h) + odd;
        var middle = RoundToOdd(pow10, (4 * significand) << h);
        var upper = RoundToOdd(pow10, (4 * significand + 2) << h) - odd;

        var s = middle / 4;
        if (s >= 10)
        {
            // One digit less, if exactly one of the neighbours is in the interval.
            var s10 = s / 10;
            var downInside = lower <= 40 * s10;
            var upInside = 40 * s10 + 40 <= upper;
            if (downInside != upInside)
            {
                digits = s10 + (upInside ? 1u : 0u);
                power = k + 1;
                return;
            }
        }

        power = k;
        var sInside = lower <= 4 * s;
        var nextInside = 4 * s + 4 <= upper;
        if (sInside != nextInside)
        {
            digits = s + (nextInside ? 1u : 0u);
            return;
        }
        var half = 4 * s + 2;
        var roundUp = middle > half || (middle == half && (s & 1) != 0);
        digits = s + (roundUp ? 1u : 0u);
    }

    /// <summary>The top 32 bits of the 96 bit product, with the lowest bit set if any lower bits were.</summary>
    private static uint RoundToOdd(ulong pow10, uint value)
    {
        var high = Math.BigMul(pow10, value, out ulong low);
        return (uint)high | ((uint)(low >> 32) > 1 ? 1u : 0u);
    }
}
