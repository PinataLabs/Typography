// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System;
using System.Collections.Generic;
using System.Linq;
using PinataLabs.Typography.Unicode;
using PinataLabs.Typography.WellKnownIds;

namespace PinataLabs.Typography.Tables.General.CMap;

/// <summary>
/// A subtable of format 6 (trimmed table) or of format 10 (trimmed array), which maps one range of code points to an
/// array of glyphs.
/// </summary>
internal sealed class TrimmedSubTable : CMapSubTable
{
    private const uint LastCodePoint = 0x10FFFF;

    private readonly uint startCodePoint;
    private readonly ushort[] glyphIds;

    public TrimmedSubTable(PlatformIDs platform, ushort encoding, ushort format, uint startCodePoint, ushort[] glyphIds)
        : base(platform, encoding, format)
    {
        this.startCodePoint = startCodePoint;
        this.glyphIds = glyphIds;
    }

    public override bool TryGetGlyphId(CodePoint codePoint, out ushort glyphId)
    {
        uint index = (uint)codePoint.Value - this.startCodePoint;
        if (index >= (uint)this.glyphIds.Length)
        {
            glyphId = 0;
            return false;
        }

        glyphId = this.glyphIds[index];
        return true;
    }

    public override IEnumerable<int> GetAvailableCodePoints(int glyphCount)
        => Enumerable.Range(0, this.glyphIds.Length).Where(i => this.glyphIds[i] != 0).Select(i => (int)this.startCodePoint + i);

    /// <summary>
    /// Reads the subtable for each of its encodings.
    /// </summary>
    /// <param name="encodings">The encoding records that point at the subtable.</param>
    /// <param name="reader">The reader of the cmap table, after the format of the subtable.</param>
    /// <param name="offset">The offset of the subtable from the start of the cmap table.</param>
    /// <param name="wide">Whether the subtable is of format 10, with 32-bit fields, rather than of format 6.</param>
    /// <returns>The subtables, or <see langword="null"/> when the glyph ID array does not fit within the cmap table.</returns>
    public static TrimmedSubTable[]? Load(IEnumerable<EncodingRecord> encodings, BigEndianBinaryReader reader, long offset, bool wide)
    {
        // Format 6:                          | Format 10:
        // uint16 format                      | uint16 format, uint16 reserved
        // uint16 length                      | uint32 length
        // uint16 language                    | uint32 language
        // uint16 firstCode                   | uint32 startCharCode
        // uint16 entryCount                  | uint32 numChars
        // uint16 glyphIdArray[entryCount]    | uint16 glyphIdArray[numChars]
        // The format has already been read.
        int headerSize = wide ? 20 : 10;
        if (!reader.IsWithinTable(offset, headerSize))
        {
            return null;
        }

        uint startCodePoint;
        uint count;
        if (wide)
        {
            reader.ReadUInt16();
            reader.ReadUInt32();
            reader.ReadUInt32();
            startCodePoint = reader.ReadUInt32();
            count = reader.ReadUInt32();
        }
        else
        {
            reader.ReadUInt16();
            reader.ReadUInt16();
            startCodePoint = reader.ReadUInt16();
            count = reader.ReadUInt16();
        }

        if (!reader.IsWithinTable(offset + headerSize, 2L * count))
        {
            return null;
        }

        // No code point past U+10FFFF is looked up.
        count = startCodePoint > LastCodePoint ? 0 : Math.Min(count, LastCodePoint + 1 - startCodePoint);
        ushort[] glyphIds = reader.ReadUInt16Array((int)count);
        ushort format = (ushort)(wide ? 10 : 6);
        return encodings.Select(e => new TrimmedSubTable(e.PlatformID, e.EncodingID, format, startCodePoint, glyphIds)).ToArray();
    }
}
