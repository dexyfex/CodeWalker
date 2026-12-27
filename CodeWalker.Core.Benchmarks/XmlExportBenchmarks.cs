using System.Security.Cryptography;
using System.Text;
using BenchmarkDotNet.Attributes;
using CodeWalker.GameFiles;

namespace CodeWalker.Core.Benchmarks;

/// <summary>
/// Exporting already loaded model files to XML: the whole file, and only its vertex or index buffers.
/// Textures aren't written, so no disk access is timed.
/// </summary>
[MemoryDiagnoser]
public class XmlExportBenchmarks
{
    /// <summary>By stored size: median, 95th percentile and biggest file of each format.</summary>
    [Params("ydr/typical", "ydr/large", "ydr/largest", "yft/typical", "yft/large", "yft/largest")]
    public string File { get; set; } = "";

    private Func<string> export = null!;
    private VertexData[] vertices = null!;
    private IndexBuffer[] indices = null!;
    private readonly StringBuilder sb = new();

    [GlobalSetup]
    public void Setup()
    {
        var ext = File[..File.IndexOf('/')];
        var all = FileLoadBenchmarks.Corpus.All(ext);
        var entry = File.EndsWith("/largest") ? all[^1] : FileLoadBenchmarks.Corpus.Pick(ext, File.EndsWith("/large"));
        var data = entry.File!.ExtractFile(entry) ?? throw new InvalidOperationException($"Could not extract {entry.Path}.");

        var drawables = new List<DrawableBase?>();
        if (ext == "ydr")
        {
            var ydr = RpfFile.GetFile<YdrFile>(entry, data)!;
            export = () => YdrXml.GetXml(ydr);
            drawables.Add(ydr.Drawable);
        }
        else
        {
            var yft = RpfFile.GetFile<YftFile>(entry, data)!;
            export = () => YftXml.GetXml(yft);
            var frag = yft.Fragment;
            drawables.Add(frag?.Drawable);
            drawables.AddRange(frag?.DrawableArray?.DataItems ?? []);
            drawables.AddRange(frag?.PhysicsLODGroup?.PhysicsLOD1?.Children?.DataItems?.Select(c => c.Drawable1) ?? []);
        }

        var geometries = drawables.OfType<DrawableBase>()
            .SelectMany(d => d.AllModels ?? []).SelectMany(m => m.Geometries ?? []).ToList();
        vertices = geometries.Select(g => g.VertexBuffer?.Data1).OfType<VertexData>().Distinct().ToArray();
        indices = geometries.Select(g => g.IndexBuffer).OfType<IndexBuffer>().Distinct().ToArray();

        // The hash shows whether two versions export the same text.
        var xml = export();
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(xml)))[..16];
        Console.WriteLine($"// {File}: {entry.Path}, {vertices.Sum(v => v.VertexCount)} vertices, "
            + $"{indices.Sum(i => i.Indices?.Length ?? 0)} indices, {xml.Length / 1e6:F2}M chars of XML, sha256 {hash}");
    }

    [Benchmark]
    public string Export() => export();

    [Benchmark]
    public int VertexBuffers()
    {
        sb.Clear();
        foreach (var v in vertices) v.WriteXml(sb, 8);
        return sb.Length;
    }

    [Benchmark]
    public int IndexBuffers()
    {
        sb.Clear();
        foreach (var i in indices) i.WriteXml(sb, 8);
        return sb.Length;
    }
}
