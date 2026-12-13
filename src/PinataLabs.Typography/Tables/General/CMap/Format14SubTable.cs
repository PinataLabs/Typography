// Copyright (c) Six Labors.
// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System;
using System.Collections.Generic;
using System.IO;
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
    private readonly Dictionary<int, VariationSelector> variationSelectors;

    private Format14SubTable(Dictionary<int, VariationSelector> variationSelectors, PlatformIDs platform, ushort encoding)
        : base(platform, encoding, 5)
        => this.variationSelectors = variationSelectors;

    public static IEnumerable<Format14SubTable> Load(
        IEnumerable<EncodingRecord> encodings,
        BigEndianBinaryReader reader,
        long offset)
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
        uint length = reader.ReadUInt32();
        uint numVarSelectorRecords = reader.ReadUInt32();

        var variationSelectors = new Dictionary<int, VariationSelector>();
        int[] varSelectors = new int[numVarSelectorRecords];
        uint[] defaultUVSOffsets = new uint[numVarSelectorRecords];
        uint[] nonDefaultUVSOffsets = new uint[numVarSelectorRecords];
        for (int i = 0; i < numVarSelectorRecords; ++i)
        {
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
            varSelectors[i] = reader.ReadUInt24();
            defaultUVSOffsets[i] = reader.ReadUInt32();
            nonDefaultUVSOffsets[i] = reader.ReadUInt32();
        }

        for (int i = 0; i < numVarSelectorRecords; ++i)
        {
            var selector = new VariationSelector();
            if (defaultUVSOffsets[i] != 0)
            {
                // Default UVS table
                // +--------------+-------------------------------+-------------------------------------+
                // | Type         | Name                          | Description                         |
                // +==============+===============================+=====================================+
                // | uint32       | numUnicodeValueRanges         | Number of Unicode character ranges. |
                // +--------------+-------------------------------+-------------------------------------+
                // | UnicodeRange | ranges[numUnicodeValueRanges] | Array of UnicodeRange records.      |
                // +--------------+-------------------------------+-------------------------------------+

                // UnicodeRange Record
                // +--------+-------------------+-------------------------------------------+
                // | Type   | Name              | Description                               |
                // +========+===================+===========================================+
                // | uint24 | startUnicodeValue | First value in this range                 |
                // +--------+-------------------+-------------------------------------------+
                // | uint8  | additionalCount   | Number of additional values in this range |
                // +--------+-------------------+-------------------------------------------+
                reader.Seek(offset + defaultUVSOffsets[i], SeekOrigin.Begin);
                uint numUnicodeValueRanges = reader.ReadUInt32();
                for (int n = 0; n < numUnicodeValueRanges; n++)
                {
                    int startCode = reader.ReadUInt24();
                    selector.DefaultStartCodes.Add(startCode);
                    selector.DefaultEndCodes.Add(startCode + reader.ReadByte());
                }
            }

            if (nonDefaultUVSOffsets[i] != 0)
            {
                // Non-Default UVS table
                // +------------+-----------------------------+------------------------------------+
                // | Type       | Name                        | Description                        |
                // +============+=============================+====================================+
                // | uint32     | numUVSMappings              | Number of UVS Mappings that follow |
                // +------------+-----------------------------+------------------------------------+
                // | UVSMapping | uvsMappings[numUVSMappings] | Array of UVSMapping records.       |
                // +------------+-----------------------------+------------------------------------+

                // UVSMapping Record
                // +--------+--------------+-------------------------------+
                // | Type   | Name         | Description                   |
                // +========+==============+===============================+
                // | uint24 | unicodeValue | Base Unicode value of the UVS |
                // +--------+--------------+-------------------------------+
                // | uint16 | glyphID      | Glyph ID of the UVS           |
                // +--------+--------------+-------------------------------+
                reader.Seek(offset + nonDefaultUVSOffsets[i], SeekOrigin.Begin);
                uint numUVSMappings = reader.ReadUInt32();
                for (int n = 0; n < numUVSMappings; n++)
                {
                    int unicodeValue = reader.ReadUInt24();
                    ushort glyphID = reader.ReadUInt16();
                    selector.UVSMappings.Add(unicodeValue, glyphID);
                }
            }

            variationSelectors.Add(varSelectors[i], selector);
        }

        foreach (EncodingRecord encoding in encodings)
        {
            yield return new Format14SubTable(variationSelectors, encoding.PlatformID, encoding.EncodingID);
        }
    }

    public override bool TryGetGlyphId(CodePoint codePoint, out ushort glyphId)
    {
        glyphId = 0;
        return false;
    }

    public override IEnumerable<int> GetAvailableCodePoints()
        => [];

    /// <summary>
    /// Gives the glyph of a character and the variation selector after it, as HarfBuzz does: the default glyph when a
    /// default range of the selector holds the character, the glyph of its non-default mapping, or 0 when the selector
    /// has no record or its record lists neither, so the selector stays a glyph of its own.
    /// </summary>
    /// <param name="codePoint">The character.</param>
    /// <param name="defaultGlyphIndex">The glyph that the other subtable maps the character to.</param>
    /// <param name="nextCodePoint">The code point after the character.</param>
    /// <returns>The glyph of the sequence, or 0.</returns>
    public ushort CharacterPairToGlyphId(CodePoint codePoint, ushort defaultGlyphIndex, CodePoint nextCodePoint)
    {
        if (!this.variationSelectors.TryGetValue(nextCodePoint.Value, out VariationSelector? sel))
        {
            return 0;
        }

        for (int i = 0; i < sel.DefaultStartCodes.Count; ++i)
        {
            if (codePoint.Value >= sel.DefaultStartCodes[i] && codePoint.Value <= sel.DefaultEndCodes[i])
            {
                return defaultGlyphIndex;
            }
        }

        return sel.UVSMappings.TryGetValue(codePoint.Value, out ushort glyphId) ? glyphId : (ushort)0;
    }

    private class VariationSelector
    {
        public List<int> DefaultStartCodes { get; } = [];

        public List<int> DefaultEndCodes { get; } = [];

        public Dictionary<int, ushort> UVSMappings { get; } = [];
    }
}
