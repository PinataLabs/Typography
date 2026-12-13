// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using PinataLabs.Typography.Tables.AdvancedTypographic;
using PinataLabs.Typography.Tests.Tables.Variations;

namespace PinataLabs.Typography.Tests.Tables.AdvancedTypographic;

/// <summary>
/// A GDEF table with a damaged header or subtable is dropped as a whole, as HarfBuzz 15.0.0 drops a table that fails to
/// sanitize, and a subtable of a format that HarfBuzz does not know is kept (issue #326). Class definition and coverage
/// tables of formats 3 and 4, with 24-bit glyph IDs and counts, are read and checked as formats 1 and 2 are (issue #338).
/// tests/tools/generate_gdef_damage_reference.py patches one field of the GDEF of a test font for each case and records
/// whether HarfBuzz keeps the table, and the glyph classes that it gives.
/// </summary>
public class GlyphDefinitionDamageTests
{
    private static readonly Reference HarfBuzz = JsonSerializer.Deserialize<Reference>(
        File.ReadAllText(TestFonts.GetPath("GdefDamage.harfbuzz.json")),
        new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!;

    public static IEnumerable<string> Cases => HarfBuzz.Rows.Select(r => r.Key);

    [Test]
    [MethodDataSource(nameof(Cases))]
    public async Task GdefIsKeptOrDroppedAsInHarfBuzz(string key)
    {
        Row row = HarfBuzz.Rows.Single(r => r.Key == key);
        byte[] font = VariationFontBytes.Read(row.Font);
        Span<byte> gdef = VariationFontBytes.Table(font, "GDEF");
        foreach (uint[] patch in row.Patches)
        {
            Span<byte> field = gdef.Slice((int)patch[0], (int)patch[1]);
            for (int i = 0; i < field.Length; i++)
            {
                field[i] = (byte)(patch[2] >> (8 * (field.Length - 1 - i)));
            }
        }

        GlyphDefinitionTable? table = new FontReader(new MemoryStream(font)).TryGetTable<GlyphDefinitionTable>();

        await Assert.That(table is null ? "dropped" : "kept").IsEqualTo(row.Gdef);
        await Assert.That(GlyphClassRuns(table, GlyphCount(font))).IsEqualTo(string.Join(' ', row.Classes.Select(r => string.Join(',', r))));
    }

    private static int GlyphCount(byte[] font) => BinaryPrimitives.ReadUInt16BigEndian(VariationFontBytes.Table(font, "maxp").Slice(4));

    // Runs of the glyphs of one class other than 0, as first,last,class, which is how the reference writes them.
    private static string GlyphClassRuns(GlyphDefinitionTable? table, int glyphCount)
    {
        List<int[]> runs = [];
        for (int glyph = 0; glyph < glyphCount; glyph++)
        {
            int glyphClass = table is not null && table.TryGetGlyphClass((ushort)glyph, out GlyphClassDef? value) ? (int)value : 0;
            if (glyphClass == 0)
            {
                continue;
            }

            if (runs.Count > 0 && runs[^1][1] == glyph - 1 && runs[^1][2] == glyphClass)
            {
                runs[^1][1] = glyph;
            }
            else
            {
                runs.Add([glyph, glyph, glyphClass]);
            }
        }

        return string.Join(' ', runs.Select(r => string.Join(',', r)));
    }

    private sealed class Reference
    {
        public Row[] Rows { get; set; } = [];
    }

    private sealed class Row
    {
        public string Font { get; set; } = string.Empty;

        public string Case { get; set; } = string.Empty;

        public uint[][] Patches { get; set; } = [];

        public string Gdef { get; set; } = string.Empty;

        public int[][] Classes { get; set; } = [];

        public string Key => $"{this.Font}: {this.Case}";
    }
}
