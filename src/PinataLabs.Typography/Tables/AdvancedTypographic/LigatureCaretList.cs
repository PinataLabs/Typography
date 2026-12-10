// Copyright (c) Six Labors.
// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System;
using System.IO;

namespace PinataLabs.Typography.Tables.AdvancedTypographic;

internal sealed class LigatureCaretList
{
    public LigatureGlyph[]? LigatureGlyphs { get; internal set; }

    public CoverageTable? CoverageTable { get; internal set; }

    public static LigatureCaretList Load(BigEndianBinaryReader reader, long offset)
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
        reader.Seek(offset, SeekOrigin.Begin);

        ushort coverageOffset = reader.ReadUInt16();
        ushort ligGlyphCount = reader.ReadUInt16();

        using Buffer<ushort> ligGlyphOffsetsBuffer = new(ligGlyphCount);
        Span<ushort> ligGlyphOffsets = ligGlyphOffsetsBuffer.GetSpan();
        reader.ReadUInt16Array(ligGlyphOffsets);

        var ligatureCaretList = new LigatureCaretList()
        {
            CoverageTable = CoverageTable.Load(reader, offset + coverageOffset)
        };

        ligatureCaretList.LigatureGlyphs = new LigatureGlyph[ligGlyphCount];
        for (int i = 0; i < ligatureCaretList.LigatureGlyphs.Length; i++)
        {
            ligatureCaretList.LigatureGlyphs[i] = LigatureGlyph.Load(reader, offset + ligGlyphOffsets[i]);
        }

        return ligatureCaretList;
    }

    /// <summary>
    /// Gets the carets of a ligature glyph.
    /// </summary>
    /// <param name="glyphId">The ID of the ligature glyph.</param>
    /// <returns>The ligature glyph, or <see langword="null"/> if the list does not cover the glyph.</returns>
    public LigatureGlyph? GetLigatureGlyph(ushort glyphId)
    {
        int index = this.CoverageTable?.CoverageIndexOf(glyphId) ?? -1;
        return this.LigatureGlyphs is { } glyphs && (uint)index < (uint)glyphs.Length ? glyphs[index] : null;
    }
}
