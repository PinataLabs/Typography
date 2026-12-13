// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System.IO;

namespace PinataLabs.Typography.Tables.General.Kern;

/// <summary>
/// A subtable of format 2, which kerns a pair by the classes of its glyphs. The class of a left glyph is the byte
/// offset of its row from the start of the subtable, and the class of a right glyph is the byte offset of its value
/// within the row.
/// </summary>
internal sealed class Format2SubTable : KerningSubTable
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
    /// Loads the subtable from the reader, which is at the end of the subtable header.
    /// </summary>
    /// <param name="reader">The reader of the kern table.</param>
    /// <param name="start">The offset of the subtable from the start of the table.</param>
    /// <param name="end">The offset from the start of the table where the data of the subtable ends.</param>
    /// <param name="coverage">The coverage of the subtable.</param>
    /// <returns>The subtable, or <see langword="null"/> when its class tables or its array are not within its data.</returns>
    public static Format2SubTable? Load(BigEndianBinaryReader reader, long start, long end, KerningCoverage coverage)
    {
        // Type   | Name            | Description
        // -------|-----------------|---------------------------------------------------------------------
        // uint16 | rowWidth        | The width, in bytes, of a row in the table.
        // uint16 | leftClassTable  | Offset from the start of this subtable to the left-hand class table.
        // uint16 | rightClassTable | Offset from the start of this subtable to the right-hand class table.
        // uint16 | array           | Offset from the start of this subtable to the start of the kerning array.
        reader.ReadUInt16();
        ushort leftOffset = reader.ReadUInt16();
        ushort rightOffset = reader.ReadUInt16();
        ushort arrayOffset = reader.ReadUInt16();

        if (!ClassTable.TryRead(reader, start + leftOffset, end, out ClassTable left)
            || !ClassTable.TryRead(reader, start + rightOffset, end, out ClassTable right)
            || start + arrayOffset > end)
        {
            return null;
        }

        reader.Seek(start + arrayOffset, SeekOrigin.Begin);
        short[] values = reader.ReadInt16Array((int)((end - start - arrayOffset) / 2));
        return new Format2SubTable(left, right, arrayOffset, values, coverage);
    }

    protected override bool TryGetOffset(ushort index1, ushort index2, out short offset)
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
        public static bool TryRead(BigEndianBinaryReader reader, long offset, long end, out ClassTable table)
        {
            table = default;
            if (offset + 4 > end)
            {
                return false;
            }

            reader.Seek(offset, SeekOrigin.Begin);
            ushort firstGlyph = reader.ReadUInt16();
            ushort count = reader.ReadUInt16();
            if (offset + 4 + (count * 2) > end)
            {
                return false;
            }

            table = new ClassTable(firstGlyph, reader.ReadUInt16Array(count));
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
