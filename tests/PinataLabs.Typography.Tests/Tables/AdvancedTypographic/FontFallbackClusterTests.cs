// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Threading.Tasks;
using PinataLabs.Typography.Unicode;

namespace PinataLabs.Typography.Tests.Tables.AdvancedTypographic;

/// <summary>
/// A caller of HarfBuzz that takes a font for each grapheme cluster shapes a grapheme cluster in a buffer of the first
/// font that has each of its characters (issue #216). FontFallbackCluster.ttf, the font of the text, has a character of
/// each grapheme cluster of the rows and lacks another, and FontFallbackClusterFallback.ttf has them all, with a
/// lookup that applies only when it draws the whole grapheme cluster: an emoji ZWJ ligature, a Devanagari half form
/// and a mark-to-base attachment. No character has the same glyph ID in the two fonts.
/// </summary>
public class FontFallbackClusterTests
{
    private static readonly JsonSerializerOptions Options = new() { PropertyNameCaseInsensitive = true };

    private static readonly JsonElement[][] Rows = JsonSerializer.Deserialize<Reference>(
        File.ReadAllText(TestFonts.FontFallbackClusterHarfBuzzReference),
        Options)!.Rows;

    // Each row is a case, a text, the number of grapheme clusters that the reference split the text into, and the glyph
    // ID, x and y of each glyph.
    [Test]
    public async Task LayoutGivesTheGlyphsAndPlacesThatHarfBuzzGivesAFontForEachGraphemeCluster()
    {
        FontCollection collection = new();
        FontFamily primary = collection.Add(TestFonts.FontFallbackClusterFile);
        FontFamily fallback = collection.Add(TestFonts.FontFallbackClusterFallbackFile);

        // The layout scales font units by size / (72 * UnitsPerEm), so at this size it keeps them unscaled.
        TextOptions options = new(primary.CreateFont(72 * 1000)) { FallbackFontFamilies = [fallback] };
        List<string> different = [];
        foreach (JsonElement[] row in Rows)
        {
            string text = row[1].GetString()!;
            int graphemes = text.AsSpan().GetGraphemeCount();
            if (graphemes != row[2].GetInt32())
            {
                different.Add($"{row[0].GetString()} has {graphemes} grapheme clusters, expected {row[2].GetInt32()}");
            }

            string actual = GlyphPlaces.Describe(TextLayout.GenerateLayout(text.AsSpan(), options));
            if (GlyphPlaces.Describe(row[3]) != actual)
            {
                different.Add($"{row[0].GetString()} expected [{GlyphPlaces.Describe(row[3])}] actual [{actual}]");
            }
        }

        await Assert.That(different).IsEmpty();
    }

    private sealed class Reference
    {
        public JsonElement[][] Rows { get; set; } = [];
    }
}
