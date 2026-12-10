// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using PinataLabs.Typography.Unicode;

namespace PinataLabs.Typography.Tests;

/// <summary>
/// <see cref="TextMeasurer.GetLineMetrics(string, TextOptions)"/> gives the lines that the layout breaks the text into,
/// where the layout draws them.
/// </summary>
public class LineMetricsTests
{
    private const float Tolerance = 0.01F;

    private static readonly FontCollection Fonts = new();

    private static readonly Font OpenSans = Fonts.Add(TestFonts.OpenSansFile).CreateFont(12);

    private static readonly Font Arabic = Fonts.Add(TestFonts.ArabicFontFile).CreateFont(12);

    private static readonly Font Chinese = Fonts.Add(TestFonts.NotoSansSCThinFile).CreateFont(12);

    private static readonly FontFamily Emoji = Fonts.Add(TestFonts.TwemojiMozillaFile);

    [Test]
    public async Task EmptyText_HasNoLine()
        => await Assert.That(TextMeasurer.GetLineMetrics(string.Empty, new TextOptions(OpenSans))).IsEmpty();

    // A variation selector alone is laid out as nothing, so the text has no glyph and measures as nothing. The lines still
    // cover the text, so the one line holds all of it, at the origin and with no size.
    [Test]
    [Arguments("️", 1, 1)]
    [Arguments("️️", 2, 1)]
    public async Task TextWithNoLaidOutCharacter_IsOneEmptyLineCoveringTheText(string text, int length, int graphemes)
    {
        TextOptions options = new(OpenSans) { Origin = new Vector2(10, 20) };

        LineMetrics[] lines = TextMeasurer.GetLineMetrics(text, options);

        await Assert.That(lines.Length).IsEqualTo(1);
        await Assert.That((lines[0].StringIndex, lines[0].StringLength)).IsEqualTo((0, length));
        await Assert.That((lines[0].GraphemeIndex, lines[0].GraphemeCount)).IsEqualTo((0, graphemes));
        await Assert.That(lines[0].Start.X).IsEqualTo(10).Within(Tolerance);
        await Assert.That(lines[0].Start.Y).IsEqualTo(20).Within(Tolerance);
        await Assert.That(lines[0].Extent).IsEqualTo(0).Within(Tolerance);
        await Assert.That(lines[0].LineHeight).IsEqualTo(0).Within(Tolerance);
    }

    // The lines cover the text in order with no gap. The space at the wrap and the line feed are in the line they end.
    [Test]
    public async Task Ranges_CoverTheTextWithNoGap()
    {
        const string text = "one two three\nfour";
        TextOptions options = new(OpenSans);
        options.WrappingLength = TextMeasurer.MeasureAdvance("one two", options).Width + 1;

        LineMetrics[] lines = TextMeasurer.GetLineMetrics(text, options);

        await Assert.That(lines.Select(l => text.Substring(l.StringIndex, l.StringLength))).IsEquivalentTo(["one two ", "three\n", "four"], TUnit.Assertions.Enums.CollectionOrdering.Matching);
        await Assert.That(lines.Select(l => (l.GraphemeIndex, l.GraphemeCount))).IsEquivalentTo([(0, 8), (8, 6), (14, 4)], TUnit.Assertions.Enums.CollectionOrdering.Matching);
        await Assert.That(lines.Length).IsEqualTo(TextMeasurer.CountLines(text, options));
    }

    // A character outside the BMP is two UTF-16 code units and one grapheme.
    [Test]
    public async Task SurrogatePairs_CountInCodeUnitsAndGraphemes()
    {
        const string text = "a\U0001F600\nb\U0001F600";
        TextOptions options = new(OpenSans) { FallbackFontFamilies = [Emoji] };

        LineMetrics[] lines = TextMeasurer.GetLineMetrics(text, options);

        await Assert.That(lines.Select(l => (l.StringIndex, l.StringLength))).IsEquivalentTo([(0, 4), (4, 3)], TUnit.Assertions.Enums.CollectionOrdering.Matching);
        await Assert.That(lines.Select(l => (l.GraphemeIndex, l.GraphemeCount))).IsEquivalentTo([(0, 3), (3, 2)], TUnit.Assertions.Enums.CollectionOrdering.Matching);
    }

    // An empty line between two line feeds takes the height of a line, and holds its line feed.
    [Test]
    public async Task EmptyLine_IsALine()
    {
        const string text = "a\n\nb";
        TextOptions options = new(OpenSans);

        LineMetrics[] lines = TextMeasurer.GetLineMetrics(text, options);

        await Assert.That(lines.Select(l => (l.StringIndex, l.StringLength))).IsEquivalentTo([(0, 2), (2, 1), (3, 1)], TUnit.Assertions.Enums.CollectionOrdering.Matching);
        await Assert.That(lines[1].Extent).IsEqualTo(0).Within(Tolerance);
        await Assert.That(lines[2].Start.Y).IsEqualTo(lines[0].Start.Y + lines[0].LineHeight + lines[1].LineHeight).Within(Tolerance);
        await Assert.That(lines.Sum(l => l.LineHeight)).IsEqualTo(TextMeasurer.MeasureAdvance(text, options).Height).Within(1F);
    }

    // The line boxes stack with no gap, and add up to the height that MeasureAdvance gives, which rounds up to a pixel.
    // The baseline is the ascender below the top of the box, where the flat foot of H sits, with any line spacing.
    [Test]
    [Arguments(1F)]
    [Arguments(1.5F)]
    public async Task LineBoxes_StackAndHoldTheBaseline(float lineSpacing)
    {
        const string text = "HHH HHH\nHH";
        TextOptions options = new(OpenSans) { LineSpacing = lineSpacing, Origin = new Vector2(30, 40) };
        LineMetrics[] lines = TextMeasurer.GetLineMetrics(text, options);
        GlyphBounds[] glyphs = Bounds(text, options);

        await Assert.That(lines.Length).IsEqualTo(2);
        await Assert.That(glyphs.Count(g => g.Codepoint.Value == 'H')).IsEqualTo(8);
        await Assert.That(lines[0].Start.Y).IsEqualTo(40).Within(Tolerance);
        await Assert.That(lines[1].Start.Y).IsEqualTo(lines[0].Start.Y + lines[0].LineHeight).Within(Tolerance);
        await Assert.That(lines.Sum(l => l.LineHeight)).IsEqualTo(TextMeasurer.MeasureAdvance(text, options).Height).Within(1F);

        foreach (LineMetrics line in lines)
        {
            await Assert.That(line.Ascender + line.Descender).IsEqualTo(line.LineHeight).Within(Tolerance);
            await Assert.That(line.Start.X).IsEqualTo(30).Within(Tolerance);
            foreach (GlyphBounds h in glyphs.Where(g => g.Codepoint.Value == 'H' && InLine(line, g)))
            {
                await Assert.That(h.Bounds.Bottom).IsEqualTo(line.Start.Y + line.Ascender).Within(Tolerance);
            }
        }
    }

    // Each glyph is inside the box of the line that holds its character, whatever the alignment and direction.
    [Test]
    [Arguments(TextAlignment.Start, false)]
    [Arguments(TextAlignment.Center, false)]
    [Arguments(TextAlignment.End, false)]
    [Arguments(TextAlignment.Start, true)]
    [Arguments(TextAlignment.End, true)]
    public async Task Glyphs_AreInTheBoxOfTheirLine(TextAlignment alignment, bool rightToLeft)
    {
        string text = rightToLeft
            ? "مرحبا بكم مرحبا\nمرحبا"
            : "lorem ipsum dolor sit amet\nconsectetur";
        TextOptions options = new(Arabic)
        {
            FallbackFontFamilies = [OpenSans.Family],
            TextAlignment = alignment,
            WrappingLength = 120,
        };

        LineMetrics[] lines = TextMeasurer.GetLineMetrics(text, options);
        GlyphBounds[] glyphs = Bounds(text, options);

        await Assert.That(lines.Length).IsGreaterThan(1);
        await Assert.That(glyphs.Length).IsGreaterThan(text.Length / 2);
        await Assert.That(lines.Length).IsEqualTo(TextMeasurer.CountLines(text, options));
        foreach (GlyphBounds glyph in glyphs.Where(g => !CodePoint.IsWhiteSpace(g.Codepoint)))
        {
            LineMetrics line = lines.Single(l => InLine(l, glyph));
            float x = (glyph.Bounds.Left + glyph.Bounds.Right) / 2;
            float y = (glyph.Bounds.Top + glyph.Bounds.Bottom) / 2;
            await Assert.That(x).IsBetween(line.Start.X, line.Start.X + line.Extent);
            await Assert.That(y).IsBetween(line.Start.Y, line.Start.Y + line.LineHeight);
        }
    }

    // A line that is alone in its text is as long as the text's advance.
    [Test]
    public async Task Extent_IsTheAdvanceOfTheLine()
    {
        LineMetrics line = TextMeasurer.GetLineMetrics("Hello, world", new TextOptions(OpenSans)).Single();

        await Assert.That(line.Extent).IsEqualTo(TextMeasurer.MeasureAdvance("Hello, world", new TextOptions(OpenSans)).Width).Within(1F);
    }

    // A layout that stacks its lines from the bottom up puts the first line of the text at the bottom.
    [Test]
    public async Task BottomToTop_PutsTheFirstLineAtTheBottom()
    {
        LineMetrics[] lines = TextMeasurer.GetLineMetrics("one\ntwo", new TextOptions(OpenSans) { LayoutMode = LayoutMode.HorizontalBottomTop });

        await Assert.That(lines.Select(l => l.StringIndex)).IsEquivalentTo([0, 4], TUnit.Assertions.Enums.CollectionOrdering.Matching);
        await Assert.That(lines[0].Start.Y).IsEqualTo(lines[1].Start.Y + lines[1].LineHeight).Within(Tolerance);
    }

    // In vertical text a line is a column. Its extent runs down the column, its line height across it, and its glyphs
    // sit on the central baseline. The columns stack left to right or right to left.
    [Test]
    [Arguments(LayoutMode.VerticalLeftRight)]
    [Arguments(LayoutMode.VerticalRightLeft)]
    [Arguments(LayoutMode.VerticalMixedLeftRight)]
    [Arguments(LayoutMode.VerticalMixedRightLeft)]
    public async Task VerticalText_GivesColumns(LayoutMode layoutMode)
    {
        const string text = "中文字\n中文";
        TextOptions options = new(Chinese) { LayoutMode = layoutMode };

        LineMetrics[] lines = TextMeasurer.GetLineMetrics(text, options);
        GlyphBounds[] glyphs = Bounds(text, options);
        FontRectangle advance = TextMeasurer.MeasureAdvance(text, options);

        await Assert.That(lines.Select(l => (l.StringIndex, l.StringLength))).IsEquivalentTo([(0, 4), (4, 2)], TUnit.Assertions.Enums.CollectionOrdering.Matching);
        await Assert.That(lines.Sum(l => l.LineHeight)).IsEqualTo(advance.Width).Within(1F);
        await Assert.That(lines[0].Extent).IsEqualTo(advance.Height).Within(1F);

        await Assert.That(glyphs.Length).IsEqualTo(5);

        bool leftToRight = layoutMode is LayoutMode.VerticalLeftRight or LayoutMode.VerticalMixedLeftRight;
        float step = leftToRight ? lines[0].LineHeight : -lines[1].LineHeight;
        await Assert.That(lines[1].Start.X).IsEqualTo(lines[0].Start.X + step).Within(Tolerance);

        foreach (GlyphBounds glyph in glyphs)
        {
            LineMetrics line = lines.Single(l => InLine(l, glyph));
            await Assert.That(line.Ascender).IsEqualTo(line.LineHeight / 2).Within(Tolerance);
            await Assert.That((glyph.Bounds.Left + glyph.Bounds.Right) / 2).IsEqualTo(line.Start.X + line.Ascender).Within(0.5F);
            await Assert.That(glyph.Bounds.Top).IsBetween(line.Start.Y, line.Start.Y + line.Extent);
        }
    }

    private static GlyphBounds[] Bounds(string text, TextOptions options)
    {
        TextMeasurer.TryMeasureCharacterBounds(text, options, out ReadOnlySpan<GlyphBounds> bounds);
        return bounds.ToArray();
    }

    private static bool InLine(LineMetrics line, GlyphBounds glyph)
        => glyph.StringIndex >= line.StringIndex && glyph.StringIndex < line.StringIndex + line.StringLength;
}
