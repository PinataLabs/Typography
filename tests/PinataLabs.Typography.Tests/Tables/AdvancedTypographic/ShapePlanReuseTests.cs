// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using PinataLabs.Typography.Tables.AdvancedTypographic;
using PinataLabs.Typography.Unicode;

namespace PinataLabs.Typography.Tests.Tables.AdvancedTypographic;

/// <summary>
/// A font keeps the shape plans of earlier texts, and a text gets the glyphs that it gets in a font that shaped nothing
/// before.
/// </summary>
public class ShapePlanReuseTests
{
    private static readonly (string Font, string Text)[] Texts =
    [
        ("Roboto-Regular.ttf", "office 1/2 AVA"),
        ("EBGaramond-Regular.ttf", "ﬁnd fi 12 İi бгд"),
        ("Segoeui.ttf", "office AVA المكتب 12"),
        ("DejaVuSans.ttf", "fi لا إله"),
        ("NotoSansDevanagari-Regular.ttf", "कार्यालय क्षत्रिय श्र १२"),
        ("NotoSansMyanmar/NotoSansMyanmar-Regular.ttf", "မြန်မာ ကြောင်"),
        ("NotoSansKhmer-Regular.ttf", "ខ្មែរ ភាសា"),
        ("NotoSansBalinese-Regular.ttf", "ᬩᬲᬩᬮᬶ"),
    ];

    private static readonly ShapingFeature[][] Features =
    [
        [],
        [new(Tag.Parse("kern"), false)],
        [new(Tag.Parse("liga"), false)],
        [new(Tag.Parse("smcp"), true)],
        [new(Tag.Parse("onum"), true), new(Tag.Parse("smcp"), true)],
        [new(Tag.Parse("smcp"), true), new(Tag.Parse("onum"), true)],
        [new(Tag.Parse("liga"), false), new(Tag.Parse("smcp"), true)],
        [new(Tag.Parse("init"), false)],
    ];

    private static readonly Tag?[] Languages = [null, Tag.Parse("TRK "), Tag.Parse("SRB "), Tag.Parse("URD "), Tag.Parse("MAR ")];

    private static readonly ScriptClass?[] Scripts = [null, ScriptClass.Latin, ScriptClass.Arabic];

    private static readonly TextDirection[] Directions = [TextDirection.LeftToRight, TextDirection.RightToLeft];

    [Test]
    public async Task TextsWithDifferentOptionsDoNotChangeEachOther()
    {
        (int Text, ShapingOptions Options)[] runs = [.. SomeRuns()];
        ShapedGlyph[][] expected = [.. runs.Select(run => Shape(CreateFont(run.Text), run))];
        Font[] shared = [.. Texts.Select((_, i) => CreateFont(i))];

        // Each text comes twice in a row, so that the second one can have the plan of the first, and the orders differ, so
        // that the plans that the font has for it differ.
        List<int> wrong = [];
        foreach (int step in (int[])[1, 7, 25])
        {
            for (int i = 0; i < runs.Length; i++)
            {
                int run = (i * step) % runs.Length;
                if (!Shape(shared[runs[run].Text], runs[run]).SequenceEqual(expected[run]) || !Shape(shared[runs[run].Text], runs[run]).SequenceEqual(expected[run]))
                {
                    wrong.Add(run);
                }
            }
        }

        await Assert.That(expected.Select(glyphs => string.Join(',', glyphs.Select(g => g.GlyphId))).Distinct().Count()).IsGreaterThan(30);
        await Assert.That(wrong).IsEmpty();
    }

    // Without the plan of the text before, this allocates more than 7,000 bytes.
    [Test]
    public async Task ATextWithThePlanOfTheTextBeforeAllocatesLess()
    {
        Font font = new FontCollection().Add(TestFonts.GetPath("DejaVuSans.ttf")).CreateFont(12);
        long allocated = long.MaxValue;
        for (int i = 0; i < 20; i++)
        {
            long start = GC.GetAllocatedBytesForCurrentThread();
            TextShaper.Shape(font, "المكتب");
            allocated = Math.Min(allocated, GC.GetAllocatedBytesForCurrentThread() - start);
        }

        await Assert.That(allocated).IsLessThan(5_000);
    }

    [Test]
    public async Task ThreadsThatShareAFontDoNotChangeEachOther()
    {
        (int Text, ShapingOptions Options)[] runs = [.. SomeRuns().Where((_, i) => i % 4 < 2)];
        ShapedGlyph[][] expected = [.. runs.Select(run => Shape(CreateFont(run.Text), run))];
        Font[] shared = [.. Texts.Select((_, i) => CreateFont(i))];

        int wrong = 0;
        Parallel.For(0, 8, worker =>
        {
            for (int i = 0; i < 20 * runs.Length; i++)
            {
                // The workers shape a few texts for a while, so that they compete for the same plans.
                int run = ((i / 50) + (i % 3)) % runs.Length;
                if (!Shape(shared[runs[run].Text], runs[run]).SequenceEqual(expected[run]))
                {
                    Interlocked.Increment(ref wrong);
                }
            }
        });

        await Assert.That(wrong).IsEqualTo(0);
    }

    [Test]
    public async Task TheLayoutModeOfATextDoesNotChangeTheNext()
    {
        LayoutMode[] modes = [LayoutMode.HorizontalTopBottom, LayoutMode.VerticalMixedLeftRight, LayoutMode.VerticalLeftRight];
        Font shared = CreateLayoutFont();
        foreach (LayoutMode mode in (LayoutMode[])[.. modes, .. Enumerable.Reverse(modes), .. modes])
        {
            // In the mixed mode, the digit lies on its side and the sign, of the same script, is upright.
            foreach (string text in (string[])["ffi", "1", "\u00A9"])
            {
                GlyphBounds[] expected = Layout(CreateLayoutFont(), text, mode);
                await Assert.That(Layout(shared, text, mode).SequenceEqual(expected)).IsTrue();
            }
        }
    }

    [Test]
    public async Task UprightAndSidewaysGlyphsOnDifferentThreadsDoNotChangeEachOther()
    {
        string[] texts = ["1", "\u00A9", "1\u00A9"];
        GlyphBounds[][] expected = [.. texts.Select(text => Layout(CreateLayoutFont(), text, LayoutMode.VerticalMixedLeftRight))];
        Font shared = CreateLayoutFont();

        int wrong = 0;
        Parallel.For(0, 8, worker =>
        {
            for (int i = 0; i < 500; i++)
            {
                int text = (i + worker) % texts.Length;
                if (!Layout(shared, texts[text], LayoutMode.VerticalMixedLeftRight).SequenceEqual(expected[text]))
                {
                    Interlocked.Increment(ref wrong);
                }
            }
        });

        await Assert.That(wrong).IsEqualTo(0);
    }

    // Few enough fonts to load. The two directions of a run are next to each other, and both or neither are here.
    private static IEnumerable<(int Text, ShapingOptions Options)> SomeRuns() => AllRuns().Where((_, i) => (i / 2) % 7 == 0);

    private static IEnumerable<(int Text, ShapingOptions Options)> AllRuns()
    {
        for (int text = 0; text < Texts.Length; text++)
        {
            foreach (ShapingFeature[] features in Features)
            {
                foreach (Tag? language in Languages)
                {
                    foreach (ScriptClass? script in Scripts)
                    {
                        foreach (TextDirection direction in Directions)
                        {
                            yield return (text, new() { Features = features, Language = language, Script = script, Direction = direction });
                        }
                    }
                }
            }
        }
    }

    private static Font CreateLayoutFont() => new FontCollection().Add(TestFonts.CaretPositionsFile).CreateFont(20);

    private static GlyphBounds[] Layout(Font font, string text, LayoutMode mode)
        => TextMeasurer.Layout(text, new TextOptions(font) { LayoutMode = mode }).CharacterAdvances.ToArray();

    private static Font CreateFont(int text) => new FontCollection().Add(TestFonts.GetPath(Texts[text].Font)).CreateFont(12);

    private static ShapedGlyph[] Shape(Font font, (int Text, ShapingOptions Options) run) => TextShaper.Shape(font, Texts[run.Text].Text, run.Options);
}
