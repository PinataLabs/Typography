// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System;
using System.Collections.Generic;
using System.Numerics;
using PinataLabs.Typography;

namespace PinataLabs.Typography.Tests.Docs;

/// <summary>
/// Writes one line of text for each call that the library makes for a painted glyph.
/// </summary>
public sealed class PaintRecorder : IPaintGlyphRenderer
{
    private int clipPoints;

    public List<string> Lines { get; } = [];

    public bool BeginGlyph(in FontRectangle bounds, in GlyphRendererParameters parameters)
    {
        this.Lines.Add($"glyph {parameters.GlyphId} {parameters.GlyphType}");
        return true;
    }

    public void EndGlyph() => this.Lines.Add("end glyph");

    // The figure callbacks between BeginClipPath and EndClipPath give the clip path, in device space.
    public void BeginClipPath() => this.clipPoints = 0;

    public void EndClipPath() => this.Lines.Add($"push clip of {this.clipPoints} points");

    public void PopClip() => this.Lines.Add("pop clip");

    public void FillSolid(PaintColor color) => this.Lines.Add($"fill {Describe(color)}");

    // The points of a gradient are in paint space, and the transform maps them to device space.
    public void FillLinearGradient(Vector2 p0, Vector2 p1, ReadOnlySpan<ColorStop> stops, GradientExtend extend, Matrix3x2 transform)
        => this.Lines.Add($"linear gradient, {stops.Length} stops, {extend}");

    public void FillRadialGradient(Vector2 c0, float r0, Vector2 c1, float r1, ReadOnlySpan<ColorStop> stops, GradientExtend extend, Matrix3x2 transform)
        => this.Lines.Add($"radial gradient, {stops.Length} stops, {extend}");

    public void FillSweepGradient(Vector2 center, float startAngle, float endAngle, ReadOnlySpan<ColorStop> stops, GradientExtend extend, Matrix3x2 transform)
        => this.Lines.Add($"sweep gradient, {stops.Length} stops, {extend}");

    public void PushGroup() => this.Lines.Add("push group");

    public void PopGroup(ColorCompositeMode mode) => this.Lines.Add($"pop group {mode}");

    // A clip path, or the outline of a glyph that is not painted, comes through these.
    public void BeginFigure()
    {
    }

    public void MoveTo(Vector2 point) => this.clipPoints++;

    public void LineTo(Vector2 point) => this.clipPoints++;

    public void QuadraticBezierTo(Vector2 secondControlPoint, Vector2 point) => this.clipPoints++;

    public void CubicBezierTo(Vector2 secondControlPoint, Vector2 thirdControlPoint, Vector2 point) => this.clipPoints++;

    public void EndFigure()
    {
    }

    public void BeginText(in FontRectangle bounds)
    {
    }

    public void EndText()
    {
    }

    public TextDecorations EnabledDecorations() => TextDecorations.None;

    public void SetDecoration(TextDecorations textDecorations, Vector2 start, Vector2 end, float thickness)
    {
    }

    // A foreground color takes the text color, with the alpha of the paint.
    private static string Describe(PaintColor color)
        => color.IsForeground
            ? $"text color, alpha {color.Color.Alpha}"
            : $"#{color.Color.Red:X2}{color.Color.Green:X2}{color.Color.Blue:X2}{color.Color.Alpha:X2}";
}
