// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using PinataLabs.Typography.Unicode;

namespace PinataLabs.Typography.Tests.Tables.AdvancedTypographic;

/// <summary>
/// A caller of HarfBuzz that takes a font for each grapheme cluster shapes a grapheme cluster in a buffer of the first
/// font that has each of its characters (issue #216). FontFallbackCluster.ttf, the font of the text, has a character of
/// each grapheme cluster of the rows and lacks another, and FontFallbackClusterFallback.ttf has them all, with a
/// lookup that applies only when it draws the whole grapheme cluster: an emoji ZWJ ligature, a Devanagari half form
/// and a mark-to-base attachment. No character has the same glyph ID in the two fonts. FontFallbackClusterLigature.ttf
/// ligates a and b past marks and lacks the acute (issue #225). In vertical mixed text, a mark of the font of the text
/// takes the upright orientation of its grapheme cluster, whose base a fallback font draws (issue #228).
/// </summary>
public class FontFallbackClusterTests
{
    private static readonly JsonSerializerOptions Options = new() { PropertyNameCaseInsensitive = true };

    private static readonly JsonElement[][] Rows = JsonSerializer.Deserialize<Reference>(
        File.ReadAllText(TestFonts.FontFallbackClusterHarfBuzzReference),
        Options)!.Rows;

    // The layout keeps a ligature of the font of the text that joins a grapheme cluster with a missing glyph to one that
    // the font draws whole, and puts the acute of the fallback font on the component of the ligature that it follows. A
    // caller of HarfBuzz shapes each font run alone, so it breaks the ligature. The rows hold what HarfBuzz gives.
    private static readonly Dictionary<string, string> KeptLigatures = new()
    {
        ["LigatureOverMissingMark"] = "5@0,0 10@150,62",
        ["LigatureOverMissingMarkOfWholeFallback"] = "5@0,0 6@150,62",
        ["LigatureBeforeZwnj"] = "5@0,0 7@600,0 6@450,62",
    };

    // Each row is a case, a text, the number of grapheme clusters that the reference split the text into, the glyph ID,
    // x and y of each glyph, the font of the text and the fallback fonts, and the direction. A "ttb" row is vertical mixed
    // text.
    [Test]
    public async Task LayoutGivesTheGlyphsAndPlacesThatHarfBuzzGivesAFontForEachGraphemeCluster()
    {
        List<string> different = [];
        foreach (JsonElement[] row in Rows)
        {
            FontCollection collection = new();
            FontFamily[] fonts = [.. row[4].EnumerateArray().Select(f => collection.Add(TestFonts.GetPath(f.GetString()!)))];

            // The layout scales font units by size / (72 * UnitsPerEm), so at this size it keeps them unscaled.
            bool vertical = row[5].GetString() == "ttb";
            TextOptions options = new(fonts[0].CreateFont(72 * 1000))
            {
                FallbackFontFamilies = fonts[1..],
                LayoutMode = vertical ? LayoutMode.VerticalMixedLeftRight : LayoutMode.HorizontalTopBottom,
            };
            string text = row[1].GetString()!;
            int graphemes = text.AsSpan().GetGraphemeCount();
            if (graphemes != row[2].GetInt32())
            {
                different.Add($"{row[0].GetString()} has {graphemes} grapheme clusters, expected {row[2].GetInt32()}");
            }

            string expected = KeptLigatures.GetValueOrDefault(row[0].GetString()!) ?? GlyphPlaces.Describe(row[3]);
            IReadOnlyList<GlyphLayout> layout = TextLayout.GenerateLayout(text.AsSpan(), options);
            string actual = vertical ? GlyphPlaces.DescribeColumn(layout) : GlyphPlaces.Describe(layout);
            if (expected != actual)
            {
                different.Add($"{row[0].GetString()} expected [{expected}] actual [{actual}]");
            }
        }

        await Assert.That(different).IsEmpty();
    }

    private sealed class Reference
    {
        public JsonElement[][] Rows { get; set; } = [];
    }
}
