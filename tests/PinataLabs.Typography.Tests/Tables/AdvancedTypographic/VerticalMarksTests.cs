// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;

namespace PinataLabs.Typography.Tests.Tables.AdvancedTypographic;

/// <summary>
/// VerticalMarks.ttf attaches marks to a base, to a ligature and to a mark with GPOS. In vertical text, HarfBuzz places
/// a mark from the base along the line, past the advance height of the base (issue #217), and puts half the advance
/// width of a glyph on the middle of the column (issue #222). VerticalMarksCff.otf has the same glyphs as CFF outlines
/// and a VORG table, from which HarfBuzz takes the vertical origin of each glyph along the line (issue #223).
/// </summary>
public class VerticalMarksTests
{
    private static readonly JsonSerializerOptions Options = new() { PropertyNameCaseInsensitive = true };

    // Each row is a case, a text, the direction, and the glyph ID, x and y of each glyph. A "ttb" row gives the
    // horizontal origin of each glyph from the middle of the column at its top, with y up. It holds for vertical mixed
    // text too, in which the ideographs and the marks of their clusters are upright. A "btt" row is a right-to-left
    // text, which the layout puts from the bottom of the column to its top (issue #224). The layout gives a mark of
    // such a text before its base, so the glyphs of the row are compared in any order. Vertical mixed text turns Hebrew.
    [Test]
    [Arguments("VerticalMarks.ttf")]
    [Arguments("VerticalMarksCff.otf")]
    public async Task LayoutPlacesTheMarksThatHarfBuzzPlaces(string fontFile)
    {
        bool cff = fontFile == "VerticalMarksCff.otf";
        FontFamily family = new FontCollection().Add(cff ? TestFonts.VerticalMarksCffFile : TestFonts.VerticalMarksFile);
        JsonElement[][] rows = JsonSerializer.Deserialize<Reference>(
            File.ReadAllText(cff ? TestFonts.VerticalMarksCffHarfBuzzReference : TestFonts.VerticalMarksHarfBuzzReference),
            Options)!.Rows;

        // The layout scales font units by size / (72 * UnitsPerEm), so at this size it keeps them unscaled.
        Font font = family.CreateFont(72 * 2000);
        List<string> different = [];
        foreach (JsonElement[] row in rows)
        {
            string text = row[1].GetString()!;
            string direction = row[2].GetString()!;
            bool vertical = direction != "ltr";
            LayoutMode[] modes = direction switch
            {
                "ltr" => [LayoutMode.HorizontalTopBottom],
                "ttb" => [LayoutMode.VerticalLeftRight, LayoutMode.VerticalMixedLeftRight],
                _ => [LayoutMode.VerticalLeftRight],
            };
            foreach (LayoutMode mode in modes)
            {
                IReadOnlyList<GlyphLayout> layout = TextLayout.GenerateLayout(text.AsSpan(), new TextOptions(font) { LayoutMode = mode });
                string actual = vertical ? GlyphPlaces.DescribeColumn(layout) : GlyphPlaces.Describe(layout);
                string expected = GlyphPlaces.Describe(row[3]);
                if (direction == "btt")
                {
                    expected = SortGlyphs(expected);
                    actual = SortGlyphs(actual);
                }

                if (expected != actual)
                {
                    different.Add($"{row[0].GetString()} {mode} expected [{expected}] actual [{actual}]");
                }
            }
        }

        await Assert.That(different).IsEmpty();
    }

    private static string SortGlyphs(string glyphs) => string.Join(' ', glyphs.Split(' ').Order(StringComparer.Ordinal));

    private sealed class Reference
    {
        public JsonElement[][] Rows { get; set; } = [];
    }
}
