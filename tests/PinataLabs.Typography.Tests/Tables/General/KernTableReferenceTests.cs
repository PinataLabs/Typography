// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using PinataLabs.Typography.Tests.FontPrograms;

namespace PinataLabs.Typography.Tests.Tables.General;

/// <summary>
/// The library kerns with a kern table as HarfBuzz 15.0.0 does (issue #334): it drops a damaged table as a whole, kerns
/// with each subtable in turn, reads formats 1 and 3, and kerns across the line. tests/tools/generate_kern_table_reference.py
/// writes each kern table and the glyphs that HarfBuzz gives with it in KernTable.ttf.
/// </summary>
public class KernTableReferenceTests
{
    private static readonly Reference HarfBuzz = JsonSerializer.Deserialize<Reference>(
        File.ReadAllText(TestFonts.GetPath("KernTable.harfbuzz.json")),
        new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!;

    public static IEnumerable<string> Cases => HarfBuzz.Rows.Select(r => r.Case);

    [Test]
    [MethodDataSource(nameof(Cases))]
    public async Task KernsAsHarfBuzz(string name)
    {
        Row row = HarfBuzz.Rows.Single(r => r.Case == name);
        byte[] font = SfntRewriter.Replace(File.ReadAllBytes(TestFonts.GetPath("KernTable.ttf")), "kern", Convert.FromHexString(row.Kern));
        Font loaded = new FontCollection().Add(new MemoryStream(font)).CreateFont(12);

        string actual = string.Join(' ', TextShaper.Shape(loaded, row.Text).Select(g => $"{g.GlyphId}:{g.XAdvance},{g.XOffset},{g.YOffset}"));
        string expected = string.Join(' ', row.Glyphs.Select(g => $"{g[0]}:{g[1]},{g[2]},{g[3]}"));

        await Assert.That(actual).IsEqualTo(expected);
    }

    private sealed class Reference
    {
        public Row[] Rows { get; set; } = [];
    }

    private sealed class Row
    {
        public string Case { get; set; } = string.Empty;

        public string Kern { get; set; } = string.Empty;

        public string Text { get; set; } = string.Empty;

        public int[][] Glyphs { get; set; } = [];
    }
}
