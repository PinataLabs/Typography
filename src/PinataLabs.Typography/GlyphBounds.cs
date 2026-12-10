// Copyright (c) Six Labors.
// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.

using PinataLabs.Typography.Unicode;

namespace PinataLabs.Typography;

/// <summary>
/// Represents the bounds of a <see cref="Glyph"/> for a given <see cref="CodePoint"/>, and the place in the text of the
/// characters that the glyph stands for.
/// </summary>
public readonly struct GlyphBounds
{
    /// <summary>
    /// Initializes a new instance of the <see cref="GlyphBounds"/> struct. Its <see cref="GraphemeIndex"/> and
    /// <see cref="StringIndex"/> are 0.
    /// </summary>
    /// <param name="codePoint">The Unicode codepoint for the glyph.</param>
    /// <param name="bounds">The glyph bounds.</param>
    public GlyphBounds(CodePoint codePoint, in FontRectangle bounds)
    {
        this.Codepoint = codePoint;
        this.Bounds = bounds;
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="GlyphBounds"/> struct.
    /// </summary>
    /// <param name="codePoint">The Unicode codepoint for the glyph.</param>
    /// <param name="bounds">The glyph bounds.</param>
    /// <param name="graphemeIndex">The index in the text of the grapheme cluster that the glyph comes from.</param>
    /// <param name="stringIndex">The UTF-16 index in the text of the first character that the glyph stands for.</param>
    public GlyphBounds(CodePoint codePoint, in FontRectangle bounds, int graphemeIndex, int stringIndex)
    {
        this.Codepoint = codePoint;
        this.Bounds = bounds;
        this.GraphemeIndex = graphemeIndex;
        this.StringIndex = stringIndex;
    }

    /// <summary>
    /// Gets the Unicode codepoint of the glyph.
    /// </summary>
    public CodePoint Codepoint { get; }

    /// <summary>
    /// Gets the glyph bounds.
    /// </summary>
    public FontRectangle Bounds { get; }

    /// <summary>
    /// Gets the index in the text of the grapheme cluster that the glyph comes from, as <see cref="TextRun.Start"/>
    /// counts graphemes. It is 0 for the first glyph of the text, and for a value made with the constructor that takes
    /// no index.
    /// </summary>
    public int GraphemeIndex { get; }

    /// <summary>
    /// Gets the UTF-16 index in the text of the first character that the glyph stands for, as
    /// <see cref="ShapedGlyph.Cluster"/> gives it. A mark, each layer of a color glyph, and each glyph of a ligature or
    /// of a decomposition take the index of the first character of their cluster. It is 0 for the first glyph of the
    /// text, and for a value made with the constructor that takes no index.
    /// </summary>
    public int StringIndex { get; }

    /// <inheritdoc/>
    public override string ToString()
        => $"Codepoint: {this.Codepoint}, Bounds: {this.Bounds}, GraphemeIndex: {this.GraphemeIndex}, StringIndex: {this.StringIndex}.";
}
