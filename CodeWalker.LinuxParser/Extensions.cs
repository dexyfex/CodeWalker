using CodeWalker.GameFiles;
using CodeWalker.Utils;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Threading.Tasks.Dataflow;

namespace CodeWalkerLinuxParser;

public static class Extensions
{
    public static (long, long) GetMemoryUsage(this GameFile gameFile)
    {
        return gameFile switch
        {
            null => (0, 0),
            YddFile yddFile => (yddFile.DrawableDict.PhysicalMemoryUsage, yddFile.DrawableDict.VirtualMemoryUsage),
            YdrFile ydrFile => (ydrFile.Drawable.PhysicalMemoryUsage, ydrFile.Drawable.VirtualMemoryUsage),
            YtdFile ytdFile => (ytdFile.TextureDict.MemoryUsage, 0),
            YftFile yftFile => (yftFile.Fragment.Drawable.PhysicalMemoryUsage,
                yftFile.Fragment.Drawable.VirtualMemoryUsage),
            _ => throw new NotImplementedException(
                $"GetMemoryUsage is not implemented for {gameFile.Name} ({gameFile.GetType()}")
        };
    }

    public static long GetPossibleImprovement(this DrawableBase drawable)
    {
        return drawable.ShaderGroup?.TextureDictionary?.Textures?.DataItems?.Sum(p => p.GetPossibleImprovement()) ?? 0;
    }

    public static long GetNumberOfPixels(ushort height, ushort width)
    {
        var sum = 0;
        while (height > 0 && width > 0)
        {
            sum += height * width;
            height /= 2;
            width /= 2;
        }

        return sum;
    }

    public static long GetPossibleImprovement(this Texture texture)
    {
        var bpp = DDSIO.DXTex.BitsPerPixel(DDSIO.GetDXGIFormat(texture.Format)) / 8;
        if (bpp > 1)
        {
            var pixels = GetNumberOfPixels(texture.Height, texture.Width);
            return (bpp - 1) * pixels;
        }

        return 0;
    }

    public static long GetPossibleImprovement(this GameFile gameFile)
    {
        return gameFile switch
        {
            YddFile yddFile => yddFile.Drawables.Sum(p => p.GetPossibleImprovement()),
            YdrFile ydrFile => ydrFile.Drawable.GetPossibleImprovement(),
            YftFile yftFile => yftFile.Fragment.Drawable.GetPossibleImprovement(),
            YtdFile ytdFile => ytdFile.TextureDict.Textures.DataItems.Sum(p => p.GetPossibleImprovement()),
            _ => throw new NotImplementedException($"GetPossibleImprovement is not supported for {gameFile.GetType()}")
        };
    }

    public static IEnumerable<(uint, DrawableBase)> GetDrawables(this GameFile gameFile)
    {
        switch (gameFile)
        {
            case YddFile yddFile:
            {
                for (int i = 0; i < yddFile.Drawables.Length; i++)
                {
                    yield return (yddFile.DrawableDict.Hashes[i], yddFile.DrawableDict.Drawables[i]);
                }

                break;
            }
            case YdrFile ydrFile:
                yield return (ydrFile.RpfFileEntry.ShortNameHash, ydrFile.Drawable);
                break;
            case YftFile yftFile:
                yield return (yftFile.RpfFileEntry.ShortNameHash, yftFile.Fragment.Drawable);
                break;
            case YtdFile ytdFile:
                yield break;
        }
    }

    public static long GetVertexCount(this DrawableGeometry drawableGeometry)
    {
        return drawableGeometry.VerticesCount;
    }

    public static long GetVertexCount(this DrawableModel drawableModel)
    {
        return drawableModel.Geometries.Sum((geometry) => geometry.GetVertexCount());
    }

    public static VertexCounts GetVertexCounts(this DrawableModelsBlock drawableModelsBlock)
    {
        return new VertexCounts(drawableModelsBlock);
    }

    public static VertexCounts GetVertexCounts(this DrawableBase drawable)
    {
        return drawable.DrawableModels.GetVertexCounts();
    }

    public static long GetVertexCount(this DrawableBase drawable)
    {
        return drawable.AllModels.Sum((model) => model.GetVertexCount());
    }

    public static long GetVertexCount(this GameFile gameFile)
    {
        return gameFile.GetVertexCounts()?.Total.VertexCount ?? 0;
    }

    public static VertexCounts? GetVertexCounts(this GameFile gameFile)
    {
        return gameFile switch
        {
            null => null,
            YddFile yddFile => new VertexCounts(
                yddFile.DrawableDict.Drawables.DataItems.Select((drawable) => drawable.GetVertexCounts())),
            YdrFile ydrFile => ydrFile.Drawable.GetVertexCounts(),
            YtdFile ytdFile => null,
            YftFile yftFile => yftFile.Fragment.Drawable.GetVertexCounts(),
            _ => throw new NotImplementedException()
        };
    }

    public static void PrintVertexCount(this GameFile gameFile)
    {
        Console.WriteLine(gameFile.GetVertexCount());
    }

    public static GameFileType GetGameFileType(this FileInfo fileInfo)
    {
        var extension = fileInfo.Extension;
        switch(extension)
        {
            case ".ytd":
                return GameFileType.Ytd;
            case ".ydr":
                return GameFileType.Ydr;
            case ".ydd":
                return GameFileType.Ydd;
            case ".yft":
                return GameFileType.Yft;
            case ".ybn":
                return GameFileType.Ybn;
            case ".ymap":
                return GameFileType.Ymap;
            case ".ymf":
                return GameFileType.Ymf;
            case ".ymt":
                return GameFileType.Ymt;
            case ".ytyp":
                return GameFileType.Ytyp;
            case ".ynd":
                return GameFileType.Ynd;
        }
        throw new NotImplementedException();
    }

        
}
