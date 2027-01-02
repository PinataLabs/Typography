// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System;
using System.Collections;
using System.Collections.Generic;

namespace PinataLabs.Typography.Tables.AdvancedTypographic;

/// <summary>
/// The features of a glyph, in the order in which the shaper assigned them. A list does not change, so the glyphs that a
/// shaper gives the same features share one. A feature can be in the list twice, as when a caller turns on a joining form
/// that the Arabic shaper also assigns, so a change to a feature changes its first entry only.
/// </summary>
internal sealed class GlyphFeatures : IReadOnlyList<TagEntry>
{
    private readonly TagEntry[] entries;

    private GlyphFeatures(TagEntry[] entries) => this.entries = entries;

    /// <summary>
    /// Gets the list of a glyph that no shaper assigned a feature.
    /// </summary>
    public static GlyphFeatures None { get; } = new([]);

    /// <inheritdoc/>
    public int Count => this.entries.Length;

    /// <inheritdoc/>
    public TagEntry this[int index] => this.entries[index];

    /// <summary>
    /// Gets the features as a span.
    /// </summary>
    /// <returns>The features.</returns>
    public ReadOnlySpan<TagEntry> AsSpan() => this.entries;

    /// <summary>
    /// Gets a list with more features after those of this one.
    /// </summary>
    /// <param name="added">The features to add.</param>
    /// <returns>The list.</returns>
    public GlyphFeatures With(ReadOnlySpan<TagEntry> added)
    {
        TagEntry[] all = new TagEntry[this.entries.Length + added.Length];
        this.entries.CopyTo(all, 0);
        added.CopyTo(all.AsSpan(this.entries.Length));
        return new(all);
    }

    /// <summary>
    /// Gets a list whose first entry of a feature is on or off.
    /// </summary>
    /// <param name="feature">The tag of the feature.</param>
    /// <param name="enabled">Whether the feature is on.</param>
    /// <returns>The list, which is this one when the change makes no difference.</returns>
    public GlyphFeatures With(Tag feature, bool enabled)
    {
        int index = this.IndexOf(feature);
        if (index < 0 || this.entries[index].Enabled == enabled)
        {
            return this;
        }

        TagEntry[] changed = this.entries.AsSpan().ToArray();
        changed[index].Enabled = enabled;
        return new(changed);
    }

    /// <summary>
    /// Gets a value indicating whether a feature is in the list, on or off.
    /// </summary>
    /// <param name="feature">The tag of the feature.</param>
    /// <returns><see langword="true"/> if the feature is in the list.</returns>
    public bool Contains(Tag feature) => this.IndexOf(feature) >= 0;

    /// <summary>
    /// Gets a value indicating whether an entry of a feature is on.
    /// </summary>
    /// <param name="feature">The tag of the feature.</param>
    /// <returns><see langword="true"/> if an entry of the feature is on.</returns>
    public bool IsEnabled(Tag feature)
    {
        foreach (TagEntry entry in this.entries)
        {
            if (entry.Enabled && entry.Tag == feature)
            {
                return true;
            }
        }

        return false;
    }

    /// <inheritdoc/>
    public IEnumerator<TagEntry> GetEnumerator() => ((IEnumerable<TagEntry>)this.entries).GetEnumerator();

    /// <inheritdoc/>
    IEnumerator IEnumerable.GetEnumerator() => this.GetEnumerator();

    private int IndexOf(Tag feature)
    {
        for (int i = 0; i < this.entries.Length; i++)
        {
            if (this.entries[i].Tag == feature)
            {
                return i;
            }
        }

        return -1;
    }
}
