// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System.IO;
using PinataLabs.Typography.Tables.Variations;

namespace PinataLabs.Typography.Tables.AdvancedTypographic.GPos;

/// <summary>
/// Reads the device tables that value records and anchor tables point to. A Device table holds pixel deltas for a range
/// of sizes of a font that does not vary, and the library ignores it. A VariationIndex table is a Device table whose
/// delta format is 0x8000, and it addresses a delta in the Item Variation Store of the GDEF table. A device table that does
/// not lie within the GPOS table has no index, though it may lie within the font.
/// <see href="https://learn.microsoft.com/typography/opentype/spec/chapter2#device-and-variationindex-tables"/>
/// </summary>
internal static class DeviceTable
{
    private const ushort VariationIndexDeltaFormat = 0x8000;
    private const int Size = 6;

    /// <summary>
    /// Gets a value indicating whether a Device or VariationIndex table fits within the table of the reader, as HarfBuzz
    /// sanitizes it. A Device table holds a delta for each size from its start size to its end size, packed by its delta
    /// format. A table of another delta format needs only its header.
    /// </summary>
    /// <param name="reader">The big endian binary reader.</param>
    /// <param name="offset">The position of the device table from the beginning of the table of the reader.</param>
    /// <returns><see langword="true"/> if the device table fits.</returns>
    public static bool IsWithinTable(BigEndianBinaryReader reader, long offset)
    {
        if (!reader.IsWithinTable(offset, Size))
        {
            return false;
        }

        Stream stream = reader.BaseStream;
        long resume = stream.Position;
        reader.Seek(offset, SeekOrigin.Begin);
        ushort startSize = reader.ReadUInt16();
        ushort endSize = reader.ReadUInt16();
        ushort deltaFormat = reader.ReadUInt16();
        stream.Position = resume;

        // Formats 1, 2 and 3 pack 8, 4 and 2 deltas of 2, 4 and 8 bits into each 16-bit word after the header.
        return deltaFormat is < 1 or > 3
            || startSize > endSize
            || reader.IsWithinTable(offset, 2L * (4 + ((endSize - startSize) >> (4 - deltaFormat))));
    }

    /// <summary>
    /// Reads the device table that an offset points to, and leaves the reader where it was.
    /// </summary>
    /// <param name="reader">The big endian binary reader.</param>
    /// <param name="parentOffset">The position of the table that holds the offset, from the beginning of the GPOS table.</param>
    /// <param name="offset">The offset of the device table from <paramref name="parentOffset"/>, or 0 for none.</param>
    /// <returns>The index of a VariationIndex table, or none when the offset is 0, the table is a Device table, or the table does not fit in the GPOS table.</returns>
    public static VariationIndex LoadVariationIndex(BigEndianBinaryReader reader, long parentOffset, ushort offset)
    {
        if (offset == 0)
        {
            return default;
        }

        Stream stream = reader.BaseStream;
        long resume = stream.Position;
        reader.Seek(parentOffset + offset, SeekOrigin.Begin);
        VariationIndex index = default;
        if (reader.EndOfTable - stream.Position >= Size)
        {
            ushort outer = reader.ReadUInt16();
            ushort inner = reader.ReadUInt16();
            if (reader.ReadUInt16() == VariationIndexDeltaFormat)
            {
                index = new VariationIndex(outer, inner);
            }
        }

        stream.Position = resume;
        return index;
    }
}
