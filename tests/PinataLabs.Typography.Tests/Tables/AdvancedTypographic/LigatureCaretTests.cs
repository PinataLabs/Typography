// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using PinataLabs.Typography.Tables.AdvancedTypographic;

namespace PinataLabs.Typography.Tests.Tables.AdvancedTypographic;

/// <summary>
/// The GDEF ligature carets of LigatureCarets.ttf, which tests/tools/generate_ligature_carets_reference.py builds with
/// carets in all three <c>CaretValue</c> formats, a variation store, and a ligature caret list that does not start at
/// offset 0 of the GDEF table (issue #298). HarfBuzz's <c>hb_ot_layout_get_ligature_carets</c> is the reference for formats
/// 1 and 3, in both directions and at three weights. It gives 0 for format 2, because its OpenType font functions have no
/// contour points, so the reference holds the point that fontTools finds at each weight for those carets.
/// </summary>
public class LigatureCaretTests
{
    private const string Path = "Variations/LigatureCarets.ttf";

    // HarfBuzz rounds the delta of a device table to a whole unit before it adds it, and the library keeps it fractional,
    // as it does for GPOS. The two differ by at most half a unit, and by a little more where the sum is not exact.
    private const float Tolerance = 0.5001F;

    private static readonly Tag Weight = Tag.Parse("wght");

    private static readonly Reference Value = JsonSerializer.Deserialize<Reference>(
        File.ReadAllText(TestFonts.GetPath("Variations/LigatureCarets.harfbuzz.json")),
        new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!;

    // Each row is [glyph ID, direction, weight, [caret, ...]].
    private static readonly Row[] Rows = Value.Rows
        .Select(r => new Row(r[0].GetInt32(), r[1].GetString()!, r[2].GetInt32(), r[3].EnumerateArray().Select(c => c.GetInt32()).ToArray()))
        .ToArray();

    // Each point is [glyph ID, weight, [x, y]].
    private static readonly PointRow[] Points = Value.Points
        .Select(p => new PointRow(p[0].GetInt32(), p[1].GetInt32(), p[2].EnumerateArray().Select(c => c.GetInt32()).ToArray()))
        .ToArray();

    [Test]
    public async Task LigatureGlyphOffsetsAreFromTheStartOfTheCaretList()
    {
        // The list is not at offset 0 of GDEF, so a LigGlyph offset that is read from the start of GDEF reads another table.
        Font font = CreateFont(400);
        float[] carets = font.FontMetrics.GetLigatureCarets(GlyphId("LIG1"), vertical: false);

        await Assert.That(carets.Length).IsEqualTo(1);
        await Assert.That(carets[0]).IsEqualTo(500F).Within(0.001F);
    }

    [Test]
    public async Task GlyphsOutsideTheListHaveNoCarets()
    {
        Font font = CreateFont(400);

        await Assert.That(font.FontMetrics.GetLigatureCarets(GlyphId("PLAIN"), vertical: false)).IsEmpty();
        await Assert.That(font.FontMetrics.GetLigatureCarets(GlyphId(".notdef"), vertical: true)).IsEmpty();
        await Assert.That(font.FontMetrics.GetLigatureCarets(ushort.MaxValue, vertical: false)).IsEmpty();
    }

    [Test]
    public async Task CaretsOfAFormat3DeltaAreFractionalBetweenMasters()
    {
        // The scalar of the region at wght 650 is 0.5, and the device table of the first LIG3 caret has a delta of 3.
        Font font = CreateFont(650);
        float[] carets = font.FontMetrics.GetLigatureCarets(GlyphId("LIG3"), vertical: false);

        await Assert.That(carets.Length).IsEqualTo(2);
        await Assert.That(carets[0]).IsEqualTo(601.5F).Within(0.001F);
        await Assert.That(carets[1]).IsEqualTo(1200F).Within(0.001F);
    }

    [Test]
    [Arguments(400)]
    [Arguments(650)]
    [Arguments(900)]
    public async Task CaretsAreThoseOfHarfBuzz(int weight)
    {
        Font font = CreateFont(weight);
        List<string> different = [];
        foreach (Row row in Rows.Where(r => r.Weight == weight))
        {
            string name = Value.Glyphs[row.GlyphId];
            float[] actual = font.FontMetrics.GetLigatureCarets((ushort)row.GlyphId, row.Direction == "v");
            int[] formats = Value.Formats.GetValueOrDefault(name, []);
            if (actual.Length != row.Carets.Length)
            {
                different.Add($"{name} {row.Direction}: expected {row.Carets.Length} carets, got {actual.Length}");
                continue;
            }

            for (int i = 0; i < actual.Length; i++)
            {
                float expected = formats[i] == 2 ? ContourPoint(row.GlyphId, weight, row.Direction) : row.Carets[i];
                if (MathF.Abs(actual[i] - expected) > Tolerance)
                {
                    different.Add($"{name} {row.Direction} caret {i}: expected {expected}, got {actual[i]}");
                }
            }
        }

        await Assert.That(different).IsEmpty();
    }

    [Test]
    public async Task ReferenceHoldsEveryFormatInBothDirectionsAtEveryWeight()
    {
        await Assert.That(Value.Formats.Values.SelectMany(f => f).Distinct().Order()).IsEquivalentTo([1, 2, 3]);
        await Assert.That(Rows.Select(r => r.Direction).Distinct().Order()).IsEquivalentTo(["h", "v"]);
        await Assert.That(Rows.Select(r => r.Weight).Distinct().Order()).IsEquivalentTo(Value.Weights.Order());
        await Assert.That(Points).IsNotEmpty();
    }

    private static ushort GlyphId(string name) => (ushort)Array.IndexOf(Value.Glyphs, name);

    private static float ContourPoint(int glyphId, int weight, string direction)
    {
        int[] point = Points.Single(p => p.GlyphId == glyphId && p.Weight == weight).Point;
        return direction == "v" ? point[1] : point[0];
    }

    private static Font CreateFont(int weight)
    {
        FontFamily family = new FontCollection().Add(TestFonts.GetPath(Path));

        // The layout scales font units by size / (72 * UnitsPerEm), so at this size it keeps them unscaled.
        float size = 72 * family.CreateFont(1).FontMetrics.UnitsPerEm;
        return family.CreateFont(size, FontStyle.Regular, new FontVariation(Weight, weight));
    }

    private sealed class Reference
    {
        public int[] Weights { get; set; } = [];

        public string[] Glyphs { get; set; } = [];

        public Dictionary<string, int[]> Formats { get; set; } = [];

        public JsonElement[][] Points { get; set; } = [];

        public JsonElement[][] Rows { get; set; } = [];
    }

    private sealed record Row(int GlyphId, string Direction, int Weight, int[] Carets);

    private sealed record PointRow(int GlyphId, int Weight, int[] Point);
}
