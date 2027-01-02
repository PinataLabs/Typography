// Copyright (c) Six Labors.
// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using PinataLabs.Typography.Tables.AdvancedTypographic.GSub;
using PinataLabs.Typography.Tables.AdvancedTypographic.Shapers;
using PinataLabs.Typography.Tables.Variations;
using PinataLabs.Typography.Unicode;

namespace PinataLabs.Typography.Tables.AdvancedTypographic;

/// <summary>
/// The Glyph Substitution (GSUB) table provides data for substitution of glyphs for appropriate rendering of scripts,
/// such as cursively-connecting forms in Arabic script, or for advanced typographic effects, such as ligatures.
/// <see href="https://docs.microsoft.com/en-us/typography/opentype/spec/gsub"/>
/// </summary>
internal class GSubTable : Table
{
    internal const string TableName = "GSUB";

    private readonly FeatureVariationsTable? featureVariations;
    private readonly LookupCache lookups;

    public GSubTable(ScriptList? scriptList, FeatureListTable featureList, LookupListTable lookupList, FeatureVariationsTable? featureVariations = null)
    {
        this.ScriptList = scriptList;
        this.FeatureList = featureList;
        this.LookupList = lookupList;
        this.featureVariations = featureVariations;
        this.lookups = new(scriptList, featureList, lookupList.LookupTables.Length, positioning: false);
    }

    public ScriptList? ScriptList { get; }

    public FeatureListTable FeatureList { get; }

    public LookupListTable LookupList { get; }

    /// <summary>
    /// Creates the table that stands for the GSUB table of a font that has none. The shaper of each script still
    /// runs on it, because a shaper also composes, decomposes and reorders glyphs without a lookup, as in HarfBuzz.
    /// </summary>
    /// <returns>A table with no script, feature or lookup.</returns>
    public static GSubTable CreateEmpty() => new(null, FeatureListTable.CreateEmpty(), LookupListTable.CreateEmpty());

    public static GSubTable? Load(FontReader fontReader)
    {
        if (!fontReader.TryGetReaderAtTablePosition(TableName, out BigEndianBinaryReader? binaryReader))
        {
            return null;
        }

        GSubTable table;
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
        return featureVariations is null ? table : new GSubTable(table.ScriptList, table.FeatureList, table.LookupList, featureVariations);
    }

    /// <summary>
    /// Gets the table as it substitutes glyphs for an instance of a variable font: the feature tables of the first
    /// FeatureVariations record whose conditions hold for the coordinates stand in for those of the FeatureList.
    /// </summary>
    /// <param name="coordinates">The normalised coordinates of the instance as F2Dot14 values, in <c>fvar</c> order.</param>
    /// <param name="scalars">The scalars of the GDEF Item Variation Store for the instance.</param>
    /// <returns>This table when no record holds, or else a table that shares its scripts and lookups.</returns>
    public GSubTable ForCoordinates(ReadOnlySpan<short> coordinates, in ItemVariationScalars scalars)
    {
        FeatureListTable? featureList = this.featureVariations?.Select(this.FeatureList, coordinates, scalars);
        return featureList is null ? this : new GSubTable(this.ScriptList, featureList, this.LookupList);
    }

    internal static GSubTable Load(BigEndianBinaryReader reader) => Load(reader, out _);

    private static GSubTable Load(BigEndianBinaryReader reader, out uint featureVariationsOffset)
    {
        // GSUB Header, Version 1.0
        // +----------+-------------------+-----------------------------------------------------------+
        // | Type     | Name              | Description                                               |
        // +==========+===================+===========================================================+
        // | uint16   | majorVersion      | Major version of the GSUB table, = 1                      |
        // +----------+-------------------+-----------------------------------------------------------+
        // | uint16   | minorVersion      | Minor version of the GSUB table, = 0                      |
        // +----------+-------------------+-----------------------------------------------------------+
        // | Offset16 | scriptListOffset  | Offset to ScriptList table, from beginning of GSUB table  |
        // +----------+-------------------+-----------------------------------------------------------+
        // | Offset16 | featureListOffset | Offset to FeatureList table, from beginning of GSUB table |
        // +----------+-------------------+-----------------------------------------------------------+
        // | Offset16 | lookupListOffset  | Offset to LookupList table, from beginning of GSUB table  |
        // +----------+-------------------+-----------------------------------------------------------+

        // GSUB Header, Version 1.1
        // +----------+-------------------------+-------------------------------------------------------------------------------+
        // | Type     | Name                    | Description                                                                   |
        // +==========+=========================+===============================================================================+
        // | uint16   | majorVersion            | Major version of the GSUB table, = 1                                          |
        // +----------+-------------------------+-------------------------------------------------------------------------------+
        // | uint16   | minorVersion            | Minor version of the GSUB table, = 1                                          |
        // +----------+-------------------------+-------------------------------------------------------------------------------+
        // | Offset16 | scriptListOffset        | Offset to ScriptList table, from beginning of GSUB table                      |
        // +----------+-------------------------+-------------------------------------------------------------------------------+
        // | Offset16 | featureListOffset       | Offset to FeatureList table, from beginning of GSUB table                     |
        // +----------+-------------------------+-------------------------------------------------------------------------------+
        // | Offset16 | lookupListOffset        | Offset to LookupList table, from beginning of GSUB table                      |
        // +----------+-------------------------+-------------------------------------------------------------------------------+
        // | Offset32 | featureVariationsOffset | Offset to FeatureVariations table, from beginning of GSUB table (may be NULL) |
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

        return new GSubTable(scriptList, featureList, lookupList);
    }

    public void ApplySubstitution(FontMetrics fontMetrics, GlyphSubstitutionCollection collection)
    {
        // Set max constraints to prevent OutOfMemoryException or infinite loops from attacks.
        int maxCount = AdvancedTypographicUtils.GetMaxAllowableShapingCollectionCount(collection.Count);

        // Shapers must query the font that is actually being shaped, not the font of the text run.
        collection.FontMetrics = fontMetrics;

        // A run ends where the orientation changes, which is known for a Tr glyph only once the vert lookups are probed.
        this.ResolveVerticalForms(fontMetrics, collection);
        collection.ResolveRunOrientations();

        ShapingRunEnumerator runs = new(collection);
        while (runs.MoveNext() && runs.Start < maxCount)
        {
            // The runs of each script have a shaper of their own, so that the shapers of different scripts do not interfere.
            ScriptClass script = runs.Script;
            int index = runs.Start;
            ShapingContext context = runs.Context;
            BaseShaper shaper = context.GetPlan(fontMetrics, script, collection[index]);

            // As in HarfBuzz, which shapes each run in a buffer of its own, lookups apply within the run.
            collection.SetRun(index, runs.Count);
            bool reversed = IsShapedInReverse(collection, index, runs.Count, script);
            if (reversed)
            {
                for (int g = index; g < runs.End; g++)
                {
                    collection[g].IsShapedInReverse = true;
                }

                collection.ReverseClusters(index, runs.Count);
            }

            // Plan substitution features for each glyph. A shaper can change the number of glyphs of the run, which
            // the run follows.
            shaper.Plan(collection, index, runs.Count);

            IReadOnlyList<ShapingStage> stages = shaper.GetShapingStages();
            if (stages[0].Lookups is null)
            {
                this.SelectLookups(shaper, script, context.Language);
            }

            // A stage can delete every glyph of the run, which leaves nothing for the later stages.
            for (int s = 0; s < stages.Count && runs.Count > 0; s++)
            {
                ShapingStage stage = stages[s];
                stage.PreProcessFeatures(collection, index, runs.Count);

                int count = runs.Count;
                this.ApplyLookups(fontMetrics, collection, stage.Lookups!, index, ref count, maxCount);

                stage.PostProcessFeatures(collection, index, runs.Count);
            }

            // GPOS reads it when it positions the glyphs of the run.
            if (collection.ShapingFailed)
            {
                for (int g = collection.RunStart; g < collection.RunEnd; g++)
                {
                    collection[g].SubstitutionFailed = true;
                }
            }

            if (reversed)
            {
                collection.ReverseGlyphs(index, runs.Count);
            }

            collection.SetRun(0, collection.Count);
        }
    }

    /// <summary>
    /// Gets a value indicating whether a run is shaped with its clusters in reverse, as HarfBuzz shapes a horizontal buffer
    /// whose direction is not the one of its script (<c>hb_ensure_native_direction</c>). A run of a right-to-left script
    /// that has digits or regional indicators and no letter runs from left to right of its own accord.
    /// </summary>
    private static bool IsShapedInReverse(GlyphSubstitutionCollection collection, int start, int count, ScriptClass script)
    {
        GlyphShapingData first = collection[start];
        if (first.IsInUprightRun
            || AdvancedTypographicUtils.GetHorizontalDirection(script) is not TextDirection native
            || first.Direction == native)
        {
            return false;
        }

        if (native == TextDirection.LeftToRight)
        {
            return true;
        }

        bool hasNumber = false;
        for (int i = start; i < start + count; i++)
        {
            CodePoint codePoint = collection[i].CodePoint;
            if (CodePoint.IsLetter(codePoint))
            {
                return true;
            }

            hasNumber |= CodePoint.IsDigit(codePoint) || UnicodeUtility.IsInRangeInclusive((uint)codePoint.Value, 0x1F1E6, 0x1F1FF);
        }

        return !hasNumber;
    }

    /// <summary>
    /// Resolves, once per glyph and before any features are planned, whether each <c>Tr</c> (transform-rotate)
    /// glyph in a vertical mixed layout has a vertical form in this font. Glyphs the <c>vert</c> feature
    /// substitutes are laid out upright; the others stay rotated and are shaped like any horizontal glyph.
    /// </summary>
    private void ResolveVerticalForms(FontMetrics fontMetrics, GlyphSubstitutionCollection collection)
    {
        if (!collection.Context.LayoutMode.IsVerticalMixed())
        {
            return;
        }

        // The orientations are not resolved yet, so these runs do not split by them. Each glyph is probed alone, with the
        // script of its script run.
        ShapingRunEnumerator runs = ShapingRunEnumerator.ByScriptAndDirection(collection);
        while (runs.MoveNext())
        {
            ScriptClass script = runs.Script;
            ShapingContext context = runs.Context;
            IReadOnlyList<Tag> disabledFeatures = context.GetPlan(fontMetrics, script, collection[runs.Start]).DisabledFeatureTags;
            this.ResolveVerticalForms(fontMetrics, collection, runs.Start, runs.End, script, context.Language, disabledFeatures);
        }
    }

    private void ResolveVerticalForms(
        FontMetrics fontMetrics,
        GlyphSubstitutionCollection collection,
        int start,
        int end,
        ScriptClass script,
        Tag? language,
        IReadOnlyList<Tag> disabledFeatures)
    {
        Tag vert = Tag.Parse("vert");
        PlannedFeature[] vertOnly = [new(vert)];
        if (!this.TryGetFeatureLookups(vert, script, language, disabledFeatures, out _))
        {
            return;
        }

        for (int i = start; i < end; i++)
        {
            GlyphShapingData data = collection[i];
            if (data.HasVerticalForm || CodePoint.GetVerticalOrientationType(data.CodePoint) != VerticalOrientationType.TransformRotate)
            {
                continue;
            }

            // Probe the vert lookups with the glyph on its own.
            GlyphSubstitutionCollection probe = new(collection.Context) { FontMetrics = fontMetrics };
            probe.AddGlyph(data.GlyphId, data.CodePoint, data.Direction, data.TextRun, 0, data.Cluster, data.Grapheme);
            probe.AddShapingFeature(0, new TagEntry(vert, true));

            int probeCount = 1;
            this.ApplyFeatures(fontMetrics, probe, vertOnly, disabledFeatures, false, script, 0, ref probeCount, AdvancedTypographicUtils.GetMaxAllowableShapingCollectionCount(1));
            data.HasVerticalForm = probe[0].GlyphId != data.GlyphId;
        }
    }

    /// <summary>
    /// Applies the lookups of all the given features in LookupList order, as the OpenType specification
    /// requires. Each lookup is applied only to the glyphs that have a feature which references it, and
    /// the lookups of the required feature, when included, to every glyph. The lookups of the disabled features do not
    /// apply.
    /// </summary>
    internal void ApplyFeatures(
        FontMetrics fontMetrics,
        GlyphSubstitutionCollection collection,
        IReadOnlyList<PlannedFeature> features,
        IReadOnlyList<Tag> disabledFeatures,
        bool withRequiredFeature,
        ScriptClass current,
        int index,
        ref int count,
        int maxCount)
    {
        features = LookupFeatures.WithoutDisabled(features, disabledFeatures);
        Tag? language = ShapingRunEnumerator.GetContext(collection, index).Language;
        if (this.lookups.TryGetLookups(features, current, language, withRequiredFeature, out List<(ushort Index, LookupFeatures Features)>? lookups))
        {
            this.ApplyLookups(fontMetrics, collection, lookups, index, ref count, maxCount);
        }
    }

    private void SelectLookups(BaseShaper shaper, ScriptClass script, Tag? language)
    {
        IReadOnlyList<ShapingStage> stages = shaper.GetShapingStages();
        int requiredFeatureStage = LookupFeatures.GetRequiredFeatureStage(this.ScriptList, this.FeatureList, script, language, stages);
        for (int i = 0; i < stages.Count; i++)
        {
            IReadOnlyList<PlannedFeature> features = LookupFeatures.WithoutDisabled(stages[i].Features, shaper.DisabledFeatureTags);
            stages[i].Lookups = this.lookups.TryGetLookups(features, script, language, i == requiredFeatureStage, out List<(ushort Index, LookupFeatures Features)>? lookups) ? lookups : [];
        }
    }

    private void ApplyLookups(
        FontMetrics fontMetrics,
        GlyphSubstitutionCollection collection,
        List<(ushort Index, LookupFeatures Features)> lookups,
        int index,
        ref int count,
        int maxCount)
    {
        if (lookups.Count == 0)
        {
            return;
        }

        SkippingGlyphIterator iterator = new(fontMetrics, collection, index, default);
        GlyphSetDigest runDigest = GetDigest(collection, index, count);
        foreach ((ushort lookupIndex, LookupFeatures lookupFeatures) in lookups)
        {
            LookupTable lookupTable = this.LookupList.LookupTables[lookupIndex];
            if (!lookupTable.Digest.MayIntersect(runDigest))
            {
                continue;
            }

            iterator.Reset(index, lookupTable.LookupFlags);
            GlyphFilter filter = new(lookupTable, lookupFeatures, iterator);
            bool updated = false;
            if (lookupTable.IsReverse)
            {
                // A reverse chaining lookup runs from the last glyph to the first, so that the glyph it substitutes
                // can be the lookahead of the glyph before it. It substitutes one glyph for one.
                for (int i = index + count - 1; i >= index; i--)
                {
                    if (!filter.CanApply(collection[i]))
                    {
                        continue;
                    }

                    if (collection.ShapingFailed)
                    {
                        return;
                    }

                    updated |= lookupTable.TrySubstitution(fontMetrics, this, collection, lookupFeatures, i, count - (i - index), out _);
                }
            }
            else
            {
                int next;
                for (int i = index; i < index + count; i = next)
                {
                    next = i + 1;
                    if (!filter.CanApply(collection[i]))
                    {
                        continue;
                    }

                    if (collection.Count >= maxCount || collection.ShapingFailed)
                    {
                        return;
                    }

                    int collectionCount = collection.Count;
                    updated |= lookupTable.TrySubstitution(fontMetrics, this, collection, lookupFeatures, i, count - (i - index), out next);

                    count += collection.Count - collectionCount;
                }
            }

            if (updated)
            {
                runDigest = GetDigest(collection, index, count);
            }
        }
    }

    private static GlyphSetDigest GetDigest(GlyphSubstitutionCollection collection, int index, int count)
    {
        GlyphSetDigest digest = default;
        for (int i = index; i < index + count; i++)
        {
            digest.Add(collection[i].GlyphId);
        }

        return digest;
    }

    /// <summary>
    /// Gets the lookups that a feature references in the language system of the text, which tells whether the font has
    /// the feature for the text. A feature that the caller turned off has none, as in HarfBuzz, which does not plan it.
    /// </summary>
    /// <param name="feature">The tag of the feature.</param>
    /// <param name="script">The script of the text.</param>
    /// <param name="language">The tag of the language system of the text, or <see langword="null"/> when no language is requested.</param>
    /// <param name="disabled">The tags of the features that the caller turned off.</param>
    /// <param name="value">The lookups, when the feature references any.</param>
    /// <returns><see langword="true"/> when the feature is on and references a lookup.</returns>
    internal bool TryGetFeatureLookups(
        in Tag feature,
        ScriptClass script,
        Tag? language,
        IReadOnlyList<Tag> disabled,
        [NotNullWhen(true)] out List<(ushort Index, LookupFeatures Features)>? value)
        => this.TryGetFeatureLookups([feature], script, language, disabled, out value);

    /// <summary>
    /// Gets the lookups that any of the features references in the language system of the text.
    /// </summary>
    /// <param name="stageFeatures">The tags of the features.</param>
    /// <param name="script">The script of the text.</param>
    /// <param name="language">The tag of the language system of the text, or <see langword="null"/> when no language is requested.</param>
    /// <param name="disabled">The tags of the features that the caller turned off, which have no lookups.</param>
    /// <param name="value">The lookups, when a feature that is on references any.</param>
    /// <returns><see langword="true"/> when a feature that is on references a lookup.</returns>
    internal bool TryGetFeatureLookups(
        IReadOnlyList<Tag> stageFeatures,
        ScriptClass script,
        Tag? language,
        IReadOnlyList<Tag> disabled,
        [NotNullWhen(true)] out List<(ushort Index, LookupFeatures Features)>? value)
    {
        PlannedFeature[] features = new PlannedFeature[stageFeatures.Count];
        for (int i = 0; i < features.Length; i++)
        {
            features[i] = new(stageFeatures[i]);
        }

        return this.lookups.TryGetLookups(LookupFeatures.WithoutDisabled(features, disabled), script, language, false, out value);
    }

    /// <summary>
    /// Gets a value indicating whether a lookup of a feature may start at one of the glyphs, as its coverage tells.
    /// </summary>
    /// <param name="feature">The feature.</param>
    /// <param name="script">The script of the text.</param>
    /// <param name="language">The tag of the language system of the text, or <see langword="null"/> when no language is requested.</param>
    /// <param name="disabled">The tags of the features that the caller turned off, which have no lookups.</param>
    /// <param name="glyphs">The glyphs.</param>
    /// <returns><see langword="false"/> when the feature changes none of the glyphs.</returns>
    internal bool MayApplyFeature(PlannedFeature feature, ScriptClass script, Tag? language, IReadOnlyList<Tag> disabled, ReadOnlySpan<GlyphShapingData> glyphs)
    {
        if (!this.lookups.TryGetLookups(LookupFeatures.WithoutDisabled([feature], disabled), script, language, false, out List<(ushort Index, LookupFeatures Features)>? lookups))
        {
            return false;
        }

        foreach ((ushort lookupIndex, _) in lookups)
        {
            foreach (GlyphShapingData glyph in glyphs)
            {
                if (this.LookupList.LookupTables[lookupIndex].Digest.MayContain(glyph.GlyphId))
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>
    /// Gets the tag of the script that the table has for text of a Unicode script. The shaper of the text
    /// depends on it: see <see cref="ShaperFactory"/>.
    /// </summary>
    /// <param name="script">The script of the text.</param>
    /// <returns>
    /// The tag, which can be <c>DFLT</c>, <c>dflt</c> or <c>latn</c>, or the default tag when no script applies.
    /// </returns>
    public Tag GetScriptTag(ScriptClass script)
        => this.ScriptList?.ChooseScript(script)?.ScriptTag ?? default;

    /// <summary>
    /// Tells whether a lookup can apply at a glyph.
    /// </summary>
    private ref struct GlyphFilter(LookupTable lookup, LookupFeatures features, SkippingGlyphIterator iterator)
    {
        private readonly LookupTable lookup = lookup;
        private readonly LookupFeatures features = features;
        private readonly SkippingGlyphIterator iterator = iterator;

        public bool CanApply(GlyphShapingData data)
            => this.lookup.Digest.MayContain(data.GlyphId)
                && this.features.AnyEnabledOn(data.Features)
                && !this.iterator.ShouldIgnore(data);
    }
}
