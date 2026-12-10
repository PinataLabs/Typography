// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace PinataLabs.Typography.Tests;

/// <summary>
/// The Liang pattern engine of <see cref="HyphenationPatterns"/>. The patterns of the tests are those that Liang's thesis
/// uses for its example, and the US English file of the hyph-utf8 project (see HyphenationPatterns/README.txt).
/// </summary>
public class HyphenationPatternsTests
{
    // The patterns of the example of Liang's thesis, "Word Hy-phen-a-tion by Com-put-er".
    private const string LiangPatterns = "hy3ph he2n hen5at 1na n2at 1tio 2io o2n";

    private static readonly Lazy<HyphenationPatterns> EnglishPatterns = new(() =>
    {
        using StreamReader reader = new(Path.Combine(AppContext.BaseDirectory, "HyphenationPatterns", "hyph-en-us.tex"));
        return HyphenationPatterns.Load(reader);
    });

    [Test]
    public async Task LiangExample_HyphenatesAsTheThesisDoes()
        => await Assert.That(Hyphenate(Load(LiangPatterns), "hyphenation")).IsEqualTo("hy-phen-a-tion");

    [Test]
    public async Task EnglishPatterns_HyphenateHyphenation()
        => await Assert.That(Hyphenate(EnglishPatterns.Value, "hyphenation")).IsEqualTo("hy-phen-ation");

    // Words whose hyphenation TeX gives with these patterns, as the file lists them as exceptions or as its patterns
    // give them. An exception that has no hyphen keeps its word whole.
    [Test]
    [Arguments("associate", "as-so-ciate")]
    [Arguments("declination", "dec-li-na-tion")]
    [Arguments("obligatory", "oblig-a-tory")]
    [Arguments("philanthropic", "phil-an-thropic")]
    [Arguments("present", "present")]
    [Arguments("table", "ta-ble")]
    [Arguments("reformation", "ref-or-ma-tion")]
    public async Task EnglishPatterns_HyphenateTheExceptionsOfTheFile(string word, string expected)
        => await Assert.That(Hyphenate(EnglishPatterns.Value, word)).IsEqualTo(expected);

    [Test]
    [Arguments("computer", "com-puter")]
    [Arguments("typography", "ty-pog-ra-phy")]
    [Arguments("algorithm", "al-go-rithm")]
    [Arguments("international", "in-ter-na-tional")]
    [Arguments("information", "in-for-ma-tion")]
    public async Task EnglishPatterns_HyphenateCommonWords(string word, string expected)
        => await Assert.That(Hyphenate(EnglishPatterns.Value, word)).IsEqualTo(expected);

    [Test]
    public async Task Hyphenate_IgnoresTheCaseOfTheWord()
        => await Assert.That(Hyphenate(EnglishPatterns.Value, "HYPHENATION")).IsEqualTo("HY-PHEN-ATION");

    [Test]
    [Arguments(2, 3, "hy-phen-a-tion")]
    [Arguments(3, 3, "hyphen-a-tion")]
    [Arguments(2, 5, "hy-phen-ation")]
    [Arguments(7, 3, "hyphena-tion")]
    [Arguments(2, 6, "hy-phenation")]
    [Arguments(7, 5, "hyphenation")]
    public async Task LeftMinAndRightMin_KeepCharactersOnEachSide(int leftMin, int rightMin, string expected)
    {
        HyphenationPatterns patterns = Load(LiangPatterns, leftMin, rightMin);

        await Assert.That(patterns.LeftMin).IsEqualTo(leftMin);
        await Assert.That(patterns.RightMin).IsEqualTo(rightMin);
        await Assert.That(Hyphenate(patterns, "hyphenation")).IsEqualTo(expected);
    }

    [Test]
    public async Task Load_DefaultsToTwoAndThree()
    {
        HyphenationPatterns patterns = Load(LiangPatterns);

        await Assert.That(patterns.LeftMin).IsEqualTo(2);
        await Assert.That(patterns.RightMin).IsEqualTo(3);
    }

    [Test]
    public async Task WordShorterThanTheMinimums_HasNoBreak()
        => await Assert.That(Hyphenate(EnglishPatterns.Value, "the")).IsEqualTo("the");

    [Test]
    public async Task Load_ReadsAPlainListOfPatterns()
        => await Assert.That(Hyphenate(Load("% a comment\nhy3ph he2n\nhen5at 1na n2at\n1tio 2io o2n % more"), "hyphenation")).IsEqualTo("hy-phen-a-tion");

    [Test]
    public async Task Load_IgnoresWhatIsOutsideTheCommandsAndComments()
    {
        string file = "% comment { }\n\\message{Hyphenation}\n\\lccode`a=`a\n\\patterns{\n.hy3ph % not a pattern 9\nhe2n hen5at\n1na n2at 1tio 2io o2n\n}\n\\hyphenation{\npre-sent\n}\n";

        HyphenationPatterns patterns = Load(file);

        await Assert.That(Hyphenate(patterns, "hyphenation")).IsEqualTo("hy-phen-a-tion");
        await Assert.That(Hyphenate(patterns, "present")).IsEqualTo("pre-sent");
    }

    [Test]
    public async Task Exception_OverridesThePatterns()
        => await Assert.That(Hyphenate(Load("\\patterns{ hy3ph }\\hyphenation{ hyphen-ation }"), "hyphenation")).IsEqualTo("hyphen-ation");

    [Test]
    public async Task Hyphenate_ReturnsIndicesIntoTheWord()
    {
        IReadOnlyList<int> points = Load(LiangPatterns).Hyphenate("hyphenation");

        await Assert.That(points.ToArray()).IsEquivalentTo(new[] { 2, 6, 7 });
    }

    [Test]
    public async Task Load_ThrowsForABadArgument()
    {
        await Assert.That(() => HyphenationPatterns.Load(null!)).Throws<ArgumentNullException>();
        await Assert.That(() => HyphenationPatterns.Load(new StringReader(string.Empty), 0)).Throws<ArgumentOutOfRangeException>();
        await Assert.That(() => HyphenationPatterns.Load(new StringReader(string.Empty), 2, 0)).Throws<ArgumentOutOfRangeException>();
        await Assert.That(() => HyphenationPatterns.Load(new StringReader("\\patterns{ a1b "))).Throws<FormatException>();
        await Assert.That(() => HyphenationPatterns.Load(new StringReader("\\patterns{ 1 }"))).Throws<FormatException>();
    }

    [Test]
    public async Task EmptyPatterns_AllowNoBreak()
        => await Assert.That(Hyphenate(Load(string.Empty), "hyphenation")).IsEqualTo("hyphenation");

    private static HyphenationPatterns Load(string patterns, int leftMin = 2, int rightMin = 3)
        => HyphenationPatterns.Load(new StringReader(patterns), leftMin, rightMin);

    // The word with a hyphen at each place where it may break.
    private static string Hyphenate(HyphenationPatterns patterns, string word)
    {
        int[] points = patterns.Hyphenate(word).ToArray();
        string result = word;
        foreach (int point in Enumerable.Reverse(points))
        {
            result = result.Insert(point, "-");
        }

        return result;
    }
}
