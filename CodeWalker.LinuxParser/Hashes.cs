using CodeWalker.GameFiles;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace CodeWalkerLinuxParser;

public static class Hashes
{
    public static readonly ConcurrentDictionary<uint, string> HashLookup = new ConcurrentDictionary<uint, string>();

    static Hashes()
    {
    }
    public static async Task populateHashLookupAsync(string path)
    {
        if (!Directory.Exists(path))
        {
            Console.WriteLine($"{path} not found, showing hashes instead of names (see --resources-path)");
            return;
        }

        var dir = new DirectoryInfo(path);
        var files = dir.GetFiles("*.ydr", SearchOption.AllDirectories);

        await Parallel.ForEachAsync(files, async (file, cancellationToken) =>
        {
            var fileName = Path.GetFileNameWithoutExtension(file.FullName);
            var hash = JenkHash.GenHashLower(fileName);
            HashLookup.TryAdd(hash, fileName);
        });
    }

    public static string GetString(uint hash)
    {
        return HashLookup.GetValueOrDefault(hash, hash.ToString());
    }

    public static string GetString(string hash)
    {
        uint.TryParse(hash, out var hashValue);
        return HashLookup.GetValueOrDefault(hashValue, hash);
    }
}
