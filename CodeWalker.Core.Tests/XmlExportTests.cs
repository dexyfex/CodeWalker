using System.Globalization;
using System.Numerics;
using System.Text;
using CodeWalker.GameFiles;

namespace CodeWalker.Core.Tests;

/// <summary>The span based XML export code must write the same text as the simple string based code.</summary>
public class XmlExportTests
{
    private static string Format(float value)
    {
        Span<char> buffer = stackalloc char[NumberFormat.MaxFloatLength];
        return buffer[..NumberFormat.Write(buffer, value)].ToString();
    }

    private static void AssertSameAsToString(float value)
        => Assert.Equal(value.ToString(CultureInfo.InvariantCulture), Format(value));

    [Fact]
    public void Float_text_matches_ToString_for_random_bits()
    {
        var random = new Random(1);
        for (int i = 0; i < 500_000; i++)
        {
            AssertSameAsToString(BitConverter.Int32BitsToSingle(random.Next(int.MinValue, int.MaxValue)));
            AssertSameAsToString((float)(random.NextDouble() * 200 - 100));
        }
    }

    [Fact]
    public void Float_text_matches_ToString_around_boundaries()
    {
        float[] values = [0f, -0f, 1f, 10f, 0.1f, 0.3f, 0.001f, 0.0001f, 0.00001f, 9999999f, 1e7f, 16777216f, 1e8f, 1e15f,
            float.MaxValue, float.Epsilon, float.NaN, float.PositiveInfinity, float.NegativeInfinity,
            .. Enumerable.Range(-149, 277).Select(e => MathF.ScaleB(1f, e))];
        foreach (var value in values)
        {
            foreach (var v in new[] { value, MathF.BitIncrement(value), MathF.BitDecrement(value) })
            {
                AssertSameAsToString(v);
                AssertSameAsToString(-v);
            }
        }
    }

    [Fact]
    public void UInt_text_matches_ToString()
    {
        Span<char> buffer = stackalloc char[NumberFormat.MaxUIntLength];
        uint[] values = [.. Enumerable.Range(0, 70_000).Select(i => (uint)i), 999_999_999, 1_000_000_000, uint.MaxValue];
        foreach (var value in values)
        {
            Assert.Equal(value.ToString(CultureInfo.InvariantCulture), buffer[..NumberFormat.Write(buffer, value)].ToString());
        }
    }

    [Theory]
    [InlineData((ulong)VertexDeclarationTypes.GTAV1, 0xFFFFu, 0)]
    [InlineData((ulong)VertexDeclarationTypes.GTAV1, 0x0059u, 0)]
    [InlineData((ulong)VertexDeclarationTypes.GTAV2, 0x4059u, 0)]
    [InlineData((ulong)VertexDeclarationTypes.GTAV3, 0x4059u, 0)]
    [InlineData(0xFEDCBA9876543210, 0xFFFFu, 0)] // every component type, including ones without text
    [InlineData(0xFEDCBA9876543210, 0xFFFFu, 100)] // data that ends too early
    [InlineData((ulong)VertexDeclarationTypes.GTAV1, 0u, 0)]
    public void Vertex_rows_match_GetString(ulong types, uint flags, int missingBytes)
    {
        const int count = 500;
        var info = new VertexDeclaration { Types = (VertexDeclarationTypes)types, Flags = flags };
        info.UpdateCountAndStride();
        var bytes = new byte[count * info.Stride - missingBytes];
        new Random(2).NextBytes(bytes);
        var data = new VertexData { Info = info, VertexCount = count, VertexStride = info.Stride, VertexBytes = bytes };

        var expected = new StringBuilder();
        for (int v = 0; v < count; v++)
        {
            var row = new StringBuilder();
            for (int k = 0; k < 16; k++)
            {
                if (((flags >> k) & 1) == 0) continue;
                if (row.Length > 0) row.Append("   ");
                row.Append(data.GetString(v, k, " "));
            }
            expected.Append(' ', 5).Append(row).AppendLine();
        }

        var actual = new StringBuilder();
        data.WriteXml(actual, 5);
        Assert.Equal(expected.ToString(), actual.ToString());
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(23)]
    [InlineData(24)]
    [InlineData(25)]
    [InlineData(48)]
    [InlineData(10_000)]
    public void Raw_arrays_match_the_string_based_overload(int count)
    {
        var random = new Random(3);
        var indices = Enumerable.Range(0, count).Select(_ => (ushort)random.Next(65536)).ToArray();
        var vectors = indices.Select(i => new Vector3(i / 7f, -i, i * 1e-6f)).ToArray();

        var expected = new StringBuilder();
        MetaXmlBase.WriteRawArray(expected, indices, 3, "Data", "", null, 24);
        MetaXmlBase.WriteRawArray(expected, vectors, 3, "Vertices", "", MetaXmlBase.FormatVector3, 1);

        var actual = new StringBuilder();
        new IndexBuffer { Indices = indices }.WriteXml(actual, 3);
        MetaXmlBase.WriteRawArray(actual, vectors, 3, "Vertices", 1, MetaXmlBase.MaxVector3Length, MetaXmlBase.WriteVector3);
        Assert.Equal(expected.ToString(), actual.ToString());
    }

    [Fact]
    public void Vector_attributes_ignore_current_culture()
    {
        var culture = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("nl-NL");
            Assert.Equal("x=\"1.5\" y=\"-2.25\" z=\"0\"", FloatUtil.GetVector3XmlString(new Vector3(1.5f, -2.25f, 0f)));
        }
        finally
        {
            CultureInfo.CurrentCulture = culture;
        }
    }
}
