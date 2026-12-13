// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System;
using System.Buffers.Binary;

namespace PinataLabs.Typography.Tables.General.Kern;

/// <summary>
/// A subtable of format 3, Apple's class index: each glyph has a left and a right class, and each pair of classes an
/// index into the kerning values.
/// </summary>
internal sealed class Format3SubTable : PairKerningSubTable
{
    private readonly short[] values;
    private readonly byte[] leftClasses;
    private readonly byte[] rightClasses;
    private readonly byte[] indices;
    private readonly int leftClassCount;
    private readonly int rightClassCount;

    private Format3SubTable(short[] values, byte[] leftClasses, byte[] rightClasses, byte[] indices, int leftClassCount, int rightClassCount, KerningCoverage coverage)
        : base(coverage)
    {
        this.values = values;
        this.leftClasses = leftClasses;
        this.rightClasses = rightClasses;
        this.indices = indices;
        this.leftClassCount = leftClassCount;
        this.rightClassCount = rightClassCount;
    }

    /// <summary>
    /// Reads the subtable, whose data starts after its header.
    /// </summary>
    /// <param name="table">The kern table.</param>
    /// <param name="offset">The offset of the data of the subtable in the table.</param>
    /// <param name="end">The offset in the table where the data of the subtable ends.</param>
    /// <param name="coverage">The coverage of the subtable.</param>
    /// <returns>The subtable, or <see langword="null"/> when its arrays are not within its data.</returns>
    public static Format3SubTable? Load(ReadOnlySpan<byte> table, int offset, int end, KerningCoverage coverage)
    {
        // Type   | Name            | Description
        // -------|-----------------|---------------------------------------------------------------------
        // uint16 | glyphCount      | The number of glyphs in the font.
        // uint8  | kernValueCount  | The number of kerning values.
        // uint8  | leftClassCount  | The number of left-hand classes.
        // uint8  | rightClassCount | The number of right-hand classes.
        // uint8  | flags           | Set to zero.
        // Then FWORD kernValue[kernValueCount], uint8 leftClass[glyphCount], uint8 rightClass[glyphCount] and
        // uint8 kernIndex[leftClassCount * rightClassCount].
        if (offset + 6 > end)
        {
            return null;
        }

        int glyphCount = BinaryPrimitives.ReadUInt16BigEndian(table[offset..]);
        int valueCount = table[offset + 2];
        int leftClassCount = table[offset + 3];
        int rightClassCount = table[offset + 4];
        int valuesOffset = offset + 6;
        int leftOffset = valuesOffset + (valueCount * 2);
        int rightOffset = leftOffset + glyphCount;
        int indicesOffset = rightOffset + glyphCount;
        if (indicesOffset + (leftClassCount * rightClassCount) > end)
        {
            return null;
        }

        short[] values = new short[valueCount];
        for (int i = 0; i < valueCount; i++)
        {
            values[i] = BinaryPrimitives.ReadInt16BigEndian(table[(valuesOffset + (i * 2))..]);
        }

        return new Format3SubTable(
            values,
            table.Slice(leftOffset, glyphCount).ToArray(),
            table.Slice(rightOffset, glyphCount).ToArray(),
            table.Slice(indicesOffset, leftClassCount * rightClassCount).ToArray(),
            leftClassCount,
            rightClassCount,
            coverage);
    }

    // As in HarfBuzz, a glyph past the class arrays is in class 0, and an index past the values gives no kerning.
    public override bool TryGetOffset(ushort left, ushort right, out short offset)
    {
        offset = 0;
        int leftClass = left < this.leftClasses.Length ? this.leftClasses[left] : 0;
        int rightClass = right < this.rightClasses.Length ? this.rightClasses[right] : 0;
        if (leftClass >= this.leftClassCount || rightClass >= this.rightClassCount)
        {
            return false;
        }

        int index = this.indices[(leftClass * this.rightClassCount) + rightClass];
        if (index >= this.values.Length)
        {
            return false;
        }

        offset = this.values[index];
        return true;
    }
}
