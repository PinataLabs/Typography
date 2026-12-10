// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System;
using System.Collections.Generic;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;

namespace PinataLabs.Typography.Tests;

/// <summary>
/// <see cref="TextMeasurer.Layout(string, TextOptions)"/> lays the text out once and gives an immutable result that is
/// safe to read from many threads.
/// </summary>
public class LaidOutTextTests
{
    private const float Tolerance = 0.001F;

    private const string Text = "Hello wrapped world, the quick brown fox\nsecond line here";

    private static readonly FontCollection Fonts = new();

    private static readonly FontFamily OpenSans = Fonts.Add(TestFonts.OpenSansFile);

    private static readonly Font Small = OpenSans.CreateFont(12);

    private static readonly Font Large = OpenSans.CreateFont(24);

    [Test]
    public async Task EmptyText_HasNothingToMeasure()
    {
        LaidOutText laidOut = TextMeasurer.Layout(string.Empty, new TextOptions(Small));

        await Assert.That(laidOut.TextLength).IsEqualTo(0);
        await Assert.That(laidOut.Advance).IsEqualTo(FontRectangle.Empty);
        await Assert.That(laidOut.Size).IsEqualTo(FontRectangle.Empty);
        await Assert.That(laidOut.Bounds).IsEqualTo(FontRectangle.Empty);
        await Assert.That(laidOut.Lines.Length).IsEqualTo(0);
        await Assert.That(laidOut.CharacterAdvances.Length).IsEqualTo(0);
        await Assert.That(laidOut.CharacterSizes.Length).IsEqualTo(0);
        await Assert.That(laidOut.CharacterBounds.Length).IsEqualTo(0);
    }

    [Test]
    public async Task TextLength_IsInUtf16CodeUnits()
        => await Assert.That(TextMeasurer.Layout("a😀b", new TextOptions(Small)).TextLength).IsEqualTo(4);

    [Test]
    public async Task Layout_RejectsNull()
    {
        await Assert.That(() => TextMeasurer.Layout((string)null!, new TextOptions(Small))).Throws<ArgumentNullException>();
        await Assert.That(() => TextMeasurer.Layout("a", null!)).Throws<ArgumentNullException>();
    }

    // Each wrapper reads one property of the layout it makes, so the result and the wrapper must agree.
    [Test]
    public async Task StaticMeasures_AreWrappersOverTheLayout()
    {
        TextOptions options = CreateOptions(out _);
        LaidOutText laidOut = TextMeasurer.Layout(Text, options);

        await Assert.That(MaxDifference(Flatten(laidOut), FlattenStatic(Text, options))).IsLessThan(Tolerance);
        await Assert.That(TextMeasurer.CountLines(Text, options)).IsEqualTo(laidOut.Lines.Length);
    }

    // A blank line between two line breaks takes vertical space, so the layout has a line for it (#287).
    [Test]
    [Arguments("a\n\nb", 3)]
    [Arguments("a\nb", 2)]
    [Arguments("a\n", 1)]
    [Arguments("\n", 1)]
    [Arguments("\n\n", 2)]
    [Arguments("\n\n\n", 3)]
    [Arguments("a\n\n", 2)]
    [Arguments("a", 1)]
    public async Task CountLines_CountsBlankLines(string text, int lines)
    {
        TextOptions options = new(Small);

        await Assert.That(TextMeasurer.CountLines(text, options)).IsEqualTo(lines);
        await Assert.That(TextMeasurer.CountLines(text.AsSpan(), options)).IsEqualTo(lines);
        await Assert.That(TextMeasurer.GetLineMetrics(text, options).Length).IsEqualTo(lines);
    }

    [Test]
    public async Task Layout_DoesNotChangeWhenTheCallerChangesTheOptionsFirst()
    {
        TextOptions options = CreateOptions(out List<TextRun> runs);
        LaidOutText laidOut = TextMeasurer.Layout(Text, options);
        float[] expected = Flatten(TextMeasurer.Layout(Text, CreateOptions(out _)));

        Mutate(options, runs);

        // Nothing of the layout was read before the change, so each property is worked out after it.
        await Assert.That(MaxDifference(Flatten(laidOut), expected)).IsLessThan(Tolerance);
    }

    [Test]
    public async Task Layout_DoesNotChangeWhenTheCallerChangesTheOptionsAfterReadingIt()
    {
        TextOptions options = CreateOptions(out List<TextRun> runs);
        LaidOutText laidOut = TextMeasurer.Layout(Text, options);
        float[] expected = Flatten(laidOut);

        Mutate(options, runs);

        await Assert.That(MaxDifference(Flatten(laidOut), expected)).IsLessThan(Tolerance);
    }

    [Test]
    public async Task Layout_DoesNotChangeWhenTheCallerChangesTheTextRunsAfterwards()
    {
        TextOptions options = CreateOptions(out List<TextRun> runs);
        LaidOutText laidOut = TextMeasurer.Layout(Text, options);
        float[] expected = Flatten(TextMeasurer.Layout(Text, CreateOptions(out _)));

        foreach (TextRun run in runs)
        {
            run.Font = Large;
            run.Start = 0;
            run.End = 3;
            run.TextAttributes = TextAttributes.Superscript;
        }

        runs.Clear();

        await Assert.That(MaxDifference(Flatten(laidOut), expected)).IsLessThan(Tolerance);
    }

    [Test]
    public async Task Layout_DoesNotChangeWhenTheCallerChangesTheCharactersOfASpan()
    {
        char[] characters = Text.ToCharArray();
        TextOptions options = CreateOptions(out _);
        LaidOutText laidOut = TextMeasurer.Layout(characters.AsSpan(), options);
        float[] expected = Flatten(TextMeasurer.Layout(Text, CreateOptions(out _)));

        Array.Fill(characters, 'W');

        await Assert.That(laidOut.TextLength).IsEqualTo(Text.Length);
        await Assert.That(MaxDifference(Flatten(laidOut), expected)).IsLessThan(Tolerance);
    }

    // The options give the DPI, the origin and the hinting that the text is drawn with, so a change to them after the
    // layout does not move the drawing.
    [Test]
    [Arguments(0F, 0F)]
    [Arguments(100F, 50F)]
    public async Task Render_DrawsWithTheOptionsOfTheLayout(float originX, float originY)
    {
        TextOptions options = CreateOptions(out List<TextRun> runs);
        options.Origin = new Vector2(originX, originY);
        RecordingRenderer expected = new();
        TextRenderer.RenderTextTo(expected, Text, CreateOptions(out _, options.Origin));

        LaidOutText laidOut = TextMeasurer.Layout(Text, options);
        Mutate(options, runs);
        RecordingRenderer renderer = new();
        TextRenderer.RenderTextTo(renderer, laidOut);

        await Assert.That(renderer.Points.Count).IsGreaterThan(0);
        await Assert.That(MaxDifference(renderer.Values(), expected.Values())).IsLessThan(Tolerance);
    }

    [Test]
    public async Task Render_AllThreeOverloadsDrawTheSame()
    {
        TextOptions options = CreateOptions(out _, new Vector2(7, 9));
        LaidOutText laidOut = TextMeasurer.Layout(Text, options);

        RecordingRenderer expected = new();
        TextRenderer.RenderTextTo(expected, Text, options);
        RecordingRenderer viaStatic = new();
        TextRenderer.RenderTextTo(viaStatic, laidOut);
        RecordingRenderer viaInstance = new();
        new TextRenderer(viaInstance).RenderText(laidOut);
        RecordingRenderer viaExtension = new();
        IGlyphRenderer returned = viaExtension.Render(laidOut);

        await Assert.That(returned).IsSameReferenceAs(viaExtension);
        await Assert.That(MaxDifference(viaStatic.Values(), expected.Values())).IsLessThan(Tolerance);
        await Assert.That(MaxDifference(viaInstance.Values(), expected.Values())).IsLessThan(Tolerance);
        await Assert.That(MaxDifference(viaExtension.Values(), expected.Values())).IsLessThan(Tolerance);
    }

    // A laid-out text draws as often as it is asked to, and the same each time.
    [Test]
    public async Task Render_CanRepeat()
    {
        LaidOutText laidOut = TextMeasurer.Layout(Text, CreateOptions(out _, new Vector2(3, 4)));
        RecordingRenderer first = new();
        RecordingRenderer second = new();

        TextRenderer.RenderTextTo(first, laidOut);
        TextRenderer.RenderTextTo(second, laidOut);

        await Assert.That(first.Points.Count).IsGreaterThan(0);
        await Assert.That(MaxDifference(first.Values(), second.Values())).IsLessThan(Tolerance);
    }

    [Test]
    public async Task Render_RejectsNull()
        => await Assert.That(() => TextRenderer.RenderTextTo(new RecordingRenderer(), (LaidOutText)null!)).Throws<ArgumentNullException>();

    // Every property, and drawing, is read at once on a layout whose caches are cold, so the threads race to fill each one.
    [Test]
    public async Task ConcurrentReads_GiveEqualResults()
    {
        const int threads = 8;
        const int iterations = 25;
        TextOptions referenceOptions = CreateOptions(out _, new Vector2(5, 6));
        LaidOutText reference = TextMeasurer.Layout(Text, referenceOptions);
        float[] expected = Flatten(reference);
        RecordingRenderer expectedRender = new();
        TextRenderer.RenderTextTo(expectedRender, reference);

        for (int run = 0; run < iterations; run++)
        {
            LaidOutText shared = TextMeasurer.Layout(Text, CreateOptions(out _, new Vector2(5, 6)));
            float[][] results = new float[threads][];
            RecordingRenderer[] renders = new RecordingRenderer[threads];
            using Barrier barrier = new(threads);
            Parallel.For(
                0,
                threads,
                new ParallelOptions { MaxDegreeOfParallelism = threads },
                i =>
                {
                    barrier.SignalAndWait();

                    // Each thread reads the properties in its own order.
                    if (i % 2 == 0)
                    {
                        results[i] = Flatten(shared);
                    }
                    else
                    {
                        RecordingRenderer renderer = new();
                        TextRenderer.RenderTextTo(renderer, shared);
                        renders[i] = renderer;
                        results[i] = Flatten(shared);
                    }
                });

            for (int i = 0; i < threads; i++)
            {
                await Assert.That(MaxDifference(results[i], expected)).IsLessThan(Tolerance);
                if (renders[i] is not null)
                {
                    await Assert.That(MaxDifference(renders[i].Values(), expectedRender.Values())).IsLessThan(Tolerance);
                }
            }
        }
    }

    private static TextOptions CreateOptions(out List<TextRun> runs, Vector2 origin = default)
    {
        runs =
        [
            new TextRun { Start = 0, End = 5, Font = Large },
            new TextRun { Start = 20, End = 25, Font = Large, TextAttributes = TextAttributes.Superscript }
        ];

        return new TextOptions(Small)
        {
            Dpi = 96,
            WrappingLength = 220,
            Origin = origin,
            TextRuns = runs
        };
    }

    // Changes every property of the options that the layout reads, and the text runs.
    private static void Mutate(TextOptions options, List<TextRun> runs)
    {
        foreach (TextRun run in runs)
        {
            run.Font = Small;
            run.Start = 1;
            run.End = 2;
            run.TextAttributes = TextAttributes.Subscript;
        }

        runs.Clear();
        runs.Add(new TextRun { Start = 0, End = 40, Font = Large });
        options.Font = Large;
        options.Dpi = 300;
        options.WrappingLength = -1;
        options.Origin = new Vector2(500, 500);
        options.LineSpacing = 3;
        options.HintingMode = HintingMode.Standard;
        options.TextRuns = [];
        options.FallbackFontFamilies = [OpenSans];
    }

    private static float[] Flatten(LaidOutText laidOut)
    {
        List<float> values = [];
        AddRectangle(values, laidOut.Advance);
        AddRectangle(values, laidOut.Size);
        AddRectangle(values, laidOut.Bounds);
        AddLines(values, laidOut.Lines);
        AddGlyphs(values, laidOut.CharacterAdvances);
        AddGlyphs(values, laidOut.CharacterSizes);
        AddGlyphs(values, laidOut.CharacterBounds);
        values.Add(laidOut.TextLength);
        return [.. values];
    }

    private static float[] FlattenStatic(string text, TextOptions options)
    {
        List<float> values = [];
        AddRectangle(values, TextMeasurer.MeasureAdvance(text, options));
        AddRectangle(values, TextMeasurer.MeasureSize(text, options));
        AddRectangle(values, TextMeasurer.MeasureBounds(text, options));
        AddLines(values, TextMeasurer.GetLineMetrics(text, options));
        TextMeasurer.TryMeasureCharacterAdvances(text, options, out ReadOnlySpan<GlyphBounds> advances);
        AddGlyphs(values, advances);
        TextMeasurer.TryMeasureCharacterSizes(text, options, out ReadOnlySpan<GlyphBounds> sizes);
        AddGlyphs(values, sizes);
        TextMeasurer.TryMeasureCharacterBounds(text, options, out ReadOnlySpan<GlyphBounds> bounds);
        AddGlyphs(values, bounds);
        values.Add(text.Length);
        return [.. values];
    }

    private static void AddRectangle(List<float> values, FontRectangle rectangle)
    {
        values.Add(rectangle.X);
        values.Add(rectangle.Y);
        values.Add(rectangle.Width);
        values.Add(rectangle.Height);
    }

    private static void AddLines(List<float> values, ReadOnlySpan<LineMetrics> lines)
    {
        values.Add(lines.Length);
        foreach (LineMetrics line in lines)
        {
            values.Add(line.StringIndex);
            values.Add(line.StringLength);
            values.Add(line.GraphemeIndex);
            values.Add(line.GraphemeCount);
            values.Add(line.Ascender);
            values.Add(line.Descender);
            values.Add(line.LineHeight);
            values.Add(line.Start.X);
            values.Add(line.Start.Y);
            values.Add(line.Extent);
        }
    }

    private static void AddGlyphs(List<float> values, ReadOnlySpan<GlyphBounds> glyphs)
    {
        values.Add(glyphs.Length);
        foreach (GlyphBounds glyph in glyphs)
        {
            values.Add(glyph.Codepoint.Value);
            values.Add(glyph.StringIndex);
            values.Add(glyph.GraphemeIndex);
            AddRectangle(values, glyph.Bounds);
        }
    }

    private static float MaxDifference(float[] actual, float[] expected)
    {
        if (actual.Length != expected.Length)
        {
            return float.PositiveInfinity;
        }

        float max = 0;
        for (int i = 0; i < actual.Length; i++)
        {
            max = MathF.Max(max, MathF.Abs(actual[i] - expected[i]));
        }

        return max;
    }

    [Test]
    public async Task NullString_MeasuresAsEmpty()
    {
        TextOptions options = new(Small);

        await Assert.That(TextMeasurer.MeasureAdvance((string)null!, options)).IsEqualTo(FontRectangle.Empty);
        await Assert.That(TextMeasurer.MeasureSize((string)null!, options)).IsEqualTo(FontRectangle.Empty);
        await Assert.That(TextMeasurer.MeasureBounds((string)null!, options)).IsEqualTo(FontRectangle.Empty);
        int advances = NullCharacterMeasures(options, 0);
        int sizes = NullCharacterMeasures(options, 1);
        int bounds = NullCharacterMeasures(options, 2);
        await Assert.That(advances).IsEqualTo(0);
        await Assert.That(sizes).IsEqualTo(0);
        await Assert.That(bounds).IsEqualTo(0);
        await Assert.That(TextMeasurer.CountLines((string)null!, options)).IsEqualTo(0);
        await Assert.That(TextMeasurer.GetLineMetrics((string)null!, options).Length).IsEqualTo(0);
    }

    // The length of the measure, or -1 when it says that a glyph has a size.
    private static int NullCharacterMeasures(TextOptions options, int which)
    {
        ReadOnlySpan<GlyphBounds> items;
        bool has = which switch
        {
            0 => TextMeasurer.TryMeasureCharacterAdvances((string)null!, options, out items),
            1 => TextMeasurer.TryMeasureCharacterSizes((string)null!, options, out items),
            _ => TextMeasurer.TryMeasureCharacterBounds((string)null!, options, out items),
        };
        return has ? -1 : items.Length;
    }

    [Test]
    public async Task NullString_RendersNothing()
    {
        RecordingRenderer renderer = new();

        TextRenderer.RenderTextTo(renderer, (string)null!, new TextOptions(Small));

        await Assert.That(renderer.Points.Count).IsEqualTo(0);
    }

    [Test]
    public async Task CopiedOptions_TolerateNullLists()
    {
        TextOptions options = new(Small)
        {
            FallbackFontFamilies = null!,
            FeatureTags = null!,
            TextRuns = null!,
        };

        TextOptions copy = new(options);

        await Assert.That(copy.FallbackFontFamilies.Count).IsEqualTo(0);
        await Assert.That(copy.FeatureTags.Count).IsEqualTo(0);
        await Assert.That(copy.TextRuns.Count).IsEqualTo(0);
        await Assert.That(TextMeasurer.Layout(Text, options).Size.Width).IsGreaterThan(0);
    }

    [Test]
    public async Task SpanWrappers_MatchTheStringWrappers()
    {
        TextOptions options = new(Small) { WrappingLength = 120 };

        await Assert.That(TextMeasurer.CountLines(Text.AsSpan(), options)).IsEqualTo(TextMeasurer.CountLines(Text, options));
        await Assert.That(TextMeasurer.MeasureSize(Text.AsSpan(), options)).IsEqualTo(TextMeasurer.MeasureSize(Text, options));
        await Assert.That(TextMeasurer.MeasureBounds(Text.AsSpan(), options)).IsEqualTo(TextMeasurer.MeasureBounds(Text, options));
        await Assert.That(TextMeasurer.GetLineMetrics(Text.AsSpan(), options).Length).IsEqualTo(TextMeasurer.CountLines(Text, options));

        LaidOutText laidOut = TextMeasurer.Layout(Text.AsSpan(), options);
        await Assert.That(laidOut.TextLength).IsEqualTo(Text.Length);
        await Assert.That(laidOut.Lines.Length).IsEqualTo(TextMeasurer.CountLines(Text, options));
    }

    private sealed class RecordingRenderer : IGlyphRenderer
    {
        public List<Vector2> Points { get; } = [];

        private List<float> Rectangles { get; } = [];

        public float[] Values()
        {
            List<float> values = [.. this.Rectangles];
            foreach (Vector2 point in this.Points)
            {
                values.Add(point.X);
                values.Add(point.Y);
            }

            return [.. values];
        }

        public void BeginText(in FontRectangle bounds) => this.AddRectangle(bounds);

        public bool BeginGlyph(in FontRectangle bounds, in GlyphRendererParameters parameters)
        {
            this.AddRectangle(bounds);
            return true;
        }

        public void BeginFigure()
        {
        }

        public void MoveTo(Vector2 point) => this.Points.Add(point);

        public void QuadraticBezierTo(Vector2 secondControlPoint, Vector2 point)
        {
            this.Points.Add(secondControlPoint);
            this.Points.Add(point);
        }

        public void CubicBezierTo(Vector2 secondControlPoint, Vector2 thirdControlPoint, Vector2 point)
        {
            this.Points.Add(secondControlPoint);
            this.Points.Add(thirdControlPoint);
            this.Points.Add(point);
        }

        public void LineTo(Vector2 point) => this.Points.Add(point);

        public void EndFigure()
        {
        }

        public void EndGlyph()
        {
        }

        public void EndText()
        {
        }

        public TextDecorations EnabledDecorations() => TextDecorations.None;

        public void SetDecoration(TextDecorations textDecorations, Vector2 start, Vector2 end, float thickness)
        {
        }

        private void AddRectangle(in FontRectangle rectangle)
        {
            this.Rectangles.Add(rectangle.X);
            this.Rectangles.Add(rectangle.Y);
            this.Rectangles.Add(rectangle.Width);
            this.Rectangles.Add(rectangle.Height);
        }
    }
}
