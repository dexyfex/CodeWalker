using System.Globalization;
using System.Numerics;
using CodeWalker;

namespace CodeWalker.Core.Tests;

public class FloatUtilTests
{
    [Theory]
    [InlineData("0", 0f)]
    [InlineData("1", 1f)]
    [InlineData("-1", -1f)]
    [InlineData("+1", 1f)]
    [InlineData("0.5", 0.5f)]
    [InlineData(".5", 0.5f)]
    [InlineData("-.5", -0.5f)]
    [InlineData("5.", 5f)]
    [InlineData("123.456", 123.456f)]
    [InlineData("-9876.54321", -9876.54321f)]
    [InlineData("0.1", 0.1f)]
    [InlineData("3.4028235E+38", float.MaxValue)]
    [InlineData("-3.4028235E+38", float.MinValue)]
    [InlineData("1.401298E-45", float.Epsilon)]
    [InlineData("1e10", 1e10f)]
    [InlineData("1E-5", 1e-5f)]
    [InlineData("2.5e+3", 2500f)]
    [InlineData("1e40", float.PositiveInfinity)]
    [InlineData("-1e40", float.NegativeInfinity)]
    [InlineData("1e-50", 0f)]
    [InlineData("0.30000001192092896", 0.3f)]
    [InlineData("16777217", 16777216f)]
    [InlineData("  42.5", 42.5f)]
    [InlineData("42.5  ", 42.5f)]
    [InlineData("NaN", float.NaN)]
    [InlineData("Infinity", float.PositiveInfinity)]
    [InlineData("-Infinity", float.NegativeInfinity)]
    public void TryParse_parses_valid_input(string s, float expected)
    {
        Assert.True(FloatUtil.TryParse(s, out var f));
        Assert.Equal(expected, f);
        Assert.Equal(expected, FloatUtil.Parse(s));
    }

    [Fact]
    public void TryParse_keeps_sign_of_negative_zero()
    {
        Assert.True(FloatUtil.TryParse("-0", out var f));
        Assert.True(float.IsNegative(f));
        Assert.Equal(0f, f);
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("abc")]
    [InlineData("1.2.3")]
    [InlineData("--1")]
    [InlineData("1e")]
    [InlineData("1,5")]
    [InlineData("1 2")]
    public void TryParse_rejects_invalid_input(string s)
    {
        Assert.False(FloatUtil.TryParse(s, out var f));
        Assert.Equal(0f, f);
        Assert.Equal(0f, FloatUtil.Parse(s));
    }

    [Fact]
    public void TryParse_ignores_current_culture()
    {
        var culture = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("nl-NL");
            Assert.True(FloatUtil.TryParse("1.5", out var f));
            Assert.Equal(1.5f, f);
        }
        finally
        {
            CultureInfo.CurrentCulture = culture;
        }
    }

    [Fact]
    public void TryParse_round_trips_ToString()
    {
        var random = new Random(1234);
        for (int i = 0; i < 100_000; i++)
        {
            var value = BitConverter.Int32BitsToSingle(random.Next(int.MinValue, int.MaxValue));
            if (!float.IsFinite(value))
            {
                continue;
            }
            var s = FloatUtil.ToString(value);
            Assert.True(FloatUtil.TryParse(s, out var f), s);
            Assert.Equal(BitConverter.SingleToInt32Bits(value), BitConverter.SingleToInt32Bits(f));
        }
    }

    [Theory]
    [InlineData("1, 2", 1f, 2f)]
    [InlineData("1.5,-2.25", 1.5f, -2.25f)]
    [InlineData("  3 ,  4  ", 3f, 4f)]
    [InlineData("7", 7f, 0f)]
    [InlineData("", 0f, 0f)]
    [InlineData("x, 2", 0f, 2f)]
    public void ParseVector2String_parses_components(string s, float x, float y)
    {
        Assert.Equal(new Vector2(x, y), FloatUtil.ParseVector2String(s));
    }

    [Theory]
    [InlineData("1, 2, 3", 1f, 2f, 3f)]
    [InlineData("-1234.5678, 0.001, 1e3", -1234.5678f, 0.001f, 1000f)]
    [InlineData("1,2", 1f, 2f, 0f)]
    [InlineData("1, bad, 3", 1f, 0f, 3f)]
    [InlineData("1, 2, 3, 4", 1f, 2f, 3f)]
    public void ParseVector3String_parses_components(string s, float x, float y, float z)
    {
        Assert.Equal(new Vector3(x, y, z), FloatUtil.ParseVector3String(s));
    }

    [Theory]
    [InlineData("1, 2, 3, 4", 1f, 2f, 3f, 4f)]
    [InlineData("0.25,-0.5,0.75,-1", 0.25f, -0.5f, 0.75f, -1f)]
    [InlineData("1, 2, 3", 1f, 2f, 3f, 0f)]
    public void ParseVector4String_parses_components(string s, float x, float y, float z, float w)
    {
        Assert.Equal(new Vector4(x, y, z, w), FloatUtil.ParseVector4String(s));
    }

    [Fact]
    public void ParseVector3String_round_trips_GetVector3String()
    {
        var v = new Vector3(-1234.5678f, 0.1f, 3.4028235E+38f);
        Assert.Equal(v, FloatUtil.ParseVector3String(FloatUtil.GetVector3String(v)));
    }
}
