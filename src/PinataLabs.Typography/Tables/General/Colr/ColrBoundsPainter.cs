// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System;
using System.Collections.Generic;
using System.Numerics;

namespace PinataLabs.Typography.Tables.General.Colr;

/// <summary>
/// Measures what a paint graph draws, as one box in the space of the traversal. A fill adds the box of the clip that
/// encloses it to the group it is in. A clip is the box of its outline, or its clip box, moved by the matrix of the
/// traversal and cut with the clips that enclose it. A group that is composited into the one below it adds its box to that
/// one, or replaces or cuts it, as the mode of the composite sets.
/// </summary>
/// <remarks>
/// A fill outside any clip has no extent of its own, so it counts as the box of the outline of the base glyph, and as
/// nothing when that glyph has no outline. <see cref="ColrPaintTraversal"/> paints nothing for a glyph without a clip box
/// whose graph is unbounded, so such a fill reaches here only in a graph that a composite bounds.
/// </remarks>
internal sealed class ColrBoundsPainter : IColrPainter
{
    private readonly Func<ushort, Bounds> getOutlineBounds;
    private readonly Rect unclipped;
    private readonly List<Rect> clips = [];
    private readonly List<Rect> groups = [Rect.Empty];

    /// <summary>
    /// Initializes a new instance of the <see cref="ColrBoundsPainter"/> class.
    /// </summary>
    /// <param name="getOutlineBounds">Gets the box of the outline of a glyph, in font units.</param>
    /// <param name="baseGlyphBounds">The box that a fill outside any clip counts as.</param>
    public ColrBoundsPainter(Func<ushort, Bounds> getOutlineBounds, Bounds baseGlyphBounds)
    {
        this.getOutlineBounds = getOutlineBounds;

        // A glyph without an outline has the box of zeros, which has no area and so is empty.
        this.unclipped = Rect.From(baseGlyphBounds);
    }

    /// <summary>
    /// Gets the box of what the graph drew.
    /// </summary>
    /// <param name="bounds">The box in the space of the traversal.</param>
    /// <returns><see langword="true"/> if the graph drew anything that has an area.</returns>
    public bool TryGetBounds(out Bounds bounds)
    {
        Rect result = this.groups[0];
        bounds = result.IsEmpty ? Bounds.Empty : new Bounds(result.MinX, result.MinY, result.MaxX, result.MaxY);
        return !result.IsEmpty;
    }

    /// <inheritdoc/>
    public void PushClipGlyph(ushort glyphId, in Matrix3x2 transform)
    {
        // An outline of no area is an empty clip, which clips everything out wherever the transform puts it.
        this.PushClip(Rect.From(this.getOutlineBounds(glyphId)), transform);
    }

    /// <inheritdoc/>
    public void PushClipBox(in ColrClipBox box, in Matrix3x2 transform)
        => this.PushClip(new Rect(box.XMin, box.YMin, box.XMax, box.YMax), transform);

    /// <inheritdoc/>
    public void PopClip() => this.clips.RemoveAt(this.clips.Count - 1);

    /// <inheritdoc/>
    public void FillSolid(in ColrColor color) => this.Fill();

    /// <inheritdoc/>
    public void FillLinearGradient(Vector2 p0, Vector2 p1, ReadOnlySpan<ColrColorStop> stops, GradientExtend extend, in Matrix3x2 transform) => this.Fill();

    /// <inheritdoc/>
    public void FillRadialGradient(Vector2 c0, float r0, Vector2 c1, float r1, ReadOnlySpan<ColrColorStop> stops, GradientExtend extend, in Matrix3x2 transform) => this.Fill();

    /// <inheritdoc/>
    public void FillSweepGradient(Vector2 center, float startAngle, float endAngle, ReadOnlySpan<ColrColorStop> stops, GradientExtend extend, in Matrix3x2 transform) => this.Fill();

    /// <inheritdoc/>
    public void PushGroup() => this.groups.Add(Rect.Empty);

    /// <inheritdoc/>
    public void PopGroup(ColorCompositeMode mode)
    {
        Rect source = this.groups[^1];
        this.groups.RemoveAt(this.groups.Count - 1);
        Rect backdrop = this.groups[^1];

        // The modes are those of hb_paint_extents_context_t::pop_group, which gives the union for the atop modes where the
        // result lies in one of the two. Source in and destination in keep what both have, and source and source out take the
        // source, and destination and destination out take the backdrop.
        this.groups[^1] = mode switch
        {
            ColorCompositeMode.Clear => Rect.Empty,
            ColorCompositeMode.Source or ColorCompositeMode.SourceOut => source,
            ColorCompositeMode.Destination or ColorCompositeMode.DestinationOut => backdrop,
            ColorCompositeMode.SourceIn or ColorCompositeMode.DestinationIn => Rect.Intersect(backdrop, source),
            _ => Rect.Union(backdrop, source),
        };
    }

    private void PushClip(Rect box, in Matrix3x2 transform)
    {
        Rect moved = box.Transform(transform);
        this.clips.Add(this.clips.Count == 0 ? moved : Rect.Intersect(this.clips[^1], moved));
    }

    private void Fill()
    {
        Rect area = this.clips.Count == 0 ? this.unclipped : this.clips[^1];
        this.groups[^1] = Rect.Union(this.groups[^1], area);
    }

    private readonly struct Rect(float minX, float minY, float maxX, float maxY)
    {
        public static readonly Rect Empty = new(float.PositiveInfinity, float.PositiveInfinity, float.NegativeInfinity, float.NegativeInfinity);

        public float MinX { get; } = minX;

        public float MinY { get; } = minY;

        public float MaxX { get; } = maxX;

        public float MaxY { get; } = maxY;

        // A box of no area is empty, as hb_extents_t::is_empty has it.
        public bool IsEmpty => this.MinX >= this.MaxX || this.MinY >= this.MaxY || float.IsNaN(this.MinX + this.MinY + this.MaxX + this.MaxY);

        public static Rect From(Bounds bounds)
        {
            Rect rect = new(bounds.Min.X, bounds.Min.Y, bounds.Max.X, bounds.Max.Y);
            return rect.IsEmpty ? Empty : rect;
        }

        public static Rect Union(Rect a, Rect b)
            => a.IsEmpty ? b : b.IsEmpty ? a : new Rect(MathF.Min(a.MinX, b.MinX), MathF.Min(a.MinY, b.MinY), MathF.Max(a.MaxX, b.MaxX), MathF.Max(a.MaxY, b.MaxY));

        public static Rect Intersect(Rect a, Rect b)
            => a.IsEmpty || b.IsEmpty ? Empty : new Rect(MathF.Max(a.MinX, b.MinX), MathF.Max(a.MinY, b.MinY), MathF.Min(a.MaxX, b.MaxX), MathF.Min(a.MaxY, b.MaxY));

        public Rect Transform(in Matrix3x2 matrix)
        {
            if (this.IsEmpty)
            {
                return Empty;
            }

            Vector2 a = Vector2.Transform(new Vector2(this.MinX, this.MinY), matrix);
            Vector2 b = Vector2.Transform(new Vector2(this.MaxX, this.MinY), matrix);
            Vector2 c = Vector2.Transform(new Vector2(this.MinX, this.MaxY), matrix);
            Vector2 d = Vector2.Transform(new Vector2(this.MaxX, this.MaxY), matrix);
            Vector2 min = Vector2.Min(Vector2.Min(a, b), Vector2.Min(c, d));
            Vector2 max = Vector2.Max(Vector2.Max(a, b), Vector2.Max(c, d));
            return float.IsFinite(min.X + min.Y + max.X + max.Y) ? new Rect(min.X, min.Y, max.X, max.Y) : Empty;
        }
    }
}
