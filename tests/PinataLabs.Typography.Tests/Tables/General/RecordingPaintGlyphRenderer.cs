// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace PinataLabs.Typography.Tests.Tables.General;

/// <summary>
/// An <see cref="IPaintGlyphRenderer"/> that records its calls, in the order that the library makes them. A clip path is one
/// event that holds the points of each figure, and the figures of a glyph outside a clip path are in <see cref="Outline"/>.
/// It checks that each pop has a push of its kind open, and <see cref="Open"/> is the number that no pop has closed.
/// </summary>
internal sealed class RecordingPaintGlyphRenderer : IPaintGlyphRenderer
{
    private readonly Stack<string> open = new();
    private List<Vector2[]>? clip;
    private List<Vector2>? figure;

    public List<object[]> Events { get; } = [];

    public List<GlyphRendererParameters> Glyphs { get; } = [];

    public List<Vector2[]> Outline { get; } = [];

    public int EndGlyphs { get; private set; }

    public int Open => this.open.Count;

    public string Kinds => string.Join(' ', this.Events.Select(e => (string)e[0]));

    public bool BeginGlyph(in FontRectangle bounds, in GlyphRendererParameters parameters)
    {
        this.Glyphs.Add(parameters);
        return true;
    }

    public void EndGlyph() => this.EndGlyphs++;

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

    public void BeginFigure() => this.figure = [];

    public void MoveTo(Vector2 point) => this.figure!.Add(point);

    public void LineTo(Vector2 point) => this.figure!.Add(point);

    public void QuadraticBezierTo(Vector2 secondControlPoint, Vector2 point) => this.figure!.AddRange([secondControlPoint, point]);

    public void CubicBezierTo(Vector2 secondControlPoint, Vector2 thirdControlPoint, Vector2 point) => this.figure!.AddRange([secondControlPoint, thirdControlPoint, point]);

    public void EndFigure()
    {
        Vector2[] points = [.. this.figure!];
        if (this.clip is not null)
        {
            this.clip.Add(points);
        }
        else
        {
            this.Outline.Add(points);
        }

        this.figure = null;
    }

    public void BeginClipPath() => this.clip = [];

    public void EndClipPath()
    {
        this.Push("clip");
        this.Events.Add(["clipPath", this.clip!]);
        this.clip = null;
    }

    public void PopClip()
    {
        this.Pop("clip");
        this.Events.Add(["popClip"]);
    }

    public void FillSolid(PaintColor color) => this.Events.Add(["solid", color]);

    public void FillLinearGradient(Vector2 p0, Vector2 p1, ReadOnlySpan<ColorStop> stops, GradientExtend extend, Matrix3x2 transform)
        => this.Events.Add(["linear", p0, p1, stops.ToArray(), extend, transform]);

    public void FillRadialGradient(Vector2 c0, float r0, Vector2 c1, float r1, ReadOnlySpan<ColorStop> stops, GradientExtend extend, Matrix3x2 transform)
        => this.Events.Add(["radial", c0, r0, c1, r1, stops.ToArray(), extend, transform]);

    public void FillSweepGradient(Vector2 center, float startAngle, float endAngle, ReadOnlySpan<ColorStop> stops, GradientExtend extend, Matrix3x2 transform)
        => this.Events.Add(["sweep", center, startAngle, endAngle, stops.ToArray(), extend, transform]);

    public void PushGroup()
    {
        this.Push("group");
        this.Events.Add(["pushGroup"]);
    }

    public void PopGroup(ColorCompositeMode mode)
    {
        this.Pop("group");
        this.Events.Add(["popGroup", mode]);
    }

    private void Push(string kind) => this.open.Push(kind);

    private void Pop(string kind)
    {
        if (this.open.Count == 0 || this.open.Pop() != kind)
        {
            throw new InvalidOperationException($"A pop of a {kind} with no push of its kind open.");
        }
    }
}
