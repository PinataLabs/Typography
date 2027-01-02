// Copyright (c) Six Labors.
// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System;
using System.Collections.Generic;
using PinataLabs.Typography.Tables.AdvancedTypographic.GPos;
using PinataLabs.Typography.Tables.AdvancedTypographic.Shapers;
using PinataLabs.Typography.Tables.Variations;
using PinataLabs.Typography.Unicode;

namespace PinataLabs.Typography.Tables.AdvancedTypographic;

/// <summary>
/// The Glyph Positioning table (GPOS) provides precise control over glyph placement for
/// sophisticated text layout and rendering in each script and language system that a font supports.
/// <see href="https://docs.microsoft.com/en-us/typography/opentype/spec/gpos"/>
/// </summary>
internal class GPosTable : Table
{
    internal static readonly Tag MarkTag = Tag.Parse("mark");

    internal static readonly Tag KernTag = Tag.Parse("kern");

    private static readonly Tag VKernTag = Tag.Parse("vkrn");

    internal const string TableName = "GPOS";

    // HB_MAX_NESTING_LEVEL.
    private const int MaxCursiveNesting = 64;

    private readonly FeatureVariationsTable? featureVariations;
    private readonly LookupCache lookups;

    public GPosTable(ScriptList? scriptList, FeatureListTable featureList, LookupListTable lookupList, FeatureVariationsTable? featureVariations = null)
    {
        this.ScriptList = scriptList;
        this.FeatureList = featureList;
        this.LookupList = lookupList;
        this.featureVariations = featureVariations;
        this.lookups = new(scriptList, featureList, lookupList.LookupTables.Length, positioning: true);
    }

    public ScriptList? ScriptList { get; }

    public FeatureListTable FeatureList { get; }

    public LookupListTable LookupList { get; }

    public static GPosTable? Load(FontReader fontReader)
    {
        if (!fontReader.TryGetReaderAtTablePosition(TableName, out BigEndianBinaryReader? binaryReader))
        {
            return null;
        }

        GPosTable table;
        uint featureVariationsOffset;
        using (binaryReader)
        {
            // HarfBuzz drops the whole table when a list, lookup or subtable does not fit within it.
            binaryReader.LimitReadsToTable();
            try
            {
                table = Load(binaryReader, out featureVariationsOffset);
            }
            catch (TableOverrunException)
            {
                return null;
            }
        }

        // The FeatureVariations table checks its own offsets, so it reads from the bytes of the table.
        FeatureVariationsTable? featureVariations = FeatureVariationsTable.Load(fontReader, TableName, featureVariationsOffset, table.FeatureList.FeatureTables.Length);
        return featureVariations is null ? table : new GPosTable(table.ScriptList, table.FeatureList, table.LookupList, featureVariations);
    }

    /// <summary>
    /// Gets the table as it positions glyphs for an instance of a variable font: the feature tables of the first
    /// FeatureVariations record whose conditions hold for the coordinates stand in for those of the FeatureList.
    /// </summary>
    /// <param name="coordinates">The normalised coordinates of the instance as F2Dot14 values, in <c>fvar</c> order.</param>
    /// <param name="scalars">The scalars of the GDEF Item Variation Store for the instance.</param>
    /// <returns>This table when no record holds, or else a table that shares its scripts and lookups.</returns>
    public GPosTable ForCoordinates(ReadOnlySpan<short> coordinates, in ItemVariationScalars scalars)
    {
        FeatureListTable? featureList = this.featureVariations?.Select(this.FeatureList, coordinates, scalars);
        return featureList is null ? this : new GPosTable(this.ScriptList, featureList, this.LookupList);
    }

    internal static GPosTable Load(BigEndianBinaryReader reader) => Load(reader, out _);

    private static GPosTable Load(BigEndianBinaryReader reader, out uint featureVariationsOffset)
    {
        // GPOS Header, Version 1.0
        // +----------+-------------------+-----------------------------------------------------------+
        // | Type     | Name              | Description                                               |
        // +==========+===================+===========================================================+
        // | uint16   | majorVersion      | Major version of the GPOS table, = 1                      |
        // +----------+-------------------+-----------------------------------------------------------+
        // | uint16   | minorVersion      | Minor version of the GPOS table, = 0                      |
        // +----------+-------------------+-----------------------------------------------------------+
        // | Offset16 | scriptListOffset  | Offset to ScriptList table, from beginning of GPOS table  |
        // +----------+-------------------+-----------------------------------------------------------+
        // | Offset16 | featureListOffset | Offset to FeatureList table, from beginning of GPOS table |
        // +----------+-------------------+-----------------------------------------------------------+
        // | Offset16 | lookupListOffset  | Offset to LookupList table, from beginning of GPOS table  |
        // +----------+-------------------+-----------------------------------------------------------+

        // GPOS Header, Version 1.1
        // +----------+-------------------------+-------------------------------------------------------------------------------+
        // | Type     | Name                    | Description                                                                   |
        // +==========+=========================+===============================================================================+
        // | uint16   | majorVersion            | Major version of the GPOS table, = 1                                          |
        // +----------+-------------------------+-------------------------------------------------------------------------------+
        // | uint16   | minorVersion            | Minor version of the GPOS table, = 1                                          |
        // +----------+-------------------------+-------------------------------------------------------------------------------+
        // | Offset16 | scriptListOffset        | Offset to ScriptList table, from beginning of GPOS table                      |
        // +----------+-------------------------+-------------------------------------------------------------------------------+
        // | Offset16 | featureListOffset       | Offset to FeatureList table, from beginning of GPOS table                     |
        // +----------+-------------------------+-------------------------------------------------------------------------------+
        // | Offset16 | lookupListOffset        | Offset to LookupList table, from beginning of GPOS table                      |
        // +----------+-------------------------+-------------------------------------------------------------------------------+
        // | Offset32 | featureVariationsOffset | Offset to FeatureVariations table, from beginning of GPOS table (may be NULL) |
        // +----------+-------------------------+-------------------------------------------------------------------------------+
        ushort majorVersion = reader.ReadUInt16();
        ushort minorVersion = reader.ReadUInt16();

        ushort scriptListOffset = reader.ReadOffset16();
        ushort featureListOffset = reader.ReadOffset16();
        ushort lookupListOffset = reader.ReadOffset16();
        featureVariationsOffset = (minorVersion == 1) ? reader.ReadOffset32() : 0;

        // TODO: Optimization. Allow only reading the scriptList.
        var scriptList = ScriptList.Load(reader, scriptListOffset);

        var featureList = FeatureListTable.Load(reader, featureListOffset);

        var lookupList = LookupListTable.Load(reader, lookupListOffset);

        return new GPosTable(scriptList, featureList, lookupList);
    }

    public bool TryUpdatePositions(FontMetrics fontMetrics, GlyphPositioningCollection collection, List<ShapingRun> runs)
    {
        bool updated = false;
        foreach ((int index, int end, ScriptClass current, ShapingContext context) in runs)
        {
            int count = end - index;
            if (!collection.ShouldProcess(fontMetrics, index) || !this.PositionsScript(current))
            {
                continue;
            }

            bool reversed = collection[index].IsShapedInReverse;
            if (reversed)
            {
                collection.ReverseGlyphs(index, count);
            }

            // As in HarfBuzz, both tables share the shaper, which the script of the GSUB table chooses.
            BaseShaper shaper = context.GetPlan(fontMetrics, current, collection[index]);

            if (shaper.MarkZeroingMode == MarkZeroingMode.PreGPos)
            {
                ZeroMarkAdvances(fontMetrics, collection, index, count);
            }

            // Assign the planned features to each glyph.
            shaper.Plan(collection, index, count);

            // Positioning has no stage boundaries. The shapers pause only between substitutions, and
            // their stage actions act on substitution collections alone, so the lookups of every
            // planned feature are applied together.
            List<PlannedFeature> features = [];
            foreach (ShapingStage stage in shaper.GetShapingStages())
            {
                features.AddRange(stage.Features);
            }

            bool withRequiredFeature = context.Features.KerningMode != KerningMode.None
                || !this.RequiredFeatureIsKerning(current, context.Language);

            IReadOnlyList<PlannedFeature> enabledFeatures = LookupFeatures.WithoutDisabled(features, shaper.DisabledFeatureTags);
            if (this.lookups.TryGetLookups(enabledFeatures, current, context.Language, withRequiredFeature, out List<(ushort Index, LookupFeatures Features)>? lookups))
            {
                // As in HarfBuzz, which shapes each run in a buffer of its own, lookups apply within the run.
                collection.SetRun(index, count);
                collection.ShapingFailed = SubstitutionFailed(fontMetrics, collection, index, count);
                SkippingGlyphIterator iterator = new(fontMetrics, collection, index, default);

                // Positioning keeps the glyph ids, so one digest of the run serves every lookup.
                GlyphSetDigest runDigest = default;
                for (int i = index; i < end; i++)
                {
                    runDigest.Add(collection[i].GlyphId);
                }

                foreach ((ushort lookupIndex, LookupFeatures lookupFeatures) in lookups)
                {
                    LookupTable lookupTable = this.LookupList.LookupTables[lookupIndex];
                    if (!lookupTable.Digest.MayIntersect(runDigest))
                    {
                        continue;
                    }

                    iterator.Reset(index, lookupTable.LookupFlags);
                    GlyphFeatures? checkedFeatures = null;
                    bool isEnabled = false;
                    int next;
                    for (int i = index; i < end; i = next)
                    {
                        next = i + 1;
                        GlyphShapingData data = collection[i];
                        if (!lookupTable.Digest.MayContain(data.GlyphId))
                        {
                            continue;
                        }

                        // Most glyphs of a run share their features.
                        if (data.Features != checkedFeatures)
                        {
                            checkedFeatures = data.Features;
                            isEnabled = lookupFeatures.AnyEnabledOn(checkedFeatures);
                        }

                        if (!isEnabled || iterator.ShouldIgnore(data))
                        {
                            continue;
                        }

                        // As in HarfBuzz, no lookup applies to the run after a nested lookup reached a limit.
                        if (collection.ShapingFailed)
                        {
                            goto EndLookups;
                        }

                        updated |= lookupTable.TryUpdatePosition(fontMetrics, this, collection, lookupFeatures, i, end - i, out next);
                    }
                }
            }

            EndLookups:
            collection.SetRun(0, collection.Count);
            if (shaper.MarkZeroingMode == MarkZeroingMode.PostGpos)
            {
                ZeroMarkAdvances(fontMetrics, collection, index, count);
            }

            FixCursiveAttachment(collection, index, count);
            FixMarkAttachment(collection, index, count);
            if (reversed)
            {
                collection.ReverseGlyphs(index, count);
            }

            UpdatePositions(fontMetrics, collection, index, count);
        }

        return updated;
    }

    /// <summary>
    /// Gets a value indicating whether the table positions text of the script. When it does not, the text is
    /// positioned as in a font without GPOS. See <see cref="ShaperFactory.NeedsOwnGposScript"/>.
    /// </summary>
    /// <param name="script">The script of the text.</param>
    /// <returns><see langword="true"/> if the table positions the text.</returns>
    public bool PositionsScript(ScriptClass script)
        => !ShaperFactory.NeedsOwnGposScript(script) || this.HasScriptOf(script);

    /// <summary>
    /// Gets a value indicating whether the table has a feature for the text: the language system that it uses for the
    /// script and the language lists the feature, and the caller did not turn the feature off. As in HarfBuzz, a feature
    /// that is off counts as absent.
    /// </summary>
    /// <param name="script">The script of the text.</param>
    /// <param name="feature">The tag of the feature.</param>
    /// <param name="language">The tag of the language system of the text, or <see langword="null"/> when no language is requested.</param>
    /// <param name="disabled">The tags of the features that the caller turned off.</param>
    /// <returns><see langword="true"/> if the language system lists a feature with the tag and the feature is on.</returns>
    public bool HasFeature(ScriptClass script, Tag feature, Tag? language, IReadOnlyList<Tag> disabled)
    {
        LangSysTable? langSysTable = this.ScriptList?.GetLangSys(script, language);
        if (langSysTable is null || LookupFeatures.IsDisabled(disabled, feature))
        {
            return false;
        }

        FeatureTable[] features = this.FeatureList.FeatureTables;
        foreach (ushort index in langSysTable.FeatureIndices)
        {
            if (index < features.Length && features[index].FeatureTag == feature)
            {
                return true;
            }
        }

        return false;
    }

    private bool HasScriptOf(ScriptClass script)
    {
        if (this.ScriptList is null)
        {
            return false;
        }

        foreach (Tag tag in OpenTypeScriptTags.GetTags(script))
        {
            if (this.ScriptList.ContainsKey(tag))
            {
                return true;
            }
        }

        return false;
    }

    private static void FixCursiveAttachment(GlyphPositioningCollection collection, int index, int count)
    {
        for (int i = index; i < index + count; i++)
        {
            PropagateCursiveOffset(collection, i, index, count, MaxCursiveNesting);
        }
    }

    /// <summary>
    /// Adds the offset of the glyph that a glyph is cursively attached to, once that glyph has its own, as HarfBuzz
    /// does and with its nesting limit.
    /// </summary>
    private static void PropagateCursiveOffset(GlyphPositioningCollection collection, int i, int index, int count, int nesting)
    {
        GlyphShapingData data = collection[i];
        int chain = data.CursiveAttachment;
        if (chain == 0)
        {
            return;
        }

        data.CursiveAttachment = 0;
        int j = i + chain;
        if (j < index || j >= index + count || nesting == 0)
        {
            return;
        }

        PropagateCursiveOffset(collection, j, index, count, nesting - 1);

        GlyphShapingData parent = collection[j];
        if (!data.IsInUprightRun)
        {
            data.Bounds.Y += parent.Bounds.Y;
        }
        else
        {
            // As in HarfBuzz, which adds the offset of the parent from its horizontal origin.
            data.Bounds.X += parent.Bounds.X - AdvancedTypographicUtils.Round(collection.GetMetrics(j).VerticalOrigin.X);
        }
    }

    private static void FixMarkAttachment(GlyphPositioningCollection collection, int index, int count)
    {
        if (!HasAttachedMark(collection, index, count))
        {
            return;
        }

        // The advances from the start of the run to each glyph, so that a mark adds those up to its base in one step,
        // however many marks share the base. As in HarfBuzz, a default-ignorable glyph has no advance by now.
        using Buffer<int> widthsBuffer = new(count + 1);
        using Buffer<int> heightsBuffer = new(count + 1);
        Span<int> widths = widthsBuffer.GetSpan();
        Span<int> heights = heightsBuffer.GetSpan();
        widths[0] = 0;
        heights[0] = 0;
        for (int i = 0; i < count; i++)
        {
            GlyphShapingData data = collection[i + index];
            bool advances = !data.IsDefaultIgnorable;
            widths[i + 1] = widths[i] + (advances ? data.Bounds.Width : 0);
            heights[i + 1] = heights[i] + (advances ? data.Bounds.Height : 0);
        }

        for (int i = 0; i < count; i++)
        {
            int currentIndex = i + index;
            GlyphShapingData data = collection[currentIndex];
            if (data.MarkAttachment != -1)
            {
                // The mark took the offset of its base across the line when it attached. As in HarfBuzz 15.0.0, it
                // follows the base along the line only.
                int j = data.MarkAttachment;
                GlyphShapingData baseData = collection[j];
                if (data.IsInUprightRun)
                {
                    // Anchors are in the coordinates of each glyph, whose origin an upright glyph does not sit on. The
                    // offset of the mark is from its own vertical origin, so it moves by how far that is from the base's.
                    float origin = collection.GetMetrics(currentIndex).VerticalOrigin.Y - collection.GetMetrics(j).VerticalOrigin.Y;
                    data.Bounds.Y += baseData.Bounds.Y + AdvancedTypographicUtils.Round(origin);
                }
                else
                {
                    data.Bounds.X += baseData.Bounds.X;
                }

                // The advance height goes down the line, against y, and an upright glyph runs from left to right. The
                // glyphs of a run that is shaped in reverse are in the order that it is shaped in here.
                if (data.ShapingDirection == TextDirection.LeftToRight)
                {
                    data.Bounds.X -= widths[i] - widths[j - index];
                    data.Bounds.Y += heights[i] - heights[j - index];
                }
                else
                {
                    data.Bounds.X += widths[i + 1] - widths[j + 1 - index];
                    data.Bounds.Y -= heights[i + 1] - heights[j + 1 - index];
                }
            }
        }
    }

    private static bool HasAttachedMark(GlyphPositioningCollection collection, int index, int count)
    {
        for (int i = index; i < index + count; i++)
        {
            if (collection[i].MarkAttachment != -1)
            {
                return true;
            }
        }

        return false;
    }

    private static void ZeroMarkAdvances(FontMetrics fontMetrics, GlyphPositioningCollection collection, int index, int count)
    {
        for (int i = 0; i < count; i++)
        {
            int currentIndex = i + index;
            GlyphShapingData data = collection[currentIndex];
            if (collection.ShouldProcess(fontMetrics, currentIndex) && AdvancedTypographicUtils.IsMarkGlyph(fontMetrics, data))
            {
                data.Bounds.Width = 0;
                data.Bounds.Height = 0;
            }
        }
    }

    // As in HarfBuzz, whose buffer stays in error after GSUB went past the nesting limit or the operation budget, GPOS
    // applies no lookup to the run. Only the glyphs of the font count, since each font substitutes its own glyphs.
    private static bool SubstitutionFailed(FontMetrics fontMetrics, GlyphPositioningCollection collection, int index, int count)
    {
        for (int i = index; i < index + count; i++)
        {
            if (collection.ShouldProcess(fontMetrics, i) && collection[i].SubstitutionFailed)
            {
                return true;
            }
        }

        return false;
    }

    private static void UpdatePositions(FontMetrics fontMetrics, GlyphPositioningCollection collection, int index, int count)
    {
        for (int i = 0; i < count; i++)
        {
            int currentIndex = i + index;
            collection.UpdatePosition(fontMetrics, currentIndex);
        }
    }

    // KerningMode.None promises no kerning. HarfBuzz still applies a required kern feature, but here the caller's
    // explicit request wins, so a font that makes kern or vkrn its required feature is not kerned then.
    private bool RequiredFeatureIsKerning(ScriptClass script, Tag? language)
    {
        LangSysTable? langSysTable = this.ScriptList?.GetLangSys(script, language);
        if (langSysTable is null || langSysTable.RequiredFeatureIndex >= this.FeatureList.FeatureTables.Length)
        {
            return false;
        }

        Tag tag = this.FeatureList.FeatureTables[langSysTable.RequiredFeatureIndex].FeatureTag;
        return tag == KernTag || tag == VKernTag;
    }
}
