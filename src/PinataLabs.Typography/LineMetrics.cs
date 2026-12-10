// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using System;
using System.Numerics;

namespace PinataLabs.Typography;

/// <summary>
/// The place in the text and the position in the layout of one line of laid-out text, as
/// <see cref="TextMeasurer.GetLineMetrics(ReadOnlySpan{char}, TextOptions)"/> gives it. Lengths are in pixels at
/// <see cref="TextOptions.Dpi"/>, in the space of <see cref="GlyphBounds.Bounds"/> from
/// <see cref="TextMeasurer.TryMeasureCharacterBounds(ReadOnlySpan{char}, TextOptions, out ReadOnlySpan{GlyphBounds})"/>.
/// <para>
/// The line box runs along the line for <see cref="Extent"/> and across it for <see cref="LineHeight"/>. In horizontal
/// text the line runs along x, and in vertical text it is a column that runs along y.
/// </para>
/// </summary>
public readonly struct LineMetrics
{
    internal LineMetrics(
        int stringIndex,
        int stringLength,
        int graphemeIndex,
        int graphemeCount,
        float ascender,
        float descender,
        float lineHeight,
        Vector2 start,
        float extent)
    {
        this.StringIndex = stringIndex;
        this.StringLength = stringLength;
        this.GraphemeIndex = graphemeIndex;
        this.GraphemeCount = graphemeCount;
        this.Ascender = ascender;
        this.Descender = descender;
        this.LineHeight = lineHeight;
        this.Start = start;
        this.Extent = extent;
    }

    /// <summary>
    /// Gets the UTF-16 index in the text of the first character of the line. The lines cover the text in order with no
    /// gap, so a line also holds the whitespace and the line break that end it.
    /// </summary>
    public int StringIndex { get; }

    /// <summary>
    /// Gets the number of UTF-16 code units of the text that the line holds.
    /// </summary>
    public int StringLength { get; }

    /// <summary>
    /// Gets the index in the text of the first grapheme cluster of the line, as <see cref="TextRun.Start"/> counts
    /// graphemes.
    /// </summary>
    public int GraphemeIndex { get; }

    /// <summary>
    /// Gets the number of grapheme clusters of the text that the line holds.
    /// </summary>
    public int GraphemeCount { get; }

    /// <summary>
    /// Gets the distance from the top of the line box to the baseline, across the line. In horizontal text the
    /// baseline is at <c>Start.Y + Ascender</c>. Vertical text sits on the central baseline, so in vertical text
    /// <see cref="Ascender"/> is half the <see cref="LineHeight"/> and the baseline is at <c>Start.X + Ascender</c>.
    /// </summary>
    public float Ascender { get; }

    /// <summary>
    /// Gets the distance from the baseline to the bottom of the line box, across the line.
    /// <see cref="Ascender"/> and <see cref="Descender"/> add up to <see cref="LineHeight"/>.
    /// </summary>
    public float Descender { get; }

    /// <summary>
    /// Gets the size of the line box across the line, with <see cref="TextOptions.LineSpacing"/> applied. It is the
    /// height of a horizontal line and the width of a vertical one.
    /// </summary>
    public float LineHeight { get; }

    /// <summary>
    /// Gets the top-left corner of the line box. A right-to-left line starts at its left edge too.
    /// </summary>
    public Vector2 Start { get; }

    /// <summary>
    /// Gets the length of the line box along the line: the sum of the advances of its glyphs, after alignment and
    /// justification, with the whitespace that the line keeps at its end. It is the width of a horizontal line and the
    /// height of a vertical one.
    /// </summary>
    public float Extent { get; }

    /// <inheritdoc/>
    public override string ToString()
        => FormattableString.Invariant(
            $"StringIndex: {this.StringIndex}, StringLength: {this.StringLength}, GraphemeIndex: {this.GraphemeIndex}, GraphemeCount: {this.GraphemeCount}, Start: {this.Start}, Extent: {this.Extent}, LineHeight: {this.LineHeight}, Ascender: {this.Ascender}, Descender: {this.Descender}.");
}
