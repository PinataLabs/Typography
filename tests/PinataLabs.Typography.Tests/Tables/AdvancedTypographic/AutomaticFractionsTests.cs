// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;

namespace PinataLabs.Typography.Tests.Tables.AdvancedTypographic;

/// <summary>
/// As in HarfBuzz, every shaper gives the automatic fraction features to the digits around a fraction slash, not only
/// the shapers that keep the feature assignment of the default shaper (issue #335).
/// tests/tools/generate_automatic_fractions_reference.py writes the font and the glyphs that HarfBuzz gives.
/// </summary>
public class AutomaticFractionsTests
{
    private static readonly JsonSerializerOptions Options = new() { PropertyNameCaseInsensitive = true };

    private static readonly Reference HarfBuzz = JsonSerializer.Deserialize<Reference>(
        File.ReadAllText(TestFonts.GetPath("AutomaticFractions.harfbuzz.json")),
        Options)!;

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

    private sealed class Reference
    {
        public string Font { get; set; } = string.Empty;

        public JsonElement[][] Rows { get; set; } = [];
    }
}
