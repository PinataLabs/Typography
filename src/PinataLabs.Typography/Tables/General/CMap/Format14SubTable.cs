// Copyright (c) Six Labors.
// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using PinataLabs.Typography.Unicode;
using PinataLabs.Typography.WellKnownIds;

namespace PinataLabs.Typography.Tables.General.CMap;

/// <summary>
/// Subtable format 14 specifies the Unicode Variation Sequences (UVSes) supported by the font.
/// A Variation Sequence, according to the Unicode Standard, comprises a base character followed
/// by a variation selector. For example, &lt;U+82A6, U+E0101&gt;.
/// </summary>
internal sealed class Format14SubTable : CMapSubTable
{
    private const int HeaderSize = 10;
    private const int RecordSize = 11;
    private const int UnicodeRangeSize = 4;
    private const int MappingSize = 5;

    // In the order of the file, which the format sorts by selector. HarfBuzz binary-searches them as they are, so a
    // duplicated or misplaced record is found or missed as that search finds or misses it.
    private readonly VariationSelectorRecord[] records;

    private Format14SubTable(VariationSelectorRecord[] records, PlatformIDs platform, ushort encoding)
        : base(platform, encoding, 5)
        => this.records = records;

    /// <summary>
    /// Reads the subtable for each of its encodings.
    /// </summary>
    /// <param name="encodings">The encoding records that point at the subtable.</param>
    /// <param name="reader">The reader of the cmap table, after the format of the subtable.</param>
    /// <param name="offset">The offset of the subtable from the start of the cmap table.</param>
    /// <returns>
    /// The subtables, or <see langword="null"/> when the record array or a UVS table does not fit within the cmap table.
    /// HarfBuzz then drops the whole cmap table.
    /// </returns>
    public static Format14SubTable[]? Load(IEnumerable<EncodingRecord> encodings, BigEndianBinaryReader reader, long offset)
    {
        // +-------------------+------------------------------------+------------------------------------------------------+
        // | Type              | Name                               | Description                                          |
        // +===================+====================================+======================================================+
        // | uint16            | format                             | Subtable format. Set to 14.                          |
        // +-------------------+------------------------------------+------------------------------------------------------+
        // | uint32            | length                             | Byte length of this subtable (including this header) |
        // +-------------------+------------------------------------+------------------------------------------------------+
        // | uint32            | numVarSelectorRecords              | Number of variation Selector Records                 |
        // +-------------------+------------------------------------+------------------------------------------------------+
        // | VariationSelector | varSelector[numVarSelectorRecords] | Array of VariationSelector records.                  |
        // +-------------------+------------------------------------+------------------------------------------------------+
        if (!reader.IsWithinTable(offset, HeaderSize))
        {
            return null;
        }

        reader.ReadUInt32();
        uint numVarSelectorRecords = reader.ReadUInt32();
        if (!reader.IsWithinTable(offset + HeaderSize, (long)numVarSelectorRecords * RecordSize))
        {
            return null;
        }

        // +----------+---------------------+----------------------------------------------------+
        // | Type     | Name                | Description                                        |
        // +==========+=====================+====================================================+
        // | uint24   | varSelector         | Variation selector                                 |
        // +----------+---------------------+----------------------------------------------------+
        // | Offset32 | defaultUVSOffset    | Offset from the start of the format 14 subtable to |
        // |          |                     | Default UVS Table. May be 0.                       |
        // +----------+---------------------+----------------------------------------------------+
        // | Offset32 | nonDefaultUVSOffset | Offset from the start of the format 14 subtable to |
        // |          |                     | Non-Default UVS Table. May be 0.                   |
        // +----------+---------------------+----------------------------------------------------+
        var selectors = new int[numVarSelectorRecords];
        var defaultUVSOffsets = new uint[numVarSelectorRecords];
        var nonDefaultUVSOffsets = new uint[numVarSelectorRecords];
        for (int i = 0; i < selectors.Length; i++)
        {
            selectors[i] = reader.ReadUInt24();
            defaultUVSOffsets[i] = reader.ReadUInt32();
            nonDefaultUVSOffsets[i] = reader.ReadUInt32();
        }

        var records = new VariationSelectorRecord[selectors.Length];
        for (int i = 0; i < records.Length; i++)
        {
            // Default UVS table: uint32 numUnicodeValueRanges, then UnicodeRange records of a uint24
            // startUnicodeValue and a uint8 additionalCount, the number of code points in the range after its start.
            UnicodeRange[]? ranges = ReadArray(reader, offset, defaultUVSOffsets[i], UnicodeRangeSize, r =>
            {
                int start = r.ReadUInt24();
                return new UnicodeRange(start, start + r.ReadByte());
            });

            // Non-Default UVS table: uint32 numUVSMappings, then UVSMapping records of a uint24 unicodeValue and a
            // uint16 glyphID.
            UVSMapping[]? mappings = ReadArray(reader, offset, nonDefaultUVSOffsets[i], MappingSize, r =>
                new UVSMapping(r.ReadUInt24(), r.ReadUInt16()));

            if (ranges is null || mappings is null)
            {
                return null;
            }

            records[i] = new VariationSelectorRecord(selectors[i], ranges, mappings);
        }

        return encodings.Select(e => new Format14SubTable(records, e.PlatformID, e.EncodingID)).ToArray();
    }

    public override bool TryGetGlyphId(CodePoint codePoint, out ushort glyphId)
    {
        glyphId = 0;
        return false;
    }

    public override IEnumerable<int> GetAvailableCodePoints()
        => [];

    /// <summary>
    /// Looks a character and the variation selector after it up, as HarfBuzz does: in the record of the selector, first
    /// in the default ranges, which give the nominal glyph of the character, then in the non-default mappings.
    /// </summary>
    /// <param name="codePoint">The character.</param>
    /// <param name="selector">The code point after the character.</param>
    /// <param name="glyphId">The glyph of the sequence, when it is <see cref="GlyphVariant.Found"/>.</param>
    /// <returns>Whether the sequence has a glyph of its own, has the nominal glyph, or is not found.</returns>
    public GlyphVariant GetGlyphVariant(CodePoint codePoint, CodePoint selector, out ushort glyphId)
    {
        glyphId = 0;
        int index = BinarySearch(this.records, selector.Value, static (r, key) => Compare(key, r.Selector, r.Selector));
        if (index < 0)
        {
            return GlyphVariant.NotFound;
        }

        VariationSelectorRecord record = this.records[index];
        if (BinarySearch(record.DefaultRanges, codePoint.Value, static (r, key) => Compare(key, r.Start, r.End)) >= 0)
        {
            return GlyphVariant.UseDefault;
        }

        index = BinarySearch(record.Mappings, codePoint.Value, static (m, key) => Compare(key, m.CodePoint, m.CodePoint));
        if (index < 0 || record.Mappings[index].GlyphId == 0)
        {
            return GlyphVariant.NotFound;
        }

        glyphId = record.Mappings[index].GlyphId;
        return GlyphVariant.Found;
    }

    // Reads the array of a UVS table at an offset from the subtable, or gives null when it does not fit within the
    // cmap table. A null offset gives an empty array.
    private static T[]? ReadArray<T>(BigEndianBinaryReader reader, long subtable, uint offset, int size, Func<BigEndianBinaryReader, T> read)
    {
        if (offset == 0)
        {
            return [];
        }

        long start = subtable + offset;
        if (!reader.IsWithinTable(start, sizeof(uint)))
        {
            return null;
        }

        reader.Seek(start, SeekOrigin.Begin);
        uint count = reader.ReadUInt32();
        if (!reader.IsWithinTable(start + sizeof(uint), (long)count * size))
        {
            return null;
        }

        var items = new T[count];
        for (int i = 0; i < items.Length; i++)
        {
            items[i] = read(reader);
        }

        return items;
    }

    private static int Compare(int key, int start, int end)
        => key < start ? -1 : key > end ? 1 : 0;

    // HarfBuzz's hb_bsearch_impl, which gives the first entry that it meets that matches, or -1.
    private static int BinarySearch<T>(T[] items, int key, Func<T, int, int> compare)
    {
        int min = 0;
        int max = items.Length - 1;
        while (min <= max)
        {
            int mid = (int)(((uint)min + (uint)max) / 2);
            int c = compare(items[mid], key);
            if (c < 0)
            {
                max = mid - 1;
            }
            else if (c > 0)
            {
                min = mid + 1;
            }
            else
            {
                return mid;
            }
        }

        return -1;
    }

    private readonly record struct VariationSelectorRecord(int Selector, UnicodeRange[] DefaultRanges, UVSMapping[] Mappings);

    private readonly record struct UnicodeRange(int Start, int End);

    private readonly record struct UVSMapping(int CodePoint, ushort GlyphId);
}
