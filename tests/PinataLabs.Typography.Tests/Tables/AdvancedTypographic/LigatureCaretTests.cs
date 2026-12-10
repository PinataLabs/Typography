// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using PinataLabs.Typography.Tables.AdvancedTypographic;

namespace PinataLabs.Typography.Tests.Tables.AdvancedTypographic;

/// <summary>
/// The GDEF ligature carets of LigatureCarets.ttf, which tests/tools/generate_ligature_carets_reference.py builds with
/// carets in all three <c>CaretValue</c> formats, a variation store, and a ligature caret list that does not start at
/// offset 0 of the GDEF table (issue #298). HarfBuzz's <c>hb_ot_layout_get_ligature_carets</c> is the reference for formats
/// 1 and 3, in both directions and at three weights. It gives 0 for format 2, because its OpenType font functions have no
/// contour points, so the reference holds the point that fontTools finds at each weight for those carets, and the vertical
/// origin that HarfBuzz subtracts from it in a vertical direction. LigatureCaretsNulls.ttf has a null offset for a LigGlyph
/// and for a CaretValue, which HarfBuzz reads as an empty table. The tests that patch the GDEF table of the font hold
/// offsets that point outside the table, which HarfBuzz rejects as a whole table and the library reads as no carets.
/// </summary>
public class LigatureCaretTests
{
    private const string Path = "Variations/LigatureCarets.ttf";

    private const string NullsPath = "Variations/LigatureCaretsNulls.ttf";

    // HarfBuzz rounds the delta of a device table to a whole unit before it adds it, and the library keeps it fractional,
    // as it does for GPOS. The two differ by at most half a unit, and by a little more where the sum is not exact.
    private const float Tolerance = 0.5001F;

    private static readonly Tag Weight = Tag.Parse("wght");

    private static readonly Reference Value = LoadReference("Variations/LigatureCarets.harfbuzz.json");

    private static readonly Reference Nulls = LoadReference("Variations/LigatureCaretsNulls.harfbuzz.json");

    [Test]
    public async Task LigatureGlyphOffsetsAreFromTheStartOfTheCaretList()
    {
        // The list is not at offset 0 of GDEF, so a LigGlyph offset that is read from the start of GDEF reads another table.
        Font font = CreateFont(Path, 400);
        float[] carets = font.FontMetrics.GetLigatureCarets(GlyphId("LIG1"), vertical: false);

        await Assert.That(carets.Length).IsEqualTo(1);
        await Assert.That(carets[0]).IsEqualTo(500F).Within(0.001F);
    }

    [Test]
    public async Task GlyphsOutsideTheListHaveNoCarets()
    {
        Font font = CreateFont(Path, 400);

        await Assert.That(font.FontMetrics.GetLigatureCarets(GlyphId("PLAIN"), vertical: false)).IsEmpty();
        await Assert.That(font.FontMetrics.GetLigatureCarets(GlyphId(".notdef"), vertical: true)).IsEmpty();
        await Assert.That(font.FontMetrics.GetLigatureCarets(ushort.MaxValue, vertical: false)).IsEmpty();
    }

    [Test]
    public async Task CaretsOfAFormat3DeltaAreFractionalBetweenMasters()
    {
        // The scalar of the region at wght 650 is 0.5, and the device table of the first LIG3 caret has a delta of 3.
        Font font = CreateFont(Path, 650);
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
        => await Assert.That(Differences(Value, CreateFont(Path, weight), weight)).IsEmpty();

    [Test]
    [Arguments(400)]
    [Arguments(650)]
    [Arguments(900)]
    public async Task NullOffsetsAreEmptyTablesAsInHarfBuzz(int weight)
    {
        // The null LigGlyph of LIG1 has no carets, and the null CaretValue of LIG3 is 0 and keeps its place among the carets.
        Font font = CreateFont(NullsPath, weight);

        await Assert.That(font.FontMetrics.GetLigatureCarets(GlyphId("LIG1"), vertical: false)).IsEmpty();
        await Assert.That(font.FontMetrics.GetLigatureCarets(GlyphId("LIG3"), vertical: false).Length).IsEqualTo(2);
        await Assert.That(Differences(Nulls, font, weight)).IsEmpty();
    }

    [Test]
    public async Task AFormat2CaretOfVerticalTextIsRelativeToTheVerticalOrigin()
    {
        // HarfBuzz takes the y of the point of the unhinted outline and subtracts the vertical origin of the glyph from it.
        // The origin of LIG2 is at 700 + 100 from vmtx, and point 2 of its outline is at 700 at wght 400.
        Font font = CreateFont(Path, 400);
        float[] vertical = font.FontMetrics.GetLigatureCarets(GlyphId("LIG2"), vertical: true);
        float[] horizontal = font.FontMetrics.GetLigatureCarets(GlyphId("LIG2"), vertical: false);

        await Assert.That(vertical.Length).IsEqualTo(1);
        await Assert.That(vertical[0]).IsEqualTo(-100F).Within(0.001F);
        await Assert.That(horizontal.Length).IsEqualTo(1);
        await Assert.That(horizontal[0]).IsEqualTo(600F).Within(0.001F);
    }

    [Test]
    public async Task AFormat2CaretAlongTheOutlineIsTheYOfItsPointInTheSpaceOfTheOtherFormats()
    {
        // Layout reads every vertical caret as a y coordinate of the glyph, so it asks for the point itself: 700 at wght 400,
        // where HarfBuzz's caret is 100 below the vertical origin at 800.
        Font font = CreateFont(Path, 400);
        float[] vertical = font.FontMetrics.GetLigatureCarets(GlyphId("LIG2"), vertical: true, alongTheOutline: true);
        float[] horizontal = font.FontMetrics.GetLigatureCarets(GlyphId("LIG2"), vertical: false, alongTheOutline: true);

        await Assert.That(vertical.Length).IsEqualTo(1);
        await Assert.That(vertical[0]).IsEqualTo(700F).Within(0.001F);
        await Assert.That(horizontal[0]).IsEqualTo(600F).Within(0.001F);
        await Assert.That(font.FontMetrics.GetLigatureCarets(GlyphId("LIG1"), vertical: true, alongTheOutline: true))
            .IsEquivalentTo(font.FontMetrics.GetLigatureCarets(GlyphId("LIG1"), vertical: true));
    }

    [Test]
    public async Task ALigGlyphOffsetPastTheFileGivesNoCaretsAndTheFontStillLoads()
    {
        // The offset points past the end of the font file, where a read of the glyph would throw.
        Font font = CreatePatchedFont(data => SetLigGlyphOffset(data, 3, 0xFFF0));

        await Assert.That(font.FontMetrics.GetLigatureCarets(GlyphId("LIG4"), vertical: false)).IsEmpty();
        await Assert.That(font.FontMetrics.GetLigatureCarets(GlyphId("LIG1"), vertical: false)).IsEquivalentTo([500F]);
    }

    [Test]
    public async Task ALigGlyphOffsetPastTheTableButInTheFileGivesNoCarets()
    {
        // GDEF has 152 bytes, and the font file goes on past them. A glyph that was read from there would hold bytes of another table.
        Font font = CreatePatchedFont(data => SetLigGlyphOffset(data, 3, 200));

        await Assert.That(font.FontMetrics.GetLigatureCarets(GlyphId("LIG4"), vertical: false)).IsEmpty();
        await Assert.That(font.FontMetrics.GetLigatureCarets(GlyphId("LIG1"), vertical: false)).IsEquivalentTo([500F]);
    }

    [Test]
    public async Task ACaretCountThatDoesNotFitGivesNoCarets()
    {
        Font font = CreatePatchedFont(data => WriteUInt16(data, LigGlyphPosition(data, 0), 0xFFFF));

        await Assert.That(font.FontMetrics.GetLigatureCarets(GlyphId("LIG1"), vertical: false)).IsEmpty();
        await Assert.That(font.FontMetrics.GetLigatureCarets(GlyphId("LIG3"), vertical: false).Length).IsEqualTo(2);
    }

    [Test]
    public async Task ACaretValueOffsetPastTheTableGivesNoCaretsForItsGlyph()
    {
        // The second CaretValue of LIG3 is out of the table, so the ligature has no carets that a caller could trust.
        Font font = CreatePatchedFont(data => WriteUInt16(data, LigGlyphPosition(data, 2) + 4, 0xFFF0));

        await Assert.That(font.FontMetrics.GetLigatureCarets(GlyphId("LIG3"), vertical: false)).IsEmpty();
        await Assert.That(font.FontMetrics.GetLigatureCarets(GlyphId("LIG1"), vertical: false)).IsEquivalentTo([500F]);
    }

    [Test]
    public async Task ACaretListPastTheTableGivesNoCaretsAndTheFontStillLoads()
    {
        Font font = CreatePatchedFont(data => WriteUInt16(data, GdefPosition(data) + 8, 0xFFF0));

        await Assert.That(font.FontMetrics.GetLigatureCarets(GlyphId("LIG1"), vertical: false)).IsEmpty();
    }

    [Test]
    public async Task ACoverageOffsetPastTheTableGivesNoCaretsAndTheFontStillLoads()
    {
        Font font = CreatePatchedFont(data => WriteUInt16(data, CaretListPosition(data), 0xFFF0));

        await Assert.That(font.FontMetrics.GetLigatureCarets(GlyphId("LIG1"), vertical: false)).IsEmpty();
    }

    [Test]
    public async Task ReferenceHoldsEveryFormatInBothDirectionsAtEveryWeight()
    {
        await Assert.That(Value.Formats.Values.SelectMany(f => f).Distinct().Order()).IsEquivalentTo([1, 2, 3]);
        await Assert.That(Value.Rows.Select(r => r.Direction).Distinct().Order()).IsEquivalentTo(["h", "v"]);
        await Assert.That(Value.Rows.Select(r => r.Weight).Distinct().Order()).IsEquivalentTo(Value.Weights.Order());
        await Assert.That(Value.Points).IsNotEmpty();
        await Assert.That(Value.Origins).IsNotEmpty();
    }

    private static ushort GlyphId(string name) => (ushort)Array.IndexOf(Value.Glyphs, name);

    private static Reference LoadReference(string path)
    {
        RawReference raw = JsonSerializer.Deserialize<RawReference>(
            File.ReadAllText(TestFonts.GetPath(path)),
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!;

        // Each row is [glyph ID, direction, weight, [caret, ...]]. Each point and each origin is [glyph ID, weight, [x, y]].
        return new Reference(
            raw.Weights,
            raw.Glyphs,
            raw.Formats,
            raw.Rows.Select(r => new Row(r[0].GetInt32(), r[1].GetString()!, r[2].GetInt32(), r[3].EnumerateArray().Select(c => c.GetInt32()).ToArray())).ToArray(),
            raw.Points.Select(ToPointRow).ToArray(),
            raw.Origins.Select(ToPointRow).ToArray());
    }

    private static PointRow ToPointRow(JsonElement[] p)
        => new(p[0].GetInt32(), p[1].GetInt32(), p[2].EnumerateArray().Select(c => c.GetInt32()).ToArray());

    private static List<string> Differences(Reference reference, Font font, int weight)
    {
        List<string> different = [];
        foreach (Row row in reference.Rows.Where(r => r.Weight == weight))
        {
            string name = reference.Glyphs[row.GlyphId];
            float[] actual = font.FontMetrics.GetLigatureCarets((ushort)row.GlyphId, row.Direction == "v");
            int[] formats = reference.Formats.GetValueOrDefault(name, []);
            if (actual.Length != row.Carets.Length || actual.Length != formats.Length)
            {
                different.Add($"{name} {row.Direction}: expected {row.Carets.Length} carets and {formats.Length} formats, got {actual.Length} carets");
                continue;
            }

            for (int i = 0; i < actual.Length; i++)
            {
                float expected = formats[i] == 2 ? ContourPoint(reference, row.GlyphId, weight, row.Direction) : row.Carets[i];
                if (MathF.Abs(actual[i] - expected) > Tolerance)
                {
                    different.Add($"{name} {row.Direction} caret {i}: expected {expected}, got {actual[i]}");
                }
            }
        }

        return different;
    }

    // HarfBuzz gives 0 for a format 2 caret, so the expected value is the point of fontTools. In a vertical direction HarfBuzz
    // subtracts the vertical origin of the glyph from the point, and the caret is the y that is left.
    private static float ContourPoint(Reference reference, int glyphId, int weight, string direction)
    {
        int[] point = reference.Points.Single(p => p.GlyphId == glyphId && p.Weight == weight).Point;
        if (direction == "v")
        {
            int[] origin = reference.Origins.Single(p => p.GlyphId == glyphId && p.Weight == weight).Point;
            return point[1] - origin[1];
        }

        return point[0];
    }

    private static Font CreateFont(string path, int weight)
        => CreateFont(new FontCollection().Add(TestFonts.GetPath(path)), weight);

    // The carets are in font units whatever the size of the font, so the size is not what these tests are about.
    private static Font CreateFont(FontFamily family, int weight)
        => family.CreateFont(16, FontStyle.Regular, new FontVariation(Weight, weight));

    private static Font CreatePatchedFont(Action<byte[]> patch)
    {
        // The font keeps reading from the stream, so it is not disposed.
        byte[] data = File.ReadAllBytes(TestFonts.GetPath(Path));
        patch(data);
        return CreateFont(new FontCollection().Add(new MemoryStream(data)), 400);
    }

    private static int GdefPosition(byte[] data)
    {
        int tableCount = ReadUInt16(data, 4);
        for (int i = 0; i < tableCount; i++)
        {
            int record = 12 + (16 * i);
            if (Encoding.ASCII.GetString(data, record, 4) == "GDEF")
            {
                return (int)ReadUInt32(data, record + 8);
            }
        }

        throw new InvalidOperationException("The font has no GDEF table.");
    }

    private static int CaretListPosition(byte[] data)
    {
        int gdef = GdefPosition(data);
        return gdef + ReadUInt16(data, gdef + 8);
    }

    private static int LigGlyphPosition(byte[] data, int index)
    {
        int list = CaretListPosition(data);
        return list + ReadUInt16(data, list + 4 + (2 * index));
    }

    private static void SetLigGlyphOffset(byte[] data, int index, int offset)
        => WriteUInt16(data, CaretListPosition(data) + 4 + (2 * index), offset);

    private static int ReadUInt16(byte[] data, int position) => (data[position] << 8) | data[position + 1];

    private static uint ReadUInt32(byte[] data, int position) => ((uint)ReadUInt16(data, position) << 16) | (uint)ReadUInt16(data, position + 2);

    private static void WriteUInt16(byte[] data, int position, int value)
    {
        data[position] = (byte)(value >> 8);
        data[position + 1] = (byte)value;
    }

    private sealed class RawReference
    {
        public int[] Weights { get; set; } = [];

        public string[] Glyphs { get; set; } = [];

        public Dictionary<string, int[]> Formats { get; set; } = [];

        public JsonElement[][] Points { get; set; } = [];

        public JsonElement[][] Origins { get; set; } = [];

        public JsonElement[][] Rows { get; set; } = [];
    }

    private sealed record Reference(int[] Weights, string[] Glyphs, Dictionary<string, int[]> Formats, Row[] Rows, PointRow[] Points, PointRow[] Origins);

    private sealed record Row(int GlyphId, string Direction, int Weight, int[] Carets);

    private sealed record PointRow(int GlyphId, int Weight, int[] Point);
}
