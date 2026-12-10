// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using PinataLabs.Typography.Unicode;

namespace PinataLabs.Typography.Tests.Unicode;

public class SentenceBreakEnumeratorTests
{
    // Contains 512 tests at Unicode 18.0.0
    // https://www.unicode.org/Public/UCD/latest/ucd/auxiliary/SentenceBreakTest.html
    [Test]
    public async Task SentenceBreakTestSuitePasses()
    {
        List<UnicodeBreakTestCase> cases = UnicodeBreakTestCase.Read("SentenceBreakTest.txt");
        await Assert.That(cases.Count).IsGreaterThan(500);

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
            foreach (SentenceSegment segment in new SentenceBreakEnumerator(text.AsSpan()))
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
    public async Task EmptyTextGivesNoSentences()
    {
        await Assert.That(Segment(string.Empty)).IsEmpty();
        await Assert.That(CountDefault()).IsEqualTo(0);
    }

    [Test]
    public async Task ASentenceKeepsItsTrailingSpacesAndClosingPunctuation()
    {
        await Assert.That(Segment("Hello world. How are you? \u201CFine!\u201D  Good.")).IsEquivalentTo(
        [
            "Hello world. ",
            "How are you? ",
            "\u201CFine!\u201D  ",
            "Good.",
        ]);
    }

    [Test]
    public async Task AParagraphSeparatorEndsASentenceAndGoesWithIt()
    {
        await Assert.That(Segment("One\r\nTwo\nThree. \r\nFour")).IsEquivalentTo(["One\r\n", "Two\n", "Three. \r\n", "Four"]);
    }

    [Test]
    [Arguments("Version 3.14 is out.", 1)]
    [Arguments("See the U.S. army.", 1)]
    [Arguments("etc. and so on", 1)]
    [Arguments("He left. She stayed.", 2)]
    [Arguments("He left. 5 Men stayed.", 2)]
    [Arguments("He left. 5 men stayed.", 1)]
    [Arguments("She said \u201Chi.\u201D And left.", 2)]
    [Arguments("Wait... what? Yes", 2)]
    [Arguments("Is it? yes, no; maybe", 2)]
    public async Task AFullStopBreaksOnlyWhereTheRulesSay(string text, int sentences)
    {
        await Assert.That(Segment(text)).Count().IsEqualTo(sentences);
    }

    [Test]
    public async Task OffsetsAreInUtf16CodeUnits()
    {
        const string text = "a\U0001F600. B\U0001F600.";
        List<(int Start, int Length)> segments = Ranges(text);

        await Assert.That(segments).IsEquivalentTo([(0, 5), (5, 4)]);
    }

    [Test]
    public async Task SegmentsCoverTheTextWithNoGap()
    {
        const string text = "A. b? C!\u2029D\ud800 e.\u0301 \u200D F.\r\n";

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
    public async Task LongTextIsReadInLinearTime()
    {
        // Each of these is a case where a rule looks past the character it decides on.
        foreach (string unit in new[] { "a. ", "a.) ", "a. 1", "A.B", "a.\u200D " })
        {
            string text = string.Concat(Enumerable.Repeat(unit, 100_000));
            await Assert.That(Segment(text)).IsNotEmpty();
        }

        await Assert.That(Segment("a." + new string(' ', 200_000) + "b")).Count().IsEqualTo(1);
        await Assert.That(Segment("a. " + new string('1', 200_000) + "!" + new string('1', 200_000))).Count().IsEqualTo(3);
    }

    private static List<string> Segment(string text)
    {
        List<string> segments = [];
        foreach (SentenceSegment segment in new SentenceBreakEnumerator(text.AsSpan()))
        {
            segments.Add(text.Substring(segment.Start, segment.Length));
        }

        return segments;
    }

    private static int CountDefault()
    {
        int count = 0;
        foreach (SentenceSegment unused in default(SentenceBreakEnumerator))
        {
            count++;
        }

        return count;
    }

    private static List<(int Start, int Length)> Ranges(string text)
    {
        List<(int, int)> ranges = [];
        foreach (SentenceSegment segment in new SentenceBreakEnumerator(text.AsSpan()))
        {
            ranges.Add((segment.Start, segment.Length));
        }

        return ranges;
    }
}
