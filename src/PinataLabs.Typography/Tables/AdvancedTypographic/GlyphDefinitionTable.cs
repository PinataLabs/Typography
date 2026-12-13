// Copyright (c) Six Labors.
// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System.Diagnostics.CodeAnalysis;
using PinataLabs.Typography.Tables.Variations;

namespace PinataLabs.Typography.Tables.AdvancedTypographic;

/// <summary>
/// The GDEF table contains three kinds of information in subtables:
/// 1. glyph class definitions that classify different types of glyphs in a font;
/// 2. attachment point lists that identify glyph positioning attachments for each glyph;
/// and 3. ligature caret lists that provide information for caret positioning and text selection involving ligatures.
/// <see href="https://docs.microsoft.com/en-us/typography/opentype/spec/gdef"/>
/// </summary>
internal sealed class GlyphDefinitionTable : Table
{
    internal const string TableName = "GDEF";

    public ClassDefinitionTable? GlyphClassDefinition { get; private set; }

    public LigatureCaretList? LigatureCaretList { get; private set; }

    public ClassDefinitionTable? MarkAttachmentClassDef { get; private set; }

    public MarkGlyphSetsTable? MarkGlyphSetsTable { get; private set; }

    /// <summary>
    /// Gets the Item Variation Store of a version 1.3 table, which holds the deltas of the <c>VariationIndex</c>
    /// device tables of GPOS. A table that has none, or whose store is malformed, gives a <see langword="default"/> store,
    /// which has no regions, so every delta from it is 0.
    /// </summary>
    public ItemVariationStore VariationStore { get; private set; }

    private uint ItemVariationStoreOffset { get; init; }

    public static GlyphDefinitionTable? Load(FontReader reader)
    {
        if (!reader.TryGetReaderAtTablePosition(TableName, out BigEndianBinaryReader? binaryReader))
        {
            return null;
        }

        GlyphDefinitionTable? table;
        using (binaryReader)
        {
            table = Load(binaryReader);
        }

        if (table is null)
        {
            return null;
        }

        // The store reads its deltas from the bytes of the table, which the reader of the other subtables does not give.
        if (table.ItemVariationStoreOffset != 0
            && table.ItemVariationStoreOffset <= int.MaxValue
            && reader.TryReadTableBytes(TableName) is { } bytes
            && ItemVariationStore.TryRead(bytes, (int)table.ItemVariationStoreOffset, out ItemVariationStore store))
        {
            table.VariationStore = store;
        }

        return table;
    }

    public bool TryGetGlyphClass(ushort glyphId, [NotNullWhen(true)] out GlyphClassDef? glyphClass)
    {
        glyphClass = null;

        if (this.GlyphClassDefinition is null)
        {
            return false;
        }

        glyphClass = (GlyphClassDef)this.GlyphClassDefinition.ClassIndexOf(glyphId);
        return true;
    }

    public bool TryGetMarkAttachmentClass(ushort glyphId, [NotNullWhen(true)] out GlyphClassDef? markAttachmentClass)
    {
        markAttachmentClass = null;

        if (this.MarkAttachmentClassDef is null)
        {
            return false;
        }

        markAttachmentClass = (GlyphClassDef)this.MarkAttachmentClassDef.ClassIndexOf(glyphId);
        return true;
    }

    /// <summary>
    /// Reads the GDEF header and its subtables as HarfBuzz sanitizes them.
    /// </summary>
    /// <param name="reader">The big endian binary reader of the GDEF table.</param>
    /// <returns>The table, or <see langword="null"/> if its major version is not 1 or the table is shorter than the header of its version.</returns>
    public static GlyphDefinitionTable? Load(BigEndianBinaryReader reader)
    {
        // Header version 1.0
        // Type      | Name                     | Description
        // ----------|--------------------------|--------------------------------------------------------------------------------------------------------
        // uint16    | majorVersion             | Major version of the GDEF table, = 1
        // ----------|--------------------------|--------------------------------------------------------------------------------------------------------
        // uint16    | minorVersion             | Minor version of the GDEF table, = 0
        // ----------|--------------------------|--------------------------------------------------------------------------------------------------------
        // Offset16  | glyphClassDefOffset      | Offset to class definition table for glyph type, from beginning of GDEF header(may be NULL).
        // ----------|--------------------------|--------------------------------------------------------------------------------------------------------
        // Offset16  | attachListOffset         | Offset to attachment point list table, from beginning of GDEF header(may be NULL).
        // ----------|--------------------------|--------------------------------------------------------------------------------------------------------
        // Offset16  | ligCaretListOffset       | Offset to ligature caret list table, from beginning of GDEF header(may be NULL).
        // ----------|--------------------------|--------------------------------------------------------------------------------------------------------
        // Offset16  | markAttachClassDefOffset | Offset to class definition table for mark attachment type, from beginning of GDEF header(may be NULL).
        // ----------|--------------------------|--------------------------------------------------------------------------------------------------------

        // Header version 1.2
        // Type      | Name                     | Description
        // ----------|--------------------------|--------------------------------------------------------------------------------------------------------
        // uint16    | majorVersion             | Major version of the GDEF table, = 1
        // ----------|--------------------------|--------------------------------------------------------------------------------------------------------
        // uint16    | minorVersion             | Minor version of the GDEF table, = 0
        // ----------|--------------------------|--------------------------------------------------------------------------------------------------------
        // Offset16  | glyphClassDefOffset      | Offset to class definition table for glyph type, from beginning of GDEF header(may be NULL).
        // ----------|--------------------------|--------------------------------------------------------------------------------------------------------
        // Offset16  | attachListOffset         | Offset to attachment point list table, from beginning of GDEF header(may be NULL).
        // ----------|--------------------------|--------------------------------------------------------------------------------------------------------
        // Offset16  | ligCaretListOffset       | Offset to ligature caret list table, from beginning of GDEF header(may be NULL).
        // ----------|--------------------------|--------------------------------------------------------------------------------------------------------
        // Offset16  | markAttachClassDefOffset | Offset to class definition table for mark attachment type, from beginning of GDEF header (may be NULL).
        // ----------|--------------------------|--------------------------------------------------------------------------------------------------------
        // Offset16  | markGlyphSetsDefOffset   | Offset to the table of mark glyph set definitions, from beginning of GDEF header (may be NULL).
        // ----------|--------------------------|--------------------------------------------------------------------------------------------------------

        // Header version 1.3
        // Type      | Name                     | Description
        // ----------|--------------------------|--------------------------------------------------------------------------------------------------------
        // uint16    | majorVersion             | Major version of the GDEF table, = 1
        // ----------|--------------------------|--------------------------------------------------------------------------------------------------------
        // uint16    | minorVersion             | Minor version of the GDEF table, = 0
        // ----------|--------------------------|--------------------------------------------------------------------------------------------------------
        // Offset16  | glyphClassDefOffset      | Offset to class definition table for glyph type, from beginning of GDEF header(may be NULL).
        // ----------|--------------------------|--------------------------------------------------------------------------------------------------------
        // Offset16  | attachListOffset         | Offset to attachment point list table, from beginning of GDEF header(may be NULL).
        // ----------|--------------------------|--------------------------------------------------------------------------------------------------------
        // Offset16  | ligCaretListOffset       | Offset to ligature caret list table, from beginning of GDEF header(may be NULL).
        // ----------|--------------------------|--------------------------------------------------------------------------------------------------------
        // Offset16  | markAttachClassDefOffset | Offset to class definition table for mark attachment type, from beginning of GDEF header (may be NULL).
        // ----------|--------------------------|--------------------------------------------------------------------------------------------------------
        // Offset16  | markGlyphSetsDefOffset   | Offset to the table of mark glyph set definitions, from beginning of GDEF header (may be NULL).
        // ----------|--------------------------|--------------------------------------------------------------------------------------------------------
        // Offset32  | itemVarStoreOffset       | Offset to the Item Variation Store table, from beginning of GDEF header (may be NULL).
        // ----------|--------------------------|--------------------------------------------------------------------------------------------------------
        if (!reader.IsWithinTable(0, 4))
        {
            return null;
        }

        ushort majorVersion = reader.ReadUInt16();
        ushort minorVersion = reader.ReadUInt16();

        // A minor version above 3 has the header of version 1.4, which adds five 32-bit offsets for fonts of more than
        // 65535 glyphs. HarfBuzz requires the room for them, and this reads the fields of version 1.3.
        int headerSize = minorVersion switch
        {
            < 2 => 12,
            2 => 14,
            3 => 18,
            _ => 38
        };

        if (majorVersion != 1 || !reader.IsWithinTable(0, headerSize))
        {
            return null;
        }

        ushort glyphClassDefOffset = reader.ReadUInt16();
        _ = reader.ReadUInt16(); // attachListOffset, which shaping does not use.
        ushort ligatureCaretListOffset = reader.ReadUInt16();
        ushort markAttachClassDefOffset = reader.ReadUInt16();
        ushort markGlyphSetsDefOffset = 0;
        uint itemVarStoreOffset = 0;

        if (minorVersion >= 2)
        {
            markGlyphSetsDefOffset = reader.ReadUInt16();
        }

        if (minorVersion >= 3)
        {
            itemVarStoreOffset = reader.ReadUInt32();
        }

        ClassDefinitionTable? classDefinitionTable = glyphClassDefOffset is 0 ? null : ClassDefinitionTable.TryLoad(reader, glyphClassDefOffset);
        LigatureCaretList? ligatureCaretList = ligatureCaretListOffset is 0 ? null : LigatureCaretList.Create(reader, ligatureCaretListOffset);
        ClassDefinitionTable? markAttachmentClassDef = markAttachClassDefOffset is 0 ? null : ClassDefinitionTable.TryLoad(reader, markAttachClassDefOffset);
        MarkGlyphSetsTable? markGlyphSetsTable = markGlyphSetsDefOffset is 0 ? null : MarkGlyphSetsTable.TryLoad(reader, markGlyphSetsDefOffset);

        var glyphDefinitionTable = new GlyphDefinitionTable()
        {
            GlyphClassDefinition = classDefinitionTable,
            LigatureCaretList = ligatureCaretList,
            MarkAttachmentClassDef = markAttachmentClassDef,
            MarkGlyphSetsTable = markGlyphSetsTable,
            ItemVariationStoreOffset = itemVarStoreOffset
        };

        return glyphDefinitionTable;
    }
}
