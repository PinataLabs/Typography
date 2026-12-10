// Copyright (c) Six Labors.
// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using PinataLabs.Typography.Unicode;

namespace PinataLabs.Typography.Tests;

public class FontCodePointsTests
{
    [Test]
    public async Task TtfTest()
    {
        var collection = new FontCollection();
        FontFamily family = collection.Add(TestFonts.SimpleFontFile);
        Font font = family.CreateFont(12);

        IReadOnlyList<CodePoint> codePoints = font.FontMetrics.GetAvailableCodePoints();
        IEnumerable<int> codePointValues = codePoints.Select(x => x.Value);

        // The font reads its (3,10) subtable, which maps these seven code points; its (1,0) and (3,1) subtables are not read.
        await Assert.That(codePoints.Count).IsEqualTo(7);

        // Compare with https://fontdrop.info/
        await Assert.That(codePointValues).Contains(0x0000);
        await Assert.That(codePointValues).Contains(0x000D);
        await Assert.That(codePointValues).Contains(0x0020);
        await Assert.That(codePointValues).Contains(0x0041);
        await Assert.That(codePointValues).Contains(0x0042);
        await Assert.That(codePointValues).Contains(0x0061);
        await Assert.That(codePointValues).Contains(0x0062);

        HashSet<int> glyphIds = new();
        foreach (CodePoint codePoint in codePoints)
        {
            await Assert.That(font.TryGetGlyphs(codePoint, out IReadOnlyList<Glyph>? glyphs)).IsTrue();
            foreach (Glyph glyph in glyphs!)
            {
                glyphIds.Add(glyph.GlyphMetrics.GlyphId);
            }
        }

        // Each code point maps to a glyph of its own, none to .notdef.
        await Assert.That(glyphIds.Count).IsEqualTo(7);
    }

    // The format 4 subtable ends with a 0xFFFF segment that maps no glyph, and the symbol remap makes U+0041 and U+0042 map one.
    [Test]
    public async Task FormatFourSubtableListsOnlyCodePointsWithAGlyph()
    {
        FontFamily family = new FontCollection().Add(TestFonts.GetPath("CMapSubTableOrderSymbolOnly.ttf"));
        Font font = family.CreateFont(12);

        int[] codePoints = [.. font.FontMetrics.GetAvailableCodePoints().Select(x => x.Value)];

        await Assert.That(codePoints).IsEquivalentTo(new[] { 0x41, 0x42, 0xF041, 0xF042, 0xF141 });
        foreach (int codePoint in codePoints)
        {
            await Assert.That(font.TryGetGlyphs(new CodePoint(codePoint), out _)).IsTrue();
        }
    }

    // A format 0 subtable has 256 entries, and a Macintosh subtable is indexed by Mac Roman, not Unicode.
    [Test]
    public async Task MacRomanSubtableListsUnicodeCodePointsWithAGlyph()
    {
        FontFamily family = new FontCollection().Add(TestFonts.GetPath("CMapSubTableOrderMacRomanOnly.ttf"));
        Font font = family.CreateFont(12);

        int[] codePoints = [.. font.FontMetrics.GetAvailableCodePoints().Select(x => x.Value)];

        await Assert.That(codePoints).IsEquivalentTo(new[] { 0x41, 0xE9, 0x20AC });
    }

    [Test]
    public async Task WoffTest()
    {
        var collection = new FontCollection();
        FontFamily family = collection.Add(TestFonts.SimpleFontFileWoff);
        Font font = family.CreateFont(12);

        IReadOnlyList<CodePoint> codePoints = font.FontMetrics.GetAvailableCodePoints();
        IEnumerable<int> codePointValues = codePoints.Select(x => x.Value);

        // The font reads its (3,10) subtable, which maps these seven code points; its (1,0) and (3,1) subtables are not read.
        await Assert.That(codePoints.Count).IsEqualTo(7);

        // Compare with https://fontdrop.info/
        await Assert.That(codePointValues).Contains(0x0000);
        await Assert.That(codePointValues).Contains(0x000D);
        await Assert.That(codePointValues).Contains(0x0020);
        await Assert.That(codePointValues).Contains(0x0041);
        await Assert.That(codePointValues).Contains(0x0042);
        await Assert.That(codePointValues).Contains(0x0061);
        await Assert.That(codePointValues).Contains(0x0062);

        HashSet<int> glyphIds = new();
        foreach (CodePoint codePoint in codePoints)
        {
            await Assert.That(font.TryGetGlyphs(codePoint, out IReadOnlyList<Glyph>? glyphs)).IsTrue();
            foreach (Glyph glyph in glyphs!)
            {
                glyphIds.Add(glyph.GlyphMetrics.GlyphId);
            }
        }

        // Each code point maps to a glyph of its own, none to .notdef.
        await Assert.That(glyphIds.Count).IsEqualTo(7);
    }
}
