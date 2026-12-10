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
    /// Reads a <c>LigGlyph</c> table.
    /// </summary>
    /// <param name="reader">The big endian binary reader.</param>
    /// <param name="offset">The position of the table from the beginning of the GDEF table.</param>
    /// <returns>The ligature glyph.</returns>
    public static LigatureGlyph Load(BigEndianBinaryReader reader, long offset)
    {
        // Type      | Name                      | Description
        // ----------|---------------------------|---------------------------------------------------------------
        // uint16    | caretCount                | Number of CaretValue tables for this ligature (components - 1).
        // Offset16  | caretValueOffsets[count]  | Offsets to CaretValue tables, from beginning of LigGlyph table, in increasing coordinate order.
        reader.Seek(offset, SeekOrigin.Begin);

        ushort caretCount = reader.ReadUInt16();
        ushort[] caretOffsets = reader.ReadUInt16Array(caretCount);

        CaretValue[] carets = new CaretValue[caretCount];
        for (int i = 0; i < carets.Length; i++)
        {
            carets[i] = CaretValue.Load(reader, offset + caretOffsets[i]);
        }

        return new LigatureGlyph { Carets = carets };
    }
}
