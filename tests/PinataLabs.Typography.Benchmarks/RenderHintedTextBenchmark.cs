// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System.Numerics;
using BenchmarkDotNet.Attributes;

namespace PinataLabs.Typography.Benchmarks;

/// <summary>
/// The cost of laying out and rendering text that the font's glyphs have already been loaded for, with and without hinting.
/// </summary>
[MediumRunJob]
[MemoryDiagnoser]
public class RenderHintedTextBenchmark
{
    private const string Text = "The quick brown fox jumps over the lazy dog. Pack my box with five dozen liquor jugs.";

    private readonly PointCountingRenderer renderer = new();
    private TextOptions textOptions = null!;

    [Params(HintingMode.None, HintingMode.Standard)]
    public HintingMode Hinting { get; set; }

    [GlobalSetup]
    public void Setup()
    {
        this.textOptions = new TextOptions(SystemFonts.Get("Arial").CreateFont(16, FontStyle.Regular)) { HintingMode = this.Hinting };
        TextRenderer.RenderTextTo(this.renderer, Text, this.textOptions);
    }

    [Benchmark]
    public int RenderText()
    {
        this.renderer.Points = 0;
        TextRenderer.RenderTextTo(this.renderer, Text, this.textOptions);
        return this.renderer.Points;
    }

    private sealed class PointCountingRenderer : IGlyphRenderer
    {
        public int Points { get; set; }

        public void BeginText(in FontRectangle bounds)
        {
        }

        public void EndText()
        {
        }

        public bool BeginGlyph(in FontRectangle bounds, in GlyphRendererParameters parameters) => true;

        public void EndGlyph()
        {
        }

        public void BeginFigure()
        {
        }

        public void EndFigure()
        {
        }

        public void MoveTo(Vector2 point) => this.Points++;

        public void LineTo(Vector2 point) => this.Points++;

        public void QuadraticBezierTo(Vector2 secondControlPoint, Vector2 point) => this.Points += 2;

        public void CubicBezierTo(Vector2 secondControlPoint, Vector2 thirdControlPoint, Vector2 point) => this.Points += 3;

        public TextDecorations EnabledDecorations() => TextDecorations.None;

        public void SetDecoration(TextDecorations textDecorations, Vector2 start, Vector2 end, float thickness)
        {
        }
    }
}
