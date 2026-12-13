// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using PinataLabs.Typography.Tests.Tables.Variations;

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

    private static readonly DamageReference HarfBuzzDamage = JsonSerializer.Deserialize<DamageReference>(
        File.ReadAllText(TestFonts.GetPath("VariationSequenceDamage.harfbuzz.json")),
        Options)!;

    public static IEnumerable<string> DamageCases => HarfBuzzDamage.Rows.Select(r => r.Case);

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

    // A record array or a UVS table that does not fit within the cmap table makes HarfBuzz drop the whole table, and the
    // search of a record or mapping that is duplicated or out of order finds what a binary search finds (#341).
    // tests/tools/generate_variation_sequence_reference.py says what each case patches.
    [Test]
    [MethodDataSource(nameof(DamageCases))]
    public async Task DamagedFormat14SubtableShapesAsInHarfBuzz(string name)
    {
        DamageRow row = HarfBuzzDamage.Rows.Single(r => r.Case == name);
        byte[] font = VariationFontBytes.Read("VariationSequences.ttf");
        Span<byte> cmap = VariationFontBytes.Table(font, "cmap");
        foreach (long[] patch in row.Patches)
        {
            for (int i = 0; i < patch[1]; i++)
            {
                cmap[(int)patch[0] + i] = (byte)(patch[2] >> (8 * (int)(patch[1] - 1 - i)));
            }
        }

        ShapedGlyph[] glyphs = TextShaper.Shape(VariationFontBytes.Load(font).CreateFont(12), HarfBuzzDamage.Text);

        await Assert.That(Describe(glyphs)).IsEqualTo(string.Join(' ', row.Glyphs.Select(g => $"{g[0]}@{g[1]}+{g[2]}")));
    }

    private static string Describe(IEnumerable<ShapedGlyph> glyphs)
        => string.Join(' ', glyphs.Select(g => $"{g.GlyphId}@{g.Cluster}+{g.XAdvance}"));

    private sealed class Reference
    {
        public JsonElement[][] Rows { get; set; } = [];
    }

    private sealed class DamageReference
    {
        public string Text { get; set; } = string.Empty;

        public DamageRow[] Rows { get; set; } = [];
    }

    private sealed class DamageRow
    {
        public string Case { get; set; } = string.Empty;

        public long[][] Patches { get; set; } = [];

        public int[][] Glyphs { get; set; } = [];
    }
}
