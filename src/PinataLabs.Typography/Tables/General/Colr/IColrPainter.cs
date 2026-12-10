// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System;
using System.Numerics;

namespace PinataLabs.Typography.Tables.General.Colr;

/// <summary>
/// Receives the paint calls of a COLR version 1 glyph. <see cref="ColrPaintTraversal"/> owns the transform stack, so
/// each call carries the matrix that maps the paint space, the font units of the paint graph, to the space in which the
/// traversal started. Every push is followed by one pop, also when the traversal stops early.
/// </summary>
internal interface IColrPainter
{
    /// <summary>
    /// Clips the following fills to the outline of a glyph. <see cref="PopClip"/> ends the clip.
    /// </summary>
    /// <param name="glyphId">The glyph.</param>
    /// <param name="transform">The matrix that maps the outline in font units to the output.</param>
    void PushClipGlyph(ushort glyphId, in Matrix3x2 transform);

    /// <summary>
    /// Clips the following fills to a box. <see cref="PopClip"/> ends the clip.
    /// </summary>
    /// <param name="box">The box in paint space.</param>
    /// <param name="transform">The matrix that maps the box to the output.</param>
    void PushClipBox(in ColrClipBox box, in Matrix3x2 transform);

    /// <summary>
    /// Ends the last clip that is open.
    /// </summary>
    void PopClip();

    /// <summary>
    /// Fills the current clip with a color.
    /// </summary>
    /// <param name="color">The color.</param>
    void FillSolid(in ColrColor color);

    /// <summary>
    /// Fills the current clip with a linear gradient. The gradient runs from <paramref name="p0"/> to <paramref name="p1"/>,
    /// where the color line is perpendicular to the line between them.
    /// </summary>
    /// <param name="p0">The start of the gradient.</param>
    /// <param name="p1">The end of the gradient.</param>
    /// <param name="stops">At least two stops, by offset, from 0 to 1.</param>
    /// <param name="extend">How the gradient continues outside the stops.</param>
    /// <param name="transform">The matrix that maps the points to the output.</param>
    void FillLinearGradient(Vector2 p0, Vector2 p1, ReadOnlySpan<ColrColorStop> stops, GradientExtend extend, in Matrix3x2 transform);

    /// <summary>
    /// Fills the current clip with a radial gradient between two circles.
    /// </summary>
    /// <param name="c0">The center of the circle at offset 0.</param>
    /// <param name="r0">The radius of the circle at offset 0.</param>
    /// <param name="c1">The center of the circle at offset 1.</param>
    /// <param name="r1">The radius of the circle at offset 1.</param>
    /// <param name="stops">At least two stops, by offset, from 0 to 1.</param>
    /// <param name="extend">How the gradient continues outside the stops.</param>
    /// <param name="transform">The matrix that maps the circles to the output.</param>
    void FillRadialGradient(Vector2 c0, float r0, Vector2 c1, float r1, ReadOnlySpan<ColrColorStop> stops, GradientExtend extend, in Matrix3x2 transform);

    /// <summary>
    /// Fills the current clip with a sweep gradient.
    /// </summary>
    /// <param name="center">The center of the sweep.</param>
    /// <param name="startAngle">The angle of offset 0, in degrees counter-clockwise from the x axis, with y up.</param>
    /// <param name="endAngle">The angle of offset 1, in the same unit.</param>
    /// <param name="stops">At least two stops, by offset, from 0 to 1.</param>
    /// <param name="extend">How the gradient continues outside the stops.</param>
    /// <param name="transform">The matrix that maps the center to the output.</param>
    void FillSweepGradient(Vector2 center, float startAngle, float endAngle, ReadOnlySpan<ColrColorStop> stops, GradientExtend extend, in Matrix3x2 transform);

    /// <summary>
    /// Starts an empty, transparent group. <see cref="PopGroup"/> ends it.
    /// </summary>
    void PushGroup();

    /// <summary>
    /// Ends the last group that is open, and composites it onto what lies below it.
    /// </summary>
    /// <param name="mode">How to composite.</param>
    void PopGroup(ColorCompositeMode mode);
}
