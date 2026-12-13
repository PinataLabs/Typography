// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System;
using System.Buffers.Binary;

namespace PinataLabs.Typography.Tables.General.Kern;

/// <summary>
/// A subtable of format 2, which kerns a pair by the classes of its glyphs. The class of a left glyph is the byte
/// offset of its row from the start of the subtable, and the class of a right glyph is the byte offset of its value
/// within the row.
/// </summary>
internal sealed class Format2SubTable : PairKerningSubTable
{
    private readonly ClassTable left;
    private readonly ClassTable right;
    private readonly int arrayOffset;
    private readonly short[] values;

    private Format2SubTable(ClassTable left, ClassTable right, int arrayOffset, short[] values, KerningCoverage coverage)
        : base(coverage)
    {
        this.left = left;
        this.right = right;
        this.arrayOffset = arrayOffset;
        this.values = values;
    }

    /// <summary>
    /// Reads the subtable.
    /// </summary>
    /// <param name="table">The kern table.</param>
    /// <param name="start">The offset of the subtable in the table.</param>
    /// <param name="offset">The offset of the data of the subtable, after its header.</param>
    /// <param name="end">The offset in the table where the data of the subtable ends.</param>
    /// <param name="coverage">The coverage of the subtable.</param>
    /// <returns>The subtable, or <see langword="null"/> when its class tables or its array are not within its data.</returns>
    public static Format2SubTable? Load(ReadOnlySpan<byte> table, int start, int offset, int end, KerningCoverage coverage)
    {
        // Type   | Name            | Description
        // -------|-----------------|---------------------------------------------------------------------
        // uint16 | rowWidth        | The width, in bytes, of a row in the table.
        // uint16 | leftClassTable  | Offset from the start of this subtable to the left-hand class table.
        // uint16 | rightClassTable | Offset from the start of this subtable to the right-hand class table.
        // uint16 | array           | Offset from the start of this subtable to the start of the kerning array.
        if (offset + 8 > end)
        {
            return null;
        }

        int leftOffset = BinaryPrimitives.ReadUInt16BigEndian(table[(offset + 2)..]);
        int rightOffset = BinaryPrimitives.ReadUInt16BigEndian(table[(offset + 4)..]);
        int arrayOffset = BinaryPrimitives.ReadUInt16BigEndian(table[(offset + 6)..]);
        if (!ClassTable.TryRead(table, start + leftOffset, end, out ClassTable left)
            || !ClassTable.TryRead(table, start + rightOffset, end, out ClassTable right)
            || start + arrayOffset > end)
        {
            return null;
        }

        short[] values = new short[(end - start - arrayOffset) / 2];
        for (int i = 0; i < values.Length; i++)
        {
            values[i] = BinaryPrimitives.ReadInt16BigEndian(table[(start + arrayOffset + (i * 2))..]);
        }

        return new Format2SubTable(left, right, arrayOffset, values, coverage);
    }

    public override bool TryGetOffset(ushort index1, ushort index2, out short offset)
    {
        offset = 0;
        if (!this.left.TryGetClass(index1, out int leftClass) || !this.right.TryGetClass(index2, out int rightClass))
        {
            return false;
        }

        int index = leftClass + rightClass - this.arrayOffset;
        if (index < 0 || index / 2 >= this.values.Length)
        {
            return false;
        }

        offset = this.values[index / 2];
        return true;
    }

    private readonly struct ClassTable
    {
        private readonly ushort firstGlyph;
        private readonly ushort[] classes;

        private ClassTable(ushort firstGlyph, ushort[] classes)
        {
            this.firstGlyph = firstGlyph;
            this.classes = classes;
        }

        // uint16 firstGlyph, uint16 nGlyphs, uint16 classes[nGlyphs].
        public static bool TryRead(ReadOnlySpan<byte> table, int offset, int end, out ClassTable classTable)
        {
            classTable = default;
            if (offset + 4 > end)
            {
                return false;
            }

            ushort firstGlyph = BinaryPrimitives.ReadUInt16BigEndian(table[offset..]);
            int count = BinaryPrimitives.ReadUInt16BigEndian(table[(offset + 2)..]);
            if (offset + 4 + (count * 2) > end)
            {
                return false;
            }

            ushort[] classes = new ushort[count];
            for (int i = 0; i < count; i++)
            {
                classes[i] = BinaryPrimitives.ReadUInt16BigEndian(table[(offset + 4 + (i * 2))..]);
            }

            classTable = new ClassTable(firstGlyph, classes);
            return true;
        }

        public bool TryGetClass(ushort glyphId, out int glyphClass)
        {
            uint index = (uint)(glyphId - this.firstGlyph);
            if (index >= (uint)this.classes.Length)
            {
                glyphClass = 0;
                return false;
            }

            glyphClass = this.classes[index];
            return true;
        }
    }
}
