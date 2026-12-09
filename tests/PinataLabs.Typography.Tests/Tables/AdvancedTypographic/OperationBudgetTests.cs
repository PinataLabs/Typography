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
/// OperationBudget.ttf has chains of 60 GSUB and GPOS context lookups, each of which names the next one twice, so a glyph
/// at the top of a chain would take 2^60 nested lookups without reaching the nesting limit. As in HarfBuzz, each nested
/// lookup takes one operation of a budget of 4096 for each glyph and at least 65536, and the font shapes in bounded time
/// (issue #209). The control cases take fewer nested lookups than the budget.
/// </summary>
public class OperationBudgetTests
{
    // Without a budget a deep case does not end, so the shaping runs on a task that the test stops waiting for.
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(30);

    private static readonly JsonSerializerOptions Options = new() { PropertyNameCaseInsensitive = true };

    private static readonly JsonElement[][] Rows = JsonSerializer.Deserialize<Reference>(
        File.ReadAllText(TestFonts.OperationBudgetHarfBuzzReference),
        Options)!.Rows;

    public static IEnumerable<string> Cases => Rows.Select(row => row[0].GetString()!);

    // Each row is a case, a text, whether HarfBuzz reported a failure, and the glyph ID, x and y of each glyph.
    [Test]
    [MethodDataSource(nameof(Cases))]
    public async Task ShaperGivesTheGlyphsAndPlacesThatHarfBuzzGivesInBoundedTime(string name)
    {
        JsonElement[] row = Rows.Single(row => row[0].GetString() == name);
        Font font = new FontCollection().Add(TestFonts.OperationBudgetFile).CreateFont(12);
        string text = row[1].GetString()!;

        (int Id, int X, int Y)[] expected = row[3].EnumerateArray().Select(g => (g[0].GetInt32(), g[1].GetInt32(), g[2].GetInt32())).ToArray();
        ShapedGlyph[] glyphs = await Task.Run(() => TextShaper.Shape(font, text, new ShapingOptions())).WaitAsync(Limit);
        int pen = 0;
        List<(int Id, int X, int Y)> actual = [];
        foreach (ShapedGlyph glyph in glyphs)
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
