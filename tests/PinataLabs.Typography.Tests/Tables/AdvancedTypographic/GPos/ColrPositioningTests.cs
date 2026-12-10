// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;

namespace PinataLabs.Typography.Tests.Tables.AdvancedTypographic.GPos;

/// <summary>
/// GPOS kerns and attaches marks to the glyphs of a font whose COLR version 0 table gives them color layers, and each
/// layer goes where HarfBuzz puts its glyph. tests/tools/generate_colr_positioning_reference.py writes the font and the
/// glyphs that HarfBuzz gives, and says what each text tests.
/// </summary>
public class ColrPositioningTests
{
    private static readonly JsonSerializerOptions Options = new() { PropertyNameCaseInsensitive = true };

    private static readonly Reference HarfBuzz = JsonSerializer.Deserialize<Reference>(
        File.ReadAllText(TestFonts.GetPath("ColrPositioning.harfbuzz.json")),
        Options)!;

    // Each row is a text, the direction, and the glyph ID and place of each glyph, in font units. A color glyph gives each
    // of its layers. A "ttb" row gives the horizontal origin of each glyph from the middle of the column at its top, with
    // y up, and holds for vertical text, in which the glyphs are upright.
    [Test]
    public async Task LayersAreWhereHarfBuzzPutsTheirGlyph()
    {
        FontFamily family = new FontCollection().Add(TestFonts.GetPath("ColrPositioning.ttf"));

        // The layout scales font units by size / (72 * UnitsPerEm), so at this size it keeps them unscaled.
        Font font = family.CreateFont(72 * family.CreateFont(1).FontMetrics.UnitsPerEm);
        List<string> different = [];
        foreach (JsonElement[] row in HarfBuzz.Rows)
        {
            string text = row[0].GetString()!;
            string direction = row[1].GetString()!;
            string expected = string.Join(' ', row[2].EnumerateArray().SelectMany(g =>
                (HarfBuzz.Layers.TryGetValue(g[0].GetInt32().ToString(), out int[]? layers) ? layers : [g[0].GetInt32()])
                    .Select(id => $"{id}@{g[1]},{g[2]}")));
            string actual = direction == "ttb"
                ? GlyphPlaces.DescribeColumn(TextLayout.GenerateLayout(text.AsSpan(), new TextOptions(font) { LayoutMode = LayoutMode.VerticalLeftRight }))
                : string.Join(' ', GposVariationReference.Shape(font, text).Select(g => $"{g.Id}@{g.X},{g.Y}"));
            if (actual != expected)
            {
                different.Add($"[{GposVariationReference.CodePoints(text)}] {direction} expected [{expected}] actual [{actual}]");
            }
        }

        await Assert.That(different).IsEmpty();
    }

    private sealed class Reference
    {
        public Dictionary<string, int[]> Layers { get; set; } = [];

        public JsonElement[][] Rows { get; set; } = [];
    }
}
