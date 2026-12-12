// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using System.Threading.Tasks;
using PinataLabs.Typography.Tables.AdvancedTypographic;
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

    // Each glyph at each instance of the reference, which the generator measures with HarfBuzz at two sets of axis values.
    public static IEnumerable<Func<(int Instance, string Glyph)>> InstanceGlyphs()
        => Reference.RootElement.GetProperty("instances").EnumerateArray().SelectMany((instance, index) => instance.GetProperty("glyphs").EnumerateObject()
            .Where(glyph => !EmptyOutlineClips.Contains(glyph.Value.GetProperty("name").GetString()!))
            .Select<JsonProperty, Func<(int Instance, string Glyph)>>(glyph => () => (index, glyph.Name)));

    [Test]
    [MethodDataSource(nameof(Glyphs))]
    public async Task EachGlyphHasTheExtentsOfHarfBuzz(string glyphId)
        => await CheckExtents(Reference.RootElement.GetProperty("glyphs").GetProperty(glyphId).GetProperty("extents"), glyphId, StreamFontMetrics.LoadFont(TestFonts.GetPath("ColrPaint.ttf")));

    [Test]
    [MethodDataSource(nameof(InstanceGlyphs))]
    public async Task EachGlyphHasTheExtentsOfHarfBuzzAtAnInstance(int instance, string glyphId)
    {
        JsonElement reference = Reference.RootElement.GetProperty("instances")[instance];

        await CheckExtents(reference.GetProperty("glyphs").GetProperty(glyphId).GetProperty("extents"), glyphId, InstanceOf(instance));
    }

    private static async Task CheckExtents(JsonElement expected, string glyphId, StreamFontMetrics font)
    {
        double[] box = [.. expected.EnumerateArray().Select(value => value.GetDouble())];

        bool found = font.TryGetColrPaintBounds(ushort.Parse(glyphId), out Bounds bounds);

        // HarfBuzz gives a box of no area for a glyph that draws nothing, which has no bounds here.
        if (box[0] == box[2] || box[1] == box[3])
        {
            await Assert.That(found).IsFalse();
            return;
        }

        // An inverted clip box is the extents as it is, and the bounds hold the same corners.
        await Assert.That(found).IsTrue();
        await Assert.That(Math.Abs(bounds.Min.X - Math.Min(box[0], box[2]))).IsLessThanOrEqualTo(Tolerance);
        await Assert.That(Math.Abs(bounds.Min.Y - Math.Min(box[1], box[3]))).IsLessThanOrEqualTo(Tolerance);
        await Assert.That(Math.Abs(bounds.Max.X - Math.Max(box[0], box[2]))).IsLessThanOrEqualTo(Tolerance);
        await Assert.That(Math.Abs(bounds.Max.Y - Math.Max(box[1], box[3]))).IsLessThanOrEqualTo(Tolerance);
    }

    [Test]
    public async Task TheBoundsOfAGlyphWithoutAClipBoxFollowTheVariedOutline()
    {
        // The outline of glyph 150 moves with the first region by (-50, -30), (-50, 70), (100, 60) and (100, -40), so at A = 1000 its
        // points are (50, 70), (50, 970), (1000, 960) and (1000, 60). The glyph has no clip box, so its bounds are those of the outline.
        ushort glyph = GlyphNamed("noclip_varied_outline");

        bool atDefault = StreamFontMetrics.LoadFont(TestFonts.GetPath("ColrPaint.ttf")).TryGetColrPaintBounds(glyph, out Bounds defaultBounds);
        bool atInstance = InstanceOf(0).TryGetColrPaintBounds(glyph, out Bounds instanceBounds);

        await Assert.That(atDefault).IsTrue();
        await AssertBounds(defaultBounds, 100, 100, 900, 900);
        await Assert.That(atInstance).IsTrue();
        await AssertBounds(instanceBounds, 50, 60, 1000, 970);
    }

    [Test]
    public async Task TheBoundsOfAGlyphWithoutAClipBoxFollowTheVariedTransform()
    {
        // VarTranslate moves the clip of the box glyph from (120, -80) to (140, -110) at A = 1000, and the box is (100, 100) to (900, 900).
        bool found = InstanceOf(0).TryGetColrPaintBounds(GlyphNamed("noclip_varied_translate"), out Bounds bounds);

        await Assert.That(found).IsTrue();
        await AssertBounds(bounds, 240, -10, 1040, 790);
    }

    [Test]
    public async Task AClipBoxOfFormat2GrowsToWholeUnitsAtAnInstance()
    {
        // The box (-100, -100, 1100, 1100) has the deltas (40, 0, 11), (-20, 15, 0), (100, 0, 21) and (-60, 0, 31) for the three
        // regions. At A = 500 and B = -250 the scalars are 0.5, 0.5 and 0.25, so the box is (-77.25, -102.5, 1155.25, 1077.75), and it
        // grows to whole units, as HarfBuzz gives it.
        ushort glyph = GlyphNamed("varied_clip");

        bool atDefault = StreamFontMetrics.LoadFont(TestFonts.GetPath("ColrPaint.ttf")).TryGetColrPaintBounds(glyph, out Bounds defaultBounds);
        bool atFirst = InstanceOf(0).TryGetColrPaintBounds(glyph, out Bounds first);
        bool atSecond = InstanceOf(1).TryGetColrPaintBounds(glyph, out Bounds second);

        await Assert.That(atDefault).IsTrue();
        await AssertBounds(defaultBounds, -100, -100, 1100, 1100);
        await Assert.That(atFirst).IsTrue();
        await AssertBounds(first, -60, -120, 1200, 1040);
        await Assert.That(atSecond).IsTrue();
        await AssertBounds(second, -78, -103, 1156, 1078);
    }

    [Test]
    public async Task TheBoundsOfAVariableInstanceAreWhatItsGlyphIsPaintedIn()
    {
        // The measured box, the box that the renderer is told and the clip that the paint draws through are one box at an instance.
        Font font = InstanceFontOf(0);
        TextOptions options = new(font);
        string text = char.ConvertFromUtf32(0xE000 + GlyphNamed("noclip_varied_outline") - 4);
        RecordingPaintGlyphRenderer renderer = new();

        FontRectangle measured = TextMeasurer.MeasureBounds(text, options);
        foreach (GlyphLayout glyph in TextLayout.GenerateLayout(text.AsSpan(), options))
        {
            glyph.Glyph.RenderTo(renderer, Vector2.Zero, Vector2.Zero, glyph.LayoutMode, options);
        }

        Vector2[] clip = ((List<Vector2[]>)renderer.Events.First(e => (string)e[0] == "clipPath")[1]).Single();
        float width = clip.Max(p => p.X) - clip.Min(p => p.X);
        float height = clip.Max(p => p.Y) - clip.Min(p => p.Y);

        // At 100 points and 72 dpi a font unit is a tenth of a pixel, and the box is 950 by 910 units.
        await Assert.That(width).IsEqualTo(95F).Within(0.01F);
        await Assert.That(height).IsEqualTo(91F).Within(0.01F);
        await Assert.That(measured.Width).IsEqualTo(width).Within(0.01F);
        await Assert.That(measured.Height).IsEqualTo(height).Within(0.01F);
    }

    [Test]
    [MethodDataSource(nameof(Glyphs))]
    public async Task AnInstanceAtTheDefaultCoordinatesHasTheBoundsOfTheFace(string glyphId)
    {
        StreamFontMetrics face = StreamFontMetrics.LoadFont(TestFonts.GetPath("ColrPaint.ttf"));
        Font font = new FontCollection().Add(TestFonts.GetPath("ColrPaint.ttf")).CreateFont(100, FontStyle.Regular, [new FontVariation(Tag.Parse("VARA"), 0), new FontVariation(Tag.Parse("VARB"), 0)]);
        FontMetrics atDefault = font.FontMetrics;

        bool faceFound = face.TryGetColrPaintBounds(ushort.Parse(glyphId), out Bounds expected);
        bool found = atDefault.TryGetColrPaintBounds(ushort.Parse(glyphId), out Bounds actual);

        await Assert.That(found).IsEqualTo(faceFound);
        await AssertBounds(actual, expected.Min.X, expected.Min.Y, expected.Max.X, expected.Max.Y);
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

    private static async Task AssertBounds(Bounds actual, float xMin, float yMin, float xMax, float yMax)
    {
        await Assert.That(actual.Min.X).IsEqualTo(xMin).Within(0.01F);
        await Assert.That(actual.Min.Y).IsEqualTo(yMin).Within(0.01F);
        await Assert.That(actual.Max.X).IsEqualTo(xMax).Within(0.01F);
        await Assert.That(actual.Max.Y).IsEqualTo(yMax).Within(0.01F);
    }

    private static Font InstanceFontOf(int instance)
        => new FontCollection().Add(TestFonts.GetPath("ColrPaint.ttf")).CreateFont(
            100,
            FontStyle.Regular,
            [.. Reference.RootElement.GetProperty("instances")[instance].GetProperty("variations").EnumerateObject().Select(axis => new FontVariation(Tag.Parse(axis.Name), (float)axis.Value.GetDouble()))]);

    private static StreamFontMetrics InstanceOf(int instance) => (StreamFontMetrics)InstanceFontOf(instance).FontMetrics;

    private static ushort GlyphNamed(string name)
        => ushort.Parse(Reference.RootElement.GetProperty("glyphs").EnumerateObject().First(glyph => glyph.Value.GetProperty("name").GetString() == name).Name);
}
