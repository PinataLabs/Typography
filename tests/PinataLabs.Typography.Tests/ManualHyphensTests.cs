// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using PinataLabs.Typography.Unicode;

namespace PinataLabs.Typography.Tests;

/// <summary>
/// With <see cref="Hyphens.Manual"/>, a line that breaks after a soft hyphen (U+00AD) ends with a hyphen of the font of its
/// word, as CSS Text 3 <c>hyphens: manual</c> draws it.
/// </summary>
public class ManualHyphensTests
{
    private const char Shy = '\u00AD';

    private static readonly FontCollection Fonts = new();

    // DejaVu Sans has U+2010 and Hebrew. Open Sans has U+002D but not U+2010.
    private static readonly Font DejaVu = Fonts.Add(TestFonts.Anchor2FontFile).CreateFont(24);

    private static readonly Font OpenSans = Fonts.Add(TestFonts.OpenSansFile).CreateFont(24);

    private static readonly Font Segoe = Fonts.Add(TestFonts.SegeouiFontFile).CreateFont(24);

    private static readonly Font Korean = Fonts.Add(TestFonts.NotoSansKRRegular).CreateFont(24);

    [Test]
    public async Task BreakAtSoftHyphen_DrawsAHyphenAndTheLineFits()
    {
        TextOptions options = new(DejaVu) { WrappingLength = Width("hyphen\u2010", DejaVu) + 1 };

        GlyphLayout[][] lines = GetLines($"hyphen{Shy}ation", options);

        await Assert.That(Text(lines)).IsEqualTo("hyphen\u2010|ation");
        GlyphLayout hyphen = lines[0][^1];
        await Assert.That(hyphen.Glyph.GlyphMetrics.GlyphType).IsEqualTo(GlyphType.Hyphen);
        await AssertLinesFit($"hyphen{Shy}ation", options);
    }

    // The hyphen makes "ab cd-" too long, so the line breaks at the space, and "cdef" then fits on the second line
    // without a break at the soft hyphen. Without hyphens the soft hyphen ends the first line.
    [Test]
    public async Task LineThatDoesNotFitWithItsHyphen_BreaksAtAnEarlierOpportunity()
    {
        float hyphen = Width("\u2010", DejaVu);
        string text = $"ab cd{Shy}ef";
        TextOptions options = new(DejaVu) { WrappingLength = Width("ab cd", DejaVu) + (hyphen * .5F) };

        await Assert.That(Text(GetLines(text, options))).IsEqualTo($"ab|cd{Shy}ef");
        await AssertLinesFit(text, options);

        options.Hyphens = Hyphens.None;
        await Assert.That(Text(GetLines(text, options))).IsEqualTo($"ab cd{Shy}|ef");
    }

    [Test]
    public async Task NoBreakAtSoftHyphen_DrawsNothing()
    {
        TextOptions options = new(DejaVu);

        IReadOnlyList<GlyphLayout> glyphs = TextLayout.GenerateLayout($"ab{Shy}cd".AsSpan(), options);

        await Assert.That(glyphs.Any(g => g.Glyph.GlyphMetrics.GlyphType == GlyphType.Hyphen)).IsFalse();
        await Assert.That(glyphs.Single(g => g.CodePoint == new CodePoint(Shy)).AdvanceX).IsEqualTo(0F);
        await Assert.That(Width($"ab{Shy}cd", DejaVu)).IsEqualTo(Width("abcd", DejaVu)).Within(.001F);
    }

    [Test]
    public async Task SoftHyphenAtTheEndOfTheText_DrawsNothing()
    {
        TextOptions options = new(DejaVu) { WrappingLength = Width("ab cd", DejaVu) - 1 };

        GlyphLayout[][] lines = GetLines($"ab cd{Shy}", options);

        await Assert.That(Text(lines)).IsEqualTo($"ab|cd{Shy}");
        await Assert.That(lines.SelectMany(x => x).Any(g => g.Glyph.GlyphMetrics.GlyphType == GlyphType.Hyphen)).IsFalse();
    }

    // Two soft hyphens make one break opportunity, after the second, and the line shows one hyphen there.
    [Test]
    public async Task ConsecutiveSoftHyphens_DrawOneHyphen()
    {
        TextOptions options = new(DejaVu) { WrappingLength = Width("ab\u2010", DejaVu) + 1 };

        GlyphLayout[][] lines = GetLines($"ab{Shy}{Shy}cd", options);

        await Assert.That(Text(lines)).IsEqualTo($"ab{Shy}\u2010|cd");
        await Assert.That(lines[0].Count(g => g.Glyph.GlyphMetrics.GlyphType == GlyphType.Hyphen)).IsEqualTo(1);
        await Assert.That(lines[0][^1].StringIndex).IsEqualTo(3);
        await AssertLinesFit($"ab{Shy}{Shy}cd", options);
    }

    [Test]
    public async Task FontWithoutU2010_DrawsHyphenMinus()
    {
        TextOptions options = new(OpenSans) { WrappingLength = Width("hyphen-", OpenSans) + 1 };

        GlyphLayout[][] lines = GetLines($"hyphen{Shy}ation", options);

        await Assert.That(Text(lines)).IsEqualTo("hyphen-|ation");
        GlyphMetrics hyphen = lines[0][^1].Glyph.GlyphMetrics;
        await Assert.That(hyphen.GlyphType).IsEqualTo(GlyphType.Hyphen);

        // HarfBuzz 0.57.0 (uharfbuzz) shapes U+002D in Open Sans to glyph 16.
        await Assert.That(hyphen.GlyphId).IsEqualTo((ushort)16);
    }

    // The font has neither U+2010 nor U+002D, so the line breaks at the soft hyphen with no hyphen, as with Hyphens.None.
    [Test]
    public async Task FontWithoutAHyphen_DrawsNoHyphen()
    {
        Font font = Fonts.Add(TestFonts.SimpleFontFile).CreateFont(24);
        TextOptions options = new(font) { WrappingLength = Width("ab", font) + 1 };

        GlyphLayout[][] lines = GetLines($"ab{Shy}ab", options);

        await Assert.That(Text(lines)).IsEqualTo($"ab{Shy}|ab");
        await Assert.That(lines.SelectMany(x => x).Any(g => g.Glyph.GlyphMetrics.GlyphType == GlyphType.Hyphen)).IsFalse();
    }

    // WordBreaking.BreakAll breaks before the e, after the soft hyphen, but "abcd-" does not fit, so the line breaks
    // before the d instead, which shows no hyphen.
    [Test]
    public async Task BreakAll_LineThatDoesNotFitWithItsHyphen_BreaksBeforeTheWord()
    {
        string text = $"abcd{Shy}ef";
        TextOptions options = new(DejaVu) { WordBreaking = WordBreaking.BreakAll, WrappingLength = Width("abcd", DejaVu) + (Width("\u2010", DejaVu) * .5F) };

        await Assert.That(Text(GetLines(text, options))).IsEqualTo($"abc|d{Shy}ef");
        await AssertLinesFit(text, options);

        options.Hyphens = Hyphens.None;
        await Assert.That(Text(GetLines(text, options))).IsEqualTo($"abcd{Shy}|ef");
    }

    // A Latin word in a right-to-left paragraph reads from left to right, so its hyphen is at its right end. The soft
    // hyphen that Hyphens.None keeps there takes the paragraph level instead, and goes to the left end of the line.
    [Test]
    public async Task RightToLeftParagraph_HyphenOfALatinWordIsAtTheRightOfTheWord()
    {
        TextOptions options = new(DejaVu) { TextDirection = TextDirection.RightToLeft };
        options.WrappingLength = Width("ab\u2010", DejaVu) + 1;

        await Assert.That(Text(GetLines($"ab{Shy}cd", options))).IsEqualTo("ab\u2010|cd");

        options.Hyphens = Hyphens.None;
        await Assert.That(Text(GetLines($"ab{Shy}cd", options))).IsEqualTo($"{Shy}ab|cd");
    }

    // The hyphen belongs to its word, so it takes the decorations and attributes of the run of the word.
    [Test]
    public async Task Hyphen_TakesTheDecorationsOfItsWord()
    {
        TextOptions options = new(DejaVu)
        {
            WrappingLength = Width("hyphen\u2010", DejaVu) + 1,
            TextRuns = [new TextRun { Start = 0, End = 7, TextDecorations = TextDecorations.Underline }],
        };

        GlyphMetrics hyphen = GetLines($"hyphen{Shy}ation", options)[0][^1].Glyph.GlyphMetrics;

        await Assert.That(hyphen.GlyphType).IsEqualTo(GlyphType.Hyphen);
        await Assert.That(hyphen.TextDecorations).IsEqualTo(TextDecorations.Underline);
    }

    // The hyphen takes the StringIndex and GraphemeIndex of its soft hyphen. The decomposed e makes the two differ.
    [Test]
    public async Task Hyphen_HasTheTextIndexOfItsSoftHyphen()
    {
        string text = $"e\u0301ab{Shy}cd";
        TextOptions options = new(DejaVu) { WrappingLength = Width("e\u0301ab\u2010", DejaVu) + 1 };

        GlyphBounds[] bounds = Bounds(text, options);

        GlyphBounds hyphen = bounds.Single(b => b.Codepoint == new CodePoint(0x2010));
        await Assert.That(hyphen.StringIndex).IsEqualTo(4);
        await Assert.That(hyphen.GraphemeIndex).IsEqualTo(3);
        await Assert.That(hyphen.Bounds.Width).IsGreaterThan(0F);
        await Assert.That(bounds.Count(b => b.StringIndex == 4)).IsEqualTo(1);
    }

    [Test]
    public async Task Renderer_SeesTheHyphenAsGlyphTypeHyphen()
    {
        TextOptions options = new(DejaVu) { WrappingLength = Width("hyphen\u2010", DejaVu) + 1 };
        GlyphRenderer renderer = new();

        TextRenderer.RenderTextTo(renderer, $"hyphen{Shy}ation", options);

        await Assert.That(renderer.GlyphKeys.Count(k => k.GlyphType == GlyphType.Hyphen)).IsEqualTo(1);
        await Assert.That(renderer.GlyphKeys.Single(k => k.GlyphType == GlyphType.Hyphen).CodePoint).IsEqualTo(new CodePoint(0x2010));
    }

    // A right-to-left word ends at its left, so its hyphen is drawn left of its letters.
    [Test]
    public async Task RightToLeftParagraph_HyphenIsLeftOfTheHebrewWord()
    {
        string word = "\u05E9\u05DC\u05D5\u05DD";
        TextOptions options = new(Segoe) { TextDirection = TextDirection.RightToLeft };
        options.WrappingLength = Width(word + "\u2010", Segoe, TextDirection.RightToLeft) + 1;

        GlyphLayout[][] lines = GetLines($"{word}{Shy}\u05E2\u05D5\u05DC\u05DD", options);

        GlyphLayout hyphen = lines[0][0];
        await Assert.That(hyphen.Glyph.GlyphMetrics.GlyphType).IsEqualTo(GlyphType.Hyphen);

        // HarfBuzz 0.57.0 (uharfbuzz) shapes U+2010 after a Hebrew letter from right to left to glyph 16 in Segoe UI.
        await Assert.That(hyphen.Glyph.GlyphMetrics.GlyphId).IsEqualTo((ushort)16);
        await Assert.That(lines[0].Skip(1).All(g => g.PenLocation.X >= hyphen.PenLocation.X + hyphen.AdvanceX - .001F)).IsTrue();
        await AssertLinesFit($"{word}{Shy}\u05E2\u05D5\u05DC\u05DD", options);
    }

    // In a left-to-right paragraph the Hebrew word keeps its own direction, so its hyphen is at its left end, between
    // the Latin word and the Hebrew letters, not at the right end of the line.
    [Test]
    public async Task LeftToRightParagraph_HyphenOfAHebrewWordIsAtTheLeftOfTheWord()
    {
        string text = $"ab \u05E9\u05DC\u05D5\u05DD{Shy}\u05E2\u05D5\u05DC\u05DD";
        TextOptions options = new(Segoe) { TextDirection = TextDirection.LeftToRight };
        options.WrappingLength = Width("ab \u05E9\u05DC\u05D5\u05DD\u2010", Segoe) + 1;

        GlyphLayout[] line = GetLines(text, options)[0];

        await Assert.That(Text([line])).IsEqualTo("ab \u2010\u05DD\u05D5\u05DC\u05E9");
        await AssertLinesFit(text, options);
    }

    // Korean breaks between any two syllables, so the words are kept whole and break only at the soft hyphen.
    [Test]
    public async Task VerticalLayout_HyphenEndsTheColumnAndTheColumnFits()
    {
        string text = $"\uAC00\uB098\uB2E4{Shy}\uB77C\uB9C8";
        TextOptions options = new(Korean) { LayoutMode = LayoutMode.VerticalLeftRight, WordBreaking = WordBreaking.KeepAll };
        options.WrappingLength = TextMeasurer.MeasureAdvance("\uAC00\uB098\uB2E4\u2010", options).Height + 1;

        GlyphLayout[][] lines = GetLines(text, options);

        await Assert.That(Text(lines)).IsEqualTo("\uAC00\uB098\uB2E4\u2010|\uB77C\uB9C8");
        GlyphLayout hyphen = lines[0][^1];
        await Assert.That(hyphen.Glyph.GlyphMetrics.GlyphType).IsEqualTo(GlyphType.Hyphen);
        await Assert.That(hyphen.LayoutMode).IsEqualTo(GlyphLayoutMode.Vertical);

        // HarfBuzz 0.57.0 (uharfbuzz) shapes U+2010 from top to bottom to glyph 720 in Noto Sans KR, with an advance of
        // one em down the column.
        await Assert.That(hyphen.Glyph.GlyphMetrics.GlyphId).IsEqualTo((ushort)720);
        await Assert.That(hyphen.AdvanceY).IsEqualTo(24F / 72F).Within(.001F);
        await Assert.That(hyphen.PenLocation.Y).IsGreaterThan(lines[0][^2].PenLocation.Y);
        await AssertLinesFit(text, options);
    }

    // Mixed vertical text turns a Latin word sideways, and its hyphen with it.
    [Test]
    public async Task VerticalMixedLayout_HyphenOfASidewaysWordIsSideways()
    {
        TextOptions options = new(DejaVu) { LayoutMode = LayoutMode.VerticalMixedLeftRight };
        options.WrappingLength = TextMeasurer.MeasureAdvance("hyphen\u2010", options).Height + 1;

        GlyphLayout[][] lines = GetLines($"hyphen{Shy}ation", options);

        await Assert.That(Text(lines)).IsEqualTo("hyphen\u2010|ation");
        await Assert.That(lines[0][^1].Glyph.GlyphMetrics.GlyphType).IsEqualTo(GlyphType.Hyphen);
        await Assert.That(lines[0][^1].LayoutMode).IsEqualTo(GlyphLayoutMode.VerticalRotated);
        await AssertLinesFit($"hyphen{Shy}ation", options);
    }

    // Justification pads the space, and the hyphen stays at the end of the line, which then fills the wrapping length.
    [Test]
    [Arguments(TextJustification.InterWord)]
    [Arguments(TextJustification.InterCharacter)]
    public async Task JustifiedLine_EndsWithItsHyphenAtTheWrappingLength(TextJustification justification)
    {
        string text = $"ab cd{Shy}ef gh";
        TextOptions options = new(DejaVu) { WrappingLength = Width("ab cd\u2010", DejaVu) + 10, TextJustification = justification };

        GlyphLayout[][] lines = GetLines(text, options);

        await Assert.That(Text(lines)).IsEqualTo("ab cd\u2010|ef gh");
        GlyphLayout hyphen = lines[0][^1];
        await Assert.That(hyphen.Glyph.GlyphMetrics.GlyphType).IsEqualTo(GlyphType.Hyphen);
        await Assert.That((hyphen.PenLocation.X + hyphen.AdvanceX) * options.Dpi).IsEqualTo(options.WrappingLength).Within(.01F);
    }

    // A renderer that styles glyphs by their run, as a brush run does, styles the hyphen as its word.
    [Test]
    public async Task Renderer_SeesTheHyphenWithTheTextRunOfItsWord()
    {
        TextOptions options = new(DejaVu)
        {
            WrappingLength = Width("hyphen‐", DejaVu) + 1,
            TextRuns = [new BrushRun { Start = 0, End = 7 }],
        };
        GlyphRenderer renderer = new();

        TextRenderer.RenderTextTo(renderer, $"hyphen{Shy}ation", options);

        GlyphRendererParameters hyphen = renderer.GlyphKeys.Single(k => k.GlyphType == GlyphType.Hyphen);
        GlyphRendererParameters word = renderer.GlyphKeys.First(k => k.CodePoint == new CodePoint('n'));
        await Assert.That(hyphen.TextRun).IsTypeOf<BrushRun>();
        await Assert.That(hyphen.TextRun).IsSameReferenceAs(word.TextRun);
    }

    // The x and its acute accent are one grapheme. A line that breaks anywhere and gives up the word before an unfitting
    // hyphen gives up the whole grapheme, not the accent alone.
    [Test]
    [Arguments(WordBreaking.BreakAll)]
    [Arguments(WordBreaking.BreakWord)]
    public async Task BreakAnywhere_LineThatDoesNotFitWithItsHyphen_KeepsTheGraphemeOfTheWordTogether(WordBreaking wordBreaking)
    {
        string text = $"abcdx́{Shy}fg";
        TextOptions options = new(DejaVu) { WordBreaking = wordBreaking, WrappingLength = Width("abcdx́", DejaVu) + (Width("‐", DejaVu) * .5F) };

        await Assert.That(Text(GetLines(text, options))).IsEqualTo($"abcd|x́{Shy}fg");
    }

    // Carter One has no combining acute, so the accent of the x comes from the fallback font, which has no x and no
    // hyphen. The hyphen is of the font of the x, the letter of the word, which has U+002D and not U+2010.
    [Test]
    public async Task WordEndingInAMarkFromAFallbackFont_TakesTheHyphenOfTheFontOfItsLetter()
    {
        Font carterOne = Fonts.Add(TestFonts.CarterOneFile).CreateFont(24);
        FontFamily accents = Fonts.Add(TestFonts.GposLookupOrderFile);
        TextOptions options = new(carterOne) { FallbackFontFamilies = [accents] };
        options.WrappingLength = TextMeasurer.MeasureAdvance("abx́-", options).Width + 1;

        GlyphLayout[][] lines = GetLines($"abx́{Shy}cd", options);

        await Assert.That(Text(lines)).IsEqualTo("abx́-|cd");
        await Assert.That(lines[0][^1].Glyph.GlyphMetrics.GlyphType).IsEqualTo(GlyphType.Hyphen);
    }

    // The big hyphen of "AB" does not fit, and neither does the small one of "c". With no break that fits, the line
    // breaks where it would without hyphens, after "c", and overflows by the hyphen of "c".
    [Test]
    public async Task LineWithNoBreakThatFitsWithItsHyphen_BreaksAsWithoutHyphens()
    {
        Font big = DejaVu.Family.CreateFont(72);
        Font small = DejaVu.Family.CreateFont(12);
        string text = $"AB{Shy}c{Shy}ef";
        TextOptions options = new(small)
        {
            TextRuns = [new TextRun { Start = 0, End = 3, Font = big }],
            WrappingLength = Width("AB", big) + Width("c", small) + (Width("‐", small) * .5F),
        };

        await Assert.That(Text(GetLines(text, options))).IsEqualTo($"AB{Shy}c‐|ef");

        options.Hyphens = Hyphens.None;
        await Assert.That(Text(GetLines(text, options))).IsEqualTo($"AB{Shy}c{Shy}|ef");
    }

    // WordBreaking.BreakAll breaks before the em space, right after the soft hyphen, and the line fits with its hyphen.
    // The em space does not start the next line, which takes no part in whether the line ends with a hyphen.
    [Test]
    public async Task BreakAll_BreakBeforeASpaceAfterASoftHyphen_DrawsTheHyphenThatTheLineWasFittedWith()
    {
        string text = $"abcd{Shy} ef";
        TextOptions options = new(DejaVu) { WordBreaking = WordBreaking.BreakAll, WrappingLength = Width("abcd‐", DejaVu) + 1 };

        await Assert.That(Text(GetLines(text, options))).IsEqualTo("abcd‐|ef");
        await AssertLinesFit(text, options);
    }

    // Hyphens.None lays the text out exactly as 1.0.x did. The expected glyphs were recorded from the layout before
    // manual hyphens existed: the code point, then the pen location in inches, of each glyph in drawing order.
    [Test]
    [MethodDataSource(nameof(NoneCases))]
    public async Task None_LaysOutAs1_0(int index)
    {
        (Font font, string text, float wrap, TextDirection direction, LayoutMode mode) = Cases()[index];
        TextOptions options = new(font) { WrappingLength = wrap, TextDirection = direction, LayoutMode = mode, Hyphens = Hyphens.None };

        IReadOnlyList<GlyphLayout> glyphs = TextLayout.GenerateLayout(text.AsSpan(), options);
        string[] expected = NoneGolden[index].Split(';');

        await Assert.That(glyphs.Count).IsEqualTo(expected.Length);
        for (int i = 0; i < expected.Length; i++)
        {
            string[] parts = expected[i].Split(':');
            await Assert.That(glyphs[i].CodePoint.Value).IsEqualTo(int.Parse(parts[0], NumberStyles.HexNumber, CultureInfo.InvariantCulture));
            await Assert.That(glyphs[i].PenLocation.X).IsEqualTo(float.Parse(parts[1], CultureInfo.InvariantCulture)).Within(.0002F);
            await Assert.That(glyphs[i].PenLocation.Y).IsEqualTo(float.Parse(parts[2], CultureInfo.InvariantCulture)).Within(.0002F);
        }
    }

    public static IEnumerable<int> NoneCases() => Enumerable.Range(0, NoneGolden.Length);

    private static (Font Font, string Text, float Wrap, TextDirection Direction, LayoutMode Mode)[] Cases() =>
    [
        (DejaVu, $"Typo{Shy}graphy hy{Shy}phen{Shy}ation", 90, TextDirection.LeftToRight, LayoutMode.HorizontalTopBottom),
        (DejaVu, $"Typo{Shy}graphy hy{Shy}phen{Shy}ation", 140, TextDirection.LeftToRight, LayoutMode.HorizontalTopBottom),
        (DejaVu, $"ab{Shy}{Shy}cd ef{Shy}", 30, TextDirection.LeftToRight, LayoutMode.HorizontalTopBottom),
        (Segoe, $"\u05E9\u05DC\u05D5\u05DD{Shy}\u05E2\u05D5\u05DC\u05DD \u05D0\u05D1{Shy}\u05D2", 60, TextDirection.RightToLeft, LayoutMode.HorizontalTopBottom),
        (DejaVu, $"Typo{Shy}graphy hy{Shy}phen", 90, TextDirection.LeftToRight, LayoutMode.VerticalMixedLeftRight),
    ];

    private static readonly string[] NoneGolden =
    [
        "54:0.0000:0.2821;79:0.1517:0.2821;70:0.3490:0.2821;6F:0.5605:0.2821;AD:0.7645:0.2821;67:0.0000:0.6154;72:0.2116:0.6154;61:0.3486:0.6154;70:0.5529:0.6154;68:0.7645:0.6154;79:0.9757:0.6154;68:0.0000:0.9487;79:0.2113:0.9487;AD:0.4085:0.9487;70:0.4085:0.9487;68:0.6201:0.9487;65:0.8314:0.9487;6E:1.0365:0.9487;AD:1.2477:0.9487;61:0.0000:1.2821;74:0.2043:1.2821;69:0.3350:1.2821;6F:0.4276:1.2821;6E:0.6315:1.2821",
        "54:0.0000:0.2821;79:0.1517:0.2821;70:0.3490:0.2821;6F:0.5605:0.2821;AD:0.7645:0.2821;67:0.7645:0.2821;72:0.9761:0.2821;61:1.1131:0.2821;70:1.3174:0.2821;68:1.5290:0.2821;79:1.7402:0.2821;68:0.0000:0.6154;79:0.2113:0.6154;AD:0.4085:0.6154;70:0.4085:0.6154;68:0.6201:0.6154;65:0.8314:0.6154;6E:1.0365:0.6154;AD:1.2477:0.6154;61:0.0000:0.9487;74:0.2043:0.9487;69:0.3350:0.9487;6F:0.4276:0.9487;6E:0.6315:0.9487",
        "61:0.0000:0.2821;62:0.2043:0.2821;AD:0.4159:0.2821;AD:0.4159:0.2821;63:0.0000:0.6154;64:0.1833:0.6154;65:0.0000:0.9487;66:0.2051:0.9487;AD:0.3224:0.9487",
        "AD:0.0675:0.3047;5DD:0.0675:0.3047;5D5:0.2988:0.3047;5DC:0.3882:0.3047;5E9:0.5718:0.3047;5DD:0.1357:0.6380;5DC:0.3670:0.6380;5D5:0.5425:0.6380;5E2:0.6318:0.6380;5D2:0.2848:0.9714;AD:0.4310:0.9714;5D1:0.4310:0.9714;5D0:0.6211:0.9714",
        "54:0.0513:0.0000;79:0.0513:0.1517;70:0.0513:0.3490;6F:0.0513:0.5605;AD:0.0513:0.7645;67:0.3846:0.0000;72:0.3846:0.2116;61:0.3846:0.3486;70:0.3846:0.5529;68:0.3846:0.7645;79:0.3846:0.9757;68:0.7179:0.0000;79:0.7179:0.2113;AD:0.7179:0.4085;70:0.7179:0.4085;68:0.7179:0.6201;65:0.7179:0.8314;6E:0.7179:1.0365",
    ];

    private static GlyphBounds[] Bounds(string text, TextOptions options)
    {
        TextMeasurer.TryMeasureCharacterBounds(text, options, out ReadOnlySpan<GlyphBounds> bounds);
        return bounds.ToArray();
    }

    private static float Width(string text, Font font, TextDirection direction = TextDirection.LeftToRight)
        => TextMeasurer.MeasureAdvance(text, new TextOptions(font) { TextDirection = direction }).Width;

    // Each line, as the layout gives it, is no longer than the wrapping length.
    private static async Task AssertLinesFit(string text, TextOptions options)
    {
        foreach (LineMetrics line in TextMeasurer.GetLineMetrics(text, options))
        {
            await Assert.That(line.Extent).IsLessThanOrEqualTo(options.WrappingLength);
        }
    }

    // The glyphs of each line, in the order the layout draws them.
    private static GlyphLayout[][] GetLines(string text, TextOptions options)
    {
        List<List<GlyphLayout>> lines = [];
        foreach (GlyphLayout glyph in TextLayout.GenerateLayout(text.AsSpan(), options))
        {
            if (glyph.IsStartOfLine)
            {
                lines.Add([]);
            }

            lines[^1].Add(glyph);
        }

        return lines.Select(x => x.ToArray()).ToArray();
    }

    private static string Text(GlyphLayout[][] lines)
        => string.Join("|", lines.Select(line => string.Concat(line.Select(x => x.CodePoint.ToString()))));

    private sealed class BrushRun : TextRun
    {
    }
}
