// Copyright (c) Six Labors.
// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using PinataLabs.Typography.Tables.General.CMap;
using PinataLabs.Typography.Unicode;
using PinataLabs.Typography.WellKnownIds;

namespace PinataLabs.Typography.Tables.General;

internal sealed class CMapTable : Table
{
    internal const string TableName = "cmap";

    private readonly Format14SubTable[] format14SubTables = [];
    private CodePoint[]? codepoints;

    public CMapTable(IEnumerable<CMapSubTable> tables, IReadOnlyList<EncodingRecord>? encodingRecords = null)
    {
        this.EncodingRecords = encodingRecords ?? [];
        this.Tables = tables.OrderBy(t => GetPreferredOrder(t.Platform, t.Encoding)).ToArray();
        this.format14SubTables = this.Tables.OfType<Format14SubTable>().ToArray();
    }

    internal CMapSubTable[] Tables { get; }

    /// <summary>
    /// Gets the encoding records of the table, including those whose subtable has a format that the library does not read.
    /// </summary>
    internal IReadOnlyList<EncodingRecord> EncodingRecords { get; }

    // The order in which HarfBuzz picks the one subtable that it reads: symbol, Windows UCS-4, Unicode full repertoire and
    // BMP, Windows Unicode BMP, the other Unicode encodings, then Macintosh. A format 13 subtable of a last resort font
    // takes part in the same order, so it beats a subtable of format 4 that comes before it in the font.
    private static int GetPreferredOrder(PlatformIDs platform, ushort encoding)
        => (platform, encoding) switch
        {
            (PlatformIDs.Windows, 0) => 0,
            (PlatformIDs.Windows, 10) => 1,
            (PlatformIDs.Unicode, 6) => 2,
            (PlatformIDs.Unicode, 4) => 3,
            (PlatformIDs.Windows, 1) => 4,
            (PlatformIDs.Unicode, 3) => 5,
            (PlatformIDs.Unicode, 2) => 6,
            (PlatformIDs.Unicode, 1) => 7,
            (PlatformIDs.Unicode, 0) => 8,
            (PlatformIDs.Windows, _) => 9,
            (PlatformIDs.Unicode, _) => 10,
            (PlatformIDs.Macintosh, _) => 11,
            _ => int.MaxValue
        };

    public bool TryGetGlyphId(CodePoint codePoint, CodePoint? nextCodePoint, out ushort glyphId, out bool skipNextCodePoint)
    {
        skipNextCodePoint = false;
        if (this.TryGetGlyphId(codePoint, out glyphId))
        {
            // If there is a second codepoint, we are asked whether this is an UVS sequence
            // - If true, return a glyph Id.
            // - Otherwise, return 0.
            if (nextCodePoint != null && this.format14SubTables.Length > 0)
            {
                foreach (Format14SubTable? cmap14 in this.format14SubTables)
                {
                    ushort pairGlyphId = cmap14.CharacterPairToGlyphId(codePoint, glyphId, nextCodePoint.Value);
                    if (pairGlyphId > 0)
                    {
                        glyphId = pairGlyphId;
                        skipNextCodePoint = true;
                        return true;
                    }
                }
            }

            return true;
        }

        return false;
    }

    private bool TryGetGlyphId(CodePoint codePoint, out ushort glyphId)
    {
        foreach (CMapSubTable t in this.Tables)
        {
            // Keep looking until we have an index that's not the fallback.
            // Regardless of the encoding scheme, character codes that do
            // not correspond to any glyph in the font should be mapped to glyph index 0.
            // The glyph at this location must be a special glyph representing a missing character, commonly known as .notdef.
            if (t.TryGetGlyphId(codePoint, out glyphId))
            {
                if (glyphId > 0)
                {
                    return true;
                }
            }
        }

        glyphId = 0;
        return false;
    }

    /// <summary>
    /// Gets the unicode codepoints for which a glyph exists in the font.
    /// </summary>
    /// <returns>The <see cref="IReadOnlyList{CodePoint}"/>.</returns>
    public IReadOnlyList<CodePoint> GetAvailableCodePoints()
    {
        if (this.codepoints is not null)
        {
            return this.codepoints;
        }

        HashSet<int> values = [.. this.Tables.SelectMany(subtable => subtable.GetAvailableCodePoints())];

        return this.codepoints = values.OrderBy(v => v).Select(v => new CodePoint(v)).ToArray();
    }

    public static CMapTable Load(FontReader reader)
    {
        using BigEndianBinaryReader binaryReader = reader.GetReaderAtTablePosition(TableName);
        return Load(binaryReader);
    }

    public static CMapTable Load(BigEndianBinaryReader reader)
    {
        ushort version = reader.ReadUInt16();
        ushort numTables = reader.ReadUInt16();

        var encodings = new EncodingRecord[numTables];
        for (int i = 0; i < numTables; i++)
        {
            encodings[i] = EncodingRecord.Read(reader);
        }

        // foreach encoding we move forward looking for the subtables
        var tables = new List<CMapSubTable>(numTables);
        foreach (IGrouping<uint, EncodingRecord> encoding in encodings.GroupBy(x => x.Offset))
        {
            long offset = encoding.Key;
            reader.Seek(offset, SeekOrigin.Begin);

            // Subtable format.
            switch (reader.ReadUInt16())
            {
                case 0:
                    tables.AddRange(Format0SubTable.Load(encoding, reader));
                    break;
                case 4:
                    tables.AddRange(Format4SubTable.Load(encoding, reader));
                    break;
                case 12:
                    tables.AddRange(Format12SubTable.Load(encoding, reader, manyToOne: false));
                    break;
                case 13:
                    tables.AddRange(Format12SubTable.Load(encoding, reader, manyToOne: true));
                    break;
                case 14:
                    tables.AddRange(Format14SubTable.Load(encoding, reader, offset));
                    break;
            }
        }

        return new CMapTable(tables, encodings);
    }
}
