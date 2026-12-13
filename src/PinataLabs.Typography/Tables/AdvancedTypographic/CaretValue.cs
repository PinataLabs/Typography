// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System.IO;
using PinataLabs.Typography.Tables.AdvancedTypographic.GPos;
using PinataLabs.Typography.Tables.Variations;

namespace PinataLabs.Typography.Tables.AdvancedTypographic;

/// <summary>
/// A <c>CaretValue</c> table, which gives a caret position inside a ligature glyph along its advance direction.
/// </summary>
internal readonly struct CaretValue
{
    private CaretValue(ushort format, short coordinate, ushort pointIndex, VariationIndex variation)
    {
        this.Format = format;
        this.Coordinate = coordinate;
        this.PointIndex = pointIndex;
        this.Variation = variation;
    }

    /// <summary>
    /// Gets the format of the table: 1 for a coordinate, 2 for a contour point, 3 for a coordinate and a device table.
    /// </summary>
    public ushort Format { get; }

    /// <summary>
    /// Gets the coordinate in font units, for formats 1 and 3.
    /// </summary>
    public short Coordinate { get; }

    /// <summary>
    /// Gets the index of the contour point of the unhinted outline, for format 2.
    /// </summary>
    public ushort PointIndex { get; }

    /// <summary>
    /// Gets the index of the delta that the variation store gives the coordinate, for format 3. It is none for a device table that holds pixel deltas.
    /// </summary>
    public VariationIndex Variation { get; }

    /// <summary>
    /// Reads a <c>CaretValue</c> table, and gives a coordinate of 0 for a format that the library does not know.
    /// </summary>
    /// <param name="reader">The big endian binary reader of the ligature caret list.</param>
    /// <param name="offset">The position of the table from the beginning of the ligature caret list.</param>
    /// <param name="value">The caret value.</param>
    /// <returns><see langword="false"/> if the table, or the device table of format 3, is not within the list.</returns>
    public static bool TryLoad(BigEndianBinaryReader reader, long offset, out CaretValue value)
    {
        // Format 1: uint16 format, int16 coordinate.
        // Format 2: uint16 format, uint16 caretValuePointIndex.
        // Format 3: uint16 format, int16 coordinate, Offset16 deviceOffset (from beginning of CaretValue table).
        value = default;
        if (!reader.IsWithinTable(offset, 2))
        {
            return false;
        }

        reader.Seek(offset, SeekOrigin.Begin);
        ushort format = reader.ReadUInt16();
        long size = format switch
        {
            1 or 2 => 4,
            3 => 6,
            _ => 2,
        };

        if (!reader.IsWithinTable(offset, size))
        {
            return false;
        }

        switch (format)
        {
            case 1:
                value = new CaretValue(format, reader.ReadInt16(), 0, default);
                break;
            case 2:
                value = new CaretValue(format, 0, reader.ReadUInt16(), default);
                break;
            case 3:
                short coordinate = reader.ReadInt16();
                ushort deviceOffset = reader.ReadOffset16();
                if (deviceOffset != 0 && !DeviceTable.IsWithinTable(reader, offset + deviceOffset))
                {
                    return false;
                }

                value = new CaretValue(format, coordinate, 0, DeviceTable.LoadVariationIndex(reader, offset, deviceOffset));
                break;
            default:
                value = new CaretValue(format, 0, 0, default);
                break;
        }

        return true;
    }
}
