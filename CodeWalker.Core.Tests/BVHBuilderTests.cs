using System.Numerics;
using CodeWalker.GameFiles;
using CodeWalker.Mathematics;

namespace CodeWalker.Core.Tests;

/// <summary>
/// BVHBuilder makes the BVHs that are saved in bounds, which the game uses for collisions. An item missing
/// from its node's box or from the tree is something you fall through, so that's what these check.
/// </summary>
public class BVHBuilderTests
{
    private const int GeometryThreshold = 4;
    private const int CompositeThreshold = 1;

    private static Vector3 Xyz(Vector4 v) => new(v.X, v.Y, v.Z);

    private static List<BVHBuilderItem> RandomItems(int count, int seed = 1)
    {
        var rnd = new Random(seed);
        Vector3 Next(float scale) => new Vector3(rnd.NextSingle(), rnd.NextSingle(), rnd.NextSingle()) * scale;
        return Enumerable.Range(0, count).Select(i =>
        {
            var min = Next(100) + new Vector3(500, -2000, 30);
            return new BVHBuilderItem { Min = min, Max = min + Next(5), Index = i };
        }).ToList();
    }

    /// <summary>
    /// Checks everything the game relies on to find items. boxes are by the item index that leaves refer to.
    /// The default tolerance is only for float error, and is less than a quantum in the tests that use it.
    /// </summary>
    private static string? Invalid(BVH bvh, (Vector3 Min, Vector3 Max)?[] boxes, int threshold, float tolerance = 5e-4f)
    {
        var nodes = bvh.Nodes!.data_items;
        var count = (int)bvh.Nodes.EntriesCount;
        var quantum = Xyz(bvh.Quantum);
        var center = Xyz(bvh.BoundingBoxCenter);
        var slack = new Vector3(tolerance);
        var covered = new int[boxes.Length];

        // Returns the node after this one's subtree, having checked everything in it is in all the boxes above it.
        int Visit(int n, List<BVHNode_s> parents, ref string? error)
        {
            var node = nodes[n];
            parents.Add(node);
            var end = n + 1;
            if (node.ItemCount > 0)
            {
                if (node.ItemCount > threshold) error ??= $"node {n} has {node.ItemCount} items";
                for (int i = node.ItemId; i < node.ItemId + node.ItemCount; i++)
                {
                    if ((i < 0) || (i >= boxes.Length) || (boxes[i] is not { } box))
                    {
                        error ??= $"node {n} refers to missing item {i}";
                        continue;
                    }
                    covered[i]++;
                    foreach (var parent in parents)
                    {
                        var min = parent.Min * quantum + center - slack;
                        var max = parent.Max * quantum + center + slack;
                        if ((Vector3.Min(min, box.Min) != min) || (Vector3.Max(max, box.Max) != max))
                        {
                            error ??= $"item {i} ({box}) is outside a box above leaf {n} ({min}, {max})";
                        }
                    }
                }
            }
            else
            {
                var expectedEnd = n + node.ItemId;
                if ((node.ItemId < 3) || (expectedEnd > count)) error ??= $"node {n} has a subtree of {node.ItemId} nodes";
                while ((error == null) && (end < expectedEnd)) end = Visit(end, parents, ref error);
                if (end != expectedEnd) error ??= $"node {n}'s children end at {end}, not {expectedEnd}";
            }
            parents.RemoveAt(parents.Count - 1);
            return end;
        }

        string? error = null;
        var visited = Visit(0, [], ref error);
        if (error != null) return error;
        if (visited != count) return $"the root covers {visited} of {count} nodes";
        for (int i = 0; i < boxes.Length; i++)
        {
            if (covered[i] != (boxes[i] == null ? 0 : 1)) return $"item {i} is in {covered[i]} leaves";
        }

        // The trees' node ranges must hold every leaf once. The game's own aren't always in node order.
        var next = 0;
        foreach (var tree in bvh.Trees!.DataItems!.OrderBy(t => t.NodeIndex1))
        {
            if (tree.NodeIndex2 - tree.NodeIndex1 > BVHBuilder.MaxTreeNodeCount) return $"tree {tree} is too big";
            if (tree.NodeIndex1 < next) return $"tree {tree} overlaps the one before it";
            for (; next < tree.NodeIndex1; next++)
            {
                if (nodes[next].ItemCount > 0) return $"leaf {next} isn't in any tree";
            }
            var root = nodes[tree.NodeIndex1];
            if ((root.Min != tree.Min) || (root.Max != tree.Max)) return $"tree {tree} has another box than its root node";
            next = tree.NodeIndex2;
        }
        return next == count ? null : $"trees end at node {next} of {count}";
    }

    private static (Vector3, Vector3)?[] Boxes(IEnumerable<BVHBuilderItem?> items) => items.Select(i => i == null ? ((Vector3, Vector3)?)null : (i.Min, i.Max)).ToArray();

    /// <summary>
    /// Expected cost of finding what a small object touches: each node counts by its chance of being visited
    /// (its area relative to the root's), times the items to test in it.
    /// </summary>
    private static double Cost(BVH bvh)
    {
        double Area(BVHNode_s n)
        {
            var d = (n.Max - n.Min) * Xyz(bvh.Quantum);
            return (double)d.X * d.Y + (double)d.Y * d.Z + (double)d.Z * d.X;
        }
        var nodes = bvh.Nodes!.data_items.Take((int)bvh.Nodes.EntriesCount).ToList();
        return nodes.Sum(n => Area(n) * Math.Max((int)n.ItemCount, 1)) / Area(nodes[0]);
    }

    [Theory]
    [InlineData(1, GeometryThreshold)]
    [InlineData(4, GeometryThreshold)]
    [InlineData(5, GeometryThreshold)]
    [InlineData(300, GeometryThreshold)]
    [InlineData(5000, GeometryThreshold)]
    [InlineData(1, CompositeThreshold)]
    [InlineData(6, CompositeThreshold)]
    [InlineData(300, CompositeThreshold)]
    public void Every_item_can_be_found(int count, int threshold)
    {
        var items = RandomItems(count);
        var bvh = BVHBuilder.Build(items, threshold);
        Assert.Null(Invalid(bvh, Boxes(items), threshold));
    }

    [Fact]
    public void Geometry_items_are_reordered_by_leaf()
    {
        var original = RandomItems(200);
        var items = original.ToList();
        BVHBuilder.Build(items, GeometryThreshold);
        Assert.Equal(original.ToHashSet(), items.ToHashSet());
        Assert.Equal(Enumerable.Range(0, 200), items.Select(i => i.Index));
    }

    [Fact]
    public void Composite_items_keep_their_order_and_capacity()
    {
        var original = RandomItems(20);
        var items = original.ToList();
        var bvh = BVHBuilder.Build(items, CompositeThreshold);
        Assert.Equal(original, items);
        Assert.Equal(39u, bvh.Nodes!.EntriesCount); // A binary tree with 20 leaves.
        Assert.Equal(41, bvh.Nodes.data_items.Length);
        Assert.All(bvh.Nodes.data_items[39..], n => Assert.Equal(new BVHNode_s { ItemId = 1 }, n));
    }

    [Fact]
    public void Empty_composite_slots_are_skipped()
    {
        var items = RandomItems(10);
        items[0] = null!;
        items[7] = null!;
        var bvh = BVHBuilder.Build(items, CompositeThreshold);
        Assert.Null(Invalid(bvh, Boxes(items), CompositeThreshold));
        Assert.Equal(21, bvh.Nodes!.data_items.Length); // Capacity does count the empty slots.
    }

    [Theory]
    [InlineData(GeometryThreshold)]
    [InlineData(CompositeThreshold)]
    public void Identical_items_can_be_split(int threshold)
    {
        var items = Enumerable.Range(0, 50).Select(i => new BVHBuilderItem { Min = new(1, 2, 3), Max = new(4, 5, 6), Index = i }).ToList();
        var bvh = BVHBuilder.Build(items, threshold);
        Assert.Null(Invalid(bvh, Boxes(items), threshold));
    }

    [Fact]
    public void Header_describes_the_box()
    {
        var items = new List<BVHBuilderItem>
        {
            new() { Min = new(-10, 0, 5), Max = new(0, 20, 6) },
            new() { Min = new(0, 10, 7), Max = new(30, 40, 9) },
        };
        var bvh = BVHBuilder.Build(items, GeometryThreshold);
        Assert.Equal(new Vector3(-10, 0, 5), Xyz(bvh.BoundingBoxMin));
        Assert.Equal(new Vector3(30, 40, 9), Xyz(bvh.BoundingBoxMax));
        Assert.Equal(new Vector3(10, 20, 7), Xyz(bvh.BoundingBoxCenter));
        Assert.Equal(new Vector3(20, 20, 2) / 32767f, Xyz(bvh.Quantum));
        Assert.Equal(Vector3.One / Xyz(bvh.Quantum), Xyz(bvh.QuantumInverse));
    }

    [Fact]
    public void Unbuild_restores_the_leaves()
    {
        var items = RandomItems(1000);
        var bvh = BVHBuilder.Build(items, GeometryThreshold);
        var trees = BVHBuilder.Unbuild(bvh);
        Assert.Equal(bvh.Trees!.DataItems!.Length, trees.Length);

        static IEnumerable<int> Indices(BVHBuilderNode node)
            => (node.Items ?? []).Select(i => i.Index).Concat((node.Children ?? []).SelectMany(Indices));
        Assert.Equal(Enumerable.Range(0, 1000), trees.SelectMany(Indices));
    }

    private static IEnumerable<Bounds> Flatten(Bounds? bounds) => bounds switch
    {
        null => [],
        BoundComposite c => (c.Children?.DataItems ?? []).SelectMany(Flatten).Prepend(c),
        _ => [bounds],
    };

    /// <summary>
    /// The box around the polygon's actual shape, worked out separately from BoundPolygon.BoxMin/BoxMax, which BVHs
    /// are built from. Those are too big for most cylinders, which is safe but not what the game's own BVHs have.
    /// </summary>
    private static (Vector3 Min, Vector3 Max) ShapeBox(BoundPolygon polygon)
    {
        switch (polygon)
        {
            case BoundPolygonBox box:
                var stored = box.VertexPositions;
                var centre = stored.Aggregate((a, b) => a + b) / 4;
                var corners = stored.Concat(stored.Select(v => 2 * centre - v)).ToList();
                return (corners.Aggregate(Vector3.Min), corners.Aggregate(Vector3.Max));
            case BoundPolygonCylinder cylinder:
                var axis = Vector3.Normalize(cylinder.Vertex2 - cylinder.Vertex1);
                var extent = Vector3.SquareRoot(Vector3.Max(Vector3.One - axis * axis, Vector3.Zero)) * cylinder.cylinderRadius;
                return (Vector3.Min(cylinder.Vertex1, cylinder.Vertex2) - extent, Vector3.Max(cylinder.Vertex1, cylinder.Vertex2) + extent);
            default:
                return (polygon.BoxMin, polygon.BoxMax);
        }
    }

    private static BoundBVH NewGeometry(Vector3[] vertices, params BoundPolygon[] polygons)
    {
        var geometry = new BoundBVH
        {
            Margin = 0.005f,
            CenterGeom = new Vector3(100, 200, 30),
            Vertices = vertices,
            Polygons = polygons,
            PolygonMaterialIndices = new byte[polygons.Length],
        };
        for (int i = 0; i < polygons.Length; i++)
        {
            polygons[i].Owner = geometry;
            polygons[i].Index = i;
        }
        return geometry;
    }

    [Fact]
    public void Rotated_box_polygons_are_enclosed_whole()
    {
        // The 4 corners a box polygon stores: no two share an edge.
        var rotation = Quaternion.CreateFromYawPitchRoll(0.5f, 0.3f, 0.8f);
        Vector3 Corner(float x, float y, float z) => Vector3.Transform(new Vector3(x, y, z) * new Vector3(4, 1, 0.5f), rotation);
        var geometry = NewGeometry([Corner(-1, -1, -1), Corner(1, 1, -1), Corner(1, -1, 1), Corner(-1, 1, 1)],
            new BoundPolygonBox { boxIndex1 = 0, boxIndex2 = 1, boxIndex3 = 2, boxIndex4 = 3 });

        var corners = (from x in new[] { -1, 1 } from y in new[] { -1, 1 } from z in new[] { -1, 1 } select Corner(x, y, z) + geometry.CenterGeom).ToList();
        var min = corners.Aggregate(Vector3.Min);
        var max = corners.Aggregate(Vector3.Max);
        var box = geometry.Polygons[0];
        Assert.True((box.BoxMin - min).Length() < 1e-4f, $"expected {min}, got {box.BoxMin}");
        Assert.True((box.BoxMax - max).Length() < 1e-4f, $"expected {max}, got {box.BoxMax}");

        geometry.BuildBVH();
        Assert.True((geometry.BoxMin - min).Length() < 1e-4f); // Like in the game's files, only triangles are padded.
        Assert.True((geometry.BoxMax - max).Length() < 1e-4f);
    }

    [Fact]
    public void Triangles_are_padded_by_the_margin_once()
    {
        var geometry = NewGeometry([new(0, 0, 0), new(10, 0, 0), new(0, 10, 2)], new BoundPolygonTriangle { vertIndex1 = 0, vertIndex2 = 1, vertIndex3 = 2 });
        for (int i = 0; i < 3; i++) // Every save rebuilds the BVH, which mustn't grow it each time.
        {
            geometry.BuildBVH();
            Assert.True((geometry.BoxMin - new Vector3(99.995f, 199.995f, 29.995f)).Length() < 1e-4f, $"build {i}: {geometry.BoxMin}");
            Assert.True((geometry.BoxMax - new Vector3(110.005f, 210.005f, 32.005f)).Length() < 1e-4f, $"build {i}: {geometry.BoxMax}");
        }
    }

    [Fact]
    public void Transform_is_not_included()
    {
        // Vertices are saved without the transform a composite gives its child, so the BVH has to be as well.
        BoundBVH Create() => NewGeometry([new(0, 0, 0), new(10, 0, 0), new(0, 10, 2), new(0, 0, 3)],
            new BoundPolygonTriangle { vertIndex1 = 0, vertIndex2 = 1, vertIndex3 = 2 },
            new BoundPolygonBox { boxIndex1 = 0, boxIndex2 = 1, boxIndex3 = 2, boxIndex4 = 3 },
            new BoundPolygonSphere { sphereIndex = 1, sphereRadius = 2 },
            new BoundPolygonCapsule { capsuleIndex1 = 0, capsuleIndex2 = 2, capsuleRadius = 3 },
            new BoundPolygonCylinder { cylinderIndex1 = 1, cylinderIndex2 = 3, cylinderRadius = 4 });

        var still = Create();
        foreach (var polygon in still.Polygons)
        {
            var box = still.GetLocalBox(polygon); // Without a transform, the same as the polygon's own box.
            Assert.True((box.Minimum - polygon.BoxMin).Length() < 1e-4f, $"{polygon}: expected {polygon.BoxMin}, got {box.Minimum}");
            Assert.True((box.Maximum - polygon.BoxMax).Length() < 1e-4f, $"{polygon}: expected {polygon.BoxMax}, got {box.Maximum}");
        }
        still.BuildBVH();

        var moved = Create();
        moved.Transform = Matrix4x4.CreateRotationZ(1) * Matrix4x4.CreateTranslation(500, 0, 0);
        Matrix4x4.Invert(moved.Transform, out var inverse);
        moved.TransformInv = inverse;
        moved.BuildBVH();
        Assert.Equal(still.BoxMin, moved.BoxMin);
        Assert.Equal(still.BoxMax, moved.BoxMax);
        Assert.Equal(still.BVH!.Nodes!.data_items, moved.BVH!.Nodes!.data_items);
    }

    [Fact]
    public void Nodes_are_quantized_outwards()
    {
        // The whole box is -100 to 100, so a quantum is 100 / 32767, and the inner sides fall between two quanta.
        var items = new List<BVHBuilderItem>
        {
            new() { Min = new(-100), Max = new(-50.001f), Index = 0 },
            new() { Min = new(33.333f), Max = new(100), Index = 1 },
        };
        var nodes = BVHBuilder.Build(items, CompositeThreshold).Nodes!.data_items;
        var first = nodes.Single(n => (n.ItemCount == 1) && (n.ItemId == 0));
        var second = nodes.Single(n => (n.ItemCount == 1) && (n.ItemId == 1));
        Assert.Equal((-32767, -16383), (first.MinX, first.MaxX)); // From -16383.8
        Assert.Equal((10922, 32767), (second.MinX, second.MaxX)); // From 10922.2
    }

    [Fact]
    public void Splits_keep_boxes_small()
    {
        // 9 items together and one far away: an even split would put the far one in a box with 4 of the others.
        var items = Enumerable.Range(0, 9).Select(i => new Vector3(i % 3, i / 3, 0)).Append(new Vector3(100, 1, 0))
            .Select((p, i) => new BVHBuilderItem { Min = p, Max = p + new Vector3(0.5f), Index = i }).ToList();
        var far = items[9];
        var bvh = BVHBuilder.Build(items, GeometryThreshold);
        Assert.Null(Invalid(bvh, Boxes(items), GeometryThreshold, 0.002f));
        var leaf = bvh.Nodes!.data_items.Single(n => (n.ItemCount > 0) && (far.Index >= n.ItemId) && (far.Index < n.ItemId + n.ItemCount));
        Assert.Equal(1, leaf.ItemCount);
    }

    [Fact]
    public void Node_count_fits_the_node_indices()
    {
        // Groups of 7 that are mostly best split one item at a time, which makes 32887 nodes: more than a short can index.
        var items = Enumerable.Range(0, 32767).Select(i =>
        {
            var group = i / 7;
            var size = MathF.Pow(3, i % 7) * 0.01f;
            var min = new Vector3(group % 17, group / 17 % 17, group / 289) * 1000 + new Vector3(size);
            return new BVHBuilderItem { Min = min, Max = min + new Vector3(size), Index = i };
        }).ToList();
        var bvh = BVHBuilder.Build(items, GeometryThreshold);
        Assert.InRange(bvh.Nodes!.EntriesCount, 1u, 32767u);
        Assert.Null(Invalid(bvh, Boxes(items), GeometryThreshold, 0.02f));
    }

    [Fact]
    public void Flat_BVHs_get_valid_nodes()
    {
        var items = RandomItems(20);
        foreach (var item in items) item.Min.Z = item.Max.Z = 5;
        var bvh = BVHBuilder.Build(items, CompositeThreshold);
        Assert.Null(Invalid(bvh, Boxes(items), CompositeThreshold));
        Assert.All(bvh.Nodes!.data_items, n => Assert.Equal((0, 0), (n.MinZ, n.MaxZ)));
    }

    /// <summary>
    /// Rebuilds the BVHs in the game's own .ybn files. Most aren't split exactly like Rockstar's, so the
    /// nodes aren't compared one by one. Instead both must hold the whole shape of every item, which also shows
    /// that the check matches what the game accepts, and ours must be about as quick to search.
    /// </summary>
    [Fact, Trait("Category", "GameData")]
    public void Original_and_rebuilt_game_BVHs_hold_every_item()
    {
        const float originalTolerance = 0.01f; // For vertices, which the game quantized after building the BVH.
        const float rebuiltTolerance = 0.002f; // For float error, at a few kilometres from the origin.
        var errors = new List<string>();
        var stats = new Dictionary<string, List<(bool Identical, double CostRatio)>> { ["composite"] = [], ["geometry"] = [] };

        void Check(string kind, string name, int threshold, Func<BVH?> bvh, Func<(Vector3, Vector3)?[]> boxes, Action rebuild)
        {
            var original = bvh()!;
            var originalError = Invalid(original, boxes(), threshold, originalTolerance);
            if (originalError != null) errors.Add($"{name}: original {kind}: {originalError}");

            rebuild(); // Reorders polygons, so take the boxes again.
            var rebuilt = bvh()!;
            var rebuiltError = Invalid(rebuilt, boxes(), threshold, rebuiltTolerance);
            if (rebuiltError != null) errors.Add($"{name}: rebuilt {kind}: {rebuiltError}");

            // Composites have one item per leaf, so whatever the splits are these are the same.
            if ((threshold == CompositeThreshold)
                && ((original.Nodes!.EntriesCount != rebuilt.Nodes!.EntriesCount) || (original.Nodes.data_items.Length != rebuilt.Nodes.data_items.Length)))
            {
                errors.Add($"{name}: composite node count or capacity changed");
            }
            stats[kind].Add((original.Nodes!.data_items.SequenceEqual(rebuilt.Nodes!.data_items), Cost(rebuilt) / Cost(original)));
        }

        foreach (var entry in GameData.Require().Sample(GameFormats.Get("ybn"), 200, 0))
        {
            // Composites come before their children, so they're checked with the children's original boxes.
            foreach (var bounds in Flatten(RpfFile.GetFile<YbnFile>(entry)?.Bounds))
            {
                if (bounds is BoundComposite { BVH: not null } composite)
                {
                    Check("composite", entry.Path, CompositeThreshold, () => composite.BVH, () => composite.Children.DataItems.Select(child =>
                    {
                        if (child == null) return ((Vector3, Vector3)?)null;
                        var box = new BoundingBox(child.BoxMin, child.BoxMax).Transform(child.Transform);
                        return (box.Minimum, box.Maximum);
                    }).ToArray(), composite.BuildBVH);
                }
                else if (bounds is BoundBVH { BVH: not null, Polygons.Length: > 0 } geometry)
                {
                    Check("geometry", entry.Path, GeometryThreshold, () => geometry.BVH,
                        () => geometry.Polygons.Select(p => ((Vector3, Vector3)?)ShapeBox(p)).ToArray(), () => geometry.BuildBVH(false));
                }
            }
        }

        foreach (var (kind, list) in stats)
        {
            Assert.NotEmpty(list);
            var ratios = list.Select(s => s.CostRatio).Where(double.IsFinite).Order().ToList();
            TestContext.Current.TestOutputHelper?.WriteLine(
                $"{kind}: {list.Count} BVHs, {list.Count(s => s.Identical)} identical to the game's, median cost {ratios[ratios.Count / 2]:F2}x the game's");
            Assert.InRange(ratios[ratios.Count / 2], 0, 1.15); // Splitting without regard for box sizes gives over 2 for geometry.
        }
        Assert.True(errors.Count == 0, $"{errors.Count} problems:\n" + string.Join("\n", errors.Take(20)));
    }
}
