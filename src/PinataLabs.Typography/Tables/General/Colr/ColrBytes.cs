// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System;
using System.Buffers.Binary;

namespace PinataLabs.Typography.Tables.General.Colr;

/// <summary>
/// Reads the field types of the COLR table from bytes. A caller checks that the bytes are there.
/// </summary>
internal static class ColrBytes
{
    public static ushort UInt16(ReadOnlySpan<byte> data, int position) => BinaryPrimitives.ReadUInt16BigEndian(data.Slice(position));

    public static short Int16(ReadOnlySpan<byte> data, int position) => BinaryPrimitives.ReadInt16BigEndian(data.Slice(position));

    public static int Int32(ReadOnlySpan<byte> data, int position) => BinaryPrimitives.ReadInt32BigEndian(data.Slice(position));

    public static uint UInt32(ReadOnlySpan<byte> data, int position) => BinaryPrimitives.ReadUInt32BigEndian(data.Slice(position));

    public static int Offset24(ReadOnlySpan<byte> data, int position) => (data[position] << 16) | (data[position + 1] << 8) | data[position + 2];

    // F2Dot14 is a signed 16-bit value with 14 fractional bits.
    public static float F2Dot14(ReadOnlySpan<byte> data, int position) => Int16(data, position) / 16384f;

    // Fixed is a signed 16.16 value.
    public static float Fixed(ReadOnlySpan<byte> data, int position) => Int32(data, position) / 65536f;

    // Whether count items of size bytes each fit in the data from the position, without overflow for a count of 32 bits.
    public static bool Fits(ReadOnlySpan<byte> data, long position, long count, int size)
        => position >= 0 && count >= 0 && position + (count * size) <= data.Length;
}
