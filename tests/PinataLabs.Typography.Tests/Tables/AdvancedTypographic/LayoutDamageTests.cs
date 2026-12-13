// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using PinataLabs.Typography.Tables;
using PinataLabs.Typography.Tables.AdvancedTypographic;
using PinataLabs.Typography.Tests.Tables.Variations;

namespace PinataLabs.Typography.Tests.Tables.AdvancedTypographic;

/// <summary>
/// A GSUB or GPOS table with a list, lookup or subtable that does not fit within it is dropped as a whole, and the font
/// still loads and shapes, as HarfBuzz 15.0.0 drops a table that fails to sanitize (issue #273). A lookup of a type, or a
/// subtable, Coverage or ClassDef of a format, that HarfBuzz does not know is kept (issue #336). tests/tools/generate_layout_damage_reference.py patches one
/// field of the table for each case and records whether HarfBuzz keeps it and how it positions a text with the font.
/// </summary>
public class LayoutDamageTests
{
    private static readonly Reference HarfBuzz = JsonSerializer.Deserialize<Reference>(
        File.ReadAllText(TestFonts.GetPath("LayoutDamage.harfbuzz.json")),
        new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!;

    public static IEnumerable<string> Cases => HarfBuzz.Rows.Select(r => r.Key);

    [Test]
    [MethodDataSource(nameof(Cases))]
    public async Task TableIsKeptOrDroppedAsInHarfBuzz(string key)
    {
        Row row = HarfBuzz.Rows.Single(r => r.Key == key);
        byte[] font = VariationFontBytes.Read(row.Font);
        Span<byte> table = VariationFontBytes.Table(font, row.Table);
        foreach (int[] patch in row.Patches)
        {
            BinaryPrimitives.WriteUInt16BigEndian(table.Slice(patch[0], patch[1]), (ushort)patch[2]);
        }

        FontReader reader = new(new MemoryStream(font));
        Table? loaded = row.Table == "GSUB" ? reader.TryGetTable<GSubTable>() : reader.TryGetTable<GPosTable>();

        await Assert.That(loaded is not null).IsEqualTo(row.Kept);
        ShapedGlyph[] glyphs = TextShaper.Shape(VariationFontBytes.Load(font).CreateFont(12), row.Text);
        string actual = string.Join(" ", glyphs.Select(g => $"{g.GlyphId},{g.XAdvance},{g.XOffset},{g.YOffset}"));
        await Assert.That(actual).IsEqualTo(string.Join(" ", row.Glyphs.Select(g => string.Join(",", g))));
    }

    private sealed class Reference
    {
        public Row[] Rows { get; set; } = [];
    }

    private sealed class Row
    {
        public string Font { get; set; } = string.Empty;

        public string Table { get; set; } = string.Empty;

        public string Case { get; set; } = string.Empty;

        public int[][] Patches { get; set; } = [];

        public bool Kept { get; set; }

        public string Text { get; set; } = string.Empty;

        public int[][] Glyphs { get; set; } = [];

        public string Key => $"{this.Table}: {this.Case}";
    }
}
