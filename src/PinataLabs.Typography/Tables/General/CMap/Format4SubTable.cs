// Copyright (c) Six Labors.
// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System;
using System.Collections.Generic;
using System.Linq;
using PinataLabs.Typography.Unicode;
using PinataLabs.Typography.WellKnownIds;

namespace PinataLabs.Typography.Tables.General.CMap;

internal sealed class Format4SubTable : CMapSubTable
{
    private const int HeaderSize = 14;

    public Format4SubTable(ushort language, PlatformIDs platform, ushort encoding, Segment[] segments, ushort[] glyphIds)
        : base(platform, encoding, 4)
    {
        this.Language = language;
        this.Segments = segments;
        this.GlyphIds = glyphIds;
    }

    public Segment[] Segments { get; }

    public ushort[] GlyphIds { get; }

    public ushort Language { get; }

    public override bool TryGetGlyphId(CodePoint codePoint, out ushort glyphId)
    {
        glyphId = 0;
        int code = codePoint.Value;

        // As in HarfBuzz, the segments are neither sorted nor checked, so the end is compared before the start.
        int i = BinarySearch(this.Segments, code, static (s, key) => key > s.End ? 1 : key < s.Start ? -1 : 0);
        if (i < 0)
        {
            return false;
        }

        Segment seg = this.Segments[i];
        int glyph;
        if (seg.Offset == 0)
        {
            glyph = code + seg.Delta;
        }
        else
        {
            // HarfBuzz computes the index in unsigned arithmetic, so a negative index wraps past the end of the array.
            uint index = (uint)(seg.Offset / 2) + (uint)(code - seg.Start) + (uint)i - (uint)this.Segments.Length;
            if (index >= (uint)this.GlyphIds.Length || this.GlyphIds[index] == 0)
            {
                return false;
            }

            glyph = this.GlyphIds[index] + seg.Delta;
        }

        glyphId = (ushort)glyph;
        return glyphId != 0;
    }

    // As HarfBuzz's collect_unicodes, which looks no code point up: it can list a code point that has no glyph, such as
    // one that a binary search does not reach, and leave out one that has, which a later segment removed.
    public override IEnumerable<int> GetAvailableCodePoints(int glyphCount)
    {
        int count = this.Segments.Length;
        if (count > 0 && this.Segments[count - 1].Start == 0xFFFF)
        {
            count--;
        }

        bool[] listed = new bool[ushort.MaxValue + 1];
        for (int i = 0; i < count; i++)
        {
            Segment seg = this.Segments[i];
            for (int code = seg.Start; code <= seg.End; code++)
            {
                listed[code] = true;
            }

            for (int code = seg.Start; code <= seg.End; code++)
            {
                if (seg.Offset == 0)
                {
                    if (((code + seg.Delta) & 0xFFFF) == 0)
                    {
                        listed[code] = false;
                    }

                    continue;
                }

                uint index = (uint)(seg.Offset / 2) + (uint)(code - seg.Start) + (uint)i - (uint)this.Segments.Length;
                if (index >= (uint)this.GlyphIds.Length)
                {
                    listed.AsSpan(code, seg.End - code + 1).Clear();
                    break;
                }

                if (this.GlyphIds[index] == 0)
                {
                    listed[code] = false;
                }
            }
        }

        for (int code = 0; code < listed.Length; code++)
        {
            if (listed[code])
            {
                yield return code;
            }
        }
    }

    /// <summary>
    /// Reads the subtable for each of its encodings.
    /// </summary>
    /// <param name="encodings">The encoding records that point at the subtable.</param>
    /// <param name="reader">The reader of the cmap table, after the format of the subtable.</param>
    /// <param name="offset">The offset of the subtable from the start of the cmap table.</param>
    /// <returns>The subtables, or <see langword="null"/> when the segment arrays do not fit within the cmap table.</returns>
    public static Format4SubTable[]? Load(IEnumerable<EncodingRecord> encodings, BigEndianBinaryReader reader, long offset)
    {
        // 'cmap' Subtable Format 4:
        // Type   | Name                       | Description
        // -------|----------------------------|------------------------------------------------------------------------
        // uint16 | format                     | Format number is set to 4.
        // uint16 | length                     | This is the length in bytes of the subtable.
        // uint16 | language                   | Please see “Note on the language field in 'cmap' subtables“ in this document.
        // uint16 | segCountX2                 | 2 x segCount.
        // uint16 | searchRange                | 2 x (2**floor(log2(segCount)))
        // uint16 | entrySelector              | log2(searchRange/2)
        // uint16 | rangeShift                 | 2 x segCount - searchRange
        // uint16 | endCount[segCount]         | End characterCode for each segment, last=0xFFFF.
        // uint16 | reservedPad                | Set to 0.
        // uint16 | startCount[segCount]       | Start character code for each segment.
        // int16  | idDelta[segCount]           | Delta for all character codes in segment.
        // uint16 | idRangeOffset[segCount]    | Offsets into glyphIdArray or 0
        // uint16 | glyphIdArray[ ]            | Glyph index array (arbitrary length)
        if (!reader.IsWithinTable(offset, HeaderSize))
        {
            return null;
        }

        // format has already been read by this point skip it
        reader.ReadUInt16();
        ushort language = reader.ReadUInt16();
        ushort segCountX2 = reader.ReadUInt16();

        // HarfBuzz checks the arrays as 2 + 4 * segCountX2 bytes, so an odd segCountX2 needs 2 bytes more than the arrays
        // of segCountX2 / 2 segments take.
        if (!reader.IsWithinTable(offset, HeaderSize + 2 + (4L * segCountX2)))
        {
            return null;
        }

        reader.ReadUInt16();
        reader.ReadUInt16();
        reader.ReadUInt16();
        int segCount = segCountX2 / 2;

        using Buffer<ushort> endCountBuffer = new(segCount);
        Span<ushort> endCounts = endCountBuffer.GetSpan();
        reader.ReadUInt16Array(endCounts);

        reader.ReadUInt16();

        using Buffer<ushort> startCountsBuffer = new(segCount);
        Span<ushort> startCounts = startCountsBuffer.GetSpan();
        reader.ReadUInt16Array(startCounts);

        using Buffer<short> idDeltaBuffer = new(segCount);
        Span<short> idDelta = idDeltaBuffer.GetSpan();
        reader.ReadInt16Array(idDelta);

        using Buffer<ushort> idRangeOffsetBuffer = new(segCount);
        Span<ushort> idRangeOffset = idRangeOffsetBuffer.GetSpan();
        reader.ReadUInt16Array(idRangeOffset);

        // HarfBuzz does not read the length field: the glyph ID array runs to the end of the cmap table.
        ushort[] glyphIds = reader.ReadUInt16Array((int)((reader.EndOfTable - reader.BaseStream.Position) / 2));

        Segment[] segments = Segment.Create(endCounts, startCounts, idDelta, idRangeOffset);
        return encodings.Select(e => new Format4SubTable(language, e.PlatformID, e.EncodingID, segments, glyphIds)).ToArray();
    }

    internal readonly struct Segment
    {
        public Segment(ushort end, ushort start, short delta, ushort offset)
        {
            this.End = end;
            this.Start = start;
            this.Delta = delta;
            this.Offset = offset;
        }

        public short Delta { get; }

        public ushort End { get; }

        public ushort Offset { get; }

        public ushort Start { get; }

        public static Segment[] Create(ReadOnlySpan<ushort> endCounts, ReadOnlySpan<ushort> startCode, ReadOnlySpan<short> idDelta, ReadOnlySpan<ushort> idRangeOffset)
        {
            int count = endCounts.Length;
            var segments = new Segment[count];
            for (int i = 0; i < count; i++)
            {
                ushort start = startCode[i];
                ushort end = endCounts[i];
                short delta = idDelta[i];
                ushort offset = idRangeOffset[i];
                segments[i] = new Segment(end, start, delta, offset);
            }

            return segments;
        }
    }
}
