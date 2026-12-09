// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;

namespace PinataLabs.Typography.Tests.Tables.AdvancedTypographic;

/// <summary>
/// After a lookup applies, HarfBuzz tries it again at the glyph that the lookup gives: after the input of a context
/// lookup, after the glyphs that a multiple substitution put in, and at or after the second glyph of a pair (issue #206).
/// LookupIteration.ttf has a case for each, built by tests/tools/generate_lookup_iteration_reference.py.
/// </summary>
public class LookupIterationTests
{
    private static readonly JsonSerializerOptions Options = new() { PropertyNameCaseInsensitive = true };

    private static readonly JsonElement[][] Rows = JsonSerializer.Deserialize<Reference>(
        File.ReadAllText(TestFonts.LookupIterationHarfBuzzReference),
        Options)!.Rows;

    public static IEnumerable<string> Cases => Rows.Select(row => row[0].GetString()!);

    // Each row is a case, a text, and the glyph ID, x and y of each glyph.
    [Test]
    [MethodDataSource(nameof(Cases))]
    public async Task ShaperGivesTheGlyphsAndPlacesThatHarfBuzzGives(string name)
    {
        JsonElement[] row = Rows.Single(row => row[0].GetString() == name);
        Font font = new FontCollection().Add(TestFonts.LookupIterationFile).CreateFont(12);

        (int Id, int X, int Y)[] expected = row[2].EnumerateArray().Select(g => (g[0].GetInt32(), g[1].GetInt32(), g[2].GetInt32())).ToArray();
        int pen = 0;
        List<(int Id, int X, int Y)> actual = [];
        foreach (ShapedGlyph glyph in TextShaper.Shape(font, row[1].GetString()!, new ShapingOptions()))
        {
            actual.Add((glyph.GlyphId, pen + glyph.XOffset, glyph.YOffset));
            pen += glyph.XAdvance;
        }

        await Assert.That(actual).IsEquivalentTo(expected, TUnit.Assertions.Enums.CollectionOrdering.Matching);
    }

    private sealed class Reference
    {
        public JsonElement[][] Rows { get; set; } = [];
    }
}
