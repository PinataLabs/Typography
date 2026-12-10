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
    /// <param name="reader">The big endian binary reader.</param>
    /// <param name="offset">The position of the table from the beginning of the GDEF table.</param>
    /// <returns>The caret value.</returns>
    public static CaretValue Load(BigEndianBinaryReader reader, long offset)
    {
        // Format 1: uint16 format, int16 coordinate.
        // Format 2: uint16 format, uint16 caretValuePointIndex.
        // Format 3: uint16 format, int16 coordinate, Offset16 deviceOffset (from beginning of CaretValue table).
        reader.Seek(offset, SeekOrigin.Begin);
        ushort format = reader.ReadUInt16();
        switch (format)
        {
            case 1:
                return new CaretValue(format, reader.ReadInt16(), 0, default);
            case 2:
                return new CaretValue(format, 0, reader.ReadUInt16(), default);
            case 3:
                short coordinate = reader.ReadInt16();
                ushort deviceOffset = reader.ReadOffset16();
                return new CaretValue(format, coordinate, 0, DeviceTable.LoadVariationIndex(reader, offset, deviceOffset));
            default:
                return new CaretValue(format, 0, 0, default);
        }
    }
}
