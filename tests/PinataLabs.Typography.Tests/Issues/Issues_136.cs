// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace PinataLabs.Typography.Tests.Issues;

/// <summary>
/// The PingFang fonts of macOS keep their outlines in Apple's 'hvgl' table and have no 'glyf', 'CFF ' or 'CFF2' table.
/// The system fonts leave out such a font, so fallback never picks a font that draws nothing, but a caller can still
/// add one. The fonts here are copies of test fonts with the outline table renamed.
/// </summary>
public class Issues_136
{
    public static IEnumerable<Func<(string Font, string OutlineTable)>> Fonts()
    {
        yield return () => (TestFonts.SimpleFontFile, "glyf");
        yield return () => (TestFonts.NotoSansKRRegular, "CFF ");
        yield return () => (TestFonts.SimpleTrueTypeCollection, "glyf");
    }

    [Test]
    [MethodDataSource(nameof(Fonts))]
    public async Task SystemFonts_FontWithoutOutlines_IsAbsent(string font, string outlineTable)
    {
        string path = FontWithoutOutlinesTests.WriteWithTablesRenamed(font, outlineTable);
        try
        {
            FontCollection fonts = SystemFontCollection.CreateSystemFontCollection([TestFonts.OpenSansFile, path], []);

            await Assert.That(fonts.Families.Select(x => x.Name)).IsEquivalentTo(["Open Sans"]);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Test]
    public async Task FontCollection_FontWithoutOutlines_IsAddedAndShapes()
    {
        string path = FontWithoutOutlinesTests.WriteWithTablesRenamed(TestFonts.OpenSansFile, "glyf");
        try
        {
            Font font = new FontCollection().Add(path).CreateFont(12);

            ShapedGlyph[] glyphs = TextShaper.Shape(font, "Hello");

            await Assert.That(glyphs.Length).IsEqualTo(5);
            await Assert.That(glyphs.All(x => x.GlyphId != 0 && x.XAdvance > 0)).IsTrue();
        }
        finally
        {
            File.Delete(path);
        }
    }
}
