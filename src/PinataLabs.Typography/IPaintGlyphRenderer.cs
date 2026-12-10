// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System;
using System.Numerics;

namespace PinataLabs.Typography;

/// <summary>
/// A surface that can draw the paint graph of a COLR version 1 color glyph.
/// </summary>
/// <remarks>
/// <para>
/// The library calls these members between <see cref="IGlyphRenderer.BeginGlyph"/> and <see cref="IGlyphRenderer.EndGlyph"/>
/// for a glyph whose <see cref="GlyphRendererParameters.GlyphType"/> is <see cref="GlyphType.ColrPaint"/>. The calls in
/// between are, in order: a clip to the clip box of the glyph, when it has one, then the paint graph as nested clips, groups
/// and fills, then <see cref="PopClip"/> for the clip box. Each <see cref="EndClipPath"/> and each <see cref="PushGroup"/>
/// has its pop, also when the library stops early on a malformed font. The library owns the transform stack: the outlines
/// of a clip arrive in device space through the figure callbacks of <see cref="IGlyphRenderer"/>, and the matrix of a
/// gradient maps its coordinates to device space.
/// </para>
/// <para>
/// A renderer that does not implement this interface gets the COLR version 0 layers of the glyph when the font has them, and
/// the outline of the base glyph otherwise.
/// </para>
/// <para>
/// In a variable font instance, the library applies the deltas of the <c>Var</c> paint formats and of the clip boxes of
/// format 2 at the coordinates of the instance, so the colors, gradients, transforms, clip boxes and clip outlines that the
/// renderer gets are those of the instance.
/// </para>
/// </remarks>
public interface IPaintGlyphRenderer : IGlyphRenderer
{
    /// <summary>
    /// Starts a clip path. The figure callbacks until <see cref="EndClipPath"/> describe the path in device space.
    /// </summary>
    void BeginClipPath();

    /// <summary>
    /// Ends the clip path, intersects the current clip with it and pushes the result. <see cref="PopClip"/> ends it.
    /// </summary>
    void EndClipPath();

    /// <summary>
    /// Removes the last clip that <see cref="EndClipPath"/> pushed.
    /// </summary>
    void PopClip();

    /// <summary>
    /// Fills the current clip with a color.
    /// </summary>
    /// <param name="color">The color.</param>
    void FillSolid(PaintColor color);

    /// <summary>
    /// Fills the current clip with a linear gradient. The colors run from <paramref name="p0"/> to <paramref name="p1"/>,
    /// and the color lines are at right angles to the line between them.
    /// </summary>
    /// <param name="p0">The point of the first stop, in paint space.</param>
    /// <param name="p1">The point of the last stop, in paint space.</param>
    /// <param name="stops">At least two stops, in order of their offsets, from 0 to 1.</param>
    /// <param name="extend">How the gradient continues outside the stops.</param>
    /// <param name="transform">The matrix that maps paint space to device space.</param>
    void FillLinearGradient(Vector2 p0, Vector2 p1, ReadOnlySpan<ColorStop> stops, GradientExtend extend, Matrix3x2 transform);

    /// <summary>
    /// Fills the current clip with a radial gradient between two circles.
    /// </summary>
    /// <remarks>
    /// The radii are not clamped. The deltas of a variable font instance can make a radius negative, and the library passes
    /// it on as HarfBuzz does, so a renderer that cannot take a negative radius must clamp it to 0 or skip the fill.
    /// </remarks>
    /// <param name="c0">The center of the circle of the first stop, in paint space.</param>
    /// <param name="r0">The radius of the circle of the first stop.</param>
    /// <param name="c1">The center of the circle of the last stop, in paint space.</param>
    /// <param name="r1">The radius of the circle of the last stop.</param>
    /// <param name="stops">At least two stops, in order of their offsets, from 0 to 1.</param>
    /// <param name="extend">How the gradient continues outside the stops.</param>
    /// <param name="transform">The matrix that maps paint space to device space.</param>
    void FillRadialGradient(Vector2 c0, float r0, Vector2 c1, float r1, ReadOnlySpan<ColorStop> stops, GradientExtend extend, Matrix3x2 transform);

    /// <summary>
    /// Fills the current clip with a sweep gradient.
    /// </summary>
    /// <param name="center">The center of the sweep, in paint space.</param>
    /// <param name="startAngle">The angle of the first stop, in degrees counter-clockwise from the x axis of paint space, where y is up.</param>
    /// <param name="endAngle">The angle of the last stop, in the same unit.</param>
    /// <param name="stops">At least two stops, in order of their offsets, from 0 to 1.</param>
    /// <param name="extend">How the gradient continues outside the stops.</param>
    /// <param name="transform">The matrix that maps paint space to device space.</param>
    void FillSweepGradient(Vector2 center, float startAngle, float endAngle, ReadOnlySpan<ColorStop> stops, GradientExtend extend, Matrix3x2 transform);

    /// <summary>
    /// Starts an empty, transparent group. <see cref="PopGroup"/> ends it.
    /// </summary>
    void PushGroup();

    /// <summary>
    /// Ends the last group that is open, and composites it onto what lies below it.
    /// </summary>
    /// <param name="mode">How to composite the group.</param>
    void PopGroup(ColorCompositeMode mode);
}
