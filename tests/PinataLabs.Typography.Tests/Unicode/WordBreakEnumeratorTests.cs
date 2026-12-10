// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using PinataLabs.Typography.Unicode;

namespace PinataLabs.Typography.Tests.Unicode;

public class WordBreakEnumeratorTests
{
    // Contains 1,944 tests at Unicode 18.0.0
    // https://www.unicode.org/Public/UCD/latest/ucd/auxiliary/WordBreakTest.html
    [Test]
    public async Task WordBreakTestSuitePasses()
    {
        List<UnicodeBreakTestCase> cases = UnicodeBreakTestCase.Read("WordBreakTest.txt");
        await Assert.That(cases.Count).IsGreaterThan(1900);

        List<string> failures = [];
        foreach (UnicodeBreakTestCase test in cases)
        {
            string text = test.Text;

            // The test file counts code points, and the segments count UTF-16 code units.
            List<int> expected = [];
            int index = 0;
            for (int codePoint = 0; codePoint <= test.CodePoints.Length; codePoint++)
            {
                if (Array.IndexOf(test.BreakPoints, codePoint) >= 0)
                {
                    expected.Add(index);
                }

                if (codePoint < test.CodePoints.Length)
                {
                    index += char.ConvertFromUtf32(test.CodePoints[codePoint]).Length;
                }
            }

            List<int> found = [0];
            foreach (WordSegment segment in new WordBreakEnumerator(text.AsSpan()))
            {
                found.Add(segment.Start + segment.Length);
            }

            if (!found.SequenceEqual(expected))
            {
                failures.Add($"line {test.LineNumber}: expected {string.Join(" ", expected)}, found {string.Join(" ", found)}");
            }
        }

        await Assert.That(failures.Take(10)).IsEmpty();
    }

    [Test]
    public async Task EmptyTextGivesNoSegments()
    {
        await Assert.That(Segment(string.Empty)).IsEmpty();
        await Assert.That(CountDefault()).IsEqualTo(0);
    }

    [Test]
    public async Task SegmentsCoverTheTextWithNoGap()
    {
        const string text = "Hello, \u201Cwor\u00ADld\u201D!  3,456.789 e.g. a_b \U0001F468\u200D\U0001F469 \U0001F1FA\U0001F1F8\U0001F1E6 \r\n\u30AB\u30BF \u65E5\u672C \ud800 x\udc00";

        int end = 0;
        foreach ((int start, int length) in Ranges(text))
        {
            await Assert.That(start).IsEqualTo(end);
            await Assert.That(length).IsGreaterThan(0);
            end = start + length;
        }

        await Assert.That(end).IsEqualTo(text.Length);
    }

    [Test]
    public async Task ASentenceSplitsIntoWordsAndTheBitsBetween()
    {
        await Assert.That(Segment("Hello, world 42!")).IsEquivalentTo(
        [
            ("Hello", WordBreakKind.Letter),
            (",", WordBreakKind.None),
            (" ", WordBreakKind.None),
            ("world", WordBreakKind.Letter),
            (" ", WordBreakKind.None),
            ("42", WordBreakKind.Number),
            ("!", WordBreakKind.None),
        ]);
    }

    [Test]
    [Arguments("can't", WordBreakKind.Letter)]
    [Arguments("can\u2019t", WordBreakKind.Letter)]
    [Arguments("example.com", WordBreakKind.Letter)]
    [Arguments("foo_bar", WordBreakKind.Letter)]
    [Arguments("mp3", WordBreakKind.Letter)]
    [Arguments("\u05E9\u05DC\u05D5\u05DD", WordBreakKind.Letter)]
    [Arguments("3.14", WordBreakKind.Number)]
    [Arguments("3,456.789", WordBreakKind.Number)]
    [Arguments("3rd", WordBreakKind.Letter)]
    [Arguments("3rd4", WordBreakKind.Letter)]
    [Arguments("a1b2", WordBreakKind.Letter)]
    [Arguments("カ_1", WordBreakKind.Kana)]
    [Arguments("a_カ", WordBreakKind.Kana)]
    [Arguments("々abc", WordBreakKind.Letter)]
    [Arguments("\u30AB\u30BF\u30AB\u30CA", WordBreakKind.Kana)]
    [Arguments("_", WordBreakKind.None)]
    [Arguments(" ", WordBreakKind.None)]
    [Arguments("!", WordBreakKind.None)]
    [Arguments("\U0001F600", WordBreakKind.None)]
    public async Task AWordIsOneSegmentOfItsKind(string word, WordBreakKind kind)
    {
        await Assert.That(Segment(word)).IsEquivalentTo([(word, kind)]);
    }

    [Test]
    public async Task HanAndHiraganaComeOneAtATimeAsIdeographic()
    {
        await Assert.That(Segment("\u65E5\u672C\u8A9E")).IsEquivalentTo(
        [
            ("\u65E5", WordBreakKind.Ideographic),
            ("\u672C", WordBreakKind.Ideographic),
            ("\u8A9E", WordBreakKind.Ideographic),
        ]);
        await Assert.That(Segment("\u3072\u3089\u304C\u306A")).Count().IsEqualTo(4);
        await Assert.That(Segment("\u3072\u3089\u304C\u306A").All(s => s.Kind == WordBreakKind.Ideographic)).IsTrue();

        // A Han character outside the Basic Multilingual Plane is one segment of two code units.
        await Assert.That(Segment("\U00020000")).IsEquivalentTo([("\U00020000", WordBreakKind.Ideographic)]);
    }

    [Test]
    public async Task HanIterationMarksAreLettersAndJoinLetters()
    {
        await Assert.That(Segment("日々々")).IsEquivalentTo(
        [
            ("日", WordBreakKind.Ideographic),
            ("々々", WordBreakKind.Letter),
        ]);
        await Assert.That(Segment("〻")).IsEquivalentTo([("〻", WordBreakKind.Letter)]);
    }

    [Test]
    public async Task ACombiningMarkBelongsToTheCharacterBeforeIt()
    {
        await Assert.That(Segment("e\u0301cole")).IsEquivalentTo([("e\u0301cole", WordBreakKind.Letter)]);
        await Assert.That(Segment("\u65E5\u0301\u672C")).Count().IsEqualTo(2);
    }

    [Test]
    public async Task SurrogatePairsAndLoneSurrogatesAreRead()
    {
        // A lone surrogate is read as one code point and takes no part in a word.
        await Assert.That(Segment("a\ud800b").Select(s => s.Text.Length)).IsEquivalentTo([1, 1, 1]);
        await Assert.That(Segment("\U0001F1FA\U0001F1F8\U0001F1E6").Select(s => s.Text.Length)).IsEquivalentTo([4, 2]);
    }

    [Test]
    public async Task AWhitespaceRunIsOneSegmentAndALineTerminatorIsNot()
    {
        await Assert.That(Segment("a   b").Select(s => s.Text)).IsEquivalentTo(["a", "   ", "b"]);
        await Assert.That(Segment("a\r\n\nb").Select(s => s.Text)).IsEquivalentTo(["a", "\r\n", "\n", "b"]);
    }

    [Test]
    public async Task LongTextIsReadInLinearTime()
    {
        // Each of these is a case where a rule looks past the character it decides on.
        foreach (string unit in new[] { "a.", "1,", "a'\u200D", "\u05D0\"" })
        {
            string text = string.Concat(Enumerable.Repeat(unit, 100_000));
            int count = 0;
            foreach (WordSegment unused in new WordBreakEnumerator(text.AsSpan()))
            {
                count++;
            }

            await Assert.That(count).IsGreaterThan(0);
        }

        string joiners = "a." + new string('\u200D', 200_000) + "b";
        await Assert.That(Segment(joiners)).Count().IsEqualTo(1);
    }

    private static List<(string Text, WordBreakKind Kind)> Segment(string text)
    {
        List<(string, WordBreakKind)> segments = [];
        foreach (WordSegment segment in new WordBreakEnumerator(text.AsSpan()))
        {
            segments.Add((text.Substring(segment.Start, segment.Length), segment.Kind));
        }

        return segments;
    }

    private static int CountDefault()
    {
        int count = 0;
        foreach (WordSegment unused in default(WordBreakEnumerator))
        {
            count++;
        }

        return count;
    }

    private static List<(int Start, int Length)> Ranges(string text)
    {
        List<(int, int)> ranges = [];
        foreach (WordSegment segment in new WordBreakEnumerator(text.AsSpan()))
        {
            ranges.Add((segment.Start, segment.Length));
        }

        return ranges;
    }
}
