// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using PinataLabs.Typography.Tables.AdvancedTypographic.Shapers;
using PinataLabs.Typography.Unicode;

namespace PinataLabs.Typography.Tables.AdvancedTypographic;

/// <summary>
/// The lookups that a GSUB or GPOS table selects for each set of features, script and language that a text has asked for.
/// Selecting them takes longer than applying them to a short word, and they depend on nothing but the table and the key.
/// Threads that shape with one font share it.
/// </summary>
internal sealed class LookupCache
{
    // A caller can turn on any features, so the number of sets has no bound of its own. Once the cache is full, the
    // lookups of a new set are selected each time.
    private const int MaxCount = 128;

    private readonly ConcurrentDictionary<Key, List<(ushort Index, LookupFeatures Features)>> lookups = new(1, 31);
    private readonly ScriptList? scriptList;
    private readonly FeatureListTable featureList;
    private readonly int lookupCount;
    private readonly bool positioning;

    public LookupCache(ScriptList? scriptList, FeatureListTable featureList, int lookupCount, bool positioning)
    {
        this.scriptList = scriptList;
        this.featureList = featureList;
        this.lookupCount = lookupCount;
        this.positioning = positioning;
    }

    /// <summary>
    /// Gets the lookups that the given features reference for a script, as
    /// <see cref="LookupFeatures.TryGetLookups"/> selects them.
    /// </summary>
    /// <param name="features">The features, in the order in which the shaper planned them.</param>
    /// <param name="script">The script of the text.</param>
    /// <param name="language">The tag of the language system of the text, or <see langword="null"/> when no language is requested.</param>
    /// <param name="withRequiredFeature">Whether the lookups of the required feature of the language system are included.</param>
    /// <param name="value">The lookups, when the features reference any. Other callers share the list, so it must not change.</param>
    /// <returns><see langword="true"/> when the features reference a lookup.</returns>
    public bool TryGetLookups(
        IReadOnlyList<PlannedFeature> features,
        ScriptClass script,
        Tag? language,
        bool withRequiredFeature,
        [NotNullWhen(true)] out List<(ushort Index, LookupFeatures Features)>? value)
    {
        if (!this.lookups.TryGetValue(new(features, script, language, withRequiredFeature), out value))
        {
            LookupFeatures.TryGetLookups(this.scriptList, this.featureList, this.lookupCount, features, script, language, withRequiredFeature, this.positioning, out value);
            value ??= [];
            if (this.lookups.Count < MaxCount)
            {
                // The caller can change its list, so the key takes a copy.
                this.lookups.TryAdd(new([.. features], script, language, withRequiredFeature), value);
            }
        }

        return value.Count > 0;
    }

    private readonly struct Key : IEquatable<Key>
    {
        private readonly IReadOnlyList<PlannedFeature> features;
        private readonly ScriptClass script;
        private readonly Tag? language;
        private readonly bool withRequiredFeature;
        private readonly int hash;

        public Key(IReadOnlyList<PlannedFeature> features, ScriptClass script, Tag? language, bool withRequiredFeature)
        {
            this.features = features;
            this.script = script;
            this.language = language;
            this.withRequiredFeature = withRequiredFeature;

            uint hash = ((uint)script * 397) ^ (language?.Value ?? 0) ^ (withRequiredFeature ? 1u : 0);
            for (int i = 0; i < features.Count; i++)
            {
                hash = unchecked((hash * 16777619) ^ features[i].Tag.Value);
            }

            this.hash = (int)hash;
        }

        public bool Equals(Key other)
        {
            if (this.hash != other.hash
                || this.script != other.script
                || this.language != other.language
                || this.withRequiredFeature != other.withRequiredFeature
                || this.features.Count != other.features.Count)
            {
                return false;
            }

            for (int i = 0; i < this.features.Count; i++)
            {
                if (this.features[i] != other.features[i])
                {
                    return false;
                }
            }

            return true;
        }

        public override bool Equals(object? obj) => obj is Key other && this.Equals(other);

        public override int GetHashCode() => this.hash;
    }
}
