// Copyright (c) Six Labors.
// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

namespace PinataLabs.Typography.Tables.General;

internal class CpalTable : Table
{
    internal const string TableName = "CPAL";

    // The value that CPAL gives to a label that a palette or an entry does not have.
    internal const ushort NoLabel = 0xFFFF;

    private readonly ushort numPaletteEntries;
    private readonly ushort[] paletteOffsets;
    private readonly GlyphColor[] paletteEntries;
    private readonly uint[]? paletteTypes;
    private readonly ushort[]? paletteLabels;
    private readonly ushort[]? entryLabels;
    private readonly int lightPalette;
    private readonly int darkPalette;

    public CpalTable(
        ushort numPaletteEntries,
        ushort[] paletteOffsets,
        GlyphColor[] paletteEntries,
        uint[]? paletteTypes = null,
        ushort[]? paletteLabels = null,
        ushort[]? entryLabels = null)
    {
        this.numPaletteEntries = numPaletteEntries;
        this.paletteEntries = paletteEntries;
        this.paletteOffsets = paletteOffsets;
        this.paletteTypes = paletteTypes;
        this.paletteLabels = paletteLabels;
        this.entryLabels = entryLabels;

        // The first palette that a type flag marks, or palette 0, so that a render does not scan the flags.
        this.lightPalette = this.FindPalette(ColorPaletteTypes.UsableWithLightBackground);
        this.darkPalette = this.FindPalette(ColorPaletteTypes.UsableWithDarkBackground);
    }

    /// <summary>
    /// Gets the number of palettes.
    /// </summary>
    public int PaletteCount => this.paletteOffsets.Length;

    /// <summary>
    /// Gets the number of entries in each palette.
    /// </summary>
    public int EntryCount => this.numPaletteEntries;

    /// <summary>
    /// Gets the color of an entry of a palette, or <see langword="null"/> when the palette or the entry does not exist.
    /// An entry whose color record is not in the table takes the color of the same entry in palette 0. This is the one
    /// rule for what a palette draws, and the palette listing and the renderer both use it.
    /// </summary>
    public GlyphColor? GetGlyphColor(int paletteIndex, int paletteEntryIndex)
    {
        if ((uint)paletteIndex >= (uint)this.paletteOffsets.Length || (uint)paletteEntryIndex >= this.numPaletteEntries)
        {
            return null;
        }

        int record = this.paletteOffsets[paletteIndex] + paletteEntryIndex;
        if ((uint)record < (uint)this.paletteEntries.Length)
        {
            return this.paletteEntries[record];
        }

        if (paletteIndex != 0)
        {
            return this.GetGlyphColor(0, paletteEntryIndex);
        }

        return null;
    }

    /// <summary>
    /// Gets the type flags of a palette, which are none when the font has no type array.
    /// </summary>
    public ColorPaletteTypes GetPaletteTypes(int paletteIndex)
        => this.paletteTypes is not null && (uint)paletteIndex < (uint)this.paletteTypes.Length
            ? (ColorPaletteTypes)(this.paletteTypes[paletteIndex] & (uint)(ColorPaletteTypes.UsableWithLightBackground | ColorPaletteTypes.UsableWithDarkBackground))
            : ColorPaletteTypes.None;

    /// <summary>
    /// Gets the name ID of the label of a palette, or <see cref="NoLabel"/>.
    /// </summary>
    public ushort GetPaletteLabel(int paletteIndex)
        => this.paletteLabels is not null && (uint)paletteIndex < (uint)this.paletteLabels.Length ? this.paletteLabels[paletteIndex] : NoLabel;

    /// <summary>
    /// Gets the name ID of the label of an entry, which every palette shares, or <see cref="NoLabel"/>.
    /// </summary>
    public ushort GetEntryLabel(int entryIndex)
        => this.entryLabels is not null && (uint)entryIndex < (uint)this.entryLabels.Length ? this.entryLabels[entryIndex] : NoLabel;

    /// <summary>
    /// Gives the palette that a choice selects. An index past the last palette, and a preference that no palette
    /// satisfies, select palette 0.
    /// </summary>
    public int ResolvePaletteIndex(ColorPalette choice)
    {
        if (choice.Index is int index)
        {
            return (uint)index < (uint)this.PaletteCount ? index : 0;
        }

        if (choice.PreferredType.HasFlag(ColorPaletteTypes.UsableWithLightBackground))
        {
            return this.lightPalette;
        }

        return choice.PreferredType.HasFlag(ColorPaletteTypes.UsableWithDarkBackground) ? this.darkPalette : 0;
    }

    public static CpalTable? Load(FontReader fontReader)
    {
        if (!fontReader.TryGetReaderAtTablePosition(TableName, out BigEndianBinaryReader? binaryReader))
        {
            return null;
        }

        using (binaryReader)
        {
            return Load(binaryReader);
        }
    }

    public static CpalTable Load(BigEndianBinaryReader reader)
    {
        // FORMAT 0

        // Type      | Name                            | Description
        // ----------|---------------------------------|----------------------------------------------------------------------------------------------------
        // uint16    | version                         | Table version number (=0).
        // uint16    | numPaletteEntries               | Number of palette entries in each palette.
        // uint16    | numPalettes                     | Number of palettes in the table.
        // uint16    | numColorRecords                 | Total number of color records, combined for all palettes.
        // Offset32  | offsetFirstColorRecord          | Offset from the beginning of CPAL table to the first ColorRecord.
        // uint16    | colorRecordIndices[numPalettes] | Index of each palette's first color record in the combined color record array.

        // additional format 1 fields
        // Offset32  | offsetPaletteTypeArray          | Offset from the beginning of CPAL table to the Palette Type Array. Set to 0 if no array is provided.
        // Offset32  | offsetPaletteLabelArray         | Offset from the beginning of CPAL table to the Palette Labels Array. Set to 0 if no array is provided.
        // Offset32  | offsetPaletteEntryLabelArray    | Offset from the beginning of CPAL table to the Palette Entry Label Array.Set to 0 if no array is provided.
        long tableStart = reader.BaseStream.Position;
        ushort version = reader.ReadUInt16();
        ushort numPaletteEntries = reader.ReadUInt16();
        ushort numPalettes = reader.ReadUInt16();
        ushort numColorRecords = reader.ReadUInt16();
        uint offsetFirstColorRecord = reader.ReadOffset32();

        ushort[] colorRecordIndices = reader.ReadUInt16Array(numPalettes);

        uint offsetPaletteTypeArray = 0;
        uint offsetPaletteLabelArray = 0;
        uint offsetPaletteEntryLabelArray = 0;
        if (version >= 1)
        {
            offsetPaletteTypeArray = reader.ReadOffset32();
            offsetPaletteLabelArray = reader.ReadOffset32();
            offsetPaletteEntryLabelArray = reader.ReadOffset32();
        }

        // Color records that do not fit in the table are treated as absent, and every palette then has no color.
        GlyphColor[] palettes = [];
        if (TryEnterArray(reader, tableStart, offsetFirstColorRecord, numColorRecords, 4))
        {
            palettes = new GlyphColor[numColorRecords];
            for (int n = 0; n < numColorRecords; n++)
            {
                byte blue = reader.ReadByte();
                byte green = reader.ReadByte();
                byte red = reader.ReadByte();
                byte alpha = reader.ReadByte();
                palettes[n] = new GlyphColor(blue, green, red, alpha);
            }
        }

        // The arrays of version 1 are optional, and an array that does not fit in the table is treated as absent so that
        // a damaged label never costs the colors.
        uint[]? types = null;
        if (TryEnterArray(reader, tableStart, offsetPaletteTypeArray, numPalettes, 4))
        {
            types = new uint[numPalettes];
            for (int i = 0; i < types.Length; i++)
            {
                types[i] = reader.ReadUInt32();
            }
        }

        ushort[]? paletteLabels = TryEnterArray(reader, tableStart, offsetPaletteLabelArray, numPalettes, 2)
            ? reader.ReadUInt16Array(numPalettes)
            : null;
        ushort[]? entryLabels = TryEnterArray(reader, tableStart, offsetPaletteEntryLabelArray, numPaletteEntries, 2)
            ? reader.ReadUInt16Array(numPaletteEntries)
            : null;

        return new CpalTable(numPaletteEntries, colorRecordIndices, palettes, types, paletteLabels, entryLabels);
    }

    private int FindPalette(ColorPaletteTypes type)
    {
        for (int i = 0; i < this.PaletteCount; i++)
        {
            if (this.GetPaletteTypes(i).HasFlag(type))
            {
                return i;
            }
        }

        return 0;
    }

    private static bool TryEnterArray(BigEndianBinaryReader reader, long tableStart, uint offset, int count, int elementSize)
    {
        if (offset == 0 || count == 0 || tableStart + offset + ((long)count * elementSize) > reader.EndOfTable)
        {
            return false;
        }

        reader.Seek(offset, System.IO.SeekOrigin.Begin);
        return true;
    }
}
