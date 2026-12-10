// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using PinataLabs.Typography.Tables.AdvancedTypographic;

namespace PinataLabs.Typography.Tests;

/// <summary>
/// With <see cref="Hyphens.Auto"/>, a line can break inside a word where the patterns of its language allow, and ends
/// with a hyphen, as CSS Text 3 <c>hyphens: auto</c> does.
/// </summary>
public class AutoHyphensTests
{
    private const char Shy = '­';

    private static readonly Tag English = Tag.Parse("ENG ");

    private static readonly Tag Turkish = Tag.Parse("TRK ");

    // The patterns of the example of Liang's thesis: hy-phen-a-tion.
    private static readonly HyphenationPatterns Liang = HyphenationPatterns.Load(new StringReader("hy3ph he2n hen5at 1na n2at 1tio 2io o2n"));

    private static readonly FontCollection Fonts = new();

    private static readonly Font DejaVu = Fonts.Add(TestFonts.Anchor2FontFile).CreateFont(24);

    private static readonly Font OpenSans = Fonts.Add(TestFonts.OpenSansFile).CreateFont(24);

    private static readonly Lazy<HyphenationPatterns> EnglishUs = new(() =>
    {
        using StreamReader reader = new(Path.Combine(AppContext.BaseDirectory, "HyphenationPatterns", "hyph-en-us.tex"));
        return HyphenationPatterns.Load(reader);
    });

    [Test]
    public async Task WordWithPatterns_BreaksWithAHyphenAndTheLineFits()
    {
        TextOptions options = Options(Width("hyphen‐", DejaVu) + 1);

        GlyphLayout[][] lines = GetLines("hyphenation", options);

        await Assert.That(Text(lines)).IsEqualTo("hyphen‐|ation");
        await Assert.That(lines[0][^1].Glyph.GlyphMetrics.GlyphType).IsEqualTo(GlyphType.Hyphen);
        await AssertLinesFit("hyphenation", options);
    }

    [Test]
    public async Task LineMetrics_CoverTheTextAndTheHyphenHasTheIndexOfTheLastLetter()
    {
        TextOptions options = Options(Width("hyphen‐", DejaVu) + 1);

        LineMetrics[] lines = TextMeasurer.GetLineMetrics("hyphenation", options).ToArray();

        await Assert.That(lines.Select(x => (x.StringIndex, x.StringLength)).ToArray())
            .IsEquivalentTo(new[] { (0, 6), (6, 5) });

        // The hyphen has the text index of the letter before it, so it shares it with that letter.
        GlyphLayout[] first = GetLines("hyphenation", options)[0];
        await Assert.That(first[^1].StringIndex).IsEqualTo(5);
        await Assert.That(first[^1].GraphemeIndex).IsEqualTo(5);
        await Assert.That(first[^2].StringIndex).IsEqualTo(5);
    }

    [Test]
    public async Task LongerLine_BreaksAtTheLastPlaceThatFits()
    {
        TextOptions options = Options(Width("hyphena‐", DejaVu) + 1);

        await Assert.That(Text(GetLines("hyphenation", options))).IsEqualTo("hyphena‐|tion");
        await AssertLinesFit("hyphenation", options);
    }

    [Test]
    public async Task ShortLine_BreaksAtSeveralPlaces()
    {
        TextOptions options = Options(Width("hyphen‐", DejaVu) - 1);

        await Assert.That(Text(GetLines("hyphenation", options))).IsEqualTo("hy‐|phena‐|tion");
        await AssertLinesFit("hyphenation", options);
    }

    [Test]
    public async Task LanguageWithoutPatterns_BreaksNowhere()
    {
        TextOptions options = Options(Width("hyphen‐", DejaVu) + 1);
        options.Language = Turkish;

        await Assert.That(Text(GetLines("hyphenation", options))).IsEqualTo("hyphenation");
    }

    [Test]
    public async Task NoLanguage_BreaksNowhere()
    {
        TextOptions options = Options(Width("hyphen‐", DejaVu) + 1);
        options.Language = null;

        await Assert.That(Text(GetLines("hyphenation", options))).IsEqualTo("hyphenation");
    }

    [Test]
    public async Task TextRunLanguage_SelectsThePatternsOfItsWord()
    {
        TextOptions options = Options(Width("hyphen‐", DejaVu) + 1);
        options.Language = Turkish;
        options.TextRuns = [new TextRun { Start = 0, End = 11, Language = English }];

        await Assert.That(Text(GetLines("hyphenation", options))).IsEqualTo("hyphen‐|ation");

        options.TextRuns = [new TextRun { Start = 0, End = 3, Language = English }];
        await Assert.That(Text(GetLines("hyphenation", options))).IsEqualTo("hyphen‐|ation");

        options.TextRuns = [new TextRun { Start = 4, End = 11, Language = English }];
        await Assert.That(Text(GetLines("hyphenation", options))).IsEqualTo("hyphenation");
    }

    [Test]
    public async Task ManualAndNone_DoNotUsePatterns()
    {
        TextOptions options = Options(Width("hyphen‐", DejaVu) + 1);

        options.Hyphens = Hyphens.Manual;
        await Assert.That(Text(GetLines("hyphenation", options))).IsEqualTo("hyphenation");

        options.Hyphens = Hyphens.None;
        await Assert.That(Text(GetLines("hyphenation", options))).IsEqualTo("hyphenation");
    }

    [Test]
    public async Task WordWithASoftHyphen_BreaksOnlyAtItsSoftHyphens()
    {
        string text = $"hy{Shy}phenation";
        TextOptions options = Options(Width("hyphen‐", DejaVu) + 1);

        GlyphLayout[][] lines = GetLines(text, options);

        // The patterns would break after "hyphen", but the word has its own soft hyphen: it breaks there alone.
        await Assert.That(Text(lines)).IsEqualTo($"hy‐|phenation");
    }

    [Test]
    public async Task SoftHyphenInAnotherWord_DoesNotStopAutoHyphenationOfThisOne()
    {
        string text = $"ab{Shy}cd hyphenation";
        TextOptions options = Options(Width("hyphen‐", DejaVu) + 1);

        await Assert.That(Text(GetLines(text, options))).IsEqualTo($"ab{Shy}cd|hyphen‐|ation");
    }

    [Test]
    public async Task CapitalisedWord_Breaks()
    {
        TextOptions options = Options(Width("Hyphen‐", DejaVu) + 1);

        await Assert.That(Text(GetLines("Hyphenation", options))).IsEqualTo("Hyphen‐|ation");
    }

    [Test]
    public async Task WordWithADigit_BreaksNowhere()
    {
        TextOptions options = Options(Width("hyphen‐", DejaVu) + 1);

        await Assert.That(Text(GetLines("hyphenation1", options))).IsEqualTo("hyphenation1");
    }

    [Test]
    public async Task WordBeforeAnApostrophe_BreaksInItsOwnPart()
    {
        TextOptions options = Options(Width("hyphen‐", DejaVu) + 1);

        await Assert.That(Text(GetLines("hyphenation's", options))).IsEqualTo("hyphen‐|ation's");
    }

    [Test]
    public async Task WordAfterASpace_StillBreaksAtTheEdgeOfTheLine()
    {
        string text = "go hyphenation";
        TextOptions options = Options(Width("go hyphen‐", DejaVu) + 1);

        await Assert.That(Text(GetLines(text, options))).IsEqualTo("go hyphen‐|ation");
        await AssertLinesFit(text, options);
    }

    [Test]
    public async Task NoWrappingLength_DrawsNoHyphen()
    {
        TextOptions options = Options(-1);

        IReadOnlyList<GlyphLayout> glyphs = TextLayout.GenerateLayout("hyphenation".AsSpan(), options);

        await Assert.That(glyphs.Any(g => g.Glyph.GlyphMetrics.GlyphType == GlyphType.Hyphen)).IsFalse();
        await Assert.That(glyphs.Count).IsEqualTo(11);
    }

    [Test]
    public async Task CopyOfTheOptions_KeepsThePatterns()
    {
        TextOptions options = Options(100);

        TextOptions copy = new(options);

        await Assert.That(copy.HyphenationPatterns[English]).IsSameReferenceAs(Liang);
    }

    [Test]
    public async Task Default_HasNoPatterns()
    {
        await Assert.That(new TextOptions(DejaVu).HyphenationPatterns.Count).IsEqualTo(0);
        await Assert.That(new TextOptions(DejaVu).Hyphens).IsEqualTo(Hyphens.Manual);
    }

    [Test]
    public async Task HyphenationPatterns_ThrowsForNull()
        => await Assert.That(() => new TextOptions(DejaVu) { HyphenationPatterns = null! }).Throws<ArgumentNullException>();

    // A language that has no patterns in the options, with Auto, lays the text out as Manual does.
    [Test]
    public async Task AutoWithoutPatterns_LaysOutAsManual()
    {
        string text = $"hyphen{Shy}ation of hyphenation";
        TextOptions manual = new(DejaVu) { WrappingLength = Width("hyphen‐", DejaVu) + 1 };
        TextOptions auto = new(manual) { Hyphens = Hyphens.Auto };

        await Assert.That(Text(GetLines(text, auto))).IsEqualTo(Text(GetLines(text, manual)));
    }

    // The patterns of the language would break "office" between its two f, inside the ffi ligature of the font, where no
    // glyph starts: the break is not taken.
    [Test]
    public async Task BreakInsideALigature_IsNotTaken()
    {
        TextOptions options = new(OpenSans)
        {
            Hyphens = Hyphens.Auto,
            Language = English,
            HyphenationPatterns = new Dictionary<Tag, HyphenationPatterns> { [English] = EnglishUs.Value },
            WrappingLength = Width("of‐", OpenSans) + 1,
        };

        // The font ligates the f and the i, so the premise of the test holds.
        await Assert.That(TextLayout.GenerateLayout("office".AsSpan(), new TextOptions(OpenSans)).Count).IsLessThan(6);

        GlyphLayout[][] lines = GetLines("office", options);

        await Assert.That(lines.Length).IsEqualTo(1);
        await Assert.That(lines.SelectMany(x => x).Any(g => g.Glyph.GlyphMetrics.GlyphType == GlyphType.Hyphen)).IsFalse();
    }

    // The language of a word is that of the last text run that covers it, which takes the language of the options
    // when it sets none, as shaping does.
    [Test]
    public async Task LaterTextRunWithoutALanguage_TakesTheLanguageOfTheOptions()
    {
        TextOptions options = Options(Width("hyphen‐", DejaVu) + 1);
        options.Language = Turkish;
        options.TextRuns =
        [
            new TextRun { Start = 0, End = 11, Language = English },
            new TextRun { Start = 0, End = 11 },
        ];

        await Assert.That(Text(GetLines("hyphenation", options))).IsEqualTo("hyphenation");
    }

    [Test]
    public async Task NullTextRuns_BreaksByTheLanguageOfTheOptions()
    {
        TextOptions options = Options(Width("hyphen‐", DejaVu) + 1);
        options.TextRuns = null!;

        await Assert.That(Text(GetLines("hyphenation", options))).IsEqualTo("hyphen‐|ation");
    }

    [Test]
    public async Task ZeroWrappingLength_DrawsNoHyphen()
    {
        TextOptions options = Options(0);

        IReadOnlyList<GlyphLayout> glyphs = TextLayout.GenerateLayout("hyphenation".AsSpan(), options);

        await Assert.That(glyphs.Any(g => g.Glyph.GlyphMetrics.GlyphType == GlyphType.Hyphen)).IsFalse();
    }

    private static TextOptions Options(float wrappingLength) => new(DejaVu)
    {
        Hyphens = Hyphens.Auto,
        Language = English,
        HyphenationPatterns = new Dictionary<Tag, HyphenationPatterns> { [English] = Liang },
        WrappingLength = wrappingLength,
    };

    private static float Width(string text, Font font)
        => TextMeasurer.MeasureAdvance(text, new TextOptions(font)).Width;

    private static async Task AssertLinesFit(string text, TextOptions options)
    {
        foreach (LineMetrics line in TextMeasurer.GetLineMetrics(text, options))
        {
            await Assert.That(line.Extent).IsLessThanOrEqualTo(options.WrappingLength);
        }
    }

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
}
