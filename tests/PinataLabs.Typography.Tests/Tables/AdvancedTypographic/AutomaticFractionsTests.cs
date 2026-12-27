// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using PinataLabs.Typography.Tables.AdvancedTypographic;

namespace PinataLabs.Typography.Tests.Tables.AdvancedTypographic;

/// <summary>
/// As in HarfBuzz, every shaper gives the automatic fraction features to the digits around a fraction slash, not only
/// the shapers that keep the feature assignment of the default shaper (issue #335).
/// tests/tools/generate_automatic_fractions_reference.py writes the font and the glyphs that HarfBuzz gives.
/// </summary>
public class AutomaticFractionsTests
{
    private static readonly JsonSerializerOptions Options = new() { PropertyNameCaseInsensitive = true };

    private static readonly Reference HarfBuzz = Read("AutomaticFractions.harfbuzz.json");

    private static readonly Reference HarfBuzzLanguages = Read("AutomaticFractionsLanguage.harfbuzz.json");

    [Test]
    [Arguments("Hangul")]
    [Arguments("Indic")]
    [Arguments("Khmer")]
    [Arguments("Universal")]
    [Arguments("Default")]
    public async Task DigitsAroundFractionSlashGetTheGlyphsThatHarfBuzzGives(string shaper)
    {
        Font font = new FontCollection().Add(TestFonts.GetPath(HarfBuzz.Font)).CreateFont(12);
        JsonElement[] row = HarfBuzz.Rows.Single(r => r[0].GetString() == shaper);
        string text = row[1].GetString()!;
        string expected = string.Join(' ', row[2].EnumerateArray().Select(g => g.GetInt32()));

        string actual = string.Join(' ', TextShaper.Shape(font, text, new()).Select(g => (int)g.GlyphId));

        await Assert.That(actual).IsEqualTo(expected);
    }

    // The font has frac, numr and dnom in the language system TRK, and numr alone in the default one, which AZE takes.
    // So the language decides whether a fraction forms, and that of the text run counts, not that of the options (issue #357).
    [Test]
    [Arguments("TRK ", null)]
    [Arguments("TRK ", "AZE ")]
    [Arguments("AZE ", "TRK ")]
    public async Task LanguageOfTheTextRunDecidesWhetherAFractionForms(string runLanguage, string? optionsLanguage)
    {
        Font font = new FontCollection().Add(TestFonts.GetPath(HarfBuzzLanguages.Font)).CreateFont(12);
        JsonElement[] row = HarfBuzzLanguages.Rows.Single(r => r[0].GetString() == runLanguage);
        string text = row[1].GetString()!;
        string expected = string.Join(' ', row[2].EnumerateArray().Select(g => g.GetInt32()));
        TextOptions options = new(font)
        {
            Language = optionsLanguage is null ? null : Tag.Parse(optionsLanguage),
            TextRuns = [new TextRun { Start = 0, End = text.Length, Language = Tag.Parse(runLanguage) }],
        };

        string actual = string.Join(' ', TextLayout.GenerateLayout(text.AsSpan(), options).Select(g => (int)g.Glyph.GlyphMetrics.GlyphId));

        await Assert.That(actual).IsEqualTo(expected);
    }

    private static Reference Read(string name)
        => JsonSerializer.Deserialize<Reference>(File.ReadAllText(TestFonts.GetPath(name)), Options)!;

    private sealed class Reference
    {
        public string Font { get; set; } = string.Empty;

        public JsonElement[][] Rows { get; set; } = [];
    }
}
