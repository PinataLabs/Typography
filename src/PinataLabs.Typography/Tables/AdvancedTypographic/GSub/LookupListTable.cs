// Copyright (c) Six Labors.
// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System;
using System.IO;

namespace PinataLabs.Typography.Tables.AdvancedTypographic.GSub;

/// <summary>
/// The headers of the GSUB and GPOS tables contain offsets to Lookup List tables (LookupList) for
/// glyph substitution (GSUB table) and glyph positioning (GPOS table). The LookupList table contains
/// an array of offsets to Lookup tables (lookupOffsets).
/// <see href="https://docs.microsoft.com/en-us/typography/opentype/spec/chapter2#lookup-list-table"/>
/// </summary>
internal sealed class LookupListTable
{
    private LookupListTable(ushort lookupCount, LookupTable[] lookupTables)
    {
        this.LookupCount = lookupCount;
        this.LookupTables = lookupTables;
    }

    public ushort LookupCount { get; }

    public LookupTable[] LookupTables { get; }

    /// <summary>
    /// Creates the list of a table that has no lookup.
    /// </summary>
    /// <returns>The empty list.</returns>
    public static LookupListTable CreateEmpty() => new(0, []);

    public static LookupListTable Load(BigEndianBinaryReader reader, long offset)
    {
        // +----------+----------------------------+---------------------------------------------------------------+
        // | Type     | Name                       | Description                                                   |
        // +==========+============================+===============================================================+
        // | uint16   | lookupCount                | Number of lookups in this table                               |
        // +----------+----------------------------+---------------------------------------------------------------+
        // | Offset16 | lookupOffsets[lookupCount] | Array of offsets to Lookup tables, from beginning             |
        // |          |                            | of LookupList — zero based (first lookup is Lookup index = 0) |
        // +----------+----------------------------+---------------------------------------------------------------+
        reader.Seek(offset, SeekOrigin.Begin);

        ushort lookupCount = reader.ReadUInt16();
        using Buffer<ushort> lookupOffsetsBuffer = new(lookupCount);
        Span<ushort> lookupOffsets = lookupOffsetsBuffer.GetSpan();
        reader.ReadUInt16Array(lookupOffsets);

        var lookupTables = new LookupTable[lookupCount];

        for (int i = 0; i < lookupTables.Length; i++)
        {
            lookupTables[i] = LookupTable.Load(reader, offset + lookupOffsets[i]);
        }

        return new LookupListTable(lookupCount, lookupTables);
    }
}

/// <summary>
/// A Lookup table (Lookup) defines the specific conditions, type, and results of a substitution
/// or positioning action that is used to implement a feature. For example, a substitution
/// operation requires a list of target glyph indices to be replaced, a list of replacement glyph
/// indices, and a description of the type of substitution action.
/// <see href="https://docs.microsoft.com/en-us/typography/opentype/spec/chapter2#lookup-table"/>
/// </summary>
internal sealed class LookupTable
{
    private readonly GlyphSetDigest[] subTableDigests;
    private readonly GlyphSetDigest digest;

    private LookupTable(
        ushort lookupType,
        LookupFlags lookupFlags,
        LookupSubTable[] lookupSubTables)
    {
        this.LookupType = lookupType;
        this.LookupFlags = lookupFlags;
        this.LookupSubTables = lookupSubTables;
        this.subTableDigests = new GlyphSetDigest[lookupSubTables.Length];
        for (int i = 0; i < lookupSubTables.Length; i++)
        {
            lookupSubTables[i].Coverage.AddTo(ref this.subTableDigests[i]);
            this.digest.Add(this.subTableDigests[i]);
        }
    }

    public ushort LookupType { get; }

    public LookupFlags LookupFlags { get; }

    public LookupSubTable[] LookupSubTables { get; }

    /// <summary>
    /// Gets the digest of the glyphs that the lookup can apply to.
    /// </summary>
    public ref readonly GlyphSetDigest Digest => ref this.digest;

    /// <summary>
    /// Gets a value indicating whether this is a reverse chaining lookup, which is applied from the end of the
    /// glyphs to the start. An extension lookup has the type of its subtables.
    /// </summary>
    public bool IsReverse => this.LookupSubTables is [LookupType8Format1SubTable, ..];

    public static LookupTable Load(BigEndianBinaryReader reader, long offset)
    {
        // +----------+--------------------------------+-------------------------------------------------------------+
        // | Type     | Name                           | Description                                                 |
        // +==========+================================+=============================================================+
        // | uint16   | lookupType                     | Different enumerations for GSUB and GPOS                    |
        // +----------+--------------------------------+-------------------------------------------------------------+
        // | uint16   | lookupFlag                     | Lookup qualifiers                                           |
        // +----------+--------------------------------+-------------------------------------------------------------+
        // | uint16   | subTableCount                  | Number of subtables for this lookup                         |
        // +----------+--------------------------------+-------------------------------------------------------------+
        // | Offset16 | subtableOffsets[subTableCount] | Array of offsets to lookup subtables, from beginning of     |
        // |          |                                | Lookup table                                                |
        // +----------+--------------------------------+-------------------------------------------------------------+
        // | uint16   | markFilteringSet               | Index (base 0) into GDEF mark glyph sets structure.         |
        // |          |                                | This field is only present if the USE\_MARK\_FILTERING\_SET |
        // |          |                                | lookup flag is set.                                         |
        // +----------+--------------------------------+-------------------------------------------------------------+
        reader.Seek(offset, SeekOrigin.Begin);

        ushort lookupType = reader.ReadUInt16();
        LookupFlags lookupFlags = (LookupFlags)reader.ReadUInt16();
        ushort subTableCount = reader.ReadUInt16();

        using Buffer<ushort> subTableOffsetsBuffer = new(subTableCount);
        Span<ushort> subTableOffsets = subTableOffsetsBuffer.GetSpan();
        reader.ReadUInt16Array(subTableOffsets);

        // The fifth bit indicates the presence of a MarkFilteringSet field in the Lookup table.
        // The subtables get it with the flags.
        if ((lookupFlags & LookupFlags.UseMarkFilteringSet) != 0)
        {
            lookupFlags |= (LookupFlags)((uint)reader.ReadUInt16() << 16);
        }

        var lookupSubTables = new LookupSubTable[subTableCount];

        for (int i = 0; i < lookupSubTables.Length; i++)
        {
            lookupSubTables[i] = LoadLookupSubTable(lookupType, lookupFlags, reader, offset + subTableOffsets[i]);
        }

        return new LookupTable(lookupType, lookupFlags, lookupSubTables);
    }

    /// <summary>
    /// Applies the first subtable that applies at the glyph.
    /// </summary>
    /// <param name="fontMetrics">The font.</param>
    /// <param name="table">The table of the lookup.</param>
    /// <param name="collection">The glyphs.</param>
    /// <param name="features">The features of the lookup.</param>
    /// <param name="index">The index of the glyph.</param>
    /// <param name="count">The number of glyphs from the glyph to the end of the glyphs that the lookup applies to.</param>
    /// <param name="next">
    /// The index of the glyph that the lookup goes on at, which the subtable that applied gives, as in HarfBuzz. When no
    /// subtable applies, it is the glyph after this one.
    /// </param>
    /// <returns><see langword="true"/> when a subtable applied.</returns>
    public bool TrySubstitution(
        FontMetrics fontMetrics,
        GSubTable table,
        GlyphSubstitutionCollection collection,
        LookupFeatures features,
        int index,
        int count,
        out int next)
    {
        ushort glyphId = collection[index].GlyphId;
        for (int i = 0; i < this.LookupSubTables.Length; i++)
        {
            if (this.subTableDigests[i].MayContain(glyphId)
                && this.LookupSubTables[i].TrySubstitution(fontMetrics, table, collection, features, index, count, out next))
            {
                // A lookup is finished for a glyph after the client locates the target
                // glyph or glyph context and performs a substitution, if specified.
                return true;
            }
        }

        next = index + 1;
        return false;
    }

    private static LookupSubTable LoadLookupSubTable(ushort lookupType, LookupFlags lookupFlags, BigEndianBinaryReader reader, long offset)
        => lookupType switch
        {
            1 => LookupType1SubTable.Load(reader, offset, lookupFlags),
            2 => LookupType2SubTable.Load(reader, offset, lookupFlags),
            3 => LookupType3SubTable.Load(reader, offset, lookupFlags),
            4 => LookupType4SubTable.Load(reader, offset, lookupFlags),
            5 => LookupType5SubTable.Load(reader, offset, lookupFlags),
            6 => LookupType6SubTable.Load(reader, offset, lookupFlags),
            7 => LookupType7SubTable.Load(reader, offset, lookupFlags, LoadLookupSubTable),
            8 => LookupType8SubTable.Load(reader, offset, lookupFlags),
            _ => new NotImplementedSubTable(),
        };
}

internal abstract class LookupSubTable
{
    protected LookupSubTable(LookupFlags lookupFlags) => this.LookupFlags = lookupFlags;

    public LookupFlags LookupFlags { get; }

    /// <summary>
    /// Gets the glyphs that the subtable can apply to. On any other glyph it does nothing.
    /// </summary>
    public abstract CoverageTable Coverage { get; }

    /// <summary>
    /// Applies the subtable at the glyph, when it applies there.
    /// </summary>
    /// <param name="fontMetrics">The font.</param>
    /// <param name="table">The table of the lookup.</param>
    /// <param name="collection">The glyphs.</param>
    /// <param name="features">The features of the lookup.</param>
    /// <param name="index">The index of the glyph.</param>
    /// <param name="count">The number of glyphs from the glyph to the end of the glyphs that the lookup applies to.</param>
    /// <param name="next">
    /// The index of the glyph that the lookup goes on at, as HarfBuzz sets buffer->idx: when the subtable applied, the
    /// glyph after the glyphs that it consumed, and otherwise the glyph after this one.
    /// </param>
    /// <returns><see langword="true"/> when the subtable applied.</returns>
    public abstract bool TrySubstitution(
        FontMetrics fontMetrics,
        GSubTable table,
        GlyphSubstitutionCollection collection,
        LookupFeatures features,
        int index,
        int count,
        out int next);
}
