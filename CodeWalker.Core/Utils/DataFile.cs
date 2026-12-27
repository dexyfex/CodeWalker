using System;
using System.IO;

namespace CodeWalker;

/// <summary>
/// Reads strings.txt and ShadersGen9Conversion.xml. They're embedded, so they're also there in a single-file program
/// or when Core is used as a NuGet package, but a file next to the program goes first so it can be customised.
/// </summary>
internal static class DataFile
{
    public static string ReadAllText(string fileName)
    {
        var path = Path.Combine(AppContext.BaseDirectory, fileName);
        if (File.Exists(path)) return File.ReadAllText(path);

        using var stream = typeof(DataFile).Assembly.GetManifestResourceStream(fileName)
            ?? throw new FileNotFoundException("Unable to load " + fileName);
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
