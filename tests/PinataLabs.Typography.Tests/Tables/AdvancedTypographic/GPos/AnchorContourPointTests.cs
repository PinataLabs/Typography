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
/// An anchor of format 2 names a contour point of its glyph as well as a design x and y. HarfBuzz 15.0.0 with its hb-ot
/// font functions has no contour points, so it uses the design x and y with or without a ppem (issue #353).
/// GposAnchorContourPoint.ttf puts each contour point at another place than the design x and y, in mark-to-base attachment,
/// in a mark that ccmp substitutes, and in cursive attachment. tests/tools/generate_gpos_anchor_contour_point_reference.py
/// writes the font and the reference.
/// </summary>
public class AnchorContourPointTests
{
    private static readonly Reference Value = JsonSerializer.Deserialize<Reference>(
        File.ReadAllText(TestFonts.GetPath("GposAnchorContourPoint.harfbuzz.json")),
        new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!;

    [Test]
    [Arguments(HintingMode.None)]
    [Arguments(HintingMode.Standard)]
    public async Task AnchorsPositionAsHarfBuzzPositionsThem(HintingMode hintingMode)
    {
        FontFamily family = new FontCollection().Add(TestFonts.GetPath("GposAnchorContourPoint.ttf"));

        // The layout scales font units by size / (72 * UnitsPerEm), so at this size it keeps them unscaled.
        Font font = family.CreateFont(72 * family.CreateFont(1).FontMetrics.UnitsPerEm);
        TextOptions options = new(font) { HintingMode = hintingMode };
        List<string> different = [];
        foreach (Row row in Value.Rows)
        {
            string expected = string.Join(' ', row.Glyphs.Select(g => $"{g[0]}@{g[1]},{g[2]}+{g[3]}"));
            string actual = Shape(row.Text, options);
            if (expected != actual)
            {
                different.Add($"[{row.Text}] expected [{expected}] actual [{actual}]");
            }
        }

        await Assert.That(Value.Rows).IsNotEmpty();
        await Assert.That(different).IsEmpty();
    }

    private static string Shape(string text, TextOptions options)
    {
        IReadOnlyList<GlyphLayout> layout = TextLayout.GenerateLayout(text.AsSpan(), options);
        return string.Join(' ', layout.Select(g =>
        {
            GlyphMetrics metrics = g.Glyph.GlyphMetrics;
            int x = (int)MathF.Round(g.PenLocation.X - layout[0].PenLocation.X + metrics.Offset.X);
            return $"{metrics.GlyphId}@{x},{(int)MathF.Round(metrics.Offset.Y)}+{(int)MathF.Round(g.AdvanceX)}";
        }));
    }

    private sealed class Reference
    {
        public Row[] Rows { get; set; } = [];
    }

    private sealed class Row
    {
        public string Text { get; set; } = string.Empty;

        public int[][] Glyphs { get; set; } = [];
    }
}
