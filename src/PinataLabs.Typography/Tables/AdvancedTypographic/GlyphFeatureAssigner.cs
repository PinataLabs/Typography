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
    // A run makes few different changes, so a search in order is faster than a hash. The newest take the place of the
    // oldest, so that the search stays short whatever the text.
    private const int MaxChanges = 32;

    private (GlyphFeatures From, TagEntry Change, bool Adds, GlyphFeatures To)[]? changes;
    private int count;

    /// <summary>
    /// Adds features to the glyphs of a range.
    /// </summary>
    /// <param name="collection">The glyphs.</param>
    /// <param name="index">The zero-based index of the first glyph.</param>
    /// <param name="count">The number of glyphs.</param>
    /// <param name="features">The features to add.</param>
    public void Add(IGlyphShapingCollection collection, int index, int count, ReadOnlySpan<TagEntry> features)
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
                to = features.Length == 1 ? this.Change(from, features[0], true) : from.With(features);
            }

            data.Features = to;
        }
    }

    /// <summary>
    /// Adds a feature to a glyph.
    /// </summary>
    /// <param name="data">The glyph.</param>
    /// <param name="feature">The feature to add.</param>
    public void Add(GlyphShapingData data, TagEntry feature) => data.Features = this.Change(data.Features, feature, true);

    /// <summary>
    /// Turns a feature of a glyph on or off. A feature that the glyph does not have stays off.
    /// </summary>
    /// <param name="data">The glyph.</param>
    /// <param name="feature">The tag of the feature.</param>
    /// <param name="enabled">Whether the feature is on.</param>
    public void Set(GlyphShapingData data, Tag feature, bool enabled) => data.Features = this.Change(data.Features, new(feature, enabled), false);

    private GlyphFeatures Change(GlyphFeatures from, TagEntry change, bool adds)
    {
        this.changes ??= new (GlyphFeatures, TagEntry, bool, GlyphFeatures)[4];
        int known = Math.Min(this.count, MaxChanges);
        for (int i = 0; i < known; i++)
        {
            ref (GlyphFeatures From, TagEntry Change, bool Adds, GlyphFeatures To) entry = ref this.changes[i];
            if (entry.From == from && entry.Adds == adds && entry.Change.Equals(change))
            {
                return entry.To;
            }
        }

        GlyphFeatures to = adds ? from.With([change]) : from.With(change.Tag, change.Enabled);
        if (this.count == this.changes.Length && this.count < MaxChanges)
        {
            Array.Resize(ref this.changes, 2 * this.count);
        }

        this.changes[this.count % MaxChanges] = (from, change, adds, to);
        this.count++;
        return to;
    }
}
