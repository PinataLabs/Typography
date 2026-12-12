// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System;
using System.Collections.Generic;
using System.Numerics;

namespace PinataLabs.Typography.Tables.General.Colr;

/// <summary>
/// Finds whether a paint graph is bounded, as <c>hb_paint_bounded_context_t</c> of HarfBuzz 15.0.0 does: a fill outside any
/// clip makes its group unbounded, and a composite combines the two groups by its mode.
/// </summary>
internal sealed class ColrBoundednessPainter : IColrPainter
{
    private readonly List<bool> groups = [];
    private int clips;

    /// <summary>
    /// Gets a value indicating whether the graph is bounded.
    /// </summary>
    public bool IsBounded { get; private set; } = true;

    /// <inheritdoc/>
    public void PushClipGlyph(ushort glyphId, in Matrix3x2 transform) => this.clips++;

    /// <inheritdoc/>
    public void PushClipBox(in ColrClipBox box, in Matrix3x2 transform) => this.clips++;

    /// <inheritdoc/>
    public void PopClip() => this.clips--;

    /// <inheritdoc/>
    public void FillSolid(in ColrColor color) => this.Fill();

    /// <inheritdoc/>
    public void FillLinearGradient(Vector2 p0, Vector2 p1, ReadOnlySpan<ColrColorStop> stops, GradientExtend extend, in Matrix3x2 transform) => this.Fill();

    /// <inheritdoc/>
    public void FillRadialGradient(Vector2 c0, float r0, Vector2 c1, float r1, ReadOnlySpan<ColrColorStop> stops, GradientExtend extend, in Matrix3x2 transform) => this.Fill();

    /// <inheritdoc/>
    public void FillSweepGradient(Vector2 center, float startAngle, float endAngle, ReadOnlySpan<ColrColorStop> stops, GradientExtend extend, in Matrix3x2 transform) => this.Fill();

    /// <inheritdoc/>
    public void PushGroup()
    {
        this.groups.Add(this.IsBounded);
        this.IsBounded = true;
    }

    /// <inheritdoc/>
    public void PopGroup(ColorCompositeMode mode)
    {
        bool source = this.IsBounded;
        bool backdrop = this.groups[^1];
        this.groups.RemoveAt(this.groups.Count - 1);

        // The modes are those of hb_paint_bounded_context_t::pop_group.
        this.IsBounded = mode switch
        {
            ColorCompositeMode.Clear => true,
            ColorCompositeMode.Source or ColorCompositeMode.SourceOut => source,
            ColorCompositeMode.Destination or ColorCompositeMode.DestinationOut => backdrop,
            ColorCompositeMode.SourceIn or ColorCompositeMode.DestinationIn => backdrop && source,
            _ => backdrop || source,
        };
    }

    private void Fill()
    {
        if (this.clips == 0)
        {
            this.IsBounded = false;
        }
    }
}
