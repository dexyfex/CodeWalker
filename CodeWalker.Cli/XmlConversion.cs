using System.Xml;
using CodeWalker.GameFiles;

namespace CodeWalker.Cli;

/// <summary>Converts game files to CodeWalker's XML and back, with the same names and folders as RPF Explorer.</summary>
internal static class XmlConversion
{
    /// <summary>The file types with both an export and an import.</summary>
    private static readonly HashSet<string> Extensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".ymt", ".ymf", ".ymap", ".ytyp", ".pso", ".cut", ".rel", ".ynd", ".ynv", ".ycd", ".ybn", ".ytd", ".ydr", ".ydd", ".yft",
        ".ypt", ".yld", ".yed", ".ywr", ".yvr", ".ypdb", ".yfd", ".awc", ".fxc", ".mrf",
    };

    /// <param name="Folder">Where the file goes, for a file from a folder: relative to the output folder.</param>
    internal sealed record Input(string Path, string Folder, bool Named);

    public static bool IsGameFile(string path) => Extensions.Contains(Path.GetExtension(path));

    /// <summary>For "model.yft.xml", but not for other XML files such as "handling.xml".</summary>
    public static bool IsConvertedXml(string path)
    {
        if (!path.EndsWith(".xml", StringComparison.OrdinalIgnoreCase)) return false;
        return IsGameFile(GetGameFileName(path));
    }

    /// <summary>"model.yft.xml" to "model.yft", and "peds.ymt.pso.xml" to "peds.ymt".</summary>
    public static string GetGameFileName(string xmlPath)
    {
        var name = Path.GetFileName(xmlPath);
        XmlMeta.GetXMLFormat(name.ToLowerInvariant(), out var trimLength);
        return name[..^Math.Min(trimLength, name.Length)];
    }

    /// <summary>The files themselves, and every file in the folders that matches.</summary>
    public static List<Input> FindInputs(IEnumerable<string> paths, Func<string, bool> matches)
    {
        var inputs = new List<Input>();
        foreach (var path in paths)
        {
            if (Directory.Exists(path))
            {
                inputs.AddRange(Directory.EnumerateFiles(path, "*", SearchOption.AllDirectories)
                    .Where(matches)
                    .Order(StringComparer.Ordinal)
                    .Select(f => new Input(f, Path.GetDirectoryName(Path.GetRelativePath(path, f))!, Named: false)));
            }
            else
            {
                inputs.Add(new Input(path, "", Named: true));
            }
        }
        return inputs.DistinctBy(i => Path.GetFullPath(i.Path)).ToList();
    }

    public static string GetOutputFolder(Input input, string? output)
        => output == null ? Path.GetDirectoryName(Path.GetFullPath(input.Path))! : Path.GetFullPath(Path.Combine(output, input.Folder));

    /// <summary>Writes the XML, and textures and such to a folder next to it with the name of the file.</summary>
    /// <returns>The path of the XML, or null when the file is escrowed.</returns>
    public static string? ToXml(string path, string outputFolder, bool overwrite)
    {
        if (!IsGameFile(path)) throw new InvalidDataException("There's no conversion to XML for this type of file.");

        var data = File.ReadAllBytes(path);
        if (IsEscrowed(data)) return null;

        // The name depends on what's in the file, but this is quicker than finding out after exporting everything.
        var name = Path.GetFileName(path);
        foreach (var suffix in (string[])[".xml", ".pso.xml", ".rbf.xml"])
        {
            CheckOverwrite(Path.Combine(outputFolder, name + suffix), overwrite);
        }

        var entry = Utils.CreateFileEntry(name, path, ref data);
        Directory.CreateDirectory(outputFolder);
        var xml = MetaXml.GetXml(entry, data, out var xmlName, outputFolder);
        if (string.IsNullOrEmpty(xml)) throw new InvalidDataException("Nothing in this file could be converted.");

        var xmlPath = Path.Combine(outputFolder, xmlName);
        File.WriteAllText(xmlPath, xml);
        return xmlPath;
    }

    /// <param name="original">The file the XML was made from, for the bone matrices. By default the one next to the XML, or the one to overwrite.</param>
    /// <returns>The path of the file, and something to tell about it.</returns>
    public static (string Path, string? Note) FromXml(string xmlPath, string outputFolder, string? original, bool overwrite)
    {
        if (!IsConvertedXml(xmlPath)) throw new InvalidDataException("The name should end with the type of file to make, such as model.yft.xml.");

        var name = GetGameFileName(xmlPath);
        var outputPath = Path.Combine(outputFolder, name);
        CheckOverwrite(outputPath, overwrite);

        var format = XmlMeta.GetXMLFormat(Path.GetFileName(xmlPath).ToLowerInvariant(), out _);
        var xmlFolder = Path.GetDirectoryName(Path.GetFullPath(xmlPath))!;
        var textureFolder = Path.Combine(xmlFolder, Path.GetFileNameWithoutExtension(name));
        var doc = new XmlDocument();
        doc.Load(xmlPath);

        string? note = null;
        byte[]? data;
        if (format is MetaFormat.Ydr or MetaFormat.Ydd or MetaFormat.Yft)
        {
            original ??= new[] { Path.Combine(xmlFolder, name), outputPath }.FirstOrDefault(File.Exists);
            (data, note) = BuildModel(doc, format, textureFolder, original);
        }
        else
        {
            data = XmlMeta.GetData(doc, format, textureFolder);
        }
        if (data == null) throw new InvalidDataException("This XML doesn't contain what's needed for this type of file.");

        Directory.CreateDirectory(outputFolder);
        File.WriteAllBytes(outputPath, data);
        return (outputPath, note);
    }

    private static (byte[] Data, string? Note) BuildModel(XmlDocument doc, MetaFormat format, string textureFolder, string? originalPath)
    {
        GameFile model = format switch
        {
            MetaFormat.Ydr => XmlYdr.GetYdr(doc, textureFolder),
            MetaFormat.Ydd => XmlYdd.GetYdd(doc, textureFolder),
            _ => XmlYft.GetYft(doc, textureFolder),
        };

        string? note = null;
        var skeletons = GetSkeletons(model);
        if (skeletons.Count > 0)
        {
            if (originalPath == null)
            {
                note = "bone matrices calculated from the bones, use --original to keep those of the original file";
            }
            else if (LoadModel(originalPath) is { } original)
            {
                var originals = GetSkeletons(original);
                var skipped = skeletons.Sum(s => originals.TryGetValue(s.Key, out var o) ? s.Value.CopyTransformations(o) : s.Value.Bones?.Items?.Length ?? 0);
                note = $"bone matrices from {originalPath}" + (skipped > 0 ? $", except for {skipped} bones that are new or moved" : "");
            }
            else
            {
                note = $"bone matrices calculated from the bones, because {originalPath} is escrowed";
            }
        }

        var data = model switch
        {
            YdrFile ydr => ydr.Save(),
            YddFile ydd => ydd.Save(),
            _ => ((YftFile)model).Save(),
        };
        return (data, note);
    }

    private static GameFile? LoadModel(string path)
    {
        var data = File.ReadAllBytes(path);
        if (IsEscrowed(data)) return null;

        var entry = Utils.CreateFileEntry(Path.GetFileName(path), path, ref data);
        return Path.GetExtension(path).ToLowerInvariant() switch
        {
            ".ydr" => RpfFile.GetFile<YdrFile>(entry, data),
            ".ydd" => RpfFile.GetFile<YddFile>(entry, data),
            ".yft" => RpfFile.GetFile<YftFile>(entry, data),
            _ => throw new InvalidDataException($"The original has to be a ydr, ydd or yft: {path}"),
        };
    }

    /// <summary>The skeletons, by which drawable they're of.</summary>
    private static Dictionary<string, Skeleton> GetSkeletons(GameFile file)
    {
        var skeletons = new Dictionary<string, Skeleton>();
        void Add(string key, DrawableBase? drawable)
        {
            // A drawable in a fragment can share the skeleton of the main one.
            if (drawable?.Skeleton is { } skeleton && !skeletons.ContainsValue(skeleton)) skeletons.TryAdd(key, skeleton);
        }

        switch (file)
        {
            case YdrFile ydr:
                Add("", ydr.Drawable);
                break;
            case YddFile ydd:
                var drawables = ydd.DrawableDict?.Drawables?.DataItems ?? [];
                var hashes = ydd.DrawableDict?.Hashes ?? [];
                for (int i = 0; i < drawables.Length; i++) Add(i < hashes.Length ? hashes[i].ToString() : $"#{i}", drawables[i]);
                break;
            case YftFile { Fragment: { } fragment }:
                Add("", fragment.Drawable);
                Add("cloth", fragment.DrawableCloth);
                var extra = fragment.DrawableArray?.DataItems ?? [];
                for (int i = 0; i < extra.Length; i++) Add($"#{i}", extra[i]);
                break;
        }
        return skeletons;
    }

    private static bool IsEscrowed(byte[] data) => data.AsSpan().StartsWith("FXAP"u8);

    private static void CheckOverwrite(string path, bool overwrite)
    {
        if (!overwrite && File.Exists(path)) throw new IOException($"{path} already exists. Use --overwrite to replace it.");
    }

    /// <summary>
    /// Converts every file, and prints what happened to each. Files that share a texture folder go one at a time.
    /// </summary>
    /// <param name="convert">Returns a line to print, or null when the file is escrowed.</param>
    /// <returns>The exit code: 1 when a file failed.</returns>
    public static async Task<int> RunAsync(List<Input> inputs, Func<Input, string?> convert, CancellationToken cancellationToken)
    {
        int converted = 0, skipped = 0, failed = 0;
        var output = new Lock();
        var groups = inputs.GroupBy(i => Path.Combine(Path.GetDirectoryName(Path.GetFullPath(i.Path))!, Path.GetFileName(i.Path).Split('.')[0]), StringComparer.OrdinalIgnoreCase);
        await Parallel.ForEachAsync(groups, cancellationToken, (group, token) =>
        {
            foreach (var input in group)
            {
                token.ThrowIfCancellationRequested();
                try
                {
                    var line = convert(input);
                    lock (output)
                    {
                        if (line != null)
                        {
                            converted++;
                            Console.WriteLine(line);
                        }
                        else if (input.Named)
                        {
                            failed++;
                            Console.Error.WriteLine($"{input.Path}: is escrowed, so it can't be converted");
                        }
                        else
                        {
                            skipped++;
                        }
                    }
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    lock (output)
                    {
                        failed++;
                        Console.Error.WriteLine($"{input.Path}: {ex.Message.ReplaceLineEndings(" ")}");
                    }
                }
            }
            return ValueTask.CompletedTask;
        });

        if (inputs.Count == 0)
        {
            Console.Error.WriteLine("No files to convert.");
            return 1;
        }
        if (inputs.Count > 1)
        {
            Console.WriteLine($"Converted {converted} files, {failed} failed, {skipped} skipped because they're escrowed.");
        }
        return failed > 0 ? 1 : 0;
    }
}
