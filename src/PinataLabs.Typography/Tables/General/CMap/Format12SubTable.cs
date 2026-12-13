// Copyright (c) Six Labors.
// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System;
using System.Collections.Generic;
using System.Linq;
using PinataLabs.Typography.Unicode;
using PinataLabs.Typography.WellKnownIds;

namespace PinataLabs.Typography.Tables.General.CMap;

/// <summary>
/// A subtable of format 12, which maps each range of code points to a range of glyphs, or of format 13, which has the
/// same layout and maps each range of code points to one glyph, as a last resort font does.
/// </summary>
internal sealed class Format12SubTable : CMapSubTable
{
    private const int HeaderSize = 16;
    private const int GroupSize = 12;
    private const uint LastCodePoint = 0x10FFFF;

    private readonly bool manyToOne;

    public Format12SubTable(uint language, PlatformIDs platform, ushort encoding, SequentialMapGroup[] groups, bool manyToOne = false)
        : base(platform, encoding, (ushort)(manyToOne ? 13 : 12))
    {
        this.Language = language;
        this.SequentialMapGroups = groups;
        this.manyToOne = manyToOne;
    }

    public SequentialMapGroup[] SequentialMapGroups { get; }

    public uint Language { get; }

    public override bool TryGetGlyphId(CodePoint codePoint, out ushort glyphId)
    {
        int charAsInt = codePoint.Value;

        for (int i = 0; i < this.SequentialMapGroups.Length; i++)
        {
            ref SequentialMapGroup seg = ref this.SequentialMapGroups[i];

            if (charAsInt >= seg.StartCodePoint && charAsInt <= seg.EndCodePoint)
            {
                glyphId = (ushort)(this.manyToOne ? seg.StartGlyphId : charAsInt - seg.StartCodePoint + seg.StartGlyphId);
                return true;
            }
        }

        glyphId = 0;
        return false;
    }

    // As HarfBuzz's collect_unicodes, which looks no code point up and works in unsigned 32-bit arithmetic. Its cut by the
    // glyph count keeps one code point whose glyph is the glyph count, and a group whose start is after its end wraps in
    // the cut and lists from its start.
    public override IEnumerable<int> GetAvailableCodePoints(int glyphCount)
    {
        uint count = (uint)glyphCount;
        List<(uint Start, uint End)> ranges = new(this.SequentialMapGroups.Length);
        foreach (SequentialMapGroup group in this.SequentialMapGroups)
        {
            uint start = group.StartCodePoint;
            uint end = Math.Min(group.EndCodePoint, LastCodePoint);
            uint glyph = group.StartGlyphId;
            if (glyph == 0)
            {
                uint glyphOfEnd = this.manyToOne || group.StartCodePoint > group.EndCodePoint ? 0 : unchecked(end - start);
                if (glyphOfEnd == 0)
                {
                    continue;
                }

                start++;
                glyph++;
            }

            if (glyph >= count)
            {
                continue;
            }

            if (unchecked(glyph + end - start) >= count)
            {
                end = unchecked(start + count - glyph);
            }

            end = Math.Min(end, LastCodePoint);
            if (start <= end)
            {
                ranges.Add((start, end));
            }
        }

        ranges.Sort((a, b) => a.Start.CompareTo(b.Start));
        long next = 0;
        foreach ((uint start, uint end) in ranges)
        {
            for (long code = Math.Max(start, next); code <= end; code++)
            {
                yield return (int)code;
            }

            next = Math.Max(next, end + 1L);
        }
    }

    /// <summary>
    /// Reads the subtable for each of its encodings.
    /// </summary>
    /// <param name="encodings">The encoding records that point at the subtable.</param>
    /// <param name="reader">The reader of the cmap table, after the format of the subtable.</param>
    /// <param name="offset">The offset of the subtable from the start of the cmap table.</param>
    /// <param name="manyToOne">Whether the subtable is of format 13 rather than of format 12.</param>
    /// <returns>The subtables, or <see langword="null"/> when the groups do not fit within the cmap table.</returns>
    public static Format12SubTable[]? Load(IEnumerable<EncodingRecord> encodings, BigEndianBinaryReader reader, long offset, bool manyToOne)
    {
        // 'cmap' Subtable Format 4:
        // Type               | Name              | Description
        // -------------------|-------------------|------------------------------------------------------------------------
        // uint16             | format            | Subtable format; set to 12.
        // uint16             | reserved          | Reserved; set to 0
        // uint32             | length            | Byte length of this subtable(including the header)
        // uint32             | language          | For requirements on use of the language field, see “Use of the language field in 'cmap' subtables” in this document.
        // uint32             | numGroups         | Number of groupings which follow
        // SequentialMapGroup | groups[numGroups] | Array of SequentialMapGroup records.
        if (!reader.IsWithinTable(offset, HeaderSize))
        {
            return null;
        }

        // format has already been read by this point skip it
        reader.ReadUInt16();
        reader.ReadUInt32();
        uint language = reader.ReadUInt32();
        uint numGroups = reader.ReadUInt32();
        if (!reader.IsWithinTable(offset + HeaderSize, (long)numGroups * GroupSize))
        {
            return null;
        }

        var groups = new SequentialMapGroup[numGroups];
        for (var i = 0; i < numGroups; i++)
        {
            groups[i] = SequentialMapGroup.Load(reader);
        }

        return encodings.Select(e => new Format12SubTable(language, e.PlatformID, e.EncodingID, groups, manyToOne)).ToArray();
    }

    internal readonly struct SequentialMapGroup
    {
        public readonly uint StartCodePoint;
        public readonly uint EndCodePoint;
        public readonly uint StartGlyphId;

        public SequentialMapGroup(uint startCodePoint, uint endCodePoint, uint startGlyph)
        {
            this.StartCodePoint = startCodePoint;
            this.EndCodePoint = endCodePoint;
            this.StartGlyphId = startGlyph;
        }

        public static SequentialMapGroup Load(BigEndianBinaryReader reader)
        {
            var startCodePoint = reader.ReadUInt32();
            var endCodePoint = reader.ReadUInt32();
            var startGlyph = reader.ReadUInt32();
            return new SequentialMapGroup(startCodePoint, endCodePoint, startGlyph);
        }
    }
}
