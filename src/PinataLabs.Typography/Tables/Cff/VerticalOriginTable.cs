// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System;
using System.Buffers.Binary;
using System.Collections.Generic;

namespace PinataLabs.Typography.Tables.Cff;

/// <summary>
/// The 'VORG' table, which gives the y coordinate of the vertical origin of each glyph of a font with CFF outlines.
/// <see href="https://learn.microsoft.com/en-us/typography/opentype/spec/vorg"/>
/// </summary>
internal sealed class VerticalOriginTable : Table
{
    internal const string TableName = "VORG";
    private const int HeaderSize = 8;
    private const int RecordSize = 4;
    private readonly short defaultOriginY;
    private readonly Dictionary<ushort, short> origins;

    private VerticalOriginTable(short defaultOriginY, Dictionary<ushort, short> origins)
    {
        this.defaultOriginY = defaultOriginY;
        this.origins = origins;
    }

    public static VerticalOriginTable? Load(FontReader reader)
        => reader.TryReadTableBytes(TableName) is { } data ? Parse(data) : null;

    /// <summary>
    /// Reads a 'VORG' table.
    /// </summary>
    /// <param name="data">The bytes of the table.</param>
    /// <returns>The table, or <see langword="null"/> when it is not version 1 or ends before its last record.</returns>
    public static VerticalOriginTable? Parse(ReadOnlySpan<byte> data)
    {
        // uint16 | majorVersion          | Major version, set to 1.
        // uint16 | minorVersion          | Minor version, set to 0.
        // int16  | defaultVertOriginY    | The y coordinate of the vertical origin of a glyph with no record.
        // uint16 | numVertOriginYMetrics | Number of records.
        // Each record: uint16 glyphIndex, int16 vertOriginY.
        if (data.Length < HeaderSize || BinaryPrimitives.ReadUInt16BigEndian(data) != 1)
        {
            return null;
        }

        short defaultOriginY = BinaryPrimitives.ReadInt16BigEndian(data[4..]);
        int count = BinaryPrimitives.ReadUInt16BigEndian(data[6..]);
        if (data.Length < HeaderSize + (count * RecordSize))
        {
            return null;
        }

        Dictionary<ushort, short> origins = new(count);
        for (int i = 0; i < count; i++)
        {
            ReadOnlySpan<byte> record = data.Slice(HeaderSize + (i * RecordSize), RecordSize);
            origins[BinaryPrimitives.ReadUInt16BigEndian(record)] = BinaryPrimitives.ReadInt16BigEndian(record[2..]);
        }

        return new VerticalOriginTable(defaultOriginY, origins);
    }

    public short GetOriginY(ushort glyphId)
        => this.origins.TryGetValue(glyphId, out short originY) ? originY : this.defaultOriginY;
}
