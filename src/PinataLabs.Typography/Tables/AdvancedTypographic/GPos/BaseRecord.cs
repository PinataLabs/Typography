// Copyright (c) Six Labors.
// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

namespace PinataLabs.Typography.Tables.AdvancedTypographic.GPos;

internal readonly struct BaseRecord
{
    /// <summary>
    /// Initializes a new instance of the <see cref="BaseRecord"/> struct.
    /// </summary>
    /// <param name="reader">The big endian binary reader.</param>
    /// <param name="classCount">The class count.</param>
    /// <param name="offset">Offset to the from beginning of BaseArray table.</param>
    public BaseRecord(BigEndianBinaryReader reader, ushort classCount, long offset)
    {
        // +--------------+-----------------------------------+----------------------------------------------------------------------------------------+
        // | Type         | Name                              | Description                                                                            |
        // +==============+===================================+========================================================================================+
        // | Offset16     | baseAnchorOffsets[markClassCount] | Array of offsets (one per mark class) to Anchor tables.                                |
        // |              |                                   | Offsets are from beginning of BaseArray table, ordered by class (offsets may be NULL). |
        // +--------------+-----------------------------------+----------------------------------------------------------------------------------------+
        this.BaseAnchorTables = new AnchorTable?[classCount];
        ushort[] baseAnchorOffsets = new ushort[classCount];
        for (int i = 0; i < classCount; i++)
        {
            baseAnchorOffsets[i] = reader.ReadOffset16();
        }

        long position = reader.BaseStream.Position;
        for (int i = 0; i < classCount; i++)
        {
            if (baseAnchorOffsets[i] is not 0)
            {
                this.BaseAnchorTables[i] = AnchorTable.TryLoad(reader, offset + baseAnchorOffsets[i]);
            }
        }

        reader.BaseStream.Position = position;
    }

    /// <summary>
    /// Gets the base anchor tables, one per mark class. An entry is null when its offset is null, or when its anchor
    /// does not fit within the table: HarfBuzz checks these anchors only when it applies the lookup, and attaches no mark
    /// by one that fails.
    /// </summary>
    public AnchorTable?[] BaseAnchorTables { get; }
}
