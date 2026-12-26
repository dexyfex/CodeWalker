using System.Numerics;
using BenchmarkDotNet.Attributes;
using CodeWalker.GameFiles;

namespace CodeWalker.Core.Benchmarks;

/// <summary>
/// DataReader.ReadVector3/ReadVector4/ReadMatrix, one read straight into the struct, against the previous
/// float by float reads. Each op reads <see cref="Count"/> items back to back through a ResourceDataReader.
/// </summary>
[MemoryDiagnoser]
public class ReadVectorBenchmarks
{
    private const int Count = 1024;

    [Params(Endianess.LittleEndian, Endianess.BigEndian)]
    public Endianess Endianess { get; set; }

    private ResourceDataReader reader = null!;

    [GlobalSetup]
    public void Setup()
    {
        var data = new byte[Count * 64];
        new Random(42).NextBytes(data);
        reader = new ResourceDataReader(data.Length, 0, data, Endianess);
    }

    [Benchmark(Baseline = true)]
    public Vector3 Vector3_Old()
    {
        reader.Position = 0x50000000;
        var sum = Vector3.Zero;
        for (int i = 0; i < Count; i++)
            sum += new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
        return sum;
    }

    [Benchmark]
    public Vector3 Vector3_New()
    {
        reader.Position = 0x50000000;
        var sum = Vector3.Zero;
        for (int i = 0; i < Count; i++)
            sum += reader.ReadVector3();
        return sum;
    }

    [Benchmark]
    public Vector4 Vector4_Old()
    {
        reader.Position = 0x50000000;
        var sum = Vector4.Zero;
        for (int i = 0; i < Count; i++)
            sum += new Vector4(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
        return sum;
    }

    [Benchmark]
    public Vector4 Vector4_New()
    {
        reader.Position = 0x50000000;
        var sum = Vector4.Zero;
        for (int i = 0; i < Count; i++)
            sum += reader.ReadVector4();
        return sum;
    }

    [Benchmark]
    public Matrix4x4 Matrix_Old()
    {
        reader.Position = 0x50000000;
        var sum = new Matrix4x4();
        for (int i = 0; i < Count; i++)
        {
            sum += new Matrix4x4
            {
                M11 = reader.ReadSingle(), M21 = reader.ReadSingle(), M31 = reader.ReadSingle(), M41 = reader.ReadSingle(),
                M12 = reader.ReadSingle(), M22 = reader.ReadSingle(), M32 = reader.ReadSingle(), M42 = reader.ReadSingle(),
                M13 = reader.ReadSingle(), M23 = reader.ReadSingle(), M33 = reader.ReadSingle(), M43 = reader.ReadSingle(),
                M14 = reader.ReadSingle(), M24 = reader.ReadSingle(), M34 = reader.ReadSingle(), M44 = reader.ReadSingle(),
            };
        }
        return sum;
    }

    [Benchmark]
    public Matrix4x4 Matrix_New()
    {
        reader.Position = 0x50000000;
        var sum = new Matrix4x4();
        for (int i = 0; i < Count; i++)
            sum += reader.ReadMatrix();
        return sum;
    }
}
