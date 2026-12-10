// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using PinataLabs.Typography.Tests.Tables.AdvancedTypographic.GPos;

namespace PinataLabs.Typography.Tests.Tables.General.CMap;

/// <summary>
/// HarfBuzz reads one subtable of the cmap table, the first of an order of platform and encoding that does not depend
/// on the order of the records in the font. A format 13 subtable at (3,10) or (0,6) is read before a subtable of format
/// 4 at (3,1). A character that subtable lacks is .notdef, except that a (3,0) symbol subtable looks a code point of
/// U+0000 to U+00FF up again at U+F000 plus the code point. tests/tools/generate_cmap_subtable_order_reference.py
/// writes the fonts and the glyphs that HarfBuzz gives, and says what each font has.
/// </summary>
public class CMapSubTableOrderTests
{
    private static readonly JsonSerializerOptions Options = new() { PropertyNameCaseInsensitive = true };

    private static readonly Reference HarfBuzz = JsonSerializer.Deserialize<Reference>(
        File.ReadAllText(TestFonts.GetPath("CMapSubTableOrder.harfbuzz.json")),
        Options)!;

    // Each row is a font, a text and the glyph ID and place of each glyph, in font units.
    [Test]
    public async Task GlyphsAreThoseOfTheSubtableHarfBuzzReads()
    {
        Dictionary<string, Font> fonts = [];
        List<string> different = [];
        foreach (JsonElement[] row in HarfBuzz.Rows)
        {
            string fontName = row[0].GetString()!;
            if (!fonts.TryGetValue(fontName, out Font? font))
            {
                FontFamily family = new FontCollection().Add(TestFonts.GetPath(fontName));

                // The layout scales font units by size / (72 * UnitsPerEm), so at this size it keeps them unscaled.
                font = family.CreateFont(72 * family.CreateFont(1).FontMetrics.UnitsPerEm);
                fonts.Add(fontName, font);
            }

            string text = row[1].GetString()!;
            string expected = string.Join(' ', row[2].EnumerateArray().Select(g => $"{g[0]}@{g[1]},{g[2]}"));
            string actual = string.Join(' ', GposVariationReference.Shape(font, text).Select(g => $"{g.Id}@{g.X},{g.Y}"));
            if (actual != expected)
            {
                different.Add($"{fontName} [{text}] expected [{expected}] actual [{actual}]");
            }
        }

        await Assert.That(different).IsEmpty();
    }

    private sealed class Reference
    {
        public JsonElement[][] Rows { get; set; } = [];
    }
}
