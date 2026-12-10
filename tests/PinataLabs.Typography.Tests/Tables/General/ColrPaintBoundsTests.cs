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

    // HarfBuzz gives these two a box that is not the one of what they draw. A clip of a glyph that has no outline has the void
    // extents of hb_extents_t, which its transform turns into the box from (-1, -1) to (0, 0), and that box is part of what the
    // glyph draws. The two have tests of their own below.
    private static readonly HashSet<string> EmptyOutlineClips = ["noclip_empty_clip", "noclip_empty_clip_beside"];

    public static IEnumerable<Func<string>> Glyphs()
        => Reference.RootElement.GetProperty("glyphs").EnumerateObject()
            .Where(glyph => !EmptyOutlineClips.Contains(glyph.Value.GetProperty("name").GetString()!))
            .Select<JsonProperty, Func<string>>(glyph => () => glyph.Name);

    [Test]
    [MethodDataSource(nameof(Glyphs))]
    public async Task EachGlyphHasTheExtentsOfHarfBuzz(string glyphId)
    {
        JsonElement expected = Reference.RootElement.GetProperty("glyphs").GetProperty(glyphId).GetProperty("extents");
        StreamFontMetrics font = StreamFontMetrics.LoadFont(TestFonts.GetPath("ColrPaint.ttf"));
        double[] box = [.. expected.EnumerateArray().Select(value => value.GetDouble())];

        bool found = font.TryGetColrPaintBounds(ushort.Parse(glyphId), out Bounds bounds);

        // HarfBuzz gives a box of no area for a glyph that draws nothing, which has no bounds here.
        if (box[0] >= box[2] || box[1] >= box[3])
        {
            await Assert.That(found).IsFalse();
            return;
        }

        await Assert.That(found).IsTrue();
        await Assert.That(Math.Abs(bounds.Min.X - box[0])).IsLessThanOrEqualTo(Tolerance);
        await Assert.That(Math.Abs(bounds.Min.Y - box[1])).IsLessThanOrEqualTo(Tolerance);
        await Assert.That(Math.Abs(bounds.Max.X - box[2])).IsLessThanOrEqualTo(Tolerance);
        await Assert.That(Math.Abs(bounds.Max.Y - box[3])).IsLessThanOrEqualTo(Tolerance);
    }

    [Test]
    public async Task AClipOfAGlyphWithoutAnOutlineDrawsNothingAndDoesNotTakeTheBoxOfNotdef()
    {
        StreamFontMetrics font = StreamFontMetrics.LoadFont(TestFonts.GetPath("ColrPaint.ttf"));

        // .notdef of the font has an outline from (-200, -200) to (1300, 1300), and the glyph that is clipped by has none.
        bool alone = font.TryGetColrPaintBounds(GlyphNamed("noclip_empty_clip"), out _);
        bool beside = font.TryGetColrPaintBounds(GlyphNamed("noclip_empty_clip_beside"), out Bounds bounds);

        await Assert.That(alone).IsFalse();
        await Assert.That(beside).IsTrue();
        await Assert.That(bounds).IsEqualTo(new Bounds(100, 100, 900, 900));
    }

    [Test]
    public async Task AGlyphWithABaseRecordPastTheGlyphCountHasNoPaintBounds()
    {
        StreamFontMetrics font = StreamFontMetrics.LoadFont(TestFonts.GetPath("ColrPaint.ttf"));

        // The font has a base glyph record for glyph 60000, and 150 glyphs.
        await Assert.That(font.TryGetColrPaintBounds(60000, out _)).IsFalse();
    }

    [Test]
    public async Task APainterClipOfAnEmptyOutlineIsEmptyWhereverTheTransformPutsIt()
    {
        ColrBoundsPainter painter = new(_ => Bounds.Empty, Bounds.Empty);
        painter.PushClipGlyph(1, System.Numerics.Matrix3x2.CreateTranslation(300, 200));
        painter.FillSolid(default);
        painter.PopClip();

        await Assert.That(painter.TryGetBounds(out _)).IsFalse();
    }

    [Test]
    public async Task APainterClipOfNoAreaIsEmpty()
    {
        // HarfBuzz takes a box with xMin at xMax, or yMin at yMax, as empty (hb_extents_t::is_empty).
        ColrBoundsPainter painter = new(_ => new Bounds(100, 100, 100, 900), new Bounds(0, 0, 50, 60));
        painter.PushClipGlyph(1, System.Numerics.Matrix3x2.Identity);
        painter.FillSolid(default);
        painter.PopClip();
        painter.PushClipBox(new ColrClipBox(0, 500, 800, 500), System.Numerics.Matrix3x2.Identity);
        painter.FillSolid(default);
        painter.PopClip();

        await Assert.That(painter.TryGetBounds(out _)).IsFalse();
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

    [Test]
    public async Task TheMeasuredBoundsOfAGlyphAreItsClipBoxWhereverItsOutlineIsEmpty()
    {
        Font font = new FontCollection().Add(TestFonts.GetPath("ColrPaint.ttf")).CreateFont(100);
        TextOptions options = new(font);

        // bare_solid has no outline, and the clip box from (-100, -100) to (1100, 1100) of a 1000 unit em, drawn at 100 pixels.
        string text = char.ConvertFromUtf32(0xE000 + (GlyphNamed("bare_solid") - 4));
        bool measured = TextMeasurer.TryMeasureCharacterBounds(text, options, out ReadOnlySpan<GlyphBounds> characters);
        int count = characters.Length;
        FontRectangle one = characters[0].Bounds;
        FontRectangle all = TextMeasurer.MeasureBounds(text, options);

        await Assert.That(measured).IsTrue();
        await Assert.That(count).IsEqualTo(1);
        await Assert.That(one.Width).IsEqualTo(120F).Within(0.5F);
        await Assert.That(one.Height).IsEqualTo(120F).Within(0.5F);
        await Assert.That(all.Width).IsEqualTo(120F).Within(0.5F);
        await Assert.That(all.Height).IsEqualTo(120F).Within(0.5F);
    }

    private static ushort GlyphNamed(string name)
        => ushort.Parse(Reference.RootElement.GetProperty("glyphs").EnumerateObject().First(glyph => glyph.Value.GetProperty("name").GetString() == name).Name);
}
