// Copyright (c) Six Labors.
// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System;
using System.Diagnostics.CodeAnalysis;
using System.IO;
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
    /// device tables of GPOS. A table that has none gives a <see langword="default"/> store, which has no regions, so every
    /// delta from it is 0.
    /// </summary>
    public ItemVariationStore VariationStore { get; private set; }

    public static GlyphDefinitionTable? Load(FontReader reader)
    {
        if (!reader.TryGetReaderAtTablePosition(TableName, out BigEndianBinaryReader? binaryReader))
        {
            return null;
        }

        using (binaryReader)
        {
            return Load(binaryReader);
        }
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
    /// <returns>The table, or <see langword="null"/> if its major version is not 1, or the header of its version or one of its subtables does not fit within it.</returns>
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
        // 65535 glyphs.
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

        long glyphClassDefOffset = reader.ReadUInt16();
        long attachListOffset = reader.ReadUInt16();
        long ligatureCaretListOffset = reader.ReadUInt16();
        long markAttachClassDefOffset = reader.ReadUInt16();
        long markGlyphSetsDefOffset = minorVersion >= 2 ? reader.ReadUInt16() : 0;
        uint itemVarStoreOffset = minorVersion >= 3 ? reader.ReadUInt32() : 0;
        bool wideLigatureCaretList = false;

        // HarfBuzz uses each 32-bit offset that is not null in place of its 16-bit offset, and sanitizes only that subtable.
        if (minorVersion >= 4)
        {
            glyphClassDefOffset = ReadOffset32Or(reader, glyphClassDefOffset);
            attachListOffset = ReadOffset32Or(reader, attachListOffset);
            long ligatureCaretList2Offset = reader.ReadOffset32();
            markAttachClassDefOffset = ReadOffset32Or(reader, markAttachClassDefOffset);
            markGlyphSetsDefOffset = ReadOffset32Or(reader, markGlyphSetsDefOffset);
            if (ligatureCaretList2Offset != 0)
            {
                ligatureCaretListOffset = ligatureCaretList2Offset;
                wideLigatureCaretList = true;
            }
        }

        // HarfBuzz drops the whole table when any subtable does not fit within it, and keeps a subtable of a format that it does not know.
        ItemVariationStore variationStore = default;
        if (!TryLoad(glyphClassDefOffset, o => ClassDefinitionTable.TryLoad(reader, o), out ClassDefinitionTable? glyphClassDef)
            || (attachListOffset != 0 && !IsAttachListWithinTable(reader, attachListOffset))
            || !TryLoad(ligatureCaretListOffset, o => LigatureCaretList.TryLoad(reader, o, wideLigatureCaretList), out LigatureCaretList? ligatureCaretList)
            || !TryLoad(markAttachClassDefOffset, o => ClassDefinitionTable.TryLoad(reader, o), out ClassDefinitionTable? markAttachmentClassDef)
            || !TryLoad(markGlyphSetsDefOffset, o => MarkGlyphSetsTable.TryLoad(reader, o), out MarkGlyphSetsTable? markGlyphSetsTable)
            || (itemVarStoreOffset != 0 && !TryReadVariationStore(reader, itemVarStoreOffset, out variationStore)))
        {
            return null;
        }

        var glyphDefinitionTable = new GlyphDefinitionTable()
        {
            GlyphClassDefinition = glyphClassDef,
            LigatureCaretList = ligatureCaretList,
            MarkAttachmentClassDef = markAttachmentClassDef,
            MarkGlyphSetsTable = markGlyphSetsTable,
            VariationStore = variationStore
        };

        return glyphDefinitionTable;
    }

    private static long ReadOffset32Or(BigEndianBinaryReader reader, long offset16)
    {
        uint offset32 = reader.ReadOffset32();
        return offset32 == 0 ? offset16 : offset32;
    }

    // A null offset has no subtable, which is valid.
    private static bool TryLoad<T>(long offset, Func<long, T?> load, out T? subtable)
        where T : class
    {
        subtable = offset == 0 ? null : load(offset);
        return offset == 0 || subtable is not null;
    }

    // Nothing reads the AttachList, so it is only checked: a coverage table and a count of offsets to AttachPoint
    // tables, which each have a count of 16-bit point indices.
    private static bool IsAttachListWithinTable(BigEndianBinaryReader reader, long offset)
    {
        if (!reader.IsWithinTable(offset, 4))
        {
            return false;
        }

        reader.Seek(offset, SeekOrigin.Begin);
        ushort coverageOffset = reader.ReadUInt16();
        ushort attachPointCount = reader.ReadUInt16();
        if (!reader.IsWithinTable(offset + 4, 2L * attachPointCount))
        {
            return false;
        }

        ushort[] attachPointOffsets = reader.ReadUInt16Array(attachPointCount);
        if (coverageOffset != 0 && CoverageTable.TryLoad(reader, offset + coverageOffset) is null)
        {
            return false;
        }

        foreach (ushort attachPointOffset in attachPointOffsets)
        {
            long attachPoint = offset + attachPointOffset;
            if (attachPointOffset == 0)
            {
                continue;
            }

            if (!reader.IsWithinTable(attachPoint, 2))
            {
                return false;
            }

            reader.Seek(attachPoint, SeekOrigin.Begin);
            if (!reader.IsWithinTable(attachPoint + 2, 2L * reader.ReadUInt16()))
            {
                return false;
            }
        }

        return true;
    }

    // The store reads its deltas from the bytes of the table. HarfBuzz requires its region list and each of its
    // ItemVariationData subtables to fit.
    private static bool TryReadVariationStore(BigEndianBinaryReader reader, uint offset, out ItemVariationStore store)
    {
        store = default;
        reader.Seek(0, SeekOrigin.Begin);
        long length = reader.EndOfTable - reader.BaseStream.Position;
        return offset <= int.MaxValue
            && length <= int.MaxValue
            && ItemVariationStore.TryRead(reader.ReadBytes((int)length), (int)offset, out store)
            && store.AreSubtablesWithinStore();
    }
}
