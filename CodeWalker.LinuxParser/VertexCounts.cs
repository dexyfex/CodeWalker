using CodeWalker.GameFiles;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Xml.Linq;

namespace CodeWalkerLinuxParser;

public class VertexCounts
{
    public Counts VLow { get; set; }
    public Counts Low { get; set; }
    public Counts Med { get; set; }
    public Counts High { get; set; }
    public Counts Extra { get; set; }

    public LODDistances? LodDistances { get; set; }

    public Counts Total {
        get => VLow + Low + Med + High + Extra;
    }

    public VertexCounts()
    {
            
    }

    public VertexCounts(params VertexCounts[] values) : this(values.AsEnumerable())
    {

    }

    public VertexCounts(IEnumerable<VertexCounts> others)
    {
        VLow = new Counts();
        Low = new Counts();
        Med = new Counts();
        High = new Counts();
        Extra = new Counts();
        foreach (var item in others)
        {
            VLow += item.VLow;
            Low += item.Low;
            Med += item.Med;
            High += item.High;
            Extra += item.Extra;
        }
    }

    public VertexCounts(DrawableModelsBlock modelBlock)
    {
        VLow = new Counts(modelBlock.VLow);
        Low = new Counts(modelBlock.Low);
        Med = new Counts(modelBlock.Med);
        High = new Counts(modelBlock.High);
        Extra = new Counts(modelBlock.Extra);
    }

    public override string ToString()
    {
        return $"{Total.VertexCount,7:#,0} ({Total.PolyCount,7:#,0})\tVLow: {VLow.VertexCount,7:#,0} ({VLow.PolyCount,7:#,0}) Low: {Low.VertexCount,7:#,0} ({Low.PolyCount,7:#,0}) Med: {Med.VertexCount,7:#,0} ({Med.PolyCount,7:#,0}) High: {High.VertexCount,7:#,0} ({High.PolyCount,7:#,0}) Extra: {Extra.VertexCount,7:#,0} ({Extra.PolyCount,7:#,0})";
    }

    public static VertexCounts operator +(VertexCounts v1, VertexCounts v2)
    {
        return new VertexCounts(v1, v2);
    }

    public static VertexCounts operator *(VertexCounts vertexCounts, double multiply)
    {
        return new VertexCounts()
        {
            VLow = vertexCounts.VLow * multiply,
            Low = vertexCounts.Low * multiply,
            Med = vertexCounts.Med * multiply,
            High = vertexCounts.High * multiply,
            Extra = vertexCounts.Extra * multiply
        };
    }
}

public struct Counts
{
    public uint PolyCount { get; set; } = 0;
    public uint VertexCount { get; set; } = 0;

    public Counts()
    {
            
    }

    public Counts(IEnumerable<DrawableModel> drawableModels)
    {
        if (drawableModels == null || drawableModels.Count() == 0)
        {
            VertexCount = 0;
            PolyCount = 0;
            return;
        }
        VertexCount = (uint)drawableModels.Sum(p => p.Geometries.Sum(p => p.VerticesCount));
        PolyCount = (uint)drawableModels.Sum(p => p.Geometries.Sum(p => p.TrianglesCount > 0 ? p.TrianglesCount : p.IndicesCount / 3));
    }

    public static Counts operator +(Counts count1, Counts count2)
    {
        return new Counts { PolyCount = count1.PolyCount + count2.PolyCount, VertexCount = count1.VertexCount + count2.VertexCount };
    }

    public static Counts operator *(Counts count1, double count2)
    {
        return new Counts { PolyCount = (uint)(count1.PolyCount * count2), VertexCount = (uint)(count1.VertexCount * count2) };
    }
}