// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace PinataLabs.Typography.Tests;

public class FontFallbackTests
{
    private const string Sinhala = "වේගවත් දුඹුරු හිවලා කම්මැලි බල්ලා උඩින් පනී";
    private const string Kannada = "ಕನ್ನಡಭಾಷೆಯಲ್ಲಿಕ್ಷಿಪ್ರಕಂದುನರಿ";
    private const string Khmer = "ភាសាខ្មែរស្រ្តីក្នុង";

    private static async Task<T> RunWithTimeout<T>(Func<T> action)
    {
        Task<T> task = Task.Run(action);
        Task completed = await Task.WhenAny(task, Task.Delay(TimeSpan.FromSeconds(30)));
        if (completed != task)
        {
            throw new TimeoutException("Text layout did not complete.");
        }

        return await task;
    }

    [Test]
    public async Task MeasureAdvanceWithGlyphMissingFromEveryFontDoesNotThrow()
    {
        var collection = new FontCollection();
        Font font = collection.Add(TestFonts.OpenSansFile).CreateFont(8.25F);

        FontRectangle plain = await RunWithTimeout(() => TextMeasurer.MeasureAdvance("xꪗ", new TextOptions(font)));
        await Assert.That(plain.Width).IsGreaterThan(0);

        FontFamily fallback = collection.Add(TestFonts.NotoSansSCThinFile);
        FontRectangle withFallback = await RunWithTimeout(() => TextMeasurer.MeasureAdvance(
            "xꪗ",
            new TextOptions(font) { FallbackFontFamilies = new[] { fallback } }));
        await Assert.That(withFallback.Width).IsGreaterThan(0);
    }

    [Test]
    public async Task UnsupportedComplexScriptWithFallbackCompletesAndRenders()
    {
        var collection = new FontCollection();
        Font font = collection.Add(TestFonts.OpenSansFile).CreateFont(30);
        FontFamily fallback = collection.Add(TestFonts.NotoSansSCThinFile);
        var options = new TextOptions(font) { FallbackFontFamilies = new[] { fallback } };

        FontRectangle advance = await RunWithTimeout(() => TextMeasurer.MeasureAdvance(Sinhala, options));
        await Assert.That(advance.Width).IsGreaterThan(0);

        int glyphs = await RunWithTimeout(() =>
        {
            var renderer = new GlyphRenderer();
            TextRenderer.RenderTextTo(renderer, "Quick " + Sinhala + " brown", options);
            return renderer.GlyphKeys.Count;
        });
        await Assert.That(glyphs).IsGreaterThan(0);
    }

    [Test]
    [Arguments(nameof(Kannada))]
    [Arguments(nameof(Khmer))]
    public async Task FallbackFontShapesLikeMainFont(string which)
    {
        string text = which == nameof(Kannada) ? Kannada : Khmer;
        string path = which == nameof(Kannada) ? TestFonts.NotoSansKannadaRegular : TestFonts.NotoSansKhmerRegular;

        var collection = new FontCollection();
        FontFamily script = collection.Add(path);
        FontFamily latin = collection.Add(TestFonts.OpenSansFile);

        var main = new GlyphRenderer();
        TextRenderer.RenderTextTo(main, text, new TextOptions(script.CreateFont(30)));

        var fallback = new GlyphRenderer();
        TextRenderer.RenderTextTo(fallback, text, new TextOptions(latin.CreateFont(30)) { FallbackFontFamilies = new[] { script } });

        await Assert.That(fallback.GlyphKeys.Count).IsEqualTo(main.GlyphKeys.Count);
        for (int i = 0; i < main.GlyphKeys.Count; i++)
        {
            await Assert.That(fallback.GlyphKeys[i].GlyphId).IsEqualTo(main.GlyphKeys[i].GlyphId);
        }
    }

    // In the fallback pass of each character, the font of the text decides which glyphs the text has and in what order.
    // A fallback font draws each glyph that the font lacks with its own glyphs for the same character, at the place where
    // the shaper of the font put that glyph. In each row the two fonts shape the text differently. The font alone gives
    // .notdef (0) for each character that it lacks, and the fallback font alone gives its own glyphs. Both are the glyph
    // IDs that HarfBuzz 15.0.0 gives. With the fallback font, P is a glyph of the font and F a glyph of the fallback
    // font. The last column is the layout: a fallback font that has every character of a grapheme cluster with a
    // missing glyph draws the grapheme cluster as it draws it alone, as a caller of HarfBuzz that takes a font for each
    // grapheme cluster shapes it. The comment of each row is about the pass of each character.
    [Test]

    // Hangul: the font puts a dotted circle after the tone mark that it lacks, and the fallback font puts another one.
    [Arguments("TextShaperHangulNotdef.ttf", "TextShaperHangul.ttf", "1100 302E", "2 0 8", "2 10 8", "2P 10F 8P", "2F 10F 8F")]

    // The font takes the syllable apart and moves the tone mark before it. The fallback font keeps the syllable, so the
    // tone mark that follows its trailing consonant gets a dotted circle.
    [Arguments("TextShaperHangulNotdef.ttf", "TextShaperHangul.ttf", "AC00 11C3 302E", "0 2 3 5", "10 2 3 5", "10F 2P 3P 5P", "10F 2F 3F 5F")]

    // Devanagari ka, virama, ra, i: the font has no pref, so ra is the base and the pre-base matra i goes before it. The
    // fallback font makes a pre-base form of virama and ra, so ka is the base and i goes first.
    [Arguments("SyllablesInvalid.ttf", "IndicReordering.ttf", "0915 094D 0930 093F", "0 19 0 6", "6 13 1", "1F 19P 6F 6P", "6F 13F 1F")]

    // Devanagari ra, virama, ka, i: alone, the fallback font makes a reph of ra and virama, moves it after the base and
    // gives i the form 585 that leaves room for it. The font draws ra and virama, so the fallback font makes no reph of
    // them, and gives i the form 561 that HarfBuzz gives before ka alone.
    [Arguments("SyllablesInvalid.ttf", "NotoSansDevanagari-Regular.ttf", "0930 094D 0915 093F", "6 19 0 0", "585 25 606", "6P 19P 561F 25F", "585F 25F 606F")]
    [Arguments("SyllablesInvalid.ttf", "NotoSansDevanagari-Regular.ttf", "0930 094D 0915", "6 19 0", "25 181", "6P 19P 25F", "25F 181F")]

    // A broken cluster: each font gives the sign its own dotted circle as a base, before or after the pre-base matra.
    [Arguments("IndicReordering.ttf", "SyllablesInvalid.ttf", "0946", "12 0", "91 12", "12P 12F", "91F 12F")]
    [Arguments("SyllablesInvalid.ttf", "IndicReordering.ttf", "093F", "0 91", "6 12", "6F 91P", "6F 12F")]

    // The dotted circle that breaks the vowel sequence a, short e is .notdef in a font without U+25CC.
    [Arguments("SyllablesNoCircle.ttf", "SyllablesInvalid.ttf", "0905 0946", "1 0 2", "1 91 12", "1P 91F 2P", "1F 91F 12F")]

    // tests/tools/generate_font_fallback_parts_fonts.py builds the next fonts and prints what HarfBuzz gives.
    // The fallback font has a ligature of f and i, g and h, and i and g. It forms only of characters that the font
    // lacks, so the font draws f, or h, and the fallback font i, or g, each once.
    [Arguments("FontFallbackParts.ttf", "FontFallbackPartsWhole.ttf", "0066 0069", "1 0", "12", "1P 4F", "1P 4F")]
    [Arguments("FontFallbackParts.ttf", "FontFallbackPartsWhole.ttf", "0067 0068", "0 2", "13", "2F 2P", "2F 2P")]
    [Arguments("FontFallbackParts.ttf", "FontFallbackPartsWhole.ttf", "0069 0067", "0 0", "14", "14F", "14F")]

    // The fallback font makes one glyph of the dotted circle and the sign U+0941 that the font lacks. It draws them
    // both, in place of the circle of the font.
    [Arguments("FontFallbackParts.ttf", "FontFallbackPartsWhole.ttf", "0941", "5 0", "15", "15F", "15F")]

    // Bengali ka, o and Khmer ka, U+17BE. Each font that has every part of the vowel sign splits it and moves the
    // first part before ka. A font that has the sign and lacks a part keeps it whole, as HarfBuzz does, and so does a
    // font that lacks the sign and a part. With a fallback font, the font of the text splits a sign that it lacks all
    // the same, so that the fallback font draws each part where the shaper put it. A fallback font that keeps the sign
    // whole draws it in the place of the last part, and the part that the font drew goes.
    [Arguments("FontFallbackParts.ttf", "FontFallbackPartsWhole.ttf", "0995 09CB", "3 0", "6 8", "3P 8F", "6F 8F")]
    [Arguments("FontFallbackParts.ttf", "FontFallbackPartsSplit.ttf", "0995 09CB", "3 0", "3 1 2", "4P 3P 2F", "3F 1F 2F")]
    [Arguments("FontFallbackPartsCircle.ttf", "FontFallbackPartsSplit.ttf", "0995 09CB", "1 0", "3 1 2", "3F 1P 2F", "3F 1F 2F")]
    [Arguments("FontFallbackParts.ttf", "FontFallbackPartsWhole.ttf", "1780 17BE", "0 0", "9 10", "9F 10F", "9F 10F")]
    [Arguments("FontFallbackParts.ttf", "FontFallbackPartsSplit.ttf", "1780 17BE", "0 0", "7 5 6", "7F 5F 6F", "7F 5F 6F")]

    // The font has the first part of U+17BE and lacks the sign. The second part has the code point of the sign, U+17BE.
    // A fallback font that keeps the sign whole draws it in the place of that part, and the first part goes, as it is in
    // the glyph of the sign. A fallback font that splits the sign draws only the second part.
    [Arguments("FontFallbackPartsPre.ttf", "FontFallbackPartsWhole.ttf", "1780 17BE", "1 0", "9 10", "1P 10F", "9F 10F")]
    [Arguments("FontFallbackPartsPre.ttf", "FontFallbackPartsSplit.ttf", "1780 17BE", "1 0", "7 5 6", "2P 1P 6F", "7F 5F 6F")]

    // A lone o: the font gives it a dotted circle. The fallback font, which has no circle, keeps o whole and draws it
    // after the circle of the font.
    [Arguments("FontFallbackPartsCircle.ttf", "FontFallbackPartsNoCircle.ttf", "09CB", "2 0", "2", "2P 2F", "2F")]
    public async Task FallbackFontDrawsEachGlyphThatTheFontLacksOnceWhereTheFontPutsIt(
        string font,
        string fallback,
        string codePoints,
        string fontAlone,
        string fallbackAlone,
        string expected,
        string layout)
    {
        string text = string.Concat(codePoints.Split(' ').Select(c => char.ConvertFromUtf32(Convert.ToInt32(c, 16))));

        await Assert.That(Glyphs(text, font)).IsEqualTo(fontAlone);
        await Assert.That(Glyphs(text, fallback)).IsEqualTo(fallbackAlone);
        await Assert.That(CharacterPassGlyphs(text, font, fallback)).IsEqualTo(expected);
        await Assert.That(Glyphs(text, font, fallback)).IsEqualTo(layout);
    }

    // A fallback font that keeps a vowel sign whole draws it after ka, where it draws it alone, and not over ka. Every
    // glyph of the fonts is 600 units wide.
    [Test]
    [Arguments("0995 09CB")]
    [Arguments("1780 17BE")]
    public async Task FallbackFontDrawsAWholeCharacterWithItsAdvance(string codePoints)
    {
        string text = string.Concat(codePoints.Split(' ').Select(c => char.ConvertFromUtf32(Convert.ToInt32(c, 16))));

        await Assert.That(PenPositions(text, "FontFallbackParts.ttf", "FontFallbackPartsWhole.ttf"))
            .IsEqualTo(PenPositions(text, "FontFallbackPartsWhole.ttf"));
    }

    // tests/tools/generate_font_fallback_cluster_reference.py builds the fonts. The font of the text has the circumflex
    // and the acute and lacks y and z. The first fallback font has y and the acute, and the second has y, the circumflex
    // and z.
    [Test]

    // The first fallback font has y and lacks the circumflex. The second has both, so it draws the grapheme cluster.
    [Arguments("0079 0302", "1S 2S")]

    // No font has both z and the acute. Each character then takes the first font that has it.
    [Arguments("007A 0301", "3S 3P")]
    public async Task GraphemeClusterTakesTheFirstFontThatDrawsItWholeOrElseAFontForEachCharacter(string codePoints, string expected)
    {
        string text = string.Concat(codePoints.Split(' ').Select(c => char.ConvertFromUtf32(Convert.ToInt32(c, 16))));

        await Assert.That(Glyphs(text, "FontFallbackCluster.ttf", "FontFallbackClusterFallback.ttf", "FontFallbackClusterSecond.ttf"))
            .IsEqualTo(expected);
    }

    // Gives the place of each glyph of the text, in font units from the first.
    private static string PenPositions(string text, string font, string? fallback = null)
    {
        FontCollection collection = new();
        FontFamily family = collection.Add(TestFonts.GetPath(font));
        TextOptions options = new(family.CreateFont(72 * family.CreateFont(1).FontMetrics.UnitsPerEm));
        if (fallback is not null)
        {
            options.FallbackFontFamilies = [collection.Add(TestFonts.GetPath(fallback))];
        }

        IReadOnlyList<GlyphLayout> layout = TextLayout.GenerateLayout(text.AsSpan(), options);
        return string.Join(' ', layout.Select(g => MathF.Round(g.PenLocation.X - layout[0].PenLocation.X)));
    }

    // Gives the glyph ID of each glyph that the fallback pass of each character gives the text, and the font that draws it.
    private static string CharacterPassGlyphs(string text, string font, string fallback)
    {
        FontCollection collection = new();
        Font primary = collection.Add(TestFonts.GetPath(font)).CreateFont(12);
        Font secondary = collection.Add(TestFonts.GetPath(fallback)).CreateFont(12);
        return string.Join(' ', CharacterFallback.Shape(text, primary, secondary).Select(g =>
            g.GlyphId + (g.FontMetrics.Description.FontFamilyInvariantCulture == primary.Family.Name ? "P" : "F")));
    }

    // Gives the glyph ID of each glyph of the text, and, with fallback fonts, the font that draws it: P for the font of
    // the text, F for the first fallback font and S for the second.
    private static string Glyphs(string text, string font, params string[] fallbacks)
    {
        FontCollection collection = new();
        FontFamily family = collection.Add(TestFonts.GetPath(font));
        TextOptions options = new(family.CreateFont(12))
        {
            FallbackFontFamilies = [.. fallbacks.Select(f => collection.Add(TestFonts.GetPath(f)))],
        };

        List<string> families = [family.Name, .. options.FallbackFontFamilies.Select(f => f.Name)];
        return string.Join(' ', TextLayout.GenerateLayout(text.AsSpan(), options).Select(g =>
        {
            GlyphMetrics metrics = g.Glyph.GlyphMetrics;
            string drawnBy = fallbacks.Length == 0 ? string.Empty
                : "PFS"[families.IndexOf(metrics.FontMetrics.Description.FontFamilyInvariantCulture)].ToString();
            return metrics.GlyphId + drawnBy;
        }));
    }
}
