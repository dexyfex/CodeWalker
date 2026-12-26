using CodeWalker.GameFiles;
using Spectre.Console;
using Spectre.Console.Rendering;
using System.ComponentModel;
using CodeWalker.Utils;

namespace CodeWalkerLinuxParser;

public static class MemoryUsage
{
    public static readonly HashSet<ushort> PowerOfTwos = [1, 2, 4, 8, 16, 32, 64, 128, 256, 512, 1024, 2048, 4096];

    public static void WriteLine(params object?[] oo)
    {
        foreach(var o in oo)
        {
            if (o == null)
            {
                Console.ResetColor();
            }
            else if (o is ConsoleColor color)
            {
                Console.ForegroundColor = color;
            }
            else
            {
                Console.Write(o);
            }
        }
        Console.WriteLine();
    }

    public static ConsoleColor GetColorFromMemoryUsage(long memoryUsage)
    {
        if (memoryUsage < 12 * 1024 * 1024)
        {
            return ConsoleColor.Green;
        }
        if (memoryUsage > 32 * 1024 * 1024)
        {
            return ConsoleColor.Yellow;
        }
        else if (memoryUsage > 64 * 1024 * 1024)
        {
            return ConsoleColor.Red;
        }

        return ConsoleColor.White;
    }

    public static Style? GetStyleFromMemoryUsage(long memoryUsage)
    {
        if (memoryUsage < 12 * 1024 * 1024)
        {
            return new Style(Color.Green, Color.Black);
        }
        if (memoryUsage > 32 * 1024 * 1024)
        {
            return new Style(Color.Yellow, Color.Black);
        }
        else if (memoryUsage > 64 * 1024 * 1024)
        {
            return new Style(Color.Red, Color.Black);
        }

        return null;
    }

    public static ConsoleColor GetColorFromTexture(Texture texture)
    {
        var bpp = texture.MemoryUsage / (texture.Width * texture.Height) * 8;
        if (bpp <= 8)
        {
            return ConsoleColor.Green;
        } else if (bpp <= 16)
        {
            return ConsoleColor.Yellow;
        }

        return ConsoleColor.Red;
    }

    public static Style? GetStyleFromTexture(Texture texture)
    {
        var bpp = texture.MemoryUsage / (texture.Width * texture.Height) * 8;
        if (bpp <= 8)
        {
            return new Style(Color.Green);
        }
        else if (bpp <= 16)
        {
            return new Style(Color.Orange1);
        }

        return new Style(Color.Red, Color.Black);
    }

    public static void PrintMemoryUsage(this DrawableBase drawable, string? name)
    {
        WriteLine($"{name}: {drawable.MemoryUsage / 1024f / 1024f: 0.00}MB; Texture: {(drawable.ShaderGroup.TextureDictionary?.MemoryUsage ?? 0f) / 1024f / 1024f: 0.00}MB");
        drawable.ShaderGroup.TextureDictionary?.PrintMemoryUsage();
    }

    public static void PrintMemoryUsage(this TextureDictionary textureDictionary, Grid grid)
    {
        foreach (var item in textureDictionary.Textures.DataItems)
        {
            grid.AddRow(new Text[] { new Text(""), new Text(item.Name), new Text($"{item.MemoryUsage / 1024f / 1024f:0.00}MB", GetStyleFromMemoryUsage(item.MemoryUsage)), new Text($"{item.Format}", GetStyleFromTexture(item)), new Text($"{item.Height} x {item.Width}") });
        }
    }

    public static void PrintMemoryUsage(this TextureDictionary textureDictionary, TreeNode node)
    {
        var table = new Table();

        table.AddColumns(new string[] { "Name", "Memory Usage", "Format", "Size" });
        foreach (var item in textureDictionary.Textures.DataItems)
        {
            table.AddRow(new Text[] { new Text(item.Name), new Text($"{item.MemoryUsage / 1024f / 1024f:0.00}MB", GetStyleFromMemoryUsage(item.MemoryUsage)), new Text($"{item.Format}", GetStyleFromTexture(item)), new Text($"{item.Height} x {item.Width}") });
        }

        node.AddNode(table);
    }

    public static void PrintMemoryUsage(this TextureDictionary textureDictionary)
    {
        foreach (var item in textureDictionary.Textures.DataItems)
        {
            WriteLine($"\t{item.Name}: ", GetColorFromMemoryUsage(item.MemoryUsage), $"{item.MemoryUsage / 1024f / 1024f:0.00}MB ", null, GetColorFromTexture(item), $"{item.Format} ", null, item.Height, " x ", item.Width);
        }
    }

    public static void PrintMemoryUsage(this Drawable drawable)
    {
        drawable.PrintMemoryUsage(drawable.Name);
    }

    public static void PrintMemoryUsage(this FragDrawable drawable)
    {
        drawable.PrintMemoryUsage(drawable.Name);
    }

    public static void PrintMemoryUsage(this GameFile gameFile)
    {
        if (gameFile is YddFile yddFile)
        {
            foreach (var drawable in yddFile.Drawables)
            {
                drawable.PrintMemoryUsage(gameFile.Name);
            }
        }
        else if (gameFile is YdrFile ydrFile)
        {
            ydrFile.Drawable.PrintMemoryUsage();
        }
        else if (gameFile is YftFile yftFile)
        {
            yftFile.Fragment.Drawable.PrintMemoryUsage();
        }
        else if (gameFile is YtdFile ytdFile)
        {
            ytdFile.TextureDict.PrintMemoryUsage();
        }
        else
        {
            throw new NotSupportedException();
        }

    }

    public static List<IRenderable> GetRenderable(this GameFile gameFile, List<IRenderable>? list = null)
    {
        list ??= [];
        if (gameFile is YddFile yddFile)
        {
            foreach (var drawable in yddFile.Drawables)
            {
                list.Add(new Padder(drawable.GetRenderable(drawable.Name)).PadLeft(4));
            }
        }
        else if (gameFile is YdrFile ydrFile)
        {
            list.Add(new Padder(ydrFile.Drawable.GetRenderable(ydrFile.Name)).PadLeft(4));
        }
        else if (gameFile is YftFile yftFile)
        {
            list.Add(new Padder(yftFile.Fragment.Drawable.GetRenderable(yftFile.Name)).PadLeft(4));
        }
        else if (gameFile is YtdFile ytdFile)
        {
            list.Add(new Padder(ytdFile.TextureDict.GetRenderable()).PadLeft(4));
        }
        else
        {
            throw new NotSupportedException();
        }

        return list;
    }

    public static void GetRenderable(this GameFile gameFile, Table table)
    {
        if (gameFile is YddFile yddFile)
        {
            foreach (var drawable in yddFile.Drawables)
            {
                table.AddRow(new Padder(drawable.GetRenderable(drawable.Name)).PadLeft(4));
            }
        }
        else if (gameFile is YdrFile ydrFile)
        {
            table.AddRow(new Padder(ydrFile.Drawable.GetRenderable(ydrFile.Name)).PadLeft(4));
        }
        else if (gameFile is YftFile yftFile)
        {
            table.AddRow(new Padder(yftFile.Fragment.Drawable.GetRenderable(yftFile.Name)).PadLeft(4));
        }
        else if (gameFile is YtdFile ytdFile)
        {
            table.AddRow(new Padder(ytdFile.TextureDict.GetRenderable()).PadLeft(4));
        }
        else
        {
            throw new NotSupportedException();
        }
    }

    public static IRenderable GetRenderable(this DrawableBase drawable, string? name = "")
    {
        var table = new Table();

        table.AddColumn("Name");

        table.AddRow(new IRenderable[] { new Text($"{name}: {drawable.MemoryUsage / 1024f / 1024f: 0.00}MB; Texture: {(drawable.ShaderGroup.TextureDictionary?.MemoryUsage ?? 0f) / 1024f / 1024f: 0.00}MB") });

        var renderable = drawable.ShaderGroup.TextureDictionary?.GetRenderable();
        if (renderable is not null)
        {
            table.AddRow(renderable);
        }

        table.HideHeaders();

        return table;
    }

    public static IRenderable GetRenderable(this TextureDictionary textureDictionary, int? maxLength = null, Table table = null)
    {
        if (table == null)
        {
            table = new Table();

            table.AddColumns(new string[] { "Name", "Memory Usage", "Format", "Size" });
        }

        if (maxLength != null)
        {
            table.Columns[0].Width = maxLength.Value;
        }
        foreach (var item in textureDictionary.Textures.DataItems.OrderBy(p => p.MemoryUsage))
        {
            table.AddRow(new Text[] { new Text(item.Name), new Text($"{item.MemoryUsage / 1024f / 1024f:0.00}MB", GetStyleFromMemoryUsage(item.MemoryUsage)), new Text($"{item.Format}", GetStyleFromTexture(item)), new Text($"{item.Height} x {item.Width}") });
        }

        table.HideHeaders();
        return table;
    }

    public static string? ToDescriptionString(this TextureError val)
    {
        var attributes = val
            .GetType()?
            .GetField(val.ToString())?
            .GetCustomAttributes(typeof(DescriptionAttribute), false) as DescriptionAttribute[];

        if (attributes == null)
        {
            return null;
        }
        return (attributes?.Length ?? 0) > 0 ? attributes[0].Description : null;
    }

    public enum TextureError
    {
        None = 0,
        [Description("Compressed script_rt texture")]
        CompressedScriptRt,
        [Description("Uncompressed texture")]
        Uncompressed,
        [Description("Texture resolution is not a power of two (2, 4, 8, 16, 32, 64, 128, etc.)")]
        NonPowerOfTwo,
        [Description("Texture resolution is too high")]
        ResolutionTooHigh
    }

    public static TextureError Validate(this Texture texture, ushort maxResolution = ushort.MaxValue)
    {
        ArgumentNullException.ThrowIfNull(texture, nameof(texture));

        var pixels = texture.Width * texture.Height;

        if (texture.Name.Contains("script_rt", StringComparison.OrdinalIgnoreCase) && DDSIO.DXTex.IsCompressed(DDSIO.GetDXGIFormat(texture.Format)))
        {
            return TextureError.CompressedScriptRt;
        }

        if (pixels > 128 * 128 && DDSIO.DXTex.BitsPerPixel(DDSIO.GetDXGIFormat(texture.Format)) > 8)
        {
            return TextureError.Uncompressed;
        }

        if (!PowerOfTwos.Contains(texture.Width) || !PowerOfTwos.Contains(texture.Height))
        {
            return TextureError.NonPowerOfTwo;
        }

        if (texture.Width > maxResolution || texture.Height > maxResolution)
        {
            return TextureError.ResolutionTooHigh;
        }

        return TextureError.None;
    }
}
