// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System;
using System.Collections.Generic;

namespace PinataLabs.Typography.Tables.AdvancedTypographic;

/// <summary>
/// Changes the features of the glyphs of one collection. Glyphs that share a <see cref="GlyphFeatures"/> and get the same
/// change share the changed one.
/// </summary>
internal struct GlyphFeatureAssigner
{
    private Dictionary<(GlyphFeatures From, TagEntry Change, bool Adds), GlyphFeatures>? changes;

    /// <summary>
    /// Adds features to the glyphs of a range.
    /// </summary>
    /// <param name="collection">The glyphs.</param>
    /// <param name="index">The zero-based index of the first glyph.</param>
    /// <param name="count">The number of glyphs.</param>
    /// <param name="features">The features to add.</param>
    public static void Add(IGlyphShapingCollection collection, int index, int count, ReadOnlySpan<TagEntry> features)
    {
        // The glyphs of a run nearly always have the same features up to here.
        GlyphFeatures? from = null;
        GlyphFeatures to = GlyphFeatures.None;
        for (int i = index; i < index + count; i++)
        {
            GlyphShapingData data = collection[i];
            if (data.Features != from)
            {
                from = data.Features;
                to = from.With(features);
            }

            data.Features = to;
        }
    }

    /// <summary>
    /// Adds a feature to a glyph.
    /// </summary>
    /// <param name="data">The glyph.</param>
    /// <param name="feature">The feature to add.</param>
    public void Add(GlyphShapingData data, TagEntry feature) => this.Change(data, feature, true);

    /// <summary>
    /// Turns a feature of a glyph on or off. A feature that the glyph does not have stays off.
    /// </summary>
    /// <param name="data">The glyph.</param>
    /// <param name="feature">The tag of the feature.</param>
    /// <param name="enabled">Whether the feature is on.</param>
    public void Set(GlyphShapingData data, Tag feature, bool enabled) => this.Change(data, new(feature, enabled), false);

    private void Change(GlyphShapingData data, TagEntry change, bool adds)
    {
        this.changes ??= [];
        (GlyphFeatures, TagEntry, bool) key = (data.Features, change, adds);
        if (!this.changes.TryGetValue(key, out GlyphFeatures? to))
        {
            to = adds ? data.Features.With([change]) : data.Features.With(change.Tag, change.Enabled);
            this.changes.Add(key, to);
        }

        data.Features = to;
    }
}
