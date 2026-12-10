// Copyright (c) Six Labors.
// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System;
using System.Numerics;
using PinataLabs.Typography.Tables.General.Colr;
using PinataLabs.Typography.Unicode;

namespace PinataLabs.Typography.Tables.Cff;

/// <summary>
/// Represents a glyph metric from a particular Compact Font Face.
/// </summary>
internal class CffGlyphMetrics : GlyphMetrics
{
    private static readonly Vector2 YInverter = new(1, -1);
    private CffGlyphData glyphData;

    internal CffGlyphMetrics(
        StreamFontMetrics fontMetrics,
        ushort glyphId,
        CodePoint codePoint,
        CffGlyphData glyphData,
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
        short? verticalOriginY = null)
        : base(
              fontMetrics,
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
        => this.glyphData = glyphData;

    private CffGlyphMetrics(CffGlyphMetrics source, TextRun textRun, CodePoint codePoint)
        : base(source, textRun, codePoint)
        => this.glyphData = source.glyphData;

    /// <inheritdoc/>
    internal override GlyphMetrics CloneForRendering(TextRun textRun, CodePoint codePoint)
        => new CffGlyphMetrics(this, textRun, codePoint);

    /// <inheritdoc/>
    internal override void WriteOutline<TSink>(ref TSink sink)
        => this.glyphData.TryWriteOutline(ref sink);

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
                Vector2 scaledOffset = this.Offset * scale;
                this.glyphData.RenderTo(renderer, renderLocation, scale, scaledOffset, rotation);
            }

            this.RenderDecorationsTo(renderer, location, mode, rotation, scaledPPEM);
        }

        renderer.EndGlyph();
    }
}
