// Copyright (c) Six Labors.
// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System;
using System.Linq;
using PinataLabs.Typography.Tables.Variations;

namespace PinataLabs.Typography.Tables.General.Colr;

/// <summary>
/// The 'COLR' table: the color layers of version 0, and for version 1 the paint graphs of glyphs.
/// https://learn.microsoft.com/typography/opentype/spec/colr
/// </summary>
/// <remarks>
/// The version 0 records are decoded. Version 1 is borrowed: the table keeps the bytes and reads the lists, and the
/// paints during <see cref="ColrPaintTraversal"/>, where it is used. A table that has no version 1 list keeps no bytes. A
/// version 1 header that is truncated makes the table ignore the version 1 data and keep the version 0 records. A list that
/// does not fit in the table is a list that the table lacks, and the other lists stay. The <c>ItemVariationStore</c> and the
/// <c>DeltaSetIndexMap</c> give the deltas of the <c>Var</c> paints and of the clip boxes of format 2. A store that is
/// missing or malformed leaves the table with no deltas, so that its paints are those of the default instance. A map that is
/// malformed is dropped alone, as HarfBuzz neuters the offset, and the indexes of the paints then go to the store directly.
/// </remarks>
internal sealed class ColrTable : Table
{
    internal const string TableName = "COLR";

    // uint16 version, uint16 numBaseGlyphRecords, Offset32 baseGlyphRecordsOffset, Offset32 layerRecordsOffset, uint16 numLayerRecords.
    private const int HeaderSize = 14;

    // The version 0 header, then Offset32 for the BaseGlyphList, LayerList, ClipList, DeltaSetIndexMap and ItemVariationStore.
    private const int Version1HeaderSize = 34;

    private const int BaseGlyphRecordSize = 6;
    private const int LayerRecordSize = 4;

    // BaseGlyphList: uint32 count, then records of uint16 glyphID and Offset32 paintOffset.
    private const int BaseGlyphPaintRecordSize = 6;

    // LayerList: uint32 count, then Offset32 for each paint.
    private const int LayerListEntrySize = 4;

    // ClipList: uint8 format, uint32 count, then records of uint16 startGlyphID, uint16 endGlyphID and Offset24 clipBoxOffset.
    private const int ClipListHeaderSize = 5;
    private const int ClipRecordSize = 7;
    private const int ClipBoxFormat1Size = 9;
    private const int ClipBoxFormat2Size = 13;

    private readonly ReadOnlyMemory<byte> data;
    private readonly BaseGlyphRecord[] glyphRecords;
    private readonly LayerRecord[] layers;

    // The offsets of the version 1 lists, which are 0 for a list that the table lacks, and the counts of their entries.
    private readonly int baseGlyphListOffset;
    private readonly int baseGlyphPaintCount;
    private readonly int layerListOffset;
    private readonly int layerCount;
    private readonly int clipListOffset;
    private readonly int clipCount;

    // The deltas of the Var paints, which are absent when the table has no usable store, and the map of their indexes.
    private readonly ItemVariationStore variationStore;
    private readonly DeltaSetIndexMap? variationMap;
    private readonly bool hasVariations;

    private ColrTable(ReadOnlyMemory<byte> data, BaseGlyphRecord[] glyphRecords, LayerRecord[] layers, in Version1Lists lists)
    {
        // The bytes are only for the version 1 lists and paints, so a table without them lets the bytes go.
        this.data = lists.HasEntries ? data : default;
        this.glyphRecords = glyphRecords;
        this.layers = layers;
        this.baseGlyphListOffset = lists.BaseGlyphListOffset;
        this.baseGlyphPaintCount = lists.BaseGlyphPaintCount;
        this.layerListOffset = lists.LayerListOffset;
        this.layerCount = lists.LayerCount;
        this.clipListOffset = lists.ClipListOffset;
        this.clipCount = lists.ClipCount;
        this.variationStore = lists.Store;
        this.variationMap = lists.Map;
        this.hasVariations = lists.HasVariations;
    }

    /// <summary>
    /// Gets the bytes of the table, which hold the paints. They are empty when the table has no version 1 list.
    /// </summary>
    internal ReadOnlyMemory<byte> Data => this.data;

    /// <summary>
    /// Gets the number of paints in the version 1 <c>LayerList</c>.
    /// </summary>
    internal int LayerPaintCount => this.layerCount;

    /// <summary>
    /// Gets the number of glyphs that have a paint in the version 1 <c>BaseGlyphList</c>.
    /// </summary>
    internal int BaseGlyphPaintCount => this.baseGlyphPaintCount;

    /// <summary>
    /// Gets a value indicating whether the table has deltas for the <c>Var</c> paints and the clip boxes of format 2.
    /// </summary>
    internal bool HasVariations => this.hasVariations;

    /// <summary>
    /// Gets the number of axes that the regions of the <c>ItemVariationStore</c> have coordinates for, which is 0 without a store.
    /// </summary>
    internal int VariationAxisCount => this.hasVariations ? this.variationStore.AxisCount : 0;

    /// <summary>
    /// Loads the table.
    /// </summary>
    /// <param name="fontReader">The font reader.</param>
    /// <returns>The table, or <see langword="null"/> when the font has none or its header is truncated.</returns>
    public static ColrTable? Load(FontReader fontReader)
    {
        byte[]? bytes = fontReader.TryReadTableBytes(TableName);
        return bytes is null ? null : Parse(bytes);
    }

    /// <summary>
    /// Reads a table.
    /// </summary>
    /// <param name="data">The bytes of the table, which the table borrows.</param>
    /// <returns>The table, or <see langword="null"/> when its header is truncated.</returns>
    public static ColrTable? Parse(ReadOnlyMemory<byte> data)
    {
        ReadOnlySpan<byte> span = data.Span;
        if (span.Length < HeaderSize)
        {
            return null;
        }

        ushort version = ColrBytes.UInt16(span, 0);
        BaseGlyphRecord[] glyphs = ReadBaseGlyphRecords(span);
        LayerRecord[] layers = ReadLayerRecords(span);
        Version1Lists lists = version == 1 ? ReadVersion1Lists(data) : default;
        return new ColrTable(data, glyphs, layers, lists);
    }

    /// <summary>
    /// Computes the region scalars of the table for the coordinates of an instance, which give the deltas of the paints.
    /// </summary>
    /// <param name="coordinates">The normalised F2Dot14 coordinates of the instance, in <c>fvar</c> order.</param>
    /// <returns>The deltas at these coordinates, which are all 0 for a table without a store.</returns>
    internal ColrVariation CreateVariation(ReadOnlySpan<short> coordinates)
        => this.hasVariations ? new ColrVariation(this.variationStore.CreateScalars(coordinates), this.variationMap) : default;

    /// <summary>
    /// Gets the version 0 layers of a glyph.
    /// </summary>
    /// <param name="glyph">The base glyph.</param>
    /// <returns>The layers from bottom to top, or none when the glyph has no record or its record names layers that the table lacks.</returns>
    internal Span<LayerRecord> GetLayers(ushort glyph)
    {
        int low = 0;
        int high = this.glyphRecords.Length - 1;
        while (low <= high)
        {
            int middle = low + ((high - low) >> 1);
            BaseGlyphRecord record = this.glyphRecords[middle];
            if (record.GlyphId == glyph)
            {
                // The first of the records for one glyph is the one that a scan of the table finds.
                while (middle > 0 && this.glyphRecords[middle - 1].GlyphId == glyph)
                {
                    middle--;
                }

                record = this.glyphRecords[middle];
                return record.FirstLayerIndex + record.LayerCount <= this.layers.Length
                    ? this.layers.AsSpan(record.FirstLayerIndex, record.LayerCount)
                    : [];
            }

            if (record.GlyphId < glyph)
            {
                low = middle + 1;
            }
            else
            {
                high = middle - 1;
            }
        }

        return [];
    }

    /// <summary>
    /// Finds the root paint of a glyph in the version 1 <c>BaseGlyphList</c>.
    /// </summary>
    /// <param name="glyph">The base glyph.</param>
    /// <param name="paintOffset">The offset of the paint in the table.</param>
    /// <returns><see langword="true"/> if the glyph has a paint that lies in the table.</returns>
    internal bool TryGetBasePaint(ushort glyph, out int paintOffset)
    {
        paintOffset = 0;
        ReadOnlySpan<byte> span = this.data.Span;
        int low = 0;
        int high = this.baseGlyphPaintCount - 1;
        while (low <= high)
        {
            int middle = low + ((high - low) >> 1);
            int record = this.baseGlyphListOffset + 4 + (middle * BaseGlyphPaintRecordSize);
            ushort id = ColrBytes.UInt16(span, record);
            if (id == glyph)
            {
                return TryGetOffset(span, this.baseGlyphListOffset, ColrBytes.UInt32(span, record + 2), out paintOffset);
            }

            if (id < glyph)
            {
                low = middle + 1;
            }
            else
            {
                high = middle - 1;
            }
        }

        return false;
    }

    /// <summary>
    /// Gets a glyph of the version 1 <c>BaseGlyphList</c>, in the order of the list, which is by glyph ID.
    /// </summary>
    /// <param name="index">The index in the list, below <see cref="BaseGlyphPaintCount"/>.</param>
    /// <returns>The base glyph.</returns>
    internal ushort GetBaseGlyphAt(int index)
        => (uint)index < (uint)this.baseGlyphPaintCount
            ? ColrBytes.UInt16(this.data.Span, this.baseGlyphListOffset + 4 + (index * BaseGlyphPaintRecordSize))
            : throw new ArgumentOutOfRangeException(nameof(index));

    /// <summary>
    /// Finds a paint of the version 1 <c>LayerList</c>.
    /// </summary>
    /// <param name="index">The index of the layer in the list.</param>
    /// <param name="paintOffset">The offset of the paint in the table.</param>
    /// <returns><see langword="true"/> if the list has the layer and its paint lies in the table.</returns>
    internal bool TryGetLayerPaint(long index, out int paintOffset)
    {
        paintOffset = 0;
        if ((ulong)index >= (ulong)this.layerCount)
        {
            return false;
        }

        ReadOnlySpan<byte> span = this.data.Span;
        int entry = this.layerListOffset + 4 + ((int)index * LayerListEntrySize);
        return TryGetOffset(span, this.layerListOffset, ColrBytes.UInt32(span, entry), out paintOffset);
    }

    /// <summary>
    /// Finds the clip box of a glyph in the version 1 <c>ClipList</c>.
    /// </summary>
    /// <param name="glyph">The base glyph.</param>
    /// <param name="box">The box in font units.</param>
    /// <param name="variation">The deltas of the instance, which a box of format 2 takes. The default has none.</param>
    /// <returns><see langword="true"/> if a clip record covers the glyph and its box is valid.</returns>
    internal bool TryGetClipBox(ushort glyph, out ColrClipBox box, ColrVariation variation = default)
    {
        box = default;
        ReadOnlySpan<byte> span = this.data.Span;

        // The last record that starts at or before the glyph is the only one that can cover it, as the records are sorted
        // and do not overlap.
        int low = 0;
        int high = this.clipCount - 1;
        int found = -1;
        while (low <= high)
        {
            int middle = low + ((high - low) >> 1);
            int record = this.clipListOffset + ClipListHeaderSize + (middle * ClipRecordSize);
            if (ColrBytes.UInt16(span, record) <= glyph)
            {
                found = record;
                low = middle + 1;
            }
            else
            {
                high = middle - 1;
            }
        }

        if (found < 0 || glyph > ColrBytes.UInt16(span, found + 2))
        {
            return false;
        }

        long position = (long)this.clipListOffset + ColrBytes.Offset24(span, found + 4);
        if (!ColrBytes.Fits(span, position, 1, 1))
        {
            return false;
        }

        int start = (int)position;
        int size = span[start] switch
        {
            1 => ClipBoxFormat1Size,
            2 => ClipBoxFormat2Size,
            _ => 0,
        };

        if (size == 0 || !ColrBytes.Fits(span, start, 1, size))
        {
            return false;
        }

        float xMin = ColrBytes.Int16(span, start + 1);
        float yMin = ColrBytes.Int16(span, start + 3);
        float xMax = ColrBytes.Int16(span, start + 5);
        float yMax = ColrBytes.Int16(span, start + 7);
        if (span[start] == 2)
        {
            // A box that has deltas grows to whole font units, as HarfBuzz 15.0.0 gives it: the minimums round down and the
            // maximums round up, so the box still holds what it held.
            uint varIndexBase = ColrBytes.UInt32(span, start + 9);
            xMin = MathF.Floor(xMin + variation.GetDelta(varIndexBase, 0));
            yMin = MathF.Floor(yMin + variation.GetDelta(varIndexBase, 1));
            xMax = MathF.Ceiling(xMax + variation.GetDelta(varIndexBase, 2));
            yMax = MathF.Ceiling(yMax + variation.GetDelta(varIndexBase, 3));
        }

        // HarfBuzz 15.0.0 pushes a clip rectangle whose minimum is past its maximum as an empty clip, which paints nothing, and
        // its extents keep the negative size. A box has no inverted form here, so the box of no area stands for it.
        box = xMin > xMax || yMin > yMax ? default : new ColrClipBox(xMin, yMin, xMax, yMax);
        return true;
    }

    private static BaseGlyphRecord[] ReadBaseGlyphRecords(ReadOnlySpan<byte> span)
    {
        int count = ColrBytes.UInt16(span, 2);
        uint offset = ColrBytes.UInt32(span, 4);
        if (count == 0 || !ColrBytes.Fits(span, offset, count, BaseGlyphRecordSize))
        {
            return [];
        }

        var records = new BaseGlyphRecord[count];
        for (int i = 0; i < records.Length; i++)
        {
            int position = (int)offset + (i * BaseGlyphRecordSize);
            records[i] = new BaseGlyphRecord(ColrBytes.UInt16(span, position), ColrBytes.UInt16(span, position + 2), ColrBytes.UInt16(span, position + 4));
        }

        // The chapter sorts the records by glyph ID, and the lookup is a binary search. A font that does not sort them is
        // sorted here, and the sort keeps the order of the records for one glyph.
        bool isSorted = true;
        for (int i = 1; i < records.Length && isSorted; i++)
        {
            isSorted = records[i - 1].GlyphId <= records[i].GlyphId;
        }

        return isSorted ? records : [.. records.OrderBy(record => record.GlyphId)];
    }

    private static LayerRecord[] ReadLayerRecords(ReadOnlySpan<byte> span)
    {
        int count = ColrBytes.UInt16(span, 12);
        uint offset = ColrBytes.UInt32(span, 8);
        if (count == 0 || !ColrBytes.Fits(span, offset, count, LayerRecordSize))
        {
            return [];
        }

        var records = new LayerRecord[count];
        for (int i = 0; i < records.Length; i++)
        {
            int position = (int)offset + (i * LayerRecordSize);
            records[i] = new LayerRecord(ColrBytes.UInt16(span, position), ColrBytes.UInt16(span, position + 2));
        }

        return records;
    }

    // Reads each version 1 list on its own. A list that does not fit in the table is a list that the table lacks.
    private static Version1Lists ReadVersion1Lists(ReadOnlyMemory<byte> data)
    {
        ReadOnlySpan<byte> span = data.Span;
        if (span.Length < Version1HeaderSize)
        {
            return default;
        }

        uint baseGlyphList = ColrBytes.UInt32(span, 14);
        uint layerList = ColrBytes.UInt32(span, 18);
        uint clipList = ColrBytes.UInt32(span, 22);
        int baseGlyphPaintCount = 0;
        int layerCount = 0;
        int clipCount = 0;

        if (baseGlyphList != 0)
        {
            TryReadCount(span, baseGlyphList, 0, BaseGlyphPaintRecordSize, out baseGlyphPaintCount);
        }

        if (layerList != 0)
        {
            TryReadCount(span, layerList, 0, LayerListEntrySize, out layerCount);
        }

        // Only format 1 of the ClipList exists. A later format is a list that the table lacks.
        if (clipList != 0 && ColrBytes.Fits(span, clipList, 1, ClipListHeaderSize) && span[(int)clipList] == 1)
        {
            TryReadCount(span, clipList, 1, ClipRecordSize, out clipCount);
        }

        bool hasVariations = TryReadVariations(data, out ItemVariationStore store, out DeltaSetIndexMap? map);
        return new Version1Lists(
            (int)baseGlyphList,
            baseGlyphPaintCount,
            (int)layerList,
            layerCount,
            (int)clipList,
            clipCount,
            store,
            map,
            hasVariations);
    }

    // The map is optional, and the store is what gives the deltas. A store that is malformed leaves no deltas, and a map that is
    // malformed or has no entries is no map, as it is in HVAR.
    private static bool TryReadVariations(ReadOnlyMemory<byte> data, out ItemVariationStore store, out DeltaSetIndexMap? map)
    {
        store = default;
        map = null;
        ReadOnlySpan<byte> span = data.Span;
        uint mapOffset = ColrBytes.UInt32(span, 26);
        uint storeOffset = ColrBytes.UInt32(span, 30);
        if (storeOffset == 0 || storeOffset > int.MaxValue || !ItemVariationStore.TryRead(data, (int)storeOffset, out store))
        {
            return false;
        }

        if (mapOffset == 0)
        {
            return true;
        }

        // HarfBuzz sanitizes an offset on its own and neuters the one that fails, so a malformed map is no map and the index of a
        // paint is the index into the store, while the store stays.
        if (mapOffset <= int.MaxValue && DeltaSetIndexMap.TryRead(data, (int)mapOffset, out DeltaSetIndexMap read) && read.Count != 0)
        {
            map = read;
        }

        return true;
    }

    // Reads the uint32 count at the position in a list and checks that the entries that follow it fit.
    private static bool TryReadCount(ReadOnlySpan<byte> span, uint list, int countPosition, int entrySize, out int count)
    {
        count = 0;
        if (!ColrBytes.Fits(span, list, 1, countPosition + 4))
        {
            return false;
        }

        uint value = ColrBytes.UInt32(span, (int)list + countPosition);
        if (!ColrBytes.Fits(span, (long)list + countPosition + 4, value, entrySize))
        {
            return false;
        }

        count = (int)value;
        return true;
    }

    // Gives the offset in the table of what an Offset32 from the start of a list points to, when that is in the table.
    private static bool TryGetOffset(ReadOnlySpan<byte> span, int list, uint offset, out int result)
    {
        long position = (long)list + offset;
        result = (int)position;
        return position < span.Length;
    }

    private readonly record struct Version1Lists(
        int BaseGlyphListOffset,
        int BaseGlyphPaintCount,
        int LayerListOffset,
        int LayerCount,
        int ClipListOffset,
        int ClipCount,
        ItemVariationStore Store,
        DeltaSetIndexMap? Map,
        bool HasVariations)
    {
        public bool HasEntries => this.BaseGlyphPaintCount > 0 || this.LayerCount > 0 || this.ClipCount > 0;
    }
}
