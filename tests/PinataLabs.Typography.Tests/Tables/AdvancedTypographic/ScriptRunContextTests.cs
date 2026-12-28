// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using PinataLabs.Typography.Tables.AdvancedTypographic;
using PinataLabs.Typography.Unicode;

namespace PinataLabs.Typography.Tests.Tables.AdvancedTypographic;

/// <summary>
/// ScriptRunContext.ttf has GSUB and GPOS lookups that apply only when a glyph of another script, of the other direction
/// or of the other orientation is next to the glyph they change: a context, a ligature, a pair, a mark and its base, and
/// a cursive join. A caller of HarfBuzz shapes each run of one script, one direction and one orientation in a buffer of
/// its own, so none of them applies across the boundary of two runs (issues #194 and #202). In one buffer, each of them
/// applies. The nested lookups of a context lookup apply at the glyphs that its
/// input matched, and not past a ligature that an earlier one formed (issue #203). Han, Hiragana and Katakana are one
/// run of the script Han in Japanese text: text of the Japanese language, or a paragraph with kana in text of no
/// language (issue #204).
/// </summary>
public class ScriptRunContextTests
{
    private const string ScriptRuns = "";

    private const string BidiRuns = "bidi";

    private const string OrientationRuns = "orientation";

    private const string ParagraphRuns = "paragraphs";

    private static readonly JsonSerializerOptions Options = new() { PropertyNameCaseInsensitive = true };

    private static readonly Dictionary<string, ScriptClass> Scripts = new()
    {
        ["Latn"] = ScriptClass.Latin,
        ["Hani"] = ScriptClass.Han,
        ["Kana"] = ScriptClass.Katakana,
        ["Hebr"] = ScriptClass.Hebrew,
    };

    // The OpenType languages of the rows that split text of a language into script runs.
    private static readonly Dictionary<string, Tag> Languages = new()
    {
        ["JAN"] = Tag.Parse("JAN "),
        ["ZHS"] = Tag.Parse("ZHS "),
    };

    // The BCP 47 language that a caller of TextItemizer gives for each kind of row of text of no language or of a language.
    private static readonly Dictionary<string, string?> ItemizerLanguages = new()
    {
        [ScriptRuns] = null,
        [ParagraphRuns] = null,
        ["JAN"] = "ja",
        ["ZHS"] = "zh-Hans",
    };

    private static readonly JsonElement[][] Rows = JsonSerializer.Deserialize<Reference>(
        File.ReadAllText(TestFonts.ScriptRunContextHarfBuzzReference),
        Options)!.Rows;

    // Each row is a case, a text, how the text is split, and the glyph ID, x and y of each glyph. TextShaper.Shape
    // splits a text without a script into script runs, and does not split a text with one. It does not split a text
    // by direction or by orientation.
    [Test]
    public async Task ShaperGivesTheGlyphsAndPlacesThatHarfBuzzGives()
    {
        Font font = new FontCollection().Add(TestFonts.ScriptRunContextFile).CreateFont(12);
        List<string> different = [];
        foreach (JsonElement[] row in Rows.Where(row => row[2].GetString() is ScriptRuns or ParagraphRuns
            || Scripts.ContainsKey(row[2].GetString()!)
            || Languages.ContainsKey(row[2].GetString()!)))
        {
            string text = row[1].GetString()!;
            string script = row[2].GetString()!;
            ShapingOptions options = new()
            {
                Script = Scripts.TryGetValue(script, out ScriptClass value) ? value : null,
                Language = Languages.TryGetValue(script, out Tag language) ? language : null,
            };
            string actual;
            try
            {
                actual = GlyphPlaces.Describe(Places(TextShaper.Shape(font, text, options)));
            }
            catch (Exception exception)
            {
                actual = exception.GetType().Name;
            }

            if (GlyphPlaces.Describe(row[3]) != actual)
            {
                different.Add($"{row[0].GetString()} {(script == ScriptRuns ? "runs" : script)} expected [{GlyphPlaces.Describe(row[3])}] actual [{actual}]");
            }
        }

        await Assert.That(different).IsEmpty();
    }

    // The layout splits the text into runs of one script and one direction.
    [Test]
    public async Task LayoutGivesTheGlyphsAndPlacesThatHarfBuzzGivesTheRuns()
    {
        // The layout scales font units by size / (72 * UnitsPerEm), so at this size it keeps them unscaled.
        Font font = new FontCollection().Add(TestFonts.ScriptRunContextFile).CreateFont(72 * 1000);
        List<string> different = [];
        foreach (JsonElement[] row in Rows.Where(row => row[2].GetString() is ScriptRuns or BidiRuns || Languages.ContainsKey(row[2].GetString()!)))
        {
            string text = row[1].GetString()!;
            string actual;
            try
            {
                TextOptions options = new(font) { Language = Languages.TryGetValue(row[2].GetString()!, out Tag language) ? language : null };
                IReadOnlyList<GlyphLayout> layout = TextLayout.GenerateLayout(text.AsSpan(), options);
                actual = GlyphPlaces.Describe(layout);
            }
            catch (Exception exception)
            {
                actual = exception.GetType().Name;
            }

            if (GlyphPlaces.Describe(row[3]) != actual)
            {
                different.Add($"{row[0].GetString()} {row[2].GetString()} expected [{GlyphPlaces.Describe(row[3])}] actual [{actual}]");
            }
        }

        await Assert.That(different).IsEmpty();
    }

    // A paragraph separator breaks the line and the layout draws no glyph for it, so the rows of text of several
    // paragraphs give the glyph IDs of the other characters. Each character of these texts has one glyph.
    [Test]
    public async Task LayoutGivesTheGlyphsThatHarfBuzzGivesTheRunsOfParagraphs()
    {
        Font font = new FontCollection().Add(TestFonts.ScriptRunContextFile).CreateFont(12);
        List<string> different = [];
        foreach (JsonElement[] row in Rows.Where(row => row[2].GetString() == ParagraphRuns))
        {
            string text = row[1].GetString()!;
            string expected = string.Join(' ', row[3].EnumerateArray().Where((_, i) => text[i] != '\u2029').Select(g => g[0].GetInt32()));
            string actual = string.Join(' ', TextLayout.GenerateLayout(text.AsSpan(), new TextOptions(font)).Select(g => g.Glyph.GlyphMetrics.GlyphId));
            if (expected != actual)
            {
                different.Add($"{row[0].GetString()} expected [{expected}] actual [{actual}]");
            }
        }

        await Assert.That(different).IsEmpty();
    }

    // In vertical mixed text the layout splits the text into runs of one orientation too. The rows give the glyph IDs.
    [Test]
    public async Task VerticalLayoutGivesTheGlyphsThatHarfBuzzGivesTheRuns()
    {
        Font font = new FontCollection().Add(TestFonts.ScriptRunContextFile).CreateFont(12);
        List<string> different = [];
        foreach (JsonElement[] row in Rows.Where(row => row[2].GetString() == OrientationRuns))
        {
            string text = row[1].GetString()!;
            TextOptions options = new(font) { LayoutMode = LayoutMode.VerticalMixedLeftRight };
            string expected = string.Join(' ', row[3].EnumerateArray().Select(g => g[0].GetInt32()));
            string actual = string.Join(' ', TextLayout.GenerateLayout(text.AsSpan(), options).Select(g => g.Glyph.GlyphMetrics.GlyphId));
            if (expected != actual)
            {
                different.Add($"{row[0].GetString()} expected [{expected}] actual [{actual}]");
            }
        }

        await Assert.That(different).IsEmpty();
    }

    // Issue #248. TextItemizer splits each paragraph of a row into the Han and kana runs that the shaper splits it into,
    // with the script that the shaper gives each run. TextItemizer itemizes each paragraph on its own, so the shaper is
    // given each paragraph on its own too.
    [Test]
    public async Task TextItemizerGivesTheHanAndKanaRunsThatTheShaperGives()
    {
        Font font = new FontCollection().Add(TestFonts.ScriptRunContextFile).CreateFont(12);
        List<string> different = [];
        int compared = 0;
        foreach (JsonElement[] row in Rows.Where(row => ItemizerLanguages.ContainsKey(row[2].GetString()!) && row[1].GetString()!.Any(IsHanOrKana)))
        {
            string text = row[1].GetString()!;
            string kind = row[2].GetString()!;
            foreach (BidiParagraph paragraph in BidiParagraph.ResolveAll(text, BidiParagraphDirection.LeftToRight))
            {
                string expected = DescribeRuns(ShaperScriptRuns(font, text.Substring(paragraph.Start, paragraph.Length), paragraph.Start, kind));
                string actual = DescribeRuns(TextItemizer.Itemize(paragraph, paragraph.Start, paragraph.Length, ItemizerLanguages[kind])
                    .Select(run => (run.Start, run.Length, run.Script)));
                if (expected != actual)
                {
                    different.Add($"{row[0].GetString()} {kind} expected [{expected}] actual [{actual}]");
                }

                compared++;
            }
        }

        await Assert.That(compared).IsGreaterThanOrEqualTo(12);
        await Assert.That(different).IsEmpty();
    }

    // Issue #248. A caller that itemizes text with TextItemizer and shapes each run with the script of the run gets the
    // kern pair of U+6F22 and U+3042 in Japanese text and in text of no language, and not in Chinese text, as HarfBuzz
    // gives the runs of the shaper.
    [Test]
    [Arguments("HanBeforeKana", ScriptRuns)]
    [Arguments("HanBeforeKana", "JAN")]
    [Arguments("HanBeforeKana", "ZHS")]
    [Arguments("KanaBeforeHan", ScriptRuns)]
    [Arguments("KanaBeforeHan", "JAN")]
    [Arguments("KanaBeforeHan", "ZHS")]
    public async Task ShapingTheRunsOfTextItemizerGivesThePlacesThatHarfBuzzGives(string name, string kind)
    {
        Font font = new FontCollection().Add(TestFonts.ScriptRunContextFile).CreateFont(12);
        JsonElement[] row = Rows.Single(row => row[0].GetString() == name && row[2].GetString() == kind);
        string text = row[1].GetString()!;
        Tag? language = Languages.TryGetValue(kind, out Tag tag) ? tag : null;

        List<(int Id, int X, int Y)> places = [];
        int pen = 0;
        foreach (ItemizedRun run in TextItemizer.Itemize(text, BidiParagraphDirection.Auto, ItemizerLanguages[kind]))
        {
            ShapingOptions options = new() { Script = run.Script, Language = language };
            foreach (ShapedGlyph glyph in TextShaper.Shape(font, text.AsSpan(run.Start, run.Length), options))
            {
                places.Add((glyph.GlyphId, pen + glyph.XOffset, glyph.YOffset));
                pen += glyph.XAdvance;
            }
        }

        await Assert.That(GlyphPlaces.Describe(places)).IsEqualTo(GlyphPlaces.Describe(row[3]));
    }

    private static bool IsHanOrKana(char c) => c is (>= '\u3040' and <= '\u30FF') or (>= '\u4E00' and <= '\u9FFF');

    // The script runs that ShapingRunEnumerator.GetScriptRunEnd splits a text into, as the shaper splits it. Each
    // character of the rows is one UTF-16 code unit and one glyph.
    private static IEnumerable<(int Start, int Length, ScriptClass Script)> ShaperScriptRuns(Font font, string text, int offset, string kind)
    {
        TextOptions options = new(font) { Language = Languages.TryGetValue(kind, out Tag language) ? language : null };
        GlyphSubstitutionCollection collection = new(new ShapingContext(options));
        TextRun textRun = new() { Start = 0, End = text.Length, Font = font };
        for (int i = 0; i < text.Length; i++)
        {
            collection.AddGlyph(1, new CodePoint(text[i]), TextDirection.LeftToRight, textRun, i, i, i);
        }

        for (int start = 0; start < collection.Count;)
        {
            int end = ShapingRunEnumerator.GetScriptRunEnd(collection, start, out ScriptClass script);
            yield return (offset + start, end - start, script);
            start = end;
        }
    }

    private static string DescribeRuns(IEnumerable<(int Start, int Length, ScriptClass Script)> runs)
        => string.Join(' ', runs.OrderBy(run => run.Start).Select(run => $"{run.Start}+{run.Length} {run.Script}"));

    // The place of each glyph: the sum of the advances before it, and its offset.
    private static IEnumerable<(int Id, int X, int Y)> Places(ShapedGlyph[] glyphs)
    {
        int pen = 0;
        foreach (ShapedGlyph glyph in glyphs)
        {
            yield return (glyph.GlyphId, pen + glyph.XOffset, glyph.YOffset);
            pen += glyph.XAdvance;
        }
    }

    private sealed class Reference
    {
        public JsonElement[][] Rows { get; set; } = [];
    }
}
