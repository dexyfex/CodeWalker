using System.Numerics;
using CodeWalker.GameFiles;

namespace CodeWalkerLinuxParser;

/// <param name="Bounds">Number of bounds with a BVH, or that should have one.</param>
/// <param name="Broken">How many of those have polygons that (partly) can't be hit.</param>
/// <param name="LargestGap">How far a polygon sticks out of its BVH, in metres. Infinite when it isn't in the BVH at all.</param>
/// <param name="TooManyPolygons">How many have more polygons than a BVH can index. Those can only be fixed by splitting them.</param>
/// <param name="Cost">Highest estimated search cost of a BVH, relative to a rebuilt one.</param>
public sealed record BoundsCheckResult(int Bounds, int Broken, float LargestGap, int TooManyPolygons, double Cost);

/// <summary>
/// Finds collision BVHs that are worth rebuilding, which resaving a file does.
/// </summary>
public static class BoundsCheck
{
    // Vertices are quantized after the BVH is built, so in the game's own files they stick out by up to this much.
    private const float GapTolerance = 0.01f;

    // Below this a BVH has so few nodes that the differences don't matter.
    private const int MinPolygonsForCost = 50;

    public static BoundsCheckResult Check(GameFile file)
    {
        int count = 0, broken = 0, tooMany = 0;
        var largestGap = 0f;
        var cost = 1d;
        foreach (var bounds in GetBounds(file).SelectMany(Flatten).Distinct().OfType<BoundBVH>())
        {
            var polygons = bounds.Polygons?.Length ?? 0;
            if (polygons == 0) continue;
            count++;
            if (polygons > short.MaxValue)
            {
                tooMany++;
                continue;
            }

            var gap = GetLargestGap(bounds);
            if (gap > GapTolerance)
            {
                broken++;
                largestGap = Math.Max(largestGap, gap);
            }
            if ((bounds.BVH?.Nodes?.data_items is { Length: > 0 }) && (polygons >= MinPolygonsForCost))
            {
                var relative = GetCost(bounds.BVH) / GetCost(BVHBuilder.Build(bounds.GetBVHItems(), 4));
                if (double.IsFinite(relative)) cost = Math.Max(cost, relative);
            }
        }
        return new BoundsCheckResult(count, broken, largestGap, tooMany, cost);
    }

    private static IEnumerable<Bounds?> GetBounds(GameFile file)
    {
        switch (file)
        {
            case YbnFile ybn:
                return [ybn.Bounds];
            case YdrFile ydr:
                return [ydr.Drawable?.Bound];
            case YddFile ydd:
                return (ydd.Drawables ?? []).Select(d => d?.Bound);
            case YftFile { Fragment: { } fragment }:
                var drawables = (fragment.DrawableArray?.DataItems ?? []).Append(fragment.Drawable).Append(fragment.DrawableCloth);
                var group = fragment.PhysicsLODGroup;
                var lods = new[] { group?.PhysicsLOD1, group?.PhysicsLOD2, group?.PhysicsLOD3 }.OfType<FragPhysicsLOD>().ToList();
                drawables = drawables.Concat(lods.SelectMany(l => l.Children?.DataItems ?? []).SelectMany(c => new[] { c?.Drawable1, c?.Drawable2 }));
                return lods.SelectMany(l => new[] { l.Bound, l.Archetype1?.Bound, l.Archetype2?.Bound }).Concat(drawables.Select(d => d?.Bound));
            default:
                return [];
        }
    }

    private static IEnumerable<Bounds> Flatten(Bounds? bounds) => bounds switch
    {
        null => [],
        BoundComposite composite => (composite.Children?.DataItems ?? []).SelectMany(Flatten),
        _ => [bounds],
    };

    /// <summary>
    /// How far any polygon sticks out of the nodes that lead to it: that part is never found when searching the BVH.
    /// </summary>
    private static float GetLargestGap(BoundBVH bounds)
    {
        if (bounds.BVH?.Nodes?.data_items is not { } nodes) return float.PositiveInfinity;

        var quantum = bounds.BVH.Quantum.AsVector3();
        var center = bounds.BVH.BoundingBoxCenter.AsVector3();
        var count = Math.Min(nodes.Length, (int)bounds.BVH.Nodes.EntriesCount);
        var found = new bool[bounds.Polygons.Length];
        var parents = new Stack<(int End, Vector3 Min, Vector3 Max)>(); // Boxes are what's left inside all parents.
        var gap = 0f;
        for (int i = 0; i < count; i++)
        {
            while (parents.TryPeek(out var ended) && (ended.End <= i)) parents.Pop();

            var node = nodes[i];
            var min = node.Min * quantum + center;
            var max = node.Max * quantum + center;
            if (parents.TryPeek(out var parent))
            {
                min = Vector3.Max(min, parent.Min);
                max = Vector3.Min(max, parent.Max);
            }
            if (node.ItemCount <= 0)
            {
                parents.Push((i + node.ItemId, min, max));
                continue;
            }
            for (int p = Math.Max((int)node.ItemId, 0); p < Math.Min(node.ItemId + node.ItemCount, found.Length); p++)
            {
                found[p] = true;
                var (polyMin, polyMax) = GetShapeBox(bounds, bounds.Polygons[p]);
                var outside = Vector3.Max(min - polyMin, polyMax - max);
                gap = Math.Max(gap, Math.Max(outside.X, Math.Max(outside.Y, outside.Z)));
            }
        }
        return Array.IndexOf(found, false) >= 0 ? float.PositiveInfinity : gap;
    }

    private static (Vector3 Min, Vector3 Max) GetShapeBox(BoundGeometry bounds, BoundPolygon polygon)
    {
        var box = bounds.GetLocalBox(polygon);
        if (polygon is BoundPolygonCylinder cylinder)
        {
            // GetLocalBox adds the radius on every side, but the game's own BVHs are only as large as the cylinder is.
            var axis = bounds.GetVertex(cylinder.cylinderIndex2) - bounds.GetVertex(cylinder.cylinderIndex1);
            if (axis.LengthSquared() > 0)
            {
                axis = Vector3.Normalize(axis);
                var extent = Vector3.SquareRoot(Vector3.Max(Vector3.One - axis * axis, Vector3.Zero));
                var excess = (Vector3.One - extent) * cylinder.cylinderRadius;
                return (box.Minimum + excess, box.Maximum - excess);
            }
        }
        return (box.Minimum, box.Maximum);
    }

    /// <summary>
    /// Surface area heuristic: nodes are searched about in proportion to their area. So this estimates how many nodes and
    /// polygons get tested per search.
    /// </summary>
    private static double GetCost(BVH bvh)
    {
        var quantum = bvh.Quantum.AsVector3();
        var nodes = bvh.Nodes!.data_items.AsSpan(0, Math.Min(bvh.Nodes.data_items.Length, (int)bvh.Nodes.EntriesCount));
        double Area(in BVHNode_s node)
        {
            var size = (node.Max - node.Min) * quantum;
            return (double)size.X * size.Y + (double)size.Y * size.Z + (double)size.Z * size.X;
        }

        var cost = 0d;
        foreach (ref readonly var node in nodes)
        {
            cost += Area(node) * Math.Max((int)node.ItemCount, 1);
        }
        return cost / Area(nodes[0]);
    }
}
