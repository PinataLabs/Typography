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
/// VerticalMarks.ttf attaches marks to a base, to a ligature and to a mark with GPOS. In vertical text, HarfBuzz places
/// a mark from the base along the line, past the advance height of the base (issue #217), and puts half the advance
/// width of a glyph on the middle of the column (issue #222). VerticalMarksCff.otf has the same glyphs as CFF outlines
/// and a VORG table, from which HarfBuzz takes the vertical origin of each glyph along the line (issue #223).
/// VerticalMarksWithoutGpos.ttf has the same glyphs and no GPOS table (issue #225). VerticalMarksWithoutVmtx.ttf and
/// VerticalMarksCffWithoutVmtx.otf have no vmtx, so HarfBuzz centres the box of each glyph between the ascender and the
/// descender (issue #227). VerticalMarksCff2.otf is a variable font whose VVAR moves the VORG origins with wght.
/// VerticalMarksUprightClusters.ttf has combining marks after an ideograph that its GDEF table makes bases, so that
/// they keep advances, and lookups that apply to them in their upright grapheme cluster (issue #233).
/// VerticalMarksCursive.ttf chains glyphs of differing vertical origins cursively, in vertical text and in a right-to-left
/// run of a vertical line, which HarfBuzz shapes top to bottom with its glyphs in reverse (issue #237).
/// VerticalMarksBottomToTop.ttf has Hebrew and Arabic lookups that match two glyphs in one order only, which GSUB and GPOS
/// see in that reversed order too (issue #242).
/// </summary>
public class VerticalMarksTests
{
    private static readonly JsonSerializerOptions Options = new() { PropertyNameCaseInsensitive = true };

    // What the layout gives for each vertical row of VerticalMarksWithoutGpos.harfbuzz.json, as glyph ID@x,y, keyed by case and layout mode.
    private static readonly Dictionary<string, string> RecordedVerticalRows = new()
    {
        ["MarkToBase VerticalLeftRight"] = "2@-950,-1600 3@0,-1900",
        ["MarkToBase VerticalMixedLeftRight"] = "2@-950,-1600 3@0,-1900",
        ["MarkToBaseAfterBase VerticalLeftRight"] = "2@-950,-1600 2@-950,-3300 4@0,-3250",
        ["MarkToBaseAfterBase VerticalMixedLeftRight"] = "2@-950,-1600 2@-950,-3300 4@0,-3250",
        ["MarkToBaseAfterMark VerticalLeftRight"] = "2@-950,-1600 4@0,-1550 3@0,-1900",
        ["MarkToBaseAfterMark VerticalMixedLeftRight"] = "2@-950,-1600 4@0,-1550 3@0,-1900",
        ["MarkToLigature VerticalLeftRight"] = "5@-1850,-1550 3@0,-1900",
        ["MarkToLigature VerticalMixedLeftRight"] = "5@-1850,-1550 3@0,-1900",
        ["MarkToLigatureAfterMark VerticalLeftRight"] = "5@-1850,-1550 4@0,-1550 3@0,-1900",
        ["MarkToLigatureAfterMark VerticalMixedLeftRight"] = "5@-1850,-1550 4@0,-1550 3@0,-1900",
        ["MarkToMark VerticalLeftRight"] = "2@-950,-1600 3@0,-1900 3@0,-1900",
        ["MarkToMark VerticalMixedLeftRight"] = "2@-950,-1600 3@0,-1900 3@0,-1900",
        ["OffCentreBase VerticalLeftRight"] = "2@-950,-1600 6@-1000,-3250",
        ["OffCentreBase VerticalMixedLeftRight"] = "2@-950,-1600 6@-1000,-3250",
        ["OffCentreBaseWithMark VerticalLeftRight"] = "6@-1000,-1550 3@0,-1800",
        ["OffCentreBaseWithMark VerticalMixedLeftRight"] = "6@-1000,-1550 3@0,-1800",
        ["OffCentreMark VerticalLeftRight"] = "2@-950,-1600 7@-150,-1900",
        ["OffCentreMark VerticalMixedLeftRight"] = "2@-950,-1600 7@-150,-1900",
        ["OffCentreBaseAndMark VerticalLeftRight"] = "6@-1000,-1550 7@-150,-1800",
        ["OffCentreBaseAndMark VerticalMixedLeftRight"] = "6@-1000,-1550 7@-150,-1800",
        ["RightToLeftMark VerticalLeftRight"] = "8@-600,-1200 9@0,-300",
        ["RightToLeftMarkAfterBase VerticalLeftRight"] = "8@-600,-1200 8@-600,-2500 9@0,-300",
        ["RightToLeftMarkBeforeBase VerticalLeftRight"] = "8@-600,-1200 8@-600,-2500 9@0,-1600",
    };

    // Each row is a case, a text, the direction, and the glyph ID, x and y of each glyph. A "ttb" row gives the
    // horizontal origin of each glyph from the middle of the column at its top, with y up. It holds for vertical mixed
    // text too, in which the ideographs and the marks of their clusters are upright. A "btt" row is a right-to-left
    // text, which the layout puts from the bottom of the column to its top (issue #224). The layout gives a mark of
    // such a text before its base, so the glyphs of the row are compared in any order. Vertical mixed text turns Hebrew.
    // An "rtl" row is a horizontal right-to-left text.
    // A row of a variable font ends with the variations of the instance that HarfBuzz shaped it at.
    [Test]
    [Arguments("VerticalMarks.ttf")]
    [Arguments("VerticalMarksCff.otf")]
    [Arguments("VerticalMarksWithoutVmtx.ttf")]
    [Arguments("VerticalMarksCffWithoutVmtx.otf")]
    [Arguments("VerticalMarksCff2.otf")]
    [Arguments("VerticalMarksUprightClusters.ttf")]
    [Arguments("VerticalMarksCursive.ttf")]
    [Arguments("VerticalMarksBottomToTop.ttf")]
    public async Task LayoutPlacesTheMarksThatHarfBuzzPlaces(string fontFile)
    {
        List<string> different = Compare(
            TestFonts.GetPath(fontFile),
            TestFonts.GetPath(Path.ChangeExtension(fontFile, ".harfbuzz.json")),
            recorded: null);

        await Assert.That(different).IsEmpty();
    }

    // A recorded difference from HarfBuzz 15.0.0 (issue #225). A font without GPOS has HarfBuzz place a mark from the
    // boxes of the glyphs (hb-ot-shape-fallback), and in vertical text that mixes the frame of the column with the frame
    // of the glyph, so the circumflex lands off the column edge and about 960 units above the base. The layout keeps
    // each mark at its own vertical origin. The reference holds the HarfBuzz rows, and the horizontal rows must match.
    [Test]
    public async Task LayoutKeepsEachMarkOfAFontWithoutGposAtItsVerticalOriginWhereHarfBuzzMixesFrames()
    {
        List<string> different = Compare(
            TestFonts.VerticalMarksWithoutGposFile,
            TestFonts.VerticalMarksWithoutGposHarfBuzzReference,
            RecordedVerticalRows);

        await Assert.That(different).IsEmpty();
    }

    private static List<string> Compare(string fontPath, string referencePath, Dictionary<string, string>? recorded)
    {
        FontFamily family = new FontCollection().Add(fontPath);
        JsonElement[][] rows = JsonSerializer.Deserialize<Reference>(File.ReadAllText(referencePath), Options)!.Rows;

        List<string> different = [];
        foreach (JsonElement[] row in rows)
        {
            FontVariation[] variations = row.Length > 4
                ? [.. row[4].EnumerateObject().Select(axis => new FontVariation(Tag.Parse(axis.Name), axis.Value.GetSingle()))]
                : [];

            // The layout scales font units by size / (72 * UnitsPerEm), so at this size it keeps them unscaled.
            Font font = family.CreateFont(72 * 2000, default, variations);
            string text = row[1].GetString()!;
            string direction = row[2].GetString()!;
            bool vertical = direction is "ttb" or "btt";
            LayoutMode[] modes = direction switch
            {
                "ltr" or "rtl" => [LayoutMode.HorizontalTopBottom],
                "ttb" => [LayoutMode.VerticalLeftRight, LayoutMode.VerticalMixedLeftRight],
                _ => [LayoutMode.VerticalLeftRight],
            };
            foreach (LayoutMode mode in modes)
            {
                IReadOnlyList<GlyphLayout> layout = TextLayout.GenerateLayout(text.AsSpan(), new TextOptions(font) { LayoutMode = mode });
                string actual = vertical ? GlyphPlaces.DescribeColumn(layout) : GlyphPlaces.Describe(layout);
                string expected = GlyphPlaces.Describe(row[3]);
                if (vertical && recorded is not null)
                {
                    expected = recorded.GetValueOrDefault($"{row[0].GetString()} {mode}", "missing");
                }

                if (direction == "btt")
                {
                    expected = SortGlyphs(expected);
                    actual = SortGlyphs(actual);
                }

                if (expected != actual)
                {
                    different.Add($"{row[0].GetString()} {direction} {mode} {(row.Length > 4 ? row[4] : null)} expected [{expected}] actual [{actual}]");
                }
            }
        }

        return different;
    }

    private static string SortGlyphs(string glyphs) => string.Join(' ', glyphs.Split(' ').Order(StringComparer.Ordinal));

    private sealed class Reference
    {
        public JsonElement[][] Rows { get; set; } = [];
    }
}
