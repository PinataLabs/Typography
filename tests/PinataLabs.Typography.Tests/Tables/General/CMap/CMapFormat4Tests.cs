// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using PinataLabs.Typography.Tests.Tables.Variations;
using PinataLabs.Typography.Unicode;

namespace PinataLabs.Typography.Tests.Tables.General.CMap;

/// <summary>
/// A format 4 cmap subtable maps code points to the glyphs that HarfBuzz 15.0.0 gives, also when its segments are
/// unsorted or overlap, when its idRangeOffset points past the glyph ID array, or when idDelta takes a glyph past 65535
/// (issue #344). tests/tools/generate_cmap_format4_reference.py builds each subtable and records the glyphs.
/// </summary>
public class CMapFormat4Tests
{
    private static readonly Reference HarfBuzz = JsonSerializer.Deserialize<Reference>(
        File.ReadAllText(TestFonts.GetPath("CMapFormat4.harfbuzz.json")),
        new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!;

    public static IEnumerable<string> Cases => HarfBuzz.Rows.Select(r => r.Case);

    [Test]
    [MethodDataSource(nameof(Cases))]
    public async Task Format4MapsAsInHarfBuzz(string name)
    {
        Row row = HarfBuzz.Rows.Single(r => r.Case == name);
        byte[] font = VariationFontBytes.Read("CMapFormat4.ttf");
        Convert.FromHexString(row.Cmap).CopyTo(VariationFontBytes.Table(font, "cmap"));
        FontMetrics metrics = VariationFontBytes.Load(font).CreateFont(12).FontMetrics;

        IEnumerable<int> glyphs = row.CodePoints.Select(c => metrics.TryGetGlyphId(new CodePoint(c), out ushort glyphId) ? glyphId : 0);

        await Assert.That(string.Join(' ', glyphs)).IsEqualTo(string.Join(' ', row.Glyphs));
    }

    private sealed class Reference
    {
        public Row[] Rows { get; set; } = [];
    }

    private sealed class Row
    {
        public string Case { get; set; } = string.Empty;

        public string Cmap { get; set; } = string.Empty;

        public int[] CodePoints { get; set; } = [];

        public int[] Glyphs { get; set; } = [];
    }
}
