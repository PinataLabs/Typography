// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using PinataLabs.Typography.Tables.AdvancedTypographic;

namespace PinataLabs.Typography.Tests;

/// <summary>
/// <see cref="TextOptions.Features"/>, <see cref="TextOptions.Language"/>, <see cref="TextRun.Features"/> and
/// <see cref="TextRun.Language"/> give the glyphs that HarfBuzz gives when its caller shapes a buffer for each piece of
/// text whose features or language differ. tests/tools/generate_layout_features_reference.py writes the reference.
/// </summary>
public class LayoutFeaturesTests
{
    private static readonly JsonSerializerOptions Options = new() { PropertyNameCaseInsensitive = true };

    private static readonly Reference HarfBuzz = JsonSerializer.Deserialize<Reference>(
        File.ReadAllText(TestFonts.GetPath("LayoutFeatures.harfbuzz.json")),
        Options)!;

    private static readonly Tag Liga = Tag.Parse("liga");

    private static readonly Tag Kern = Tag.Parse("kern");

    public static IEnumerable<string> Cases => HarfBuzz.Rows.Select(r => r.Name);

    [Test]
    [MethodDataSource(nameof(Cases))]
    public async Task LayoutGivesTheGlyphsOfHarfBuzz(string name)
    {
        Row row = HarfBuzz.Rows.Single(r => r.Name == name);
        Font font = GetFont(row.Font);

        await AssertGlyphsOfHarfBuzz(row, font, CreateOptions(row, font));
    }

    // A fallback font shapes the text of several text runs in one collection of glyphs, where the features and the
    // language of each text run still cut the script runs, so its glyphs are those of the font alone. TextShaper.ttf
    // lacks the characters of these rows.
    [Test]
    [MethodDataSource(nameof(FallbackCases))]
    public async Task FallbackFontGivesTheGlyphsOfHarfBuzz(string name)
    {
        Row row = HarfBuzz.Rows.Single(r => r.Name == name);
        Font font = GetFont(row.Font);
        TextOptions options = CreateOptions(row, GetFont("TextShaper.ttf"));
        options.FallbackFontFamilies = [font.Family];

        await AssertGlyphsOfHarfBuzz(row, font, options);
    }

    public static IEnumerable<string> FallbackCases => HarfBuzz.Rows.Where(r => r.Font != "TextShaper.ttf").Select(r => r.Name);

    private static TextOptions CreateOptions(Row row, Font font)
        => new(font)
        {
            Features = ParseFeatures(row.Options?.Features) ?? [],
            Language = ParseLanguage(row.Options?.Language),
            TextRuns = row.Runs?.Select(r => new TextRun
            {
                Start = r.Start,
                End = r.End,
                Features = ParseFeatures(r.Features),
                Language = ParseLanguage(r.Language),
            }).ToArray() ?? [],
        };

    private static async Task AssertGlyphsOfHarfBuzz(Row row, Font font, TextOptions options)
    {
        GlyphLayout[] layout = [.. TextLayout.GenerateLayout(row.Text.AsSpan(), options)];
        int[] glyphs = layout.Select(g => (int)g.Glyph.GlyphMetrics.GlyphId).ToArray();
        float scale = font.FontMetrics.UnitsPerEm * options.Dpi / font.Size;
        int[] advances = layout.Select(g => (int)MathF.Round(g.AdvanceX * scale)).ToArray();

        await Assert.That(glyphs).IsEquivalentTo(row.Glyphs, TUnit.Assertions.Enums.CollectionOrdering.Matching);
        await Assert.That(advances).IsEquivalentTo(row.Advances, TUnit.Assertions.Enums.CollectionOrdering.Matching);
    }

    // A text run that changes only the features cuts the text into pieces that are shaped on their own, so the glyphs
    // of each piece are the glyphs that TextShaper gives for it. The second piece starts inside f f i, so no ligature
    // forms across the boundary.
    [Test]
    public async Task RunBoundaryThatChangesOnlyFeaturesShapesEachPartAsTextShaper()
    {
        Font font = GetFont("TextShaper.ttf");
        const string text = "officeffi fi";
        ShapingFeature[] off = [new(Liga, false)];
        TextOptions options = new(font) { TextRuns = [new TextRun { Start = 2, End = 8, Features = off }] };

        int[] layout = TextLayout.GenerateLayout(text.AsSpan(), options).Select(g => (int)g.Glyph.GlyphMetrics.GlyphId).ToArray();
        int[] parts =
        [
            .. TextShaper.Shape(font, text.AsSpan(0, 2)).Select(g => (int)g.GlyphId),
            .. TextShaper.Shape(font, text.AsSpan(2, 6), new() { Features = off }).Select(g => (int)g.GlyphId),
            .. TextShaper.Shape(font, text.AsSpan(8)).Select(g => (int)g.GlyphId),
        ];

        await Assert.That(layout).IsEquivalentTo(parts, TUnit.Assertions.Enums.CollectionOrdering.Matching);
        await Assert.That(layout).IsNotEquivalentTo(
            TextShaper.Shape(font, text).Select(g => (int)g.GlyphId).ToArray(),
            TUnit.Assertions.Enums.CollectionOrdering.Matching);
    }

    // Two text runs with the same features are one run for GPOS, so A V across their boundary is kerned as without runs.
    [Test]
    public async Task RunsWithEqualFeaturesKernAcrossTheirBoundary()
    {
        Font font = GetFont("TextShaper.ttf");
        ShapingFeature[] on = [new(Liga, true)];
        TextOptions options = new(font)
        {
            TextRuns =
            [
                new TextRun { Start = 0, End = 1, Features = on },
                new TextRun { Start = 1, End = 2, Features = [new(Liga, true)] },
            ],
        };

        float[] withRuns = Advances("AV", options);
        float[] withoutRuns = Advances("AV", new TextOptions(font));

        await Assert.That(AreClose(withRuns, withoutRuns)).IsTrue();
    }

    // Runs that list the same features in another order, and a run whose language is that of the options, shape alike,
    // so they are one run for GPOS and A V across their boundaries is kerned as without runs.
    [Test]
    public async Task RunsWithEquivalentSettingsKernAcrossTheirBoundary()
    {
        Font font = GetFont("TextShaper.ttf");
        Tag smcp = Tag.Parse("smcp");
        TextOptions options = new(font)
        {
            Language = Tag.Parse("TRK "),
            Features = [new(smcp, false)],
            TextRuns =
            [
                new TextRun { Start = 0, End = 1, Features = [new(Liga, false), new(smcp, false)] },
                new TextRun { Start = 1, End = 2, Features = [new(smcp, false), new(Liga, true), new(Liga, false)], Language = Tag.Parse("TRK ") },
                new TextRun { Start = 2, End = 3, Features = [new(Liga, false)] },
            ],
        };

        float[] withRuns = Advances("AVA", options);
        float[] withoutRuns = Advances("AVA", new TextOptions(font) { Language = Tag.Parse("TRK "), Features = [new(Liga, false), new(smcp, false)] });
        float[] withoutKerning = Advances("AVA", new TextOptions(font) { KerningMode = KerningMode.None });

        await Assert.That(AreClose(withRuns, withoutRuns)).IsTrue();
        await Assert.That(AreClose(withRuns, withoutKerning)).IsFalse();
    }

    // -kern in Features turns kerning off as KerningMode.None does, and +kern turns it back on.
    [Test]
    public async Task KernInFeaturesOverridesKerningMode()
    {
        Font font = GetFont("TextShaper.ttf");
        const string text = "AVA To";

        float[] standard = Advances(text, new TextOptions(font) { KerningMode = KerningMode.Standard });
        float[] none = Advances(text, new TextOptions(font) { KerningMode = KerningMode.None });
        float[] kernOff = Advances(text, new TextOptions(font) { KerningMode = KerningMode.Standard, Features = [new(Kern, false)] });
        float[] kernOn = Advances(text, new TextOptions(font) { KerningMode = KerningMode.None, Features = [new(Kern, true)] });

        await Assert.That(AreClose(standard, none)).IsFalse();
        await Assert.That(AreClose(kernOff, none)).IsTrue();
        await Assert.That(AreClose(kernOn, standard)).IsTrue();
    }

    // As in 1.0.1, kern in FeatureTags does not turn on the kerning that KerningMode.None turns off. Only Features does.
    [Test]
    public async Task KernInFeatureTagsKeepsKerningModeNone()
    {
        Font font = GetFont("TextShaper.ttf");
        const string text = "AVA To";

        float[] standard = Advances(text, new TextOptions(font) { KerningMode = KerningMode.Standard });
        float[] none = Advances(text, new TextOptions(font) { KerningMode = KerningMode.None });
        float[] kernTag = Advances(text, new TextOptions(font) { KerningMode = KerningMode.None, FeatureTags = [Kern] });

        await Assert.That(AreClose(standard, none)).IsFalse();
        await Assert.That(AreClose(kernTag, none)).IsTrue();
    }

    [Test]
    public async Task CopyConstructorCopiesFeaturesAndLanguage()
    {
        TextOptions options = new(GetFont("TextShaper.ttf"))
        {
            Features = [new(Liga, false)],
            Language = Tag.Parse("TRK "),
        };

        TextOptions copy = new(options);

        await Assert.That(copy.Features).IsEquivalentTo(options.Features, TUnit.Assertions.Enums.CollectionOrdering.Matching);
        await Assert.That(copy.Language).IsEqualTo(Tag.Parse("TRK "));
    }

    [Test]
    public async Task NullFeaturesThrow()
        => await Assert.That(() => new TextOptions(GetFont("TextShaper.ttf")).Features = null!).Throws<ArgumentNullException>();

    private static float[] Advances(string text, TextOptions options)
        => TextLayout.GenerateLayout(text.AsSpan(), options).Select(g => g.PenLocation.X).ToArray();

    private static bool AreClose(float[] a, float[] b)
        => a.Length == b.Length && a.Zip(b).All(p => MathF.Abs(p.First - p.Second) < 1e-3F);

    private static Font GetFont(string name) => new FontCollection().Add(TestFonts.GetPath(name)).CreateFont(12);

    private static ShapingFeature[]? ParseFeatures(string[]? features)
        => features?.Select(f => new ShapingFeature(Tag.Parse(f[1..]), f[0] == '+')).ToArray();

    private static Tag? ParseLanguage(string? language) => language is null ? null : Tag.Parse(language);

    private sealed class Reference
    {
        public Row[] Rows { get; set; } = [];
    }

    private sealed class Row
    {
        public string Name { get; set; } = string.Empty;

        public string Font { get; set; } = string.Empty;

        public string Text { get; set; } = string.Empty;

        public Settings? Options { get; set; }

        public RunSettings[]? Runs { get; set; }

        public int[] Glyphs { get; set; } = [];

        public int[] Advances { get; set; } = [];
    }

    private class Settings
    {
        public string[]? Features { get; set; }

        public string? Language { get; set; }
    }

    private sealed class RunSettings : Settings
    {
        public int Start { get; set; }

        public int End { get; set; }
    }
}
