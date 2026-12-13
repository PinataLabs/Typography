// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System;
using System.Linq;
using System.Threading.Tasks;
using PinataLabs.Typography.Unicode;
using TUnit.Assertions.Enums;

namespace PinataLabs.Typography.Tests.Unicode;

/// <summary>
/// Cutting mixed text into runs of one script and one direction, in the order they are drawn. The cases are those of
/// the PdfPinata itemizer that this replaces, with the runs that it gives.
/// </summary>
public class TextItemizerTests
{
    private const string Arabic = "\U00000639\U00000631\U00000628\U0000064A";
    private const string Hebrew = "\U000005D0\U000005D1";
    private const string Joined = "\U00000639\U0000200D\U00000631";
    private const string ByteOrderMark = "\U0000FEFF";
    private const string Be = "\U00000431";

    // Kanji, hiragana and katakana: U+6F22 U+5B57, U+304B U+306A U+30FC (a Common prolonged sound mark), U+30AB U+30CA.
    private const string Japanese = "\u6F22\u5B57\u304B\u306A\u30FC\u30AB\u30CA";

    [Test]
    public async Task ARunIsBothOneDirectionAndOneScript()
        => await AssertRuns(
            "Hi " + Arabic,
            BidiParagraphDirection.Auto,
            new ItemizedRun(0, 3, ScriptClass.Latin, 0),
            new ItemizedRun(3, 4, ScriptClass.Arabic, 1));

    [Test]
    public async Task TheRunsComeBackInTheOrderTheyAreDrawn()
    {
        // The Latin was written last and is drawn leftmost, in a right to left paragraph.
        await AssertRuns(
            Arabic + " Hi",
            BidiParagraphDirection.RightToLeft,
            new ItemizedRun(5, 2, ScriptClass.Latin, 2),
            new ItemizedRun(0, 5, ScriptClass.Arabic, 1));
    }

    [Test]
    public async Task TwoRightToLeftScriptsSideBySideAreTwoRunsDrawnRightToLeft()
        => await AssertRuns(
            Hebrew + Arabic,
            BidiParagraphDirection.RightToLeft,
            new ItemizedRun(2, 4, ScriptClass.Arabic, 1),
            new ItemizedRun(0, 2, ScriptClass.Hebrew, 1));

    [Test]
    public async Task ASpaceInsideARightToLeftRunDoesNotCutIt()
    {
        // Asked of the paragraph, the space goes with the Latin before it, and the bidi algorithm then draws it inside the Arabic.
        await AssertRuns(
            "one " + Arabic,
            BidiParagraphDirection.RightToLeft,
            new ItemizedRun(3, 5, ScriptClass.Arabic, 1),
            new ItemizedRun(0, 3, ScriptClass.Latin, 2));
    }

    [Test]
    public async Task LatinHebrewAndArabicAreCutAndOrdered()
    {
        const string text = "abc " + Hebrew + " " + "\U00000639\U00000631" + " def";

        await AssertRuns(
            text,
            BidiParagraphDirection.Auto,
            new ItemizedRun(0, 4, ScriptClass.Latin, 0),
            new ItemizedRun(7, 2, ScriptClass.Arabic, 1),
            new ItemizedRun(4, 3, ScriptClass.Hebrew, 1),
            new ItemizedRun(9, 4, ScriptClass.Latin, 0));
    }

    [Test]
    public async Task AJoiningControlStaysInsideTheRunItSitsIn()
        => await AssertRuns(Joined, BidiParagraphDirection.RightToLeft, new ItemizedRun(0, 3, ScriptClass.Arabic, 1));

    [Test]
    public async Task AnyOtherRemovedCharacterEndsTheRunAndIsInNoRun()
        => await AssertRuns(
            "ab" + ByteOrderMark + "cd",
            BidiParagraphDirection.Auto,
            new ItemizedRun(0, 2, ScriptClass.Latin, 0),
            new ItemizedRun(3, 2, ScriptClass.Latin, 0));

    [Test]
    public async Task EveryCharacterIsInExactlyOneRun()
    {
        const string mixed = "Hi " + Arabic + " 12 " + Hebrew + "!";

        ItemizedRun[] runs = TextItemizer.Itemize(mixed, BidiParagraphDirection.Auto);

        await Assert.That(runs.SelectMany(run => Enumerable.Range(run.Start, run.Length)).OrderBy(index => index))
            .IsEquivalentTo(Enumerable.Range(0, mixed.Length), CollectionOrdering.Matching);
    }

    [Test]
    public async Task APairedBracketTakesTheScriptOfItsOpeningBracketInsideOneBidiRun()
    {
        // The brackets are left to right text round a Hebrew word and an Arabic word in a right to left paragraph.
        const string text = "\U000005D0 (\U00000639\U00000631) \U000005D1";

        await AssertRuns(
            text,
            BidiParagraphDirection.RightToLeft,
            new ItemizedRun(5, 3, ScriptClass.Hebrew, 1),
            new ItemizedRun(3, 2, ScriptClass.Arabic, 1),
            new ItemizedRun(0, 3, ScriptClass.Hebrew, 1));
    }

    [Test]
    public async Task EachParagraphIsItsOwnLineAndTheParagraphsKeepTheirOrder()
    {
        // A line feed ends a paragraph (UAX #9 P1), and a paragraph separator ends a line, so the runs of the second
        // paragraph come after those of the first, not left of them as in one right to left line.
        await AssertRuns(
            Hebrew + "\n" + Arabic,
            BidiParagraphDirection.RightToLeft,
            new ItemizedRun(0, 3, ScriptClass.Hebrew, 1),
            new ItemizedRun(3, 4, ScriptClass.Arabic, 1));

        // With Auto, each paragraph takes its own direction: the second runs right to left, so its Latin is leftmost.
        await AssertRuns(
            "abc\n" + Hebrew + " x",
            BidiParagraphDirection.Auto,
            new ItemizedRun(0, 4, ScriptClass.Latin, 0),
            new ItemizedRun(7, 1, ScriptClass.Latin, 2),
            new ItemizedRun(4, 3, ScriptClass.Hebrew, 1));
    }

    [Test]
    public async Task ALeftToRightParagraphOfPlainTextIsOneRun()
        => await AssertRuns("The quick brown fox.", BidiParagraphDirection.Auto, new ItemizedRun(0, 20, ScriptClass.Latin, 0));

    [Test]
    public async Task NothingIsNoRuns()
        => await Assert.That(TextItemizer.Itemize(string.Empty, BidiParagraphDirection.Auto)).IsEmpty();

    [Test]
    public async Task ALineOfAParagraphHasRuleL1AppliedToIt()
    {
        // Two Arabic words with a space between them, in a left to right paragraph.
        const string text = "\U00000627\U00000628 \U0000062A\U0000062B";
        BidiParagraph paragraph = BidiParagraph.Resolve(text, BidiParagraphDirection.LeftToRight);

        await Assert.That(TextItemizer.Itemize(paragraph, 0, text.Length))
            .IsEquivalentTo([new ItemizedRun(0, 5, ScriptClass.Arabic, 1)], CollectionOrdering.Matching);
        await Assert.That(TextItemizer.Itemize(paragraph, 0, 3))
            .IsEquivalentTo([new ItemizedRun(0, 2, ScriptClass.Arabic, 1), new ItemizedRun(2, 1, ScriptClass.Common, 0)], CollectionOrdering.Matching);
    }

    [Test]
    public async Task ANullParagraphThrows()
        => await Assert.That(() => TextItemizer.Itemize(null!, 0, 0)).Throws<ArgumentNullException>();

    [Test]
    public async Task ALineOutsideTheTextThrows()
    {
        BidiParagraph paragraph = BidiParagraph.Resolve("abc", BidiParagraphDirection.Auto);

        await Assert.That(() => TextItemizer.Itemize(paragraph, 2, 2)).Throws<ArgumentOutOfRangeException>();
    }

    [Test]
    public async Task ACharacterWithNoScriptInsideAWordDoesNotCutIt()
        => await AssertRuns("ab\uE000cd", BidiParagraphDirection.Auto, new ItemizedRun(0, 5, ScriptClass.Latin, 0));

    [Test]
    public async Task AJoiningControlBetweenTwoLevelsIsShapedWithTheLetterItShapes()
        => await AssertRuns(
            "a \u200D\u0628",
            BidiParagraphDirection.LeftToRight,
            new ItemizedRun(0, 2, ScriptClass.Latin, 0),
            new ItemizedRun(2, 2, ScriptClass.Arabic, 1));

    [Test]
    public async Task ALineThatSplitsASurrogatePairThrows()
    {
        BidiParagraph paragraph = BidiParagraph.Resolve("a\U00010800b", BidiParagraphDirection.Auto);

        await Assert.That(() => TextItemizer.Itemize(paragraph, 2, 2)).Throws<ArgumentOutOfRangeException>();
    }

    // Issue #248. Han, Hiragana and Katakana are one run in Japanese text, as the shaper splits them (#204).
    [Test]
    public async Task HanAndKanaOfTextOfNoLanguageAreOneHanRun()
        => await AssertRuns(Japanese, BidiParagraphDirection.Auto, new ItemizedRun(0, 7, ScriptClass.Han, 0));

    [Test]
    [Arguments("ja")]
    [Arguments("ja-JP")]
    [Arguments("JA-jp")]
    [Arguments("ja_JP")]
    public async Task HanAndKanaOfJapaneseTextAreOneHanRun(string language)
        => await AssertRuns(Japanese, BidiParagraphDirection.Auto, language, new ItemizedRun(0, 7, ScriptClass.Han, 0));

    [Test]
    public async Task HiraganaAndKatakanaAreOneRunOfBoth()
        => await AssertRuns(
            "\u304B\u306A\u30AB\u30CA",
            BidiParagraphDirection.Auto,
            new ItemizedRun(0, 4, ScriptClass.KatakanaOrHiragana, 0));

    [Test]
    public async Task KanaOfOneScriptKeepsItsScript()
        => await AssertRuns("\u304B\u306A", BidiParagraphDirection.Auto, new ItemizedRun(0, 2, ScriptClass.Hiragana, 0));

    [Test]
    [Arguments("zh-Hans")]
    [Arguments("ko")]
    [Arguments("en")]
    [Arguments("jv")]
    [Arguments("jam")]
    public async Task HanAndKanaOfTextOfAnotherLanguageAreRunsOfTheirOwn(string language)
        => await AssertRuns(
            Japanese,
            BidiParagraphDirection.Auto,
            language,
            new ItemizedRun(0, 2, ScriptClass.Han, 0),
            new ItemizedRun(2, 3, ScriptClass.Hiragana, 0),
            new ItemizedRun(5, 2, ScriptClass.Katakana, 0));

    [Test]
    [Arguments(null)]
    [Arguments("ja")]
    [Arguments("zh-Hant")]
    public async Task ChineseTextIsOneHanRun(string? language)
        => await AssertRuns("\u6C49\u5B57\u3002", BidiParagraphDirection.Auto, language, new ItemizedRun(0, 3, ScriptClass.Han, 0));

    [Test]
    public async Task HanNextToAnotherScriptIsARunOfItsOwnInJapaneseText()
        => await AssertRuns(
            "abc \u6F22\u3042",
            BidiParagraphDirection.Auto,
            "ja",
            new ItemizedRun(0, 4, ScriptClass.Latin, 0),
            new ItemizedRun(4, 2, ScriptClass.Han, 0));

    [Test]
    public async Task ABracketRoundAMergedRunClosesInTheScriptItOpenedIn()
        => await AssertRuns(
            "abc (" + Japanese + ") def",
            BidiParagraphDirection.Auto,
            new ItemizedRun(0, 5, ScriptClass.Latin, 0),
            new ItemizedRun(5, 7, ScriptClass.Han, 0),
            new ItemizedRun(12, 5, ScriptClass.Latin, 0));

    [Test]
    public async Task ABracketThatOpensInKanaClosesInsideTheMergedRun()
    {
        const string text = "\u304B\u306A(\u6F22)\u5B57";

        await AssertRuns(text, BidiParagraphDirection.Auto, new ItemizedRun(0, 6, ScriptClass.Han, 0));
        await AssertRuns(
            text,
            BidiParagraphDirection.Auto,
            "zh-Hans",
            new ItemizedRun(0, 3, ScriptClass.Hiragana, 0),
            new ItemizedRun(3, 1, ScriptClass.Han, 0),
            new ItemizedRun(4, 1, ScriptClass.Hiragana, 0),
            new ItemizedRun(5, 1, ScriptClass.Han, 0));
    }

    [Test]
    public async Task HanAndKanaOfTwoParagraphsAreTwoRuns()
        => await AssertRuns(
            "\u6F22\n\u3042",
            BidiParagraphDirection.Auto,
            new ItemizedRun(0, 2, ScriptClass.Han, 0),
            new ItemizedRun(2, 1, ScriptClass.Hiragana, 0));

    [Test]
    public async Task TamilWithTheGranthaNuktaIsOneTamilRun()
    {
        // U+1133C GRANTHA SIGN NUKTA has the Script Grantha and the Script_Extensions Grantha and Tamil.
        await AssertRuns(
            "தெ\U0001133Cப\U0001133C",
            BidiParagraphDirection.Auto,
            new ItemizedRun(0, 7, ScriptClass.Tamil, 0));
        await AssertRuns(
            "\U0001133Cத",
            BidiParagraphDirection.Auto,
            new ItemizedRun(0, 3, ScriptClass.Tamil, 0));
    }

    [Test]
    public async Task ABracketAroundTheGranthaNuktaAndTamilClosesInTheTamilRun()
    {
        await AssertRuns(
            "(\U0001133Cத)",
            BidiParagraphDirection.Auto,
            new ItemizedRun(0, 5, ScriptClass.Tamil, 0));
        await AssertRuns(
            "\U0001133C(த)",
            BidiParagraphDirection.Auto,
            new ItemizedRun(0, 5, ScriptClass.Tamil, 0));
    }

    [Test]
    public async Task AGranthaLetterAfterTheGranthaNuktaInTamilStartsAGranthaRun()
        => await AssertRuns(
            "த\U0001133C\U00011305",
            BidiParagraphDirection.Auto,
            new ItemizedRun(0, 3, ScriptClass.Tamil, 0),
            new ItemizedRun(3, 2, ScriptClass.Grantha, 0));

    [Test]
    public async Task ALineOfAJapaneseParagraphJoinsHanAndKana()
    {
        BidiParagraph paragraph = BidiParagraph.Resolve(Japanese, BidiParagraphDirection.Auto);

        await Assert.That(TextItemizer.Itemize(paragraph, 1, 3, "ja"))
            .IsEquivalentTo([new ItemizedRun(1, 3, ScriptClass.Han, 0)], CollectionOrdering.Matching);
    }

    private static async Task AssertRuns(string text, BidiParagraphDirection direction, params ItemizedRun[] expected)
        => await Assert.That(TextItemizer.Itemize(text, direction)).IsEquivalentTo(expected, CollectionOrdering.Matching);

    private static async Task AssertRuns(string text, BidiParagraphDirection direction, string? language, params ItemizedRun[] expected)
        => await Assert.That(TextItemizer.Itemize(text, direction, language)).IsEquivalentTo(expected, CollectionOrdering.Matching);
}
