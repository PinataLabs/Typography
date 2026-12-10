// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using PinataLabs.Typography.Tables.AdvancedTypographic;
using PinataLabs.Typography.Unicode;
using PinataLabs.Typography.WellKnownIds;

namespace PinataLabs.Typography;

/// <summary>
/// A feature that a font lists in its GSUB or GPOS table, with the names that the font gives it for a user interface.
/// Get the features of a font from <see cref="FontMetrics.GetFeatures(CultureInfo?)"/>.
/// </summary>
[DebuggerDisplay("{ToString(),nq}")]
public sealed class OpenTypeFeature
{
    private OpenTypeFeature(
        Tag tag,
        bool inGsub,
        bool inGpos,
        string? uiName,
        string? tooltip,
        string? sampleText,
        IReadOnlyList<string> parameterLabels)
    {
        this.Tag = tag;
        this.InGsub = inGsub;
        this.InGpos = inGpos;
        this.UiName = uiName;
        this.Tooltip = tooltip;
        this.SampleText = sampleText;
        this.ParameterLabels = parameterLabels;
    }

    /// <summary>
    /// Gets the tag of the feature, such as <c>liga</c> or <c>ss01</c>.
    /// </summary>
    public Tag Tag { get; }

    /// <summary>
    /// Gets a value indicating whether the GSUB table of the font lists the feature.
    /// </summary>
    public bool InGsub { get; }

    /// <summary>
    /// Gets a value indicating whether the GPOS table of the font lists the feature.
    /// </summary>
    public bool InGpos { get; }

    /// <summary>
    /// Gets the name that the font gives the feature for a user interface, from the FeatureParams of a <c>ssXX</c>
    /// or <c>cvXX</c> feature. It is <see langword="null"/> when the feature has no FeatureParams or the font has no
    /// name for it.
    /// </summary>
    public string? UiName { get; }

    /// <summary>
    /// Gets the tooltip of a <c>cvXX</c> feature, or <see langword="null"/> when the feature has none.
    /// </summary>
    public string? Tooltip { get; }

    /// <summary>
    /// Gets the sample text of a <c>cvXX</c> feature, or <see langword="null"/> when the feature has none.
    /// </summary>
    public string? SampleText { get; }

    /// <summary>
    /// Gets the labels of the parameters of a <c>cvXX</c> feature, in the order of the font. A label that the font has
    /// no name for is an empty string, so that the position of a label stays its parameter number. The list is empty
    /// for any other feature.
    /// </summary>
    public IReadOnlyList<string> ParameterLabels { get; }

    /// <inheritdoc/>
    public override string ToString() => this.UiName is { } name ? $"{this.Tag} ({name})" : this.Tag.ToString();

    /// <summary>
    /// Lists the features of the GSUB and GPOS tables of a font, one entry for each tag, sorted by tag.
    /// </summary>
    /// <param name="metrics">The font.</param>
    /// <param name="script">The script whose features to list, or <see langword="null"/> to list all of them.</param>
    /// <param name="language">The tag of the language system in the script.</param>
    /// <param name="culture">The culture of the names.</param>
    /// <returns>The features.</returns>
    internal static IReadOnlyList<OpenTypeFeature> List(FontMetrics metrics, ScriptClass? script, Tag? language, CultureInfo? culture)
    {
        var found = new SortedDictionary<uint, Entry>();
        Collect(found, metrics.GetGSubTable().ScriptList, metrics.GetGSubTable().FeatureList, script, language, isGsub: true);
        if (metrics.GetGPosTable() is { } gpos)
        {
            Collect(found, gpos.ScriptList, gpos.FeatureList, script, language, isGsub: false);
        }

        culture ??= CultureInfo.InvariantCulture;
        var features = new List<OpenTypeFeature>(found.Count);
        foreach ((uint tag, Entry entry) in found)
        {
            FeatureParameters? parameters = entry.Parameters;
            IReadOnlyList<string> labels = [];
            if (parameters is { LabelCount: > 0 })
            {
                var names = new string[parameters.LabelCount];
                for (int i = 0; i < names.Length; i++)
                {
                    names[i] = metrics.Description.GetNameById(culture, (KnownNameIds)(parameters.FirstLabelNameId + i));
                }

                labels = names;
            }

            features.Add(new OpenTypeFeature(
                tag,
                entry.InGsub,
                entry.InGpos,
                parameters is null ? null : GetName(metrics, culture, parameters.UiNameId),
                parameters is null ? null : GetName(metrics, culture, parameters.TooltipNameId),
                parameters is null ? null : GetName(metrics, culture, parameters.SampleTextNameId),
                labels));
        }

        return features;
    }

    private static void Collect(
        SortedDictionary<uint, Entry> found,
        ScriptList? scriptList,
        FeatureListTable featureList,
        ScriptClass? script,
        Tag? language,
        bool isGsub)
    {
        FeatureTable[] tables = featureList.FeatureTables;
        if (script is null)
        {
            foreach (FeatureTable table in tables)
            {
                Add(found, table, isGsub);
            }

            return;
        }

        // The language system that the shapers choose for the script and the language. Its required feature is always on,
        // so it is not listed, as hb_ot_layout_language_get_feature_tags leaves it out.
        LangSysTable? langSys = scriptList?.GetLangSys(script.Value, language);
        if (langSys is null)
        {
            return;
        }

        foreach (ushort index in langSys.FeatureIndices)
        {
            if (index < tables.Length)
            {
                Add(found, tables[index], isGsub);
            }
        }
    }

    private static void Add(SortedDictionary<uint, Entry> found, FeatureTable table, bool isGsub)
    {
        uint tag = table.FeatureTag.Value;
        found.TryGetValue(tag, out Entry? entry);
        entry ??= found[tag] = new Entry();
        entry.InGsub |= isGsub;
        entry.InGpos |= !isGsub;
        entry.Parameters ??= table.Parameters;
    }

    // A name ID of 0 means that the table has no name. A name that the font lacks is the same as no name.
    private static string? GetName(FontMetrics metrics, CultureInfo culture, ushort nameId)
    {
        if (nameId == 0)
        {
            return null;
        }

        string name = metrics.Description.GetNameById(culture, (KnownNameIds)nameId);
        return name.Length == 0 ? null : name;
    }

    private sealed class Entry
    {
        public bool InGsub { get; set; }

        public bool InGpos { get; set; }

        public FeatureParameters? Parameters { get; set; }
    }
}
