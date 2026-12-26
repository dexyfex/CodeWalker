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

//shamelessly stolen



using CodeWalker.Mathematics;
using Microsoft.Extensions.ObjectPool;
using System.Numerics;
using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;

namespace CodeWalker.GameFiles;

public enum Endianess
{
    LittleEndian,
    BigEndian
}

public enum DataType
{
    Byte = 0,
    Int16 = 1,
    Int32 = 2,
    Int64 = 3,
    Uint16 = 4,
    Uint32 = 5,
    Uint64 = 6,
    Float = 7,
    Double = 8,
    String = 9,
}

public class DataReader
{
    private static readonly ObjectPool<StringBuilder> _stringBuilderPool =
        new DefaultObjectPoolProvider().CreateStringBuilderPool();

    private Stream baseStream;

    /// <summary>
    /// Gets or sets the endianess of the underlying stream.
    /// </summary>
    public Endianess Endianess { get; }

    /// <summary>
    /// Gets the length of the underlying stream.
    /// </summary>
    public virtual long Length => baseStream.Length;

    /// <summary>
    /// Gets or sets the position within the underlying stream.
    /// </summary>
    public virtual long Position
    {
        get => baseStream.Position;
        set => baseStream.Position = value;
    }

    /// <summary>
    /// Initializes a new data reader for the specified stream.
    /// </summary>
    public DataReader(Stream stream, Endianess endianess = Endianess.LittleEndian)
    {
        this.baseStream = stream;
        this.Endianess = endianess;
    }

    /// <summary>
    /// Reads data from the underlying stream. This is the only method that directly accesses
    /// the data in the underlying stream.
    /// </summary>
    protected virtual byte[] ReadFromStream(int count, bool ignoreEndianess = false)
    {
        var buffer = new byte[count];
        baseStream.ReadExactly(buffer, 0, count);

        // handle endianess
        if (!ignoreEndianess && Endianess == Endianess.BigEndian)
        {
            buffer.AsSpan().Reverse();
        }

        return buffer;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    protected virtual void ReadFromStream(Span<byte> buffer, bool ignoreEndianess = false)
    {
        baseStream.ReadExactly(buffer);

        // handle endianess
        if (!ignoreEndianess && (Endianess == Endianess.BigEndian))
        {
            buffer.Reverse();
        }
    }

    /// <summary>
    /// Reads a byte.
    /// </summary>
    public byte ReadByte()
    {
        Span<byte> buffer = stackalloc byte[1];
        ReadFromStream(buffer, true);
        return buffer[0];
    }

    /// <summary>
    /// Reads a sequence of bytes.
    /// </summary>
    public byte[] ReadBytes(int count)
    {
        return ReadFromStream(count, true);
    }

    public void ReadBytes(Span<byte> destination)
    {
        ReadFromStream(destination, true);
    }

    [SkipLocalsInit]
    private T ReadPrimitiveType<T>() where T : struct
    {
        Span<byte> buffer = stackalloc byte[Unsafe.SizeOf<T>()];
        ReadFromStream(buffer);
        return MemoryMarshal.Read<T>(buffer);
    }

    /// <summary>
    /// Reads a signed 16-bit value.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public short ReadInt16()
    {
        return ReadPrimitiveType<short>();
    }

    /// <summary>
    /// Reads a signed 32-bit value.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public int ReadInt32()
    {
        return ReadPrimitiveType<int>();
    }

    /// <summary>
    /// Reads a signed 64-bit value.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public long ReadInt64()
    {
        return ReadPrimitiveType<long>();
    }

    /// <summary>
    /// Reads an unsigned 16-bit value.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public ushort ReadUInt16()
    {
        return ReadPrimitiveType<ushort>();
    }

    /// <summary>
    /// Reads an unsigned 32-bit value.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public uint ReadUInt32()
    {
        return ReadPrimitiveType<uint>();
    }

    /// <summary>
    /// Reads an unsigned 64-bit value.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public ulong ReadUInt64()
    {
        return ReadPrimitiveType<ulong>();
    }

    /// <summary>
    /// Reads a single precision floating point value.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public float ReadSingle()
    {
        return ReadPrimitiveType<float>();
    }

    /// <summary>
    /// Reads a double precision floating point value.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public double ReadDouble()
    {
        return ReadPrimitiveType<double>();
    }

    /// <summary>
    /// Reads up to buffer.Length bytes, ignoring endianess, and returns how many were read.
    /// Fewer than requested means the end of the stream was reached.
    /// </summary>
    protected virtual int ReadAvailable(Span<byte> buffer)
    {
        return baseStream.ReadAtLeast(buffer, buffer.Length, throwOnEndOfStream: false);
    }

    /// <summary>
    /// Reads a null-terminated Latin-1 string, matching the game's plain char* strings byte for char.
    /// </summary>
    [SkipLocalsInit]
    public string ReadString()
    {
        // read ahead in chunks and scan for the terminator, then seek back to just past it.
        // an unseekable stream can't be rewound, so it goes a byte at a time.
        // latin-1 is one byte per char, so chunks decode independently and the char count is the byte count.
        Span<byte> chunk = stackalloc byte[baseStream is { CanSeek: false } ? 1 : 256];
        var start = chunk.Length > 1 ? Position : 0;
        var read = ReadAvailable(chunk);
        var terminator = chunk[..read].IndexOf((byte)0);
        if (terminator < 0)
            return ReadLongString(chunk, read, start);

        if (chunk.Length > 1)
            Position = start + terminator + 1;
        return Encoding.Latin1.GetString(chunk[..terminator]);
    }

    /// <summary>
    /// Finishes a <see cref="ReadString"/> whose first chunk had no terminator, kept out of the common path.
    /// </summary>
    [SkipLocalsInit]
    private string ReadLongString(Span<byte> chunk, int read, long start)
    {
        Span<char> chars = stackalloc char[chunk.Length];
        var builder = _stringBuilderPool.Get();
        try
        {
            while (true)
            {
                if (read < chunk.Length)
                    throw new EndOfStreamException();
                builder.Append(chars[..Encoding.Latin1.GetChars(chunk, chars)]);

                read = ReadAvailable(chunk);
                var terminator = chunk[..read].IndexOf((byte)0);
                if (terminator >= 0)
                {
                    builder.Append(chars[..Encoding.Latin1.GetChars(chunk[..terminator], chars)]);
                    if (chunk.Length > 1)
                        Position = start + builder.Length + 1;
                    return builder.ToString();
                }
            }
        }
        finally
        {
            _stringBuilderPool.Return(builder);
        }
    }


    /// <summary>
    /// Reads a struct made only of floats straight into its memory in one read.
    /// Endianess is handled per float, not over the whole struct.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private T ReadFloats<T>() where T : unmanaged
    {
        Unsafe.SkipInit(out T value);
        var bytes = MemoryMarshal.AsBytes(new Span<T>(ref value));
        ReadFromStream(bytes, true);
        if (Endianess == Endianess.BigEndian)
        {
            var words = MemoryMarshal.Cast<byte, uint>(bytes);
            BinaryPrimitives.ReverseEndianness(words, words);
        }
        return value;
    }

    public Vector3 ReadVector3()
    {
        return ReadFloats<Vector3>();
    }
    public Vector4 ReadVector4()
    {
        return ReadFloats<Vector4>();
    }

    public Matrix4x4 ReadMatrix()
    {
        // stored column by column (M11, M21, M31, M41, M12, ...), while Matrix4x4 is laid out row by row.
        return Matrix4x4.Transpose(ReadFloats<Matrix4x4>());
    }




    //TODO: put this somewhere else...
    public static uint SizeOf(DataType type)
    {
        switch (type)
        {
            default:
            case DataType.Byte: return 1;
            case DataType.Int16: return 2;
            case DataType.Int32: return 4;
            case DataType.Int64: return 8;
            case DataType.Uint16: return 2;
            case DataType.Uint32: return 4;
            case DataType.Uint64: return 8;
            case DataType.Float: return 4;
            case DataType.Double: return 8;
            case DataType.String: return 0; //how long is a string..?
        }
    }




}

public class DataWriter
{
    private Stream baseStream;

    /// <summary>
    /// Gets or sets the endianess of the underlying stream.
    /// </summary>
    public Endianess Endianess
    {
        get;
        set;
    }

    /// <summary>
    /// Gets the length of the underlying stream.
    /// </summary>
    public virtual long Length => baseStream.Length;

    /// <summary>
    /// Gets or sets the position within the underlying stream.
    /// </summary>
    public virtual long Position
    {
        get => baseStream.Position;
        set => baseStream.Position = value;
    }

    /// <summary>
    /// Initializes a new data writer for the specified stream.
    /// </summary>
    public DataWriter(Stream stream, Endianess endianess = Endianess.LittleEndian)
    {
        this.baseStream = stream;
        this.Endianess = endianess;
    }

    /// <summary>
    /// Writes data to the underlying stream. This is the only method that directly accesses
    /// the data in the underlying stream.
    /// </summary>
    protected virtual void WriteToStream(ReadOnlySpan<byte> value, bool ignoreEndianess = false)
    {
        if (!ignoreEndianess && Endianess == Endianess.BigEndian)
        {
            var buffer = value.ToArray().AsSpan();
            buffer.Reverse();
            baseStream.Write(buffer);
        }
        else
        {
            baseStream.Write(value);
        }
    }

    /// <summary>
    /// Writes a byte.
    /// </summary>
    public void Write(byte value)
    {
        WriteToStream([value]);
    }

    /// <summary>
    /// Writes a sequence of bytes.
    /// </summary>
    public void Write(byte[] value)
    {
        WriteToStream(value, true);
    }
    
    public void Write(ReadOnlySpan<byte> value)
    {
        WriteToStream(value, true);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Write<T>(T value) where T : unmanaged
    {
        WriteToStream(MemoryMarshal.AsBytes(new ReadOnlySpan<T>(in value)));
    }

    /// <summary>
    /// Writes a signed 16-bit value.
    /// </summary>
    public void Write(short value)
    {
        Write<short>(value);
    }

    /// <summary>
    /// Writes a signed 32-bit value.
    /// </summary>
    public void Write(int value)
    {
        WriteToStream(MemoryMarshal.AsBytes(new ReadOnlySpan<int>(in value)));
    }

    /// <summary>
    /// Writes a signed 64-bit value.
    /// </summary>
    public void Write(long value)
    {
        Write<long>(value);
    }

    /// <summary>
    /// Writes an unsigned 16-bit value.
    /// </summary>
    public void Write(ushort value)
    {
        Write<ushort>(value);
    }

    /// <summary>
    /// Writes an unsigned 32-bit value.
    /// </summary>
    public void Write(uint value)
    {
        Write<uint>(value);
    }

    /// <summary>
    /// Writes an unsigned 64-bit value.
    /// </summary>
    public void Write(ulong value)
    {
        Write<ulong>(value);
    }

    /// <summary>
    /// Writes a single precision floating point value.
    /// </summary>
    public void Write(float value)
    {
        Write<float>(value);
    }

    /// <summary>
    /// Writes a double precision floating point value.
    /// </summary>
    public void Write(double value)
    {
        Write<double>(value);
    }

    /// <summary>
    /// Writes a string.
    /// </summary>
    public void Write(string value)
    {
        foreach (var c in value)
            Write((byte)c);
        Write((byte)0);
    }
    
    public void Write(Vector3 value)
    {
        Write(value.X);
        Write(value.Y);
        Write(value.Z);
    }
    
    public void Write(Vector4 value)
    {
        Write(value.X);
        Write(value.Y);
        Write(value.Z);
        Write(value.W);
    }

    public void Write(Matrix4x4 value)
    {
        Write(value.M11);
        Write(value.M21);
        Write(value.M31);
        Write(value.M41);
        Write(value.M12);
        Write(value.M22);
        Write(value.M32);
        Write(value.M42);
        Write(value.M13);
        Write(value.M23);
        Write(value.M33);
        Write(value.M43);
        Write(value.M14);
        Write(value.M24);
        Write(value.M34);
        Write(value.M44);
    }
}