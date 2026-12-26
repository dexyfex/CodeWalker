using CodeWalker.GameFiles;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace CodeWalkerLinuxParser;

public class LODDistances : IComparable
{
    public float VLow { get; set; } = -1f;
    public float Low { get; set; } = -1f;
    public float Med { get; set; } = -1f;
    public float High { get; set; } = -1f;
    public string Path { get; set; }

    public LODDistances(GameFile gameFile)
    {
        Path = gameFile.FilePath ?? string.Empty;
    }

    public LODDistances(IEnumerable<LODDistances> lodDistances, GameFile gameFile) : this(gameFile)
    {
        VLow = lodDistances.Where(p => p.VLow > 0).Max(p => p.VLow);
        Low = lodDistances.Where(p => p.Low > 0).Max(p => p.Low);
        Med = lodDistances.Where(p => p.Med > 0).Max(m => m.Med);
        High = lodDistances.Where(p => p.High > 0).Max(m => m.High);
    }

    public LODDistances(DrawableBase drawable, GameFile gameFile): this(gameFile)
    {
        if (drawable.DrawableModels.VLow is not null)
        {
            VLow = drawable.LodDistVlow;
        }
        if (drawable.DrawableModels.Low is not null)
        {
            Low = drawable.LodDistLow;
        }
        if (drawable.DrawableModels.Med is not null)
        {
            Med = drawable.LodDistMed;
        }
        if (drawable.DrawableModels.High is not null)
        {
            High = drawable.LodDistHigh;
        }
    }

    public override string ToString()
    {
        return $"High: {High,7:0}\nMed: {Med,7:#,0} Low: {Low,7:#,0} VLow: {VLow,7:#,0} High: {High,7:#,0}";
    }

    public int CompareTo(object? other)
    {
        if (other == null) return 1;

        if (ReferenceEquals(this, other))
        {
            return 0;
        }

        if (other is not LODDistances lODDistances)
        {
            throw new ArgumentException($"Object is not an {nameof(LODDistances)}");
        }

        return VLow.CompareTo(lODDistances.VLow) + Low.CompareTo(lODDistances.Low) + Med.CompareTo(lODDistances.Med) + High.CompareTo(lODDistances.High);
    }
}

public static class GetLodDistancesExtensions
{
    public static LODDistances? GetLodDistances(this GameFile gameFile)
    {
        if (gameFile is null)
        {
            return null;
        }
        if (gameFile is YddFile yddFile)
        {
            return new LODDistances(yddFile.DrawableDict.Drawables.DataItems.Select((drawable) => new LODDistances(drawable, gameFile)), gameFile);
        }
        else if (gameFile is YdrFile ydrFile)
        {
            return new LODDistances(ydrFile.Drawable, gameFile);
        }
        else if (gameFile is YtdFile ytdFile)
        {
            return null;
        }
        else if (gameFile is YftFile yftFile)
        {
            return new LODDistances(yftFile.Fragment.Drawable, gameFile);
        }

        throw new NotImplementedException();
    }

    public static bool HasLodDistances(this GameFileType gameFileType)
    {
        switch(gameFileType)
        {
            case GameFileType.Ydd:
            case GameFileType.Ydr:
            case GameFileType.Yft:
                return true;
            default:
                return false;
        }
    }

    public static bool HasLodDistances(this FileInfo fileInfo)
    {
        if (fileInfo is null) return false;

        return fileInfo.GetGameFileType().HasLodDistances();
    }

    public static bool HasLodDistances(this GameFile gameFile)
    {
        if (gameFile is null)
        {
            return false;
        }

        if (gameFile is YddFile)
        {
            return true;
        }
        else if (gameFile is YdrFile)
        {
            return true;
        }
        else if (gameFile is YftFile)
        {
            return true;
        }

        return false;
    }
}
