// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using System.Threading.Tasks;
using PinataLabs.Typography.Tables.AdvancedTypographic;

namespace PinataLabs.Typography.Tests;

/// <summary>
/// <see cref="LaidOutText.GetSelectionRectangles(int, int)"/> highlights a range of the text, with one rectangle for each
/// piece of the selection that is contiguous on a line (issue #301). The fonts are built by
/// tests/tools/generate_caret_positions_fonts.py. At 100 points and 72 DPI one em is 100 pixels, so the glyphs are
/// <c>a b c</c> 60, <c>f</c> 35, <c>i</c> 30, <c>f f i</c> 100, <c>alef</c> 50, <c>bet</c> 55, <c>gimel</c> 45, <c>dalet</c>
/// and <c>he</c> 50 and <c>dalet he</c> 100 wide. A vertical advance is 100 pixels, 300 for <c>f f i</c> and 200 for
/// <c>dalet he</c>.
/// </summary>
public class SelectionRectanglesTests
{
    private const float Tolerance = 0.01F;

    private const string Alef = "א";

    private const string Bet = "ב";

    private const string Gimel = "ג";

    private const string Dalet = "ד";

    private const string He = "ה";

    private static readonly FontCollection Fonts = new();

    private static readonly Font WithCarets = Fonts.Add(TestFonts.CaretPositionsFile).CreateFont(100);

    private static readonly Font WithoutCarets = Fonts.Add(TestFonts.CaretPositionsNoCaretsFile).CreateFont(100);

    private static readonly Font Emoji = Fonts.Add(TestFonts.TwemojiMozillaFile).CreateFont(100);

    private static readonly Font DejaVu = Fonts.Add(TestFonts.Anchor2FontFile).CreateFont(24);

    private static readonly Tag English = Tag.Parse("ENG ");

    // The patterns of the example of Liang's thesis: hy-phen-a-tion.
    private static readonly HyphenationPatterns Liang = HyphenationPatterns.Load(new StringReader("hy3ph he2n hen5at 1na n2at 1tio 2io o2n"));

    [Test]
    public async Task ARangeOfOneLine_IsOneRectangleOfTheLineBox()
    {
        LaidOutText text = TextMeasurer.Layout("abc", new TextOptions(WithCarets));
        LineMetrics line = text.Lines[0];

        await AssertRectangles(text.GetSelectionRectangles(0, 1), line, (0, 60));
        await AssertRectangles(text.GetSelectionRectangles(1, 1), line, (60, 120));
        await AssertRectangles(text.GetSelectionRectangles(1, 2), line, (60, 180));
        await AssertRectangles(text.GetSelectionRectangles(0, 3), line, (0, 180));
        await Assert.That(line.LineHeight).IsGreaterThan(100F);
    }

    [Test]
    public async Task TheRectangle_FollowsTheOriginAndTheLineSpacing()
    {
        TextOptions options = new(WithCarets) { Origin = new Vector2(10, 20), LineSpacing = 1.5F };
        LaidOutText text = TextMeasurer.Layout("ab\ncd", options);

        FontRectangle[] rectangles = text.GetSelectionRectangles(1, 3);

        await Assert.That(rectangles.Length).IsEqualTo(2);
        await AssertRectangles([rectangles[0]], text.Lines[0], (70, 130));
        await AssertRectangles([rectangles[1]], text.Lines[1], (10, 70));
        await Assert.That(rectangles[1].Y).IsGreaterThan(rectangles[0].Y + 100);
    }

    // ADR 0003 decision 7. "abc" is followed by Hebrew, in a left-to-right paragraph. The Hebrew run is 150 wide and is
    // drawn from the right, so "alef" is at its right end, from 280 to 330, and "gimel" is at its left end, from 180 to 225.
    [Test]
    public async Task ARangeAcrossABidiBoundary_IsTwoRectanglesOnOneLine()
    {
        LaidOutText text = TextMeasurer.Layout("abc" + Alef + Bet + Gimel, new TextOptions(WithCarets));
        LineMetrics line = text.Lines[0];

        // "c" and "alef" are not next to each other on the screen: "bet" and "gimel" are between them.
        await AssertRectangles(text.GetSelectionRectangles(2, 2), line, (120, 180), (280, 330));
        await AssertRectangles(text.GetSelectionRectangles(2, 3), line, (120, 180), (225, 330));
        await AssertRectangles(text.GetSelectionRectangles(1, 4), line, (60, 180), (225, 330));
    }

    [Test]
    public async Task ARangeThatIsContiguousAcrossABidiBoundary_IsOneRectangle()
    {
        LaidOutText text = TextMeasurer.Layout("abc" + Alef + Bet + Gimel, new TextOptions(WithCarets));
        LineMetrics line = text.Lines[0];

        // "gimel" is at the left end of the Hebrew run, next to "c".
        await AssertRectangles(text.GetSelectionRectangles(2, 4), line, (120, 330));
        await AssertRectangles(text.GetSelectionRectangles(3, 3), line, (180, 330));
        await AssertRectangles(text.GetSelectionRectangles(0, 6), line, (0, 330));
        await AssertRectangles(text.GetSelectionRectangles(5, 1), line, (180, 225));
    }

    [Test]
    public async Task ARangeInTheMiddleOfAHebrewRun_IsOneRectangleAtItsPlace()
    {
        LaidOutText text = TextMeasurer.Layout("abc" + Alef + Bet + Gimel, new TextOptions(WithCarets));

        await AssertRectangles(text.GetSelectionRectangles(4, 1), text.Lines[0], (225, 280));
        await AssertRectangles(text.GetSelectionRectangles(3, 2), text.Lines[0], (225, 330));
    }

    // The unselected letters of a left-to-right word that sits inside Hebrew text are between the selected letters.
    [Test]
    public async Task ALatinRunInsideHebrew_SplitsARangeTheSameWay()
    {
        LaidOutText text = TextMeasurer.Layout(Alef + "ab" + Bet, new TextOptions(WithCarets));
        LineMetrics line = text.Lines[0];

        // The paragraph is right to left, so it reads "alef" at the right, then "ab" going left to right, then "bet". The
        // line is 50 + 120 + 55 wide: bet 0 to 55, "ab" 55 to 175, alef 175 to 225.
        await AssertRectangles(text.GetSelectionRectangles(0, 2), line, (175, 225), (55, 115));
        await AssertRectangles(text.GetSelectionRectangles(0, 4), line, (0, 225));
    }

    [Test]
    public async Task ARightToLeftLine_HighlightsFromTheRight()
    {
        LaidOutText text = TextMeasurer.Layout(Alef + Bet, new TextOptions(WithCarets));
        LineMetrics line = text.Lines[0];

        await AssertRectangles(text.GetSelectionRectangles(0, 1), line, (55, 105));
        await AssertRectangles(text.GetSelectionRectangles(1, 1), line, (0, 55));
        await AssertRectangles(text.GetSelectionRectangles(0, 2), line, (0, 105));
    }

    [Test]
    public async Task ARangeAcrossALineBreak_IsOneRectangleForEachLine()
    {
        LaidOutText text = TextMeasurer.Layout("ab\nca", new TextOptions(WithCarets));

        FontRectangle[] rectangles = text.GetSelectionRectangles(1, 3);

        await Assert.That(text.Lines.Length).IsEqualTo(2);
        await Assert.That(rectangles.Length).IsEqualTo(2);
        await AssertRectangles([rectangles[0]], text.Lines[0], (60, 120));
        await AssertRectangles([rectangles[1]], text.Lines[1], (0, 60));
        await Assert.That(rectangles[1].Y).IsEqualTo(text.Lines[1].Start.Y).Within(Tolerance);
    }

    // ADR 0003 decision 7: a hard line break adds no rectangle, so the highlight does not mark the end of its line.
    [Test]
    public async Task ASelectedLineBreak_AddsNoRectangle()
    {
        LaidOutText text = TextMeasurer.Layout("ab\nca", new TextOptions(WithCarets));

        await AssertRectangles(text.GetSelectionRectangles(0, 3), text.Lines[0], (0, 120));
        await Assert.That(text.GetSelectionRectangles(2, 1)).IsEmpty();
    }

    [Test]
    public async Task ABlankLineBetweenLineBreaks_HasNoRectangle()
    {
        LaidOutText text = TextMeasurer.Layout("a\n\nb", new TextOptions(WithCarets));

        FontRectangle[] rectangles = text.GetSelectionRectangles(0, 4);

        await Assert.That(text.Lines.Length).IsEqualTo(3);
        await Assert.That(rectangles.Length).IsEqualTo(2);
        await AssertRectangles([rectangles[0]], text.Lines[0], (0, 60));
        await AssertRectangles([rectangles[1]], text.Lines[2], (0, 60));
    }

    [Test]
    public async Task ALineThatStacksUpward_KeepsItsOwnPlace()
    {
        LaidOutText text = TextMeasurer.Layout("ab\nca", new TextOptions(WithCarets) { LayoutMode = LayoutMode.HorizontalBottomTop });

        FontRectangle[] rectangles = text.GetSelectionRectangles(0, 5);

        await Assert.That(rectangles.Length).IsEqualTo(2);
        await AssertRectangles([rectangles[0]], text.Lines[0], (0, 120));
        await AssertRectangles([rectangles[1]], text.Lines[1], (0, 120));
        await Assert.That(rectangles[1].Y).IsLessThan(rectangles[0].Y);
    }

    [Test]
    public async Task ARangeAcrossASoftBreak_IsOneRectangleForEachLine()
    {
        LaidOutText text = TextMeasurer.Layout("abc abc", new TextOptions(WithCarets) { WrappingLength = 200 });

        FontRectangle[] rectangles = text.GetSelectionRectangles(2, 4);

        await Assert.That(text.Lines.Length).IsEqualTo(2);
        await Assert.That(rectangles.Length).IsEqualTo(2);
        await Assert.That(rectangles[0].Y).IsEqualTo(text.Lines[0].Start.Y).Within(Tolerance);
        await Assert.That(rectangles[0].X).IsEqualTo(120F).Within(Tolerance);
        await Assert.That(rectangles[1].Y).IsEqualTo(text.Lines[1].Start.Y).Within(Tolerance);
        await Assert.That(rectangles[1].X).IsEqualTo(0F).Within(Tolerance);
        await Assert.That(rectangles[1].Width).IsEqualTo(120F).Within(Tolerance);
    }

    // White space that ends a soft-wrapped line keeps its advance, so selecting it highlights it (ADR 0003, decision 6).
    [Test]
    public async Task TheSpaceThatASoftBreakKeeps_IsHighlighted()
    {
        LaidOutText text = TextMeasurer.Layout("abc abc", new TextOptions(WithCarets) { WrappingLength = 200 });
        float spaceEnd = text.GetCaretPosition(3, trailing: true).Start.X;

        await Assert.That(spaceEnd).IsGreaterThan(181F);
        await AssertRectangles(text.GetSelectionRectangles(3, 1), text.Lines[0], (180, spaceEnd));
        await AssertRectangles(text.GetSelectionRectangles(0, 4), text.Lines[0], (0, spaceEnd));

        // The extent of the line, which centers and aligns it, counts the letters alone.
        await Assert.That(text.Lines[0].Extent).IsEqualTo(180F).Within(Tolerance);
    }

    [Test]
    public async Task AHalfSelectedLigatureWithCarets_CoversTheCaretsOfTheFont()
    {
        LaidOutText text = TextMeasurer.Layout("affi", new TextOptions(WithCarets));
        LineMetrics line = text.Lines[0];

        // The shaper forms one glyph from the three letters, whose carets are at 300 and 600 units, and not at thirds.
        await Assert.That(text.CharacterAdvances.Length).IsEqualTo(2);
        await AssertRectangles(text.GetSelectionRectangles(1, 1), line, (60, 90));
        await AssertRectangles(text.GetSelectionRectangles(2, 1), line, (90, 120));
        await AssertRectangles(text.GetSelectionRectangles(3, 1), line, (120, 160));
        await AssertRectangles(text.GetSelectionRectangles(0, 2), line, (0, 90));
        await AssertRectangles(text.GetSelectionRectangles(2, 2), line, (90, 160));
        await AssertRectangles(text.GetSelectionRectangles(1, 3), line, (60, 160));
    }

    [Test]
    public async Task AHalfSelectedLigatureWithoutCarets_CoversAnEvenShare()
    {
        LaidOutText text = TextMeasurer.Layout("affi", new TextOptions(WithoutCarets));
        LineMetrics line = text.Lines[0];

        await Assert.That(text.CharacterAdvances.Length).IsEqualTo(2);
        await AssertRectangles(text.GetSelectionRectangles(1, 1), line, (60, 60 + (100F / 3)));
        await AssertRectangles(text.GetSelectionRectangles(2, 1), line, (60 + (100F / 3), 60 + (200F / 3)));
        await AssertRectangles(text.GetSelectionRectangles(0, 3), line, (0, 60 + (200F / 3)));
    }

    // The first grapheme of a right-to-left ligature is at its right end.
    [Test]
    public async Task AHalfSelectedRightToLeftLigature_CoversTheEndWhereReadingBegins()
    {
        LaidOutText withCarets = TextMeasurer.Layout(Dalet + He, new TextOptions(WithCarets));
        LaidOutText withoutCarets = TextMeasurer.Layout(Dalet + He, new TextOptions(WithoutCarets));

        await Assert.That(withCarets.CharacterAdvances.Length).IsEqualTo(1);
        await AssertRectangles(withCarets.GetSelectionRectangles(0, 1), withCarets.Lines[0], (40, 100));
        await AssertRectangles(withCarets.GetSelectionRectangles(1, 1), withCarets.Lines[0], (0, 40));
        await AssertRectangles(withoutCarets.GetSelectionRectangles(0, 1), withoutCarets.Lines[0], (50, 100));
        await AssertRectangles(withoutCarets.GetSelectionRectangles(1, 1), withoutCarets.Lines[0], (0, 50));
    }

    [Test]
    [Arguments(LayoutMode.VerticalLeftRight)]
    [Arguments(LayoutMode.VerticalRightLeft)]
    [Arguments(LayoutMode.VerticalMixedLeftRight)]
    [Arguments(LayoutMode.VerticalMixedRightLeft)]
    public async Task AVerticalRange_SpansTheColumnAndRunsDownIt(LayoutMode mode)
    {
        LaidOutText text = TextMeasurer.Layout("abc", new TextOptions(WithCarets) { LayoutMode = mode });
        LineMetrics line = text.Lines[0];

        // A glyph that the mixed modes set sideways still advances along the column, by its horizontal advance.
        bool isMixed = mode is LayoutMode.VerticalMixedLeftRight or LayoutMode.VerticalMixedRightLeft;
        float step = isMixed ? 60 : 100;

        await AssertColumnRectangles(text.GetSelectionRectangles(1, 1), line, (step, 2 * step));
        await AssertColumnRectangles(text.GetSelectionRectangles(0, 2), line, (0, 2 * step));
        await AssertColumnRectangles(text.GetSelectionRectangles(0, 3), line, (0, 3 * step));
        await Assert.That(line.LineHeight).IsGreaterThan(100F);
    }

    [Test]
    public async Task ARangeAcrossAColumnBreak_IsOneRectangleForEachColumn()
    {
        LaidOutText text = TextMeasurer.Layout("ab\ncd", new TextOptions(WithCarets) { LayoutMode = LayoutMode.VerticalLeftRight });

        FontRectangle[] rectangles = text.GetSelectionRectangles(1, 3);

        await Assert.That(text.Lines.Length).IsEqualTo(2);
        await Assert.That(rectangles.Length).IsEqualTo(2);
        await AssertColumnRectangles([rectangles[0]], text.Lines[0], (100, 200));
        await AssertColumnRectangles([rectangles[1]], text.Lines[1], (0, 100));
        await Assert.That(rectangles[1].X).IsGreaterThan(rectangles[0].X);
    }

    // Upright glyphs of vertical text take the vertical features and not liga, so the ligature is asked for. The carets are
    // measured from the top of the glyph, at 10 and 40 pixels.
    [Test]
    public async Task AHalfSelectedUprightLigature_CoversItsCaretsDownTheColumn()
    {
        TextOptions options = new(WithCarets) { LayoutMode = LayoutMode.VerticalLeftRight, FeatureTags = [Tag.Parse("liga")] };
        LaidOutText text = TextMeasurer.Layout("ffi", options);
        LineMetrics line = text.Lines[0];

        await Assert.That(text.CharacterAdvances.Length).IsEqualTo(1);
        await AssertColumnRectangles(text.GetSelectionRectangles(0, 1), line, (0, 10));
        await AssertColumnRectangles(text.GetSelectionRectangles(1, 1), line, (10, 40));
        await AssertColumnRectangles(text.GetSelectionRectangles(2, 1), line, (40, 300));
    }

    [Test]
    public async Task AHalfSelectedSidewaysLigature_CoversItsHorizontalCaretsDownTheColumn()
    {
        LaidOutText text = TextMeasurer.Layout("ffi", new TextOptions(WithCarets) { LayoutMode = LayoutMode.VerticalMixedLeftRight });
        LineMetrics line = text.Lines[0];

        await AssertColumnRectangles(text.GetSelectionRectangles(0, 1), line, (0, 30));
        await AssertColumnRectangles(text.GetSelectionRectangles(1, 1), line, (30, 60));
        await AssertColumnRectangles(text.GetSelectionRectangles(2, 1), line, (60, 100));
    }

    [Test]
    public async Task ALengthOfZero_GivesNoRectangle()
    {
        LaidOutText text = TextMeasurer.Layout("abc", new TextOptions(WithCarets));

        await Assert.That(text.GetSelectionRectangles(0, 0)).IsEmpty();
        await Assert.That(text.GetSelectionRectangles(2, 0)).IsEmpty();
        await Assert.That(text.GetSelectionRectangles(3, 0)).IsEmpty();
        await Assert.That(TextMeasurer.Layout(string.Empty, new TextOptions(WithCarets)).GetSelectionRectangles(0, 0)).IsEmpty();
    }

    [Test]
    public async Task ARangeOutsideTheText_Throws()
    {
        LaidOutText text = TextMeasurer.Layout("abc", new TextOptions(WithCarets));
        LaidOutText empty = TextMeasurer.Layout(string.Empty, new TextOptions(WithCarets));

        await Assert.That(() => text.GetSelectionRectangles(-1, 1)).Throws<ArgumentOutOfRangeException>();
        await Assert.That(() => text.GetSelectionRectangles(4, 0)).Throws<ArgumentOutOfRangeException>();
        await Assert.That(() => text.GetSelectionRectangles(0, -1)).Throws<ArgumentOutOfRangeException>();
        await Assert.That(() => text.GetSelectionRectangles(0, 4)).Throws<ArgumentOutOfRangeException>();
        await Assert.That(() => text.GetSelectionRectangles(2, 2)).Throws<ArgumentOutOfRangeException>();
        await Assert.That(() => text.GetSelectionRectangles(3, 1)).Throws<ArgumentOutOfRangeException>();
        await Assert.That(() => text.GetSelectionRectangles(1, int.MaxValue)).Throws<ArgumentOutOfRangeException>();
        await Assert.That(() => text.GetSelectionRectangles(int.MaxValue, 1)).Throws<ArgumentOutOfRangeException>();
        await Assert.That(() => empty.GetSelectionRectangles(0, 1)).Throws<ArgumentOutOfRangeException>();
    }

    [Test]
    public async Task TheWholeText_IsOneRectangleForEachLine()
    {
        LaidOutText text = TextMeasurer.Layout("ab\n\ncde f", new TextOptions(WithCarets) { Origin = new Vector2(3, 4), WrappingLength = 200 });

        FontRectangle[] rectangles = text.GetSelectionRectangles(0, text.TextLength);

        // "ab", an empty line, "abc " and "f".
        await Assert.That(text.Lines.Length).IsEqualTo(4);
        await Assert.That(rectangles.Length).IsEqualTo(3);
        await AssertRectangles([rectangles[0]], text.Lines[0], (3, 123));

        // The rectangle of a whole line covers the white space that a soft break keeps, which has its advance after the content
        // of the line and no part of its extent. This test pinned the space at no width, until it was given its advance.
        float spaceEnd = text.GetCaretPosition(7, trailing: true).Start.X;
        await Assert.That(spaceEnd).IsEqualTo(3 + text.Lines[2].Extent + 30).Within(Tolerance);
        await AssertRectangles([rectangles[1]], text.Lines[2], (3, spaceEnd));
        await AssertRectangles([rectangles[2]], text.Lines[3], (3, 38));
    }

    [Test]
    public async Task TheWholeOfMixedText_IsOneRectangleWhenItIsContiguous()
    {
        LaidOutText text = TextMeasurer.Layout("abc" + Alef + Bet + Gimel + "ab", new TextOptions(WithCarets));

        await AssertRectangles(text.GetSelectionRectangles(0, text.TextLength), text.Lines[0], (0, 450));
    }

    [Test]
    public async Task AnEndInsideAGrapheme_SelectsTheWholeGrapheme()
    {
        LaidOutText text = TextMeasurer.Layout("áb", new TextOptions(WithCarets));
        LineMetrics line = text.Lines[0];

        await AssertRectangles(text.GetSelectionRectangles(0, 1), line, (0, 60));
        await AssertRectangles(text.GetSelectionRectangles(1, 1), line, (0, 60));
        await AssertRectangles(text.GetSelectionRectangles(1, 2), line, (0, 120));
        await AssertRectangles(text.GetSelectionRectangles(2, 1), line, (60, 120));
    }

    [Test]
    public async Task AnEmojiSequence_IsSelectedWhole()
    {
        // A family: three emoji joined by two zero width joiners, which is 8 UTF-16 code units.
        string family = "\U0001F468‍\U0001F469‍\U0001F467";
        LaidOutText laidOut = TextMeasurer.Layout("a" + family + "b", new TextOptions(Emoji));
        float a = TextMeasurer.MeasureAdvance("a", new TextOptions(Emoji)).Width;
        float after = laidOut.GetCaretPosition(1, trailing: true).Start.X;

        FontRectangle[] inside = laidOut.GetSelectionRectangles(3, 2);
        FontRectangle[] whole = laidOut.GetSelectionRectangles(1, 8);

        await Assert.That(after).IsGreaterThan(a + 1);
        await Assert.That(inside.Length).IsEqualTo(1);
        await Assert.That(whole.Length).IsEqualTo(1);
        await Assert.That(inside[0].X).IsEqualTo(a).Within(Tolerance);
        await Assert.That(inside[0].Right).IsEqualTo(after).Within(Tolerance);
        await Assert.That(whole[0]).IsEqualTo(inside[0]);
    }

    // The font deletes "x", as a GSUB lookup does for a character that the font drops, so it has no width and the letters
    // around it are still next to each other.
    [Test]
    public async Task ADeletedCharacter_DoesNotSplitTheSelection()
    {
        LaidOutText text = TextMeasurer.Layout("axb", new TextOptions(WithCarets));

        await Assert.That(text.CharacterAdvances.Length).IsEqualTo(2);
        await AssertRectangles(text.GetSelectionRectangles(0, 3), text.Lines[0], (0, 120));
        await AssertRectangles(text.GetSelectionRectangles(0, 2), text.Lines[0], (0, 60));
        await AssertRectangles(text.GetSelectionRectangles(1, 2), text.Lines[0], (60, 120));
        await Assert.That(text.GetSelectionRectangles(1, 1)).IsEmpty();
    }

    // The hyphen that a break adds has the grapheme index of the last letter, and it is no part of the letter, but it ends
    // the line, so it is highlighted when the letter is, as DirectWrite does.
    [Test]
    public async Task AnAutoHyphen_IsHighlightedWithTheLetterBeforeIt()
    {
        TextOptions options = new(DejaVu)
        {
            Hyphens = Hyphens.Auto,
            Language = English,
            HyphenationPatterns = new Dictionary<Tag, HyphenationPatterns> { [English] = Liang },
            WrappingLength = TextMeasurer.MeasureAdvance("hyphen‐", new TextOptions(DejaVu)).Width + 1,
        };
        LaidOutText text = TextMeasurer.Layout("hyphenation", options);
        LaidOutText unbroken = TextMeasurer.Layout("hyphenation", new TextOptions(DejaVu));

        await Assert.That(text.Lines.Length).IsEqualTo(2);
        FontRectangle[] broken = text.GetSelectionRectangles(5, 1);
        FontRectangle[] expected = unbroken.GetSelectionRectangles(5, 1);
        FontRectangle[] firstLine = text.GetSelectionRectangles(0, 6);
        FontRectangle[] beforeLetter = text.GetSelectionRectangles(4, 1);

        await Assert.That(broken.Length).IsEqualTo(1);
        await Assert.That(broken[0].X).IsEqualTo(expected[0].X).Within(Tolerance);
        await Assert.That(broken[0].Width).IsGreaterThan(expected[0].Width + 1);
        await Assert.That(firstLine.Length).IsEqualTo(1);
        await Assert.That(broken[0].Right).IsEqualTo(firstLine[0].Right).Within(Tolerance);
        await Assert.That(beforeLetter.Length).IsEqualTo(1);
        await Assert.That(beforeLetter[0].Right).IsLessThan(broken[0].X + Tolerance);
    }

    [Test]
    public async Task AnAutoHyphen_IsNotHighlightedWithoutTheLetterBeforeIt()
    {
        TextOptions options = new(DejaVu)
        {
            Hyphens = Hyphens.Auto,
            Language = English,
            HyphenationPatterns = new Dictionary<Tag, HyphenationPatterns> { [English] = Liang },
            WrappingLength = TextMeasurer.MeasureAdvance("hyphen‐", new TextOptions(DejaVu)).Width + 1,
        };
        LaidOutText text = TextMeasurer.Layout("hyphenation", options);
        LaidOutText unbroken = TextMeasurer.Layout("hyphenation", new TextOptions(DejaVu));

        FontRectangle[] rectangles = text.GetSelectionRectangles(0, 5);
        FontRectangle[] expected = unbroken.GetSelectionRectangles(0, 5);

        await Assert.That(rectangles.Length).IsEqualTo(1);
        await Assert.That(rectangles[0].Right).IsEqualTo(expected[0].Right).Within(Tolerance);
    }

    // Adjacent graphemes are one rectangle however large the coordinates are, where float sums of their edges differ.
    [Test]
    [Arguments(100000F)]
    [Arguments(5000000F)]
    public async Task AFarOrigin_StillGivesOneRectangleForAdjacentGraphemes(float x)
    {
        string value = "The quick brown fox jumps over the lazy dog";
        LaidOutText text = TextMeasurer.Layout(value, new TextOptions(DejaVu) { Origin = new Vector2(x, 0) });

        FontRectangle[] rectangles = text.GetSelectionRectangles(0, value.Length);

        await Assert.That(rectangles.Length).IsEqualTo(1);
        await Assert.That(rectangles[0].X).IsEqualTo(x).Within(1F);
    }

    [Test]
    public async Task ALinePast8192Pixels_GivesOneRectangleForAdjacentGraphemes()
    {
        string value = string.Concat(System.Linq.Enumerable.Repeat("The quick brown fox ", 40));
        LaidOutText text = TextMeasurer.Layout(value, new TextOptions(DejaVu));

        FontRectangle[] rectangles = text.GetSelectionRectangles(0, value.Length);

        await Assert.That(text.Lines[0].Extent).IsGreaterThan(8192F);
        await Assert.That(rectangles.Length).IsEqualTo(1);
    }

    [Test]
    public async Task AFarOrigin_StillSplitsAroundAnUnselectedGrapheme()
    {
        LaidOutText text = TextMeasurer.Layout("abc", new TextOptions(WithCarets) { Origin = new Vector2(100000, 0) });

        await Assert.That(text.GetSelectionRectangles(0, 3).Length).IsEqualTo(1);
        await Assert.That(text.GetSelectionRectangles(1, 1).Length).IsEqualTo(1);
    }

    [Test]
    public async Task TheRectangles_AreOneSetThatTheCallerOwns()
    {
        LaidOutText text = TextMeasurer.Layout("abc", new TextOptions(WithCarets));

        FontRectangle[] first = text.GetSelectionRectangles(0, 3);
        first[0] = FontRectangle.Empty;
        FontRectangle[] second = text.GetSelectionRectangles(0, 3);

        await AssertRectangles(second, text.Lines[0], (0, 180));
    }

    private static async Task AssertRectangles(FontRectangle[] rectangles, LineMetrics line, params (float Left, float Right)[] expected)
    {
        await Assert.That(rectangles.Length).IsEqualTo(expected.Length);
        for (int i = 0; i < expected.Length; i++)
        {
            await Assert.That(rectangles[i].X).IsEqualTo(expected[i].Left).Within(Tolerance);
            await Assert.That(rectangles[i].Right).IsEqualTo(expected[i].Right).Within(Tolerance);
            await Assert.That(rectangles[i].Y).IsEqualTo(line.Start.Y).Within(Tolerance);
            await Assert.That(rectangles[i].Height).IsEqualTo(line.LineHeight).Within(Tolerance);
        }
    }

    private static async Task AssertColumnRectangles(FontRectangle[] rectangles, LineMetrics line, params (float Top, float Bottom)[] expected)
    {
        await Assert.That(rectangles.Length).IsEqualTo(expected.Length);
        for (int i = 0; i < expected.Length; i++)
        {
            await Assert.That(rectangles[i].Y).IsEqualTo(expected[i].Top).Within(Tolerance);
            await Assert.That(rectangles[i].Bottom).IsEqualTo(expected[i].Bottom).Within(Tolerance);
            await Assert.That(rectangles[i].X).IsEqualTo(line.Start.X).Within(Tolerance);
            await Assert.That(rectangles[i].Width).IsEqualTo(line.LineHeight).Within(Tolerance);
        }
    }
}
