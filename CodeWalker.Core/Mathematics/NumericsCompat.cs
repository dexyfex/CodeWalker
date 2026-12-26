using System;
using System.Numerics;
using System.Runtime.InteropServices;

namespace CodeWalker.Mathematics;

/// <summary>
/// SharpDX members that Core uses and System.Numerics lacks, names differently or computes differently,
/// as extensions on the System.Numerics types. Code moving off SharpDX can keep calling them and get the
/// same results.
/// </summary>
public static class NumericsCompat
{
    private const float ZeroTolerance = 1e-6f;

    // Summed left to right like SharpDX. System.Numerics' vectorised LengthSquared adds the
    // components in a different order, which can differ in the last bits.
    private static float LengthSquared(in Vector3 v) => (v.X * v.X) + (v.Y * v.Y) + (v.Z * v.Z);
    private static float LengthSquared(in Quaternion q) => (q.X * q.X) + (q.Y * q.Y) + (q.Z * q.Z) + (q.W * q.W);

    extension(float)
    {
        /// <summary>
        /// SharpDX's MathUtil.NearEqual: equal within 1e-6, or within 4 ulps when the signs match.
        /// This is what SharpDX's vector and quaternion == and != do; System.Numerics compares exactly.
        /// </summary>
        public static bool NearEqual(float a, float b)
        {
            if (Math.Abs(a - b) < ZeroTolerance) return true;

            // Bruce Dawson, "Comparing Floating Point Numbers, 2012 Edition".
            var aBits = BitConverter.SingleToInt32Bits(a);
            var bBits = BitConverter.SingleToInt32Bits(b);
            if ((aBits < 0) != (bBits < 0)) return false;
            return Math.Abs(aBits - bBits) <= 4;
        }
    }

    extension(Vector2)
    {
        /// <summary>SharpDX's Vector2 ==: <c>float.NearEqual</c> on each component.</summary>
        public static bool NearEqual(in Vector2 a, in Vector2 b) => float.NearEqual(a.X, b.X) && float.NearEqual(a.Y, b.Y);
    }

    extension(Vector2)
    {
        public static Vector2 operator +(Vector2 left, float right) => new(left.X + right, left.Y + right);
        public static Vector2 operator +(float left, Vector2 right) => new(left + right.X, left + right.Y);
        public static Vector2 operator -(Vector2 left, float right) => new(left.X - right, left.Y - right);
        public static Vector2 operator -(float left, Vector2 right) => new(left - right.X, left - right.Y);
        public static Vector2 operator /(float left, Vector2 right) => new(left / right.X, left / right.Y);
    }

    extension(Vector2 value)
    {
        public float[] ToArray() => [value.X, value.Y];
    }

    extension(Vector4)
    {
        public static Vector4 operator +(in Vector4 left, float right) => new(left.X + right, left.Y + right, left.Z + right, left.W + right);
        public static Vector4 operator +(float left, in Vector4 right) => new(left + right.X, left + right.Y, left + right.Z, left + right.W);
        public static Vector4 operator -(in Vector4 left, float right) => new(left.X - right, left.Y - right, left.Z - right, left.W - right);
        public static Vector4 operator -(float left, in Vector4 right) => new(left - right.X, left - right.Y, left - right.Z, left - right.W);
        public static Vector4 operator /(float left, in Vector4 right) => new(left / right.X, left / right.Y, left / right.Z, left / right.W);
    }

    extension(in Vector4 value)
    {
        public float[] ToArray() => [value.X, value.Y, value.Z, value.W];
    }

    extension(Vector4)
    {
        /// <summary>SharpDX's Vector4 ==: <c>float.NearEqual</c> on each component.</summary>
        public static bool NearEqual(in Vector4 a, in Vector4 b)
            => float.NearEqual(a.X, b.X) && float.NearEqual(a.Y, b.Y) && float.NearEqual(a.Z, b.Z) && float.NearEqual(a.W, b.W);
    }

    extension(Vector3)
    {
        /// <summary>SharpDX's Vector3 ==: <c>float.NearEqual</c> on each component.</summary>
        public static bool NearEqual(in Vector3 a, in Vector3 b) => float.NearEqual(a.X, b.X) && float.NearEqual(a.Y, b.Y) && float.NearEqual(a.Z, b.Z);

        public static Vector3 Up => new(0f, 1f, 0f);
        public static Vector3 Down => new(0f, -1f, 0f);
        public static Vector3 Right => new(1f, 0f, 0f);
        public static Vector3 Left => new(-1f, 0f, 0f);
        public static Vector3 ForwardLH => new(0f, 0f, 1f);
        public static Vector3 ForwardRH => new(0f, 0f, -1f);
        public static Vector3 BackwardLH => new(0f, 0f, -1f);
        public static Vector3 BackwardRH => new(0f, 0f, 1f);

        /// <summary>
        /// Transforms by the full matrix and divides by w. System.Numerics' Vector3.Transform doesn't divide,
        /// which only gives the same result for affine matrices.
        /// </summary>
        public static Vector3 TransformCoordinate(in Vector3 coordinate, in Matrix4x4 transform)
        {
            var x = (coordinate.X * transform.M11) + (coordinate.Y * transform.M21) + (coordinate.Z * transform.M31) + transform.M41;
            var y = (coordinate.X * transform.M12) + (coordinate.Y * transform.M22) + (coordinate.Z * transform.M32) + transform.M42;
            var z = (coordinate.X * transform.M13) + (coordinate.Y * transform.M23) + (coordinate.Z * transform.M33) + transform.M43;
            var w = 1f / ((coordinate.X * transform.M14) + (coordinate.Y * transform.M24) + (coordinate.Z * transform.M34) + transform.M44);
            return new(x * w, y * w, z * w);
        }

        /// <summary>
        /// SharpDX's Vector3.Normalize: leaves a (near) zero vector unchanged, where System.Numerics'
        /// Vector3.Normalize returns NaN. Also matches SharpDX's rounding.
        /// </summary>
        public static Vector3 SafeNormalize(Vector3 value)
        {
            value.Normalize();
            return value;
        }

        public static Vector3 operator +(in Vector3 left, float right) => new(left.X + right, left.Y + right, left.Z + right);
        public static Vector3 operator +(float left, in Vector3 right) => new(left + right.X, left + right.Y, left + right.Z);
        public static Vector3 operator -(in Vector3 left, float right) => new(left.X - right, left.Y - right, left.Z - right);
        public static Vector3 operator -(float left, in Vector3 right) => new(left - right.X, left - right.Y, left - right.Z);
        public static Vector3 operator /(float left, in Vector3 right) => new(left / right.X, left / right.Y, left / right.Z);
    }

    extension(Vector3 value)
    {
        public float[] ToArray() => [value.X, value.Y, value.Z];
    }

    extension(ref Vector3 vector)
    {
        /// <summary>
        /// Normalizes in place, leaving a (near) zero vector unchanged. Unlike System.Numerics' Vector3.Normalize,
        /// which returns NaN for a zero vector.
        /// </summary>
        public void Normalize()
        {
            var length = (float)Math.Sqrt(LengthSquared(in vector));
            if (Math.Abs(length) >= ZeroTolerance) vector *= 1f / length;
        }
    }

    extension(Quaternion)
    {
        /// <summary>SharpDX's Quaternion ==: <c>float.NearEqual</c> on each component.</summary>
        public static bool NearEqual(in Quaternion a, in Quaternion b)
            => float.NearEqual(a.X, b.X) && float.NearEqual(a.Y, b.Y) && float.NearEqual(a.Z, b.Z) && float.NearEqual(a.W, b.W);

        /// <summary>Quaternion.Inverse, except a (near) zero quaternion is returned unchanged rather than as NaN.</summary>
        public static Quaternion Invert(Quaternion value)
        {
            var lengthSquared = LengthSquared(in value);
            if (Math.Abs(lengthSquared) < ZeroTolerance) return value;
            var inverse = 1f / lengthSquared;
            return new(-value.X * inverse, -value.Y * inverse, -value.Z * inverse, value.W * inverse);
        }

        /// <summary>Like Quaternion.CreateFromAxisAngle, but normalizes the axis first.</summary>
        public static Quaternion RotationAxis(Vector3 axis, float angle)
        {
            axis.Normalize();
            var half = angle * 0.5f;
            var sin = (float)Math.Sin(half);
            var cos = (float)Math.Cos(half);
            return new(axis.X * sin, axis.Y * sin, axis.Z * sin, cos);
        }

        public static Quaternion RotationYawPitchRoll(float yaw, float pitch, float roll)
        {
            var sinRoll = (float)Math.Sin(roll * 0.5f);
            var cosRoll = (float)Math.Cos(roll * 0.5f);
            var sinPitch = (float)Math.Sin(pitch * 0.5f);
            var cosPitch = (float)Math.Cos(pitch * 0.5f);
            var sinYaw = (float)Math.Sin(yaw * 0.5f);
            var cosYaw = (float)Math.Cos(yaw * 0.5f);
            return new(
                (cosYaw * sinPitch * cosRoll) + (sinYaw * cosPitch * sinRoll),
                (sinYaw * cosPitch * cosRoll) - (cosYaw * sinPitch * sinRoll),
                (cosYaw * cosPitch * sinRoll) - (sinYaw * sinPitch * cosRoll),
                (cosYaw * cosPitch * cosRoll) + (sinYaw * sinPitch * sinRoll));
        }

        /// <summary>SharpDX's Quaternion.Normalize: leaves a (near) zero quaternion unchanged instead of returning NaN.</summary>
        public static Quaternion SafeNormalize(Quaternion value)
        {
            value.Normalize();
            return value;
        }

        public static Quaternion RotationMatrix(in Matrix4x4 matrix) => Quaternion.CreateFromRotationMatrix(matrix);

        /// <summary>The rotation of a left-handed view matrix looking from eye to target.</summary>
        public static Quaternion LookAtLH(in Vector3 eye, in Vector3 target, in Vector3 up)
            => Quaternion.CreateFromRotationMatrix(Matrix4x4.CreateLookAtLeftHanded(eye, target, up));

        /// <summary>The rotation of a right-handed view matrix looking from eye to target.</summary>
        public static Quaternion LookAtRH(in Vector3 eye, in Vector3 target, in Vector3 up)
            => Quaternion.CreateFromRotationMatrix(Matrix4x4.CreateLookAt(eye, target, up));

        /// <summary>The rotation of a left-handed view matrix looking along forward.</summary>
        public static Quaternion RotationLookAtLH(in Vector3 forward, in Vector3 up) => Quaternion.LookAtLH(Vector3.Zero, forward, up);

        /// <summary>The rotation of a right-handed view matrix looking along forward.</summary>
        public static Quaternion RotationLookAtRH(in Vector3 forward, in Vector3 up) => Quaternion.LookAtRH(Vector3.Zero, forward, up);
    }

    extension(in Quaternion value)
    {
        public float[] ToArray() => [value.X, value.Y, value.Z, value.W];
    }

    extension(ref Quaternion value)
    {
        /// <summary>Normalizes in place, leaving a (near) zero quaternion unchanged.</summary>
        public void Normalize()
        {
            var length = (float)Math.Sqrt(LengthSquared(in value));
            if (Math.Abs(length) < ZeroTolerance) return;
            var inverse = 1f / length;
            value = new(value.X * inverse, value.Y * inverse, value.Z * inverse, value.W * inverse);
        }
    }

    extension(Matrix4x4)
    {
        /// <summary>
        /// The inverse, or all zeros for a singular matrix, as SharpDX returns. System.Numerics' Matrix4x4.Invert
        /// reports failure and returns NaNs instead.
        /// </summary>
        public static Matrix4x4 Invert(in Matrix4x4 value) => Matrix4x4.Invert(value, out var result) ? result : default;

        /// <summary>Scale about scalingCenter (with its axes rotated by scalingRotation), then rotate about rotationCenter, then translate.</summary>
        public static Matrix4x4 Transformation(in Vector3 scalingCenter, in Quaternion scalingRotation, in Vector3 scaling,
            Vector3 rotationCenter, Quaternion rotation, Vector3 translation)
        {
            var scalingRotationMatrix = Matrix4x4.CreateFromQuaternion(scalingRotation);
            return Matrix4x4.CreateTranslation(-scalingCenter)
                * Matrix4x4.Transpose(scalingRotationMatrix)
                * Matrix4x4.CreateScale(scaling)
                * scalingRotationMatrix
                * Matrix4x4.CreateTranslation(scalingCenter)
                * Matrix4x4.CreateTranslation(-rotationCenter)
                * Matrix4x4.CreateFromQuaternion(rotation)
                * Matrix4x4.CreateTranslation(rotationCenter)
                * Matrix4x4.CreateTranslation(translation);
        }

        public static Matrix4x4 AffineTransformation(float scaling, in Quaternion rotation, in Vector3 translation)
            => Matrix4x4.CreateScale(scaling) * Matrix4x4.CreateFromQuaternion(rotation) * Matrix4x4.CreateTranslation(translation);

        public static Matrix4x4 AffineTransformation(float scaling, in Vector3 rotationCenter, in Quaternion rotation, in Vector3 translation)
            => Matrix4x4.CreateScale(scaling)
                * Matrix4x4.CreateTranslation(-rotationCenter)
                * Matrix4x4.CreateFromQuaternion(rotation)
                * Matrix4x4.CreateTranslation(rotationCenter)
                * Matrix4x4.CreateTranslation(translation);

        /// <summary>A matrix from 16 floats in row order (M11, M12, ... M44), like SharpDX's Matrix(float[]).</summary>
        public static Matrix4x4 FromArray(ReadOnlySpan<float> values)
        {
            if (values.Length != 16) throw new ArgumentOutOfRangeException(nameof(values), "There must be sixteen input values for Matrix4x4.");
            return MemoryMarshal.Read<Matrix4x4>(MemoryMarshal.AsBytes(values));
        }

        // SharpDX's formulas rather than System.Numerics' CreateOrthographic/CreatePerspectiveFieldOfView:
        // those reject znear >= zfar, and the camera uses reversed depth (znear > zfar).

        public static Matrix4x4 OrthoRH(float width, float height, float znear, float zfar)
        {
            var halfWidth = width * 0.5f;
            var halfHeight = height * 0.5f;
            var (left, right, bottom, top) = (-halfWidth, halfWidth, -halfHeight, halfHeight);
            var zRange = 1f / (znear - zfar);
            var result = Matrix4x4.Identity;
            result.M11 = 2f / (right - left);
            result.M22 = 2f / (top - bottom);
            result.M33 = zRange;
            result.M41 = (left + right) / (left - right);
            result.M42 = (top + bottom) / (bottom - top);
            result.M43 = znear * zRange;
            return result;
        }

        public static Matrix4x4 PerspectiveFovRH(float fov, float aspect, float znear, float zfar)
        {
            var yScale = (float)(1.0 / Math.Tan(fov * 0.5f));
            var q = zfar / (znear - zfar);
            return new()
            {
                M11 = yScale / aspect,
                M22 = yScale,
                M33 = q,
                M34 = -1f,
                M43 = q * znear,
            };
        }
    }

    extension(Matrix4x4 value)
    {
        /// <summary>The 16 elements in row order (M11, M12, ... M44).</summary>
        public float[] ToArray() => MemoryMarshal.Cast<Matrix4x4, float>(new ReadOnlySpan<Matrix4x4>(in value)).ToArray();
    }

    // System.Numerics has rows (X, Y, Z, W) and Translation, but not SharpDX's columns or scale.
    // These take the matrix by ref so they can be assigned, which means they need a variable, not a property value.
    extension(ref Matrix4x4 m)
    {
        public Vector4 Column1 { get => new(m.M11, m.M21, m.M31, m.M41); set => (m.M11, m.M21, m.M31, m.M41) = (value.X, value.Y, value.Z, value.W); }
        public Vector4 Column2 { get => new(m.M12, m.M22, m.M32, m.M42); set => (m.M12, m.M22, m.M32, m.M42) = (value.X, value.Y, value.Z, value.W); }
        public Vector4 Column3 { get => new(m.M13, m.M23, m.M33, m.M43); set => (m.M13, m.M23, m.M33, m.M43) = (value.X, value.Y, value.Z, value.W); }
        public Vector4 Column4 { get => new(m.M14, m.M24, m.M34, m.M44); set => (m.M14, m.M24, m.M34, m.M44) = (value.X, value.Y, value.Z, value.W); }

        /// <summary>The diagonal (M11, M22, M33). Only the scale for a matrix without rotation.</summary>
        public Vector3 ScaleVector { get => new(m.M11, m.M22, m.M33); set => (m.M11, m.M22, m.M33) = (value.X, value.Y, value.Z); }
    }

    extension(Plane)
    {
        /// <summary>The plane through point with the given normal, like SharpDX's Plane(point, normal) constructor.</summary>
        public static Plane FromPointNormal(in Vector3 point, in Vector3 normal)
            => new(normal, -((normal.X * point.X) + (normal.Y * point.Y) + (normal.Z * point.Z)));
    }

    extension(Random random)
    {
        /// <summary>A random float in [min, max), interpolated as SharpDX's RandomUtil does.</summary>
        public float NextFloat(float min, float max)
        {
            var amount = (float)random.NextDouble();
            return ((1f - amount) * min) + (amount * max);
        }

        /// <summary>A random double in [min, max), interpolated as SharpDX's RandomUtil does.</summary>
        public double NextDouble(double min, double max)
        {
            var amount = random.NextDouble();
            return (1 - amount) * min + amount * max;
        }
    }
}
