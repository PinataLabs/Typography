// Copyright (c) Six Labors.
// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System;
using System.Numerics;
using System.Runtime.CompilerServices;
using PinataLabs.Typography.Tables.General;
using PinataLabs.Typography.Unicode;

namespace PinataLabs.Typography;

/// <summary>
/// Represents a glyph metric from a particular font face.
/// </summary>
public abstract class GlyphMetrics
{
    private static readonly Vector2 YInverter = new(1, -1);
    private Vector2 verticalOrigin;

    internal GlyphMetrics(
        StreamFontMetrics font,
        ushort glyphId,
        CodePoint codePoint,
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
    {
        this.FontMetrics = font;
        this.GlyphId = glyphId;
        this.CodePoint = codePoint;
        this.Bounds = bounds;
        this.Width = bounds.Max.X - bounds.Min.X;
        this.Height = bounds.Max.Y - bounds.Min.Y;
        this.UnitsPerEm = unitsPerEM;
        this.AdvanceWidth = advanceWidth;
        this.AdvanceHeight = advanceHeight;
        this.FontAdvanceWidth = advanceWidth;
        this.FontAdvanceHeight = advanceHeight;
        this.LeftSideBearing = leftSideBearing;
        this.TopSideBearing = topSideBearing;
        this.verticalOrigin = new(advanceWidth / 2, verticalOriginY ?? (bounds.Max.Y + topSideBearing));
        this.TextAttributes = textAttributes;
        this.TextDecorations = textDecorations;
        this.GlyphType = glyphType;
        this.GlyphColor = glyphColor;
        this.PaletteEntry = paletteEntry;

        Vector2 offset = Vector2.Zero;
        Vector2 scaleFactor = new(unitsPerEM * 72F);
        if (textAttributes.HasFlag(TextAttributes.Subscript))
        {
            float units = this.UnitsPerEm;
            scaleFactor /= new Vector2(font.SubscriptXSize / units, font.SubscriptYSize / units);
            offset = new(font.SubscriptXOffset, font.SubscriptYOffset < 0 ? font.SubscriptYOffset : -font.SubscriptYOffset);
        }
        else if (textAttributes.HasFlag(TextAttributes.Superscript))
        {
            float units = this.UnitsPerEm;
            scaleFactor /= new Vector2(font.SuperscriptXSize / units, font.SuperscriptYSize / units);
            offset = new(font.SuperscriptXOffset, font.SuperscriptYOffset < 0 ? -font.SuperscriptYOffset : font.SuperscriptYOffset);
        }

        this.ScaleFactor = scaleFactor;
        this.Offset = offset;
    }

    // Clones the metrics for a layout, which changes the advances and the offset of the clone only.
    internal GlyphMetrics(GlyphMetrics source, TextRun textRun, CodePoint codePoint)
    {
        this.FontMetrics = source.FontMetrics;
        this.GlyphId = source.GlyphId;
        this.CodePoint = codePoint;
        this.Bounds = source.Bounds;
        this.Width = source.Width;
        this.Height = source.Height;
        this.UnitsPerEm = source.UnitsPerEm;
        this.AdvanceWidth = source.AdvanceWidth;
        this.AdvanceHeight = source.AdvanceHeight;
        this.FontAdvanceWidth = source.FontAdvanceWidth;
        this.FontAdvanceHeight = source.FontAdvanceHeight;
        this.LeftSideBearing = source.LeftSideBearing;
        this.TopSideBearing = source.TopSideBearing;
        this.verticalOrigin = source.verticalOrigin;
        this.TextAttributes = textRun.TextAttributes;
        this.TextDecorations = textRun.TextDecorations;
        this.GlyphType = source.GlyphType;
        this.GlyphColor = source.GlyphColor;
        this.PaletteEntry = source.PaletteEntry;
        this.ColrLayers = source.ColrLayers;
        this.ScaleFactor = source.ScaleFactor;
        this.Offset = source.Offset;
        this.TextRun = textRun;
    }

    /// <summary>
    /// Gets the font metrics.
    /// </summary>
    internal StreamFontMetrics FontMetrics { get; }

    /// <summary>
    /// Gets the Unicode codepoint of the glyph.
    /// </summary>
    public CodePoint CodePoint { get; private set; }

    /// <summary>
    /// Gets the advance width for horizontal layout, expressed in font units. The font gives a value from 0 to 65535, and
    /// the positioning of the glyph in a layout can take it below zero or above 65535.
    /// </summary>
    public int AdvanceWidth { get; private set; }

    /// <summary>
    /// Gets the advance height for vertical layout, expressed in font units. The font gives a value from 0 to 65535, and
    /// the positioning of the glyph in a layout can take it below zero or above 65535.
    /// </summary>
    public int AdvanceHeight { get; private set; }

    /// <summary>
    /// Gets the advance width that the font gives the glyph, before positioning in a layout, expressed in font units.
    /// </summary>
    internal ushort FontAdvanceWidth { get; }

    /// <summary>
    /// Gets the vertical origin of the glyph, in font units from its horizontal origin: the point that an upright glyph
    /// puts on the middle of its column, at the top of its advance height. As in HarfBuzz, it is half the advance width
    /// that the font gives, in whole units, and the origin of the 'VORG' table with the delta of 'VVAR', or else the top
    /// side bearing above the box. A font without 'vmtx' or 'VORG' has the box centred between the ascender and the
    /// descender. A layer of a color glyph has the vertical origin of the glyph.
    /// </summary>
    internal Vector2 VerticalOrigin => this.verticalOrigin;

    /// <summary>
    /// Gets the advance height that the font gives the glyph, before positioning in a layout, expressed in font units.
    /// </summary>
    internal ushort FontAdvanceHeight { get; }

    /// <summary>
    /// Gets the left side bearing for horizontal layout, expressed in font units.
    /// </summary>
    public short LeftSideBearing { get; }

    /// <summary>
    /// Gets the right side bearing for horizontal layout, expressed in font units: the space from the right edge of the
    /// ink to the end of <see cref="AdvanceWidth"/>, so it follows the advance that positioning in a layout gives the glyph.
    /// </summary>
    public int RightSideBearing => (int)(this.AdvanceWidth - this.LeftSideBearing - this.Width);

    /// <summary>
    /// Gets the top side bearing for vertical layout, expressed in font units.
    /// </summary>
    public short TopSideBearing { get; }

    /// <summary>
    /// Gets the bottom side bearing for vertical layout, expressed in font units: the space from the bottom edge of the
    /// ink to the end of <see cref="AdvanceHeight"/>, so it follows the advance that positioning in a layout gives the glyph.
    /// </summary>
    public int BottomSideBearing => (int)(this.AdvanceHeight - this.TopSideBearing - this.Height);

    /// <summary>
    /// Gets the bounds, expressed in font units.
    /// </summary>
    internal Bounds Bounds { get; }

    /// <summary>
    /// Gets the width, expressed in font units.
    /// </summary>
    public float Width { get; }

    /// <summary>
    /// Gets the height, expressed in font units.
    /// </summary>
    public float Height { get; }

    /// <summary>
    /// Gets the glyph type.
    /// </summary>
    public GlyphType GlyphType { get; private set; }

    /// <summary>
    /// Gets the color of this glyph when the <see cref="GlyphType"/> is <see cref="GlyphType.ColrLayer"/>,
    /// in palette 0. The renderer gets the color of the palette that <see cref="TextOptions.ColorPalette"/> chooses.
    /// </summary>
    public GlyphColor? GlyphColor { get; }

    /// <summary>
    /// Gets the CPAL entry that colors this glyph, which is <see langword="null"/> unless the glyph is a COLR layer
    /// that has its own color. The same metrics serve every palette, so the entry and not its color is the identity.
    /// </summary>
    internal ushort? PaletteEntry { get; }

    /// <summary>
    /// Gets or sets the COLR version 0 layers of a glyph of the type <see cref="GlyphType.ColrPaint"/>, which a renderer that does not
    /// implement <see cref="IPaintGlyphRenderer"/> draws in place of the paint graph. The layers are empty when the font gives
    /// the glyph no version 0 record, and the renderer then gets the outline of the glyph.
    /// </summary>
    internal GlyphMetrics[] ColrLayers { get; set; } = [];

    /// <inheritdoc cref="FontMetrics.UnitsPerEm"/>
    public ushort UnitsPerEm { get; }

    /// <summary>
    /// Gets the id of the glyph within the font tables.
    /// </summary>
    public ushort GlyphId { get; }

    /// <summary>
    /// Gets the scale factor that is applied to all glyphs in this face.
    /// Normally calculated as 72 * <see cref="UnitsPerEm"/> so that 1pt = 1px
    /// unless the glyph has <see cref="TextAttributes"/> that apply scaling adjustment.
    /// </summary>
    public Vector2 ScaleFactor { get; }

    /// <summary>
    /// Gets or sets the offset in font design units.
    /// </summary>
    internal Vector2 Offset { get; set; }

    /// <summary>
    /// Gets the text run that the glyph belongs to.
    /// </summary>
    internal TextRun TextRun { get; private set; } = null!;

    /// <summary>
    /// Gets the text attributes applied to the glyph.
    /// </summary>
    public TextAttributes TextAttributes { get; }

    /// <summary>
    /// Gets the text decorations applied to the glyph.
    /// </summary>
    public TextDecorations TextDecorations { get; private set; }

    /// <summary>
    /// Gets the color of this glyph in the palette that a choice selects.
    /// </summary>
    /// <param name="palette">The palette choice.</param>
    /// <returns>The color, or <see langword="null"/> when the glyph takes the foreground color.</returns>
    internal GlyphColor? GetGlyphColor(ColorPalette palette)
    {
        if (this.PaletteEntry is not ushort entry || palette == ColorPalette.Default || this.FontMetrics.Cpal is not CpalTable cpal)
        {
            return this.GlyphColor;
        }

        return cpal.GetGlyphColor(cpal.ResolvePaletteIndex(palette), entry) ?? this.GlyphColor;
    }

    /// <summary>
    /// Performs a semi-deep clone (FontMetrics are not cloned) for rendering
    /// This allows caching the original in the font metrics.
    /// </summary>
    /// <param name="textRun">The current text run this glyph belongs to.</param>
    /// <param name="codePoint">
    /// The codepoint of the text that the glyph stands for. The font keeps one set of metrics for a glyph that
    /// several codepoints share, so the cached original can report another one.
    /// </param>
    /// <returns>The new <see cref="GlyphMetrics"/>.</returns>
    internal abstract GlyphMetrics CloneForRendering(TextRun textRun, CodePoint codePoint);

    /// <summary>
    /// Gets these metrics for another codepoint that the glyph stands for, with the text decorations of its text.
    /// </summary>
    /// <param name="codePoint">The codepoint.</param>
    /// <param name="textDecorations">The text decorations.</param>
    /// <returns>These metrics when they report both, and a copy that reports them otherwise.</returns>
    internal GlyphMetrics WithText(CodePoint codePoint, TextDecorations textDecorations)
    {
        if (this.CodePoint == codePoint && this.TextDecorations == textDecorations)
        {
            return this;
        }

        GlyphMetrics metrics = (GlyphMetrics)this.MemberwiseClone();
        metrics.CodePoint = codePoint;
        metrics.TextDecorations = textDecorations;
        return metrics;
    }

    /// <summary>
    /// Gets a copy of these metrics as the hyphen that the layout adds at the end of a line that breaks after a soft
    /// hyphen, with the <see cref="GlyphType"/> <see cref="GlyphType.Hyphen"/> and the text run of the word before it.
    /// </summary>
    /// <param name="textRun">The text run of the word before the soft hyphen.</param>
    /// <returns>The copy.</returns>
    internal GlyphMetrics AsHyphen(TextRun textRun)
    {
        GlyphMetrics metrics = (GlyphMetrics)this.MemberwiseClone();
        metrics.GlyphType = GlyphType.Hyphen;
        metrics.TextRun = textRun;
        return metrics;
    }

    /// <summary>
    /// Gets a copy of these metrics as a standard glyph, for a glyph of the type <see cref="GlyphType.ColrPaint"/> that is
    /// drawn as its outline.
    /// </summary>
    /// <returns>The copy.</returns>
    internal GlyphMetrics AsStandard()
    {
        GlyphMetrics metrics = (GlyphMetrics)this.MemberwiseClone();
        metrics.GlyphType = GlyphType.Standard;
        return metrics;
    }

    /// <summary>
    /// Writes the unhinted outline of the glyph, in the glyph space of the font and at the variation instance of its font.
    /// A malformed glyph writes the part of its outline that comes before the fault.
    /// </summary>
    /// <typeparam name="TSink">The type of the sink.</typeparam>
    /// <param name="sink">The sink that receives the outline.</param>
    internal abstract void WriteOutline<TSink>(ref TSink sink)
        where TSink : IGlyphOutlineSink;

    /// <summary>
    /// Apply an offset to the glyph.
    /// </summary>
    /// <param name="x">The x-offset.</param>
    /// <param name="y">The y-offset.</param>
    internal void ApplyOffset(int x, int y)
        => this.Offset = Vector2.Transform(this.Offset, Matrix3x2.CreateTranslation(x, y));

    /// <summary>
    /// Applies an advance to the glyph.
    /// </summary>
    /// <param name="x">The x-advance.</param>
    internal void ApplyAdvance(short x) => this.AdvanceWidth += x;

    /// <summary>
    /// Sets a new advance width.
    /// </summary>
    /// <param name="x">The x-advance.</param>
    internal void SetAdvanceWidth(int x) => this.AdvanceWidth = x;

    /// <summary>
    /// Sets a new advance height.
    /// </summary>
    /// <param name="y">The y-advance.</param>
    internal void SetAdvanceHeight(int y) => this.AdvanceHeight = y;

    /// <summary>
    /// Gives a layer of a color glyph the advances and the vertical origin of the glyph. HarfBuzz positions the glyph, not
    /// its layers, and a renderer draws each layer where the glyph is. The layer keeps its own font advances, which hint
    /// its outline.
    /// </summary>
    /// <param name="glyph">The metrics of the color glyph.</param>
    internal void TakePlacementOf(GlyphMetrics glyph)
    {
        this.AdvanceWidth = glyph.AdvanceWidth;
        this.AdvanceHeight = glyph.AdvanceHeight;
        this.verticalOrigin = glyph.verticalOrigin;
    }

    internal FontRectangle GetBoundingBox(GlyphLayoutMode mode, Vector2 origin, float scaledPointSize)
    {
        Vector2 scale = new Vector2(scaledPointSize) / this.ScaleFactor;
        Bounds bounds = this.Bounds;

        if (bounds.Equals(Bounds.Empty))
        {
            // For non-vertical layout, the advance width only is used to compute the bounding box
            // as the advance height represents the maximum possible advance.
            if (mode != GlyphLayoutMode.Vertical)
            {
                bounds = new Bounds(0, 0, this.AdvanceWidth, 0);
            }
            else
            {
                bounds = new Bounds(0, 0, 0, this.AdvanceHeight);
            }
        }

        // Rotate if required.
        if (mode == GlyphLayoutMode.VerticalRotated)
        {
            bounds = Bounds.Transform(in bounds, Matrix3x2.CreateRotation(-MathF.PI / 2F));
        }

        Vector2 size = bounds.Size() * scale;
        Vector2 location = (new Vector2(bounds.Min.X, bounds.Min.Y) + this.Offset) * scale * YInverter;

        location -= new Vector2(0, size.Y);
        location += origin;
        return new FontRectangle(location.X, location.Y, size.X, size.Y);
    }

    /// <summary>
    /// Renders the glyph to the render surface in font units relative to a bottom left origin at (0,0)
    /// </summary>
    /// <param name="renderer">The surface renderer.</param>
    /// <param name="location">The location representing offset of the glyph outer bounds relative to the origin.</param>
    /// <param name="offset">The offset of the glyph vector relative to the top-left position of the glyph advance.</param>
    /// <param name="mode">The glyph layout mode to render using.</param>
    /// <param name="options">The options used to influence the rendering of this glyph.</param>
    internal abstract void RenderTo(IGlyphRenderer renderer, Vector2 location, Vector2 offset, GlyphLayoutMode mode, TextOptions options);

    internal void RenderDecorationsTo(IGlyphRenderer renderer, Vector2 location, GlyphLayoutMode mode, Matrix3x2 transform, float scaledPPEM)
    {
        bool isVerticalLayout = mode is GlyphLayoutMode.Vertical or GlyphLayoutMode.VerticalRotated;
        (Vector2 Start, Vector2 End, float Thickness) GetEnds(TextDecorations decorations, float thickness, float decoratorPosition)
        {
            // For vertical layout we need to draw a vertical line.
            if (isVerticalLayout)
            {
                float length = mode == GlyphLayoutMode.VerticalRotated ? this.AdvanceWidth : this.AdvanceHeight;
                if (length == 0)
                {
                    return (Vector2.Zero, Vector2.Zero, 0);
                }

                Vector2 scale = new Vector2(scaledPPEM) / this.ScaleFactor;

                // Undo the vertical offset applied when laying out the text.
                Vector2 scaledOffset = (this.Offset + new Vector2(decoratorPosition, 0)) * scale;

                length *= scale.Y;
                thickness *= scale.X;

                Vector2 tl = new(scaledOffset.X, scaledOffset.Y);
                Vector2 tr = new(scaledOffset.X + thickness, scaledOffset.Y);
                Vector2 bl = new(scaledOffset.X, scaledOffset.Y + length);

                thickness = tr.X - tl.X;

                // Horizontally offset the line to the correct horizontal position
                // based upon which side drawing occurs of the line.
                float m = decorations switch
                {
                    TextDecorations.Strikeout => .5F,
                    TextDecorations.Overline => 3,
                    _ => 1,
                };

                // Account for any future pixel clamping.
                scaledOffset = new Vector2(thickness * m, 0) + location;
                tl += scaledOffset;
                bl += scaledOffset;

                return (tl, bl, thickness);
            }
            else
            {
                float length = this.AdvanceWidth;
                if (length == 0)
                {
                    return (Vector2.Zero, Vector2.Zero, 0);
                }

                Vector2 scale = new Vector2(scaledPPEM) / this.ScaleFactor;
                Vector2 scaledOffset = (this.Offset + new Vector2(0, decoratorPosition)) * scale;

                length *= scale.X;
                thickness *= scale.Y;

                Vector2 tl = new(scaledOffset.X, scaledOffset.Y);
                Vector2 tr = new(scaledOffset.X + length, scaledOffset.Y);
                Vector2 bl = new(scaledOffset.X, scaledOffset.Y + thickness);

                thickness = bl.Y - tl.Y;
                tl = (Vector2.Transform(tl, transform) * YInverter) + location;
                tr = (Vector2.Transform(tr, transform) * YInverter) + location;

                return (tl, tr, thickness);
            }
        }

        void SetDecoration(TextDecorations decorations, float thickness, float position)
        {
            (Vector2 start, Vector2 end, float calcThickness) = GetEnds(decorations, thickness, position);
            if (calcThickness != 0)
            {
                renderer.SetDecoration(decorations, start, end, calcThickness);
            }
        }

        // Allow the renderer to override the decorations to attach.
        // When rendering glyphs vertically we use synthesized positions based upon comparisons with Pango/browsers.
        // We deviate from browsers in a few ways:
        // - When rendering rotated glyphs and use the default values because it fits the glyphs better.
        // - We include the adjusted scale for subscript and superscript glyphs.
        // - We make no attempt to adjust the underline position along a text line to render at the same position.
        TextDecorations decorations = renderer.EnabledDecorations();
        bool synthesized = mode == GlyphLayoutMode.Vertical;
        if ((decorations & TextDecorations.Underline) == TextDecorations.Underline)
        {
            SetDecoration(TextDecorations.Underline, this.FontMetrics.UnderlineThickness, synthesized ? Math.Abs(this.FontMetrics.UnderlinePosition) : this.FontMetrics.UnderlinePosition);
        }

        if ((decorations & TextDecorations.Strikeout) == TextDecorations.Strikeout)
        {
            SetDecoration(TextDecorations.Strikeout, this.FontMetrics.StrikeoutSize, synthesized ? this.FontMetrics.UnitsPerEm * .5F : this.FontMetrics.StrikeoutPosition);
        }

        if ((decorations & TextDecorations.Overline) == TextDecorations.Overline)
        {
            // There's no built in metrics for overline thickness so use underline.
            SetDecoration(TextDecorations.Overline, this.FontMetrics.UnderlineThickness, this.UnitsPerEm - this.FontMetrics.UnderlinePosition);
        }
    }

    /// <summary>
    /// Gets a value indicating whether the specified code point should be skipped when rendering.
    /// </summary>
    /// <param name="codePoint">The code point.</param>
    /// <returns>The <see cref="bool"/>.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    protected internal static bool ShouldSkipGlyphRendering(CodePoint codePoint)
        => UnicodeUtility.IsDefaultIgnorableCodePoint((uint)codePoint.Value) && !ShouldRenderWhiteSpaceOnly(codePoint);

    /// <summary>
    /// Gets a value indicating whether the specified code point should be rendered as a white space only.
    /// </summary>
    /// <param name="codePoint">The code point.</param>
    /// <returns>The <see cref="bool"/>.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    internal static bool ShouldRenderWhiteSpaceOnly(CodePoint codePoint)
    {
        if (CodePoint.IsWhiteSpace(codePoint))
        {
            return true;
        }

        // Note: While U+115F, U+1160, U+3164 and U+FFA0 are Default_Ignorable,
        // we do NOT want to hide them, as the way Uniscribe has implemented them
        // is with regular spacing glyphs, and that's the way fonts are made to work.
        // As such, we make exceptions for those four.
        // Also ignoring U+1BCA0..1BCA3. https://github.com/harfbuzz/harfbuzz/issues/503
        uint value = (uint)codePoint.Value;
        if (value is 0x115F or 0x1160 or 0x3164 or 0xFFA0)
        {
            return true;
        }

        if (UnicodeUtility.IsInRangeInclusive(value, 0x1BCA0, 0x1BCA3))
        {
            return true;
        }

        return false;
    }

    /// <summary>
    /// Returns the size to render/measure the glyph based on the given size and resolution in px units.
    /// </summary>
    /// <param name="pointSize">The font size in pt units.</param>
    /// <param name="dpi">The DPI (Dots Per Inch) to render/measure the glyph at</param>
    /// <returns>The <see cref="float"/>.</returns>
    internal float GetScaledSize(float pointSize, float dpi)
    {
        float scaledPPEM = dpi * pointSize;
        bool forcePPEMToInt = (this.FontMetrics.HeadFlags & HeadTable.HeadFlags.ForcePPEMToInt) != 0;

        if (forcePPEMToInt)
        {
            scaledPPEM = MathF.Round(scaledPPEM);
        }

        return scaledPPEM;
    }

    /// <summary>
    /// Gets the rotation matrix for the glyph based on the layout mode.
    /// </summary>
    /// <param name="mode">The glyph layout mode.</param>
    /// <returns>The<see cref="bool"/>.</returns>
    internal static Matrix3x2 GetRotationMatrix(GlyphLayoutMode mode)
    {
        if (mode == GlyphLayoutMode.VerticalRotated)
        {
            // Rotate 90 degrees clockwise.
            return Matrix3x2.CreateRotation(-MathF.PI / 2F);
        }

        return Matrix3x2.Identity;
    }
}
