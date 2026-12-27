using System.Numerics;
using CodeWalker.GameFiles;

namespace CodeWalker.Core.Tests;

/// <summary>
/// Collision vertices are saved as a number of steps (Quantum) from CenterGeom. Saving mustn't move them.
/// </summary>
public class BoundVertexTests
{
    private static YbnFile Load(byte[] data)
    {
        var ybn = new YbnFile();
        ybn.Load(data);
        return ybn;
    }

    private static BoundBVH SaveAndLoad(BoundBVH bounds) => (BoundBVH)Load(new YbnFile { Bounds = bounds }.Save()).Bounds!;

    private static Vector3[] Positions(BoundGeometry bounds) => bounds.Vertices.Select(v => v + bounds.CenterGeom).ToArray();

    private static float LargestMove(Vector3[] before, Vector3[] after)
    {
        Assert.Equal(before.Length, after.Length);
        return before.Zip(after, Vector3.Distance).Max();
    }

    /// <summary>Capsules in a 200 m area around center, with the vertices relative to centerGeom.</summary>
    private static BoundBVH NewGeometry(Vector3 center, Vector3 centerGeom)
    {
        var rnd = new Random(1);
        var geometry = new BoundBVH
        {
            Type = BoundsType.GeometryBVH,
            Margin = 0.005f,
            CenterGeom = centerGeom,
            Transform = Matrix4x4.Identity,
            TransformInv = Matrix4x4.Identity,
            Vertices = Enumerable.Range(0, 200)
                .Select(_ => center + new Vector3(rnd.NextSingle() - 0.5f, rnd.NextSingle() - 0.5f, rnd.NextSingle() * 0.1f) * 200 - centerGeom).ToArray(),
            Materials = [new BoundMaterial_s()],
            PolygonMaterialIndices = new byte[100],
        };
        geometry.Polygons = Enumerable.Range(0, 100).Select(i =>
        {
            var polygon = new BoundPolygonCapsule { capsuleIndex1 = (ushort)(i * 2), capsuleIndex2 = (ushort)(i * 2 + 1), capsuleRadius = 0.1f };
            polygon.Owner = geometry;
            polygon.Index = i;
            return (BoundPolygon)polygon;
        }).ToArray();
        return geometry;
    }

    [Theory]
    [InlineData(1.0f, 1)]
    [InlineData(999.98f, 1000)]
    [InlineData(-999.98f, -1000)]
    [InlineData(0.4f, 0)]
    [InlineData(40000f, 32767)]
    [InlineData(-40000f, -32767)]
    [InlineData(float.NaN, 0)] // Flat geometry has a quantum of 0.
    public void Vertices_are_rounded(float value, int expected)
    {
        var vertex = new BoundVertex_s(new Vector3(value));
        Assert.Equal((expected, expected, expected), (vertex.X, vertex.Y, vertex.Z));
        vertex = new BoundVertex_s { Vector = new Vector3(value) };
        Assert.Equal((expected, expected, expected), (vertex.X, vertex.Y, vertex.Z));
    }

    [Fact]
    public void Repeated_saves_keep_vertices_in_place()
    {
        var center = new Vector3(-300, -2000, 40);
        var bounds = SaveAndLoad(NewGeometry(center, center));
        var (vertices, quantum) = (bounds.Vertices, bounds.Quantum);
        for (int i = 0; i < 5; i++)
        {
            bounds = SaveAndLoad(bounds);
            Assert.Equal(quantum, bounds.Quantum);
            Assert.Equal(center, bounds.CenterGeom);
            Assert.Equal(vertices, bounds.Vertices);
        }
    }

    [Fact]
    public void Distant_centers_are_moved()
    {
        var geometry = NewGeometry(new Vector3(-300, -2000, 40), Vector3.Zero);
        var before = Positions(geometry);

        var saved = SaveAndLoad(geometry);

        Assert.InRange(saved.Quantum.Y, 0, 0.004f); // Would be 0.064.
        Assert.InRange(LargestMove(before, Positions(saved)), 0, 0.004f);
    }

    [Fact]
    public void Quantum_grows_when_a_vertex_is_moved_out_of_range()
    {
        var center = new Vector3(-300, -2000, 40);
        var bounds = SaveAndLoad(NewGeometry(center, center));
        bounds.Vertices[0] += new Vector3(150, 0, 0);
        var before = Positions(bounds);

        Assert.InRange(LargestMove(before, Positions(SaveAndLoad(bounds))), 0, 0.01f);
    }

    [Fact, Trait("Category", "GameData")]
    public void Game_vertices_stay_in_place()
    {
        static IEnumerable<BoundBVH> Flatten(Bounds? bounds) => bounds switch
        {
            BoundComposite composite => (composite.Children?.DataItems ?? []).SelectMany(Flatten),
            BoundBVH { Vertices: not null } geometry => [geometry],
            _ => [],
        };

        int count = 0, moved = 0, recentered = 0;
        var largest = 0f;
        foreach (var entry in GameData.Require().Sample(GameFormats.Get("ybn"), 200, 0))
        {
            var ybn = RpfFile.GetFile<YbnFile>(entry);
            if (ybn?.Bounds == null) continue;
            var before = Flatten(ybn.Bounds).Select(b => (Positions: Positions(b), b.CenterGeom)).ToList();
            var after = Flatten(Load(ybn.Save()).Bounds).ToList();
            Assert.Equal(before.Count, after.Count);
            for (int i = 0; i < after.Count; i++)
            {
                count++;
                var move = LargestMove(before[i].Positions, Positions(after[i]));
                largest = Math.Max(largest, move);
                if (move > 0) moved++;
                if (before[i].CenterGeom != after[i].CenterGeom) recentered++;
            }
        }
        TestContext.Current.TestOutputHelper?.WriteLine($"{count} geometries, {moved} moved, by up to {largest} m, {recentered} centers moved");
        Assert.True(count > 0);
        Assert.Equal(0, recentered);
        Assert.InRange(largest, 0, 0.001f);
    }
}
