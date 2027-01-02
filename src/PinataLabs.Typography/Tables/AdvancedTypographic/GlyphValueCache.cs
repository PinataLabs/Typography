// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

namespace PinataLabs.Typography.Tables.AdvancedTypographic;

/// <summary>
/// The values that a coverage or class definition table found for recent glyphs, so that it does not search again. Each
/// glyph has one place, which it shares with the glyphs that have the same low bits. Threads can share the cache without
/// a lock, because an entry is one integer that holds both the glyph and its value.
/// </summary>
internal struct GlyphValueCache
{
    /// <summary>
    /// The number of records from which a table uses a cache.
    /// </summary>
    public const int MinRecords = 8;

    private const int IndexBits = 7;
    private const int Size = 1 << IndexBits;

    // A range can start at coverage index 65535 and add up to 65535 more.
    private const int ValueBits = 17;
    private const int ValueMask = (1 << ValueBits) - 1;

    // Set in every entry that holds a glyph, so that glyph 0 differs from an empty entry.
    private const int Used = 1 << (16 - IndexBits);

    private int[]? entries;

    /// <summary>
    /// Gets the value of a glyph.
    /// </summary>
    /// <param name="glyphId">The glyph id.</param>
    /// <param name="value">The value, if the cache has it.</param>
    /// <returns><see langword="true"/> if the cache has the value.</returns>
    public readonly bool TryGet(ushort glyphId, out int value)
    {
        int[]? entries = this.entries;
        int entry = entries is null ? 0 : entries[glyphId & (Size - 1)];
        value = (entry & ValueMask) - 1;
        return entry >> ValueBits == KeyOf(glyphId);
    }

    /// <summary>
    /// Keeps the value of a glyph, in place of that of another glyph with the same low bits. It does not keep a value that
    /// does not fit in an entry, which only a coverage table with repeated glyphs can have.
    /// </summary>
    /// <param name="glyphId">The glyph id.</param>
    /// <param name="value">The value, which is -1 or more.</param>
    public void Set(ushort glyphId, int value)
    {
        if (value < ValueMask)
        {
            (this.entries ??= new int[Size])[glyphId & (Size - 1)] = (KeyOf(glyphId) << ValueBits) | (value + 1);
        }
    }

    private static int KeyOf(ushort glyphId) => (glyphId >> IndexBits) | Used;
}
