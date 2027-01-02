// Copyright (c) Six Labors.
// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System;
using System.Globalization;
using System.IO;
using PinataLabs.Typography.Unicode;

namespace PinataLabs.Typography.Tables.AdvancedTypographic.GSub;

/// <summary>
/// A Ligature Substitution (LigatureSubst) subtable identifies ligature substitutions where a single glyph replaces multiple glyphs.
/// One LigatureSubst subtable can specify any number of ligature substitutions.
/// The subtable has one format: LigatureSubstFormat1.
/// <see href="https://docs.microsoft.com/en-us/typography/opentype/spec/gsub#lookuptype-4-ligature-substitution-subtable"/>
/// </summary>
internal static class LookupType4SubTable
{
    public static LookupSubTable Load(BigEndianBinaryReader reader, long offset, LookupFlags lookupFlags)
    {
        reader.Seek(offset, SeekOrigin.Begin);
        ushort substFormat = reader.ReadUInt16();

        return substFormat switch
        {
            1 => LookupType4Format1SubTable.Load(reader, offset, lookupFlags),
            _ => new NotImplementedSubTable(),
        };
    }
}

internal sealed class LookupType4Format1SubTable : LookupSubTable
{
    private readonly LigatureSetTable[] ligatureSetTables;
    private readonly CoverageTable coverageTable;

    internal LookupType4Format1SubTable(LigatureSetTable[] ligatureSetTables, CoverageTable coverageTable, LookupFlags lookupFlags)
        : base(lookupFlags)
    {
        this.ligatureSetTables = ligatureSetTables;
        this.coverageTable = coverageTable;
    }

    /// <inheritdoc/>
    public override CoverageTable Coverage => this.coverageTable;

    public static LookupType4Format1SubTable Load(BigEndianBinaryReader reader, long offset, LookupFlags lookupFlags)
    {
        // Ligature Substitution Format 1
        // +----------+--------------------------------------+--------------------------------------------------------------------+
        // | Type     | Name                                 | Description                                                        |
        // +==========+======================================+====================================================================+
        // | uint16   | substFormat                          | Format identifier: format = 1                                      |
        // +----------+--------------------------------------+--------------------------------------------------------------------+
        // | Offset16 | coverageOffset                       | Offset to Coverage table, from beginning of substitution           |
        // |          |                                      | subtable                                                           |
        // +----------+--------------------------------------+--------------------------------------------------------------------+
        // | uint16   | ligatureSetCount                     | Number of LigatureSet tables                                       |
        // +----------+--------------------------------------+--------------------------------------------------------------------+
        // | Offset16 | ligatureSetOffsets[ligatureSetCount] | Array of offsets to LigatureSet tables. Offsets are from beginning |
        // |          |                                      | of substitution subtable, ordered by Coverage index                |
        // +----------+--------------------------------------+--------------------------------------------------------------------+
        ushort coverageOffset = reader.ReadOffset16();
        ushort ligatureSetCount = reader.ReadUInt16();

        using Buffer<ushort> ligatureSetOffsetsBuffer = new(ligatureSetCount);
        Span<ushort> ligatureSetOffsets = ligatureSetOffsetsBuffer.GetSpan();
        reader.ReadUInt16Array(ligatureSetOffsets);

        var ligatureSetTables = new LigatureSetTable[ligatureSetCount];
        for (int i = 0; i < ligatureSetTables.Length; i++)
        {
            // LigatureSet Table
            // +----------+--------------------------------+--------------------------------------------------------------------+
            // | Type     | Name                           | Description                                                        |
            // +==========+================================+====================================================================+
            // | uint16   | ligatureCount                  | Number of Ligature tables                                          |
            // +----------+--------------------------------+--------------------------------------------------------------------+
            // | Offset16 | ligatureOffsets[LigatureCount] | Array of offsets to Ligature tables. Offsets are from beginning of |
            // |          |                                | LigatureSet table, ordered by preference.                          |
            // +----------+--------------------------------+--------------------------------------------------------------------+
            long ligatureSetOffset = offset + ligatureSetOffsets[i];
            reader.Seek(ligatureSetOffset, SeekOrigin.Begin);
            ushort ligatureCount = reader.ReadUInt16();

            using Buffer<ushort> ligatureOffsetsBuffer = new(ligatureCount);
            Span<ushort> ligatureOffsets = ligatureOffsetsBuffer.GetSpan();
            reader.ReadUInt16Array(ligatureOffsets);

            var ligatureTables = new LigatureTable[ligatureCount];

            // Ligature Table
            // +--------+---------------------------------------+------------------------------------------------------+
            // | Type   | Name                                  | Description                                          |
            // +========+=======================================+======================================================+
            // | uint16 | ligatureGlyph                         | glyph ID of ligature to substitute                   |
            // +--------+---------------------------------------+------------------------------------------------------+
            // | uint16 | componentCount                        | Number of components in the ligature                 |
            // +--------+---------------------------------------+------------------------------------------------------+
            // | uint16 | componentGlyphIDs[componentCount - 1] | Array of component glyph IDs — start with the second |
            // |        |                                       | component, ordered in writing direction              |
            // +--------+---------------------------------------+------------------------------------------------------+
            for (int j = 0; j < ligatureTables.Length; j++)
            {
                reader.Seek(ligatureSetOffset + ligatureOffsets[j], SeekOrigin.Begin);
                ushort ligatureGlyph = reader.ReadUInt16();
                ushort componentCount = reader.ReadUInt16();
                ushort[] componentGlyphIds = reader.ReadUInt16Array(componentCount - 1);
                ligatureTables[j] = new LigatureTable(ligatureGlyph, componentGlyphIds);
            }

            ligatureSetTables[i] = new LigatureSetTable(ligatureTables);
        }

        var coverageTable = CoverageTable.Load(reader, offset, coverageOffset);

        return new LookupType4Format1SubTable(ligatureSetTables, coverageTable, lookupFlags);
    }

    public override bool TrySubstitution(
        FontMetrics fontMetrics,
        GSubTable table,
        GlyphSubstitutionCollection collection,
        LookupFeatures features,
        int index,
        int count,
        out int next)
    {
        next = index + 1;
        ushort glyphId = collection[index].GlyphId;
        if (glyphId == 0)
        {
            return false;
        }

        int offset = this.coverageTable.CoverageIndexOf(glyphId);
        if (offset <= -1)
        {
            return false;
        }

        LigatureSetTable ligatureSetTable = this.ligatureSetTables[offset];
        SkippingGlyphIterator iterator = new(fontMetrics, collection, index, this.LookupFlags);
        Span<int> matchBuffer = stackalloc int[AdvancedTypographicUtils.MaxContextLength];
        for (int i = 0; i < ligatureSetTable.Ligatures.Length; i++)
        {
            LigatureTable ligatureTable = ligatureSetTable.Ligatures[i];
            int remaining = count - 1;
            int compLength = ligatureTable.ComponentGlyphs.Length;
            if (compLength > remaining)
            {
                continue;
            }

            if (!AdvancedTypographicUtils.MatchInputSequence(iterator, features, ligatureTable.ComponentGlyphs, matchBuffer))
            {
                continue;
            }

            Span<int> matches = matchBuffer.Slice(0, Math.Min(ligatureTable.ComponentGlyphs.Length, matchBuffer.Length));
            if (!IsUnresolved(collection, index, matches))
            {
                continue;
            }

            // From Harfbuzz:
            // - If it *is* a mark ligature, we don't allocate a new ligature id, and leave
            //   the ligature to keep its old ligature id.  This will allow it to attach to
            //   a base ligature in GPOS.  Eg. if the sequence is: LAM,LAM,SHADDA,FATHA,HEH,
            //   and LAM,LAM,HEH for a ligature, they will leave SHADDA and FATHA with a
            //   ligature id and component value of 2.  Then if SHADDA,FATHA form a ligature
            //   later, we don't want them to lose their ligature id/component, otherwise
            //   GPOS will fail to correctly position the mark ligature on top of the
            //   LAM,LAM,HEH ligature. See https://bugzilla.gnome.org/show_bug.cgi?id=676343
            //
            // - If a ligature is formed of components that some of which are also ligatures
            //   themselves, and those ligature components had marks attached to *their*
            //   components, we have to attach the marks to the new ligature component
            //   positions!  Now *that*'s tricky!  And these marks may be following the
            //   last component of the whole sequence, so we should loop forward looking
            //   for them and update them.
            //
            //   Eg. the sequence is LAM,LAM,SHADDA,FATHA,HEH, and the font first forms a
            //   'calt' ligature of LAM,HEH, leaving the SHADDA and FATHA with a ligature
            //   id and component == 1.  Now, during 'liga', the LAM and the LAM-HEH ligature
            //   form a LAM-LAM-HEH ligature.  We need to reassign the SHADDA and FATHA to
            //   the new ligature with a component value of 2.
            //
            //   This in fact happened to a font...  See https://bugzilla.gnome.org/show_bug.cgi?id=437633
            GlyphShapingData data = collection[index];
            GlyphShapingClass shapingClass = AdvancedTypographicUtils.GetGlyphShapingClass(fontMetrics, glyphId, data);
            bool isBaseLigature = shapingClass.IsBase;
            bool isMarkLigature = shapingClass.IsMark;
            for (int j = 0; j < matches.Length; j++)
            {
                GlyphShapingData match = collection[matches[j]];
                if (!AdvancedTypographicUtils.GetGlyphShapingClass(fontMetrics, match.GlyphId, match).IsMark)
                {
                    isBaseLigature = false;
                    isMarkLigature = false;
                    break;
                }
            }

            bool isLigature = !isBaseLigature && !isMarkLigature;

            int ligatureId = isLigature ? collection.AllocateLigatureId() : isMarkLigature ? data.LigatureId : 0;
            int firstComponent = data.LigatureComponent;
            int lastLigatureId = data.LigatureId;
            int lastComponentCount = AdvancedTypographicUtils.GetLigatureComponentCount(fontMetrics, data);
            int currentComponentCount = lastComponentCount;
            int idx = index + 1;

            // Set ligatureID and ligatureComponent on glyphs that were skipped in the matched sequence.
            // This allows GPOS to attach marks to the correct ligature components.
            foreach (int matchIndex in matches)
            {
                // Only a ligature of components gives the marks between its components a component (see above).
                if (!isLigature)
                {
                    idx = matchIndex;
                }
                else
                {
                    while (idx < matchIndex)
                    {
                        // As in HarfBuzz, a mark of no component goes on the last component of the glyph before it.
                        GlyphShapingData current = collection[idx];
                        int currentLC = current.LigatureComponent <= 0 ? lastComponentCount : current.LigatureComponent;
                        int ligatureComponent = currentComponentCount - lastComponentCount + Math.Min(currentLC, lastComponentCount);
                        current.LigatureId = ligatureId;
                        current.LigatureComponent = ligatureComponent;

                        idx++;
                    }
                }

                // As in HarfBuzz, a glyph after the first that a multiple substitution made gives no component of its own.
                GlyphShapingData last = collection[idx];
                lastLigatureId = last.LigatureId;
                lastComponentCount = last.IsMultiplied && last.LigatureComponent > 0
                    ? 0
                    : AdvancedTypographicUtils.GetLigatureComponentCount(fontMetrics, last);
                currentComponentCount += lastComponentCount;
                idx++; // Skip base glyph
            }

            // Adjust ligature components for any marks following. As in HarfBuzz, they end at a glyph of no component,
            // such as a glyph of the last ligature that a multiple substitution made.
            if (lastLigatureId > 0 && !isMarkLigature)
            {
                // Only check glyphs managed by current shaper.
                for (int j = idx; j < index + count; j++)
                {
                    GlyphShapingData current = collection[j];
                    if (current.LigatureId != lastLigatureId || current.LigatureComponent <= 0)
                    {
                        break;
                    }

                    current.LigatureComponent = currentComponentCount - lastComponentCount + Math.Min(current.LigatureComponent, lastComponentCount);
                    current.LigatureId = ligatureId;
                }
            }

            // As in HarfBuzz, the lookup goes on after the last component, past the glyphs between the components.
            next = (matches.IsEmpty ? index : matches[^1]) - matches.Length + 1;

            // Delete the matched glyphs, and replace the current glyph with the ligature glyph
            collection.Replace(index, matches, ligatureTable.GlyphId, ligatureId);
            if (isMarkLigature)
            {
                collection[index].LigatureComponent = firstComponent;
            }
            else if (isLigature)
            {
                GlyphShapingData ligature = collection[index];

                // HarfBuzz keeps the number in four bits (_hb_glyph_info_set_lig_props_for_ligature), so a ligature of
                // sixteen components has none.
                ligature.LigatureComponentCount = currentComponentCount & 0x0F;
                ligature.SubstitutedGlyphClass = GlyphClassDef.LigatureGlyph;
                ligature.IsOtherLetter |= CodePoint.GetGeneralCategory(ligature.UnicodePropertiesCodePoint) == UnicodeCategory.NonSpacingMark;
            }

            return true;
        }

        return false;
    }

    // A fallback font draws only the characters that no earlier font has a glyph for. A ligature that took in a character
    // that an earlier font drew would draw that character twice, or lose the one that the fallback font draws.
    private static bool IsUnresolved(GlyphSubstitutionCollection collection, int index, ReadOnlySpan<int> matches)
    {
        if (!collection.IsUnresolved(index, index + 1))
        {
            return false;
        }

        foreach (int match in matches)
        {
            if (!collection.IsUnresolved(match, match + 1))
            {
                return false;
            }
        }

        return true;
    }

    public readonly struct LigatureSetTable
    {
        public LigatureSetTable(LigatureTable[] ligatures)
            => this.Ligatures = ligatures;

        public LigatureTable[] Ligatures { get; }
    }

    public readonly struct LigatureTable
    {
        public LigatureTable(ushort glyphId, ushort[] componentGlyphs)
        {
            this.GlyphId = glyphId;
            this.ComponentGlyphs = componentGlyphs;
        }

        public ushort GlyphId { get; }

        public ushort[] ComponentGlyphs { get; }
    }
}
