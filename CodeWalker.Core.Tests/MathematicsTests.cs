using System.Numerics;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using CodeWalker.Mathematics;
using Dx = SharpDX;

namespace CodeWalker.Core.Tests;

/// <summary>
/// CodeWalker.Mathematics replaces the SharpDX math types, so check it against SharpDX on random inputs:
/// the same layouts, the same intersection results and distances, and the same colour and half packing.
/// Delete along with SharpDX.
/// </summary>
public class MathematicsTests
{
    private const int Count = 20000;

    private static Random NewRandom() => new(1234);

    private static float Next(Random random, float range = 10f)
    {
        // Occasionally exactly zero, to reach the parallel-ray branches.
        return random.Next(16) == 0 ? 0f : (float)((random.NextDouble() * 2.0 - 1.0) * range);
    }

    private static Vector3 NextVector(Random random, float range = 10f) => new(Next(random, range), Next(random, range), Next(random, range));

    private static BoundingBox NextBox(Random random)
    {
        var a = NextVector(random);
        var b = a + new Vector3(Math.Abs(Next(random, 5f)), Math.Abs(Next(random, 5f)), Math.Abs(Next(random, 5f)));
        return new(a, b);
    }

    private static BoundingSphere NextSphere(Random random) => new(NextVector(random), Math.Abs(Next(random, 5f)));

    private static Ray NextRay(Random random) => new(NextVector(random, 15f), NextVector(random, 1f));

    private static Quaternion NextQuaternion(Random random) => Quaternion.Normalize(new(Next(random, 1f), Next(random, 1f), Next(random, 1f), Next(random, 1f) + 1.5f));

    private static byte[] Bits<T>(T value) where T : unmanaged => MemoryMarshal.AsBytes(new ReadOnlySpan<T>(in value)).ToArray();

    private static void AssertClose(Matrix4x4 expected, Matrix4x4 actual, float tolerance = 1e-5f)
    {
        for (int r = 0; r < 4; r++)
        for (int c = 0; c < 4; c++)
        {
            var e = expected[r, c];
            var a = actual[r, c];
            Assert.True(Math.Abs(e - a) <= tolerance * Math.Max(1f, Math.Abs(e)), $"M{r + 1}{c + 1}: expected {e}, got {a}");
        }
    }

    private static void AssertClose(Quaternion expected, Quaternion actual, float tolerance = 1e-5f)
    {
        Assert.True((expected - actual).Length() <= tolerance, $"expected {expected}, got {actual}");
    }

    [Fact]
    public void Layouts_match_SharpDX()
    {
        Assert.Equal(Unsafe.SizeOf<Dx.BoundingBox>(), Unsafe.SizeOf<BoundingBox>());
        Assert.Equal(Unsafe.SizeOf<Dx.BoundingSphere>(), Unsafe.SizeOf<BoundingSphere>());
        Assert.Equal(Unsafe.SizeOf<Dx.Ray>(), Unsafe.SizeOf<Ray>());
        Assert.Equal(Unsafe.SizeOf<Dx.Color>(), Unsafe.SizeOf<Color>());
        Assert.Equal(Unsafe.SizeOf<Dx.Color4>(), Unsafe.SizeOf<Color4>());
        Assert.Equal(Unsafe.SizeOf<Dx.Half2>(), Unsafe.SizeOf<Half2>());
        Assert.Equal(Unsafe.SizeOf<Dx.Half4>(), Unsafe.SizeOf<Half4>());

        var box = new Dx.BoundingBox(new(1, 2, 3), new(4, 5, 6)).ToNumerics();
        Assert.Equal(new Vector3(1, 2, 3), box.Minimum);
        Assert.Equal(new Vector3(4, 5, 6), box.Maximum);
        var sphere = new Dx.BoundingSphere(new(1, 2, 3), 4).ToNumerics();
        Assert.Equal((new Vector3(1, 2, 3), 4f), (sphere.Center, sphere.Radius));
        var ray = new Dx.Ray(new(1, 2, 3), new(4, 5, 6)).ToNumerics();
        Assert.Equal((new Vector3(1, 2, 3), new Vector3(4, 5, 6)), (ray.Position, ray.Direction));
        var color = new Dx.Color(1, 2, 3, 4).ToNumerics();
        Assert.Equal((1, 2, 3, 4), (color.R, color.G, color.B, color.A));
        var color4 = new Dx.Color4(1, 2, 3, 4).ToNumerics();
        Assert.Equal((1f, 2f, 3f, 4f), (color4.Red, color4.Green, color4.Blue, color4.Alpha));
        var matrix = new Dx.Matrix(Enumerable.Range(1, 16).Select(i => (float)i).ToArray()).ToNumerics();
        Assert.Equal((1f, 2f, 5f, 16f), (matrix.M11, matrix.M12, matrix.M21, matrix.M44));
        var plane = new Dx.Plane(1, 2, 3, 4).ToNumerics();
        Assert.Equal((new Vector3(1, 2, 3), 4f), (plane.Normal, plane.D));
        Assert.Equal([0, 1, 2], Enum.GetValues<Dx.ContainmentType>().Select(v => (int)v));
        Assert.Equal(Enum.GetNames<Dx.ContainmentType>(), Enum.GetNames<ContainmentType>());
    }

    [Fact]
    public void Ray_intersections_match_SharpDX()
    {
        var random = NewRandom();
        int boxHits = 0, sphereHits = 0, triangleHits = 0, planeHits = 0;
        for (int i = 0; i < Count; i++)
        {
            var ray = NextRay(random);
            var box = NextBox(random);
            var sphere = NextSphere(random);
            var (v1, v2, v3) = (NextVector(random), NextVector(random), NextVector(random));
            var plane = new Plane(Vector3.Normalize(NextVector(random) + new Vector3(0.1f)), Next(random));
            var dxRay = ray.ToSharpDX();
            var dxBox = box.ToSharpDX();
            var dxSphere = sphere.ToSharpDX();
            var (d1, d2, d3) = (v1.ToSharpDX(), v2.ToSharpDX(), v3.ToSharpDX());
            var dxPlane = plane.ToSharpDX();

            var hit = ray.Intersects(box, out float distance);
            Assert.Equal(dxRay.Intersects(ref dxBox, out float dxDistance), hit);
            Assert.Equal(dxDistance, distance);
            Assert.Equal(dxRay.Intersects(ref dxBox), ray.Intersects(box));
            Assert.Equal(hit, box.Intersects(ray));
            boxHits += hit ? 1 : 0;

            hit = ray.Intersects(sphere, out distance);
            Assert.Equal(dxRay.Intersects(ref dxSphere, out dxDistance), hit);
            Assert.Equal(dxDistance, distance);
            sphereHits += hit ? 1 : 0;

            hit = ray.Intersects(v1, v2, v3, out distance);
            Assert.Equal(dxRay.Intersects(ref d1, ref d2, ref d3, out dxDistance), hit);
            Assert.Equal(dxDistance, distance);
            triangleHits += hit ? 1 : 0;

            hit = ray.Intersects(plane, out Vector3 point);
            Assert.Equal(dxRay.Intersects(ref dxPlane, out Dx.Vector3 dxPoint), hit);
            Assert.Equal(dxPoint.ToNumerics(), point);
            planeHits += hit ? 1 : 0;
        }
        // Make sure both outcomes were exercised.
        Assert.All([boxHits, sphereHits, triangleHits, planeHits], hits => Assert.InRange(hits, 50, Count - 50));
    }

    [Fact]
    public void Volume_tests_match_SharpDX()
    {
        var random = NewRandom();
        for (int i = 0; i < Count; i++)
        {
            var box1 = NextBox(random);
            var box2 = NextBox(random);
            var sphere1 = NextSphere(random);
            var sphere2 = NextSphere(random);
            var point = NextVector(random);
            var (v1, v2, v3) = (NextVector(random), NextVector(random), NextVector(random));
            var (dxBox1, dxBox2) = (box1.ToSharpDX(), box2.ToSharpDX());
            var (dxSphere1, dxSphere2) = (sphere1.ToSharpDX(), sphere2.ToSharpDX());
            var dxPoint = point.ToSharpDX();
            var (d1, d2, d3) = (v1.ToSharpDX(), v2.ToSharpDX(), v3.ToSharpDX());

            Assert.Equal((int)dxBox1.Contains(ref dxPoint), (int)box1.Contains(point));
            Assert.Equal((int)dxBox1.Contains(ref dxBox2), (int)box1.Contains(box2));
            Assert.Equal(dxBox1.Intersects(ref dxBox2), box1.Intersects(box2));
            Assert.Equal(dxBox1.Intersects(ref dxSphere1), box1.Intersects(sphere1));
            Assert.Equal(dxSphere1.Intersects(ref dxBox1), sphere1.Intersects(box1));
            Assert.Equal(dxSphere1.Intersects(ref dxSphere2), sphere1.Intersects(sphere2));
            Assert.Equal(dxSphere1.Intersects(ref d1, ref d2, ref d3), sphere1.Intersects(v1, v2, v3));
            Assert.Equal((int)dxSphere1.Contains(ref dxPoint), (int)sphere1.Contains(point));
            Assert.Equal((int)dxSphere1.Contains(ref dxBox1), (int)sphere1.Contains(box1));

            Assert.Equal(Bits(Dx.BoundingBox.Merge(dxBox1, dxBox2)), Bits(BoundingBox.Merge(box1, box2)));
            Assert.Equal(Bits(Dx.BoundingBox.FromSphere(dxSphere1)), Bits(BoundingBox.FromSphere(sphere1)));
            Assert.Equal(Bits(Dx.BoundingSphere.FromBox(dxBox1)), Bits(BoundingSphere.FromBox(box1)));
            Assert.Equal(Bits(dxBox1.Center), Bits(box1.Center));
            Assert.Equal(Bits(dxBox1.Size), Bits(box1.Size));
            Assert.Equal((dxBox1.Width, dxBox1.Height, dxBox1.Depth), (box1.Width, box1.Height, box1.Depth));
            Assert.Equal(dxBox1.GetCorners().Select(c => c.ToNumerics()), box1.GetCorners());

            var points = new[] { v1, v2, v3, point };
            Assert.Equal(Bits(Dx.BoundingBox.FromPoints(points.Select(p => p.ToSharpDX()).ToArray())), Bits(BoundingBox.FromPoints(points)));
        }

        // Ties between +0 and -0 resolve the way SharpDX's comparisons do.
        var zeros = new[] { new Vector3(0f), new Vector3(-0f) };
        Assert.Equal(Bits(Dx.BoundingBox.FromPoints([zeros[0].ToSharpDX(), zeros[1].ToSharpDX()])), Bits(BoundingBox.FromPoints(zeros)));
    }

    [Fact]
    public void Color_matches_SharpDX()
    {
        var random = NewRandom();
        for (int i = 0; i < Count; i++)
        {
            var packed = (uint)random.NextInt64(0, 1L << 32);
            var bytes = new byte[4];
            random.NextBytes(bytes);
            var ints = Enumerable.Range(0, 4).Select(_ => random.Next(-300, 600)).ToArray();
            var floats = Enumerable.Range(0, 4).Select(_ => (float)(random.NextDouble() * 1.6 - 0.3)).ToArray();

            Assert.Equal(Bits(new Dx.Color(packed)), Bits(new Color(packed)));
            Assert.Equal(Bits(new Dx.Color((int)packed)), Bits(new Color((int)packed)));
            Assert.Equal(Bits(Dx.Color.FromBgra(packed)), Bits(Color.FromBgra(packed)));
            Assert.Equal(Bits(Dx.Color.FromBgra((int)packed)), Bits(Color.FromBgra((int)packed)));
            Assert.Equal(Bits(Dx.Color.FromAbgr(packed)), Bits(Color.FromAbgr(packed)));
            Assert.Equal(Bits(Dx.Color.FromAbgr((int)packed)), Bits(Color.FromAbgr((int)packed)));
            Assert.Equal(Bits(Dx.Color.FromRgba(packed)), Bits(Color.FromRgba(packed)));
            Assert.Equal(Bits(new Dx.Color(bytes[0], bytes[1], bytes[2], bytes[3])), Bits(new Color(bytes[0], bytes[1], bytes[2], bytes[3])));
            Assert.Equal(Bits(new Dx.Color(bytes[0], bytes[1], bytes[2])), Bits(new Color(bytes[0], bytes[1], bytes[2])));
            Assert.Equal(Bits(new Dx.Color(ints[0], ints[1], ints[2], ints[3])), Bits(new Color(ints[0], ints[1], ints[2], ints[3])));
            Assert.Equal(Bits(new Dx.Color(ints[0], ints[1], ints[2])), Bits(new Color(ints[0], ints[1], ints[2])));
            Assert.Equal(Bits(new Dx.Color(floats[0], floats[1], floats[2], floats[3])), Bits(new Color(floats[0], floats[1], floats[2], floats[3])));
            Assert.Equal(Bits(new Dx.Color(floats[0], floats[1], floats[2])), Bits(new Color(floats[0], floats[1], floats[2])));
            var vector = new Vector4(floats[0], floats[1], floats[2], floats[3]);
            Assert.Equal(Bits(new Dx.Color(vector.ToSharpDX())), Bits(new Color(vector)));

            var color = new Color(packed);
            var dxColor = new Dx.Color(packed);
            Assert.Equal(dxColor.ToRgba(), color.ToRgba());
            Assert.Equal(dxColor.ToBgra(), color.ToBgra());
            Assert.Equal(dxColor.ToAbgr(), color.ToAbgr());
            Assert.Equal(Bits(dxColor.ToVector4()), Bits(color.ToVector4()));
            Assert.Equal(Bits(dxColor.ToVector3()), Bits(color.ToVector3()));
            Assert.Equal(Bits(dxColor.ToColor4()), Bits(color.ToColor4()));
            Assert.Equal(Bits((Dx.Color4)dxColor), Bits((Color4)color));
            Assert.Equal(dxColor.ToString(), color.ToString());
        }
    }

    [Fact]
    public void Named_colors_match_SharpDX()
    {
        var ours = typeof(Color).GetFields(BindingFlags.Public | BindingFlags.Static).ToDictionary(f => f.Name, f => (Color)f.GetValue(null)!);
        var theirs = typeof(Dx.Color).GetFields(BindingFlags.Public | BindingFlags.Static).ToDictionary(f => f.Name, f => (Dx.Color)f.GetValue(null)!);
        Assert.Equal(theirs.Keys.Order(), ours.Keys.Order());
        Assert.All(theirs, pair => Assert.Equal(Bits(pair.Value), Bits(ours[pair.Key])));

        Assert.Equal(Bits(Dx.Color4.Black), Bits(Color4.Black));
        Assert.Equal(Bits(Dx.Color4.White), Bits(Color4.White));
    }

    [Fact]
    public void Color4_matches_SharpDX()
    {
        var random = NewRandom();
        for (int i = 0; i < Count; i++)
        {
            var packed = (uint)random.NextInt64(0, 1L << 32);
            // Include values outside 0-1, which ToRgba wraps rather than clamps.
            var f = Enumerable.Range(0, 8).Select(_ => (float)(random.NextDouble() * 1.6 - 0.3)).ToArray();

            Assert.Equal(Bits(new Dx.Color4(packed)), Bits(new Color4(packed)));
            Assert.Equal(Bits(new Dx.Color4((int)packed)), Bits(new Color4((int)packed)));

            var color = new Color4(f[0], f[1], f[2], f[3]);
            var other = new Color4(f[4], f[5], f[6], f[7]);
            var (dxColor, dxOther) = (color.ToSharpDX(), other.ToSharpDX());
            Assert.Equal(dxColor.ToRgba(), color.ToRgba());
            Assert.Equal(dxColor.ToBgra(), color.ToBgra());
            Assert.Equal(Bits(dxColor.ToVector4()), Bits(color.ToVector4()));
            Assert.Equal(Bits(Dx.Color4.Min(dxColor, dxOther)), Bits(Color4.Min(color, other)));
            Assert.Equal(Bits(Dx.Color4.Max(dxColor, dxOther)), Bits(Color4.Max(color, other)));
            Assert.Equal(Bits(dxColor + dxOther), Bits(color + other));
            Assert.Equal(Bits(dxColor - dxOther), Bits(color - other));
            Assert.Equal(Bits(dxColor * dxOther), Bits(color * other));
            Assert.Equal(Bits(dxColor * f[4]), Bits(color * f[4]));
            Assert.Equal(dxColor.ToString(), color.ToString());
        }
    }

    [Fact]
    public void Half_raw_bits_match_SharpDX()
    {
        for (int bits = 0; bits <= ushort.MaxValue; bits++)
        {
            var raw = (ushort)bits;
            var half4 = new Half4(raw, raw, raw, raw);
            Assert.Equal(Bits(new Dx.Half2(raw, raw)), Bits(new Half2(raw, raw)));
            Assert.Equal(Bits(new Dx.Half4(raw, raw, raw, raw)), Bits(half4));

            var dxFloat = (float)new Dx.Half(raw);
            var ourFloat = (float)half4.X;
            Assert.True(float.IsNaN(dxFloat) ? float.IsNaN(ourFloat) : dxFloat == ourFloat, $"0x{raw:X4}: SharpDX {dxFloat}, ours {ourFloat}");
        }
    }

    [Fact]
    public void Half_from_float_matches_SharpDX_for_values_a_half_can_hold()
    {
        // Values read from files and written back out (e.g. through XML) are exact halves, so these must match.
        for (int bits = 0; bits <= ushort.MaxValue; bits++)
        {
            var value = (float)BitConverter.UInt16BitsToHalf((ushort)bits);
            if (float.IsNaN(value)) continue;
            Assert.Equal(Bits(new Dx.Half2(value, value)), Bits(new Half2(value, value)));
        }
    }

    [Fact]
    public void Numerics_compat_matches_SharpDX()
    {
        Assert.Equal(Bits(Dx.Vector3.Up), Bits(Vector3.Up));
        Assert.Equal(Bits(Dx.Vector3.Down), Bits(Vector3.Down));
        Assert.Equal(Bits(Dx.Vector3.Left), Bits(Vector3.Left));
        Assert.Equal(Bits(Dx.Vector3.Right), Bits(Vector3.Right));
        Assert.Equal(Bits(Dx.Vector3.ForwardLH), Bits(Vector3.ForwardLH));
        Assert.Equal(Bits(Dx.Vector3.ForwardRH), Bits(Vector3.ForwardRH));
        Assert.Equal(Bits(Dx.Vector3.BackwardLH), Bits(Vector3.BackwardLH));
        Assert.Equal(Bits(Dx.Vector3.BackwardRH), Bits(Vector3.BackwardRH));

        var random = NewRandom();
        for (int i = 0; i < Count; i++)
        {
            var v = NextVector(random);
            var q = NextQuaternion(random);
            var q2 = NextQuaternion(random);
            var scale = NextVector(random, 3f);
            var position = NextVector(random);
            var center = NextVector(random);
            var (yaw, pitch, roll) = (Next(random, 4f), Next(random, 4f), Next(random, 4f));
            var m = Matrix4x4.CreateScale(scale) * Matrix4x4.CreateFromQuaternion(q) * Matrix4x4.CreateTranslation(position);
            m.M14 = Next(random, 0.1f); // A projective column, so TransformCoordinate's divide matters.
            var (dxV, dxQ, dxQ2, dxM) = (v.ToSharpDX(), q.ToSharpDX(), q2.ToSharpDX(), m.ToSharpDX());

            Assert.Equal(Bits(Dx.Vector3.TransformCoordinate(dxV, dxM)), Bits(Vector3.TransformCoordinate(v, m)));

            var normalized = v;
            normalized.Normalize();
            dxV.Normalize();
            Assert.Equal(Bits(dxV), Bits(normalized));

            var normalizedQ = q * 3f;
            normalizedQ.Normalize();
            var dxNormalizedQ = dxQ * 3f;
            dxNormalizedQ.Normalize();
            Assert.Equal(Bits(dxNormalizedQ), Bits(normalizedQ));

            Assert.Equal(Bits(Dx.Quaternion.Invert(dxQ)), Bits(Quaternion.Invert(q)));
            Assert.Equal(Bits(Dx.Quaternion.RotationAxis(v.ToSharpDX(), roll)), Bits(Quaternion.RotationAxis(v, roll)));
            Assert.Equal(Bits(Dx.Quaternion.RotationYawPitchRoll(yaw, pitch, roll)), Bits(Quaternion.RotationYawPitchRoll(yaw, pitch, roll)));

            var rotation = Matrix4x4.CreateFromQuaternion(q);
            AssertClose(Dx.Quaternion.RotationMatrix(rotation.ToSharpDX()).ToNumerics(), Quaternion.RotationMatrix(rotation));
            var target = v + NextVector(random) + new Vector3(0.1f);
            AssertClose(Dx.Quaternion.LookAtLH(v.ToSharpDX(), target.ToSharpDX(), Dx.Vector3.Up).ToNumerics(), Quaternion.LookAtLH(v, target, Vector3.Up));
            AssertClose(Dx.Quaternion.LookAtRH(v.ToSharpDX(), target.ToSharpDX(), Dx.Vector3.Up).ToNumerics(), Quaternion.LookAtRH(v, target, Vector3.Up));

            // Inversion uses a different algorithm, so compare on well-conditioned matrices; near-singular
            // ones lose precision differently in each.
            var invertible = Matrix4x4.CreateScale(Vector3.Abs(scale) + new Vector3(0.5f)) * rotation * Matrix4x4.CreateTranslation(position);
            AssertClose(Dx.Matrix.Invert(invertible.ToSharpDX()).ToNumerics(), Matrix4x4.Invert(invertible), 1e-4f);
            AssertClose(
                Dx.Matrix.Transformation(center.ToSharpDX(), dxQ2, scale.ToSharpDX(), center.ToSharpDX(), dxQ, position.ToSharpDX()).ToNumerics(),
                Matrix4x4.Transformation(center, q2, scale, center, q, position), 1e-4f);
            AssertClose(Dx.Matrix.AffineTransformation(scale.X, dxQ, position.ToSharpDX()).ToNumerics(), Matrix4x4.AffineTransformation(scale.X, q, position));
            AssertClose(
                Dx.Matrix.AffineTransformation(scale.X, center.ToSharpDX(), dxQ, position.ToSharpDX()).ToNumerics(),
                Matrix4x4.AffineTransformation(scale.X, center, q, position), 1e-4f);

            var (w, h, near, far) = (Math.Abs(scale.X) + 1f, Math.Abs(scale.Y) + 1f, Math.Abs(scale.Z) + 0.1f, Math.Abs(scale.Z) + 100f);
            AssertClose(Dx.Matrix.OrthoRH(w, h, near, far).ToNumerics(), Matrix4x4.OrthoRH(w, h, near, far));
            AssertClose(Dx.Matrix.PerspectiveFovRH(1f, w / h, near, far).ToNumerics(), Matrix4x4.PerspectiveFovRH(1f, w / h, near, far));
            // Reversed depth, as Camera uses.
            Assert.Equal(Bits(Dx.Matrix.OrthoRH(w, h, far, near)), Bits(Matrix4x4.OrthoRH(w, h, far, near)));
            Assert.Equal(Bits(Dx.Matrix.PerspectiveFovRH(1f, w / h, far, near)), Bits(Matrix4x4.PerspectiveFovRH(1f, w / h, far, near)));
        }

        // Degenerate inputs come back as SharpDX returns them, not as NaN.
        var zero = Vector3.Zero;
        zero.Normalize();
        Assert.Equal(Vector3.Zero, zero);
        Assert.Equal(Bits(Dx.Quaternion.Invert(default)), Bits(Quaternion.Invert(default)));
        var singular = Matrix4x4.CreateScale(1f, 1f, 0f);
        Assert.Equal(Bits(Dx.Matrix.Invert(singular.ToSharpDX())), Bits(Matrix4x4.Invert(singular)));
        var tinyQ = new Quaternion(1e-4f, 0f, 0f, 0f); // Length squared 1e-8, under SharpDX's 1e-6 tolerance.
        Assert.Equal(Bits(Dx.Quaternion.Invert(tinyQ.ToSharpDX())), Bits(Quaternion.Invert(tinyQ)));
        Assert.Equal(Bits(Dx.Quaternion.Normalize(tinyQ.ToSharpDX() * 1e-3f)), Bits(Quaternion.SafeNormalize(tinyQ * 1e-3f)));
        foreach (var length in new[] { 1e-7f, 2e-6f })
        {
            var v = new Vector3(length, 0f, 0f);
            Assert.Equal(Bits(Dx.Vector3.Normalize(v.ToSharpDX())), Bits(Vector3.SafeNormalize(v)));
        }
        // A tiny determinant still inverts; only an exactly singular matrix gives zeros.
        var tiny = Matrix4x4.CreateScale(1e-7f, 1e-7f, 1f);
        AssertClose(Dx.Matrix.Invert(tiny.ToSharpDX()).ToNumerics(), Matrix4x4.Invert(tiny));
    }

    /// <summary>Pairs at and around NearEqual's edges: exact, a few ulps apart, near 1e-6, across zero, and special values.</summary>
    private static IEnumerable<(float A, float B)> NearPairs(Random random)
    {
        float[] specials = [0f, -0f, float.Epsilon, -float.Epsilon, 1e-7f, -1e-7f, 1e-6f, 1f, -1f, 1000f, 1e30f, float.MaxValue,
            float.PositiveInfinity, float.NegativeInfinity, float.NaN, BitConverter.Int32BitsToSingle(unchecked((int)0xFFC00001))];
        foreach (var a in specials)
        foreach (var b in specials)
            yield return (a, b);

        for (int i = 0; i < Count; i++)
        {
            var magnitude = MathF.Pow(10f, random.Next(-9, 8));
            var a = (float)((random.NextDouble() * 2.0 - 1.0) * magnitude);
            yield return (random.Next(4)) switch
            {
                0 => (a, BitConverter.Int32BitsToSingle(BitConverter.SingleToInt32Bits(a) + random.Next(-8, 9))),
                1 => (a, a + (float)((random.NextDouble() * 2.0 - 1.0) * 2e-6)),
                2 => (a, -a),
                _ => (a, (float)((random.NextDouble() * 2.0 - 1.0) * magnitude)),
            };
        }
    }

    [Fact]
    public void NearEqual_matches_SharpDX()
    {
        var pairs = NearPairs(NewRandom()).ToArray();
        int equal = 0;
        foreach (var (a, b) in pairs)
        {
            var expected = Dx.MathUtil.NearEqual(a, b);
            Assert.True(expected == float.NearEqual(a, b), $"NearEqual({a:R}, {b:R}): SharpDX {expected}");
            equal += expected ? 1 : 0;
        }
        Assert.InRange(equal, pairs.Length / 10, pairs.Length - pairs.Length / 10);

        // Vector and quaternion == are NearEqual per component, so mix near and far components.
        var random = NewRandom();
        for (int i = 0; i + 4 <= pairs.Length; i += 4)
        {
            var a = new Vector4(pairs[i].A, pairs[i + 1].A, pairs[i + 2].A, pairs[i + 3].A);
            var b = new Vector4(pairs[i].B, pairs[i + 1].B, pairs[i + 2].B, pairs[i + 3].B);
            if (random.Next(2) == 0) b = new(a.X, a.Y, a.Z, b.W); // Often only the last component differs.
            var (dxA, dxB) = (a.ToSharpDX(), b.ToSharpDX());
            Assert.Equal(dxA == dxB, Vector4.NearEqual(a, b));
            var (a3, b3) = (new Vector3(a.X, a.Y, a.Z), new Vector3(b.X, b.Y, b.Z));
            Assert.Equal(a3.ToSharpDX() == b3.ToSharpDX(), Vector3.NearEqual(a3, b3));
            Assert.Equal(new Dx.Vector2(a.X, a.Y) == new Dx.Vector2(b.X, b.Y), Vector2.NearEqual(new(a.X, a.Y), new(b.X, b.Y)));
            Assert.Equal(new Dx.Quaternion(dxA) == new Dx.Quaternion(dxB), Quaternion.NearEqual(new(a.X, a.Y, a.Z, a.W), new(b.X, b.Y, b.Z, b.W)));
        }
    }

    [Fact]
    public void Migration_compat_matches_SharpDX()
    {
        var random = NewRandom();
        for (int i = 0; i < Count; i++)
        {
            var v = NextVector(random);
            var s = Next(random);
            var v4 = new Vector4(v, Next(random));
            var v2 = new Vector2(v.X, v.Y);
            var (dxV, dxV4, dxV2) = (v.ToSharpDX(), v4.ToSharpDX(), v2.ToSharpDX());

            Assert.Equal(Bits(dxV + s), Bits(v + s));
            Assert.Equal(Bits(s + dxV), Bits(s + v));
            Assert.Equal(Bits(dxV - s), Bits(v - s));
            Assert.Equal(Bits(s - dxV), Bits(s - v));
            Assert.Equal(Bits(s / dxV), Bits(s / v));
            Assert.Equal(Bits(dxV4 + s), Bits(v4 + s));
            Assert.Equal(Bits(s - dxV4), Bits(s - v4));
            Assert.Equal(Bits(s / dxV4), Bits(s / v4));
            Assert.Equal(Bits(dxV2 - s), Bits(v2 - s));
            Assert.Equal(Bits(s + dxV2), Bits(s + v2));
            Assert.Equal(Bits(s / dxV2), Bits(s / v2));
            Assert.Equal(dxV.ToArray(), v.ToArray());
            Assert.Equal(dxV4.ToArray(), v4.ToArray());

            Assert.Equal(Bits(Dx.Vector3.Normalize(dxV)), Bits(Vector3.SafeNormalize(v)));
            var q = new Quaternion(v4.X, v4.Y, v4.Z, v4.W);
            Assert.Equal(Bits(Dx.Quaternion.Normalize(q.ToSharpDX())), Bits(Quaternion.SafeNormalize(q)));

            var forward = NextVector(random) + new Vector3(0.1f);
            AssertClose(Dx.Quaternion.RotationLookAtLH(forward.ToSharpDX(), Dx.Vector3.Up).ToNumerics(), Quaternion.RotationLookAtLH(forward, Vector3.Up));
            AssertClose(Dx.Quaternion.RotationLookAtRH(forward.ToSharpDX(), Dx.Vector3.Up).ToNumerics(), Quaternion.RotationLookAtRH(forward, Vector3.Up));

            var normal = Vector3.Normalize(forward);
            Assert.Equal(Bits(new Dx.Plane(dxV, normal.ToSharpDX())), Bits(Plane.FromPointNormal(v, normal)));

            var values = Enumerable.Range(0, 16).Select(_ => Next(random)).ToArray();
            var m = Matrix4x4.FromArray(values);
            var dxM = new Dx.Matrix(values);
            Assert.Equal(Bits(dxM), Bits(m));
            Assert.Equal(dxM.ToArray(), m.ToArray());
            Assert.Equal(Bits(dxM.Column1), Bits(m.Column1));
            Assert.Equal(Bits(dxM.Column2), Bits(m.Column2));
            Assert.Equal(Bits(dxM.Column3), Bits(m.Column3));
            Assert.Equal(Bits(dxM.Column4), Bits(m.Column4));
            Assert.Equal(Bits(dxM.ScaleVector), Bits(m.ScaleVector));
            Assert.Equal(Bits(dxM.TranslationVector), Bits(m.Translation));
            Assert.Equal(Bits(dxM.Row1), Bits(m.X));
            Assert.Equal(Bits(dxM.Row4), Bits(m.W));

            dxM.Column2 = dxV4; m.Column2 = v4;
            dxM.ScaleVector = dxV; m.ScaleVector = v;
            Assert.Equal(Bits(dxM), Bits(m));
        }

        // Same seed, same sequence: the min/max interpolation matches SharpDX's RandomUtil.
        var (a, b) = (new Random(7), new Random(7));
        for (int i = 0; i < 1000; i++)
        {
            Assert.Equal(Dx.RandomUtil.NextDouble(a, -3.5, 12.25), b.NextDouble(-3.5, 12.25));
            Assert.Equal(Dx.RandomUtil.NextFloat(a, -3.5f, 12.25f), b.NextFloat(-3.5f, 12.25f));
        }
    }
}
