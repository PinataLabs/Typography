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
/// a mark from the base along the line, past the advance height of the base (issue #217).
/// </summary>
public class VerticalMarksTests
{
    private static readonly JsonSerializerOptions Options = new() { PropertyNameCaseInsensitive = true };

    private static readonly JsonElement[][] Rows = JsonSerializer.Deserialize<Reference>(
        File.ReadAllText(TestFonts.VerticalMarksHarfBuzzReference),
        Options)!.Rows;

    // Each row is a case, a text, the direction, and the glyph ID, x and y of each glyph. A "ttb" row gives the offset
    // of each glyph from its vertical origin, and holds for vertical mixed text too, in which the ideographs and the
    // marks of their clusters are upright.
    [Test]
    public async Task LayoutPlacesTheMarksThatHarfBuzzPlaces()
    {
        FontFamily family = new FontCollection().Add(TestFonts.VerticalMarksFile);

        // The layout scales font units by size / (72 * UnitsPerEm), so at this size it keeps them unscaled.
        Font font = family.CreateFont(72 * 2000);
        List<string> different = [];
        foreach (JsonElement[] row in Rows)
        {
            string text = row[1].GetString()!;
            bool vertical = row[2].GetString() == "ttb";
            LayoutMode[] modes = vertical
                ? [LayoutMode.VerticalLeftRight, LayoutMode.VerticalMixedLeftRight]
                : [LayoutMode.HorizontalTopBottom];
            foreach (LayoutMode mode in modes)
            {
                IReadOnlyList<GlyphLayout> layout = TextLayout.GenerateLayout(text.AsSpan(), new TextOptions(font) { LayoutMode = mode });
                string actual = vertical
                    ? GlyphPlaces.Describe(layout.Select(g => ((int)g.Glyph.GlyphMetrics.GlyphId, (int)MathF.Round(g.Glyph.GlyphMetrics.Offset.X), (int)MathF.Round(g.Glyph.GlyphMetrics.Offset.Y))))
                    : GlyphPlaces.Describe(layout);
                if (GlyphPlaces.Describe(row[3]) != actual)
                {
                    different.Add($"{row[0].GetString()} {mode} expected [{GlyphPlaces.Describe(row[3])}] actual [{actual}]");
                }
            }
        }

        await Assert.That(different).IsEmpty();
    }

    private sealed class Reference
    {
        public JsonElement[][] Rows { get; set; } = [];
    }
}
