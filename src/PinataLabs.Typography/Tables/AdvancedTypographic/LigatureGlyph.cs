// Copyright (c) Six Labors.
// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System.IO;

namespace PinataLabs.Typography.Tables.AdvancedTypographic;

/// <summary>
/// The caret positions of one ligature glyph, in the order of the font, which lists them by increasing coordinate.
/// </summary>
internal sealed class LigatureGlyph
{
    public CaretValue[] Carets { get; private init; } = [];

    /// <summary>
    /// Reads a <c>LigGlyph</c> table and its <c>CaretValue</c> tables.
    /// </summary>
    /// <param name="reader">The big endian binary reader of the ligature caret list.</param>
    /// <param name="offset">The position of the table from the beginning of the ligature caret list.</param>
    /// <returns>The ligature glyph, or <see langword="null"/> if the table or one of its <c>CaretValue</c> tables is not within the list.</returns>
    public static LigatureGlyph? TryLoad(BigEndianBinaryReader reader, long offset)
    {
        // Type      | Name                      | Description
        // ----------|---------------------------|---------------------------------------------------------------
        // uint16    | caretCount                | Number of CaretValue tables for this ligature (components - 1).
        // Offset16  | caretValueOffsets[count]  | Offsets to CaretValue tables, from beginning of LigGlyph table, in increasing coordinate order.
        if (!reader.IsWithinTable(offset, 2))
        {
            return null;
        }

        reader.Seek(offset, SeekOrigin.Begin);
        ushort caretCount = reader.ReadUInt16();
        if (!reader.IsWithinTable(offset + 2, 2L * caretCount))
        {
            return null;
        }

        ushort[] caretOffsets = reader.ReadUInt16Array(caretCount);
        CaretValue[] carets = new CaretValue[caretCount];
        for (int i = 0; i < carets.Length; i++)
        {
            // A null offset is an empty table, which HarfBuzz gives the caret 0 and keeps in the count.
            if (caretOffsets[i] != 0 && !CaretValue.TryLoad(reader, offset + caretOffsets[i], out carets[i]))
            {
                return null;
            }
        }

        return new LigatureGlyph { Carets = carets };
    }
}
