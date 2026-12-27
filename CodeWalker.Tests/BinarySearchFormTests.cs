using System.Reflection;
using CodeWalker.GameFiles;
using CodeWalker.Tools;

namespace CodeWalker.Tests;

/// <summary>
/// Which RpfManager the binary search uses, created without showing the form (which would start scanning the game).
/// </summary>
public sealed class BinarySearchFormTests : IDisposable
{
    private readonly bool originalIsGen9 = RpfManager.IsGen9;
    private readonly GameFileCache? originalInstance = GameFileCache.Instance;
    private readonly GameFileCache cache = new(1024, 60, Path.GetTempPath(), false, "", false, "", _ => { });

    public void Dispose()
    {
        RpfManager.IsGen9 = originalIsGen9;
        GameFileCache.Instance = originalInstance;
    }

    private static object? RpfManOf(BinarySearchForm form)
        => typeof(BinarySearchForm).GetField("RpfMan", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(form);

    [Fact]
    public void Uses_the_rpf_manager_of_a_loaded_cache()
    {
        cache.Init([]);
        using var form = new BinarySearchForm(cache);

        Assert.Same(cache.RpfMan, RpfManOf(form));
    }

    [Fact]
    public void Does_not_use_a_cache_that_is_still_loading()
    {
        using var notStarted = new BinarySearchForm(cache);
        Assert.Null(RpfManOf(notStarted));

        cache.Init([]);
        cache.IsInited = false; //as while Init is running, when the manager exists already
        using var loading = new BinarySearchForm(cache);
        Assert.Null(RpfManOf(loading));
    }
}
