using System;
using System.Buffers;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using CodeWalker.GameFiles;
using CodeWalker.Properties;
using CodeWalker.World;
using Vortice.Direct3D11;

namespace CodeWalker.Rendering;

/// <summary>
/// Keeps the GPU resources made from game data.
/// <para>
/// The render thread asks for items with the Get methods. An item that is not on the GPU yet is queued, and the content thread
/// uploads it (<see cref="ContentThreadProc"/>). Items that go unused for longer than the cache time, or that have to make room
/// when a cache is full, are freed on the render thread at the end of a frame (<see cref="RenderThreadSync"/>), so nothing is
/// freed while a frame may still draw it.
/// </para>
/// </summary>
public sealed class RenderableCache
{
    private const int MaxItemsPerLoop = 1; //per cache per ContentThreadProc call, so every type keeps flowing
    private const long MB = 1024 * 1024;

    private readonly RenderableCacheLookup<DrawableBase, Renderable> _renderables;
    private readonly RenderableCacheLookup<Texture, RenderableTexture> _textures;
    private readonly RenderableCacheLookup<Bounds, RenderableBoundComposite> _boundcomps;
    private readonly RenderableCacheLookup<YmapGrassInstanceBatch, RenderableInstanceBatch> _instbatches;
    private readonly RenderableCacheLookup<YmapFile, RenderableLODLights> _lodlights;
    private readonly RenderableCacheLookup<YmapDistantLODLights, RenderableDistantLODLights> _distlodlights;
    private readonly RenderableCacheLookup<BasePathData, RenderablePathBatch> _pathbatches;
    private readonly RenderableCacheLookup<WaterQuad, RenderableWaterQuad> _waterquads;
    private readonly IRenderableCacheLookup[] _lookups;

    private readonly AutoResetEvent _workAvailable = new(false);
    private readonly Lock _updateLock = new(); //keeps UnloadAll and device loss out of a running ContentThreadProc
    private readonly long _unloadInterval = SecondsToTicks(Settings.Default.GPUCacheFlushTime);
    private readonly long _busyThreshold = SecondsToTicks(0.25);
    private long _lastUpdate = Stopwatch.GetTimestamp();
    private long _lastUnload = Stopwatch.GetTimestamp();
    private ID3D11Device? _device;

    public RenderableCache()
    {
        var settings = Settings.Default;
        var cacheTime = settings.GPUCacheTime;
        _renderables = new(settings.GPUGeometryCacheSize, cacheTime, _workAvailable);
        _textures = new(settings.GPUTextureCacheSize, cacheTime, _workAvailable);
        _boundcomps = new(settings.GPUBoundCompCacheSize, cacheTime, _workAvailable);
        _instbatches = new(64 * MB, cacheTime, _workAvailable); //todo: make the sizes below settings
        _lodlights = new(32 * MB, cacheTime, _workAvailable);
        _distlodlights = new(32 * MB, cacheTime, _workAvailable);
        _pathbatches = new(512 * MB, cacheTime, _workAvailable);
        _waterquads = new(4 * MB, cacheTime, _workAvailable);
        _lookups = [_renderables, _textures, _boundcomps, _instbatches, _lodlights, _distlodlights, _pathbatches, _waterquads];
    }

    internal static long SecondsToTicks(double seconds) => (long)(seconds * Stopwatch.Frequency);


    public long TotalGraphicsMemoryUse => Sum(static c => c.CacheUse);
    public int TotalItemCount => (int)Sum(static c => c.LoadedCount);
    public int TotalQueueLength => (int)Sum(static c => c.QueueLength);
    public int LoadedRenderableCount => _renderables.LoadedCount;
    public int LoadedTextureCount => _textures.LoadedCount;
    public int MemCachedRenderableCount => _renderables.CachedCount;
    public int MemCachedTextureCount => _textures.CachedCount;

    /// <summary>Totals since startup, of items uploaded to and freed from the GPU, and their sizes.</summary>
    public long LoadCount => Sum(static c => c.LoadCount);
    public long LoadedBytes => Sum(static c => c.LoadedBytes);
    public long UnloadCount => Sum(static c => c.UnloadCount);
    public long UnloadedBytes => Sum(static c => c.UnloadedBytes);

    private long Sum(Func<IRenderableCacheLookup, long> value) //read every frame by the profiler, so no allocations
    {
        long sum = 0;
        foreach (var lookup in _lookups)
            sum += value(lookup);
        return sum;
    }


    /// <summary>Set when items are queued for upload, so the content thread can sleep on it while there is nothing to do.</summary>
    public EventWaitHandle WorkAvailable => _workAvailable;

    public void OnDeviceCreated(ID3D11Device device)
    {
        _device = device;
    }

    public void OnDeviceDestroyed()
    {
        lock (_updateLock)
        {
            _device = null;
            ClearAll();
        }
    }

    /// <summary>Unloads everything from the GPU. Must be called from the render thread.</summary>
    public void UnloadAll()
    {
        lock (_updateLock)
        {
            ClearAll();
        }
    }

    private void ClearAll()
    {
        foreach (var lookup in _lookups)
            lookup.Clear();
    }

    /// <summary>Uploads queued items and picks the expired ones to free. Returns true while there is more work queued.</summary>
    public bool ContentThreadProc()
    {
        lock (_updateLock)
        {
            var device = _device;
            if (device == null) return false; //can't do anything with no device

            bool itemsStillPending = false;
            foreach (var lookup in _lookups)
                itemsStillPending |= lookup.LoadProc(device, MaxItemsPerLoop) >= MaxItemsPerLoop;

            //don't run the unload pass on every loop, or when loading is slow
            long now = Stopwatch.GetTimestamp();
            if ((now - _lastUnload > _unloadInterval) && (now - _lastUpdate < _busyThreshold))
            {
                foreach (var lookup in _lookups)
                    lookup.UnloadProc(now);
                _lastUnload = now;
            }

            _lastUpdate = Stopwatch.GetTimestamp();
            return itemsStillPending;
        }
    }

    /// <summary>Applies invalidations and frees the items picked by the content thread. Call at the end of each frame.</summary>
    public void RenderThreadSync()
    {
        var device = _device;
        foreach (var lookup in _lookups)
            lookup.RenderThreadSync(device);
    }


    public Renderable? GetRenderable(DrawableBase? drawable) => _renderables.Get(drawable);
    public RenderableTexture? GetRenderableTexture(Texture? texture) => _textures.Get(texture);
    public RenderableBoundComposite? GetRenderableBoundComp(Bounds? bound) => _boundcomps.Get(bound);
    public RenderableInstanceBatch? GetRenderableInstanceBatch(YmapGrassInstanceBatch? batch) => _instbatches.Get(batch);
    public RenderableDistantLODLights? GetRenderableDistantLODLights(YmapDistantLODLights? lights) => _distlodlights.Get(lights);
    public RenderableLODLights? GetRenderableLODLights(YmapFile? ymap) => _lodlights.Get(ymap);
    public RenderablePathBatch? GetRenderablePathBatch(BasePathData? pathdata) => _pathbatches.Get(pathdata);
    public RenderableWaterQuad? GetRenderableWaterQuad(WaterQuad? quad) => _waterquads.Get(quad);


    public void Invalidate(Bounds bounds) => _boundcomps.Invalidate(bounds);
    public void Invalidate(BasePathData path) => _pathbatches.Invalidate(path);
    public void Invalidate(YmapGrassInstanceBatch batch) => _instbatches.Invalidate(batch);
    public void Invalidate(YmapLODLight lodlight)
    {
        _lodlights.Invalidate(lodlight.LodLights?.Ymap);
        _distlodlights.Invalidate(lodlight.DistLodLights);
    }

    /// <summary>Rebuilds the LOD lights of a ymap now. Must be called from the render thread.</summary>
    public void InvalidateImmediate(YmapLODLights? lodlightsonly)
    {
        var device = _device;
        if (device != null) _lodlights.Reload(lodlightsonly?.Ymap, device);
    }
}


public abstract class RenderableCacheItem<TKey> where TKey : class
{
    public TKey Key;
    public volatile bool IsLoaded = false;
    public volatile bool LoadQueued = false;
    public long DataSize { get; set; }

    /// <summary>Stopwatch timestamp of the last frame that asked for this item.</summary>
    internal long LastUseTime;
    /// <summary>The bytes this item adds to its cache's use: changed only through <c>RenderableCacheLookup.Account</c>.</summary>
    internal long AccountedSize;
    /// <summary>Dropped from its cache before it was uploaded: free it as soon as it is.</summary>
    internal volatile bool Discarded;

    public abstract void Init(TKey key);
    public abstract void Load(ID3D11Device device);
    public abstract void Unload();
}


internal interface IRenderableCacheLookup
{
    long CacheUse { get; }
    int LoadedCount { get; }
    int CachedCount { get; }
    int QueueLength { get; }
    long LoadCount { get; }
    long LoadedBytes { get; }
    long UnloadCount { get; }
    long UnloadedBytes { get; }

    int LoadProc(ID3D11Device device, int maxItems);
    void UnloadProc(long now);
    void RenderThreadSync(ID3D11Device? device);
    void Clear();
}

/// <summary>
/// The cache of one item type.
/// <para>
/// Threads: <see cref="Get"/>, <see cref="Reload"/> and <see cref="RenderThreadSync"/> run on the render thread, which owns
/// <see cref="_items"/>. <see cref="LoadProc"/> and <see cref="UnloadProc"/> run on the content thread, which owns <see cref="_loaded"/>.
/// The queues pass items between them.
/// </para>
/// </summary>
internal sealed class RenderableCacheLookup<TKey, TVal> : IRenderableCacheLookup
    where TKey : class
    where TVal : RenderableCacheItem<TKey>, new()
{
    private static readonly long PressureEvictAge = RenderableCache.SecondsToTicks(1.0); //when full, free items unused this long
    private static readonly long PressureRetryInterval = RenderableCache.SecondsToTicks(0.1);

    private readonly ConcurrentQueue<TVal> _toLoad = new();
    private readonly ConcurrentQueue<TVal> _toUnload = new();
    private readonly ConcurrentQueue<TKey> _toInvalidate = new();
    private readonly List<TVal> _loaded = []; //content thread only
    private readonly Dictionary<TKey, TVal> _items = new(ReferenceEqualityComparer.Instance); //render thread only
    private readonly EventWaitHandle _workAvailable;
    private readonly long _cacheLimit;
    private readonly long _cacheTime;
    private long _cacheUse;
    private long _frameTime = Stopwatch.GetTimestamp(); //stamped on the items each frame uses
    private long _nextPressureEvict;

    private long _loadCount, _loadedBytes, _unloadCount, _unloadedBytes;

    public RenderableCacheLookup(long limit, double cacheTimeSeconds, EventWaitHandle workAvailable)
    {
        _cacheLimit = limit;
        _cacheTime = RenderableCache.SecondsToTicks(cacheTimeSeconds);
        _workAvailable = workAvailable;
    }

    public long CacheUse => Volatile.Read(ref _cacheUse);
    public int LoadedCount => _loaded.Count;
    public int CachedCount => _items.Count;
    public int QueueLength => _toLoad.Count;
    public long LoadCount => Interlocked.Read(ref _loadCount);
    public long LoadedBytes => Interlocked.Read(ref _loadedBytes);
    public long UnloadCount => Interlocked.Read(ref _unloadCount);
    public long UnloadedBytes => Interlocked.Read(ref _unloadedBytes);


    public TVal? Get(TKey? key)
    {
        if (key is null) return null;
        if (!_items.TryGetValue(key, out var item))
        {
            item = new TVal();
            item.Init(key);
            _items.Add(key, item);
        }
        Volatile.Write(ref item.LastUseTime, _frameTime);
        if (!item.IsLoaded && !item.LoadQueued)
        {
            item.LoadQueued = true;
            _toLoad.Enqueue(item);
            _workAvailable.Set();
        }
        return item;
    }

    public void Invalidate(TKey? key)
    {
        if (key is null) return;
        _toInvalidate.Enqueue(key);
    }

    /// <summary>Rebuilds an item from its key's current data. Render thread only.</summary>
    public void Reload(TKey? key, ID3D11Device device)
    {
        if (key is null || !_items.TryGetValue(key, out var item)) return;

        if (item.IsLoaded) //the content thread is done with it, so it can be rebuilt here
        {
            item.Unload();
            Account(item, 0);
            item.Init(key);
            item.Load(device);
            Account(item, item.DataSize);
        }
        else //the content thread may be uploading it right now: let the next Get build a fresh one, and free this one
        {
            item.Discarded = true;
            _items.Remove(key);
        }
    }


    public int LoadProc(ID3D11Device device, int maxItems)
    {
        int count = 0;
        while (count < maxItems && _toLoad.TryDequeue(out var item))
        {
            if (item.IsLoaded || item.Discarded)
                continue;
            
            count++;

            if (!HasRoomFor(item.DataSize) && !MakeRoom(item.DataSize))
            {
                item.LoadQueued = false; //tried again the next time it is used
                continue;
            }

            try
            {
                item.Load(device);
            }
            catch(Exception ex) //todo: report it
            {
                Trace.TraceError(ex.ToString());
                try { item.Unload(); } catch(Exception innerEx) { Trace.TraceError(innerEx.ToString()); } //free whatever was created before it failed
                item.LoadQueued = true; //and don't try again every frame
                continue;
            }

            _loaded.Add(item);
            Account(item, item.DataSize);
            Interlocked.Increment(ref _loadCount);
            Interlocked.Add(ref _loadedBytes, item.DataSize);
        }
        return count;
    }

    /// <summary>Picks the items not used for longer than the cache time, or dropped, to be freed by the render thread.</summary>
    public void UnloadProc(long now)
    {
        long cutoff = now - _cacheTime;
        var loaded = CollectionsMarshal.AsSpan(_loaded);
        int kept = 0;
        foreach (var item in loaded)
        {
            if (item.Discarded || Volatile.Read(ref item.LastUseTime) < cutoff)
                QueueUnload(item);
            else
                loaded[kept++] = item;
        }
        _loaded.RemoveRange(kept, loaded.Length - kept);
    }

    /// <summary>
    /// The cache is full: free the least recently used items, among those unused for <see cref="PressureEvictAge"/>, until
    /// <paramref name="size"/> fits. Doesn't wait for the cache time, so what's in view can replace what isn't.
    /// </summary>
    private bool MakeRoom(long size)
    {
        Debug.WriteLine($"Making room for {size}");
        long now = Stopwatch.GetTimestamp();
        if (now < _nextPressureEvict) return false; //nothing could be freed a moment ago, so don't sort again for every item
        _nextPressureEvict = now + PressureRetryInterval;

        var loaded = CollectionsMarshal.AsSpan(_loaded);
        var rented = ArrayPool<long>.Shared.Rent(loaded.Length);
        try
        {
            //sort on a snapshot of the use times: the render thread keeps changing them
            var useTimes = rented.AsSpan(0, loaded.Length);
            for (int i = 0; i < loaded.Length; i++)
                useTimes[i] = Volatile.Read(ref loaded[i].LastUseTime);
            useTimes.Sort(loaded);

            long cutoff = now - PressureEvictAge;
            int freed = 0;
            while (freed < loaded.Length && useTimes[freed] < cutoff && !HasRoomFor(size))
                QueueUnload(loaded[freed++]);
            _loaded.RemoveRange(0, freed);
        }
        finally
        {
            ArrayPool<long>.Shared.Return(rented);
        }
        return HasRoomFor(size);
    }

    private bool HasRoomFor(long size) => _cacheLimit - Volatile.Read(ref _cacheUse) > size;

    /// <summary>Its bytes count as free from now, so the content thread can use the room before the render thread frees it.</summary>
    private void QueueUnload(TVal item)
    {
        Account(item, 0);
        _toUnload.Enqueue(item);
    }

    /// <summary>
    /// Sets what an item adds to <see cref="_cacheUse"/>. Either thread may call it for the same item at any time, and the
    /// total stays right, since each item's share is swapped atomically.
    /// </summary>
    private void Account(TVal item, long size)
    {
        long previous = Interlocked.Exchange(ref item.AccountedSize, size);
        if (previous != size) Interlocked.Add(ref _cacheUse, size - previous);
    }


    public void RenderThreadSync(ID3D11Device? device)
    {
        Volatile.Write(ref _frameTime, Stopwatch.GetTimestamp());

        while (_toInvalidate.TryDequeue(out var key))
        {
            if (device != null) Reload(key, device);
        }

        while (_toUnload.TryDequeue(out var item))
        {
            //the key may already map to a newer item, after a Reload dropped this one
            if (_items.TryGetValue(item.Key, out var current) && ReferenceEquals(current, item))
                _items.Remove(item.Key);

            if (item.IsLoaded)
            {
                Interlocked.Increment(ref _unloadCount);
                Interlocked.Add(ref _unloadedBytes, item.DataSize);
            }
            item.Unload();
            item.LoadQueued = false;
            Account(item, 0);
        }
    }

    /// <summary>Frees everything. The content thread must not be running (hold the cache's update lock).</summary>
    public void Clear()
    {
        _toLoad.Clear();
        _toInvalidate.Clear();

        //items can be on the GPU without being in _loaded (waiting to be freed, or dropped by a Reload), so gather them all
        var items = new HashSet<TVal>(_loaded);
        items.UnionWith(_items.Values);
        while (_toUnload.TryDequeue(out var pending))
            items.Add(pending);

        foreach (var item in items)
        {
            if (item.IsLoaded)
            {
                Interlocked.Increment(ref _unloadCount);
                Interlocked.Add(ref _unloadedBytes, item.DataSize);
                item.Unload();
            }
            item.LoadQueued = false;
            Account(item, 0);
        }

        _loaded.Clear();
        _items.Clear();
        Interlocked.Exchange(ref _cacheUse, 0);
    }
}
