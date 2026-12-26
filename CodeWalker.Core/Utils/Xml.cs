#nullable enable

using CodeWalker.Mathematics;
using System.Numerics;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Xml;

namespace CodeWalker;

public static partial class Xml
{

    // SelectSingleNode/SelectNodes compile and evaluate an XPath expression on every call, which made reading
    // fields from XML (one lookup per field, e.g. ~100 per vehicle in vehicles.meta) far slower than parsing it.
    // These give the same results, but match plain child paths like "Item" or "InitDatas/Item" by walking the
    // child elements, and only fall back to XPath for anything else.

    /// <summary>Same as <see cref="XmlNode.SelectSingleNode(string)"/>, without XPath for plain child paths.</summary>
    public static XmlNode? SelectSingleNodeFast(this XmlNode node, string xpath)
    {
        ArgumentNullException.ThrowIfNull(node);
        if (!IsChildPath(xpath))
        {
            return node.SelectSingleNode(xpath);
        }
        return FindFirstChild(node, xpath);
    }

    /// <summary>Same as <see cref="XmlNode.SelectNodes(string)"/>, without XPath for plain child paths.</summary>
    public static XmlNodeList SelectNodesFast(this XmlNode node, string xpath)
    {
        ArgumentNullException.ThrowIfNull(node);
        if (!IsChildPath(xpath))
        {
            return node.SelectNodes(xpath)!;
        }
        var nodes = new List<XmlNode>();
        FindAllChildren(node, xpath, nodes);
        return new ChildNodeList(nodes);
    }

    /// <summary>
    /// Whether <paramref name="xpath"/> is only element names separated by '/', so it selects child elements by name
    /// and nothing else. Names are restricted to ASCII letters, digits and '_' to keep this obviously correct.
    /// </summary>
    private static bool IsChildPath(ReadOnlySpan<char> xpath)
    {
        bool segmentStart = true;
        foreach (var c in xpath)
        {
            if (c == '/')
            {
                if (segmentStart) return false;
                segmentStart = true;
            }
            else if (char.IsAsciiLetter(c) || c == '_' || (!segmentStart && char.IsAsciiDigit(c)))
            {
                segmentStart = false;
            }
            else
            {
                return false;
            }
        }
        return !segmentStart;
    }

    // An XPath name test without a prefix matches elements in no namespace.
    private static bool IsElementNamed(XmlNode node, ReadOnlySpan<char> name)
        => node.NodeType == XmlNodeType.Element && name.SequenceEqual(node.LocalName) && node.NamespaceURI.Length == 0;

    private static XmlNode? FindFirstChild(XmlNode node, ReadOnlySpan<char> path)
    {
        int slash = path.IndexOf('/');
        var name = slash < 0 ? path : path[..slash];
        for (var child = node.FirstChild; child != null; child = child.NextSibling)
        {
            if (!IsElementNamed(child, name)) continue;
            if (slash < 0) return child;
            var found = FindFirstChild(child, path[(slash + 1)..]);
            if (found != null) return found;
        }
        return null;
    }

    // Visiting parents in document order and each one's children in order keeps the results in document order, like XPath.
    private static void FindAllChildren(XmlNode node, ReadOnlySpan<char> path, List<XmlNode> nodes)
    {
        int slash = path.IndexOf('/');
        var name = slash < 0 ? path : path[..slash];
        for (var child = node.FirstChild; child != null; child = child.NextSibling)
        {
            if (!IsElementNamed(child, name)) continue;
            if (slash < 0) nodes.Add(child);
            else FindAllChildren(child, path[(slash + 1)..], nodes);
        }
    }

    private sealed class ChildNodeList(List<XmlNode> nodes) : XmlNodeList
    {
        public override int Count => nodes.Count;
        public override XmlNode? Item(int index) => (uint)index < (uint)nodes.Count ? nodes[index] : null;
        public override IEnumerator GetEnumerator() => nodes.GetEnumerator();
    }


    public static string? GetStringAttribute(XmlNode? node, string attribute)
    {
        if (node == null)
            return null;
        
        return node.Attributes?[attribute]?.InnerText;
    }
    public static bool GetBoolAttribute(XmlNode? node, string attribute)
    {
        if (node == null)
            return false;
        
        string? val = node.Attributes?[attribute]?.InnerText;
        bool b;
        bool.TryParse(val, out b);
        return b;
    }
    public static int GetIntAttribute(XmlNode? node, string attribute)
    {
        if (node == null)
            return 0;
        
        string? val = node.Attributes?[attribute]?.InnerText;
        int i;
        int.TryParse(val, out i);
        return i;
    }
    public static uint GetUIntAttribute(XmlNode? node, string attribute)
    {
        if (node == null) return 0;
        string? val = node.Attributes?[attribute]?.InnerText;
        uint i;
        uint.TryParse(val, out i);
        return i;
    }
    public static ulong GetULongAttribute(XmlNode? node, string attribute)
    {
        if (node == null) return 0;
        string? val = node.Attributes?[attribute]?.InnerText;
        ulong i;
        ulong.TryParse(val, out i);
        return i;
    }
    public static float GetFloatAttribute(XmlNode? node, string attribute)
    {
        if (node == null) return 0;
        string? val = node.Attributes?[attribute]?.InnerText;
        float f;
        FloatUtil.TryParse(val, out f);
        return f;
    }

    public static string? GetChildInnerText(XmlNode? node, string name)
    {
        if (node == null) return null;
        return node.SelectSingleNodeFast(name)?.InnerText;
    }
    public static bool GetChildBoolInnerText(XmlNode? node, string name)
    {
        if (node == null) return false;
        string? val = node.SelectSingleNodeFast(name)?.InnerText;
        bool b;
        bool.TryParse(val, out b);
        return b;
    }
    public static int GetChildIntInnerText(XmlNode? node, string name)
    {
        if (node == null) return 0;
        string? val = node.SelectSingleNodeFast(name)?.InnerText;
        int i;
        int.TryParse(val, out i);
        return i;
    }
    public static float GetChildFloatInnerText(XmlNode? node, string name)
    {
        if (node == null) return 0;
        string? val = node.SelectSingleNodeFast(name)?.InnerText;
        float f;
        FloatUtil.TryParse(val, out f);
        return f;
    }
    public static T GetChildEnumInnerText<T>(XmlNode? node, string name) where T : struct
    {
        if (node == null) return new T();
        string? val = node.SelectSingleNodeFast(name)?.InnerText;
        return GetEnumValue<T>(val);
    }
    public static T GetEnumValue<T>(string? val) where T : struct
    {
        if (string.IsNullOrEmpty(val))
        {
            return default(T);
        }
        if (val.StartsWith("hash_"))
        {
            //convert hash_12ABC to Unk_12345
            var substr = val.Substring(5);
            var uval = Convert.ToUInt32(substr, 16);
            val = "Unk_" + uval.ToString();
        }
        if (!Enum.TryParse(val, out T enumval))
        {
            Trace.TraceError($"Failed to parse enum for {typeof(T).Name} with value {val}");
        }
        return enumval;
    }


    public static bool GetChildBoolAttribute(XmlNode? node, string name, string attribute = "value")
    {
        if (node == null) return false;
        string? val = node.SelectSingleNodeFast(name)?.Attributes?[attribute]?.InnerText;
        bool b;
        bool.TryParse(val, out b);
        return b;
    }
    public static int GetChildIntAttribute(XmlNode? node, string name, string attribute = "value")
    {
        if (node == null) return 0;
        string? val = node.SelectSingleNodeFast(name)?.Attributes?[attribute]?.InnerText;
        int i;
        int.TryParse(val, out i);
        return i;
    }
    public static uint GetChildUIntAttribute(XmlNode? node, string name, string attribute = "value")
    {
        if (node == null) return 0;
        string? val = node.SelectSingleNodeFast(name)?.Attributes?[attribute]?.InnerText;
        uint i;
        if (val?.StartsWith("0x") ?? false)
        {
            var subs = val.Substring(2);
            i = Convert.ToUInt32(subs, 16);
        }
        else
        {
            uint.TryParse(val, out i);
        }
        return i;
    }
    public static ulong GetChildULongAttribute(XmlNode? node, string name, string attribute = "value")
    {
        if (node == null) return 0;
        string? val = node.SelectSingleNodeFast(name)?.Attributes?[attribute]?.InnerText;
        ulong i;
        if (val?.StartsWith("0x") ?? false)
        {
            var subs = val.Substring(2);
            i = Convert.ToUInt64(subs, 16);
        }
        else
        {
            ulong.TryParse(val, out i);
        }
        return i;
    }
    public static float GetChildFloatAttribute(XmlNode? node, string name, string attribute = "value")
    {
        if (node == null) return 0;
        string? val = node.SelectSingleNodeFast(name)?.Attributes?[attribute]?.InnerText;
        _ = FloatUtil.TryParse(val, out var f);
        return f;
    }

    public static string? GetChildStringAttribute(XmlNode? node, string name, string attribute = "value")
    {
        if (node == null) return string.Empty;
        string? val = node.SelectSingleNodeFast(name)?.Attributes?[attribute]?.InnerText;
        return val;
    }
    public static Vector2 GetChildVector2Attributes(XmlNode node, string name, string x = "x", string y = "y")
    {
        float fx = GetChildFloatAttribute(node, name, x);
        float fy = GetChildFloatAttribute(node, name, y);
        return new Vector2(fx, fy);
    }
    public static Vector3 GetChildVector3Attributes(XmlNode node, string name, string x = "x", string y = "y", string z = "z")
    {
        float fx = GetChildFloatAttribute(node, name, x);
        float fy = GetChildFloatAttribute(node, name, y);
        float fz = GetChildFloatAttribute(node, name, z);
        return new Vector3(fx, fy, fz);
    }
    public static Vector4 GetChildVector4Attributes(XmlNode node, string name, string x = "x", string y = "y", string z = "z", string w = "w")
    {
        float fx = GetChildFloatAttribute(node, name, x);
        float fy = GetChildFloatAttribute(node, name, y);
        float fz = GetChildFloatAttribute(node, name, z);
        float fw = GetChildFloatAttribute(node, name, w);
        return new Vector4(fx, fy, fz, fw);
    }

    public static XmlElement? GetChild(XmlElement element, string name)
    {
        return element.SelectSingleNodeFast(name) as XmlElement;
    }

    public static XmlElement AddChild(XmlDocument doc, XmlNode node, string name)
    {
        XmlElement child = doc.CreateElement(name);
        node.AppendChild(child);
        return child;
    }
    public static XmlElement AddChildWithInnerText(XmlDocument doc, XmlNode node, string name, string innerText)
    {
        XmlElement child = AddChild(doc, node, name);
        child.InnerText = innerText;
        return child;
    }
    public static XmlElement AddChildWithAttribute(XmlDocument doc, XmlNode node, string name, string attributeName, string attributeValue)
    {
        XmlElement child = AddChild(doc, node, name);
        child.SetAttribute(attributeName, attributeValue);
        return child;
    }




    public static byte[] GetRawByteArray(XmlNode? node, int fromBase = 16)
    {
        if (node == null) return new byte[0];
        var data = new List<byte>();
        var split = Regex.Split(node.InnerText, @"[\s\r\n\t]");
        for (int i = 0; i < split.Length; i++)
        {
            if (!string.IsNullOrEmpty(split[i]))
            {
                var str = split[i];
                if (string.IsNullOrEmpty(str)) continue;
                var val = Convert.ToByte(str, fromBase);
                data.Add(val);
            }
        }
        return data.ToArray();
    }
    public static byte[] GetChildRawByteArray(XmlNode node, string name, int fromBase = 16)
    {
        var cnode = node.SelectSingleNodeFast(name);
        return GetRawByteArray(cnode, fromBase);
    }
    public static byte[]? GetChildRawByteArrayNullable(XmlNode node, string name, int fromBase = 16)
    {
        var cnode = node.SelectSingleNodeFast(name);
        var arr = GetRawByteArray(cnode, fromBase);
        return ((arr != null) && (arr.Length > 0)) ? arr : null;
    }

    public static ushort[] GetRawUshortArray(XmlNode? node)
    {
        if (node == null) return [];
        var rawText = node.InnerText.AsSpan();
        var data = new List<ushort>(rawText.Length / 4); // This is by all means a really rough approximation which "should" fit in most cases
        foreach (var match in node.InnerText.AsSpan().SplitAny('\t', ' ', '\n', '\r'))
        {
            var value = rawText[match].Trim();
            if (value.IsEmpty)
                continue;

            _ = ushort.TryParse(value, out var val);
            data.Add(val);
        }
        return data.ToArray();
    }
    public static ushort[] GetChildRawUshortArray(XmlNode node, string name)
    {
        var cnode = node.SelectSingleNodeFast(name);
        return GetRawUshortArray(cnode);
    }
    public static ushort[]? GetChildRawUshortArrayNullable(XmlNode node, string name)
    {
        var cnode = node.SelectSingleNodeFast(name);
        var arr = GetRawUshortArray(cnode);
        return ((arr != null) && (arr.Length > 0)) ? arr : null;
    }

    public static uint[] GetRawUintArray(XmlNode? node)
    {
        if (node == null) return new uint[0];
        var data = new List<uint>();
        var split = Regex.Split(node.InnerText, @"[\s\r\n\t]");
        for (int i = 0; i < split.Length; i++)
        {
            if (!string.IsNullOrEmpty(split[i]))
            {
                var str = split[i];
                if (string.IsNullOrEmpty(str)) continue;
                var val = 0u;
                uint.TryParse(str, out val);
                data.Add(val);
            }
        }
        return data.ToArray();
    }
    public static uint[] GetChildRawUintArray(XmlNode node, string name)
    {
        var cnode = node.SelectSingleNodeFast(name);
        return GetRawUintArray(cnode);
    }
    public static uint[]? GetChildRawUintArrayNullable(XmlNode node, string name)
    {
        var cnode = node.SelectSingleNodeFast(name);
        var arr = GetRawUintArray(cnode);
        return ((arr != null) && (arr.Length > 0)) ? arr : null;
    }

    public static int[] GetRawIntArray(XmlNode? node)
    {
        if (node == null) return new int[0];
        var data = new List<int>();
        var split = Regex.Split(node.InnerText, @"[\s\r\n\t]");
        for (int i = 0; i < split.Length; i++)
        {
            if (!string.IsNullOrEmpty(split[i]))
            {
                var str = split[i];
                if (string.IsNullOrEmpty(str)) continue;
                var val = 0;
                int.TryParse(str, out val);
                data.Add(val);
            }
        }
        return data.ToArray();
    }
    public static int[] GetChildRawIntArray(XmlNode node, string name)
    {
        var cnode = node.SelectSingleNodeFast(name);
        return GetRawIntArray(cnode);
    }
    public static int[]? GetChildRawIntArrayNullable(XmlNode node, string name)
    {
        var cnode = node.SelectSingleNodeFast(name);
        var arr = GetRawIntArray(cnode);
        return ((arr != null) && (arr.Length > 0)) ? arr : null;
    }

    public static float[] GetRawFloatArray(XmlNode? node)
    {
        if (node == null) return new float[0];
        var items = new List<float>();
        var split = Regex.Split(node.InnerText, @"[\s\r\n\t]");//node.InnerText.Split('\n');// 
        for (int i = 0; i < split.Length; i++)
        {
            var s = split[i]?.Trim();
            if (string.IsNullOrEmpty(s)) continue;
            var f = FloatUtil.Parse(s);
            items.Add(f);
        }
        return items.ToArray();
    }
    public static float[] GetChildRawFloatArray(XmlNode node, string name)
    {
        var cnode = node.SelectSingleNodeFast(name);
        return GetRawFloatArray(cnode);
    }
    public static float[]? GetChildRawFloatArrayNullable(XmlNode node, string name)
    {
        var cnode = node.SelectSingleNodeFast(name);
        var arr = GetRawFloatArray(cnode);
        return ((arr != null) && (arr.Length > 0)) ? arr : null;
    }

    public static Vector2[] GetRawVector2Array(XmlNode? node)
    {
        if (node == null) return new Vector2[0];
        float x = 0f;
        float y = 0f;
        var items = new List<Vector2>();
        var split = node.InnerText.Split('\n');// Regex.Split(node.InnerText, @"[\s\r\n\t]");
        for (int i = 0; i < split.Length; i++)
        {
            var s = split[i]?.Trim();
            if (string.IsNullOrEmpty(s)) continue;
            var split2 = s.Split(',');// Regex.Split(s, @"[\s\t]");
            int c = 0;
            x = 0f; y = 0f;
            for (int n = 0; n < split2.Length; n++)
            {
                var ts = split2[n]?.Trim();
                if (string.IsNullOrEmpty(ts)) continue;
                var f = FloatUtil.Parse(ts);
                switch (c)
                {
                    case 0: x = f; break;
                    case 1: y = f; break;
                    //case 2: z = f; break;
                }
                c++;
            }
            if (c >= 2)
            {
                var val = new Vector2(x, y);
                items.Add(val);
            }
        }

        return items.ToArray();
    }
    public static Vector2[] GetChildRawVector2Array(XmlNode node, string name)
    {
        var cnode = node.SelectSingleNodeFast(name);
        return GetRawVector2Array(cnode);
    }

    public static Vector3[] GetRawVector3Array(XmlNode? node)
    {
        if (node == null) return new Vector3[0];
        float x = 0f;
        float y = 0f;
        float z = 0f;
        var items = new List<Vector3>();
        var split = node.InnerText.Split('\n');// Regex.Split(node.InnerText, @"[\s\r\n\t]");
        for (int i = 0; i < split.Length; i++)
        {
            var s = split[i]?.Trim();
            if (string.IsNullOrEmpty(s)) continue;
            var split2 = s.Split(',');// Regex.Split(s, @"[\s\t]");
            int c = 0;
            x = 0f; y = 0f;
            for (int n = 0; n < split2.Length; n++)
            {
                var ts = split2[n]?.Trim();
                if (string.IsNullOrEmpty(ts)) continue;
                var f = FloatUtil.Parse(ts);
                switch (c)
                {
                    case 0: x = f; break;
                    case 1: y = f; break;
                    case 2: z = f; break;
                }
                c++;
            }
            if (c >= 3)
            {
                var val = new Vector3(x, y, z);
                items.Add(val);
            }
        }

        return items.ToArray();
    }
    public static Vector3[] GetChildRawVector3Array(XmlNode node, string name)
    {
        var cnode = node.SelectSingleNodeFast(name);
        return GetRawVector3Array(cnode);
    }
    public static Vector3[]? GetChildRawVector3ArrayNullable(XmlNode node, string name)
    {
        var cnode = node.SelectSingleNodeFast(name);
        var arr = GetRawVector3Array(cnode);
        return ((arr != null) && (arr.Length > 0)) ? arr : null;
    }

    public static Vector4[] GetRawVector4Array(XmlNode? node)
    {
        if (node == null) return new Vector4[0];
        float x = 0f;
        float y = 0f;
        float z = 0f;
        float w = 0f;
        var items = new List<Vector4>();
        var split = node.InnerText.Split('\n');// Regex.Split(node.InnerText, @"[\s\r\n\t]");
        for (int i = 0; i < split.Length; i++)
        {
            var s = split[i]?.Trim();
            if (string.IsNullOrEmpty(s)) continue;
            var split2 = s.Split(',');// Regex.Split(s, @"[\s\t]");
            int c = 0;
            x = 0f; y = 0f;
            for (int n = 0; n < split2.Length; n++)
            {
                var ts = split2[n]?.Trim();
                if (string.IsNullOrEmpty(ts)) continue;
                var f = FloatUtil.Parse(ts);
                switch (c)
                {
                    case 0: x = f; break;
                    case 1: y = f; break;
                    case 2: z = f; break;
                    case 3: w = f; break;
                }
                c++;
            }
            if (c >= 4)
            {
                var val = new Vector4(x, y, z, w);
                items.Add(val);
            }
        }

        return items.ToArray();
    }
    public static Vector4[] GetChildRawVector4Array(XmlNode node, string name)
    {
        var cnode = node.SelectSingleNodeFast(name);
        return GetRawVector4Array(cnode);
    }
    public static Vector4[]? GetChildRawVector4ArrayNullable(XmlNode node, string name)
    {
        var cnode = node.SelectSingleNodeFast(name);
        var arr = GetRawVector4Array(cnode);
        return ((arr != null) && (arr.Length > 0)) ? arr : null;
    }

    public static Matrix4x4 GetMatrix(XmlNode? node)
    {
        if (node == null) return Matrix4x4.Identity;
        var arr = GetRawFloatArray(node);
        if ((arr == null) || (arr.Length != 16)) return Matrix4x4.Identity;
        return Matrix4x4.FromArray(arr);
    }
    public static Matrix4x4 GetChildMatrix(XmlNode node, string name)
    {
        var cnode = node.SelectSingleNodeFast(name);
        return GetMatrix(cnode);
    }

    [GeneratedRegex(@"[\s\r\n\t]")]
    private static partial Regex ArrayRegex();
}