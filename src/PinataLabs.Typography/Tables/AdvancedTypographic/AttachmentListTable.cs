// Copyright (c) Six Labors.
// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System.IO;

namespace PinataLabs.Typography.Tables.AdvancedTypographic;

internal sealed class AttachmentListTable
{
    public CoverageTable? CoverageTable { get; internal set; }

    public AttachPoint[]? AttachPoints { get; internal set; }

    /// <summary>
    /// Reads an attachment point list that may be damaged.
    /// </summary>
    /// <param name="reader">The big endian binary reader of the GDEF table.</param>
    /// <param name="offset">The position of the list from the beginning of the GDEF table.</param>
    /// <returns>The list, or <see langword="null"/> if the list or its coverage does not fit within the table.</returns>
    public static AttachmentListTable? TryLoad(BigEndianBinaryReader reader, long offset)
    {
        // Attachment Point List Table
        // Type      | Name                           | Description
        // ----------|--------------------------------|--------------------------------------------------------------------------------------------------------
        // Offset16  | coverageOffset                 | Offset to Coverage table -from beginning of AttachList table.
        // ----------|--------------------------------|--------------------------------------------------------------------------------------------------------
        // uint16    | glyphCount                     | Number of glyphs with attachment points.
        // ----------|--------------------------------|--------------------------------------------------------------------------------------------------------
        // Offset16  | attachPointOffsets[glyphCount] | Array of offsets to AttachPoint tables-from beginning of AttachList table-in Coverage Index order.
        // ----------|--------------------------------|--------------------------------------------------------------------------------------------------------
        if (!reader.IsWithinTable(offset, 4))
        {
            return null;
        }

        reader.Seek(offset, SeekOrigin.Begin);
        ushort coverageOffset = reader.ReadUInt16();
        ushort glyphCount = reader.ReadUInt16();
        if (!reader.IsWithinTable(offset + 4, 2L * glyphCount))
        {
            return null;
        }

        ushort[] attachPointOffsets = reader.ReadUInt16Array(glyphCount);
        CoverageTable? coverageTable = coverageOffset == 0 ? null : CoverageTable.TryLoad(reader, offset + coverageOffset);
        if (coverageTable is null)
        {
            return null;
        }

        AttachPoint[] attachPoints = new AttachPoint[glyphCount];
        for (int i = 0; i < glyphCount; ++i)
        {
            // As in HarfBuzz, a null AttachPoint, or one that does not fit within the table, has no points.
            attachPoints[i] = new AttachPoint { PointIndices = ReadPointIndices(reader, offset, attachPointOffsets[i]) };
        }

        return new AttachmentListTable { CoverageTable = coverageTable, AttachPoints = attachPoints };
    }

    private static ushort[] ReadPointIndices(BigEndianBinaryReader reader, long listOffset, ushort attachPointOffset)
    {
        long offset = listOffset + attachPointOffset;
        if (attachPointOffset == 0 || !reader.IsWithinTable(offset, 2))
        {
            return [];
        }

        reader.Seek(offset, SeekOrigin.Begin);
        ushort pointCount = reader.ReadUInt16();
        return reader.IsWithinTable(offset + 2, 2L * pointCount) ? reader.ReadUInt16Array(pointCount) : [];
    }
}
