// Copyright (c) Six Labors.
// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System.Collections.Concurrent;
using System.Numerics;
using PinataLabs.Typography.FontPrograms;
using PinataLabs.Typography.Tables.Cff;
using PinataLabs.Typography.Tables.General.Colr;
using PinataLabs.Typography.Tables.TrueType.Glyphs;
using PinataLabs.Typography.Unicode;

namespace PinataLabs.Typography.Tables.TrueType;

/// <summary>
/// Represents a glyph metric from a particular TrueType font face.
/// </summary>
public class TrueTypeGlyphMetrics : GlyphMetrics
{
    private readonly GlyphTable glyphs;

    // The points of the glyph at the variation instance of its font, in glyph space, which replace the points of the font data.
    // A glyph of the default instance has none, and its ControlPoints are null.
    private readonly GlyphVector varied;

    // A glyph drawn at many sizes or offsets drops the hinted points it keeps once it has this many, so that the cache, which lives as
    // long as the font, stays small.
    private const int MaxHintedVectors = 32;

    // The hinted points of the glyph for each input that they depend on, which the glyph shares with every clone of it. A clone has the
    // offset of its place in a layout, which moves the points before hinting rounds them. An unhinted glyph is drawn from the font data
    // and keeps nothing.
    private readonly ConcurrentDictionary<HintedVectorKey, GlyphVector> hintedVectorCache;

    internal TrueTypeGlyphMetrics(
        StreamFontMetrics font,
        ushort glyphId,
        CodePoint codePoint,
        GlyphTable glyphs,
        Bounds bounds,
        ushort advanceWidth,
        ushort advanceHeight,
        short leftSideBearing,
        short topSideBearing,
        ushort unitsPerEM,
        TextAttributes textAttributes,
        TextDecorations textDecorations,
        GlyphType glyphType = GlyphType.Standard,
        GlyphColor? glyphColor = null,
        ushort? paletteEntry = null,
        GlyphVector varied = default,
        short? verticalOriginY = null)
        : base(
              font,
              glyphId,
              codePoint,
              bounds,
              advanceWidth,
              advanceHeight,
              leftSideBearing,
              topSideBearing,
              unitsPerEM,
              textAttributes,
              textDecorations,
              glyphType,
              glyphColor,
              paletteEntry,
              verticalOriginY)
    {
        this.glyphs = glyphs;
        this.varied = varied;
        this.hintedVectorCache = new();
    }

    private TrueTypeGlyphMetrics(TrueTypeGlyphMetrics source, TextRun textRun, CodePoint codePoint)
        : base(source, textRun, codePoint)
    {
        this.glyphs = source.glyphs;
        this.varied = source.varied;
        this.hintedVectorCache = source.hintedVectorCache;
    }

    /// <inheritdoc/>
    internal override GlyphMetrics CloneForRendering(TextRun textRun, CodePoint codePoint)
        => new TrueTypeGlyphMetrics(this, textRun, codePoint);

    /// <summary>
    /// Gets one point of the unhinted glyph in glyph space, at the variation instance of its font.
    /// </summary>
    /// <param name="index">The number of the point.</param>
    /// <param name="point">The point.</param>
    /// <returns><see langword="false"/> if the glyph has no such point.</returns>
    internal bool TryGetPoint(int index, out Vector2 point)
    {
        if (this.varied.ControlPoints is null)
        {
            return this.glyphs.TryGetPoint(this.GlyphId, index, out point);
        }

        bool found = (uint)index < (uint)this.varied.ControlPoints.Length;
        point = found ? this.varied.ControlPoints[index].Point : default;
        return found;
    }

    /// <inheritdoc/>
    internal override void WriteOutline<TSink>(ref TSink sink)
    {
        if (this.varied.ControlPoints is not null)
        {
            TrueTypeGlyphDecoder.WriteOutline(this.varied.ControlPoints, this.varied.EndPoints, ref sink);
        }
        else
        {
            this.glyphs.TryWriteOutline(this.GlyphId, ref sink);
        }
    }

    /// <inheritdoc/>
    internal override void RenderTo(IGlyphRenderer renderer, Vector2 location, Vector2 offset, GlyphLayoutMode mode, TextOptions options)
    {
        if (this.GlyphType == GlyphType.ColrPaint)
        {
            ColrGlyphRenderer.Render(this, renderer, location, offset, mode, options);
            return;
        }

        // https://www.unicode.org/faq/unsup_char.html
        if (ShouldSkipGlyphRendering(this.CodePoint))
        {
            return;
        }

        float pointSize = this.TextRun.Font?.Size ?? options.Font.Size;
        float dpi = options.Dpi;

        // The glyph vector is rendered offset to the location.
        // For horizontal text, the offset is always zero but vertical or rotated text
        // will be offset against the location.
        location *= dpi;
        offset *= dpi;
        Vector2 renderLocation = location + offset;
        float scaledPPEM = this.GetScaledSize(pointSize, dpi);

        Matrix3x2 rotation = GetRotationMatrix(mode);
        FontRectangle box = this.GetBoundingBox(mode, renderLocation, scaledPPEM);
        GlyphColor? color = this.GetGlyphColor(options.ColorPalette);
        GlyphRendererParameters parameters = new(this, color, this.TextRun, pointSize, dpi, mode);

        if (renderer.BeginGlyph(in box, in parameters))
        {
            if (!ShouldRenderWhiteSpaceOnly(this.CodePoint))
            {
                if (color.HasValue && renderer is IColorGlyphRenderer colorSurface)
                {
                    colorSurface.SetColor(color.Value);
                }

                Vector2 scale = new Vector2(scaledPPEM) / this.ScaleFactor;
                if (this.TryGetHintedVector(scaledPPEM, scale, rotation, options.HintingMode, out GlyphVector hinted))
                {
                    // The hinted points are already at the size and the rotation of the text.
                    TransformingGlyphRenderer sink = new(renderer, renderLocation, Vector2.One, Vector2.Zero, Matrix3x2.Identity);
                    TrueTypeGlyphDecoder.WriteOutline(hinted.ControlPoints, hinted.EndPoints, ref sink);
                }
                else
                {
                    TransformingGlyphRenderer sink = new(renderer, renderLocation, scale, this.Offset * scale, rotation);
                    if (this.varied.ControlPoints is not null)
                    {
                        TrueTypeGlyphDecoder.WriteOutline(this.varied.ControlPoints, this.varied.EndPoints, ref sink);
                    }
                    else
                    {
                        // A malformed glyph draws the part of its outline that comes before the fault.
                        this.glyphs.TryWriteOutline(this.GlyphId, ref sink);
                    }
                }
            }

            this.RenderDecorationsTo(renderer, location, mode, rotation, scaledPPEM);
        }

        renderer.EndGlyph();
    }

    private bool TryGetHintedVector(float scaledPPEM, Vector2 scale, Matrix3x2 rotation, HintingMode hintingMode, out GlyphVector hinted)
    {
        if (hintingMode == HintingMode.None)
        {
            hinted = default;
            return false;
        }

        HintedVectorKey key = new(scaledPPEM, this.Offset, rotation, hintingMode);
        if (!this.hintedVectorCache.TryGetValue(key, out hinted))
        {
            hinted = this.Hint(scaledPPEM, scale, rotation, hintingMode);
            if (this.hintedVectorCache.Count >= MaxHintedVectors)
            {
                this.hintedVectorCache.Clear();
            }

            hinted = this.hintedVectorCache.GetOrAdd(key, hinted);
        }

        return hinted.ControlPoints is not null;
    }

    private GlyphVector Hint(float scaledPPEM, Vector2 scale, Matrix3x2 rotation, HintingMode hintingMode)
    {
        if (!this.TryGetPoints(out GlyphVector vector))
        {
            return default;
        }

        // The varied points of a glyph have moved left by the first phantom point. The hinting programs work on the points
        // before that move, and the hinted points move after it by the phantom point as hinting rounds it. The phantom points that
        // the programs see are those of FreeType, which are not always those that moved the points: a font with 'HVAR' or 'VVAR'
        // has its advances from the tables, and the deltas of 'gvar' do not move the phantom points of that direction.
        bool isVaried = this.varied.ControlPoints is not null;
        float originX = isVaried ? this.varied.HintedOriginX : this.Bounds.Min.X - this.LeftSideBearing;
        float top = isVaried ? this.varied.HintedTop : this.Bounds.Max.Y + this.TopSideBearing;
        vector.Bounds = this.Bounds;
        var matrix = Matrix3x2.CreateScale(scale);
        matrix.Translation = (this.Offset + new Vector2(isVaried ? this.varied.OriginX : 0, 0)) * scale;
        GlyphVector.TransformInPlace(ref vector, matrix);

        float pixelSize = scaledPPEM / 72F;
        float hintedOriginX = this.FontMetrics.ApplyTrueTypeHinting(hintingMode, this, ref vector, scale, pixelSize, originX, top);
        if (isVaried)
        {
            GlyphVector.TransformInPlace(ref vector, Matrix3x2.CreateTranslation((this.Offset.X * scale.X) - hintedOriginX, 0));
        }

        // Rotation must happen after hinting.
        GlyphVector.TransformInPlace(ref vector, rotation);
        return vector;
    }

    // The interpreter changes the points in place, so a glyph of an instance hints a copy of its varied points.
    private bool TryGetPoints(out GlyphVector vector)
    {
        if (this.varied.ControlPoints is null)
        {
            return this.glyphs.TryReadPoints(this.GlyphId, out vector);
        }

        vector = new GlyphVector((ControlPoint[])this.varied.ControlPoints.Clone(), this.varied.EndPoints, default, this.varied.Instructions, this.varied.IsComposite);
        return true;
    }

    private readonly record struct HintedVectorKey(float ScaledPPEM, Vector2 Offset, Matrix3x2 Rotation, HintingMode HintingMode);
}
