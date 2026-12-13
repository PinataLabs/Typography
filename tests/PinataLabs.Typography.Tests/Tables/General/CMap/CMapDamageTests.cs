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
/// A cmap table whose header, encoding records or any subtable does not fit within it is dropped as a whole, whatever
/// the rank of that subtable, as HarfBuzz 15.0.0 drops a cmap table that fails to sanitize (issue #343). A length field
/// that HarfBuzz does not check is ignored, and a null subtable offset is skipped. tests/tools/generate_cmap_damage_reference.py
/// says what each case patches and records the glyphs that HarfBuzz gives.
/// </summary>
public class CMapDamageTests
{
    private static readonly Reference HarfBuzz = JsonSerializer.Deserialize<Reference>(
        File.ReadAllText(TestFonts.GetPath("CMapDamage.harfbuzz.json")),
        new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!;

    public static IEnumerable<string> Cases => HarfBuzz.Rows.Select(r => r.Case);

    [Test]
    [MethodDataSource(nameof(Cases))]
    public async Task DamagedCmapShapesAsInHarfBuzz(string name)
    {
        Row row = HarfBuzz.Rows.Single(r => r.Case == name);
        byte[] font = VariationFontBytes.Read("CMapDamage.ttf");
        Span<byte> cmap = VariationFontBytes.Table(font, "cmap");
        foreach (long[] patch in row.Patches)
        {
            for (int i = 0; i < patch[1]; i++)
            {
                cmap[(int)patch[0] + i] = (byte)(patch[2] >> (8 * (int)(patch[1] - 1 - i)));
            }
        }

        ShapedGlyph[] glyphs = TextShaper.Shape(VariationFontBytes.Load(font).CreateFont(12), HarfBuzz.Text);

        await Assert.That(string.Join(' ', glyphs.Select(g => g.GlyphId))).IsEqualTo(string.Join(' ', row.Glyphs));
    }

    private sealed class Reference
    {
        public string Text { get; set; } = string.Empty;

        public Row[] Rows { get; set; } = [];
    }

    private sealed class Row
    {
        public string Case { get; set; } = string.Empty;

        public long[][] Patches { get; set; } = [];

        public int[] Glyphs { get; set; } = [];
    }
}
