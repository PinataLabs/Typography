// Copyright (c) Six Labors.
// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System;
using System.Collections.Generic;
using System.Globalization;
using PinataLabs.Typography.Tables.AdvancedTypographic.GPos;
using PinataLabs.Typography.Unicode;

namespace PinataLabs.Typography.Tables.AdvancedTypographic;

internal static class AdvancedTypographicUtils
{
    // The following properties are used to prevent overflows caused
    // by maliciously crafted fonts.
    // Based on HarfBuzz hb-buffer.hh
    public const int MaxContextLength = 64;

    // HB_MAX_NESTING_LEVEL of hb-limits.hh: how deep the nested lookups of context lookups apply.
    public const int MaxNestingLevel = 64;
    private const int MaxLengthFactor = 64;
    private const int MaxLengthMinimum = 16384;

    // HB_BUFFER_MAX_OPS_FACTOR and HB_BUFFER_MAX_OPS_MIN of hb-limits.hh: how many nested lookups a run may apply.
    private const int MaxOperationsFactor = 4096;
    private const int MaxOperationsMinimum = 65536;
    private const int MaxShapingCharsLength = 0x3FFFFFFF; // Half int max.

    /// <summary>
    /// Gets the direction that HarfBuzz gives a horizontal run of the script (<c>hb_script_get_horizontal_direction</c>).
    /// </summary>
    /// <param name="script">The script.</param>
    /// <returns>
    /// The direction, or <see langword="null"/> for Old Hungarian, Old Italic, Runic and Tifinagh, whose direction HarfBuzz
    /// leaves open, and for Common, Inherited and Unknown, which have none of their own.
    /// </returns>
    public static TextDirection? GetHorizontalDirection(ScriptClass script)
        => script switch
        {
            ScriptClass.Common or ScriptClass.Inherited or ScriptClass.Unknown
                or ScriptClass.OldHungarian or ScriptClass.OldItalic or ScriptClass.Runic or ScriptClass.Tifinagh => null,
            ScriptClass.Adlam or ScriptClass.Arabic or ScriptClass.Avestan or ScriptClass.Chorasmian or ScriptClass.Cypriot
                or ScriptClass.Elymaic or ScriptClass.Garay or ScriptClass.HanifiRohingya or ScriptClass.Hatran or ScriptClass.Hebrew
                or ScriptClass.ImperialAramaic or ScriptClass.InscriptionalPahlavi or ScriptClass.InscriptionalParthian
                or ScriptClass.Kharoshthi or ScriptClass.Lydian or ScriptClass.Mandaic or ScriptClass.Manichaean
                or ScriptClass.MendeKikakui or ScriptClass.MeroiticCursive or ScriptClass.MeroiticHieroglyphs or ScriptClass.Nabataean
                or ScriptClass.Nko or ScriptClass.OldNorthArabian or ScriptClass.OldSogdian or ScriptClass.OldSouthArabian
                or ScriptClass.OldTurkic or ScriptClass.OldUyghur or ScriptClass.Palmyrene or ScriptClass.Phoenician
                or ScriptClass.PsalterPahlavi or ScriptClass.Samaritan or ScriptClass.Sidetic or ScriptClass.Sogdian
                or ScriptClass.Syriac or ScriptClass.Thaana or ScriptClass.Yezidi => TextDirection.RightToLeft,
            _ => TextDirection.LeftToRight,
        };

    /// <summary>
    /// Gets a value indicating whether the glyph represented by the codepoint should be interpreted vertically.
    /// </summary>
    /// <param name="codePoint">The codepoint represented by the glyph.</param>
    /// <param name="layoutMode">The layout mode.</param>
    /// <param name="hasVerticalForm">
    /// Whether the glyph was resolved to a vertical form. Only relevant to <c>Tr</c> (transform-rotate) codepoints
    /// in vertical mixed layout, which are upright when the font provides a vertical form and rotated otherwise.
    /// </param>
    /// <returns>The <see cref="bool"/>.</returns>
    public static bool IsVerticalGlyph(CodePoint codePoint, LayoutMode layoutMode, bool hasVerticalForm)
    {
        if (layoutMode.IsVertical())
        {
            return true;
        }

        if (!layoutMode.IsVerticalMixed())
        {
            return false;
        }

        return CodePoint.GetVerticalOrientationType(codePoint) switch
        {
            VerticalOrientationType.Upright or VerticalOrientationType.TransformUpright => true,
            VerticalOrientationType.TransformRotate => hasVerticalForm,
            _ => false,
        };
    }

    public static int GetMaxAllowableShapingCollectionCount(int length)
        => (int)Math.Clamp((long)length * MaxLengthFactor, MaxLengthMinimum, MaxShapingCharsLength);

    public static int GetMaxAllowableShapingOperationsCount(int length)
        => (int)Math.Clamp((long)length * MaxOperationsFactor, MaxOperationsMinimum, MaxShapingCharsLength);

    /// <summary>
    /// Applies the nested lookups of a context rule at the input glyphs that it matched, as HarfBuzz does in apply_lookup.
    /// A record whose sequence index is past the input, or past the run, is skipped. A nested lookup that adds or removes
    /// glyphs moves the input glyphs after it. As in HarfBuzz, no record applies past <see cref="MaxNestingLevel"/> or
    /// the operation budget of the run, or after a nested lookup reached either.
    /// </summary>
    /// <param name="fontMetrics">The font.</param>
    /// <param name="table">The GSUB table.</param>
    /// <param name="features">The features of the lookup of the rule.</param>
    /// <param name="records">The records of the rule.</param>
    /// <param name="collection">The glyphs.</param>
    /// <param name="positions">The index of each input glyph, the first at 0, with room for <see cref="MaxContextLength"/>.</param>
    /// <param name="count">The number of input glyphs.</param>
    /// <returns>
    /// The index of the glyph after the input, moved by the glyphs that the nested lookups added or removed. As in HarfBuzz,
    /// the lookup of the rule goes on there.
    /// </returns>
    public static int ApplyLookupList(
        FontMetrics fontMetrics,
        GSubTable table,
        LookupFeatures features,
        SequenceLookupRecord[] records,
        GlyphSubstitutionCollection collection,
        Span<int> positions,
        int count)
    {
        int end = positions[count - 1] + 1;
        foreach (SequenceLookupRecord lookupRecord in records)
        {
            // An earlier lookup that removed glyphs can leave a record past the input, or past the run.
            int sequenceIndex = lookupRecord.SequenceIndex;
            if (sequenceIndex >= count || positions[sequenceIndex] >= collection.RunEnd)
            {
                continue;
            }

            if (!TryEnterNestedLookup(collection))
            {
                break;
            }

            // As in HarfBuzz, a reverse chaining substitution applies only as a lookup of a feature. HarfBuzz turns it
            // down after it takes the nesting level, so a reverse lookup past the limit puts the run in error too.
            GSub.LookupTable lookup = table.LookupList.LookupTables[lookupRecord.LookupListIndex];
            int position = positions[sequenceIndex];
            int length = collection.Count;
            if (!lookup.IsReverse)
            {
                lookup.TrySubstitution(fontMetrics, table, collection, features, position, collection.RunEnd - position, out _);
            }

            collection.NestingLevel--;
            int delta = collection.Count - length;
            if (delta == 0)
            {
                continue;
            }

            // As in HarfBuzz, glyphs that a lookup adds follow its position, and glyphs that it removes are the input
            // glyphs after it. The end of the input does not move before the position.
            end += delta;
            if (end < position)
            {
                delta += position - end;
                end = position;
            }

            int next = sequenceIndex + 1;
            if (delta > 0)
            {
                if (count + delta > MaxContextLength)
                {
                    break;
                }
            }
            else
            {
                delta = Math.Max(delta, next - count);
                next -= delta;
            }

            positions[next..count].CopyTo(positions[(next + delta)..]);
            next += delta;
            count += delta;
            for (int j = sequenceIndex + 1; j < next; j++)
            {
                positions[j] = positions[j - 1] + 1;
            }

            for (; next < count; next++)
            {
                positions[next] += delta;
            }
        }

        return end;
    }

    /// <summary>
    /// Applies the nested lookups of a context rule at the input glyphs that it matched, as HarfBuzz does. A record
    /// whose sequence index is past the input is skipped. Positioning neither adds nor removes glyphs. As in HarfBuzz,
    /// no record applies past <see cref="MaxNestingLevel"/> or the operation budget of the run, or after a nested lookup
    /// reached either.
    /// </summary>
    /// <param name="fontMetrics">The font.</param>
    /// <param name="table">The GPOS table.</param>
    /// <param name="features">The features of the lookup of the rule.</param>
    /// <param name="records">The records of the rule.</param>
    /// <param name="collection">The glyphs.</param>
    /// <param name="positions">The index of each input glyph, the first at 0.</param>
    /// <param name="count">The number of input glyphs.</param>
    /// <returns>The index of the glyph after the input. As in HarfBuzz, the lookup of the rule goes on there.</returns>
    public static int ApplyLookupList(
        FontMetrics fontMetrics,
        GPosTable table,
        LookupFeatures features,
        SequenceLookupRecord[] records,
        GlyphPositioningCollection collection,
        ReadOnlySpan<int> positions,
        int count)
    {
        foreach (SequenceLookupRecord lookupRecord in records)
        {
            if (lookupRecord.SequenceIndex >= count)
            {
                continue;
            }

            if (!TryEnterNestedLookup(collection))
            {
                break;
            }

            int position = positions[lookupRecord.SequenceIndex];
            LookupTable lookup = table.LookupList.LookupTables[lookupRecord.LookupListIndex];
            lookup.TryUpdatePosition(fontMetrics, table, collection, features, position, collection.RunEnd - position, out _);
            collection.NestingLevel--;
        }

        return positions[count - 1] + 1;
    }

    // As HarfBuzz does in recurse: a nested lookup past the nesting limit puts the run in error, and no lookup applies
    // after it. Each nested lookup takes one operation. HarfBuzz applies none once the budget is spent, and puts the
    // buffer in error at its next buffer operation that takes one, which here is at once.
    private static bool TryEnterNestedLookup(IGlyphShapingCollection collection)
    {
        if (collection.ShapingFailed)
        {
            return false;
        }

        if (collection.NestingLevel == MaxNestingLevel || collection.OperationsLeft == 0)
        {
            collection.ShapingFailed = true;
            return false;
        }

        collection.OperationsLeft--;
        collection.NestingLevel++;
        return true;
    }

    /// <summary>
    /// Finds the first rule of a sequence context format 1 subtable that matches at the glyph. The rule's input glyphs
    /// are written to <paramref name="positions"/>.
    /// </summary>
    public static SequenceRuleTable? FindSequenceRule(
        FontMetrics fontMetrics,
        IGlyphShapingCollection collection,
        LookupFlags lookupFlags,
        LookupFeatures features,
        CoverageTable coverageTable,
        SequenceRuleSetTable[] ruleSetTables,
        int index,
        int count,
        Span<int> positions)
    {
        ushort glyphId = collection[index].GlyphId;
        if (glyphId == 0)
        {
            return null;
        }

        // A coverage index past the rule sets has no rule set, as in HarfBuzz.
        int offset = coverageTable.CoverageIndexOf(glyphId);
        if ((uint)offset >= (uint)ruleSetTables.Length)
        {
            return null;
        }

        SkippingGlyphIterator iterator = new(fontMetrics, collection, index, lookupFlags);
        foreach (SequenceRuleTable rule in ruleSetTables[offset].SequenceRuleTables)
        {
            if (rule.InputSequence.Length <= count - 1 && MatchSequence(iterator, features, rule.InputSequence, positions))
            {
                return rule;
            }
        }

        return null;
    }

    /// <summary>
    /// Finds the first rule of a sequence context format 2 subtable that matches at the glyph. The rule's input glyphs
    /// are written to <paramref name="positions"/>.
    /// </summary>
    public static ClassSequenceRuleTable? FindClassSequenceRule(
        FontMetrics fontMetrics,
        IGlyphShapingCollection collection,
        LookupFlags lookupFlags,
        LookupFeatures features,
        CoverageTable coverageTable,
        ClassDefinitionTable classDefinitionTable,
        ClassSequenceRuleSetTable[] ruleSetTables,
        int index,
        int count,
        Span<int> positions)
    {
        ushort glyphId = collection[index].GlyphId;
        if (glyphId == 0 || coverageTable.CoverageIndexOf(glyphId) <= -1)
        {
            return null;
        }

        // A class past the rule sets has no rule set, as in HarfBuzz.
        int offset = classDefinitionTable.ClassIndexOf(glyphId);
        if ((uint)offset >= (uint)ruleSetTables.Length)
        {
            return null;
        }

        SkippingGlyphIterator iterator = new(fontMetrics, collection, index, lookupFlags);
        foreach (ClassSequenceRuleTable rule in ruleSetTables[offset].SequenceRuleTables)
        {
            if (rule.InputSequence.Length <= count - 1
                && MatchClassSequence(iterator, features, rule.InputSequence, classDefinitionTable, positions))
            {
                return rule;
            }
        }

        return null;
    }

    /// <summary>
    /// Matches the coverages of a sequence context format 3 subtable at the glyph. The input glyphs are written to
    /// <paramref name="positions"/>.
    /// </summary>
    public static bool MatchCoverageContext(
        FontMetrics fontMetrics,
        IGlyphShapingCollection collection,
        LookupFlags lookupFlags,
        LookupFeatures features,
        CoverageTable[] coverageTables,
        int index,
        Span<int> positions)
    {
        if (collection[index].GlyphId == 0)
        {
            return false;
        }

        SkippingGlyphIterator iterator = new(fontMetrics, collection, index, lookupFlags);
        return MatchCoverageSequence(iterator, features, coverageTables, positions);
    }

    /// <summary>
    /// Searches back from a mark in its run for the glyph that it attaches to, past the joiners that the lookup skips.
    /// </summary>
    /// <param name="fontMetrics">The font.</param>
    /// <param name="collection">The glyphs.</param>
    /// <param name="features">The features of the lookup.</param>
    /// <param name="index">The index of the mark.</param>
    /// <param name="subTable">The subtable of the mark.</param>
    /// <param name="baseCoverage">
    /// The base or ligature coverage of the subtable. As in HarfBuzz, a glyph that the mark does not attach to is
    /// skipped too, unless the subtable covers it.
    /// </param>
    /// <param name="ligature">Whether the subtable is a mark to ligature subtable.</param>
    /// <returns>The index of the base glyph, or -1 when the run has none.</returns>
    public static int FindMarkBaseIndex(
        FontMetrics fontMetrics,
        GlyphPositioningCollection collection,
        LookupFeatures features,
        int index,
        LookupSubTable subTable,
        CoverageTable baseCoverage,
        bool ligature)
    {
        // As in HarfBuzz, the search continues from the mark that the subtable searched for last, so that a run of n
        // marks takes n steps rather than n squared. GPOS changes no glyph, so the glyphs searched before keep their answer.
        MarkBaseSearch last = collection.GetMarkBaseSearch(subTable);
        if (last.Ignorables != features.InputIgnorables || index <= last.Until)
        {
            last.Ignorables = features.InputIgnorables;
            last.Until = collection.RunStart;
            last.Base = -1;
        }

        int baseGlyphIndex = index;
        while (--baseGlyphIndex >= last.Until)
        {
            GlyphShapingData data = collection[baseGlyphIndex];
            if (!IsMarkGlyph(fontMetrics, data)
                && !SkippingGlyphIterator.MaySkip(data, features.InputIgnorables)
                && (AttachesMarks(fontMetrics, collection, baseGlyphIndex, ligature) || baseCoverage.CoverageIndexOf(data.GlyphId) >= 0))
            {
                last.Base = baseGlyphIndex;
                break;
            }
        }

        last.Until = index;
        return last.Base;
    }

    /// <summary>
    /// Gets a value indicating whether a mark attaches to the glyph. As in HarfBuzz, it does not attach to a glyph
    /// that a multiple substitution made, other than the first, right after the glyph that the substitution made
    /// before it. So of those glyphs, a mark attaches to the first, or to one after a mark. A mark to ligature
    /// subtable attaches only to the first, so a mark after the rest of a sequence whose first glyph is now part of a
    /// ligature attaches to that ligature (HarfBuzz issue 4969).
    /// </summary>
    private static bool AttachesMarks(FontMetrics fontMetrics, GlyphPositioningCollection collection, int index, bool ligature)
    {
        GlyphShapingData data = collection[index];
        if (!data.IsMultiplied || data.LigatureComponent <= 0)
        {
            return true;
        }

        if (ligature)
        {
            return false;
        }

        if (index == collection.RunStart)
        {
            return true;
        }

        GlyphShapingData previous = collection[index - 1];
        return IsMarkGlyph(fontMetrics, previous)
            || !previous.IsMultiplied
            || data.LigatureId != previous.LigatureId
            || data.LigatureComponent != previous.LigatureComponent + 1;
    }

    /// <summary>
    /// Matches the components of a ligature after its first glyph. Each glyph must have a feature of the lookup enabled.
    /// </summary>
    public static bool MatchInputSequence(SkippingGlyphIterator iterator, LookupFeatures features, ushort[] sequence, Span<int> matches)
        => MatchInput(
            iterator,
            features,
            sequence,
            (component, data) => component == data.GlyphId && features.AnyEnabledOn(data.Features),
            matches,
            out _);

    // The matchers of context rules below write the index of each input glyph into positions, the first glyph at 0, for
    // ApplyLookupList. The input of a rule is its sequence and the glyph of the iterator before it.

    /// <summary>
    /// Matches the input glyphs of a context rule after its first glyph.
    /// </summary>
    public static bool MatchSequence(SkippingGlyphIterator iterator, LookupFeatures features, ushort[] sequence, Span<int> positions)
        => MatchContextInput(iterator, features, sequence, MatchGlyph, positions, out _);

    /// <summary>
    /// Matches the input classes of a context rule after its first glyph.
    /// </summary>
    public static bool MatchClassSequence(
        SkippingGlyphIterator iterator,
        LookupFeatures features,
        ushort[] sequence,
        ClassDefinitionTable classDefinitionTable,
        Span<int> positions)
        => MatchContextInput(iterator, features, sequence, (component, data) => component == classDefinitionTable.ClassIndexOf(data.GlyphId), positions, out _);

    /// <summary>
    /// Matches the input coverages of a context rule, the first of them at the glyph of the iterator.
    /// </summary>
    public static bool MatchCoverageSequence(SkippingGlyphIterator iterator, LookupFeatures features, CoverageTable[] coverageTables, Span<int> positions)
        => MatchCoverageInput(iterator, features, coverageTables, positions, out _);

    public static bool ApplyChainedSequenceRule(SkippingGlyphIterator iterator, LookupFeatures features, ChainedSequenceRuleTable rule, Span<int> positions)
        => MatchContextInput(iterator, features, rule.InputSequence, MatchGlyph, positions, out int end)
        && MatchBacktrack(iterator, features, rule.BacktrackSequence, MatchGlyph)
        && MatchLookahead(iterator, features, end, rule.LookaheadSequence, MatchGlyph);

    public static bool ApplyChainedClassSequenceRule(
        SkippingGlyphIterator iterator,
        LookupFeatures features,
        ChainedClassSequenceRuleTable rule,
        ClassDefinitionTable inputClassDefinitionTable,
        ClassDefinitionTable backtrackClassDefinitionTable,
        ClassDefinitionTable lookaheadClassDefinitionTable,
        Span<int> positions)
        => MatchContextInput(iterator, features, rule.InputSequence, (component, data) => component == inputClassDefinitionTable.ClassIndexOf(data.GlyphId), positions, out int end)
        && MatchBacktrack(iterator, features, rule.BacktrackSequence, (component, data) => component == backtrackClassDefinitionTable.ClassIndexOf(data.GlyphId))
        && MatchLookahead(iterator, features, end, rule.LookaheadSequence, (component, data) => component == lookaheadClassDefinitionTable.ClassIndexOf(data.GlyphId));

    public static bool CheckAllCoverages(
        FontMetrics fontMetrics,
        LookupFlags lookupFlags,
        LookupFeatures features,
        IGlyphShapingCollection collection,
        int index,
        int count,
        CoverageTable[] input,
        CoverageTable[] backtrack,
        CoverageTable[] lookahead,
        Span<int> positions)
    {
        // Check that there are enough context glyphs in the run.
        if (index - backtrack.Length < collection.RunStart || input.Length + lookahead.Length > count)
        {
            return false;
        }

        SkippingGlyphIterator iterator = new(fontMetrics, collection, index, lookupFlags);
        return MatchCoverageInput(iterator, features, input, positions, out int end)
            && MatchBacktrack(iterator, features, backtrack, MatchCoverage)
            && MatchLookahead(iterator, features, end, lookahead, MatchCoverage);
    }

    public static bool ApplyAnchor(
        FontMetrics fontMetrics,
        GlyphPositioningCollection collection,
        int index,
        AnchorTable? baseAnchor,
        MarkRecord markRecord,
        int baseGlyphIndex)
    {
        // A base, ligature component or mark2 glyph is not required to define an attachment point
        // for every mark class (the anchor offset is NULL). In that case the subtable does not apply.
        if (baseAnchor is null || markRecord.MarkAnchorTable is null)
        {
            return false;
        }

        GlyphShapingData baseData = collection[baseGlyphIndex];
        AnchorXY baseXY = baseAnchor.GetAnchor(fontMetrics, baseData, collection);

        GlyphShapingData markData = collection[index];
        AnchorXY markXY = markRecord.MarkAnchorTable.GetAnchor(fontMetrics, markData, collection);

        markData.Bounds.X = Round(baseXY.XCoordinate - markXY.XCoordinate);
        markData.Bounds.Y = Round(baseXY.YCoordinate - markXY.YCoordinate);
        if (markData.IsInUprightRun)
        {
            // The offset of an upright glyph is from its vertical origin, and HarfBuzz attaches from horizontal origins.
            markData.Bounds.X += GetCrossOffset(collection, baseGlyphIndex, upright: true) + Round(collection.GetMetrics(index).VerticalOrigin.X);
        }
        else
        {
            markData.Bounds.Y += GetCrossOffset(collection, baseGlyphIndex, upright: false);
        }

        markData.MarkAttachment = baseGlyphIndex;
        return true;
    }

    /// <summary>
    /// Gets the offset across the line that a glyph has now, with the offsets of the glyphs it is cursively attached to,
    /// as <c>resolve_cross_offset</c> of HarfBuzz 15.0.0 does. A mark takes it when it attaches, so a base that moves
    /// across the line later leaves the mark where it is. Only the offset along the line follows the base afterwards.
    /// </summary>
    private static int GetCrossOffset(GlyphPositioningCollection collection, int index, bool upright)
    {
        GlyphShapingData data = collection[index];
        int offset = upright ? data.Bounds.X - Round(collection.GetMetrics(index).VerticalOrigin.X) : data.Bounds.Y;
        while (data.CursiveAttachment != 0)
        {
            index += data.CursiveAttachment;
            if (index < collection.RunStart || index >= collection.RunEnd)
            {
                break;
            }

            data = collection[index];
            offset += upright ? data.Bounds.X - Round(collection.GetMetrics(index).VerticalOrigin.X) : data.Bounds.Y;
        }

        return offset;
    }

    public static void ApplyPosition(
        FontMetrics fontMetrics,
        GlyphPositioningCollection collection,
        int index,
        ValueRecord record)
    {
        GlyphShapingData current = collection[index];

        // As in HarfBuzz, a glyph takes the advance along its line only. The other one would move the marks of the glyph.
        if (current.IsInUprightRun)
        {
            current.Bounds.Height += record.YAdvance + Round(fontMetrics.GetDeviceDelta(record.YAdvanceVariation));
        }
        else
        {
            current.Bounds.Width += record.XAdvance + Round(fontMetrics.GetDeviceDelta(record.XAdvanceVariation));
        }

        current.Bounds.X += record.XPlacement + Round(fontMetrics.GetDeviceDelta(record.XPlacementVariation));
        current.Bounds.Y += record.YPlacement + Round(fontMetrics.GetDeviceDelta(record.YPlacementVariation));
    }

    /// <summary>
    /// Rounds a value in font units to the whole unit that positioning adds, as HarfBuzz does: halves round up, so that
    /// 2.5 is 3 and -2.5 is -2. Measured against HarfBuzz 15.0.0 with deltas of half a unit.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <returns>The rounded value.</returns>
    public static int Round(float value) => (int)MathF.Floor(value + 0.5F);

    /// <summary>
    /// Gets a value indicating whether the glyph is a mark: one that mark positioning attaches past, and that takes no
    /// advance. As in HarfBuzz, the GDEF table says so when it has glyph classes. Without them, the glyph has the class
    /// that <see cref="GetSynthesizedGlyphClass"/> gives.
    /// </summary>
    /// <param name="fontMetrics">The font of the glyph.</param>
    /// <param name="shapingData">The glyph.</param>
    /// <returns><see langword="true"/> if the glyph is a mark.</returns>
    public static bool IsMarkGlyph(FontMetrics fontMetrics, GlyphShapingData shapingData)
        => !shapingData.IsUnclassified && (fontMetrics.TryGetGlyphClass(shapingData.GlyphId, out GlyphClassDef? glyphClass)
            ? glyphClass == GlyphClassDef.MarkGlyph
            : GetSynthesizedGlyphClass(shapingData) == GlyphClassDef.MarkGlyph);

    /// <summary>
    /// Gets the number of components of the glyph, as in HarfBuzz (_hb_glyph_info_get_lig_num_comps): those of the
    /// ligature that formed it, while it is that ligature and has the ligature class, and one for any other glyph,
    /// whatever characters it holds.
    /// </summary>
    /// <param name="fontMetrics">The font of the glyph.</param>
    /// <param name="shapingData">The glyph.</param>
    /// <returns>The number of components.</returns>
    public static int GetLigatureComponentCount(FontMetrics fontMetrics, GlyphShapingData shapingData)
        => shapingData.LigatureId > 0
            && shapingData.LigatureComponent == -1
            && GetGlyphShapingClass(fontMetrics, shapingData.GlyphId, shapingData).IsLigature
            ? shapingData.LigatureComponentCount
            : 1;

    public static GlyphShapingClass GetGlyphShapingClass(FontMetrics fontMetrics, ushort glyphId, GlyphShapingData shapingData)
    {
        if (shapingData.IsUnclassified)
        {
            return default;
        }

        bool isMark;
        bool isBase;
        bool isLigature;
        ushort markAttachmentType = 0;
        if (fontMetrics.TryGetGlyphClass(glyphId, out GlyphClassDef? glyphClass))
        {
            isMark = glyphClass == GlyphClassDef.MarkGlyph;
            isBase = glyphClass == GlyphClassDef.BaseGlyph;
            isLigature = glyphClass == GlyphClassDef.LigatureGlyph;
            if (fontMetrics.TryGetMarkAttachmentClass(glyphId, out GlyphClassDef? markAttachmentClass))
            {
                markAttachmentType = (ushort)markAttachmentClass;
            }
        }
        else
        {
            GlyphClassDef synthesized = GetSynthesizedGlyphClass(shapingData);
            isMark = synthesized == GlyphClassDef.MarkGlyph;
            isBase = synthesized == GlyphClassDef.BaseGlyph;
            isLigature = synthesized == GlyphClassDef.LigatureGlyph;
        }

        return new GlyphShapingClass(isMark, isBase, isLigature, markAttachmentType);
    }

    /// <summary>
    /// Gets the class that HarfBuzz gives a glyph in a font without glyph classes. It is the class that GSUB gave the
    /// glyph, if any. Otherwise, as in hb_synthesize_glyph_classes, the glyph of a nonspacing mark that is not default
    /// ignorable is a mark, and any other glyph is a base. So a spacing or enclosing mark, and the combining grapheme
    /// joiner, are bases.
    /// </summary>
    private static GlyphClassDef GetSynthesizedGlyphClass(GlyphShapingData shapingData)
        => shapingData.SubstitutedGlyphClass ?? (CodePoint.GetGeneralCategory(shapingData.UnicodePropertiesCodePoint) == UnicodeCategory.NonSpacingMark
            && !UnicodeUtility.IsDefaultIgnorableCodePoint((uint)shapingData.UnicodePropertiesCodePoint.Value)
            ? GlyphClassDef.MarkGlyph
            : GlyphClassDef.BaseGlyph);

    private static bool MatchGlyph(ushort component, GlyphShapingData data) => component == data.GlyphId;

    private static bool MatchCoverage(CoverageTable component, GlyphShapingData data) => component.CoverageIndexOf(data.GlyphId) >= 0;

    // The first coverage is that of the glyph of the iterator. As in HarfBuzz, a rule without input matches nothing.
    private static bool MatchCoverageInput(SkippingGlyphIterator iterator, LookupFeatures features, CoverageTable[] coverageTables, Span<int> positions, out int end)
    {
        end = -1;
        return coverageTables.Length > 0
            && MatchCoverage(coverageTables[0], iterator.Collection[iterator.Index])
            && MatchContextInput(iterator, features, coverageTables.AsSpan(1), MatchCoverage, positions, out end);
    }

    // Matches the input of a context rule after its first glyph, the glyph of the iterator.
    private static bool MatchContextInput<T>(
        SkippingGlyphIterator iterator,
        LookupFeatures features,
        ReadOnlySpan<T> sequence,
        Func<T, GlyphShapingData, bool> condition,
        Span<int> positions,
        out int end)
    {
        positions[0] = iterator.Index;
        return MatchInput(iterator, features, sequence, condition, positions[1..], out end);
    }

    /// <summary>
    /// Matches the glyphs of an input sequence one by one after the glyph of the iterator, which is the first glyph of
    /// the input. It writes the index of each glyph that matched into matches, and gives the index of the last.
    /// </summary>
    private static bool MatchInput<T>(
        SkippingGlyphIterator iterator,
        LookupFeatures features,
        ReadOnlySpan<T> sequence,
        Func<T, GlyphShapingData, bool> condition,
        Span<int> matches,
        out int end)
    {
        end = -1;
        iterator.Ignorables = features.InputIgnorables;
        iterator.MatchSyllable(features.PerSyllable);
        for (int i = 0; i < sequence.Length; i++)
        {
            // As in HarfBuzz, an input of more than MaxContextLength glyphs, the first of them included, matches nothing.
            if (i + 1 >= MaxContextLength || !iterator.TryMatch(1, sequence[i], condition))
            {
                return false;
            }

            matches[i] = iterator.Index;
        }

        end = iterator.Index;
        return true;
    }

    // A backtrack sequence lists its glyphs from the one nearest to the input to the farthest one.
    private static bool MatchBacktrack<T>(SkippingGlyphIterator iterator, LookupFeatures features, T[] sequence, Func<T, GlyphShapingData, bool> condition)
    {
        iterator.Ignorables = features.ContextIgnorables;
        iterator.MatchSyllable(features.PerSyllable);
        foreach (T component in sequence)
        {
            if (!iterator.TryMatch(-1, component, condition))
            {
                return false;
            }
        }

        return true;
    }

    // The lookahead starts after the last glyph of the input, and keeps to the syllable of the first.
    private static bool MatchLookahead<T>(SkippingGlyphIterator iterator, LookupFeatures features, int end, T[] sequence, Func<T, GlyphShapingData, bool> condition)
    {
        iterator.MatchSyllable(features.PerSyllable);
        iterator.Index = end;
        iterator.Ignorables = features.ContextIgnorables;
        foreach (T component in sequence)
        {
            if (!iterator.TryMatch(1, component, condition))
            {
                return false;
            }
        }

        return true;
    }
}
