// Copyright (c) Six Labors.
// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System.Numerics;
using PinataLabs.Typography.Unicode;

namespace PinataLabs.Typography;

/// <summary>
/// A glyphs layout and location
/// </summary>
internal readonly struct GlyphLayout
{
    internal GlyphLayout(
        Glyph glyph,
        Vector2 boxLocation,
        Vector2 penLocation,
        Vector2 advanceLocation,
        Vector2 offset,
        float advanceWidth,
        float advanceHeight,
        GlyphLayoutMode layoutMode,
        bool isStartOfLine,
        int graphemeIndex,
        int stringIndex,
        int bidiLevel,
        int lineIndex)
    {
        this.Glyph = glyph;
        this.CodePoint = glyph.GlyphMetrics.CodePoint;
        this.BoxLocation = boxLocation;
        this.PenLocation = penLocation;
        this.AdvanceLocation = advanceLocation;
        this.Offset = offset;
        this.AdvanceX = advanceWidth;
        this.AdvanceY = advanceHeight;
        this.LayoutMode = layoutMode;
        this.IsStartOfLine = isStartOfLine;
        this.GraphemeIndex = graphemeIndex;
        this.StringIndex = stringIndex;
        this.BidiLevel = bidiLevel;
        this.LineIndex = lineIndex;
    }

    /// <summary>
    /// Gets the glyph.
    /// </summary>
    public Glyph Glyph { get; }

    /// <summary>
    /// Gets the codepoint represented by this glyph.
    /// </summary>
    public CodePoint CodePoint { get; }

    /// <summary>
    /// Gets the location of the glyph box.
    /// </summary>
    public Vector2 BoxLocation { get; }

    /// <summary>
    /// Gets the location to render the glyph at.
    /// </summary>
    public Vector2 PenLocation { get; }

    /// <summary>
    /// Gets the location the glyph advance is measured from. This is the <see cref="PenLocation"/>, except for a
    /// rotated glyph, whose pen sits on its baseline inside the column rather than at the column edge.
    /// </summary>
    public Vector2 AdvanceLocation { get; }

    /// <summary>
    /// Gets the offset of the glyph vector relative to the top-left position of the glyph advance.
    /// For horizontal layout this will always be <see cref="Vector2.Zero"/>.
    /// </summary>
    public Vector2 Offset { get; }

    /// <summary>
    /// Gets the width.
    /// </summary>
    public float AdvanceX { get; }

    /// <summary>
    /// Gets the height.
    /// </summary>
    public float AdvanceY { get; }

    /// <summary>
    /// Gets the glyph layout mode.
    /// </summary>
    public GlyphLayoutMode LayoutMode { get; }

    /// <summary>
    /// Gets a value indicating whether this glyph is the first glyph on a new line.
    /// </summary>
    public bool IsStartOfLine { get; }

    /// <summary>
    /// Gets the index in the text of the grapheme cluster that the glyph comes from.
    /// </summary>
    public int GraphemeIndex { get; }

    /// <summary>
    /// Gets the UTF-16 index in the text of the first character of the cluster of the glyph.
    /// </summary>
    public int StringIndex { get; }

    /// <summary>
    /// Gets the level that orders the glyph visually in its line. An odd level means that the glyph is drawn in the
    /// reverse of the order of the text, as right-to-left text is.
    /// </summary>
    public int BidiLevel { get; }

    /// <summary>
    /// Gets the index of the line of the glyph, which is its index in <see cref="LaidOutText.Lines"/>.
    /// </summary>
    public int LineIndex { get; }

    /// <summary>
    /// Gets a value indicating whether the glyph represents a whitespace character.
    /// </summary>
    /// <returns>The <see cref="bool"/>.</returns>
    public bool IsWhiteSpace() => GlyphMetrics.ShouldRenderWhiteSpaceOnly(this.CodePoint);

    internal FontRectangle BoundingBox(float dpi)
    {
        Vector2 origin = (this.PenLocation + this.Offset) * dpi;
        FontRectangle box = this.Glyph.BoundingBox(this.LayoutMode, Vector2.Zero, dpi);

        if (this.IsWhiteSpace())
        {
            // Take the layout advance width/height to account for advance multipliers that can cause
            // the glyph to extend beyond the box. For example '\t'.
            if (this.LayoutMode == GlyphLayoutMode.Vertical)
            {
                return new FontRectangle(
                    box.X + origin.X,
                    box.Y + origin.Y,
                    box.Width,
                    this.AdvanceY * dpi);
            }

            if (this.LayoutMode == GlyphLayoutMode.VerticalRotated)
            {
                return new FontRectangle(
                    box.X + origin.X,
                    box.Y + origin.Y,
                    0,
                    this.AdvanceY * dpi);
            }

            return new FontRectangle(
                box.X + origin.X,
                box.Y + origin.Y,
                this.AdvanceX * dpi,
                box.Height);
        }

        return new FontRectangle(
            box.X + origin.X,
            box.Y + origin.Y,
            box.Width,
            box.Height);
    }

    /// <inheritdoc/>
    public override string ToString()
    {
        string s = this.IsStartOfLine ? "@ " : string.Empty;
        string ws = this.IsWhiteSpace() ? "!" : string.Empty;
        Vector2 l = this.PenLocation;
        return $"{s}{ws}{this.CodePoint.ToDebuggerDisplay()} {l.X},{l.Y} {this.AdvanceX}x{this.AdvanceY}";
    }
}
