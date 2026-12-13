// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;

namespace PinataLabs.Typography.Tests;

/// <summary>
/// The 'cmap' table maps a character and the variation selector after it to one glyph (#331). Segoe UI Emoji has a
/// format 14 subtable with U+FE0F, so the glyph IDs here are those that HarfBuzz 15.0.0 gives for the font.
/// </summary>
public class VariationSequenceTests
{
    private static readonly JsonSerializerOptions Options = new() { PropertyNameCaseInsensitive = true };

    private static readonly Reference HarfBuzz = JsonSerializer.Deserialize<Reference>(
        File.ReadAllText(TestFonts.GetPath("VariationSequences.harfbuzz.json")),
        Options)!;

    [Test]
    [Arguments("\U0001F481\U0001F3FB\u200D\u2642\uFE0F", 7133)]
    [Arguments("\U0001F481\U0001F3FB\u200D\u2642", 7133)]
    [Arguments("\U0001F481\u200D\u2642\uFE0F", 7116)]
    [Arguments("\U0001F481\u200D\u2642", 7116)]
    [Arguments("\U0001F3F3\uFE0F\u200D\U0001F308", 6000)]
    public async Task ZwjSequenceWithVariationSequenceFormsItsLigature(string text, int glyphId)
    {
        Font font = new FontCollection().Add(TestFonts.SegoeuiEmojiFile).CreateFont(12);

        ShapedGlyph[] glyphs = TextShaper.Shape(font, text);

        await Assert.That(glyphs.Select(g => (int)g.GlyphId)).IsEquivalentTo([glyphId]);
    }

    // HarfBuzz 15.0.0 gives these for Segoe UI Emoji: the record of U+FE0F maps # to a glyph of its own, and does not
    // list U+1F600, so U+FE0F stays as a hidden glyph with no advance in the cluster of its base (#337).
    [Test]
    [Arguments("#\uFE0F", "3415@0+2812")]
    [Arguments("\U0001F600\uFE0F", "1076@0+2812 3@0+0")]
    [Arguments("A\U0001F600\uFE0FB", "36@0+1321 1076@1+2812 3@1+0 37@4+1174")]
    public async Task SelectorThatTheRecordDoesNotListStaysHidden(string text, string expected)
    {
        Font font = new FontCollection().Add(TestFonts.SegoeuiEmojiFile).CreateFont(12);

        ShapedGlyph[] glyphs = TextShaper.Shape(font, text);

        await Assert.That(Describe(glyphs)).IsEqualTo(expected);
    }

    // Each row is a text and the glyph ID, cluster and advance of each glyph that HarfBuzz gives for
    // VariationSequences.ttf. tests/tools/generate_variation_sequence_reference.py says what the font maps.
    [Test]
    public async Task GlyphsAreThoseThatHarfBuzzGivesForTheFormat14Subtable()
    {
        Font font = new FontCollection().Add(TestFonts.GetPath("VariationSequences.ttf")).CreateFont(12);
        List<string> different = [];
        foreach (JsonElement[] row in HarfBuzz.Rows)
        {
            string text = row[0].GetString()!;
            string expected = string.Join(' ', row[1].EnumerateArray().Select(g => $"{g[0]}@{g[1]}+{g[2]}"));
            string actual = Describe(TextShaper.Shape(font, text));
            if (actual != expected)
            {
                different.Add($"[{string.Join(' ', text.EnumerateRunes().Select(r => $"U+{r.Value:X4}"))}] expected [{expected}] actual [{actual}]");
            }
        }

        await Assert.That(different).IsEmpty();
    }

    private static string Describe(IEnumerable<ShapedGlyph> glyphs)
        => string.Join(' ', glyphs.Select(g => $"{g.GlyphId}@{g.Cluster}+{g.XAdvance}"));

    private sealed class Reference
    {
        public JsonElement[][] Rows { get; set; } = [];
    }
}
