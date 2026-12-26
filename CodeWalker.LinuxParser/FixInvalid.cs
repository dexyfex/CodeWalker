using CodeWalker.GameFiles;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Xml.Linq;

namespace CodeWalkerLinuxParser;

public static class FixInvalid
{
    public static async Task FixInvalidAssets(string? path = null, bool ybnOnly = false)
    {
        path ??= Directory.GetCurrentDirectory();

        var fxap = Directory.GetFiles(path, ".fxap", SearchOption.AllDirectories);

        if (fxap.Length > 0)
        {
            Console.WriteLine("Dit is een escrowed resource, als je zeker weet dat je deze wilt fixen type dan Y in:");
            var input = Console.ReadLine();
            if (!string.Equals(input, "y", StringComparison.InvariantCultureIgnoreCase))
            {
                Console.WriteLine("Actie geannulleerd!");
                return;
            }
        }

        var dir = new DirectoryInfo(path);
        var entries = dir.GetFiles("*.ybn", SearchOption.AllDirectories);
        foreach (var entry in entries)
        {
            Console.WriteLine($"Fixing {entry.Name}");
            var data = File.ReadAllBytes(entry.FullName);
            var name = entry.Name;
                
            var header = Encoding.GetEncoding("utf-8").GetString(data, 0, 4);

            if (header.Equals("fxap", StringComparison.InvariantCultureIgnoreCase))
            {
                Console.WriteLine($"Skipping {entry.Name} file is escrowed");
                continue;
            }

            var ybn = await Utils.GetGameFileAsync(entry) as YbnFile;

            if (ybn is null)
            {
                throw new NullReferenceException("ybn file failed to load");
            }

            File.WriteAllBytes(entry.FullName, ybn.Save());
        }

        if (ybnOnly)
        {
            return;
        }
        var entriesYdr = dir.GetFiles("*.ydr", SearchOption.AllDirectories);
        foreach (var entry in entriesYdr)
        {
            Console.WriteLine($"Fixing {entry.Name}");
            var data = File.ReadAllBytes(entry.FullName);
            var name = entry.Name;

            var header = Encoding.GetEncoding("utf-8").GetString(data, 0, 4);

            if (header.Equals("fxap", StringComparison.InvariantCultureIgnoreCase))
            {
                Console.WriteLine($"Skipping {entry.Name} file is escrowed");
                continue;
            }

            var ydr = await Utils.GetGameFileAsync(entry) as YdrFile;

            if (ydr is null)
            {
                throw new NullReferenceException("ybn file failed to load");
            }

            File.WriteAllBytes(entry.FullName, ydr.Save());
        }
    }
}