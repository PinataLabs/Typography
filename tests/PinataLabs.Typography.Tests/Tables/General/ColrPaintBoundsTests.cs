// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using PinataLabs.Typography.Tables.General.Colr;

namespace PinataLabs.Typography.Tests.Tables.General;

/// <summary>
/// The bounds of a COLR version 1 glyph are the extents that HarfBuzz gives for each glyph of ColrPaint.ttf: the clip box
/// when the glyph has one, and otherwise the box that its paint graph draws in. tests/tools/generate_colr_paint_reference.py
/// writes the font and the reference.
/// </summary>
public class ColrPaintBoundsTests
{
    // HarfBuzz gives integer extents, and the pass works in floats.
    private const double Tolerance = 1.0;

    private static readonly JsonDocument Reference = JsonDocument.Parse(File.ReadAllText(TestFonts.GetPath("ColrPaint.harfbuzz.json")));

    public static IEnumerable<Func<string>> Glyphs()
        => Reference.RootElement.GetProperty("glyphs").EnumerateObject().Select<JsonProperty, Func<string>>(glyph => () => glyph.Name);

    [Test]
    [MethodDataSource(nameof(Glyphs))]
    public async Task EachGlyphHasTheExtentsOfHarfBuzz(string glyphId)
    {
        JsonElement expected = Reference.RootElement.GetProperty("glyphs").GetProperty(glyphId).GetProperty("extents");
        StreamFontMetrics font = StreamFontMetrics.LoadFont(TestFonts.GetPath("ColrPaint.ttf"));

        bool found = font.TryGetColrPaintBounds(ushort.Parse(glyphId), out Bounds bounds);

        await Assert.That(found).IsTrue();
        double[] box = [.. expected.EnumerateArray().Select(value => value.GetDouble())];
        await Assert.That(Math.Abs(bounds.Min.X - box[0])).IsLessThanOrEqualTo(Tolerance);
        await Assert.That(Math.Abs(bounds.Min.Y - box[1])).IsLessThanOrEqualTo(Tolerance);
        await Assert.That(Math.Abs(bounds.Max.X - box[2])).IsLessThanOrEqualTo(Tolerance);
        await Assert.That(Math.Abs(bounds.Max.Y - box[3])).IsLessThanOrEqualTo(Tolerance);
    }

    [Test]
    public async Task ABareFillCountsAsTheBaseOutlineAndTheClippedPaintsAreKept()
    {
        // HarfBuzz paints nothing for a bare fill outside any clip, so this is tested on the painter alone.
        ColrBoundsPainter painter = new(_ => new Bounds(100, 100, 200, 300), new Bounds(0, 0, 50, 60));
        painter.FillSolid(default);
        painter.PushClipGlyph(1, System.Numerics.Matrix3x2.CreateTranslation(1000, 0));
        painter.FillSolid(default);
        painter.PopClip();

        bool found = painter.TryGetBounds(out Bounds bounds);

        await Assert.That(found).IsTrue();
        await Assert.That(bounds).IsEqualTo(new Bounds(0, 0, 1200, 300));
    }

    [Test]
    public async Task ABareFillOfAGlyphWithoutAnOutlineAddsNothing()
    {
        ColrBoundsPainter painter = new(_ => new Bounds(100, 100, 200, 300), Bounds.Empty);
        painter.FillSolid(default);

        await Assert.That(painter.TryGetBounds(out _)).IsFalse();
    }

    [Test]
    public async Task AGlyphWithoutAPaintGraphHasNoPaintBounds()
    {
        StreamFontMetrics font = StreamFontMetrics.LoadFont(TestFonts.GetPath("ColrPaint.ttf"));

        // Glyph 1 is the base shape that the paints draw with, and it has no record in the BaseGlyphList.
        await Assert.That(font.TryGetColrPaintBounds(1, out _)).IsFalse();
        await Assert.That(font.TryGetColrPaintBounds(ushort.MaxValue, out _)).IsFalse();
    }

    [Test]
    public async Task AFontWithoutColrHasNoPaintBounds()
    {
        StreamFontMetrics font = StreamFontMetrics.LoadFont(TestFonts.GetPath("OpenSans-Regular.ttf"));

        await Assert.That(font.TryGetColrPaintBounds(1, out _)).IsFalse();
    }

    [Test]
    public async Task TheBoundsAreComputedOnce()
    {
        StreamFontMetrics font = StreamFontMetrics.LoadFont(TestFonts.GetPath("ColrPaint.ttf"));
        ushort glyph = GlyphNamed("noclip_transform");

        bool first = font.TryGetColrPaintBounds(glyph, out Bounds a);
        bool second = font.TryGetColrPaintBounds(glyph, out Bounds b);

        await Assert.That(first).IsTrue();
        await Assert.That(second).IsTrue();
        await Assert.That(b).IsEqualTo(a);
    }

    private static ushort GlyphNamed(string name)
        => ushort.Parse(Reference.RootElement.GetProperty("glyphs").EnumerateObject().First(glyph => glyph.Value.GetProperty("name").GetString() == name).Name);
}
