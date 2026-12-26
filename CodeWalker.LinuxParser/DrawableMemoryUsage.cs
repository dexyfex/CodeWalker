using CodeWalker.GameFiles;
namespace CodeWalkerLinuxParser;
/// <summary>Vertex/index data (virtual) and embedded texture data (physical) of drawables, in bytes.</summary>
internal static class DrawableMemoryUsage
{
    extension(DrawableBase d)
    {
        public long VirtualMemoryUsage => d.AllModels?.Sum(m => m?.MemoryUsage ?? 0) ?? 0;
        public long PhysicalMemoryUsage => d.ShaderGroup?.TextureDictionary?.MemoryUsage ?? 0;
    }
    extension(DrawableDictionary d)
    {
        public long VirtualMemoryUsage => d.Drawables?.DataItems?.Sum(x => x.VirtualMemoryUsage) ?? 0;
        public long PhysicalMemoryUsage => d.Drawables?.DataItems?.Sum(x => x.PhysicalMemoryUsage) ?? 0;
    }
}
