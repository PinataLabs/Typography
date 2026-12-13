// Copyright (c) Six Labors.
// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System.IO;

namespace PinataLabs.Typography.Tables.AdvancedTypographic;

/// <summary>
/// The GDEF ligature caret list. The list is checked when it loads, as HarfBuzz sanitizes it. It keeps its bytes and
/// reads the <c>LigGlyph</c> and <c>CaretValue</c> tables of a glyph when a caller asks for the carets of that glyph. A
/// font can have thousands of ligatures, and a caller asks for few of them.
/// </summary>
internal sealed class LigatureCaretList
{
    // The bytes of the table, from the start of the list to the end of the GDEF table, so that every offset is from byte 0.
    private readonly byte[] table;

    private readonly CoverageTable? coverage;

    // The LigCaretList2 of GDEF 1.4 has a 32-bit coverage offset, a 24-bit count and 24-bit LigGlyph offsets.
    private readonly bool wide;

    private LigatureCaretList(byte[] table, CoverageTable? coverage, bool wide)
    {
        this.table = table;
        this.coverage = coverage;
        this.wide = wide;
    }

    /// <summary>
    /// Reads the ligature caret list and checks its coverage and each of its <c>LigGlyph</c> and <c>CaretValue</c> tables.
    /// </summary>
    /// <param name="reader">The big endian binary reader of the GDEF table.</param>
    /// <param name="offset">The position of the list from the beginning of the GDEF table.</param>
    /// <param name="wide"><see langword="true"/> for the LigCaretList2 of GDEF 1.4.</param>
    /// <returns>The list, or <see langword="null"/> if the list or one of its tables does not fit within the table.</returns>
    public static LigatureCaretList? TryLoad(BigEndianBinaryReader reader, long offset, bool wide)
    {
        // Ligature Caret list
        // Type      | Name                           | Description
        // ----------|--------------------------------|--------------------------------------------------------------------------------------------------------
        // Offset16  | coverageOffset                 | Offset to Coverage table - from beginning of LigCaretList table.
        // ----------|--------------------------------|--------------------------------------------------------------------------------------------------------
        // uint16    | ligGlyphCount                  | Number of ligature glyphs.
        // ----------|--------------------------------|--------------------------------------------------------------------------------------------------------
        // Offset16  | ligGlyphOffsets[ligGlyphCount] | Array of offsets to LigGlyph tables, from beginning of LigCaretList table —in Coverage Index order.
        // ----------|--------------------------------|--------------------------------------------------------------------------------------------------------
        (int headerSize, int ligGlyphOffsetSize) = Sizes(wide);
        if (!reader.IsWithinTable(offset, headerSize))
        {
            return null;
        }

        reader.Seek(offset, SeekOrigin.Begin);
        long length = reader.EndOfTable - reader.BaseStream.Position;
        if (length > int.MaxValue)
        {
            return null;
        }

        byte[] table = reader.ReadBytes((int)length);
        using BigEndianBinaryReader list = CreateReader(table);
        long coverageOffset = wide ? list.ReadOffset32() : list.ReadUInt16();
        int ligGlyphCount = list.ReadOffset(ligGlyphOffsetSize);
        if (!list.IsWithinTable(headerSize, (long)ligGlyphOffsetSize * ligGlyphCount))
        {
            return null;
        }

        int[] ligGlyphOffsets = new int[ligGlyphCount];
        for (int i = 0; i < ligGlyphOffsets.Length; i++)
        {
            ligGlyphOffsets[i] = list.ReadOffset(ligGlyphOffsetSize);
        }

        CoverageTable? coverage = coverageOffset == 0 ? null : CoverageTable.TryLoad(list, coverageOffset);
        if (coverageOffset != 0 && coverage is null)
        {
            return null;
        }

        foreach (int ligGlyphOffset in ligGlyphOffsets)
        {
            if (ligGlyphOffset != 0 && LigatureGlyph.TryLoad(list, ligGlyphOffset) is null)
            {
                return null;
            }
        }

        return new LigatureCaretList(table, coverage, wide);
    }

    /// <summary>
    /// Gets the carets of a ligature glyph.
    /// </summary>
    /// <param name="glyphId">The ID of the ligature glyph.</param>
    /// <returns>The ligature glyph, or <see langword="null"/> if the list does not cover the glyph or its offset is null.</returns>
    public LigatureGlyph? GetLigatureGlyph(ushort glyphId)
    {
        int index = this.coverage?.CoverageIndexOf(glyphId) ?? -1;
        (int headerSize, int ligGlyphOffsetSize) = Sizes(this.wide);
        using BigEndianBinaryReader reader = CreateReader(this.table);
        reader.Seek(headerSize - ligGlyphOffsetSize, SeekOrigin.Begin);
        if (index < 0 || index >= reader.ReadOffset(ligGlyphOffsetSize))
        {
            return null;
        }

        reader.Seek(headerSize + ((long)ligGlyphOffsetSize * index), SeekOrigin.Begin);
        int ligGlyphOffset = reader.ReadOffset(ligGlyphOffsetSize);

        // A null offset is an empty table, which HarfBuzz reads as a ligature with no carets.
        return ligGlyphOffset == 0 ? null : LigatureGlyph.TryLoad(reader, ligGlyphOffset);
    }

    // The count of LigGlyph tables, the last field of the header, has the size of a LigGlyph offset.
    private static (int HeaderSize, int LigGlyphOffsetSize) Sizes(bool wide) => wide ? (7, 3) : (4, 2);

    private static BigEndianBinaryReader CreateReader(byte[] table)
        => new(new MemoryStream(table, writable: false), leaveOpen: false, table.Length);
}
