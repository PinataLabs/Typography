// Copyright (c) Six Labors.
// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System.Collections.Generic;
using System.Linq;
using PinataLabs.Typography.Unicode;
using PinataLabs.Typography.WellKnownIds;

namespace PinataLabs.Typography.Tables.General.CMap;

internal sealed class Format0SubTable : CMapSubTable
{
    private const int HeaderSize = 6;
    private const int GlyphCount = 256;

    public Format0SubTable(ushort language, PlatformIDs platform, ushort encoding, byte[] glyphIds)
        : base(platform, encoding, 0)
    {
        this.Language = language;
        this.GlyphIds = glyphIds;
    }

    public ushort Language { get; }

    public byte[] GlyphIds { get; }

    public override bool TryGetGlyphId(CodePoint codePoint, out ushort glyphId)
    {
        int b = codePoint.Value;
        if (b >= this.GlyphIds.Length)
        {
            glyphId = 0;
            return false;
        }

        glyphId = this.GlyphIds[b];
        return true;
    }

    public override IEnumerable<int> GetAvailableCodePoints(int glyphCount)
        => Enumerable.Range(0, this.GlyphIds.Length).Where(c => this.GlyphIds[c] != 0);

    /// <summary>
    /// Reads the subtable for each of its encodings.
    /// </summary>
    /// <param name="encodings">The encoding records that point at the subtable.</param>
    /// <param name="reader">The reader of the cmap table, after the format of the subtable.</param>
    /// <param name="offset">The offset of the subtable from the start of the cmap table.</param>
    /// <returns>The subtables, or <see langword="null"/> when the 256 glyph IDs do not fit within the cmap table.</returns>
    public static Format0SubTable[]? Load(IEnumerable<EncodingRecord> encodings, BigEndianBinaryReader reader, long offset)
    {
        // HarfBuzz reads all 256 glyph IDs, whatever the length field says.
        if (!reader.IsWithinTable(offset, HeaderSize + GlyphCount))
        {
            return null;
        }

        reader.ReadUInt16();
        ushort language = reader.ReadUInt16();

        // char 'A' == 65 thus glyph = glyphIds[65];
        byte[] glyphIds = reader.ReadBytes(GlyphCount);
        return encodings.Select(e => new Format0SubTable(language, e.PlatformID, e.EncodingID, glyphIds)).ToArray();
    }
}
