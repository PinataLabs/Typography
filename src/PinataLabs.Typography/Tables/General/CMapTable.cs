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

    private const ushort SimplifiedArabicFontPage = 0xB200;
    private const ushort TraditionalArabicFontPage = 0xB300;

    private const int NotRead = int.MaxValue;

    private const int GlyphCacheSize = 256;

    private const int HeaderSize = 4;
    private const int EncodingRecordSize = 8;

    private readonly CMapSubTable? subtable;
    private readonly SymbolRemap symbolRemap;
    private readonly bool macRoman;
    private readonly Format14SubTable? variationSequences;
    private CodePoint[]? codepoints;

    // The glyphs that were looked up last, as HarfBuzz caches them: the low 8 bits of the code point give the place, and
    // the entry holds its other bits above the 16 bits of the glyph. Threads can race for an entry, which is one integer.
    private int[]? glyphCache;

    public CMapTable(IEnumerable<CMapSubTable> tables, IReadOnlyList<EncodingRecord>? encodingRecords = null, ushort fontPage = 0)
    {
        this.EncodingRecords = encodingRecords ?? [];
        this.Tables = tables.ToArray();

        // HarfBuzz picks the record by its platform and encoding before it looks at the format of its subtable, so a
        // subtable of a format that it does not read, such as 2 or 8, hides those below it.
        int preferred = this.EncodingRecords.Select(r => GetPreferredOrder(r.PlatformID, r.EncodingID))
            .Concat(this.Tables.Select(t => GetPreferredOrder(t.Platform, t.Encoding)))
            .DefaultIfEmpty(NotRead)
            .Min();
        this.subtable = preferred == NotRead
            ? null
            : this.Tables.FirstOrDefault(t => t is not Format14SubTable && GetPreferredOrder(t.Platform, t.Encoding) == preferred);
        this.symbolRemap = this.subtable is not { Platform: PlatformIDs.Windows, Encoding: 0 } ? SymbolRemap.None : fontPage switch
        {
            0 => SymbolRemap.LowByte,
            SimplifiedArabicFontPage => SymbolRemap.SimplifiedArabic,
            TraditionalArabicFontPage => SymbolRemap.TraditionalArabic,
            _ => SymbolRemap.None,
        };
        this.macRoman = this.subtable is { Platform: PlatformIDs.Macintosh };
        this.variationSequences = this.Tables.OfType<Format14SubTable>()
            .FirstOrDefault(t => t.Platform == PlatformIDs.Unicode && t.Encoding == 5);
    }

    // How HarfBuzz looks a code point that a symbol subtable lacks up again, which the font page of the OS/2 table decides.
    private enum SymbolRemap
    {
        None,
        LowByte,
        SimplifiedArabic,
        TraditionalArabic,
    }

    internal CMapSubTable[] Tables { get; }

    // The Unicode code points of the Mac Roman characters 0x80 to 0xFF, as in the Apple MacRoman mapping.
    private static ReadOnlySpan<ushort> MacRomanUpper =>
    [
        0x00C4, 0x00C5, 0x00C7, 0x00C9, 0x00D1, 0x00D6, 0x00DC, 0x00E1,
        0x00E0, 0x00E2, 0x00E4, 0x00E3, 0x00E5, 0x00E7, 0x00E9, 0x00E8,
        0x00EA, 0x00EB, 0x00ED, 0x00EC, 0x00EE, 0x00EF, 0x00F1, 0x00F3,
        0x00F2, 0x00F4, 0x00F6, 0x00F5, 0x00FA, 0x00F9, 0x00FB, 0x00FC,
        0x2020, 0x00B0, 0x00A2, 0x00A3, 0x00A7, 0x2022, 0x00B6, 0x00DF,
        0x00AE, 0x00A9, 0x2122, 0x00B4, 0x00A8, 0x2260, 0x00C6, 0x00D8,
        0x221E, 0x00B1, 0x2264, 0x2265, 0x00A5, 0x00B5, 0x2202, 0x2211,
        0x220F, 0x03C0, 0x222B, 0x00AA, 0x00BA, 0x03A9, 0x00E6, 0x00F8,
        0x00BF, 0x00A1, 0x00AC, 0x221A, 0x0192, 0x2248, 0x2206, 0x00AB,
        0x00BB, 0x2026, 0x00A0, 0x00C0, 0x00C3, 0x00D5, 0x0152, 0x0153,
        0x2013, 0x2014, 0x201C, 0x201D, 0x2018, 0x2019, 0x00F7, 0x25CA,
        0x00FF, 0x0178, 0x2044, 0x20AC, 0x2039, 0x203A, 0xFB01, 0xFB02,
        0x2021, 0x00B7, 0x201A, 0x201E, 0x2030, 0x00C2, 0x00CA, 0x00C1,
        0x00CB, 0x00C8, 0x00CD, 0x00CE, 0x00CF, 0x00CC, 0x00D3, 0x00D4,
        0xF8FF, 0x00D2, 0x00DA, 0x00DB, 0x00D9, 0x0131, 0x02C6, 0x02DC,
        0x00AF, 0x02D8, 0x02D9, 0x02DA, 0x00B8, 0x02DD, 0x02DB, 0x02C7,
    ];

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

    /// <summary>
    /// Gets the glyph of a character and the variation selector after it, as HarfBuzz's <c>get_variation_glyph</c>
    /// does. A non-default mapping needs no glyph of the character, and a default one gives the glyph of the character.
    /// </summary>
    /// <param name="codePoint">The character.</param>
    /// <param name="selector">The variation selector.</param>
    /// <param name="glyphId">The glyph of the sequence, or 0.</param>
    /// <returns><see langword="true"/> if the sequence has a glyph.</returns>
    public bool TryGetVariationGlyph(CodePoint codePoint, CodePoint selector, out ushort glyphId)
    {
        glyphId = 0;
        return this.variationSequences?.GetGlyphVariant(codePoint, selector, out glyphId) switch
        {
            GlyphVariant.Found => true,
            GlyphVariant.UseDefault => this.TryGetGlyphId(codePoint, out glyphId),
            _ => false,
        };
    }

    private static bool TryGetMacRoman(int unicode, out int macRoman)
    {
        macRoman = unicode;
        if (unicode < 0x80)
        {
            return true;
        }

        int index = unicode <= ushort.MaxValue ? MacRomanUpper.IndexOf((ushort)unicode) : -1;
        macRoman = 0x80 + index;
        return index >= 0;
    }

    // Glyph 0 is .notdef, the glyph of a character that the font does not map.
    public bool TryGetGlyphId(CodePoint codePoint, out ushort glyphId)
    {
        int[] cache = this.glyphCache ??= new int[GlyphCacheSize];
        int place = codePoint.Value & (GlyphCacheSize - 1);
        int page = codePoint.Value >> 8;

        // No cached glyph is 0, so neither is the entry of a cached character.
        int entry = cache[place];
        if (entry != 0 && entry >> 16 == page)
        {
            glyphId = (ushort)entry;
            return true;
        }

        if (!this.TryFindGlyphId(codePoint, out glyphId))
        {
            return false;
        }

        cache[place] = (page << 16) | glyphId;
        return true;
    }

    private bool TryFindGlyphId(CodePoint codePoint, out ushort glyphId)
    {
        glyphId = 0;
        if (this.subtable is null)
        {
            return false;
        }

        // A Macintosh subtable is indexed by Mac Roman, so a code point that Mac Roman lacks has no glyph.
        CodePoint key = codePoint;
        if (this.macRoman)
        {
            if (!TryGetMacRoman(codePoint.Value, out int macRoman))
            {
                return false;
            }

            key = new CodePoint(macRoman);
        }

        if (this.subtable.TryGetGlyphId(key, out glyphId) && glyphId > 0)
        {
            return true;
        }

        int remapped = this.symbolRemap switch
        {
            SymbolRemap.LowByte when codePoint.Value <= 0xFF => SymbolPrivateUseBase + codePoint.Value,
            SymbolRemap.SimplifiedArabic => ArabicPuaTable.GetSimplified(codePoint.Value),
            SymbolRemap.TraditionalArabic => ArabicPuaTable.GetTraditional(codePoint.Value),
            _ => 0,
        };

        if (remapped > 0 && this.subtable.TryGetGlyphId(new CodePoint(remapped), out glyphId) && glyphId > 0)
        {
            return true;
        }

        glyphId = 0;
        return false;
    }

    /// <summary>
    /// Gets the code points that the cmap table of the font lists.
    /// </summary>
    /// <param name="glyphCount">The number of glyphs in the font, from the maxp table.</param>
    /// <returns>The <see cref="IReadOnlyList{CodePoint}"/>.</returns>
    public IReadOnlyList<CodePoint> GetAvailableCodePoints(int glyphCount)
    {
        if (this.codepoints is not null)
        {
            return this.codepoints;
        }

        // As HarfBuzz, which lists the code points of the subtable as it has them: a Macintosh subtable lists Mac Roman
        // codes, and a symbol subtable none of the code points that a lookup tries again in the private use area.
        return this.codepoints = [.. (this.subtable?.GetAvailableCodePoints(glyphCount) ?? []).Select(v => new CodePoint(v))];
    }

    public static CMapTable Load(FontReader reader)
    {
        ushort fontPage = reader.TryGetTable<OS2Table>()?.FontPage ?? 0;
        using BigEndianBinaryReader binaryReader = reader.GetReaderAtTablePosition(TableName);
        return Load(binaryReader, fontPage);
    }

    public static CMapTable Load(BigEndianBinaryReader reader, ushort fontPage = 0)
    {
        // HarfBuzz 15.0.0 sanitizes the table as a whole and neuters no offset, so a header, a record or a subtable of
        // any rank that does not fit within the table drops the whole table, and no character has a glyph.
        CMapTable empty = new([], [], fontPage);
        if (!reader.IsWithinTable(0, HeaderSize))
        {
            return empty;
        }

        ushort version = reader.ReadUInt16();
        ushort numTables = reader.ReadUInt16();
        if (version != 0 || !reader.IsWithinTable(HeaderSize, (long)numTables * EncodingRecordSize))
        {
            return empty;
        }

        var encodings = new EncodingRecord[numTables];
        for (int i = 0; i < numTables; i++)
        {
            encodings[i] = EncodingRecord.Read(reader);
        }

        // HarfBuzz skips a record with a null offset, as if the font did not have it.
        encodings = [.. encodings.Where(e => e.Offset != 0)];

        var tables = new List<CMapSubTable>(encodings.Length);
        foreach (IGrouping<uint, EncodingRecord> encoding in encodings.GroupBy(x => x.Offset))
        {
            long offset = encoding.Key;
            if (!reader.IsWithinTable(offset, sizeof(ushort)))
            {
                return empty;
            }

            reader.Seek(offset, SeekOrigin.Begin);

            // HarfBuzz checks nothing but the format of a subtable whose format it does not read, such as 2 or 8.
            CMapSubTable[]? subtables = reader.ReadUInt16() switch
            {
                0 => Format0SubTable.Load(encoding, reader, offset),
                4 => Format4SubTable.Load(encoding, reader, offset),
                6 => TrimmedSubTable.Load(encoding, reader, offset, wide: false),
                10 => TrimmedSubTable.Load(encoding, reader, offset, wide: true),
                12 => Format12SubTable.Load(encoding, reader, offset, manyToOne: false),
                13 => Format12SubTable.Load(encoding, reader, offset, manyToOne: true),
                14 => Format14SubTable.Load(encoding, reader, offset),
                _ => [],
            };

            if (subtables is null)
            {
                return empty;
            }

            tables.AddRange(subtables);
        }

        return new CMapTable(tables, encodings, fontPage);
    }
}
