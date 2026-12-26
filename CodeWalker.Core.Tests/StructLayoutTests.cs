using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using CodeWalker.GameFiles;

namespace CodeWalker.Core.Tests;

/// <summary>
/// Meta and PSO structs are read and written by reinterpreting their bytes in place, so their
/// in-memory layout must match the file layout exactly. The structure info tables in MetaTypes
/// and PsoTypes give the size and field offsets that get written into files, so check every
/// struct named after a table entry against them.
/// </summary>
public partial class StructLayoutTests
{
    private static readonly Type[] CoreTypes = typeof(MetaTypes).Assembly.GetTypes();

    // Many names have both a Meta and a PSO layout; the C# structs for the PSO one are the IPsoSwapEnd ones.
    public static TheoryData<string> MetaStructs => StructsWithInfo(t => !IsPso(t), n => MetaTypes.GetStructureInfo(n) != null);
    public static TheoryData<string> PsoStructs => StructsWithInfo(IsPso, n => PsoTypes.GetStructureInfo(n) != null);

    private static bool IsPso(Type type) => typeof(IPsoSwapEnd).IsAssignableFrom(type);

    private static TheoryData<string> StructsWithInfo(Func<Type, bool> include, Func<MetaName, bool> hasInfo)
    {
        return new(CoreTypes
            .Where(t => t.IsValueType && !t.IsEnum && !t.IsGenericType && t.Namespace == "CodeWalker.GameFiles")
            .Where(include)
            .Where(t => TryGetMetaName(t.Name, out var name) && hasInfo(name))
            .Select(t => t.FullName!)
            .Order());
    }

    [Theory]
    [MemberData(nameof(MetaStructs))]
    public void Meta_struct_matches_structure_info(string typeName)
    {
        var type = CoreTypes.Single(t => t.FullName == typeName);
        TryGetMetaName(type.Name, out var name);
        var info = MetaTypes.GetStructureInfo(name);
        Assert.NotNull(info?.Entries);

        var entries = info.Entries
            .Where(e => e.EntryNameHash != (MetaName)MetaTypeName.ARRAYINFO)
            .Select(e => (e.EntryNameHash, e.DataOffset));
        AssertLayout(type, info.StructureSize, entries);
    }

    [Theory]
    [MemberData(nameof(PsoStructs))]
    public void Pso_struct_matches_structure_info(string typeName)
    {
        var type = CoreTypes.Single(t => t.FullName == typeName);
        TryGetMetaName(type.Name, out var name);
        var info = PsoTypes.GetStructureInfo(name);

        var entries = info.Entries
            .Where(e => e.EntryNameHash != (MetaName)MetaTypeName.ARRAYINFO)
            .Select(e => (e.EntryNameHash, (int)e.DataOffset));
        AssertLayout(type, info.StructureLength, entries);
    }

    [Fact]
    public void Finds_structs_to_check()
    {
        Assert.NotEmpty(MetaStructs);
        Assert.NotEmpty(PsoStructs);
    }

    private static void AssertLayout(Type type, int expectedSize, IEnumerable<(MetaName Name, int Offset)> entries)
    {
        var errors = new List<string>();

        // Marshal.OffsetOf reports the marshalled layout, which only matches the in-memory layout when
        // every field is blittable. bool and char are marshalled at a different size, and can shift
        // later fields without changing the total size when they land in padding.
        FindNonBlittableFields(type, "", errors);

        int managedSize = ManagedSizeOf(type);
        int marshalSize = Marshal.SizeOf(type);
        if (managedSize != expectedSize) errors.Add($"Unsafe.SizeOf is {managedSize}, expected {expectedSize}");
        if (marshalSize != expectedSize) errors.Add($"Marshal.SizeOf is {marshalSize}, expected {expectedSize}");

        var entryList = entries.ToList();
        var named = new Dictionary<MetaName, int>();
        var starts = new HashSet<int>();
        CollectFields(type, 0, entryList.Select(e => e.Name).ToHashSet(), named, starts);

        foreach (var (name, offset) in entryList)
        {
            if (named.TryGetValue(name, out var actual))
            {
                if (actual != offset) errors.Add($"{name} is at {actual}, expected {offset}");
            }
            else if (!starts.Contains(offset))
            {
                // the field has a readable name that isn't the entry's, but a field must still start there
                errors.Add($"no field starts at {offset}, for entry {name}");
            }
        }

        Assert.True(errors.Count == 0, $"{type.Name}:\n  " + string.Join("\n  ", errors));
    }

    // Records each field's offset, by entry name where the field is named after one. Struct fields
    // that aren't (like CTimeArchetypeDef._BaseArchetypeDef or CMloInstanceDef.CEntityDef) embed
    // another struct's entries at that point, so look inside them.
    private static void CollectFields(Type type, int baseOffset, HashSet<MetaName> entryNames, Dictionary<MetaName, int> named, HashSet<int> starts)
    {
        foreach (var field in type.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
        {
            int offset = baseOffset + (int)Marshal.OffsetOf(type, field.Name);
            starts.Add(offset);

            var memberName = BackingField().Match(field.Name) is { Success: true } m ? m.Groups[1].Value : field.Name;
            if (TryGetMetaName(memberName, out var name) && entryNames.Contains(name))
            {
                named.TryAdd(name, offset);
            }
            else if (field.FieldType.IsValueType && !field.FieldType.IsPrimitive && !field.FieldType.IsEnum)
            {
                CollectFields(field.FieldType, offset, entryNames, named, starts);
            }
        }
    }

    // Field names are MetaName members, or Unk_<hash> for hashes with no known name.
    private static bool TryGetMetaName(string memberName, out MetaName name)
    {
        if (UnknownHash().Match(memberName) is { Success: true } m)
        {
            name = (MetaName)uint.Parse(m.Groups[1].Value);
            return true;
        }
        return Enum.TryParse(memberName, false, out name) && !char.IsDigit(memberName[0]);
    }

    private static int ManagedSizeOf(Type type)
    {
        var sizeOf = typeof(Unsafe).GetMethod(nameof(Unsafe.SizeOf))!.MakeGenericMethod(type);
        return (int)sizeOf.Invoke(null, null)!;
    }

    private static void FindNonBlittableFields(Type type, string path, List<string> errors)
    {
        foreach (var field in type.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
        {
            var memberName = BackingField().Match(field.Name) is { Success: true } m ? m.Groups[1].Value : field.Name;
            var fieldType = field.FieldType;
            if (fieldType == typeof(bool) || fieldType == typeof(char) || !fieldType.IsValueType)
            {
                errors.Add($"{path}{memberName} is {fieldType.Name}, which isn't blittable; use a byte/ushort/etc. of the file's size");
            }
            else if (!fieldType.IsPrimitive && !fieldType.IsEnum && !fieldType.IsPointer)
            {
                FindNonBlittableFields(fieldType, $"{path}{memberName}.", errors);
            }
        }
    }

    [GeneratedRegex(@"^<(.+)>k__BackingField$")]
    private static partial Regex BackingField();

    [GeneratedRegex(@"^Unk_(\d+)$")]
    private static partial Regex UnknownHash();
}
