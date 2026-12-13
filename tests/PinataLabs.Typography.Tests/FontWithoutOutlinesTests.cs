// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace PinataLabs.Typography.Tests;

/// <summary>
/// HarfBuzz shapes a font that has no 'glyf', 'CFF ' or 'CFF2' table (#269), such as a bitmap font or PingFang of macOS,
/// which keeps its outlines in Apple's 'hvgl' table. The fonts here are copies of test fonts with tables renamed.
/// </summary>
public class FontWithoutOutlinesTests
{
    public static IEnumerable<Func<(string Font, string OutlineTable)>> Fonts()
    {
        yield return () => (TestFonts.OpenSansFile, "glyf");
        yield return () => (TestFonts.NotoSansKRRegular, "CFF ");
    }

    [Test]
    [MethodDataSource(nameof(Fonts))]
    public async Task FontWithoutOutlines_ShapesAsTheFontWithOutlines(string font, string outlineTable)
    {
        Font withOutlines = new FontCollection().Add(font).CreateFont(12);
        string path = WriteWithTablesRenamed(font, outlineTable);
        try
        {
            Font withoutOutlines = new FontCollection().Add(path).CreateFont(12);

            await Assert.That(TextShaper.Shape(withoutOutlines, "Hello")).IsEquivalentTo(TextShaper.Shape(withOutlines, "Hello"));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Test]
    [MethodDataSource(nameof(Fonts))]
    public async Task FontWithoutOutlines_DrawsNothing(string font, string outlineTable)
    {
        string path = WriteWithTablesRenamed(font, outlineTable);
        try
        {
            TextOptions options = new(new FontCollection().Add(path).CreateFont(12));
            GlyphRenderer renderer = new();

            TextRenderer.RenderTextTo(renderer, "Hello", options);
            FontRectangle bounds = TextMeasurer.MeasureBounds("Hello", options);
            FontRectangle advance = TextMeasurer.MeasureAdvance("Hello", options);

            // As for a space, the bounds of a glyph without an outline span its advance on the baseline. MeasureAdvance rounds.
            await Assert.That(renderer.GlyphKeys).Count().IsEqualTo(5);
            await Assert.That(renderer.ControlPoints).IsEmpty();
            await Assert.That(advance.Width).IsGreaterThan(0);
            await Assert.That(bounds.Width).IsEqualTo(advance.Width).Within(1F);
            await Assert.That(bounds.Height).IsEqualTo(0);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Test]
    public async Task CollectionWithoutOutlines_Loads()
    {
        string path = WriteWithTablesRenamed(TestFonts.SimpleTrueTypeCollection, "glyf");
        try
        {
            IEnumerable<FontFamily> families = new FontCollection().AddCollection(path);

            await Assert.That(families).IsNotEmpty();
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Test]
    public async Task SystemFonts_FontWithoutOutlines_IsListed()
    {
        string font = WriteWithTablesRenamed(TestFonts.SimpleFontFile, "glyf");
        try
        {
            FontCollection fonts = SystemFontCollection.CreateSystemFontCollection([TestFonts.OpenSansFile, font], []);

            await Assert.That(fonts.Families.Count()).IsEqualTo(2);
        }
        finally
        {
            File.Delete(font);
        }
    }

    [Test]
    public async Task FontWithAppleTrueTypeVersion_DrawsItsOutlines()
    {
        byte[] data = File.ReadAllBytes(TestFonts.OpenSansFile);
        Encoding.ASCII.GetBytes("true").CopyTo(data, 0);
        GlyphRenderer renderer = new();

        TextRenderer.RenderTextTo(renderer, "Hello", new TextOptions(new FontCollection().Add(new MemoryStream(data)).CreateFont(12)));

        await Assert.That(renderer.ControlPoints).IsNotEmpty();
    }

    [Test]
    public async Task FontWithoutHorizontalMetrics_AdvancesHalfAnEm()
    {
        string path = WriteWithTablesRenamed(TestFonts.OpenSansFile, "glyf", "hhea", "hmtx");
        try
        {
            Font font = new FontCollection().Add(path).CreateFont(12);

            ShapedGlyph[] glyphs = TextShaper.Shape(font, "Hello");

            await Assert.That(glyphs.Select(x => x.XAdvance)).IsEquivalentTo(Enumerable.Repeat(font.FontMetrics.UnitsPerEm / 2, 5));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Test]
    [MethodDataSource(nameof(Fonts))]
    public async Task FontProgramAndSubsetter_FontWithoutOutlines_Throw(string font, string outlineTable)
    {
        string path = WriteWithTablesRenamed(font, outlineTable);
        try
        {
            byte[] data = File.ReadAllBytes(path);

            await Assert.That(() => FontProgram.Load(data)).Throws<InvalidFontFileException>();
            await Assert.That(() => FontSubsetter.Subset(data, [0])).Throws<InvalidFontFileException>();
        }
        finally
        {
            File.Delete(path);
        }
    }

    // Renames tables of each face of a font or font collection to tags that no reader knows, in a new temporary file.
    private static string WriteWithTablesRenamed(string source, params string[] tables)
    {
        byte[] data = File.ReadAllBytes(source);
        int[] faces = BinaryPrimitives.ReadUInt32BigEndian(data) == 0x74746366
            ? Enumerable.Range(0, (int)BinaryPrimitives.ReadUInt32BigEndian(data.AsSpan(8)))
                .Select(i => (int)BinaryPrimitives.ReadUInt32BigEndian(data.AsSpan(12 + (i * 4))))
                .ToArray()
            : [0];

        int renamed = 0;
        foreach (int face in faces)
        {
            int tableCount = BinaryPrimitives.ReadUInt16BigEndian(data.AsSpan(face + 4));
            for (int i = 0; i < tableCount; i++)
            {
                Span<byte> record = data.AsSpan(face + 12 + (i * 16), 4);
                int index = Array.IndexOf(tables, Encoding.ASCII.GetString(record));
                if (index >= 0)
                {
                    Encoding.ASCII.GetBytes($"zz{index:D2}").CopyTo(record);
                    renamed++;
                }
            }
        }

        if (renamed != faces.Length * tables.Length)
        {
            throw new InvalidOperationException($"{source} has {renamed} of the {tables.Length} tables for {faces.Length} faces.");
        }

        string path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + Path.GetExtension(source));
        File.WriteAllBytes(path, data);
        return path;
    }
}
