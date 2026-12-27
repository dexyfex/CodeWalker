namespace CodeWalker.Core.Tests;

public class CacheTests
{
    private sealed class Item : Cacheable<int>;

    private static Item Add(Cache<int, Item> cache, int key, long size = 10)
    {
        var item = new Item { MemoryUsage = size };
        Assert.True(cache.TryAdd(key, item));
        return item;
    }

    /// <summary>Makes an item look last used longer ago than the cache time.</summary>
    private static void Age(Cache<int, Item> cache, Item item) => item.LastUseTime = cache.CurrentTime.AddSeconds(-cache.CacheTime - 1);

    [Fact]
    public void A_new_item_survives_the_next_frame()
    {
        var cache = new Cache<int, Item>(100, 60);
        var item = Add(cache, 1);

        cache.BeginFrame();

        Assert.Same(item, cache.TryGet(1));
        Assert.Equal(10, cache.CurrentMemoryUsage);
    }

    [Fact]
    public void A_new_item_is_not_dropped_to_make_room()
    {
        var cache = new Cache<int, Item>(100, 60);
        var item = Add(cache, 1, 100);

        Assert.False(cache.TryAdd(2, new Item { MemoryUsage = 10 }));

        Assert.Same(item, cache.TryGet(1));
    }

    [Fact]
    public void Expired_items_are_dropped()
    {
        var cache = new Cache<int, Item>(100, 60);
        Age(cache, Add(cache, 1));
        Add(cache, 2);

        cache.BeginFrame();

        Assert.Null(cache.TryGet(1));
        Assert.NotNull(cache.TryGet(2));
        Assert.Equal(10, cache.CurrentMemoryUsage);
    }

    [Fact]
    public void Touch_keeps_an_item_and_makes_it_the_most_recently_used()
    {
        var cache = new Cache<int, Item>(100, 60);
        var touched = Add(cache, 1);
        var other = Add(cache, 2);
        Age(cache, touched);
        Age(cache, other);

        cache.Touch(touched);
        cache.BeginFrame();

        Assert.Same(touched, cache.TryGet(1));
        Assert.Null(cache.TryGet(2)); //only found by Compact if the touched item moved behind it
    }

    [Fact]
    public void Touch_ignores_items_that_are_not_cached()
    {
        var cache = new Cache<int, Item>(100, 60);
        var old = Add(cache, 1);
        cache.Remove(1);
        cache.Touch(old);
        Assert.Equal(0, cache.Count);

        var current = Add(cache, 1);
        Age(cache, current);
        var time = current.LastUseTime;
        cache.Touch(old); //same key, but another item

        Assert.Equal(time, current.LastUseTime);
    }
}
