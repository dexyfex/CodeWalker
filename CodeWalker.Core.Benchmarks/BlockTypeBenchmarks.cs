using System.Reflection;
using System.Runtime.CompilerServices;
using BenchmarkDotNet.Attributes;
using CodeWalker.GameFiles;

namespace CodeWalker.Core.Benchmarks;

/// <summary>
/// How ResourceDataReader.ReadBlock picks the concrete type of a typed block (Bounds, ClipBase, ...),
/// called through a shared generic method as ReadBlock is. Only type resolution is timed, not Read.
/// </summary>
[MemoryDiagnoser]
public class BlockTypeBenchmarks
{
    private ResourceDataReader boundsReader = null!;
    private ResourceDataReader clipReader = null!;

    [GlobalSetup]
    public void Setup()
    {
        var bounds = new byte[64];
        bounds[16] = (byte)BoundsType.Box;
        boundsReader = new ResourceDataReader(bounds.Length, 0, bounds);

        var clip = new byte[64];
        clip[16] = (byte)ClipType.Animation;
        clipReader = new ResourceDataReader(clip.Length, 0, clip);
    }

    [Benchmark(Baseline = true)]
    public object Bounds_Old() => Old<Bounds>(boundsReader);

    [Benchmark]
    public object Bounds_New() => New<Bounds>(boundsReader);

    [Benchmark]
    public object ClipBase_Old() => Old<ClipBase>(clipReader);

    [Benchmark]
    public object ClipBase_New() => New<ClipBase>(clipReader);

    [Benchmark]
    public bool UsePool_IsAssignableFrom() => UsePoolCheck<Bounds>();

    [Benchmark]
    public bool UsePool_Cached() => UsePoolCached<Bounds>();

    // NoInlining keeps these as shared generic code, like ReadBlock; inlined into a caller with a known T, the JIT would fold them.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static bool UsePoolCheck<T>() where T : IResourceBlock => !typeof(IResourceNoCacheBlock).IsAssignableFrom(typeof(T));

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static bool UsePoolCached<T>() where T : IResourceBlock => Resolver<T>.UsePool;

    /// <summary>
    /// The previous ReadBlock: a throwaway new T(), then GetType on it. GetType used to be an interface
    /// call; here it's a direct static call, so if anything this flatters the old path.
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static T Old<T>(ResourceDataReader reader) where T : IResourceBlock, new()
    {
        var result = new T();
        if (result is IResourceXXSystemBlock)
        {
            result = (T)(result switch
            {
                Bounds => Bounds.GetType(reader),
                ClipBase => ClipBase.GetType(reader),
                _ => throw new NotSupportedException(),
            });
        }
        return result;
    }

    /// <summary>The current ReadBlock, with the same resolver as CodeWalker.Core's internal ResourceBlockInfo.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static T New<T>(ResourceDataReader reader) where T : IResourceBlock, new()
    {
        var typeResolver = Resolver<T>.Resolve;
        return typeResolver != null ? (T)typeResolver(reader, default) : new T();
    }

    private static class Resolver<T>
    {
        public static readonly bool UsePool = !typeof(IResourceNoCacheBlock).IsAssignableFrom(typeof(T));
        public static readonly ResourceBlockTypeResolverFunc? Resolve = typeof(IResourceXXSystemBlock).IsAssignableFrom(typeof(T))
            ? typeof(Resolver<T>).GetMethod(nameof(Invoke), BindingFlags.NonPublic | BindingFlags.Static)!
                .MakeGenericMethod(typeof(T)).CreateDelegate<ResourceBlockTypeResolverFunc>()
            : null;

        private static IResourceSystemBlock Invoke<TBlock>(ResourceDataReader reader, Span<object> parameters) where TBlock : IResourceXXSystemBlock
            => TBlock.GetType(reader, parameters);
    }
}
