// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using PinataLabs.Typography.Tables.AdvancedTypographic;

namespace PinataLabs.Typography.Tests;

/// <summary>
/// <see cref="LaidOutText.HitTest(Vector2)"/> finds the grapheme edge nearest to a point (issue #300, ADR 0003 decision 6).
/// The fonts are the ones of <see cref="CaretPositionTests"/>. At 100 points and 72 DPI one em is 100 pixels, so the glyphs
/// are <c>a b c</c> 60, <c>f</c> 35, <c>i</c> 30, <c>f f i</c> 100, <c>alef</c> 50, <c>bet</c> 55, <c>gimel</c> 45, and
/// <c>dalet he</c> 100 wide. A vertical advance is 100 pixels, 300 for <c>f f i</c> and 200 for <c>dalet he</c>.
/// </summary>
public class HitTestTests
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

    private static readonly HyphenationPatterns Liang = HyphenationPatterns.Load(new StringReader("hy3ph he2n hen5at 1na n2at 1tio 2io o2n"));

    public static IEnumerable<Func<(string Name, LaidOutText Text)>> GridTexts()
    {
        yield return () => ("left to right", Lay("abc", new TextOptions(WithCarets)));
        yield return () => ("origin", Lay("abc", new TextOptions(WithCarets) { Origin = new Vector2(13, 29) }));
        yield return () => ("right to left", Lay(Alef + Bet + Gimel, new TextOptions(WithCarets)));
        yield return () => ("mixed bidi", Lay("abc" + Alef + Bet + Gimel + "abc", new TextOptions(WithCarets)));
        yield return () => ("right to left paragraph with latin", Lay(Alef + Bet + "abc" + Gimel, new TextOptions(WithCarets) { TextDirection = TextDirection.RightToLeft }));
        yield return () => ("ligature with carets", Lay("affi", new TextOptions(WithCarets)));
        yield return () => ("ligature without carets", Lay("affi", new TextOptions(WithoutCarets)));
        yield return () => ("right to left ligature with carets", Lay(Dalet + He + Alef, new TextOptions(WithCarets)));
        yield return () => ("right to left ligature without carets", Lay(Alef + Dalet + He, new TextOptions(WithoutCarets)));
        yield return () => ("combining mark", Lay("áb", new TextOptions(WithCarets)));
        yield return () => ("deleted character", Lay("axb", new TextOptions(WithCarets)));
        yield return () => ("emoji sequence", Lay("a\U0001F468‍\U0001F469‍\U0001F467b", new TextOptions(Emoji)));
        yield return () => ("wrap", Lay("abc abc abc", new TextOptions(WithCarets) { WrappingLength = 200 }));
        yield return () => ("wrap and spacing", Lay("abc abc abc", new TextOptions(WithCarets) { WrappingLength = 200, LineSpacing = 1.8F }));
        yield return () => ("wrap with origin", Lay("abc abc abc", new TextOptions(WithCarets) { WrappingLength = 200, Origin = new Vector2(40, 17) }));
        yield return () => ("hard breaks", Lay("ab\ncb\n\nabc", new TextOptions(WithCarets)));
        yield return () => ("trailing hard break", Lay("ab\n", new TextOptions(WithCarets)));
        yield return () => ("bidi hard breaks", Lay("abc" + Alef + Bet + "\n" + Gimel + "\r\nabc", new TextOptions(WithCarets)));
        yield return () => ("right to left wrap", Lay(Alef + Bet + " " + Gimel + Alef + " " + Bet + Gimel, new TextOptions(WithCarets) { WrappingLength = 200 }));
        yield return () => ("bottom to top", Lay("abc\nabc abc", new TextOptions(WithCarets) { LayoutMode = LayoutMode.HorizontalBottomTop, WrappingLength = 200 }));
        yield return () => ("centered", Lay("abc\nabcabc", new TextOptions(WithCarets) { TextAlignment = TextAlignment.Center }));
        yield return () => ("end aligned", Lay("abc\nabcabc", new TextOptions(WithCarets) { TextAlignment = TextAlignment.End }));
        yield return () => ("justified", Lay("abc abc abc abc", new TextOptions(WithCarets) { WrappingLength = 450, TextJustification = TextJustification.InterWord }));
        yield return () => ("auto hyphen", Lay(
            "hyphenation",
            new TextOptions(DejaVu)
            {
                Hyphens = Hyphens.Auto,
                Language = English,
                HyphenationPatterns = new Dictionary<Tag, HyphenationPatterns> { [English] = Liang },
                WrappingLength = TextMeasurer.MeasureAdvance("hyphen‐", new TextOptions(DejaVu)).Width + 1,
            }));
        yield return () => ("soft hyphen", Lay("hy­phen", new TextOptions(DejaVu) { WrappingLength = TextMeasurer.MeasureAdvance("hy‐", new TextOptions(DejaVu)).Width + 1 }));
        yield return () => ("vertical left to right", Lay("abc", new TextOptions(WithCarets) { LayoutMode = LayoutMode.VerticalLeftRight }));
        yield return () => ("vertical right to left", Lay("abc", new TextOptions(WithCarets) { LayoutMode = LayoutMode.VerticalRightLeft }));
        yield return () => ("vertical mixed", Lay("abc", new TextOptions(WithCarets) { LayoutMode = LayoutMode.VerticalMixedLeftRight }));
        yield return () => ("vertical mixed right to left", Lay("abc", new TextOptions(WithCarets) { LayoutMode = LayoutMode.VerticalMixedRightLeft }));
        yield return () => ("vertical wrap", Lay("abc abc abc", new TextOptions(WithCarets) { LayoutMode = LayoutMode.VerticalRightLeft, WrappingLength = 200 }));
        yield return () => ("vertical wrap with origin", Lay("abc\nabc abc", new TextOptions(WithCarets) { LayoutMode = LayoutMode.VerticalLeftRight, WrappingLength = 250, Origin = new Vector2(21, 33) }));
        yield return () => ("vertical ligature", Lay("ffi", new TextOptions(WithCarets) { LayoutMode = LayoutMode.VerticalLeftRight, FeatureTags = [Tag.Parse("liga")] }));
        yield return () => ("vertical sideways ligature", Lay("affi", new TextOptions(WithCarets) { LayoutMode = LayoutMode.VerticalMixedLeftRight }));
    }

    // The caret of a hit is within half a grapheme of a point that is inside the text. The grid covers each line box, a
    // little past the ends of its line, with points along its top, middle and bottom.
    [Test]
    [MethodDataSource(nameof(GridTexts))]
    public async Task ThePointsInsideTheText_HaveACaretWithinHalfAGraphemeOfThePoint(string name, LaidOutText text)
    {
        bool isHorizontal = IsHorizontal(text);
        (List<string> failures, int inside) = SampleGrid(text, isHorizontal);

        await Assert.That(failures).IsEmpty().Because($"{name}: {string.Join("; ", failures.Take(5))}");
        await Assert.That(inside).IsGreaterThan(0);
    }

    [Test]
    public async Task ALeftToRightLine_HitsTheNearestEdge()
    {
        LaidOutText text = Lay("abc", new TextOptions(WithCarets));
        float y = MiddleOf(text, 0);

        await AssertHit(text.HitTest(new Vector2(20, y)), 0, false, true, 0);
        await AssertHit(text.HitTest(new Vector2(40, y)), 0, true, true, 0);
        await AssertHit(text.HitTest(new Vector2(70, y)), 1, false, true, 0);
        await AssertHit(text.HitTest(new Vector2(100, y)), 1, true, true, 0);
        await AssertHit(text.HitTest(new Vector2(179, y)), 2, true, true, 0);
    }

    [Test]
    public async Task AHitAndACaret_AgreeOnTheEdge()
    {
        LaidOutText text = Lay("abc", new TextOptions(WithCarets));
        TextHit hit = text.HitTest(new Vector2(100, MiddleOf(text, 0)));

        CaretPosition caret = text.GetCaretPosition(hit.StringIndex, hit.IsTrailing);

        await Assert.That(caret.Start.X).IsEqualTo(120F).Within(Tolerance);
        await Assert.That(caret.LineIndex).IsEqualTo(hit.LineIndex);
    }

    [Test]
    public async Task TheOrigin_IsInThePointSpace()
    {
        LaidOutText text = Lay("abc", new TextOptions(WithCarets) { Origin = new Vector2(10, 20) });
        LineMetrics line = text.Lines[0];

        await AssertHit(text.HitTest(new Vector2(10 + 70, line.Start.Y + 5)), 1, false, true, 0);
        await AssertHit(text.HitTest(new Vector2(60, line.Start.Y + 5)), 0, true, true, 0);
    }

    [Test]
    public async Task APointLeftOfALeftToRightLine_HitsTheLeadingEdgeOfTheFirstGrapheme()
    {
        LaidOutText text = Lay("abc", new TextOptions(WithCarets));

        await AssertHit(text.HitTest(new Vector2(-50, MiddleOf(text, 0))), 0, false, false, 0);
    }

    [Test]
    public async Task APointRightOfALeftToRightLine_HitsTheTrailingEdgeOfTheLastGrapheme()
    {
        LaidOutText text = Lay("abc", new TextOptions(WithCarets));

        await AssertHit(text.HitTest(new Vector2(500, MiddleOf(text, 0))), 2, true, false, 0);
    }

    // The visually first grapheme of a right-to-left line is at its right, and its leading edge is its right edge.
    [Test]
    public async Task APointOffARightToLeftLine_HitsTheEndsOfTheLine()
    {
        LaidOutText text = Lay(Alef + Bet, new TextOptions(WithCarets));
        float y = MiddleOf(text, 0);

        // Left of the line is the visually first grapheme, which is "bet", at its left edge, which is its trailing edge.
        await AssertHit(text.HitTest(new Vector2(-10, y)), 1, true, false, 0);

        // Right of the line is "alef", at its right edge, which is its leading edge.
        await AssertHit(text.HitTest(new Vector2(500, y)), 0, false, false, 0);
        await AssertHit(text.HitTest(new Vector2(95, y)), 0, false, true, 0);
        await AssertHit(text.HitTest(new Vector2(60, y)), 0, true, true, 0);
        await AssertHit(text.HitTest(new Vector2(30, y)), 1, false, true, 0);
        await AssertHit(text.HitTest(new Vector2(5, y)), 1, true, true, 0);
    }

    // ADR 0003 decision 5. "abc" is followed by Hebrew, which is at 180 to 330, "alef" at the right end.
    [Test]
    public async Task ABidiBoundary_HitsEachGraphemeInItsOwnDirection()
    {
        LaidOutText text = Lay("abc" + Alef + Bet + Gimel, new TextOptions(WithCarets));
        float y = MiddleOf(text, 0);

        await AssertHit(text.HitTest(new Vector2(170, y)), 2, true, true, 0);
        await AssertHit(text.HitTest(new Vector2(320, y)), 3, false, true, 0);
        await AssertHit(text.HitTest(new Vector2(290, y)), 3, true, true, 0);
        await AssertHit(text.HitTest(new Vector2(270, y)), 4, false, true, 0);
        await AssertHit(text.HitTest(new Vector2(250, y)), 4, true, true, 0);
        await AssertHit(text.HitTest(new Vector2(215, y)), 5, false, true, 0);
        await AssertHit(text.HitTest(new Vector2(185, y)), 5, true, true, 0);

        // Past the right end is the visually last grapheme, "alef", at its right edge.
        await AssertHit(text.HitTest(new Vector2(1000, y)), 3, false, false, 0);
    }

    [Test]
    public async Task APointAboveTheFirstLine_PicksTheFirstLine()
    {
        LaidOutText text = Lay("abc\nabc\nabc", new TextOptions(WithCarets));

        await AssertHit(text.HitTest(new Vector2(70, -500)), 1, false, false, 0);
    }

    [Test]
    public async Task APointBelowTheLastLine_PicksTheLastLine()
    {
        LaidOutText text = Lay("abc\nabc\nabc", new TextOptions(WithCarets));

        await AssertHit(text.HitTest(new Vector2(70, 5000)), 9, false, false, 2);
    }

    [Test]
    public async Task APointBetweenTwoStackedLines_IsInTheSecond()
    {
        LaidOutText text = Lay("abc\nabc", new TextOptions(WithCarets));
        float edge = text.Lines[1].Start.Y;

        await AssertHit(text.HitTest(new Vector2(70, edge)), 5, false, true, 1);
        await AssertHit(text.HitTest(new Vector2(70, edge - 0.5F)), 1, false, true, 0);
    }

    [Test]
    public async Task ABottomToTopLayout_PicksLinesByTheirBoxes()
    {
        LaidOutText text = Lay("abc\ncab", new TextOptions(WithCarets) { LayoutMode = LayoutMode.HorizontalBottomTop });
        LineMetrics first = text.Lines[0];
        LineMetrics second = text.Lines[1];

        await Assert.That(first.Start.Y).IsGreaterThan(second.Start.Y);
        await AssertHit(text.HitTest(new Vector2(70, MiddleOf(text, 0))), 1, false, true, 0);
        await AssertHit(text.HitTest(new Vector2(70, MiddleOf(text, 1))), 5, false, true, 1);

        // Below the first line, which is at the bottom, and above the second.
        await AssertHit(text.HitTest(new Vector2(70, first.Start.Y + first.LineHeight + 400)), 1, false, false, 0);
        await AssertHit(text.HitTest(new Vector2(70, second.Start.Y - 400)), 5, false, false, 1);
    }

    [Test]
    public async Task ALineBreak_IsHitPastTheEndOfItsLine_BeforeIt()
    {
        LaidOutText text = Lay("ab\ncb", new TextOptions(WithCarets));

        TextHit past = text.HitTest(new Vector2(500, MiddleOf(text, 0)));

        await AssertHit(past, 2, false, false, 0);

        // The caret goes before the break, at the end of "ab", on the first line.
        CaretPosition caret = text.GetCaretPosition(past.StringIndex, past.IsTrailing);
        await Assert.That(caret.Start.X).IsEqualTo(120F).Within(Tolerance);
        await Assert.That(caret.LineIndex).IsEqualTo(0);

        // A point on the last letter before the break still hits the letter.
        await AssertHit(text.HitTest(new Vector2(110, MiddleOf(text, 0))), 1, true, true, 0);
        await AssertHit(text.HitTest(new Vector2(-10, MiddleOf(text, 0))), 0, false, false, 0);
    }

    [Test]
    public async Task ACarriageReturnAndLineFeed_AreHitAsOneBreak()
    {
        LaidOutText text = Lay("ab\r\ncb", new TextOptions(WithCarets));

        await AssertHit(text.HitTest(new Vector2(500, MiddleOf(text, 0))), 2, false, false, 0);
        await AssertHit(text.HitTest(new Vector2(500, MiddleOf(text, 1))), 5, true, false, 1);
    }

    [Test]
    public async Task ABlankLine_HitsItsBreak()
    {
        LaidOutText text = Lay("a\n\nb", new TextOptions(WithCarets));

        await Assert.That(text.Lines.Length).IsEqualTo(3);
        await AssertHit(text.HitTest(new Vector2(30, MiddleOf(text, 1))), 2, false, false, 1);
        await AssertHit(text.HitTest(new Vector2(-30, MiddleOf(text, 1))), 2, false, false, 1);
        await AssertHit(text.HitTest(new Vector2(30, MiddleOf(text, 2))), 3, false, true, 2);
    }

    [Test]
    public async Task ABreakAtTheEndOfARightToLeftLine_IsHitPastItsLeftEnd()
    {
        LaidOutText text = Lay(Alef + Bet + "\n" + Gimel, new TextOptions(WithCarets));
        float y = MiddleOf(text, 0);

        await AssertHit(text.HitTest(new Vector2(-30, y)), 2, false, false, 0);

        // The right end is the first letter, as in a line with no break.
        await AssertHit(text.HitTest(new Vector2(500, y)), 0, false, false, 0);
    }

    // The empty line after a hard line break at the end of the text is a line, as GetCaretPosition makes it. A point below
    // the last line of the text is nearest to it, so it hits the end of the text on a line whose index is Lines.Length.
    [Test]
    [Arguments(LayoutMode.HorizontalTopBottom)]
    [Arguments(LayoutMode.HorizontalBottomTop)]
    [Arguments(LayoutMode.VerticalLeftRight)]
    [Arguments(LayoutMode.VerticalRightLeft)]
    [Arguments(LayoutMode.VerticalMixedLeftRight)]
    public async Task ThePointsOnTheEmptyLineAfterAFinalBreak_HitTheEndOfTheText(LayoutMode mode)
    {
        LaidOutText text = Lay("ab\n", new TextOptions(WithCarets) { LayoutMode = mode, Origin = new Vector2(10, 20) });
        CaretPosition end = text.GetCaretPosition(3, trailing: false);
        Vector2 middle = (end.Start + end.End) / 2;

        TextHit hit = text.HitTest(middle);

        await AssertHit(hit, 3, false, false, 1);
        await Assert.That(text.Lines.Length).IsEqualTo(1);
        await Assert.That(text.GetCaretPosition(hit.StringIndex, hit.IsTrailing)).IsEqualTo(end);

        // The line holds nothing to hit along it, so any point along the line is the same hit.
        bool isHorizontal = mode is LayoutMode.HorizontalTopBottom or LayoutMode.HorizontalBottomTop;
        Vector2 far = isHorizontal ? new Vector2(5000, middle.Y) : new Vector2(middle.X, 5000);
        await Assert.That(text.HitTest(far)).IsEqualTo(hit);

        // The line of the text before it is still its own line.
        TextHit before = text.HitTest(new Vector2(isHorizontal ? 40 : text.Lines[0].Start.X + 5, isHorizontal ? text.Lines[0].Start.Y + 5 : 40));
        await Assert.That(before.LineIndex).IsEqualTo(0);
    }

    [Test]
    public async Task APointBelowTextThatEndsInABreak_IsOnTheEmptyLine()
    {
        LaidOutText text = Lay("ab\n", new TextOptions(WithCarets));
        LineMetrics line = text.Lines[0];

        // The last line of the text is above the empty line, so the point that is half a line below it is on the empty one.
        await AssertHit(text.HitTest(new Vector2(30, line.Start.Y + line.LineHeight + 1)), 3, false, false, 1);
        await AssertHit(text.HitTest(new Vector2(30, line.Start.Y + line.LineHeight + 5000)), 3, false, false, 1);
        await AssertHit(text.HitTest(new Vector2(30, line.Start.Y + line.LineHeight - 1)), 0, false, true, 0);
    }

    [Test]
    public async Task APointBelowTextThatEndsInALetter_PicksTheLastGrapheme()
    {
        LaidOutText text = Lay("ab", new TextOptions(WithCarets));

        await AssertHit(text.HitTest(new Vector2(500, 5000)), 1, true, false, 0);
    }

    [Test]
    public async Task TextOfOnlyALineBreak_HasTheBreakAndTheEmptyLine()
    {
        LaidOutText text = Lay("\n", new TextOptions(WithCarets));

        await Assert.That(text.Lines.Length).IsEqualTo(1);
        await AssertHit(text.HitTest(new Vector2(10, MiddleOf(text, 0))), 0, false, false, 0);
        await AssertHit(text.HitTest(new Vector2(10, 5000)), 1, false, false, 1);
    }

    [Test]
    public async Task ALigatureWithCarets_IsHitByComponent()
    {
        LaidOutText text = Lay("affi", new TextOptions(WithCarets));
        float y = MiddleOf(text, 0);

        // "a" is 60 wide, and the ligature that follows has its carets at 90 and 120.
        await AssertHit(text.HitTest(new Vector2(70, y)), 1, false, true, 0);
        await AssertHit(text.HitTest(new Vector2(80, y)), 1, true, true, 0);
        await AssertHit(text.HitTest(new Vector2(95, y)), 2, false, true, 0);
        await AssertHit(text.HitTest(new Vector2(115, y)), 2, true, true, 0);
        await AssertHit(text.HitTest(new Vector2(130, y)), 3, false, true, 0);
        await AssertHit(text.HitTest(new Vector2(155, y)), 3, true, true, 0);
    }

    [Test]
    public async Task ALigatureWithoutCarets_IsHitByEvenThirds()
    {
        LaidOutText text = Lay("affi", new TextOptions(WithoutCarets));
        float y = MiddleOf(text, 0);

        await AssertHit(text.HitTest(new Vector2(70, y)), 1, false, true, 0);
        await AssertHit(text.HitTest(new Vector2(85, y)), 1, true, true, 0);
        await AssertHit(text.HitTest(new Vector2(100, y)), 2, false, true, 0);
        await AssertHit(text.HitTest(new Vector2(120, y)), 2, true, true, 0);
        await AssertHit(text.HitTest(new Vector2(140, y)), 3, false, true, 0);
        await AssertHit(text.HitTest(new Vector2(155, y)), 3, true, true, 0);
    }

    // The first letter of a right-to-left ligature is at its right end, which ends at the caret 40 from the left.
    [Test]
    public async Task ARightToLeftLigature_IsHitByComponentFromTheRight()
    {
        LaidOutText text = Lay(Dalet + He, new TextOptions(WithCarets));
        float y = MiddleOf(text, 0);

        await AssertHit(text.HitTest(new Vector2(90, y)), 0, false, true, 0);
        await AssertHit(text.HitTest(new Vector2(50, y)), 0, true, true, 0);
        await AssertHit(text.HitTest(new Vector2(30, y)), 1, false, true, 0);
        await AssertHit(text.HitTest(new Vector2(10, y)), 1, true, true, 0);
    }

    [Test]
    public async Task AnUprightVerticalLigature_IsHitByComponentDownTheColumn()
    {
        LaidOutText text = Lay("ffi", new TextOptions(WithCarets) { LayoutMode = LayoutMode.VerticalLeftRight, FeatureTags = [Tag.Parse("liga")] });
        float x = text.Lines[0].Start.X + (text.Lines[0].LineHeight / 2);

        // The carets are at 10 and 40 pixels from the top, and the glyph ends at 300.
        await AssertHit(text.HitTest(new Vector2(x, 3)), 0, false, true, 0);
        await AssertHit(text.HitTest(new Vector2(x, 8)), 0, true, true, 0);
        await AssertHit(text.HitTest(new Vector2(x, 15)), 1, false, true, 0);
        await AssertHit(text.HitTest(new Vector2(x, 38)), 1, true, true, 0);
        await AssertHit(text.HitTest(new Vector2(x, 100)), 2, false, true, 0);
        await AssertHit(text.HitTest(new Vector2(x, 290)), 2, true, true, 0);
    }

    [Test]
    [Arguments(LayoutMode.VerticalLeftRight)]
    [Arguments(LayoutMode.VerticalRightLeft)]
    public async Task AVerticalLine_IsHitAlongTheColumnAndClampedOffIt(LayoutMode mode)
    {
        LaidOutText text = Lay("abc", new TextOptions(WithCarets) { LayoutMode = mode });
        LineMetrics line = text.Lines[0];
        float x = line.Start.X + (line.LineHeight / 2);

        await AssertHit(text.HitTest(new Vector2(x, 20)), 0, false, true, 0);
        await AssertHit(text.HitTest(new Vector2(x, 80)), 0, true, true, 0);
        await AssertHit(text.HitTest(new Vector2(x, 120)), 1, false, true, 0);
        await AssertHit(text.HitTest(new Vector2(x, 180)), 1, true, true, 0);

        // Above and below the column, along it, and beside it.
        await AssertHit(text.HitTest(new Vector2(x, -50)), 0, false, false, 0);
        await AssertHit(text.HitTest(new Vector2(x, 5000)), 2, true, false, 0);
        await AssertHit(text.HitTest(new Vector2(line.Start.X - 500, 120)), 1, false, false, 0);
        await AssertHit(text.HitTest(new Vector2(line.Start.X + line.LineHeight + 500, 120)), 1, false, false, 0);
    }

    [Test]
    [Arguments(LayoutMode.VerticalLeftRight)]
    [Arguments(LayoutMode.VerticalRightLeft)]
    public async Task TheColumnsOfAVerticalLayout_ArePickedByX(LayoutMode mode)
    {
        LaidOutText text = Lay("abc abc", new TextOptions(WithCarets) { LayoutMode = mode, WrappingLength = 200 });

        await Assert.That(text.Lines.Length).IsEqualTo(2);
        for (int i = 0; i < 2; i++)
        {
            LineMetrics line = text.Lines[i];
            TextHit hit = text.HitTest(new Vector2(line.Start.X + (line.LineHeight / 2), 20));
            await Assert.That(hit.LineIndex).IsEqualTo(i);
            await Assert.That(hit.StringIndex).IsEqualTo(line.StringIndex);
            await Assert.That(hit.IsInside).IsTrue();
        }
    }

    // A space inside a line has its advance, so a point over it hits the space.
    [Test]
    public async Task ASpaceInALine_IsHit()
    {
        LaidOutText text = Lay("a b", new TextOptions(WithCarets));
        CaretPosition before = text.GetCaretPosition(1, trailing: false);
        CaretPosition after = text.GetCaretPosition(1, trailing: true);
        float width = after.Start.X - before.Start.X;

        await Assert.That(width).IsGreaterThan(1F);
        await AssertHit(text.HitTest(new Vector2(before.Start.X + (width * 0.25F), MiddleOf(text, 0))), 1, false, true, 0);
        await AssertHit(text.HitTest(new Vector2(before.Start.X + (width * 0.75F), MiddleOf(text, 0))), 1, true, true, 0);
    }

    // White space that ends a soft-wrapped line keeps its advance after the line's content, so a point over it hits the space
    // (ADR 0003, decision 6), and the extent of the line still counts the content alone.
    [Test]
    public async Task TheSpaceThatASoftBreakKeeps_IsHit()
    {
        LaidOutText text = Lay("abc abc", new TextOptions(WithCarets) { WrappingLength = 200 });
        float width = SpaceWidth();
        float y = MiddleOf(text, 0);

        await Assert.That(text.Lines.Length).IsEqualTo(2);
        await Assert.That(text.Lines[0].Extent).IsEqualTo(180F).Within(Tolerance);
        await Assert.That(width).IsGreaterThan(1F);

        await AssertHit(text.HitTest(new Vector2(180 + (width * 0.25F), y)), 3, false, true, 0);
        await AssertHit(text.HitTest(new Vector2(180 + (width * 0.75F), y)), 3, true, true, 0);

        // Past the end of the line is the last grapheme with a box, which is the space.
        await AssertHit(text.HitTest(new Vector2(500, y)), 3, true, false, 0);
        await AssertHit(text.HitTest(new Vector2(170, y)), 2, true, true, 0);
        await AssertHit(text.HitTest(new Vector2(5, MiddleOf(text, 1))), 4, false, true, 1);
    }

    [Test]
    public async Task TheSpaceThatASoftBreakKeepsInARightToLeftLine_IsHitPastTheLeftEnd()
    {
        LaidOutText text = Lay(Alef + Bet + " " + Gimel + Alef + " " + Bet + Gimel, new TextOptions(WithCarets) { WrappingLength = 200 });
        float width = SpaceWidth();
        float left = text.Lines[0].Start.X;
        float y = MiddleOf(text, 0);

        // The first line is the two letters and their space, which is the last grapheme of the line and at its left end.
        await Assert.That(text.GetCaretPosition(2, trailing: false).Start.X).IsEqualTo(left).Within(Tolerance);
        await Assert.That(text.GetCaretPosition(2, trailing: true).Start.X).IsEqualTo(left - width).Within(Tolerance);
        await AssertHit(text.HitTest(new Vector2(left - (width * 0.25F), y)), 2, false, true, 0);
        await AssertHit(text.HitTest(new Vector2(left - (width * 0.75F), y)), 2, true, true, 0);
        await AssertHit(text.HitTest(new Vector2(-500, y)), 2, true, false, 0);
    }

    [Test]
    public async Task ACombiningMark_IsHitWithItsBase()
    {
        LaidOutText text = Lay("áb", new TextOptions(WithCarets));
        float y = MiddleOf(text, 0);

        await AssertHit(text.HitTest(new Vector2(10, y)), 0, false, true, 0);
        await AssertHit(text.HitTest(new Vector2(50, y)), 0, true, true, 0);
        await AssertHit(text.HitTest(new Vector2(70, y)), 2, false, true, 0);
    }

    [Test]
    public async Task EmptyText_HitsIndexZero()
    {
        LaidOutText text = Lay(string.Empty, new TextOptions(WithCarets) { Origin = new Vector2(5, 7) });

        await AssertHit(text.HitTest(new Vector2(500, 500)), 0, false, false, 0);
        await AssertHit(text.HitTest(new Vector2(-500, -500)), 0, false, false, 0);
    }

    [Test]
    public async Task APointAtInfinityAcrossTheLines_PicksTheNearestEnd()
    {
        LaidOutText text = Lay("abc\nabc\nabc", new TextOptions(WithCarets));

        await AssertHit(text.HitTest(new Vector2(70, float.PositiveInfinity)), 9, false, false, 2);
        await AssertHit(text.HitTest(new Vector2(70, float.NegativeInfinity)), 1, false, false, 0);
        await AssertHit(text.HitTest(new Vector2(70, 1e30F)), 9, false, false, 2);
        await AssertHit(text.HitTest(new Vector2(70, -1e30F)), 1, false, false, 0);
    }

    [Test]
    public async Task APointFarOffTheLinesAtALargeOrigin_IsNotInside()
    {
        // At 2e7 a float steps by 2, so the line box edge less 1 is the edge itself.
        LaidOutText text = Lay("abc\nabc\nabc", new TextOptions(WithCarets) { Origin = new Vector2(0, 2e7F) });

        await AssertHit(text.HitTest(new Vector2(70, 2e7F - 500)), 1, false, false, 0);
        await AssertHit(text.HitTest(new Vector2(70, 2e7F + 5000)), 9, false, false, 2);
    }

    [Test]
    public async Task APointAtInfinityBelowTextThatEndsInABreak_IsOnTheEmptyLine()
    {
        LaidOutText text = Lay("ab\n", new TextOptions(WithCarets));

        await AssertHit(text.HitTest(new Vector2(30, float.PositiveInfinity)), 3, false, false, 1);
        await AssertHit(text.HitTest(new Vector2(30, float.NegativeInfinity)), 0, false, false, 0);
    }

    [Test]
    public async Task APointAtInfinityAcrossABottomToTopLayout_PicksTheNearestEnd()
    {
        LaidOutText text = Lay("abc\ncab", new TextOptions(WithCarets) { LayoutMode = LayoutMode.HorizontalBottomTop });

        // The first line is at the bottom.
        await AssertHit(text.HitTest(new Vector2(70, float.PositiveInfinity)), 1, false, false, 0);
        await AssertHit(text.HitTest(new Vector2(70, float.NegativeInfinity)), 5, false, false, 1);
    }

    [Test]
    public async Task APointAtInfinityAcrossAVerticalLayout_PicksTheNearestEnd()
    {
        LaidOutText text = Lay("abc\nabc", new TextOptions(WithCarets) { LayoutMode = LayoutMode.VerticalLeftRight });

        await Assert.That(text.HitTest(new Vector2(float.PositiveInfinity, 40)).LineIndex).IsEqualTo(1);
        await Assert.That(text.HitTest(new Vector2(float.NegativeInfinity, 40)).LineIndex).IsEqualTo(0);
    }

    // A line of mixed directions that ends in a hard break reads to the end of its paragraph, wherever the break is on the
    // screen, so a point past that end hits the break and a point past the other end hits the letter that is there.
    [Test]
    public async Task ABreakAtTheEndOfAMixedLineInARightToLeftParagraph_IsHitPastItsReadingEnd()
    {
        LaidOutText text = Lay(Alef + Bet + " abc\n", new TextOptions(WithCarets) { TextDirection = TextDirection.RightToLeft });
        float y = MiddleOf(text, 0);

        // The paragraph reads to the left, past "abc".
        await AssertHit(text.HitTest(new Vector2(-500, y)), 6, false, false, 0);

        // The right end is where the line starts, and its letter is the alef.
        await AssertHit(text.HitTest(new Vector2(500, y)), 0, false, false, 0);
    }

    [Test]
    public async Task ABreakAtTheEndOfAMixedLineInALeftToRightParagraph_IsHitPastItsReadingEnd()
    {
        LaidOutText text = Lay("abc" + Alef + Bet + "\n", new TextOptions(WithCarets) { TextDirection = TextDirection.LeftToRight });
        float y = MiddleOf(text, 0);

        // The paragraph reads to the right, past the Hebrew letters, whose last one is on the left of them.
        await AssertHit(text.HitTest(new Vector2(500, y)), 5, false, false, 0);
        await AssertHit(text.HitTest(new Vector2(-500, y)), 0, false, false, 0);
    }

    [Test]
    [Arguments(LayoutMode.HorizontalTopBottom)]
    [Arguments(LayoutMode.VerticalLeftRight)]
    public async Task ThePointOnTheEdgeBetweenTheLastLineAndTheEmptyLineAfterABreak_IsOnTheEmptyLine(LayoutMode mode)
    {
        LaidOutText text = Lay("ab\n", new TextOptions(WithCarets) { LayoutMode = mode });
        LineMetrics line = text.Lines[0];
        bool isHorizontal = mode == LayoutMode.HorizontalTopBottom;
        float edge = (isHorizontal ? line.Start.Y : line.Start.X) + line.LineHeight;

        // The boxes are half open, so the edge is the first point of the second line, as for two lines of text.
        await AssertHit(text.HitTest(isHorizontal ? new Vector2(30, edge) : new Vector2(edge, 30)), 3, false, false, 1);
        await Assert.That(text.HitTest(isHorizontal ? new Vector2(30, edge - 0.5F) : new Vector2(edge - 0.5F, 30)).LineIndex).IsEqualTo(0);
    }

    [Test]
    public async Task APointOnTheTopEdgeOfTheLastLine_IsInThatLineWhenTheLinesStackUpward()
    {
        LaidOutText text = Lay("ab\n", new TextOptions(WithCarets) { LayoutMode = LayoutMode.HorizontalBottomTop });
        LineMetrics line = text.Lines[0];

        // The empty line is above the first one, and its lower edge is the top edge of the line, which the line owns.
        await Assert.That(text.HitTest(new Vector2(30, line.Start.Y)).LineIndex).IsEqualTo(0);
        await AssertHit(text.HitTest(new Vector2(30, line.Start.Y - 0.5F)), 3, false, false, 1);
    }

    [Test]
    public async Task APointOverTheHyphenOfABreak_IsInsideTheLineAndHitsTheLetterBeforeIt()
    {
        LaidOutText text = Lay(
            "hyphenation",
            new TextOptions(DejaVu)
            {
                Hyphens = Hyphens.Auto,
                Language = English,
                HyphenationPatterns = new Dictionary<Tag, HyphenationPatterns> { [English] = Liang },
                WrappingLength = TextMeasurer.MeasureAdvance("hyphen\u2010", new TextOptions(DejaVu)).Width + 1,
            });
        LineMetrics line = text.Lines[0];
        int last = line.StringIndex + line.StringLength - 1;
        float letterEnd = text.GetCaretPosition(last, trailing: true).Start.X;
        float lineEnd = line.Start.X + line.Extent;

        // The hyphen takes the end of the line, after the last letter, and no grapheme has its box.
        await Assert.That(lineEnd - letterEnd).IsGreaterThan(1F);
        await AssertHit(text.HitTest(new Vector2((letterEnd + lineEnd) / 2, MiddleOf(text, 0))), last, true, true, 0);
        await AssertHit(text.HitTest(new Vector2(lineEnd + 5, MiddleOf(text, 0))), last, true, false, 0);
    }

    [Test]
    public async Task APointThatIsNotANumberAcross_PicksTheFirstLine()
    {
        // The first line of a bottom-to-top layout is at the bottom, and 0 is nearer to the last line.
        LaidOutText text = Lay("abc\ncab", new TextOptions(WithCarets) { LayoutMode = LayoutMode.HorizontalBottomTop });

        TextHit hit = text.HitTest(new Vector2(70, float.NaN));

        await AssertHit(hit, 1, false, false, 0);
    }

    [Test]
    public async Task APointThatIsNotANumberAlong_PicksTheStartOfTheLineItReads()
    {
        // A right-to-left line starts at its right end, which is the alef.
        LaidOutText text = Lay(Alef + Bet + Gimel, new TextOptions(WithCarets));

        await AssertHit(text.HitTest(new Vector2(float.NaN, MiddleOf(text, 0))), 0, false, false, 0);
    }

    [Test]
    public async Task APointThatIsNotANumberOnBothAxes_PicksTheStartOfTheFirstLine()
    {
        LaidOutText text = Lay(Alef + Bet + "\n" + Gimel, new TextOptions(WithCarets) { LayoutMode = LayoutMode.HorizontalBottomTop });

        await AssertHit(text.HitTest(new Vector2(float.NaN, float.NaN)), 0, false, false, 0);
    }

    [Test]
    public async Task APointThatIsNotANumber_DoesNotThrow()
    {
        LaidOutText text = Lay("abc", new TextOptions(WithCarets));

        TextHit hit = text.HitTest(new Vector2(float.NaN, float.NaN));

        await Assert.That(hit.StringIndex).IsEqualTo(0);
        await Assert.That(text.HitTest(new Vector2(float.PositiveInfinity, float.NegativeInfinity)).StringIndex).IsEqualTo(2);
    }

    [Test]
    public async Task TextHit_ComparesByValue()
    {
        LaidOutText text = Lay("abc", new TextOptions(WithCarets));
        float y = MiddleOf(text, 0);

        TextHit a = text.HitTest(new Vector2(70, y));
        TextHit b = text.HitTest(new Vector2(80, y));
        TextHit c = text.HitTest(new Vector2(130, y));

        await Assert.That(a == b).IsTrue();
        await Assert.That(a.GetHashCode()).IsEqualTo(b.GetHashCode());
        await Assert.That(a != c).IsTrue();
        await Assert.That(a.Equals((object)b)).IsTrue();
        await Assert.That(a.ToString()).Contains("StringIndex: 1");
    }

    private static LaidOutText Lay(string text, TextOptions options) => TextMeasurer.Layout(text, options);

    // The advance of a space of the font that most of the tests use.
    private static float SpaceWidth()
    {
        LaidOutText text = Lay("a b", new TextOptions(WithCarets));
        return text.GetCaretPosition(1, trailing: true).Start.X - text.GetCaretPosition(1, trailing: false).Start.X;
    }

    private static bool IsHorizontal(LaidOutText text) => text.Options.LayoutMode.IsHorizontal();

    // The middle of a line box across the line, for the horizontal layouts.
    private static float MiddleOf(LaidOutText text, int lineIndex)
    {
        LineMetrics line = text.Lines[lineIndex];
        return line.Start.Y + (line.LineHeight / 2);
    }

    private static (List<string> Failures, int Inside) SampleGrid(LaidOutText text, bool isHorizontal)
    {
        List<string> failures = [];
        int inside = 0;
        LineMetrics[] lines = text.Lines.ToArray();
        for (int i = 0; i < lines.Length; i++)
        {
            LineMetrics line = lines[i];
            float crossStart = isHorizontal ? line.Start.Y : line.Start.X;
            float alongStart = isHorizontal ? line.Start.X : line.Start.Y;
            float[] crosses = [crossStart + 1, crossStart + (line.LineHeight / 2), crossStart + line.LineHeight - 1];
            int insideInLine = 0;
            foreach (float cross in crosses)
            {
                for (float along = alongStart - 5; along <= alongStart + line.Extent + 5; along += 2.5F)
                {
                    Vector2 point = isHorizontal ? new Vector2(along, cross) : new Vector2(cross, along);
                    TextHit hit = text.HitTest(point);
                    if (!hit.IsInside)
                    {
                        continue;
                    }

                    inside++;
                    insideInLine++;
                    CaretPosition caret = text.GetCaretPosition(hit.StringIndex, hit.IsTrailing);
                    CaretPosition leading = text.GetCaretPosition(hit.StringIndex, trailing: false);
                    CaretPosition trailing = text.GetCaretPosition(hit.StringIndex, trailing: true);
                    float caretAlong = isHorizontal ? caret.Start.X : caret.Start.Y;
                    float leadingAlong = isHorizontal ? leading.Start.X : leading.Start.Y;
                    float trailingAlong = isHorizontal ? trailing.Start.X : trailing.Start.Y;
                    float halfWidth = Math.Abs(trailingAlong - leadingAlong) / 2;

                    // A point over the hyphen that a break adds, or in a gap between two boxes of the line, is inside the line and
                    // outside the box of the grapheme that it hits, so the caret is the nearer edge of that box and not within
                    // half of it.
                    bool isInBox = along >= Math.Min(leadingAlong, trailingAlong) && along < Math.Max(leadingAlong, trailingAlong);
                    float allowed = isInBox ? halfWidth : Math.Min(Math.Abs(leadingAlong - along), Math.Abs(trailingAlong - along));
                    if (Math.Abs(caretAlong - along) > allowed + Tolerance || caret.LineIndex != hit.LineIndex || hit.LineIndex != i)
                    {
                        failures.Add($"line {i} point {point}: {hit}, caret {caret}, half width {halfWidth}");
                    }
                }
            }

            if (line.Extent > 1 && insideInLine == 0)
            {
                failures.Add($"line {i} has no point inside the text");
            }
        }

        return (failures, inside);
    }

    private static async Task AssertHit(TextHit hit, int stringIndex, bool isTrailing, bool isInside, int lineIndex)
    {
        await Assert.That(hit.StringIndex).IsEqualTo(stringIndex);
        await Assert.That(hit.IsTrailing).IsEqualTo(isTrailing);
        await Assert.That(hit.IsInside).IsEqualTo(isInside);
        await Assert.That(hit.LineIndex).IsEqualTo(lineIndex);
    }
}
