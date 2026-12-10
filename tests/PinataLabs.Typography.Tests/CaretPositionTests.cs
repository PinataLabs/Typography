// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System;
using System.Numerics;
using System.Threading.Tasks;
using PinataLabs.Typography.Tables.AdvancedTypographic;

namespace PinataLabs.Typography.Tests;

/// <summary>
/// <see cref="LaidOutText.GetCaretPosition(int, bool)"/> places a caret at the edge of a grapheme, at the carets of a
/// ligature, and at the ends of vertical lines (issue #299). The fonts are built by
/// tests/tools/generate_caret_positions_fonts.py. At 100 points and 72 DPI one em is 100 pixels, so the glyphs are
/// <c>a b c</c> 60, <c>f</c> 35, <c>i</c> 30, <c>f f i</c> 100, <c>alef</c> 50, <c>bet</c> 55, <c>gimel</c> 45, <c>dalet</c>
/// and <c>he</c> 50 and <c>dalet he</c> 100 wide. A vertical advance is 100 pixels, 300 for <c>f f i</c> and 200 for
/// <c>dalet he</c>.
/// </summary>
public class CaretPositionTests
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

    [Test]
    public async Task LeftToRightText_HasACaretAtEachEdge()
    {
        LaidOutText text = TextMeasurer.Layout("abc", new TextOptions(WithCarets));
        LineMetrics line = text.Lines[0];

        await AssertCaret(text.GetCaretPosition(0, trailing: false), 0, line, false);
        await AssertCaret(text.GetCaretPosition(0, trailing: true), 60, line, false);
        await AssertCaret(text.GetCaretPosition(1, trailing: false), 60, line, false);
        await AssertCaret(text.GetCaretPosition(2, trailing: true), 180, line, false);
        await AssertCaret(text.GetCaretPosition(3, trailing: false), 180, line, false);
        await AssertCaret(text.GetCaretPosition(3, trailing: true), 180, line, false);
    }

    [Test]
    public async Task TheCaret_SpansTheLineBoxAndFollowsTheOrigin()
    {
        TextOptions options = new(WithCarets) { Origin = new Vector2(10, 20), LineSpacing = 1.5F };
        LaidOutText text = TextMeasurer.Layout("ab", options);
        LineMetrics line = text.Lines[0];

        CaretPosition caret = text.GetCaretPosition(1, trailing: false);

        await Assert.That(caret.Start.X).IsEqualTo(70F).Within(Tolerance);
        await Assert.That(caret.End.X).IsEqualTo(caret.Start.X).Within(Tolerance);
        await Assert.That(caret.Start.Y).IsEqualTo(line.Start.Y).Within(Tolerance);
        await Assert.That(caret.End.Y).IsEqualTo(line.Start.Y + line.LineHeight).Within(Tolerance);
        await Assert.That(line.LineHeight).IsGreaterThan(100F);
    }

    // ADR 0003 decision 5. "abc" is followed by Hebrew, in a left-to-right paragraph. The position after "c" is the
    // trailing edge of "c", at the right end of "abc", and the leading edge of the first Hebrew letter, which is at the
    // right end of the Hebrew run.
    [Test]
    public async Task ABidiBoundary_HasTwoPlaces()
    {
        LaidOutText text = TextMeasurer.Layout("abc" + Alef + Bet + Gimel, new TextOptions(WithCarets));
        LineMetrics line = text.Lines[0];

        CaretPosition afterC = text.GetCaretPosition(2, trailing: true);
        CaretPosition beforeAlef = text.GetCaretPosition(3, trailing: false);

        await AssertCaret(afterC, 180, line, false);

        // The letters are 50, 55 and 45 wide, so the run is 150 wide and "alef" is at its right end.
        await AssertCaret(beforeAlef, 330, line, true);
        await Assert.That(beforeAlef).IsNotEqualTo(afterC);

        await AssertCaret(text.GetCaretPosition(3, trailing: true), 280, line, true);
        await AssertCaret(text.GetCaretPosition(4, trailing: false), 280, line, true);
        await AssertCaret(text.GetCaretPosition(4, trailing: true), 225, line, true);
        await AssertCaret(text.GetCaretPosition(5, trailing: false), 225, line, true);
        await AssertCaret(text.GetCaretPosition(5, trailing: true), 180, line, true);

        // The end of the text is the trailing edge of the last grapheme, which is the left end of the Hebrew run.
        await AssertCaret(text.GetCaretPosition(6, trailing: false), 180, line, true);
    }

    [Test]
    public async Task ARightToLeftParagraph_StartsAtTheRight()
    {
        LaidOutText text = TextMeasurer.Layout(Alef + Bet, new TextOptions(WithCarets));
        LineMetrics line = text.Lines[0];

        await AssertCaret(text.GetCaretPosition(0, trailing: false), 105, line, true);
        await AssertCaret(text.GetCaretPosition(0, trailing: true), 55, line, true);
        await AssertCaret(text.GetCaretPosition(1, trailing: true), 0, line, true);
    }

    [Test]
    public async Task ALigatureWithCarets_StopsAtItsCarets()
    {
        LaidOutText text = TextMeasurer.Layout("affi", new TextOptions(WithCarets));
        LineMetrics line = text.Lines[0];

        // The shaper forms one glyph from the three letters, whose carets are at 300 and 600 units, and not at thirds.
        await Assert.That(text.CharacterAdvances.Length).IsEqualTo(2);
        await AssertCaret(text.GetCaretPosition(1, trailing: false), 60, line, false);
        await AssertCaret(text.GetCaretPosition(1, trailing: true), 90, line, false);
        await AssertCaret(text.GetCaretPosition(2, trailing: false), 90, line, false);
        await AssertCaret(text.GetCaretPosition(2, trailing: true), 120, line, false);
        await AssertCaret(text.GetCaretPosition(3, trailing: false), 120, line, false);
        await AssertCaret(text.GetCaretPosition(3, trailing: true), 160, line, false);
    }

    [Test]
    public async Task ALigatureWithoutCarets_SplitsItsAdvanceEvenly()
    {
        LaidOutText text = TextMeasurer.Layout("affi", new TextOptions(WithoutCarets));
        LineMetrics line = text.Lines[0];

        await Assert.That(text.CharacterAdvances.Length).IsEqualTo(2);
        await AssertCaret(text.GetCaretPosition(1, trailing: true), 60 + (100F / 3), line, false);
        await AssertCaret(text.GetCaretPosition(2, trailing: false), 60 + (100F / 3), line, false);
        await AssertCaret(text.GetCaretPosition(2, trailing: true), 60 + (200F / 3), line, false);
        await AssertCaret(text.GetCaretPosition(3, trailing: true), 160, line, false);
    }

    // The first grapheme of a right-to-left ligature is at its right end, so the caret of the font, which is a distance
    // from the left, is the end of the first grapheme.
    [Test]
    public async Task ARightToLeftLigature_StopsAtItsCaretFromTheRight()
    {
        LaidOutText withCarets = TextMeasurer.Layout(Dalet + He, new TextOptions(WithCarets));
        LaidOutText withoutCarets = TextMeasurer.Layout(Dalet + He, new TextOptions(WithoutCarets));

        await Assert.That(withCarets.CharacterAdvances.Length).IsEqualTo(1);
        await AssertCaret(withCarets.GetCaretPosition(0, trailing: false), 100, withCarets.Lines[0], true);
        await AssertCaret(withCarets.GetCaretPosition(0, trailing: true), 40, withCarets.Lines[0], true);
        await AssertCaret(withCarets.GetCaretPosition(1, trailing: false), 40, withCarets.Lines[0], true);
        await AssertCaret(withCarets.GetCaretPosition(1, trailing: true), 0, withCarets.Lines[0], true);

        await AssertCaret(withoutCarets.GetCaretPosition(0, trailing: true), 50, withoutCarets.Lines[0], true);
        await AssertCaret(withoutCarets.GetCaretPosition(1, trailing: false), 50, withoutCarets.Lines[0], true);
    }

    [Test]
    public async Task ACombiningMark_IsInTheGraphemeOfItsBase()
    {
        LaidOutText text = TextMeasurer.Layout("áb", new TextOptions(WithCarets));
        LineMetrics line = text.Lines[0];

        // An index inside a grapheme moves back to its start, so the mark has no caret of its own.
        await Assert.That(text.GetCaretPosition(1, trailing: false)).IsEqualTo(text.GetCaretPosition(0, trailing: false));
        await Assert.That(text.GetCaretPosition(1, trailing: true)).IsEqualTo(text.GetCaretPosition(0, trailing: true));
        await AssertCaret(text.GetCaretPosition(0, trailing: false), 0, line, false);
        await AssertCaret(text.GetCaretPosition(0, trailing: true), 60, line, false);
        await AssertCaret(text.GetCaretPosition(2, trailing: false), 60, line, false);
        await AssertCaret(text.GetCaretPosition(2, trailing: true), 120, line, false);
    }

    [Test]
    public async Task AnEmojiSequence_IsOneGrapheme()
    {
        // A family: three emoji joined by two zero width joiners, which is 8 UTF-16 code units.
        string family = "\U0001F468‍\U0001F469‍\U0001F467";
        string text = "a" + family + "b";
        LaidOutText laidOut = TextMeasurer.Layout(text, new TextOptions(Emoji));
        LineMetrics line = laidOut.Lines[0];

        CaretPosition before = laidOut.GetCaretPosition(1, trailing: false);
        CaretPosition after = laidOut.GetCaretPosition(1, trailing: true);

        await Assert.That(laidOut.TextLength).IsEqualTo(10);
        await Assert.That(after.Start.X).IsGreaterThan(before.Start.X);
        for (int i = 2; i < 9; i++)
        {
            await Assert.That(laidOut.GetCaretPosition(i, trailing: false)).IsEqualTo(before);
            await Assert.That(laidOut.GetCaretPosition(i, trailing: true)).IsEqualTo(after);
        }

        await Assert.That(laidOut.GetCaretPosition(9, trailing: false).Start.X).IsEqualTo(after.Start.X).Within(Tolerance);
        await Assert.That(laidOut.GetCaretPosition(10, trailing: false).Start.X).IsEqualTo(laidOut.Advance.Width).Within(Tolerance);
        await Assert.That(before.Start.X).IsEqualTo(TextMeasurer.MeasureAdvance("a", new TextOptions(Emoji)).Width).Within(Tolerance);
        await Assert.That(before.LineIndex).IsEqualTo(0);
        await Assert.That(before.Start.Y).IsEqualTo(line.Start.Y).Within(Tolerance);
    }

    [Test]
    public async Task ASurrogatePair_IsOneGrapheme()
    {
        LaidOutText text = TextMeasurer.Layout("a\U0001F600b", new TextOptions(WithCarets));

        await Assert.That(text.GetCaretPosition(2, trailing: false)).IsEqualTo(text.GetCaretPosition(1, trailing: false));
        await Assert.That(text.GetCaretPosition(2, trailing: true)).IsEqualTo(text.GetCaretPosition(1, trailing: true));
        await Assert.That(text.GetCaretPosition(3, trailing: false).Start.X).IsEqualTo(text.GetCaretPosition(1, trailing: true).Start.X).Within(Tolerance);
    }

    [Test]
    [Arguments(LayoutMode.VerticalLeftRight)]
    [Arguments(LayoutMode.VerticalRightLeft)]
    [Arguments(LayoutMode.VerticalMixedLeftRight)]
    [Arguments(LayoutMode.VerticalMixedRightLeft)]
    public async Task AVerticalLine_HasHorizontalCarets(LayoutMode mode)
    {
        LaidOutText text = TextMeasurer.Layout("abc", new TextOptions(WithCarets) { LayoutMode = mode });
        LineMetrics line = text.Lines[0];

        // A glyph that the mixed modes set sideways still advances along the column, by its horizontal advance.
        bool isMixed = mode is LayoutMode.VerticalMixedLeftRight or LayoutMode.VerticalMixedRightLeft;
        float step = isMixed ? 60 : 100;
        for (int i = 0; i <= 3; i++)
        {
            CaretPosition caret = text.GetCaretPosition(i, trailing: false);
            await Assert.That(caret.Start.Y).IsEqualTo(i * step).Within(Tolerance);
            await Assert.That(caret.End.Y).IsEqualTo(caret.Start.Y).Within(Tolerance);
            await Assert.That(caret.Start.X).IsEqualTo(line.Start.X).Within(Tolerance);
            await Assert.That(caret.End.X).IsEqualTo(line.Start.X + line.LineHeight).Within(Tolerance);
            await Assert.That(caret.IsRightToLeft).IsFalse();
        }
    }

    // Upright glyphs of vertical text take the vertical features and not liga, so the ligature is asked for.
    [Test]
    public async Task AnUprightLigature_StopsAtItsCaretsFromTheTop()
    {
        TextOptions withCarets = new(WithCarets) { LayoutMode = LayoutMode.VerticalLeftRight, FeatureTags = [Tag.Parse("liga")] };
        TextOptions withoutCarets = new(WithoutCarets) { LayoutMode = LayoutMode.VerticalLeftRight, FeatureTags = [Tag.Parse("liga")] };
        LaidOutText withCaretsText = TextMeasurer.Layout("ffi", withCarets);
        LaidOutText withoutCaretsText = TextMeasurer.Layout("ffi", withoutCarets);

        // The font gives each caret as a y coordinate above the baseline, and the glyph hangs from its vertical origin,
        // which is 700 units above it. The carets 300 and 600 are 400 and 100 units below the origin, and they are listed
        // from the bottom of the glyph up, so the first is the one nearer the top.
        await Assert.That(withCaretsText.CharacterAdvances.Length).IsEqualTo(1);
        await Assert.That(withCaretsText.GetCaretPosition(0, trailing: false).Start.Y).IsEqualTo(0F).Within(Tolerance);
        await Assert.That(withCaretsText.GetCaretPosition(0, trailing: true).Start.Y).IsEqualTo(10F).Within(Tolerance);
        await Assert.That(withCaretsText.GetCaretPosition(1, trailing: false).Start.Y).IsEqualTo(10F).Within(Tolerance);
        await Assert.That(withCaretsText.GetCaretPosition(1, trailing: true).Start.Y).IsEqualTo(40F).Within(Tolerance);
        await Assert.That(withCaretsText.GetCaretPosition(2, trailing: true).Start.Y).IsEqualTo(300F).Within(Tolerance);

        await Assert.That(withoutCaretsText.GetCaretPosition(0, trailing: true).Start.Y).IsEqualTo(100F).Within(Tolerance);
        await Assert.That(withoutCaretsText.GetCaretPosition(1, trailing: true).Start.Y).IsEqualTo(200F).Within(Tolerance);
        await Assert.That(withoutCaretsText.GetCaretPosition(2, trailing: true).Start.Y).IsEqualTo(300F).Within(Tolerance);
    }

    // Sideways glyphs of the mixed modes keep the horizontal features, and their carets are the x coordinates of the font.
    [Test]
    public async Task ASidewaysLigature_StopsAtItsHorizontalCaretsDownTheColumn()
    {
        LaidOutText text = TextMeasurer.Layout("ffi", new TextOptions(WithCarets) { LayoutMode = LayoutMode.VerticalMixedLeftRight });
        LineMetrics line = text.Lines[0];

        await Assert.That(text.CharacterAdvances.Length).IsEqualTo(1);
        await Assert.That(text.GetCaretPosition(0, trailing: true).Start.Y).IsEqualTo(30F).Within(Tolerance);
        await Assert.That(text.GetCaretPosition(1, trailing: true).Start.Y).IsEqualTo(60F).Within(Tolerance);
        await Assert.That(text.GetCaretPosition(2, trailing: true).Start.Y).IsEqualTo(100F).Within(Tolerance);
        await Assert.That(text.GetCaretPosition(1, trailing: false).Start.X).IsEqualTo(line.Start.X).Within(Tolerance);
    }

    [Test]
    public async Task ALineBreak_HasNoWidthAndTheNextLineStartsItsOwnCarets()
    {
        LaidOutText text = TextMeasurer.Layout("ab\nca", new TextOptions(WithCarets));

        CaretPosition beforeBreak = text.GetCaretPosition(2, trailing: false);
        CaretPosition afterBreak = text.GetCaretPosition(2, trailing: true);
        CaretPosition second = text.GetCaretPosition(3, trailing: false);

        await Assert.That(text.Lines.Length).IsEqualTo(2);
        await Assert.That(beforeBreak.Start.X).IsEqualTo(120F).Within(Tolerance);
        await Assert.That(afterBreak).IsEqualTo(beforeBreak);
        await Assert.That(beforeBreak.LineIndex).IsEqualTo(0);
        await Assert.That(second.LineIndex).IsEqualTo(1);
        await Assert.That(second.Start.X).IsEqualTo(0F).Within(Tolerance);
        await Assert.That(second.Start.Y).IsEqualTo(text.Lines[1].Start.Y).Within(Tolerance);
        await Assert.That(text.GetCaretPosition(5, trailing: false).Start.X).IsEqualTo(120F).Within(Tolerance);
    }

    [Test]
    public async Task ALineThatStacksUpward_KeepsItsOwnIndex()
    {
        LaidOutText text = TextMeasurer.Layout("ab\nca", new TextOptions(WithCarets) { LayoutMode = LayoutMode.HorizontalBottomTop });

        CaretPosition first = text.GetCaretPosition(0, trailing: false);
        CaretPosition second = text.GetCaretPosition(3, trailing: false);

        await Assert.That(first.LineIndex).IsEqualTo(0);
        await Assert.That(second.LineIndex).IsEqualTo(1);
        await Assert.That(first.Start.Y).IsEqualTo(text.Lines[0].Start.Y).Within(Tolerance);
        await Assert.That(second.Start.Y).IsEqualTo(text.Lines[1].Start.Y).Within(Tolerance);
        await Assert.That(second.Start.Y).IsLessThan(first.Start.Y);
    }

    [Test]
    public async Task AWrappedLine_StartsItsCaretsAtTheLineStart()
    {
        LaidOutText text = TextMeasurer.Layout("abc abc", new TextOptions(WithCarets) { WrappingLength = 200 });

        await Assert.That(text.Lines.Length).IsEqualTo(2);

        // The space that the break drops is in the first line, and the second line starts at its first letter.
        CaretPosition space = text.GetCaretPosition(3, trailing: false);
        CaretPosition secondLine = text.GetCaretPosition(4, trailing: false);

        await Assert.That(space.LineIndex).IsEqualTo(0);
        await Assert.That(secondLine.LineIndex).IsEqualTo(1);
        await Assert.That(secondLine.Start.X).IsEqualTo(0F).Within(Tolerance);
    }

    [Test]
    public async Task EmptyText_HasACaretOfNoLengthAtTheOrigin()
    {
        LaidOutText text = TextMeasurer.Layout(string.Empty, new TextOptions(WithCarets) { Origin = new Vector2(5, 7) });

        CaretPosition caret = text.GetCaretPosition(0, trailing: false);

        await Assert.That(caret.Start).IsEqualTo(new Vector2(5, 7));
        await Assert.That(caret.End).IsEqualTo(new Vector2(5, 7));
    }

    [Test]
    public async Task AnIndexOutsideTheText_Throws()
    {
        LaidOutText text = TextMeasurer.Layout("abc", new TextOptions(WithCarets));

        await Assert.That(() => text.GetCaretPosition(-1, trailing: false)).Throws<ArgumentOutOfRangeException>();
        await Assert.That(() => text.GetCaretPosition(4, trailing: true)).Throws<ArgumentOutOfRangeException>();
        await Assert.That(() => TextMeasurer.Layout(string.Empty, new TextOptions(WithCarets)).GetCaretPosition(1, trailing: false)).Throws<ArgumentOutOfRangeException>();
    }

    [Test]
    public async Task CaretPosition_ComparesByValue()
    {
        LaidOutText text = TextMeasurer.Layout("abc", new TextOptions(WithCarets));

        CaretPosition a = text.GetCaretPosition(1, trailing: false);
        CaretPosition b = text.GetCaretPosition(0, trailing: true);
        CaretPosition c = text.GetCaretPosition(2, trailing: false);

        await Assert.That(a == b).IsTrue();
        await Assert.That(a.GetHashCode()).IsEqualTo(b.GetHashCode());
        await Assert.That(a != c).IsTrue();
        await Assert.That(a.Equals((object)b)).IsTrue();
    }

    private static async Task AssertCaret(CaretPosition caret, float x, LineMetrics line, bool isRightToLeft)
    {
        await Assert.That(caret.Start.X).IsEqualTo(x).Within(Tolerance);
        await Assert.That(caret.End.X).IsEqualTo(x).Within(Tolerance);
        await Assert.That(caret.Start.Y).IsEqualTo(line.Start.Y).Within(Tolerance);
        await Assert.That(caret.End.Y).IsEqualTo(line.Start.Y + line.LineHeight).Within(Tolerance);
        await Assert.That(caret.IsRightToLeft).IsEqualTo(isRightToLeft);
    }
}
