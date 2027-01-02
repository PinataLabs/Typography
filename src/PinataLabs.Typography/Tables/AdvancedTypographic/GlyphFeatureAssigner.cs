// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System;
using System.Collections.Generic;

namespace PinataLabs.Typography.Tables.AdvancedTypographic;

/// <summary>
/// Changes the features of glyphs. Glyphs with the same features that get the same change share the changed list.
/// </summary>
internal sealed class GlyphFeatureAssigner
{
    // The search is in order, so the bound keeps a text with many different changes from taking quadratic time.
    private const int MaxChanges = 32;

    private (GlyphFeatures From, TagEntry Change, bool Adds, GlyphFeatures To)[]? changes;
    private int count;
    private int next;
    private GlyphFeatures? lastFrom;
    private GlyphFeatures? lastTo;

    /// <summary>
    /// Adds features to the glyphs of a range.
    /// </summary>
    /// <param name="collection">The glyphs.</param>
    /// <param name="index">The zero-based index of the first glyph.</param>
    /// <param name="count">The number of glyphs.</param>
    /// <param name="features">The features to add.</param>
    public void Add(IGlyphShapingCollection collection, int index, int count, ReadOnlySpan<TagEntry> features)
    {
        GlyphFeatures? from = null;
        GlyphFeatures to = GlyphFeatures.None;
        for (int i = index; i < index + count; i++)
        {
            GlyphShapingData data = collection[i];
            if (data.Features != from)
            {
                from = data.Features;
                to = features.Length == 1 ? this.Change(from, features[0], true) : this.Append(from, features);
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

    private GlyphFeatures Append(GlyphFeatures from, ReadOnlySpan<TagEntry> features)
    {
        if (this.lastFrom != from || !this.lastTo!.AsSpan()[from.Count..].SequenceEqual(features))
        {
            this.lastTo = from.With(features);
            this.lastFrom = from;
        }

        return this.lastTo;
    }

    private GlyphFeatures Change(GlyphFeatures from, TagEntry change, bool adds)
    {
        this.changes ??= new (GlyphFeatures, TagEntry, bool, GlyphFeatures)[4];
        for (int i = 0; i < this.count; i++)
        {
            ref (GlyphFeatures From, TagEntry Change, bool Adds, GlyphFeatures To) entry = ref this.changes[i];
            if (entry.From == from && entry.Adds == adds && entry.Change.Equals(change))
            {
                return entry.To;
            }
        }

        GlyphFeatures to = adds ? from.With([change]) : from.With(change.Tag, change.Enabled);
        if (this.count < MaxChanges)
        {
            if (this.count == this.changes.Length)
            {
                Array.Resize(ref this.changes, 2 * this.count);
            }

            this.count++;
        }

        this.changes[this.next] = (from, change, adds, to);
        this.next = (this.next + 1) % MaxChanges;
        return to;
    }
}
