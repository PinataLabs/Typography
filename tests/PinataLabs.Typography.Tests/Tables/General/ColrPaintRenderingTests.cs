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

namespace PinataLabs.Typography.Tests.Tables.General;

/// <summary>
/// A renderer that implements <see cref="IPaintGlyphRenderer"/> gets what HarfBuzz paints for each glyph of ColrPaint.ttf, in
/// device space, and a renderer that does not gets the COLR version 0 layers or the outline (decision 3 of ADR 0002).
/// tests/tools/generate_colr_paint_reference.py writes the font and the reference, and says what the reference holds.
/// </summary>
public class ColrPaintRenderingTests
{
    // A coordinate or an angle may differ by 1/64 of a pixel, the tolerance of ADR 0002. A color is in 8 bits, where HarfBuzz
    // and the library may round a product of alphas to neighbouring values.
    private const double Tolerance = 1.0 / 64;
    private const double ColorTolerance = 1.5;

    // At 100 points and 72 dpi a pixel is a point, and a font unit of the 1000 units of the font is a tenth of a pixel.
    private static readonly Matrix3x2 ToDevice = Matrix3x2.CreateScale(0.1F, -0.1F);

    // The outlines of the glyphs that the generator draws, which the clips of the reference name by glyph ID.
    private static readonly Dictionary<int, Vector2[]> Shapes = new()
    {
        [1] = [new(100, 100), new(100, 900), new(900, 900), new(900, 100)],
        [2] = [new(100, 100), new(500, 900), new(900, 100)],
        [3] = [new(0, 400), new(0, 600), new(1000, 600), new(1000, 400)],
        [149] = [new(100, 100), new(100, 900)],

        // The glyph that gvar varies, at the default instance.
        [150] = [new(100, 100), new(100, 900), new(900, 900), new(900, 100)],
    };

    // The glyph 150 at the instances of the reference, which are the four points of the glyph moved by the gvar deltas of each
    // region at the scalars of the instance: A at 1000 is the first region at 1, and A at 500 with B at -250 is the three regions at
    // 0.5, 0.5 and 0.25.
    private static readonly Vector2[][] VariedOutlines =
    [
        [new(50, 70), new(50, 970), new(1000, 960), new(1000, 60)],
        [new(85, 90), new(75, 925), new(930, 932.5F), new(950, 97.5F)],
    ];

    private static readonly JsonDocument Reference = JsonDocument.Parse(File.ReadAllText(TestFonts.GetPath("ColrPaint.harfbuzz.json")));

    private static readonly Font PaintFont = new FontCollection().Add(TestFonts.GetPath("ColrPaint.ttf")).CreateFont(100);

    // HarfBuzz paints nothing for a fill outside any clip in a glyph that has no clip box, and ColrPaintTraversal emits the fill
    // (issue #310), so the reference has no events for noclip_bare_solid and the traversal has one.
    public static IEnumerable<Func<string>> Glyphs()
        => Reference.RootElement.GetProperty("glyphs").EnumerateObject()
            .Where(glyph => glyph.Value.GetProperty("name").GetString() != "noclip_bare_solid")
            .Select<JsonProperty, Func<string>>(glyph => () => glyph.Name);

    // Each glyph at each instance of the reference, which the generator paints with HarfBuzz at two sets of axis values.
    public static IEnumerable<Func<(int Instance, string Glyph)>> InstanceGlyphs()
        => Reference.RootElement.GetProperty("instances").EnumerateArray().SelectMany((instance, index) => instance.GetProperty("glyphs").EnumerateObject()
            .Where(glyph => glyph.Value.GetProperty("name").GetString() != "noclip_bare_solid")
            .Select<JsonProperty, Func<(int Instance, string Glyph)>>(glyph => () => (index, glyph.Name)));

    [Test]
    [MethodDataSource(nameof(Glyphs))]
    public async Task EachGlyphIsPaintedAsHarfBuzzPaintsIt(string glyphId)
    {
        JsonElement expected = Reference.RootElement.GetProperty("glyphs").GetProperty(glyphId);
        await CheckPainted(PaintFont, expected, glyphId, Shapes);
    }

    [Test]
    [MethodDataSource(nameof(InstanceGlyphs))]
    public async Task EachGlyphIsPaintedAsHarfBuzzPaintsItAtAnInstance(int instance, string glyphId)
    {
        JsonElement reference = Reference.RootElement.GetProperty("instances")[instance];
        Font font = InstanceFont(reference);

        // The one outline that varies is glyph 150, and the clips of the other glyphs are those of the default instance.
        Dictionary<int, Vector2[]> shapes = new(Shapes) { [150] = VariedOutlines[instance] };

        await CheckPainted(font, reference.GetProperty("glyphs").GetProperty(glyphId), glyphId, shapes);
    }

    private static Font InstanceFont(JsonElement reference)
        => new FontCollection().Add(TestFonts.GetPath("ColrPaint.ttf")).CreateFont(100, FontStyle.Regular, [.. reference.GetProperty("variations").EnumerateObject().Select(axis => new FontVariation(Tag.Parse(axis.Name), (float)axis.Value.GetDouble()))]);

    private static async Task CheckPainted(Font font, JsonElement expected, string glyphId, Dictionary<int, Vector2[]> shapes)
    {
        RecordingPaintGlyphRenderer renderer = new();

        Render(renderer, font, CharOf(int.Parse(glyphId)), new TextOptions(font));

        JsonElement events = expected.GetProperty("events");
        List<string> differences = [];
        if (events.GetArrayLength() != renderer.Events.Count)
        {
            differences.Add($"{renderer.Kinds}: {renderer.Events.Count} events, and HarfBuzz has {events.GetArrayLength()}");
        }
        else
        {
            for (int i = 0; i < renderer.Events.Count; i++)
            {
                Compare(renderer.Events[i], events[i], $"event {i}", shapes, differences);
            }
        }

        await Assert.That(differences).IsEmpty();
        await Assert.That(renderer.Open).IsEqualTo(0);
        await Assert.That(renderer.Glyphs.Count).IsEqualTo(1);
        await Assert.That(renderer.Glyphs[0].GlyphType).IsEqualTo(GlyphType.ColrPaint);
        await Assert.That(renderer.EndGlyphs).IsEqualTo(1);
    }

    [Test]
    public async Task ALayoutHasOneGlyphForAGlyphOfTheVersion1Table()
    {
        IReadOnlyList<GlyphLayout> layout = TextLayout.GenerateLayout(CharOf(GlyphIdOf("layers")).AsSpan(), new TextOptions(PaintFont));

        await Assert.That(layout.Count).IsEqualTo(1);
        await Assert.That(layout[0].Glyph.GlyphMetrics.GlyphType).IsEqualTo(GlyphType.ColrPaint);
        await Assert.That(layout[0].Glyph.GlyphMetrics.AdvanceWidth).IsEqualTo(1000);
        await Assert.That(CountCharacterBounds(CharOf(GlyphIdOf("layers")), new TextOptions(PaintFont))).IsEqualTo(1);
    }

    [Test]
    public async Task TheColrV1FlagTurnsTheVersion1RecordsOn()
    {
        string text = CharOf(GlyphIdOf("both_versions"));

        // The default has both flags, and the version 1 record wins.
        await Assert.That(TypesOf(text, ColorFontSupport.MicrosoftColrFormat | ColorFontSupport.ColrV1)).IsEqualTo("ColrPaint");
        await Assert.That(TypesOf(text, ColorFontSupport.ColrV1)).IsEqualTo("ColrPaint");

        // Without the flag the library ignores the version 1 records: the version 0 layers, which are today's output.
        await Assert.That(TypesOf(text, ColorFontSupport.MicrosoftColrFormat)).IsEqualTo("ColrLayer ColrLayer");
        await Assert.That(TypesOf(text, ColorFontSupport.None)).IsEqualTo("Standard");
        await Assert.That(new TextOptions(PaintFont).ColorFontSupport).IsEqualTo(ColorFontSupport.MicrosoftColrFormat | ColorFontSupport.ColrV1);
    }

    [Test]
    public async Task AVersion0GlyphKeepsItsLayersWhenTheColrV1FlagIsOn()
    {
        // The test of the flags used ==, so a second flag turned color off.
        Font font = new FontCollection().Add(TestFonts.GetPath("ColrPositioning.ttf")).CreateFont(100);
        TextOptions options = new(font) { ColorFontSupport = ColorFontSupport.MicrosoftColrFormat | ColorFontSupport.ColrV1 };
        RecordingPaintGlyphRenderer renderer = new();

        Render(renderer, font, "A", options);

        await Assert.That(string.Join(' ', renderer.Glyphs.Select(g => g.GlyphType))).IsEqualTo("ColrLayer ColrLayer");
        await Assert.That(renderer.Events).IsEmpty();
        await Assert.That(TypesOf(font, "A", ColorFontSupport.ColrV1)).IsEqualTo("Standard");
    }

    [Test]
    public async Task ARendererWithoutPaintSupportGetsTheVersion0Layers()
    {
        ColorGlyphRenderer renderer = new();

        Render(renderer, PaintFont, CharOf(GlyphIdOf("both_versions")), new TextOptions(PaintFont));

        await Assert.That(string.Join(' ', renderer.GlyphKeys.Select(k => k.GlyphType))).IsEqualTo("ColrLayer ColrLayer");

        // The layers are the box and the bar, in the red and the green of palette 0 at half alpha.
        await Assert.That(renderer.Colors.Select(c => (c.Red, c.Green, c.Blue, c.Alpha)).ToArray())
            .IsEquivalentTo(new[] { ((byte)255, (byte)0, (byte)0, (byte)255), ((byte)0, (byte)255, (byte)0, (byte)128) });
        await Assert.That(renderer.GlyphKeys.Select(k => k.GlyphId).ToArray()).IsEquivalentTo(new ushort[] { 1, 3 });
        await Assert.That(renderer.ControlPoints.Count).IsEqualTo(8);
    }

    [Test]
    public async Task TheVersion0LayersTakeThePaletteOfTheOptions()
    {
        ColorGlyphRenderer renderer = new();
        TextOptions options = new(PaintFont) { ColorPalette = ColorPalette.FromIndex(1) };

        Render(renderer, PaintFont, CharOf(GlyphIdOf("both_versions")), options);

        await Assert.That(renderer.Colors.Select(c => (c.Red, c.Green, c.Blue, c.Alpha)).ToArray())
            .IsEquivalentTo(new[] { ((byte)0, (byte)255, (byte)255, (byte)255), ((byte)255, (byte)0, (byte)255, (byte)128) });
    }

    [Test]
    public async Task ARendererWithoutPaintSupportGetsTheOutlineWhenTheFontHasNoLayers()
    {
        GlyphRenderer renderer = new();

        Render(renderer, PaintFont, CharOf(GlyphIdOf("glyph_nested")), new TextOptions(PaintFont));

        await Assert.That(renderer.GlyphKeys.Count).IsEqualTo(1);
        await Assert.That(renderer.GlyphKeys[0].GlyphType).IsEqualTo(GlyphType.Standard);
        await Assert.That(renderer.GlyphKeys[0].GlyphId).IsEqualTo((ushort)GlyphIdOf("glyph_nested"));
    }

    [Test]
    public async Task TheRendererGetsTheColorsOfTheChosenPalette()
    {
        string text = CharOf(GlyphIdOf("bare_solid"));
        RecordingPaintGlyphRenderer first = new();
        RecordingPaintGlyphRenderer second = new();
        RecordingPaintGlyphRenderer missing = new();

        Render(first, PaintFont, text, new TextOptions(PaintFont));
        Render(second, PaintFont, text, new TextOptions(PaintFont) { ColorPalette = ColorPalette.FromIndex(1) });
        Render(missing, PaintFont, text, new TextOptions(PaintFont) { ColorPalette = ColorPalette.FromIndex(7) });

        await Assert.That(SolidOf(first)).IsEqualTo((false, (byte)255, (byte)0, (byte)0, (byte)255));
        await Assert.That(SolidOf(second)).IsEqualTo((false, (byte)0, (byte)255, (byte)255, (byte)255));

        // A font that lacks the palette uses palette 0.
        await Assert.That(SolidOf(missing)).IsEqualTo(SolidOf(first));
        await Assert.That(first.Glyphs[0].ColorPaletteIndex).IsEqualTo(0);
        await Assert.That(second.Glyphs[0].ColorPaletteIndex).IsEqualTo(1);
        await Assert.That(missing.Glyphs[0].ColorPaletteIndex).IsEqualTo(0);
    }

    [Test]
    public async Task APaintedGlyphIsKeyedByItsPalette()
    {
        string text = CharOf(GlyphIdOf("solid"));
        RecordingPaintGlyphRenderer first = new();
        RecordingPaintGlyphRenderer second = new();
        RecordingPaintGlyphRenderer again = new();

        Render(first, PaintFont, text, new TextOptions(PaintFont));
        Render(second, PaintFont, text, new TextOptions(PaintFont) { ColorPalette = ColorPalette.FromIndex(1) });
        Render(again, PaintFont, text, new TextOptions(PaintFont));

        await Assert.That(first.Glyphs[0].Equals(second.Glyphs[0])).IsFalse();
        await Assert.That(first.Glyphs[0] != second.Glyphs[0]).IsTrue();
        await Assert.That(first.Glyphs[0].GetHashCode()).IsNotEqualTo(second.Glyphs[0].GetHashCode());
        await Assert.That(first.Glyphs[0]).IsEqualTo(again.Glyphs[0]);
        await Assert.That(first.Glyphs[0].GetHashCode()).IsEqualTo(again.Glyphs[0].GetHashCode());
    }

    [Test]
    public async Task TheForegroundColorIsAFlagWithTheAlphaOfThePaint()
    {
        RecordingPaintGlyphRenderer renderer = new();

        // The glyph fills with palette index 0xFFFF at an alpha of 0.75.
        Render(renderer, PaintFont, CharOf(GlyphIdOf("solid_foreground")), new TextOptions(PaintFont));

        await Assert.That(SolidOf(renderer)).IsEqualTo((true, (byte)0, (byte)0, (byte)0, (byte)191));
    }

    [Test]
    public async Task APaintedGlyphIsClippedToItsClipBox()
    {
        RecordingPaintGlyphRenderer renderer = new();

        // The clip box of clip_one is 0, 0, 800, 900 in font units, and it is the first clip and the last pop.
        Render(renderer, PaintFont, CharOf(GlyphIdOf("clip_one")), new TextOptions(PaintFont));

        await Assert.That(renderer.Kinds).IsEqualTo("clipPath clipPath solid popClip popClip");
        List<Vector2[]> box = (List<Vector2[]>)renderer.Events[0][1];
        await Assert.That(box.Count).IsEqualTo(1);
        await Assert.That(box[0].Length).IsEqualTo(4);
        Vector2[] expected = [new(0, 0), new(80, 0), new(80, -90), new(0, -90)];
        for (int i = 0; i < 4; i++)
        {
            await Assert.That(Vector2.Distance(box[0][i], expected[i])).IsLessThan((float)Tolerance);
        }
    }

    [Test]
    public async Task AGlyphWhoseRootPaintHasNoFormatIsDrawnByTheFallback()
    {
        // The base glyph record of the glyph points at a paint with an undefined format, so the graph paints nothing.
        byte[] bytes = File.ReadAllBytes(TestFonts.GetPath("ColrPaint.ttf"));
        int record = BaseGlyphRecordOf(bytes, GlyphIdOf("bare_solid"));
        bytes[RootPaintOf(bytes, record)] = 0xFF;
        Font font = FontOf(bytes);
        string text = CharOf(GlyphIdOf("bare_solid"));
        RecordingPaintGlyphRenderer renderer = new();

        Render(renderer, font, text, new TextOptions(font));

        // The outline is drawn as a plain glyph: one balanced glyph, and no paint call.
        await Assert.That(renderer.Glyphs.Count).IsEqualTo(1);
        await Assert.That(renderer.Glyphs[0].GlyphType).IsEqualTo(GlyphType.Standard);
        await Assert.That(renderer.EndGlyphs).IsEqualTo(1);
        await Assert.That(renderer.Events).IsEmpty();
    }

    [Test]
    public async Task ANotdefWithAVersion1RecordStaysAFallbackGlyph()
    {
        // The first record of the BaseGlyphList names glyph 0, so the font has a paint graph for .notdef.
        byte[] bytes = File.ReadAllBytes(TestFonts.GetPath("ColrPaint.ttf"));
        int record = BaseGlyphListOf(bytes) + 4;
        bytes[record] = 0;
        bytes[record + 1] = 0;
        Font font = FontOf(bytes);

        // The font has no glyph for Z, so font fallback can still look for one.
        await Assert.That(TypesOf(font, "Z", ColorFontSupport.MicrosoftColrFormat | ColorFontSupport.ColrV1)).IsEqualTo("Fallback");
        await Assert.That(TypesOf(font, "Z", ColorFontSupport.ColrV1)).IsEqualTo("Fallback");
    }

    [Test]
    public async Task TheVersion0LayersNeedTheMicrosoftColrFormatFlag()
    {
        string text = CharOf(GlyphIdOf("both_versions"));
        TextOptions options = new(PaintFont) { ColorFontSupport = ColorFontSupport.ColrV1 };
        ColorGlyphRenderer renderer = new();

        Render(renderer, PaintFont, text, options);

        await Assert.That(string.Join(' ', renderer.GlyphKeys.Select(k => k.GlyphType))).IsEqualTo("Standard");
    }

    [Test]
    public async Task AClipGlyphOfAMalformedGlyphIsAnEmptyClipAndTheCallsBalance()
    {
        // The data of the box glyph, which most clips use, is random bytes.
        byte[] bytes = File.ReadAllBytes(TestFonts.GetPath("ColrPaint.ttf"));
        (int glyf, int length) = TableOf(bytes, "glyf");
        Random random = new(7);
        for (int i = 0; i < length; i++)
        {
            bytes[glyf + i] = (byte)random.Next(256);
        }

        Font font = FontOf(bytes);
        RecordingPaintGlyphRenderer renderer = new();

        Render(renderer, font, CharOf(GlyphIdOf("clip_one")), new TextOptions(font));

        await Assert.That(renderer.Open).IsEqualTo(0);
        await Assert.That(renderer.EndGlyphs).IsEqualTo(renderer.Glyphs.Count);
    }

    private static Font FontOf(byte[] bytes) => new FontCollection().Add(new MemoryStream(bytes)).CreateFont(100);

    private static (int Offset, int Length) TableOf(byte[] bytes, string tag)
    {
        int count = (bytes[4] << 8) | bytes[5];
        for (int i = 0; i < count; i++)
        {
            int entry = 12 + (16 * i);
            if (System.Text.Encoding.ASCII.GetString(bytes, entry, 4) == tag)
            {
                return (ReadInt32(bytes, entry + 8), ReadInt32(bytes, entry + 12));
            }
        }

        throw new InvalidOperationException(tag);
    }

    private static int ReadInt32(byte[] bytes, int at) => (bytes[at] << 24) | (bytes[at + 1] << 16) | (bytes[at + 2] << 8) | bytes[at + 3];

    private static int BaseGlyphListOf(byte[] bytes)
    {
        int colr = TableOf(bytes, "COLR").Offset;
        return colr + ReadInt32(bytes, colr + 14);
    }

    private static int BaseGlyphRecordOf(byte[] bytes, int glyphId)
    {
        int list = BaseGlyphListOf(bytes);
        int count = ReadInt32(bytes, list);
        for (int i = 0; i < count; i++)
        {
            int record = list + 4 + (6 * i);
            if (((bytes[record] << 8) | bytes[record + 1]) == glyphId)
            {
                return record;
            }
        }

        throw new InvalidOperationException();
    }

    private static int RootPaintOf(byte[] bytes, int record) => BaseGlyphListOf(bytes) + ReadInt32(bytes, record + 2);

    private static int CountCharacterBounds(string text, TextOptions options)
    {
        TextMeasurer.TryMeasureCharacterBounds(text, options, out ReadOnlySpan<GlyphBounds> bounds);
        return bounds.Length;
    }

    private static string CharOf(int glyphId) => char.ConvertFromUtf32(0xE000 + glyphId - 4);

    private static int GlyphIdOf(string name)
        => int.Parse(Reference.RootElement.GetProperty("glyphs").EnumerateObject().First(g => g.Value.GetProperty("name").GetString() == name).Name);

    private static string TypesOf(string text, ColorFontSupport support) => TypesOf(PaintFont, text, support);

    private static string TypesOf(Font font, string text, ColorFontSupport support)
        => string.Join(' ', TextLayout.GenerateLayout(text.AsSpan(), new TextOptions(font) { ColorFontSupport = support }).Select(g => g.Glyph.GlyphMetrics.GlyphType));

    private static (bool IsForeground, byte Red, byte Green, byte Blue, byte Alpha) SolidOf(RecordingPaintGlyphRenderer renderer)
    {
        PaintColor color = (PaintColor)renderer.Events.First(e => (string)e[0] == "solid")[1];
        return (color.IsForeground, color.Color.Red, color.Color.Green, color.Color.Blue, color.Color.Alpha);
    }

    // Renders the text at the origin, so that the matrix from font units to device space is ToDevice.
    private static void Render(IGlyphRenderer renderer, Font font, string text, TextOptions options)
    {
        foreach (GlyphLayout glyph in TextLayout.GenerateLayout(text.AsSpan(), options))
        {
            glyph.Glyph.RenderTo(renderer, Vector2.Zero, Vector2.Zero, glyph.LayoutMode, options);
        }
    }

    private static Matrix3x2 MatrixOf(JsonElement matrix)
        => new((float)matrix[0].GetDouble(), (float)matrix[1].GetDouble(), (float)matrix[2].GetDouble(), (float)matrix[3].GetDouble(), (float)matrix[4].GetDouble(), (float)matrix[5].GetDouble());

    private static void Compare(object[] actual, JsonElement expected, string path, Dictionary<int, Vector2[]> shapes, List<string> differences)
    {
        string kind = expected[0].GetString()!;
        string actualKind = (string)actual[0];
        if (kind is "clipGlyph" or "clipBox")
        {
            kind = "clipPath";
        }

        if (kind != actualKind)
        {
            differences.Add($"{path}: {actualKind}, and HarfBuzz has {kind}");
            return;
        }

        switch (expected[0].GetString())
        {
            case "clipGlyph":
                Matrix3x2 glyphMatrix = MatrixOf(expected[2]) * ToDevice;
                ComparePath((List<Vector2[]>)actual[1], shapes.TryGetValue(expected[1].GetInt32(), out Vector2[]? shape) ? [[.. shape.Select(p => Vector2.Transform(p, glyphMatrix))]] : [], path, differences);
                break;
            case "clipBox":
                Matrix3x2 boxMatrix = MatrixOf(expected[5]) * ToDevice;
                float x0 = (float)expected[1].GetDouble();
                float y0 = (float)expected[2].GetDouble();
                float x1 = (float)expected[3].GetDouble();
                float y1 = (float)expected[4].GetDouble();
                ComparePath((List<Vector2[]>)actual[1], [[.. new Vector2[] { new(x0, y0), new(x1, y0), new(x1, y1), new(x0, y1) }.Select(p => Vector2.Transform(p, boxMatrix))]], path, differences);
                break;
            case "solid":
                CompareColor((PaintColor)actual[1], expected[1], path, differences);
                break;
            case "linear":
                ComparePoint((Vector2)actual[1], expected[1], expected[2], $"{path} p0", differences);
                ComparePoint((Vector2)actual[2], expected[3], expected[4], $"{path} p1", differences);
                CompareFill((ColorStop[])actual[3], (GradientExtend)actual[4], (Matrix3x2)actual[5], expected[7], expected[5], expected[6], path, differences);
                break;
            case "radial":
                ComparePoint((Vector2)actual[1], expected[1], expected[2], $"{path} c0", differences);
                CompareNumber((float)actual[2], expected[3].GetDouble(), $"{path} r0", differences);
                ComparePoint((Vector2)actual[3], expected[4], expected[5], $"{path} c1", differences);
                CompareNumber((float)actual[4], expected[6].GetDouble(), $"{path} r1", differences);
                CompareFill((ColorStop[])actual[5], (GradientExtend)actual[6], (Matrix3x2)actual[7], expected[9], expected[7], expected[8], path, differences);
                break;
            case "sweep":
                ComparePoint((Vector2)actual[1], expected[1], expected[2], $"{path} center", differences);
                CompareNumber((float)actual[2], expected[3].GetDouble(), $"{path} start", differences);
                CompareNumber((float)actual[3], expected[4].GetDouble(), $"{path} end", differences);
                CompareFill((ColorStop[])actual[4], (GradientExtend)actual[5], (Matrix3x2)actual[6], expected[7], expected[5], expected[6], path, differences);
                break;
            case "popGroup":
                if ((int)(ColorCompositeMode)actual[1] != expected[1].GetInt32())
                {
                    differences.Add($"{path}: mode {actual[1]}, and HarfBuzz has {expected[1].GetInt32()}");
                }

                break;
        }
    }

    // The stops, the extend mode and the matrix of a gradient. The matrix of the reference maps paint space to the space of
    // the glyph, and the renderer gets the one that goes on to device space.
    private static void CompareFill(ColorStop[] stops, GradientExtend extend, Matrix3x2 matrix, JsonElement expectedMatrix, JsonElement expectedExtend, JsonElement expectedStops, string path, List<string> differences)
    {
        if ((int)extend != expectedExtend.GetInt32())
        {
            differences.Add($"{path}: extend {extend}, and HarfBuzz has {expectedExtend.GetInt32()}");
        }

        Matrix3x2 expected = MatrixOf(expectedMatrix) * ToDevice;
        float[] actualNumbers = [matrix.M11, matrix.M12, matrix.M21, matrix.M22, matrix.M31, matrix.M32];
        float[] expectedNumbers = [expected.M11, expected.M12, expected.M21, expected.M22, expected.M31, expected.M32];
        for (int i = 0; i < 6; i++)
        {
            CompareNumber(actualNumbers[i], expectedNumbers[i], $"{path} matrix[{i}]", differences);
        }

        if (stops.Length != expectedStops.GetArrayLength())
        {
            differences.Add($"{path}: {stops.Length} stops, and HarfBuzz has {expectedStops.GetArrayLength()}");
            return;
        }

        for (int i = 0; i < stops.Length; i++)
        {
            CompareNumber(stops[i].Offset, expectedStops[i][0].GetDouble(), $"{path} stop {i} offset", differences);
            CompareColor(stops[i].Color, expectedStops[i][1], $"{path} stop {i}", differences);
        }
    }

    private static void ComparePath(List<Vector2[]> actual, Vector2[][] expected, string path, List<string> differences)
    {
        if (actual.Count != expected.Length)
        {
            differences.Add($"{path}: {actual.Count} figures, and HarfBuzz has {expected.Length}");
            return;
        }

        for (int figure = 0; figure < expected.Length; figure++)
        {
            if (actual[figure].Length != expected[figure].Length)
            {
                differences.Add($"{path} figure {figure}: {actual[figure].Length} points, and HarfBuzz has {expected[figure].Length}");
                continue;
            }

            for (int i = 0; i < expected[figure].Length; i++)
            {
                CompareNumber(actual[figure][i].X, expected[figure][i].X, $"{path} figure {figure} point {i} x", differences);
                CompareNumber(actual[figure][i].Y, expected[figure][i].Y, $"{path} figure {figure} point {i} y", differences);
            }
        }
    }

    private static void ComparePoint(Vector2 actual, JsonElement x, JsonElement y, string path, List<string> differences)
    {
        CompareNumber(actual.X, x.GetDouble(), $"{path} x", differences);
        CompareNumber(actual.Y, y.GetDouble(), $"{path} y", differences);
    }

    private static void CompareNumber(double actual, double expected, string path, List<string> differences)
    {
        if (Math.Abs(actual - expected) > Tolerance)
        {
            differences.Add($"{path}: {actual}, and HarfBuzz has {expected}");
        }
    }

    private static void CompareColor(PaintColor actual, JsonElement expected, string path, List<string> differences)
    {
        if (actual.IsForeground != expected[0].GetBoolean())
        {
            differences.Add($"{path} color: foreground is {actual.IsForeground}, and HarfBuzz has {expected[0].GetBoolean()}");
        }

        double[] actualChannels = [actual.Color.Red, actual.Color.Green, actual.Color.Blue, actual.Color.Alpha];
        for (int i = 0; i < 4; i++)
        {
            if (Math.Abs(actualChannels[i] - expected[i + 1].GetDouble()) > ColorTolerance)
            {
                differences.Add($"{path} color channel {i}: {actualChannels[i]}, and HarfBuzz has {expected[i + 1].GetDouble()}");
            }
        }
    }
}
