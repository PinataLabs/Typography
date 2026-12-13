// Copyright (c) Six Labors.
// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System;
using System.Buffers.Binary;

namespace PinataLabs.Typography.Tables.General.Kern;

internal sealed class Format0SubTable : PairKerningSubTable
{
    private readonly KerningPair[] pairs;

    private Format0SubTable(KerningPair[] pairs, KerningCoverage coverage)
        : base(coverage)
        => this.pairs = pairs;

    /// <summary>
    /// Reads the subtable, whose data starts after its header.
    /// </summary>
    /// <param name="table">The kern table.</param>
    /// <param name="offset">The offset of the data of the subtable in the table.</param>
    /// <param name="end">The offset in the table where the data of the subtable ends.</param>
    /// <param name="coverage">The coverage of the subtable.</param>
    /// <returns>The subtable, or <see langword="null"/> when its pairs are not within its data.</returns>
    public static Format0SubTable? Load(ReadOnlySpan<byte> table, int offset, int end, KerningCoverage coverage)
    {
        // Type   | Field         | Description
        // -------|---------------|--------------------------------------------------------
        // uint16 | nPairs        | This gives the number of kerning pairs in the table.
        // uint16 | searchRange   | The largest power of two less than or equal to the value of nPairs, multiplied by the size in bytes of an entry in the table.
        // uint16 | entrySelector | This is calculated as log2 of the largest power of two less than or equal to the value of nPairs.
        // uint16 | rangeShift    | The value of nPairs minus the largest power of two less than or equal to nPairs, and then multiplied by the size in bytes of an entry in the table.
        // Each pair is a uint16 left glyph, a uint16 right glyph and an FWORD value.
        if (offset + 8 > end)
        {
            return null;
        }

        int pairCount = BinaryPrimitives.ReadUInt16BigEndian(table[offset..]);
        int pairsOffset = offset + 8;
        if (pairsOffset + (pairCount * 6) > end)
        {
            return null;
        }

        var pairs = new KerningPair[pairCount];
        for (int i = 0; i < pairCount; i++)
        {
            ReadOnlySpan<byte> pair = table.Slice(pairsOffset + (i * 6), 6);
            pairs[i] = new KerningPair(
                BinaryPrimitives.ReadUInt16BigEndian(pair),
                BinaryPrimitives.ReadUInt16BigEndian(pair[2..]),
                BinaryPrimitives.ReadInt16BigEndian(pair[4..]));
        }

        return new Format0SubTable(pairs, coverage);
    }

    public override bool TryGetOffset(ushort left, ushort right, out short offset)
    {
        int index = this.pairs.AsSpan().BinarySearch(new KerningPair(left, right, 0));
        if (index >= 0)
        {
            offset = this.pairs[index].Offset;
            return true;
        }

        offset = 0;
        return false;
    }
}
