/*
    Copyright(c) 2015 Neodymium

    Permission is hereby granted, free of charge, to any person obtaining a copy
    of this software and associated documentation files (the "Software"), to deal
    in the Software without restriction, including without limitation the rights
    to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
    copies of the Software, and to permit persons to whom the Software is
    furnished to do so, subject to the following conditions:

    The above copyright notice and this permission notice shall be included in
    all copies or substantial portions of the Software.

    THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
    IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
    FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
    AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
    LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
    OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN
    THE SOFTWARE.
*/

//shamelessly stolen and mangled


using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;

namespace CodeWalker.GameFiles;

/// <summary>
/// Represents a resource data reader.
/// </summary>
public sealed class ResourceDataReader : DataReader
{
    public bool IsGen9 = RpfManager.IsGen9;

    private const long SYSTEM_BASE = 0x50000000;
    private const long GRAPHICS_BASE = 0x60000000;

    private readonly Stream _systemStream;
    private readonly Stream _graphicsStream;

    public RpfResourceFileEntry FileEntry { get; set; }

    // this is a dictionary that contains all the resource blocks
    // which were read from this resource reader
    public Dictionary<long, IResourceBlock> blockPool = new ();
#if RESOURCE_ANALYZER
        public Dictionary<long, object> arrayPool = new Dictionary<long, object>();
#endif

    /// <summary>
    /// Gets the length of the underlying stream.
    /// </summary>
    public override long Length => -1;

    /// <summary>
    /// Gets or sets the position within the underlying stream.
    /// </summary>
    public override long Position
    {
        get;
        set;
    }

    /// <summary>
    /// Initializes a new resource data reader for the specified system- and graphics-stream.
    /// </summary>
    public ResourceDataReader(Stream systemStream, Stream graphicsStream, Endianess endianess = Endianess.LittleEndian)
        : base(null, endianess)
    {
        this._systemStream = systemStream;
        this._graphicsStream = graphicsStream;
    }

    public ResourceDataReader(RpfResourceFileEntry resentry, byte[] data, Endianess endianess = Endianess.LittleEndian)
        : base(null, endianess)
    {
        FileEntry = resentry;
        var systemSize = resentry.SystemSize;
        var graphicsSize = resentry.GraphicsSize;
        
        this._systemStream = new MemoryStream(data, 0, systemSize);
        this._graphicsStream = new MemoryStream(data, systemSize, graphicsSize);
        Position = 0x50000000;
    }

    public ResourceDataReader(int systemSize, int graphicsSize, byte[] data, Endianess endianess = Endianess.LittleEndian)
        : base((Stream)null, endianess)
    {
        this._systemStream = new MemoryStream(data, 0, systemSize);
        this._graphicsStream = new MemoryStream(data, systemSize, graphicsSize);
        Position = 0x50000000;
    }



    /// <summary>
    /// Reads data from the underlying stream. This is the only method that directly accesses
    /// the data in the underlying stream.
    /// </summary>
    protected override byte[] ReadFromStream(int count, bool ignoreEndianess = false)
    {
        var buffer = new byte[count];
        if ((Position & SYSTEM_BASE) == SYSTEM_BASE)
        {
            // read from system stream...

            _systemStream.Position = Position & ~0x50000000;

            _systemStream.ReadExactly(buffer, 0, count);

            // handle endianess
            if (!ignoreEndianess && Endianess == Endianess.BigEndian)
            {
                buffer.AsSpan().Reverse();
            }

            Position = _systemStream.Position | 0x50000000;
            return buffer;

        }
        if ((Position & GRAPHICS_BASE) == GRAPHICS_BASE)
        {
            // read from graphic stream...

            _graphicsStream.Position = Position & ~0x60000000;

            _graphicsStream.ReadExactly(buffer, 0, count);

            // handle endianess
            if (!ignoreEndianess && (Endianess == Endianess.BigEndian))
            {
                buffer.AsSpan().Reverse();
            }

            Position = _graphicsStream.Position | 0x60000000;
            return buffer;
        }
        throw new Exception("illegal position!");
    }

    protected override void ReadFromStream(Span<byte> buffer, bool ignoreEndianess = false)
    {
        if ((Position & SYSTEM_BASE) == SYSTEM_BASE)
        {
            // read from system stream...

            _systemStream.Position = Position & ~0x50000000;

            var read = _systemStream.Read(buffer); // not ReadExactly: some blocks read past the end of the stream (net8 behaviour)
            buffer[read..].Clear(); // callers stackalloc this with SkipLocalsInit; past the end must read as 0, as it used to

            // handle endianess
            if (!ignoreEndianess && (Endianess == Endianess.BigEndian))
            {
                buffer.Reverse();
            }

            Position = _systemStream.Position | 0x50000000;
            return;
        }
        if ((Position & GRAPHICS_BASE) == GRAPHICS_BASE)
        {
            // read from graphic stream...

            _graphicsStream.Position = Position & ~0x60000000;

            var read = _graphicsStream.Read(buffer); // not ReadExactly: some blocks read past the end of the stream (net8 behaviour)
            buffer[read..].Clear(); // callers stackalloc this with SkipLocalsInit; past the end must read as 0, as it used to

            // handle endianess
            if (!ignoreEndianess && (Endianess == Endianess.BigEndian))
            {
                buffer.Reverse();
            }

            Position = _graphicsStream.Position | 0x60000000;
            return;
        }
        throw new Exception("illegal position!");
    }

    protected override int ReadAvailable(Span<byte> buffer)
    {
        ReadFromStream(buffer, true); // past the end reads as 0, so a string there ends at the stream end
        return buffer.Length;
    }

    /// <summary>
    /// Returns true with the already read block if this position was read before as a T; otherwise
    /// returns false with a new, pooled, unread block.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private bool TryGetPooledBlock<T>(out T block) where T : IResourceBlock, new()
    {
        var usepool = ResourceBlockInfo<T>.UsePool;
        if (usepool)
        {
            // make sure to return the same object if the same
            // block is read again...
            if (blockPool.TryGetValue(Position, out var value))
            {
                if (value is T tblk)
                {
                    Position += value.BlockLength;
                    block = tblk;
                    return true;
                }
                else
                {
                    usepool = false;
                }
            }
        }

        // typed blocks pick their concrete type from the data, so skip the throwaway new T()
        var typeResolver = ResourceBlockInfo<T>.Resolve;
        block = typeResolver != null ? (T)typeResolver(this) : new T();

        if (usepool)
        {
            blockPool[Position] = block;
        }

        return false;
    }

    /// <summary>
    /// Reads a block.
    /// </summary>
    public T ReadBlock<T>() where T : IResourceBlock, new()
    {
        if (!TryGetPooledBlock(out T result))
        {
            result.Read(this);
        }
        return result;
    }

    /// <summary>
    /// Reads a block that needs arguments from its parent, such as an element count.
    /// </summary>
    public T ReadBlock<T, TArgs>(TArgs args) where T : IResourceBlock<TArgs>, new()
    {
        if (!TryGetPooledBlock(out T result))
        {
            result.Read(this, args);
        }
        return result;
    }

    /// <summary>
    /// Reads a block at a specified position.
    /// </summary>
    public T ReadBlockAt<T>(ulong position) where T : IResourceBlock, new()
    {
        if (position == 0)
        {
            return default;
        }

        var positionBackup = Position;

        Position = (long)position;
        var result = ReadBlock<T>();
        Position = positionBackup;

        return result;
    }

    /// <summary>
    /// Reads a block that needs arguments from its parent at a specified position.
    /// </summary>
    public T ReadBlockAt<T, TArgs>(ulong position, TArgs args) where T : IResourceBlock<TArgs>, new()
    {
        if (position == 0)
        {
            return default;
        }

        var positionBackup = Position;

        Position = (long)position;
        var result = ReadBlock<T, TArgs>(args);
        Position = positionBackup;

        return result;
    }

    /// <summary>
    /// Reads a block that takes an element count or byte length at a specified position.
    /// </summary>
    public T ReadBlockAt<T>(ulong position, int count) where T : IResourceBlock<int>, new()
        => ReadBlockAt<T, int>(position, count);

    [return: NotNullIfNotNull(nameof(pointers))]
    public T[]? ReadBlocks<T>(ulong[]? pointers) where T : IResourceBlock, new()
    {
        if (pointers is null)
            return null;
        
        var count = pointers.Length;
        var items = new T[count];
        for (int i = 0; i < count; i++)
        {
            items[i] = ReadBlockAt<T>(pointers[i]);
        }
        return items;
    }
    
    public byte[]? ReadBytesAt(ulong position, uint count, bool cache = true)
    {
        long pos = (long)position;
        if ((pos <= 0) || (count == 0))
            return null;
        
        var posbackup = Position;
        Position = pos;
        var result = ReadBytes((int)count);
        Position = posbackup;
#if RESOURCE_ANALYZER
            if (cache) arrayPool[(long)position] = result;
#endif
        return result;
    }
    
    public ushort[]? ReadUshortsAt(ulong position, uint count, bool cache = true)
    {
        if (position <= 0 || count == 0)
            return null;

        //var result = new ushort[count];
        var length = count * 2;
        var data = ReadBytesAt(position, length, false);
        var result = MemoryMarshal.Cast<byte, ushort>(data.AsSpan(0, (int)length)).ToArray();
        
#if RESOURCE_ANALYZER
            if (cache) arrayPool[(long)position] = result;
#endif
        
        return result;
    }
    
    public short[]? ReadShortsAt(ulong position, uint count, bool cache = true)
    {
        if ((position <= 0) || (count == 0)) return null;
        var length = count * 2;
        byte[] data = ReadBytesAt(position, length, false);

        var result = MemoryMarshal.Cast<byte, short>(data.AsSpan(0, (int)length)).ToArray();
#if RESOURCE_ANALYZER
            if (cache) arrayPool[(long)position] = result;
#endif
        
        return result;
    }
    
    public uint[]? ReadUintsAt(ulong position, uint count, bool cache = true)
    {
        if ((position <= 0) || (count == 0)) return null;
        
        var length = count * 4;
        byte[] data = ReadBytesAt(position, length, false);

        var result = MemoryMarshal.Cast<byte, uint>(data.AsSpan(0, (int)length)).ToArray();

#if RESOURCE_ANALYZER
            if (cache) arrayPool[(long)position] = result;
#endif

        return result;
    }
    
    public ulong[]? ReadUlongsAt(ulong position, uint count, bool cache = true)
    {
        if ((position <= 0) || (count == 0)) return null;
        
        var length = count * 8;
        byte[] data = ReadBytesAt(position, length, false);

        var result = MemoryMarshal.Cast<byte, ulong>(data.AsSpan(0, (int) length)).ToArray();

#if RESOURCE_ANALYZER
            if (cache) arrayPool[(long)position] = result;
#endif

        return result;
    }
    
    public float[]? ReadFloatsAt(ulong position, uint count, bool cache = true)
    {
        if (position <= 0 || count == 0)
        {
            return null;
        }

        //var result = new float[count];
        var length = count * 4;
        byte[] data = ReadBytesAt(position, length, false);

        var result = MemoryMarshal.Cast<byte, float>(data.AsSpan(0, (int)length)).ToArray();

#if RESOURCE_ANALYZER
            if (cache) arrayPool[(long)position] = result;
#endif

        return result;
    }
    public T[]? ReadStructsAt<T>(ulong position, uint count, bool cache = true) where T : struct
    {
        if ((position <= 0) || (count == 0))
            return null;

        uint structsize = (uint)Unsafe.SizeOf<T>();
        var length = count * structsize;
        byte[] data = ReadBytesAt(position, length, false);

        var result = MemoryMarshal.Cast<byte, T>(data.AsSpan(0, (int)length)).ToArray();
#if RESOURCE_ANALYZER
            if (cache) arrayPool[(long)position] = result;
#endif

        return result;
    }
    
    public T[] ReadStructs<T>(uint count) where T : struct
    {
        var structsize = Unsafe.SizeOf<T>();
        //var result = new T[count];
        var length = (int)count * structsize;
        byte[] data = ReadBytes(length);

        return MemoryMarshal.Cast<byte, T>(data.AsSpan(0, length)).ToArray();
    }

    public T ReadStruct<T>() where T : struct
    {
        Span<byte> bytes = stackalloc byte[Unsafe.SizeOf<T>()];
        ReadBytes(bytes);
        return MemoryMarshal.Read<T>(bytes);
    }

    public T ReadStructAt<T>(long position) where T : struct
    {
        if (position <= 0)
            return default;
        var posbackup = Position;
        Position = position;
        var result = ReadStruct<T>();
        Position = posbackup;
        return result;
    }

    public string? ReadStringAt(ulong position)
    {
        long newpos = (long)position;
        if (newpos <= 0)
            return null;
        
        var lastpos = Position;
        Position = newpos;
        var result = ReadString();
        Position = lastpos;
#if RESOURCE_ANALYZER
            arrayPool[newpos] = result;
#endif
        return result;
    }

}



/// <summary>
/// Represents a resource data writer.
/// </summary>
public sealed class ResourceDataWriter : DataWriter
{
    public bool IsGen9 = false;//this needs to be specifically set by ResourceBuilder

    private const long SYSTEM_BASE = 0x50000000;
    private const long GRAPHICS_BASE = 0x60000000;

    private Stream systemStream;
    private Stream graphicsStream;

    /// <summary>
    /// Gets the length of the underlying stream.
    /// </summary>
    public override long Length => -1;

    /// <summary>
    /// Gets or sets the position within the underlying stream.
    /// </summary>
    public override long Position
    {
        get;
        set;
    }

    /// <summary>
    /// Initializes a new resource data reader for the specified system- and graphics-stream.
    /// </summary>
    public ResourceDataWriter(Stream systemStream, Stream graphicsStream, Endianess endianess = Endianess.LittleEndian)
        : base((Stream)null, endianess)
    {
        this.systemStream = systemStream;
        this.graphicsStream = graphicsStream;
    }

    /// <summary>
    /// Writes data to the underlying stream. This is the only method that directly accesses
    /// the data in the underlying stream.
    /// </summary>
    protected override void WriteToStream(ReadOnlySpan<byte> value, bool ignoreEndianess = true)
    {
        if ((Position & SYSTEM_BASE) == SYSTEM_BASE)
        {
            // write to system stream...

            systemStream.Position = Position & ~SYSTEM_BASE;

            // handle endianess
            if (!ignoreEndianess && (Endianess == Endianess.BigEndian))
            {
                var buf = value.ToArray();
                buf.AsSpan().Reverse();
                systemStream.Write(buf);
            }
            else
            {
                systemStream.Write(value);
            }

            Position = systemStream.Position | 0x50000000;
            return;

        }
        if ((Position & GRAPHICS_BASE) == GRAPHICS_BASE)
        {
            // write to graphic stream...

            graphicsStream.Position = Position & ~GRAPHICS_BASE;

            // handle endianess
            if (!ignoreEndianess && Endianess == Endianess.BigEndian)
            {
                var buf = value.ToArray();
                buf.AsSpan().Reverse();
                graphicsStream.Write(buf);
            }
            else
            {
                graphicsStream.Write(value);
            }

            Position = graphicsStream.Position | 0x60000000;
            return;
        }

        throw new Exception("illegal position!");
    }

    /// <summary>
    /// Writes a block.
    /// </summary>
    public void WriteBlock(IResourceBlock value)
    {
        value.Write(this);
    }

    //writes the in-memory layout, the same one ReadStruct reads back with MemoryMarshal
    public void WriteStruct<T>(T val) where T : unmanaged
    {
        byte[] arr = new byte[Unsafe.SizeOf<T>()];
        MemoryMarshal.Write(arr, in val);
        Write(arr);
    }
    
    public void WriteStructs<T>(T[]? val) where T : unmanaged
    {
        if (val == null || val.Length == 0)
            return;
        Write(MemoryMarshal.AsBytes(val.AsSpan()));
    }

    /// <summary>
    /// Write enough bytes to the stream to get to the specified alignment.
    /// </summary>
    /// <param name="alignment">value to align to</param>
    public void WritePadding(int alignment)
    {
        var pad = ((alignment - (Position % alignment)) % alignment);
        if (pad > 0) Write(new byte[pad]);
    }

    public void WriteUlongs(ulong[]? val)
    {
        if (val is null)
            return;
        foreach (var v in val)
        {
            Write(v);
        }
    }


}





/// <summary>
/// Represents a data block in a resource file.
/// </summary>
public interface IResourceBlock
{
    /// <summary>
    /// Gets or sets the position of the data block.
    /// </summary>
    long FilePosition { get; set; }

    /// <summary>
    /// Gets the length of the data block.
    /// </summary>
    long BlockLength { get; }
    long BlockLength_Gen9 { get; }

    /// <summary>
    /// Reads the data block.
    /// </summary>
    void Read(ResourceDataReader reader);

    /// <summary>
    /// Writes the data block.
    /// </summary>
    void Write(ResourceDataWriter writer);
}

/// <summary>
/// A data block that can only be read with arguments from its parent, such as an element count.
/// Read it with <see cref="ResourceDataReader.ReadBlockAt{T, TArgs}(ulong, TArgs)"/>; its parameterless Read throws.
/// </summary>
public interface IResourceBlock<TArgs> : IResourceBlock
{
    void Read(ResourceDataReader reader, TArgs args);
}

/// <summary>
/// Represents a data block of the system segement in a resource file.
/// </summary>
public interface IResourceSystemBlock : IResourceBlock
{
    /// <summary>
    /// Returns a list of data blocks that are part of this block.
    /// </summary>
    (long, IResourceBlock)[] GetParts();

    /// <summary>
    /// Returns a list of data blocks that are referenced by this block. Entries can be null.
    /// </summary>
    IResourceBlock?[] GetReferences();
}

public interface IResourceXXSystemBlock : IResourceSystemBlock
{
    static abstract IResourceSystemBlock GetType(ResourceDataReader reader);
}

public delegate IResourceSystemBlock ResourceBlockTypeResolverFunc(ResourceDataReader reader);

/// <summary>
/// Per-type facts ReadBlock needs, computed once per <typeparamref name="T"/> instead of on every read.
/// </summary>
internal static class ResourceBlockInfo<T>
{
    /// <summary>False for <see cref="IResourceNoCacheBlock"/> types, which skip the block pool.</summary>
    public static readonly bool UsePool = !typeof(IResourceNoCacheBlock).IsAssignableFrom(typeof(T));

    /// <summary>The static <see cref="IResourceXXSystemBlock.GetType"/> of T, or null if T isn't a typed block.</summary>
    public static readonly ResourceBlockTypeResolverFunc? Resolve = CreateResolver();

    private static ResourceBlockTypeResolverFunc? CreateResolver()
    {
        if (!typeof(IResourceXXSystemBlock).IsAssignableFrom(typeof(T)))
            return null;

        // T isn't constrained to IResourceXXSystemBlock at the call site, so bind through a constrained helper once
        return typeof(ResourceBlockInfo<T>)
            .GetMethod(nameof(Invoke), System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!
            .MakeGenericMethod(typeof(T))
            .CreateDelegate<ResourceBlockTypeResolverFunc>();
    }

    private static IResourceSystemBlock Invoke<TBlock>(ResourceDataReader reader) where TBlock : IResourceXXSystemBlock
        => TBlock.GetType(reader);
}

/// <summary>
/// Represents a data block of the graphics segmenet in a resource file.
/// </summary>
public interface IResourceGraphicsBlock : IResourceBlock
{ }


/// <summary>
/// Represents a data block that won't get cached while loading.
/// </summary>
public interface IResourceNoCacheBlock : IResourceBlock
{ }



/// <summary>
/// Represents a data block of the system segement in a resource file.
/// </summary>
[TypeConverter(typeof(ExpandableObjectConverter))]
public abstract class ResourceSystemBlock : IResourceSystemBlock
{
    private long position;

    /// <summary>
    /// Gets or sets the position of the data block.
    /// </summary>
    public virtual long FilePosition
    {
        get => position;
        set
        {
            position = value;
            foreach (var part in GetParts())
            {
                part.Item2.FilePosition = value + part.Item1;
            }
        }
    }

    /// <summary>
    /// Gets the length of the data block.
    /// </summary>
    public abstract long BlockLength
    {
        get;
    }
    public virtual long BlockLength_Gen9 => BlockLength;

    /// <summary>
    /// Reads the data block.
    /// </summary>
    public abstract void Read(ResourceDataReader reader);

    /// <summary>
    /// Writes the data block.
    /// </summary>
    public abstract void Write(ResourceDataWriter writer);


    /// <summary>
    /// Returns a list of data blocks that are part of this block.
    /// </summary>
    public virtual (long, IResourceBlock)[] GetParts()
    {
        return [];
    }

    /// <summary>
    /// Returns a list of data blocks that are referenced by this block. Entries can be null.
    /// </summary>
    public virtual IResourceBlock?[] GetReferences()
    {
        return [];
    }
}

/// <summary>
/// Represents a data block of the graphics segmenet in a resource file.
/// </summary>
public abstract class ResourceGraphicsBlock : IResourceGraphicsBlock
{
    /// <summary>
    /// Gets or sets the position of the data block.
    /// </summary>
    public virtual long FilePosition
    {
        get;
        set;
    }

    /// <summary>
    /// Gets the length of the data block.
    /// </summary>
    public abstract long BlockLength
    {
        get;
    }
    public virtual long BlockLength_Gen9 => BlockLength;

    /// <summary>
    /// Reads the data block.
    /// </summary>
    public abstract void Read(ResourceDataReader reader);

    /// <summary>
    /// Writes the data block.
    /// </summary>
    public abstract void Write(ResourceDataWriter writer);
}







//public interface ResourceDataStruct
//{
//    void Read(ResourceDataReader reader);
//    void Write(ResourceDataWriter writer);
//}