// Copyright (c) Six Labors.
// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System;
using System.Diagnostics;
using System.IO;

namespace PinataLabs.Typography.Tables.AdvancedTypographic;

/// <summary>
/// Features provide information about how to use the glyphs in a font to render a script or language.
/// For example, an Arabic font might have a feature for substituting initial glyph forms, and a Kanji font
/// might have a feature for positioning glyphs vertically. All OpenType Layout features define data for
/// glyph substitution, glyph positioning, or both.
/// <see href="https://docs.microsoft.com/en-us/typography/opentype/spec/featurelist"/>
/// <see href="https://docs.microsoft.com/en-us/typography/opentype/spec/chapter2#feature-list-table"/>
/// </summary>
internal class FeatureListTable
{
    private FeatureListTable(FeatureTable[] featureTables)
        => this.FeatureTables = featureTables;

    public FeatureTable[] FeatureTables { get; }

    /// <summary>
    /// Creates the list of a table that has no feature.
    /// </summary>
    /// <returns>The empty list.</returns>
    public static FeatureListTable CreateEmpty() => new([]);

    /// <summary>
    /// Gives a list in which some features have other lookups. A feature keeps its tag and its place in the list, so
    /// the script list and the language systems still point to it.
    /// </summary>
    /// <param name="substitutions">The index of each feature to change, with its new lookup list indices.</param>
    /// <returns>The new list. The list that it is made from does not change.</returns>
    public FeatureListTable WithLookups(ReadOnlySpan<(ushort FeatureIndex, ushort[] LookupListIndices)> substitutions)
    {
        FeatureTable[] featureTables = (FeatureTable[])this.FeatureTables.Clone();
        foreach ((ushort featureIndex, ushort[] lookupListIndices) in substitutions)
        {
            featureTables[featureIndex] = featureTables[featureIndex].WithLookups(lookupListIndices);
        }

        return new FeatureListTable(featureTables);
    }

    public static FeatureListTable Load(BigEndianBinaryReader reader, long offset)
    {
        // FeatureList
        // +---------------+------------------------------+-----------------------------------------------------------------------------------------------------------------+
        // | Type          | Name                         | Description                                                                                                     |
        // +===============+==============================+=================================================================================================================+
        // | uint16        | featureCount                 | Number of FeatureRecords in this table                                                                          |
        // +---------------+------------------------------+-----------------------------------------------------------------------------------------------------------------+
        // | FeatureRecord | featureRecords[featureCount] | Array of FeatureRecords — zero-based (first feature has FeatureIndex = 0), listed alphabetically by feature tag |
        // +---------------+------------------------------+-----------------------------------------------------------------------------------------------------------------+
        reader.Seek(offset, SeekOrigin.Begin);

        ushort featureCount = reader.ReadUInt16();
        var featureRecords = new FeatureRecord[featureCount];
        for (int i = 0; i < featureRecords.Length; i++)
        {
            // FeatureRecord
            // +----------+---------------+--------------------------------------------------------+
            // | Type     | Name          | Description                                            |
            // +==========+===============+========================================================+
            // | Tag      | featureTag    | 4-byte feature identification tag                      |
            // +----------+---------------+--------------------------------------------------------+
            // | Offset16 | featureOffset | Offset to Feature table, from beginning of FeatureList |
            // +----------+---------------+--------------------------------------------------------+
            uint featureTag = reader.ReadUInt32();
            ushort featureOffset = reader.ReadOffset16();
            featureRecords[i] = new FeatureRecord(featureTag, featureOffset);
        }

        // Load the other table features.
        // We do this last to avoid excessive seeking.
        var featureTables = new FeatureTable[featureCount];
        for (int i = 0; i < featureTables.Length; i++)
        {
            FeatureRecord featureRecord = featureRecords[i];
            featureTables[i] = FeatureTable.Load(featureRecord.FeatureTag, reader, offset + featureRecord.FeatureOffset);
        }

        return new FeatureListTable(featureTables);
    }

    [DebuggerDisplay("FeatureTag: {FeatureTag}, Offset: {FeatureOffset}")]
    private readonly struct FeatureRecord
    {
        public FeatureRecord(uint featureTag, ushort featureOffset)
        {
            this.FeatureTag = new Tag(featureTag);
            this.FeatureOffset = featureOffset;
        }

        public Tag FeatureTag { get; }

        public ushort FeatureOffset { get; }
    }
}

[DebuggerDisplay("Tag: {FeatureTag}")]
internal sealed class FeatureTable
{
    public FeatureTable(Tag featureTag, ushort[] lookupListIndices, FeatureParameters? parameters = null)
    {
        this.FeatureTag = featureTag;
        this.LookupListIndices = lookupListIndices;
        this.Parameters = parameters;
    }

    public Tag FeatureTag { get; }

    public ushort[] LookupListIndices { get; }

    /// <summary>
    /// Gets the FeatureParams of a <c>ssXX</c> or <c>cvXX</c> feature, or <see langword="null"/> when the feature has
    /// none, has another kind, or has a table that is not within the font table.
    /// </summary>
    public FeatureParameters? Parameters { get; }

    public FeatureTable WithLookups(ushort[] lookupListIndices) => new(this.FeatureTag, lookupListIndices, this.Parameters);

    public static FeatureTable Load(Tag featureTag, BigEndianBinaryReader reader, long offset)
    {
        // FeatureListTable
        // +----------+-------------------------------------+--------------------------------------------------------------------------------------------------------------+
        // | Type     | Name                                | Description                                                                                                  |
        // +==========+=====================================+==============================================================================================================+
        // | Offset16 | featureParamsOffset                 | Offset from start of Feature table to FeatureParams table, if defined for the feature and present, else NULL |
        // +----------+-------------------------------------+--------------------------------------------------------------------------------------------------------------+
        // | uint16   | lookupIndexCount                    | Number of LookupList indices for this feature                                                                |
        // +----------+-------------------------------------+--------------------------------------------------------------------------------------------------------------+
        // | uint16   | lookupListIndices[lookupIndexCount] | Array of indices into the LookupList — zero-based (first lookup is LookupListIndex = 0)                      |
        // +----------+-------------------------------------+--------------------------------------------------------------------------------------------------------------+
        reader.Seek(offset, SeekOrigin.Begin);

        ushort featureParamsOffset = reader.ReadOffset16();
        ushort lookupIndexCount = reader.ReadUInt16();

        ushort[] lookupListIndices = reader.ReadUInt16Array(lookupIndexCount);

        FeatureParameters? parameters = featureParamsOffset == 0
            ? null
            : FeatureParameters.Load(featureTag, reader, offset + featureParamsOffset);

        return new FeatureTable(featureTag, lookupListIndices, parameters);
    }
}

/// <summary>
/// The name IDs of a FeatureParams table. A name ID of 0 means that the table has no such name.
/// <see href="https://learn.microsoft.com/en-us/typography/opentype/spec/features_pt#ssxx"/>
/// <see href="https://learn.microsoft.com/en-us/typography/opentype/spec/features_cd#cv01-cv99"/>
/// </summary>
internal sealed class FeatureParameters
{
    // Version 0 of the cvXX table, before its character array: version, three name IDs, labels count, first label ID,
    // charCount.
    private const int CharacterVariantsHeaderSize = 14;

    private const int StylisticSetSize = 4;

    // The name IDs below it are those of the name table, such as the copyright and the family name.
    private const ushort FirstFeatureNameId = 256;

    private FeatureParameters(ushort uiNameId, ushort tooltipNameId, ushort sampleTextNameId, ushort labelCount, ushort firstLabelNameId)
    {
        this.UiNameId = uiNameId;
        this.TooltipNameId = tooltipNameId;
        this.SampleTextNameId = sampleTextNameId;
        this.LabelCount = labelCount;
        this.FirstLabelNameId = firstLabelNameId;
    }

    public ushort UiNameId { get; }

    public ushort TooltipNameId { get; }

    public ushort SampleTextNameId { get; }

    public ushort LabelCount { get; }

    public ushort FirstLabelNameId { get; }

    /// <summary>
    /// Reads the FeatureParams of a feature.
    /// </summary>
    /// <param name="featureTag">The tag of the feature.</param>
    /// <param name="reader">The reader of the table that holds the feature.</param>
    /// <param name="offset">The offset of the FeatureParams table in that table.</param>
    /// <returns>
    /// The parameters, or <see langword="null"/> for a feature that is not <c>ssXX</c> or <c>cvXX</c>, for an unknown
    /// version, or for a table that does not fit in the font table.
    /// </returns>
    public static FeatureParameters? Load(Tag featureTag, BigEndianBinaryReader reader, long offset)
    {
        bool isStylisticSet = IsNumbered(featureTag, 's', 's', 20);
        if (!isStylisticSet && !IsNumbered(featureTag, 'c', 'v', 99))
        {
            return null;
        }

        long size = isStylisticSet ? StylisticSetSize : CharacterVariantsHeaderSize;
        if (!reader.IsWithinTable(offset, size))
        {
            return null;
        }

        reader.Seek(offset, SeekOrigin.Begin);
        if (reader.ReadUInt16() != 0)
        {
            return null;
        }

        if (isStylisticSet)
        {
            return new FeatureParameters(reader.ReadUInt16(), 0, 0, 0, 0);
        }

        ushort uiNameId = reader.ReadUInt16();
        ushort tooltipNameId = reader.ReadUInt16();
        ushort sampleTextNameId = reader.ReadUInt16();
        ushort labelCount = reader.ReadUInt16();
        ushort firstLabelNameId = reader.ReadUInt16();

        // Name IDs below 256 are not feature names, and a first ID of 0 means that the feature has no labels. Name IDs are
        // 16 bits, so the labels stop at the last ID.
        labelCount = firstLabelNameId < FirstFeatureNameId
            ? (ushort)0
            : (ushort)Math.Min(labelCount, ushort.MaxValue - firstLabelNameId + 1);
        return new FeatureParameters(uiNameId, tooltipNameId, sampleTextNameId, labelCount, firstLabelNameId);
    }

    // ssXX is 01 to 20 and cvXX is 01 to 99.
    private static bool IsNumbered(Tag tag, char first, char second, int max)
    {
        uint value = tag.Value;
        int tens = (int)(value >> 8 & 0xFF) - '0';
        int ones = (int)(value & 0xFF) - '0';
        if (value >> 24 != first || (value >> 16 & 0xFF) != second || tens is < 0 or > 9 || ones is < 0 or > 9)
        {
            return false;
        }

        int number = (tens * 10) + ones;
        return number >= 1 && number <= max;
    }
}
