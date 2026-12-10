// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using PinataLabs.Typography.Tables.General.Colr;

namespace PinataLabs.Typography.Tests.Tables.General;

/// <summary>
/// Records the calls of a COLR paint traversal as the events of the HarfBuzz reference that
/// tests/tools/generate_colr_paint_reference.py writes: an array that starts with the kind of the call. A color is an array
/// of whether it is the text color and its red, green, blue and alpha in 8 bits, and a matrix is its six numbers.
/// </summary>
internal sealed class RecordingColrPainter : IColrPainter
{
    private readonly int[][]? palette;
    private readonly Stack<string> open = new();

    /// <summary>
    /// Initializes a new instance of the <see cref="RecordingColrPainter"/> class.
    /// </summary>
    /// <param name="palette">The 8-bit red, green, blue and alpha of each palette entry, or <see langword="null"/> to
    /// give entry i the color (i, 0, 0, 255).</param>
    public RecordingColrPainter(int[][]? palette = null) => this.palette = palette;

    public List<object[]> Events { get; } = [];

    /// <summary>
    /// Gets the most pushes that were open at once.
    /// </summary>
    public int MaxOpen { get; private set; }

    /// <summary>
    /// Gets the number of pushes that have no pop yet.
    /// </summary>
    public int Open => this.open.Count;

    /// <summary>
    /// Gets the kinds of the events, separated by spaces.
    /// </summary>
    public string Kinds => string.Join(' ', this.Events.Select(e => (string)e[0]));

    public IEnumerable<object[]> Of(string kind) => this.Events.Where(e => (string)e[0] == kind);

    public void PushClipGlyph(ushort glyphId, in Matrix3x2 transform)
    {
        this.Push("clip");
        this.Events.Add(["clipGlyph", (double)glyphId, Matrix(transform)]);
    }

    public void PushClipBox(in ColrClipBox box, in Matrix3x2 transform)
    {
        this.Push("clip");
        this.Events.Add(["clipBox", (double)box.XMin, (double)box.YMin, (double)box.XMax, (double)box.YMax, Matrix(transform)]);
    }

    public void PopClip()
    {
        this.Pop("clip");
        this.Events.Add(["popClip"]);
    }

    public void FillSolid(in ColrColor color) => this.Events.Add(["solid", this.Color(color)]);

    public void FillLinearGradient(Vector2 p0, Vector2 p1, ReadOnlySpan<ColrColorStop> stops, GradientExtend extend, in Matrix3x2 transform)
        => this.Events.Add(["linear", (double)p0.X, (double)p0.Y, (double)p1.X, (double)p1.Y, (double)(int)extend, this.Stops(stops), Matrix(transform)]);

    public void FillRadialGradient(Vector2 c0, float r0, Vector2 c1, float r1, ReadOnlySpan<ColrColorStop> stops, GradientExtend extend, in Matrix3x2 transform)
        => this.Events.Add(["radial", (double)c0.X, (double)c0.Y, (double)r0, (double)c1.X, (double)c1.Y, (double)r1, (double)(int)extend, this.Stops(stops), Matrix(transform)]);

    public void FillSweepGradient(Vector2 center, float startAngle, float endAngle, ReadOnlySpan<ColrColorStop> stops, GradientExtend extend, in Matrix3x2 transform)
        => this.Events.Add(["sweep", (double)center.X, (double)center.Y, (double)startAngle, (double)endAngle, (double)(int)extend, this.Stops(stops), Matrix(transform)]);

    public void PushGroup()
    {
        this.Push("group");
        this.Events.Add(["pushGroup"]);
    }

    public void PopGroup(ColorCompositeMode mode)
    {
        this.Pop("group");
        this.Events.Add(["popGroup", (double)(int)mode]);
    }

    private static object[] Matrix(in Matrix3x2 m) => [(double)m.M11, (double)m.M12, (double)m.M21, (double)m.M22, (double)m.M31, (double)m.M32];

    private object[] Color(in ColrColor color)
    {
        // The alpha of the palette entry and of the paint multiply, as in HarfBuzz.
        double alpha = color.Alpha;
        if (color.IsForeground)
        {
            return [true, 0.0, 0.0, 0.0, Math.Round(alpha * 255)];
        }

        int[] entry = this.palette is null ? [color.PaletteIndex & 0xFF, 0, 0, 255] : this.palette[color.PaletteIndex];
        return [false, (double)entry[0], (double)entry[1], (double)entry[2], Math.Round(entry[3] * alpha)];
    }

    private object[] Stops(ReadOnlySpan<ColrColorStop> stops)
    {
        object[] result = new object[stops.Length];
        for (int i = 0; i < result.Length; i++)
        {
            result[i] = new object[] { (double)stops[i].Offset, this.Color(stops[i].Color) };
        }

        return result;
    }

    private void Push(string kind)
    {
        this.open.Push(kind);
        this.MaxOpen = Math.Max(this.MaxOpen, this.open.Count);
    }

    private void Pop(string kind)
    {
        if (this.open.Count == 0 || this.open.Pop() != kind)
        {
            throw new InvalidOperationException($"A pop of a {kind} with no push of its kind open.");
        }
    }
}
