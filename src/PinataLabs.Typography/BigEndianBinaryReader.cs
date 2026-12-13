// Copyright (c) Six Labors.
// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System;
using System.Buffers.Binary;
using System.Diagnostics;
using System.IO;
using System.Runtime.CompilerServices;
using System.Text;

namespace PinataLabs.Typography;

/// <summary>
/// BinaryReader using big-endian encoding.
/// </summary>
[DebuggerDisplay("Start: {StartOfStream}, Position: {BaseStream.Position}")]
internal class BigEndianBinaryReader : IDisposable
{
    /// <summary>
    /// Buffer used for temporary storage before conversion into primitives
    /// </summary>
    private readonly byte[] buffer = new byte[16];

    private readonly bool leaveOpen;

    // The number of bytes of the table that the reader reads, or -1 when the reader has no table of its own.
    private readonly long length;

    // The position that no read may pass, or -1 when a read may run to the end of the stream.
    private long readLimit = -1;

    /// <summary>
    /// Initializes a new instance of the <see cref="BigEndianBinaryReader" /> class.
    /// Constructs a new binary reader with the given bit converter, reading
    /// to the given stream, using the given encoding.
    /// </summary>
    /// <param name="stream">Stream to read data from</param>
    /// <param name="leaveOpen">if set to <c>true</c> [leave open].</param>
    public BigEndianBinaryReader(Stream stream, bool leaveOpen)
        : this(stream, leaveOpen, -1)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="BigEndianBinaryReader" /> class for a table in a stream.
    /// </summary>
    /// <param name="stream">Stream to read data from, positioned at the start of the table.</param>
    /// <param name="leaveOpen">if set to <c>true</c> [leave open].</param>
    /// <param name="length">The number of bytes of the table, or -1 for a table that runs to the end of the stream.</param>
    public BigEndianBinaryReader(Stream stream, bool leaveOpen, long length)
    {
        this.BaseStream = stream;
        this.StartOfStream = stream.Position;
        this.leaveOpen = leaveOpen;
        this.length = length;
    }

    private long StartOfStream { get; }

    /// <summary>
    /// Gets the position in the stream where the table that the reader reads ends. It is the end of the stream when the
    /// reader was made without the length of the table, and never more than that.
    /// </summary>
    public long EndOfTable
        => this.length < 0 ? this.BaseStream.Length : Math.Min(this.StartOfStream + this.length, this.BaseStream.Length);

    /// <summary>
    /// Gets the underlying stream of the EndianBinaryReader.
    /// </summary>
    public Stream BaseStream { get; }

    /// <summary>
    /// Gets a value indicating whether a range of the table is within the table. An offset that a font gives for a
    /// table can point past its end, and a caller checks it with this before it seeks.
    /// </summary>
    /// <param name="offset">The offset of the range from the start of the table.</param>
    /// <param name="size">The size of the range in bytes.</param>
    /// <returns><see langword="true"/> if the whole range is within the table.</returns>
    public bool IsWithinTable(long offset, long size)
        => offset >= 0 && size >= 0 && this.StartOfStream + offset + size <= this.EndOfTable;

    /// <summary>
    /// Makes each later read that would pass the end of the table throw <see cref="TableOverrunException"/>, in place
    /// of reading the bytes of the next table or of throwing <see cref="EndOfStreamException"/> at the end of the stream.
    /// </summary>
    public void LimitReadsToTable() => this.readLimit = this.EndOfTable;

    /// <summary>
    /// Seeks within the stream.
    /// </summary>
    /// <param name="offset">Offset to seek to.</param>
    /// <param name="origin">Origin of seek operation. If SeekOrigin.Begin, the offset will be set to the start of stream position.</param>
    public void Seek(long offset, SeekOrigin origin)
    {
        // If SeekOrigin.Begin, the offset will be set to the start of stream position.
        if (origin == SeekOrigin.Begin)
        {
            offset += this.StartOfStream;
        }

        this.BaseStream.Seek(offset, origin);
    }

    /// <summary>
    /// Reads a single byte from the stream.
    /// </summary>
    /// <returns>The byte read</returns>
    public byte ReadByte()
    {
        this.ReadInternal(this.buffer, 1);
        return this.buffer[0];
    }

    /// <summary>
    /// Reads a single signed byte from the stream.
    /// </summary>
    /// <returns>The byte read</returns>
    public sbyte ReadSByte()
    {
        this.ReadInternal(this.buffer, 1);
        return unchecked((sbyte)this.buffer[0]);
    }

    public float ReadF2dot14()
    {
        const float f2Dot14ToFloat = 16384.0f;
        return this.ReadInt16() / f2Dot14ToFloat;
    }

    /// <summary>
    /// Reads a 16-bit signed integer from the stream, using the bit converter
    /// for this reader. 2 bytes are read.
    /// </summary>
    /// <returns>The 16-bit integer read</returns>
    public short ReadInt16()
    {
        this.ReadInternal(this.buffer, 2);

        return BinaryPrimitives.ReadInt16BigEndian(this.buffer);
    }

    public TEnum ReadInt16<TEnum>()
        where TEnum : struct, Enum
    {
        TryConvert(this.ReadUInt16(), out TEnum value);
        return value;
    }

    public short ReadFWORD() => this.ReadInt16();

    public short[] ReadFWORDArray(int length) => this.ReadInt16Array(length);

    public ushort ReadUFWORD() => this.ReadUInt16();

    /// <summary>
    /// Reads a fixed 32-bit value from the stream.
    /// 4 bytes are read.
    /// </summary>
    /// <returns>The 32-bit value read.</returns>
    public float ReadFixed()
    {
        this.ReadInternal(this.buffer, 4);
        return BinaryPrimitives.ReadInt32BigEndian(this.buffer) / 65536F;
    }

    /// <summary>
    /// Reads a 32-bit signed integer from the stream, using the bit converter
    /// for this reader. 4 bytes are read.
    /// </summary>
    /// <returns>The 32-bit integer read</returns>
    public int ReadInt32()
    {
        this.ReadInternal(this.buffer, 4);

        return BinaryPrimitives.ReadInt32BigEndian(this.buffer);
    }

    /// <summary>
    /// Reads a 64-bit signed integer from the stream.
    /// 8 bytes are read.
    /// </summary>
    /// <returns>The 64-bit integer read.</returns>
    public long ReadInt64()
    {
        this.ReadInternal(this.buffer, 8);

        return BinaryPrimitives.ReadInt64BigEndian(this.buffer);
    }

    /// <summary>
    /// Reads a 16-bit unsigned integer from the stream.
    /// 2 bytes are read.
    /// </summary>
    /// <returns>The 16-bit unsigned integer read.</returns>
    public ushort ReadUInt16()
    {
        this.ReadInternal(this.buffer, 2);

        return BinaryPrimitives.ReadUInt16BigEndian(this.buffer);
    }

    /// <summary>
    /// Reads a 16-bit unsigned integer from the stream representing an offset position.
    /// 2 bytes are read.
    /// </summary>
    /// <returns>The 16-bit unsigned integer read.</returns>
    public ushort ReadOffset16() => this.ReadUInt16();

    public TEnum ReadUInt16<TEnum>()
        where TEnum : struct, Enum
    {
        TryConvert(this.ReadUInt16(), out TEnum value);
        return value;
    }

    /// <summary>
    /// Reads array of 16-bit unsigned integers from the stream.
    /// </summary>
    /// <param name="length">The length.</param>
    /// <returns>
    /// The 16-bit unsigned integer read.
    /// </returns>
    public ushort[] ReadUInt16Array(int length)
    {
        ushort[] data = new ushort[length];
        for (int i = 0; i < length; i++)
        {
            data[i] = this.ReadUInt16();
        }

        return data;
    }

    /// <summary>
    /// Reads array of 16-bit unsigned integers from the stream to the buffer.
    /// </summary>
    /// <param name="buffer">The buffer to read to.</param>
    public void ReadUInt16Array(Span<ushort> buffer)
    {
        for (int i = 0; i < buffer.Length; i++)
        {
            buffer[i] = this.ReadUInt16();
        }
    }

    /// <summary>
    /// Reads array or 32-bit unsigned integers from the stream.
    /// </summary>
    /// <param name="length">The length.</param>
    /// <returns>
    /// The 32-bit unsigned integer read.
    /// </returns>
    public uint[] ReadUInt32Array(int length)
    {
        uint[] data = new uint[length];
        for (int i = 0; i < length; i++)
        {
            data[i] = this.ReadUInt32();
        }

        return data;
    }

    public byte[] ReadUInt8Array(int length)
    {
        byte[] data = new byte[length];

        this.ReadInternal(data, length);

        return data;
    }

    /// <summary>
    /// Reads array of 16-bit unsigned integers from the stream.
    /// </summary>
    /// <param name="length">The length.</param>
    /// <returns>
    /// The 16-bit signed integer read.
    /// </returns>
    public short[] ReadInt16Array(int length)
    {
        short[] data = new short[length];
        for (int i = 0; i < length; i++)
        {
            data[i] = this.ReadInt16();
        }

        return data;
    }

    /// <summary>
    /// Reads an array of 16-bit signed integers from the stream to the buffer.
    /// </summary>
    /// <param name="buffer">The buffer to read to.</param>
    public void ReadInt16Array(Span<short> buffer)
    {
        for (int i = 0; i < buffer.Length; i++)
        {
            buffer[i] = this.ReadInt16();
        }
    }

    /// <summary>
    /// Reads a 8-bit unsigned integer from the stream, using the bit converter
    /// for this reader. 1 bytes are read.
    /// </summary>
    /// <returns>The 8-bit unsigned integer read.</returns>
    public byte ReadUInt8()
    {
        this.ReadInternal(this.buffer, 1);
        return this.buffer[0];
    }

    /// <summary>
    /// Reads a 24-bit unsigned integer from the stream, using the bit converter
    /// for this reader. 3 bytes are read.
    /// </summary>
    /// <returns>The 24-bit unsigned integer read.</returns>
    public int ReadUInt24()
    {
        byte highByte = this.ReadByte();
        return (highByte << 16) | this.ReadUInt16();
    }

    /// <summary>
    /// Reads a 32-bit unsigned integer from the stream, using the bit converter
    /// for this reader. 4 bytes are read.
    /// </summary>
    /// <returns>The 32-bit unsigned integer read.</returns>
    public uint ReadUInt32()
    {
        this.ReadInternal(this.buffer, 4);

        return BinaryPrimitives.ReadUInt32BigEndian(this.buffer);
    }

    /// <summary>
    /// Reads a 32-bit unsigned integer from the stream representing an offset position.
    /// 4 bytes are read.
    /// </summary>
    /// <returns>The 32-bit unsigned integer read.</returns>
    public uint ReadOffset32() => this.ReadUInt32();

    /// <summary>
    /// Reads the specified number of bytes, returning them in a new byte array.
    /// If not enough bytes are available before the end of the stream, this
    /// method will return what is available.
    /// </summary>
    /// <param name="count">The number of bytes to read.</param>
    /// <returns>The bytes read.</returns>
    public byte[] ReadBytes(int count)
    {
        byte[] ret = new byte[count];
        int read = this.BaseStream.ReadAtLeast(ret, count, throwOnEndOfStream: false);

        // Stream has finished half way through. That's fine, return what we've got.
        return read < count ? ret.AsSpan(0, read).ToArray() : ret;
    }

    /// <summary>
    /// Reads a string of a specific length, which specifies the number of bytes
    /// to read from the stream. These bytes are then converted into a string with
    /// the encoding for this reader.
    /// </summary>
    /// <param name="bytesToRead">The bytes to read.</param>
    /// <param name="encoding">The encoding.</param>
    /// <returns>
    /// The string read from the stream.
    /// </returns>
    public string ReadString(int bytesToRead, Encoding encoding)
    {
        byte[] data = new byte[bytesToRead];
        this.ReadInternal(data, bytesToRead);
        return encoding.GetString(data, 0, data.Length);
    }

    /// <summary>
    /// Reads the uint32 string.
    /// </summary>
    /// <returns>a 4 character long UTF8 encoded string.</returns>
    public string ReadTag()
    {
        this.ReadInternal(this.buffer, 4);

        return Encoding.UTF8.GetString(this.buffer, 0, 4);
    }

    /// <summary>
    /// Reads an offset consuming the given nuber of bytes.
    /// </summary>
    /// <param name="size">The offset size in bytes.</param>
    /// <returns>The 32-bit signed integer representing the offset.</returns>
    /// <exception cref="InvalidOperationException">Size is not in range.</exception>
    public int ReadOffset(int size)
        => size switch
        {
            1 => this.ReadByte(),
            2 => (this.ReadByte() << 8) | (this.ReadByte() << 0),
            3 => (this.ReadByte() << 16) | (this.ReadByte() << 8) | (this.ReadByte() << 0),
            4 => (this.ReadByte() << 24) | (this.ReadByte() << 16) | (this.ReadByte() << 8) | (this.ReadByte() << 0),
            _ => throw new InvalidOperationException(),
        };

    /// <summary>
    /// Reads the given number of bytes from the stream, throwing an exception
    /// if they can't all be read.
    /// </summary>
    /// <param name="data">Buffer to read into.</param>
    /// <param name="size">Number of bytes to read.</param>
    private void ReadInternal(byte[] data, int size)
    {
        if (this.readLimit >= 0 && this.BaseStream.Position + size > this.readLimit)
        {
            throw new TableOverrunException();
        }

        this.BaseStream.ReadExactly(data, 0, size);
    }

    public void Dispose()
    {
        if (!this.leaveOpen)
        {
            this.BaseStream?.Dispose();
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static bool TryConvert<T, TEnum>(T input, out TEnum value)
        where T : struct, IConvertible, IFormattable, IComparable
        where TEnum : struct, Enum
    {
        if (Unsafe.SizeOf<T>() == Unsafe.SizeOf<TEnum>())
        {
            value = Unsafe.As<T, TEnum>(ref input);
            return true;
        }

        value = default;
        return false;
    }
}
