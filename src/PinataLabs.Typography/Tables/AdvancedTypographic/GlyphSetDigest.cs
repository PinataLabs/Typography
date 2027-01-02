// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

namespace PinataLabs.Typography.Tables.AdvancedTypographic;

/// <summary>
/// A small summary of a set of glyph ids that tells quickly when a glyph is not in the set, or when two sets share no
/// glyph. It can take a glyph for one of the set that is not, but never the other way round, so a lookup that it rules
/// out does not apply. HarfBuzz keeps a digest of each lookup and of the buffer for the same purpose.
/// </summary>
/// <remarks>
/// Each mask has a bit for 64 groups of glyph ids. The masks group the ids by other bits of the id, so an id that shares a
/// group with the set in one mask is likely to be ruled out by another.
/// </remarks>
internal struct GlyphSetDigest
{
    private const int MiddleShift = 4;
    private const int HighShift = 9;

    private ulong low;
    private ulong middle;
    private ulong high;

    /// <summary>
    /// Adds a glyph to the set.
    /// </summary>
    /// <param name="glyphId">The glyph id.</param>
    public void Add(ushort glyphId)
    {
        this.low |= 1UL << glyphId;
        this.middle |= 1UL << (glyphId >> MiddleShift);
        this.high |= 1UL << (glyphId >> HighShift);
    }

    /// <summary>
    /// Adds the glyphs of a range to the set. A range whose last glyph is before its first has none.
    /// </summary>
    /// <param name="first">The first glyph id.</param>
    /// <param name="last">The last glyph id.</param>
    public void AddRange(ushort first, ushort last)
    {
        if (first > last)
        {
            return;
        }

        this.low |= GetMask(first, last);
        this.middle |= GetMask(first >> MiddleShift, last >> MiddleShift);
        this.high |= GetMask(first >> HighShift, last >> HighShift);
    }

    /// <summary>
    /// Adds the glyphs of another set to the set.
    /// </summary>
    /// <param name="other">The other set.</param>
    public void Add(in GlyphSetDigest other)
    {
        this.low |= other.low;
        this.middle |= other.middle;
        this.high |= other.high;
    }

    /// <summary>
    /// Gets a value indicating whether the set can have the glyph.
    /// </summary>
    /// <param name="glyphId">The glyph id.</param>
    /// <returns><see langword="false"/> if the set does not have the glyph.</returns>
    public readonly bool MayContain(ushort glyphId)
        => ((this.low >> glyphId) & (this.middle >> (glyphId >> MiddleShift)) & (this.high >> (glyphId >> HighShift)) & 1) != 0;

    /// <summary>
    /// Gets a value indicating whether the two sets can share a glyph.
    /// </summary>
    /// <param name="other">The other set.</param>
    /// <returns><see langword="false"/> if the sets share no glyph.</returns>
    public readonly bool MayIntersect(in GlyphSetDigest other)
        => (this.low & other.low) != 0 && (this.middle & other.middle) != 0 && (this.high & other.high) != 0;

    // The shifts take the low six bits of the group, so a range can wrap past the last bit.
    private static ulong GetMask(int first, int last)
    {
        if (last - first >= 63)
        {
            return ulong.MaxValue;
        }

        ulong start = 1UL << first;
        ulong end = 1UL << last;
        return end + (end - start) + (end < start ? ulong.MaxValue : 0);
    }
}
