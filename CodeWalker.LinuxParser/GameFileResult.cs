using CodeWalker.GameFiles;
using Spectre.Console;
using Spectre.Console.Rendering;

namespace CodeWalkerLinuxParser;

internal class GameFileResult : IComparable
{
    public long MemoryUsage => PhysicalMemoryUsage + VirtualMemoryUsage;
    public long VirtualMemoryUsage { get; set; }
    public long PhysicalMemoryUsage { get; set; }
    public string Name { get; set; }
    public List<TextureResult>? Textures { get; set; }
    public VertexCounts? VertexCounts { get; set; }
    public List<IRenderable> Renderable { get; set; }
    public long PossibleImprovement { get; set; }

    public GameFileResult(GameFile gameFile)
    {
        PossibleImprovement = gameFile.GetPossibleImprovement();
        (PhysicalMemoryUsage, VirtualMemoryUsage) = gameFile.GetMemoryUsage();
        Name = gameFile.Name ?? string.Empty;
        if (gameFile is YtdFile ytdFile)
        {
            Textures = [];
            foreach (var texture in ytdFile.TextureDict.Textures.DataItems)
            {
                Textures.Add(new TextureResult(texture));
            }
        }
        else
        {
            VertexCounts = gameFile.GetVertexCounts();
        }

        var renderables = new List<IRenderable>
        {
            new Text(
                $"{gameFile.Name}: {VirtualMemoryUsage / 1024f / 1024f:0.00}MB + {PhysicalMemoryUsage / 1024f / 1024f:0.00}MB = {MemoryUsage / 1024f / 1024f:0.00}MB ({PossibleImprovement / 1024f / 1024f:0.00}MB)",
                new Style(decoration: Decoration.Bold)
            )
        };
        Renderable = gameFile.GetRenderable(renderables);
    }

    public int CompareTo(object? obj)
    {
        if (obj == null)
        {
            return 1;
        }

        if (obj is GameFileResult ytdFileResult)
        {
            return MemoryUsage.CompareTo(ytdFileResult.MemoryUsage);
        }
        else
        {
            throw new ArgumentException("Object is not a Temperature");
        }
    }
}

public record TextureResult(long MemoryUsage, string Name, TextureFormat Format)
{
    public TextureResult(Texture texture) : this(texture.MemoryUsage, texture.Name, texture.Format)
    { }
}
