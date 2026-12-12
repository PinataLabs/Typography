// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System;
using System.Numerics;

namespace PinataLabs.Typography.Tables.General.Colr;

/// <summary>
/// Walks the paint graph of a glyph of the COLR version 1 table and emits it to an <see cref="IColrPainter"/>.
/// </summary>
/// <remarks>
/// <para>
/// The paints are data of the font, so the walk reads each one from the bytes where it stands and checks each offset
/// and count at the point of use. A paint that lies outside the table, has a format that the chapter does not define,
/// names layers that the <c>LayerList</c> lacks or a glyph that the font lacks is skipped with its children.
/// </para>
/// <para>
/// A graph can point back up, or fan out exponentially without a cycle, so the walk has four limits. A paint deeper than
/// <see cref="MaxDepth"/> is skipped with its children, and the paints beside it still paint. The walk stops after
/// <see cref="MaxEdges"/> edges, where a paint counts as one edge when the walk reaches it, which for a layer of a
/// <c>PaintColrLayers</c> is the paint that the layer names. It stops after it has read <see cref="MaxColorStops"/> stops
/// of color lines, as a color line is read again at each visit. And it skips a paint that is already on the path from the
/// root, and a <c>PaintColrGlyph</c> of a glyph that is already on the path. The same paint on two paths paints twice.
/// When the walk stops, it still closes each clip and group it opened, so the painter sees as many pops as pushes. Nothing
/// throws.
/// </para>
/// <para>
/// The walk owns the transform stack. A transform paint multiplies the current matrix and paints its child, and the
/// painter gets the matrix with each clip and gradient. The walk starts with the identity matrix.
/// </para>
/// <para>
/// A <see cref="ColrVariation"/> gives the deltas of the instance. Each field of a <c>Var</c> format, of a <c>VarColorLine</c>
/// stop and of a clip box of format 2 takes its delta before it is used, so the clip boxes, the transforms, the gradients and the
/// colors that the painter gets are those of the instance. The default has no deltas, and paints as the default instance.
/// </para>
/// <para>
/// A glyph that has no clip box paints only when its graph is bounded, as in HarfBuzz: a first walk with a
/// <see cref="ColrBoundednessPainter"/> looks for a fill outside any clip that no composite takes out, and when it finds one
/// the painter gets no call.
/// </para>
/// </remarks>
internal static class ColrPaintTraversal
{
    /// <summary>
    /// The deepest nesting of paints, as <c>HB_MAX_NESTING_LEVEL</c> of HarfBuzz.
    /// </summary>
    public const int MaxDepth = 64;

    /// <summary>
    /// The most edges that one traversal charges, as <c>HB_MAX_GRAPH_EDGE_COUNT</c> of HarfBuzz.
    /// </summary>
    public const int MaxEdges = 16_384;

    /// <summary>
    /// The most stops of color lines that one traversal reads. A gradient has up to 65,535 stops and is read at each visit,
    /// so the edges alone would allow a billion reads.
    /// </summary>
    public const int MaxColorStops = 1 << 16;

    // The path holds the paints and the glyphs of PaintColrGlyph from the root, one entry for each paint that is open, and
    // one more for each glyph, and a glyph is always followed by a paint.
    private const int PathCapacity = (2 * MaxDepth) + 2;

    /// <summary>
    /// Gets whether a glyph has a root paint that a traversal can start from: it is a glyph of the font, the BaseGlyphList has
    /// it, and its root paint has a defined format that fits in the table. Otherwise a traversal paints nothing.
    /// </summary>
    /// <param name="table">The table.</param>
    /// <param name="glyphId">The base glyph.</param>
    /// <param name="glyphCount">The number of glyphs of the font.</param>
    /// <returns><see langword="true"/> when the glyph has a root paint to read.</returns>
    public static bool CanPaint(ColrTable table, ushort glyphId, int glyphCount)
    {
        if (glyphId >= glyphCount || !table.TryGetBasePaint(glyphId, out int paint))
        {
            return false;
        }

        ReadOnlySpan<byte> data = table.Data.Span;
        if ((uint)paint >= (uint)data.Length)
        {
            return false;
        }

        int size = Walker.PaintSize((ColrPaintFormat)data[paint]);
        return size != 0 && ColrBytes.Fits(data, paint, 1, size);
    }

    /// <summary>
    /// Paints a glyph.
    /// </summary>
    /// <param name="table">The table.</param>
    /// <param name="glyphId">The base glyph.</param>
    /// <param name="glyphCount">The number of glyphs of the font, which is where a glyph ID stops being valid.</param>
    /// <param name="painter">The painter that gets the calls.</param>
    /// <param name="variation">The deltas of the instance, which the <c>Var</c> paints and the clip boxes of format 2 take. The default has none.</param>
    /// <returns>What the traversal did.</returns>
    public static ColrTraversalResult Paint(ColrTable table, ushort glyphId, int glyphCount, IColrPainter painter, ColrVariation variation = default)
    {
        Span<long> path = stackalloc long[PathCapacity];

        if (!table.TryGetClipBox(glyphId, out _, variation))
        {
            ColrBoundednessPainter boundedness = new();
            var measure = new Walker(table, glyphCount, boundedness, path, variation);
            if (measure.VisitGlyph(glyphId) && !boundedness.IsBounded)
            {
                return new ColrTraversalResult(true, 0, 0, false);
            }
        }

        var walker = new Walker(table, glyphCount, painter, path, variation);
        bool hasPaint = walker.VisitGlyph(glyphId);
        return new ColrTraversalResult(hasPaint, walker.Edges, walker.StopsRead, walker.IsTruncated);
    }

    private ref struct Walker
    {
        private const long GlyphKeyFlag = 1L << 32;

        private readonly ColrTable table;
        private readonly ReadOnlySpan<byte> data;
        private readonly int glyphCount;
        private readonly IColrPainter painter;
        private readonly Span<long> path;
        private readonly ColrColorLine colorLine;
        private readonly ColrVariation variation;
        private int pathLength;
        private int depth;
        private Matrix3x2 matrix;

        public Walker(ColrTable table, int glyphCount, IColrPainter painter, Span<long> path, ColrVariation variation)
        {
            this.variation = variation;
            this.table = table;
            this.data = table.Data.Span;
            this.glyphCount = glyphCount;
            this.painter = painter;
            this.path = path;
            this.colorLine = new ColrColorLine();
            this.matrix = Matrix3x2.Identity;
        }

        public int Edges { get; private set; }

        public int StopsRead { get; private set; }

        // The walk is over: the edges or the stops are spent, and every paint that follows is skipped.
        public bool IsStopped { get; private set; }

        // The walk left out a paint: it is stopped, or it skipped a paint that is too deep.
        public bool IsTruncated { get; private set; }

        // Paints what a glyph has in the BaseGlyphList, clipped to its clip box. It is the root, and PaintColrGlyph.
        public bool VisitGlyph(ushort glyph)
        {
            long key = GlyphKeyFlag | glyph;
            if (glyph >= this.glyphCount || this.IsOnPath(key) || !this.table.TryGetBasePaint(glyph, out int paint))
            {
                return false;
            }

            this.path[this.pathLength++] = key;
            bool hasClip = this.table.TryGetClipBox(glyph, out ColrClipBox box, this.variation);
            if (hasClip)
            {
                // HarfBuzz 15.0.0 clips with an inverted box as an empty clip, and the painter gets no inverted box.
                this.painter.PushClipBox(box.XMin > box.XMax || box.YMin > box.YMax ? default : box, this.matrix);
            }

            this.Visit(paint);
            if (hasClip)
            {
                this.painter.PopClip();
            }

            this.pathLength--;
            return true;
        }

        private static float Lerp(float a, float b, float t) => a + ((b - a) * t);

        private static bool IsFinite(in Matrix3x2 m)
            => float.IsFinite(m.M11) && float.IsFinite(m.M12) && float.IsFinite(m.M21) && float.IsFinite(m.M22) && float.IsFinite(m.M31) && float.IsFinite(m.M32);

        // The size of the fields of a paint, with its format byte, which the paint must have in the table.
        internal static int PaintSize(ColrPaintFormat format)
            => format switch
            {
                ColrPaintFormat.ColrLayers => 6,
                ColrPaintFormat.Solid => 5,
                ColrPaintFormat.VarSolid => 9,
                ColrPaintFormat.LinearGradient => 16,
                ColrPaintFormat.VarLinearGradient => 20,
                ColrPaintFormat.RadialGradient => 16,
                ColrPaintFormat.VarRadialGradient => 20,
                ColrPaintFormat.SweepGradient => 12,
                ColrPaintFormat.VarSweepGradient => 16,
                ColrPaintFormat.Glyph => 6,
                ColrPaintFormat.ColrGlyph => 3,
                ColrPaintFormat.Transform or ColrPaintFormat.VarTransform => 7,
                ColrPaintFormat.Translate or ColrPaintFormat.Scale or ColrPaintFormat.Skew => 8,
                ColrPaintFormat.VarTranslate or ColrPaintFormat.VarScale or ColrPaintFormat.VarSkew => 12,
                ColrPaintFormat.ScaleAroundCenter or ColrPaintFormat.SkewAroundCenter => 12,
                ColrPaintFormat.VarScaleAroundCenter or ColrPaintFormat.VarSkewAroundCenter => 16,
                ColrPaintFormat.ScaleUniform or ColrPaintFormat.Rotate => 6,
                ColrPaintFormat.VarScaleUniform or ColrPaintFormat.VarRotate => 10,
                ColrPaintFormat.ScaleUniformAroundCenter or ColrPaintFormat.RotateAroundCenter => 10,
                ColrPaintFormat.VarScaleUniformAroundCenter or ColrPaintFormat.VarRotateAroundCenter => 14,
                ColrPaintFormat.Composite => 8,
                _ => 0,
            };

        private bool IsOnPath(long key)
        {
            for (int i = 0; i < this.pathLength; i++)
            {
                if (this.path[i] == key)
                {
                    return true;
                }
            }

            return false;
        }

        // Charges an edge. When the budget is spent, the walk stops.
        private bool TryChargeEdge()
        {
            if (this.Edges == MaxEdges)
            {
                this.IsStopped = this.IsTruncated = true;
                return false;
            }

            this.Edges++;
            return true;
        }

        private void Visit(int offset)
        {
            if (this.IsStopped || (uint)offset >= (uint)this.data.Length)
            {
                return;
            }

            // A paint that is too deep is skipped with its children, and costs no edge, as in HarfBuzz. The paints beside it paint.
            if (this.depth == MaxDepth)
            {
                this.IsTruncated = true;
                return;
            }

            if (!this.TryChargeEdge() || this.IsOnPath(offset))
            {
                return;
            }

            var format = (ColrPaintFormat)this.data[offset];
            int size = PaintSize(format);
            if (size == 0 || !ColrBytes.Fits(this.data, offset, 1, size))
            {
                return;
            }

            this.path[this.pathLength++] = offset;
            this.depth++;
            this.VisitFormat(format, offset);
            this.depth--;
            this.pathLength--;
        }

        private void VisitFormat(ColrPaintFormat format, int offset)
        {
            switch (format)
            {
                case ColrPaintFormat.ColrLayers:
                    this.VisitColrLayers(offset);
                    break;
                case ColrPaintFormat.Solid:
                case ColrPaintFormat.VarSolid:
                    this.painter.FillSolid(new ColrColor(ColrBytes.UInt16(this.data, offset + 1), this.variation.F2Dot14(this.data, offset + 3, this.VarIndexBase(format, offset), 0)));
                    break;
                case ColrPaintFormat.LinearGradient:
                case ColrPaintFormat.VarLinearGradient:
                case ColrPaintFormat.RadialGradient:
                case ColrPaintFormat.VarRadialGradient:
                case ColrPaintFormat.SweepGradient:
                case ColrPaintFormat.VarSweepGradient:
                    this.FillGradient(format, offset);
                    break;
                case ColrPaintFormat.Glyph:
                    this.VisitGlyphPaint(offset);
                    break;
                case ColrPaintFormat.ColrGlyph:
                    this.VisitGlyph(ColrBytes.UInt16(this.data, offset + 1));
                    break;
                case ColrPaintFormat.Composite:
                    this.VisitComposite(offset);
                    break;
                default:
                    this.VisitTransform(format, offset);
                    break;
            }
        }

        // The offsets of a paint to its children count from the start of the paint.
        private void VisitChild(int paint, int fieldPosition) => this.Visit(paint + ColrBytes.Offset24(this.data, paint + fieldPosition));

        private void VisitColrLayers(int offset)
        {
            int layers = this.data[offset + 1];
            uint first = ColrBytes.UInt32(this.data, offset + 2);
            if (first + (long)layers > this.table.LayerPaintCount)
            {
                return;
            }

            for (int i = 0; i < layers && !this.IsStopped; i++)
            {
                if (this.table.TryGetLayerPaint(first + i, out int paint))
                {
                    this.Visit(paint);
                }
            }
        }

        private void VisitGlyphPaint(int offset)
        {
            ushort glyph = ColrBytes.UInt16(this.data, offset + 4);
            if (glyph >= this.glyphCount)
            {
                return;
            }

            this.painter.PushClipGlyph(glyph, this.matrix);
            this.VisitChild(offset, 1);
            this.painter.PopClip();
        }

        private void VisitComposite(int offset)
        {
            byte mode = this.data[offset + 4];
            if (mode > (byte)ColorCompositeMode.Luminosity)
            {
                return;
            }

            // The backdrop is the group below, and the source composites onto it with the mode. HarfBuzz nests the groups the same way.
            this.painter.PushGroup();
            this.VisitChild(offset, 5);
            if (!this.IsStopped)
            {
                this.painter.PushGroup();
                this.VisitChild(offset, 1);
                this.painter.PopGroup((ColorCompositeMode)mode);
            }

            this.painter.PopGroup(ColorCompositeMode.SourceOver);
        }

        private void VisitTransform(ColrPaintFormat format, int offset)
        {
            if (!this.TryReadTransform(format, offset, out Matrix3x2 local))
            {
                return;
            }

            Matrix3x2 saved = this.matrix;
            Matrix3x2 combined = local * saved;
            if (IsFinite(combined))
            {
                this.matrix = combined;
                this.VisitChild(offset, 1);
                this.matrix = saved;
            }
        }

        // The formats that have a varIndexBase are the odd ones from 3 on, but PaintColrGlyph. The base is the last field of a
        // paint, and PaintVarTransform keeps its own in its affine table.
        private static bool IsVariable(ColrPaintFormat format)
            => ((byte)format & 1) == 1 && format is not (ColrPaintFormat.ColrLayers or ColrPaintFormat.ColrGlyph);

        // The varIndexBase of a paint, or NoVariation when the format has none or the instance has no deltas to look up.
        private uint VarIndexBase(ColrPaintFormat format, int offset)
            => IsVariable(format) && !this.variation.IsEmpty
                ? ColrBytes.UInt32(this.data, offset + PaintSize(format) - 4)
                : ColrVariation.NoVariation;

        private bool TryReadTransform(ColrPaintFormat format, int offset, out Matrix3x2 transform)
        {
            ReadOnlySpan<byte> d = this.data;
            ColrVariation v = this.variation;
            int p = offset + 4;
            uint b = this.VarIndexBase(format, offset);
            transform = default;
            switch (format)
            {
                case ColrPaintFormat.Transform:
                case ColrPaintFormat.VarTransform:
                    long position = (long)offset + ColrBytes.Offset24(d, p);
                    if (!ColrBytes.Fits(d, position, 1, format == ColrPaintFormat.Transform ? 24 : 28))
                    {
                        return false;
                    }

                    int t = (int)position;

                    // The base is the last field of the affine table, and the six fields of the matrix take the deltas in order.
                    b = format == ColrPaintFormat.VarTransform && !v.IsEmpty ? ColrBytes.UInt32(d, t + 24) : ColrVariation.NoVariation;
                    transform = new Matrix3x2(
                        v.Fixed(d, t, b, 0),
                        v.Fixed(d, t + 4, b, 1),
                        v.Fixed(d, t + 8, b, 2),
                        v.Fixed(d, t + 12, b, 3),
                        v.Fixed(d, t + 16, b, 4),
                        v.Fixed(d, t + 20, b, 5));
                    return true;
                case ColrPaintFormat.Translate:
                case ColrPaintFormat.VarTranslate:
                    transform = Matrix3x2.CreateTranslation(v.Int16(d, p, b, 0), v.Int16(d, p + 2, b, 1));
                    return true;
                case ColrPaintFormat.Scale:
                case ColrPaintFormat.VarScale:
                    transform = Matrix3x2.CreateScale(v.F2Dot14(d, p, b, 0), v.F2Dot14(d, p + 2, b, 1));
                    return true;
                case ColrPaintFormat.ScaleAroundCenter:
                case ColrPaintFormat.VarScaleAroundCenter:
                    transform = Matrix3x2.CreateScale(v.F2Dot14(d, p, b, 0), v.F2Dot14(d, p + 2, b, 1), this.Center(p + 4, b, 2));
                    return true;
                case ColrPaintFormat.ScaleUniform:
                case ColrPaintFormat.VarScaleUniform:
                    transform = Matrix3x2.CreateScale(v.F2Dot14(d, p, b, 0));
                    return true;
                case ColrPaintFormat.ScaleUniformAroundCenter:
                case ColrPaintFormat.VarScaleUniformAroundCenter:
                    transform = Matrix3x2.CreateScale(v.F2Dot14(d, p, b, 0), this.Center(p + 2, b, 1));
                    return true;
                case ColrPaintFormat.Rotate:
                case ColrPaintFormat.VarRotate:
                    transform = Matrix3x2.CreateRotation(this.Radians(p, b, 0));
                    return true;
                case ColrPaintFormat.RotateAroundCenter:
                case ColrPaintFormat.VarRotateAroundCenter:
                    transform = Matrix3x2.CreateRotation(this.Radians(p, b, 0), this.Center(p + 2, b, 1));
                    return true;
                case ColrPaintFormat.Skew:
                case ColrPaintFormat.VarSkew:
                    transform = Matrix3x2.CreateSkew(-this.Radians(p, b, 0), this.Radians(p + 2, b, 1));
                    return true;
                case ColrPaintFormat.SkewAroundCenter:
                case ColrPaintFormat.VarSkewAroundCenter:
                    transform = Matrix3x2.CreateSkew(-this.Radians(p, b, 0), this.Radians(p + 2, b, 1), this.Center(p + 4, b, 2));
                    return true;
                default:
                    return false;
            }
        }

        // The angles of the table are in units of 180 degrees, counter-clockwise with y up.
        private float Radians(int position, uint varIndexBase, int field) => this.variation.F2Dot14(this.data, position, varIndexBase, field) * MathF.PI;

        // A center is two fields, x and then y, from the field of x.
        private Vector2 Center(int position, uint varIndexBase, int field)
            => new(this.variation.Int16(this.data, position, varIndexBase, field), this.variation.Int16(this.data, position + 2, varIndexBase, field + 1));

        private void FillGradient(ColrPaintFormat format, int offset)
        {
            long line = (long)offset + ColrBytes.Offset24(this.data, offset + 1);
            if (!ColrColorLine.TryGetStopCount(this.data, line, out int stopCount))
            {
                return;
            }

            if (stopCount > MaxColorStops - this.StopsRead)
            {
                this.IsStopped = this.IsTruncated = true;
                return;
            }

            this.StopsRead += stopCount;
            if (!this.colorLine.TryRead(this.data, line, format is ColrPaintFormat.VarLinearGradient or ColrPaintFormat.VarRadialGradient or ColrPaintFormat.VarSweepGradient, this.variation))
            {
                return;
            }

            ReadOnlySpan<ColrColorStop> stops = this.colorLine.Stops;
            if (stops.Length == 0)
            {
                return;
            }

            // A color line of one stop is the color of the stop everywhere.
            if (stops.Length == 1)
            {
                this.painter.FillSolid(stops[0].Color);
                return;
            }

            ReadOnlySpan<byte> d = this.data;
            ColrVariation v = this.variation;
            int p = offset + 4;
            uint b = this.VarIndexBase(format, offset);
            float start = this.colorLine.Start;
            float end = this.colorLine.End;
            switch (format)
            {
                case ColrPaintFormat.LinearGradient:
                case ColrPaintFormat.VarLinearGradient:
                    if (this.TryProjectLinear(p, b, out Vector2 p0, out Vector2 direction))
                    {
                        this.painter.FillLinearGradient(p0 + (direction * start), p0 + (direction * end), stops, this.colorLine.Extend, this.matrix);
                    }

                    break;
                case ColrPaintFormat.RadialGradient:
                case ColrPaintFormat.VarRadialGradient:
                    var c0 = new Vector2(v.Int16(d, p, b, 0), v.Int16(d, p + 2, b, 1));
                    float r0 = v.UInt16(d, p + 4, b, 2);
                    var c1 = new Vector2(v.Int16(d, p + 6, b, 3), v.Int16(d, p + 8, b, 4));
                    float r1 = v.UInt16(d, p + 10, b, 5);
                    this.painter.FillRadialGradient(
                        Vector2.Lerp(c0, c1, start),
                        Lerp(r0, r1, start),
                        Vector2.Lerp(c0, c1, end),
                        Lerp(r0, r1, end),
                        stops,
                        this.colorLine.Extend,
                        this.matrix);
                    break;
                default:
                    var center = new Vector2(v.Int16(d, p, b, 0), v.Int16(d, p + 2, b, 1));

                    // A sweep gradient has its angles in units of 180 degrees, counted from the angle -1, so the value 0 is 180 degrees.
                    float startAngle = (v.F2Dot14(d, p + 4, b, 2) + 1) * 180f;
                    float endAngle = (v.F2Dot14(d, p + 6, b, 3) + 1) * 180f;
                    this.painter.FillSweepGradient(center, Lerp(startAngle, endAngle, start), Lerp(startAngle, endAngle, end), stops, this.colorLine.Extend, this.matrix);
                    break;
            }
        }

        // The table gives the linear gradient three points, where the third sets the direction of the color lines. The
        // gradient that this gives has two points: the color line through p0 that is perpendicular to p0 to p2, and the
        // projection of p1 onto it. When p2 is p0 the third point sets no direction, and the gradient runs from p0 to p1, as
        // hb_paint_reduce_linear_anchors of HarfBuzz has it. The gradient has no direction when the projection is p0.
        private bool TryProjectLinear(int position, uint varIndexBase, out Vector2 p0, out Vector2 direction)
        {
            ReadOnlySpan<byte> d = this.data;
            ColrVariation v = this.variation;
            double x0 = v.Int16(d, position, varIndexBase, 0);
            double y0 = v.Int16(d, position + 2, varIndexBase, 1);
            double d01x = v.Int16(d, position + 4, varIndexBase, 2) - x0;
            double d01y = v.Int16(d, position + 6, varIndexBase, 3) - y0;
            double d02x = v.Int16(d, position + 8, varIndexBase, 4) - x0;
            double d02y = v.Int16(d, position + 10, varIndexBase, 5) - y0;

            p0 = new Vector2((float)x0, (float)y0);
            direction = default;
            double lengthSquared = (d02x * d02x) + (d02y * d02y);
            if (lengthSquared < 1e-6)
            {
                direction = new Vector2((float)d01x, (float)d01y);
                return (d01x * d01x) + (d01y * d01y) >= 1e-6;
            }

            // The direction is the part of p1 that is perpendicular to p0 to p2, and its length squared is cross^2 / lengthSquared.
            // Deltas make the coordinates fractions, so p1 almost on the line gives a tiny direction and not an exact zero. It has
            // none below the 1e-6 that HarfBuzz sets for the length squared of p0 to p2.
            double cross = (d02x * d01y) - (d02y * d01x);
            if ((cross * cross) < 1e-6 * lengthSquared)
            {
                return false;
            }

            double scale = cross / lengthSquared;
            direction = new Vector2((float)(-d02y * scale), (float)(d02x * scale));
            return true;
        }
    }
}
