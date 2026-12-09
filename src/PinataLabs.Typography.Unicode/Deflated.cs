// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System;
using System.IO;
using System.IO.Compression;

namespace PinataLabs.Typography.Unicode;

/// <summary>
/// Reads generated data that is stored compressed with deflate.
/// </summary>
internal static class Deflated
{
    /// <summary>
    /// Decompresses the data and returns a reader positioned at its start.
    /// </summary>
    /// <param name="deflatedData">The data, compressed with deflate.</param>
    /// <returns>A reader of the decompressed data. The caller disposes it.</returns>
    public static unsafe BinaryReader OpenReader(ReadOnlySpan<byte> deflatedData)
    {
        MemoryStream inflated = new();

        fixed (byte* pointer = deflatedData)
        {
            using DeflateStream deflate = new(new UnmanagedMemoryStream(pointer, deflatedData.Length), CompressionMode.Decompress);
            deflate.CopyTo(inflated);
        }

        inflated.Position = 0;
        return new BinaryReader(inflated);
    }
}
