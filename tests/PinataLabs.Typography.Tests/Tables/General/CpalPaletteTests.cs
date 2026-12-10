// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using PinataLabs.Typography.WellKnownIds;

namespace PinataLabs.Typography.Tests.Tables.General;

/// <summary>
/// <see cref="TextOptions.ColorPalette"/> chooses the CPAL palette that colors the layers of a COLR version 0 glyph, and
/// <see cref="FontMetrics.GetColorPalettes"/> lists the palettes as HarfBuzz reads them. tests/tools/generate_cpal_palettes_reference.py
/// writes the two fonts and the reference, and says what each font holds.
/// </summary>
public class CpalPaletteTests
{
    private static readonly JsonSerializerOptions Options = new() { PropertyNameCaseInsensitive = true };

    private static readonly Dictionary<string, HarfBuzzPalettes> HarfBuzz = JsonSerializer
        .Deserialize<Reference>(File.ReadAllText(TestFonts.GetPath("CpalPalettes.harfbuzz.json")), Options)!
        .Rows.ToDictionary(r => r[0].GetString()!, r => r[1].Deserialize<HarfBuzzPalettes>(Options)!);

    [Test]
    [Arguments("CpalPalettes.ttf")]
    [Arguments("CpalNoPaletteTypes.ttf")]
    public async Task PalettesMatchHarfBuzz(string fileName)
    {
        HarfBuzzPalettes expected = HarfBuzz[fileName];
        FontFamily family = new FontCollection().Add(TestFonts.GetPath(fileName), out FontDescription description);
        FontMetrics metrics = family.CreateFont(10).FontMetrics;

        IReadOnlyList<FontColorPalette> palettes = metrics.GetColorPalettes();

        await Assert.That(palettes.Count).IsEqualTo(expected.Count);
        await Assert.That(palettes.Select(p => p.Index)).IsEquivalentTo(Enumerable.Range(0, expected.Count));
        await Assert.That(palettes.Select(p => (int)p.Types)).IsEquivalentTo(expected.Flags);
        await Assert.That(palettes.Select(p => p.Name)).IsEquivalentTo(expected.NameIds.Select(id => ExpectedName(description, id)));
        await Assert.That(metrics.GetColorPaletteEntryNames()).IsEquivalentTo(expected.EntryNameIds.Select(id => ExpectedName(description, id)));
        await Assert.That(JsonSerializer.Serialize(palettes.Select(p => ToRgba(p.Colors.ToArray()))))
            .IsEqualTo(JsonSerializer.Serialize(expected.Colors));
    }

    [Test]
    public async Task NamesFollowTheCulture()
    {
        FontMetrics metrics = new FontCollection().Add(TestFonts.GetPath("CpalPalettes.ttf")).CreateFont(10).FontMetrics;
        CultureInfo german = CultureInfo.GetCultureInfo("de-DE");

        // Palette 2 and the second entry have no German record, so they fall back to US English.
        await Assert.That(metrics.GetColorPalettes().Select(p => p.Name)).IsEquivalentTo(new string?[] { null, "Daylight", "Night", null });
        await Assert.That(metrics.GetColorPalettes(german).Select(p => p.Name)).IsEquivalentTo(new string?[] { null, "Tageslicht", "Night", null });
        await Assert.That(metrics.GetColorPaletteEntryNames()).IsEquivalentTo(new string?[] { "Fill", "Outline" });
        await Assert.That(metrics.GetColorPaletteEntryNames(german)).IsEquivalentTo(new string?[] { "Fuellung", "Outline" });
    }

    [Test]
    public async Task AFontWithoutCpalHasNoPalettes()
    {
        FontMetrics metrics = new FontCollection().Add(TestFonts.GetPath("OpenSans-Regular.ttf")).CreateFont(10).FontMetrics;

        await Assert.That(metrics.GetColorPalettes()).IsEmpty();
        await Assert.That(metrics.GetColorPaletteEntryNames()).IsEmpty();
    }

    // Each row is the choice and the palette that the layers of A take from CpalPalettes.ttf.
    [Test]
    [Arguments("default", 0)]
    [Arguments("0", 0)]
    [Arguments("1", 1)]
    [Arguments("2", 2)]
    [Arguments("3", 3)]
    [Arguments("light", 1)]
    [Arguments("dark", 2)]
    [Arguments("4", 0)]
    [Arguments("65535", 0)]
    public async Task ChosenPaletteColorsTheLayers(string choice, int palette)
    {
        await Assert.That(RenderLayerColors("CpalPalettes.ttf", Parse(choice))).IsEquivalentTo(Expected("CpalPalettes.ttf", palette));
    }

    // CpalNoPaletteTypes.ttf flags no palette, so a preference falls back to palette 0, and an index still works.
    [Test]
    [Arguments("light", 0)]
    [Arguments("dark", 0)]
    [Arguments("1", 1)]
    [Arguments("2", 0)]
    public async Task APreferenceNoPaletteSatisfiesFallsBackToPaletteZero(string choice, int palette)
    {
        await Assert.That(RenderLayerColors("CpalNoPaletteTypes.ttf", Parse(choice))).IsEquivalentTo(Expected("CpalNoPaletteTypes.ttf", palette));
    }

    // The layers of a font share their metrics between layouts, so a palette that one layout chooses must not reach another.
    [Test]
    public async Task APaletteDoesNotReachAnotherLayoutOfTheSameFont()
    {
        Font font = new FontCollection().Add(TestFonts.GetPath("CpalPalettes.ttf")).CreateFont(10);

        List<GlyphColor[]> colors = [];
        foreach (ColorPalette palette in new[] { ColorPalette.FromIndex(2), ColorPalette.Default, ColorPalette.Light, ColorPalette.Default })
        {
            colors.Add(Render(font, palette, ColorFontSupport.MicrosoftColrFormat));
        }

        await Assert.That(ToRgba(colors[0])).IsEquivalentTo(Expected("CpalPalettes.ttf", 2));
        await Assert.That(ToRgba(colors[1])).IsEquivalentTo(Expected("CpalPalettes.ttf", 0));
        await Assert.That(ToRgba(colors[2])).IsEquivalentTo(Expected("CpalPalettes.ttf", 1));
        await Assert.That(ToRgba(colors[3])).IsEquivalentTo(Expected("CpalPalettes.ttf", 0));
    }

    [Test]
    public async Task TheRendererParametersGiveTheColorOfTheChosenPalette()
    {
        Font font = new FontCollection().Add(TestFonts.GetPath("CpalPalettes.ttf")).CreateFont(10);
        ColorGlyphRenderer renderer = new();

        TextRenderer.RenderTextTo(renderer, "A", new TextOptions(font) { ColorPalette = ColorPalette.Dark });

        int[][] dark = Expected("CpalPalettes.ttf", 2);
        await Assert.That(renderer.GlyphKeys.Select(k => ToRgba([k.GlyphColor])[0])).IsEquivalentTo(dark);
    }

    [Test]
    public async Task APaletteHasNoEffectWithoutColorFontSupport()
    {
        Font font = new FontCollection().Add(TestFonts.GetPath("CpalPalettes.ttf")).CreateFont(10);

        await Assert.That(Render(font, ColorPalette.Dark, ColorFontSupport.None)).IsEmpty();
    }

    [Test]
    public async Task ThePaletteCopiesWithTheOptions()
    {
        Font font = new FontCollection().Add(TestFonts.GetPath("CpalPalettes.ttf")).CreateFont(10);
        TextOptions options = new(font) { ColorPalette = ColorPalette.FromIndex(2) };

        await Assert.That(new TextOptions(options).ColorPalette).IsEqualTo(ColorPalette.FromIndex(2));
        await Assert.That(new TextOptions(font).ColorPalette).IsEqualTo(ColorPalette.Default);
    }

    [Test]
    public async Task TheChoicesAreValuesThatCompareEqual()
    {
        await Assert.That(default(ColorPalette)).IsEqualTo(ColorPalette.Default);
        await Assert.That(ColorPalette.FromIndex(0) == ColorPalette.Default).IsFalse();
        await Assert.That(ColorPalette.FromIndex(2)).IsEqualTo(ColorPalette.FromIndex(2));
        await Assert.That(ColorPalette.Light != ColorPalette.Dark).IsTrue();
        await Assert.That(ColorPalette.Dark.PreferredType).IsEqualTo(ColorPaletteTypes.UsableWithDarkBackground);
        await Assert.That(ColorPalette.FromIndex(3).Index).IsEqualTo(3);
        await Assert.That(ColorPalette.Default.Index).IsNull();
        await Assert.That(() => ColorPalette.FromIndex(-1)).Throws<ArgumentOutOfRangeException>();
    }

    // The offsets of a hostile font point anywhere. The type, label and entry label arrays are optional, so an array that
    // does not fit in the table is absent and the colors still load.
    [Test]
    [Arguments(0xFFFFFFF0u)]
    [Arguments(0x7FFFFFFFu)]
    [Arguments(0u)]
    public async Task AnArrayOutsideTheTableIsAbsent(uint offset)
    {
        byte[] data = File.ReadAllBytes(TestFonts.GetPath("CpalPalettes.ttf"));
        int cpal = FindTable(data, "CPAL");
        int arrays = cpal + 12 + (4 * 2);
        for (int i = 0; i < 3; i++)
        {
            WriteUInt32(data, arrays + (i * 4), offset);
        }

        FontMetrics metrics = new FontCollection().Add(new MemoryStream(data)).CreateFont(10).FontMetrics;

        await Assert.That(metrics.GetColorPalettes().Count).IsEqualTo(4);
        await Assert.That(metrics.GetColorPalettes().Select(p => p.Types)).IsEquivalentTo(Enumerable.Repeat(ColorPaletteTypes.None, 4));
        await Assert.That(metrics.GetColorPalettes().Select(p => p.Name)).IsEquivalentTo(new string?[4]);
        await Assert.That(metrics.GetColorPaletteEntryNames()).IsEquivalentTo(new string?[2]);
    }

    // A palette whose color records are not all in the table takes the colors of palette 0, entry by entry. The listing and
    // the renderer follow the one rule, so the list shows what the renderer draws.
    [Test]
    public async Task APaletteWhoseColorRecordsAreOutsideTheTableTakesTheColorsOfPaletteZero()
    {
        byte[] data = File.ReadAllBytes(TestFonts.GetPath("CpalPalettes.ttf"));
        int cpal = FindTable(data, "CPAL");

        // colorRecordIndices[1] points past the last color record.
        data[cpal + 12 + 2] = 0xFF;
        data[cpal + 12 + 3] = 0xF0;
        Font font = new FontCollection().Add(new MemoryStream(data)).CreateFont(10);

        int[][] palette0 = Expected("CpalPalettes.ttf", 0);
        await Assert.That(ToRgba(Render(font, ColorPalette.FromIndex(1), ColorFontSupport.MicrosoftColrFormat))).IsEquivalentTo(palette0);
        await Assert.That(ToRgba(font.FontMetrics.GetColorPalettes()[1].Colors.ToArray())).IsEquivalentTo(palette0);
    }

    // numColorRecords and offsetFirstColorRecord of a hostile font point anywhere, and the records are not in the table.
    [Test]
    [Arguments(0xFFFFFFF0u, 8)]
    [Arguments(0x7FFFFFFFu, 8)]
    [Arguments(0u, 0xFFFF)]
    [Arguments(0x0000FFF0u, 8)]
    public async Task ColorRecordsOutsideTheTableGiveNoColors(uint offset, int numColorRecords)
    {
        byte[] data = File.ReadAllBytes(TestFonts.GetPath("CpalPalettes.ttf"));
        int cpal = FindTable(data, "CPAL");
        data[cpal + 6] = (byte)(numColorRecords >> 8);
        data[cpal + 7] = (byte)numColorRecords;
        WriteUInt32(data, cpal + 8, offset == 0 ? (uint)data.Length : offset);

        Font font = new FontCollection().Add(new MemoryStream(data)).CreateFont(10);

        await Assert.That(font.FontMetrics.GetColorPalettes().Count).IsEqualTo(4);
        await Assert.That(font.FontMetrics.GetColorPalettes().SelectMany(p => p.Colors).Select(c => (int)c.Alpha)).IsEquivalentTo(new int[8]);
        await Assert.That(Render(font, ColorPalette.FromIndex(1), ColorFontSupport.MicrosoftColrFormat)).IsEmpty();
    }

    // A table of a version after 1 starts with the fields of version 1, so its arrays are read.
    [Test]
    public async Task ALaterVersionHasTheVersion1Arrays()
    {
        byte[] data = File.ReadAllBytes(TestFonts.GetPath("CpalPalettes.ttf"));
        int cpal = FindTable(data, "CPAL");
        data[cpal + 1] = 2;

        FontMetrics metrics = new FontCollection().Add(new MemoryStream(data)).CreateFont(10).FontMetrics;

        await Assert.That(metrics.GetColorPalettes().Select(p => (int)p.Types)).IsEquivalentTo(HarfBuzz["CpalPalettes.ttf"].Flags);
    }

    private static ColorPalette Parse(string choice) => choice switch
    {
        "default" => ColorPalette.Default,
        "light" => ColorPalette.Light,
        "dark" => ColorPalette.Dark,
        _ => ColorPalette.FromIndex(int.Parse(choice, CultureInfo.InvariantCulture)),
    };

    private static string? ExpectedName(FontDescription description, int? id)
    {
        if (id is null or 0xFFFF)
        {
            return null;
        }

        string name = description.GetNameById(CultureInfo.InvariantCulture, (KnownNameIds)id.Value);
        return name.Length == 0 ? null : name;
    }

    private static int[][] Expected(string fileName, int palette)
        => HarfBuzz[fileName].Colors[palette].Select(c => c.Select(v => v).ToArray()).ToArray();

    private static int[][] RenderLayerColors(string fileName, ColorPalette palette)
    {
        Font font = new FontCollection().Add(TestFonts.GetPath(fileName)).CreateFont(10);
        return ToRgba(Render(font, palette, ColorFontSupport.MicrosoftColrFormat));
    }

    private static GlyphColor[] Render(Font font, ColorPalette palette, ColorFontSupport support)
    {
        ColorGlyphRenderer renderer = new();
        TextRenderer.RenderTextTo(renderer, "A", new TextOptions(font) { ColorPalette = palette, ColorFontSupport = support });
        return renderer.Colors.ToArray();
    }

    private static int[][] ToRgba(GlyphColor[] colors)
        => colors.Select(c => new int[] { c.Red, c.Green, c.Blue, c.Alpha }).ToArray();

    private static int FindTable(byte[] data, string tag)
    {
        int numTables = (data[4] << 8) | data[5];
        for (int i = 0; i < numTables; i++)
        {
            int record = 12 + (i * 16);
            if (System.Text.Encoding.ASCII.GetString(data, record, 4) == tag)
            {
                return (data[record + 8] << 24) | (data[record + 9] << 16) | (data[record + 10] << 8) | data[record + 11];
            }
        }

        throw new InvalidOperationException(tag);
    }

    private static void WriteUInt32(byte[] data, int offset, uint value)
    {
        data[offset] = (byte)(value >> 24);
        data[offset + 1] = (byte)(value >> 16);
        data[offset + 2] = (byte)(value >> 8);
        data[offset + 3] = (byte)value;
    }

    private sealed class Reference
    {
        public JsonElement[][] Rows { get; set; } = [];
    }

    private sealed class HarfBuzzPalettes
    {
        public int Count { get; set; }

        public int[] Flags { get; set; } = [];

        public int?[] NameIds { get; set; } = [];

        public int?[] EntryNameIds { get; set; } = [];

        public int[][][] Colors { get; set; } = [];
    }
}
