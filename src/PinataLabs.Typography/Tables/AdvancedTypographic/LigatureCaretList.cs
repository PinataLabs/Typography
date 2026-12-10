// Copyright (c) Six Labors.
// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System;
using System.IO;
using System.Threading;

namespace PinataLabs.Typography.Tables.AdvancedTypographic;

/// <summary>
/// The GDEF ligature caret list. The list keeps its bytes and reads the coverage, and the <c>LigGlyph</c> and
/// <c>CaretValue</c> tables of a glyph, when a caller asks for the carets of that glyph. A font can have thousands of
/// ligatures, and a caller asks for few of them. An offset that points outside the list gives no carets.
/// </summary>
internal sealed class LigatureCaretList
{
    private const int HeaderSize = 4;

    // The bytes of the table, from the start of the list to the end of the GDEF table, so that every offset is from byte 0.
    private readonly byte[] table;

    private readonly Lazy<CoverageTable?> coverage;

    private LigatureCaretList(byte[] table)
    {
        this.table = table;
        this.coverage = new Lazy<CoverageTable?>(this.ReadCoverage, LazyThreadSafetyMode.ExecutionAndPublication);
    }

    /// <summary>
    /// Keeps the bytes of the ligature caret list.
    /// </summary>
    /// <param name="reader">The big endian binary reader of the GDEF table.</param>
    /// <param name="offset">The position of the list from the beginning of the GDEF table.</param>
    /// <returns>The list, or <see langword="null"/> if the list does not start within the table.</returns>
    public static LigatureCaretList? Create(BigEndianBinaryReader reader, long offset)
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
        if (!reader.IsWithinTable(offset, HeaderSize))
        {
            return null;
        }

        reader.Seek(offset, SeekOrigin.Begin);
        long length = reader.EndOfTable - reader.BaseStream.Position;
        return length <= int.MaxValue ? new LigatureCaretList(reader.ReadBytes((int)length)) : null;
    }

    /// <summary>
    /// Gets the carets of a ligature glyph.
    /// </summary>
    /// <param name="glyphId">The ID of the ligature glyph.</param>
    /// <returns>The ligature glyph, or <see langword="null"/> if the list does not cover the glyph, its offset is null, or one of its tables is outside the list.</returns>
    public LigatureGlyph? GetLigatureGlyph(ushort glyphId)
    {
        int index = this.coverage.Value?.CoverageIndexOf(glyphId) ?? -1;
        if (index < 0)
        {
            return null;
        }

        using BigEndianBinaryReader reader = this.CreateReader();
        reader.Seek(2, SeekOrigin.Begin);
        if (index >= reader.ReadUInt16() || !reader.IsWithinTable(HeaderSize + (2L * index), 2))
        {
            return null;
        }

        reader.Seek(HeaderSize + (2L * index), SeekOrigin.Begin);
        ushort ligGlyphOffset = reader.ReadUInt16();

        // A null offset is an empty table, which HarfBuzz reads as a ligature with no carets.
        return ligGlyphOffset == 0 ? null : LigatureGlyph.TryLoad(reader, ligGlyphOffset);
    }

    private CoverageTable? ReadCoverage()
    {
        using BigEndianBinaryReader reader = this.CreateReader();
        ushort coverageOffset = reader.ReadUInt16();
        if (coverageOffset == 0 || !reader.IsWithinTable(coverageOffset, 4))
        {
            return null;
        }

        try
        {
            return CoverageTable.Load(reader, coverageOffset);
        }
        catch (Exception ex) when (ex is InvalidFontFileException or EndOfStreamException)
        {
            return null;
        }
    }

    private BigEndianBinaryReader CreateReader()
        => new(new MemoryStream(this.table, writable: false), leaveOpen: false, this.table.Length);
}
