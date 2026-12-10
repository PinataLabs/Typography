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

    // HarfBuzz looks a code point of U+0000 to U+00FF that a symbol subtable lacks up again at U+F000 plus the code point.
    private const int SymbolPrivateUseBase = 0xF000;

    private const int NotRead = int.MaxValue;

    private readonly CMapSubTable? subtable;
    private readonly bool symbol;
    private readonly Format14SubTable? variationSequences;
    private CodePoint[]? codepoints;

    public CMapTable(IEnumerable<CMapSubTable> tables, IReadOnlyList<EncodingRecord>? encodingRecords = null)
    {
        this.EncodingRecords = encodingRecords ?? [];
        this.Tables = tables.ToArray();
        this.subtable = this.Tables
            .Where(t => t is not Format14SubTable && GetPreferredOrder(t.Platform, t.Encoding) != NotRead)
            .OrderBy(t => GetPreferredOrder(t.Platform, t.Encoding))
            .FirstOrDefault();
        this.symbol = this.subtable is { Platform: PlatformIDs.Windows, Encoding: 0 };
        this.variationSequences = this.Tables.OfType<Format14SubTable>()
            .FirstOrDefault(t => t.Platform == PlatformIDs.Unicode && t.Encoding == 5);
    }

    internal CMapSubTable[] Tables { get; }

    /// <summary>
    /// Gets the encoding records of the table, including those whose subtable has a format that the library does not read.
    /// </summary>
    internal IReadOnlyList<EncodingRecord> EncodingRecords { get; }

    // HarfBuzz reads one subtable, the first that the font has in this order, and never another: symbol, Windows UCS-4,
    // Unicode full repertoire and BMP, Windows Unicode BMP, the other Unicode encodings, then Macintosh Roman. A format 13
    // subtable of a last resort font ranks as one of format 12 does.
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
            (PlatformIDs.Macintosh, 0) => 9,
            _ => NotRead
        };

    public bool TryGetGlyphId(CodePoint codePoint, CodePoint? nextCodePoint, out ushort glyphId, out bool skipNextCodePoint)
    {
        skipNextCodePoint = false;
        if (!this.TryGetGlyphId(codePoint, out glyphId))
        {
            return false;
        }

        // With a next code point, the pair may be a variation sequence that maps to a glyph of its own.
        if (nextCodePoint is not null && this.variationSequences is not null)
        {
            ushort pairGlyphId = this.variationSequences.CharacterPairToGlyphId(codePoint, glyphId, nextCodePoint.Value);
            if (pairGlyphId > 0)
            {
                glyphId = pairGlyphId;
                skipNextCodePoint = true;
            }
        }

        return true;
    }

    // Glyph 0 is .notdef, the glyph of a character that the font does not map.
    private bool TryGetGlyphId(CodePoint codePoint, out ushort glyphId)
    {
        glyphId = 0;
        if (this.subtable is null)
        {
            return false;
        }

        if (this.subtable.TryGetGlyphId(codePoint, out glyphId) && glyphId > 0)
        {
            return true;
        }

        if (this.symbol
            && codePoint.Value <= 0xFF
            && this.subtable.TryGetGlyphId(new CodePoint(SymbolPrivateUseBase + codePoint.Value), out glyphId)
            && glyphId > 0)
        {
            return true;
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

        HashSet<int> values = [.. this.subtable?.GetAvailableCodePoints() ?? []];
        if (this.symbol)
        {
            values.UnionWith(values
                .Where(v => v is >= SymbolPrivateUseBase and <= SymbolPrivateUseBase + 0xFF)
                .Select(v => v - SymbolPrivateUseBase)
                .ToArray());
        }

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
