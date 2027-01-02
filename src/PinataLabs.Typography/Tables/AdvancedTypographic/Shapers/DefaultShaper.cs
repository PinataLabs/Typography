// Copyright (c) Six Labors.
// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using PinataLabs.Typography.Unicode;

namespace PinataLabs.Typography.Tables.AdvancedTypographic.Shapers;

/// <summary>
/// Default shaper, which will be applied to all glyphs.
/// Based on fontkit: <see href="https://github.com/foliojs/fontkit/blob/master/src/opentype/shapers/DefaultShaper.js"/>
/// </summary>
internal class DefaultShaper : BaseShaper
{
    protected static readonly Tag RvnrTag = Tag.Parse("rvrn");

    protected static readonly Tag LtraTag = Tag.Parse("ltra");

    protected static readonly Tag LtrmTag = Tag.Parse("ltrm");

    protected static readonly Tag RtlaTag = Tag.Parse("rtla");

    protected static readonly Tag RtlmTag = Tag.Parse("rtlm");

    protected static readonly Tag FracTag = Tag.Parse("frac");

    protected static readonly Tag NumrTag = Tag.Parse("numr");

    protected static readonly Tag DnomTag = Tag.Parse("dnom");

    protected static readonly Tag RandTag = Tag.Parse("rand");

    protected static readonly Tag CcmpTag = Tag.Parse("ccmp");

    protected static readonly Tag LoclTag = Tag.Parse("locl");

    protected static readonly Tag RligTag = Tag.Parse("rlig");

    protected static readonly Tag MarkTag = Tag.Parse("mark");

    protected static readonly Tag MkmkTag = Tag.Parse("mkmk");

    protected static readonly Tag CaltTag = Tag.Parse("calt");

    protected static readonly Tag CligTag = Tag.Parse("clig");

    protected static readonly Tag LigaTag = Tag.Parse("liga");

    protected static readonly Tag RcltTag = Tag.Parse("rclt");

    protected static readonly Tag CursTag = Tag.Parse("curs");

    protected static readonly Tag KernTag = Tag.Parse("kern");

    protected static readonly Tag DistTag = Tag.Parse("dist");

    protected static readonly Tag AbvmTag = Tag.Parse("abvm");

    protected static readonly Tag BlwmTag = Tag.Parse("blwm");

    protected static readonly Tag VertTag = Tag.Parse("vert");

    protected static readonly Tag VKernTag = Tag.Parse("vkrn");

    protected static readonly Tag VrtrTag = Tag.Parse("vrtr");

    protected static readonly Tag Vrt2Tag = Tag.Parse("vrt2");

    private static readonly Tag[] LeftToRightFeatures = [LtraTag, LtrmTag];

    private static readonly Tag[] RightToLeftFeatures = [RtlaTag, RtlmTag];

    // Every shaper of HarfBuzz applies abvm and blwm, in horizontal and in vertical text, so a font whose only script is
    // DFLT can place the marks of a script that has a shaper of its own.
    private static readonly Tag[] CommonFeatures = [CcmpTag, LoclTag, RligTag, MarkTag, MkmkTag, AbvmTag, BlwmTag];

    // Every shaper of HarfBuzz applies dist too, to horizontal text only.
    private static readonly Tag[] HorizontalFeatures = [.. CommonFeatures, CaltTag, CligTag, LigaTag, RcltTag, CursTag, KernTag, DistTag];

    // Rotated glyphs in vertical mixed layout get `vrtr`. Its glyphs are designed to be rotated by the layout engine, so
    // they are still rotated synthetically. See:
    // https://learn.microsoft.com/en-us/typography/opentype/spec/features_uz#tag-vrtr
    private static readonly Tag[] RotatedFeatures = [.. HorizontalFeatures, VrtrTag];

    // We only apply `vert` feature.See:
    // https://github.com/harfbuzz/harfbuzz/commit/d71c0df2d17f4590d5611239577a6cb532c26528
    // https://lists.freedesktop.org/archives/harfbuzz/2013-August/003490.html
    //
    // We really want to find a 'vert' feature if there's any in the font, no matter which script/langsys it is listed (or
    // not) under. See various bugs referenced from:
    // https://github.com/harfbuzz/harfbuzz/issues/63
    private static readonly Tag[] UprightFeatures = [.. CommonFeatures, VertTag];

    private static readonly CodePoint FractionSlash = new(0x2044);

    private static readonly IReadOnlyDictionary<Tag, ManualJoiners> CommonManualJoiners = WithCommonManualJoiners();

    private static readonly Dictionary<Tag, bool> NoFeatureOverrides = [];

    private readonly List<ShapingStage> shapingStages = [];

    private readonly List<PlannedFeature> plannedFeatures = new(32);

    // The features that the glyphs of a range take together, so that they do not get a list for each feature.
    private TagEntry[] rangeFeatures = new TagEntry[32];

    private int rangeFeatureCount;

    // GPOS, and the next text that the shaper is the plan of, mostly give the glyphs the same features as GSUB, so they
    // can share the lists.
    private readonly GlyphFeatureAssigner featureAssigner = new();

    private int rangeStart;

    private int rangeCount;

    private ShapingStage? openStage;

    private readonly KerningMode kerningMode;

    private readonly IReadOnlyList<Tag> featureTags;

    private readonly IReadOnlyDictionary<Tag, ManualJoiners> manualJoiners;

    private readonly IReadOnlyDictionary<Tag, bool> featureOverrides;

    internal DefaultShaper(ScriptClass script, ShapingContext context)
        : this(script, MarkZeroingMode.PostGpos, context)
    {
    }

    protected DefaultShaper(ScriptClass script, MarkZeroingMode markZeroingMode, ShapingContext context)
        : this(script, markZeroingMode, context, CommonManualJoiners)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="DefaultShaper"/> class.
    /// </summary>
    /// <param name="script">The script of the text.</param>
    /// <param name="markZeroingMode">When the advances of marks are zeroed.</param>
    /// <param name="context">The shaping context of the text.</param>
    /// <param name="manualJoiners">
    /// The joiners that the lookups of each feature do not skip, by the tag of the feature. A feature that it does not
    /// list skips them wherever HarfBuzz does by default. Make it with <see cref="WithCommonManualJoiners"/>.
    /// </param>
    /// <param name="featureOverrides">
    /// The features that the shaper turns on (<see langword="true"/>) or off (<see langword="false"/>) whatever the
    /// caller asks for, as the override_features function of a HarfBuzz shaper does. A feature turned on applies to
    /// every glyph, in horizontal and in vertical text.
    /// </param>
    protected DefaultShaper(
        ScriptClass script,
        MarkZeroingMode markZeroingMode,
        ShapingContext context,
        IReadOnlyDictionary<Tag, ManualJoiners> manualJoiners,
        IReadOnlyDictionary<Tag, bool>? featureOverrides = null)
    {
        this.ScriptClass = script;
        this.MarkZeroingMode = markZeroingMode;
        ResolvedFeatures features = context.Features;
        this.kerningMode = features.KerningMode;
        this.featureTags = features.Enabled;
        this.manualJoiners = manualJoiners;
        this.featureOverrides = featureOverrides ?? NoFeatureOverrides;
        this.DisabledFeatureTags = this.featureOverrides.Count == 0
            ? features.Disabled
            : GetDisabledFeatureTags(features.Disabled, this.featureOverrides);
    }

    /// <inheritdoc/>
    public override IReadOnlyList<Tag> DisabledFeatureTags { get; }

    protected override void PlanFeatures(IGlyphShapingCollection collection, int index, int count)
    {
    }

    protected override void PlanPreprocessingFeatures(IGlyphShapingCollection collection, int index, int count)
    {
        // Add variation Features. They choose the glyphs that every later lookup sees.
        this.AddFeature(collection, index, count, RvnrTag);
        this.EndStage();

        // Add directional features.
        int next;
        for (int i = index; i < index + count; i = next)
        {
            TextDirection direction = collection[i].Direction;
            next = i + 1;
            while (next < index + count && collection[next].Direction == direction)
            {
                next++;
            }

            this.AddFeatures(collection, i, next - i, direction == TextDirection.LeftToRight ? LeftToRightFeatures : RightToLeftFeatures);
        }

        // HarfBuzz plans the automatic fractions here. AssignAutomaticFractions gives them to the glyphs around a slash.
        this.AddFeature(collection, index, 0, FracTag);
        this.AddFeature(collection, index, 0, NumrTag);
        this.AddFeature(collection, index, 0, DnomTag);

        this.AddFeature(collection, index, count, RandTag);
    }

    protected override void PlanPostprocessingFeatures(IGlyphShapingCollection collection, int index, int count)
    {
        // The choice between horizontal and vertical features is made per glyph so that, in vertical mixed
        // layouts, rotated glyphs keep their horizontal features while upright glyphs get `vert`.
        LayoutMode layoutMode = collection.Context.LayoutMode;
        ReadOnlySpan<Tag> horizontal = layoutMode.IsVerticalMixed() ? RotatedFeatures : HorizontalFeatures;
        int next;
        for (int i = index; i < index + count; i = next)
        {
            bool upright = collection[i].IsInUprightRun;
            next = i + 1;
            while (next < index + count && collection[next].IsInUprightRun == upright)
            {
                next++;
            }

            this.AddFeatures(collection, i, next - i, upright ? UprightFeatures : horizontal);
        }

        // Add user defined features.
        foreach (Tag feature in this.featureTags)
        {
            // `vrt2` supplies pre-rotated glyphs. Glyphs that are rotated synthetically in vertical
            // mixed layout must not get it, or they would be rotated twice.
            if (feature == Vrt2Tag && layoutMode.IsVerticalMixed())
            {
                for (int i = index; i < index + count; i++)
                {
                    if (collection[i].IsInUprightRun)
                    {
                        this.AddFeature(collection, i, 1, feature);
                    }
                }

                continue;
            }

            this.AddFeature(collection, index, count, feature);
        }

        foreach (KeyValuePair<Tag, bool> feature in this.featureOverrides)
        {
            if (feature.Value)
            {
                this.AddFeature(collection, index, count, feature.Key);
            }
        }
    }

    /// <summary>
    /// Replaces each vowel sign of the range that has parts with the glyphs of its parts, as HarfBuzz decomposes such a
    /// sign when it normalizes the text. As there, a sign stays whole when the font lacks one of its parts. With fallback
    /// fonts, a sign that the font lacks is split all the same, where HarfBuzz keeps one .notdef, so that a fallback font
    /// draws each part where the shaper puts it, the part in front of the base before the base.
    /// </summary>
    /// <param name="collection">The glyphs of the text.</param>
    /// <param name="index">The zero-based index of the first glyph of the range.</param>
    /// <param name="count">The number of glyphs in the range.</param>
    /// <param name="decompositions">The parts of each vowel sign, the part in front of the base first.</param>
    protected static void SplitVowelSigns(IGlyphShapingCollection collection, int index, int count, Dictionary<int, int[]> decompositions)
    {
        if (collection is not GlyphSubstitutionCollection substitutionCollection)
        {
            return;
        }

        bool hasFallbackFonts = substitutionCollection.Context.HasFallbackFonts;
        Span<ushort> ids = stackalloc ushort[16];
        for (int i = index + count - 1; i >= index; i--)
        {
            GlyphShapingData data = substitutionCollection[i];
            if (data.IsInClusterWithVariationSelector || !decompositions.TryGetValue(data.CodePoint.Value, out int[]? parts))
            {
                continue;
            }

            FontMetrics fontMetrics = substitutionCollection.GetFontMetrics(data);
            bool hasParts = true;
            for (int j = 0; j < parts.Length; j++)
            {
                hasParts &= fontMetrics.TryGetGlyphId(new CodePoint(parts[j]), out ids[j]) && ids[j] != 0;
            }

            if (!hasParts && (data.GlyphId != 0 || !hasFallbackFonts))
            {
                continue;
            }

            substitutionCollection.Replace(i, ids.Slice(0, parts.Length));
            for (int j = 0; j < parts.Length; j++)
            {
                substitutionCollection[i + j].CodePoint = new(parts[j]);
                substitutionCollection[i + j].IsVowelSignPart = true;
            }
        }
    }

    /// <summary>
    /// Plans a feature in the open stage and assigns it to the glyphs that are not upright in vertical text, as
    /// HarfBuzz applies <c>dist</c> to horizontal text only.
    /// </summary>
    /// <param name="collection">The glyph shaping collection.</param>
    /// <param name="index">The zero-based index of the first glyph.</param>
    /// <param name="count">The number of glyphs.</param>
    /// <param name="feature">The feature to assign.</param>
    protected void AddHorizontalFeature(IGlyphShapingCollection collection, int index, int count, Tag feature)
    {
        // A count of zero plans the feature in the open stage for a run that has only upright glyphs.
        this.AddFeature(collection, index, 0, feature);

        int next;
        for (int i = index; i < index + count; i = next)
        {
            bool upright = collection[i].IsInUprightRun;
            next = i + 1;
            while (next < index + count && collection[next].IsInUprightRun == upright)
            {
                next++;
            }

            if (!upright)
            {
                this.AddFeature(collection, i, next - i, feature);
            }
        }
    }

    private void AddFeatures(IGlyphShapingCollection collection, int index, int count, ReadOnlySpan<Tag> features)
    {
        foreach (Tag feature in features)
        {
            this.AddFeature(collection, index, count, feature);
        }
    }

    protected void AddFeature(
        IGlyphShapingCollection collection,
        int index,
        int count,
        Tag feature,
        bool enabled = true,
        Action<IGlyphShapingCollection, int, int>? preAction = null,
        Action<IGlyphShapingCollection, int, int>? postAction = null)
    {
        if (this.IsKerningOff(feature))
        {
            return;
        }

        if (count > 0)
        {
            if (index != this.rangeStart || count != this.rangeCount)
            {
                this.AssignPlannedFeatures(collection);
                (this.rangeStart, this.rangeCount) = (index, count);
            }

            if (this.rangeFeatureCount == this.rangeFeatures.Length)
            {
                Array.Resize(ref this.rangeFeatures, 2 * this.rangeFeatureCount);
            }

            this.rangeFeatures[this.rangeFeatureCount++] = new(feature, enabled);
        }

        this.PlanFeature(feature, preAction, postAction);
    }

    private bool IsKerningOff(Tag feature) => this.kerningMode == KerningMode.None && (feature == KernTag || feature == VKernTag);

    private void PlanFeature(
        Tag feature,
        Action<IGlyphShapingCollection, int, int>? preAction,
        Action<IGlyphShapingCollection, int, int>? postAction)
    {
        // A feature stays in the stage that first planned it.
        Debug.Assert(!this.IsPlanned || this.HasPlanned(feature), "A planned shaper only assigns features. A new one would change the plan of the runs before.");
        if (this.IsPlanned || this.HasPlanned(feature))
        {
            return;
        }

        if (this.openStage is null || preAction is not null)
        {
            this.openStage = new ShapingStage(this.plannedFeatures, preAction);
            this.shapingStages.Add(this.openStage);
        }

        this.openStage.AddFeature(this.Plan(feature));

        if (postAction is not null)
        {
            this.openStage.SetPostAction(postAction);
            this.openStage = null;
        }
    }

    private bool HasPlanned(Tag feature)
    {
        foreach (PlannedFeature planned in this.plannedFeatures)
        {
            if (planned.Tag == feature)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Ends the current shaping stage. The features added next start a new stage,
    /// so their lookups are applied after all lookups of the features added before.
    /// </summary>
    protected void EndStage() => this.openStage = null;

    /// <summary>
    /// Gets a feature as the shaper plans it, with the joiners that its lookups do not skip.
    /// </summary>
    /// <param name="feature">The tag of the feature.</param>
    /// <returns>The planned feature.</returns>
    protected PlannedFeature Plan(Tag feature)
        => new(
            feature,
            this.manualJoiners.TryGetValue(feature, out ManualJoiners joiners) ? joiners : ManualJoiners.None,
            this.IsPerSyllable(feature),
            Random: feature == RandTag && !this.featureTags.Contains(RandTag));

    /// <summary>
    /// Gets a value indicating whether the GSUB lookups of a feature match only glyphs of the syllable of the glyph that
    /// they apply to.
    /// </summary>
    /// <param name="feature">The tag of the feature.</param>
    /// <returns><see langword="true"/> if the lookups match per syllable.</returns>
    protected virtual bool IsPerSyllable(Tag feature) => false;

    /// <summary>
    /// Gets the joiners that the lookups of each feature do not skip: the given joiners for the given features, and
    /// both joiners for mark and mkmk, as every shaper of HarfBuzz plans them.
    /// </summary>
    /// <param name="joiners">The joiners that the lookups of the features do not skip.</param>
    /// <param name="features">The features.</param>
    /// <returns>The joiners by the tag of the feature.</returns>
    protected static IReadOnlyDictionary<Tag, ManualJoiners> WithCommonManualJoiners(ManualJoiners joiners = ManualJoiners.None, params Tag[] features)
    {
        Dictionary<Tag, ManualJoiners> map = new() { [MarkTag] = ManualJoiners.Both, [MkmkTag] = ManualJoiners.Both };
        foreach (Tag feature in features)
        {
            map[feature] = joiners;
        }

        return map;
    }

    public override IReadOnlyList<ShapingStage> GetShapingStages() => this.shapingStages;

    /// <inheritdoc/>
    public override IReadOnlyList<PlannedFeature> GetPlannedFeatures() => this.plannedFeatures;

    /// <inheritdoc/>
    protected sealed override void AssignPlannedFeatures(IGlyphShapingCollection collection)
    {
        collection.FeatureAssigner = this.featureAssigner;
        collection.AddShapingFeatures(this.rangeStart, this.rangeCount, this.rangeFeatures.AsSpan(0, this.rangeFeatureCount));
        (this.rangeStart, this.rangeCount, this.rangeFeatureCount) = (0, 0, 0);
    }

    // HarfBuzz overrides the features after it adds those of the caller, so the overrides win.
    private static List<Tag> GetDisabledFeatureTags(IReadOnlyList<Tag> disabledByCaller, IReadOnlyDictionary<Tag, bool> featureOverrides)
    {
        List<Tag> disabled = [];
        foreach (Tag feature in disabledByCaller)
        {
            if (!featureOverrides.ContainsKey(feature))
            {
                disabled.Add(feature);
            }
        }

        foreach (KeyValuePair<Tag, bool> feature in featureOverrides)
        {
            if (!feature.Value)
            {
                disabled.Add(feature.Key);
            }
        }

        return disabled;
    }

    // As HarfBuzz does, a fraction slash with decimal digits on both sides gets frac, the digits before it numr and frac,
    // and the digits after it frac and dnom, when the font has frac, or numr and dnom. In a run shaped from right to left
    // the digits before the slash get dnom and those after it numr.
    protected sealed override void AssignAutomaticFractions(IGlyphShapingCollection collection, int index, int count)
    {
        if (collection is not GlyphSubstitutionCollection substitutionCollection)
        {
            return;
        }

        int end = index + count;
        for (int i = index; i < end; i++)
        {
            GlyphShapingData slash = substitutionCollection[i];
            if (slash.CodePoint != FractionSlash)
            {
                continue;
            }

            int first = i;
            while (first > index && CodePoint.IsDigit(substitutionCollection[first - 1].CodePoint))
            {
                first--;
            }

            int last = i + 1;
            while (last < end && CodePoint.IsDigit(substitutionCollection[last].CodePoint))
            {
                last++;
            }

            if (first == i || last == i + 1 || !this.HasFractionFeatures(substitutionCollection.GetFontMetrics(slash), ShapingRunEnumerator.GetContext(collection, i).Language))
            {
                continue;
            }

            bool forward = slash.ShapingDirection == TextDirection.LeftToRight;
            Tag before = forward ? NumrTag : DnomTag;
            Tag after = forward ? DnomTag : NumrTag;
            for (int j = first; j < last; j++)
            {
                collection.AddShapingFeature(j, new(FracTag, true));
                if (j != i)
                {
                    collection.AddShapingFeature(j, new(j < i ? before : after, true));
                }
            }

            i = last - 1;
        }
    }

    private bool HasFractionFeatures(FontMetrics fontMetrics, Tag? language)
    {
        GSubTable gsub = fontMetrics.GetGSubTable();
        GPosTable? gpos = fontMetrics.GetGPosTable();
        bool Has(Tag feature)
            => gsub.TryGetFeatureLookups(in feature, this.ScriptClass, language, this.DisabledFeatureTags, out _)
            || gpos?.HasFeature(this.ScriptClass, feature, language, this.DisabledFeatureTags) == true;

        return Has(FracTag) || (Has(NumrTag) && Has(DnomTag));
    }
}
