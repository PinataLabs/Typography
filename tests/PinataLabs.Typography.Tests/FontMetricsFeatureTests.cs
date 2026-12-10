// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using PinataLabs.Typography.Tables.AdvancedTypographic;
using PinataLabs.Typography.Unicode;

namespace PinataLabs.Typography.Tests;

/// <summary>
/// <see cref="FontMetrics.GetFeatures(CultureInfo?)"/> lists the features of GSUB and GPOS with the names of their
/// FeatureParams. The names come from fontTools, and the features of a script and language from HarfBuzz
/// <c>hb_ot_layout_language_get_feature_tags</c>. See tests/tools/generate_feature_list_reference.py.
/// </summary>
public class FontMetricsFeatureTests
{
    private static readonly JsonSerializerOptions Options = new() { PropertyNameCaseInsensitive = true };

    private static readonly Reference HarfBuzz = JsonSerializer.Deserialize<Reference>(
        File.ReadAllText(TestFonts.FeatureListHarfBuzzReference),
        Options)!;

    private static readonly string[] Cultures = ["en-US", "fr-FR", "de-DE"];

    [Test]
    [Arguments("FeatureList.ttf")]
    [Arguments("SourceSansPro-Regular.otf")]
    [Arguments("SourceSans3/SourceSans3VF-Upright.otf")]
    [Arguments("DfltLangSysRecord.ttf")]
    [Arguments("RequiredFeature.ttf")]
    public async Task FeaturesAndNamesAreThoseOfFontTools(string fontName)
    {
        ReferenceFont expected = HarfBuzz.Fonts.Single(f => f.Font == fontName);
        FontMetrics metrics = Load(fontName);

        var mismatches = new List<string>();
        foreach (string name in Cultures)
        {
            IReadOnlyList<OpenTypeFeature> actual = metrics.GetFeatures(CultureInfo.GetCultureInfo(name));
            mismatches.AddRange(Compare(expected.Features, actual, name));
        }

        await Assert.That(mismatches).IsEmpty();
    }

    [Test]
    [Arguments("FeatureList.ttf")]
    [Arguments("FeatureListHostile.ttf")]
    [Arguments("SourceSansPro-Regular.otf")]
    [Arguments("SourceSans3/SourceSans3VF-Upright.otf")]
    [Arguments("DfltLangSysRecord.ttf")]
    [Arguments("RequiredFeature.ttf")]
    public async Task FeaturesOfAScriptAndLanguageAreThoseOfHarfBuzz(string fontName)
    {
        ReferenceFont expected = HarfBuzz.Fonts.Single(f => f.Font == fontName);
        FontMetrics metrics = Load(fontName);

        var mismatches = new List<string>();
        foreach (ReferenceCase c in expected.Cases)
        {
            var script = Enum.Parse<ScriptClass>(c.Script);
            Tag? language = c.Language is null ? null : Tag.Parse(c.Language);
            string[] actual = metrics.GetFeatures(script, language).Select(f => f.Tag.ToString()).ToArray();
            if (!actual.SequenceEqual(c.Features))
            {
                mismatches.Add($"{c.Script} {c.Language}: expected [{string.Join(' ', c.Features)}], got [{string.Join(' ', actual)}]");
            }
        }

        await Assert.That(expected.Cases).IsNotEmpty();
        await Assert.That(mismatches).IsEmpty();
    }

    /// <summary>
    /// A FeatureParams offset past the end of the table, a table that the end cuts off, and an unknown version
    /// give the feature without names. The other features are unaffected.
    /// </summary>
    [Test]
    public async Task FeatureParamsThatDoNotFitGiveNoNames()
    {
        ReferenceFont expected = HarfBuzz.Fonts.Single(f => f.Font == "FeatureListHostile.ttf");
        IReadOnlyList<OpenTypeFeature> actual = Load("FeatureListHostile.ttf").GetFeatures(CultureInfo.GetCultureInfo("en-US"));

        await Assert.That(Compare(expected.Features, actual, "en-US")).IsEmpty();
        await Assert.That(actual.Select(f => f.Tag.ToString())).IsEquivalentTo(["cv01", "kern", "liga", "locl", "ss01", "ss02", "ss03"]);
        await Assert.That(actual.All(f => f.UiName is null && f.Tooltip is null && f.SampleText is null && f.ParameterLabels.Count == 0)).IsTrue();
    }

    [Test]
    public async Task ACultureWithoutNamesGivesTheUsEnglishOnes()
    {
        FontMetrics metrics = Load("FeatureList.ttf");

        OpenTypeFeature french = metrics.GetFeatures(CultureInfo.GetCultureInfo("fr-FR")).Single(f => f.Tag == Tag.Parse("cv01"));
        OpenTypeFeature german = metrics.GetFeatures(CultureInfo.GetCultureInfo("de-DE")).Single(f => f.Tag == Tag.Parse("cv01"));
        OpenTypeFeature none = metrics.GetFeatures().Single(f => f.Tag == Tag.Parse("cv01"));

        await Assert.That(french.UiName).IsEqualTo("a rond");
        await Assert.That(french.ParameterLabels).IsEquivalentTo(["Remplissage", "Stroke"]);
        await Assert.That(german.UiName).IsEqualTo("Round a");
        await Assert.That(none.UiName).IsEqualTo("Round a");
        await Assert.That(none.Tooltip).IsEqualTo("A round form of a");
        await Assert.That(none.SampleText).IsEqualTo("aaa");
        await Assert.That(none.ToString()).IsEqualTo("cv01 (Round a)");
    }

    [Test]
    public async Task FeaturesWithoutParamsHaveNoNamesAndTellTheirTable()
    {
        IReadOnlyList<OpenTypeFeature> features = Load("FeatureList.ttf").GetFeatures();

        OpenTypeFeature kern = features.Single(f => f.Tag == Tag.Parse("kern"));
        OpenTypeFeature liga = features.Single(f => f.Tag == Tag.Parse("liga"));
        OpenTypeFeature ss01 = features.Single(f => f.Tag == Tag.Parse("ss01"));

        await Assert.That((kern.InGsub, kern.InGpos, kern.UiName)).IsEqualTo((false, true, (string?)null));
        await Assert.That((liga.InGsub, liga.InGpos, liga.UiName)).IsEqualTo((true, false, (string?)null));
        await Assert.That((ss01.InGsub, ss01.InGpos, ss01.UiName)).IsEqualTo((true, true, "Alternate a"));
        await Assert.That(liga.ParameterLabels).IsEmpty();
        await Assert.That(liga.ToString()).IsEqualTo("liga");
    }

    /// <summary>
    /// A cvXX feature may claim 65,535 labels. The labels that the name table has no name for are empty, and the
    /// list is quick for all 99 of them.
    /// </summary>
    [Test]
    public async Task ManyLabelsBeyondTheNameTableAreEmpty()
    {
        OpenTypeFeature cv01 = Load("FeatureListEdges.ttf").GetFeatures().Single(f => f.Tag == Tag.Parse("cv01"));

        await Assert.That(cv01.ParameterLabels.Count).IsGreaterThan(60000);
        await Assert.That(cv01.ParameterLabels.Take(2)).IsEquivalentTo(["Fill", "Stroke"]);
        await Assert.That(cv01.ParameterLabels[^1]).IsEmpty();
        await Assert.That(cv01.ParameterLabels.Skip(100).All(l => l.Length == 0)).IsTrue();
        await Assert.That(cv01.UiName).IsEqualTo("Round a");
    }

    [Test]
    public async Task LabelsFromNameIdZeroAreNoLabels()
    {
        IReadOnlyList<OpenTypeFeature> features = Load("FeatureListEdges.ttf").GetFeatures();

        OpenTypeFeature cv02 = features.Single(f => f.Tag == Tag.Parse("cv02"));

        await Assert.That(cv02.ParameterLabels).IsEmpty();
        await Assert.That(cv02.UiName).IsEqualTo("Second variant");
    }

    [Test]
    public async Task NameIdsBelow256AreNoNames()
    {
        IReadOnlyList<OpenTypeFeature> features = Load("FeatureListEdges.ttf").GetFeatures();

        OpenTypeFeature cv03 = features.Single(f => f.Tag == Tag.Parse("cv03"));
        OpenTypeFeature ss04 = features.Single(f => f.Tag == Tag.Parse("ss04"));

        await Assert.That((cv03.Tooltip, cv03.SampleText)).IsEqualTo(((string?)null, (string?)null));
        await Assert.That(cv03.ParameterLabels).IsEmpty();
        await Assert.That(cv03.UiName).IsEqualTo("Third variant");
        await Assert.That(ss04.UiName).IsNull();
    }

    [Test]
    public async Task ADuplicateTagTakesItsParamsFromTheFeatureOfTheLanguageSystem()
    {
        FontMetrics metrics = Load("FeatureListEdges.ttf");
        Tag ss01 = Tag.Parse("ss01");

        string? unscripted = metrics.GetFeatures().Single(f => f.Tag == ss01).UiName;
        string? latin = metrics.GetFeatures(ScriptClass.Latin).Single(f => f.Tag == ss01).UiName;
        string? cyrillic = metrics.GetFeatures(ScriptClass.Cyrillic).Single(f => f.Tag == ss01).UiName;

        await Assert.That(unscripted).IsEqualTo("First record");
        await Assert.That(new[] { latin!, cyrillic! }).IsEquivalentTo(["First record", "Second record"]);
        await Assert.That(latin).IsNotEqualTo(cyrillic);
    }

    private static FontMetrics Load(string fontName)
        => new FontCollection().Add(TestFonts.GetPath(fontName)).CreateFont(12).FontMetrics;

    private static List<string> Compare(ReferenceFeature[] expected, IReadOnlyList<OpenTypeFeature> actual, string culture)
    {
        var mismatches = new List<string>();
        string[] expectedTags = expected.Select(e => e.Tag).ToArray();
        string[] actualTags = actual.Select(a => a.Tag.ToString()).ToArray();
        if (!actualTags.SequenceEqual(expectedTags))
        {
            mismatches.Add($"{culture}: tags expected [{string.Join(' ', expectedTags)}], got [{string.Join(' ', actualTags)}]");
            return mismatches;
        }

        for (int i = 0; i < expected.Length; i++)
        {
            ReferenceFeature e = expected[i];
            OpenTypeFeature a = actual[i];
            void Check(string what, string? want, string? got)
            {
                if (want != got)
                {
                    mismatches.Add($"{culture} {e.Tag} {what}: expected '{want}', got '{got}'");
                }
            }

            Check("table", $"{e.InGsub} {e.InGpos}", $"{a.InGsub} {a.InGpos}");
            Check("uiName", e.UiName?[culture], a.UiName);
            Check("tooltip", e.Tooltip?[culture], a.Tooltip);
            Check("sampleText", e.SampleText?[culture], a.SampleText);
            Check("labels", string.Join('|', e.Labels?.Select(l => l[culture]) ?? []), string.Join('|', a.ParameterLabels));
        }

        return mismatches;
    }

    private sealed class Reference
    {
        public ReferenceFont[] Fonts { get; set; } = [];
    }

    private sealed class ReferenceFont
    {
        public string Font { get; set; } = string.Empty;

        public ReferenceFeature[] Features { get; set; } = [];

        public ReferenceCase[] Cases { get; set; } = [];
    }

    private sealed class ReferenceFeature
    {
        public string Tag { get; set; } = string.Empty;

        public bool InGsub { get; set; }

        public bool InGpos { get; set; }

        public Dictionary<string, string?>? UiName { get; set; }

        public Dictionary<string, string?>? Tooltip { get; set; }

        public Dictionary<string, string?>? SampleText { get; set; }

        public Dictionary<string, string?>[]? Labels { get; set; }
    }

    private sealed class ReferenceCase
    {
        public string Script { get; set; } = string.Empty;

        public string? Language { get; set; }

        public string[] Features { get; set; } = [];
    }
}
