// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System.Collections.Generic;

namespace PinataLabs.Typography.Tables.AdvancedTypographic;

/// <summary>
/// The features that a caller turns on and off for the glyphs of some options, and the kerning that follows from them:
/// <see cref="TextOptions.FeatureTags"/>, each turned on, then <see cref="TextOptions.Features"/>. Each tag is in one
/// list once, in the order of its first entry, with the setting of its last entry.
/// </summary>
internal sealed class ResolvedFeatures
{
    private static readonly Tag Kern = Tag.Parse("kern");

    private ResolvedFeatures(List<Tag> enabled, List<Tag> disabled, KerningMode kerningMode)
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
    /// Gets the kerning mode: <see cref="TextOptions.KerningMode"/>, <see cref="KerningMode.None"/> when <c>kern</c> is
    /// turned off, and <see cref="KerningMode.Standard"/> when it is turned on over <see cref="KerningMode.None"/>.
    /// </summary>
    public KerningMode KerningMode { get; }

    /// <summary>
    /// Resolves the features of the options.
    /// </summary>
    /// <param name="options">The options.</param>
    /// <returns>The features.</returns>
    public static ResolvedFeatures Of(TextOptions options)
    {
        List<Tag> tags = [];
        Dictionary<Tag, bool> settings = [];
        foreach (Tag tag in options.FeatureTags)
        {
            Set(tag, true);
        }

        foreach (ShapingFeature feature in options.Features)
        {
            Set(feature.Tag, feature.Enabled);
        }

        List<Tag> enabled = [];
        List<Tag> disabled = [];
        foreach (Tag tag in tags)
        {
            (settings[tag] ? enabled : disabled).Add(tag);
        }

        KerningMode kerningMode = options.KerningMode;
        if (settings.TryGetValue(Kern, out bool kern))
        {
            if (!kern)
            {
                kerningMode = KerningMode.None;
            }
            else if (kerningMode == KerningMode.None)
            {
                kerningMode = KerningMode.Standard;
            }
        }

        return new(enabled, disabled, kerningMode);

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
    public bool IsEquivalentTo(ResolvedFeatures other)
        => this.KerningMode == other.KerningMode
        && new HashSet<Tag>(this.Enabled).SetEquals(other.Enabled)
        && new HashSet<Tag>(this.Disabled).SetEquals(other.Disabled);
}
