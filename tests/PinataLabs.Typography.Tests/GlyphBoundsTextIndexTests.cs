// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System;
using System.Linq;
using System.Threading.Tasks;
using PinataLabs.Typography.Unicode;

namespace PinataLabs.Typography.Tests;

/// <summary>
/// Each <see cref="GlyphBounds"/> that the measuring methods give maps back to the characters of its glyph: the UTF-16
/// index of the first character of its cluster, and the index of its grapheme.
/// </summary>
public class GlyphBoundsTextIndexTests
{
    private static readonly FontCollection Fonts = new();

    private static readonly Font OpenSans = Fonts.Add(TestFonts.OpenSansFile).CreateFont(12);

    private static readonly Font Arabic = Fonts.Add(TestFonts.ArabicFontFile).CreateFont(12);

    private static readonly FontFamily Chinese = Fonts.Add(TestFonts.NotoSansSCThinFile);

    private static readonly FontFamily Emoji = Fonts.Add(TestFonts.TwemojiMozillaFile);

    private static readonly Font Devanagari = Fonts.Add(TestFonts.NotoSansDevanagariRegular).CreateFont(12);

    private static readonly Font TextShaperFont = Fonts.Add(TestFonts.GetPath("TextShaper.ttf")).CreateFont(12);

    // Mapping by code point fails when a character repeats. The index tells the two l and the two o apart.
    [Test]
    public async Task RepeatedCharacters_MapToTheirOwnIndex()
    {
        GlyphBounds[] glyphs = Bounds("hello wool", new TextOptions(OpenSans));

        await Assert.That(glyphs.Select(g => g.StringIndex)).IsEquivalentTo(Enumerable.Range(0, 10), TUnit.Assertions.Enums.CollectionOrdering.Matching);
        await Assert.That(glyphs.Select(g => g.GraphemeIndex)).IsEquivalentTo(Enumerable.Range(0, 10), TUnit.Assertions.Enums.CollectionOrdering.Matching);
        await AssertEachGlyphIsItsCharacter("hello wool", glyphs);
    }

    // Every measuring method gives the same indices, in the same order.
    [Test]
    public async Task EveryMeasuringMethod_GivesTheSameIndices()
    {
        const string text = "office á";
        TextOptions options = new(TextShaperFont);
        TextMeasurer.TryMeasureCharacterAdvances(text, options, out ReadOnlySpan<GlyphBounds> advances);
        (int, int)[] fromAdvances = Indices(advances);
        TextMeasurer.TryMeasureCharacterSizes(text, options, out ReadOnlySpan<GlyphBounds> sizes);
        (int, int)[] fromSizes = Indices(sizes);
        TextMeasurer.TryMeasureCharacterBounds(text, options, out ReadOnlySpan<GlyphBounds> bounds);
        (int, int)[] fromBounds = Indices(bounds);

        await Assert.That(fromAdvances).IsEquivalentTo(fromBounds, TUnit.Assertions.Enums.CollectionOrdering.Matching);
        await Assert.That(fromSizes).IsEquivalentTo(fromBounds, TUnit.Assertions.Enums.CollectionOrdering.Matching);

        static (int, int)[] Indices(ReadOnlySpan<GlyphBounds> glyphs)
            => glyphs.ToArray().Select(g => (g.StringIndex, g.GraphemeIndex)).ToArray();
    }

    // The fi ligature is one glyph for two characters. It takes the index of f, and the glyph after it the index of the
    // character after i. TextShaper gives the same clusters.
    [Test]
    public async Task Ligature_TakesTheIndexOfItsFirstCharacter()
    {
        const string text = "fifi";
        TextOptions options = new(TextShaperFont);
        GlyphBounds[] glyphs = Bounds(text, options);

        await Assert.That(glyphs.Select(g => g.StringIndex)).IsEquivalentTo([0, 2], TUnit.Assertions.Enums.CollectionOrdering.Matching);
        await Assert.That(glyphs.Select(g => g.GraphemeIndex)).IsEquivalentTo([0, 2], TUnit.Assertions.Enums.CollectionOrdering.Matching);
        await AssertClustersOfTextShaper(text, TextShaperFont, glyphs);
    }

    // A mark is in the cluster and the grapheme of its base. U+0301 has no precomposed form with q, so it stays a glyph.
    [Test]
    public async Task Mark_TakesTheIndexOfItsBase()
    {
        const string text = "q́q́";
        GlyphBounds[] glyphs = Bounds(text, new TextOptions(OpenSans));

        await Assert.That(glyphs.Select(g => g.StringIndex)).IsEquivalentTo([0, 0, 2, 2], TUnit.Assertions.Enums.CollectionOrdering.Matching);
        await Assert.That(glyphs.Select(g => g.GraphemeIndex)).IsEquivalentTo([0, 0, 1, 1], TUnit.Assertions.Enums.CollectionOrdering.Matching);
        await AssertClustersOfTextShaper(text, OpenSans, glyphs);
    }

    // Arabic is drawn from right to left, so the glyphs come in the reverse order of the text, and each keeps the index
    // of its character in the text.
    [Test]
    public async Task RightToLeftText_KeepsTheLogicalIndices()
    {
        const string text = "مرحبا مرحبا";
        GlyphBounds[] glyphs = Bounds(text, new TextOptions(Arabic));

        await Assert.That(glyphs.Select(g => g.StringIndex)).IsEquivalentTo(Enumerable.Range(0, text.Length).Reverse(), TUnit.Assertions.Enums.CollectionOrdering.Matching);
        await AssertEachGlyphIsItsCharacter(text, glyphs);
        await AssertClustersOfTextShaper(text, Arabic, glyphs);
    }

    // In left-to-right text with an Arabic word, the Arabic glyphs are in visual order, from the last letter to the
    // first, and the first letter is drawn to the right of the last.
    [Test]
    public async Task MixedDirectionText_KeepsTheLogicalIndices()
    {
        const string text = "ab مرحبا cd";
        TextOptions options = new(Arabic) { FallbackFontFamilies = [OpenSans.Family] };
        GlyphBounds[] glyphs = Bounds(text, options);

        await Assert.That(glyphs.Select(g => g.StringIndex)).IsEquivalentTo([0, 1, 2, 7, 6, 5, 4, 3, 8, 9, 10], TUnit.Assertions.Enums.CollectionOrdering.Matching);
        await AssertEachGlyphIsItsCharacter(text, glyphs);

        GlyphBounds first = glyphs.Single(g => g.StringIndex == 3);
        GlyphBounds last = glyphs.Single(g => g.StringIndex == 7);
        await Assert.That(first.Bounds.Left).IsGreaterThan(last.Bounds.Right);
    }

    // The fallback font draws the Han characters, which the font of the text lacks. Each keeps its own index.
    [Test]
    public async Task FallbackFontGlyphs_KeepTheirIndices()
    {
        const string text = "a中b中";
        TextOptions options = new(OpenSans) { FallbackFontFamilies = [Chinese] };
        GlyphBounds[] glyphs = Bounds(text, options);

        await Assert.That(glyphs.Select(g => g.StringIndex)).IsEquivalentTo([0, 1, 2, 3], TUnit.Assertions.Enums.CollectionOrdering.Matching);
        await AssertEachGlyphIsItsCharacter(text, glyphs);
    }

    // A character outside the BMP takes two UTF-16 code units and is one grapheme, so the two indices part after it.
    // The fallback emoji font draws it in color layers, and each layer takes the index of the character.
    [Test]
    public async Task SurrogatePair_CountsTwoCodeUnitsAndOneGrapheme()
    {
        const string text = "a\U0001F600b\U0001F600";
        TextOptions options = new(OpenSans) { FallbackFontFamilies = [Emoji] };
        GlyphBounds[] glyphs = Bounds(text, options);

        GlyphBounds[] layers = glyphs.Where(g => g.Codepoint.Value == 0x1F600).ToArray();
        await Assert.That(layers.Length).IsGreaterThan(2);
        await Assert.That(layers.Select(g => g.StringIndex).Distinct()).IsEquivalentTo([1, 4]);
        await Assert.That(layers.Where(g => g.StringIndex == 1).Select(g => g.GraphemeIndex).Distinct()).IsEquivalentTo([1]);
        await Assert.That(layers.Where(g => g.StringIndex == 4).Select(g => g.GraphemeIndex).Distinct()).IsEquivalentTo([3]);

        GlyphBounds b = glyphs.Single(g => g.Codepoint.Value == 'b');
        await Assert.That((b.StringIndex, b.GraphemeIndex)).IsEqualTo((3, 2));
    }

    // Vertical text keeps the order of the text down the column, in upright and in mixed layout.
    [Test]
    [Arguments(LayoutMode.VerticalLeftRight)]
    [Arguments(LayoutMode.VerticalMixedRightLeft)]
    public async Task VerticalText_KeepsTheLogicalIndices(LayoutMode layoutMode)
    {
        const string text = "中a中a";
        TextOptions options = new(Chinese.CreateFont(12)) { LayoutMode = layoutMode, FallbackFontFamilies = [OpenSans.Family] };
        GlyphBounds[] glyphs = Bounds(text, options);

        await Assert.That(glyphs.Select(g => g.StringIndex)).IsEquivalentTo([0, 1, 2, 3], TUnit.Assertions.Enums.CollectionOrdering.Matching);
        await AssertEachGlyphIsItsCharacter(text, glyphs);
        await Assert.That(glyphs[2].Bounds.Top).IsGreaterThan(glyphs[0].Bounds.Top);
    }

    // A reordering moves the vowel sign i before its consonant, and a sign with no base gets a dotted circle before it.
    // TextShaper gives the cluster of each glyph in drawing order, and the layout gives the same one to the same glyph, so
    // a glyph that shares an offset with another still has its own cluster.
    [Test]
    [Arguments("कि")]
    [Arguments("किकि")]
    [Arguments("निख")]
    [Arguments("ि")]
    [Arguments("aि")]
    [Arguments("क्षि")]
    [Arguments("र्कि")]
    [Arguments("कें")]
    [Arguments("ंका")]
    public async Task IndicGlyphs_HaveTheClusterOfTextShaper(string text)
    {
        GlyphBounds[] glyphs = Bounds(text, new TextOptions(Devanagari));
        int[] expected = TextShaper.Shape(Devanagari, text).Select(g => g.Cluster).ToArray();

        await Assert.That(glyphs.Select(g => g.StringIndex)).IsEquivalentTo(expected, TUnit.Assertions.Enums.CollectionOrdering.Matching);
    }

    // A shaper can put glyphs of two clusters at one offset: Thai sara am splits into a nikhahit that moves before the tone
    // mark, which keeps the cluster of the tone mark, and a sara aa, which keeps its own. Each glyph gives the cluster of
    // TextShaper for that glyph, not the one of the last glyph at the offset.
    [Test]
    [Arguments("NormalizationThai.ttf", "ก่ำ")]
    [Arguments("NormalizationThai.ttf", "กิ่ำ")]
    [Arguments("NormalizationThai.ttf", "กำำ")]
    [Arguments("NormalizationThai.ttf", "ก ้ำ")]
    [Arguments("NormalizationThai.ttf", "ກ່ຳ")]
    [Arguments("NormalizationThai.ttf", "ำ")]
    [Arguments("TextShaperHangul.ttf", "ᄀ〮")]
    public async Task GlyphsThatShareAnOffset_HaveTheirOwnCluster(string fontFile, string text)
    {
        Font font = Fonts.Add(TestFonts.GetPath(fontFile)).CreateFont(12);
        GlyphBounds[] glyphs = Bounds(text, new TextOptions(font));
        int[] expected = TextShaper.Shape(font, text).Select(g => g.Cluster).ToArray();

        await Assert.That(glyphs.Select(g => g.StringIndex)).IsEquivalentTo(expected, TUnit.Assertions.Enums.CollectionOrdering.Matching);
    }

    // A value made with the shipped constructor has no index into the text, and the index takes part in equality.
    [Test]
    public async Task ShippedConstructor_GivesIndicesOfZero()
    {
        FontRectangle box = new(1, 2, 3, 4);
        GlyphBounds plain = new(new CodePoint('a'), in box);
        GlyphBounds indexed = new(new CodePoint('a'), in box, 2, 5);

        await Assert.That((plain.GraphemeIndex, plain.StringIndex)).IsEqualTo((0, 0));
        await Assert.That(default(GlyphBounds).StringIndex).IsEqualTo(0);
        await Assert.That(plain).IsEqualTo(new GlyphBounds(new CodePoint('a'), in box, 0, 0));
        await Assert.That(indexed).IsNotEqualTo(plain);
        await Assert.That(indexed.ToString()).Contains("GraphemeIndex: 2, StringIndex: 5");
    }

    private static GlyphBounds[] Bounds(string text, TextOptions options)
    {
        TextMeasurer.TryMeasureCharacterBounds(text, options, out ReadOnlySpan<GlyphBounds> bounds);
        return bounds.ToArray();
    }

    // The character at the index of each glyph is the code point that the glyph comes from.
    private static async Task AssertEachGlyphIsItsCharacter(string text, GlyphBounds[] glyphs)
    {
        foreach (GlyphBounds glyph in glyphs)
        {
            await Assert.That(CodePoint.DecodeFromUtf16At(text, glyph.StringIndex, out _).Value).IsEqualTo(glyph.Codepoint.Value);
        }
    }

    // TextShaper gives the cluster of each glyph of one run of one font, which the layout must give too.
    private static async Task AssertClustersOfTextShaper(string text, Font font, GlyphBounds[] glyphs)
    {
        int[] expected = TextShaper.Shape(font, text).Select(g => g.Cluster).Order().ToArray();
        int[] actual = glyphs.Select(g => g.StringIndex).Order().ToArray();

        await Assert.That(actual).IsEquivalentTo(expected, TUnit.Assertions.Enums.CollectionOrdering.Matching);
    }
}
