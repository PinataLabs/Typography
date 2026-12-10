// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System;
using System.Numerics;
using PinataLabs.Typography.FontPrograms;
using PinataLabs.Typography.Tables.Cff;

namespace PinataLabs.Typography.Tables.General.Colr;

/// <summary>
/// Renders a glyph of the type <see cref="GlyphType.ColrPaint"/>, as decision 3 of ADR 0002 gives it: a renderer that
/// implements <see cref="IPaintGlyphRenderer"/> gets the paint graph, another renderer gets the COLR version 0 layers of the
/// glyph, and the outline when the font has none.
/// </summary>
internal static class ColrGlyphRenderer
{
    private static readonly Vector2 YInverter = new(1, -1);

    /// <summary>
    /// Renders the glyph.
    /// </summary>
    /// <param name="glyph">The glyph, which has the type <see cref="GlyphType.ColrPaint"/>.</param>
    /// <param name="renderer">The renderer.</param>
    /// <param name="location">The location of the glyph.</param>
    /// <param name="offset">The offset of the glyph vector relative to the top-left position of the glyph advance.</param>
    /// <param name="mode">The glyph layout mode.</param>
    /// <param name="options">The options that influence the rendering.</param>
    public static void Render(GlyphMetrics glyph, IGlyphRenderer renderer, Vector2 location, Vector2 offset, GlyphLayoutMode mode, TextOptions options)
    {
        if (renderer is IPaintGlyphRenderer paintRenderer && glyph.FontMetrics.Colr is ColrTable colr)
        {
            Paint(glyph, colr, paintRenderer, location, offset, mode, options);
        }
        else
        {
            RenderFallback(glyph, renderer, location, offset, mode, options);
        }
    }

    // The layers are those of the version 0 record of the glyph. Each draws where the glyph is, as the layers of a version 0
    // glyph do in layout.
    private static void RenderFallback(GlyphMetrics glyph, IGlyphRenderer renderer, Vector2 location, Vector2 offset, GlyphLayoutMode mode, TextOptions options)
    {
        GlyphMetrics[] layers = options.ColorFontSupport.HasFlag(ColorFontSupport.MicrosoftColrFormat) ? glyph.ColrLayers : [];
        if (layers.Length == 0)
        {
            glyph.AsStandard().RenderTo(renderer, location, offset, mode, options);
            return;
        }

        foreach (GlyphMetrics template in layers)
        {
            GlyphMetrics layer = template.CloneForRendering(glyph.TextRun, glyph.CodePoint);
            layer.TakePlacementOf(glyph);
            layer.Offset = glyph.Offset;
            layer.RenderTo(renderer, location, offset, mode, options);
        }
    }

    private static void Paint(GlyphMetrics glyph, ColrTable colr, IPaintGlyphRenderer renderer, Vector2 location, Vector2 offset, GlyphLayoutMode mode, TextOptions options)
    {
        // https://www.unicode.org/faq/unsup_char.html
        if (GlyphMetrics.ShouldSkipGlyphRendering(glyph.CodePoint))
        {
            return;
        }

        float pointSize = glyph.TextRun.Font?.Size ?? options.Font.Size;
        float dpi = options.Dpi;

        // The glyph is rendered offset to the location. For horizontal text, the offset is always zero but vertical or
        // rotated text will be offset against the location.
        location *= dpi;
        offset *= dpi;
        Vector2 renderLocation = location + offset;
        float scaledPPEM = glyph.GetScaledSize(pointSize, dpi);

        Matrix3x2 rotation = GlyphMetrics.GetRotationMatrix(mode);
        FontRectangle box = glyph.GetBoundingBox(mode, renderLocation, scaledPPEM);
        CpalTable? cpal = glyph.FontMetrics.Cpal;
        int palette = cpal?.ResolvePaletteIndex(options.ColorPalette) ?? 0;
        GlyphRendererParameters parameters = new(glyph, null, glyph.TextRun, pointSize, dpi, mode, palette);

        if (renderer.BeginGlyph(in box, in parameters))
        {
            if (!GlyphMetrics.ShouldRenderWhiteSpaceOnly(glyph.CodePoint))
            {
                // The outlines of the clips are unhinted: the graph can rotate or skew an outline after hinting would have fitted it.
                Vector2 scale = new Vector2(scaledPPEM) / glyph.ScaleFactor;
                DevicePainter painter = new(renderer, glyph.FontMetrics, cpal, palette, renderLocation, scale, glyph.Offset * scale, rotation);
                ColrPaintTraversal.Paint(colr, glyph.GlyphId, glyph.FontMetrics.GlyphCount, painter, glyph.FontMetrics.ColrVariation);
            }

            glyph.RenderDecorationsTo(renderer, location, mode, rotation, scaledPPEM);
        }

        renderer.EndGlyph();
    }

    // Turns the calls of the traversal, in the font units of the glyph, into the calls of a renderer in device space.
    private sealed class DevicePainter : IColrPainter
    {
        private readonly IPaintGlyphRenderer renderer;
        private readonly StreamFontMetrics font;
        private readonly CpalTable? cpal;
        private readonly int palette;
        private readonly Vector2 origin;
        private readonly Vector2 scale;
        private readonly Vector2 scaledOffset;
        private readonly Matrix3x2 rotation;
        private readonly Matrix3x2 toDevice;
        private ColorStop[] stops = [];

        public DevicePainter(
            IPaintGlyphRenderer renderer,
            StreamFontMetrics font,
            CpalTable? cpal,
            int palette,
            Vector2 origin,
            Vector2 scale,
            Vector2 scaledOffset,
            Matrix3x2 rotation)
        {
            this.renderer = renderer;
            this.font = font;
            this.cpal = cpal;
            this.palette = palette;
            this.origin = origin;
            this.scale = scale;
            this.scaledOffset = scaledOffset;
            this.rotation = rotation;

            // The matrix of TransformingGlyphRenderer: scale, offset and rotate in font units with y up, then flip y and move to the origin.
            this.toDevice = Matrix3x2.CreateScale(scale)
                * Matrix3x2.CreateTranslation(scaledOffset)
                * rotation
                * Matrix3x2.CreateScale(YInverter)
                * Matrix3x2.CreateTranslation(origin);
        }

        public void PushClipGlyph(ushort glyphId, in Matrix3x2 transform)
        {
            this.renderer.BeginClipPath();
            try
            {
                if (this.font.GetPaintOutline(glyphId) is GlyphMetrics outline)
                {
                    TransformingGlyphRenderer device = new(this.renderer, this.origin, this.scale, this.scaledOffset, this.rotation);
                    TransformedSink<TransformingGlyphRenderer> sink = new(device, transform);
                    outline.WriteOutline(ref sink);
                }
            }
            finally
            {
                this.renderer.EndClipPath();
            }
        }

        public void PushClipBox(in ColrClipBox box, in Matrix3x2 transform)
        {
            Matrix3x2 matrix = transform * this.toDevice;
            this.renderer.BeginClipPath();
            this.renderer.BeginFigure();
            this.renderer.MoveTo(Vector2.Transform(new Vector2(box.XMin, box.YMin), matrix));
            this.renderer.LineTo(Vector2.Transform(new Vector2(box.XMax, box.YMin), matrix));
            this.renderer.LineTo(Vector2.Transform(new Vector2(box.XMax, box.YMax), matrix));
            this.renderer.LineTo(Vector2.Transform(new Vector2(box.XMin, box.YMax), matrix));
            this.renderer.EndFigure();
            this.renderer.EndClipPath();
        }

        public void PopClip() => this.renderer.PopClip();

        public void FillSolid(in ColrColor color) => this.renderer.FillSolid(this.Resolve(color));

        public void FillLinearGradient(Vector2 p0, Vector2 p1, ReadOnlySpan<ColrColorStop> stops, GradientExtend extend, in Matrix3x2 transform)
            => this.renderer.FillLinearGradient(p0, p1, this.Resolve(stops), extend, transform * this.toDevice);

        public void FillRadialGradient(Vector2 c0, float r0, Vector2 c1, float r1, ReadOnlySpan<ColrColorStop> stops, GradientExtend extend, in Matrix3x2 transform)
            => this.renderer.FillRadialGradient(c0, r0, c1, r1, this.Resolve(stops), extend, transform * this.toDevice);

        public void FillSweepGradient(Vector2 center, float startAngle, float endAngle, ReadOnlySpan<ColrColorStop> stops, GradientExtend extend, in Matrix3x2 transform)
            => this.renderer.FillSweepGradient(center, startAngle, endAngle, this.Resolve(stops), extend, transform * this.toDevice);

        public void PushGroup() => this.renderer.PushGroup();

        public void PopGroup(ColorCompositeMode mode) => this.renderer.PopGroup(mode);

        // The color of a palette entry in the chosen palette, with the alpha of the paint multiplied in. The text color has no
        // red, green or blue, and an entry that the font lacks is the text color, as a color layer without a color is.
        private PaintColor Resolve(in ColrColor color)
        {
            GlyphColor? entry = color.IsForeground ? null : this.cpal?.GetGlyphColor(this.palette, color.PaletteIndex);
            float alpha = Math.Clamp(color.Alpha, 0F, 1F);
            if (entry is not GlyphColor resolved)
            {
                return new PaintColor(new GlyphColor(0, 0, 0, ToByte(alpha * 255F)), true);
            }

            return new PaintColor(new GlyphColor(resolved.Blue, resolved.Green, resolved.Red, ToByte(resolved.Alpha * alpha)), false);
        }

        private ReadOnlySpan<ColorStop> Resolve(ReadOnlySpan<ColrColorStop> source)
        {
            if (this.stops.Length < source.Length)
            {
                this.stops = new ColorStop[Math.Max(source.Length, 2 * this.stops.Length)];
            }

            for (int i = 0; i < source.Length; i++)
            {
                this.stops[i] = new ColorStop(source[i].Offset, this.Resolve(source[i].Color));
            }

            return this.stops.AsSpan(0, source.Length);
        }

        private static byte ToByte(float value) => (byte)Math.Clamp(MathF.Round(value), 0F, 255F);
    }
}
