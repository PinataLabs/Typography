// Copyright (c) Six Labors.
// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System;
using PinataLabs.Typography.Tables.AdvancedTypographic;

namespace PinataLabs.Typography;

/// <summary>
/// Defines the contract for glyph shaping collections.
/// </summary>
internal interface IGlyphShapingCollection
{
    /// <summary>
    /// Gets the collection count.
    /// </summary>
    int Count { get; }

    /// <summary>
    /// Gets the shaping context of the glyphs whose text run has none of its own. The contexts of the text runs of one text
    /// have the layout mode, the fallback fonts and the color font support of this one.
    /// </summary>
    ShapingContext Context { get; }

    /// <summary>
    /// Gets or sets the assigner of the features of the glyphs. Planning a run sets it to that of the shaper of the run.
    /// </summary>
    GlyphFeatureAssigner FeatureAssigner { get; set; }

    /// <summary>
    /// Gets the index of the first glyph of the run that the GSUB or GPOS table shapes, which
    /// <see cref="Tables.AdvancedTypographic.ShapingRunEnumerator"/> gives. HarfBuzz shapes each run in a buffer of its
    /// own, so a lookup matches, skips to and attaches only glyphs of the run. Outside a run it is 0.
    /// </summary>
    int RunStart { get; }

    /// <summary>
    /// Gets the index after the last glyph of the run. A substitution that adds or removes glyphs of the run
    /// moves it. Outside a run it is <see cref="Count"/>.
    /// </summary>
    int RunEnd { get; }

    /// <summary>
    /// Gets or sets how many nested lookups of context lookups are being applied, one inside the other. HarfBuzz keeps
    /// the same count and applies no nested lookup past <see cref="AdvancedTypographicUtils.MaxNestingLevel"/>, so a
    /// font whose lookups name themselves does not recurse without end. Setting the run resets it.
    /// </summary>
    int NestingLevel { get; set; }

    /// <summary>
    /// Gets or sets how many more nested lookups of context lookups the run may apply. HarfBuzz gives each buffer the
    /// same budget, which <see cref="AdvancedTypographicUtils.GetMaxAllowableShapingOperationsCount"/> gives for the
    /// length of the run, so a font whose lookups name each other many times shapes in bounded time. Setting the run
    /// resets it.
    /// </summary>
    int OperationsLeft { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether a nested lookup of the script run would have gone past
    /// <see cref="AdvancedTypographicUtils.MaxNestingLevel"/>, or past <see cref="OperationsLeft"/>. HarfBuzz then puts
    /// the buffer in error and applies no further lookup to it, nested or not. Setting the run clears it.
    /// </summary>
    bool ShapingFailed { get; set; }

    /// <summary>
    /// Gets a value indicating whether each glyph has the orientation of its grapheme cluster,
    /// <see cref="GlyphShapingData.IsInUprightRun"/>, which <see cref="ShapingRunEnumerator"/> splits the runs of vertical
    /// mixed text by.
    /// </summary>
    bool AreRunOrientationsResolved { get; }

    /// <summary>
    /// Gets the glyph shaping data at the specified index.
    /// </summary>
    /// <param name="index">The zero-based index of the elements to get.</param>
    /// <returns>The <see cref="GlyphShapingData"/>.</returns>
    GlyphShapingData this[int index] { get; }

    /// <summary>
    /// Adds shaping features to the glyphs of a range, after the features that each glyph has.
    /// </summary>
    /// <param name="index">The zero-based index of the first glyph.</param>
    /// <param name="count">The number of glyphs.</param>
    /// <param name="features">The features to apply.</param>
    void AddShapingFeatures(int index, int count, ReadOnlySpan<TagEntry> features);

    /// <summary>
    /// Adds the shaping feature to the collection which should be applied to the glyph at a specified index.
    /// </summary>
    /// <param name="index">The zero-based index of the element.</param>
    /// <param name="feature">The feature to apply.</param>
    void AddShapingFeature(int index, TagEntry feature);

    /// <summary>
    /// Enables a previously added shaping feature.
    /// </summary>
    /// <param name="index">The zero-based index of the element.</param>
    /// <param name="feature">The feature to enable.</param>
    void EnableShapingFeature(int index, Tag feature);

    /// <summary>
    /// Disables a previously added shaping feature.
    /// </summary>
    /// <param name="index">The zero-based index of the element.</param>
    /// <param name="feature">The feature to disable.</param>
    void DisableShapingFeature(int index, Tag feature);
}
