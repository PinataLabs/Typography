// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using PinataLabs.Typography.Tests.Tables.Variations;

namespace PinataLabs.Typography.Tests.Tables.General.CMap;

/// <summary>
/// The code points that a font lists are those that HarfBuzz 15.0.0 lists for the face: the code points of the subtable
/// that it reads, as that subtable has them, so a Macintosh subtable lists Mac Roman codes and a symbol subtable lists
/// none of the code points that HarfBuzz looks up again in the private use area (issue #348). A format 12 or 13 subtable
/// lists its groups as HarfBuzz does, cut by the number of glyphs, also a group whose start is after its end or whose
/// end is past U+10FFFF (issue #347).
/// tests/tools/generate_cmap_code_points_reference.py builds each cmap table and records the code points.
/// </summary>
public class CMapCodePointsTests
{
    private static readonly Reference HarfBuzz = JsonSerializer.Deserialize<Reference>(
        File.ReadAllText(TestFonts.GetPath("CMapCodePoints.harfbuzz.json")),
        new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!;

    public static IEnumerable<string> Cases => HarfBuzz.Rows.Select(r => r.Case);

    [Test]
    [MethodDataSource(nameof(Cases))]
    public async Task ListsCodePointsAsInHarfBuzz(string name)
    {
        Row row = HarfBuzz.Rows.Single(r => r.Case == name);
        byte[] font = VariationFontBytes.Read("CMapCodePoints.ttf");
        Convert.FromHexString(row.Cmap).CopyTo(VariationFontBytes.Table(font, "cmap"));
        FontMetrics metrics = VariationFontBytes.Load(font).CreateFont(12).FontMetrics;

        IEnumerable<int> codePoints = metrics.GetAvailableCodePoints().Select(c => c.Value);

        await Assert.That(string.Join(' ', codePoints)).IsEqualTo(string.Join(' ', row.Unicodes));
    }

    private sealed class Reference
    {
        public Row[] Rows { get; set; } = [];
    }

    private sealed class Row
    {
        public string Case { get; set; } = string.Empty;

        public string Cmap { get; set; } = string.Empty;

        public int[] Unicodes { get; set; } = [];
    }
}
