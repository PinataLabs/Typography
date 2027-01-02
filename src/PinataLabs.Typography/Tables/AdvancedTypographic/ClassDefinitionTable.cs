// Copyright (c) Six Labors.
// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System;
using System.Collections.Generic;
using System.IO;

namespace PinataLabs.Typography.Tables.AdvancedTypographic;

/// <summary>
/// In OpenType Layout, index values identify glyphs. For efficiency and ease of representation, a font developer
/// can group glyph indices to form glyph classes. Class assignments vary in meaning from one lookup subtable
/// to another. For example, in the GSUB and GPOS tables, classes are used to describe glyph contexts.
/// GDEF tables also use the idea of glyph classes.
/// <see href="https://docs.microsoft.com/en-us/typography/opentype/spec/chapter2#class-definition-table"/>
/// </summary>
internal abstract class ClassDefinitionTable
{
    /// <summary>
    /// Gets the class id for the given glyph id.
    /// Any glyph not included in the range of covered glyph IDs automatically belongs to Class 0.
    /// </summary>
    /// <param name="glyphId">The glyph identifier.</param>
    /// <returns>The class id.</returns>
    public abstract int ClassIndexOf(ushort glyphId);

    /// <summary>
    /// Reads the class definition table that an offset of a lookup subtable points to. As in HarfBuzz, a null offset, or
    /// a table of a format that is not known, puts every glyph in class 0.
    /// </summary>
    /// <param name="reader">The big endian binary reader.</param>
    /// <param name="parentOffset">The position of the subtable that holds the offset.</param>
    /// <param name="offset">The offset of the class definition table from <paramref name="parentOffset"/>, or 0 for none.</param>
    /// <returns>The class definition table.</returns>
    public static ClassDefinitionTable Load(BigEndianBinaryReader reader, long parentOffset, ushort offset)
    {
        if (offset == 0)
        {
            return ClassDefinitionFormat1Table.Empty;
        }

        reader.Seek(parentOffset + offset, SeekOrigin.Begin);
        return Read(reader);
    }

    /// <summary>
    /// Reads a class definition table that may be damaged. As in HarfBuzz, a table of a format that is not known puts
    /// every glyph in class 0.
    /// </summary>
    /// <param name="reader">The big endian binary reader of the table that holds the class definition table.</param>
    /// <param name="offset">The position of the class definition table from the beginning of that table.</param>
    /// <returns>The class definition table, or <see langword="null"/> if it does not fit within the table.</returns>
    public static ClassDefinitionTable? TryLoad(BigEndianBinaryReader reader, long offset)
    {
        if (!reader.IsWithinTable(offset, 2))
        {
            return null;
        }

        reader.Seek(offset, SeekOrigin.Begin);

        // Formats 1 and 3 have startGlyphID before the count of class values, formats 2 and 4 have the count of range records first.
        (int countPosition, int countSize, int recordSize) = reader.ReadUInt16() switch
        {
            1 => (4, 2, 2),
            2 => (2, 2, 6),
            3 => (5, 3, 3),
            4 => (2, 3, 8),
            _ => (0, 0, 0)
        };

        if (countSize > 0)
        {
            if (!reader.IsWithinTable(offset, countPosition + countSize))
            {
                return null;
            }

            reader.Seek(offset + countPosition, SeekOrigin.Begin);
            int count = countSize == 2 ? reader.ReadUInt16() : reader.ReadUInt24();
            if (!reader.IsWithinTable(offset + countPosition + countSize, (long)recordSize * count))
            {
                return null;
            }
        }

        reader.Seek(offset, SeekOrigin.Begin);
        return Read(reader);
    }

    private static ClassDefinitionTable Read(BigEndianBinaryReader reader)
        => reader.ReadUInt16() switch
        {
            1 => ClassDefinitionFormat1Table.Load(reader),
            2 => ClassDefinitionFormat2Table.Load(reader),
            3 => ClassDefinitionFormat1Table.Load24(reader),
            4 => ClassDefinitionFormat2Table.Load24(reader),
            _ => ClassDefinitionFormat1Table.Empty
        };
}

internal sealed class ClassDefinitionFormat1Table : ClassDefinitionTable
{
    private readonly ushort startGlyphId;
    private readonly ushort[] classValueArray;

    private ClassDefinitionFormat1Table(ushort startGlyphId, ushort[] classValueArray)
    {
        this.startGlyphId = startGlyphId;
        this.classValueArray = classValueArray;
    }

    /// <summary>
    /// Gets a table that puts every glyph in class 0.
    /// </summary>
    public static ClassDefinitionFormat1Table Empty { get; } = new(0, []);

    public static ClassDefinitionFormat1Table Load(BigEndianBinaryReader reader)
    {
        // +--------+-----------------------------+------------------------------------------+
        // | Type   | Name                        | Description                              |
        // +========+=============================+==========================================+
        // | uint16 | classFormat                 | Format identifier — format = 1           |
        // +--------+-----------------------------+------------------------------------------+
        // | uint16 | startGlyphID                | First glyph ID of the classValueArray    |
        // +--------+-----------------------------+------------------------------------------+
        // | uint16 | glyphCount                  | Size of the classValueArray              |
        // +--------+-----------------------------+------------------------------------------+
        // | uint16 | classValueArray[glyphCount] | Array of Class Values — one per glyph ID |
        // +--------+-----------------------------+------------------------------------------+
        ushort startGlyphId = reader.ReadUInt16();
        ushort glyphCount = reader.ReadUInt16();
        ushort[] classValueArray = reader.ReadUInt16Array(glyphCount);
        return new ClassDefinitionFormat1Table(startGlyphId, classValueArray);
    }

    /// <summary>
    /// Reads format 3, which is format 1 with a 3-byte first glyph ID, count and class values. A first glyph ID past
    /// 65535 names no glyph of the font, and a class past 65535 becomes 65535, which is past the class count of every
    /// subtable.
    /// </summary>
    /// <param name="reader">The reader, after the format of the table.</param>
    /// <returns>The class definition table.</returns>
    public static ClassDefinitionFormat1Table Load24(BigEndianBinaryReader reader)
    {
        int startGlyphId = reader.ReadUInt24();
        int glyphCount = reader.ReadUInt24();
        List<ushort> classValueArray = [];
        for (int i = 0; i < glyphCount; i++)
        {
            classValueArray.Add((ushort)Math.Min(reader.ReadUInt24(), ushort.MaxValue));
        }

        return startGlyphId <= ushort.MaxValue
            ? new ClassDefinitionFormat1Table((ushort)startGlyphId, [.. classValueArray])
            : Empty;
    }

    /// <inheritdoc />
    public override int ClassIndexOf(ushort glyphId)
    {
        int i = glyphId - this.startGlyphId;
        if (i >= 0 && i < this.classValueArray.Length)
        {
            return this.classValueArray[i];
        }

        // Any glyph not included in the range of covered glyph IDs automatically belongs to Class 0.
        return 0;
    }
}

internal sealed class ClassDefinitionFormat2Table : ClassDefinitionTable
{
    private readonly ClassRangeRecord[] records;

    // Whether the ranges are in order and do not overlap, as the specification requires. A font can break the rule, and
    // then the first range that has the glyph counts.
    private readonly bool isOrdered;

    private GlyphValueCache cache;

    private ClassDefinitionFormat2Table(ClassRangeRecord[] records)
    {
        this.records = records;
        this.isOrdered = true;
        int last = -1;
        foreach (ClassRangeRecord record in records)
        {
            this.isOrdered &= record.StartGlyphId > last && record.EndGlyphId >= record.StartGlyphId;
            last = record.EndGlyphId;
        }
    }

    public static ClassDefinitionFormat2Table Load(BigEndianBinaryReader reader)
    {
        // +------------------+------------------------------------+-----------------------------------------+
        // | Type             | Name                               | Description                             |
        // +==================+====================================+=========================================+
        // | uint16           | classFormat                        | Format identifier — format = 2          |
        // +------------------+------------------------------------+-----------------------------------------+
        // | uint16           | classRangeCount                    | Number of ClassRangeRecords             |
        // +------------------+------------------------------------+-----------------------------------------+
        // | ClassRangeRecord | classRangeRecords[classRangeCount] | Array of ClassRangeRecords — ordered by |
        // |                  |                                    | startGlyphID                            |
        // +------------------+------------------------------------+-----------------------------------------+
        ushort classRangeCount = reader.ReadUInt16();
        var records = new ClassRangeRecord[classRangeCount];
        for (int i = 0; i < records.Length; ++i)
        {
            // +--------+--------------+------------------------------------+
            // | Type   | Name         | Description                        |
            // +========+==============+====================================+
            // | uint16 | startGlyphID | First glyph ID in the range        |
            // +--------+--------------+------------------------------------+
            // | uint16 | endGlyphID   | Last glyph ID in the range         |
            // +--------+--------------+------------------------------------+
            // | uint16 | class        | Applied to all glyphs in the range |
            // +--------+--------------+------------------------------------+
            records[i] = new ClassRangeRecord(
                reader.ReadUInt16(),
                reader.ReadUInt16(),
                reader.ReadUInt16());
        }

        return new ClassDefinitionFormat2Table(records);
    }

    /// <summary>
    /// Reads format 4, which is format 2 with a 3-byte count and range records of 3-byte glyph IDs. A range keeps the
    /// glyph IDs up to 65535.
    /// </summary>
    /// <param name="reader">The reader, after the format of the table.</param>
    /// <returns>The class definition table.</returns>
    public static ClassDefinitionFormat2Table Load24(BigEndianBinaryReader reader)
    {
        int classRangeCount = reader.ReadUInt24();
        List<ClassRangeRecord> records = [];
        for (int i = 0; i < classRangeCount; i++)
        {
            int startGlyphId = reader.ReadUInt24();
            int endGlyphId = reader.ReadUInt24();
            ushort glyphClass = reader.ReadUInt16();
            if (startGlyphId <= ushort.MaxValue)
            {
                records.Add(new ClassRangeRecord(
                    (ushort)startGlyphId,
                    (ushort)Math.Min(endGlyphId, ushort.MaxValue),
                    glyphClass));
            }
        }

        return new ClassDefinitionFormat2Table([.. records]);
    }

    /// <inheritdoc />
    public override int ClassIndexOf(ushort glyphId)
    {
        if (this.records.Length < GlyphValueCache.MinRecords)
        {
            return this.Find(glyphId);
        }

        if (!this.cache.TryGet(glyphId, out int value))
        {
            value = this.Find(glyphId);
            this.cache.Set(glyphId, value);
        }

        return value;
    }

    private int Find(ushort glyphId)
    {
        ClassRangeRecord[] ranges = this.records;
        if (!this.isOrdered)
        {
            foreach (ClassRangeRecord range in ranges)
            {
                if (range.StartGlyphId <= glyphId && glyphId <= range.EndGlyphId)
                {
                    return range.Class;
                }
            }

            return 0;
        }

        int low = 0;
        int high = ranges.Length - 1;
        while (low <= high)
        {
            int middle = (low + high) >> 1;
            ref readonly ClassRangeRecord range = ref ranges[middle];
            if (glyphId < range.StartGlyphId)
            {
                high = middle - 1;
            }
            else if (glyphId > range.EndGlyphId)
            {
                low = middle + 1;
            }
            else
            {
                return range.Class;
            }
        }

        // Any glyph not included in the range of covered glyph IDs automatically belongs to Class 0.
        return 0;
    }
}
