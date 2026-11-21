using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using csFastFloat;
using SharpDX;
using Color = SharpDX.Color;
using Half = SharpDX.Half;

namespace CodeWalker
{


    public static class PathUtil
    {
        public static string AppPath = AppContext.BaseDirectory;
        public static string WorkPath = Directory.GetCurrentDirectory();

        public static Dictionary<string, string> pathCache = new Dictionary<string, string>();

        public static string GetFilePath(string appRelativePath)
        {
            if (pathCache.TryGetValue(appRelativePath, out string cachedPath))
            {
                return cachedPath;
            }
            var path = Path.Combine(AppPath, appRelativePath);
            if (File.Exists(path))
            {
                pathCache[appRelativePath] = path;
                return path;
            }
            path = Path.Combine(WorkPath, appRelativePath);
            if (File.Exists(path))
            {
                pathCache[appRelativePath] = path;
                return path;
            }
            var dir = Path.GetDirectoryName(AppPath);
            for (int i = 0; i < 10; i++)
            {
                path = Path.Combine(dir, appRelativePath);
                if (File.Exists(path))
                {
                    pathCache[appRelativePath] = path;
                    return path;
                }
                dir = Path.GetDirectoryName(dir);
                if (string.IsNullOrEmpty(dir)) break;
            }
            

            return path;
        }

        public static byte[] ReadAllBytes(string appRelativePath)
        {
            var path = GetFilePath(appRelativePath);
            return File.ReadAllBytes(path);
        }

    }



    public static class TextUtil
    {

        public static string GetBytesReadable(long i)
        {
            //shamelessly stolen from stackoverflow, and a bit mangled

            // Returns the human-readable file size for an arbitrary, 64-bit file size 
            // The default format is "0.### XB", e.g. "4.2 KB" or "1.434 GB"
            // Get absolute value
            long absolute_i = (i < 0 ? -i : i);
            // Determine the suffix and readable value
            string suffix;
            double readable;
            if (absolute_i >= 0x1000000000000000) // Exabyte
            {
                suffix = "EB";
                readable = (i >> 50);
            }
            else if (absolute_i >= 0x4000000000000) // Petabyte
            {
                suffix = "PB";
                readable = (i >> 40);
            }
            else if (absolute_i >= 0x10000000000) // Terabyte
            {
                suffix = "TB";
                readable = (i >> 30);
            }
            else if (absolute_i >= 0x40000000) // Gigabyte
            {
                suffix = "GB";
                readable = (i >> 20);
            }
            else if (absolute_i >= 0x100000) // Megabyte
            {
                suffix = "MB";
                readable = (i >> 10);
            }
            else if (absolute_i >= 0x400) // Kilobyte
            {
                suffix = "KB";
                readable = i;
            }
            else
            {
                return i.ToString("0 bytes"); // Byte
            }
            // Divide by 1024 to get fractional value
            readable = (readable / 1024);

            string fmt = "0.### ";
            if (readable > 1000)
            {
                fmt = "0";
            }
            else if (readable > 100)
            {
                fmt = "0.#";
            }
            else if (readable > 10)
            {
                fmt = "0.##";
            }

            // Return formatted number with suffix
            return readable.ToString(fmt, CultureInfo.InvariantCulture) + suffix;
        }



        public static string GetUTF8Text(Span<byte> bytes)
        {
            if (bytes.IsEmpty)
            {
                return string.Empty;
            } //file not found..
            if ((bytes.Length > 3) && (bytes[0] == 0xEF) && (bytes[1] == 0xBB) && (bytes[2] == 0xBF))
            {
                bytes = bytes[3..];
            }
            return Encoding.UTF8.GetString(bytes);
        }

        public static StreamReader? GetUTF8StringReader(byte[]? bytes)
        {
            if (bytes is null || bytes.Length == 0)
            {
                return null;
            }

            return GetUTF8StringReader(new MemoryStream(bytes));
        }

        public static StreamReader GetUTF8StringReader(MemoryStream ms)
        {
            return new StreamReader(ms, Encoding.UTF8, true);
        }

    }



    public static class FloatUtil
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool TryParse(ReadOnlySpan<char> s, out float f)
        {
            return FastFloatParser.TryParseFloat(s, out f, NumberStyles.Any);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static float Parse(ReadOnlySpan<char> s)
        {
            _ = TryParse(s, out var f);
            return f;
        }

        public static string ToString(float f)
        {
            var c = CultureInfo.InvariantCulture;
            return f.ToString(c);
        }

        public static ReadOnlySpan<char> ToStringSpan(float f, Span<char> chars)
        {
            if (f.TryFormat(chars, out int charsWritten, format: default, provider: CultureInfo.InvariantCulture))
            {
                return chars[..charsWritten];
            }

            return ToString(f);
        }


        public static string GetVector2String(Vector2 v, string d = ", ")
        {
            Span<char> buffer = stackalloc char[122];
            return $"{ToStringSpan(v.X, buffer)}{d}{ToStringSpan(v.Y, buffer)}";
        }
        public static string GetVector2XmlString(Vector2 v)
        {
            Span<char> buffer = stackalloc char[122];
            return $"x=\"{ToStringSpan(v.X, buffer)}\" y=\"{ToStringSpan(v.Y, buffer)}\"";
        }
        public static string GetVector3String(Vector3 v, string d = ", ")
        {
            Span<char> buffer = stackalloc char[122];
            return $"{ToStringSpan(v.X, buffer)}{d}{ToStringSpan(v.Y, buffer)}{d}{ToStringSpan(v.Z, buffer)}";
        }
        public static string GetVector3StringFormat(Vector3 v, string format)
        {
            var c = CultureInfo.InvariantCulture;
            return $"{v.X.ToString(format, c)}, {v.Y.ToString(format, c)}, {v.Z.ToString(format, c)}";
        }
        public static string GetVector3XmlString(Vector3 v)
        {
            return $"x=\"{v.X}\" y=\"{v.Y}\" z=\"{v.Z}\"";
        }
        public static string GetVector4String(in Vector4 v, string d = ", ")
        {
            Span<char> buffer = stackalloc char[122];
            return $"{ToStringSpan(v.X, buffer)}{d}{ToStringSpan(v.Y, buffer)}{d}{ToStringSpan(v.Z, buffer)}{d}{ToStringSpan(v.W, buffer)}";
        }
        public static string GetVector4XmlString(in Vector4 v)
        {
            Span<char> buffer = stackalloc char[122];
            return $"x=\"{ToStringSpan(v.X, buffer)}\" y=\"{ToStringSpan(v.Y, buffer)}\" z=\"{ToStringSpan(v.Z, buffer)}\" w=\"{ToStringSpan(v.W, buffer)}\"";
        }
        public static string GetQuaternionXmlString(in Quaternion q)
        {
            Span<char> buffer = stackalloc char[122];
            return $"x=\"{ToStringSpan(q.X, buffer)}\" y=\"{ToStringSpan(q.Y, buffer)}\" z=\"{ToStringSpan(q.Z, buffer)}\" w=\"{ToStringSpan(q.W, buffer)}\"";
        }

        public static string GetHalf2String(Half2 v, string d = ", ")
        {
            Span<char> buffer = stackalloc char[122];
            return $"{ToStringSpan((float)v.X, buffer)}{d}{ToStringSpan((float)v.Y, buffer)}";
        }
        public static string GetHalf4String(Half4 v, string d = ", ")
        {
            Span<char> buffer = stackalloc char[122];
            return $"{ToStringSpan(v.X, buffer)}{d}{ToStringSpan(v.Y, buffer)}{d}{ToStringSpan(v.Z, buffer)}{d}{ToStringSpan(v.W, buffer)}";
        }
        public static string GetColourString(Color v, string d = ", ")
        {
            var c = CultureInfo.InvariantCulture;
            return string.Create(
                c, $"{v.R}{d}{v.G}{d}{v.B}{d}{v.A}");
        }


        public static Vector2 ParseVector2String(ReadOnlySpan<char> s)
        {
            Vector2 p = new Vector2(0.0f);
            var ss = s.Split(',');
            if (ss.MoveNext())
            {
                _ = TryParse(s[ss.Current].Trim(), out p.X);
            }
            if (ss.MoveNext())
            {
                _ = TryParse(s[ss.Current].Trim(), out p.Y);
            }
            return p;
        }
        public static Vector3 ParseVector3String(ReadOnlySpan<char> s)
        {
            Vector3 p = new Vector3(0.0f);
            var ss = s.Split(',');
            if (ss.MoveNext())
            {
                _ = TryParse(s[ss.Current].Trim(), out p.X);
            }
            if (ss.MoveNext())
            {
                _ = TryParse(s[ss.Current].Trim(), out p.Y);
            }
            if (ss.MoveNext())
            {
                _ = TryParse(s[ss.Current].Trim(), out p.Z);
            }
            return p;
        }
        public static Vector4 ParseVector4String(string s)
        {
            Vector4 p = new Vector4(0.0f);
            string[] ss = s.Split(',');
            if (ss.Length > 0)
            {
                _ = TryParse(ss[0].Trim(), out p.X);
            }
            if (ss.Length > 1)
            {
                _ = TryParse(ss[1].Trim(), out p.Y);
            }
            if (ss.Length > 2)
            {
                _ = TryParse(ss[2].Trim(), out p.Z);
            }
            if (ss.Length > 3)
            {
                _ = TryParse(ss[3].Trim(), out p.W);
            }
            return p;
        }


        public static float Saturate(float f)
        {
            return (f > 1.0f) ? 1.0f : (f < 0.0f) ? 0.0f : f;
        }
        public static float Clamp(float f, float min, float max)
        {
            return f > max ? max : f < min ? min : f;
        }

    }





    public static class BitUtil
    {
        public static bool IsBitSet(uint value, int bit)
        {
            return (((value >> bit) & 1) > 0);
        }
        public static uint SetBit(uint value, int bit)
        {
            return (value | (1u << bit));
        }
        public static uint ClearBit(uint value, int bit)
        {
            return (value & (~(1u << bit)));
        }
        public static uint UpdateBit(uint value, int bit, bool flag)
        {
            if (flag) return SetBit(value, bit);
            else return ClearBit(value, bit);
        }
        public static uint RotateLeft(uint value, int count)
        {
            return (value << count) | (value >> (32 - count));
        }
        public static uint RotateRight(uint value, int count)
        {
            return (value >> count) | (value << (32 - count));
        }
    }


}
