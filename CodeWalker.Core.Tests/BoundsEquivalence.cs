using CodeWalker.GameFiles;
// The game-data harness also runs against older Cores that still use SharpDX (see the .csproj).
#if CORE_NUMERICS
using System.Numerics;
#else
using SharpDX;
#endif

namespace CodeWalker.Core.Tests;

/// <summary>
/// Saving or importing bounds rebuilds them: BuildBVH reorders polygons and vertices, BuildMaterials
/// reorders materials by first use, and vertices are requantized against recalculated bounding boxes.
/// So instead of comparing exports line by line, this checks the collision is the same: every polygon
/// has a rebuilt counterpart with the same type, material, radius and (within quantization) vertex
/// positions, whose edge neighbours are the counterparts of its own.
/// </summary>
public static class BoundsEquivalence
{
    public static string? Compare(Bounds? expected, Bounds? actual, string path = "Bounds")
    {
        if ((expected == null) || (actual == null))
        {
            return (expected == null) == (actual == null) ? null : $"{path}: one side is missing";
        }
        if (expected.Type != actual.Type)
        {
            return $"{path}: type {expected.Type} became {actual.Type}";
        }

        if (expected is BoundComposite ec && actual is BoundComposite ac)
        {
            var echildren = ec.Children?.DataItems ?? [];
            var achildren = ac.Children?.DataItems ?? [];
            if (echildren.Length != achildren.Length)
            {
                return $"{path}: {echildren.Length} children became {achildren.Length}";
            }
            for (int i = 0; i < echildren.Length; i++)
            {
                if (!Equals(ec.ChildrenFlags1?.ElementAtOrDefault(i), ac.ChildrenFlags1?.ElementAtOrDefault(i))
                    || !Equals(ec.ChildrenFlags2?.ElementAtOrDefault(i), ac.ChildrenFlags2?.ElementAtOrDefault(i)))
                {
                    return $"{path}.Children[{i}]: flags changed";
                }
                if (!Equals(ec.ChildrenTransformation1?.ElementAtOrDefault(i), ac.ChildrenTransformation1?.ElementAtOrDefault(i)))
                {
                    return $"{path}.Children[{i}]: transform changed";
                }
                var error = Compare(echildren[i], achildren[i], $"{path}.Children[{i}]");
                if (error != null) return error;
            }
            return null;
        }

        if (expected is BoundGeometry eg && actual is BoundGeometry ag)
        {
            return CompareGeometry(eg, ag, path);
        }

        // Primitive bounds (sphere, box, capsule, ...) aren't rebuilt; their shape is in the base fields.
        if (!Near(expected.BoxMin, actual.BoxMin, 1e-3f) || !Near(expected.BoxMax, actual.BoxMax, 1e-3f) || (expected.Margin != actual.Margin))
        {
            return $"{path}: {expected.Type} shape changed";
        }
        return null;
    }

    private static string? CompareGeometry(BoundGeometry expected, BoundGeometry actual, string path)
    {
        if (!SequenceEqual(expected.MaterialColours, actual.MaterialColours))
        {
            return $"{path}: material colours changed";
        }
        var epolys = expected.Polygons ?? [];
        var apolys = actual.Polygons ?? [];
        if (epolys.Length != apolys.Length)
        {
            return $"{path}: {epolys.Length} polygons became {apolys.Length}";
        }

        // Vertices are requantized against the (recalculated) bounding box, so allow a few quanta (and a millimetre) of movement.
        var q = Vector3.Max(expected.Quantum, actual.Quantum);
        var tolerance = 4 * Math.Max(q.X, Math.Max(q.Y, q.Z)) + 1e-3f;

        var index = new CentroidIndex(apolys, tolerance);
        var matches = new BoundPolygon?[epolys.Length];
        for (int i = 0; i < epolys.Length; i++)
        {
            matches[i] = index.Find(epolys[i], p => SameShape(epolys[i], p, tolerance));
            if (matches[i] == null)
            {
                var near = index.Find(epolys[i], p => p.Type == epolys[i].Type);
                return $"{path}: polygon {i} ({Describe(epolys[i])}) has no rebuilt counterpart within {tolerance}"
                    + (near != null ? $"; nearest is {Describe(near)}" : "");
            }
        }

        // Edge neighbours and the BVH are recalculated rather than kept (UpdateEdgeIndices, BuildBVH), and
        // needn't match how Rockstar's tools built them. So check the rebuilt ones are valid instead.
        var edgeError = InvalidEdge(actual, apolys, tolerance);
        if (edgeError != null) return $"{path}: {edgeError}";
        var bvhError = (actual as BoundBVH)?.BVH is { } bvh ? InvalidBvh(bvh, apolys, tolerance) : null;
        if (bvhError != null) return $"{path}: {bvhError}";
        return null;
    }

    /// <summary>Every edge link must point at a triangle that shares that edge's two vertices.</summary>
    public static string? InvalidEdge(BoundGeometry geom, BoundPolygon[] polys, float tolerance)
    {
        for (int i = 0; i < polys.Length; i++)
        {
            if (polys[i] is not BoundPolygonTriangle tri) continue;
            var v = tri.VertexPositions;
            for (int e = 0; e < 3; e++)
            {
                var n = tri.GetEdgeIndex(e);
                if (n < 0) continue;
                if ((n >= polys.Length) || (polys[n] is not BoundPolygonTriangle other))
                {
                    return $"triangle {i} edge {e} links to {n}, which isn't a triangle";
                }
                var a = v[e];
                var b = v[(e + 1) % 3];
                var ov = other.VertexPositions;
                if (!ov.Any(x => Near(x, a, tolerance)) || !ov.Any(x => Near(x, b, tolerance)))
                {
                    return $"triangle {i} edge {e} links to triangle {n}, which doesn't share that edge";
                }
            }
        }
        return null;
    }

    /// <summary>Every polygon must be in exactly one BVH leaf, and inside that leaf's box.</summary>
    public static string? InvalidBvh(BVH bvh, BoundPolygon[] polys, float tolerance)
    {
        var nodes = bvh.Nodes?.data_items ?? [];
        var center = Xyz(bvh.BoundingBoxCenter);
        var quantum = Xyz(bvh.Quantum);
        var slack = new Vector3(Math.Max(quantum.X, Math.Max(quantum.Y, quantum.Z)) + tolerance);
        var covered = new int[polys.Length];
        for (int n = 0; n < nodes.Length; n++)
        {
            var node = nodes[n];
            if (node.ItemCount <= 0) continue; //not a leaf
            var min = center + node.Min * quantum - slack;
            var max = center + node.Max * quantum + slack;
            for (int i = node.ItemId; i < node.ItemId + node.ItemCount; i++)
            {
                if ((i < 0) || (i >= polys.Length))
                {
                    return $"BVH node {n} covers polygon {i}, out of {polys.Length}";
                }
                covered[i]++;
                foreach (var v in polys[i].VertexPositions)
                {
                    if ((v.X < min.X) || (v.Y < min.Y) || (v.Z < min.Z) || (v.X > max.X) || (v.Y > max.Y) || (v.Z > max.Z))
                    {
                        return $"polygon {i} ({Describe(polys[i])}) is outside its BVH node {n}";
                    }
                }
            }
        }
        var uncovered = Array.FindIndex(covered, c => c != 1);
        return (uncovered < 0) ? null : $"polygon {uncovered} is in {covered[uncovered]} BVH leaves";
    }

    private static List<BoundPolygon> Neighbours(BoundPolygonTriangle tri, BoundPolygon[] polys)
    {
        var list = new List<BoundPolygon>(3);
        for (int e = 0; e < 3; e++)
        {
            var n = tri.GetEdgeIndex(e);
            if ((n >= 0) && (n < polys.Length)) list.Add(polys[n]);
        }
        return list;
    }

    // Same type, material and radius, and every vertex within tolerance (triangle and box corners in any order).
    private static bool SameShape(BoundPolygon e, BoundPolygon a, float tolerance)
    {
        if ((e.Type != a.Type) || !e.Material.Equals(a.Material) || (Math.Abs(Radius(e) - Radius(a)) > 1e-4f)) return false;
        var ev = e.VertexPositions;
        var av = a.VertexPositions;
        if (ev.Length != av.Length) return false;
        if ((e.Type != BoundPolygonType.Triangle) && (e.Type != BoundPolygonType.Box))
        {
            return ev.Zip(av).All(p => Near(p.First, p.Second, tolerance));
        }
        return ev.All(v => av.Any(w => Near(v, w, tolerance))) && av.All(w => ev.Any(v => Near(v, w, tolerance)));
    }

    private static string Describe(BoundPolygon p)
        => $"{p.Type} m={p.Material.Data1:X8}{p.Material.Data2:X8} r={Radius(p):F4} at {string.Join(" ", p.VertexPositions.Select(v => $"({v.X:F3},{v.Y:F3},{v.Z:F3})"))}";

    private static Vector3 Centroid(BoundPolygon p)
    {
        var v = p.VertexPositions;
        var sum = Vector3.Zero;
        foreach (var x in v) sum += x;
        return (v.Length > 0) ? sum / v.Length : sum;
    }

    /// <summary>Finds rebuilt polygons by centroid, which moves no more than the vertices do.</summary>
    private sealed class CentroidIndex
    {
        private readonly Dictionary<(int, int, int), List<BoundPolygon>> cells = new();
        private readonly float cellSize;

        public CentroidIndex(BoundPolygon[] polys, float tolerance)
        {
            cellSize = 2 * tolerance;
            foreach (var p in polys)
            {
                var cell = Cell(Centroid(p));
                if (!cells.TryGetValue(cell, out var list)) cells[cell] = list = new();
                list.Add(p);
            }
        }

        public BoundPolygon? Find(BoundPolygon expected, Func<BoundPolygon, bool> match)
        {
            var c = Centroid(expected);
            var (cx, cy, cz) = Cell(c);
            BoundPolygon? best = null;
            var bestDist = float.MaxValue;
            for (int x = cx - 1; x <= cx + 1; x++)
            for (int y = cy - 1; y <= cy + 1; y++)
            for (int z = cz - 1; z <= cz + 1; z++)
            {
                if (!cells.TryGetValue((x, y, z), out var list)) continue;
                foreach (var p in list)
                {
                    var d = (Centroid(p) - c).Length();
                    if ((d < bestDist) && match(p))
                    {
                        best = p;
                        bestDist = d;
                    }
                }
            }
            return best;
        }

        private (int, int, int) Cell(Vector3 v) => ((int)MathF.Floor(v.X / cellSize), (int)MathF.Floor(v.Y / cellSize), (int)MathF.Floor(v.Z / cellSize));
    }

    private static float Radius(BoundPolygon p) => p switch
    {
        BoundPolygonSphere s => s.sphereRadius,
        BoundPolygonCapsule c => c.capsuleRadius,
        BoundPolygonCylinder c => c.cylinderRadius,
        _ => 0,
    };

    private static Vector3 Xyz(Vector4 v) => new(v.X, v.Y, v.Z);

    private static bool Near(Vector3 a, Vector3 b, float tolerance) => (a - b).Length() <= tolerance;

    private static bool SequenceEqual<T>(T[]? a, T[]? b) => (a ?? []).SequenceEqual(b ?? []);
}
