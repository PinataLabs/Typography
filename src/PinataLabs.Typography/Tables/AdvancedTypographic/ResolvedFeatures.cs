// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System;
using System.Collections.Generic;
using System.Linq;

namespace PinataLabs.Typography.Tables.AdvancedTypographic;

/// <summary>
/// The features that a caller turns on and off for the glyphs of some options, and the kerning that follows from them:
/// <see cref="TextOptions.FeatureTags"/>, each turned on, then <see cref="TextOptions.Features"/>. Each tag is in one
/// list once, in the order of its first entry, with the setting of its last entry.
/// </summary>
internal sealed class ResolvedFeatures : IEquatable<ResolvedFeatures>
{
    private static readonly Tag Kern = Tag.Parse("kern");

    private ResolvedFeatures(IReadOnlyList<Tag> enabled, IReadOnlyList<Tag> disabled, KerningMode kerningMode)
    {
        this.Enabled = enabled;
        this.Disabled = disabled;
        this.KerningMode = kerningMode;
    }

    /// <summary>
    /// Gets the features that the caller turns on.
    /// </summary>
    public IReadOnlyList<Tag> Enabled { get; }

    /// <summary>
    /// Gets the features that the caller turns off, which no shaper applies.
    /// </summary>
    public IReadOnlyList<Tag> Disabled { get; }

    /// <summary>
    /// Gets the kerning mode: <see cref="TextOptions.KerningMode"/>, <see cref="KerningMode.None"/> when the last
    /// <c>kern</c> entry of <see cref="TextOptions.Features"/> turns it off, and <see cref="KerningMode.Standard"/> when it
    /// turns it on over <see cref="KerningMode.None"/>. <see cref="TextOptions.FeatureTags"/> does not change it.
    /// </summary>
    public KerningMode KerningMode { get; }

    /// <summary>
    /// Resolves the features of the options. <see cref="ShapingContext"/> keeps them for the shapers.
    /// </summary>
    /// <param name="options">The options.</param>
    /// <param name="runFeatures">The features of a text run, after those of the options, or <see langword="null"/>.</param>
    /// <returns>The features.</returns>
    public static ResolvedFeatures Of(TextOptions options, IReadOnlyList<ShapingFeature>? runFeatures = null)
        => Of(options.FeatureTags, options.Features, options.KerningMode, runFeatures);

    /// <summary>
    /// Resolves the features of a text.
    /// </summary>
    /// <param name="featureTags">The features that are on, as <see cref="TextOptions.FeatureTags"/>.</param>
    /// <param name="features">The features that are on or off, as <see cref="TextOptions.Features"/>.</param>
    /// <param name="kerningMode">The kerning mode when no feature sets it.</param>
    /// <param name="runFeatures">The features of a text run, after those of the text, or <see langword="null"/>.</param>
    /// <returns>The features.</returns>
    public static ResolvedFeatures Of(
        IReadOnlyList<Tag> featureTags,
        IReadOnlyList<ShapingFeature> features,
        KerningMode kerningMode,
        IReadOnlyList<ShapingFeature>? runFeatures = null)
    {
        if (featureTags.Count == 0 && features.Count == 0 && runFeatures is null or { Count: 0 })
        {
            return new([], [], kerningMode);
        }

        List<Tag> tags = [];
        Dictionary<Tag, bool> settings = [];
        foreach (Tag tag in featureTags)
        {
            Set(tag, true);
        }

        Add(features);
        if (runFeatures is not null)
        {
            Add(runFeatures);
        }

        List<Tag> enabled = [];
        List<Tag> disabled = [];
        foreach (Tag tag in tags)
        {
            (settings[tag] ? enabled : disabled).Add(tag);
        }

        // Only an entry of Features overrides KerningMode. As in 1.0.1, kern in FeatureTags does not turn kerning on.
        bool? kern = LastKern(runFeatures) ?? LastKern(features);
        if (kern == false)
        {
            kerningMode = KerningMode.None;
        }
        else if (kern == true && kerningMode == KerningMode.None)
        {
            kerningMode = KerningMode.Standard;
        }

        return new(enabled, disabled, kerningMode);

        void Add(IReadOnlyList<ShapingFeature> features)
        {
            foreach (ShapingFeature feature in features)
            {
                Set(feature.Tag, feature.Enabled);
            }
        }

        static bool? LastKern(IReadOnlyList<ShapingFeature>? features)
        {
            if (features is null)
            {
                return null;
            }

            for (int i = features.Count - 1; i >= 0; i--)
            {
                if (features[i].Tag == Kern)
                {
                    return features[i].Enabled;
                }
            }

            return null;
        }

        void Set(Tag tag, bool enabled)
        {
            if (!settings.ContainsKey(tag))
            {
                tags.Add(tag);
            }

            settings[tag] = enabled;
        }
    }

    /// <summary>
    /// Gets a value indicating whether these features shape glyphs as the other features do: the same features on, the
    /// same features off, in any order, and the same kerning mode.
    /// </summary>
    /// <param name="other">The other features.</param>
    /// <returns><see langword="true"/> if the features shape alike.</returns>
    public bool Equals(ResolvedFeatures? other)
        => other is not null
        && this.KerningMode == other.KerningMode
        && HaveSameTags(this.Enabled, other.Enabled)
        && HaveSameTags(this.Disabled, other.Disabled);

    /// <summary>
    /// Gets a value indicating whether the features are the same and in the same order, which is the order in which a
    /// shaper plans them. <see cref="Equals(ResolvedFeatures?)"/> ignores the order.
    /// </summary>
    /// <param name="other">The other features.</param>
    /// <returns><see langword="true"/> if the features and their order are the same.</returns>
    public bool EqualsInOrder(ResolvedFeatures other)
        => ReferenceEquals(this, other)
        || (this.KerningMode == other.KerningMode
            && this.Enabled.SequenceEqual(other.Enabled)
            && this.Disabled.SequenceEqual(other.Disabled));

    /// <inheritdoc/>
    public override bool Equals(object? obj) => this.Equals(obj as ResolvedFeatures);

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(this.KerningMode, SumOfHashCodes(this.Enabled), SumOfHashCodes(this.Disabled));

    // Each list has a tag once, so two lists of one length have the same tags when each tag of one is in the other.
    private static bool HaveSameTags(IReadOnlyList<Tag> tags, IReadOnlyList<Tag> other)
    {
        if (tags.Count != other.Count)
        {
            return false;
        }

        foreach (Tag tag in tags)
        {
            if (!other.Contains(tag))
            {
                return false;
            }
        }

        return true;
    }

    // A sum does not depend on the order of the tags.
    private static int SumOfHashCodes(IReadOnlyList<Tag> tags)
    {
        int sum = 0;
        foreach (Tag tag in tags)
        {
            sum += tag.GetHashCode();
        }

        return sum;
    }
}
